using Hardcodet.Wpf.TaskbarNotification;

using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.Logging;

using StellarWatch.Controls;
using StellarWatch.Database;
using StellarWatch.Interception;
using StellarWatch.Interception.Modules;
using StellarWatch.Models;
using StellarWatch.Utility;
using StellarWatch.Windows;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;

using WindivertDotnet;

using Application = System.Windows.Application;



// 文件职责：主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：Stellar 主窗口控制器；连接主界面 XAML、各网络模块、配置、输入监听、悬浮层和子窗口。
    public partial class MainWindow : Window
    {
        
        // 字段说明：主窗口单例引用：模块需要刷新 WPF 控件或播放声音时，通过 Dispatcher 回到主窗口 UI 线程。
        public static MainWindow Instance { get; private set; }
        // 成员说明：身份检查器实例：保存启动阶段传入的应用身份信息，主窗口据此设置标题和权限相关显示。
        public IdentityChecker Checker { get; private set; }
        public DateTime AppStart = DateTime.Now;
        TimeSpan animationTime = TimeSpan.FromSeconds(0.5);
        
        
        // 字段说明：顶部激活模块集合：绑定到 XAML ItemsControl，主窗口按模块激活状态动态添加/移除计时标签。
        public ObservableCollection<EnabledModuleTimer> DisplayModules { get; set; } = new ObservableCollection<EnabledModuleTimer>();
        // 成员说明：全局输入监听器实例：负责安装/释放键鼠 Hook，并将事件送入主窗口快捷键处理流程。
        KeyListener inputListener { get; set; }


        

        
        // 字段说明：当前选择的模块名，从 Config.Instance 读取；其值决定设置区绑定的模块对象。
        public string CurrentModuleName => Config.Instance.CurrentModule;
        // 成员说明：当前模块对象：使用当前模块名称从 InterceptionManager 获取对应模块实例，供设置区读写状态。
        private PacketModuleBase CurrentModule => InterceptionManager.GetModule(CurrentModuleName);
        private List<Keycode> Keybind => Config.GetNamed(CurrentModuleName).Keybind;


        // 成员说明：悬浮层窗口实例：保存主窗口创建的游戏覆盖层对象，供设置、托盘和退出流程切换其显示状态。
        public OverlayWindow overlay { get; set; }

        
        
        public void KeyLogger(LinkedList<Keycode> keycodes) => Logger.Key(String.Join(" + ", keycodes.Select(x => x.ToString().Replace("VK_", ""))));

        
        
        // 代码作用：主窗口关闭后调用 WPF 基类处理，并关闭整个应用程序。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        protected override void OnClosed(EventArgs e)
        {
            LoadoutSwitcherService.Stop();
            base.OnClosed(e);
            Application.Current.Shutdown();
        }

        
        
        // 代码作用：创建主窗口控制器：注册全局异常/退出事件、加载 XAML、启动键鼠监听、初始化模块与 AHK，并安排主界面首轮刷新。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        public MainWindow(IdentityChecker auth)
        {
            AppDomain.CurrentDomain.FirstChanceException += FirstChanceExceptionHandler;
            AppDomain.CurrentDomain.ProcessExit += ProcessExitHandler;

            Logger.Debug(App.ExeDirectory);

            Checker = auth;

            Instance = this;
            DataContext = this;
            Title = Checker.Name;
            InitializeComponent();
            Logger.Info("App started");

            inputListener = new KeyListener();
            if (Config.Instance.Settings.DB_KeyPresses)
                KeyListener.KeysPressed += KeyLogger;

            KeyListener.KeysPressed += AltTabTracker;
            InterceptionManager.Init();
            // 配装入口位于主窗口 AHK 图标下方；它是独立功能窗口，不注册为网络拦截模块。
            LoadoutSwitcherService.Start();
            AhkManager.Init();

            _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                StartupProgressBar.Instance.Close();

                float getBrightness(System.Drawing.Color c)
                {
                    return (c.R * 0.299f + c.G * 0.587f + c.B * 0.114f) / 256f;
                }

                CurrentTime.Content = DateTime.Now.ToString("hh:mm:ss");

                if (!Config.Instance.Settings.Window_DisplayClock)
                    CurrentTime.Visibility = Visibility.Collapsed;
                if (!Config.Instance.Settings.Window_DisplaySpeed)
                    Speed.Visibility = Visibility.Collapsed;
                if (Checker.Type < IdentityChecker.AccessType.Debug)
                    OpenLogs.Visibility = Visibility.Collapsed;
                if (Config.Instance.Settings.Overlay_StartOnLaunch)
                {
                    OverlayClick(null, null);
                    Overlay.Border_MouseEnter(this, null);
                    Overlay.Border_MouseLeave(this, null);
                }


                var accent = System.Windows.Application.Current.Resources["AccentColor"] as SolidColorBrush;

                System.Drawing.Color color = System.Drawing.Color.FromArgb(accent.Color.R, accent.Color.G, accent.Color.B);
                float hue = color.GetHue();
                float saturation = color.GetSaturation();
                float lightness = getBrightness(color) - 0.425f;
                var dimmedAccent = new SolidColorBrush(ExtensionMethods.ColorFromHSL(hue, saturation, lightness));

                int i = 0;
                int j = 0;
                foreach (var m in InterceptionManager.Modules)
                {
                    var button = new WindowControlButton()
                    {
                        
                        FillColor = dimmedAccent,
                        GlowColor = accent,
                        PathData = m.Icon,
                        Name = m.Name.Replace(" ", "_"),
                        stayActive = m.IsEnabled
                    };

                    button.Click += NewModuleClicked;
                    RegisterName(button.Name, button);
                    ModuleSelection.Children.Add(button);
                    Grid.SetRow(button, j);
                    Grid.SetColumn(button, i);

                    i++;
                    if (i == 4)
                    {
                        i = 0;
                        j++;
                    }
                }

                VolumeSlider.Value = Config.Instance.Volume;
                UpdateSelectedModule();

                var t = new DispatcherTimer();
                t.Tick += WindowTick;
                t.Interval = TimeSpan.FromSeconds(0.5);
                t.Start();

                var l = new DispatcherTimer();
                l.Tick += (s, a) => Task.Run(async () =>
                {
                    var a = Checker.Calc;
                });
                l.Interval = TimeSpan.FromSeconds(120);
                l.Start();
            });
        }

        
        
        // 代码作用：监听 Windows/Alt+Tab 组合；发生应用切换时强制刷新游戏前台焦点判断缓存。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        private void AltTabTracker(LinkedList<Keycode> keycodes)
        {
            if (keycodes.Contains(Keycode.VK_LWIN) || (keycodes.Contains(Keycode.VK_LALT) && keycodes.Contains(Keycode.VK_TAB)))
            {
                OverlayWindow.CheckGameFocus(true);
            }
        }

        
        
        // 代码作用：程序退出前刷新 AHK 运行状态、保存上次打开脚本清单和配置，并按设置决定是否自动关闭脚本。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        private void ProcessExitHandler(object? sender, EventArgs e)
        {
            try
            {
                AhkManager.ReloadAhksFromDirectory();
                Config.Instance.LastOpenAhks.Clear();
                Config.Instance.LastOpenAhks.AddRange(AhkManager.Ahks.Where(x => x.Value > 0).Select(x => x.Key));
                Config.Save();
                if (Config.Instance.Settings.AHK_AutoClose)
                {
                    foreach (var ahk in Config.Instance.LastOpenAhks)
                        AhkManager.TryStopAhk(ahk);
                }
             
            }
            catch 
            {
            }
        }
        
        
        
        // 代码作用：记录应用域首次抛出的异常；取消任务作为调试信息处理，其余异常记录类型与堆栈。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        private void FirstChanceExceptionHandler(object sender, FirstChanceExceptionEventArgs e)
        {
            if (e.Exception is TaskCanceledException tc)
            {
                Logger.Debug($"Task cancelled");
                return;
            }
            Logger.Debug($"{e.Exception.GetType().Name}: {e.Exception.StackTrace}");
        }

        
        
        // 代码作用：主界面定时刷新：维护当前激活模块的计时卡片、移除过期卡片，并刷新系统时钟和游戏焦点状态。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        private void WindowTick(object? sender, EventArgs e)
        {
            
            try
            {
                var modules = InterceptionManager.Modules.Where(x => x.Togglable);
                var pairs = modules.Select(x => (module: x, display: DisplayModules.FirstOrDefault(y => y.ModuleName == x.Name))).ToArray();

                foreach (var p in pairs)
                {
                    var display = p.display;
                    if (p.module.IsActivated && display is null)
                    {   
                        var d = new EnabledModuleTimer(p.module.Name) { Visibility = Visibility.Collapsed };
                        DisplayModules.Add(d);
                        Dispatcher.BeginInvoke(() => d.ElementAppear()); 
                    }

                    if (display is not null)
                    {
                        display.UpdateTimer();

                        if (!p.module.IsActivated && DateTime.Now - p.module.StartTime > TimeSpan.FromSeconds(Config.Instance.Settings.Window_TimerDecaySeconds))
                        {
                            Dispatcher.BeginInvoke(async () =>
                            {
                                display.ElementDisappear();
                                await Task.Delay(animationTime);
                                DisplayModules.Remove(display);
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Poll modules: {ex}");
            }

            
            try
            {
                CurrentTime.Content = DateTime.Now.ToString("HH:mm:ss");
                OverlayWindow.CheckGameFocus();
            }
            catch (Exception ex)
            {
                Logger.Error($"Main poll: {ex}");
            }
        }

        
        
        // 代码作用：把当前模块的名称、图标、说明、启用状态和快捷键同步到主界面；并按模块类型显示对应的专属设置面板。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        private void UpdateSelectedModule()
        {
            var targetModule = CurrentModuleName;

            if (CurrentModule is null)
            {
                Config.Instance.CurrentModule = targetModule = InterceptionManager.Modules.First().Name;
            }

            SelectedModuleLabel.Content = targetModule;
            SelectedModuleButton.PathData = CurrentModule.Icon;
            SelectedModuleButton.GlowColor = CurrentModule.Color;
            SelectedModuleButton.RefreshAppearance(null, null);

            Description.Text = CurrentModule.Description;

            KeybindButton.Text = Keybind.Any()
                ? String.Join(" + ", Keybind.Select(x => x.ToString().Replace("VK_", "")))
                : "No keybind";
            ModuleCheckbox.SetState(Config.GetNamed(targetModule).Enabled);

            if (CurrentModule is PveModule)
            {
                PveInCB.SetState(PveModule.Inbound);
                PveOutCB.SetState(PveModule.Outbound);
                PveSlowInCB.SetState(PveModule.SlowInbound);
                PveSlowOutCB.SetState(PveModule.SlowOutbound);

                PveResyncCB.SetState(PveModule.AutoResync);
                PveBufferCB.SetState(PveModule.Buffer);

                PveOutbound.Text = PveModule.OutboundKeybind.Any()
                    ? String.Join(" + ", PveModule.OutboundKeybind.Select(x => x.ToString().Replace("VK_", "")))
                    : "No keybind";
                PveSlowInbound.Text = PveModule.SlowInboundKeybind.Any()
                    ? String.Join(" + ", PveModule.SlowInboundKeybind.Select(x => x.ToString().Replace("VK_", "")))
                    : "No keybind";

                PveSlowOutbound.Text = PveModule.SlowOutboundKeybind.Any()
                    ? String.Join(" + ", PveModule.SlowOutboundKeybind.Select(x => x.ToString().Replace("VK_", "")))
                    : "No keybind";

                PVE_Panel.Visibility = PveInCB.Visibility = Visibility.Visible;
            }
            else
            {
                kbd.Content = "Keybind";
                ActivationGrid.ToolTip = null;
                PVE_Panel.Visibility = PveInCB.Visibility = Visibility.Collapsed;
            }



            if (CurrentModule is PvpModule)
            {
                PvpInCB.SetState(PvpModule.Inbound);
                PvpOutCB.SetState(PvpModule.Outbound);
                PvpResyncCB.SetState(PvpModule.AutoResync);
                PvpBufferCB.SetState(PvpModule.Buffer);

                PvpOutbound.Text = PvpModule.OutboundKeybind.Any()
                    ? String.Join(" + ", PvpModule.OutboundKeybind.Select(x => x.ToString().Replace("VK_", "")))
                    : "No keybind";

                PVP_Panel.Visibility = PvpInCB.Visibility = Visibility.Visible;
            }
            else
            {
                kbd.Content = "Keybind";
                ActivationGrid.ToolTip = null;
                PVP_Panel.Visibility = PvpInCB.Visibility = Visibility.Collapsed;
            }



            
            if (CurrentModule is PvpModule)
            {
                kbd.Content = "DL";
                ActivationGrid.ToolTip = "Block info sent by players";
            }
            if (CurrentModule is PveModule)
            {
                kbd.Content = "DL";
                ActivationGrid.ToolTip = "Block info sent by server";
            }



            if (CurrentModule is MultishotModule ms)
            {
                MS_MaxTimeSlider.Value = MultishotModule.MaxTime;
                MS_DETECT.SetState(MultishotModule.WaitShot);
                MS_PVP.SetState(MultishotModule.PlayersMode);
                MS_INBOUND.SetState(MultishotModule.Inbound);
                MS_OUTBOUND.SetState(MultishotModule.Outbound);
                MS_TOGGLABLE.SetState(ms.Togglable);

                MS_PVPKeybind.Text = MultishotModule.PlayersKeybind.Any()
                    ? String.Join(" + ", MultishotModule.PlayersKeybind.Select(x => x.ToString().Replace("VK_", "")))
                    : "No keybind";

                MULTISHOT_Panel.Visibility = Visibility.Visible;
            }
            else
            {
                MULTISHOT_Panel.Visibility = Visibility.Collapsed;
            }



            if (CurrentModule is ApiModule)
            {
                API_Disable.SetState(ApiModule.Disable);
                API_Buffer.SetState(ApiModule.Buffer);
                API_Panel.Visibility = Visibility.Visible;
            }
            else
            {
                API_Panel.Visibility = Visibility.Collapsed;
            }

            if (CurrentModule is InstanceModule)
            {
                InstBufferCB.SetState(InstanceModule.Buffer);
                INSTANCE_Panel.Visibility = Visibility.Visible;
            }
            else
            {
                INSTANCE_Panel.Visibility = Visibility.Collapsed;
            }
        }


        
        // 成员说明：快捷键录入控件映射：记录每个主窗口快捷键按钮当前采集到的 Keycode，完成录入时写入配置。
        private Dictionary<Controls.Button, List<Keycode>> listening = new ();
        private DateTime lastUpdated = DateTime.MinValue;
        // 成员说明：快捷键录入互斥锁：避免多个快捷键录入过程同时响应同一批全局按键事件。
        private SemaphoreSlim keybindSemaphore = new(1);
        
        
        // 代码作用：进入或退出快捷键录入状态；临时解除模块快捷键订阅，收集当前按键组合，支持 ESC 清空并在录入结束后保存配置。
        // 软件位置：该成员归属「主窗口核心逻辑：初始化模块和输入监听，刷新当前模块参数、顶部计时信息、快捷键录入与程序退出清理。」组件，是该组件在软件运行流程中的具体实现。
        private void KeybindButtonClick(object sender, RoutedEventArgs e)
        {
            if (DateTime.Now - lastUpdated > TimeSpan.FromSeconds(0.15) && keybindSemaphore.CurrentCount > 0)
            {
                var button = sender as Controls.Button;
                keybindSemaphore.Wait();
                bool listen = !listening.ContainsKey(button);

                if (listen)
                {
                    if (button == KeybindButton)
                        listening.Add(button, Keybind);
                    else if (button == PveOutbound)
                        listening.Add(button, PveModule.OutboundKeybind);
                    else if (button == PveSlowInbound)
                        listening.Add(button, PveModule.SlowInboundKeybind);
                    else if (button == MS_PVPKeybind)
                        listening.Add(button, MultishotModule.PlayersKeybind);
                    else if (button == PvpOutbound)
                        listening.Add(button, PvpModule.OutboundKeybind);
                    else if (button == PveSlowOutbound)
                        listening.Add(button, PveModule.SlowOutboundKeybind);
                    
                    
                    if (listening.Count == 1)
                    {
                        InterceptionManager.Modules.ForEach(x => x.UnhookKeybind());
                        KeyListener.KeysPressed += ListeningNewKeybind;
                    }
                    button.ButtonBorder.BorderThickness = new Thickness(1.75);
                    button.ButtonBorder.BorderBrush = Brushes.White;
                    button.ButtonBorder.Effect = new DropShadowEffect()
                    {
                        ShadowDepth = 0,
                        Color = Colors.White,
                        BlurRadius = 8
                    };
                }
                else
                {
                    listening.Remove(button);
                    
                    if (listening.Count == 0)
                    {
                        InterceptionManager.Modules.ForEach(x => x.HookKeybind());
                        KeyListener.KeysPressed -= ListeningNewKeybind;
                    }
                    button.ButtonBorder.BorderThickness = new Thickness(0);
                    button.ButtonBorder.BorderBrush = Brushes.Transparent;
                    button.ButtonBorder.Effect = null;

                    Config.Save();
                }

                keybindSemaphore.Release();
                lastUpdated = DateTime.Now;
            }

            void ListeningNewKeybind(LinkedList<Keycode> keycodes)
            {
                if (keycodes.Count == 1 && keycodes.First.Value == Keycode.VK_LMB)
                    return;

                foreach (var b in listening.Values)
                    b.Clear();

                if (keycodes.Count == 1 && keycodes.First.Value == Keycode.VK_ESC)
                {
                    Dispatcher.Invoke(DispatcherPriority.Background, () =>
                    {
                        foreach (var b in listening.Keys)
                            b.Text = "No keybind";
                    });
                    return;
                }

                foreach (var b in listening.Values)
                    b.AddRange(keycodes);

                Dispatcher.Invoke(DispatcherPriority.Background, () =>
                {
                    try
                    {
                        foreach (var b in listening)
                            b.Key.Text = String.Join(" + ", b.Value.Select(x => x.ToString().Replace("VK_", "")));
                    }
                    catch {}
                });
            }
        }
    }
}
