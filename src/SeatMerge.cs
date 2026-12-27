using System;
using System.Collections.Generic;

namespace NightLab {
    // Published sidebar samples are immutable. A missing sidebar is not an idle signal.
    internal sealed class LiveSeats {
        internal readonly List<Job> Showing=new List<Job>();
        internal readonly Dictionary<string,long> Stopped=new Dictionary<string,long>();
        internal bool Ready;
        internal int Unmatched;
        internal static Pulse Combine(Pulse source,LiveSeats side){
            if(side==null||!side.Ready)return source;
            var p=new Pulse{SidebarOk=true,Unmatched=side.Unmatched};
            if(source!=null){
                p.CodexOk=source.CodexOk;p.Last=source.Last;p.CatalogOk=source.CatalogOk;
                p.Agents.AddRange(source.Agents);
                foreach(var j in source.Jobs)if(!j.Gpt)p.Add(j);
            }
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var j in side.Showing){
                if(!seen.Add(j.Key))continue;
                Job prior=source==null?null:source.Jobs.Find(q=>q.Gpt&&q.Key==j.Key);
                long start=prior==null?j.Start:Math.Min(j.Start,prior.Start);
                p.Add(new Job{Key=j.Key,Root=j.Key,Title=j.Title,Gpt=true,FromSidebar=true,Work=j.Work,Agent="",Start=start});
                p.SidebarCount++;
            }
            if(source!=null)foreach(var j in source.Jobs){
                if(!j.Gpt||!seen.Add(j.Key))continue;
                long ended;
                if(side.Stopped.TryGetValue(j.Key,out ended)&&j.Start<=ended)continue;
                p.Add(j);
            }
            return p;
        }
    }
    internal sealed class SeatTracker {
        readonly Dictionary<string,Job> showing=new Dictionary<string,Job>();
        readonly HashSet<string> waiting=new HashSet<string>();
        readonly Dictionary<string,long> stopped=new Dictionary<string,long>();
        internal bool AwaitingEnd{get{return waiting.Count!=0;}}
        internal LiveSeats Update(SidebarMatch match,long now,Func<string,bool> stillListed){
            var next=new LiveSeats();
            if(match==null){showing.Clear();waiting.Clear();stopped.Clear();return next;}
            next.Ready=true; next.Unmatched=match.Unknown+match.Ambiguous;
            var visible=new HashSet<string>();
            foreach(var job in match.GPT){
                Job old;
                if(!visible.Add(job.Key))continue;
                if(showing.TryGetValue(job.Key,out old))job.Start=old.Start;
                else job.Start=now;
                showing[job.Key]=job;
                waiting.Remove(job.Key);stopped.Remove(job.Key);
            }
            foreach(var key in new List<string>(showing.Keys)){
                if(visible.Contains(key)||waiting.Add(key))continue;
                // Two clear reads, and the same conversation is still listed.
                // A collapsed section or a scroll must not cancel a synchronized job.
                if(stillListed(showing[key].Title))stopped[key]=now;
                showing.Remove(key);waiting.Remove(key);
            }
            foreach(var pair in stopped)if(now-pair.Value<3600)next.Stopped.Add(pair.Key,pair.Value);
            if(stopped.Count!=next.Stopped.Count){
                stopped.Clear();foreach(var pair in next.Stopped)stopped.Add(pair.Key,pair.Value);
            }
            next.Showing.AddRange(showing.Values);
            next.Showing.Sort(delegate(Job a,Job b){
                int diff=a.Start.CompareTo(b.Start);return diff==0?string.CompareOrdinal(a.Key,b.Key):diff;
            });
            return next;
        }
    }
}
