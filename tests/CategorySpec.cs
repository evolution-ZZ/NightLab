using System;
using System.IO;
using System.Windows.Forms;

namespace NightLab {
    sealed partial class Lab {
        static ToolStripMenuItem CategoryItem(ContextMenuStrip popup,AlertKind kind){
            var parent=(ToolStripMenuItem)popup.Items["categories"];
            foreach(ToolStripItem item in parent.DropDownItems)
                if(kind.Equals(item.Tag))return (ToolStripMenuItem)item;
            throw new Exception("Missing category "+kind);
        }
        static void CategoryChecks(){
            string dir=Path.Combine(Path.GetTempPath(),"NightLab-"+Guid.NewGuid().ToString("N"));
            string file=Path.Combine(dir,"notification-categories.txt");
            try{
                using(var lab=new Lab(true)){
                    lab.categoryPath=file;
                    lab.LoadCategories();
                    Need(!Directory.Exists(dir)&&lab.categories==AlertKind.Default,"defaults require no file");
                    using(lab.trayMenu=lab.CreateTrayMenu()){
                        for(int i=1;i<=128;i*=2){
                            AlertKind kind=(AlertKind)i;
                            var main=CategoryItem(lab.menu,kind);
                            var tray=CategoryItem(lab.trayMenu,kind);
                            Need(main.Checked==(i<=4)&&tray.Checked==main.Checked,"category defaults "+kind);
                            tray.PerformClick();
                            Need(main.Checked==(i>4)&&tray.Checked==main.Checked,"tray updates main "+kind);
                            main.PerformClick();
                            Need(tray.Checked==(i<=4)&&lab.categories==AlertKind.Default,"main updates tray "+kind);
                        }
                        lab.trayMenu.Items[4].PerformClick();
                        CategoryItem(lab.menu,AlertKind.Input).PerformClick();
                        Need(!lab.desktopNotifications&&File.ReadAllText(file)=="39","only selection stored while muted");
                    }
                }
                using(var lab=new Lab(true)){
                    lab.categoryPath=file;
                    lab.LoadCategories();
                    Need(lab.desktopNotifications&&lab.backgroundMonitoring&&CategoryItem(lab.menu,AlertKind.Input).Checked,
                         "reload categories independently of session switches");
                    var parent=(ToolStripMenuItem)lab.menu.Items["categories"];
                    parent.DropDownItems[parent.DropDownItems.Count-1].PerformClick();
                    Need(lab.categories==AlertKind.Default&&File.ReadAllText(file)=="7","restore defaults persists");
                    lab.SetCategories(AlertKind.None);
                    Need(NotificationSettings.Read(file)==AlertKind.None&&lab.TrayStatus().Contains("通知已关"),"none persists");
                    lab.SetCategories(AlertKind.All);
                    Need(NotificationSettings.Read(file)==AlertKind.All,"all persists");
                    lab.categoryPath=Path.Combine(file,"invalid");
                    lab.SetCategories(AlertKind.Exited);
                    Need(parent.Text.Contains("仅本次")&&lab.categories==AlertKind.Exited&&NotificationSettings.Read(file)==AlertKind.All,
                         "save failure keeps session selection and old settings");
                }
                foreach(string value in new[]{"","-1","256","7x","1.0",new string('0',33)}){
                    File.WriteAllText(file,value);
                    Need(NotificationSettings.Read(file)==AlertKind.Default,"ignore malformed preferences");
                }
            }finally{
                if(File.Exists(file))File.Delete(file);
                if(Directory.Exists(dir))Directory.Delete(dir);
            }
        }
    }
}
