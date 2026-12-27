using System;
using System.Drawing;
using System.Collections.Generic;

namespace NightLab {
    sealed partial class Lab {
        Metrics Closest(long at){
            Metrics m=null;
            long delta=4;
            for(int i=book.Samples.Count-1;i>=0;i--){
                var p=book.Samples[i];if(p.At<at-3)break;
                long d=Math.Abs(p.At-at);
                if(d<delta){delta=d;m=p.Data;}
            }
            return m;
        }
        static double Track(Metrics m,int k){
            if(m==null)return Double.NaN;
            if(k!=3)return Source(m,k);
            double max=Double.NaN;
            foreach(var d in m.Disks)if(!Double.IsNaN(d.Active)&&(Double.IsNaN(max)||d.Active>max))max=d.Active;
            return max;
        }
        int Graph(Graphics g,int topY,long now){
            int ht=Math.Max(152,Math.Min(346,h*37/100));
            int x=margin+49,end=w-margin-23,len=end-x,y=topY+52,b=topY+ht-32;
            int split=y+(b-y)*70/100;
            bool compact=w<840;
            TechBox(g,margin,topY,span,ht,0x0B172E,0x263E61,10);
            var latest=Closest(focusAt==0?now:focusAt);
            string[] tags={"CPU","GPU","内存","最忙磁盘","下载","上传"};
            int[] tint={Ice,Pink,Violet,Amber,Mint,UploadColor};
            int cols=compact?4:6;
            int left=margin+20;
            TextAt(g,focusAt==0?"实时":Stamp(focusAt),left,topY+24,85,14,focusAt==0?Mint:Ink,focusAt!=0,true);
            left+=90;
            int wi=(end-left)/cols;
            for(int k=0;k<cols;k++){
                double v=Track(latest,k);
                int c=left+k*wi;
                Dot(g,tint[k],c,topY+20,7);
                string val=Double.IsNaN(v)?"—":k<4?Val(v,"0")+"%":Rate(v);
                TextAt(g,tags[k]+"  "+val,c+13,topY+24,wi-15,w<1000?12:14,tint[k],false,true);
            }
            int lines=compact?3:6;
            for(int i=0;i<=lines;i++){
                int xx=x+len*i/lines;
                Line(g,Grid,1,xx,y,xx,b);
                TextAt(g,Stamp(now-Logbook.Span+i*Logbook.Span/lines),xx-36,topY+ht-15,72,12,Muted,true,false,1);
            }
            int floor=split-6;
            for(int i=0;i<3;i++){
                int yy=y+(floor-y)*i/2;
                Line(g,Grid,1,x,yy,end,yy);
                TextAt(g,(100-i*50).ToString(),margin+4,yy,35,11,Dim,true,false,2);
            }
            Line(g,Grid,1,x,b,end,b);
            TextAt(g,"↓",margin+9,(split+b)/2,14,14,Mint,false,true);
            TextAt(g,"↑",margin+25,(split+b)/2,14,14,UploadColor,false,true);
            double peak=.001;
            foreach(var p in book.Samples){
                double up=p.Data.Up,down=p.Data.Down;
                if(up>peak)peak=up;if(down>peak)peak=down;
            }
            for(int k=0;k<6;k++){
                int low=k<4?floor:b,high=k<4?y:split+2;
                double max=k<4?100:peak*1.08;
                long last=0;
                var pts=new List<PointF>(book.Samples.Count);
                using(var pen=new Pen(C(tint[k]),k<2?1.75f:1.4f)){
                    if(k==5)pen.DashPattern=new float[]{4,2};
                    foreach(var p in book.Samples){
                        if(p.At<now-Logbook.Span||p.At>now)continue;
                        double v=Track(p.Data,k);
                        bool missing=Double.IsNaN(v)||Double.IsInfinity(v);
                        if(missing||p.At-last>5){
                            if(pts.Count>1)g.DrawLines(pen,pts.ToArray());
                            pts.Clear();
                        }
                        if(missing)continue;
                        last=p.At;
                        pts.Add(new PointF(end-len*(now-p.At)/(float)Logbook.Span,low-(float)Math.Min(1,v/max)*(low-high)));
                    }
                    if(pts.Count>1)g.DrawLines(pen,pts.ToArray());
                    if(pts.Count>0){var q=pts[pts.Count-1];Dot(g,tint[k],(int)q.X-2,(int)q.Y-2,4);}
                }
            }
            int previous=end+10;
            foreach(var e in book.Events){
                if(e.At<now-Logbook.Span||e.At>now||focusRoot!=null&&focusRoot!=e.Task.Root)continue;
                int xx=end-(int)(len*(now-e.At)/Logbook.Span);
                if(previous-xx<6)continue;
                previous=xx;
                int col=PhaseColor(e.State,e.Task.Gpt?Amber:Ice);
                using(var pen=new Pen(Fade(col,62),1))g.DrawLine(pen,xx,y,xx,b);
                Dot(g,col,xx-3,y-5,6);
            }
            if(focusAt>0&&focusAt<=now){
                int fx=end-(int)(len*(now-focusAt)/Logbook.Span);
                LitLine(g,Ink,1,fx,y-6,fx,b);Dot(g,Ink,fx-4,y-8,8);
            }
            if(book.Samples.Count==0)TextAt(g,"等待整机采样",x,y+(floor-y)/2,len,14,Muted,false,false,1);
            return topY+ht+14;
        }
    }
}
