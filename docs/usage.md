Once the package is added/installed in your class you can use methods inherited from `TryCatchExecuteBase` or `TryCatchExecuteStaticBase`.

The difference between these two is that one is an abstract class with virtual methods and the other is a simple class with static methods.
So there are available two methods: `TryToExecute` and `TryToExecuteAsync` with different number of input parameters.

```csharp
public class Foo : TryCatchExecuteBase
{
    public IResult SetFoo(object foo)
    {
        var exec = TryToExecute(
            () => { return Result.Success(); }, 
            () => { return Result.Failure("Error"); });
            
        return exec;
    }
}
```


```csharp
public class Foo : TryCatchExecuteStaticBase
{
    public IResult SetFoo(object foo)
    {
        var exec = TryToExecute(
            () => { return Result.Success(); }, 
            () => { return Result.Failure("Error"); });
            
        return exec;
    }
    
    public bool SetFoo1(object foo)
    {
        var exec = TryToExecute(
            () => { return true; }, 
            false);
            
        return exec;
    }
}
```

Available methods with parameters:

SYNC
- `TResult TryToExecute<TResult>(TResult execRequest, TResult onFailureResult, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult>(TResult execRequest, TResult onFailureResult, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult>(Func<TResult> execFunc, TResult onFailureResult, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult>(Func<TResult> execFunc, TResult onFailureResult, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult>(Func<TResult> execFunc, Func<TResult> onFailureResult, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult>(Func<TResult> execFunc, Func<TResult> onFailureResult, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`

**If is NETSTANDARD 2.0 OR GREATER**
- `TResult TryToExecute<TResult, TLogger>(Func<TResult> execFunc, TResult onFailureResult, ILogger<TLogger> exceptionLogger, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult, TLogger>(Func<TResult> execFunc, TResult onFailureResult, ILogger<TLogger> exceptionLogger, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult, TLogger>(Func<TResult> execFunc, Func<TResult> onFailureResult, ILogger<TLogger> exceptionLogger, bool forceCallGarbageCollector = false)`
- `TResult TryToExecute<TResult, TLogger>(Func<TResult> execFunc, Func<TResult> onFailureResult, ILogger<TLogger> exceptionLogger, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`


ASYNC
- `Task<TResult> TryToExecuteAsync<TResult>(Func<Task<TResult>> execFunc, TResult onFailureResult, bool forceCallGarbageCollector = false)`
- `Task<TResult> TryToExecuteAsync<TResult>(Func<Task<TResult>> execFunc, TResult onFailureResult, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`
- `Task<TResult> TryToExecuteAsync<TResult, TLogger>(Func<Task<TResult>> execFunc, TResult onFailureResult, ILogger<TLogger> exceptionLogger, bool forceCallGarbageCollector = false)`
- `Task<TResult> TryToExecuteAsync<TResult, TLogger>(Func<Task<TResult>> execFunc, TResult onFailureResult, ILogger<TLogger> exceptionLogger, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`
- `Task<TResult> TryToExecuteAsync<TResult>(Func<Task<TResult>> execFunc, Func<TResult> onFailureResult, bool forceCallGarbageCollector = false)`
- `Task<TResult> TryToExecuteAsync<TResult>(Func<Task<TResult>> execFunc, Func<TResult> onFailureResult, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`
 - `Task<TResult> TryToExecuteAsync<TResult>(Func<Task<TResult>> execFunc, Func<Task<TResult>> onFailureResult, bool forceCallGarbageCollector = false)`
 - `Task<TResult> TryToExecuteAsync<TResult>(Func<Task<TResult>> execFunc, Func<Task<TResult>> onFailureResult, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`

**If is NETSTANDARD 2.0 OR GREATER**
- `Task<TResult> TryToExecuteAsync<TResult, TLogger>(Func<Task<TResult>> execFunc, Func<TResult> onFailureResult, ILogger<TLogger> exceptionLogger, bool forceCallGarbageCollector = false)`
 - `Task<TResult> TryToExecuteAsync<TResult, TLogger>(Func<Task<TResult>> execFunc, Func<TResult> onFailureResult, ILogger<TLogger> exceptionLogger, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`
 - `Task<TResult> TryToExecuteAsync<TResult, TLogger>(Func<Task<TResult>> execFunc, Func<Task<TResult>> onFailureResult, ILogger<TLogger> exceptionLogger, bool forceCallGarbageCollector = false)`
 - `Task<TResult> TryToExecuteAsync<TResult, TLogger>(Func<Task<TResult>> execFunc, Func<Task<TResult>> onFailureResult, ILogger<TLogger> exceptionLogger, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false)`

---

### Cancellation (`CancellationToken`)

Every `async` method above has a **token-aware** sibling overload: the execute delegate becomes `Func<CancellationToken, Task<TResult>>` and a trailing `CancellationToken cancellationToken = default` parameter is added. These overloads are purely additive — the existing ones are unchanged.

```csharp
public class Foo : TryCatchExecuteBase
{
    public Task<IResult> SetFooAsync(CancellationToken cancellationToken = default)
        => TryToExecuteAsync(
            async ct =>
            {
                await SomeIoAsync(ct);       // the token flows INTO your delegate
                return Result.Success();
            },
            Result.Failure("Error"),
            cancellationToken: cancellationToken);
}
```

Semantics are consistent across the base classes and `TryRetryPolicy`:

- The token is checked (`ThrowIfCancellationRequested`) **before** the execute delegate runs, and is passed into the delegate.
- A canceled operation throws `OperationCanceledException` (this also covers `TaskCanceledException`). An `OperationCanceledException` is **never** routed to the `onFailureResult` / fallback value — it propagates to the caller.
- The `finally` block still runs on cancellation.
- Passing `default` / `CancellationToken.None` behaves exactly like the non-token overloads.

`TryBuilder` checks the token only when `Retry` is set; on the builder, an `OperationCanceledException` from the try block, the retry or `Fallback` propagates unless a registered `CatchCancellation` handler matches it (untyped handlers match all; see TryBuilder -> Cancellation).

For example, the token-aware siblings of the two simplest overloads are:

- `Task<TResult> TryToExecuteAsync<TResult>(Func<CancellationToken, Task<TResult>> execFunc, TResult onFailureResult, bool forceCallGarbageCollector = false, CancellationToken cancellationToken = default)`
- `Task<TResult> TryToExecuteAsync<TResult>(Func<CancellationToken, Task<TResult>> execFunc, Func<TResult> onFailureResult, Func<TResult> finallyExecFunc, bool forceCallGarbageCollector = false, CancellationToken cancellationToken = default)`

---

### TryBuilder -> A fluent code invoke API.

TryExecute is a fluent, strongly-typed Try / Catch / Finally execution framework for .NET with first-class support for:

- Async / sync / ValueTask
- Typed catch handlers
- Retry policies with backoff + jitter
- Deterministic retry behavior for testing
- Fallback values
- Cancellation tokens
- Multiple finally blocks (LIFO execution)
- Allocation-aware design

This library is designed for explicit control flow, testability, and developer ergonomics.


---
##### The base methods

-> `Do` - Execute base code.

-> `Catch` - Catches the given handler (Exception catch handler).

-> `CatchAsync` - Catch handler that can `await`, for the synchronous `Execute()`.

-> `CatchCancellation` - Opt-in handler for `OperationCanceledException` raised by the try block, the retry around it or `Fallback` (an `AggregateException` made only of cancellations counts too); `CatchCancellation<TException>` handles only that cancellation type and types derived from it.

-> `Finally` - The final execution function (in the finally block).

-> `Retry` - The retry execute function policy.

-> `Fallback` - The fallback execute function.

-> `Execute`/`ExecuteAsync` - Execute the given flow.

---

##### Basic Usage
```csharp
var result = await TryBuilder
    .Do(async ct =>
    {
        await Task.Delay(100, ct);
        return 42;
    })
    .ExecuteAsync();

if (result.Succeeded)
{
    Console.WriteLine(result.Value);
}
else
{
    Console.WriteLine(result.Exception);
}
```

`result.OriginalException` holds the failure that `Exception` replaced (for example when `Fallback` throws, or when `CatchCancellation` handles a cancellation after a failed retry attempt); otherwise it is `null`. It is diagnostic data: log it on the server and do not return it, or the `TryResult`, to HTTP clients.

##### Sync execution
```csharp
var result = TryBuilder
    .Do(() => 10 / 2)
    .Execute();

Console.WriteLine(result.Value);
```

##### Catch Handlers (Typed)

You can attach multiple typed catch handlers.
```csharp
var result = await TryBuilder
    .Do<int>(async ct =>
    {
        throw new TimeoutException();
    })
    .Catch<TimeoutException>(ex =>
    {
        Console.WriteLine("Timeout occurred");
    })
    .Catch<Exception>(ex =>
    {
        Console.WriteLine("General error");
    })
    .ExecuteAsync();
```

Handlers are checked in the order you register them and only the first match runs, so put specific types like `TimeoutException` before `Catch<Exception>`, as above.

A catch handler is for logging or reacting to the error; the result is still a failure. To return a value instead, add a `Fallback`. Then `result.Succeeded` is `true` and the original exception is not kept, so log it in a catch handler first.

An `OperationCanceledException` never reaches `Catch` (see **Cancellation** below).

If a catch handler needs to `await` and the chain uses a synchronous `Do(...)` with `Execute()`, register it with `CatchAsync`: `Execute` waits for the handler to finish. With `Do(async ...)` and `ExecuteAsync`, `Catch` accepts an `async` handler directly. An `async` lambda passed to plain `Catch` on the synchronous builder is not awaited, so `Execute` can return before it finishes and an exception from it can crash the process.

##### Finally Blocks (Multiple, LIFO)

You can register **multiple finally blocks**.
They execute in reverse order (stack-style).

```csharp
var result = await TryBuilder
    .Do(async ct =>
    {
        Console.WriteLine("Doing work");
        return 1;
    })
    .Finally(() => Console.WriteLine("Cleanup 1"))
    .Finally(() => Console.WriteLine("Cleanup 2"))
    .ExecuteAsync();
```
Execution order:

```xml
Doing work
Cleanup 2
Cleanup 1
```

Exceptions thrown inside `Finally` are swallowed by default.


##### Retry Support

Retry a failing block a few times before giving up.

**Basic retry**

Set the number of attempts with `TryRetryOptions`:

```csharp
var result = await TryBuilder
    .Do(async ct =>
    {
        throw new IOException("temporary");
    })
    .Retry(new TryRetryOptions
    {
        MaxAttempts = 3
    })
    .ExecuteAsync();
```

`MaxAttempts` counts the first try too, so this runs the block at most three times.

**Backoff**

By default `Retry` already waits a random time between attempts, and the longest possible wait doubles each time (starting at 200 ms). To choose the delay yourself, pass `TryRetryPolicy.Fixed(...)` (same wait every time) or `TryRetryPolicy.Exponential(...)`:

```csharp
var result = await TryBuilder
    .Do(async ct => await CallApiAsync(ct), cancellationToken)
    .Retry(TryRetryPolicy.Exponential(maxAttempts: 4, baseDelay: TimeSpan.FromMilliseconds(200)))
    .ExecuteAsync();
```

**Choosing what to retry**

Use `ShouldRetryOn` to retry only the failures worth retrying, and `OnRetry` to log each failed attempt:

```csharp
.Retry(new TryRetryOptions
{
    MaxAttempts = 3,
    ShouldRetryOn = ex => ex is HttpRequestException,
    OnRetry = (attempt, ex) => logger.LogWarning(ex, "Attempt {Attempt} failed", attempt)
})
```

An `OperationCanceledException` is never retried, and canceling the token also cuts the wait between attempts short (see **Cancellation** below).

##### Cancellation

Pass a `CancellationToken` to `Do(...)`; it flows into the try block and into the `Catch`, `CatchCancellation`, `Finally`, and `Fallback` handlers that take a token.

```csharp
using var cts = new CancellationTokenSource();

var result = await TryBuilder
    .Do(async ct => await FooAsync(ct), cts.Token)
    .Finally(async () => await CleanupAsync(CancellationToken.None)) // runs even after a cancellation
    .Fallback(async ct => await GetCachedAsync(ct)) // receives the same token
    .ExecuteAsync();
```

By default, an `OperationCanceledException` from the try block or its retries is thrown out of `Execute`/`ExecuteAsync`; you get an exception, not a `TryResult`. `Catch` and `Fallback` are skipped, and every `Finally` block still runs. To get a `TryResult`, register a `CatchCancellation` handler that matches the cancellation (untyped handlers match all).

###### Handling cancellation with `CatchCancellation`

Register `CatchCancellation` to turn that `OperationCanceledException` into a result: its handler runs, and the builder returns a failed `TryResult` with `IsCanceled == true` instead of throwing. For example, when reading an ASP.NET request body, the client may disconnect:

```csharp
var bodyRead = await TryBuilder
    .Do<IResult<int>>(async () => await ReadBodyAsync(context))
    .CatchCancellation(async cancellation =>
    {
        if (context.RequestAborted.IsCancellationRequested)
        {
            AnswerClientClosedRequest(context, logger);
            return;
        }

        await WriteUnexpectedFaultAsync(context, logger, cancellation);
    })
    .ExecuteAsync();

if (bodyRead.IsCanceled)
    return Result<int>.Failure("message");

if (!bodyRead.Succeeded)
    return Result<int>.Failure(bodyRead.Exception.Message);

var body = bodyRead.Value;
```

A `return` inside the handler only leaves the handler, not your method. So check `IsCanceled` or `Succeeded` after `ExecuteAsync`, as shown, and return your own value from there. In this example, when `IsCanceled` is `true` the handler has already written the response, so the code after `ExecuteAsync` only returns a value.

If your handler also takes the token (`(cancellation, ct) => ...`), `ct` is usually already canceled: anything that observes it throws, and that exception comes out of `Execute`/`ExecuteAsync` even with `CatchCancellation` registered. A `Finally` block that takes the token gets the same canceled token, and there the exception is swallowed, so the cleanup silently does not happen. For cleanup or writing a response, use `CancellationToken.None` or a new timeout token.

###### Handling one type of cancellation

To handle only one type of cancellation, use `CatchCancellation<TException>` with `OperationCanceledException` or a subclass such as `TaskCanceledException`. The handler runs only for that type and types derived from it. It works on both builders, and with the synchronous `Execute()` an `async` handler is waited for before `Finally` runs.

You can register several handlers. Every handler whose type matches runs, in the order you registered them. An untyped `CatchCancellation(...)` matches every cancellation.

```csharp
var result = await TryBuilder
    .Do(async ct => await client.GetStringAsync(url, ct), token)
    .CatchCancellation<TaskCanceledException>(canceled => logger.LogWarning("Request timed out or was canceled"))
    .CatchCancellation(canceled => metrics.Increment("canceled"))
    .ExecuteAsync();
```

For a `TaskCanceledException`, both handlers run: first the typed one, then the untyped one. For a plain `OperationCanceledException`, only the untyped one runs.

If no registered handler matches, the cancellation is thrown out of `Execute`/`ExecuteAsync`, just as if you had not registered `CatchCancellation`. `Catch` and `Fallback` are skipped, and `Finally` still runs.

The type depends on what stopped the work. `ct.ThrowIfCancellationRequested()`, the retry's token check before each attempt and the synchronous retry's wait between attempts throw `OperationCanceledException`; `Task.Delay` (also the async retry's wait between attempts), `HttpClient` and awaiting a canceled task throw `TaskCanceledException`.