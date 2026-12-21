using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TryToExecute.Builder;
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
                    order.Add("first");
                    instances.Add(ex);
                })
                .CatchCancellation((ex, token) =>
                {
                    order.Add("second");
                    instances.Add(ex);
                })
                .CatchCancellation(ex =>
                {
                    order.Add("third");
                    instances.Add(ex);
                })
                .Execute();

            CollectionAssert.AreEqual(new[] { "first", "second", "third" }, order);
            Assert.AreEqual(3, instances.Count);
            foreach (var instance in instances)
                Assert.AreSame(thrown, instance);

            AssertCanceledResult(result, thrown);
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
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void IsCanceled_FromValue_ReturnsFalse_Test()
        {
            var result = TryResult<int>.FromValue(5);

            Assert.IsTrue(result.Succeeded);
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
