using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace NightLab {
    // Only the selected bits are persisted. No history, task names or process data.
    internal static class NotificationSettings {
        internal static string UserFile(){
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return string.IsNullOrEmpty(root)?null:Path.Combine(root,"NightLab","notification-categories.txt");
        }
        internal static AlertKind Read(string path){
            try{
                byte bits;
                if(File.Exists(path)&&new FileInfo(path).Length<=32&&
                   byte.TryParse(File.ReadAllText(path).Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out bits))
                    return (AlertKind)bits;
            }catch(IOException){}
             catch(UnauthorizedAccessException){}
             catch(System.Security.SecurityException){}
            return AlertKind.Default;
        }
        internal static bool Save(string path,AlertKind value){
            if(string.IsNullOrEmpty(path))return false;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{
                    File.WriteAllText(temp,((int)value).ToString(CultureInfo.InvariantCulture));
                    if(File.Exists(path))File.Replace(temp,path,null);
                    else File.Move(temp,path);
                    return true;
                }finally{if(File.Exists(temp))File.Delete(temp);}
            }catch(IOException){}
             catch(UnauthorizedAccessException){}
             catch(System.Security.SecurityException){}
            return false;
        }
    }

    sealed partial class Lab {
        string categoryPath;
        AlertKind categories=AlertKind.Default;
        bool categoriesSaved=true;

        void LoadCategories(){
            if(categoryPath==null)categoryPath=NotificationSettings.UserFile();
            categories=NotificationSettings.Read(categoryPath);
            RefreshCategories(menu);
        }
        void SetCategories(AlertKind value){
            categories=value;
            categoriesSaved=NotificationSettings.Save(categoryPath,categories);
            RefreshCategories(menu);
            RefreshCategories(trayMenu);
            // Filter queued alerts immediately without discarding unrelated ones.
            PublishAlerts(Logbook.Clock);
        }
        void RefreshCategories(ContextMenuStrip popup){
            if(popup==null)return;
            var parent=(ToolStripMenuItem)popup.Items["categories"];
            parent.Text=categoriesSaved?"通知类别":"通知类别（仅本次）";
            foreach(ToolStripItem item in parent.DropDownItems)
                if(item.Tag is AlertKind)((ToolStripMenuItem)item).Checked=(categories&(AlertKind)item.Tag)!=0;
        }
        void AddCategoryMenu(ContextMenuStrip popup){
            var parent=new ToolStripMenuItem("通知类别"){Name="categories"};
            var choices=(ToolStripDropDownMenu)parent.DropDown;
            choices.BackColor=C(Panel);choices.ForeColor=C(Ink);
            choices.Renderer=new DarkMenu();choices.ShowImageMargin=false;choices.ShowCheckMargin=true;
            AddCategory(parent,"任务异常",AlertKind.Failed);
            AddCategory(parent,"关联进程退出",AlertKind.Exited);
            AddCategory(parent,"全部任务完成",AlertKind.AllDone);
            AddCategory(parent,"单项完成",AlertKind.Completed);
            AddCategory(parent,"待审批",AlertKind.Approval);
            AddCategory(parent,"待输入",AlertKind.Input);
            AddCategory(parent,"任务中止",AlertKind.Stopped);
            AddCategory(parent,"GPT 活动结束",AlertKind.Ended);
            choices.Items.Add(new ToolStripSeparator());
            choices.Items.Add("恢复默认",null,delegate{SetCategories(AlertKind.Default);});
            popup.Items.Add(parent);
            RefreshCategories(popup);
        }
        void AddCategory(ToolStripMenuItem parent,string label,AlertKind kind){
            var choice=new ToolStripMenuItem(label){Tag=kind};
            choice.Click+=delegate{SetCategories(categories^kind);};
            parent.DropDownItems.Add(choice);
        }
    }
}
