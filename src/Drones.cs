using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace NightLab {
    internal static class Drones {
        static readonly Color Hull = Color.FromArgb(16,19,49);
        static readonly Color Rim = Color.FromArgb(119,105,193);
        static readonly Color Armor = Color.FromArgb(61,54,122);
        static readonly Color Chrome = Color.FromArgb(209,210,255);
        static readonly Color Lens = Color.FromArgb(101,242,255);
        static readonly Color Plasma = Color.FromArgb(168,78,255);
        static readonly Color Flare = Color.FromArgb(255,84,196);
        static readonly Color Sleep = Color.FromArgb(100,112,154);

        static void Tile(Graphics g,SolidBrush b,Color color,int x,int y,int w,int h) {
            b.Color=color;
            g.FillRectangle(b,x,y,w,h);
        }
        static void Glow(Graphics g,SolidBrush b,Color color,float x,float y,
                         float w,float h,int strength) {
            for(int i=3;i>0;i--) {
                float rx=w*i/3f,ry=h*i/3f;
                b.Color=Color.FromArgb(strength/i,color);
                g.FillEllipse(b,x-rx,y-ry,rx*2,ry*2);
            }
        }

        // Tile coordinates on a 36 x 22 grid, with a mirrored engine pod on each wing.
        static void Engine(Graphics g,SolidBrush b,bool fly,bool hover,double t,int side) {
            int x=side==0?2:26;
            int arm=side==0?8:20;
            int fin=side==0?3:31;
            int tip=side==0?2:32;
            Color flash=fly||hover?Flare:Sleep;
            Color edge=hover?Chrome:Rim;
            Tile(g,b,Hull,arm,7,8,5);
            Tile(g,b,Armor,arm,8,8,3);
            Tile(g,b,edge,arm,8,8,1);
            Tile(g,b,flash,arm+2,10,4,1);
            Tile(g,b,Hull,fin-1,3,4,4);
            Tile(g,b,Rim,fin,3,2,3);
            Tile(g,b,flash,tip,2,2,1);
            Tile(g,b,Hull,x,5,8,8);
            Tile(g,b,Hull,x-1,7,10,4);
            Tile(g,b,Hull,x+1,13,6,1);
            Tile(g,b,Armor,x,7,8,4);
            Tile(g,b,edge,x+1,6,6,1);
            Tile(g,b,Chrome,x+1,6,3,1);
            Tile(g,b,Rim,x,7,1,3);
            Tile(g,b,Rim,x+7,7,1,3);
            Tile(g,b,Hull,x+1,8,6,2);
            Tile(g,b,flash,x+2,8,4,1);
            Tile(g,b,Armor,x+1,11,6,1);
            Tile(g,b,edge,x+2,12,4,1);
            if(fly) {
                float pulse=(float)(.5+.5*Math.Sin(9*t+.96*side));
                int plume=3+(int)(pulse*2.85);
                Glow(g,b,Plasma,x+4,15,5,5,60+(int)(pulse*46));
                Tile(g,b,Color.FromArgb(145,Plasma),x+1,14,6,2);
                Tile(g,b,Color.FromArgb(209,Plasma),x+2,14,4,plume-1);
                Tile(g,b,Flare,x+3,14,2,plume);
                Tile(g,b,Chrome,x+2,14,4,1);
                Tile(g,b,Color.FromArgb(238,230,193,255),x+3,15,2,1);
                if (pulse>.47f) Tile(g,b,Color.FromArgb(180,Plasma),x+3,15+plume,2,1);
            } else {
                Tile(g,b,Sleep,x+2,13,4,1);
            }
        }

        public static void Draw(Graphics g,Rectangle bounds,double t,int count,bool hover) {
            if (bounds.Width<4 || bounds.Height<4) return;
            bool fly=count>0;
            float s=Math.Min(bounds.Width/36f,bounds.Height/22f);
            float lift=fly?(float)(.72*Math.Sin(t*2.8)+.18*Math.Sin(t*5.6)):0f;
            float pulse=fly?(float)(.5+.5*Math.Sin(t*3.9)):0f;
            GraphicsState state=g.Save();
            try {
                g.SetClip(bounds,CombineMode.Intersect);
                g.TranslateTransform(bounds.Left+bounds.Width*.5f-18*s,
                                     bounds.Top+bounds.Height*.5f-(11-lift)*s);
                g.ScaleTransform(s,s);
                g.SmoothingMode=SmoothingMode.None;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                using(var b=new SolidBrush(Hull)) {
                    if(fly||hover) {
                        Glow(g,b,Plasma,18,9,16,8,hover?66:28);
                        Glow(g,b,Flare,4,5,4,4,hover?93:46);
                        Glow(g,b,Flare,32,5,4,4,hover?93:46);
                    }
                    Engine(g,b,fly,hover,t,0);
                    Engine(g,b,fly,hover,t,1);
                    // Twin aerials, plating, vented cheeks and the central gimbal.
                    Tile(g,b,Hull,14,3,2,4);
                    Tile(g,b,Hull,20,3,2,4);
                    Tile(g,b,fly?Flare:Sleep,14,2,2,1);
                    Tile(g,b,fly?Flare:Sleep,20,2,2,1);
                    Tile(g,b,Hull,13,5,10,10);
                    Tile(g,b,Hull,11,7,14,6);
                    Tile(g,b,Hull,15,14,6,3);
                    Tile(g,b,Armor,13,7,10,7);
                    Tile(g,b,Rim,14,6,8,2);
                    Tile(g,b,Chrome,15,6,6,1);
                    Tile(g,b,hover?Chrome:Rim,12,8,12,1);
                    Tile(g,b,Rim,12,9,1,3);
                    Tile(g,b,Rim,23,9,1,3);
                    Tile(g,b,Hull,14,9,8,4);
                    Tile(g,b,Hull,16,8,4,6);
                    Tile(g,b,fly?Plasma:Sleep,15,10,6,2);
                    Tile(g,b,fly?Lens:hover?Chrome:Sleep,16,9,4,4);
                    Tile(g,b,fly?Chrome:Armor,17,10,2,2);
                    Tile(g,b,Rim,15,14,6,1);
                    Tile(g,b,fly?Flare:Sleep,17,15,2,1);
                    if(fly)Glow(g,b,Lens,18,11,5,4,32+(int)(pulse*48));
                    if(hover) {
                        Tile(g,b,Chrome,0,3,1,3);
                        Tile(g,b,Chrome,35,3,1,3);
                        Tile(g,b,Chrome,0,3,2,1);
                        Tile(g,b,Chrome,34,3,2,1);
                    }
                }
            } finally {g.Restore(state);}
        }

        static readonly Color Moss = Color.FromArgb(5,31,42);
        static readonly Color Jade = Color.FromArgb(8,98,90);
        static readonly Color Mint = Color.FromArgb(49,255,164);
        static readonly Color Frost = Color.FromArgb(198,255,225);
        static readonly Color Teal = Color.FromArgb(26,184,147);

        // Swept manta wings. Paired tiles keep the silhouette symmetric at either size.
        static void Wings(Graphics g,SolidBrush b,Color ink,int x,int y,int w,int h) {
            Tile(g,b,ink,x,y,w,h);
            Tile(g,b,ink,36-x-w,y,w,h);
        }
        static void LensDisc(Graphics g,SolidBrush b,Color ink,int radius) {
            b.Color=ink;
            g.FillEllipse(b,18-radius,11-radius,radius*2,radius*2);
        }
        public static void DrawMint(Graphics g,Rectangle bounds,double t,bool hover) {
            if(bounds.Width<4||bounds.Height<4)return;
            float scale=Math.Min(bounds.Width/36f,bounds.Height/22f);
            float lift=(float)(.73*Math.Sin(2.64*t+.5));
            float pulse=(float)(.5+.5*Math.Sin(4.2*t));
            GraphicsState state=g.Save();
            try {
                g.SetClip(bounds,CombineMode.Intersect);
                g.TranslateTransform(bounds.Left+bounds.Width*.5f-18*scale,
                                     bounds.Top+bounds.Height*.5f-(11-lift)*scale);
                g.ScaleTransform(scale,scale);
                g.SmoothingMode=SmoothingMode.None;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                using(var b=new SolidBrush(Moss)) {
                    Glow(g,b,Mint,18,10,17,9,hover?60:25);
                    for(int i=0;i<2;i++) {
                        int x=i==0?8:28;
                        int jet=3+(int)(1.48+1.48*Math.Sin(t*10+i*1.6));
                        Glow(g,b,Mint,x,14,5,6,hover?105:65);
                        Tile(g,b,Color.FromArgb(170,Teal),x-2,13,4,jet);
                        Tile(g,b,Mint,x-1,13,2,jet+1);
                        Tile(g,b,Frost,x-1,13,2,2);
                    }
                    // High tips, full length leading edge, inset turbine ports.
                    Wings(g,b,Moss,0,2,4,5);
                    Wings(g,b,Moss,2,5,6,5);
                    Wings(g,b,Moss,5,7,9,6);
                    Wings(g,b,Moss,6,12,4,2);
                    Wings(g,b,Jade,1,4,2,3);
                    Wings(g,b,Jade,3,6,4,3);
                    Wings(g,b,Jade,6,8,7,4);
                    Wings(g,b,hover?Frost:Mint,0,2,2,2);
                    Wings(g,b,Mint,2,4,2,2);
                    Wings(g,b,Mint,4,6,4,2);
                    Wings(g,b,Frost,7,7,6,1);
                    Wings(g,b,Teal,4,9,2,1);
                    Wings(g,b,Moss,6,9,5,2);
                    Wings(g,b,Mint,7,9,3,1);
                    Wings(g,b,Teal,6,12,4,1);
                    Wings(g,b,Frost,7,13,2,1);
                    // Large round optical turret with a broken outer ring.
                    LensDisc(g,b,Moss,8);
                    LensDisc(g,b,hover?Frost:Mint,7);
                    LensDisc(g,b,Jade,6);
                    LensDisc(g,b,Moss,5);
                    Wings(g,b,Moss,10,10,3,2);
                    Wings(g,b,Mint,10,10,2,1);
                    Tile(g,b,Frost,16,4,4,1);
                    Tile(g,b,Jade,16,16,4,2);
                    LensDisc(g,b,Teal,4);
                    LensDisc(g,b,Mint,3);
                    Tile(g,b,Moss,17,9,2,4);
                    Tile(g,b,Frost,15,9,2,2);
                    Glow(g,b,Mint,18,11,5,5,22+(int)(pulse*36));
                    Tile(g,b,Frost,17,16,2,1);
                }
            } finally {g.Restore(state);}
        }
    }
}
