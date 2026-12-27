using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Windows.Automation;

namespace NightLab {
    // Read-only accessibility metadata. No invocation, focus, selection, input or screenshots.
    internal sealed class SidebarSnapshot {
        public bool Ready;
        public int Indicators,Rows;
        public readonly List<string> Busy=new List<string>();
    }
    internal sealed class SidebarReader {
        static readonly string[] Landmarks={"Chat history","聊天记录","聊天历史记录","聊天历史","对话历史记录","对话历史","聊天記錄","聊天歷史記錄","對話紀錄","對話記錄","聊天紀錄"};
        static readonly string[] ActiveLabels={"Working","Main chat is working. Side chat failed",
            "正在处理","主聊天正在运行。侧边聊天未成功","處理中","主聊天正在執行。側邊聊天未成功"};
        static Condition Names(string[] values) {
            var checks=new Condition[values.Length];
            for(int i=0;i<values.Length;i++)
                checks[i]=new PropertyCondition(AutomationElement.NameProperty,values[i]);
            return new OrCondition(checks);
        }
        static readonly Condition Navigation=Names(Landmarks);
        static readonly Condition Indicators=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.StatusBar);
        AutomationElement sidebar;
        public bool FoundWindow;
        public string Match="";
        public string Error="";
        public string Shape="";
        static bool Active(string text) {
            if(string.IsNullOrEmpty(text))return false;
            string label=text.Trim().TrimEnd('.','…','。');
            foreach(string known in ActiveLabels)if(label.Equals(known,StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        static bool IsLandmark(AutomationElement item) {
            if(item==null)return false;
            var kind=item.Current.ControlType;
            return (kind==ControlType.Group||kind==ControlType.Pane||kind==ControlType.Custom||kind==ControlType.ToolBar||kind==ControlType.MenuBar)
                && Array.IndexOf(Landmarks,item.Current.Name)>=0;
        }
        AutomationElement Connect() {
            FoundWindow=false;
            var windows=Process.GetProcessesByName("ChatGPT");
            try{foreach(var proc in windows) {
                if(proc.MainWindowHandle==IntPtr.Zero)continue;
                FoundWindow=true;
                var main=AutomationElement.FromHandle(proc.MainWindowHandle);
                if(main==null||main.Current.ProcessId!=proc.Id)continue;
                var search=main.FindFirst(TreeScope.Descendants,Navigation);
                if(search==null)continue;
                Match=search.Current.ControlType.ProgrammaticName+" "+search.Current.Name;
                if(IsLandmark(search))return search;
            }}finally{foreach(var proc in windows)proc.Dispose();}
            return null;
        }
        internal bool StillListed(string title){
            try{
                if(sidebar==null)return false;
                var kind=new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem));
                var same=new AndCondition(kind,new PropertyCondition(AutomationElement.NameProperty,title));
                var item=sidebar.FindFirst(TreeScope.Descendants,same);
                if(item==null)return false;
                foreach(AutomationElement marker in item.FindAll(TreeScope.Descendants,Indicators))
                    if(Active(marker.Current.Name))return false;
                return true;
            }catch{return false;}
        }
        public SidebarSnapshot Read() {
            var snapshot=new SidebarSnapshot();
            Shape="";Error="";
            try{
                if(sidebar==null)sidebar=Connect();
                if(sidebar==null||!IsLandmark(sidebar)){sidebar=null;return snapshot;}
                var status=new CacheRequest();
                status.Add(AutomationElement.NameProperty);
                var row=new CacheRequest();
                row.Add(AutomationElement.NameProperty);row.Add(AutomationElement.ControlTypeProperty);
                AutomationElementCollection found;
                using(status.Activate())found=sidebar.FindAll(TreeScope.Descendants,Indicators);
                snapshot.Indicators=found.Count;
                foreach(AutomationElement e in found) {
                    string label=e.Cached.Name;
                    bool working=Active(label);
                    if(!working)continue;
                    AutomationElement cursor=e;
                    for(int k=0;k<8;k++) {
                        cursor=TreeWalker.RawViewWalker.GetParent(cursor,row);
                        if(cursor==null)break;
                        ControlType type=cursor.Cached.ControlType;
                        if(Shape.Length<160)Shape+=">"+type.ProgrammaticName.Substring(12);
                        if(type==ControlType.Group&&Array.IndexOf(Landmarks,cursor.Cached.Name)>=0)break;
                        if(type!=ControlType.Button&&type!=ControlType.ListItem&&type!=ControlType.Hyperlink)continue;
                        var name=cursor.Cached.Name.Trim();
                        if(name.Length!=0&&name.Length<=512){
                            snapshot.Rows++;
                            snapshot.Busy.Add(name);
                        }
                        break;
                    }
                }
                snapshot.Ready=true;
            }catch(Exception e){sidebar=null;Error=e.GetType().Name;}
            return snapshot;
        }
    }
}
