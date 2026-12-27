using System;
using System.Threading;

namespace NightLab {
    sealed partial class Lab {
        static void InstanceChecks() {
            string name=@"Local\NightLab_Test_"+Guid.NewGuid().ToString("N");
            int ui=Thread.CurrentThread.ManagedThreadId,calls=0;
            Action pending=null;
            using(var posted=new AutoResetEvent(false))
            using(var wake=new InstanceWake(name)) {
                Need(InstanceWake.Request(name),"restore during startup");
                wake.Listen(delegate(Action action){pending=action;posted.Set();},
                    delegate{Need(Thread.CurrentThread.ManagedThreadId==ui,"restore on UI thread");calls++;});
                Need(posted.WaitOne(3000)&&calls==0,"restore waits for UI dispatch");
                pending();
                Need(calls==1,"first restore");
                Need(InstanceWake.Request(name)&&posted.WaitOne(3000),"second launch sends another request");
                wake.Dispose();
                pending();
                Need(calls==1,"queued restore cancelled on close");
            }
            Need(!InstanceWake.Request(name),"legacy or closed instance has no listener");
        }
    }
}
