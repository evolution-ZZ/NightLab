using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace NightLab {
    sealed partial class Lab {
        const int Pink=0xFF66B4, Violet=0xAC91FF, Ice=0x55EEFF, Grid=0x1F3655;
        static Color Fade(int color,int alpha){return Color.FromArgb(alpha,C(color));}
        static void LitLine(Graphics g,int color,float size,int x,int y,int x2,int y2){
            using(var glow=new Pen(Fade(color,32),size+5))g.DrawLine(glow,x,y,x2,y2);
            using(var glow=new Pen(Fade(color,68),size+2))g.DrawLine(glow,x,y,x2,y2);
            Line(g,color,size,x,y,x2,y2);
        }
        static void TechBox(Graphics g,int x,int y,int width,int ht,int fill,int edge,int cut=7,int alpha=250){
            var poly=new Point[]{new Point(x,y+cut),new Point(x+cut,y),new Point(x+width,y),new Point(x+width,y+ht-cut),new Point(x+width-cut,y+ht),new Point(x,y+ht)};
            using(var brush=new SolidBrush(Fade(fill,alpha)))g.FillPolygon(brush,poly);
            using(var pen=new Pen(C(edge),1f))g.DrawPolygon(pen,poly);
        }
        static void Slashes(Graphics g,int x,int y,int count,int col,int size){
            for(int a=0;a<count;a++)using(var p=new Pen(Fade(col,Math.Max(35,238-a*30)),3)){
                int l=x+a*6;g.DrawLine(p,l,y+size,l+size/2,y);
            }
        }
        void Logo(Graphics g,int x,int y){
            using(var b=new LinearGradientBrush(new Point(x,y-14),new Point(x+24,y+13),C(Ice),C(Violet))){
                g.FillPolygon(b,new[]{new Point(x,y+12),new Point(x+12,y-12),new Point(x+20,y-12),new Point(x+8,y+12)});
                g.FillPolygon(b,new[]{new Point(x+12,y+12),new Point(x+24,y-12),new Point(x+32,y-12),new Point(x+20,y+12)});
            }
            Box(g,Pink,x+27,y+6,6,6);
            TextAt(g,"NIGHT",x+45,y,65,21,Ink,true,true);
            TextAt(g,"LAB",x+104,y,57,21,Ice,true,true);
        }
        void Overlay(Graphics g,double t){
            var state=g.Save();
            g.SetClip(new Rectangle(0,top,main,height),CombineMode.Intersect);
            int sweep=top+(int)((t%9.3)/9.3*(height+65));
            if(!paused){
                using(var b=new LinearGradientBrush(new Point(0,sweep-59),new Point(0,sweep+1),Fade(Ice,0),Fade(Ice,19)))g.FillRectangle(b,0,sweep-58,main,58);
                using(var p=new Pen(Fade(Ice,45)))g.DrawLine(p,0,sweep,main,sweep);
            }
            Orbit.Draw(g,main,top,height,t,pulse!=null&&pulse.Total>0);
            int margin=13;
            foreach(int side in new[]{-1,1}){
                int start=side==1?margin:main-margin, c=side==1?Ice:Pink;
                LitLine(g,c,1.6f,start,top+margin,start+side*21,top+margin);
                LitLine(g,c,1.6f,start,top+margin,start,top+margin+21);
                int y=top+height-margin;
                LitLine(g,c,1.6f,start,y,start+side*21,y);
                LitLine(g,c,1.6f,start,y,start,y-21);
                for(int n=-8;n<=8;n++){
                    int l=top+height*45/100+n*6;
                    using(var p=new Pen(Fade(c,n%4==0?186:101)))g.DrawLine(p,start,l,start+side*(n%4==0?8:3),l);
                }
            }
            if(main>=720&&height>=320){
                int x=main-160,y=top+25;
                TechBox(g,x,y,132,33,0x081029,0x48527D,7,210);
                Slashes(g,x+12,y+11,3,Pink,11);
                TextAt(g,showcase?TimeSpan.FromSeconds(81879+t).ToString(@"hh\:mm\:ss"):DateTime.Now.ToString("HH:mm:ss"),x+40,y+18,90,17,Ink,true,true);
            }
            g.Restore(state);
        }
        void Dial(Graphics g,int index,int x,int y,int r,double progress,int accent){
            var state=g.Save();g.TranslateTransform(x,y);
            float scale=r/30f;
            g.ScaleTransform(scale,scale);
            using(var track=new Pen(C(0x203654),4.1f))g.DrawArc(track,-25,-25,50,50,133,274);
            if(!double.IsNaN(progress)){
                float amt=(float)Math.Min(1,Math.Max(0,progress))*274;
                if(amt>0){
                    using(var p=new Pen(Fade(accent,43),9f))g.DrawArc(p,-25,-25,50,50,133,amt);
                    using(var p=new Pen(C(accent),3.8f))g.DrawArc(p,-25,-25,50,50,133,amt);
                }
            }
            for(int n=0;n<29;n++){
                double ang=(133+274*n/28.0)*Math.PI/180;
                float dx=(float)Math.Cos(ang),dy=(float)Math.Sin(ang),len=n%4==0?34:31;
                using(var p=new Pen(Fade(accent,n%4==0?206:97),1.1f))g.DrawLine(p,29*dx,29*dy,len*dx,len*dy);
            }
            using(var p=new Pen(C(accent),1.7f)){
                if(index==0){
                    g.DrawRectangle(p,-9,-9,18,18);g.DrawRectangle(p,-5,-5,10,10);
                    for(int i=-5;i<=5;i+=5)for(int k=-1;k<=1;k+=2){g.DrawLine(p,9*k,i,13*k,i);g.DrawLine(p,i,9*k,i,13*k);}
                }else if(index==1){
                    g.DrawRectangle(p,-12,-8,24,16);
                    g.DrawEllipse(p,-9,-4,8,8);g.DrawEllipse(p,2,-4,8,8);g.DrawLine(p,-9,11,3,11);g.DrawLine(p,-15,-11,-15,9);
                }else if(index==2){
                    g.DrawRectangle(p,-13,-6,26,12);
                    for(int j=-9;j<9;j+=6)g.DrawRectangle(p,j,-3,3,6);
                    for(int j=-10;j<=10;j+=4)g.DrawLine(p,j,7,j,10);
                }else if(index==3){
                    g.DrawEllipse(p,-10,-11,20,7);g.DrawLine(p,-10,-8,-10,8);g.DrawLine(p,10,-8,10,8);
                    for(int j=-4;j<=4;j+=4)g.DrawArc(p,-10,j,20,7,0,180);
                }
            }
            g.Restore(state);
        }
        void NetIcon(Graphics g,int x,int y,int accent){
            for(int k=-1;k<=1;k+=2){
                int a=x+6*k,b=y-10*k,cc=k<0?accent:UploadColor;
                LitLine(g,cc,2,a,y+10*k,a,b);
                Line(g,cc,2,a,b,a-5,b+5*k);Line(g,cc,2,a,b,a+5,b+5*k);
            }
        }
    }
}
