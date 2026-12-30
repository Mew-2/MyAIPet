using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MyAIPet.ViewModels;
using Serilog;

namespace MyAIPet.Views
{
    public partial class HistoryWindow : Window
    {
        private static readonly Brush UserBackground = Frozen(Color.FromArgb(0xDD, 0x2E, 0x5F, 0x8F));
        private static readonly Brush AssistantBackground = Frozen(Color.FromArgb(0xDD, 0x32, 0x3D, 0x4F));
        private static readonly Brush UserRoleBrush = Frozen(Color.FromArgb(0xFF, 0x9E, 0xD4, 0xFF));
        private static readonly Brush AssistantRoleBrush = Frozen(Color.FromArgb(0xFF, 0xF5, 0xC2, 0xE0));

        private readonly MainWindowViewModel _viewModel;

        public HistoryWindow(MainWindowViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            FooterText.Text = $"按 Esc / Tab 或 {AppConfig.HistoryHotkey} 关闭";
            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            await LoadHistoryAsync();
        }

        private async Task LoadHistoryAsync()
        {
            try
            {
                var history = await _viewModel.GetHistoryAsync(100);
                var items = new List<HistoryEntry>();
                foreach (var message in history)
                {
                    var isUser = string.Equals(message.Role, "user", StringComparison.OrdinalIgnoreCase);
                    items.Add(new HistoryEntry
                    {
                        RoleLabel = isUser ? "主人" : "希格雯",
                        TimeText = FormatTime(message.CreatedAt),
                        Content = message.Content,
                        Alignment = isUser ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                        BackgroundBrush = isUser ? UserBackground : AssistantBackground,
                        RoleBrush = isUser ? UserRoleBrush : AssistantRoleBrush
                    });
                }

                HistoryList.ItemsSource = items;
                CountText.Text = items.Count > 0 ? $"最近 {items.Count} 条" : "暂无记录";
                if (items.Count == 0)
                {
                    EmptyText.Text = "还没有对话记录，去和希格雯说点什么吧~";
                    EmptyText.Visibility = Visibility.Visible;
                }
                else
                {
                    EmptyText.Visibility = Visibility.Collapsed;
                    _ = Dispatcher.BeginInvoke(
                        new Action(() => HistoryScroll.ScrollToEnd()),
                        DispatcherPriority.Loaded);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "读取对话记录失败");
                CountText.Text = "读取失败";
                EmptyText.Text = "读取对话记录失败，请确认后端已启动。";
                EmptyText.Visibility = Visibility.Visible;
            }
        }

        private static string FormatTime(string? iso)
        {
            if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return time.ToString("MM-dd HH:mm");
            }

            return string.Empty;
        }

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Escape or Key.Tab)
            {
                Close();
                e.Handled = true;
            }
        }

        public class HistoryEntry
        {
            public string RoleLabel { get; set; } = string.Empty;
            public string TimeText { get; set; } = string.Empty;
            public string Content { get; set; } = string.Empty;
            public HorizontalAlignment Alignment { get; set; }
            public Brush BackgroundBrush { get; set; } = Brushes.Transparent;
            public Brush RoleBrush { get; set; } = Brushes.White;
        }
    }
}
