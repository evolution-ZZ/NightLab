using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace NightLab {
    sealed class Load {
        internal int Count, Measured;
        internal double Mb, Busy;
        internal string Cpu {get{return Count==0?"0%":Measured==0?"—":(Measured<Count?"≥":"")+Math.Min(Busy,100).ToString("0.0")+"%";}}
        internal string Memory {get{return Mb>=1024?(Mb/1024).ToString("0.00")+" GiB":Mb.ToString("0")+" MiB";}}
        internal void Add(ProcInfo item,double pct){
            Count++;Mb+=item.MiB;
            if(!Double.IsNaN(pct)){Busy+=pct;Measured++;}
        }
    }
    sealed class GroupSampler {
        sealed class Tick {
            public long Created, Cpu;
            public string Name, Path;
        }
        struct Runtime { public ProcInfo Process; public string Path; public double Pct; }
        readonly object gate=new object();
        readonly Dictionary<int,Tick> tracked=new Dictionary<int,Tick>();
        readonly HashSet<int> ids=new HashSet<int>();
        readonly HashSet<string> roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<Runtime> runtimes=new List<Runtime>();
        readonly List<int> gone=new List<int>();
        readonly StringBuilder buffer=new StringBuilder(2048);
        const StringComparison Ignore=StringComparison.OrdinalIgnoreCase;
        long when;
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr p);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr p,out long creation,out long exit,out long kernel,out long user);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p,int flags,StringBuilder path,ref int size);
        string Image(IntPtr handle,bool host){
            int n=buffer.Capacity;
            buffer.Clear();
            if(!QueryFullProcessImageName(handle,0,buffer,ref n)||n==0)return null;
            string path=buffer.ToString();
            return host?Path.Combine(Path.GetDirectoryName(path),"resources")+Path.DirectorySeparatorChar:path;
        }
        static int Group(string k){
            if(k.Equals("codex.exe",Ignore))return 0;
            if(k.Equals("chatgpt.exe",Ignore)||k.Equals("gpt.exe",Ignore))return 1;
            if(k.StartsWith("codex-",Ignore)||k.StartsWith("chatgpt-",Ignore))return 2;
            return k.Equals("node.exe",Ignore)||k.Equals("node_repl.exe",Ignore)||k.Equals("extension-host.exe",Ignore)?3:-1;
        }
        // Reuse only the path and CPU baseline of a verified process identity.
        // Query times and, on cache miss, the path with a single short-lived handle.
        string Measure(ProcInfo p,double factor,bool host,bool runtime,out double pct){
            pct=double.NaN;
            IntPtr h=OpenProcess(0x1000,false,p.Id);
            try{
                long created,exited,kernel,user;
                if(h==IntPtr.Zero||!GetProcessTimes(h,out created,out exited,out kernel,out user)||exited!=0){
                    tracked.Remove(p.Id);
                    return null;
                }
                Tick tick;
                long cpu=kernel+user;
                if(tracked.TryGetValue(p.Id,out tick)&&tick.Created==created&&tick.Name.Equals(p.Name,Ignore)){
                    if(factor>0&&cpu>=tick.Cpu)pct=(cpu-tick.Cpu)*factor;
                }else{
                    tick=new Tick{Name=p.Name,Created=created};
                    tracked[p.Id]=tick;
                }
                tick.Cpu=cpu;
                if((host||runtime)&&tick.Path==null)tick.Path=Image(h,host);
                return tick.Path;
            }finally{if(h!=IntPtr.Zero)CloseHandle(h);}
        }
        internal void ResetRates(){
            lock(gate){tracked.Clear();when=0;}
        }
        // Classify by executable first. Include generic runtimes only within this desktop app's own resources.
        public Load[] Sample(List<ProcInfo> snapshot,int[] roles=null){
            lock(gate)return Collect(snapshot,roles);
        }
        Load[] Collect(List<ProcInfo> snapshot,int[] roles){
            var bins=new[]{new Load(),new Load(),new Load(),new Load()};
            ids.Clear();roots.Clear();runtimes.Clear();gone.Clear();
            long now=Stopwatch.GetTimestamp();
            double elapsed=(now-when)/(double)Stopwatch.Frequency;
            double factor=elapsed>0?100.0/10000000.0/elapsed/Environment.ProcessorCount:0;
            for(int i=0;i<snapshot.Count;i++){
                var p=snapshot[i];
                int group=Group(p.Name);
                if(group!=0&&group!=1&&roles!=null&&(roles[i]==2||roles[i]==3))group=2;
                if(group<0||!ids.Add(p.Id))continue;
                double pct;
                bool host=group==1&&p.Name.Equals("ChatGPT.exe",Ignore);
                string path=Measure(p,factor,host,group==3,out pct);
                if(group==3){
                    if(path!=null)runtimes.Add(new Runtime{Process=p,Path=path,Pct=pct});
                    continue;
                }
                if(host&&path!=null)roots.Add(path);
                bins[group].Add(p,pct);bins[3].Add(p,pct);
            }
            // Resolve after gathering every installation root, independent of snapshot order.
            foreach(var runtime in runtimes){
                foreach(string root in roots){
                    if(!runtime.Path.StartsWith(root,Ignore))continue;
                    bins[2].Add(runtime.Process,runtime.Pct);
                    bins[3].Add(runtime.Process,runtime.Pct);
                    break;
                }
            }
            foreach(int id in tracked.Keys)if(!ids.Contains(id))gone.Add(id);
            foreach(int id in gone)tracked.Remove(id);
            when=now;
            return bins;
        }
    }
    sealed partial class Lab {
        readonly GroupSampler sampler=new GroupSampler();
        Load[] loads;
        string DetailTip(){
            if(loads==null)return "等待采样";
            return "Codex 统计 codex.exe，GPT 统计 ChatGPT.exe 和 GPT.exe。两组共 "+(loads[0].Count+loads[1].Count)+" 个进程。\n辅助包括产品前缀进程、客户端内置运行时及其他 GPT 派生进程。\n绿色无人机是这些进程的另一种分组，不另加到合计。每个 PID 只统计一次。\nCPU 按整机容量计算。内存为进程工作集之和，可能包含共享页。≥ 表示仅部分进程具备有效 CPU 样本。";
        }
        static string GroupName(int i){return i==0?"Codex":i==1?"GPT":i==2?"辅助":"合计";}
        static int Tone(int i){return i==0?Ice:i==1?Amber:i==2?0xB8C7F0:Ink;}
        void Workload(System.Drawing.Graphics g,int x,int sy,int area,int step){
            Line(g,Edge,1,x,sy,x+area,sy);
            Slashes(g,x,sy+10,3,Ice,10);
            TextAt(g,"AI 进程",x+24,sy+15,66,13,Ink,false,true);
            int number=area*38/100, core=area*62/100;
            TextAt(g,"数量",x+number-19,sy+15,38,11,Muted,false,false,1);
            TextAt(g,"CPU",x+core-40,sy+15,40,12,Muted,true,false,2);
            TextAt(g,"工作集",x+area-63,sy+15,63,11,Muted,false,false,2);
            for(int i=0;i<4;i++){
                int y=sy+30+step/2+i*step;
                int color=Tone(i);
                if(i==3)TechBox(g,x-5,y-step/2,area+10,step,0x112541,0x23506C,4);
                var v=loads==null?null:loads[i];
                TextAt(g,GroupName(i),x,y,number-15,13,color,false,true);
                TextAt(g,v==null?"—":v.Count.ToString(),x+number-17,y+1,34,14,color,true,true,1);
                TextAt(g,v==null?"—":v.Cpu,x+core-58,y+1,58,13,Ink,true,i==3,2);
                TextAt(g,v==null?"—":v.Memory,x+core+4,y+1,area-core-4,13,Ink,true,i==3,2);
            }
        }
        void MiniLoad(System.Drawing.Graphics g){
            int span=Math.Min(main-58,452),x=28,y=top+24;
            TechBox(g,x,y,span,34,0x071227,0x354F71,6,232);
            for(int i=0;i<4;i++){
                var v=loads==null?null:loads[i];
                string txt=GroupName(i)+" "+(v==null?"—":v.Count.ToString());
                TextAt(g,txt,x+i*span/4,y+17,span/4,13,Tone(i),false,true,1);
            }
        }
    }
}
