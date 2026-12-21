using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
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

            Func<CancellationToken, Task<int>> tryBlock = ct =>
            {
                attempts++;

                throw new InvalidOperationException("transient");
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

            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;

                throw new InvalidOperationException("transient");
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

            Func<CancellationToken, Task<int>> tryBlock = ct =>
            {
                attempts++;
                cts.CancelAfter(TimeSpan.FromMilliseconds(50));

                throw new InvalidOperationException("transient");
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
            CollectionAssert.AreEqual(new List<string> { "cancel", "finally" }, log);
            Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(10), "the 30 s backoff must have been interrupted");
        }

        [TestMethod]
        public void Execute_Retry_CanceledWhileBackoffWaitRuns_HandlersRun_NoFurtherAttempts_Test()
        {
            using var cts = new CancellationTokenSource();

            var attempts = 0;
            var log = new List<string>();

            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;
                cts.CancelAfter(TimeSpan.FromMilliseconds(50));

                throw new InvalidOperationException("transient");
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
        public void TryBuilderSync_CatchCancellationTaskReturningOverload_IsObsoleteWithError_Test()
        {
            var method = FindCatchCancellation(typeof(TryBuilderSync<int>), typeof(Func<OperationCanceledException, Task>));

            Assert.IsNotNull(method, "the guard overload must exist and be public");

            var obsolete = (ObsoleteAttribute)Attribute.GetCustomAttribute(method, typeof(ObsoleteAttribute));

            Assert.IsNotNull(obsolete);
            Assert.IsTrue(obsolete.IsError);
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellationTaskReturningOverload_IsHiddenFromEditor_Test()
        {
            var method = FindCatchCancellation(typeof(TryBuilderSync<int>), typeof(Func<OperationCanceledException, Task>));

            Assert.IsNotNull(method, "the guard overload must exist and be public");

            var browsable = (EditorBrowsableAttribute)Attribute.GetCustomAttribute(method, typeof(EditorBrowsableAttribute));

            Assert.IsNotNull(browsable);
            Assert.AreEqual(EditorBrowsableState.Never, browsable.State);
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellationTokenTaskReturningOverload_IsObsoleteWithError_Test()
        {
            var method = FindCatchCancellation(typeof(TryBuilderSync<int>), typeof(Func<OperationCanceledException, CancellationToken, Task>));

            Assert.IsNotNull(method, "the token guard overload must exist and be public");

            var obsolete = (ObsoleteAttribute)Attribute.GetCustomAttribute(method, typeof(ObsoleteAttribute));

            Assert.IsNotNull(obsolete);
            Assert.IsTrue(obsolete.IsError);
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellationTokenTaskReturningOverload_IsHiddenFromEditor_Test()
        {
            var method = FindCatchCancellation(typeof(TryBuilderSync<int>), typeof(Func<OperationCanceledException, CancellationToken, Task>));

            Assert.IsNotNull(method, "the token guard overload must exist and be public");

            var browsable = (EditorBrowsableAttribute)Attribute.GetCustomAttribute(method, typeof(EditorBrowsableAttribute));

            Assert.IsNotNull(browsable);
            Assert.AreEqual(EditorBrowsableState.Never, browsable.State);
        }

        [TestMethod]
        public void TryBuilderSync_CatchCancellationSyncOverloads_AreNotObsolete_Test()
        {
            var plain = FindCatchCancellation(typeof(TryBuilderSync<int>), typeof(Action<OperationCanceledException>));
            var withToken = FindCatchCancellation(typeof(TryBuilderSync<int>), typeof(Action<OperationCanceledException, CancellationToken>));

            Assert.IsNotNull(plain);
            Assert.IsNotNull(withToken);
            Assert.IsNull(Attribute.GetCustomAttribute(plain, typeof(ObsoleteAttribute)));
            Assert.IsNull(Attribute.GetCustomAttribute(withToken, typeof(ObsoleteAttribute)));
        }

        [TestMethod]
        public void TryBuilderAsync_CatchCancellationTaskReturningOverload_IsNotObsolete_Test()
        {
            var method = FindCatchCancellation(typeof(TryBuilderAsync<int>), typeof(Func<OperationCanceledException, Task>));

            Assert.IsNotNull(method);
            Assert.IsNull(Attribute.GetCustomAttribute(method, typeof(ObsoleteAttribute)));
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

            Func<Task<int>> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw aggregate;

            var result = await TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"))
                .ExecuteAsync();

            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(aggregate, result.Exception);
            Assert.IsFalse(result.IsCanceled);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public void Execute_NoCatchCancellation_FallbackThrowsAllCancellationAggregate_ResultCarriesAggregate_NotCanceled_Test()
        {
            var log = new List<string>();
            var aggregate = new AggregateException(new OperationCanceledException("inner"));

            Func<int> tryBlock = () => throw new InvalidOperationException("boom");
            Func<int> fallback = () => throw aggregate;

            var result = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(aggregate, result.Exception);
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

        private static MethodInfo FindCatchCancellation(Type builderType, Type handlerType)
            => builderType.GetMethod(
                "CatchCancellation",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { handlerType },
                null);

        private static TryRetryOptions NewRetryOptions(int maxAttempts, TimeSpan baseDelay)
            => new TryRetryOptions
            {
                MaxAttempts = maxAttempts,
                BaseDelay = baseDelay,
                Strategy = TryRetryBackoffStrategy.Fixed,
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
