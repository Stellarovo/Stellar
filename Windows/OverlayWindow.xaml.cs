using StellarWatch.Controls;
using StellarWatch.Interception;
using StellarWatch.Interception.Modules;
using StellarWatch.Interception.PacketProviders;
using StellarWatch.Utility;
using StellarWatch.Windows;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

using static System.Net.Mime.MediaTypeNames;

using Path = System.Windows.Shapes.Path;



// 文件职责：游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows
{
    
    // 类型说明：游戏内信息悬浮窗口；根据游戏前台窗口和模块状态动态显示激活计时及副本信息。
    public partial class OverlayWindow : Window
    {
        
        // 字段说明：设置窗口强制显示标志：供配置过程中临时显示悬浮层，不完全依赖游戏窗口焦点判断。
        public static bool ForceShowForSettings = false;
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        // 成员说明：窗口坐标查询接口：从 user32.dll 读取 Destiny 2 游戏窗口在屏幕上的矩形边界，供悬浮层定位。
        public static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);
        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：Win32 GetWindowRect 返回的窗口矩形坐标结构，Left/Top/Right/Bottom 均为屏幕像素坐标。
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
        
        
        // 代码作用：窗口句柄创建后调用 Win32 窗口样式接口，设置悬浮层需要的置顶/透明等扩展样式。
        // 软件位置：该成员归属「游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。」组件，是该组件在软件运行流程中的具体实现。
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            const int WS_EX_TOOLWINDOW = 0x00000080;
            const int WS_EX_TRANSPARENT = 0x00000020;
            const int GWL_EXSTYLE = -20;

            [DllImport("user32.dll")]
            static extern int GetWindowLong(IntPtr hwnd, int index);

            [DllImport("user32.dll")]
            static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

            var hwnd = new WindowInteropHelper(this).Handle;
            var extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);
        }



        DispatcherTimer timer;
        PacketModuleBase m;
        XboxProvider provider;
        TimeSpan delta = TimeSpan.FromSeconds(0.5);
        
        
        // 代码作用：初始化悬浮层窗口、定时刷新器和窗口跟随状态，并根据主窗口设置安排初次显示。
        // 软件位置：该成员归属「游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。」组件，是该组件在软件运行流程中的具体实现。
        public OverlayWindow()
        {
            InitializeComponent();
            Opacity = 0;
            Visibility = Visibility.Collapsed;
            ShowActivated = false;          
            provider = InterceptionManager.GetProvider("Xbox") as XboxProvider;
            Topmost = true;
            timer = new DispatcherTimer();
            timer.Tick += Tick;
            timer.Interval = delta;
            timer.Start();
            Closed += (s, e) => timer.Stop();
            if (!CheckGameFocus(true))
            Visibility = Visibility.Collapsed;
        }

        
        
        // 代码作用：悬浮层刷新循环：检查游戏窗口焦点和位置，随后更新模块列表与实例计时信息。
        // 软件位置：该成员归属「游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。」组件，是该组件在软件运行流程中的具体实现。
        private async void Tick(object? sender, EventArgs e)
        {
            if (!CheckGameFocus())
            {
                this.Opacity = 0;
                Visibility = Visibility.Collapsed;
                timer.Interval = TimeSpan.FromSeconds(0.3);
                return;
            }
            if (!TryFollowWindow())
            {
                this.Opacity = 0;
                Visibility = Visibility.Collapsed;
                timer.Interval = TimeSpan.FromSeconds(0.3);
                return;
            }

            CheckModules();
            CheckInstanceTimer();

            if (Visibility == Visibility.Collapsed)
            {
                D2CharacterTracker.Update();
                this.Opacity = 1;
                this.Visibility = Visibility.Visible;   
                timer.Interval = delta;
            }
        }



        static Process cachedProcess;
        const string targetProcessName = "destiny2";
        static bool LastGameFocusResult = false;
        static DateTime lastCheckTime = DateTime.MinValue;
        
        
        // 代码作用：判断当前前台窗口是否属于 Destiny 2；通过进程句柄缓存结果并限制重复检查频率。
        // 软件位置：该成员归属「游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。」组件，是该组件在软件运行流程中的具体实现。
        public static bool CheckGameFocus(bool skipCheck = false)
        {
            
        
        if (ForceShowForSettings)
            return true;
        if (!skipCheck && DateTime.Now - lastCheckTime < TimeSpan.FromSeconds(0.2))
            return LastGameFocusResult;

        lastCheckTime = DateTime.Now;

        
        if (cachedProcess == null || cachedProcess.HasExited)
        {
            var processes = Process.GetProcessesByName(targetProcessName);
            if (!processes.Any())
            {
                cachedProcess = null;
                return LastGameFocusResult = false;
            }
            cachedProcess = processes.First();
        }

        
        IntPtr foregroundWindow = GetForegroundWindow();
        if (foregroundWindow == IntPtr.Zero)
            return LastGameFocusResult = false;

        GetWindowThreadProcessId(foregroundWindow, out uint foregroundPid);
        if (foregroundPid != (uint)cachedProcess.Id)
            return LastGameFocusResult = false;

            return LastGameFocusResult = true;
        }

        
        
        // 代码作用：读取游戏窗口矩形并调整悬浮层的位置/大小，使覆盖层与游戏窗口保持相对对齐。
        // 软件位置：该成员归属「游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。」组件，是该组件在软件运行流程中的具体实现。
        public bool TryFollowWindow()
        {
            if (cachedProcess != null && !cachedProcess.HasExited && cachedProcess.MainWindowHandle != IntPtr.Zero && GetWindowRect(cachedProcess.MainWindowHandle, out var rect))
            {
                

                double h_base = 1440d;
                double w_base = 2560d;
                var ratio_base = w_base / h_base;

                var dpi = VisualTreeHelper.GetDpi(this);
                double win_h = (rect.Bottom - rect.Top) / dpi.DpiScaleY;
                double win_w = (rect.Right - rect.Left) / dpi.DpiScaleX;
                var ratio = win_w / win_h;
                
                double x_multiplier = win_w / w_base;
                double y_multiplier = win_h / h_base;

                double yoffset = 0;
                double xoffset = 0;

                
                if (ratio > ratio_base) xoffset += (win_w - win_h * ratio_base) / 2;
                if (ratio < ratio_base) yoffset += (win_h - win_w / ratio_base) / 2;
                
                var scalePercent = 1d + (Math.Clamp(Config.Instance.Settings.Overlay_ScalePercent, 0, 100) - 1) * 0.01d;

                
                Width = ((win_w - xoffset * 2) / 4) * scalePercent;
                Height = ((win_h - yoffset * 2) / 4) * scalePercent;

                Left = rect.Left / dpi.DpiScaleX + xoffset + 118 * (win_w - xoffset * 2) / w_base * scalePercent + Config.Instance.Settings.Overlay_LeftOffset;
                Top = rect.Top / dpi.DpiScaleY + yoffset + ((win_h - yoffset * 2) * 3 / 4) - Config.Instance.Settings.Overlay_BottomOffset;

                Scale.ScaleX = ((win_w - xoffset * 2) / w_base) * scalePercent;
                Scale.ScaleY = ((win_h - yoffset * 2) / h_base) * scalePercent;
                return true;
            }
            return false;
        }



        Dictionary<PacketModuleBase, EnabledModuleTimer> modules = new();
        
        
        // 代码作用：从模块注册表收集需要展示的活动模块，并同步到悬浮层中的计时控件列表。
        // 软件位置：该成员归属「游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。」组件，是该组件在软件运行流程中的具体实现。
        private void CheckModules()
        {
            foreach (var m in InterceptionManager.Modules)
            {
                var c = modules.ContainsKey(m);
                var e = m.IsEnabled;
                var a = m.IsActivated;

                
                if (c)
                {
                    var ui = modules[m];

                    if (!m.Togglable && Config.Instance.Settings.Overlay_DisplayOnlyTogglable && !a)
                    {
                        modules.Remove(m);
                        ui.ElementFadeOut();
                        Task.Run(async () =>
                        {
                            await Task.Delay(TimeSpan.FromSeconds(0.2));
                            Dispatcher.Invoke(() => Modules.Children.Remove(ui));
                        });
                        continue;
                    }

                    
                    if (!e)
                    {
                        modules.Remove(m);
                        ui.ElementFadeOut();
                        Task.Run(async () =>
                        {
                            await Task.Delay(TimeSpan.FromSeconds(0.2));
                            Dispatcher.Invoke(() => Modules.Children.Remove(ui));
                        });
                        continue;
                    }

                    
                    if (m.Togglable || !Config.Instance.Settings.Overlay_DisplayOnlyTogglable)
                    {
                        ui.UpdateTimer();
                        continue;
                    }
                }

                if (!m.Togglable && Config.Instance.Settings.Overlay_DisplayOnlyTogglable && !m.IsActivated)
                {
                    continue;
                }

                
                if (!c && e)
                {
                    var ui = new EnabledModuleTimer(m.Name) { Visibility = Visibility.Hidden };
                    modules.Add(m, ui);
                    Modules.Children.Add(ui);
                    ui.ElementFadeIn();
                }
            }
        }
        
        
        // 代码作用：读取 Xbox Provider 的实例持续时间及活动统计，更新悬浮层中的副本/活动计时显示。
        // 软件位置：该成员归属「游戏悬浮层逻辑：检测游戏前台状态、跟随游戏窗口位置，并刷新活动模块计时器与副本计时信息。」组件，是该组件在软件运行流程中的具体实现。
        private void CheckInstanceTimer()
        {
            if (D2CharacterTracker.RaidsCount > 0)
            {
                RaidLabel.Content = $"{D2CharacterTracker.RaidsCount}";
                Raid.ElementFadeIn();
            }
            else
            {
                Raid.ElementFadeOut();
            }


            if (Config.Instance.Settings.Overlay_ShowTime)
            {
                Timer.Content = DateTime.Now.ToString("hh':'mm':'ss");
                Timer.ElementFadeIn();
            }
            else 
            {
                if (!provider.IsEnabled || !Config.Instance.Settings.Overlay_ShowTimer)
                {
                    Timer.ElementFadeOut();
                    return;
                }

                var duration = provider.InstanceDuration();
                if (duration == TimeSpan.Zero)
                {
                    Timer.ElementFadeOut();
                    return;
                }

                Timer.Content = duration.ToString("hh':'mm':'ss");
                Timer.ElementFadeIn();

                if (duration > TimeSpan.FromSeconds(30) && (Timer.Opacity < 0.5 || Timer.Visibility != Visibility.Visible))
                {
                    Timer.Opacity = 1;
                    Timer.Visibility = Visibility.Visible;
                }
            }
        }
    }
}
