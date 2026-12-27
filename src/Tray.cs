using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NightLab {
    sealed partial class Lab {
        readonly DesktopAlerts desktopAlerts=new DesktopAlerts();
        bool desktopNotifications=true,backgroundMonitoring=true,alertsReady;
        NotifyIcon tray;
        ContextMenuStrip trayMenu;
        FormWindowState restoreState=FormWindowState.Normal;
        bool MonitoringPaused {get{return inBackground&&!backgroundMonitoring;}}
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls,string title);
        [DllImport("user32.dll")]
        static extern bool IsWindowEnabled(IntPtr hwnd);
        bool TrayAvailable {
            get{return tray!=null&&tray.Visible&&FindWindow("Shell_TrayWnd",null)!=IntPtr.Zero;}
        }
        bool CanUseWindow(){
            if(shuttingDown||IsDisposed)return false;
            foreach(Form dialog in OwnedForms){
                if(dialog.Visible&&dialog.Modal){dialog.Activate();return false;}
            }
            return Enabled&&(!IsHandleCreated||IsWindowEnabled(Handle));
        }

        void AddMonitoringOptions(ContextMenuStrip target){
            var monitoring=target.Items.Add("",null,delegate{
                backgroundMonitoring=!backgroundMonitoring;
                RefreshTimers();UpdateTrayStatus();
            });
            var notifications=target.Items.Add("",null,delegate{
                desktopNotifications=!desktopNotifications;
                ClearPendingAlerts();UpdateTrayStatus();
            });
            AddCategoryMenu(target);
            target.Opening+=delegate{
                monitoring.Text=backgroundMonitoring?"关闭后台监控":"开启后台监控";
                notifications.Text=desktopNotifications?"关闭桌面通知":"开启桌面通知";
            };
        }

        ContextMenuStrip CreateTrayMenu(){
            var popup=new ContextMenuStrip{BackColor=C(Panel),ForeColor=C(Ink),
                ShowImageMargin=false,Font=menu.Font,Renderer=new DarkMenu()};
            popup.Items.Add("显示夜航实验室",null,delegate{RestoreWindow();});
            popup.Items.Add("通知中心",null,delegate{OpenInbox();});
            popup.Items.Add(new ToolStripSeparator());
            AddMonitoringOptions(popup);
            popup.Items.Add(new ToolStripSeparator());
            popup.Items.Add("退出夜航实验室",null,delegate{if(CanUseWindow())Close();});
            return popup;
        }
        void StartTray(){
            LoadCategories();
            try{
                trayMenu=CreateTrayMenu();
                tray=new NotifyIcon{Icon=Icon,ContextMenuStrip=trayMenu};
                tray.MouseClick+=delegate(object sender,MouseEventArgs e){
                    if(e.Button==MouseButtons.Left)RestoreWindow();
                };
                tray.BalloonTipClicked+=delegate{OpenInbox();};
                UpdateTrayStatus();
                tray.Visible=true;
            }catch(System.ComponentModel.Win32Exception){StopTray();}
        }
        void StopTray(){
            if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
            if(trayMenu!=null){trayMenu.Dispose();trayMenu=null;}
        }
        string TrayStatus(){
            string state=MonitoringPaused?"监控已暂停":inBackground?"后台监控中":"运行中";
            return "夜航实验室 · "+state+"\n"+book.Waiting.Count+" 待办 · "+book.Unread+" 未读"+
                   (hasLiveWatch&&!MonitoringPaused?" · 进程观察中":"")+
                   (desktopNotifications&&categories!=AlertKind.None?"":" · 通知已关");
        }
        void UpdateTrayStatus(){
            if(tray==null||shuttingDown)return;
            string status=TrayStatus();
            if(tray.Text!=status)tray.Text=status;
        }
        void WindowChanged(){
            if(!started||shuttingDown)return;
            if(WindowState==FormWindowState.Minimized){
                if(Visible&&TrayAvailable)Hide();
            }else if(Visible){
                restoreState=WindowState;
                Invalidate();
            }
            RefreshTimers();
        }
        void MinimizeToTray(){
            if(shuttingDown)return;
            if(!TrayAvailable){WindowState=FormWindowState.Minimized;return;}
            if(WindowState!=FormWindowState.Minimized)restoreState=WindowState;
            Hide();
        }
        internal void RestoreWindow(){
            if(!CanUseWindow())return;
            if(!Visible||WindowState==FormWindowState.Minimized){
                WindowState=restoreState;
                if(!Visible)Show();
            }
            BringToFront();Activate();
        }
        void OpenInbox(){
            if(!CanUseWindow())return;
            RestoreWindow();
            if(!shuttingDown)ShowHub(1);
        }
        void ClearPendingAlerts(){
            if(alertsReady)desktopAlerts.Update(book,Logbook.Clock,false,categories);
        }
        void PublishAlerts(long now,bool done=false){
            UpdateTrayStatus();
            if(tray==null||shuttingDown||!alertsReady)return;
            bool deliver=desktopNotifications&&!MonitoringPaused&&(inBackground||!foreground);
            string summary=desktopAlerts.Update(book,now,deliver,categories,done,book.Batch.Idle);
            if(summary==null)return;
            try{tray.ShowBalloonTip(5000,"夜航实验室",summary+" 点击查看通知中心。",ToolTipIcon.Info);}
            catch(System.ComponentModel.Win32Exception){} // The inbox remains available without Explorer.
        }
    }
}
