// ***********************************************************************
//  Assembly         : RzR.Shared.Extensions.TryToExecute
//  Author           : RzR
//  Created On       : 2025-11-17 00:11
// 
//  Last Modified By : RzR
//  Last Modified On : 2025-11-17 16:36
// ***********************************************************************
//  <copyright file="TryBuilderAsync.cs" company="RzR SOFT & TECH">
//   Copyright © RzR. All rights reserved.
//  </copyright>
// 
//  <summary>
//  </summary>
// ***********************************************************************

#region U S A G E S

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using TryToExecute.Extensions;
using TryToExecute.Models;
using TryToExecute.Models.Internal;

#endregion

namespace TryToExecute.Builder
{
    /// <summary>
    ///     A try builder asynchronous. This class cannot be inherited.
    /// </summary>
    /// <typeparam name="T">Generic type parameter.</typeparam>
    /// <seealso cref="T:TryToExecute.Builder.TryBuilderBase"/>
    public class TryBuilderAsync<T> : TryBuilderBase
    {
        /// <summary>
        ///     (Immutable) the try block with token.
        /// </summary>
        private readonly Func<CancellationToken, Task<T>> _tryBlockWithToken;

        /// <summary>
        ///     (Immutable) the cancellation handlers, in registration order.
        /// </summary>
        private readonly IList<Func<OperationCanceledException, Task>> _cancellationHandlers = new List<Func<OperationCanceledException, Task>>();

        /// <summary>
        ///     The fallback asynchronous.
        /// </summary>
        private Func<Task<T>> _fallbackAsync;

        /// <summary>
        ///     The fallback asynchronous with token.
        /// </summary>
        private Func<CancellationToken, Task<T>> _fallbackAsyncWithToken;

        /// <summary>
        ///     The fallback synchronize.
        /// </summary>
        private Func<T> _fallbackSync;

        /// <summary>
        ///     Initializes a new instance of the <see cref="TryBuilderAsync{T}"/> class.
        /// </summary>
        /// <param name="tryBlock">The try block.</param>
        public TryBuilderAsync(Func<Task<T>> tryBlock) : this(_ => tryBlock(), CancellationToken.None) { }

        /// <summary>
        ///     Initializes a new instance of the <see cref="TryBuilderAsync{T}"/> class.
        /// </summary>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when one or more required arguments are null.
        /// </exception>
        /// <param name="tryBlockWithToken">(Immutable) the try block with token.</param>
        /// <param name="cancellationToken">
        ///     (Optional) A token that allows processing to be cancelled.
        /// </param>
        public TryBuilderAsync(Func<CancellationToken, Task<T>> tryBlockWithToken, CancellationToken cancellationToken = default)
        {
            if (tryBlockWithToken.IsNull())
                tryBlockWithToken.ThrowIfArgNull(nameof(tryBlockWithToken));

            _tryBlockWithToken = tryBlockWithToken;
            BaseCancellationToken = cancellationToken;
        }

        /// <summary>
        ///     Catches the given handler (Exception catch handler).
        /// </summary>
        /// <typeparam name="TException">Type of the exception.</typeparam>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Catch<TException>(Func<TException, Task> handler) 
            where TException : Exception
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            BaseCatchHandlers.Add(new ExceptionHandler(typeof(TException), ex => handler((TException)ex)));

            return this;
        }

        /// <summary>
        ///     Catches the given handler (Exception catch handler).
        /// </summary>
        /// <typeparam name="TException">Type of the exception.</typeparam>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Catch<TException>(Func<TException, CancellationToken, Task> handler) 
            where TException : Exception
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            BaseCatchHandlers.Add(new ExceptionHandler(typeof(TException), ex => handler((TException)ex, BaseCancellationToken)));

            return this;
        }

        /// <summary>
        ///     Catches the given handler (Exception catch handler).
        /// </summary>
        /// <typeparam name="TException">Type of the exception.</typeparam>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Catch<TException>(Action<TException> handler) 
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

        /// <summary>
        ///     Opts in to handling <see cref="OperationCanceledException"/> (including
        ///     <see cref="TaskCanceledException"/>) raised by the try block, the retry policy around it or
        ///     <c>Fallback</c> (including an <see cref="AggregateException"/> made only of cancellations):
        ///     the handler runs and <see cref="ExecuteAsync"/> returns a failed result with
        ///     <see cref="TryResult{T}.IsCanceled"/> set instead of throwing.
        /// </summary>
        /// <remarks>
        ///     Limitations:
        ///     <list type="bullet">
        ///         <item><description>Covers the try block, the retry policy around it and <c>Fallback</c>.</description></item>
        ///         <item><description>An <see cref="OperationCanceledException"/> (or an <see cref="AggregateException"/> of cancellations) thrown from a <c>Catch</c> handler still propagates unchanged.</description></item>
        ///         <item><description>When the try block is cancelled, <c>Fallback</c> is not run; <c>Finally</c> blocks still run, after the cancellation handlers.</description></item>
        ///         <item><description>When the cancellation comes from <c>Fallback</c>, the matching <c>Catch</c> handler has already run with the original failure, but only if one matched it, and that failure is not in the result. When combining <c>Fallback</c> with <c>CatchCancellation</c>, register a catch-all <c>Catch&lt;Exception&gt;</c> (or log) so the original failure is observed.</description></item>
        ///         <item><description>An <see cref="AggregateException"/> that, once flattened, is non-empty and contains only cancellations is unwrapped to its first inner cancellation after flattening, which is then handled like a direct cancellation and is not retried; the other cancellations in the aggregate are not in the result. A mixed or empty aggregate is not unwrapped and follows the regular failure path.</description></item>
        ///         <item><description>Handlers run in registration order; an exception thrown by a handler propagates and stops later handlers.</description></item>
        ///         <item><description>Configure the builder before calling <see cref="ExecuteAsync"/>: it is not thread-safe, and registering handlers while the builder is executing is not supported, and its effect is unspecified.</description></item>
        ///         <item><description>If cancellation happens during a retry backoff, the result carries the cancellation exception, not the earlier transient failure; log it in <c>OnRetry</c> if needed.</description></item>
        ///     </list>
        ///     Always branch on <see cref="TryResult{T}.IsCanceled"/> or <see cref="TryResult{T}.Succeeded"/>
        ///     before doing further side-effecting work: the handler may write a response or log, but a
        ///     <c>return</c> inside the handler does not leave the calling method.
        ///     A lambda that only throws binds to the <see cref="Task"/>-returning overload; no cast is
        ///     needed, and it behaves the same as the synchronous one.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> CatchCancellation(Func<OperationCanceledException, Task> handler)
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(handler);

            return this;
        }

        /// <summary>
        ///     Opts in to handling cancellation; the handler also receives the token passed to
        ///     <c>Do</c> (<see cref="CancellationToken.None"/> when none was passed).
        /// </summary>
        /// <remarks>
        ///     See <see cref="CatchCancellation(Func{OperationCanceledException, Task})"/> for the
        ///     limitations. The token is usually already cancelled when the handler runs: do not pass it
        ///     to cleanup or response I/O (use <see cref="CancellationToken.None"/> or a fresh timeout
        ///     token), or the handler's own <see cref="OperationCanceledException"/> will propagate.
        /// 
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> CatchCancellation(Func<OperationCanceledException, CancellationToken, Task> handler)
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(ex => handler(ex, BaseCancellationToken));

            return this;
        }

        /// <summary>
        ///     Opts in to handling cancellation with a synchronous handler.
        /// </summary>
        /// <remarks>
        ///     See <see cref="CatchCancellation(Func{OperationCanceledException, Task})"/> for the
        ///     limitations.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> CatchCancellation(Action<OperationCanceledException> handler)
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(ex =>
            {
                handler(ex);

                return Task.FromResult<object>(null);
            });

            return this;
        }

        /// <summary>
        ///     The final execution function (in the finally block).
        /// </summary>
        /// <param name="finallyBlock">The finally block.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Finally(Func<Task> finallyBlock)
        {
            if (finallyBlock.IsNull())
                finallyBlock.ThrowIfArgNull(nameof(finallyBlock));

            BaseFinallyFunctionWithTokenHandlers.Add(_ => finallyBlock());

            return this;
        }

        /// <summary>
        ///     The final execution function (in the finally block).
        /// </summary>
        /// <param name="finallyBlock">The finally block.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Finally(Func<CancellationToken, Task> finallyBlock)
        {
            if (finallyBlock.IsNull())
                finallyBlock.ThrowIfArgNull(nameof(finallyBlock));

            BaseFinallyFunctionWithTokenHandlers.Add(finallyBlock);

            return this;
        }

        /// <summary>
        ///     The final execution function (in the finally block).
        /// </summary>
        /// <param name="finallyBlock">The finally block.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Finally(Action finallyBlock)
        {
            if (finallyBlock.IsNull())
                finallyBlock.ThrowIfArgNull(nameof(finallyBlock));

            BaseFinallyFunctionWithTokenHandlers.Add(_ =>
            {
                finallyBlock();

                return Task.FromResult<object>(null);
            });

            return this;
        }

        /// <summary>
        ///     The retry execute function policy.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Retry(TryRetryPolicy policy)
        {
            if (policy.IsNull())
                policy.ThrowIfArgNull(nameof(policy));

            BaseRetryPolicy = policy;

            return this;
        }

        /// <summary>
        ///     The retry execute function options.
        /// </summary>
        /// <param name="options">Options for controlling the operation.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Retry(TryRetryOptions options)
        {
            if (options.IsNull())
                options.ThrowIfArgNull(nameof(options));

            BaseRetryPolicy = new TryRetryPolicy(options);

            return this;
        }

        /// <summary>
        ///     The fallback execute function.
        /// </summary>
        /// <param name="fallback">The fallback.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Fallback(Func<T> fallback)
        {
            if (fallback.IsNull())
                fallback.ThrowIfArgNull(nameof(fallback));

            _fallbackSync = fallback;

            return this;
        }

        /// <summary>
        ///     The fallback execute function.
        /// </summary>
        /// <param name="fallbackAsync">The fallback asynchronous.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Fallback(Func<Task<T>> fallbackAsync)
        {
            if (fallbackAsync.IsNull())
                fallbackAsync.ThrowIfArgNull(nameof(fallbackAsync));

            _fallbackAsync = fallbackAsync;

            return this;
        }

        /// <summary>
        ///     The fallback execute function.
        /// </summary>
        /// <param name="fallbackAsyncWithToken">The fallback asynchronous with token.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> Fallback(Func<CancellationToken, Task<T>> fallbackAsyncWithToken)
        {
            if (fallbackAsyncWithToken.IsNull())
                fallbackAsyncWithToken.ThrowIfArgNull(nameof(fallbackAsyncWithToken));

            _fallbackAsyncWithToken = fallbackAsyncWithToken;

            return this;
        }

        /// <summary>
        ///     Execute the given flow asynchronous.
        /// </summary>
        /// <returns>
        ///     The execution result, task TryResult&lt;T&gt;.
        /// </returns>
        public async Task<TryResult<T>> ExecuteAsync()
        {
            var cancellationOptIn = _cancellationHandlers.Count > 0;
            var tryBlock = cancellationOptIn
                ? SurfaceCancellationAsync
                : _tryBlockWithToken;

            try
            {
                var value = BaseRetryPolicy.IsNotNull()
                    ? await BaseRetryPolicy.ExecuteAsync(tryBlock, BaseCancellationToken)
                    : await tryBlock(BaseCancellationToken);

                return TryResult<T>.FromValue(value);
            }
            catch (OperationCanceledException operationCanceled) when (_cancellationHandlers.Count > 0)
            {
                await HandleCancellationAsync(operationCanceled);

                return TryResult<T>.FromException(operationCanceled);
            }
            catch (Exception ex) when (ex.IsTypeOfOperationCancel().IsFalse())
            {
                foreach (var exceptionHandler in BaseCatchHandlers)
                {
                    if (exceptionHandler.Matches(ex).IsTrue())
                    {
                        await exceptionHandler.Handler(ex);
                        break;
                    }
                }

                try
                {
                    if (_fallbackAsyncWithToken.IsNotNull())
                    {
                        var fallback = await _fallbackAsyncWithToken(BaseCancellationToken);

                        return TryResult<T>.FromValue(fallback);
                    }

                    if (_fallbackAsync.IsNotNull())
                    {
                        var fallback = await _fallbackAsync();

                        return TryResult<T>.FromValue(fallback);
                    }

                    if (_fallbackSync.IsNotNull())
                    {
                        var fallback = _fallbackSync();

                        return TryResult<T>.FromValue(fallback);
                    }
                }
                catch (Exception fallbackFailure) when (cancellationOptIn && fallbackFailure.TryGetCancellation(out var fallbackCanceled))
                {
                    await HandleCancellationAsync(fallbackCanceled);

                    return TryResult<T>.FromException(fallbackCanceled);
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
            finally/*Finally handlers are executed in LIFO order (last added runs first)*/
            {
                if (BaseFinallyFunctionWithTokenHandlers.Count > 0)
                {
                    for (var i = BaseFinallyFunctionWithTokenHandlers.Count - 1; i >= 0; i--)
                    {
                        var handler = BaseFinallyFunctionWithTokenHandlers[i];
                        try
                        {
                            await handler(BaseCancellationToken);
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

        /// <summary>
        ///     Runs every registered cancellation handler, in registration order, with the given
        ///     cancellation. Handlers registered while this method runs are not run.
        /// </summary>
        /// <param name="canceled">The cancellation to hand to the handlers.</param>
        /// <returns>
        ///     A task that completes when all handlers have run.
        /// </returns>
        private async Task HandleCancellationAsync(OperationCanceledException canceled)
        {
            var handlerCount = _cancellationHandlers.Count;

            for (var i = 0; i < handlerCount; i++)
                await _cancellationHandlers[i](canceled);
        }

        /// <summary>
        ///     Runs the try block and surfaces an <see cref="AggregateException"/> that contains only
        ///     cancellations as its first inner cancellation, keeping the original stack trace.
        /// </summary>
        /// <exception cref="AggregateException">
        ///     Thrown when an Aggregate error condition occurs.
        /// </exception>
        /// <param name="cancellationToken">A token that allows processing to be cancelled.</param>
        /// <returns>
        ///     The try block result.
        /// </returns>
        private async Task<T> SurfaceCancellationAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await _tryBlockWithToken(cancellationToken);
            }
            catch (AggregateException aggregate) when (aggregate.TryGetCancellation(out var canceled))
            {
                ExceptionDispatchInfo.Capture(canceled).Throw();

                throw;
            }
        }
    }
}