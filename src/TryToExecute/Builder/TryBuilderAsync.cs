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
using System.Threading;
using System.Threading.Tasks;
using TryToExecute.Builder.Internal;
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
        private readonly List<ExceptionHandler> _cancellationHandlers = new List<ExceptionHandler>();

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
        /// <remarks>
        ///     <para>
        ///         Handlers are tried in the order they were registered, and a handler for a base type also
        ///         catches derived types. Only the first match runs, so register specific types first.
        ///     </para>
        ///     <para>
        ///         A <c>Catch</c> handler, even <c>Catch&lt;Exception&gt;</c>, never runs for an
        ///         <see cref="OperationCanceledException"/>; use <c>CatchCancellation</c> for that. Unless a
        ///         registered <c>CatchCancellation</c> handler matches the cancellation (untyped handlers match
        ///         all), an <see cref="AggregateException"/> made only of cancellations is not an
        ///         <see cref="OperationCanceledException"/> and does reach <c>Catch</c>.
        ///     </para>
        ///     <para>
        ///         If a handler throws, that exception propagates out of <c>Execute</c>/<c>ExecuteAsync</c>;
        ///         <c>Fallback</c> does not run and the <c>Finally</c> blocks still run.
        ///     </para>
        /// </remarks>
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
        /// <remarks>
        ///     <para>
        ///         Handlers are tried in the order they were registered, and a handler for a base type also
        ///         catches derived types. Only the first match runs, so register specific types first.
        ///     </para>
        ///     <para>
        ///         A <c>Catch</c> handler, even <c>Catch&lt;Exception&gt;</c>, never runs for an
        ///         <see cref="OperationCanceledException"/>; use <c>CatchCancellation</c> for that. Unless a
        ///         registered <c>CatchCancellation</c> handler matches the cancellation (untyped handlers match
        ///         all), an <see cref="AggregateException"/> made only of cancellations is not an
        ///         <see cref="OperationCanceledException"/> and does reach <c>Catch</c>.
        ///     </para>
        ///     <para>
        ///         If a handler throws, that exception propagates out of <c>Execute</c>/<c>ExecuteAsync</c>;
        ///         <c>Fallback</c> does not run and the <c>Finally</c> blocks still run.
        ///     </para>
        /// </remarks>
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
        /// <remarks>
        ///     <para>
        ///         Handlers are tried in the order they were registered, and a handler for a base type also
        ///         catches derived types. Only the first match runs, so register specific types first.
        ///     </para>
        ///     <para>
        ///         A <c>Catch</c> handler, even <c>Catch&lt;Exception&gt;</c>, never runs for an
        ///         <see cref="OperationCanceledException"/>; use <c>CatchCancellation</c> for that. Unless a
        ///         registered <c>CatchCancellation</c> handler matches the cancellation (untyped handlers match
        ///         all), an <see cref="AggregateException"/> made only of cancellations is not an
        ///         <see cref="OperationCanceledException"/> and does reach <c>Catch</c>.
        ///     </para>
        ///     <para>
        ///         If a handler throws, that exception propagates out of <c>Execute</c>/<c>ExecuteAsync</c>;
        ///         <c>Fallback</c> does not run and the <c>Finally</c> blocks still run.
        ///     </para>
        ///     <para>
        ///         An <c>async void</c> method passed by name binds to this overload and is not awaited: an
        ///         exception it throws is not observed and can crash the process. Pass a
        ///         <see cref="Task"/>-returning method so the
        ///         <see cref="Catch{TException}(Func{TException, Task})"/> overload is used.
        ///     </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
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
        ///     Notes:
        ///     <list type="bullet">
        ///         <item><description>Covers the try block, the retry policy around it (including a cancellation, or an <see cref="AggregateException"/> made only of cancellations, thrown by its <c>ShouldRetryOn</c> or <c>RandomProvider</c> callback) and <c>Fallback</c>.</description></item>
        ///         <item><description>An <see cref="OperationCanceledException"/> (or an <see cref="AggregateException"/> of cancellations) thrown from a <c>Catch</c> handler still propagates unchanged.</description></item>
        ///         <item><description>When the try block is cancelled, <c>Fallback</c> is not run; <c>Finally</c> blocks still run, after the cancellation handlers.</description></item>
        ///         <item><description>When the cancellation comes from <c>Fallback</c>, the matching <c>Catch</c> handler has already run with the original failure, but only if one matched it; the failure that triggered <c>Fallback</c> is in <see cref="TryResult{T}.OriginalException"/>.</description></item>
        ///         <item><description>An <see cref="AggregateException"/> that, once flattened, is non-empty and contains only cancellations is matched by its first inner cancellation after flattening (the other inner cancellations are not considered) and is unwrapped to it when a registered <c>CatchCancellation</c> handler matches that cancellation (untyped handlers match all); it is then handled like a direct cancellation and is not retried, and the other cancellations in the aggregate are not in the result. If no registered handler matches it, the aggregate is processed as if <c>CatchCancellation</c> were not registered. A mixed or empty aggregate is not unwrapped and follows the regular failure path.</description></item>
        ///         <item><description>Only the handlers that match the cancellation run (untyped handlers match all), in registration order; an exception thrown by a handler propagates and stops later handlers.</description></item>
        ///         <item><description>Configure the builder before calling <see cref="ExecuteAsync"/>: it is not thread-safe, and registering handlers while the builder is executing is not supported, and its effect is unspecified.</description></item>
        ///         <item><description>If the cancellation comes from the retry policy (its token check before an attempt, its wait between attempts, or its <c>ShouldRetryOn</c> or <c>RandomProvider</c> callback), <see cref="TryResult{T}.Exception"/> is the cancellation and <see cref="TryResult{T}.OriginalException"/> is the most recent failure the try block threw before it, or null when there was none.</description></item>
        ///     </list>
        ///     Always branch on <see cref="TryResult{T}.IsCanceled"/> or <see cref="TryResult{T}.Succeeded"/>
        ///     before doing further side-effecting work: the handler may write a response or log, but a
        ///     <c>return</c> inside the handler does not leave the calling method.
        ///     A lambda that only throws binds to the <see cref="Task"/>-returning overload; no cast is
        ///     needed, and it behaves the same as the synchronous one.
        ///     A handler that returns a null <see cref="Task"/> makes <see cref="ExecuteAsync"/> throw
        ///     <see cref="InvalidOperationException"/>.
        ///     A cancellation handler cannot supply a value: the result's <see cref="TryResult{T}.Value"/> is
        ///     <c>default</c>; to return a replacement value, check the result after <see cref="ExecuteAsync"/>
        ///     and return your own value.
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

            _cancellationHandlers.Add(new ExceptionHandler(typeof(OperationCanceledException), ex => HandlerTasks.NotNull(handler((OperationCanceledException)ex))));

            return this;
        }

        /// <summary>
        ///     Opts in to handling cancellation; the handler also receives the token passed to
        ///     <c>Do</c> (<see cref="CancellationToken.None"/> when none was passed).
        /// </summary>
        /// <remarks>
        ///     See <see cref="CatchCancellation(Func{OperationCanceledException, Task})"/> for
        ///     details. The token is usually already cancelled when the handler runs: do not pass it
        ///     to cleanup or response I/O (use <see cref="CancellationToken.None"/> or a fresh timeout
        ///     token), or the handler's own <see cref="OperationCanceledException"/> will propagate.
        ///     A handler that returns a null <see cref="Task"/> makes <see cref="ExecuteAsync"/> throw
        ///     <see cref="InvalidOperationException"/>.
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

            _cancellationHandlers.Add(new ExceptionHandler(typeof(OperationCanceledException), ex => HandlerTasks.NotNull(handler((OperationCanceledException)ex, BaseCancellationToken))));

            return this;
        }

        /// <summary>
        ///     Opts in to handling cancellation with a synchronous handler.
        /// </summary>
        /// <remarks>
        ///     See <see cref="CatchCancellation(Func{OperationCanceledException, Task})"/> for
        ///     details. An <c>async void</c> method passed by name binds to this overload and is not
        ///     awaited: an exception it throws is not observed and can crash the process. Pass a
        ///     <see cref="Task"/>-returning method so the
        ///     <see cref="CatchCancellation(Func{OperationCanceledException, Task})"/> overload is used.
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

            _cancellationHandlers.Add(new ExceptionHandler(typeof(OperationCanceledException), ex =>
            {
                handler((OperationCanceledException)ex);

                return Task.FromResult<object>(null);
            }));

            return this;
        }

        /// <summary>
        ///     Opts in to handling cancellations of type <typeparamref name="TException"/> raised by the try
        ///     block, the retry policy around it or <c>Fallback</c>: the handler runs and
        ///     <see cref="ExecuteAsync"/> returns a failed result with <see cref="TryResult{T}.IsCanceled"/> set
        ///     instead of throwing.
        /// </summary>
        /// <typeparam name="TException">
        ///     The cancellation type to handle: <see cref="OperationCanceledException"/> or a subclass such as
        ///     <see cref="TaskCanceledException"/>.
        /// </typeparam>
        /// <remarks>
        ///     The handler runs only when the cancellation is a <typeparamref name="TException"/>. If no
        ///     registered handler matches, the cancellation is processed as if <c>CatchCancellation</c> were not
        ///     registered. See <see cref="CatchCancellation(Func{OperationCanceledException, Task})"/> for
        ///     details.
        ///     A cancellation raised by <see cref="CancellationToken.ThrowIfCancellationRequested"/>, including
        ///     the retry's check before each attempt, is a plain <see cref="OperationCanceledException"/>;
        ///     <c>Task.Delay</c> (also the retry's wait between attempts), <c>HttpClient</c> and awaiting a
        ///     canceled <see cref="Task"/> throw <see cref="TaskCanceledException"/>.
        ///     A handler that returns a null <see cref="Task"/> makes <see cref="ExecuteAsync"/> throw
        ///     <see cref="InvalidOperationException"/>.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> CatchCancellation<TException>(Func<TException, Task> handler)
            where TException : OperationCanceledException
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(new ExceptionHandler(typeof(TException), ex => HandlerTasks.NotNull(handler((TException)ex))));

            return this;
        }

        /// <summary>
        ///     Opts in to handling cancellations of type <typeparamref name="TException"/>; the handler also
        ///     receives the token passed to <c>Do</c> (<see cref="CancellationToken.None"/> when none was
        ///     passed).
        /// </summary>
        /// <typeparam name="TException">
        ///     The cancellation type to handle: <see cref="OperationCanceledException"/> or a subclass such as
        ///     <see cref="TaskCanceledException"/>.
        /// </typeparam>
        /// <remarks>
        ///     The handler runs only when the cancellation is a <typeparamref name="TException"/>. If no
        ///     registered handler matches, the cancellation is processed as if <c>CatchCancellation</c> were not
        ///     registered. See <see cref="CatchCancellation{TException}(Func{TException, Task})"/> for the
        ///     cancellation types and
        ///     <see cref="CatchCancellation(Func{OperationCanceledException, CancellationToken, Task})"/> for the
        ///     token.
        ///     A handler that returns a null <see cref="Task"/> makes <see cref="ExecuteAsync"/> throw
        ///     <see cref="InvalidOperationException"/>.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> CatchCancellation<TException>(Func<TException, CancellationToken, Task> handler)
            where TException : OperationCanceledException
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(new ExceptionHandler(typeof(TException), ex => HandlerTasks.NotNull(handler((TException)ex, BaseCancellationToken))));

            return this;
        }

        /// <summary>
        ///     Opts in to handling cancellations of type <typeparamref name="TException"/> with a synchronous
        ///     handler.
        /// </summary>
        /// <typeparam name="TException">
        ///     The cancellation type to handle: <see cref="OperationCanceledException"/> or a subclass such as
        ///     <see cref="TaskCanceledException"/>.
        /// </typeparam>
        /// <remarks>
        ///     The handler runs only when the cancellation is a <typeparamref name="TException"/>. If no
        ///     registered handler matches, the cancellation is processed as if <c>CatchCancellation</c> were not
        ///     registered. See <see cref="CatchCancellation{TException}(Func{TException, Task})"/> for the
        ///     cancellation types.
        ///     An <c>async void</c> method passed by name binds to this overload and is not awaited: an
        ///     exception it throws is not observed and can crash the process; pass a <see cref="Task"/>-returning
        ///     method instead.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="handler"/> is null.
        /// </exception>
        /// <param name="handler">The handler.</param>
        /// <returns>
        ///     A TryBuilderAsync&lt;T&gt;
        /// </returns>
        public TryBuilderAsync<T> CatchCancellation<TException>(Action<TException> handler)
            where TException : OperationCanceledException
        {
            if (handler.IsNull())
                handler.ThrowIfArgNull(nameof(handler));

            _cancellationHandlers.Add(new ExceptionHandler(typeof(TException), ex =>
            {
                handler((TException)ex);

                return Task.FromResult<object>(null);
            }));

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
        /// <remarks>
        ///     After a cancellation the token is usually already canceled, so do not pass it to cleanup I/O
        ///     (use <see cref="CancellationToken.None"/> or a fresh token); an exception thrown in <c>Finally</c>
        ///     is swallowed.
        /// </remarks>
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
        /// <remarks>
        ///     The token passed to <c>Do</c> is checked before each attempt and cancels the wait between
        ///     attempts. An <see cref="OperationCanceledException"/> is never retried: it ends the retry and is
        ///     handled like any other cancellation (rethrown, or turned into a result by <c>CatchCancellation</c>).
        /// </remarks>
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
        /// <remarks>
        ///     The token passed to <c>Do</c> is checked before each attempt and cancels the wait between
        ///     attempts. An <see cref="OperationCanceledException"/> is never retried: it ends the retry and is
        ///     handled like any other cancellation (rethrown, or turned into a result by <c>CatchCancellation</c>).
        /// </remarks>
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
        /// <remarks>
        ///     When <c>Fallback</c> returns a value, the result succeeds and both <see cref="TryResult{T}.Exception"/>
        ///     and <see cref="TryResult{T}.OriginalException"/> are null; log the failure in a <c>Catch</c> handler
        ///     if you need it.
        ///     If <c>Fallback</c> throws, <see cref="TryResult{T}.Exception"/> is the exception it threw and
        ///     <see cref="TryResult{T}.OriginalException"/> is the exception that triggered <c>Fallback</c>
        ///     (null when <c>Fallback</c> rethrows that same instance). A cancellation thrown by
        ///     <c>Fallback</c> becomes a result only when a registered <c>CatchCancellation</c> handler matches
        ///     the cancellation (untyped handlers match all; an <see cref="AggregateException"/> made only of
        ///     cancellations is then unwrapped to its first inner cancellation, which is the one matched and
        ///     becomes <see cref="TryResult{T}.Exception"/>); otherwise an
        ///     <see cref="OperationCanceledException"/> propagates, and an <see cref="AggregateException"/>
        ///     made only of cancellations is returned as <see cref="TryResult{T}.Exception"/> unchanged.
        /// </remarks>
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
        /// <remarks>
        ///     When <c>Fallback</c> returns a value, the result succeeds and both <see cref="TryResult{T}.Exception"/>
        ///     and <see cref="TryResult{T}.OriginalException"/> are null; log the failure in a <c>Catch</c> handler
        ///     if you need it.
        ///     If <c>Fallback</c> throws, <see cref="TryResult{T}.Exception"/> is the exception it threw and
        ///     <see cref="TryResult{T}.OriginalException"/> is the exception that triggered <c>Fallback</c>
        ///     (null when <c>Fallback</c> rethrows that same instance). A cancellation thrown by
        ///     <c>Fallback</c> becomes a result only when a registered <c>CatchCancellation</c> handler matches
        ///     the cancellation (untyped handlers match all; an <see cref="AggregateException"/> made only of
        ///     cancellations is then unwrapped to its first inner cancellation, which is the one matched and
        ///     becomes <see cref="TryResult{T}.Exception"/>); otherwise an
        ///     <see cref="OperationCanceledException"/> propagates, and an <see cref="AggregateException"/>
        ///     made only of cancellations is returned as <see cref="TryResult{T}.Exception"/> unchanged.
        /// </remarks>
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
        /// <remarks>
        ///     When <c>Fallback</c> returns a value, the result succeeds and both <see cref="TryResult{T}.Exception"/>
        ///     and <see cref="TryResult{T}.OriginalException"/> are null; log the failure in a <c>Catch</c> handler
        ///     if you need it.
        ///     If <c>Fallback</c> throws, <see cref="TryResult{T}.Exception"/> is the exception it threw and
        ///     <see cref="TryResult{T}.OriginalException"/> is the exception that triggered <c>Fallback</c>
        ///     (null when <c>Fallback</c> rethrows that same instance). A cancellation thrown by
        ///     <c>Fallback</c> becomes a result only when a registered <c>CatchCancellation</c> handler matches
        ///     the cancellation (untyped handlers match all; an <see cref="AggregateException"/> made only of
        ///     cancellations is then unwrapped to its first inner cancellation, which is the one matched and
        ///     becomes <see cref="TryResult{T}.Exception"/>); otherwise an
        ///     <see cref="OperationCanceledException"/> propagates, and an <see cref="AggregateException"/>
        ///     made only of cancellations is returned as <see cref="TryResult{T}.Exception"/> unchanged.
        /// </remarks>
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
        /// <remarks>
        ///     Unless a registered <c>CatchCancellation</c> handler matches the cancellation (untyped handlers
        ///     match all), an <see cref="OperationCanceledException"/> from the try block or the retry policy is
        ///     not turned into a result: <c>Catch</c> and <c>Fallback</c> are skipped, the <c>Finally</c> blocks
        ///     still run, and the exception is rethrown.
        ///     The builder does not check the token itself. With <c>Retry</c>, the token is checked before each
        ///     attempt and during the wait between attempts. Without <c>Retry</c>, a token that is already canceled
        ///     matters only if your code that receives it checks it (the try block, or a <c>Catch</c>,
        ///     <c>Fallback</c>, <c>CatchCancellation</c> or <c>Finally</c> handler that takes it).
        /// </remarks>
        /// <exception cref="OperationCanceledException">
        ///     Thrown when the try block, the retry policy or <c>Fallback</c> throws one and no registered
        ///     <c>CatchCancellation</c> handler matches it, or when a <c>Catch</c> or cancellation handler throws one.
        /// </exception>
        /// <returns>
        ///     The execution result, task TryResult&lt;T&gt;.
        /// </returns>
        public async Task<TryResult<T>> ExecuteAsync()
        {
            var cancellationOptIn = _cancellationHandlers.Count > 0;
            var surface = cancellationOptIn
                ? new CancellationSurfaceAsync<T>(_tryBlockWithToken, HasMatchingCancellationHandler)
                : null;
            var tryBlock = cancellationOptIn
                ? surface.RunAsync
                : _tryBlockWithToken;

            try
            {
                var value = BaseRetryPolicy.IsNotNull()
                    ? await BaseRetryPolicy.ExecuteAsync(tryBlock, BaseCancellationToken)
                    : await tryBlock(BaseCancellationToken);

                return TryResult<T>.FromValue(value);
            }
            catch (Exception canceledFailure) when (cancellationOptIn 
                                                    && canceledFailure.TryGetCancellation(out var operationCanceled) 
                                                    && HasMatchingCancellationHandler(operationCanceled))
            {
                await HandleCancellationAsync(operationCanceled);

                return new TryResult<T>(operationCanceled, surface?.LastFailure);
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
                catch (Exception fallbackFailure) when (cancellationOptIn
                                                        && fallbackFailure.TryGetCancellation(out var fallbackCanceled) 
                                                        && HasMatchingCancellationHandler(fallbackCanceled))
                {
                    await HandleCancellationAsync(fallbackCanceled);

                    return new TryResult<T>(fallbackCanceled, ex);
                }
                catch (Exception fallbackException) when (fallbackException.IsTypeOfOperationCancel().IsFalse())
                {
                    /*
                     *  If fallback throws,
                     *  Treat fallback exception as the result exception!
                     *  The exception that triggered the fallback is kept in OriginalException
                     *  (unless Fallback rethrew the same instance).
                     */
                    return new TryResult<T>(fallbackException, ex);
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
        ///     Runs every registered cancellation handler that matches the given cancellation, in
        ///     registration order. Handlers registered while this method runs are not run.
        /// </summary>
        /// <param name="canceled">The cancellation to hand to the handlers.</param>
        /// <returns>
        ///     A task that completes when all matching handlers have run.
        /// </returns>
        private async Task HandleCancellationAsync(OperationCanceledException canceled)
        {
            var handlerCount = _cancellationHandlers.Count;

            for (var i = 0; i < handlerCount; i++)
            {
                if (_cancellationHandlers[i].Matches(canceled))
                    await _cancellationHandlers[i].Handler(canceled);
            }
        }

        /// <summary>
        ///     Determines whether at least one registered cancellation handler matches the given cancellation.
        /// </summary>
        /// <param name="canceled">The cancellation to match.</param>
        /// <returns>
        ///     True if a registered handler matches the cancellation, false otherwise.
        /// </returns>
        private bool HasMatchingCancellationHandler(OperationCanceledException canceled)
        {
            foreach (var handler in _cancellationHandlers)
            {
                if (handler.Matches(canceled))
                    return true;
            }

            return false;
        }
    }
}