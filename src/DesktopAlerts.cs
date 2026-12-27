using System;
using System.Collections.Generic;

namespace NightLab {
    // UI thread only. The inbox owns its read state. Desktop delivery never changes it.
    internal sealed class DesktopAlerts {
        const int Interval=6, MaxAge=60, DropoutGrace=12;
        sealed class Wait {
            internal string Key,Turn,Request,Reported;
            internal long LastSeen;
        }
        readonly Dictionary<string,Wait> waits=new Dictionary<string,Wait>();
        readonly List<Logbook.Entry> queued=new List<Logbook.Entry>();
        HashSet<Logbook.Entry> seen;
        long next,last;

        internal string Update(Logbook book,long now,bool deliver){
            bool enabled=deliver&&seen!=null&&now>=last;
            last=now;
            if(!enabled){
                queued.Clear();
                next=now;
            }else{
                // Entries remain stable when opened, read or reordered. Two turns
                // that finish in the same second are still two separate entries.
                foreach(var e in book.Notices)if(!seen.Contains(e))queued.Add(e);
            }
            seen=new HashSet<Logbook.Entry>(book.Notices);
            bool due=enabled&&now>=next;
            int input=0,approval=0,other=0;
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
                string kind=j.WaitKind??"";
                if(due&&w.Reported!=kind){
                    if(kind=="approval")approval++;
                    else if(kind=="input")input++;
                    else other++;
                }
                if(!enabled||due)w.Reported=kind;
            }
            foreach(string root in new List<string>(waits.Keys)){
                long at=waits[root].LastSeen;
                if(at<now-DropoutGrace||at>now)waits.Remove(root);
            }
            if(!due)return null;

            int failed=0,stopped=0,completed=0,ended=0,exited=0;
            foreach(var e in queued){
                if(e.At<now-MaxAge||e.At>now+5)continue;
                switch(e.State){
                    case "failed":failed++;break;
                    case "stopped":stopped++;break;
                    case "completed":completed++;break;
                    case "ended":ended++;break;
                    case "exited":exited++;break;
                }
            }
            queued.Clear();
            // Only counts and fixed labels may reach the Windows notification.
            var parts=new List<string>();
            if(approval>0)parts.Add(approval+" 项待审批");
            if(input>0)parts.Add(input+" 项待输入");
            if(other>0)parts.Add(other+" 项待确认");
            if(failed>0)parts.Add(failed+" 项发生异常");
            if(stopped>0)parts.Add(stopped+" 项中止");
            if(completed>0)parts.Add(completed+" 项完成");
            if(ended>0)parts.Add(ended+" 项活动结束");
            if(exited>0)parts.Add(exited+" 个关联进程退出");
            if(parts.Count==0)return null;
            next=now+Interval;
            return string.Join("，",parts)+"。";
        }
    }
}
