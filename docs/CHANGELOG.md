### **v3.1.0.5352** [[RzR](mailto:108324929+I-RzR-I@users.noreply.github.com)] 22-12-2026
* [db28616] (RzR) -> Update the documentation and readme files.
* [fcef077] (RzR) -> Add typed CatchCancellation<TException> for specific cancellation types.
* [460d3a7] (RzR) -> Apply review fixes and update docs for CatchCancellation/CatchAsync.
* [496c815] (RzR) -> Run async handlers on the sync builder instead of rejecting them.
* [ac2f5b0] (RzR) -> Add TryResult.OriginalException and accept throw-only lambdas in sync CatchCancellation.
* [afaf650] (RzR) -> Handle Fallback and aggregate cancellations in CatchCancellation and fix XML doc warnings.
* [c924b7a] (RzR) -> Cleanup the methods summary format.
* [ce01651] (RzR) -> Add opt-in CatchCancellation to TryBuilder and TryResult.IsCanceled.

### **v3.0.0.34** [[RzR](mailto:108324929+I-RzR-I@users.noreply.github.com)] 14-08-2026
* [cb87cc9] (RzR) -> Auto commit uncommited files
* [50e0afd] (RzR) -> Add CancellationToken support across async APIs and fix TryBuilder

### **v2.1.0.7515** [[RzR](mailto:108324929+I-RzR-I@users.noreply.github.com)] 15-12-2025
* [0a85d60] (RzR) -> Auto commit uncommited files
* [65d00ee] (RzR) -> Add code version generate scripts
* [fbae95c] (RzR) -> Add `TryBuilder` helper.

### v1.1.2.4376
-> Add `Func<Exception, Task<TResult>>` and `Func<Exception, TResult>` execute in catch block; <br/>

### v1.1.1.7383
-> Add `Func<Task<TResult>>` execute in finally block; <br/>
-> Add `Func<Task>` execute in finally block; <br/>
-> Add `Action` execute in finally block; <br/>
-> Small adjustments in finally block action execution; <br/>

### v1.1.0.0
-> Adjust namespase and add entry point; <br/>
-> Add new methods with action execution in finally block.

### v2.0.0.0
-> Add temp internal request analyze async or sync; <br/>
-> Add internal helper to set variables to default value; <br/>
-> Move code execution to internal more generic code/methods; <br/>
-> Refactor and clean code to use more generic functionalities; <br/>
-> Add missing and minimum required tests to cover base functionalities; <br/>
-> Add methods(`SetToDefaultIfPresent`) in the base class to set variables to default value; <br/>
