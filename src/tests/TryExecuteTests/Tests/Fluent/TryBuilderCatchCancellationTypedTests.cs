using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TryExecuteTests.Base;
using TryToExecute.Builder;
using TryToExecute.Enums;
using TryToExecute.Models;

namespace TryExecuteTests.Tests.Fluent
{
    [TestClass]
    public class TryBuilderCatchCancellationTypedTests
    {
        [TestMethod]
        public void CatchCancellation_SyncTyped_NullHandler_ThrowsArgumentNull_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var action = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<TaskCanceledException>((Action<TaskCanceledException>)null);
            });
            var actionWithToken = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<TaskCanceledException>((Action<TaskCanceledException, CancellationToken>)null);
            });
            var func = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<TaskCanceledException>((Func<TaskCanceledException, Task>)null);
            });
            var funcWithToken = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<TaskCanceledException>((Func<TaskCanceledException, CancellationToken, Task>)null);
            });

            Assert.AreEqual("handler", action.ParamName);
            Assert.AreEqual("handler", actionWithToken.ParamName);
            Assert.AreEqual("handler", func.ParamName);
            Assert.AreEqual("handler", funcWithToken.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_SyncTyped_ValidHandlers_ReturnSameBuilderInstance_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var afterAction = builder.CatchCancellation<TaskCanceledException>(ex => { });
            var afterActionWithToken = builder.CatchCancellation<TaskCanceledException>((ex, ct) => { });
            var afterFunc = builder.CatchCancellation<TaskCanceledException>(async ex => await Task.Yield());
            var afterFuncWithToken = builder.CatchCancellation<TaskCanceledException>(async (ex, ct) => await Task.Yield());

            Assert.AreSame(builder, afterAction);
            Assert.AreSame(builder, afterActionWithToken);
            Assert.AreSame(builder, afterFunc);
            Assert.AreSame(builder, afterFuncWithToken);
        }

        [TestMethod]
        public void Execute_TypedTaskCanceledHandler_TaskCanceledThrown_HandlerRunsResultCanceled_Test()
        {
            var canceled = new TaskCanceledException("task-cancelled");
            var received = new List<TaskCanceledException>();
            Func<int> tryBlock = () => throw canceled;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation<TaskCanceledException>(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(canceled, received[0]);
            AssertCanceledResult(result, canceled);
        }

        [TestMethod]
        public void Execute_TypedTaskCanceledHandlerOnly_PlainOceThrown_PropagatesCatchFallbackSkipped_Test()
        {
            var log = new List<string>();
            var canceled = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw canceled;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation<TaskCanceledException>(ex => log.Add("typed"))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Catch<OperationCanceledException>(ex => log.Add("catch-oce"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(canceled, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_TypedBaseOceHandler_TaskCanceledThrown_HandlerRuns_Test()
        {
            var canceled = new TaskCanceledException("task-cancelled");
            var received = new List<OperationCanceledException>();
            Func<int> tryBlock = () => throw canceled;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation<OperationCanceledException>(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(canceled, received[0]);
            AssertCanceledResult(result, canceled);
        }

        [TestMethod]
        public void Execute_MixedTypedAndUntypedHandlers_TaskCanceledThrown_AllRunInRegistrationOrder_Test()
        {
            var log = new List<string>();
            var canceled = new TaskCanceledException("task-cancelled");
            Func<int> tryBlock = () => throw canceled;

            var result = BuildWithMixedHandlers(tryBlock, log).Execute();

            CollectionAssert.AreEqual(new List<string> { "first-untyped", "typed-task-canceled", "typed-base", "last-untyped", "finally" }, log);
            AssertCanceledResult(result, canceled);
        }

        [TestMethod]
        public void Execute_MixedTypedAndUntypedHandlers_PlainOceThrown_NonMatchingSkippedOrderKept_Test()
        {
            var log = new List<string>();
            var canceled = new OperationCanceledException("cancelled");
            Func<int> tryBlock = () => throw canceled;

            var result = BuildWithMixedHandlers(tryBlock, log).Execute();

            CollectionAssert.AreEqual(new List<string> { "first-untyped", "typed-base", "last-untyped", "finally" }, log);
            AssertCanceledResult(result, canceled);
        }

        [TestMethod]
        public void Execute_TypedHandlerWithRetry_TaskCanceledFromTryBlock_NotRetriedResultCanceled_Test()
        {
            var attempts = 0;
            var retries = 0;
            var canceled = new TaskCanceledException("task-cancelled");
            var received = new List<TaskCanceledException>();
            Func<int> tryBlock = () =>
            {
                attempts++;

                throw canceled;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(3, TimeSpan.Zero, (attempt, ex) => retries++))
                .CatchCancellation<TaskCanceledException>(ex => received.Add(ex))
                .Execute();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(0, retries);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(canceled, received[0]);
            AssertCanceledResult(result, canceled);
            Assert.IsNull(result.OriginalException);
        }

        [TestMethod]
        public void Execute_TypedTaskCanceledHandlerWithRetry_TokenCanceledDuringWait_PlainOcePropagates_Test()
        {
            using var cts = new CancellationTokenSource();
            var attempts = 0;
            var log = new List<string>();
            var transient = new InvalidOperationException("transient");
            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;

                throw transient;
            };

            var builder = TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptions(2, TimeSpan.FromSeconds(30), (attempt, ex) => cts.Cancel()))
                .CatchCancellation<TaskCanceledException>(ex => log.Add("typed"))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var stopwatch = Stopwatch.StartNew();
            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });
            stopwatch.Stop();

            Assert.AreEqual(typeof(OperationCanceledException), thrown.GetType());
            Assert.AreEqual(1, attempts);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
            Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(10), "the 30 s backoff must have been interrupted");
        }

        [TestMethod]
        public void Execute_TypedHandler_FallbackThrowsTaskCanceled_ResultCanceledWithOriginal_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("boom");
            var fromFallback = new TaskCanceledException("fallback-cancelled");
            var received = new List<TaskCanceledException>();
            Func<int> tryBlock = () => throw failure;
            Func<int> fallback = () => throw fromFallback;

            var result = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation<TaskCanceledException>(ex =>
                {
                    log.Add("typed");
                    received.Add(ex);
                })
                .Finally(() => log.Add("finally"))
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "typed", "finally" }, log);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(fromFallback, received[0]);
            AssertCanceledResult(result, fromFallback);
            Assert.AreSame(failure, result.OriginalException);
        }

        [TestMethod]
        public void Execute_TypedTaskCanceledHandlerOnly_FallbackThrowsPlainOce_Propagates_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("boom");
            var fromFallback = new OperationCanceledException("fallback-cancelled");
            Func<int> tryBlock = () => throw failure;
            Func<int> fallback = () => throw fromFallback;

            var builder = TryBuilder.Do(tryBlock)
                .Catch<InvalidOperationException>(ex => log.Add("catch-ioe"))
                .Fallback(fallback)
                .CatchCancellation<TaskCanceledException>(ex => log.Add("typed"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(fromFallback, thrown);
            CollectionAssert.AreEqual(new List<string> { "catch-ioe", "finally" }, log);
        }

        [TestMethod]
        public void Execute_TypedTaskCanceledHandler_AggregateOfTaskCanceled_UnwrappedInnerMatched_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            AggregateException thrownAggregate = null;
            var received = new List<TaskCanceledException>();
            Func<int> tryBlock = () =>
            {
                try
                {
                    Task.Delay(TimeSpan.FromSeconds(30), cts.Token).Wait();
                }
                catch (AggregateException aggregate)
                {
                    thrownAggregate = aggregate;

                    throw;
                }

                return 1;
            };

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation<TaskCanceledException>(ex => received.Add(ex))
                .Execute();

            Assert.IsNotNull(thrownAggregate);
            Assert.AreEqual(1, thrownAggregate.InnerExceptions.Count);
            Assert.IsInstanceOfType(thrownAggregate.InnerExceptions[0], typeof(TaskCanceledException));

            var inner = (TaskCanceledException)thrownAggregate.InnerExceptions[0];

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(inner, received[0]);
            AssertCanceledResult(result, inner);
        }

        [TestMethod]
        public void Execute_TypedTaskCanceledHandlerOnly_AggregateOfPlainOce_ReachesCatchAndFallback_Test()
        {
            var log = new List<string>();
            var attempts = 0;
            var aggregate = new AggregateException(new OperationCanceledException("first"), new OperationCanceledException("second"));
            Func<int> tryBlock = () =>
            {
                attempts++;

                throw aggregate;
            };

            var result = TryBuilder.Do(tryBlock)
                .Retry(NewRetryOptions(2, TimeSpan.Zero, null))
                .CatchCancellation<TaskCanceledException>(ex => log.Add("typed"))
                .Catch<AggregateException>(ex => log.Add("catch-aggregate"))
                .Fallback(() =>
                {
                    log.Add("fallback");

                    throw aggregate;
                })
                .Finally(() => log.Add("finally"))
                .Execute();

            Assert.AreEqual(2, attempts);
            CollectionAssert.AreEqual(new List<string> { "catch-aggregate", "fallback", "finally" }, log);
            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(result.IsCanceled);
            Assert.AreSame(aggregate, result.Exception);
            Assert.IsNull(result.OriginalException);
        }

        [TestMethod]
        public void Execute_TypedTokenHandler_ReceivesDoToken_Test()
        {
            using var cts = new CancellationTokenSource();
            var tokens = new List<CancellationToken>();
            var canceled = new TaskCanceledException("task-cancelled");
            Func<CancellationToken, int> tryBlock = ct => throw canceled;

            var result = TryBuilder.Do(tryBlock, cts.Token)
                .CatchCancellation<TaskCanceledException>((ex, ct) => tokens.Add(ct))
                .CatchCancellation<TaskCanceledException>(async (ex, ct) =>
                {
                    await Task.Yield();
                    tokens.Add(ct);
                })
                .Execute();

            CollectionAssert.AreEqual(new List<CancellationToken> { cts.Token, cts.Token }, tokens);
            AssertCanceledResult(result, canceled);
        }

        [TestMethod]
        public void Execute_TypedTokenHandler_NoDoToken_ReceivesNone_Test()
        {
            var tokens = new List<CancellationToken>();
            var canceled = new TaskCanceledException("task-cancelled");
            Func<int> tryBlock = () => throw canceled;

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation<TaskCanceledException>((ex, ct) => tokens.Add(ct))
                .CatchCancellation<TaskCanceledException>(async (ex, ct) =>
                {
                    await Task.Yield();
                    tokens.Add(ct);
                })
                .Execute();

            CollectionAssert.AreEqual(new List<CancellationToken> { CancellationToken.None, CancellationToken.None }, tokens);
            AssertCanceledResult(result, canceled);
        }

        [TestMethod]
        public void Execute_TypedAsyncHandler_WaitedOnCallingThreadWithoutSyncContext_Test()
        {
            var context = new NonPumpingSynchronizationContext();
            var log = new List<string>();
            var canceled = new TaskCanceledException("task-cancelled");
            var callerThreadId = 0;
            var handlerThreadId = -1;
            var tokenHandlerThreadId = -1;
            SynchronizationContext handlerContext = new SynchronizationContext();
            SynchronizationContext tokenHandlerContext = new SynchronizationContext();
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
                        .CatchCancellation<TaskCanceledException>(async ex =>
                        {
                            handlerThreadId = Environment.CurrentManagedThreadId;
                            handlerContext = SynchronizationContext.Current;
                            await Task.Delay(20);
                            log.Add("after-await");
                        })
                        .CatchCancellation<TaskCanceledException>(async (ex, ct) =>
                        {
                            tokenHandlerThreadId = Environment.CurrentManagedThreadId;
                            tokenHandlerContext = SynchronizationContext.Current;
                            await Task.Delay(20);
                            log.Add("token-after-await");
                        })
                        .CatchCancellation<TaskCanceledException>(ex => log.Add("next"))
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
            Assert.AreEqual(callerThreadId, tokenHandlerThreadId);
            Assert.IsNull(handlerContext);
            Assert.IsNull(tokenHandlerContext);
            Assert.AreSame(context, contextAfter);
            Assert.AreEqual(0, context.PendingCount);
            CollectionAssert.AreEqual(new List<string> { "after-await", "token-after-await", "next", "finally" }, log);
            AssertCanceledResult(result, canceled);
        }

        [TestMethod]
        public void Execute_TypedHandlerThrows_PropagatesLaterHandlersSkippedFinallyRuns_Test()
        {
            var log = new List<string>();
            var handlerFailure = new InvalidOperationException("handler-failed");
            Func<int> tryBlock = () => throw new TaskCanceledException("task-cancelled");
            Action<TaskCanceledException> failing = ex =>
            {
                log.Add("failing");

                throw handlerFailure;
            };

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("first"))
                .CatchCancellation<TaskCanceledException>(failing)
                .CatchCancellation<TaskCanceledException>(ex => log.Add("later"))
                .CatchCancellation(ex => log.Add("later-untyped"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "first", "failing", "finally" }, log);
        }

        [TestMethod]
        public void Execute_TypedAsyncHandlerFaults_FirstExceptionPropagates_Test()
        {
            var log = new List<string>();
            var firstFailure = new InvalidOperationException("first-failure");
            var secondFailure = new ArgumentException("second-failure");
            Func<int> tryBlock = () => throw new TaskCanceledException("task-cancelled");
            Func<TaskCanceledException, Task> faulting = ex =>
            {
                log.Add("faulting");

                return Task.WhenAll(Task.FromException(firstFailure), Task.FromException(secondFailure));
            };

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation<TaskCanceledException>(faulting)
                .CatchCancellation<TaskCanceledException>(ex => log.Add("later"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(firstFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "faulting", "finally" }, log);
        }

        [TestMethod]
        public void Execute_TypedTaskHandlerReturnsNullTask_ThrowsInvalidOperationException_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            Func<int> tryBlock = () => throw new TaskCanceledException("task-cancelled");
            Func<TaskCanceledException, Task> nullTaskHandler = ex => null;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation<TaskCanceledException>(nullTaskHandler)
                .CatchCancellation<TaskCanceledException>(ex => log.Add("later"))
                .CatchCancellation(ex => log.Add("later-untyped"))
                .Finally(() => log.Add("finally"));

            Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_TypedTaskHandlerThrowsSynchronously_SameInstancePropagates_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var log = new List<string>();
            var failure = new InvalidOperationException("handler-failed");
            Func<int> tryBlock = () => throw new TaskCanceledException("task-cancelled");
            Func<TaskCanceledException, Task> throwingHandler = ex => throw failure;

            var builder = TryBuilder.Do(tryBlock)
                .CatchCancellation<TaskCanceledException>(throwingHandler)
                .CatchCancellation<TaskCanceledException>(ex => log.Add("later"))
                .CatchCancellation(ex => log.Add("later-untyped"))
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                builder.Execute();
            });

            Assert.AreSame(failure, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_TypedTaskCanceledHandlerOnlyWithRetry_TokenCanceledBeforeAttempt_PlainOcePropagates_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var attempts = 0;
            var log = new List<string>();
            Func<CancellationToken, int> tryBlock = ct =>
            {
                attempts++;

                return 1;
            };

            var builder = TryBuilder.Do(tryBlock, cts.Token)
                .Retry(NewRetryOptions(3, TimeSpan.Zero, (attempt, ex) => log.Add("retry")))
                .CatchCancellation<TaskCanceledException>(ex => log.Add("typed"))
                .Catch<Exception>(ex => log.Add("catch-exception"))
                .Fallback(() => { log.Add("fallback"); return 99; })
                .Finally(() => log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() =>
            {
                builder.Execute();
            });

            Assert.AreEqual(typeof(OperationCanceledException), thrown.GetType());
            Assert.AreEqual(cts.Token, thrown.CancellationToken);
            Assert.AreEqual(0, attempts);
            CollectionAssert.AreEqual(new List<string> { "finally" }, log);
        }

        [TestMethod]
        public void Execute_ExplicitOceTypeArgumentWithTypedFuncVariable_PlainOceThrown_HandlerWaitedResultCanceled_Test()
        {
            var log = new List<string>();
            var canceled = new OperationCanceledException("cancelled");
            var received = new List<OperationCanceledException>();
            Func<int> tryBlock = () => throw canceled;
            Func<OperationCanceledException, Task> handler = async ex =>
            {
                await Task.Yield();
                received.Add(ex);
                log.Add("handler");
            };

            var result = TryBuilder.Do(tryBlock)
                .CatchCancellation<OperationCanceledException>(handler)
                .Finally(() => log.Add("finally"))
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, log);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(canceled, received[0]);
            AssertCanceledResult(result, canceled);
        }

        private static void AssertCanceledResult(TryResult<int> result, OperationCanceledException expected)
        {
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreSame(expected, result.Exception);
            Assert.AreEqual(0, result.Value);
        }

        private static TryBuilderSync<int> BuildWithMixedHandlers(Func<int> tryBlock, List<string> log)
            => TryBuilder.Do(tryBlock)
                .CatchCancellation(ex => log.Add("first-untyped"))
                .CatchCancellation<TaskCanceledException>(ex => log.Add("typed-task-canceled"))
                .CatchCancellation<OperationCanceledException>(ex => log.Add("typed-base"))
                .CatchCancellation(ex => log.Add("last-untyped"))
                .Finally(() => log.Add("finally"));

        private static TryRetryOptions NewRetryOptions(int maxAttempts, TimeSpan baseDelay, Action<int, Exception> onRetry)
            => new TryRetryOptions
            {
                MaxAttempts = maxAttempts,
                BaseDelay = baseDelay,
                Strategy = TryRetryBackoffStrategy.Fixed,
                UseJitter = false,
                OnRetry = onRetry
            };
    }
}
