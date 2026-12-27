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
            Need(alerts.Update(book,t,true)==null,"desktop startup baseline");
            Need(alerts.Update(book,t+1,true)==null&&book.Unread==1,"desktop does not consume inbox");
            book.ReadAll();
            book.Tasks(null,null,null,t+2);
            Need(alerts.Update(book,t+2,true)==null,"desktop missing signal");
            book.Tasks(input,input,null,t+6);
            Need(alerts.Update(book,t+6,true)==null,"desktop reconnect and read do not replay");

            var approval=new Pulse();
            approval.Add(new Job{Key=job.Key,Root=job.Root,Turn=job.Turn,Start=job.Start,
                State="waiting",WaitKind="approval"});
            book.Tasks(approval,approval,null,t+8);
            Need(alerts.Update(book,t+8,true)=="1 项待审批。","desktop changed wait kind");
            book.Tasks(input,input,null,t+9);
            book.Add(job,"completed",t+9,true);
            book.Add(job,"failed",t+9,true);
            Need(alerts.Update(book,t+9,true)==null,"desktop queues during cooldown");
            book.Add(job,"completed",t+9,true);
            book.Add(job,"stopped",t+10,true);
            book.Add(job,"ended",t+10,true);
            book.Add(job,"exited",t+10,true,"private.exe 45678");
            Need(alerts.Update(book,t+10,true)==null,"desktop coalesces more than one sample");
            book.ReadAll();
            Need(alerts.Update(book,t+14,true)==
                "1 项待输入，1 项发生异常，1 项中止，2 项完成，1 项活动结束，1 个关联进程退出。",
                "desktop one wait per root, same-second events, fixed labels only");
            Need(alerts.Update(book,t+20,true)==null,"desktop no repeat after delivery");

            var next=new Pulse();
            next.Add(new Job{Key=job.Key,Root=job.Root,Turn="second",State="waiting",WaitKind="input"});
            next.Add(new Job{Key="other",Root="other",Turn="other",State="waiting",WaitKind="input"});
            book.Tasks(next,next,null,t+21);
            Need(alerts.Update(book,t+21,true)=="2 项待输入。","desktop new turn and different root");
            book.Tasks(approval,approval,null,t+23);
            Need(alerts.Update(book,t+23,true)==null,"desktop transient wait delayed");
            book.Tasks(null,null,null,t+27);
            Need(alerts.Update(book,t+27,true)==null,"desktop resolved prompt is not replayed");
            book.Add(job,"ended",t+28,true);
            Need(alerts.Update(book,t+28,true)=="1 项活动结束。","desktop next batch");
            book.Add(job,"exited",t+29,true);
            Need(alerts.Update(book,t+29,true)==null,"desktop queued process exit");
            book.Tasks(input,input,null,t+30);
            book.Add(job,"failed",t+30,true);
            Need(alerts.Update(book,t+30,false)==null,"desktop disabled discards pending batch");
            Need(alerts.Update(book,t+37,true)==null,"desktop re-enable does not replay");
            book.Add(job,"completed",t+38,true);
            Need(alerts.Update(book,t+38,true)=="1 项完成。","desktop resumed delivery");
            book.Add(job,"failed",t+39,true);
            Need(alerts.Update(book,t+39,true)==null,"desktop pending before sleep");
            book.Add(job,"stopped",t+40,true);
            book.Add(job,"exited",t+200,true,"private.exe 45678");
            Need(alerts.Update(book,t+201,true)=="1 个关联进程退出。","desktop drops expired backlog only");
            var another=new Pulse();
            another.Add(new Job{Key=job.Key,Root=job.Root,Turn=job.Turn,State="waiting",WaitKind="approval",WaitId="first"});
            book.Tasks(another,another,null,t+209);
            Need(alerts.Update(book,t+209,true)=="1 项待审批。","first approval");
            another.Jobs[0]=new Job{Key=job.Key,Root=job.Root,Turn=job.Turn,State="waiting",WaitKind="approval",WaitId="second"};
            book.Tasks(another,another,null,t+211);
            Need(alerts.Update(book,t+211,true)==null,"second approval held during cooldown");
            Need(alerts.Update(book,t+215,true)=="1 项待审批。","next request in the same turn");
        }
    }
}
