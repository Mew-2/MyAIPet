using System;
using System.IO;
using System.Threading;
using System.Windows;
using MyAIPet.Services;
using MyAIPet.Services.Interfaces;
using MyAIPet.ViewModels;
using MyAIPet.Views;
using Serilog;

namespace MyAIPet
{
    public partial class App : PrismApplication
    {
        private const string SingleInstanceMutexName = "MyAIPet.SingleInstance";
        private const string ShowEventName = "MyAIPet.ShowEvent";

        private Mutex? _singleInstanceMutex;
        private EventWaitHandle? _showEvent;

        public App()
        {
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File("logs/app.txt", rollingInterval: RollingInterval.Day)
                .WriteTo.Debug()
                .CreateLogger();
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out var createdNew);
            if (!createdNew)
            {
                try
                {
                    EventWaitHandle.OpenExisting(ShowEventName).Set();
                }
                catch
                {
                    // 已有实例尚未注册唤醒事件时直接退出即可
                }

                Shutdown();
                return;
            }

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            StartShowListener(_showEvent);
            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.CloseAndFlush();
            _showEvent?.Dispose();
            _singleInstanceMutex?.Dispose();
            base.OnExit(e);
        }

        private void StartShowListener(EventWaitHandle showEvent)
        {
            var listener = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        if (!showEvent.WaitOne())
                        {
                            return;
                        }
                    }
                    catch
                    {
                        return;
                    }

                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (MainWindow is Views.MainWindow window)
                        {
                            window.ShowFromHidden();
                        }
                    }));
                }
            })
            {
                IsBackground = true,
                Name = "MyAIPet.ShowListener"
            };
            listener.Start();
        }

        protected override Window CreateShell()
        {
            return Container.Resolve<MainWindow>();
        }

        protected override void RegisterTypes(IContainerRegistry containerRegistry)
        {
            var resourcesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources");
            containerRegistry.RegisterSingleton<IAnimationService>(() => new AnimationService(resourcesPath));

            var backendUrl = AppConfig.BackendUrl;
            var chatService = new BackendChatService(backendUrl);
            containerRegistry.RegisterSingleton<IChatService>(() => chatService);
            Log.Information("已配置后端聊天服务 ({BackendUrl})", backendUrl);

            containerRegistry.Register<MainWindowViewModel>();
            containerRegistry.Register<ChatBubbleViewModel>();
        }
    }
}
