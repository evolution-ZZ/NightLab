using System;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
namespace NightLab{
    sealed partial class Lab {
        static void CheckTraffic(bool mint,int goal){
            var traffic=new Traffic(new Random(2026));
            const double eps=1e-7,slack=.11;
            var heights=new HashSet<int>();
            var speeds=new HashSet<int>();
            int[] histogram=new int[4];
            double[] start=new double[3],duration=new double[3],altitude=new double[3];
            bool[] green=new bool[3],active=new bool[3];
            int waves=0,total=0,mints=0,peak=0,oldCount=0,requiredSingles=0;
            double prevEnd=0,minTime=double.MaxValue,maxTime=0,low=1,high=0;
            double minSolo=double.MaxValue,maxSolo=0,minGroup=double.MaxValue,maxGroup=0;
            for(int step=0;waves<goal&&step<goal*500+1000;step++){
                double t=step/10.0;
                traffic.Update(t,mint,true);
                int n=traffic.Count;
                if(n<0||n>3||n>0&&(traffic.Flights==null||traffic.Flights.Length<n))
                    throw new Exception("Invalid traffic plan size");
                if(n==0){
                    if(waves>0&&t+eps<prevEnd)throw new Exception("Plan cleared before landing");
                    traffic.Update(t,mint,true);
                    if(traffic.Count!=0)throw new Exception("Plan changed at frozen time");
                    continue;
                }
                double first=traffic.Flights[0].Start;
                if(waves==0||first!=start[0]){
                    if(waves>0){
                        double gap=first-prevEnd;
                        if(oldCount==1){
                            if(!(gap>=3-slack&&gap<=7.5+slack))throw new Exception("Single gap: "+gap);
                            minSolo=Math.Min(minSolo,gap);maxSolo=Math.Max(maxSolo,gap);
                        }else{
                            if(!(gap>=6-slack&&gap<=9.5+slack))throw new Exception("Group gap: "+gap);
                            minGroup=Math.Min(minGroup,gap);maxGroup=Math.Max(maxGroup,gap);
                        }
                    }
                    if(requiredSingles>0&&n!=1)throw new Exception("Group repeated too soon");
                    requiredSingles=n>1?2:Math.Max(0,requiredSingles-1);
                    prevEnd=double.NegativeInfinity;
                    for(int i=0;i<n;i++){
                        var f=traffic.Flights[i];
                        if(Double.IsNaN(f.Start)||Double.IsInfinity(f.Start)||
                           !(f.Duration>=4.2-eps&&f.Duration<=7.2+eps)||
                           !(f.Altitude>=0&&f.Altitude<=1))throw new Exception("Invalid pass geometry");
                        if(!mint&&f.Mint)throw new Exception("Mint flight with no GPT process");
                        if(i>0){
                            double offset=f.Start-start[i-1];
                            if(offset<.24-eps||offset>.74+eps)throw new Exception("Launch spacing: "+offset);
                        }
                        for(int j=0;j<i;j++)
                            if(Math.Abs(f.Altitude-altitude[j])<.12-eps)throw new Exception("Lanes too close");
                        start[i]=f.Start;duration[i]=f.Duration;altitude[i]=f.Altitude;
                        green[i]=f.Mint;active[i]=f.Active;
                        if(f.Mint)mints++;
                        prevEnd=Math.Max(prevEnd,f.Start+f.Duration);
                        minTime=Math.Min(minTime,f.Duration);maxTime=Math.Max(maxTime,f.Duration);
                        low=Math.Min(low,f.Altitude);high=Math.Max(high,f.Altitude);
                        heights.Add((int)(f.Altitude*1000));speeds.Add((int)(f.Duration*1000));
                    }
                    histogram[n]++;total+=n;waves++;oldCount=n;
                    // All starts precede even the earliest possible landing. The gap check
                    // above guarantees this peak cannot overlap the preceding wave.
                    peak=Math.Max(peak,n);
                }
                for(int repeat=0;repeat<2;repeat++){
                    if(repeat==1)traffic.Update(t,mint,true);
                    if(traffic.Count!=oldCount)throw new Exception("Unstable plan size");
                    for(int i=0;i<oldCount;i++){
                        var f=traffic.Flights[i];
                        if(start[i]!=f.Start||duration[i]!=f.Duration||altitude[i]!=f.Altitude||
                           green[i]!=f.Mint||active[i]!=f.Active)throw new Exception("Unstable pass");
                    }
                }
            }
            if(waves!=goal)throw new Exception("Traffic simulation timed out");
            if(mint&&(histogram[1]==0||histogram[2]==0||histogram[3]==0||peak!=3||
                      mints==0||mints==total||heights.Count<2||speeds.Count<2))
                throw new Exception("Insufficient traffic diversity");
            Console.WriteLine("{0} waves, {1} passes, 1/2/3 lanes {2}/{3}/{4}, mint/violet {5}/{6}, peak {7}",
                waves,total,histogram[1],histogram[2],histogram[3],mints,total-mints,peak);
            if(mint)Console.WriteLine("Single gap {0:F3}-{1:F3}s, group gap {2:F3}-{3:F3}s, duration {4:F3}-{5:F3}s, altitude {6:F3}-{7:F3}",
                minSolo,maxSolo,minGroup,maxGroup,minTime,maxTime,low,high);
        }
        [STAThread]static void Main(string[] args){
            Application.EnableVisualStyles();
            ProgramDpi();
            Process.GetCurrentProcess().PriorityClass=ProcessPriorityClass.BelowNormal;
            CheckTraffic(true,10000);
            CheckTraffic(false,250);
            using(var lab=new Lab(true)){
                lab.Text="NightLab renderer test";
                lab.ShowInTaskbar=false;
                lab.FormBorderStyle=FormBorderStyle.None;
                var screen=SystemInformation.VirtualScreen;
                lab.Location=new Point(screen.Left-4600,screen.Top-3600);
                if(args.Length==2)lab.ClientSize=new Size(int.Parse(args[0]),int.Parse(args[1]));
                lab.pulse=new Pulse{CatalogOk=true,CodexOk=true};
                long ts=DateTimeOffset.Now.ToUnixTimeSeconds();
                for(int i=0;i<5;i++)lab.pulse.Add(new Job{Key="a"+i,Root="a"+i,Title="示例任务 "+i,Gpt=i>2,State=new[]{"executing","reading","waiting","",""}[i],Start=ts-100});
                lab.pulse.Add(new Job{Key="d",Root="a2",Agent="Lyra",Title="示例任务 2",Depth=1,Start=ts-65});
                lab.wings=new Wings(new List<ProcInfo>());
                lab.wings.Groups[0].Add(new ProcInfo{Id=8,Name="App.exe",MiB=80});
                lab.Assign();lab.clockOffset=lab.time.Elapsed.TotalSeconds;
                var intervals=new List<double>();
                var costs=new List<double>();
                var timer=Stopwatch.StartNew();
                double prev=0,began=0;
                FrameClock ticker=null;
                int n=0, stage=0;
                Action draw=delegate{
                    try{
                        if(lab.IsDisposed)return;
                        double ms=timer.Elapsed.TotalMilliseconds;
                        if(n==12)began=ms;
                        using(var target=lab.CreateGraphics())
                        using(var buffer=BufferedGraphicsManager.Current.Allocate(target,lab.ClientRectangle)){
                            var g=buffer.Graphics;
                            lab.Render(g,lab.ClientSize.Width,lab.ClientSize.Height,lab.dpi,n%60!=0,true);
                            if(n==8&&stage==0)using(var rgb=new Bitmap(lab.ClientSize.Width,lab.ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb)){
                                using(var save=Graphics.FromImage(rgb))buffer.Render(save);
                                rgb.Save("fast.png",System.Drawing.Imaging.ImageFormat.Png);
                            }
                            buffer.Render(target);
                        }
                        if(n>=12){intervals.Add(ms-prev);costs.Add(timer.Elapsed.TotalMilliseconds-ms);}
                        prev=ms;
                        n++;
                        if(n==(stage==0?132:72)){
                            costs.Sort();intervals.Sort();
                            Console.WriteLine("{0}x{1}, target {2}, effective {3:F1} fps, period p50/p95 {4:F1}/{5:F1} ms, render p50/p95 {6:F1}/{7:F1} ms, max {8:F1} ms",lab.ClientSize.Width,lab.ClientSize.Height,stage==0?60:30,1000*(intervals.Count-1)/(ms-began),intervals[intervals.Count/2],intervals[(int)(intervals.Count*.95)],costs[costs.Count/2],costs[(int)(costs.Count*.95)],costs[costs.Count-1]);
                            intervals.Clear();costs.Clear();n=0;
                            if(++stage==2){ticker.Dispose();lab.Close();}else ticker.Set(30);
                        }
                    }finally{ticker.Complete();}
                };
                ticker=new FrameClock(delegate{lab.BeginInvoke(draw);});
                lab.Shown+=delegate{BufferedGraphicsManager.Current.MaximumBuffer=new Size(lab.Width+1,lab.Height+1);ticker.Set(60);};
                Application.Run(lab);
                ticker.Dispose();
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SetProcessDPIAware")]static extern bool ProgramDpi();
    }
}
