using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace NightLab {
    sealed partial class Lab {
        struct Pass {
            public double Start,Duration,Altitude;
            public bool Mint,Active;
        }
        // Pick all flight properties at launch. The scene clock freezes on pause.
        // After a long gap schedule at most one new wave, never a backlog.
        sealed class Traffic {
            readonly Random random;
            public readonly Pass[] Flights=new Pass[3];
            public int Count {get;private set;}
            double next,idleDue,altitude=-1,prior=-1;
            int singles=1;
            bool mintFirst=true;
            public Traffic(Random source){
                random=source;
                next=Between(.35,1.6);
                idleDue=Between(16,32);
            }
            double Between(double a,double b){return a+(b-a)*random.NextDouble();}
            double Height(){
                double y;
                do { y=random.NextDouble(); }
                while(Math.Abs(y-altitude)<.18||Math.Abs(y-prior)<.14);
                prior=altitude;altitude=y;
                return y;
            }
            public void Update(double t,bool mint,bool violet){
                if(t<next)return;
                bool idle=!violet&&t>=idleDue;
                if(!mint&&!violet&&!idle)return;
                // Reserve an occasional faint solo patrol for an empty agent dock.
                // All other launches use the currently available sources.
                if(idle||violet)idleDue=t+Between(52,82);
                bool group=!idle&&singles>=2&&(singles>=8||random.NextDouble()<.25);
                Count=group?(random.NextDouble()<.16?3:2):1;
                singles=group?0:Math.Min(8,singles+1);
                bool green=!idle&&mint&&(!violet||mintFirst);
                if(mint&&violet)mintFirst=!mintFirst;
                double start=t,last=t,lead=Between(4.2,7.2);
                for(int i=0;i<Count;i++){
                    if(i>0)start+=Between(.24,.74);
                    double duration=i==0?lead:Between(Math.Max(4.2,lead-.55),Math.Min(7.2,lead+.7));
                    Flights[i]=new Pass{Start=start,Duration=duration,Altitude=Height(),Mint=green,Active=!idle};
                    last=Math.Max(last,start+duration);
                    if(mint&&violet)green=!green;
                }
                next=last+(group?Between(6,9.5):Between(3,7.5));
            }
        }
        Traffic traffic=new Traffic(new Random());
        void Fly(Graphics g,double t) {
            if(main<280||height<145||t<0||Double.IsNaN(t)||Double.IsInfinity(t))return;
            bool mint=wings!=null&&(wings.Groups[0].Count+wings.Groups[1].Count)>0;
            bool violet=pulse!=null&&pulse.CodexOk&&pulse.Subs>0;
            traffic.Update(t,mint,violet);

            // The two dock cards are drawn in front of the sky. Leave clearance
            // for the clock, station labels and the telemetry below the skyline.
            int ceiling=top+((rail==0||main>=720&&height>=320)?62:16);
            int floor=panorama?top+height-16:top+height*3/4-TagHeight()-10;
            int room=floor-ceiling;
            if(room<14)return;
            float size=Math.Max(.73f,Math.Min(1.43f,main/970f));
            size=Math.Min(size,room/14f);
            float margin=6*size;
            float length=Math.Max(104f,Math.Min(308f,main*.197f));
            for(int i=0;i<traffic.Count;i++){
                Pass flight=traffic.Flights[i];
                double elapsed=t-flight.Start;
                if(elapsed<0||elapsed>=flight.Duration)continue;
                if(flight.Mint?!mint:flight.Active&&!violet)continue;
                float y=ceiling+margin+(float)flight.Altitude*(room-2*margin);
                // Include the full wake so it can clear the edge before the quiet interval.
                float x=-10*size+(float)(elapsed/flight.Duration)*(main+length+57*size);
                var state=g.Save();
                try {
                    g.SetClip(new Rectangle(0,ceiling,main,room),CombineMode.Intersect);
                    g.TranslateTransform(x,y);
                    g.ScaleTransform(size,size);
                    DrawStreak(g,length/size,flight.Mint,flight.Active);
                }finally{g.Restore(state);}
            }
        }

        static void DrawStreak(Graphics g,float length,bool mint,bool active) {
            int edge=mint?0x22F5AC:0xA464FF;
            int jet=mint?0x77FFD6:0xD5A9FF;
            int tip=mint?0xD7FFF0:0xF9ECFF;
            int strength=active?255:105;
            float start=-25f-length;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            // Each band runs exactly parallel to the horizon. Narrower, shorter
            // bands make the bright inner trail taper without a hard endpoint.
            using(var fade=new LinearGradientBrush(new PointF(start-1,0),new PointF(-19,0),
                      Fade(edge,0),Fade(edge,strength/6))){
                g.FillRectangle(fade,start,-3.5f,length+2,7);
                g.FillRectangle(fade,start+.2f*length,-1.7f,length*.8f+2,3.4f);
            }
            using(var core=new LinearGradientBrush(new PointF(start-1,0),new PointF(-20,0),
                      Fade(edge,0),Fade(jet,strength))){
                g.FillRectangle(core,start,-.67f,length+3,1.34f);
                g.FillRectangle(core,start+.38f*length,2.1f,length*.62f+1,.62f);
            }
            using(var b=new SolidBrush(Fade(edge,strength/5))){
                g.FillEllipse(b,-48,-4.5f,39,9);
                g.FillEllipse(b,-14,-4,20,8);
                b.Color=Fade(jet,strength/3);
                g.FillEllipse(b,-37,-2.5f,22,5);
                g.FillEllipse(b,-9,-2.6f,12,5.2f);
                // Small side profile, stepped canopy, twin exhaust and nose light.
                b.Color=Fade(0x0B1230,strength);
                g.FillRectangle(b,-26,-2,22,5);
                g.FillRectangle(b,-17,-4,10,2);
                g.FillRectangle(b,-5,-1,6,3);
                b.Color=Fade(edge,strength);
                g.FillRectangle(b,-25,1,18,1);
                g.FillRectangle(b,-15,-3,8,1.5f);
                b.Color=Fade(jet,strength);
                g.FillRectangle(b,-27,-1,12,1);
                g.FillRectangle(b,-18,-4,9,1);
                g.FillRectangle(b,-10,-1,10,1);
                b.Color=Fade(tip,strength);
                g.FillRectangle(b,-31,-.6f,7,1.2f);
                g.FillRectangle(b,-12,-3,4,1);
                g.FillRectangle(b,-5,-.7f,8,1.4f);
                g.FillEllipse(b,-2,-1.4f,3,2.8f);
            }
        }
    }
}
