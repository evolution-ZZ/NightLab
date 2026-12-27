namespace NightLab {
    sealed partial class Lab {
        static void AlertChecks(){
            const long t=10000;
            var alerts=new DesktopAlerts();
            var book=new Logbook();
            var input=new Pulse();
            var job=new Job{Key="private",Root="private",Title=@"C:\private\notes",Turn="first",
                Start=t-10,State="waiting",WaitKind="input"};
            input.Add(job);
            input.Add(new Job{Key="helper",Root=job.Root,Depth=1,Agent="private agent",Turn="child",
                State="waiting",WaitKind="approval"});
            book.Tasks(input,input,null,t);
            book.Add(job,"completed",t,true);
            Need(alerts.Update(book,t,true,AlertKind.All)==null,"desktop startup baseline");
            Need(alerts.Update(book,t+1,true,AlertKind.All)==null&&book.Unread==1,"desktop does not consume inbox");
            book.ReadAll();
            book.Tasks(null,null,null,t+2);
            Need(alerts.Update(book,t+2,true,AlertKind.All)==null,"desktop missing signal");
            book.Tasks(input,input,null,t+6);
            Need(alerts.Update(book,t+6,true,AlertKind.All)==null,"desktop reconnect and read do not replay");

            var approval=new Pulse();
            approval.Add(new Job{Key=job.Key,Root=job.Root,Turn=job.Turn,Start=job.Start,
                State="waiting",WaitKind="approval"});
            book.Tasks(approval,approval,null,t+8);
            Need(alerts.Update(book,t+8,true,AlertKind.All)=="1 项待审批。","desktop changed wait kind");
            book.Tasks(input,input,null,t+9);
            book.Add(job,"completed",t+9,true);
            book.Add(job,"failed",t+9,true);
            Need(alerts.Update(book,t+9,true,AlertKind.All)==null,"desktop queues during cooldown");
            book.Add(job,"completed",t+9,true);
            book.Add(job,"stopped",t+10,true);
            book.Add(job,"ended",t+10,true);
            book.Add(job,"exited",t+10,true,"private.exe 45678");
            Need(alerts.Update(book,t+10,true,AlertKind.All)==null,"desktop coalesces more than one sample");
            book.ReadAll();
            Need(alerts.Update(book,t+14,true,AlertKind.All)==
                "1 项待输入，1 项发生异常，1 项中止，2 项完成，1 项活动结束，1 个关联进程退出。",
                "desktop one wait per root, same-second events, fixed labels only");
            Need(alerts.Update(book,t+20,true,AlertKind.All)==null,"desktop no repeat after delivery");

            var next=new Pulse();
            next.Add(new Job{Key=job.Key,Root=job.Root,Turn="second",State="waiting",WaitKind="input"});
            next.Add(new Job{Key="other",Root="other",Turn="other",State="waiting",WaitKind="input"});
            book.Tasks(next,next,null,t+21);
            Need(alerts.Update(book,t+21,true,AlertKind.All)=="2 项待输入。","desktop new turn and different root");
            book.Tasks(approval,approval,null,t+23);
            Need(alerts.Update(book,t+23,true,AlertKind.All)==null,"desktop transient wait delayed");
            book.Tasks(null,null,null,t+27);
            Need(alerts.Update(book,t+27,true,AlertKind.All)==null,"desktop resolved prompt is not replayed");
            book.Add(job,"ended",t+28,true);
            Need(alerts.Update(book,t+28,true,AlertKind.All)=="1 项活动结束。","desktop next batch");
            book.Add(job,"exited",t+29,true);
            Need(alerts.Update(book,t+29,true,AlertKind.All)==null,"desktop queued process exit");
            book.Tasks(input,input,null,t+30);
            book.Add(job,"failed",t+30,true);
            Need(alerts.Update(book,t+30,false,AlertKind.All)==null,"desktop disabled discards pending batch");
            Need(alerts.Update(book,t+37,true,AlertKind.All)==null,"desktop re-enable does not replay");
            book.Add(job,"completed",t+38,true);
            Need(alerts.Update(book,t+38,true,AlertKind.All)=="1 项完成。","desktop resumed delivery");
            book.Add(job,"failed",t+39,true);
            Need(alerts.Update(book,t+39,true,AlertKind.All)==null,"desktop pending before sleep");
            book.Add(job,"stopped",t+40,true);
            book.Add(job,"exited",t+200,true,"private.exe 45678");
            Need(alerts.Update(book,t+201,true,AlertKind.All)=="1 个关联进程退出。","desktop drops expired backlog only");
            var another=new Pulse();
            another.Add(new Job{Key=job.Key,Root=job.Root,Turn=job.Turn,State="waiting",WaitKind="approval",WaitId="first"});
            book.Tasks(another,another,null,t+209);
            Need(alerts.Update(book,t+209,true,AlertKind.All)=="1 项待审批。","first approval");
            another.Jobs[0]=new Job{Key=job.Key,Root=job.Root,Turn=job.Turn,State="waiting",WaitKind="approval",WaitId="second"};
            book.Tasks(another,another,null,t+211);
            Need(alerts.Update(book,t+211,true,AlertKind.All)==null,"second approval held during cooldown");
            Need(alerts.Update(book,t+215,true,AlertKind.All)=="1 项待审批。","next request in the same turn");
            AlertKindChecks();
        }

        static void AlertKindChecks(){
            const long t=20000;
            var alerts=new DesktopAlerts();
            var book=new Logbook();
            var jobs=new Pulse();
            var job=new Job{Key="private",Root="private",Turn="one",State="waiting",WaitKind="input"};
            jobs.Add(job);
            jobs.Add(new Job{Key="other",Root="other",Turn="two",State="waiting",WaitKind="approval"});
            Need(alerts.Update(book,t,true,allDone:true)==null,"desktop ignores startup summary");
            book.Tasks(jobs,jobs,null,t+1);
            foreach(var state in new[]{"completed","stopped","ended","failed","exited"})
                book.Add(job,state,t+1,true);
            Need(alerts.Update(book,t+1,true)=="1 项发生异常，1 个关联进程退出。","desktop default categories");
            Need(book.Unread==5&&book.Notices.Count==5&&book.Waiting.Count==2,"desktop filters leave inbox unchanged");
            Need(alerts.Update(book,t+7,true,AlertKind.All)==null,"enabling categories does not replay history");
            book.Tasks(null,null,null,t+8);
            book.Add(job,"completed",t+8,true);
            Need(alerts.Update(book,t+8,true,allDone:true)=="全部任务已完成。","desktop default includes summary");
            book.Add(job,"completed",t+9,true);
            Need(alerts.Update(book,t+9,true,AlertKind.All,true)==null,"desktop summary waits during cooldown");
            book.Add(job,"exited",t+10,true);
            Need(alerts.Update(book,t+14,true,AlertKind.All)=="全部任务已完成，1 个关联进程退出。",
                "queued summary replaces individual completion only");
            Need(alerts.Update(book,t+20,true,AlertKind.All)==null,"desktop summary sent once");

            book.Add(job,"completed",t+21,true);
            Need(alerts.Update(book,t+21,true,AlertKind.Completed,true)=="1 项完成。","desktop individual only");
            book.Add(job,"completed",t+22,true);
            Need(alerts.Update(book,t+22,true,AlertKind.All,true)==null,"desktop pending summary and completion");
            Need(alerts.Update(book,t+23,true,AlertKind.All,idle:false)==null,"new activity cancels summary");
            Need(alerts.Update(book,t+27,true,AlertKind.All)=="1 项完成。","cancellation preserves enabled completion");
            Need(alerts.Update(book,t+28,true,allDone:true)==null,"desktop queue default summary");
            Need(alerts.Update(book,t+30,true,AlertKind.Failed)==null,"desktop disable queued summary");
            Need(alerts.Update(book,t+33,true)==null,"desktop summary not restored on re-enable");
            Need(alerts.Update(book,t+34,true,allDone:true,idle:false)==null,"desktop never announces a busy group");

            book.Add(job,"failed",t+35,true);
            Need(alerts.Update(book,t+35,true)=="1 项发生异常。","desktop fresh enabled category");
            foreach(var state in new[]{"completed","stopped","ended","failed","exited"})
                book.Add(job,state,t+36,true);
            book.Tasks(jobs,jobs,null,t+36);
            Need(alerts.Update(book,t+36,true,AlertKind.All)==null,"desktop mixed batch delayed");
            var selected=AlertKind.Input|AlertKind.Ended|AlertKind.Exited;
            Need(alerts.Update(book,t+37,true,selected)==null,"desktop cancel only unchecked categories");
            Need(alerts.Update(book,t+41,true,AlertKind.All)=="1 项待输入，1 项活动结束，1 个关联进程退出。",
                "desktop re-enable retains only continuously enabled pending items");
            book.Add(job,"exited",t+42,true);
            Need(alerts.Update(book,t+42,true,AlertKind.None,true)==null,"desktop no selected categories");
            Need(alerts.Update(book,t+47,true,AlertKind.All)==null,"desktop no replay after none");
            book.Tasks(null,null,null,t+48);
            Need(alerts.Update(book,t+48,true,allDone:true)=="全部任务已完成。","new summary after none");
            Need(alerts.Update(book,t+49,true,allDone:true)==null,"desktop queue before sleep");
            Need(alerts.Update(book,t+120,true)==null,"desktop expired summary discarded");
            Need(book.Unread==17&&book.Notices.Count==17,"desktop never consumes filtered events");
            Need(alerts.Update(book,t+121,true,allDone:true)=="全部任务已完成。","desktop fresh summary after sleep");
            book.Tasks(jobs,jobs,null,t+122);
            Need(alerts.Update(book,t+122,true,AlertKind.All)==null,"desktop pending waits before dropout");
            book.Tasks(null,null,null,t+123);
            Need(alerts.Update(book,t+123,true,AlertKind.Approval)==null,"desktop input disabled during dropout");
            book.Tasks(jobs,jobs,null,t+127);
            Need(alerts.Update(book,t+127,true,AlertKind.All)=="1 项待审批。","desktop disabled wait stays canceled after dropout");
        }
    }
}
