// ***********************************************************************
//  Assembly         : RzR.Shared.Extensions.TryToExecute
//  Author           : RzR
//  Created On       : 2025-11-17 00:11
// 
//  Last Modified By : RzR
//  Last Modified On : 2025-11-17 16:10
// ***********************************************************************
//  <copyright file="TryBuilderSync.cs" company="RzR SOFT & TECH">
//   Copyright © RzR. All rights reserved.
//  </copyright>
// 
//  <summary>
//  </summary>
// ***********************************************************************

#region U S A G E S

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using TryToExecute.Extensions;
using TryToExecute.Models;
using TryToExecute.Models.Internal;

#endregion

namespace TryToExecute.Builder
{
    /// -------------------------------------------------------------------------------------------------
    /// <summary>
    ///     Sync fluent builder for try/catch/finally flows.
    /// </summary>
    /// <typeparam name="T">Generic type parameter.</typeparam>
    /// <seealso cref="T:TryToExecute.Builder.TryBuilderBase" />
    /// =================================================================================================
    public class TryBuilderSync<T> : TryBuilderBase
    {
        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     (Immutable) the try block with token.
        /// </summary>
        /// =================================================================================================
        private readonly Func<CancellationToken, T> _tryBlockWithToken;

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     (Immutable) the cancellation handlers, in registration order.
        /// </summary>
        /// =================================================================================================
        private readonly IList<Action<OperationCanceledException>> _cancellationHandlers = new List<Action<OperationCanceledException>>();

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The message of the compile-time guard against asynchronous cancellation handlers.
        /// </summary>
        /// =================================================================================================
        private const string AsyncHandlerNotSupportedMessage =
            "Asynchronous cancellation handlers are not supported on the synchronous builder (they would run as async void). " +
            "Use TryBuilder.Do(async ...) and TryBuilderAsync<T>.CatchCancellation instead.";

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The fallback synchronize.
        /// </summary>
        /// =================================================================================================
        private Func<T> _fallbackSync;

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The fallback synchronize with token.
        /// </summary>
        /// =================================================================================================
        private Func<CancellationToken, T> _fallbackSyncWithToken;

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Initializes a new instance of the <see cref="TryBuilderSync{T}" /> class.
        /// </summary>
        /// <param name="tryBlock">The try block.</param>
        /// =================================================================================================
        public TryBuilderSync(Func<T> tryBlock) : this(_ => tryBlock(), CancellationToken.None) { }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Initializes a new instance of the <see cref="TryBuilderSync{T}" /> class.
        /// </summary>
        /// <param name="tryBlockWithToken">The try block with token.</param>
        /// <param name="cancellationToken">
        ///     (Optional) A token that allows processing to be cancelled.
        /// </param>
        /// =================================================================================================
        public TryBuilderSync(Func<CancellationToken, T> tryBlockWithToken, CancellationToken cancellationToken = default)
        {
            if (tryBlockWithToken.IsNull())
                tryBlockWithToken.ThrowIfArgNull(nameof(tryBlockWithToken));

            _tryBlockWithToken = tryBlockWithToken;
            BaseCancellationToken = cancellationToken;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Catches the given handler (Exception catch handler).
        /// </summary>
        /// <typeparam name="TException">Type of the exception.</typeparam>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Catch<TException>(Action<TException> handler)
            where TException : Exception
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            BaseCatchHandlers.Add(new ExceptionHandler(typeof(TException), ex =>
            {
                handler((TException)ex);

                return Task.FromResult<object>(null);
            }));

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Catches the given handler (Exception catch handler).
        /// </summary>
        /// <typeparam name="TException">Type of the exception.</typeparam>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Catch<TException>(Action<TException, CancellationToken> handler)
            where TException : Exception
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            BaseCatchHandlers.Add(new ExceptionHandler(typeof(TException), ex =>
            {
                handler((TException)ex, BaseCancellationToken);

                return Task.FromResult<object>(null);
            }));

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Opts in to handling <see cref="OperationCanceledException"/> (including
        ///     <see cref="TaskCanceledException"/>) raised by the try block: the handler runs and
        ///     <see cref="Execute"/> returns a failed result with
        ///     <see cref="TryResult{T}.IsCanceled"/> set instead of throwing.
        /// </summary>
        /// <remarks>
        ///     Limitations:
        ///     <list type="bullet">
        ///         <item><description>Covers only the try block and the retry policy around it.</description></item>
        ///         <item><description>An <see cref="OperationCanceledException"/> thrown from a <c>Catch</c> or <c>Fallback</c> handler still propagates.</description></item>
        ///         <item><description><c>Fallback</c> is not run on cancellation; <c>Finally</c> blocks still run, after the cancellation handlers.</description></item>
        ///         <item><description>An <see cref="AggregateException"/> wrapping a cancellation is not unwrapped and follows the regular failure path.</description></item>
        ///         <item><description>Handlers run in registration order; an exception thrown by a handler propagates and stops later handlers.</description></item>
        ///         <item><description>Configure the builder before calling <see cref="Execute"/>: it is not thread-safe, and a handler registered during execution does not run in that execution.</description></item>
        ///         <item><description>If cancellation happens during a retry backoff, the result carries the cancellation exception, not the earlier transient failure; log it in <c>OnRetry</c> if needed.</description></item>
        ///         <item><description>Handlers must be synchronous: an <c>async</c> lambda is rejected at compile time; use <c>TryBuilderAsync&lt;T&gt;</c> for asynchronous handlers.</description></item>
        ///     </list>
        ///     Always branch on <see cref="TryResult{T}.IsCanceled"/> or <see cref="TryResult{T}.Succeeded"/>
        ///     before doing further side-effecting work: the handler may write a response or log, but a
        ///     <c>return</c> inside the handler does not leave the calling method.
        ///     A lambda that only throws (for example <c>ex =&gt; throw ...</c> or
        ///     <c>(ex, ct) =&gt; throw ...</c>) binds to the rejected asynchronous overload and fails with
        ///     CS0619; cast it to <see cref="Action{T}"/> of <see cref="OperationCanceledException"/>
        ///     (or the two-parameter <c>Action</c>) or use a typed variable.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> CatchCancellation(Action<OperationCanceledException> handler)
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(handler);

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Opts in to handling cancellation; the handler also receives the token passed to
        ///     <c>Do</c> (<see cref="CancellationToken.None"/> when none was passed).
        /// </summary>
        /// <remarks>
        ///     See <see cref="CatchCancellation(Action{OperationCanceledException})"/> for the
        ///     limitations. The token is usually already cancelled when the handler runs: do not pass
        ///     it to cleanup or response I/O (use <see cref="CancellationToken.None"/> or a fresh
        ///     timeout token), or the handler's own <see cref="OperationCanceledException"/> will
        ///     propagate.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> CatchCancellation(Action<OperationCanceledException, CancellationToken> handler)
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(ex => handler(ex, BaseCancellationToken));

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Compile-time guard: asynchronous cancellation handlers are not supported on the
        ///     synchronous builder. Using this overload is a compile error.
        /// </summary>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     Never returns.
        /// </returns>
        /// =================================================================================================
        [Obsolete(AsyncHandlerNotSupportedMessage, true)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public TryBuilderSync<T> CatchCancellation(Func<OperationCanceledException, Task> handler)
            => throw new NotSupportedException(AsyncHandlerNotSupportedMessage);

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Compile-time guard: asynchronous cancellation handlers with a token are not supported
        ///     on the synchronous builder. Using this overload is a compile error.
        /// </summary>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     Never returns.
        /// </returns>
        /// =================================================================================================
        [Obsolete(AsyncHandlerNotSupportedMessage, true)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public TryBuilderSync<T> CatchCancellation(Func<OperationCanceledException, CancellationToken, Task> handler)
            => throw new NotSupportedException(AsyncHandlerNotSupportedMessage);

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The final execution function (in the finally block).
        /// </summary>
        /// <param name="finallyBlock">The finally block.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Finally(Action finallyBlock)
        {
            if (finallyBlock.IsNull())
                finallyBlock.ThrowIfArgNull(nameof(finallyBlock));

            BaseFinallyActionWithTokenHandlers.Add(_ => finallyBlock());

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The final execution function (in the finally block).
        /// </summary>
        /// <param name="finallyBlock">The finally block.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Finally(Action<CancellationToken> finallyBlock)
        {
            if (finallyBlock.IsNull())
                finallyBlock.ThrowIfArgNull(nameof(finallyBlock));

            BaseFinallyActionWithTokenHandlers.Add(finallyBlock);

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The retry execute function policy.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Retry(TryRetryPolicy policy)
        {
            if (policy.IsNull())
                policy.ThrowIfArgNull(nameof(policy));

            BaseRetryPolicy = policy;
            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The retry execute function option.
        /// </summary>
        /// <param name="options">Options for controlling the operation.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Retry(TryRetryOptions options)
        {
            if (options.IsNull())
                options.ThrowIfArgNull(nameof(options));

            BaseRetryPolicy = new TryRetryPolicy(options);

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The fallback execute function.
        /// </summary>
        /// <param name="fallback">The fallback.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Fallback(Func<T> fallback)
        {
            if (fallback.IsNull())
                fallback.ThrowIfArgNull(nameof(fallback));

            _fallbackSync = fallback;

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     The fallback execute function with the given token.
        /// </summary>
        /// <param name="fallbackWithToken">The fallback with token.</param>
        /// <returns>
        ///     A TryBuilderSync&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryBuilderSync<T> Fallback(Func<CancellationToken, T> fallbackWithToken)
        {
            if (fallbackWithToken.IsNull())
                fallbackWithToken.ThrowIfArgNull(nameof(fallbackWithToken));

            _fallbackSyncWithToken = fallbackWithToken;

            return this;
        }

        /// -------------------------------------------------------------------------------------------------
        /// <summary>
        ///     Execute the given flow.
        /// </summary>
        /// <returns>
        ///     A TryResult&lt;T&gt;
        /// </returns>
        /// =================================================================================================
        public TryResult<T> Execute()
        {
            try
            {
                var resultValue = BaseRetryPolicy.IsNotNull()
                    ? BaseRetryPolicy.Execute(() => _tryBlockWithToken(BaseCancellationToken), BaseCancellationToken)
                    : _tryBlockWithToken(BaseCancellationToken);

                return TryResult<T>.FromValue(resultValue);
            }
            catch (OperationCanceledException operationCanceled) when (_cancellationHandlers.Count > 0)
            {
                var handlerCount = _cancellationHandlers.Count;

                for (var i = 0; i < handlerCount; i++)
                    _cancellationHandlers[i](operationCanceled);

                return TryResult<T>.FromException(operationCanceled);
            }
            catch (Exception ex) when (ex.IsTypeOfOperationCancel().IsFalse())
            {
                foreach (var handler in BaseCatchHandlers)
                {
                    if (handler.Matches(ex).IsTrue())
                    {
                        handler.Handler(ex);
                        break;
                    }
                }

                try
                {
                    if (_fallbackSyncWithToken.IsNotNull())
                    {
                        var fallback = _fallbackSyncWithToken(BaseCancellationToken);

                        return TryResult<T>.FromValue(fallback);
                    }

                    if (_fallbackSync.IsNotNull())
                    {
                        var fallback = _fallbackSync();

                        return TryResult<T>.FromValue(fallback);
                    }
                }
                catch (Exception fallbackException) when (fallbackException.IsTypeOfOperationCancel().IsFalse())
                {
                    /*
                     *  If fallback throws,
                     *  Treat fallback exception as the result exception!
                     *  (original ex is lost unless you wrap)
                     */
                    return TryResult<T>.FromException(fallbackException);
                }

                return TryResult<T>.FromException(ex);
            }
            finally /*Finally handlers are executed in LIFO order (last added runs first)*/
            {
                if (BaseFinallyActionWithTokenHandlers.Count > 0)
                {
                    for (var i = BaseFinallyActionWithTokenHandlers.Count - 1; i >= 0; i--)
                    {
                        var finallyAction = BaseFinallyActionWithTokenHandlers[i];
                        try
                        {
                            finallyAction(BaseCancellationToken);
                        }
                        catch
                        {
                            /*
                             * ignored
                             * swallow and continue to next finally handler
                             */
                        }
                    }
                }
            }
        }
    }
}