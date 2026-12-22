using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TryToExecute.Builder;
using TryToExecute.Enums;
using TryToExecute.Models;

namespace TryExecuteTests.Tests.Fluent
{
    [TestClass]
    public class TryBuilderCatchCancellationTests
    {
        private sealed class CustomCancellationException : OperationCanceledException
        {
            public CustomCancellationException(string message) : base(message) { }
        }

        private static void AssertCanceledResult<T>(TryResult<T> result, OperationCanceledException expected)
        {
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.IsNotNull(result.Exception);
            Assert.AreSame(expected, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreEqual(default(T), result.Value);
        }

        private static void ThrowCanceledFromHelper()
        {
            throw new OperationCanceledException("helper");
        }

        private static TryRetryOptions CreateZeroDelayRetryOptions(int maxAttempts, Action<int, Exception> onRetry)
        {
            return new TryRetryOptions
            {
                MaxAttempts = maxAttempts,
                Strategy = TryRetryBackoffStrategy.Fixed,
                BaseDelay = TimeSpan.Zero,
                UseJitter = false,
                OnRetry = onRetry
            };
        }

        private static void AssertFallbackCanceled(
            TryResult<int> result,
            OperationCanceledException expected,
            Exception expectedOriginal,
            List<string> order,
            List<OperationCanceledException> received)
        {
            CollectionAssert.AreEqual(new[] { "catch", "cancel", "finally" }, order);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(expected, received[0]);
            AssertCanceledResult(result, expected);
            Assert.AreSame(expectedOriginal, result.OriginalException);
        }

        private static void AssertHandledAsCancellation(
            TryResult<int> result,
            OperationCanceledException expected,
            List<string> order,
            List<OperationCanceledException> received)
        {
            CollectionAssert.AreEqual(new[] { "cancel", "finally" }, order);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(expected, received[0]);
            AssertCanceledResult(result, expected);
        }

        private static void AssertRegularFailure(TryResult<int> result, AggregateException expected, List<string> order)
        {
            CollectionAssert.AreEqual(new[] { "catch", "finally" }, order);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(expected, result.Exception);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_FallbackAsyncThrowsOce_HandlerRunsAfterCatch_FinallyLast_CanceledResult_Test()
        {
            var fallbackOce = new OperationCanceledException("fallback cancelled");
            var tryFailure = new InvalidOperationException("boom");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<Task<int>>)(async () =>
                {
                    await Task.Yield();

                    throw fallbackOce;
                }))
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertFallbackCanceled(result, fallbackOce, tryFailure, order, received);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_FallbackAsyncWithTokenThrowsOce_HandlerRunsAfterCatch_FinallyLast_CanceledResult_Test()
        {
            var fallbackOce = new OperationCanceledException("fallback cancelled");
            var tryFailure = new InvalidOperationException("boom");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<CancellationToken, Task<int>>)(async ct =>
                {
                    await Task.Yield();

                    throw fallbackOce;
                }))
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertFallbackCanceled(result, fallbackOce, tryFailure, order, received);
        }

        [TestMethod]
        public void Execute_CatchCancellation_FallbackSyncWithTokenThrowsOce_HandlerRunsAfterCatch_FinallyLast_CanceledResult_Test()
        {
            var fallbackOce = new OperationCanceledException("fallback cancelled");
            var tryFailure = new InvalidOperationException("boom");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() => throw tryFailure))
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<CancellationToken, int>)(ct => throw fallbackOce))
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            AssertFallbackCanceled(result, fallbackOce, tryFailure, order, received);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_FallbackThrowsAllOceAggregate_RepresentativeHandled_CanceledResult_Test()
        {
            var oce = new OperationCanceledException("fallback cancelled");
            var tryFailure = new InvalidOperationException("boom");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<int>)(() => throw new AggregateException(oce)))
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertFallbackCanceled(result, oce, tryFailure, order, received);
        }

        [TestMethod]
        public void Execute_CatchCancellation_FallbackThrowsAllOceAggregate_RepresentativeHandled_CanceledResult_Test()
        {
            var oce = new OperationCanceledException("fallback cancelled");
            var tryFailure = new InvalidOperationException("boom");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() => throw tryFailure))
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<int>)(() => throw new AggregateException(oce)))
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            AssertFallbackCanceled(result, oce, tryFailure, order, received);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_FallbackThrowsMixedAggregate_AggregateIsResult_HandlersNotRun_NotCanceled_Test()
        {
            var mixed = new AggregateException(new OperationCanceledException("cancelled"), new InvalidOperationException("other"));
            var tryFailure = new InvalidOperationException("boom");
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<int>)(() => throw mixed))
                .CatchCancellation(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertRegularFailure(result, mixed, order);
            Assert.AreSame(tryFailure, result.OriginalException);
        }

        [TestMethod]
        public void Execute_CatchCancellation_FallbackThrowsMixedAggregate_AggregateIsResult_HandlersNotRun_NotCanceled_Test()
        {
            var mixed = new AggregateException(new OperationCanceledException("cancelled"), new InvalidOperationException("other"));
            var tryFailure = new InvalidOperationException("boom");
            var order = new List<string>();

            var result = TryBuilder.Do((Func<int>)(() => throw tryFailure))
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<int>)(() => throw mixed))
                .CatchCancellation(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            AssertRegularFailure(result, mixed, order);
            Assert.AreSame(tryFailure, result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TryThrowsNestedSingleChainAggregateOfOce_RepresentativeHandled_Test()
        {
            var oce = new OperationCanceledException("inner");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw new AggregateException(new AggregateException(oce));
                })
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertHandledAsCancellation(result, oce, order, received);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TryThrowsNestedSingleChainAggregateOfOce_RepresentativeHandled_Test()
        {
            var oce = new OperationCanceledException("inner");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() => throw new AggregateException(new AggregateException(oce))))
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            AssertHandledAsCancellation(result, oce, order, received);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TryThrowsMixedDepthAggregateOfOces_ShallowestOceIsRepresentative_Test()
        {
            var deepOce = new OperationCanceledException("deep");
            var shallowOce = new OperationCanceledException("shallow");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw new AggregateException(new AggregateException(deepOce), shallowOce);
                })
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertHandledAsCancellation(result, shallowOce, order, received);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TryThrowsMixedDepthAggregateOfOces_ShallowestOceIsRepresentative_Test()
        {
            var deepOce = new OperationCanceledException("deep");
            var shallowOce = new OperationCanceledException("shallow");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() => throw new AggregateException(new AggregateException(deepOce), shallowOce)))
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            AssertHandledAsCancellation(result, shallowOce, order, received);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TryThrowsEmptyAggregate_RegularFailurePath_HandlerNotRun_NotCanceled_Test()
        {
            var empty = new AggregateException();
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw empty;
                })
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .CatchCancellation(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertRegularFailure(result, empty, order);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TryThrowsEmptyAggregate_RegularFailurePath_HandlerNotRun_NotCanceled_Test()
        {
            var empty = new AggregateException();
            var order = new List<string>();

            var result = TryBuilder.Do((Func<int>)(() => throw empty))
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .CatchCancellation(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            AssertRegularFailure(result, empty, order);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TryThrowsMixedAggregate_RegularFailurePath_HandlerNotRun_NotCanceled_Test()
        {
            var mixed = new AggregateException(new OperationCanceledException("cancelled"), new InvalidOperationException("other"));
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw mixed;
                })
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .CatchCancellation(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            AssertRegularFailure(result, mixed, order);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TryThrowsMixedAggregate_RegularFailurePath_HandlerNotRun_NotCanceled_Test()
        {
            var mixed = new AggregateException(new OperationCanceledException("cancelled"), new InvalidOperationException("other"));
            var order = new List<string>();

            var result = TryBuilder.Do((Func<int>)(() => throw mixed))
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .CatchCancellation(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            AssertRegularFailure(result, mixed, order);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_RetryWithForeignTokenOceAggregate_SingleAttempt_NoRetryCallback_Handled_Test()
        {
            using var builderCts = new CancellationTokenSource();
            using var foreignCts = new CancellationTokenSource();
            foreignCts.Cancel();

            var foreignOce = new OperationCanceledException("foreign", foreignCts.Token);
            var attempts = 0;
            var retries = 0;
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    attempts++;
                    await Task.Yield();

                    throw new AggregateException(foreignOce);
                }, builderCts.Token)
                .Retry(CreateZeroDelayRetryOptions(3, (attempt, ex) => retries++))
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(0, retries);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(foreignOce, received[0]);
            AssertCanceledResult(result, foreignOce);
        }

        [TestMethod]
        public void Execute_CatchCancellation_RetryWithForeignTokenOceAggregate_SingleAttempt_NoRetryCallback_Handled_Test()
        {
            using var builderCts = new CancellationTokenSource();
            using var foreignCts = new CancellationTokenSource();
            foreignCts.Cancel();

            var foreignOce = new OperationCanceledException("foreign", foreignCts.Token);
            var attempts = 0;
            var retries = 0;
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<CancellationToken, int>)(ct =>
                {
                    attempts++;

                    throw new AggregateException(foreignOce);
                }), builderCts.Token)
                .Retry(CreateZeroDelayRetryOptions(3, (attempt, ex) => retries++))
                .CatchCancellation(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(0, retries);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(foreignOce, received[0]);
            AssertCanceledResult(result, foreignOce);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_RetryWithMixedAggregate_AllAttemptsRun_RetryCallbackPerAttempt_HandlerNotRun_NotCanceled_Test()
        {
            var mixed = new AggregateException(new OperationCanceledException("cancelled"), new InvalidOperationException("other"));
            var attempts = 0;
            var retries = 0;
            var cancelHandlerRan = false;

            var result = await TryBuilder.Do<int>(async () =>
                {
                    attempts++;
                    await Task.Yield();

                    throw mixed;
                })
                .Retry(CreateZeroDelayRetryOptions(2, (attempt, ex) => retries++))
                .CatchCancellation(ex => cancelHandlerRan = true)
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(2, retries);
            Assert.IsFalse(cancelHandlerRan);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(mixed, result.Exception);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_CatchCancellation_RetryWithMixedAggregate_AllAttemptsRun_RetryCallbackPerAttempt_HandlerNotRun_NotCanceled_Test()
        {
            var mixed = new AggregateException(new OperationCanceledException("cancelled"), new InvalidOperationException("other"));
            var attempts = 0;
            var retries = 0;
            var cancelHandlerRan = false;

            var result = TryBuilder.Do((Func<int>)(() =>
                {
                    attempts++;

                    throw mixed;
                }))
                .Retry(CreateZeroDelayRetryOptions(2, (attempt, ex) => retries++))
                .CatchCancellation(ex => cancelHandlerRan = true)
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(2, retries);
            Assert.IsFalse(cancelHandlerRan);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(mixed, result.Exception);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_ShouldRetryOnThrowsAllCancellationAggregate_HandledAsCancellation_Test()
        {
            var oce = new OperationCanceledException("should-retry-cancelled");
            var firstFailure = new InvalidOperationException("first-attempt");
            var attempts = 0;
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var options = CreateZeroDelayRetryOptions(3, null);
            options.ShouldRetryOn = failure => throw new AggregateException(oce);

            var result = await TryBuilder.Do<int>(async () =>
                {
                    attempts++;
                    await Task.Yield();

                    throw firstFailure;
                })
                .Retry(options)
                .Catch<Exception>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            AssertHandledAsCancellation(result, oce, order, received);
            Assert.AreSame(firstFailure, result.OriginalException);
        }

        [TestMethod]
        public void Execute_CatchCancellation_ShouldRetryOnThrowsAllCancellationAggregate_HandledAsCancellation_Test()
        {
            var oce = new OperationCanceledException("should-retry-cancelled");
            var firstFailure = new InvalidOperationException("first-attempt");
            var attempts = 0;
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var options = CreateZeroDelayRetryOptions(3, null);
            options.ShouldRetryOn = failure => throw new AggregateException(oce);

            var result = TryBuilder.Do((Func<int>)(() =>
                {
                    attempts++;

                    throw firstFailure;
                }))
                .Retry(options)
                .Catch<Exception>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            Assert.AreEqual(1, attempts);
            AssertHandledAsCancellation(result, oce, order, received);
            Assert.AreSame(firstFailure, result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_ExponentialJitterRandomProviderThrowsAllCancellationAggregate_HandledAsCancellation_Test()
        {
            var oce = new OperationCanceledException("random-provider-cancelled");
            var firstFailure = new InvalidOperationException("first-attempt");
            var attempts = 0;
            var shouldRetryCalls = 0;
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var options = new TryRetryOptions
            {
                MaxAttempts = 3,
                Strategy = TryRetryBackoffStrategy.Exponential,
                BaseDelay = TimeSpan.Zero,
                UseJitter = true,
                ShouldRetryOn = failure =>
                {
                    shouldRetryCalls++;

                    return true;
                },
                RandomProvider = () => throw new AggregateException(oce)
            };

            var result = await TryBuilder.Do<int>(async () =>
                {
                    attempts++;
                    await Task.Yield();

                    throw firstFailure;
                })
                .Retry(options)
                .Catch<Exception>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(1, shouldRetryCalls);
            AssertHandledAsCancellation(result, oce, order, received);
            Assert.AreSame(firstFailure, result.OriginalException);
        }

        [TestMethod]
        public void Execute_CatchCancellation_FixedJitterRandomProviderThrowsAllCancellationAggregate_HandledAsCancellation_Test()
        {
            var oce = new OperationCanceledException("random-provider-cancelled");
            var firstFailure = new InvalidOperationException("first-attempt");
            var attempts = 0;
            var shouldRetryCalls = 0;
            var order = new List<string>();
            var received = new List<OperationCanceledException>();

            var options = new TryRetryOptions
            {
                MaxAttempts = 3,
                Strategy = TryRetryBackoffStrategy.Fixed,
                BaseDelay = TimeSpan.Zero,
                UseJitter = true,
                ShouldRetryOn = failure =>
                {
                    shouldRetryCalls++;

                    return true;
                },
                RandomProvider = () => throw new AggregateException(oce)
            };

            var result = TryBuilder.Do((Func<int>)(() =>
                {
                    attempts++;

                    throw firstFailure;
                }))
                .Retry(options)
                .Catch<Exception>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("cancel");
                    received.Add(ex);
                })
                .Finally(() => { order.Add("finally"); })
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(1, shouldRetryCalls);
            AssertHandledAsCancellation(result, oce, order, received);
            Assert.AreSame(firstFailure, result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_AggregateOfOceFromHelper_RepresentativeKeepsOriginalStackTrace_Test()
        {
            OperationCanceledException captured = null;
            var handlerCalls = 0;

            var result = await TryBuilder.Do(async () =>
                {
                    await Task.Yield();

                    try
                    {
                        ThrowCanceledFromHelper();
                    }
                    catch (OperationCanceledException e)
                    {
                        captured = e;

                        throw new AggregateException(e);
                    }
                })
                .CatchCancellation(ex => handlerCalls++)
                .ExecuteAsync();

            Assert.IsNotNull(result);
            Assert.IsNotNull(captured);
            Assert.AreEqual(1, handlerCalls);
            Assert.AreSame(captured, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.IsNotNull(result.Exception.StackTrace);
            StringAssert.Contains(result.Exception.StackTrace, nameof(ThrowCanceledFromHelper));
        }

        [TestMethod]
        public void Execute_CatchCancellation_AggregateOfOceFromHelper_RepresentativeKeepsOriginalStackTrace_Test()
        {
            OperationCanceledException captured = null;
            var handlerCalls = 0;

            var result = TryBuilder.Do((Action)(() =>
                {
                    try
                    {
                        ThrowCanceledFromHelper();
                    }
                    catch (OperationCanceledException e)
                    {
                        captured = e;

                        throw new AggregateException(e);
                    }
                }))
                .CatchCancellation(ex => handlerCalls++)
                .Execute();

            Assert.IsNotNull(result);
            Assert.IsNotNull(captured);
            Assert.AreEqual(1, handlerCalls);
            Assert.AreSame(captured, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.IsNotNull(result.Exception.StackTrace);
            StringAssert.Contains(result.Exception.StackTrace, nameof(ThrowCanceledFromHelper));
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TryThrowsOce_AllOverloadsRunInRegistrationOrder_SameInstance_FailedCanceledResult_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var order = new List<string>();
            var instances = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(async ex =>
                {
                    await Task.Yield();
                    order.Add("first");
                    instances.Add(ex);
                })
                .CatchCancellation((ex, token) =>
                {
                    order.Add("second");
                    instances.Add(ex);

                    return Task.CompletedTask;
                })
                .CatchCancellation(ex =>
                {
                    order.Add("third");
                    instances.Add(ex);
                })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "first", "second", "third" }, order);
            Assert.AreEqual(3, instances.Count);
            foreach (var instance in instances)
                Assert.AreSame(thrown, instance);

            AssertCanceledResult(result, thrown);
            Assert.IsNull(result.OriginalException);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TryThrowsOce_AllOverloadsRunInRegistrationOrder_SameInstance_FailedCanceledResult_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var order = new List<string>();
            var instances = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() => throw thrown))
                .CatchCancellation(ex =>
                {
                    order.Add("first-start");
                    instances.Add(ex);
                    order.Add("first-end");
                })
                .CatchCancellation(async ex =>
                {
                    order.Add("second-start");
                    await Task.Yield();
                    instances.Add(ex);
                    order.Add("second-end");
                })
                .CatchCancellation((ex, token) =>
                {
                    order.Add("third-start");
                    instances.Add(ex);
                    order.Add("third-end");
                })
                .CatchCancellation(async (ex, token) =>
                {
                    order.Add("fourth-start");
                    await Task.Delay(20);
                    instances.Add(ex);
                    order.Add("fourth-end");
                })
                .Execute();

            CollectionAssert.AreEqual(
                new[]
                {
                    "first-start", "first-end",
                    "second-start", "second-end",
                    "third-start", "third-end",
                    "fourth-start", "fourth-end"
                },
                order);
            Assert.AreEqual(4, instances.Count);
            foreach (var instance in instances)
                Assert.AreSame(thrown, instance);

            AssertCanceledResult(result, thrown);
            Assert.IsNull(result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TryThrowsTaskCanceledException_Handled_ResultCarriesSameInstance_Test()
        {
            var thrown = new TaskCanceledException("task cancelled");
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(thrown, received[0]);
            Assert.IsInstanceOfType(result.Exception, typeof(TaskCanceledException));
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TryThrowsTaskCanceledException_Handled_ResultCarriesSameInstance_Test()
        {
            var thrown = new TaskCanceledException("task cancelled");
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() => throw thrown))
                .CatchCancellation(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(thrown, received[0]);
            Assert.IsInstanceOfType(result.Exception, typeof(TaskCanceledException));
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TryThrowsCustomOceSubclass_Handled_ResultCarriesSameInstance_Test()
        {
            var thrown = new CustomCancellationException("custom");
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(thrown, received[0]);
            Assert.IsInstanceOfType(result.Exception, typeof(CustomCancellationException));
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TryThrowsCustomOceSubclass_Handled_ResultCarriesSameInstance_Test()
        {
            var thrown = new CustomCancellationException("custom");
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() => throw thrown))
                .CatchCancellation(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(thrown, received[0]);
            Assert.IsInstanceOfType(result.Exception, typeof(CustomCancellationException));
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public void Execute_NonGenericBuilder_CatchCancellation_TryActionThrowsOce_Handled_FailedCanceledResult_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var handlerRan = 0;

            var result = TryBuilder.Do((Action)(() => throw thrown))
                .CatchCancellation(ex => handlerRan++)
                .Execute();

            Assert.AreEqual(1, handlerRan);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_NonGenericAsyncDo_TryThrowsOce_Handled_FailedCanceledResult_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var handlerRan = 0;

            var result = await TryBuilder.Do(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(ex => handlerRan++)
                .ExecuteAsync();

            Assert.AreEqual(1, handlerRan);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_PreCancelledToken_TryBlockIgnoresToken_Succeeds_HandlerNotRun_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var tryBlockRan = false;
            var handlerRan = false;

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    tryBlockRan = true;
                    await Task.Yield();

                    return 7;
                }, cts.Token)
                .CatchCancellation(ex => handlerRan = true)
                .ExecuteAsync();

            Assert.IsTrue(tryBlockRan);
            Assert.IsFalse(handlerRan);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(7, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_CatchCancellation_PreCancelledToken_TryBlockIgnoresToken_Succeeds_HandlerNotRun_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var tryBlockRan = false;
            var handlerRan = false;

            var result = TryBuilder.Do<int>(ct =>
                {
                    tryBlockRan = true;

                    return 7;
                }, cts.Token)
                .CatchCancellation(ex => handlerRan = true)
                .Execute();

            Assert.IsTrue(tryBlockRan);
            Assert.IsFalse(handlerRan);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(7, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_PreCancelledToken_TryBlockThrowIfCancellationRequested_Handled_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Yield();

                    return 1;
                }, cts.Token)
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(1, received.Count);
            Assert.AreEqual(cts.Token, received[0].CancellationToken);
            AssertCanceledResult(result, received[0]);
        }

        [TestMethod]
        public void Execute_CatchCancellation_PreCancelledToken_TryBlockThrowIfCancellationRequested_Handled_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do<int>(ct =>
                {
                    ct.ThrowIfCancellationRequested();

                    return 1;
                }, cts.Token)
                .CatchCancellation(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, received.Count);
            Assert.AreEqual(cts.Token, received[0].CancellationToken);
            AssertCanceledResult(result, received[0]);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_PreCancelledToken_TryBlockAwaitsTaskDelayWithToken_TaskCanceledHandled_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    await Task.Delay(Timeout.Infinite, ct);

                    return 1;
                }, cts.Token)
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(1, received.Count);
            Assert.IsInstanceOfType(received[0], typeof(TaskCanceledException));
            AssertCanceledResult(result, received[0]);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TokenCancelledInsideTryBlock_TryBlockAwaitsTaskDelayWithToken_Handled_Test()
        {
            using var cts = new CancellationTokenSource();

            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    cts.Cancel();
                    await Task.Delay(Timeout.Infinite, ct);

                    return 1;
                }, cts.Token)
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(1, received.Count);
            AssertCanceledResult(result, received[0]);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TokenCancelledInsideTryBlock_TryBlockThrowIfCancellationRequested_Handled_Test()
        {
            using var cts = new CancellationTokenSource();

            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do<int>(ct =>
                {
                    cts.Cancel();
                    ct.ThrowIfCancellationRequested();

                    return 1;
                }, cts.Token)
                .CatchCancellation(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, received.Count);
            AssertCanceledResult(result, received[0]);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_ForeignOceWithUnrelatedLiveToken_Handled_Test()
        {
            using var cts = new CancellationTokenSource();
            var thrown = new OperationCanceledException("foreign");

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    await Task.Yield();

                    throw thrown;
                }, cts.Token)
                .CatchCancellation(ex => { })
                .ExecuteAsync();

            Assert.IsFalse(cts.Token.IsCancellationRequested);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public void Execute_CatchCancellation_ForeignOceWithUnrelatedLiveToken_Handled_Test()
        {
            using var cts = new CancellationTokenSource();
            var thrown = new OperationCanceledException("foreign");

            var result = TryBuilder.Do((Func<CancellationToken, int>)(ct => throw thrown), cts.Token)
                .CatchCancellation(ex => { })
                .Execute();

            Assert.IsFalse(cts.Token.IsCancellationRequested);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_OceThrown_CatchAndFallbackNotRun_FinallyRunsLifoAfterHandlers_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .Catch<Exception>(ex => { order.Add("catch-exception"); })
                .Catch<OperationCanceledException>(ex => { order.Add("catch-oce"); })
                .Fallback(() =>
                {
                    order.Add("fallback-sync");

                    return 1;
                })
                .Fallback(async () =>
                {
                    await Task.Yield();
                    order.Add("fallback-async");

                    return 2;
                })
                .Fallback(async ct =>
                {
                    await Task.Yield();
                    order.Add("fallback-async-token");

                    return 3;
                })
                .CatchCancellation(ex => { order.Add("cancel-1"); })
                .CatchCancellation(ex => { order.Add("cancel-2"); })
                .Finally(() => { order.Add("finally-1"); })
                .Finally(() => { order.Add("finally-2"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "cancel-1", "cancel-2", "finally-2", "finally-1" }, order);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public void Execute_CatchCancellation_OceThrown_CatchAndFallbackNotRun_FinallyRunsLifoAfterHandlers_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var order = new List<string>();

            var result = TryBuilder.Do((Func<int>)(() => throw thrown))
                .Catch<Exception>(ex => { order.Add("catch-exception"); })
                .Catch<OperationCanceledException>(ex => { order.Add("catch-oce"); })
                .Fallback(() =>
                {
                    order.Add("fallback-sync");

                    return 1;
                })
                .Fallback(ct =>
                {
                    order.Add("fallback-sync-token");

                    return 2;
                })
                .CatchCancellation(ex => { order.Add("cancel-1"); })
                .CatchCancellation(ex => { order.Add("cancel-2"); })
                .Finally(() => { order.Add("finally-1"); })
                .Finally(() => { order.Add("finally-2"); })
                .Execute();

            CollectionAssert.AreEqual(new[] { "cancel-1", "cancel-2", "finally-2", "finally-1" }, order);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TaskCanceledThrown_CatchExceptionAndFallbackNotRun_FinallyRuns_Test()
        {
            var thrown = new TaskCanceledException("task cancelled");
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .Catch<Exception>(ex => { order.Add("catch-exception"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 1;
                })
                .CatchCancellation(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "cancel", "finally" }, order);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TokenOverload_ReceivesTokenPassedToDo_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            using var unrelated = new CancellationTokenSource();
            var received = unrelated.Token;
            var handlerRan = false;

            await TryBuilder.Do<int>(async ct =>
                {
                    ct.ThrowIfCancellationRequested();
                    await Task.Yield();

                    return 1;
                }, cts.Token)
                .CatchCancellation((ex, token) =>
                {
                    received = token;
                    handlerRan = true;

                    return Task.CompletedTask;
                })
                .ExecuteAsync();

            Assert.IsTrue(handlerRan);
            Assert.IsTrue(received.CanBeCanceled);
            Assert.AreEqual(cts.Token, received);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TokenOverload_TokenlessDo_ReceivesCancellationTokenNone_Test()
        {
            using var unrelated = new CancellationTokenSource();
            var received = unrelated.Token;
            var handlerRan = false;

            await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw new OperationCanceledException("foreign");
                })
                .CatchCancellation(async (ex, token) =>
                {
                    await Task.Yield();
                    received = token;
                    handlerRan = true;
                })
                .ExecuteAsync();

            Assert.IsTrue(handlerRan);
            Assert.IsFalse(received.CanBeCanceled);
            Assert.AreEqual(CancellationToken.None, received);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TokenOverload_ReceivesTokenPassedToDo_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            using var unrelated = new CancellationTokenSource();
            var received = unrelated.Token;
            var handlerRan = false;

            TryBuilder.Do<int>(ct =>
                {
                    ct.ThrowIfCancellationRequested();

                    return 1;
                }, cts.Token)
                .CatchCancellation((ex, token) =>
                {
                    received = token;
                    handlerRan = true;
                })
                .Execute();

            Assert.IsTrue(handlerRan);
            Assert.IsTrue(received.CanBeCanceled);
            Assert.AreEqual(cts.Token, received);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TokenOverload_TokenlessDo_ReceivesCancellationTokenNone_Test()
        {
            using var unrelated = new CancellationTokenSource();
            var received = unrelated.Token;
            var handlerRan = false;

            TryBuilder.Do((Func<int>)(() => throw new OperationCanceledException("foreign")))
                .CatchCancellation((ex, token) =>
                {
                    received = token;
                    handlerRan = true;
                })
                .Execute();

            Assert.IsTrue(handlerRan);
            Assert.IsFalse(received.CanBeCanceled);
            Assert.AreEqual(CancellationToken.None, received);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_TrySucceeds_HandlersNotRun_IsCanceledFalse_Test()
        {
            using var cts = new CancellationTokenSource();
            var handlersRan = 0;

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    await Task.Yield();

                    return 42;
                }, cts.Token)
                .CatchCancellation(ex => handlersRan++)
                .CatchCancellation((ex, token) =>
                {
                    handlersRan++;

                    return Task.CompletedTask;
                })
                .CatchCancellation(async ex =>
                {
                    await Task.Yield();
                    handlersRan++;
                })
                .ExecuteAsync();

            Assert.AreEqual(0, handlersRan);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(42, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_CatchCancellation_TrySucceeds_HandlersNotRun_IsCanceledFalse_Test()
        {
            using var cts = new CancellationTokenSource();
            var handlersRan = 0;

            var result = TryBuilder.Do<int>(ct => 42, cts.Token)
                .CatchCancellation(ex => handlersRan++)
                .CatchCancellation((ex, token) => handlersRan++)
                .Execute();

            Assert.AreEqual(0, handlersRan);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(42, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromValue_ReturnsFalse_Test()
        {
            var result = TryResult<int>.FromValue(5);

            Assert.IsTrue(result.Succeeded);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromValueNullReference_ReturnsFalse_Test()
        {
            var result = TryResult<string>.FromValue(null);

            Assert.IsTrue(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromExceptionNonOce_ReturnsFalse_Test()
        {
            var result = TryResult<int>.FromException(new InvalidOperationException("Boom"));

            Assert.IsFalse(result.Succeeded);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromExceptionOce_ReturnsTrue_Test()
        {
            var result = TryResult<int>.FromException(new OperationCanceledException("cancelled"));

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromExceptionTaskCanceledException_ReturnsTrue_Test()
        {
            var result = TryResult<int>.FromException(new TaskCanceledException("task cancelled"));

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromExceptionCustomOceSubclass_ReturnsTrue_Test()
        {
            var result = TryResult<int>.FromException(new CustomCancellationException("custom"));

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromExceptionAggregateWrappingOce_ReturnsFalse_NotUnwrapped_Test()
        {
            var result = TryResult<int>.FromException(new AggregateException(new OperationCanceledException("cancelled")));

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void CatchCancellation_Async_NullFuncTaskHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do<int>(async () =>
            {
                await Task.Yield();

                return 1;
            });

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation((Func<OperationCanceledException, Task>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_Async_NullFuncTokenTaskHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do<int>(async () =>
            {
                await Task.Yield();

                return 1;
            });

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation((Func<OperationCanceledException, CancellationToken, Task>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_Async_NullActionHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do<int>(async () =>
            {
                await Task.Yield();

                return 1;
            });

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation((Action<OperationCanceledException>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_Sync_NullActionHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation((Action<OperationCanceledException>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_Sync_NullActionTokenHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation((Action<OperationCanceledException, CancellationToken>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_Sync_NullGenericFuncTaskHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<Task>((Func<OperationCanceledException, Task>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_Sync_NullGenericFuncTokenTaskHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<Task>((Func<OperationCanceledException, CancellationToken, Task>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_NonGenericSync_NullActionHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do((Action)(() => { }));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation((Action<OperationCanceledException>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_Async_ValidHandlers_ReturnSameBuilderInstance_Test()
        {
            var builder = TryBuilder.Do<int>(async () =>
            {
                await Task.Yield();

                return 1;
            });

            Assert.AreSame(builder, builder.CatchCancellation(async ex => await Task.Yield()));
            Assert.AreSame(builder, builder.CatchCancellation((ex, token) => Task.CompletedTask));
            Assert.AreSame(builder, builder.CatchCancellation(ex => { }));
        }

        [TestMethod]
        public void CatchCancellation_Sync_ValidHandlers_ReturnSameBuilderInstance_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            Assert.AreSame(builder, builder.CatchCancellation(ex => { }));
            Assert.AreSame(builder, builder.CatchCancellation((ex, token) => { }));
            Assert.AreSame(builder, builder.CatchCancellation(async ex => await Task.Yield()));
            Assert.AreSame(builder, builder.CatchCancellation((ex, token) => Task.CompletedTask));
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_AsyncHandlerAwaitsTaskYield_CompletesBeforeExecuteAsyncReturns_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var completed = false;

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(async ex =>
                {
                    await Task.Yield();
                    completed = true;
                })
                .ExecuteAsync();

            Assert.IsTrue(completed);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_AsyncHandlerAwaitsTaskDelay_CompletesBeforeExecuteAsyncReturns_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var completed = false;

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(async ex =>
                {
                    await Task.Delay(30);
                    completed = true;
                })
                .ExecuteAsync();

            Assert.IsTrue(completed);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_AsyncTokenHandlerAwaitsTaskDelay_CompletesBeforeExecuteAsyncReturns_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var completed = false;

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(async (ex, token) =>
                {
                    await Task.Delay(30);
                    completed = true;
                })
                .ExecuteAsync();

            Assert.IsTrue(completed);
            AssertCanceledResult(result, thrown);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_AsyncHandlers_RunSequentiallyAndFinishBeforeFinally_Test()
        {
            var thrown = new OperationCanceledException("cancelled");
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw thrown;
                })
                .CatchCancellation(async ex =>
                {
                    order.Add("first-start");
                    await Task.Delay(20);
                    order.Add("first-end");
                })
                .CatchCancellation(async ex =>
                {
                    order.Add("second-start");
                    await Task.Yield();
                    order.Add("second-end");
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(
                new[] { "first-start", "first-end", "second-start", "second-end", "finally" },
                order);
            AssertCanceledResult(result, thrown);
        }
    }
}
