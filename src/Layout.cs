using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace NightLab {
    sealed partial class Lab {
        const int Deep=0x080F20,Panel=0x0D152A,Edge=0x253955,Ink=0xE1EBFF,Muted=0x9DB4CF,Dim=0x8196B4;
        const int Jade=Ice, Blue=Violet, Sand=Pink, Soft=0x101E35;
        int w,h,top,main,height,foot,rail;
        int diskSlots=2,diskStart;
        bool stacked;
        const int DiskHit=100,DownloadColor=0x61F2BD,UploadColor=0x67AAFF;
        float scale=1;
        readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
        readonly Dictionary<int,Rectangle> hot=new Dictionary<int,Rectangle>();
        static Color C(int v){return Color.FromArgb(255,v>>16&255,v>>8&255,v&255);}
        Font Face(int sz,bool mono,bool bold){
            int k=sz*4+(mono?2:0)+(bold?1:0);Font f;
            if(!fonts.TryGetValue(k,out f)){
                f=new Font(mono?"Consolas":"Microsoft YaHei UI",sz,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);fonts.Add(k,f);
            } return f;
        }
        void TextAt(Graphics g,string s,int x,int y,int width,int size,int color,bool mono=false,bool bold=false,int align=0){
            if(width<2||string.IsNullOrEmpty(s))return;
            using(var b=new SolidBrush(C(color)))using(var fmt=new StringFormat(StringFormat.GenericTypographic)){
                fmt.FormatFlags=StringFormatFlags.NoWrap;
                fmt.Trimming=StringTrimming.EllipsisCharacter;
                fmt.Alignment=align==2?StringAlignment.Far:align==1?StringAlignment.Center:StringAlignment.Near;
                fmt.LineAlignment=StringAlignment.Center;
                g.DrawString(s,Face(size,mono,bold),b,new RectangleF(x,y-size,width,2*size),fmt);
            }
        }
        static void Box(Graphics g,int c,int x,int y,int ww,int hh){using(var b=new SolidBrush(C(c)))g.FillRectangle(b,x,y,ww,hh);}
        static void Dot(Graphics g,int c,int x,int y,int d){using(var b=new SolidBrush(C(c)))g.FillEllipse(b,x,y,d,d);}
        static void Line(Graphics g,int c,float l,int x,int y,int x2,int y2){using(var p=new Pen(C(c),l))g.DrawLine(p,x,y,x2,y2);}
        static void Round(Graphics g,int c,int x,int y,int width,int ht,int r,int alpha=255){
            if(width<1||ht<1)return;
            using(GraphicsPath gp=new GraphicsPath())using(Brush b=new SolidBrush(Color.FromArgb(alpha,C(c)))){
                int d=Math.Min(Math.Min(width,ht),2*r); gp.AddArc(x,y,d,d,180,90);gp.AddArc(x+width-d,y,d,d,270,90);
                gp.AddArc(x+width-d,y+ht-d,d,d,0,90);gp.AddArc(x,y+ht-d,d,d,90,90);gp.CloseFigure();g.FillPath(b,gp);
            }
        }
        void LayoutView(int width,int total,float density){
            scale=density*Math.Max(1f,Math.Min(width/(1630f*density),total/(920f*density)));
            w=(int)Math.Ceiling(width/scale);h=(int)Math.Ceiling(total/scale);
            bool compact=w<900;
            top=compact?48:56;
            if(stats.Disks.Length>0)diskSlots=Math.Min(stats.Disks.Length,Math.Max(2,w/164-4));
            else diskSlots=1;
            if(diskStart>=stats.Disks.Length||stats.Disks.Length<=diskSlots)diskStart=0;
            stacked=w<(4+diskSlots)*160;
            foot=stacked?202:Math.Max(128,Math.Min(186,(int)(h*.213)));
            height=h-top-foot;
            rail=(w>=1110&&height>=401||w>=965&&height>=438&&w>height*2.13)?Math.Min(352,Math.Max(266,(int)(w*.221))):0;
            main=w-rail;
            hot.Clear();
            if(hub>0)return;
            // Leave the top-right corner free for the desktop performance overlay in borderless mode.
            int x=w-14-(fullscreen&&w>=1200?Math.Min(w-982,(int)Math.Ceiling(455/scale)):0);
            int[] widths={0,107,90,compact?62:88,39};
            for(int i=4;i>=1;i--){
                if(i==2&&(w<720||Pages>1&&w<800))continue;
                x-=widths[i];hot[i]=new Rectangle(x,top/2-16,widths[i],32);x-=8;
            }
            if(Pages>1)hot[5]=new Rectangle(Math.Min(x-82,302+(w>=1020?166:0)),top/2-16,82,32);
            for(int n=0;n<6;n++)if(seats[n]!=null){
                if(!panorama&&!Logbook.Finished(seats[n])){
                    int center=main*(104+n*112)/768,wide=main*110/768;
                    hot[10+n]=new Rectangle(center-wide/2,top+height*3/4-TagHeight()-6,wide,height/4+TagHeight()+6);
                }
                if(rail>0&&!Logbook.Finished(seats[n]))hot[20+n]=new Rectangle(main+10,top+44+n*RowHeight(),rail-20,RowHeight()-2);
            }
            hot[6]=new Rectangle(0,top,main,height);
            hot[96]=new Rectangle((w>=1020?166:0)+102,5,178,top-10);
            if(!panorama)DockLayout();
            if(rail==0)hot[95]=new Rectangle(28,top+24,Math.Min(main-58,452),34);
            else hot[95]=new Rectangle(main+10,top+44+6*RowHeight()+7,rail-20,32+4*GroupHeight());
            for(int j=0;j<3;j++)hot[90+j]=Tile(j);
            for(int j=0;j<diskSlots;j++)hot[DiskHit+j]=Tile(3+j);
            hot[94]=Tile(3+diskSlots);
        }
        Rectangle Tile(int i){
            bool bottom=stacked&&i>=3;
            int cols=stacked?(bottom?diskSlots+1:3):4+diskSlots,n=bottom?i-3:i;
            int ww=w/cols,hh=stacked?foot/2:foot;
            return new Rectangle(n*ww,h-foot+(bottom?hh:0),n==cols-1?w-n*ww:ww,hh);
        }
        DiskSample VisibleDisk(int slot){
            return stats.Disks.Length==0?null:stats.Disks[(diskStart+slot)%stats.Disks.Length];
        }
        int TagHeight(){return height<370?28:height<500?41:48;}
        int RowHeight(){return Math.Min(54,Math.Max(36,(height-248)/6));}
        int GroupHeight(){return height>=512?26:height>=435?24:21;}
        Job GetJob(int id){return id>=10&&id<=15?seats[id-10]:id>=20&&id<=25?seats[id-20]:null;}
        int Hit(Point p){
            int x=(int)(p.X/scale),y=(int)(p.Y/scale);
            foreach(var kv in hot)if(kv.Key!=6&&kv.Value.Contains(x,y))return kv.Key;
            return hot.ContainsKey(6)&&hot[6].Contains(x,y)?6:-1;
        }
        string JobName(Job j,int idx){
            if(privateMode)return "主任务 "+(page*6+idx+1).ToString("00");
            return j.Title;
        }
        string Caption(Job j,int idx){
            ProcInfo proc=Linked(j);
            if(proc!=null)return proc.Name;
            return JobName(j,idx);
        }
        string Hint(int id){
            if(id>=DiskHit&&id<DiskHit+diskSlots){
                var d=VisibleDisk(id-DiskHit);
                if(d==null)return "正在等待物理磁盘性能计数器";
                return "物理磁盘 "+d.Index+"   "+d.Volumes+"\n曲线为该磁盘的活动时间占比，范围 0–100%。读写速率按整块磁盘统计。"+
                    (stats.Disks.Length>diskSlots?"\n单击切换其余物理磁盘":"");
            }
            Job j=GetJob(id);
            if(j!=null){
                if(privateMode)return "已隐藏名称";
                var p=Linked(j);
                return Kind(j)+" · "+j.Title+"\n"+PhaseText(j)+UsageTip(j)+(j.Gpt?(j.FromSidebar?"\n侧栏正在处理":"\n本机同步")+" · ~ 为观测时长":"")+
                    (p==null?"\n单击手动关联 Windows 进程":"\n"+p.ToString()+"\n单击更改或解除关联");
            }
            switch(id){
                case 1:return "通知中心 N   ·   进程观察 P   ·   时间轴 T   ·   用量 U\n"+book.Waiting.Count+" 个待处理，"+book.Unread+" 条未读。右上角菜单可复制主题码。";
                case 2:return "仅切换场景动画，系统数据继续刷新";
                case 3:return "F11 切换全屏，Esc 返回";
                case 4:return "更多设置";
                case 5:return "下一组工位，亦可按左右方向键";
                case 6:return "单击切换工位和纯夜景";
                case 7:return DockHint();
                case 8:return MintHint();
                case 90:return "CPU 整机忙碌时间占比，最近两分钟";
                case 91:return "NVIDIA 首张显卡的核心利用率，不代表显存占用";
                case 92:return "本机物理内存，已用 / 总量";
                case 94:return "已连接的物理网卡合计。绿线为下载，蓝线为上传，两条线共用速率刻度。";
                case 95:return DetailTip();
                case 96:return "青蓝 · Codex 主对话\n金橙 · GPT，合并 Chat 和 Work\n"+
                    (pulse!=null&&pulse.SidebarOk?"侧栏已连接 · GPT 运行标记 "+pulse.SidebarCount+(pulse.Unmatched>0?" · 待核对 "+pulse.Unmatched:""):"侧栏暂不可读，使用本机同步信号")+
                    "\n未检出时仍可能有任务在运行。";
                default:return "";
            }
        }
        void Header(Graphics g){
            Box(g,Deep,0,0,w,top);
            int y=top/2, left=w>=1020?166:0;
            if(left>0){Logo(g,18,y);Line(g,Edge,1,166,y-13,166,y+13);}
            var shift=g.Save(); g.TranslateTransform(left,0);
            int c=pulse==null?Muted:pulse.Total>0?Jade:Blue;
            bool finish=Now-echo<4 && !paused&&pulse!=null&&pulse.Total==0;
            int pulseRad=(int)(4+Math.Sin(Now*3)*2);
            using(var pen=new Pen(Fade(c,85),1))g.DrawEllipse(pen,17-pulseRad,y-4-pulseRad,8+pulseRad*2,8+pulseRad*2);
            Dot(g,c,17,y-4,8);
            string status=pulse==null?(latestFailed?"待连接":"连接中"):finish?"已完成":pulse.Total>0?"运行中":"待机";
            TextAt(g,status,34,y,54,14,c,false,true);
            Line(g,Edge,1,94,y-9,94,y+9);
            TextAt(g,"Codex",109,y+1,52,16,Ice,true,true);
            TextAt(g,pulse==null||!pulse.CodexOk?"–":pulse.Main.ToString("00"),162,y+1,37,19,Ice,true,true);
            TextAt(g,"GPT",205,y+1,36,16,Amber,true,true);
            if(pulse!=null&&pulse.SidebarOk)Dot(g,Mint,195,y-2,5);
            if(pulse!=null&&(pulse.CatalogOk||pulse.SidebarOk)&&pulse.Gpt==0)
                TextAt(g,"未检出",240,y,43,12,0xE0B886);
            else TextAt(g,pulse==null||(!pulse.CatalogOk&&!pulse.SidebarOk)?"–":pulse.Gpt.ToString("00"),240,y+1,38,19,Amber,true,true);
            int room=hot[1].X-left;
            int start=Pages>1?407:307;
            if(room>start+193){
                string last=pulse==null||pulse.Last==0?"—":DateTimeOffset.FromUnixTimeSeconds(pulse.Last).LocalDateTime.ToString("HH:mm:ss");
                TextAt(g,"Codex 最近完成",start,y,102,13,Muted);
                TextAt(g,last,start+105,y+1,84,15,Ink,true);
            }
            if(room>start+365&&wings!=null){
                bool reading=pulse!=null&&pulse.SidebarOk;
                TextAt(g,reading?"GPT 侧栏已连接":"GPT 本机同步",start+207,y,154,13,reading?Mint:Dim);
            }
            g.Restore(shift);
            for(int i=1;i<=5;i++){
                Rectangle b;if(!hot.TryGetValue(i,out b))continue;
                int bg=hover==i?0x243D60:i==1?0x102D42:Soft;
                TechBox(g,b.X,b.Y,b.Width,b.Height,bg,hover==i?Ice:i==1?0x28708C:0x2B4468,6);
                if(i==4){
                    for(int z=0;z<3;z++)Dot(g,Ink,b.X+10+8*z,y-2,4);
                }else{
                    string s=i==1?(time.Elapsed.TotalSeconds<toastUntil?copyNote:book.Waiting.Count>0?(book.Unread>0?"待办 "+book.Waiting.Count+" · 新 "+book.Unread:"待处理  "+book.Waiting.Count):book.Unread>0?"通知  "+book.Unread:"通知中心  N"):i==2?(paused?"继续动效":"暂停动效"):i==3?(fullscreen?"退出全屏":w>=900?"全屏  F11":"全屏"):(page+1)+" / "+Pages+"  ›";
                    TextAt(g,s,b.X,y,b.Width,13,i==1?(book.Waiting.Count>0?Amber:Jade):Ink,false,i==1,1);
                }
            }
            Line(g,0x334F7C,1,0,top-1,w,top-1);
            LitLine(g,Ice,1,0,top-1,main/5,top-1);
            LitLine(g,Pink,1,main-88,top-1,main,top-1);
        }
        Bitmap nameplates;
        bool updateNames=true;
        void PaintNames(Graphics g){
            int y=(int)Math.Floor((top+height*300/400-TagHeight()-13)*scale);
            int width=(int)Math.Ceiling(main*scale),hh=(int)Math.Ceiling((TagHeight()+26)*scale);
            if(nameplates==null||nameplates.Width!=width||nameplates.Height!=hh){
                if(nameplates!=null)nameplates.Dispose();
                nameplates=new Bitmap(width,hh,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                updateNames=true;
            }
            if(updateNames){
                using(var labels=Graphics.FromImage(nameplates)){
                    labels.Clear(Color.Transparent);
                    labels.SmoothingMode=SmoothingMode.AntiAlias;
                    labels.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    labels.TranslateTransform(0,-y);labels.ScaleTransform(scale,scale);
                    DrawNames(labels);
                }
                updateNames=false;
            }
            var state=g.Save();g.ResetTransform();g.DrawImageUnscaled(nameplates,0,y);g.Restore(state);
        }
        void City(Graphics g,bool buffered=false){
            double t=Now;
            var b=art.Draw(t,seats,paused?-1:t-echo,!panorama);
            if(!buffered||main<768||!Blit(g,b)){
                g.InterpolationMode=main>=768?InterpolationMode.NearestNeighbor:InterpolationMode.Bilinear;
                g.CompositingMode=CompositingMode.SourceCopy;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(b,new Rectangle(0,top,main,height),0,0,768,400,GraphicsUnit.Pixel);
                g.CompositingMode=CompositingMode.SourceOver;
                g.PixelOffsetMode=PixelOffsetMode.Default;
            }
            Overlay(g,t);
            Fly(g,t);
            if(rail==0)MiniLoad(g);
            if(panorama)return;
            DrawMintDock(g,t);
            DrawDock(g,t);
            if(buffered)PaintNames(g);else DrawNames(g);
        }
        void DrawNames(Graphics g){
            int th=TagHeight(),tw=(int)(main*106f/768),y=top+height*300/400-th-5;
            for(int i=0;i<6;i++){
                Job job=seats[i];
                int center=main*(104+i*112)/768,x=center-tw/2;
                bool over=hover==10+i||hover==20+i;
                int color=job==null?Dim:job.Gpt?Amber:Ice;
                if(job==null){
                    if(main>=815){
                        TechBox(g,center-34,y+(th-24)/2,68,24,0x0A1529,0x425178,5,215);
                        TextAt(g,(page*6+i+1).ToString("00")+"  空闲",center-33,y+th/2,66,11,Muted,false,false,1);
                    }
                    continue;
                }
                TechBox(g,x,y,tw,th,over?0x1B3651:0x081329,color,7,243);
                LitLine(g,color,2,x+8,y,x+tw/3,y);
                Line(g,color,2,x+tw-21,y+th,x+tw-7,y+th);
                int txt=tw>=187?15:tw>=118?13:12;
                int labelw=tw>133?30:12;
                if(labelw==30)TextAt(g,(page*6+i+1).ToString("00"),x+7,y+th/2+1,20,13,color,true,true,1);
                else Dot(g,color,x+5,y+th/2-2,5);
                int tx=x+labelw+1,room=tw-labelw-6;
                string cap=Caption(job,i);
                bool split=th>=40;
                if(split){
                    TextAt(g,cap,tx,y+th/2-9,room,txt,Ink,false,true);
                    TextAt(g,PhaseText(job),tx,y+th/2+9,room,11,PhaseColor(Logbook.Phase(job),color),false,true);
                }else if(tw<118){
                    TextAt(g,cap,tx,y+th/2,room,txt,Ink,false,true);
                    Dot(g,PhaseColor(Logbook.Phase(job),color),x+tw-10,y+4,5);
                }else{
                    TextAt(g,cap,tx,y+th/2,room-45,txt,Ink,false,true);
                    TextAt(g,PhaseText(job),tx+room-44,y+th/2,44,11,PhaseColor(Logbook.Phase(job),color),false,true,2);
                }
                LitLine(g,color,1,center,y+th,center,y+th+6); Dot(g,color,center-2,y+th+5,4);
            }
        }
        static string Duration(Job j){
            long sec=Math.Max(0,DateTimeOffset.Now.ToUnixTimeSeconds()-j.Start);
            return sec>=3600?sec/3600+"h "+sec%3600/60+"m":(sec/60).ToString("00")+":"+(sec%60).ToString("00");
        }
        void Side(Graphics g){
            if(rail==0)return;
            int x=main+18,area=rail-36;
            Box(g,Panel,main,top,rail,height);
            Line(g,Edge,1,main,top,main,top+height);
            Slashes(g,x,top+17,3,Ice,11);TextAt(g,"工位任务",x+28,top+23,120,15,Ink,false,true);
            TextAt(g,privateMode?"已隐藏名称":"点击关联进程",x+area-110,top+23,110,12,Muted,false,false,2);
            int rh=RowHeight();
            for(int i=0;i<6;i++){
                int id=page*6+i+1,y=top+44+rh*i,mid=y+rh/2;
                Job j=seats[i];
                bool over=j!=null&&(hover==10+i||hover==20+i);
                int col=j==null?Dim:j.Gpt?Amber:Ice;
                if(over)Round(g,0x152947,x-7,y,area+14,rh-1,6);
                TechBox(g,x,mid-13,28,26,j==null?0x142039:j.Gpt?0x352338:0x0B293D,j==null?0x263856:j.Gpt?0xAD6A32:0x24677C,5);
                if(j!=null)Line(g,col,1,x+5,mid-13,x+15,mid-13);
                TextAt(g,id.ToString("00"),x,mid+1,28,13,col,true,true,1);
                if(j==null){
                    TextAt(g,"空闲",x+40,mid,76,13,Dim);
                    continue;
                }
                var proc=Linked(j);
                TextAt(g,JobName(j,i),x+39,mid-9,area-39,rh>45?14:13,Ink,false,true);
                string detail=Kind(j)+" · "+PhaseText(j);
                if(proc!=null)detail=(j.Gpt?"GPT":"Codex")+" · "+proc.Name+" · "+proc.Id;
                TextAt(g,detail,x+39,mid+10,area-111,12,PhaseColor(Logbook.Phase(j),col));
                TextAt(g,Logbook.Finished(j)?"":(j.Gpt?"~":"")+Duration(j),x+area-68,mid+10,68,13,Muted,true,false,2);
            }
            int sy=top+44+rh*6+9;
            Workload(g,x,sy,area,GroupHeight());
            sy+=37+4*GroupHeight();
            if(top+height-sy<67)return;
            Line(g,Edge,1,x,sy,x+area,sy);
            Slashes(g,x,sy+18,3,Pink,11);TextAt(g,"进程内存",x+28,sy+24,100,14,Ink,false,true);
            TextAt(g,"工作集",x+area-72,sy+24,72,12,Muted,false,false,2);
            int lines=Math.Min(processes.Count,(height+top-sy-40)/28);
            for(int r=0;r<lines;r++){
                var p=processes[r];int y=sy+52+r*28;
                int len=(int)((area-125)*p.MiB/Math.Max(1,processes[0].MiB));
                Line(g,0x1D3051,2,x,y+11,x+area-124,y+11);
                Line(g,r==0?0xBE538E:0x5555A2,2,x,y+11,x+len,y+11);
                TextAt(g,privateMode?"进程 "+(r+1):p.Name,x,y,area-115,13,Ink);
                if(!privateMode)TextAt(g,p.Id.ToString(),x+area-116,y,43,12,Dim,true,false,2);
                TextAt(g,p.MiB>=1024?(p.MiB/1024).ToString("0.0")+" GiB":p.MiB.ToString("0")+" MiB",x+area-70,y,70,13,Muted,true,false,2);
            }
        }
        static string Rate(double v){
            if(double.IsNaN(v))return "—";
            if(v>999)return (v/1024).ToString("0.0")+" GiB/s";
            if(v>=1)return v.ToString(v>=100?"0":"0.0")+" MiB/s";
            return (v*1024).ToString("0")+" KiB/s";
        }
        static string Val(double n,string fmt){return double.IsNaN(n)?"—":n.ToString(fmt);}
        static double Source(Metrics s,int n,int disk=-1){
            switch(n){
                case 0:return s.Cpu;
                case 1:return s.Gpu;
                case 2:return 100*s.RamUsed/s.RamTotal;
                case 3:
                    foreach(var d in s.Disks)if(d.Index==disk)return d.Active;
                    return double.NaN;
                case 4:return s.Down;
                default:return s.Up;
            }
        }
        // Both network traces use the same scale and timestamps. Never add the
        // rates together or interpret missing samples as zero throughput.
        void Spark(Graphics g,int n,int x,int y,int width,int ht,int color,int disk=-1){
            Line(g,Edge,1,x,y+ht,x+width,y+ht);
            for(int i=0;i<12;i++)Line(g,0x162541,1,x+i*width/12,y,x+i*width/12,y+ht);
            for(int i=0;i<3;i++)Line(g,0x162541,1,x,y+i*ht/3,x+width,y+i*ht/3);
            if(history.Count==0)return;
            float peak=100;
            if(n==4){
                peak=.001f;
                foreach(Metrics m in history){
                    if(!Double.IsNaN(m.Down))peak=Math.Max(peak,1.12f*(float)m.Down);
                    if(!Double.IsNaN(m.Up))peak=Math.Max(peak,1.12f*(float)m.Up);
                }
            }
            Trace(g,n,x,y,width,ht,color,disk,peak);
            if(n==4)Trace(g,5,x,y,width,ht,UploadColor,-1,peak);
        }
        void Trace(Graphics g,int n,int x,int y,int width,int ht,int color,int disk,float peak){
            var points=new List<PointF>(history.Count);
            long latest=history.Count>0?history[history.Count-1].SampledAt:0;
            long span=latest==0?0:Math.Max(10,latest-history[0].SampledAt);
            for(int i=0;i<history.Count;i++){
                double val=Source(history[i],n,disk);
                bool missing=double.IsNaN(val)||double.IsInfinity(val);
                if(missing||(i>0&&history[i].SampledAt-history[i-1].SampledAt>5)){
                    TraceSegment(g,points,n,x,y,ht,color,false);
                    points.Clear();
                    if(missing)continue;
                }
                float age=span==0?(history.Count-i-1)/(float)Math.Max(5,history.Count-1):
                    (latest-history[i].SampledAt)/(float)span;
                float xx=x+width-age*width;
                float yy=y+ht-1-(float)Math.Min(1.0,val/peak)*(ht-1);
                points.Add(new PointF(xx,yy));
            }
            TraceSegment(g,points,n,x,y,ht,color,true);
        }
        void TraceSegment(Graphics g,List<PointF> points,int n,int x,int y,int ht,int color,bool latest){
            if(points.Count==0)return;
            PointF end=points[points.Count-1];
            if(points.Count>1){
                var line=points.ToArray();
                using(var path=new GraphicsPath()){
                    path.AddLines(line);
                    path.AddLine(end.X,y+ht,points[0].X,y+ht);
                    path.CloseFigure();
                    using(var fill=new LinearGradientBrush(new Point(x,y-1),new Point(x,y+ht+1),Fade(color,n<4?84:48),Fade(color,6)))g.FillPath(fill,path);
                }
                using(var pen=new Pen(Fade(color,40),5f))g.DrawLines(pen,line);
                using(var pen=new Pen(C(color),n==4?2f:1.7f)){
                    if(n==5)pen.DashPattern=new float[]{3.4f,1.6f};
                    g.DrawLines(pen,line);
                }
            }
            if(latest||points.Count==1)Dot(g,color,(int)end.X-2,(int)end.Y-2,4);
        }
        void DiskTile(Graphics g,DiskSample d,int x,int area,int title,int vp,int sp,int big,int color){
            string caption=d==null?"物理磁盘":"磁盘 "+d.Index;
            if(stats.Disks.Length>diskSlots)caption+="  ›";
            TextAt(g,caption,x,title,75,14,Ink,false,true);
            if(d==null){TextAt(g,"等待采样",x,vp,area,15,Muted);return;}
            TextAt(g,d.Volumes,x+72,title,area-72,area<158?11:13,Muted,true,false,2);
            string busy=Double.IsNaN(d.Active)?"—":d.Active.ToString(d.Active>=.05&&d.Active<9.95?"0.0":"0")+"%";
            int pct=Math.Min(big,area<147?21:area<176?25:31);
            int left=Math.Max(52,(int)(2.45*pct)),sz=area-left<96?11:area-left<114?12:13;
            TextAt(g,busy,x,vp,left,pct,color,true,true);
            TextAt(g,"活动时间",x,sp,left,area<154?11:12,Muted);
            TextAt(g,"读",x+left,vp,16,sz,color);
            TextAt(g,"写",x+left,sp,16,sz,color);
            TextAt(g,Rate(d.Read),x+left+13,vp,area-left-13,sz,Ink,true,false,2);
            TextAt(g,Rate(d.Write),x+left+13,sp,area-left-13,sz,Ink,true,false,2);
        }
        void Footer(Graphics g){
            int y=h-foot;
            Box(g,Deep,0,y,w,foot);
            Line(g,Edge,1,0,y,w,y);
            if(stacked)Line(g,Edge,1,0,y+foot/2,w,y+foot/2);
            string[] titles={"CPU","GPU","内存","","网络"};
            int[] colors={Ice,Pink,Violet,0xFFBA68,DownloadColor};
            for(int slot=0;slot<4+diskSlots;slot++){
                int i=slot<3?slot:slot==3+diskSlots?4:3;
                var disk=i==3?VisibleDisk(slot-3):null;
                Rectangle r=Tile(slot);
                if(r.X>0)Line(g,Edge,1,r.X,r.Y+17,r.X,r.Bottom-16);
                int margin=Math.Min(24,Math.Max(12,r.Width/13));
                int x=r.X+margin,b=r.Y,area=r.Width-2*margin;
                int big=r.Height>=160?32:r.Height>=125?26:22;
                int title=b+(r.Height<=110?17:r.Height>160?27:21);
                int col=i==3&&disk!=null&&disk.Index%2==1?0xFF916F:colors[i];
                LitLine(g,col,1.5f,x,b+1,x+area/4,b+1);
                int vp=title+(r.Height>=160?36:r.Height>=125?28:23);
                int sp=vp+(big>=30?30:22);
                if(i==3){
                    DiskTile(g,disk,x,area,title,vp,sp,big,col);
                }else if(i==4){
                    TextAt(g,titles[i],x,title,60,14,Ink,false,true);
                    if(area>=160)NetIcon(g,x+area-15,title+2,col);
                    int sz=area<160?15:area<190?17:19;
                    TextAt(g,"下载",x,vp,36,13,DownloadColor,false,true);
                    TextAt(g,"上传",x,sp,36,13,UploadColor,false,true);
                    TextAt(g,Rate(stats.Down),x+35,vp,area-35,sz,DownloadColor,true,true,2);
                    TextAt(g,Rate(stats.Up),x+35,sp,area-35,sz,UploadColor,true,true,2);
                }else{
                    if(area>=140){
                        int radius=r.Height>=156?31:r.Height>=125?23:18;
                        if(area<164)radius=Math.Min(radius,24);
                        Dial(g,i,x+area-radius-3,title+radius-6,radius,Source(stats,i)/100,col);
                    }
                    if(area>210)Slashes(g,x+55,title-4,3,col,8);
                    string secondary=i==0?(showcase?16:Environment.ProcessorCount)+" 个逻辑处理器":
                        i==1?(String.IsNullOrEmpty(stats.GpuName)?"等待显卡数据":stats.GpuName.Replace("NVIDIA GeForce ","")):
                        Val(stats.RamUsed,"0.0")+" / "+Val(stats.RamTotal,"0.0")+" GiB";
                    TextAt(g,titles[i],x,title,area,14,Ink,false,true);
                    TextAt(g,Val(Source(stats,i),"0")+"%",x,vp,area,big,col,true,true);
                    TextAt(g,secondary,x,sp,area,area<185?12:13,Muted);
                }
                int ch=r.Bottom-sp-(r.Height>=125?35:24);
                if(ch>=9)Spark(g,i,x,sp+14,area,ch,col,disk==null?-1:disk.Index);
            }
        }
        void Render(Graphics g,int width,int total,float density,bool motion=false,bool buffered=false){
            if(!motion){LayoutView(width,total,density);updateNames=true;}
            g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            if(hub>0){HubView(g);return;}
            if(motion){City(g,buffered);return;}
            if(g.IsVisible(new Rectangle(0,top,main,height)))City(g,buffered);
            if(g.IsVisible(new Rectangle(0,0,w,top)))Header(g);
            if(g.IsVisible(new Rectangle(0,h-foot,w,foot)))Footer(g);
            if(rail>0&&g.IsVisible(new Rectangle(main,top,rail,height)))Side(g);
        }
        protected override void OnPaint(PaintEventArgs e){
            if(ClientSize.Width<=0||ClientSize.Height<=0||WindowState==FormWindowState.Minimized)return;
            bool motion=hub==0&&e.ClipRectangle.Y==(int)Math.Ceiling(top*scale)&&e.ClipRectangle.X==0&&
                e.ClipRectangle.Width==(int)(main*scale)&&e.ClipRectangle.Bottom==(int)((top+height)*scale);
            Render(e.Graphics,ClientSize.Width,ClientSize.Height,dpi,motion,true);
            if(frameSample!=null)frameSample();
        }
    }
}
