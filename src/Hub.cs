using System;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

namespace NightLab {
    sealed partial class Lab {
        const int Coral=0xFF829B;
        const int FirstRow=200;
        readonly List<Logbook.Entry> visibleEvents=new List<Logbook.Entry>();
        readonly List<Job> usage=new List<Job>();
        readonly Dictionary<int,string> itemKeys=new Dictionary<int,string>(),itemTips=new Dictionary<int,string>();
        int rowsPerScreen,items,margin,span;
        string pressed,focusRoot,selectedRoot;
        static string PhaseText(Job j){return Logbook.Label(Logbook.Phase(j),j.WaitKind);}
        static int PhaseColor(string s,int basic){
            switch(s){
                case "waiting":case "write":return Amber;
                case "completed":case "resume":case "watch":return Mint;
                case "failed":return Coral;
                case "stopped":case "ended":case "exited":case "unavailable":case "detached":return Muted;
                case "thinking":return Violet;
                default:return basic;
            }
        }
        static string CountOf(long n){return n<0?"—":n.ToString("N0");}
        static string Stamp(long at){return DateTimeOffset.FromUnixTimeSeconds(at).LocalDateTime.ToString("HH:mm:ss");}
        static string UsageTip(Job j){
            if(j.Gpt)return "";
            return "\n累计 Token  "+CountOf(j.Tokens)+"   ·   最近调用 / 窗口  "+CountOf(j.Context)+" / "+CountOf(j.Limit);
        }
        string Display(Job j){
            if(privateMode)return j.Sub?"子代理":"主任务";
            string t=j.Title;
            if(String.IsNullOrEmpty(t))t="未命名任务";
            return j.Sub?(String.IsNullOrEmpty(j.Agent)?"子代理":j.Agent)+"  ›  "+t:t;
        }
        void ShowHub(int next){
            hub=next;offset=0;hover=down=-1;focusAt=0;focusRoot=null;selectedRoot=null;
            tip.RemoveAll();hot.Clear();Cursor=Cursors.Default;
            RefreshTimers();Invalidate();
        }
        bool HandleHubKey(Keys k){
            int tab=k==Keys.N?1:k==Keys.P?2:k==Keys.T?3:k==Keys.U?4:0;
            if(tab>0){ShowHub(hub==tab?0:tab);return true;}
            if(hub==0)return false;
            switch(k){
                case Keys.Escape:ShowHub(0);break;
                case Keys.Right:case Keys.Left:ShowHub(1+(hub+(k==Keys.Right?0:2))%4);break;
                case Keys.Up:case Keys.PageUp:ShiftRows(k==Keys.Up?-1:-rowsPerScreen);break;
                case Keys.Down:case Keys.PageDown:ShiftRows(k==Keys.Down?1:rowsPerScreen);break;
                case Keys.Home:ShiftRows(-items);break;
                case Keys.End:ShiftRows(items);break;
                case Keys.F11:return false;
            }
            return true;
        }
        void ShiftRows(int step){
            offset=Math.Max(0,Math.Min(offset+step,items-rowsPerScreen));
            hover=down=-1;tip.RemoveAll();Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e){
            base.OnMouseWheel(e);
            if(hub>0)ShiftRows(e.Delta>0?-2:2);
        }
        int Seat(Job j){return pulse==null?-1:pulse.Jobs.FindIndex(q=>q.Key==j.Root);}
        string HubToken(int id){string token;return itemKeys.TryGetValue(id,out token)?token:id.ToString();}
        string HubTip(int id){string s;return itemTips.TryGetValue(id,out s)?s:"";}
        void HubClick(int id){
            if(id>=30&&id<=34){ShowHub(id-30);return;}
            if(id==35){book.ReadAll();UpdateTrayStatus();Invalidate();return;}
            if(id==36||id==37){ShiftRows(id==36?-rowsPerScreen:rowsPerScreen);return;}
            if(id==38){focusAt=0;focusRoot=null;ShiftRows(-items);return;}
            if(id==39&&focusAt>0){
                var chosen=book.Events.Find(e=>e.At==focusAt&&(selectedRoot==null||selectedRoot==e.Task.Root));
                if(chosen!=null)focusRoot=chosen.Task.Root;
                ShiftRows(-items);return;
            }
            int ix=id-FirstRow;
            if(ix<0||ix>=items)return;
            if(hub==2){
                if(ix<tracking.Count&&!privateMode){Drop(tracking[ix].Key);ShiftRows(0);}
                return;
            }
            Job j;
            if(hub==4){if(ix>=usage.Count)return;j=usage[ix];}
            else{
                if(ix>=visibleEvents.Count)return;
                var ev=visibleEvents[ix];
                book.Read(ev);UpdateTrayStatus();j=ev.Task;
                if(hub==3){focusAt=ev.At;selectedRoot=ev.Task.Root;Invalidate();return;}
                if(ev.At<Logbook.Clock-Logbook.Span&&Seat(j)<0&&ev.State!="exited"){Invalidate();return;}
                if(ev.State=="exited"&&tracking.Exists(r=>r.Key==j.Key&&j.Turn==r.Id+"/"+r.Born)){
                    ShowHub(2);offset=tracking.FindIndex(r=>r.Key==j.Key);return;
                }
            }
            int index=Seat(j);
            if(index>=0){
                page=index/6;panorama=false;
                if(j.Sub){int agent=pulse.Agents.FindIndex(q=>q.Key==j.Key);if(agent>=0){agentIndex=agent;agentChanged=Now;}}
                ShowHub(0);Assign();
            }else{
                long at=hub==1?visibleEvents[ix].At:0;
                ShowHub(3);focusRoot=j.Root;
                if(at>=(hubNow>0?hubNow:Logbook.Clock)-Logbook.Span)focusAt=at;
            }
        }
        void Chip(Graphics g,int id,string caption,int x,int y,int width,int col,bool chosen=false){
            hot[id]=new Rectangle(x,y-16,width,32);
            TechBox(g,x,y-16,width,32,hover==id?0x203B58:chosen?0x103044:Soft,chosen||hover==id?col:Edge,6);
            TextAt(g,caption,x,y,width,13,chosen||hover==id?col:Ink,false,chosen,1);
        }
        void HubView(Graphics g){
            itemKeys.Clear();itemTips.Clear();
            long now=hubNow>0?hubNow:Logbook.Clock;
            if(focusAt<now-Logbook.Span)focusAt=0;
            margin=w<850?16:Math.Min(70,w/32);span=w-2*margin;
            int x=margin,end=w-margin;
            Box(g,Deep,0,0,w,h);Box(g,Panel,0,0,w,62);
            if(w>=880){Logo(g,margin,31);x+=182;}
            int step=Math.Min(124,(end-114-x)/4);
            string[] labels={"通知中心  N","进程观察  P","时间轴  T","用量  U"};
            for(int i=0;i<4;i++)Chip(g,31+i,labels[i],x+i*step,31,step-8,Ice,hub==i+1);
            Chip(g,30,"返回工位  Esc",end-110,31,110,Ice);
            LitLine(g,Ice,1,x+(hub-1)*step,61,x+hub*step-8,61);
            string[] titles={"全局通知","进程观察","任务时间轴","Token 与上下文"};
            TextAt(g,titles[hub-1],margin,99,222,w>=820?24:20,Ink,false,true);
            int sub=margin+(hub==4?193:hub==3?147:127);
            if(hub==1){
                TextAt(g,book.Waiting.Count+" 待处理     /     "+book.Unread+" 未读",sub,101,span-250,14,Amber,false,true);
                Chip(g,35,"全部已读",end-101,99,101,Ice);
            }else if(hub==2){
                TextAt(g,tracking.Count+" / 32   ·   独立跟踪已关联的进程",sub,101,span-137,14,Mint);
            }else if(hub==3){
                TextAt(g,focusRoot!=null?"同一主任务与子代理":w>=850?(showcase?"模拟演示    /    最近 15 分钟    /    整机采样":"最近 15 分钟    /    整机采样"):"最近 15 分钟",sub,101,span-365,14,Muted);
                if(focusAt>0&&focusRoot==null)Chip(g,39,"仅此任务",end-209,99,96,Ice);
                if(focusAt>0||focusRoot!=null)Chip(g,38,"返回实时",end-103,99,103,Ice);
                else TextAt(g,showcase?"模拟演示":Stamp(now),end-136,100,136,16,Ice,!showcase,true,2);
            }else TextAt(g,"按会话统计    /    缺测显示 —",sub,101,span-202,14,Muted);
            int y=130;
            if(hub==3)y=Graph(g,y,now);
            visibleEvents.Clear();usage.Clear();
            if(hub==1){visibleEvents.AddRange(book.Waiting);visibleEvents.AddRange(book.Notices);}
            if(hub==3)foreach(var e in book.Events)if(e.At>=now-Logbook.Span&&(focusRoot==null||focusRoot==e.Task.Root))visibleEvents.Add(e);
            if(hub==4){
                var used=new HashSet<string>();
                if(pulse!=null){
                    foreach(Job j in pulse.Jobs){usage.Add(j);used.Add(j.Key);}
                    foreach(Job j in pulse.Agents){usage.Add(j);used.Add(j.Key);}
                }
                foreach(var e in book.Notices)if(Logbook.Finished(e.Task)&&!e.Task.Gpt&&used.Add(e.Task.Key))usage.Add(e.Task);
            }
            items=hub==2?tracking.Count:hub==4?usage.Count:visibleEvents.Count;
            int row=hub==2?83:hub==4?72:hub==3?42:58;
            rowsPerScreen=Math.Max(1,(h-y-63)/row);
            offset=Math.Max(0,Math.Min(offset,items-rowsPerScreen));
            if(items==0){
                string empty=hub==1?"各页暂无待处理或结束通知":hub==2?"点击工位，按进程名或 PID 关联求解器":hub==3?"这段时间还没有可核对的事件":"等待本机任务和模型用量";
                TextAt(g,empty,margin,(h+y-60)/2,span,16,Muted,false,false,1);
            }
            for(int i=offset;i<Math.Min(items,offset+rowsPerScreen);i++,y+=row){
                if(hub==2)WatchLine(g,i,y,row);
                else if(hub==4)UsageLine(g,i,y,row);
                else EventLine(g,i,y,row,now);
            }
            Line(g,Edge,1,margin,h-55,end,h-55);
            int limit=span;
            if(items>rowsPerScreen){
                Chip(g,36,"‹",end-169,h-27,36,Ice);
                TextAt(g,(offset+1)+"–"+Math.Min(items,offset+rowsPerScreen)+" / "+items,end-133,h-27,96,12,Ink,true,true,1);
                Chip(g,37,"›",end-36,h-27,36,Ice);
                limit-=175;
            }
            string hint=hub==2?"进程 I/O 含非磁盘传输。解除观察不会结束进程。":
                hub==4?"累计量可含重复输入。最近调用量与窗口上限来自本机记录。":
                hub==3?"点击事件对齐整机曲线。缺测留空，时间为本地时间。":
                (pulse==null||!pulse.CodexOk?"Codex 信号不可用":pulse.SidebarOk?"GPT 侧栏已连接":listen?"GPT 侧栏暂不可用":"GPT 侧栏已关闭")+"   ·   活动结束仅表示信号已停止";
            TextAt(g,(showcase&&hub!=3?"模拟演示   /   ":"")+hint,margin,h-27,limit,12,Muted);
        }
        void EventLine(Graphics g,int index,int y,int row,long now){
            var e=visibleEvents[index];var j=e.Task;
            int id=FirstRow+index,x=margin,end=x+span,mid=y+row/2,seat=Seat(j);
            int col=PhaseColor(e.State,j.Gpt?Amber:j.Sub?Violet:Ice);
            bool active=hub==1&&index<book.Waiting.Count;
            bool selected=hub==3&&focusAt==e.At&&(selectedRoot==null||selectedRoot==e.Task.Root);
            string name=Display(j),stage=Logbook.Label(e.State,j.WaitKind);
            if(!privateMode&&e.Detail.Length>0)name=e.Detail+"   /   "+name;
            hot[id]=new Rectangle(x,y,span,row-2);
            itemKeys[id]=j.Key+"/"+e.State+"/"+e.At;
            itemTips[id]=name+"\n"+stage+"  ·  "+Stamp(e.At)+(j.Sub?"  ·  子代理":"");
            Round(g,hover==id||selected?0x1A304D:active?0x292336:index%2==0?Panel:0x0C192F,x,y,span,row-3,5);
            if(e.Unread||active||selected)Box(g,col,x,y+6,3,row-15);
            TextAt(g,Stamp(e.At),x+15,mid,76,14,Muted,true);
            TextAt(g,e.Detail.Length!=0?"进程":j.Sub?"子代理":Kind(j),x+98,mid,54,13,j.Sub?Violet:j.Gpt?Amber:Ice,false,true);
            TextAt(g,stage,x+158,mid,87,14,col,false,true);
            int right=hub==1?106:w>800?178:74;
            TextAt(g,name,x+248,mid,span-255-right,w>820?15:13,Ink,false,true);
            if(hub==1){
                string jump=seat>=0?"工位 "+(seat+1).ToString("00")+"  ›":"回看  ›";
                if(e.State=="exited"&&tracking.Exists(r=>r.Key==j.Key&&j.Turn==r.Id+"/"+r.Born))jump="进程  ›";
                if(e.At<now-Logbook.Span&&seat<0&&e.State!="exited")jump=e.Unread?"标为已读":"已读";
                TextAt(g,jump,end-106,mid,92,13,Muted,false,false,2);
            }else{
                var m=Closest(e.At);
                string text=m==null?"—":"CPU "+Val(m.Cpu,"0")+"%"+(w>800?"   GPU "+Val(m.Gpu,"0")+"%":"");
                TextAt(g,text,end-right,mid,right-12,13,selected?Ice:Muted,true,false,2);
            }
        }
        void WatchLine(Graphics g,int i,int y,int row){
            var r=tracking[i];int x=margin,end=x+span,id=FirstRow+i;
            int col=PhaseColor(r.State,Mint);
            string name=privateMode?"进程 "+(i+1):r.Name+"  ·  "+r.Id+"    /    "+r.Title;
            string stage=r.State=="running"?"观察中":Logbook.Label(r.State);
            Round(g,Panel,x,y,span,row-6,7);
            Box(g,col,x,y+9,3,row-24);
            TextAt(g,stage,x+16,y+23,80,14,col,false,true);
            TextAt(g,name,x+104,y+23,span-206,15,Ink,false,true);
            if(!privateMode){
                Chip(g,id,"移除",end-80,y+24,65,Amber);
                itemKeys[id]=r.Key+"/"+r.Born;
                itemTips[id]="仅解除关联和移除观察记录，不会结束进程。";
            }
            string range=r.Since.ToString("HH:mm:ss")+(r.State=="exited"?" → "+r.Ended.ToString("HH:mm:ss"):" 起");
            int half=span/5;
            TextAt(g,range,x+16,y+54,r.State=="exited"?span-28:half-12,13,Muted);
            if(r.State=="exited")return;
            string[] vals={"CPU  "+(r.Cpu<0?"—":r.Cpu.ToString("0.0")+"%"),"工作集  "+(r.MiB<0?"—":r.MiB.ToString("0")+" MiB"),
                "读  "+(r.Read<0?"—":Rate(r.Read)),"写  "+(r.Write<0?"—":Rate(r.Write))};
            for(int k=0;k<4;k++)TextAt(g,vals[k],x+half*(k+1),y+54,half-2,w<800?12:14,k==2?Mint:k==3?UploadColor:Muted);
        }
        void UsageLine(Graphics g,int i,int y,int row){
            var j=usage[i];int x=margin,end=x+span,id=FirstRow+i;
            hot[id]=new Rectangle(x,y,span,row-5);
            itemKeys[id]=j.Key;
            int col=j.Gpt?Amber:j.Sub?Violet:Ice;
            Round(g,hover==id?0x1A304D:Panel,x,y,span,row-5,7);
            TextAt(g,j.Sub?"子代理":Kind(j),x+16,y+20,64,14,col,false,true);
            TextAt(g,Display(j),x+90,y+20,span-262,14,Ink,false,true);
            TextAt(g,PhaseText(j),end-150,y+20,132,13,PhaseColor(Logbook.Phase(j),col),false,false,2);
            string label=j.Gpt?"—    本机未提供此对话的用量":"累计 "+CountOf(j.Tokens)+(String.IsNullOrEmpty(j.Model)||privateMode?"":"   /   "+j.Model);
            if(j.Gpt)TextAt(g,label,x+16,y+47,span-36,13,Muted);
            else{
                TextAt(g,label,x+16,y+47,span*37/100-20,13,Muted);
                int mid=x+span*37/100;
                TextAt(g,"最近调用 / 窗口    "+CountOf(j.Context)+" / "+CountOf(j.Limit),mid,y+47,span*47/100,13,Muted);
                int width=span*16/100-22;
                if(j.Limit>0&&j.Context>=0){
                    double fraction=Math.Min(1,(double)j.Context/j.Limit);
                    Round(g,Edge,end-width-16,y+44,width,5,2);
                    Round(g,fraction>.85?Amber:col,end-width-16,y+44,(int)(width*fraction),5,2);
                }
            }
            itemTips[id]=Display(j)+UsageTip(j);
        }
    }
}
