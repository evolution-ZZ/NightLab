using System;
using System.Collections.Generic;

namespace NightLab {
    [Flags]
    internal enum AlertKind {
        None=0, Failed=1, Exited=2, AllDone=4, Completed=8,
        Approval=16, Input=32, Stopped=64, Ended=128,
        Default=Failed|Exited|AllDone, All=255
    }

    // UI thread only. The inbox owns its read state. Desktop delivery never changes it.
    internal sealed class DesktopAlerts {
        const int Interval=6, MaxAge=60, DropoutGrace=12;
        sealed class Wait {
            internal string Key,Turn,Request;
            internal AlertKind Kind,Reported;
            internal long LastSeen;
        }
        readonly Dictionary<string,Wait> waits=new Dictionary<string,Wait>();
        readonly List<Logbook.Entry> queued=new List<Logbook.Entry>();
        HashSet<Logbook.Entry> seen;
        long next,last;
        long? doneAt;

        static AlertKind Category(string state){
            switch(state){
                case "failed":return AlertKind.Failed;
                case "exited":return AlertKind.Exited;
                case "completed":return AlertKind.Completed;
                case "stopped":return AlertKind.Stopped;
                case "ended":return AlertKind.Ended;
                default:return AlertKind.None;
            }
        }

        internal string Update(Logbook book,long now,bool deliver,AlertKind kinds=AlertKind.Default,
                               bool allDone=false,bool idle=true){
            bool enabled=deliver&&seen!=null&&now>=last;
            if(!enabled)kinds=AlertKind.None;
            last=now;
            if(!enabled){
                queued.Clear();
                next=now;
            }else{
                // Entries remain stable when opened, read or reordered. Two turns
                // that finish in the same second are still two separate entries.
                queued.RemoveAll(e=>(Category(e.State)&kinds)==0);
                foreach(var e in book.Notices)
                    if(!seen.Contains(e)&&(Category(e.State)&kinds)!=0)queued.Add(e);
            }
            seen=new HashSet<Logbook.Entry>(book.Notices);
            // Only the caller can confirm that the whole group finished successfully.
            if(!idle||(kinds&AlertKind.AllDone)==0)doneAt=null;
            else if(allDone)doneAt=now;
            else if(doneAt<now-MaxAge)doneAt=null;
            bool due=enabled&&now>=next;
            int input=0,approval=0;
            var active=new HashSet<string>();
            foreach(var e in book.Waiting){
                var j=e.Task;
                string root=j.Root??j.Key;
                if(root==null||!active.Add(root))continue;
                Wait w;
                if(!waits.TryGetValue(root,out w)||(w.Key==j.Key&&(w.Turn!=j.Turn||w.Request!=j.WaitId)))
                    waits[root]=w=new Wait();
                w.LastSeen=now; w.Key=j.Key; w.Turn=j.Turn; w.Request=j.WaitId;
                // Re-evaluate live waits at delivery time. A resolved request
                // should never generate a stale prompt after the cooldown.
                w.Kind=j.WaitKind=="approval"?AlertKind.Approval:j.WaitKind=="input"?AlertKind.Input:AlertKind.None;
                if(due&&w.Reported!=w.Kind&&(kinds&w.Kind)!=0){
                    if(w.Kind==AlertKind.Approval)approval++;
                    else if(w.Kind==AlertKind.Input)input++;
                }
                if(due)w.Reported=w.Kind;
            }
            foreach(string root in new List<string>(waits.Keys)){
                var w=waits[root];
                if(w.LastSeen<now-DropoutGrace||w.LastSeen>now)waits.Remove(root);
                // Cancel an unchecked category even during a brief signal dropout.
                else if((kinds&w.Kind)==0)w.Reported=w.Kind;
            }
            if(!due)return null;

            int failed=0,stopped=0,completed=0,ended=0,exited=0;
            foreach(var e in queued){
                if(e.At<now-MaxAge||e.At>now+5)continue;
                switch(Category(e.State)){
                    case AlertKind.Failed:failed++;break;
                    case AlertKind.Stopped:stopped++;break;
                    case AlertKind.Completed:completed++;break;
                    case AlertKind.Ended:ended++;break;
                    case AlertKind.Exited:exited++;break;
                }
            }
            queued.Clear();
            // Only counts and fixed labels may reach the Windows notification.
            var parts=new List<string>();
            if(approval>0)parts.Add(approval+" 项待审批");
            if(input>0)parts.Add(input+" 项待输入");
            if(failed>0)parts.Add(failed+" 项发生异常");
            if(stopped>0)parts.Add(stopped+" 项中止");
            if(doneAt.HasValue)parts.Add("全部任务已完成");
            else if(completed>0)parts.Add(completed+" 项完成");
            doneAt=null;
            if(ended>0)parts.Add(ended+" 项活动结束");
            if(exited>0)parts.Add(exited+" 个关联进程退出");
            if(parts.Count==0)return null;
            next=now+Interval;
            return string.Join("，",parts)+"。";
        }
    }
}
