using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using FishNovel.Models;
using FishNovel.Services;

namespace FishNovel.Views
{
    public partial class ConfigWindow : Window
    {
        public ReaderWindow? ReaderWindowInstance { get; private set; }

        public ConfigWindow()
        {
            InitializeComponent();
            LoadConfig();
        }

        private void LoadConfig()
        {
            ConfigManager.Load();
            var settings = ConfigManager.Settings;

            BooksListBox.ItemsSource = settings.Bookshelf;
            FontSizeBox.Text = settings.FontSize.ToString();
            FontColorBox.Text = settings.FontColor;
            BgColorBox.Text = settings.BackgroundColor;
            WindowWidthBox.Text = settings.WindowWidth.ToString();
        }

        public void RefreshSettingsUI()
        {
            WindowWidthBox.Text = ConfigManager.Settings.WindowWidth.ToString("F0");
        }

        private void AddBook_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
                Title = "选择小说文件"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                var book = new Book
                {
                    Title = Path.GetFileNameWithoutExtension(openFileDialog.FileName),
                    FilePath = openFileDialog.FileName
                };
                
                ConfigManager.Settings.Bookshelf.Add(book);
                ConfigManager.Save();
                BooksListBox.Items.Refresh();
            }
        }

        private void BookItem_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is Book book)
            {
                OpenBookReader(book);
            }
        }

        private void MenuReadBook_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is Book book)
            {
                OpenBookReader(book);
            }
        }

        private void MenuDeleteBook_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is Book book)
            {
                ConfigManager.Settings.Bookshelf.Remove(book);
                ConfigManager.Save();
                BooksListBox.Items.Refresh();
            }
        }

        private void OpenBookReader(Book book)
        {
            ConfigManager.Settings.CurrentBookIndex = ConfigManager.Settings.Bookshelf.IndexOf(book);
            ConfigManager.Save();
            
            BookManager.OpenBook(book);

            if (ReaderWindowInstance == null)
            {
                ReaderWindowInstance = new ReaderWindow();
            }
            
            ReaderWindowInstance.RefreshChapterSidebar();
            ReaderWindowInstance.Show();
            ReaderWindowInstance.LoadText(BookManager.ReadNext(ReaderWindowInstance.GetDynamicCharCount()));
            this.Hide();
        }

        private void MenuBookshelf_Checked(object sender, RoutedEventArgs e)
        {
            if (BookshelfGrid != null) BookshelfGrid.Visibility = Visibility.Visible;
            if (SettingsGrid != null) SettingsGrid.Visibility = Visibility.Collapsed;
        }

        private void MenuSettings_Checked(object sender, RoutedEventArgs e)
        {
            if (BookshelfGrid != null) BookshelfGrid.Visibility = Visibility.Collapsed;
            if (SettingsGrid != null) SettingsGrid.Visibility = Visibility.Visible;
        }

        private void SaveSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var settings = ConfigManager.Settings;
                settings.FontSize = double.Parse(FontSizeBox.Text);
                settings.FontColor = FontColorBox.Text;
                settings.BackgroundColor = BgColorBox.Text;
                settings.WindowWidth = double.Parse(WindowWidthBox.Text);

                ConfigManager.Save();
                
                if (ReaderWindowInstance != null && ReaderWindowInstance.IsVisible)
                {
                    ReaderWindowInstance.UpdateConfig();
                }
                
                MessageBox.Show("保存成功");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"输入格式有误: {ex.Message}");
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            e.Cancel = true;
            this.Hide();
        }
    }
}
