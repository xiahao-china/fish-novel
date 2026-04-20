using System;
using System.Windows;
using FishNovel.Views;

namespace FishNovel
{
    public partial class App : Application
    {
        private System.Windows.Forms.NotifyIcon? _notifyIcon;
        public static ConfigWindow? ConfigWindowInstance { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _notifyIcon = new System.Windows.Forms.NotifyIcon();
            _notifyIcon.Icon = System.Drawing.SystemIcons.Application;
            _notifyIcon.Visible = true;
            _notifyIcon.Text = "FishNovel - 摸鱼阅读";
            _notifyIcon.DoubleClick += (s, args) => ShowConfigWindow();

            var contextMenu = new System.Windows.Forms.ContextMenuStrip();
            contextMenu.Items.Add("设置/书架", null, (s, args) => ShowConfigWindow());
            contextMenu.Items.Add("退出", null, (s, args) => 
            {
                _notifyIcon.Visible = false;
                Environment.Exit(0);
            });
            _notifyIcon.ContextMenuStrip = contextMenu;

            ConfigWindowInstance = new ConfigWindow();
            ConfigWindowInstance.Show();
        }

        public static void ShowConfigWindow()
        {
            if (ConfigWindowInstance != null)
            {
                ConfigWindowInstance.Show();
                ConfigWindowInstance.Activate();
                if (ConfigWindowInstance.WindowState == WindowState.Minimized)
                    ConfigWindowInstance.WindowState = WindowState.Normal;
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            base.OnExit(e);
        }
    }
}