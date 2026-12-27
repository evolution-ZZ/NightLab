using System;
using System.Drawing;
using System.Text;

namespace NightLab {
    sealed partial class Lab {
        const int Amber=0xFFB653;
        int agentIndex;
        double agentChanged;
        static string Kind(Job j) {
            return j.Gpt?"GPT":"Codex";
        }
        string AgentLine(Job a,int index) {
            int seat=pulse.Jobs.FindIndex(j=>j.Root==a.Root);
            string source=seat<0?"":(seat+1).ToString("00")+"  ";
            string name=privateMode?"无人机 "+(index+1).ToString("00"):a.Agent;
            return name+" · "+PhaseText(a)+"  ›  "+source+(privateMode?"主任务":a.Title);
        }
        string DockHint() {
            if(pulse==null||!pulse.CodexOk)return "等待本机 Codex 数据";
            if(pulse.Subs==0)return "子代理在此独立显示，六个工位留给主对话";
            var hint=new StringBuilder("子代理  ›  所属主任务");
            for(int i=0;i<Math.Min(10,pulse.Subs);i++)hint.Append('\n').Append(AgentLine(pulse.Agents[i],i));
            if(pulse.Subs>10)hint.Append("\n…");
            if(pulse.Subs>1)hint.Append("\n单击切换下一架");
            return hint.ToString();
        }
        void NextDrone() {
            if(pulse!=null&&pulse.Subs>0)agentIndex=(agentIndex+1)%pulse.Subs;
            agentChanged=Now;
        }
        void DrawDock(Graphics g,double t) {
            Rectangle b=hot[7];
            bool over=hover==7;
            int n=pulse==null?0:pulse.Subs;
            bool on=n>0,known=pulse!=null&&pulse.CodexOk;
            if(agentIndex>=n)agentIndex=0;
            if(on&&!over&&t-agentChanged>=6)NextDrone();
            int x=b.X,y=b.Y,bw=b.Width,bh=b.Height,cy=y+bh/2,edge=over?0xE0C7FF:on?Violet:0x675995;
            int d=bh+10;
            TechBox(g,x,y,bw,bh,over?0x211F46:0x100F2B,edge,8,on?241:215);
            LitLine(g,edge,1.7f,x+9,y,x+42,y);
            Drones.Draw(g,new Rectangle(x+5,y+4,d-6,bh-8),t,n,over);
            Line(g,0x453B72,1,x+d+4,y+9,x+d+4,y+bh-9);
            int tx=x+d+16, space=bw-d-28;
            TextAt(g,"子代理",tx,cy-10,52,13,0xDDCDFF,false,true);
            TextAt(g,known?n.ToString("00"):"–",tx+49,cy-9,40,16,Violet,true,true);
            if(n>1)TextAt(g,(agentIndex+1)+" / "+n+"  ›",tx+82,cy-10,space-82,12,0xE0C7FF,false,true,2);
            else Slashes(g,x+bw-35,cy-15,3,edge,9);
            string line=on?AgentLine(pulse.Agents[agentIndex],agentIndex):known?"无人机待命":"等待本机数据";
            TextAt(g,line,tx,cy+10,space,bh>=60?13:12,on?Ink:Muted,false,on);
        }
    }
}
