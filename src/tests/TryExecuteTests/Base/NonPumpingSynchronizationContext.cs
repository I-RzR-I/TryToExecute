using System.Collections.Concurrent;
using System.Threading;

namespace TryExecuteTests.Base
{
    public sealed class NonPumpingSynchronizationContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<SendOrPostCallback> _pending = new ConcurrentQueue<SendOrPostCallback>();

        public int PendingCount => _pending.Count;

        public override void Post(SendOrPostCallback d, object state) => _pending.Enqueue(d);

        public override void Send(SendOrPostCallback d, object state) => _pending.Enqueue(d);

        public override SynchronizationContext CreateCopy() => this;
    }
}