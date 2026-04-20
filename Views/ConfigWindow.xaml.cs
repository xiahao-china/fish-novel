using System;
using System.IO;
using System.Windows;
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

        private void DeleteBook_Click(object sender, RoutedEventArgs e)
        {
            if (BooksListBox.SelectedItem is Book selectedBook)
            {
                ConfigManager.Settings.Bookshelf.Remove(selectedBook);
                ConfigManager.Save();
                BooksListBox.Items.Refresh();
            }
        }

        private void ReadBook_Click(object sender, RoutedEventArgs e)
        {
            if (BooksListBox.SelectedItem is Book selectedBook)
            {
                ConfigManager.Settings.CurrentBookIndex = ConfigManager.Settings.Bookshelf.IndexOf(selectedBook);
                ConfigManager.Save();
                
                BookManager.OpenBook(selectedBook);

                if (ReaderWindowInstance == null)
                {
                    ReaderWindowInstance = new ReaderWindow();
                }
                
                ReaderWindowInstance.Show();
                ReaderWindowInstance.LoadText(BookManager.ReadNext(ReaderWindowInstance.GetDynamicCharCount()));
                this.Hide();
            }
            else
            {
                MessageBox.Show("请先选择一本书籍");
            }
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