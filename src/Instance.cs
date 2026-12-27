using System;
using System.Security.AccessControl;
using System.Threading;

namespace NightLab {
    // The mutex owner creates the event before building the form. An early request
    // remains signalled until the UI handle is ready, including a slow first launch.
    internal sealed class InstanceWake : IDisposable {
        const string Suffix=".Restore";
        readonly EventWaitHandle signal;
        RegisteredWaitHandle listener;
        volatile bool closed;

        internal InstanceWake(string gateName) {
            try {
                // An unrelated pre-existing event could be manual-reset and keep firing.
                bool created;
                var handle=new EventWaitHandle(false,EventResetMode.AutoReset,gateName+Suffix,out created);
                if(created)signal=handle;
                else handle.Dispose();
            } catch(UnauthorizedAccessException) {
            } catch(WaitHandleCannotBeOpenedException) { }
        }

        internal static bool Request(string gateName) {
            // The other process can still be between creating its mutex and event.
            for(int attempt=0;attempt<6;attempt++) {
                if(attempt!=0)Thread.Sleep(40);
                try {
                    EventWaitHandle target;
                    if(EventWaitHandle.TryOpenExisting(gateName+Suffix,EventWaitHandleRights.Modify,out target))
                        using(target)return target.Set();
                } catch(UnauthorizedAccessException) { return false; }
            }
            return false;
        }

        internal void Listen(Action<Action> post, Action restore) {
            if(signal==null||closed||listener!=null)return;
            int queued=0;
            listener=ThreadPool.RegisterWaitForSingleObject(signal,delegate {
                if(closed||Interlocked.Exchange(ref queued,1)!=0)return;
                try {
                    post(delegate {
                        Interlocked.Exchange(ref queued,0);
                        if(!closed)restore();
                    });
                } catch(InvalidOperationException) {
                    // A form may lose its handle between the wait and BeginInvoke.
                    Interlocked.Exchange(ref queued,0);
                }
            },null,Timeout.Infinite,false);
        }

        public void Dispose() {
            if(closed)return;
            closed=true;
            if(listener!=null)listener.Unregister(null);
            if(signal!=null)signal.Dispose();
        }
    }
}
