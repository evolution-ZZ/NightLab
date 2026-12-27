using System;
using System.Drawing;
using System.Collections.Generic;
using System.Text;

namespace NightLab {
    sealed class Wings {
        public readonly List<ProcInfo>[] Groups={new List<ProcInfo>(),new List<ProcInfo>()};
        public readonly int[] Roles;
        public Wings(List<ProcInfo> procs) {
            Roles=ProcessTree.Classify(procs);
            for(int i=0;i<procs.Count;i++)if(Roles[i]==2||Roles[i]==3)Groups[Roles[i]-2].Add(procs[i]);
        }
    }

    sealed partial class Lab {
        const int Mint=0x5CFFBA;
        Wings wings;
        static string WingLabel(int team){return team==0?"辅助":"派生";}
        string WingHint(int team){
            if(wings==null||wings.Groups[team].Count==0)return "";
            var group=wings.Groups[team];
            double total=0;
            foreach(var item in group)total+=item.MiB;
            var lines=new StringBuilder("GPT 桌面端 · "+WingLabel(team)+"进程 "+group.Count+" 个 · "+total.ToString("0")+" MiB");
            lines.Append("\n按进程树归类，可能服务多个对话，不占工位。");
            if(privateMode)return lines.Append("\n已隐藏进程名称和 PID").ToString();
            int n=Math.Min(group.Count,8);
            for(int i=0;i<n;i++)
                lines.Append("\n").Append(group[i].Name).Append("   #").Append(group[i].Id).Append("   ").Append(group[i].MiB.ToString("0")).Append(" MiB");
            if(n<group.Count)lines.Append("\n另有 "+(group.Count-n)+" 个小进程");
            return lines.ToString();
        }

        string MintHint(){
            if(wings==null)return "等待 GPT 进程数据";
            string first=WingHint(0),second=WingHint(1);
            if(first.Length==0&&second.Length==0)return "尚未检测到 GPT 辅助或派生进程";
            return first.Length==0?second:second.Length==0?first:first+"\n\n"+second;
        }

        void DockLayout(){
            int x=28,y=top+(rail==0?67:25);
            int bh=height<360?48:height<490?55:65;
            int floor=top+height*3/4-TagHeight()-9;
            // Keep the process strip above both docks and a clear corridor below.
            bool stack=main>=740&&height>=400&&y+2*bh+10<=floor-68;
            if(stack){
                int bw=Math.Min(364,main*46/100);
                hot[7]=new Rectangle(x,y,bw,bh);
                hot[8]=new Rectangle(x,y+bh+10,bw,bh);
            }else{
                int gap=9;
                bh=Math.Min(55,bh);
                // The purple dock carries task names. Give it priority on small windows.
                int available=Math.Max(378,main*56/100-x-gap);
                int left=Math.Min(336,Math.Max(218,available/2));
                int right=Math.Min(left,available-left);
                hot[7]=new Rectangle(x,y,left,bh);
                hot[8]=new Rectangle(x+left+gap,y,right,bh);
            }
        }

        void DrawMintDock(Graphics g,double t){
            Rectangle r=hot[8];
            bool known=wings!=null,over=hover==8;
            int aux=known?wings.Groups[0].Count:0;
            int child=known?wings.Groups[1].Count:0;
            int total=aux+child;
            int x=r.X,y=r.Y,bw=r.Width,bh=r.Height,cy=y+bh/2;
            int edge=over?0xB9FFDE:total>0?Mint:0x397B73;
            bool small=bw<196;
            int d=small?50:bh+10;
            TechBox(g,x,y,bw,bh,over?0x0B3C38:0x061C28,edge,8,total>0?241:215);
            LitLine(g,edge,1.7f,x+9,y,x+42,y);
            Drones.DrawMint(g,new Rectangle(x+5,y+4,d-6,bh-8),total>0?t:0,over);
            Line(g,0x245850,1,x+d+4,y+9,x+d+4,y+bh-9);
            int tx=x+d+(small?10:16),space=x+bw-tx-(small?6:12);
            int label=small?55:64;
            TextAt(g,"GPT 进程",tx,cy-10,label,small?12:13,0xC4FFE3,false,true);
            TextAt(g,known?total.ToString("00"):"–",tx+label+2,cy-9,space-label-2,16,Mint,true,true);
            if(space>label+68)Slashes(g,x+bw-35,cy-15,3,edge,9);
            string details=known?"辅助 "+aux+(space>=132?"    ":"  ")+"派生 "+child:"等待本机数据";
            TextAt(g,details,tx,cy+10,space,space<110?11:bh>=60?13:12,total>0?Ink:Muted,false,total>0);
        }
    }
}
