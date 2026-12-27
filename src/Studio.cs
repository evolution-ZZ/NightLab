using System;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace NightLab {
    public sealed class Observatory : IDisposable {
        public static Stream Asset(string name) {return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
        public static string Text(string name){using(var rd=new StreamReader(Asset(name)))return rd.ReadToEnd().Trim();}
        Bitmap city,scene,deck;
        readonly Bitmap[] heads=new Bitmap[2],hands=new Bitmap[4],chairs=new Bitmap[2];
        readonly byte[] roles=new byte[6];
        readonly double[] visibility=new double[245];
        readonly Point[] bolt=new Point[16];
        int deckKey=-1;
        double weatherTime=double.NaN, rainPhase, wind;
        readonly int[,] rain = new int[245,5];
        readonly SolidBrush paint = new SolidBrush(Color.White);
        readonly Pen stroke = new Pen(Color.White);
        Graphics g;
        static Color C(int rgb) {return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
        void Rect(int rgb,int x,int y,int w,int h){paint.Color=C(rgb);g.FillRectangle(paint,x,y,w,h);}
        void R(int rgb,int a,int x,int y,int w,int h){paint.Color=Color.FromArgb(a,C(rgb));g.FillRectangle(paint,x,y,w,h);}
        void L(int c,int a,int x,int y,int xx,int yy){stroke.Color=Color.FromArgb(a,C(c));g.DrawLine(stroke,x,y,xx,yy);}
        public Observatory() {
            using(var s=Asset("city"))using(var img=new Bitmap(s)){
                city=new Bitmap(768,400,PixelFormat.Format32bppPArgb);
                using(var background=Graphics.FromImage(city))using(var line=new Pen(Color.FromArgb(14,8,20,58))){
                    background.DrawImageUnscaled(img,0,0);
                    for(int n=0;n<400;n+=3)background.DrawLine(line,0,n,767,n);
                }
            }
            scene=new Bitmap(768,400,PixelFormat.Format32bppPArgb);
            g=Graphics.FromImage(scene); g.SmoothingMode=SmoothingMode.None;
            g.InterpolationMode=InterpolationMode.Bilinear;
            deck=new Bitmap(768,100,PixelFormat.Format32bppPArgb);
            for(int i=0;i<2;i++){
                heads[i]=Sprite(i,-1);
                chairs[i]=Sprite(i,2);
                for(int j=0;j<2;j++)hands[2*i+j]=Sprite(i,j);
            }
            Random flash=new Random(402);
            bolt[0]=new Point(339,0);
            for(int i=1;i<bolt.Length;i++)
                bolt[i]=new Point(bolt[i-1].X+flash.Next(-26,17),bolt[i-1].Y+flash.Next(8,18));
            Random r=new Random(397);
            for(int j=0;j<rain.GetLength(0);j++){
                rain[j,0]=r.Next(890);rain[j,1]=r.Next(430); rain[j,2]=r.Next(50,160);
                rain[j,3]=r.Next(20,135);rain[j,4]=r.Next(99);
            }
        }
        public void Dispose(){
            g.Dispose();city.Dispose();scene.Dispose();deck.Dispose();stroke.Dispose();paint.Dispose();
            foreach(Bitmap b in heads)b.Dispose();
            foreach(Bitmap b in hands)b.Dispose();
            foreach(Bitmap b in chairs)b.Dispose();
        }
        // Rain and a completion pulse. All horizontal traffic lives in Flight.
        void Sky(double time,int count,double echo) {
            g.CompositingMode=CompositingMode.SourceCopy;
            g.DrawImageUnscaled(city,0,0);
            g.CompositingMode=CompositingMode.SourceOver;
            int drops=count<0?0:count==0?68:Math.Min(245,142+22*count);
            // Integrate speed rather than re-multiplying elapsed time by the new
            // speed. Shared drops retain their exact phase when a job starts/stops.
            bool reset=Double.IsNaN(weatherTime)||time<weatherTime;
            double dt=reset?0:time-weatherTime;
            double target=count>0?1.6:1;
            if(reset){wind=target;rainPhase=time;}
            double decay=Math.Exp(-dt/.48);
            rainPhase+=target*dt+(wind-target)*.48*(1-decay);
            wind=target+(wind-target)*decay;
            weatherTime=time;
            double fade=1-Math.Exp(-dt/.32);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int j=0;j<visibility.Length;j++){
                double goal=j<drops?1:0;
                double opacity=reset?goal:visibility[j]+(goal-visibility[j])*fade;
                visibility[j]=opacity;
                if(opacity<.008||count<0)continue;
                int s=rain[j,2], h=3+s/13;
                float d=(float)((rain[j,1]+rainPhase*(s+32))%430);
                float x=rain[j,0]-d*.25f,y=d-15;
                if(x < -4||x>768||y<0||y-h>=400)continue;
                int col=rain[j,4]>66?0xAE90FF:0x6CB6FF;
                int a=(int)(rain[j,3]*opacity+.5);
                stroke.Color=Color.FromArgb(a*4/5,C(col));
                g.DrawLine(stroke,x+h*.25f,y-h,x,y);
                stroke.Color=Color.FromArgb(a,C(0xA9FAFF));
                g.DrawLine(stroke,x,y,x-.25f,y+1);
            }
            g.SmoothingMode=SmoothingMode.None;
            if(echo>=0 && echo<2.1) {
                int a=(int)(165*Math.Sin(Math.PI*echo/2.1));
                for(int k=1;k<bolt.Length;k++){
                    Point p=bolt[k-1],q=bolt[k];
                    for(int d=-4;d<=4;d++)L(0x45E0FF,d==0?a:(a/5)/(1+Math.Abs(d)),p.X+d,p.Y,q.X+d,q.Y);
                }
            }
        }
        void Plant(int x,int y,bool mirror){
            for(int k=0;k<9;k++){
                int dx=(k-4)*(mirror?-1:1),end=y-40-Math.Abs(dx*3)+((k*5)%19);
                for(int l=y;l>end;l-=3){
                    float f=(float)(y-l)/(y-end);
                    int w=1+(int)(Math.Sin(f*Math.PI)*3);
                    int a=x+(int)(f*f*dx*6);
                    Rect((k%2==0)?0x093856:0x165071,a-w,l,w*2,3);
                    Rect((k%2==0)?0x1F7391:0x4187AA,a-w,l,1,3);
                }
            }
            Rect(0x341E5C,x-15,y,32,7); Rect(0x7E50B8,x-16,y,34,2);
            Rect(0x211740,x-11,y+7,24,14);Rect(0x4C356F,x-9,y+7,7,12);
        }
        void Station(int x,int i,int type){
            bool on=type>0,gpt=type==2;
            int key=on?(gpt?0xFFBF54:0x44E8FF):0x42517B;
            int body=on?(gpt?0x97402A:0x195E89):0x243353;
            int rim=on?(gpt?0xF48433:0x56BBD9):0x3E4970;
            int dark=0x080F27;

            int y=310+(i%2)*4;
            // Workbench, articulated monitor, separate console.
            if(on){R(key,11,x-51,y-6,102,60);R(key,16,x-47,y-3,95,52);}
            Rect(dark,x-17,y+39,9,18);Rect(0x343E6A,x-16,y+40,3,18);
            Rect(0x435284,x-42,y-2,63,43);Rect(dark,x-44,y,67,42);
            Rect(on?(gpt?0x331D36:0x10264A):0x101932,x-40,y+3,59,34);
            Rect(body,x-40,y+3,59,3);
            Rect(key,x-38,y+4,7,1); Rect(rim,x+12,y+4,3,1);
            if(on)Rect(0x3984AB,x-8,y+30,23,1);else Rect(0x2B3A5D,x-16,y+20,10,2);
            Rect(key,x+12,y+39,4,1);
            Rect(0x364369,x+26,y+10,20,34);Rect(dark,x+27,y+11,20,35);
            Rect(0x1A2B55,x+30,y+14,14,26);
            Rect(key,x+31,y+16,11,2);
            for(int k=0;k<5;k++)Rect(body,x+32,y+21+k*3,6+(k%3)*2,1);
            Rect(dark,x+34,y+44,5,10);
            Rect(0x3D4E87,x-50,361,101,5);Rect(body,x-49,361,84,2);Rect(0x13172E,x-47,366,96,27);
            Rect(0x060D20,x-43,368,84,25);Rect(0x364F88,x-45,369,3,24);
            // Mug, key lights, chair
            Rect(0x85498F,x-41,351,9,10);Rect(0xF583C4,x-41,351,9,2);
            Rect(0x9D6BAB,x-44,353,3,5);Rect(0x173259,x-21,357,40,4);

            if(!on){
                Rect(0x171C3C,x-10,366,32,23);Rect(0x334474,x-8,365,28,3);
                Rect(0x283760,x-12,369,3,15);Rect(0x283760,x+20,369,3,15);
                Rect(0x253054,x+3,386,5,11);return;
            }
        }
        // Each identity uses a separate head/torso, two hands and a foreground chair.
        // Leave a transparent gutter for fractional-pixel sampling.
        Bitmap Sprite(int id,int piece){
            bool gpt=id!=0;
            int key=gpt?0xFFBF54:0x44E8FF,body=gpt?0x97402A:0x195E89;
            int rim=gpt?0xF48433:0x56BBD9,dark=0x080F27;
            int cx=23,by=10;
            Bitmap image=new Bitmap(piece<0?46:piece==2?46:14,
                piece<0?58:piece==2?36:17,PixelFormat.Format32bppPArgb);
            Graphics back=g;
            using(var sprite=Graphics.FromImage(image)){
                g=sprite;
                try{
                    if(piece==2){
                        g.TranslateTransform(0,-364);
                        Rect(0x171C3C,cx-16,366,32,25);Rect(rim,cx-14,366,28,3);
                        Rect(0x263761,cx-18,370,36,14);Rect(0x161B3A,cx-13,370,26,17);
                        Rect(body,cx-11,373,22,3);Rect(0x3E507E,cx-2,387,5,10);
                        Rect(key,cx-3,374,7,1);
                    }else if(piece<0){
                        Rect(body,cx-14,by+24,30,22);
                        Rect(dark,cx-16,by-1,32,29);Rect(dark,cx-21,by+4,42,19);
                        Rect(rim,cx-15,by+1,30,24);Rect(rim,cx-18,by+5,36,16);
                        Rect(0x202851,cx-13,by+5,26,20);Rect(0x131E3F,cx-11,by+8,22,14);
                        Rect(key,cx-14,by+1,28,2);Rect(0xFEFEFC,cx-12,by+1,10,1);
                        Rect(0x475480,cx-13,by+9,26,5);
                        Rect(0x151D40,cx-6,by+8,12,7);Rect(key,cx-3,by+10,6,2);
                        for(int d=-1;d<=1;d+=2){
                            Rect(0x141B3C,cx+16*d-4,by+8,9,13);
                            Rect(body,cx+16*d-3,by+9,7,10);
                            Rect(key,cx+17*d-1,by+10,3,6);
                            if(gpt){
                                Rect(0xDA7139,cx+12*d-2,by-6,5,7);Rect(key,cx+12*d-1,by-7,3,3);
                            }
                        }
                        if(!gpt){Rect(0x8BD6F0,cx+9,by-5,2,6);Rect(key,cx+8,by-8,4,4);}
                    }else{
                        int side=piece==0?-1:1;
                        Rect(0x0B1732,2,2,10,13);
                        Rect(rim,3,2,8,4);
                        Rect(body,2-side,6,9,5);
                    }
                }finally{g=back;}
            }
            return image;
        }
        void Stamp(Bitmap sprite,float x,float y){
            g.DrawImage(sprite,new RectangleF(x,y,sprite.Width,sprite.Height));
        }
        // State is supplied by the task reader. The clock moves the pose, never
        // chooses one. Each screen reuses the same brush and a tiny pixel grid.
        void Animate(int x,int i,double t,string state){
            int id=roles[i]-1;
            bool gpt=id==1;
            int y=310+(i%2)*4,key=gpt?0xFFBF54:0x44E8FF;
            int motion=(int)(t*5+i*3)%6;
            float sway=(float)Math.Sin(t*2.6+i);
            float by=326+sway,cx=x+6,reach=18,left=31,right=31;
            int sx=x-37,sy=y+9;
            switch(state){
                case "thinking":
                    // Head cocked towards one raised hand; a three-dot thought.
                    cx+=2*sway;by-=2;right=16+sway;
                    for(int k=0;k<3;k++){
                        int hop=(int)(3*Math.Sin(t*4+i-k*1.5));
                        Rect(hop>0?0xFFFFFF:key,sx+2+8*k,sy+10-hop,5,5);
                    }
                    break;
                case "reading":
                    // Lean in and track the highlighted line, hands off the keys.
                    int row=(int)(t*2+i)%6;
                    by=324+row*.7f;cx-=2+sway;left=right=33;
                    R(key,65,sx-1,sy+4*row-1,23,4);
                    for(int k=0;k<6;k++)
                        Rect(k==row?0xFFFFFF:key,sx,sy+4*k,10+(k*7)%11,2);
                    break;
                case "writing":
                    // Alternating key strokes and a moving insertion cursor.
                    float tap=(float)(3*Math.Sin(t*14+i));
                    left-=tap;right+=tap;
                    for(int k=0;k<4;k++)Rect(k%2==0?key:0xCE92FF,sx+k%2*4,sy+k*4,9+(k*7)%10,2);
                    int typed=3+motion*3;
                    Rect(key,sx,sy+17,typed,2);Rect(0xFFFFFF,sx+typed+1,sy+16,2,5);
                    break;
                case "executing":
                    // Tend the auxiliary console while the terminal pulses.
                    cx+=2;right=24+3*sway;reach=21;
                    for(int k=0;k<7;k++){
                        int h=3+(int)(8*(1+Math.Sin(t*4+i-k*.9)));
                        Rect(k<4?key:0xCE92FF,sx+k*4,sy+22-h,3,h);
                    }
                    Rect(key,x+32,y+21+motion*3,10,2);
                    break;
                case "waiting":
                    // Raise a hand. Shape, not just hue, distinguishes attention.
                    by-=1;right=8+2*sway;reach=22;
                    const int amber=0xFFBE56;
                    Rect(amber,sx+6,sy+1,12,4);Rect(amber,sx+3,sy+4,4,5);
                    Rect(amber,sx+15,sy+4,5,6);Rect(amber,sx+10,sy+9,8,4);
                    Rect(amber,sx+10,sy+12,4,3);Rect(amber,sx+10,sy+18,4,4);
                    break;
                case "failed":
                    by+=4;cx+=sway*2;left=right=29;
                    Rect(0xFF657D,sx+10,sy+1,5,13);Rect(0xFF657D,sx+10,sy+17,5,5);
                    break;
                case "completed":
                    by-=3;left=right=16+sway*3;reach=22;
                    for(int k=0;k<10;k++)
                        Rect(0x5EFAC7,sx+2*k,sy+10+(k<3?k:6-k)*2,4,5);
                    break;
                case "ended":
                case "stopped":
                    by=329;left=right=31;
                    Rect(0xABB9D9,sx+5,sy+3,5,17);Rect(0xABB9D9,sx+14,sy+3,5,17);
                    break;
                default:
                    // Generic activity, including GPT signals without tool detail.
                    for(int k=0;k<6;k++) {
                        int start=x-37+(k%3)*3,end=3+((i*11+k*7+motion*3)%12);
                        Rect(k%2==0?key:gpt?0xFF8769:0xAB8DFF,start,y+9+k*4,end,2);
                        Rect(k%2==1?0x52ABC3:0x4391E0,start+end+2,y+9+k*4,4+k%3,2);
                    }
                    for(int k=0;k<7;k++){
                        int bar=2+(int)((Math.Sin(t*2.8-k*.7+i)+1)*7);
                        Rect(k<4?key:0xCE92FF,x-8+k*3,y+29-bar,2,bar);
                    }
                    for(int k=0;k<5;k++)if((k+motion)%3==1)Rect(0xFF619E,x+32,y+21+k*3,6+(k%3)*2,1);
                    Rect(key,x-17+motion*3,358,5,1);
                    by=326+(float)(Math.Sin(t*3.4+i)*1.6);
                    cx=x+6+(float)(Math.Sin(t*1.3+i)*1.8);
                    for(int arm=0;arm<2;arm++){
                        int d=arm==0?-1:1;
                        float lift=(float)(Math.Sin(t*10+d*1.8+i)*2);
                        if(arm==0)left+=lift;else right+=lift;
                    }
                    break;
            }
            Stamp(heads[id],cx-23,by-10);
            Stamp(hands[2*id],cx-reach-6,by+left-2);
            Stamp(hands[2*id+1],cx+reach-6,by+right-2);
            Stamp(chairs[id],cx-23,364);
        }
        void RebuildDeck(){
            Graphics back=g;
            using(var desk=Graphics.FromImage(deck)){
                g=desk;
                try{
                    g.Clear(Color.Transparent);g.TranslateTransform(0,-300);
                    R(0x050D21,110,0,303,768,87);
                    Rect(0x0B1331,0,301,768,4);Rect(0x1E3962,0,301,768,1);
                    Rect(0x111B21,0,356,768,44);Rect(0x3A2466,0,355,768,2);
                    Rect(0x534479,0,360,768,2);
                    for(int i=0;i<6;i++)Station(104+112*i,i,roles[i]);
                    Plant(24,353,false);Plant(742,353,true);
                    Rect(0x111B21,0,394,768,6);Rect(0x142043,0,393,768,2);
                }finally{g=back;}
            }
        }
        public Bitmap Draw(double t,Job[] seats,double echo,bool room){
            int total=seats==null?-1:0, key=0;
            for(int i=0;i<6;i++){
                Job job=seats==null||i>=seats.Length?null:seats[i];
                if(job!=null)total++;
                roles[i]=(byte)(job==null?0:job.Gpt?2:1);
                key=key*3+roles[i];
            }
            Sky(t,total,echo);
            if(!room)return scene;
            if(key!=deckKey){RebuildDeck();deckKey=key;}
            g.DrawImageUnscaled(deck,0,300);
            if(total>0){
                g.PixelOffsetMode=PixelOffsetMode.Half;
                for(int i=0;i<6;i++)if(roles[i]!=0)Animate(104+112*i,i,t,seats[i].State);
                g.PixelOffsetMode=PixelOffsetMode.Default;
                Rect(0x111B21,0,394,768,6);Rect(0x142043,0,393,768,2);
            }
            return scene;
        }
    }
}
