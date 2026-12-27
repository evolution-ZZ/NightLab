using System;
using System.Collections.Generic;

namespace NightLab {
    sealed partial class Lab {
        // Synthetic data only. Keep all public graphics independent of the machine's workload.
        void DemoHub(){
            hubNow=new DateTimeOffset(new DateTime(2026,1,1,22,45,0,DateTimeKind.Local)).ToUnixTimeSeconds();
            var random=new Random(261);
            for(int i=0;i<=450;i++){
                double k=i/450.0,phase=i*.059;
                bool high=i>135&&i<357;
                double peak=31*Math.Pow(Math.Sin(phase*.75),12);
                book.Tick(hubNow-900+i*2,new Metrics{
                    Cpu=(high?49:21)+8*Math.Sin(phase)+random.NextDouble()*13+peak*.36,
                    Gpu=(high?68:28)+9*Math.Cos(phase*.9)+random.NextDouble()*12,
                    RamTotal=32,RamUsed=12+k*6+Math.Sin(phase*.36),
                    Down=.7+Math.Pow(Math.Sin(phase*.81),6)*5+random.NextDouble()*.8,
                    Up=.22+Math.Pow(Math.Cos(phase*.62),6)*2.7+.32*random.NextDouble(),
                    Disks=new[]{new DiskSample{Index=0,Active=3+peak+random.NextDouble()*6},
                        new DiskSample{Index=1,Active=6+Math.Pow(Math.Cos(phase),14)*36+random.NextDouble()*5}}
                });
            }
            for(int i=0;i<5;i+=2){
                var j=pulse.Jobs[i];j.Tokens=186430-i*31251;j.Context=45100-i*6341;j.Limit=128000;
            }
            var map=pulse.Jobs[0];var test=pulse.Jobs[2];var movie=pulse.Jobs[4];
            var solver=new Job{Key="example",Root="example",Turn="7184/11",State="completed",Title="模拟星体轨道",Start=hubNow-1042,End=hubNow-326};
            var done=new Job{Key="archive",Root="archive",State="completed",Title="汇总光谱数据",Start=hubNow-265,End=hubNow-186};
            book.Add(map,"thinking",hubNow-852,false);
            book.Add(solver,"watch",hubNow-782,false,"python.exe");
            book.Add(test,"reading",hubNow-713,false);
            book.Add(map,"executing",hubNow-630,false);
            book.Add(solver,"write",hubNow-556,false,"python.exe");
            book.Add(test,"writing",hubNow-483,false);
            book.Add(pulse.Agents[0],"reading",hubNow-398,false);
            book.Finish(solver,hubNow);book.Add(test,"reading",hubNow-258,false);
            book.Finish(done,hubNow);
            book.Add(solver,"exited",hubNow-124,true,"python.exe");
            book.Add(map,"executing",hubNow-65,false);
            book.Waiting.Add(book.Add(movie,"waiting",hubNow-35,false));
            tracking.Add(new WatchRow(map.Key,map.Title,"renderer.exe",4212,10,DateTimeOffset.FromUnixTimeSeconds(hubNow-630).LocalDateTime,
                "running",DateTime.MinValue,27.3,2426,3.21,9.87));
            tracking.Add(new WatchRow(solver.Key,solver.Title,"python.exe",7184,11,DateTimeOffset.FromUnixTimeSeconds(hubNow-782).LocalDateTime,
                "exited",DateTimeOffset.FromUnixTimeSeconds(hubNow-124).LocalDateTime,-1,-1,-1,-1));
            string[] names={"","inbox","processes","timeline","usage"};
            for(int tab=1;tab<=4;tab++){
                ShowHub(tab);
                if(tab==3)focusAt=done.End;
                SavePreview(names[tab]+".png",1440,760);
                SavePreview(names[tab]+"-small.png",626,517);
            }
            ShowHub(0);
        }
    }
}
