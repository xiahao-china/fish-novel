using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Controls;
using FishNovel.Models;
using FishNovel.Services;

namespace FishNovel.Views
{
    public partial class ReaderWindow : Window
    {
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int HOTKEY_ID_NEXT = 9000;
        private const int HOTKEY_ID_PREV = 9001;
        private const int HOTKEY_ID_SETTINGS = 9002;
        private const int HOTKEY_ID_TOGGLE_CONTENT = 9003;

        private bool _isDragging = false;
        private bool _isJumpingChapter = false;
        private bool _isContentHidden = false;
        private bool _suppressNextLeftButtonUpPageTurn = false;

        public ReaderWindow()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateConfig();
            PositionAtTaskbar();
            RefreshChapterSidebar();

            // 注册全局快捷键
            var helper = new WindowInteropHelper(this);
            var source = HwndSource.FromHwnd(helper.Handle);
            source.AddHook(HwndHook);

            // Alt (0x0001) + Right (0x27)
            RegisterHotKey(helper.Handle, HOTKEY_ID_NEXT, 0x0001, 0x27); 
            // Alt (0x0001) + Left (0x25)
            RegisterHotKey(helper.Handle, HOTKEY_ID_PREV, 0x0001, 0x25); 
            // Ctrl (0x0002) + Alt (0x0001) + S (0x53)
            RegisterHotKey(helper.Handle, HOTKEY_ID_SETTINGS, 0x0001 | 0x0002, 0x53); 
            // Alt (0x0001) + E (0x45)
            RegisterHotKey(helper.Handle, HOTKEY_ID_TOGGLE_CONTENT, 0x0001, 0x45);
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HOTKEY_ID_NEXT)
                    LoadText(BookManager.ReadNext(GetDynamicCharCount()));
                else if (id == HOTKEY_ID_PREV)
                    LoadText(BookManager.ReadPrevious(GetDynamicCharCount()));
                else if (id == HOTKEY_ID_SETTINGS)
                    OpenConfig();
                else if (id == HOTKEY_ID_TOGGLE_CONTENT)
                    ToggleContentVisibility();
            }
            return IntPtr.Zero;
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            var helper = new WindowInteropHelper(this);
            UnregisterHotKey(helper.Handle, HOTKEY_ID_NEXT);
            UnregisterHotKey(helper.Handle, HOTKEY_ID_PREV);
            UnregisterHotKey(helper.Handle, HOTKEY_ID_SETTINGS);
            UnregisterHotKey(helper.Handle, HOTKEY_ID_TOGGLE_CONTENT);
        }

        public void UpdateConfig()
        {
            var config = ConfigManager.Settings;
            this.Width = config.WindowWidth;
            
            try
            {
                ContentText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(config.FontColor));
                ContentText.FontSize = config.FontSize;
                ReadingSurface.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(config.BackgroundColor));
            }
            catch { }
        }

        public void LoadText(string text)
        {
            ContentText.Text = text;
        }

        private void PositionAtTaskbar()
        {
            var config = ConfigManager.Settings;
            double targetTop = config.WindowTop;
            
            // If it's -1 or placed below the work area (e.g. over the taskbar/search bar), reset it to sit above the taskbar
            if (targetTop == -1 || targetTop > SystemParameters.WorkArea.Bottom - this.Height)
            {
                this.Top = SystemParameters.WorkArea.Bottom - this.Height;
            }
            else
            {
                this.Top = targetTop;
            }
            
            this.Left = config.WindowLeft;
        }

        private void Window_LocationChanged(object sender, EventArgs e)
        {
            if (this.IsLoaded)
            {
                ConfigManager.Settings.WindowLeft = this.Left;
                ConfigManager.Settings.WindowTop = this.Top;
                ConfigManager.Save();
            }
        }

        private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (ChapterSidebarPopup.IsOpen && ChapterListBox.IsMouseOver)
            {
                e.Handled = true;
                return;
            }

            if (e.Delta < 0)
                LoadText(BookManager.ReadNext(GetDynamicCharCount()));
            else
                LoadText(BookManager.ReadPrevious(GetDynamicCharCount()));
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                _isDragging = true;
                this.DragMove();
            }
        }

        private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_suppressNextLeftButtonUpPageTurn)
            {
                _suppressNextLeftButtonUpPageTurn = false;
                _isDragging = false;
                return;
            }

            // When chapter sidebar is open, left click should be used for chapter interaction,
            // not for turning pages.
            if (ChapterSidebarPopup.IsOpen)
            {
                _isDragging = false;
                return;
            }

            if (!_isDragging)
            {
                LoadText(BookManager.ReadNext(GetDynamicCharCount()));
            }
            _isDragging = false;
        }

        private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            ToggleChapterSidebar();
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.MiddleButton == MouseButtonState.Pressed)
            {
                OpenConfig();
            }
        }

        private void OpenConfig()
        {
            App.ShowConfigWindow();
        }

        private void ToggleContentVisibility()
        {
            _isContentHidden = !_isContentHidden;
            ContentText.Opacity = _isContentHidden ? 0 : 1;
            HiddenHintText.Visibility = _isContentHidden ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Thumb_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        {
            double newWidth = this.Width + e.HorizontalChange;
            if (newWidth > 100)
            {
                this.Width = newWidth;
            }
        }

        private void Thumb_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            ConfigManager.Settings.WindowWidth = this.Width;
            ConfigManager.Save();
            
            LoadText(BookManager.ReadCurrentRefresh(GetDynamicCharCount()));
            
            if (App.ConfigWindowInstance != null)
            {
                App.ConfigWindowInstance.RefreshSettingsUI();
            }
        }

        public int GetDynamicCharCount()
        {
            var config = ConfigManager.Settings;
            // Provide roughly 25px for the thumb and margins, the rest is divided by FontSize
            double availableWidth = ReadingSurface.ActualWidth > 0 ? ReadingSurface.ActualWidth - 25 : this.Width - 25;
            int count = (int)(availableWidth / config.FontSize);
            return count > 0 ? count : 1;
        }

        public void RefreshChapterSidebar()
        {
            ChapterListBox.ItemsSource = BookManager.GetChapters();
        }

        private void ToggleChapterSidebar()
        {
            ChapterSidebarPopup.IsOpen = !ChapterSidebarPopup.IsOpen;
        }

        private void ChapterListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_isJumpingChapter) return;
            if (ChapterListBox.SelectedItem is not ChapterItem chapter) return;

            try
            {
                _isJumpingChapter = true;
                // A chapter click can close the popup and then trigger window-level left-up.
                // Suppress a single page-turn to avoid overriding chapter jump.
                _suppressNextLeftButtonUpPageTurn = true;
                BookManager.JumpToPosition(chapter.Position);
                LoadText(BookManager.ReadCurrentRefresh(GetDynamicCharCount()));
                ChapterSidebarPopup.IsOpen = false;
            }
            finally
            {
                _isJumpingChapter = false;
            }
        }

        private void ChapterListBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var scrollViewer = FindVisualChild<ScrollViewer>(ChapterListBox);
            if (scrollViewer == null) return;

            if (e.Delta > 0) scrollViewer.LineUp();
            else scrollViewer.LineDown();

            e.Handled = true;
        }

        private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            int childrenCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childrenCount; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild) return typedChild;

                T? descendant = FindVisualChild<T>(child);
                if (descendant != null) return descendant;
            }
            return null;
        }
    }
}
