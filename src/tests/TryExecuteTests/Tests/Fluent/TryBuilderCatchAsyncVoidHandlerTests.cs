using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using TryExecuteTests.Base;
using TryToExecute.Builder;
using TryToExecute.Models;

namespace TryExecuteTests.Tests.Fluent
{
    [TestClass]
    public class TryBuilderCatchAsyncVoidHandlerTests
    {
        private readonly List<string> _log = new List<string>();

        private async void AsyncVoidInstanceMethod(InvalidOperationException ex)
        {
            _log.Add("async-void");
            await Task.Yield();
        }

        private void SyncInstanceMethod(InvalidOperationException ex)
        {
            _log.Add("sync");
        }

        private static TryBuilderAsync<int> CreateFailingAsyncBuilder(InvalidOperationException failure)
        {
            return TryBuilder.Do<int>(async () =>
            {
                await Task.Yield();

                throw failure;
            });
        }

        private static void AssertRegularFailure(TryResult<int> result, Exception expected)
        {
            Assert.IsNotNull(result);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(expected, result.Exception);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Catch_Async_AsyncVoidMethodGroup_IsAccepted_ReturnsSameBuilderInstance_Test()
        {
            var builder = CreateFailingAsyncBuilder(new InvalidOperationException("boom"));

            var returned = builder.Catch<InvalidOperationException>(AsyncVoidInstanceMethod);

            Assert.AreSame(builder, returned);
        }

        [TestMethod]
        public void Catch_Async_NullActionHandler_ThrowsArgumentNullException_Test()
        {
            var builder = CreateFailingAsyncBuilder(new InvalidOperationException("boom"));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.Catch<InvalidOperationException>((Action<InvalidOperationException>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchWithAsyncVoidMethodGroupThenSyncCatch_FirstRegisteredRuns_SyncHandlerNotRun_Test()
        {
            var failure = new InvalidOperationException("boom");
            var builder = CreateFailingAsyncBuilder(failure);

            builder.Catch<InvalidOperationException>(AsyncVoidInstanceMethod);
            builder.Catch<InvalidOperationException>(ex => _log.Add("sync"));

            var result = await builder.ExecuteAsync();

            CollectionAssert.AreEqual(new List<string> { "async-void" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchMulticastWithAsyncVoid_IsAccepted_BothTargetsRun_Test()
        {
            var failure = new InvalidOperationException("boom");
            var builder = CreateFailingAsyncBuilder(failure);

            Action<InvalidOperationException> multicast = AsyncVoidInstanceMethod;
            multicast += SyncInstanceMethod;

            var returned = builder.Catch<InvalidOperationException>(multicast);
            var result = await builder.ExecuteAsync();

            Assert.AreSame(builder, returned);
            CollectionAssert.AreEqual(new List<string> { "async-void", "sync" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchSyncLocalFunctionMethodGroup_IsAccepted_HandlerRunsOnce_Test()
        {
            var failure = new InvalidOperationException("boom");
            var received = new List<InvalidOperationException>();
            var builder = CreateFailingAsyncBuilder(failure);

            void RecordFailure(InvalidOperationException ex) => received.Add(ex);

            var returned = builder.Catch<InvalidOperationException>(RecordFailure);
            var result = await builder.ExecuteAsync();

            Assert.AreSame(builder, returned);
            Assert.AreEqual(1, received.Count);
            Assert.AreSame(failure, received[0]);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchAsyncLambda_BindsToTaskOverload_ReturnsSameBuilder_HandlerCompletesBeforeExecuteAsyncReturns_Test()
        {
            var failure = new InvalidOperationException("boom");
            var builder = CreateFailingAsyncBuilder(failure);

            var returned = builder.Catch<InvalidOperationException>(async ex =>
            {
                await Task.Yield();
                _log.Add("async-handler");
            });

            var result = await builder.ExecuteAsync();

            Assert.AreSame(builder, returned);
            CollectionAssert.AreEqual(new List<string> { "async-handler" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public async Task ExecuteAsync_CatchAsyncTokenLambda_BindsToTaskOverload_ReturnsSameBuilder_HandlerCompletesBeforeExecuteAsyncReturns_Test()
        {
            var failure = new InvalidOperationException("boom");
            var builder = CreateFailingAsyncBuilder(failure);

            var returned = builder.Catch<InvalidOperationException>(async (ex, ct) =>
            {
                await Task.Yield();
                _log.Add("async-token-handler");
            });

            var result = await builder.ExecuteAsync();

            Assert.AreSame(builder, returned);
            CollectionAssert.AreEqual(new List<string> { "async-token-handler" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void Catch_Sync_AsyncLambda_IsAccepted_ReturnsSameBuilderInstance_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var returned = builder.Catch<InvalidOperationException>(async ex => await Task.Yield());

            Assert.AreSame(builder, returned);
        }

        [TestMethod]
        public void Catch_Sync_AsyncTokenLambda_IsAccepted_ReturnsSameBuilderInstance_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var returned = builder.Catch<InvalidOperationException>(async (ex, ct) => await Task.Yield());

            Assert.AreSame(builder, returned);
        }

        [TestMethod]
        public void Execute_CatchAsyncWithAwaitingLambda_HandlerCompletesBeforeFinallyAndExecuteReturns_Test()
        {
            var failure = new InvalidOperationException("boom");
            var builder = TryBuilder.Do((Func<int>)(() => throw failure));

            var returned = builder.CatchAsync<InvalidOperationException>(async ex =>
            {
                await Task.Yield();
                _log.Add("handler");
            });
            builder.Finally(() => _log.Add("finally"));

            var result = builder.Execute();

            Assert.AreSame(builder, returned);
            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void Execute_CatchAsyncTokenLambda_ReceivesTokenPassedToDo_CompletesBeforeFinally_Test()
        {
            using var cts = new CancellationTokenSource();
            var failure = new InvalidOperationException("boom");
            var received = default(CancellationToken);

            var result = TryBuilder.Do((Func<CancellationToken, int>)(ct => throw failure), cts.Token)
                .CatchAsync<InvalidOperationException>(async (ex, ct) =>
                {
                    await Task.Yield();
                    received = ct;
                    _log.Add("handler");
                })
                .Finally(() => _log.Add("finally"))
                .Execute();

            Assert.AreEqual(cts.Token, received);
            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void Execute_CatchAsyncTokenLambda_TokenCanceledByTryBlock_HandlerStillRunsWithCanceledToken_Test()
        {
            using var cts = new CancellationTokenSource();
            var failure = new InvalidOperationException("boom");
            var received = default(CancellationToken);

            var result = TryBuilder.Do((Func<CancellationToken, int>)(ct =>
                {
                    cts.Cancel();

                    throw failure;
                }), cts.Token)
                .CatchAsync<InvalidOperationException>(async (ex, ct) =>
                {
                    await Task.Yield();
                    received = ct;
                    _log.Add("handler");
                })
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "handler" }, _log);
            Assert.AreEqual(cts.Token, received);
            Assert.IsTrue(received.IsCancellationRequested);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void Execute_CatchAsyncHandler_RunsBeforeFallback_ResultIsFallbackValue_Test()
        {
            var result = TryBuilder.Do((Func<int>)(() => throw new InvalidOperationException("boom")))
                .CatchAsync<InvalidOperationException>(async ex =>
                {
                    await Task.Yield();
                    _log.Add("handler");
                })
                .Fallback(() =>
                {
                    _log.Add("fallback");

                    return 42;
                })
                .Finally(() => _log.Add("finally"))
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "handler", "fallback", "finally" }, _log);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(42, result.Value);
        }

        [TestMethod]
        public void Execute_CatchAsyncHandlerThrowsAfterAwait_SameInstancePropagates_FallbackSkipped_FinallyRuns_Test()
        {
            var handlerFailure = new InvalidOperationException("handler");
            var builder = TryBuilder.Do((Func<int>)(() => throw new InvalidOperationException("boom")))
                .CatchAsync<InvalidOperationException>(async ex =>
                {
                    await Task.Yield();

                    throw handlerFailure;
                })
                .Fallback(() =>
                {
                    _log.Add("fallback");

                    return 42;
                })
                .Finally(() => _log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() => builder.Execute());

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, _log);
        }

        [TestMethod]
        public void Execute_CatchAsyncTokenThrowOnlyLambda_SameInstancePropagates_FinallyRuns_Test()
        {
            var handlerFailure = new InvalidOperationException("handler");
            var builder = TryBuilder.Do((Func<int>)(() => throw new InvalidOperationException("boom")))
                .CatchAsync<InvalidOperationException>((ex, ct) => throw handlerFailure)
                .Fallback(() =>
                {
                    _log.Add("fallback");

                    return 42;
                })
                .Finally(() => _log.Add("finally"));

            var thrown = Assert.ThrowsException<InvalidOperationException>(() => builder.Execute());

            Assert.AreSame(handlerFailure, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, _log);
        }

        [TestMethod]
        public void Execute_CatchAsyncHandlerThrowsOperationCanceledAfterAwait_SameInstancePropagates_CancellationHandlersAndFallbackNotRun_Test()
        {
            var handlerCancellation = new OperationCanceledException("handler");
            var builder = TryBuilder.Do((Func<int>)(() => throw new InvalidOperationException("boom")))
                .CatchCancellation(ex => _log.Add("cancel"))
                .CatchAsync<InvalidOperationException>(async ex =>
                {
                    await Task.Yield();

                    throw handlerCancellation;
                })
                .Fallback(() =>
                {
                    _log.Add("fallback");

                    return 42;
                })
                .Finally(() => _log.Add("finally"));

            var thrown = Assert.ThrowsException<OperationCanceledException>(() => builder.Execute());

            Assert.AreSame(handlerCancellation, thrown);
            CollectionAssert.AreEqual(new List<string> { "finally" }, _log);
        }

        [TestMethod]
        public void Execute_CatchAsyncHandlerReturnsCanceledTask_TaskCanceledExceptionPropagates_FinallyRuns_Test()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            var builder = TryBuilder.Do((Func<CancellationToken, int>)(ct => throw new InvalidOperationException("boom")), cts.Token)
                .CatchAsync<InvalidOperationException>((ex, ct) => Task.Delay(Timeout.Infinite, ct))
                .Fallback(() =>
                {
                    _log.Add("fallback");

                    return 42;
                })
                .Finally(() => _log.Add("finally"));

            Assert.ThrowsException<TaskCanceledException>(() => builder.Execute());

            CollectionAssert.AreEqual(new List<string> { "finally" }, _log);
        }

        [TestMethod]
        public void Execute_CatchAsyncHandlerReturnsNullTask_ThrowsInvalidOperationException_FallbackSkipped_FinallyRuns_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => throw new ArgumentException("boom")))
                .CatchAsync<ArgumentException>(ex => (Task)null)
                .Fallback(() =>
                {
                    _log.Add("fallback");

                    return 42;
                })
                .Finally(() => _log.Add("finally"));

            Assert.ThrowsException<InvalidOperationException>(() => builder.Execute());

            CollectionAssert.AreEqual(new List<string> { "finally" }, _log);
        }

        [TestMethod]
        public void Execute_CatchAsyncRegisteredBeforeCatchException_AsyncHandlerRuns_CatchExceptionNotRun_Test()
        {
            var failure = new InvalidOperationException("boom");

            var result = TryBuilder.Do((Func<int>)(() => throw failure))
                .CatchAsync<InvalidOperationException>(async ex =>
                {
                    await Task.Yield();
                    _log.Add("async");
                })
                .Catch<Exception>(ex => _log.Add("sync"))
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "async" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void Execute_CatchExceptionRegisteredBeforeCatchAsync_CatchExceptionRuns_AsyncHandlerNotRun_Test()
        {
            var failure = new InvalidOperationException("boom");

            var result = TryBuilder.Do((Func<int>)(() => throw failure))
                .Catch<Exception>(ex => _log.Add("sync"))
                .CatchAsync<InvalidOperationException>(async ex =>
                {
                    await Task.Yield();
                    _log.Add("async");
                })
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "sync" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void Execute_CatchAsyncUnderNonPumpingSynchronizationContext_StartsOnCallerThreadWithoutContext_NoDeadlock_ContextRestored_Test()
        {
            var context = new NonPumpingSynchronizationContext();
            var failure = new InvalidOperationException("boom");
            var callerThreadId = -1;
            var handlerThreadId = -2;
            SynchronizationContext handlerContext = new SynchronizationContext();
            SynchronizationContext contextAfter = null;
            TryResult<int> result = null;
            Exception executeFailure = null;

            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(context);
                callerThreadId = Environment.CurrentManagedThreadId;

                try
                {
                    result = TryBuilder.Do((Func<int>)(() => throw failure))
                        .CatchAsync<InvalidOperationException>(async ex =>
                        {
                            handlerThreadId = Environment.CurrentManagedThreadId;
                            handlerContext = SynchronizationContext.Current;
                            await Task.Delay(20);
                            _log.Add("after-await");
                        })
                        .Finally(() => _log.Add("finally"))
                        .Execute();
                    contextAfter = SynchronizationContext.Current;
                }
                catch (Exception e)
                {
                    executeFailure = e;
                }
            })
            {
                IsBackground = true
            };

            thread.Start();
            var finished = thread.Join(TimeSpan.FromSeconds(10));

            Assert.IsTrue(finished);
            Assert.IsNull(executeFailure);
            Assert.AreEqual(callerThreadId, handlerThreadId);
            Assert.IsNull(handlerContext);
            Assert.AreSame(context, contextAfter);
            Assert.AreEqual(0, context.PendingCount);
            CollectionAssert.AreEqual(new List<string> { "after-await", "finally" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void Execute_CatchAsyncHandlerThrowsUnderNonPumpingSynchronizationContext_CallerContextRestored_Test()
        {
            var context = new NonPumpingSynchronizationContext();
            var handlerFailure = new InvalidOperationException("handler");
            SynchronizationContext contextAfter = null;
            Exception caught = null;

            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(context);

                try
                {
                    TryBuilder.Do((Func<int>)(() => throw new InvalidOperationException("boom")))
                        .CatchAsync<InvalidOperationException>(ex => throw handlerFailure)
                        .Execute();
                }
                catch (Exception e)
                {
                    caught = e;
                }

                contextAfter = SynchronizationContext.Current;
            })
            {
                IsBackground = true
            };

            thread.Start();
            var finished = thread.Join(TimeSpan.FromSeconds(10));

            Assert.IsTrue(finished);
            Assert.AreSame(handlerFailure, caught);
            Assert.AreSame(context, contextAfter);
        }

        [TestMethod]
        public void Execute_NonGenericDoAction_CatchAsyncLambda_AwaitedBeforeExecuteReturns_Test()
        {
            var failure = new InvalidOperationException("boom");

            var result = TryBuilder.Do((Action)(() => throw failure))
                .CatchAsync<InvalidOperationException>(async ex =>
                {
                    await Task.Yield();
                    _log.Add("handler");
                })
                .Finally(() => _log.Add("finally"))
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "handler", "finally" }, _log);
            Assert.IsFalse(result.Succeeded);
            Assert.AreSame(failure, result.Exception);
            Assert.IsFalse(result.IsCanceled);
        }

        [TestMethod]
        public void Execute_CatchWithAsyncVoidMethodGroup_IsAccepted_SynchronousPartRunsBeforeExecuteReturns_Test()
        {
            var failure = new InvalidOperationException("boom");

            var result = TryBuilder.Do((Func<int>)(() => throw failure))
                .Catch<InvalidOperationException>(AsyncVoidInstanceMethod)
                .Execute();

            CollectionAssert.AreEqual(new List<string> { "async-void" }, _log);
            AssertRegularFailure(result, failure);
        }

        [TestMethod]
        public void CatchAsync_Sync_NullFuncHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchAsync<InvalidOperationException>((Func<InvalidOperationException, Task>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void CatchAsync_Sync_NullFuncTokenHandler_ThrowsArgumentNullException_Test()
        {
            var builder = TryBuilder.Do((Func<int>)(() => 1));

            var exception = Assert.ThrowsException<ArgumentNullException>(() =>
            {
                builder.CatchAsync<InvalidOperationException>((Func<InvalidOperationException, CancellationToken, Task>)null);
            });

            Assert.AreEqual("handler", exception.ParamName);
        }

        [TestMethod]
        public void TryBuilderSync_CatchAndCatchAsync_PublicOverloadSetIsExact_NoneObsoleteOrHidden_Test()
        {
            var overloads = typeof(TryBuilderSync<int>)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.Name == "Catch" || m.Name == "CatchAsync")
                .ToArray();

            var expected = new[]
            {
                "Catch<TException:Exception>(Action<TException>)",
                "Catch<TException:Exception>(Action<TException,CancellationToken>)",
                "CatchAsync<TException:Exception>(Func<TException,Task>)",
                "CatchAsync<TException:Exception>(Func<TException,CancellationToken,Task>)"
            };

            CollectionAssert.AreEqual(
                expected.OrderBy(s => s, StringComparer.Ordinal).ToList(),
                overloads.Select(DescribeCatchOverload).OrderBy(s => s, StringComparer.Ordinal).ToList());

            foreach (var overload in overloads)
            {
                Assert.AreEqual(typeof(TryBuilderSync<int>), overload.ReturnType, overload.ToString());
                AssertNotObsoleteOrHidden(overload);
            }
        }

        [TestMethod]
        public void TryBuilderAsync_Catch_HasExactlyThreePublicOverloads_NoneObsoleteOrHidden_Test()
        {
            var overloads = typeof(TryBuilderAsync<int>)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.Name == "Catch")
                .ToArray();

            var expected = new[]
            {
                "Catch<TException:Exception>(Action<TException>)",
                "Catch<TException:Exception>(Func<TException,Task>)",
                "Catch<TException:Exception>(Func<TException,CancellationToken,Task>)"
            };

            Assert.AreEqual(3, overloads.Length);
            CollectionAssert.AreEqual(
                expected.OrderBy(s => s, StringComparer.Ordinal).ToList(),
                overloads.Select(DescribeCatchOverload).OrderBy(s => s, StringComparer.Ordinal).ToList());

            foreach (var overload in overloads)
            {
                Assert.AreEqual(typeof(TryBuilderAsync<int>), overload.ReturnType, overload.ToString());
                AssertNotObsoleteOrHidden(overload);
            }
        }

        private static string DescribeCatchOverload(MethodInfo method)
        {
            var exceptionType = method.GetGenericArguments().Single();
            var handlerType = method.GetParameters().Single().ParameterType;
            var handlerName = handlerType.Name.Substring(0, handlerType.Name.IndexOf('`'));
            var handlerArguments = handlerType.GetGenericArguments()
                .Select(argument => argument == exceptionType ? "TException" : argument.Name);
            var constraints = exceptionType.GetGenericParameterConstraints().Select(constraint => constraint.Name);

            return method.Name
                + "<TException:" + string.Join(",", constraints) + ">"
                + "(" + handlerName + "<" + string.Join(",", handlerArguments) + ">)";
        }

        private static void AssertNotObsoleteOrHidden(MethodInfo method)
        {
            Assert.IsNull(method.GetCustomAttribute<ObsoleteAttribute>(), method.ToString());

            var browsable = method.GetCustomAttribute<EditorBrowsableAttribute>();

            Assert.IsFalse(browsable != null && browsable.State == EditorBrowsableState.Never, method.ToString());
        }
    }
}
