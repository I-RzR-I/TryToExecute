using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using TryToExecute.Builder;
using TryToExecute.Enums;
using TryToExecute.Models;

namespace TryExecuteTests.Tests.Fluent
{
    [TestClass]
    public class TryBuilderCatchCancellationTypedAsyncTests
    {
        private static TryBuilderAsync<int> CreateSucceedingBuilder()
        {
            return TryBuilder.Do<int>(async () =>
            {
                await Task.Yield();

                return 1;
            });
        }

        private static void AssertCanceledResult(TryResult<int> result, OperationCanceledException expected)
        {
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(expected, result.Exception);
            Assert.IsTrue(result.IsCanceled);
            Assert.AreEqual(default(int), result.Value);
        }

        [TestMethod]
        public void CatchCancellation_AsyncTyped_NullHandler_ThrowsArgumentNull_Test()
        {
            var builder = CreateSucceedingBuilder();

            var funcException = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<TaskCanceledException>((Func<TaskCanceledException, Task>)null);
            });
            var tokenFuncException = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<TaskCanceledException>((Func<TaskCanceledException, CancellationToken, Task>)null);
            });
            var actionException = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchCancellation<TaskCanceledException>((Action<TaskCanceledException>)null);
            });

            Assert.AreEqual("handler", funcException.ParamName);
            Assert.AreEqual("handler", tokenFuncException.ParamName);
            Assert.AreEqual("handler", actionException.ParamName);
        }

        [TestMethod]
        public void CatchCancellation_AsyncTyped_ValidHandlers_ReturnSameBuilderInstance_Test()
        {
            var builder = CreateSucceedingBuilder();

            var afterFunc = builder.CatchCancellation<TaskCanceledException>(async ex => { await Task.Yield(); });
            var afterTokenFunc = builder.CatchCancellation<TaskCanceledException>(async (ex, ct) => { await Task.Yield(); });
            var afterAction = builder.CatchCancellation<TaskCanceledException>(ex => { });

            Assert.AreSame(builder, afterFunc);
            Assert.AreSame(builder, afterTokenFunc);
            Assert.AreSame(builder, afterAction);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskCanceledHandler_TaskCanceledThrown_HandlerAwaitedResultCanceled_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var order = new List<string>();
            var received = new List<TaskCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<TaskCanceledException>(async ex =>
                {
                    order.Add("cancel-start");
                    await Task.Delay(TimeSpan.FromMilliseconds(20));
                    received.Add(ex);
                    order.Add("cancel-end");
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "cancel-start", "cancel-end", "finally" }, order);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(tryCanceled, received[0]);
            AssertCanceledResult(result, tryCanceled);
            Assert.IsNull(result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskCanceledHandlerOnly_PlainOceThrown_PropagatesCatchFallbackSkipped_Test()
        {
            var tryCanceled = new OperationCanceledException("try canceled");
            var order = new List<string>();

            var builder = TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<TaskCanceledException>(ex => { order.Add("cancel"); })
                .Catch<Exception>(ex => { order.Add("catch"); })
                .Fallback(() =>
                {
                    order.Add("fallback");

                    return 2;
                })
                .Finally(() => { order.Add("finally"); });

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(tryCanceled, thrown);
            CollectionAssert.AreEqual(new[] { "finally" }, order);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedActionHandler_TaskCanceledThrown_HandlerRuns_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var order = new List<string>();
            var received = new List<TaskCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<TaskCanceledException>(ex =>
                {
                    received.Add(ex);
                    order.Add("cancel");
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "cancel", "finally" }, order);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(tryCanceled, received[0]);
            AssertCanceledResult(result, tryCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedBaseOceHandler_TaskCanceledThrown_HandlerRuns_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var received = new List<OperationCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<OperationCanceledException>(ex => { received.Add(ex); })
                .ExecuteAsync();

            Assert.AreEqual(1, received.Count);
            Assert.AreSame(tryCanceled, received[0]);
            AssertCanceledResult(result, tryCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_MixedTypedAndUntypedHandlers_PlainOceThrown_NonMatchingSkippedOrderKept_Test()
        {
            var tryCanceled = new OperationCanceledException("try canceled");
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation(ex => { order.Add("untyped-first"); })
                .CatchCancellation<TaskCanceledException>(ex => { order.Add("task-canceled"); })
                .CatchCancellation<OperationCanceledException>(ex => { order.Add("operation-canceled"); })
                .CatchCancellation(ex => { order.Add("untyped-last"); })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "untyped-first", "operation-canceled", "untyped-last", "finally" }, order);
            AssertCanceledResult(result, tryCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_MixedTypedAndUntypedHandlers_TaskCanceledThrown_AllRunInRegistrationOrder_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var order = new List<string>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation(ex => { order.Add("untyped-first"); })
                .CatchCancellation<TaskCanceledException>(ex => { order.Add("task-canceled"); })
                .CatchCancellation<OperationCanceledException>(ex => { order.Add("operation-canceled"); })
                .CatchCancellation(ex => { order.Add("untyped-last"); })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "untyped-first", "task-canceled", "operation-canceled", "untyped-last", "finally" }, order);
            AssertCanceledResult(result, tryCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskCanceledHandlerWithRetry_TokenCanceledDuringDelay_ResultCanceledWithLastFailure_Test()
        {
            using var cts = new CancellationTokenSource();
            var tryFailure = new InvalidOperationException("attempt failed");
            var attempts = 0;
            var received = new List<TaskCanceledException>();
            var options = new TryRetryOptions
            {
                MaxAttempts = 2,
                Strategy = TryRetryBackoffStrategy.Fixed,
                BaseDelay = TimeSpan.FromSeconds(30),
                UseJitter = false,
                OnRetry = (attempt, ex) => cts.Cancel()
            };
            var stopwatch = Stopwatch.StartNew();

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    attempts++;
                    await Task.Yield();

                    throw tryFailure;
                }, cts.Token)
                .Retry(options)
                .CatchCancellation<TaskCanceledException>(ex => { received.Add(ex); })
                .ExecuteAsync();

            stopwatch.Stop();

            Assert.AreEqual(1, attempts);
            Assert.AreEqual(1, received.Count);
            Assert.AreEqual(typeof(TaskCanceledException), received[0].GetType());
            AssertCanceledResult(result, received[0]);
            Assert.AreSame(tryFailure, result.OriginalException);
            Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(10));
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedHandler_FallbackThrowsTaskCanceled_ResultCanceledWithOriginal_Test()
        {
            var tryFailure = new InvalidOperationException("try failed");
            var fallbackCanceled = new TaskCanceledException("fallback canceled");
            var order = new List<string>();
            var received = new List<TaskCanceledException>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<Task<int>>)(async () =>
                {
                    await Task.Yield();

                    throw fallbackCanceled;
                }))
                .CatchCancellation<TaskCanceledException>(ex =>
                {
                    received.Add(ex);
                    order.Add("cancel");
                })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "catch", "cancel", "finally" }, order);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(fallbackCanceled, received[0]);
            AssertCanceledResult(result, fallbackCanceled);
            Assert.AreSame(tryFailure, result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskCanceledHandlerOnly_FallbackThrowsPlainOce_Propagates_Test()
        {
            var tryFailure = new InvalidOperationException("try failed");
            var fallbackCanceled = new OperationCanceledException("fallback canceled");
            var order = new List<string>();

            var builder = TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryFailure;
                })
                .Catch<InvalidOperationException>(ex => { order.Add("catch"); })
                .Fallback((Func<Task<int>>)(async () =>
                {
                    await Task.Yield();

                    throw fallbackCanceled;
                }))
                .CatchCancellation<TaskCanceledException>(ex => { order.Add("cancel"); })
                .Finally(() => { order.Add("finally"); });

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(fallbackCanceled, thrown);
            CollectionAssert.AreEqual(new[] { "catch", "finally" }, order);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskCanceledHandler_AggregateOfTaskCanceled_UnwrappedInnerMatched_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var token = cts.Token;
            var order = new List<string>();
            var received = new List<TaskCanceledException>();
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
                .CatchCancellation<TaskCanceledException>(ex =>
                {
                    received.Add(ex);
                    order.Add("cancel");
                })
                .Catch<AggregateException>(ex => { order.Add("catch"); })
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            Assert.IsInstanceOfType(inner, typeof(TaskCanceledException));
            CollectionAssert.AreEqual(new[] { "cancel", "finally" }, order);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(inner, received[0]);
            AssertCanceledResult(result, received[0]);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskCanceledHandlerOnly_AggregateOfPlainOce_ReachesCatchAndFallback_Test()
        {
            var attempts = 0;
            var order = new List<string>();
            AggregateException lastThrown = null;
            AggregateException caught = null;
            var options = new TryRetryOptions
            {
                MaxAttempts = 2,
                Strategy = TryRetryBackoffStrategy.Fixed,
                BaseDelay = TimeSpan.Zero,
                UseJitter = false
            };

            var result = await TryBuilder.Do<int>(async () =>
                {
                    attempts++;
                    await Task.Yield();
                    lastThrown = new AggregateException(new OperationCanceledException("inner canceled"));

                    throw lastThrown;
                })
                .Retry(options)
                .CatchCancellation<TaskCanceledException>(ex => { order.Add("cancel"); })
                .Catch<AggregateException>(ex =>
                {
                    caught = ex;
                    order.Add("catch");
                })
                .Fallback((Func<Task<int>>)(async () =>
                {
                    order.Add("fallback");
                    await Task.Yield();

                    throw lastThrown;
                }))
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            Assert.AreEqual(2, attempts);
            CollectionAssert.AreEqual(new[] { "catch", "fallback", "finally" }, order);
            Assert.AreSame(lastThrown, caught);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(lastThrown, result.Exception);
            Assert.IsFalse(result.IsCanceled);
            Assert.IsNull(result.OriginalException);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTokenHandler_ReceivesDoToken_Test()
        {
            using var cts = new CancellationTokenSource();
            var tryCanceled = new TaskCanceledException("try canceled");
            var receivedTokens = new List<CancellationToken>();
            var received = new List<TaskCanceledException>();

            var result = await TryBuilder.Do<int>(async ct =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                }, cts.Token)
                .CatchCancellation<TaskCanceledException>(async (ex, ct) =>
                {
                    await Task.Yield();
                    received.Add(ex);
                    receivedTokens.Add(ct);
                })
                .ExecuteAsync();

            Assert.AreEqual(1, receivedTokens.Count);
            Assert.AreEqual(cts.Token, receivedTokens[0]);
            Assert.AreSame(tryCanceled, received[0]);
            AssertCanceledResult(result, tryCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTokenHandlerWithoutDoToken_ReceivesNoneToken_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var receivedTokens = new List<CancellationToken>();

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<TaskCanceledException>(async (ex, ct) =>
                {
                    await Task.Yield();
                    receivedTokens.Add(ct);
                })
                .ExecuteAsync();

            Assert.AreEqual(1, receivedTokens.Count);
            Assert.AreEqual(CancellationToken.None, receivedTokens[0]);
            AssertCanceledResult(result, tryCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedHandlerThrows_PropagatesLaterHandlersSkippedFinallyRuns_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var handlerFailure = new InvalidOperationException("handler failed");
            var order = new List<string>();

            var builder = TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<TaskCanceledException>(async ex =>
                {
                    order.Add("first");
                    await Task.Yield();

                    throw handlerFailure;
                })
                .CatchCancellation(ex => { order.Add("second"); })
                .Finally(() => { order.Add("finally"); });

            var thrown = await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new[] { "first", "finally" }, order);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskCanceledHandlerOnlyWithRetry_TokenCanceledBeforeAttempt_PlainOcePropagates_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var attempts = 0;
            var order = new List<string>();
            var options = new TryRetryOptions
            {
                MaxAttempts = 3,
                Strategy = TryRetryBackoffStrategy.Fixed,
                BaseDelay = TimeSpan.Zero,
                UseJitter = false
            };

            var builder = TryBuilder.Do<int>(async ct =>
                {
                    attempts++;
                    await Task.Yield();

                    return 1;
                }, cts.Token)
                .Retry(options)
                .CatchCancellation<TaskCanceledException>(ex => { order.Add("cancel"); })
                .Catch<Exception>(ex => { order.Add("catch"); })
                .Finally(() => { order.Add("finally"); });

            var thrown = await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreEqual(typeof(OperationCanceledException), thrown.GetType());
            Assert.AreEqual(0, attempts);
            CollectionAssert.AreEqual(new[] { "finally" }, order);
        }

        [TestMethod]
        public async Task ExecuteAsync_ExplicitOceTypeArgumentWithTypedFuncVariable_TaskCanceledThrown_HandlerAwaitedResultCanceled_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var order = new List<string>();
            var received = new List<OperationCanceledException>();
            Func<OperationCanceledException, Task> handler = async ex =>
            {
                order.Add("cancel-start");
                await Task.Delay(TimeSpan.FromMilliseconds(20));
                received.Add(ex);
                order.Add("cancel-end");
            };

            var result = await TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<OperationCanceledException>(handler)
                .Finally(() => { order.Add("finally"); })
                .ExecuteAsync();

            CollectionAssert.AreEqual(new[] { "cancel-start", "cancel-end", "finally" }, order);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(tryCanceled, received[0]);
            AssertCanceledResult(result, tryCanceled);
        }

        [TestMethod]
        public async Task ExecuteAsync_TypedTaskHandlerReturnsNullTask_ThrowsInvalidOperationException_LaterHandlersSkipped_FinallyRuns_Test()
        {
            var tryCanceled = new TaskCanceledException("try canceled");
            var order = new List<string>();
            Func<TaskCanceledException, Task> nullTaskHandler = ex => null;

            var builder = TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation<TaskCanceledException>(nullTaskHandler)
                .CatchCancellation(ex => { order.Add("later"); })
                .Finally(() => { order.Add("finally"); });

            var thrown = await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreEqual("The handler returned a null Task.", thrown.Message);
            CollectionAssert.AreEqual(new[] { "finally" }, order);
        }

        [TestMethod]
        public async Task ExecuteAsync_UntypedTaskHandlerReturnsNullTask_ThrowsInvalidOperationException_FinallyRuns_Test()
        {
            var tryCanceled = new OperationCanceledException("try canceled");
            var order = new List<string>();
            Func<OperationCanceledException, Task> nullTaskHandler = ex => null;

            var builder = TryBuilder.Do<int>(async () =>
                {
                    await Task.Yield();

                    throw tryCanceled;
                })
                .CatchCancellation(nullTaskHandler)
                .Finally(() => { order.Add("finally"); });

            var thrown = await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () =>
            {
                await builder.ExecuteAsync();
            });

            Assert.AreEqual("The handler returned a null Task.", thrown.Message);
            CollectionAssert.AreEqual(new[] { "finally" }, order);
        }
    }
}
