using System;
using System.Collections.Generic;

namespace NightLab {
    // A batch is a group of overlapping main tasks, not a count of notices.
    // Track subagents too, even when their completion is only on the timeline.
    internal sealed class TaskBatch {
        readonly HashSet<string> pending=new HashSet<string>(StringComparer.Ordinal);
        bool parallel,unsuccessful,needsCodex,needsCatalog,missing;
        long parallelSince;
        int confirmations;
        internal bool Idle {get;private set;}

        internal void Reset(){
            pending.Clear();
            parallel=unsuccessful=needsCodex=needsCatalog=missing=Idle=false;
            confirmations=0;
        }
        static string Id(Job j){
            // GPT start estimates may move when the title or sidebar syncs.
            // The logbook closes the observed GPT job only on a matching end.
            if(j.Gpt)return j.Key;
            return j.Key+"\n"+(j.Ordinal>=0?"#"+j.Ordinal:
                !string.IsNullOrEmpty(j.Turn)?j.Turn:"@"+j.Start);
        }
        void Track(Job j){
            if(Logbook.Finished(j))return;
            if(j.Gpt)needsCatalog=true;else needsCodex=true;
            pending.Add(Id(j));
        }
        internal void Finish(Job j){
            bool tracked=pending.Remove(Id(j));
            // A short turn may start and fail entirely between two samples.
            if(j.State!="completed"&&(tracked||(parallel&&j.Start>=parallelSince)))unsuccessful=true;
        }
        internal bool Observe(Pulse p,bool fresh,bool watching,long now=0){
            Idle=false;
            if(p!=null&&p.Total>0){
                // Once the last turn closed, new work belongs to a different
                // group, even if a signal gap interrupted idle confirmation.
                if(pending.Count==0||missing)Reset();
                var roots=new HashSet<string>(StringComparer.Ordinal);
                foreach(var j in p.Jobs){
                    if(Logbook.Finished(j))continue;
                    roots.Add(j.Root??j.Key);
                    Track(j);
                }
                foreach(var j in p.Agents)Track(j);
                if(fresh&&roots.Count>1&&!parallel){
                    parallel=true;
                    parallelSince=now>0?now:Logbook.Clock;
                }
                return false;
            }
            if(p==null||p.Unmatched>0||(!p.CodexOk&&!p.CatalogOk)||
                (needsCodex&&!p.CodexOk)||(needsCatalog&&!p.CatalogOk)){
                confirmations=0;
                return false;
            }
            if(pending.Count!=0&&parallel&&!unsuccessful&&!missing){
                // Allow one poll for an explicit terminal row to catch up.
                if(fresh)missing=true;
                return false;
            }
            if(pending.Count!=0||unsuccessful||!parallel){
                // A vanished task is not a success. Retire an incomplete group
                // at the idle boundary so it cannot taint an unrelated group.
                if(fresh)Reset();
                Idle=pending.Count==0&&!watching;
                return false;
            }
            if(watching){confirmations=0;return false;}
            Idle=true;
            // Menu/side-bar recomputations and cached polls never advance the count.
            if(!fresh||++confirmations<2)return false;
            Reset();
            Idle=true;
            return true;
        }
    }
}
