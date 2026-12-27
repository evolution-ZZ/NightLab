using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
namespace NightLab {
    // All accessibility reads live on one low-priority MTA background thread, never on
    // the graphics or hardware thread. UI updates are published only on transitions.
    internal sealed class SidebarFeed : IDisposable {
        readonly object gate=new object();
        readonly Action<LiveSeats> publish;
        Thread worker;
        bool closed,enabled;
        int generation;
        long stamp;
        internal SidebarFeed(Action<LiveSeats> callback){publish=callback;}
        internal bool Fresh {get{
            long ts=Interlocked.Read(ref stamp);
            return ts>0&&Stopwatch.GetTimestamp()-ts<Stopwatch.Frequency*5;
        }}
        internal void Enable(bool value){
            lock(gate){
                if(closed||value==enabled)return;
                generation++;enabled=value;
                Interlocked.Exchange(ref stamp,0);
                if(value&&worker==null){
                    worker=new Thread(Run){Name="NightLab sidebar",IsBackground=true,Priority=ThreadPriority.BelowNormal};
                    worker.SetApartmentState(ApartmentState.MTA);worker.Start();
                }
                Monitor.PulseAll(gate);
            }
        }
        public void Dispose(){
            lock(gate){closed=true;Monitor.PulseAll(gate);}
        }
        static string Catalog{get{return Path.Combine(Pulse.Home,"sqlite","codex.db");}}
        void Run(){
            var reader=new SidebarReader();
            var tracker=new SeatTracker();
            string prior=null;
            int activeGeneration=0,failures=0;
            long verifyAt=0;
            while(true){
                int token;
                lock(gate){
                    while(!closed&&!enabled)Monitor.Wait(gate);
                    if(closed)return;
                    token=generation;
                }
                if(token!=activeGeneration){
                    activeGeneration=token;prior=null;tracker=new SeatTracker();failures=0;
                }
                int wait=600;
                LiveSeats output=null;
                try{
                    var sample=reader.Read();
                    if(!sample.Ready)throw new IOException();
                    var busy=sample.Busy;
                    busy.Sort(StringComparer.Ordinal);
                    string current=string.Join("\0",busy);
                    long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    if(prior!=current||tracker.AwaitingEnd||now>=verifyAt||failures!=0||!Fresh){
                        var resolved=Pulse.MatchTitles(Catalog,busy,now);
                        output=tracker.Update(resolved,now,reader.StillListed);
                        prior=current;
                        verifyAt=now+(output.Unmatched>0?1:8);
                    }
                    failures=0;
                    if(busy.Count==0&&!tracker.AwaitingEnd)wait=850;
                }catch{
                    prior=null;
                    if(++failures==2)output=tracker.Update(null,0,s=>false);
                    wait=failures<2?500:3000;
                }
                lock(gate){
                    if(closed)return;
                    if(!enabled||token!=generation)continue;
                    if(failures==0)Interlocked.Exchange(ref stamp,Stopwatch.GetTimestamp());
                    if(output!=null)try{publish(output);}catch(InvalidOperationException){}
                    Monitor.Wait(gate,wait);
                }
            }
        }
    }
}
