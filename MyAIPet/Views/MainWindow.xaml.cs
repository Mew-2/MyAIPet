using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using System.Windows.Interop;
using System.Windows.Threading;
using MyAIPet.ViewModels;
using MyAIPet.Win32;
using Serilog;

namespace MyAIPet.Views
{
    public partial class MainWindow : Window
    {
        private const int HotkeyId = 0x5347;
        private const int HistoryHotkeyId = 0x5348;

        private HwndSource? _hwndSource;
        private IntPtr _hwnd;
        private bool _hotkeyRegistered;
        private bool _historyHotkeyRegistered;
        private bool _sessionNotificationRegistered;
        private DispatcherTimer? _idleTimer;
        private int _idleThresholdMs;
        private readonly List<Window> _hiddenOtherWindows = new();
        private System.Windows.Forms.NotifyIcon? _trayIcon;
        private System.Windows.Forms.ToolStripMenuItem? _dndMenuItem;
        private HistoryWindow? _historyWindow;

        public MainWindow()
        {
            InitializeComponent();
            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closed += OnClosed;
            PreviewKeyDown += MainWindow_PreviewKeyDown;
        }

        private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            var screenWidth = SystemParameters.WorkArea.Width;
            var screenHeight = SystemParameters.WorkArea.Height;
            Left = screenWidth - Width - 20;
            Top = screenHeight - Height - 20;

            if (DataContext is MainWindowViewModel vm)
            {
                vm.UpdatePosition(this);
            }

            ApplyHotkeyHint();
            InitializeTray();
            InitializeAutoHide();
        }

        private void ApplyHotkeyHint()
        {
            if (ContextMenu == null)
            {
                return;
            }

            foreach (var item in ContextMenu.Items)
            {
                if (item is not System.Windows.Controls.MenuItem menuItem || menuItem.Header is not string header)
                {
                    continue;
                }

                if (string.Equals(header, "隐藏到托盘", StringComparison.Ordinal))
                {
                    menuItem.InputGestureText = AppConfig.HideHotkey;
                }
                else if (string.Equals(header, "对话记录", StringComparison.Ordinal))
                {
                    menuItem.InputGestureText = AppConfig.HistoryHotkey;
                }
            }
        }

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(WndProc);

            HideFromAltTab();

            if (NativeMethods.WTSRegisterSessionNotification(_hwnd, 0))
            {
                _sessionNotificationRegistered = true;
            }

            RegisterGlobalHotkey();
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            if (_historyWindow != null)
            {
                _historyWindow.Close();
                _historyWindow = null;
            }

            _idleTimer?.Stop();
            _idleTimer = null;

            _trayIcon?.Dispose();
            _trayIcon = null;

            if (_hotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
                _hotkeyRegistered = false;
            }

            if (_historyHotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(_hwnd, HistoryHotkeyId);
                _historyHotkeyRegistered = false;
            }

            if (_sessionNotificationRegistered)
            {
                NativeMethods.WTSUnRegisterSessionNotification(_hwnd);
                _sessionNotificationRegistered = false;
            }

            _hwndSource?.RemoveHook(WndProc);
            _hwndSource = null;
        }

        private void HideFromAltTab()
        {
            var exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            exStyle = (exStyle | NativeMethods.WS_EX_TOOLWINDOW) & ~NativeMethods.WS_EX_APPWINDOW;
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(exStyle));
        }

        private void RegisterGlobalHotkey()
        {
            _hotkeyRegistered = RegisterHotkey(
                HotkeyId, AppConfig.HideHotkey, "隐藏");
            _historyHotkeyRegistered = RegisterHotkey(
                HistoryHotkeyId, AppConfig.HistoryHotkey, "对话记录");
        }

        private bool RegisterHotkey(int id, string hotkey, string name)
        {
            if (!HotkeyString.TryParse(hotkey, out var modifiers, out var virtualKey))
            {
                Log.Warning("{Name}快捷键配置无效：{Hotkey}", name, hotkey);
                return false;
            }

            var registered = NativeMethods.RegisterHotKey(_hwnd, id, modifiers, virtualKey);
            if (registered)
            {
                Log.Information("已注册{Name}快捷键：{Hotkey}", name, hotkey);
            }
            else
            {
                Log.Warning("{Name}快捷键 {Hotkey} 注册失败（可能被其他程序占用）", name, hotkey);
            }

            return registered;
        }

        private void InitializeTray()
        {
            try
            {
                System.Drawing.Icon? icon = null;
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                }
                icon ??= System.Drawing.SystemIcons.Application;

                _trayIcon = new System.Windows.Forms.NotifyIcon
                {
                    Icon = icon,
                    Text = "希格雯桌宠",
                    Visible = true
                };

                var menu = new System.Windows.Forms.ContextMenuStrip();
                var toggleItem = new System.Windows.Forms.ToolStripMenuItem("显示/隐藏");
                toggleItem.Click += (_, _) => Dispatcher.Invoke(ToggleVisibility);

                _dndMenuItem = new System.Windows.Forms.ToolStripMenuItem("暂不打扰")
                {
                    CheckOnClick = true
                };
                _dndMenuItem.CheckedChanged += (_, _) =>
                {
                    var enabled = _dndMenuItem.Checked;
                    Dispatcher.Invoke(() => ViewModel?.SetDoNotDisturb(enabled));
                };

                var exitItem = new System.Windows.Forms.ToolStripMenuItem("退出");
                exitItem.Click += (_, _) => Dispatcher.Invoke(() => Application.Current.Shutdown());

                menu.Items.Add(toggleItem);
                menu.Items.Add(_dndMenuItem);
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add(exitItem);

                _trayIcon.ContextMenuStrip = menu;
                _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ToggleVisibility);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "初始化托盘图标失败");
            }
        }

        private void InitializeAutoHide()
        {
            var minutes = AppConfig.AutoHideMinutes;
            if (minutes <= 0)
            {
                return;
            }

            _idleThresholdMs = minutes * 60 * 1000;
            _idleTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(15)
            };
            _idleTimer.Tick += (_, _) => CheckIdle();
            _idleTimer.Start();
        }

        private void CheckIdle()
        {
            if (!IsVisible || _idleThresholdMs <= 0)
            {
                return;
            }

            var info = new NativeMethods.LASTINPUTINFO
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.LASTINPUTINFO>()
            };
            if (!NativeMethods.GetLastInputInfo(ref info))
            {
                return;
            }

            var idleMs = unchecked((uint)Environment.TickCount - info.dwTime);
            if (idleMs >= (uint)_idleThresholdMs)
            {
                HideForPrivacy();
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY)
            {
                var hotkeyId = wParam.ToInt32();
                if (hotkeyId == HotkeyId)
                {
                    ToggleVisibility();
                    handled = true;
                }
                else if (hotkeyId == HistoryHotkeyId)
                {
                    ToggleHistory();
                    handled = true;
                }
            }
            else if (msg == NativeMethods.WM_WTSSESSION_CHANGE)
            {
                var sessionEvent = wParam.ToInt32();
                if (sessionEvent == NativeMethods.WTS_SESSION_LOCK || sessionEvent == NativeMethods.WTS_SESSION_LOGOFF)
                {
                    HideForPrivacy();
                    handled = true;
                }
            }

            return IntPtr.Zero;
        }

        public void ToggleVisibility()
        {
            if (IsVisible)
            {
                HideForPrivacy();
            }
            else
            {
                ShowFromHidden();
            }
        }

        public void HideForPrivacy()
        {
            if (!IsVisible)
            {
                return;
            }

            if (_historyWindow != null)
            {
                _historyWindow.Close();
                _historyWindow = null;
            }

            ViewModel?.OnPrivacyHidden();

            _hiddenOtherWindows.Clear();
            foreach (Window window in Application.Current.Windows)
            {
                if (!ReferenceEquals(window, this) && window.IsVisible)
                {
                    _hiddenOtherWindows.Add(window);
                    window.Hide();
                }
            }

            Hide();
        }

        public void ShowFromHidden()
        {
            if (!IsVisible)
            {
                Show();
            }

            foreach (var window in _hiddenOtherWindows)
            {
                try
                {
                    window.Show();
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "恢复窗口失败");
                }
            }
            _hiddenOtherWindows.Clear();

            Activate();
        }

        public void ToggleHistory()
        {
            if (!IsVisible)
            {
                return;
            }

            if (_historyWindow is { IsVisible: true })
            {
                _historyWindow.Close();
                return;
            }

            OpenHistory();
        }

        private void OpenHistory()
        {
            if (ViewModel == null)
            {
                return;
            }

            if (_historyWindow != null)
            {
                _historyWindow.Close();
                _historyWindow = null;
            }

            var window = new HistoryWindow(ViewModel);
            _historyWindow = window;
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_historyWindow, window))
                {
                    _historyWindow = null;
                }
            };
            window.Show();
            window.Activate();
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Tab &&
                Keyboard.FocusedElement is not System.Windows.Controls.TextBox)
            {
                ToggleHistory();
                e.Handled = true;
            }
        }

        private void MenuItem_History_Click(object sender, RoutedEventArgs e)
        {
            ToggleHistory();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel?.IsDoNotDisturb == true)
            {
                return;
            }

            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void Window_LocationChanged(object sender, System.EventArgs e)
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.UpdatePosition(this);
            }
        }

        private void InputTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is MainWindowViewModel vm)
            {
                if (vm.SendMessageCommand.CanExecute())
                {
                    vm.SendMessageCommand.Execute();
                }
            }
        }

        private void MenuItem_Hide_Click(object sender, RoutedEventArgs e)
        {
            HideForPrivacy();
        }

        private void MenuItem_Exit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        private void MenuItem_Gobang_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel?.IsDoNotDisturb == true)
            {
                return;
            }

            var gobangWindow = new GobangWindow();
            gobangWindow.Show();
        }

        private void ChatBubble_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel?.IsDoNotDisturb == true)
            {
                e.Handled = true;
                return;
            }

            if (DataContext is MainWindowViewModel vm)
            {
                vm.BubbleClickCommand.Execute();
            }
            e.Handled = true;
        }

        private void PetImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel?.IsDoNotDisturb == true)
            {
                e.Handled = true;
                return;
            }

            if (e.ClickCount == 2)
            {
                if (DataContext is MainWindowViewModel vm)
                {
                    vm.ToggleBubbleCommand.Execute();
                }
            }
            else if (DataContext is MainWindowViewModel vm)
            {
                vm.BubbleClickCommand.Execute();
            }
        }
    }
}
