using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using TryExecuteTests.Base;
using TryToExecute.Builder;
using TryToExecute.Enums;
using TryToExecute.Models;

namespace TryExecuteTests.Tests.Fluent
{
    [TestClass]
    public class TryBuilderCatchCancellationEdgeTests
    {
        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_OperationCanceled_Propagates_OnlyFinallyRuns_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("cancelled");

            var builder = BuildAsyncWithAllNonCancellationHandlers(original, log);

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(original, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_TaskCanceled_Propagates_OnlyFinallyRuns_Test()
        {
            var log = new List<string>();
            var original = new TaskCanceledException("task-cancelled");

            var builder = BuildAsyncWithAllNonCancellationHandlers(original, log);

            var thrown = await Assert.ThrowsExceptionAsync<TaskCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(original, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_OperationCanceled_Propagates_OnlyFinallyRuns_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("cancelled");

            var builder = BuildSyncWithAllNonCancellationHandlers(original, log);

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(original, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_TaskCanceled_Propagates_OnlyFinallyRuns_Test()
        {
            var log = new List<string>();
            var original = new TaskCanceledException("task-cancelled");

            var builder = BuildSyncWithAllNonCancellationHandlers(original, log);

            var thrown = Assert.ThrowsException<TaskCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(original, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_PreCanceledToken_TryBlockNeverInvoked_HandlersRun_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var attempts = 0;
            var log = new List<string>();
            var received = new List<OperationCanceledException>();

            Func<CancellationToken, Task<int>> tryBlock = ct =>
            {
                attempts++;

                return Task.FromResult(1);
            };

            var result = await TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .CatchCancellation(ex => { log.Add("cancel"); received.Add(ex); })
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(0, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(received[0], result.Exception);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_PreCanceledToken_TryBlockNeverInvoked_HandlersRun_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var attempts = 0;
            var log = new List<string>();
            var received = new List<OperationCanceledException>();

            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;

                return 1;
            };

            var result = TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .CatchCancellation(ex => { log.Add("cancel"); received.Add(ex); })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(0, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(received[0], result.Exception);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_CanceledInOnRetryBeforeBackoff_HandlersRun_RemainingAttemptsDoNot_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var log = new List<string>();
            var onRetryCalls = 0;

            var options = NewRetryOptions(3, TimeSpan.FromSeconds(30));
            options.OnRetry = (attempt, ex) =>
            {
                onRetryCalls++;
                cts.Cancel();
            };

            var transient = new InvalidOperationException("transient");

            Func<CancellationToken, Task<int>> tryBlock = ct =>
            {
                attempts++;

                throw transient;
            };

            var result = await TryBuilder.Do(tryBlock, cts.Token)
                .Retry(options)
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(1, onRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.IsInstanceOfType(result.Exception, typeof(OperationCanceledException));
            Assert.AreSame(transient, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_CanceledInOnRetryBeforeBackoff_HandlersRun_RemainingAttemptsDoNot_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var log = new List<string>();
            var onRetryCalls = 0;

            var options = NewRetryOptions(3, TimeSpan.FromSeconds(30));
            options.OnRetry = (attempt, ex) =>
            {
                onRetryCalls++;
                cts.Cancel();
            };

            var transient = new InvalidOperationException("transient");

            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;

                throw transient;
            };

            var result = TryBuilder.Do(tryBlock, cts.Token)
                .Retry(options)
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(1, onRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.IsInstanceOfType(result.Exception, typeof(OperationCanceledException));
            Assert.AreSame(transient, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_TryBlockThrowsOperationCanceled_NotRetried_SingleAttempt_Test()
        {
            var attempts = 0;
            var onRetryCalls = 0;
            var log = new List<string>();
            var original = new OperationCanceledException("foreign");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.OnRetry = (attempt, ex) => onRetryCalls++;

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw original;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(0, onRetryCalls);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_TryBlockThrowsOperationCanceled_NotRetried_SingleAttempt_Test()
        {
            var attempts = 0;
            var onRetryCalls = 0;
            var log = new List<string>();
            var original = new OperationCanceledException("foreign");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.OnRetry = (attempt, ex) => onRetryCalls++;

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw original;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(0, onRetryCalls);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_NonCancellationException_UsesCatchAndFallback_Test()
        {
            var log = new List<string>();

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(() => { log.Add("fallback"); return 42; })
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(42, result.Value);
            Assert.IsFalse(result.IsCanceled);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "fallback", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_NonCancellationException_NoFallback_FailedResultNotCanceled_Test()
        {
            var log = new List<string>();
            var original = new InvalidOperationException("boom");

            Func<Task<int>> tryBlock = () => throw original;

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "catch-exception" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_NonCancellationException_UsesCatchAndFallback_Test()
        {
            var log = new List<string>();

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(() => { log.Add("fallback"); return 42; })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(42, result.Value);
            Assert.IsFalse(result.IsCanceled);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "fallback", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_NonCancellationException_NoFallback_FailedResultNotCanceled_Test()
        {
            var log = new List<string>();
            var original = new InvalidOperationException("boom");

            Func<int> tryBlock = () => throw original;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            Assert.IsNull(result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "catch-exception" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_AggregateExceptionWrappingTaskCanceled_HandledAsCancellation_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var token = cts.Token;
            var log = new List<string>();
            Exception inner = null;

            Func<int> tryBlock = () =>
            {
                try
                {
                    Task.Delay(TimeSpan.FromSeconds(30), token).Wait();
                }
                catch (AggregateException aggregate)
                {
                    inner = aggregate.InnerException;

                    throw;
                }

                return 1;
            };

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<AggregateException>(ex => log.Add("catch-aggregate"))
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsInstanceOfType(inner, typeof(TaskCanceledException));
            Assert.AreSame(inner, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_AggregateExceptionWrappingTaskCanceled_HandledAsCancellation_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var token = cts.Token;
            var log = new List<string>();
            Exception inner = null;

            Func<Task<int>> tryBlock = () =>
            {
                try
                {
                    Task.Delay(TimeSpan.FromSeconds(30), token).Wait();
                }
                catch (AggregateException aggregate)
                {
                    inner = aggregate.InnerException;

                    throw;
                }

                return Task.FromResult(1);
            };

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<AggregateException>(ex => log.Add("catch-aggregate"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsInstanceOfType(inner, typeof(TaskCanceledException));
            Assert.AreSame(inner, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CancellationHandlerThrowsInvalidOperation_Propagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var handlerFailure = new InvalidOperationException("handler-failed");

            Func<OperationCanceledException, Task> first = ex =>
            {
                log.Add("first");

                return Task.CompletedTask;
            };
            Func<OperationCanceledException, Task> failing = async ex =>
            {
                log.Add("failing");
                await Task.Yield();

                throw handlerFailure;
            };
            Func<OperationCanceledException, Task> third = ex =>
            {
                log.Add("third");

                return Task.CompletedTask;
            };
            Func<Task<int>> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(first)
                .CatchCancellation(failing)
                .CatchCancellation(third)
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "first", "failing", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CancellationHandlerThrowsInvalidOperation_Propagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var handlerFailure = new InvalidOperationException("handler-failed");

            Action<OperationCanceledException> failing = ex =>
            {
                log.Add("failing");

                throw handlerFailure;
            };
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("first"))
                .CatchCancellation(failing)
                .CatchCancellation(ex => log.Add("third"))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "first", "failing", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CancellationHandlerThrowsNewOperationCanceled_Propagates_NotHandledAgain_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("original");
            var replacement = new OperationCanceledException("replacement");
            var invocations = 0;

            Func<OperationCanceledException, Task> failing = ex =>
            {
                invocations++;

                throw replacement;
            };
            Func<Task<int>> tryBlock = () => throw original;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(failing)
                .CatchCancellation(ex => log.Add("second"))
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(replacement, thrown);
            Assert.AreEqual(1, invocations);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_CancellationHandlerThrowsNewOperationCanceled_Propagates_NotHandledAgain_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("original");
            var replacement = new OperationCanceledException("replacement");
            var invocations = 0;

            Action<OperationCanceledException> failing = ex =>
            {
                invocations++;

                throw replacement;
            };
            Func<int> tryBlock = () => throw original;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(failing)
                .CatchCancellation(ex => log.Add("second"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(replacement, thrown);
            Assert.AreEqual(1, invocations);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CancellationHandlerRethrowsReceivedInstance_PropagatesSameInstance_NotHandledAgain_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("original");
            var invocations = 0;

            Func<OperationCanceledException, Task> rethrowing = ex =>
            {
                invocations++;

                throw ex;
            };
            Func<Task<int>> tryBlock = () => throw original;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(rethrowing)
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(original, thrown);
            Assert.AreEqual(1, invocations);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_CancellationHandlerRethrowsReceivedInstance_PropagatesSameInstance_NotHandledAgain_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("original");
            var invocations = 0;

            Action<OperationCanceledException> rethrowing = ex =>
            {
                invocations++;

                throw ex;
            };
            Func<int> tryBlock = () => throw original;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(rethrowing)
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(original, thrown);
            Assert.AreEqual(1, invocations);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_FallbackThrowsOperationCanceled_HandledAsCancellation_Test()
        {
            var log = new List<string>();
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(fromFallback, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_FallbackThrowsOperationCanceled_HandledAsCancellation_Test()
        {
            var log = new List<string>();
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(fromFallback, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchHandlerThrowsOperationCanceled_StillPropagates_CancellationHandlersAndFallbackNotRun_Test()
        {
            var log = new List<string>();
            var fromCatch = new OperationCanceledException("catch-cancelled");

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Action<InvalidOperationException> catchHandler = ex => throw fromCatch;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch(catchHandler)
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(fromCatch, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchHandlerThrowsOperationCanceled_StillPropagates_CancellationHandlersAndFallbackNotRun_Test()
        {
            var log = new List<string>();
            var fromCatch = new OperationCanceledException("catch-cancelled");

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Action<InvalidOperationException> catchHandler = ex => throw fromCatch;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch(catchHandler)
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(fromCatch, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_NonGenericDoActionWithToken_CatchCancellation_HandlerReceivesToken_ReturnsCanceledResult_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var token = cts.Token;

            var receivedToken = CancellationToken.None;
            var receivedException = default(OperationCanceledException);

            Action<CancellationToken> action = ct => ct.ThrowIfCancellationRequested();

            TryResult<object> result = TryBuilder.Do(action, token)
                .CatchCancellation((ex, ct) =>
                {
                    receivedException = ex;
                    receivedToken = ct;
                })
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.IsNull(result.Value);
            Assert.AreEqual(token, receivedToken);
            Assert.IsNotNull(receivedException);
            Assert.AreSame(receivedException, result.Exception);
        }

        [TestMethod]
        public void Execute_NonGenericDoAction_NonCancellationException_NotCanceled_HandlersNotRun_Test()
        {
            var log = new List<string>();
            var original = new InvalidOperationException("boom");

            Action action = () => throw original;

            TryResult<object> result = TryBuilder.Do(action)
                .CatchCancellation(ex => log.Add("cancel"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public async Task ExecuteAsync_TwoBuilders_HandlersAreNotShared_EachRunsOnlyItsOwn_Test()
        {
            var logA = new List<string>();
            var logB = new List<string>();

            Func<Task<int>> blockA = () => throw new OperationCanceledException("a");
            Func<Task<int>> blockB = () => throw new OperationCanceledException("b");

            var builderA = TryBuilder.Do(blockA).CatchCancellation(ex => logA.Add("A:" + ex.Message));
            var builderB = TryBuilder.Do(blockB).CatchCancellation(ex => logB.Add("B:" + ex.Message));

            var resultA = await builderA.ExecuteAsync();
            var resultB = await builderB.ExecuteAsync();

            Assert.IsTrue(resultA.IsCanceled);
            Assert.IsTrue(resultB.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "A:a" }, logA);
            CollectionAssert.AreEqual(new List<string> { "B:b" }, logB);
        }

        [TestMethod]
        public async Task ExecuteAsync_BuilderWithoutHandlerCreatedAfterAnotherWithHandler_StillPropagates_Test()
        {
            var logA = new List<string>();
            var original = new OperationCanceledException("b");

            Func<Task<int>> blockA = () => throw new OperationCanceledException("a");
            Func<Task<int>> blockB = () => throw original;

            var builderA = TryBuilder.Do(blockA).CatchCancellation(ex => logA.Add("A"));
            var builderB = TryBuilder.Do(blockB);

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builderB.ExecuteAsync();
            });
            var resultA = await builderA.ExecuteAsync();

            Assert.AreSame(original, thrown);
            Assert.IsTrue(resultA.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "A" }, logA);
        }

        [TestMethod]
        public void Execute_TwoBuilders_HandlersAreNotShared_EachRunsOnlyItsOwn_Test()
        {
            var logA = new List<string>();
            var logB = new List<string>();

            Func<int> blockA = () => throw new OperationCanceledException("a");
            Func<int> blockB = () => throw new OperationCanceledException("b");

            var builderA = TryBuilder.Do(blockA).CatchCancellation(ex => logA.Add("A:" + ex.Message));
            var builderB = TryBuilder.Do(blockB).CatchCancellation(ex => logB.Add("B:" + ex.Message));

            var resultA = builderA.Execute();
            var resultB = builderB.Execute();

            Assert.IsTrue(resultA.IsCanceled);
            Assert.IsTrue(resultB.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "A:a" }, logA);
            CollectionAssert.AreEqual(new List<string> { "B:b" }, logB);
        }

        [TestMethod]
        public void Execute_BuilderWithoutHandlerCreatedAfterAnotherWithHandler_StillPropagates_Test()
        {
            var logA = new List<string>();
            var original = new OperationCanceledException("b");

            Func<int> blockA = () => throw new OperationCanceledException("a");
            Func<int> blockB = () => throw original;

            var builderA = TryBuilder.Do(blockA).CatchCancellation(ex => logA.Add("A"));
            var builderB = TryBuilder.Do(blockB);

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builderB.Execute();
            });
            var resultA = builderA.Execute();

            Assert.AreSame(original, thrown);
            Assert.IsTrue(resultA.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "A" }, logA);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_CanceledWhileBackoffWaitRuns_HandlersRun_NoFurtherAttempts_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var log = new List<string>();

            var transient = new InvalidOperationException("transient");

            Func<CancellationToken, Task<int>> tryBlock = ct =>
            {
                attempts++;
                cts.CancelAfter(TimeSpan.FromMilliseconds(50));

                throw transient;
            };

            var stopwatch = Stopwatch.StartNew();
            var result = await TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptions(3, TimeSpan.FromSeconds(30)))
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();
            stopwatch.Stop();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(transient, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
            Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(10), "the 30 s backoff must have been interrupted");
        }

        [TestMethod]
        public void Execute_Retry_CanceledWhileBackoffWaitRuns_HandlersRun_NoFurtherAttempts_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var log = new List<string>();

            var transient = new InvalidOperationException("transient");

            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;
                cts.CancelAfter(TimeSpan.FromMilliseconds(50));

                throw transient;
            };

            var stopwatch = Stopwatch.StartNew();
            var result = TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptions(3, TimeSpan.FromSeconds(30)))
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .Execute();
            stopwatch.Stop();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(transient, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
            Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(10), "the 30 s backoff must have been interrupted");
        }

        [TestMethod]
        public async Task ExecuteAsync_TokenAwareHandlerAwaitsCanceledToken_TaskCanceledPropagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var token = cts.Token;
            var log = new List<string>();

            Func<CancellationToken, Task<int>> tryBlock = ct => throw new OperationCanceledException("foreign");
            Func<OperationCanceledException, CancellationToken, Task> awaitsCanceledToken = async (ex, ct) =>
            {
                log.Add("awaiting");
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
                log.Add("after-await");
            };

            var builder = TryBuilder.Do(tryBlock, token)
                .CatchCancellation(ex => log.Add("first"))
                .CatchCancellation(awaitsCanceledToken)
                .CatchCancellation(ex => log.Add("third"))
                .Finally(() => log.Add("finally"));

            await Assert.ThrowsExceptionAsync<TaskCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            CollectionAssert.AreEqual(new List<string> { "first", "awaiting", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_ActionHandlerThrowsInvalidOperationSynchronously_SameInstancePropagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var handlerFailure = new InvalidOperationException("handler-failed");

            Action<OperationCanceledException> failing = ex =>
            {
                log.Add("failing");

                throw handlerFailure;
            };
            Func<Task<int>> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("first"))
                .CatchCancellation(failing)
                .CatchCancellation(ex => log.Add("third"))
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "first", "failing", "finally" }, log);
        }

        [TestMethod]
        [Timeout(5000)]
        public async Task ExecuteAsync_HandlerRegistersAnotherHandler_Terminates_NewHandlerNotRunInThisExecution_Test()
        {
            var log = new List<string>();
            Func<Task<int>> tryBlock = () => throw new OperationCanceledException("cancelled");

            TryBuilderAsync<int> builder = null;
            builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex =>
                {
                    log.Add("first");
                    builder.CatchCancellation(late => log.Add("late"));
                });

            var result = await builder.ExecuteAsync();

            Assert.IsTrue(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "first" }, log);
        }

        [TestMethod]
        [Timeout(5000)]
        public async Task ExecuteAsync_HandlerRegistersItself_Terminates_RunsExactlyOnce_Test()
        {
            var invocations = 0;
            Func<Task<int>> tryBlock = () => throw new OperationCanceledException("cancelled");

            TryBuilderAsync<int> builder = TryBuilder.Do(tryBlock);
            Action<OperationCanceledException> selfRegistering = null;
            selfRegistering = ex =>
            {
                invocations++;
                builder.CatchCancellation(selfRegistering);
            };
            builder.CatchCancellation(selfRegistering);

            var result = await builder.ExecuteAsync();

            Assert.IsTrue(result.IsCanceled);
            Assert.AreEqual(1, invocations);
        }

        [TestMethod]
        [Timeout(5000)]
        public void Execute_HandlerRegistersAnotherHandler_Terminates_NewHandlerNotRunInThisExecution_Test()
        {
            var log = new List<string>();
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            TryBuilderSync<int> builder = null;
            builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex =>
                {
                    log.Add("first");
                    builder.CatchCancellation(late => log.Add("late"));
                });

            var result = builder.Execute();

            Assert.IsTrue(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "first" }, log);
        }

        [TestMethod]
        [Timeout(5000)]
        public void Execute_HandlerRegistersItself_Terminates_RunsExactlyOnce_Test()
        {
            var invocations = 0;
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            TryBuilderSync<int> builder = TryBuilder.Do(tryBlock);
            Action<OperationCanceledException> selfRegistering = null;
            selfRegistering = ex =>
            {
                invocations++;
                builder.CatchCancellation(selfRegistering);
            };
            builder.CatchCancellation(selfRegistering);

            var result = builder.Execute();

            Assert.IsTrue(result.IsCanceled);
            Assert.AreEqual(1, invocations);
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellationGenericTaskOverload_IsNotObsoleteOrHidden_Test()
        {
            var method = FindGenericTaskOverload(typeof(TryBuilderSync<int>), false);

            AssertGenericTaskOverloadShape(method, false);

            Assert.IsNull(Attribute.GetCustomAttribute(method, typeof(ObsoleteAttribute)));
            Assert.IsNull(Attribute.GetCustomAttribute(method, typeof(EditorBrowsableAttribute)));
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellationGenericTokenTaskOverload_IsNotObsoleteOrHidden_Test()
        {
            var method = FindGenericTaskOverload(typeof(TryBuilderSync<int>), true);

            AssertGenericTaskOverloadShape(method, true);

            Assert.IsNull(Attribute.GetCustomAttribute(method, typeof(ObsoleteAttribute)));
            Assert.IsNull(Attribute.GetCustomAttribute(method, typeof(EditorBrowsableAttribute)));
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellation_NonGenericFuncTaskOverload_DoesNotExist_Test()
        {
            var method = FindNonGenericCatchCancellation(typeof(TryBuilderSync<int>), typeof(Func<OperationCanceledException, Task>));

            Assert.IsNull(method);
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellation_NonGenericFuncTokenTaskOverload_DoesNotExist_Test()
        {
            var method = FindNonGenericCatchCancellation(typeof(TryBuilderSync<int>), typeof(Func<OperationCanceledException, CancellationToken, Task>));

            Assert.IsNull(method);
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellation_HasFourUntypedAndFourTypedOverloads_NoneObsoleteOrHidden_Test()
        {
            var overloads = Array.FindAll(
                typeof(TryBuilderSync<int>).GetMethods(BindingFlags.Public | BindingFlags.Instance),
                m => m.Name == "CatchCancellation");
            var actionOverloads = Array.FindAll(overloads, m => !m.IsGenericMethodDefinition);
            var genericOverloads = Array.FindAll(overloads, m => m.IsGenericMethodDefinition);
            var untypedTaskOverload = FindGenericTaskOverload(typeof(TryBuilderSync<int>), false);
            var untypedTokenTaskOverload = FindGenericTaskOverload(typeof(TryBuilderSync<int>), true);
            var typedOverloads = Array.FindAll(genericOverloads, m => !m.Equals(untypedTaskOverload) && !m.Equals(untypedTokenTaskOverload));

            Assert.AreEqual(8, overloads.Length);
            Assert.AreEqual(2, actionOverloads.Length);
            Assert.AreEqual(6, genericOverloads.Length);
            Assert.AreEqual(4, typedOverloads.Length);

            var actionHandlerTypes = new List<Type>();
            foreach (var overload in actionOverloads)
            {
                var parameters = overload.GetParameters();

                Assert.AreEqual(1, parameters.Length);
                actionHandlerTypes.Add(parameters[0].ParameterType);
            }

            CollectionAssert.AreEquivalent(
                new[] { typeof(Action<OperationCanceledException>), typeof(Action<OperationCanceledException, CancellationToken>) },
                actionHandlerTypes);

            AssertGenericTaskOverloadShape(untypedTaskOverload, false);
            AssertGenericTaskOverloadShape(untypedTokenTaskOverload, true);
            AssertTypedCancellationOverloads(typedOverloads, new[] { 0, 1, 2, 3 });

            foreach (var overload in overloads)
            {
                Assert.IsNull(Attribute.GetCustomAttribute(overload, typeof(ObsoleteAttribute)));
                Assert.IsNull(Attribute.GetCustomAttribute(overload, typeof(EditorBrowsableAttribute)));
            }
        }

        [TestMethod]
        public void TryBuilderAsync_CatchCancellation_HasThreeUntypedAndThreeTypedOverloads_NoneObsoleteOrHidden_Test()
        {
            var overloads = Array.FindAll(
                typeof(TryBuilderAsync<int>).GetMethods(BindingFlags.Public | BindingFlags.Instance),
                m => m.Name == "CatchCancellation");
            var untypedOverloads = Array.FindAll(overloads, m => !m.IsGenericMethodDefinition);
            var typedOverloads = Array.FindAll(overloads, m => m.IsGenericMethodDefinition);

            Assert.AreEqual(6, overloads.Length);
            Assert.AreEqual(3, untypedOverloads.Length);
            Assert.AreEqual(3, typedOverloads.Length);
            Assert.IsNotNull(FindNonGenericCatchCancellation(typeof(TryBuilderAsync<int>), typeof(Func<OperationCanceledException, Task>)));
            Assert.IsNotNull(FindNonGenericCatchCancellation(typeof(TryBuilderAsync<int>), typeof(Func<OperationCanceledException, CancellationToken, Task>)));
            Assert.IsNotNull(FindNonGenericCatchCancellation(typeof(TryBuilderAsync<int>), typeof(Action<OperationCanceledException>)));

            AssertTypedCancellationOverloads(typedOverloads, new[] { 0, 2, 3 });

            foreach (var overload in overloads)
            {
                Assert.IsNull(Attribute.GetCustomAttribute(overload, typeof(ObsoleteAttribute)));
                Assert.IsNull(Attribute.GetCustomAttribute(overload, typeof(EditorBrowsableAttribute)));
            }
        }

        [TestMethod]
        public async Task ExecuteAsync_FallbackCancellationHandlerThrowsInvalidOperation_Propagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var handlerFailure = new InvalidOperationException("handler-failed");
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;
            Action<OperationCanceledException> failing = ex =>
            {
                log.Add("failing");

                throw handlerFailure;
            };

            var builder = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation(failing)
                .CatchCancellation(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "failing", "finally" }, log);
        }

        [TestMethod]
        public void Execute_FallbackCancellationHandlerThrowsInvalidOperation_Propagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var handlerFailure = new InvalidOperationException("handler-failed");
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;
            Action<OperationCanceledException> failing = ex =>
            {
                log.Add("failing");

                throw handlerFailure;
            };

            var builder = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation(failing)
                .CatchCancellation(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "failing", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_FallbackCancellationHandlerRethrowsReceivedInstance_PropagatesSameInstance_RunsOnce_Test()
        {
            var log = new List<string>();
            var invocations = 0;
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;
            Action<OperationCanceledException> rethrowing = ex =>
            {
                invocations++;

                throw ex;
            };

            var builder = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation(rethrowing)
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(fromFallback, thrown);
            Assert.AreEqual(1, invocations);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public void Execute_FallbackCancellationHandlerRethrowsReceivedInstance_PropagatesSameInstance_RunsOnce_Test()
        {
            var log = new List<string>();
            var invocations = 0;
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;
            Action<OperationCanceledException> rethrowing = ex =>
            {
                invocations++;

                throw ex;
            };

            var builder = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation(rethrowing)
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(fromFallback, thrown);
            Assert.AreEqual(1, invocations);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_FallbackThrowsAllCancellationAggregate_ResultCarriesAggregate_NotCanceled_Test()
        {
            var log = new List<string>();
            var aggregate = new AggregateException(new OperationCanceledException("inner"));
            var original = new InvalidOperationException("boom");

            Func<Task<int>> tryBlock = () => throw original;
            Func<int> fallback = () => throw aggregate;

            var result = await TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(aggregate, result.Exception);
            Assert.AreSame(original, result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_FallbackThrowsAllCancellationAggregate_ResultCarriesAggregate_NotCanceled_Test()
        {
            var log = new List<string>();
            var aggregate = new AggregateException(new OperationCanceledException("inner"));
            var original = new InvalidOperationException("boom");

            Func<int> tryBlock = () => throw original;
            Func<int> fallback = () => throw aggregate;

            var result = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(aggregate, result.Exception);
            Assert.AreSame(original, result.OriginalException);
            Assert.IsFalse(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_Retry_TryBlockAlwaysThrowsAllCancellationAggregate_RetriedThreeTimes_CatchRunsOnce_Test()
        {
            var attempts = 0;
            var onRetryCalls = 0;
            var log = new List<string>();
            AggregateException last = null;

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.OnRetry = (attempt, ex) => onRetryCalls++;

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;
                last = new AggregateException(new OperationCanceledException("inner"));

                throw last;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .Catch<AggregateException>(ex => log.Add("catch-aggregate"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(3, attempts);
            Assert.AreEqual(3, onRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(last, result.Exception);
            Assert.IsFalse(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "catch-aggregate", "finally" }, log);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_Retry_TryBlockAlwaysThrowsAllCancellationAggregate_RetriedThreeTimes_CatchRunsOnce_Test()
        {
            var attempts = 0;
            var onRetryCalls = 0;
            var log = new List<string>();
            AggregateException last = null;

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.OnRetry = (attempt, ex) => onRetryCalls++;

            Func<int> tryBlock = () =>
            {
                attempts++;
                last = new AggregateException(new OperationCanceledException("inner"));

                throw last;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .Catch<AggregateException>(ex => log.Add("catch-aggregate"))
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(3, attempts);
            Assert.AreEqual(3, onRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(last, result.Exception);
            Assert.IsFalse(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "catch-aggregate", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_ShouldRetryOnThrowsAllCancellationAggregate_CatchAndFallbackRun_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var caught = new List<Exception>();
            var aggregate = new AggregateException(new OperationCanceledException("should-retry-cancelled"));

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw aggregate;

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw new InvalidOperationException("first-attempt");
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .Catch<Exception>(ex => { log.Add("catch-exception"); caught.Add(ex); })
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(99, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsFalse(result.IsCanceled);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(1, caught.Count);
            Assert.AreSame(aggregate, caught[0]);
            CollectionAssert.AreEqual(new List<string> { "catch-exception", "fallback", "finally" }, log);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_ShouldRetryOnThrowsAllCancellationAggregate_CatchAndFallbackRun_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var caught = new List<Exception>();
            var aggregate = new AggregateException(new OperationCanceledException("should-retry-cancelled"));

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw aggregate;

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw new InvalidOperationException("first-attempt");
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .Catch<Exception>(ex => { log.Add("catch-exception"); caught.Add(ex); })
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(99, result.Value);
            Assert.IsNull(result.Exception);
            Assert.IsFalse(result.IsCanceled);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(1, caught.Count);
            Assert.AreSame(aggregate, caught[0]);
            CollectionAssert.AreEqual(new List<string> { "catch-exception", "fallback", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_NoCatchCancellation_FallbackThrowsOperationCanceled_PropagatesSameInstance_FinallyRuns_Test()
        {
            var log = new List<string>();
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;

            var builder = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(fromFallback, thrown);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_FallbackThrowsOperationCanceled_PropagatesSameInstance_FinallyRuns_Test()
        {
            var log = new List<string>();
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;

            var builder = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(fromFallback, thrown);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_CanceledInsideTryBlockThenAggregateOfHeldCancellation_SingleAttempt_ResultCarriesHeldInstance_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var onRetryCalls = 0;
            var log = new List<string>();
            var heldCancellation = new OperationCanceledException("held");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.OnRetry = (attempt, ex) => onRetryCalls++;

            Func<CancellationToken, Task<int>> tryBlock = ct =>
            {
                attempts++;
                cts.Cancel();

                throw new AggregateException(heldCancellation);
            };

            var result = await TryBuilder.Do(tryBlock, cts.Token)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<AggregateException>(ex => log.Add("catch-aggregate"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(0, onRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(heldCancellation, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_CanceledInsideTryBlockThenAggregateOfHeldCancellation_SingleAttempt_ResultCarriesHeldInstance_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var onRetryCalls = 0;
            var log = new List<string>();
            var heldCancellation = new OperationCanceledException("held");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.OnRetry = (attempt, ex) => onRetryCalls++;

            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;
                cts.Cancel();

                throw new AggregateException(heldCancellation);
            };

            var result = TryBuilder.Do(tryBlock, cts.Token)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch<AggregateException>(ex => log.Add("catch-aggregate"))
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(0, onRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(heldCancellation, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchHandlerThrowsAllCancellationAggregate_PropagatesSameInstance_FallbackAndCancellationHandlersNotRun_FinallyRuns_Test()
        {
            var log = new List<string>();
            var aggregate = new AggregateException(new OperationCanceledException("inner"));

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Action<InvalidOperationException> catchHandler = ex =>
            {
                log.Add("catch-ioe");

                throw aggregate;
            };

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch(catchHandler)
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = await Assert.ThrowsExceptionAsync<AggregateException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(aggregate, thrown);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchHandlerThrowsAllCancellationAggregate_PropagatesSameInstance_FallbackAndCancellationHandlersNotRun_FinallyRuns_Test()
        {
            var log = new List<string>();
            var aggregate = new AggregateException(new OperationCanceledException("inner"));

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Action<InvalidOperationException> catchHandler = ex =>
            {
                log.Add("catch-ioe");

                throw aggregate;
            };

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Catch(catchHandler)
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<AggregateException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(aggregate, thrown);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_FallbackThrowsOperationCanceled_TwoHandlers_RunInOrderWithSameInstance_ResultCarriesIt_Test()
        {
            var log = new List<string>();
            var received = new List<OperationCanceledException>();
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;

            var result = await TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation(ex => { log.Add("first"); received.Add(ex); })
                .CatchCancellation(ex => { log.Add("second"); received.Add(ex); })
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(fromFallback, result.Exception);
            Assert.AreEqual(2, received.Count);
            Assert.AreSame(fromFallback, received[0]);
            Assert.AreSame(fromFallback, received[1]);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "first", "second", "finally" }, log);
        }

        [TestMethod]
        public void Execute_FallbackThrowsOperationCanceled_TwoHandlers_RunInOrderWithSameInstance_ResultCarriesIt_Test()
        {
            var log = new List<string>();
            var received = new List<OperationCanceledException>();
            var fromFallback = new OperationCanceledException("fallback-cancelled");

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw fromFallback;

            var result = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation(ex => { log.Add("first"); received.Add(ex); })
                .CatchCancellation(ex => { log.Add("second"); received.Add(ex); })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(fromFallback, result.Exception);
            Assert.AreEqual(2, received.Count);
            Assert.AreSame(fromFallback, received[0]);
            Assert.AreSame(fromFallback, received[1]);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "first", "second", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_CanceledInSecondAttemptAfterFailure_BackoffCancelled_ResultCarriesSecondFailure_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var secondFailure = new InvalidOperationException("second-attempt");

            Func<CancellationToken, Task<int>> tryBlock = ct =>
            {
                attempts++;

                if (attempts == 1)
                    throw firstFailure;

                cts.Cancel();

                throw secondFailure;
            };

            var stopwatch = Stopwatch.StartNew();
            var result = await TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptionsWithLongSecondBackoff())
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();
            stopwatch.Stop();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.IsInstanceOfType(result.Exception, typeof(OperationCanceledException));
            Assert.AreSame(secondFailure, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
            Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(10), "the 30 s backoff must have been interrupted");
        }

        [TestMethod]
        public void Execute_Retry_CanceledInSecondAttemptAfterFailure_BackoffCancelled_ResultCarriesSecondFailure_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var secondFailure = new InvalidOperationException("second-attempt");

            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;

                if (attempts == 1)
                    throw firstFailure;

                cts.Cancel();

                throw secondFailure;
            };

            var stopwatch = Stopwatch.StartNew();
            var result = TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptionsWithLongSecondBackoff())
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .Execute();
            stopwatch.Stop();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.IsInstanceOfType(result.Exception, typeof(OperationCanceledException));
            Assert.AreSame(secondFailure, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
            Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(10), "the 30 s backoff must have been interrupted");
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_SecondAttemptThrowsAllCancellationAggregate_ResultCarriesInnerCancellation_OriginalIsFirstFailure_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var cancellation = new OperationCanceledException("second-attempt-cancelled");

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                if (attempts == 1)
                    throw firstFailure;

                throw new AggregateException(cancellation);
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(cancellation, result.Exception);
            Assert.AreSame(firstFailure, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_SecondAttemptThrowsAllCancellationAggregate_ResultCarriesInnerCancellation_OriginalIsFirstFailure_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var cancellation = new OperationCanceledException("second-attempt-cancelled");

            Func<int> tryBlock = () =>
            {
                attempts++;

                if (attempts == 1)
                    throw firstFailure;

                throw new AggregateException(cancellation);
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(cancellation, result.Exception);
            Assert.AreSame(firstFailure, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_ShouldRetryOnThrowsCancellationAfterFailure_ResultCarriesCancellation_OriginalIsFirstFailure_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var shouldRetryCancellation = new OperationCanceledException("should-retry-cancelled");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw shouldRetryCancellation;

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw firstFailure;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(shouldRetryCancellation, result.Exception);
            Assert.AreSame(firstFailure, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_ShouldRetryOnThrowsCancellationAfterFailure_ResultCarriesCancellation_OriginalIsFirstFailure_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var shouldRetryCancellation = new OperationCanceledException("should-retry-cancelled");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw shouldRetryCancellation;

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw firstFailure;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(shouldRetryCancellation, result.Exception);
            Assert.AreSame(firstFailure, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_RandomProviderThrowsCancellationAfterFailure_ResultCarriesCancellation_OriginalIsFirstFailure_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var received = new List<OperationCanceledException>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var randomCancellation = new OperationCanceledException("random-provider-cancelled");

            var options = new TryRetryOptions
            {
                MaxAttempts = 3,
                BaseDelay = TimeSpan.Zero,
                Strategy = TryRetryBackoffStrategy.Fixed,
                UseJitter = true,
                RandomProvider = () => throw randomCancellation
            };

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw firstFailure;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => { log.Add("cancel"); received.Add(ex); })
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(randomCancellation, result.Exception);
            Assert.AreSame(firstFailure, result.OriginalException);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(randomCancellation, received[0]);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_RandomProviderThrowsCancellationAfterFailure_ResultCarriesCancellation_OriginalIsFirstFailure_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var received = new List<OperationCanceledException>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var randomCancellation = new OperationCanceledException("random-provider-cancelled");

            var options = new TryRetryOptions
            {
                MaxAttempts = 3,
                BaseDelay = TimeSpan.Zero,
                Strategy = TryRetryBackoffStrategy.Fixed,
                UseJitter = true,
                RandomProvider = () => throw randomCancellation
            };

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw firstFailure;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => { log.Add("cancel"); received.Add(ex); })
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(randomCancellation, result.Exception);
            Assert.AreSame(firstFailure, result.OriginalException);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(randomCancellation, received[0]);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_ShouldRetryOnThrowsAllCancellationAggregateOnSecondCall_ResultCarriesInnerCancellation_OriginalIsSecondFailure_Test()
        {
            var attempts = 0;
            var shouldRetryCalls = 0;
            var log = new List<string>();
            var received = new List<OperationCanceledException>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var secondFailure = new InvalidOperationException("second-attempt");
            var cancellation = new OperationCanceledException("should-retry-cancelled");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure =>
            {
                shouldRetryCalls++;

                if (shouldRetryCalls == 1)
                    return true;

                throw new AggregateException(cancellation);
            };

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw attempts == 1 ? firstFailure : secondFailure;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => { log.Add("cancel"); received.Add(ex); })
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(2, shouldRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(cancellation, result.Exception);
            Assert.AreSame(secondFailure, result.OriginalException);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(cancellation, received[0]);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_Retry_ShouldRetryOnThrowsAllCancellationAggregateOnSecondCall_ResultCarriesInnerCancellation_OriginalIsSecondFailure_Test()
        {
            var attempts = 0;
            var shouldRetryCalls = 0;
            var log = new List<string>();
            var received = new List<OperationCanceledException>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var secondFailure = new InvalidOperationException("second-attempt");
            var cancellation = new OperationCanceledException("should-retry-cancelled");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure =>
            {
                shouldRetryCalls++;

                if (shouldRetryCalls == 1)
                    return true;

                throw new AggregateException(cancellation);
            };

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw attempts == 1 ? firstFailure : secondFailure;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => { log.Add("cancel"); received.Add(ex); })
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.AreEqual(2, shouldRetryCalls);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(cancellation, result.Exception);
            Assert.AreSame(secondFailure, result.OriginalException);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(cancellation, received[0]);
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_RetryExhausted_NoFallback_FailedResultWithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var secondFailure = new InvalidOperationException("second-attempt");

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw attempts == 1 ? firstFailure : secondFailure;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(2, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"))
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(secondFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_RetryExhausted_NoFallback_FailedResultWithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-attempt");
            var secondFailure = new InvalidOperationException("second-attempt");

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw attempts == 1 ? firstFailure : secondFailure;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(2, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"))
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(secondFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_ShouldRetryOnReturnsFalse_NoFallback_FailedResultWithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var failure = new InvalidOperationException("not-retryable");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = candidate => false;

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw failure;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(failure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_ShouldRetryOnReturnsFalse_NoFallback_FailedResultWithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var failure = new InvalidOperationException("not-retryable");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = candidate => false;

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw failure;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(failure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_SameBuilderExecutedTwice_SecondResultDoesNotCarryEarlierFailure_Test()
        {
            var calls = 0;
            var log = new List<string>();
            var firstAttemptFailure = new InvalidOperationException("first-attempt");
            var secondAttemptFailure = new InvalidOperationException("second-attempt");
            var firstRunCancellation = new OperationCanceledException("first-run-cancelled");
            var secondRunCancellation = new OperationCanceledException("second-run-cancelled");

            Func<Task<int>> tryBlock = () =>
            {
                calls++;

                if (calls == 1)
                    throw firstAttemptFailure;

                if (calls == 2)
                    throw secondAttemptFailure;

                if (calls == 3)
                    throw firstRunCancellation;

                throw secondRunCancellation;
            };

            var builder = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"));

            var firstResult = await builder.ExecuteAsync();
            var secondResult = await builder.ExecuteAsync();

            Assert.AreEqual(4, calls);
            Assert.IsFalse(firstResult.Succeeded);
            Assert.IsTrue(firstResult.IsCanceled);
            Assert.AreSame(firstRunCancellation, firstResult.Exception);
            Assert.AreSame(secondAttemptFailure, firstResult.OriginalException);
            Assert.IsFalse(secondResult.Succeeded);
            Assert.IsTrue(secondResult.IsCanceled);
            Assert.AreSame(secondRunCancellation, secondResult.Exception);
            Assert.IsNull(secondResult.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "cancel" }, log);
        }

        [TestMethod]
        public void Execute_Retry_SameBuilderExecutedTwice_SecondResultDoesNotCarryEarlierFailure_Test()
        {
            var calls = 0;
            var log = new List<string>();
            var firstAttemptFailure = new InvalidOperationException("first-attempt");
            var secondAttemptFailure = new InvalidOperationException("second-attempt");
            var firstRunCancellation = new OperationCanceledException("first-run-cancelled");
            var secondRunCancellation = new OperationCanceledException("second-run-cancelled");

            Func<int> tryBlock = () =>
            {
                calls++;

                if (calls == 1)
                    throw firstAttemptFailure;

                if (calls == 2)
                    throw secondAttemptFailure;

                if (calls == 3)
                    throw firstRunCancellation;

                throw secondRunCancellation;
            };

            var builder = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"));

            var firstResult = builder.Execute();
            var secondResult = builder.Execute();

            Assert.AreEqual(4, calls);
            Assert.IsFalse(firstResult.Succeeded);
            Assert.IsTrue(firstResult.IsCanceled);
            Assert.AreSame(firstRunCancellation, firstResult.Exception);
            Assert.AreSame(secondAttemptFailure, firstResult.OriginalException);
            Assert.IsFalse(secondResult.Succeeded);
            Assert.IsTrue(secondResult.IsCanceled);
            Assert.AreSame(secondRunCancellation, secondResult.Exception);
            Assert.IsNull(secondResult.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel", "cancel" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_ConcurrentRunsOfOneBuilder_EachResultCarriesItsOwnOriginalException_Test()
        {
            var failureOfFirstRun = new InvalidOperationException("first-run-failure");
            var failureOfSecondRun = new InvalidOperationException("second-run-failure");
            var cancellationOfFirstRun = new OperationCanceledException("first-run-cancelled");
            var cancellationOfSecondRun = new OperationCanceledException("second-run-cancelled");
            var firstRunAtGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = 0;
            var handled = 0;

            Func<Task<int>> tryBlock = async () =>
            {
                switch (Interlocked.Increment(ref calls))
                {
                    case 1:
                        throw failureOfFirstRun;
                    case 2:
                        firstRunAtGate.SetResult(true);
                        await gate.Task;

                        throw cancellationOfFirstRun;
                    case 3:
                        throw failureOfSecondRun;
                    default:
                        throw cancellationOfSecondRun;
                }
            };

            var builder = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .CatchCancellation(ex => { Interlocked.Increment(ref handled); });

            var firstRun = builder.ExecuteAsync();

            await firstRunAtGate.Task.WaitAsync(TimeSpan.FromSeconds(10));

            try
            {
                var secondResult = await builder.ExecuteAsync().WaitAsync(TimeSpan.FromSeconds(10));

                Assert.IsFalse(secondResult.Succeeded);
                Assert.IsTrue(secondResult.IsCanceled);
                Assert.AreSame(cancellationOfSecondRun, secondResult.Exception);
                Assert.AreSame(failureOfSecondRun, secondResult.OriginalException);
            }
            finally
            {
                gate.TrySetResult(true);
            }

            var firstResult = await firstRun.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.IsFalse(firstResult.Succeeded);
            Assert.IsTrue(firstResult.IsCanceled);
            Assert.AreSame(cancellationOfFirstRun, firstResult.Exception);
            Assert.AreSame(failureOfFirstRun, firstResult.OriginalException);
            Assert.AreEqual(4, calls);
            Assert.AreEqual(2, handled);
        }

        [TestMethod]
        public async Task ExecuteAsync_Retry_FirstAttemptThrowsMixedAggregate_SecondThrowsCancellation_OriginalIsAggregate_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var mixed = new AggregateException(
                new InvalidOperationException("inner-failure"),
                new OperationCanceledException("inner-cancelled"));
            var cancellation = new OperationCanceledException("second-attempt-cancelled");

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                if (attempts == 1)
                    throw mixed;

                throw cancellation;
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"))
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(cancellation, result.Exception);
            Assert.AreSame(mixed, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel" }, log);
        }

        [TestMethod]
        public void Execute_Retry_FirstAttemptThrowsMixedAggregate_SecondThrowsCancellation_OriginalIsAggregate_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var mixed = new AggregateException(
                new InvalidOperationException("inner-failure"),
                new OperationCanceledException("inner-cancelled"));
            var cancellation = new OperationCanceledException("second-attempt-cancelled");

            Func<int> tryBlock = () =>
            {
                attempts++;

                if (attempts == 1)
                    throw mixed;

                throw cancellation;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero))
                .CatchCancellation(ex => log.Add("cancel"))
                .Execute();

            Assert.AreEqual(2, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(cancellation, result.Exception);
            Assert.AreSame(mixed, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "cancel" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_ShouldRetryOnThrows_NoFallback_ResultCarriesThrownException_WithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var shouldRetryFailure = new InvalidOperationException("should-retry-failed");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw shouldRetryFailure;

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw new InvalidOperationException("first-attempt");
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(shouldRetryFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_ShouldRetryOnThrows_NoFallback_ResultCarriesThrownException_WithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var shouldRetryFailure = new InvalidOperationException("should-retry-failed");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw shouldRetryFailure;

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw new InvalidOperationException("first-attempt");
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(shouldRetryFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_RandomProviderThrows_NoFallback_ResultCarriesThrownException_WithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var randomFailure = new InvalidOperationException("random-provider-failed");

            var options = new TryRetryOptions
            {
                MaxAttempts = 3,
                BaseDelay = TimeSpan.FromMilliseconds(10),
                Strategy = TryRetryBackoffStrategy.Fixed,
                UseJitter = true,
                RandomProvider = () => throw randomFailure
            };

            Func<Task<int>> tryBlock = () =>
            {
                attempts++;

                throw new InvalidOperationException("first-attempt");
            };

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .ExecuteAsync();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(randomFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_RandomProviderThrows_NoFallback_ResultCarriesThrownException_WithoutOriginalException_Test()
        {
            var attempts = 0;
            var log = new List<string>();
            var randomFailure = new InvalidOperationException("random-provider-failed");

            var options = new TryRetryOptions
            {
                MaxAttempts = 3,
                BaseDelay = TimeSpan.FromMilliseconds(10),
                Strategy = TryRetryBackoffStrategy.Fixed,
                UseJitter = true,
                RandomProvider = () => throw randomFailure
            };

            Func<int> tryBlock = () =>
            {
                attempts++;

                throw new InvalidOperationException("first-attempt");
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(randomFailure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_ShouldRetryOnThrows_FallbackThrows_OriginalIsShouldRetryFailure_Test()
        {
            var log = new List<string>();
            var shouldRetryFailure = new InvalidOperationException("should-retry-failed");
            var fallbackFailure = new InvalidOperationException("fallback-failed");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw shouldRetryFailure;

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("first-attempt");
            Func<int> fallback = () => throw fallbackFailure;

            var result = await TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Fallback(fallback)
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(fallbackFailure, result.Exception);
            Assert.AreSame(shouldRetryFailure, result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_ShouldRetryOnThrows_FallbackThrows_OriginalIsShouldRetryFailure_Test()
        {
            var log = new List<string>();
            var shouldRetryFailure = new InvalidOperationException("should-retry-failed");
            var fallbackFailure = new InvalidOperationException("fallback-failed");

            var options = NewRetryOptions(3, TimeSpan.Zero);
            options.ShouldRetryOn = failure => throw shouldRetryFailure;

            Func<int> tryBlock = () => throw new InvalidOperationException("first-attempt");
            Func<int> fallback = () => throw fallbackFailure;

            var result = TryBuilder.Do(tryBlock)
                .Retry(options)
                .CatchCancellation(ex => log.Add("cancel"))
                .Fallback(fallback)
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(fallbackFailure, result.Exception);
            Assert.AreSame(shouldRetryFailure, result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationRegistered_FallbackRethrowsTryBlockFailure_ResultCarriesItWithoutOriginalException_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("try-block-failed");

            Func<Task<int>> tryBlock = () => throw failure;
            Func<int> fallback = () => throw failure;

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Fallback(fallback)
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(failure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public void Execute_CatchCancellationRegistered_FallbackRethrowsTryBlockFailure_ResultCarriesItWithoutOriginalException_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("try-block-failed");

            Func<int> tryBlock = () => throw failure;
            Func<int> fallback = () => throw failure;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("cancel"))
                .Fallback(fallback)
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(failure, result.Exception);
            Assert.IsNull(result.OriginalException);
            Assert.AreEqual(0, log.Count);
        }

        [TestMethod]
        public void Execute_CatchCancellationExpressionBodiedThrowOnlyLambda_BindsToActionOverload_HandlerExceptionPropagates_Test()
        {
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => throw new InvalidOperationException("handler-failed"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreEqual("handler-failed", thrown.Message);
        }

        [TestMethod]
        public void Execute_CatchCancellationTokenThrowOnlyLambda_BindsToActionOverload_HandlerExceptionPropagates_Test()
        {
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation((ex, ct) => throw new InvalidOperationException("token-handler-failed"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreEqual("token-handler-failed", thrown.Message);
        }

        [TestMethod]
        public void Execute_CatchCancellationBlockBodiedThrowOnlyLambda_BindsToActionOverload_HandlerExceptionPropagates_Test()
        {
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => { throw new InvalidOperationException("block-handler-failed"); });

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreEqual("block-handler-failed", thrown.Message);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncLambdaThrowsAfterAwait_SameInstancePropagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("async-handler-failed");
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(async ex =>
                {
                    await Task.Yield();

                    throw failure;
                })
                .CatchCancellation(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(failure, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncTokenLambdaThrowsAfterAwait_SameInstancePropagates_FinallyRuns_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("async-token-handler-failed");
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(async (ex, ct) =>
                {
                    await Task.Yield();

                    throw failure;
                })
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(failure, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncVoidMethodGroup_IsAccepted_ReturnsCanceledResult_Test()
        {
            var original = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw original;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(AsyncVoidCancellationHandler)
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationAsyncVoidMethodGroup_IsAccepted_ReturnsCanceledResult_Test()
        {
            var original = new OperationCanceledException("cancelled");
            Func<Task<int>> tryBlock = () => throw original;

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(AsyncVoidCancellationHandler)
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
        }

        [TestMethod]
        public void Execute_CatchCancellationMulticastWithAsyncVoid_IsAccepted_SyncTargetRuns_ReturnsCanceledResult_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw original;

            Action<OperationCanceledException> multicast = AsyncVoidCancellationHandler;
            multicast += ex => log.Add("sync-handler");

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(multicast)
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "sync-handler", "finally" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationMulticastWithAsyncVoid_IsAccepted_SyncTargetRuns_ReturnsCanceledResult_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("cancelled");
            Func<Task<int>> tryBlock = () => throw original;

            Action<OperationCanceledException> multicast = AsyncVoidCancellationHandler;
            multicast += ex => log.Add("sync-handler");

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(multicast)
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "sync-handler", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationSyncMethodGroup_IsAccepted_HandlerRuns_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw original;

            void RecordCancellation(OperationCanceledException canceled) => log.Add("handled");

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(RecordCancellation)
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "handled" }, log);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationSyncMethodGroup_IsAccepted_HandlerRuns_Test()
        {
            var log = new List<string>();
            var original = new OperationCanceledException("cancelled");
            Func<Task<int>> tryBlock = () => throw original;

            void RecordCancellation(OperationCanceledException canceled) => log.Add("handled");

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(RecordCancellation)
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "handled" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationSyncHandlerStartingAsyncLambdaInternally_IsAccepted_ReturnsCanceledResult_Test()
        {
            var original = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw original;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => { _ = Task.Run(async () => await Task.Yield()); })
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchCancellationSyncHandlerStartingAsyncLambdaInternally_IsAccepted_ReturnsCanceledResult_Test()
        {
            var original = new OperationCanceledException("cancelled");
            Func<Task<int>> tryBlock = () => throw original;

            var result = await TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => { _ = Task.Run(async () => await Task.Yield()); })
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(original, result.Exception);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncLambda_HandlerCompletesBeforeFinallyAndExecuteReturns_Test()
        {
            var log = new List<string>();
            var received = new List<OperationCanceledException>();
            var canceled = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw canceled;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(async ex =>
                {
                    await Task.Delay(20);
                    received.Add(ex);
                    log.Add("handler");
                })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(canceled, result.Exception);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(canceled, received[0]);
            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncTokenLambda_PreCanceledToken_HandlerRunsWithSameToken_BeforeFinally_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var log = new List<string>();
            var received = CancellationToken.None;
            Func<CancellationToken, int> tryBlock = ct =>
            {
                ct.ThrowIfCancellationRequested();

                return 1;
            };

            var result = TryBuilder.Do(tryBlock, cts.Token)
                .CatchCancellation(async (ex, ct) =>
                {
                    received = ct;
                    await Task.Yield();
                    log.Add("handler");
                })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(cts.Token, received);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationTaskHandlerReturnsCanceledTask_TaskCanceledPropagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var log = new List<string>();
            Func<CancellationToken, int> tryBlock = ct =>
            {
                ct.ThrowIfCancellationRequested();

                return 1;
            };

            var builder = TryBuilder.Do(tryBlock, cts.Token)
                .CatchCancellation((ex, ct) => Task.Delay(Timeout.Infinite, ct))
                .CatchCancellation(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            Assert.ThrowsException<TaskCanceledException>(() =>
            {
                builder.Execute();
            });

            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncHandlerThrowsNewOperationCanceledAfterAwait_PropagatesSameInstance_NotHandledAgain_Test()
        {
            var log = new List<string>();
            var invocations = 0;
            var replacement = new OperationCanceledException("replacement");
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(async ex =>
                {
                    invocations++;
                    await Task.Yield();

                    throw replacement;
                })
                .CatchCancellation(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(replacement, thrown);
            Assert.AreEqual(1, invocations);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_FallbackThrowsOperationCanceled_AsyncCancellationHandler_AwaitedBeforeFinally_CanceledResult_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("boom");
            var fromFallback = new OperationCanceledException("fallback-cancelled");
            Func<int> tryBlock = () => throw failure;
            Func<int> fallback = () => throw fromFallback;

            var result = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation(async ex =>
                {
                    await Task.Delay(20);
                    log.Add("cancel");
                })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(fromFallback, result.Exception);
            Assert.AreSame(failure, result.OriginalException);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "cancel", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncUnderNonPumpingSynchronizationContext_StartsOnCallerThreadWithoutContext_NoDeadlock_ContextRestored_Test()
        {
            var context = new NonPumpingSynchronizationContext();
            var log = new List<string>();
            var canceled = new OperationCanceledException("cancelled");
            var callerThreadId = 0;
            var handlerThreadId = -1;
            SynchronizationContext handlerContext = new SynchronizationContext();
            SynchronizationContext contextAfter = null;
            TryResult<int> result = null;
            Exception failure = null;
            Func<int> tryBlock = () => throw canceled;

            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(context);
                callerThreadId = Environment.CurrentManagedThreadId;

                try
                {
                    result = TryBuilder.Do(tryBlock)
                        .CatchCancellation(async ex =>
                        {
                            handlerThreadId = Environment.CurrentManagedThreadId;
                            handlerContext = SynchronizationContext.Current;
                            await Task.Delay(20);
                            log.Add("after-await");
                        })
                        .Finally(() => log.Add("finally"))
                        .Execute();
                    contextAfter = SynchronizationContext.Current;
                }
                catch (Exception e)
                {
                    failure = e;
                }
            })
            {
                IsBackground = true
            };

            thread.Start();
            var finished = thread.Join(TimeSpan.FromSeconds(10));

            Assert.IsTrue(finished);
            Assert.IsNull(failure);
            Assert.AreEqual(callerThreadId, handlerThreadId);
            Assert.IsNull(handlerContext);
            Assert.AreSame(context, contextAfter);
            Assert.AreEqual(0, context.PendingCount);
            CollectionAssert.AreEqual(new List<string> { "after-await", "finally" }, log);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(canceled, result.Exception);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncHandlerThrowsUnderNonPumpingSynchronizationContext_CallerContextRestored_Test()
        {
            var context = new NonPumpingSynchronizationContext();
            var log = new List<string>();
            var handlerFailure = new InvalidOperationException("handler-failed");
            SynchronizationContext contextAfter = null;
            Exception failure = null;
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");

            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(context);

                try
                {
                    TryBuilder.Do(tryBlock)
                        .CatchCancellation(async ex =>
                        {
                            await Task.Delay(20);

                            throw handlerFailure;
                        })
                        .Finally(() => log.Add("finally"))
                        .Execute();
                }
                catch (Exception e)
                {
                    failure = e;
                    contextAfter = SynchronizationContext.Current;
                }
            })
            {
                IsBackground = true
            };

            thread.Start();
            var finished = thread.Join(TimeSpan.FromSeconds(10));

            Assert.IsTrue(finished);
            Assert.AreSame(handlerFailure, failure);
            Assert.AreSame(context, contextAfter);
            Assert.AreEqual(0, context.PendingCount);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationAsyncHandlerReturnsNullTask_ThrowsInvalidOperationException_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");
            Func<OperationCanceledException, Task> nullTaskHandler = ex => null;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation<Task>(nullTaskHandler)
                .CatchCancellation(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_NonGenericDoAction_CatchCancellationAsyncLambda_AwaitedBeforeExecuteReturns_Test()
        {
            var log = new List<string>();
            var canceled = new OperationCanceledException("cancelled");
            Action tryBlock = () => { throw canceled; };

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(async ex =>
                {
                    await Task.Delay(20);
                    log.Add("handler");
                })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(canceled, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationTaskReturningMethodGroup_IsAwaited_Test()
        {
            var log = new List<string>();
            var canceled = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw canceled;

            async Task OnCanceled(OperationCanceledException ex)
            {
                await Task.Delay(20);
                log.Add("handler");
            }

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation(OnCanceled)
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(canceled, result.Exception);
            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, log);
        }

        [TestMethod]
        public void Execute_CatchCancellationTaskHandlerThrowsSynchronously_SameInstancePropagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("handler-failed");
            Func<int> tryBlock = () => throw new OperationCanceledException("cancelled");
            Func<OperationCanceledException, Task> throwingHandler = ex => throw failure;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation<Task>(throwingHandler)
                .CatchCancellation(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(failure, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        private static MethodInfo FindNonGenericCatchCancellation(Type builderType, Type handlerType)
            => Array.Find(
                builderType.GetMethods(BindingFlags.Public | BindingFlags.Instance),
                m => m.Name == "CatchCancellation"
                    && !m.IsGenericMethodDefinition
                    && m.GetParameters().Length == 1
                    && m.GetParameters()[0].ParameterType == handlerType);

        private static MethodInfo FindGenericTaskOverload(Type builderType, bool withToken)
        {
            var genericOverloads = Array.FindAll(
                builderType.GetMethods(BindingFlags.Public | BindingFlags.Instance),
                m => m.Name == "CatchCancellation" && m.IsGenericMethodDefinition);

            var expectedArity = withToken ? 3 : 2;
            var matching = Array.FindAll(genericOverloads, m =>
            {
                var parameters = m.GetParameters();

                return parameters.Length == 1
                    && parameters[0].ParameterType.IsGenericType
                    && parameters[0].ParameterType.GetGenericArguments().Length == expectedArity
                    && parameters[0].ParameterType.GetGenericArguments()[0] == typeof(OperationCanceledException);
            });

            Assert.AreEqual(1, matching.Length, "exactly one generic Task-returning overload is expected for this handler shape");

            return matching[0];
        }

        private static void AssertGenericTaskOverloadShape(MethodInfo method, bool withToken)
        {
            var genericArguments = method.GetGenericArguments();

            Assert.AreEqual(1, genericArguments.Length);

            var taskParameter = genericArguments[0];

            CollectionAssert.AreEqual(new[] { typeof(Task) }, taskParameter.GetGenericParameterConstraints());

            var parameters = method.GetParameters();

            Assert.AreEqual(1, parameters.Length);

            var handlerType = parameters[0].ParameterType;

            Assert.IsTrue(handlerType.IsGenericType);
            Assert.AreEqual(withToken ? typeof(Func<,,>) : typeof(Func<,>), handlerType.GetGenericTypeDefinition());

            var handlerArguments = handlerType.GetGenericArguments();

            Assert.AreEqual(withToken ? 3 : 2, handlerArguments.Length);
            Assert.AreSame(typeof(OperationCanceledException), handlerArguments[0]);

            if (withToken)
                Assert.AreSame(typeof(CancellationToken), handlerArguments[1]);

            Assert.AreSame(taskParameter, handlerArguments[handlerArguments.Length - 1]);
        }

        private static void AssertTypedCancellationOverloads(MethodInfo[] typedOverloads, int[] expectedShapes)
        {
            var matchedShapes = new List<int>();

            foreach (var overload in typedOverloads)
            {
                var genericArguments = overload.GetGenericArguments();

                Assert.AreEqual(1, genericArguments.Length);

                var exceptionParameter = genericArguments[0];

                CollectionAssert.AreEqual(new[] { typeof(OperationCanceledException) }, exceptionParameter.GetGenericParameterConstraints());
                Assert.AreEqual(GenericParameterAttributes.None, exceptionParameter.GenericParameterAttributes & GenericParameterAttributes.SpecialConstraintMask);

                var parameters = overload.GetParameters();

                Assert.AreEqual(1, parameters.Length);

                var shapes = new[]
                {
                    typeof(Action<>).MakeGenericType(exceptionParameter),
                    typeof(Action<,>).MakeGenericType(exceptionParameter, typeof(CancellationToken)),
                    typeof(Func<,>).MakeGenericType(exceptionParameter, typeof(Task)),
                    typeof(Func<,,>).MakeGenericType(exceptionParameter, typeof(CancellationToken), typeof(Task))
                };
                var shape = Array.IndexOf(shapes, parameters[0].ParameterType);

                Assert.IsTrue(shape >= 0, "every typed overload is expected to take an Action or Task-returning Func handler of its type parameter");
                matchedShapes.Add(shape);
            }

            matchedShapes.Sort();

            CollectionAssert.AreEqual(expectedShapes, matchedShapes);
        }

        private static async void AsyncVoidCancellationHandler(OperationCanceledException ex)
        {
            await Task.Yield();
        }

        private static TryRetryOptions NewRetryOptions(int maxAttempts, TimeSpan baseDelay)
            => new TryRetryOptions
            {
                MaxAttempts = maxAttempts,
                BaseDelay = baseDelay,
                Strategy = TryRetryBackoffStrategy.Fixed,
                UseJitter = false
            };

        private static TryRetryOptions NewRetryOptionsWithLongSecondBackoff()
            => new TryRetryOptions
            {
                MaxAttempts = 3,
                BaseDelay = TimeSpan.FromMilliseconds(10),
                Factor = 3000,
                Strategy = TryRetryBackoffStrategy.Exponential,
                UseJitter = false
            };

        private static TryBuilderAsync<int> BuildAsyncWithAllNonCancellationHandlers(Exception toThrow, List<string> log)
        {
            Func<Task<int>> tryBlock = async () =>
            {
                await Task.Yield();

                throw toThrow;
            };

            return TryBuilder.Do(tryBlock)
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Catch<OperationCanceledException>(ex => log.Add("catch-oce"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));
        }

        private static TryBuilderSync<int> BuildSyncWithAllNonCancellationHandlers(Exception toThrow, List<string> log)
        {
            Func<int> tryBlock = () => throw toThrow;

            return TryBuilder.Do(tryBlock)
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Catch<OperationCanceledException>(ex => log.Add("catch-oce"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));
        }
    }
}
