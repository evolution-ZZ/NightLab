using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace NightLab {
    sealed partial class Lab {
        static int passed;
        static void Need(bool value, string label){
            if(!value)throw new Exception(label);
            passed++;
        }
        static Job Mock(string key,string state,long start){
            return new Job{Key=key,Root=key,Title="Synthetic "+key,Start=start,State=state,Turn="test"};
        }
        void Canvas(int width,int total){
            using(var bmp=new Bitmap(width,total))
            using(var g=Graphics.FromImage(bmp))Render(g,width,total,1);
        }
        static void SyncedTitleChecks(long now){
            var log=new Logbook();
            const string key="gpt/title",pending="GPT · 标题同步中",title="Synthetic title";
            var initial=new Pulse{CatalogOk=true};
            initial.Add(new Job{Key=key,Root=key,Gpt=true,Title=pending,Start=now});
            log.Tasks(initial,initial,null,now);
            var updated=new Pulse{CatalogOk=true};
            updated.Add(new Job{Key=key,Root=key,Gpt=true,Title=title,Start=now});
            log.Tasks(updated,updated,null,now+2);
            Need(log.Events.Count==1&&log.Events[0].Task.Title==pending,"title sync preserves the original event");
            var end=new Pulse{CatalogOk=true};
            end.Ends[key]=new Job{State="completed",End=now+4};
            log.Tasks(end,end,null,now+4);
            Need(log.Notices.Count==1&&log.Notices[0].Task.Title==title,"receipt uses the synced title");
            Need(log.Events.Count==2&&log.Events[1].Task.Title==pending,"completion leaves title history intact");
        }
        void Exercise(){
            long now=Logbook.Clock;
            SyncedTitleChecks(now);
            basePulse=new Pulse{CodexOk=true,CatalogOk=true};
            for(int i=0;i<9;i++)basePulse.Add(Mock("ex"+i,i==6?"waiting":"running",now-60));
            var child=Mock("sub","waiting",now-12);
            child.Root="ex6";child.Depth=1;child.Agent="Helper";basePulse.Add(child);
            CombineSeats();CombineSeats();
            Need(Pages==2&&page==0&&book.Waiting.Count==1&&book.Events.Count==10,"dedup by parent");
            Canvas(626,517);Need(hot[1].Left>hot[5].Right-1,"header hit boxes");
            Need(HandleHubKey(Keys.N)&&hub==1,"open notices");
            Canvas(626,517);HubClick(FirstRow);
            Need(page==1&&hub==0&&seats[0].Key=="ex6","jump across pages");
            basePulse.Jobs[6]=Mock("ex6","executing",now-60);
            CombineSeats();
            Need(book.Waiting.Count==1&&book.Waiting[0].Task==child,"child alert");
            basePulse.Agents.Clear();CombineSeats();
            Need(book.Waiting.Count==0&&book.Unread==0,"loss is not completion");
            var closed=Mock("ex6","completed",now-60);closed.End=now;
            basePulse.Jobs.RemoveAt(6);basePulse.Main--;
            book.Finish(closed,now);book.Finish(closed,now);CombineSeats();
            Need(book.Unread==1&&book.Notices.Count==1&&seats[2]==closed&&pulse.Main==8,"one receipt / no occupied seat");
            var failed=Mock("ex6","failed",now);failed.Turn="again";failed.End=now;
            book.Finish(failed,now);Need(book.Unread==2,"same second new turn");
            ShowHub(1);Canvas(958,626);HubClick(35);Need(book.Unread==0,"read all");
            HubClick(FirstRow);Canvas(958,626);Need(hub==3&&focusRoot=="ex6"&&focusAt==now,"review receipt");
            HubClick(38);Need(focusRoot==null&&focusAt==0,"live");
            var m=new Metrics{Cpu=22};book.Tick(now-9,m);
            Need(Closest(now)==null&&Closest(now-8)==m,"bounded alignment");
            var row=new WatchRow("ex0","Synthetic ex0","example.exe",90,987,DateTime.Now,"running",DateTime.MinValue,2,4,.1,.2);
            UpdateWatches(new List<WatchRow>{row});UpdateWatches(tracking);
            Need(book.Events.FindAll(q=>q.State=="write").Count==1,"first positive write");
            UpdateWatches(new List<WatchRow>{new WatchRow("ex0",row.Title,row.Name,90,987,row.Since,"exited",DateTime.Now,-1,-1,-1,-1)});
            UpdateWatches(tracking);
            Need(!hasLiveWatch&&book.Unread==1,"exit once");
            privateMode=true;
            for(int i=1;i<=4;i++){
                ShowHub(i);Canvas(626,517);Canvas(1440,760);
                foreach(var s in itemTips.Values)Need(!s.Contains("Synthetic")&&!s.Contains("example.exe")&&!s.Contains("Helper"),"mask");
                Need(hot[30].Right<w&&hot[31].Left>=0&&hot[34].Right<hot[30].Left,"nav geometry");
                Need(HandleHubKey(Keys.Escape)&&hub==0,"return");
            }
            privateMode=false;ShowHub(2);Canvas(626,517);HubClick(FirstRow);Need(tracking.Count==0,"detach");
            var gt=new Logbook();var phone=new Pulse{CatalogOk=true};var gpt=Mock("gpt/mock","",now-20);gpt.Gpt=true;phone.Add(gpt);
            gt.Tasks(phone,phone,null,now);gt.Tasks(null,null,null,now);
            Need(gt.Unread==0,"disconnect");
            var side=new LiveSeats{Ready=true};side.Stopped[gpt.Key]=now;
            gt.Tasks(null,null,side,now);gt.Tasks(null,null,side,now);
            Need(gt.Unread==1&&gt.Notices[0].State=="ended","lost spinner is not success");
            var sync=new Pulse{CatalogOk=true};
            sync.Ends[gpt.Key]=new Job{State="failed",End=now+2};
            gpt.Start=now+1;gt.Tasks(phone,phone,null,now+1);gt.Tasks(sync,sync,null,now+2);
            Need(gt.Unread==2&&gt.Notices[0].State=="failed","explicit terminal");
            for(int i=0;i<600;i++){
                gt.Tick(now+i*2,m);
                gt.Add(gpt,"completed",now+i*2,true);
            }
            Need(gt.Notices.Count==72&&gt.Events.Count==240&&gt.Unread==72&&gt.Samples.Count==451,"bounded retention");
            gt.Tick(now+3000,null);
            Need(gt.Events.Count==0&&gt.Samples.Count==0,"time gap");
        }
        void BackgroundChecks(){
            // Never show the window, start a conversation reader or poll real hardware.
            using(var image=new Bitmap(130,60))
            using(var graphics=Graphics.FromImage(image)){
                foreach(double value in new[]{50d,50d,Double.NaN,50d,50d,50d})
                    history.Add(new Metrics{Cpu=value});
                Trace(graphics,0,10,5,100,40,Ice,-1,100);
                Need(image.GetPixel(20,25).A>0&&image.GetPixel(90,25).A>0&&image.GetPixel(50,25).A==0,
                     "missing point splits graph and preserves earlier samples");
            }
            history.Clear();
            for(int i=0;i<=40;i++)RememberMetrics(new Metrics{Cpu=25},1000+i*4);
            Need(history.Count==31&&history[0].SampledAt==1040,"background graph capped at two minutes");
            listen=false;started=true;hasLiveWatch=false;RefreshTimers();
            Need(inBackground&&sample.Enabled&&sample.Interval==4000,"background without a process");
            Need(tray==null&&desktopNotifications&&backgroundMonitoring,"preview-free defaults before Shown");
            Need(TrayStatus().Contains("后台监控中")&&history.Count==31,"background keeps samples");
            hasLiveWatch=true;RefreshTimers();
            Need(inBackground&&sample.Enabled&&sample.Interval==4000,"background with a solver");
            using(var popup=CreateTrayMenu()){
                popup.Items[3].PerformClick();
                Need(MonitoringPaused&&!sample.Enabled&&TrayStatus().Contains("暂停"),"pause via tray");
                Need(history.Count==0&&Double.IsNaN(stats.Cpu)&&samplingEpoch!=workerEpoch,"discard rates on pause");
                int epoch=samplingEpoch;
                RefreshTimers();
                Need(samplingEpoch==epoch,"repeat visibility events do not restart sampling");
                popup.Items[4].PerformClick();
                Need(!desktopNotifications&&TrayStatus().Contains("通知已关"),"mute independently");
                popup.Items[3].PerformClick();
                Need(sample.Enabled&&!MonitoringPaused&&!desktopNotifications,"resume while muted");
            }
            hasLiveWatch=false;RefreshTimers();
            Need(sample.Enabled,"keep observing conversations after solver exits");
            sample.Stop();
        }
        [STAThread] static int Main(){
            try{
                AlertChecks();
                BatchChecks();
                CategoryChecks();
                InstanceChecks();
                using(var lab=new Lab(true))lab.Exercise();
                using(var hidden=new Lab(false))hidden.BackgroundChecks();
            }
            catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+" "+ex.StackTrace);return 1;}
            Console.WriteLine("Hub checks passed: "+passed);
            return 0;
        }
    }
}
