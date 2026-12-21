using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TryToExecute.Builder;
using TryToExecute.Enums;
using TryToExecute.Models;

namespace TryExecuteTests.Tests.Fluent
{
    [TestClass]
    public class TryBuilderOriginalExceptionTests
    {
        private static TryRetryOptions CreateZeroDelayRetryOptions(int maxAttempts)
        {
            return new TryRetryOptions
            {
                MaxAttempts = maxAttempts,
                Strategy = TryRetryBackoffStrategy.Fixed,
                BaseDelay = TimeSpan.Zero,
                UseJitter = false
            };
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationWithRetry_FirstAttemptFailsSecondSucceeds_SucceededResultWithoutOriginalException_Test()
        {
            var attempts = 0;
            var firstAttempt = new InvalidOperationException("first-attempt");

            var result = await TryBuilder.Do<int>(async () =>
                {
                    attempts++;
                    await Task.Yield();

                    if (attempts == 1)
                        throw firstAttempt;

                    return 5;
                })
                .Retry(CreateZeroDelayRetryOptions(3))
                .CatchCancellation(ex => { })
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(5, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_CatchCancellationWithRetry_FirstAttemptFailsSecondSucceeds_SucceededResultWithoutOriginalException_Test()
        {
            var attempts = 0;
            var firstAttempt = new InvalidOperationException("first-attempt");

            var result = TryBuilder.Do((Func<int>)(() =>
                {
                    attempts++;

                    if (attempts == 1)
                        throw firstAttempt;

                    return 5;
                }))
                .Retry(CreateZeroDelayRetryOptions(3))
                .CatchCancellation(ex => { })
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(5, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_TryFailsWithoutFallback_FailedResultWithoutOriginalException_Test()
        {
            var tryFailure = new InvalidOperationException("try-failed");

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .ExecuteAsync();

            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(tryFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_TryFailsWithoutFallback_FailedResultWithoutOriginalException_Test()
        {
            var tryFailure = new InvalidOperationException("try-failed");

            var result = TryBuilder.Do((Func<int>)(() => throw tryFailure))
                .Execute();

            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(tryFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellation_AsyncFallbackThrows_ResultCarriesFallbackFailure_OriginalExceptionIsTryFailure_Test()
        {
            var tryFailure = new InvalidOperationException("try-failed");
            var fallbackFailure = new InvalidOperationException("fallback-failed");
            var cancelHandlerRan = false;

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Fallback((Func<Task<int>>)(async () =>
                {
                    await Task.Yield();

                    throw fallbackFailure;
                }))
                .CatchCancellation(ex => cancelHandlerRan = true)
                .ExecuteAsync();

            Assert.IsFalse(cancelHandlerRan);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(fallbackFailure, result.Exception);
            Assert.AreSame(tryFailure, result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_SyncFallbackThrows_ResultCarriesFallbackFailure_OriginalExceptionIsTryFailure_Test()
        {
            var tryFailure = new InvalidOperationException("try-failed");
            var fallbackFailure = new InvalidOperationException("fallback-failed");

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Fallback((Func<int>)(() => throw fallbackFailure))
                .ExecuteAsync();

            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(fallbackFailure, result.Exception);
            Assert.AreSame(tryFailure, result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_CatchCancellation_FallbackThrows_ResultCarriesFallbackFailure_OriginalExceptionIsTryFailure_Test()
        {
            var tryFailure = new InvalidOperationException("try-failed");
            var fallbackFailure = new InvalidOperationException("fallback-failed");
            var cancelHandlerRan = false;

            var result = TryBuilder.Do((Func<int>)(() => throw tryFailure))
                .Fallback((Func<int>)(() => throw fallbackFailure))
                .CatchCancellation(ex => cancelHandlerRan = true)
                .Execute();

            Assert.IsFalse(cancelHandlerRan);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(fallbackFailure, result.Exception);
            Assert.AreSame(tryFailure, result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_FallbackThrows_ResultCarriesFallbackFailure_OriginalExceptionIsTryFailure_Test()
        {
            var tryFailure = new InvalidOperationException("try-failed");
            var fallbackFailure = new InvalidOperationException("fallback-failed");

            var result = TryBuilder.Do((Func<int>)(() => throw tryFailure))
                .Fallback((Func<int>)(() => throw fallbackFailure))
                .Execute();

            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(fallbackFailure, result.Exception);
            Assert.AreSame(tryFailure, result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationWithRetry_SecondAttemptThrowsOce_OriginalExceptionIsFirstAttemptFailure_Test()
        {
            var attempts = 0;
            var firstAttempt = new InvalidOperationException("first-attempt");
            var cancelled = new OperationCanceledException("second-attempt-cancelled");
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    attempts++;
                    await Task.Yield();

                    if (attempts == 1)
                        throw firstAttempt;

                    throw cancelled;
                })
                .Retry(CreateZeroDelayRetryOptions(3))
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(cancelled, received[0]);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(cancelled, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(firstAttempt, result.OriginalException);
        }

        [TestMethod]
        public void Execute_CatchCancellationWithRetry_SecondAttemptThrowsOce_OriginalExceptionIsFirstAttemptFailure_Test()
        {
            var attempts = 0;
            var firstAttempt = new InvalidOperationException("first-attempt");
            var cancelled = new OperationCanceledException("second-attempt-cancelled");
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() =>
                {
                    attempts++;

                    if (attempts == 1)
                        throw firstAttempt;

                    throw cancelled;
                }))
                .Retry(CreateZeroDelayRetryOptions(3))
                .CatchCancellation(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(cancelled, received[0]);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(cancelled, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(firstAttempt, result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationWithRetry_AllAttemptsFailAndFallbackThrowsOce_OriginalExceptionIsLastAttemptFailure_Test()
        {
            var attempts = 0;
            var firstAttempt = new InvalidOperationException("first-attempt");
            var lastAttempt = new InvalidOperationException("last-attempt");
            var fallbackOce = new OperationCanceledException("fallback-cancelled");
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    attempts++;
                    await Task.Yield();

                    throw attempts == 1 ? firstAttempt : lastAttempt;
                })
                .Retry(CreateZeroDelayRetryOptions(2))
                .Fallback((Func<int>)(() => throw fallbackOce))
                .CatchCancellation(ex => received.Add(ex))
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(fallbackOce, received[0]);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(fallbackOce, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(lastAttempt, result.OriginalException);
        }

        [TestMethod]
        public void Execute_CatchCancellationWithRetry_AllAttemptsFailAndFallbackThrowsOce_OriginalExceptionIsLastAttemptFailure_Test()
        {
            var attempts = 0;
            var firstAttempt = new InvalidOperationException("first-attempt");
            var lastAttempt = new InvalidOperationException("last-attempt");
            var fallbackOce = new OperationCanceledException("fallback-cancelled");
            var received = new List<OperationCanceledException>();

            var result = TryBuilder.Do((Func<int>)(() =>
                {
                    attempts++;

                    throw attempts == 1 ? firstAttempt : lastAttempt;
                }))
                .Retry(CreateZeroDelayRetryOptions(2))
                .Fallback((Func<int>)(() => throw fallbackOce))
                .CatchCancellation(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(fallbackOce, received[0]);
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(fallbackOce, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(lastAttempt, result.OriginalException);
        }
    }
}
