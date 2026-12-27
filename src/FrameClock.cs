using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NightLab {
    sealed partial class Lab {
        // Optional one-minute local QA run. This records only numeric presentation
        // timings and foreground state, and is never enabled on a normal launch.
        Action frameSample;
        internal void MeasureCadence(){
            var file=System.IO.Path.Combine(Environment.CurrentDirectory,"frames-"+Process.GetCurrentProcess().Id+".txt");
            double last=0,first=0;
            var intervals=new System.Collections.Generic.List<double>(300);
            bool focused=false;
            frameSample=delegate{
                double now=time.Elapsed.TotalMilliseconds;
                if(now>60000){frameSample=null;return;}
                if(focused!=foreground||last==0||now-last>500){
                    focused=foreground;intervals.Clear();first=last=now;return;
                }
                intervals.Add(now-last);last=now;
                if(now-first<3000)return;
                intervals.Sort();
                string report=String.Format("{0} fps {1:F1}  p50 {2:F1} ms  p95 {3:F1} ms\r\n",
                    focused?"front":"unfocused",1000*intervals.Count/(now-first),
                    intervals[intervals.Count/2],intervals[(int)(intervals.Count*.95)]);
                intervals.Clear();first=now;
                ThreadPool.QueueUserWorkItem(delegate(object unused){try{System.IO.File.AppendAllText(file,report);}catch{}});
            };
        }
    }
    // A single, per-window deadline timer. Never change the system timer resolution.
    // The UI accepts at most one animation request. If a render runs late, skip its
    // missed deadline rather than trying to render every elapsed simulation step.
    internal sealed class FrameClock : IDisposable {
        readonly object gate=new object();
        readonly Action dispatch;
        Thread worker;
        int rate,queued;
        bool done;
        public FrameClock(Action request){dispatch=request;}
        public void Set(int fps){
            lock(gate){
                if(done||rate==fps)return;
                rate=fps;
                if(fps>0&&worker==null) {
                    worker=new Thread(Run){Name="NightLab frames",IsBackground=true};
                    worker.Start();
                }
                Monitor.PulseAll(gate);
            }
        }
        public void Complete(){Interlocked.Exchange(ref queued,0);}
        public void Dispose(){
            lock(gate){done=true;Monitor.PulseAll(gate);}
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr security,string name,uint flags,uint access);
        [DllImport("kernel32.dll")]
        static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long due,int repeat,IntPtr routine,IntPtr arg,bool resume);
        [DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(SafeWaitHandle timer,uint timeout);
        static SafeWaitHandle Clock(){
            try{return CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002);}catch(EntryPointNotFoundException){return null;}
        }
        static void Wait(SafeWaitHandle timer,long ticks){
            if(ticks<=0)return;
            long delay=Math.Max(1,ticks*10000000L/Stopwatch.Frequency);
            if(timer!=null&&!timer.IsInvalid){
                long deadline=-delay;
                if(SetWaitableTimer(timer,ref deadline,0,IntPtr.Zero,IntPtr.Zero,false)){
                    WaitForSingleObject(timer,(uint)(delay/10000+25));return;
                }
            }
            Thread.Sleep(Math.Max(1,(int)(delay/10000)));
        }
        void Run(){
            using(var timer=Clock()){
                long next=0;int last=0;
                while(true){
                    int fps;
                    lock(gate){
                        while(!done&&rate==0){last=0;Monitor.Wait(gate);}
                        if(done)return;
                        fps=rate;
                    }
                    long step=Stopwatch.Frequency/fps;
                    long now=Stopwatch.GetTimestamp();
                    if(last!=fps){next=now+step;last=fps;}
                    Wait(timer,next-now);
                    lock(gate){if(done)return;if(fps!=rate)continue;}
                    if(Interlocked.CompareExchange(ref queued,1,0)==0){
                        try{dispatch();}catch(InvalidOperationException){Complete();}
                    }
                    now=Stopwatch.GetTimestamp();
                    next+=step;
                    if(next<now+step/3)next=now+step;
                }
            }
        }
    }
}
