using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace NightLab {
    // Coordinates are registered to the moon in the 768 x 400 city artwork.
    internal static class Orbit {
        static readonly Color Ice = Color.FromArgb(164,252,255);
        static readonly Color Aqua = Color.FromArgb(45,225,255);
        static readonly Color Violet = Color.FromArgb(179,138,255);
        static readonly Color Rose = Color.FromArgb(255,99,198);
        static readonly Color Night = Color.FromArgb(10,39,96);
        const double Rad = Math.PI / 180.0;

        static PointF Point(double angle, float radius) {
            double a=angle*Rad;
            return new PointF((float)Math.Cos(a)*radius,(float)Math.Sin(a)*radius);
        }
        static void Arc(Graphics g, Pen pen, Color color, int alpha, float width,
                        float radius, double start, float span) {
            pen.Color=Color.FromArgb(alpha,color);
            pen.Width=width;
            g.DrawArc(pen,-radius,-radius,radius*2,radius*2,(float)(start%360),span);
        }
        static void Beam(Graphics g, Pen pen, Color color, float r, double angle, float span, float line) {
            Arc(g,pen,color,40,4.5f*line,r,angle,span);
            Arc(g,pen,Night,128,2.6f*line,r,angle,span);
            Arc(g,pen,color,249,1.4f*line,r,angle,span);
            Arc(g,pen,Ice,225,.74f*line,r,angle+span-3.5f,3.5f);
        }
        static void Satellite(Graphics g, Pen pen, SolidBrush brush, Color color,
                              double angle, float radius, float line, float phase, int dir) {
            for (int i=0;i<9;i++) {
                Arc(g,pen,color,211-i*22,(1.48f-.11f*i)*line,radius,
                    angle-dir*i*3.25, -dir*3.4f);
            }
            var q=Point(angle,radius);
            float size=(2.1f+.45f*phase)*line;
            for(int j=3;j>0;j--) {
                float w=j*size;
                brush.Color=Color.FromArgb(j==1?230:j==2?76:32,color);
                g.FillEllipse(brush,q.X-w,q.Y-w,w+w,w+w);
            }
            pen.Width=.83f*line;
            pen.Color=Color.FromArgb(230,Ice);
            g.DrawLine(pen,q.X-size*2.8f,q.Y,q.X+size*2.8f,q.Y);
            g.DrawLine(pen,q.X,q.Y-size*2,q.X,q.Y+size*2);
            brush.Color=Color.FromArgb(249,246,255,255);
            g.FillEllipse(brush,q.X-size*.58f,q.Y-size*.58f,size*1.16f,size*1.16f);
        }
        public static void Draw(Graphics g,int width,int top,int height,double t,bool active) {
            if(width<100 || height<64 || double.IsNaN(t) || double.IsInfinity(t))return;
            GraphicsState saved=g.Save();
            try {
                float sx=width/768f,sy=height/400f;
                float scale=Math.Min(sx,sy);
                float line=Math.Min(1.45f,Math.Max(.77f,.97f/scale));
                g.SetClip(new Rectangle(0,top,width,height),CombineMode.Intersect);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.Default;
                g.TranslateTransform(510*sx,top+111*sy);
                g.ScaleTransform(sx,sy);
                using(var pen=new Pen(Ice))
                using(var brush=new SolidBrush(Aqua)) {
                    double theta=(t*9.0)%360;
                    float pulse=(float)(.5+.5*Math.Sin(t*2.6));
                    // A cool, faint rail on the bright lunar halo.
                    Arc(g,pen,Night,104,1.15f*line,81.5f,0,360);
                    Arc(g,pen,Ice,162,.68f*line,83,0,360);
                    Arc(g,pen,Aqua,100,.68f*line,97,158,187);
                    Arc(g,pen,Violet,118,.72f*line,97,4,124);
                    for(int i=0;i<3;i++) {
                        double a=theta+120*i-46;
                        Color col=i==0?Rose:i==1?Violet:Aqua;
                        Beam(g,pen,col,86.5f,a,46,line);
                        Arc(g,pen,col,225,1.85f*line,86.5f,a+49,4.5f);
                        Arc(g,pen,Ice,182,.92f*line,86.5f,a+57,2.5f);
                        Arc(g,pen,Night,95,1.25f*line,86.5f,a+64,37);
                    }
                    // Indexed groups turn slowly in the other direction.
                    for(int i=0;i<4;i++) {
                        double a=28+i*90-theta*.42;
                        int n=scale>.78f?12:6;
                        for(int j=0;j<=n;j++) {
                            double v=a+j*36.0/n;
                            bool major=j%(n/3)==0;
                            pen.Width=(major?1.15f:.75f)*line;
                            pen.Color=Color.FromArgb(major?212:138,i%2==0?Ice:Violet);
                            g.DrawLine(pen,Point(v,90),Point(v,major?94:92));
                        }
                        // Fixed cardinal notches help the rotating scales read.
                        double axis=i*90;
                        pen.Color=Color.FromArgb(205,Ice);
                        pen.Width=1.05f*line;
                        g.DrawLine(pen,Point(axis,79),Point(axis,84));
                        g.DrawLine(pen,Point(axis,97.5f),Point(axis,105));
                        g.DrawLine(pen,Point(axis-1.7,101),Point(axis+1.7,101));
                        Arc(g,pen,i%2==0?Aqua:Violet,177,1.04f*line,100,axis+4,6);
                        Arc(g,pen,Ice,163,.84f*line,100,axis-10,6);
                    }
                    Satellite(g,pen,brush,Aqua,217+t*14,97,line,pulse,1);
                    Satellite(g,pen,brush,Rose,14-t*11,90.5f,line,1-pulse,-1);
                    if(active) {
                        double sweep=262+t*26.5;
                        Arc(g,pen,Violet,80,.82f*line,103,sweep-69,66);
                        Arc(g,pen,Rose,207,1.32f*line,103,sweep-12,10);
                        Arc(g,pen,Ice,230,1.45f*line,103,sweep,2);
                    }
                }
            } finally { g.Restore(saved); }
        }
    }
}
