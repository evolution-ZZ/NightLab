namespace NightLab {
    sealed partial class Lab {
        static Pulse BatchPulse(params Job[] jobs){
            var p=new Pulse{CodexOk=true,CatalogOk=true};
            foreach(var job in jobs)p.Add(job);
            return p;
        }
        static Logbook BatchStart(params Job[] jobs){
            var log=new Logbook();
            var active=BatchPulse(jobs);
            log.Tasks(active,active,null,100);
            Need(!log.Batch.Observe(active,true,false,100)&&!log.Batch.Idle,"no summary during work");
            return log;
        }
        static void BatchEnd(Logbook log,Job job,string state="completed"){
            var end=Mock(job.Key,state,job.Start);
            end.Root=job.Root;end.Depth=job.Depth;end.Turn=job.Turn;end.Ordinal=job.Ordinal;
            end.End=job.Start>=104?job.Start+1:104;
            log.Finish(end,end.End);
        }
        static bool BatchConfirmed(Logbook log,Pulse empty){
            Need(!log.Batch.Observe(empty,true,false),"one fresh sample is insufficient");
            return log.Batch.Observe(empty,true,false);
        }
        static void BatchChecks(){
            var a=Mock("a","running",90);
            var b=Mock("b","waiting",92);
            var child=Mock("child","running",95);child.Depth=1;child.Root=a.Key;
            var empty=BatchPulse();
            var log=BatchStart(a,b);
            BatchEnd(log,a);BatchEnd(log,b);BatchEnd(log,b);
            Need(!log.Batch.Observe(empty,true,false)&&log.Batch.Idle,"first valid idle");
            Need(!log.Batch.Observe(empty,false,false)&&!log.Batch.Observe(empty,false,false),"cached and sidebar callbacks");
            Need(log.Batch.Observe(empty,true,false)&&log.Unread==2,"two independent confirmations, duplicate finish ignored");
            Need(!BatchConfirmed(log,empty),"summary fires once");
            log=BatchStart(a,b);
            BatchEnd(log,a);
            Need(!log.Batch.Observe(empty,true,false)&&!log.Batch.Idle,"missing terminal cannot signal success");
            BatchEnd(log,b);
            Need(BatchConfirmed(log,empty),"allow a delayed terminal followed by two fresh polls");
            log=BatchStart(a,b);
            BatchEnd(log,a);BatchEnd(log,b);
            BatchEnd(log,Mock("short","running",101),"failed");
            Need(!BatchConfirmed(log,empty),"failure between samples prevents a success summary");

            var alias=Mock("alias","running",90);alias.Root=a.Key;
            foreach(var group in new[]{new[]{a},new[]{a,child},new[]{a,alias}}){
                log=BatchStart(group);
                foreach(var job in group)BatchEnd(log,job);
                Need(!BatchConfirmed(log,empty),"require two distinct main roots");
            }
            log=BatchStart(a);
            log.Batch.Observe(BatchPulse(a,b),false,false);
            BatchEnd(log,a);BatchEnd(log,b);
            Need(!BatchConfirmed(log,empty),"cached overlap cannot arm summary");

            foreach(string state in new[]{"completed","failed","stopped","ended",null}){
                log=BatchStart(a,b,child);
                BatchEnd(log,a);BatchEnd(log,b);
                if(state!=null)BatchEnd(log,child,state);
                Need(BatchConfirmed(log,empty)==(state=="completed"),"child must succeed: "+(state??"missing"));
                if(state=="completed")Need(log.Notices.Count==2,"silent child counted without an inbox notice");
            }
            foreach(string state in new[]{"failed","stopped","ended",null}){
                log=BatchStart(a,b);BatchEnd(log,a);
                if(state!=null)BatchEnd(log,b,state);
                Need(!BatchConfirmed(log,empty),"main must succeed: "+(state??"missing"));
            }
            var newer=Mock("a","running",90);newer.Ordinal=2;newer.Turn="";
            var older=Mock("a","running",90);older.Ordinal=1;older.Turn="old";
            log=BatchStart(newer,b);BatchEnd(log,older);BatchEnd(log,b);
            Need(!BatchConfirmed(log,empty),"older ordinal cannot finish a newer turn");
            log=BatchStart(newer,b);BatchEnd(log,older,"failed");BatchEnd(log,b);
            var resolved=Mock("a","running",90);resolved.Ordinal=2;resolved.Turn="resolved";
            BatchEnd(log,resolved);
            Need(BatchConfirmed(log,empty),"ordinal survives delayed turn identifier");

            var gpt=Mock("gpt/mock","running",97);gpt.Gpt=true;gpt.Turn="";
            foreach(long marker in new long[]{96,104}){
                log=BatchStart(a,gpt);BatchEnd(log,a);
                var sync=BatchPulse();
                sync.Ends[gpt.Key]=new Job{State="completed",End=marker};
                log.Tasks(empty,sync,null,105);
                Need(BatchConfirmed(log,empty)==(marker>=gpt.Start),"only a matching GPT end closes the job");
            }
            log=BatchStart(a,gpt);BatchEnd(log,a);
            var side=new LiveSeats{Ready=true};side.Stopped[gpt.Key]=104;
            log.Tasks(empty,empty,side,105);
            Need(!BatchConfirmed(log,empty),"spinner stop is not explicit success");

            foreach(var gap in new[]{null,new Pulse{CatalogOk=true},new Pulse{CodexOk=true,Unmatched=1}}){
                log=BatchStart(a,b);BatchEnd(log,a);BatchEnd(log,b);
                Need(!log.Batch.Observe(empty,true,false)&&!log.Batch.Observe(gap,true,false)&&!log.Batch.Idle,
                     "loss or unresolved sidebar breaks idle confirmation");
                Need(BatchConfirmed(log,empty),"require two valid samples after loss");
            }
            log=BatchStart(a,b);BatchEnd(log,a);BatchEnd(log,b);
            Need(!log.Batch.Observe(empty,true,true)&&!log.Batch.Observe(empty,true,true)&&!log.Batch.Idle,
                 "linked process delays confirmation");
            Need(BatchConfirmed(log,empty),"fresh confirmations after process exit");
            foreach(bool watching in new[]{false,true}){
                log=BatchStart(a,b);BatchEnd(log,a);BatchEnd(log,b);
                Need(!log.Batch.Observe(empty,true,watching),"summary pending");
                if(!watching)log.Batch.Observe(null,true,false);
                var next=Mock("next","running",106);
                log.Batch.Observe(BatchPulse(next),true,false);BatchEnd(log,next);
                Need(!BatchConfirmed(log,empty),"new single task cancels prior pending summary");
            }
            log=BatchStart(a,b);BatchEnd(log,a);BatchEnd(log,b);
            log.Batch.Reset();
            Need(!BatchConfirmed(log,empty),"pause or detach cancels batch");
        }
    }
}
