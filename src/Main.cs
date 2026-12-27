using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace NightLab {
    sealed partial class Lab {
        void SavePreview(string path,int width,int total,bool sampleData=false){
            using(Bitmap bmp=new Bitmap(width,total))using(Graphics g=Graphics.FromImage(bmp)){
                Render(g,width,total,1f);
                if(sampleData){
                    Box(g,Deep,457,4,468,47);
                    TechBox(g,475,12,116,32,0x271E40,Violet);
                    TextAt(g,"模拟演示",475,28,116,14,0xDECCFF,false,true,1);
                    TextAt(g,"3.1.1   /   任务与进程",608,28,207,13,Muted);
                }
                bmp.Save(path,ImageFormat.Png);
            }
        }
        // This path never samples the host's tasks, processes, disks or network.
        bool showcase;
        public void Demo(){
            showcase=true;
            history.Clear();
            processes.Clear();
            wings=new Wings(processes);
            for(int k=0;k<8;k++)wings.Groups[k<6?0:1].Add(new ProcInfo{Id=k+20,Name="Worker.exe",MiB=76});
            loads=new[]{new Load{Count=2,Measured=2,Mb=428,Busy=1.4},new Load{Count=7,Measured=7,Mb=1620,Busy=2.7},
                new Load{Count=2,Measured=2,Mb=152,Busy=.5},new Load{Count=11,Measured=11,Mb=2200,Busy=4.6}};
            var rng=new Random(409);
            for(int i=0;i<60;i++){
                double p=i*.24;
                stats=new Metrics{Cpu=30+Math.Sin(p)*12+15*rng.NextDouble(),Gpu=36+Math.Cos(p*.9)*14+17*rng.NextDouble(),
                    GpuName="NVIDIA GeForce RTX 4070",RamTotal=32,RamUsed=14.2+.045*i+Math.Sin(.4*p),
                    Down=.7+Math.Pow(Math.Sin(p*.81),6)*5+1.1*rng.NextDouble(),
                    Up=.36+Math.Pow(Math.Cos(p*.62),6)*2.7+.48*rng.NextDouble(),
                    Disks=new[]{new DiskSample{Index=0,Volumes="C:",Active=5+Math.Pow(Math.Sin(p*.83),8)*50+10*rng.NextDouble(),Read=32.7,Write=5.68},
                                new DiskSample{Index=1,Volumes="D: E:",Active=9+Math.Pow(Math.Cos(p),6)*45+17*rng.NextDouble(),Read=14.6,Write=2.82}}};
                history.Add(stats);
            }
            pulse=new Pulse{CatalogOk=true,CodexOk=true};
            string[] topics={"测试长标题的省略与可读性","优化绘制性能","检查图表","整理实验脚本","界面排版","检索文献","推导公式","数据对比"};
            for(int i=0;i<12;i++){
                bool sub=i>=8;int root=sub?i-8:i;
                var j=new Job {Key="fake"+i,Root="fake"+root,Title=topics[root],Gpt=i>=5&&i<8,Work=i==5,Agent="示例 "+(i+1),Start=DateTimeOffset.Now.ToUnixTimeSeconds()-62,Depth=sub?1:0};
                pulse.Add(j);
            }
            privateMode=false;processes.Clear();Assign();
            if(pulse.Main!=5||pulse.Gpt!=3||pulse.Subs!=4||pulse.Jobs.Count!=8||!seats[1].Gpt||pulse.Jobs.Exists(j=>j.Sub))throw new Exception("Bad assignment");
            if(Kind(seats[0])!="Codex"||Kind(seats[1])!="GPT"||Kind(seats[3])!="GPT")throw new Exception("Unified labels");
            privateMode=true;
            if(DockHint().Contains("示例")||DockHint().Contains(topics[0])||Hint(11).Contains(topics[5]))throw new Exception("Mask");
            privateMode=false;
            SavePreview("small.png",626,517); SavePreview("medium.png",958,626);
            fullscreen=true;SavePreview("wide.png",1920,1065);
            if(hot[4].Right*scale>1920-455)throw new Exception("Overlay margin");
            if(!hot.ContainsKey(7)||!Hint(7).Contains(topics[0]))throw new Exception("Dock");
            NextDrone();if(agentIndex!=1)throw new Exception("Cycle");
            fullscreen=false;
            if(Pages!=2 || seats[0]==null || !hot.ContainsKey(5))throw new Exception("pages");
            page=1;Assign();if(seats[1]==null||seats[2]!=null)throw new Exception("last page");
            if(WindowState!=FormWindowState.Normal||!MaximizeBox||!MinimizeBox)throw new Exception("window");
            pulse=new Pulse{CatalogOk=true,CodexOk=true};
            long ts=DateTimeOffset.Now.ToUnixTimeSeconds();
            string[] titles={"渲染星图","校验采样脚本","导出轨迹动画","检索光谱文献","整理实验笔记"};
            for(int i=0;i<titles.Length;i++)pulse.Add(new Job{Key="s"+i,Root="s"+i,Title=titles[i],Start=ts-1762+i*311,Gpt=i>=3,Work=i==3});
            for(int i=0;i<3;i++)pulse.Add(new Job{Key="d"+i,Root="s"+i,Title=titles[i],Agent=new[]{"Lyra","Vega","Orion"}[i],Depth=1,Start=ts-123});
            pulse.Jobs[0].State="executing";pulse.Jobs[2].State="reading";pulse.Jobs[4].State="waiting";
            pulse.Jobs[4].WaitKind="approval";
            agentIndex=0;agentChanged=Now;Assign();
            DemoHub();
            traffic=new Traffic(new Random(462));
            traffic.Update(.47,true,true);
            clockOffset=time.Elapsed.TotalSeconds-3.46;
            SavePreview("demo.png",1440,760,true);
        }
    }
    static class Program {
        [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
        [STAThread]static int Main(string[] args){
            SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==1&&args[0]=="--preview"){
                try{using(var lab=new Lab(true))lab.Demo();return 0;}
                catch(Exception ex){File.WriteAllText("test-error.txt",ex.ToString());return 1;}
            }
            const string gateName=@"Local\NightLab_Dusk_29C853";
            bool first;
            using(Mutex gate=new Mutex(true,gateName,out first)){
                if(first){
                    try{
                        using(var wake=new InstanceWake(gateName))
                        using(Lab app=new Lab(false)){
                            try{Process.GetCurrentProcess().PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
                            if(Array.IndexOf(args,"--cadence")>=0)app.MeasureCadence();
                            if(Array.IndexOf(args,"--maximized")>=0)app.WindowState=FormWindowState.Maximized;
                            app.Shown+=delegate{wake.Listen(action=>app.BeginInvoke(action),app.RestoreWindow);};
                            app.FormClosed+=delegate{wake.Dispose();};
                            Application.Run(app);
                        }
                    }finally{gate.ReleaseMutex();}
                    return 0;
                }
            }
            // Older versions hold the same mutex but have no restore event.
            if(!InstanceWake.Request(gateName))
                MessageBox.Show("未能唤起已运行的夜航实验室。请查看任务栏或系统托盘，若程序刚刚退出，请重新启动。","夜航实验室");
            return 0;
        }
    }
}
