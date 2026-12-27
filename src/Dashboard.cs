using System;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Drawing;
using Timer=System.Windows.Forms.Timer;
[assembly: AssemblyTitle("夜航实验室")]
[assembly: AssemblyDescription("Codex 与 ChatGPT 本机任务与系统监视器")]
[assembly: AssemblyVersion("3.1.1.0")]
[assembly: AssemblyFileVersion("3.1.1.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace NightLab {
    sealed partial class Lab : Form {
        readonly Timer sample=new Timer();
        readonly FrameClock frames;
        readonly Action drawFrame;
        readonly Stopwatch time=Stopwatch.StartNew();
        readonly ToolTip tip=new ToolTip();
        readonly Observatory art=new Observatory();
        readonly Hardware hardware=new Hardware();
        readonly Conversations chats=new Conversations();
        readonly object hwLock=new object();
        readonly Logbook book=new Logbook();
        readonly ActivityReader activity=new ActivityReader();
        readonly WatchPool watches=new WatchPool();
        List<WatchRow> tracking=new List<WatchRow>();
        int watchEpoch,workerEpoch;
        volatile int samplingEpoch;
        int hub,offset;
        long focusAt,hubNow;
        bool hasLiveWatch;
        readonly Dictionary<string,Job> goodbyes=new Dictionary<string,Job>();
        readonly Dictionary<string,ProcInfo> links=new Dictionary<string,ProcInfo>();
        List<ProcInfo> processes=new List<ProcInfo>();
        readonly List<Metrics> history=new List<Metrics>();
        Metrics stats=new Metrics();
        Pulse pulse=null,basePulse=null;
        readonly SidebarFeed feed;
        LiveSeats live;
        bool listen=false;
        int page=0,passes,busy,hover=-1,down=-1;
        Job[] seats=new Job[6];
        int Pages{get{return pulse==null?1:Math.Max(1,(pulse.Jobs.Count+5)/6);}}
        string copyNote="",pendingKey=null;
        double clockOffset,pausedAt,echo=-100,toastUntil;
        bool paused,panorama,latestFailed,fullscreen,privateMode,oldMax,foreground,started,inBackground,slowProbe;
        volatile bool shuttingDown;
        double Now {get{return paused?pausedAt:time.Elapsed.TotalSeconds-clockOffset;}}
        long seconds;
        Rectangle oldBounds;
        float dpi=1f;
        ContextMenuStrip menu;
        protected override bool ShowWithoutActivation {get{return true;}}
        [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr handle, int attribute,ref int value,int size);
        protected override void OnHandleCreated(EventArgs e){
            base.OnHandleCreated(e);
            try{int dark=1,bg=0x1E0D08,fg=0xFFEECD;DwmSetWindowAttribute(Handle,20,ref dark,4);DwmSetWindowAttribute(Handle,35,ref bg,4);DwmSetWindowAttribute(Handle,36,ref fg,4);}catch{}
        }
        public Lab(bool preview) {
            Text="夜航实验室   /   NIGHTLAB";
            using(Stream s=Observatory.Asset("icon"))Icon=new Icon(s);
            KeyPreview=true;AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;MinimizeBox=true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw|ControlStyles.Opaque,true);
            BackColor=C(Deep);StartPosition=FormStartPosition.Manual;
            using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiX/96f;
            var area=Screen.PrimaryScreen.WorkingArea;
            dpi=Math.Min(dpi,Math.Min(area.Width/690f,area.Height/625f));
            MinimumSize=new Size((int)(635*dpi),(int)(550*dpi));
            ClientSize=new Size(Math.Min((int)(1190*dpi),(int)(area.Width*.84)),Math.Min((int)(715*dpi),(int)(area.Height*.77)));
            Location=new Point(area.Right-Width-(int)(24*dpi),area.Top+Math.Max(0,(area.Height-Height)/3));
            tip.ShowAlways=true;tip.InitialDelay=360;tip.ReshowDelay=50;tip.AutoPopDelay=11000;
            menu=new ContextMenuStrip{BackColor=C(Panel),ForeColor=C(Ink),ShowImageMargin=false,Font=new Font("Microsoft YaHei UI",10)};
            menu.Renderer=new DarkMenu();
            menu.Opening+=delegate(object o,System.ComponentModel.CancelEventArgs args){
                menu.Items[0].Text=TopMost?"取消置顶":"窗口置顶";
                menu.Items[1].Text=panorama?"显示工位":"隐藏工位，只看夜景";
                menu.Items[2].Text=privateMode?"显示任务名称":"隐藏任务与进程名称";
                menu.Items[3].Text=paused?"继续动效":"暂停动效";
            };
            menu.Items.Add("窗口置顶",null,delegate{TopMost=!TopMost;Invalidate();});
            menu.Items.Add("隐藏工位，只看夜景",null,delegate{ToggleRoom();});
            menu.Items.Add("隐藏任务与进程名称",null,delegate{privateMode=!privateMode;tip.RemoveAll();hover=-1;Invalidate();});
            menu.Items.Add("暂停动效",null,delegate{ToggleAnimation();});
            menu.Items.Add("开启读取 GPT 侧栏",null,delegate{
                listen=!listen;
                menu.Items[4].Text=listen?"暂停读取 GPT 侧栏":"开启读取 GPT 侧栏";
                live=null;
                if(feed!=null)feed.Enable(listen&&!MonitoringPaused);
                CombineSeats();
            });
            menu.Items.Add("收起到系统托盘",null,delegate{MinimizeToTray();});
            AddMonitoringOptions(menu);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("通知中心     N",null,delegate{ShowHub(1);});
            menu.Items.Add("进程观察     P",null,delegate{ShowHub(2);});
            menu.Items.Add("时间轴         T",null,delegate{ShowHub(3);});
            menu.Items.Add("用量             U",null,delegate{ShowHub(4);});
            menu.Items.Add("复制主题码",null,delegate{
                try{Clipboard.SetText(Observatory.Text("theme"));Note("主题码已复制");}catch{Note("复制失败");}
            });
            menu.Items.Add("打开程序所在目录",null,delegate{try{Process.Start(new ProcessStartInfo(AppDomain.CurrentDomain.BaseDirectory){UseShellExecute=true});}catch{}});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出夜航实验室",null,delegate{Close();});
            if(preview)return;
            feed=new SidebarFeed(delegate(LiveSeats value){
                if(shuttingDown||!IsHandleCreated)return;
                BeginInvoke((Action)delegate{
                    if(shuttingDown||MonitoringPaused||!listen)return;
                    live=value;
                    CombineSeats();
                });
            });
            drawFrame=Present;
            frames=new FrameClock(delegate{BeginInvoke(drawFrame);});
            sample.Interval=2000;sample.Tick+=delegate{Poll();};
            Shown+=delegate{
                if(started)return;
                started=true;StartTray();WindowChanged();
            };
            Activated+=delegate{foreground=true;RefreshTimers();ClearPendingAlerts();};
            Deactivate+=delegate{foreground=false;RefreshTimers();};
            FormClosed+=delegate{shuttingDown=true;StopTray();frames.Dispose();sample.Stop();feed.Dispose();};
            Resize+=delegate{WindowChanged();};
            VisibleChanged+=delegate{RefreshTimers();};
        }
        void Present(){
            try{
                if(shuttingDown||hub>0||!Visible||inBackground||paused||WindowState==FormWindowState.Minimized)return;
                if(!foreground){
                    bool covered=Obscured();
                    if(covered!=slowProbe){
                        slowProbe=covered;
                        frames.Set(covered?5:30);
                        if(!covered)Invalidate();
                    }
                    if(covered)return;
                }
                long sec=time.ElapsedMilliseconds/1000;
                if(sec!=seconds||main<1||height<1){
                    seconds=sec;Invalidate(new Rectangle(0,0,ClientSize.Width,(int)((top+height)*scale)));
                }else{
                    int y=(int)Math.Ceiling(top*scale);
                    Invalidate(new Rectangle(0,y,(int)(main*scale),(int)((top+height)*scale)-y));
                }
                Update();
            }finally{frames.Complete();}
        }
        void RefreshTimers(){
            if(!started||shuttingDown)return;
            bool wasHidden=inBackground;
            inBackground=!Visible||WindowState==FormWindowState.Minimized;
            if(inBackground){foreground=false;frames.Set(0);}
            if(MonitoringPaused){
                if(sample.Enabled){
                    samplingEpoch++;
                    history.Clear();stats=new Metrics();loads=null;
                    ClearPendingAlerts();
                    book.Batch.Reset();
                    alertsReady=false;
                }
                sample.Stop();feed.Enable(false);live=null;
                UpdateTrayStatus();
                return;
            }
            bool refresh=!sample.Enabled||wasHidden!=inBackground;
            sample.Interval=inBackground?4000:2000;
            feed.Enable(listen);sample.Start();
            if(refresh){passes=0;UpdateTrayStatus();if(!inBackground)Poll();}
            if(inBackground)return;
            if(foreground){probeAt=0;slowProbe=false;}
            frames.Set(paused||hub>0?0:foreground?60:slowProbe?5:30);
        }
        protected override void Dispose(bool disposing){
            if(disposing){
                shuttingDown=true;StopTray();if(feed!=null)feed.Dispose();if(frames!=null)frames.Dispose();sample.Dispose();watches.Dispose();tip.Dispose();if(menu!=null)menu.Dispose();art.Dispose();
                lock(hwLock)hardware.Dispose();
                if(nameplates!=null)nameplates.Dispose();
                foreach(var f in fonts.Values)f.Dispose();fonts.Clear();
            }base.Dispose(disposing);
        }
        class DarkMenu:ToolStripProfessionalRenderer{
            public DarkMenu(){RoundedEdges=false;}
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
                using(var b=new SolidBrush(C(e.Item.Selected?0x213454:Panel)))e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=C(Ink);base.OnRenderItemText(e);}
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){e.ArrowColor=C(Ink);base.OnRenderArrow(e);}
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){using(var p=new Pen(C(Edge)))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
        }
        void Note(string label){copyNote=label;toastUntil=time.Elapsed.TotalSeconds+2.5;Invalidate();}
        void CombineSeats(bool fresh=false){
            LiveSeats side=listen&&feed!=null&&feed.Fresh?live:null;
            pulse=LiveSeats.Combine(basePulse,side);
            long now=Logbook.Clock;
            book.Tasks(pulse,basePulse,side,now);
            bool done=book.Batch.Observe(pulse,fresh,hasLiveWatch||links.Count>0,now);
            PublishAlerts(now,done);
            goodbyes.Clear();
            foreach(var e in book.Notices){
                if(now-e.At>5)break;
                if(!e.Task.Sub&&Logbook.Finished(e.Task)&&!goodbyes.ContainsKey(e.Task.Key))
                    goodbyes.Add(e.Task.Key,e.Task);
            }
            latestFailed=pulse==null;Assign();
        }
        void Assign(){
            page=Math.Max(0,Math.Min(Pages-1,page));
            Array.Clear(seats,0,seats.Length);
            if(pulse!=null)for(int j=0;j<6&&page*6+j<pulse.Jobs.Count;j++)seats[j]=pulse.Jobs[page*6+j];
            if(pulse!=null&&page==Pages-1){
                int i=pulse.Jobs.Count-page*6;
                foreach(var pair in goodbyes){
                    if(i>=seats.Length)break;
                    if(!pulse.Jobs.Exists(j=>j.Key==pair.Key))seats[i++]=pair.Value;
                }
            }
            if(hub==0&&(hover==7||hover>=10&&hover<26||hover==8||hover==96||hover==1))tip.SetToolTip(this,Hint(hover));
            RefreshTimers();
            Invalidate();
        }
        void Poll(){
            if(shuttingDown||MonitoringPaused||Interlocked.Exchange(ref busy,1)!=0)return;
            bool background=inBackground,follow=links.Count>0;
            int generation=watchEpoch,epoch=samplingEpoch;
            bool refreshCodex=background||passes%2==0||pulse==null;
            bool scanProcesses=!background&&(refreshCodex||foreground&&hub==0||loads==null);
            passes++;
            ThreadPool.QueueUserWorkItem(delegate(object state){
                try{
                    if(shuttingDown||epoch!=samplingEpoch)return;
                    List<WatchRow> rows=null;
                    if(follow)try{rows=watches.Sample(workerEpoch!=epoch);}catch{}
                    Metrics m=null;Pulse p=null;List<ProcInfo> procs=null;
                    List<Job> ends=null;
                    // Only the serialized worker touches rate counters. Background
                    // monitoring samples hardware, but skips the process list.
                    try{
                        lock(hwLock){
                            if(shuttingDown||epoch!=samplingEpoch)return;
                            if(workerEpoch!=epoch){
                                hardware.ResetRates();
                                sampler.ResetRates();
                                workerEpoch=epoch;
                            }
                            if(background)sampler.ResetRates();
                            m=hardware.Sample();
                        }
                    }catch{}
                    if(shuttingDown||epoch!=samplingEpoch)return;
                    long stamp=Logbook.Clock;
                    try{p=chats.Snapshot(refreshCodex);}catch{}
                    if(refreshCodex&&p!=null&&p.CodexOk)try{ends=activity.Read(p);}catch{}
                    Load[] collected=null;Wings aircraft=null;
                    if(scanProcesses)try{procs=ProcInfo.ListAll();}catch{}
                    if(procs!=null){
                        try{aircraft=new Wings(procs);}catch{}
                        try{collected=sampler.Sample(procs,aircraft==null?null:aircraft.Roles);}catch{}
                    }
                    if(shuttingDown||!IsHandleCreated)return;
                    BeginInvoke((Action)delegate{
                        if(shuttingDown)return;
                        if(ends!=null)foreach(Job e in ends)book.Finish(e,Logbook.Clock);
                        if(rows!=null&&generation==watchEpoch)UpdateWatches(rows);
                        if(MonitoringPaused||epoch!=samplingEpoch){
                            // Preserve already-consumed terminal events in the inbox
                            // without delivering a stale balloon after a pause.
                            ClearPendingAlerts();UpdateTrayStatus();return;
                        }
                        book.Tick(stamp,m);
                        if(m!=null)RememberMetrics(m,stamp);
                        if(background)loads=null;
                        if(scanProcesses){loads=collected;wings=aircraft;}
                        if(procs!=null)processes=procs;
                        if(p!=null && pulse!=null && pulse.CodexOk && p.Last>pulse.Last&&!paused)echo=Now;
                        basePulse=p;CombineSeats(refreshCodex);
                        // Sidebar callbacks can arrive before the first full snapshot.
                        if(!alertsReady&&(p!=null||rows!=null)){
                            desktopAlerts.Update(book,Logbook.Clock,false,categories);
                            alertsReady=true;
                        }
                    });
                }catch(InvalidOperationException){}finally{Interlocked.Exchange(ref busy,0);}
            });
        }
        void RememberMetrics(Metrics value,long stamp){
            // Background readings are four seconds apart, foreground readings two.
            if(history.Count>0&&stamp<history[history.Count-1].SampledAt)history.Clear();
            value.SampledAt=stamp;stats=value;history.Add(value);
            while(history.Count>60||history[0].SampledAt<stamp-120)history.RemoveAt(0);
        }
        void UpdateWatches(List<WatchRow> rows){
            tracking=rows;
            hasLiveWatch=rows.Exists(r=>r.State!="exited");
            foreach(var row in rows)if(row.State=="exited")links.Remove(row.Key);
            book.Watch(rows,Logbook.Clock);
        }
        void Drop(string key){
            if(links.ContainsKey(key))book.Batch.Reset();
            watchEpoch++;watches.Remove(key);links.Remove(key);
            tracking.RemoveAll(r=>r.Key==key);book.Forget(key,Logbook.Clock);
            hasLiveWatch=links.Count!=0;
        }
        ProcInfo Linked(Job j){
            if(privateMode||j==null)return null;
            ProcInfo p;return links.TryGetValue(j.Root,out p)?p:null;
        }
        void Bind(Job job){
            if(job==null||privateMode||Logbook.Finished(job))return;
            ProcInfo result;
            if(ProcInfo.Pick(this,job.Title,Linked(job),out result)){
                if(result==null)Drop(job.Root);
                else if(watches.Add(job.Root,job.Title,result)){
                    watchEpoch++;links[job.Root]=result;
                    UpdateWatches(watches.Sample());Note("已加入观察");
                }else MessageBox.Show(this,"进程已退出、访问受限或已满 32 项。原关联保持不变。","未能关联进程");
                hover=-1;tip.RemoveAll();Invalidate();
            }
        }
        void ToggleRoom(){panorama=!panorama;Invalidate();}
        void ToggleAnimation(){
            if(paused){paused=false;clockOffset=time.Elapsed.TotalSeconds-pausedAt;}
            else {pausedAt=Now;paused=true;}
            RefreshTimers();echo=-100;Invalidate();
        }
        void ToggleFull(){
            if(!fullscreen){
                oldMax=WindowState==FormWindowState.Maximized;
                oldBounds=oldMax?RestoreBounds:Bounds;
                var screen=Screen.FromControl(this);
                fullscreen=true;WindowState=FormWindowState.Normal;
                FormBorderStyle=FormBorderStyle.None; Bounds=screen.Bounds;
            }else{
                fullscreen=false;WindowState=FormWindowState.Normal;
                FormBorderStyle=FormBorderStyle.Sizable;Bounds=oldBounds;
                if(oldMax)WindowState=FormWindowState.Maximized;
            }
            Invalidate();
        }
        protected override void OnKeyDown(KeyEventArgs e){
            base.OnKeyDown(e);
            if(!Enabled)return;
            if(e.Modifiers==Keys.None&&HandleHubKey(e.KeyCode)){e.Handled=true;return;}
            if(e.KeyCode==Keys.F11 || (fullscreen&&e.KeyCode==Keys.Escape)){e.Handled=true;ToggleFull();}
            else if(e.KeyCode==Keys.Space){e.Handled=true;ToggleAnimation();}
            else if(e.KeyCode==Keys.Right||e.KeyCode==Keys.Left){page=(page+(e.KeyCode==Keys.Right?1:Pages-1))%Pages;Assign();}
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);int h=Hit(e.Location);
            if(h==hover)return;hover=h;
            Cursor=(hub>0?h>=0:h>=0&&h<90&&h!=8||h>=DiskHit&&stats.Disks.Length>diskSlots)?Cursors.Hand:Cursors.Default;
            string hint=hub>0?HubTip(h):Hint(h);tip.SetToolTip(this,hint);Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Right){menu.Show(this,e.Location);return;}
            if(e.Button!=MouseButtons.Left)return;
            down=Hit(e.Location);
            if(hub>0){pressed=HubToken(down);return;}
            Job j=GetJob(down);pendingKey=j==null?null:j.Key;
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Left||Hit(e.Location)!=down)return;
            int id=down;down=-1;
            if(hub>0){if(pressed==HubToken(id))HubClick(id);return;}
            if(id>=DiskHit&&stats.Disks.Length>diskSlots){
                diskStart=(diskStart+diskSlots)%stats.Disks.Length;
                tip.SetToolTip(this,Hint(id));Invalidate();return;
            }
            Job job=GetJob(id);if(job!=null){if(job.Key==pendingKey)Bind(job);return;}
            switch(id){
                case 1:ShowHub(1);break;
                case 2:ToggleAnimation();break;
                case 3:ToggleFull();break;
                case 4:menu.Show(this,e.Location);break;
                case 5:page=(page+1)%Pages;Assign();break;
                case 6:ToggleRoom();break;
                case 7:NextDrone();break;
            }
            Invalidate();
        }
    }
}
