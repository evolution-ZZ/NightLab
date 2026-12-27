using System;
using System.Collections.Generic;

namespace NightLab {
    // The UI thread owns this rolling, memory-only log. Keys never appear on the canvas.
    internal sealed class Logbook {
        internal sealed class Entry {
            internal long At;
            internal Job Task;
            internal string State,Detail;
            internal bool Unread;
        }
        internal sealed class Point {
            internal long At;
            internal Metrics Data;
        }
        internal static long Clock {get{return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
        internal const int Span=900;
        internal readonly List<Point> Samples=new List<Point>(456);
        internal readonly List<Entry> Events=new List<Entry>(), Notices=new List<Entry>();
        internal readonly List<Entry> Waiting=new List<Entry>();
        internal readonly TaskBatch Batch=new TaskBatch();
        readonly Dictionary<string,Entry> observed=new Dictionary<string,Entry>();
        readonly Dictionary<string,Entry> watched=new Dictionary<string,Entry>();
        readonly HashSet<string> writing=new HashSet<string>();
        readonly HashSet<string> terminals=new HashSet<string>();
        readonly Queue<string> order=new Queue<string>();
        internal int Unread;
        internal static string Phase(Job j) {
            return String.IsNullOrEmpty(j.State)?"running":j.State;
        }
        internal static bool Finished(Job j) {
            return j!=null&&(j.State=="completed"||j.State=="stopped"||j.State=="failed"||j.State=="ended");
        }
        internal static string Label(string state,string kind="") {
            switch(state){
                case "thinking":return "思考中";
                case "reading":return "读取中";
                case "writing":return "写入中";
                case "executing":return "执行中";
                case "waiting":return kind=="input"?"待补充输入":kind=="approval"?"待审批":"待确认";
                case "failed":return "发生异常";
                case "completed":return "本轮完成";
                case "stopped":return "本轮中止";
                case "ended":return "活动结束";
                case "watch":return "开始观察";
                case "write":return "首次写入";
                case "exited":return "进程退出";
                case "unavailable":return "信号不可用";
                case "resume":return "恢复采样";
                case "detached":return "解除观察";
                default:return "处理中";
            }
        }
        internal void ReadAll(){
            foreach(var e in Notices)e.Unread=false;
            Unread=0;
        }
        internal void Read(Entry e){if(e.Unread){e.Unread=false;Unread--;}}
        internal void Tick(long now,Metrics m){
            if(m!=null)Samples.Add(new Point{At=now,Data=m});
            while(Samples.Count>455||Samples.Count>0&&Samples[0].At<now-Span)Samples.RemoveAt(0);
            Events.RemoveAll(e=>e.At<now-Span);
        }
        internal Entry Add(Job j,string state,long at,bool alert,string detail=""){
            var e=new Entry{At=at,Task=j,State=state,Unread=alert,Detail=detail};
            int n=0;
            while(n<Events.Count&&Events[n].At>at)n++;
            Events.Insert(n,e);
            if(Events.Count>240)Events.RemoveAt(240);
            if(alert){
                Unread++;
                int i=0;
                while(i<Notices.Count&&Notices[i].At>at)i++;
                Notices.Insert(i,e);
                if(Notices.Count>72){Read(Notices[72]);Notices.RemoveAt(72);}
            }
            return e;
        }
        internal void Finish(Job j,long now){
            if(j==null||!Finished(j))return;
            string id=j.Key+"/"+(String.IsNullOrEmpty(j.Turn)?j.Start.ToString():j.Turn);
            if(!terminals.Add(id))return;
            Batch.Finish(j);
            order.Enqueue(id);
            if(order.Count>512)terminals.Remove(order.Dequeue());
            observed.Remove(j.Key);
            Add(j,j.State,j.End>0&&j.End<=now?j.End:now,!j.Sub||j.State=="failed");
        }
        internal void Tasks(Pulse current,Pulse sync,LiveSeats side,long now){
            Waiting.Clear();
            var seen=new HashSet<string>();
            var roots=new HashSet<string>();
            if(current!=null){
                foreach(var j in current.Jobs)Observe(j,now,seen,roots);
                foreach(var j in current.Agents)Observe(j,now,seen,roots);
            }
            if(seen.Count==observed.Count)return;
            foreach(var key in new List<string>(observed.Keys)){
                if(seen.Contains(key))continue;
                Entry e=observed[key];
                Job old=e.Task, marker=null;
                long stop=0;
                if(old.Gpt){
                    if(sync!=null)sync.Ends.TryGetValue(key,out marker);
                    if(side!=null&&side.Ready)side.Stopped.TryGetValue(key,out stop);
                    if(marker!=null&&marker.End>=old.Start||stop>0&&stop>=old.Start){
                        bool explicitEnd=marker!=null&&marker.End>=old.Start;
                        Finish(new Job{Key=key,Root=key,Gpt=true,Title=old.Title,Start=old.Start,
                            End=explicitEnd?marker.End:stop,State=explicitEnd?marker.State:"ended"},now);
                        continue;
                    }
                }
                // A collapsed sidebar, stale signal or unavailable store is not a completion.
                if(e.State!="unavailable")observed[key]=Add(old,"unavailable",now,false);
                else if(now-e.At>Span)observed.Remove(key);
            }
        }
        void Observe(Job j,long now,HashSet<string> seen,HashSet<string> roots){
            if(Finished(j)){Finish(j,now);return;}
            seen.Add(j.Key);
            Entry old;
            string state=Phase(j);
            if(!observed.TryGetValue(j.Key,out old)||old.State!=state||j.WaitKind!=old.Task.WaitKind||j.WaitId!=old.Task.WaitId||
                (!j.Gpt&&(j.Start!=old.Task.Start||j.Turn!=old.Task.Turn))){
                old=Add(j,state,now,false);
                observed[j.Key]=old;
            }else if(j.Gpt&&j.Title!=old.Task.Title){
                // A catalog title can arrive after the first activity signal. Keep
                // the original timeline event intact when updating the live label.
                old=new Entry{At=old.At,Task=j,State=state,Detail=old.Detail};
                observed[j.Key]=old;
            }
            if(state=="waiting"&&roots.Add(j.Root))Waiting.Add(old);
        }
        internal void Forget(string key,long now){
            Entry e;
            if(watched.TryGetValue(key,out e))Add(e.Task,"detached",now,false,e.Detail);
            watched.Remove(key);writing.Remove(key);
        }
        internal void Watch(List<WatchRow> rows,long now){
            foreach(var row in rows){
                Entry e;
                string id=row.Id+"/"+row.Born;
                if(!watched.TryGetValue(row.Key,out e)||e.Task.Turn!=id){
                    var j=new Job{Key=row.Key,Root=row.Key,Title=row.Title,Turn=id,Gpt=row.Key.StartsWith("gpt/")};
                    e=Add(j,"watch",new DateTimeOffset(row.Since).ToUnixTimeSeconds(),false,row.Name);
                    watched[row.Key]=e;writing.Remove(row.Key);
                }
                if(row.State=="running"&&row.Write>0&&writing.Add(row.Key))Add(e.Task,"write",now,false,row.Name);
                string stage=row.State=="running"?(e.State=="unavailable"?"resume":e.State):row.State;
                if(e.State==stage)continue;
                long at=stage=="exited"&&row.Ended!=DateTime.MinValue?new DateTimeOffset(row.Ended).ToUnixTimeSeconds():now;
                watched[row.Key]=Add(e.Task,stage,at,stage=="exited",row.Name);
            }
        }
    }
}
