using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using StellarWatch.Interception;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media;
using System.Windows.Threading;
using StellarWatch.Controls;
using StellarWatch.Windows.Controls;
using System.ComponentModel;
using StellarWatch.Windows;
using StellarWatch.Interception.Modules;
using StellarWatch.Utility;
using System.Windows.Media.Effects;
using System.Diagnostics;
using System.Windows.Forms;
using Application = System.Windows.Application;
using System.Windows.Controls;



// 文件职责：主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：主窗口按钮事件的分文件实现；此文件只补充事件处理函数，不创建第二个 MainWindow 类型。
    public partial class MainWindow : Window
    {
        
        
        // 代码作用：音量滑块变化时更新全局音量，并同步调整所有模块启用/关闭音效的播放音量。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (Config.Instance.Volume != VolumeSlider.Value)
            {
                Config.Instance.Volume = VolumeSlider.Value;
                InterceptionManager.Modules.ForEach(module =>
                {
                    module.DisableSound.Volume =
                    module.EnableSound.Volume = Config.Instance.Volume / 100d;
                });
            }
        }

        // 成员说明：最近模块选择时间：记录模块选择交互发生时间，供事件处理逻辑限制过快的重复切换。
        DateTime lastModuleSelection = DateTime.MinValue;
        
        
        // 代码作用：切换到模块选择页：隐藏顶部和设置面板，并按网格顺序逐个淡入模块图标。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void ModuleSelectionClick(object sender, RoutedEventArgs e)
        {
            if (DateTime.Now - lastModuleSelection < TimeSpan.FromSeconds(0.5))
                return;

            lastModuleSelection = DateTime.Now;
            var time = TimeSpan.FromSeconds(0.3);
            DescriptionPanel.Visibility = Visibility.Collapsed;

            TopBlock.ElementFadeOut(time);
            ModuleSettingsBorder.ElementFadeOut(time);
            ModuleSelection.ElementFadeIn(time);

            int i = 0;
            int j = 0;
            foreach (var c in ModuleSelection.Children)
            {
                if (c is WindowControlButton b)
                {
                    var sum = i + j;
                    b.Visibility = Visibility.Hidden;
                    Dispatcher.BeginInvoke(async () =>
                    {
                        await Task.Delay(sum * TimeSpan.FromSeconds(0.15));
                        b.ElementFadeIn(TimeSpan.FromSeconds(0.4));
                    });

                    i++;
                    if (i == 4)
                    {
                        j++;
                        i = 0;
                    }
                }
            }
        }

        
        
        // 代码作用：选择某个模块图标后更新当前模块名、刷新该模块的设置项并返回主界面。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void NewModuleClicked(object sender, RoutedEventArgs e)
        {
            var time = TimeSpan.FromSeconds(0.3);

            var moduleButton = sender as WindowControlButton;
            Config.Instance.CurrentModule = moduleButton.Name.Replace("_", " ");
            UpdateSelectedModule();

            TopBlock.ElementFadeIn(time);
            ModuleSettingsBorder.ElementFadeIn(time);
            ModuleSelection.ElementFadeOut(time);
        }

        
        
        // 代码作用：展开或收起当前模块说明文本区域。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Description_Click(object sender, RoutedEventArgs e)
        {
            if (DescriptionPanel.Visibility == Visibility.Visible)
            {
                DescriptionPanel.ElementDisappear();
            }
            else
            {
                DescriptionPanel.ElementAppear();
            }
        }

        private LogsViewer? _logsWindow;
        private bool _logsWindowOpening;
        private bool _closeLogsWhenOpened;

        
        
        // 代码作用：打开或关闭独立日志窗口；用 STA 线程运行 WPF 窗口，并处理窗口正在创建时再次点击的情况。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void LogButtonClick(object sender, RoutedEventArgs e)
        {
            if (_logsWindow != null)
            {
                var log = _logsWindow;
                log.Dispatcher.BeginInvoke(new Action(log.Close));
                return;
            }

            if (_logsWindowOpening)
            {
                _closeLogsWhenOpened = true;
                return;
            }

            _logsWindowOpening = true;
            Thread thread = new Thread(() =>
            {
                var log = new LogsViewer() { WindowStartupLocation = WindowStartupLocation.CenterScreen };
                log.Closed += (sender2, e2) =>
                {
                    this.Dispatcher.BeginInvoke(() =>
                    {
                        if (ReferenceEquals(_logsWindow, log))
                            _logsWindow = null;
                    });
                    log.Dispatcher.InvokeShutdown();
                };

                this.Dispatcher.Invoke(() =>
                {
                    _logsWindow = log;
                    _logsWindowOpening = false;
                    if (_closeLogsWhenOpened)
                    {
                        _closeLogsWhenOpened = false;
                        log.Dispatcher.BeginInvoke(new Action(log.Close));
                    }
                });

                log.Show();
                Dispatcher.Run();
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
        }

        
        
        // 代码作用：通过当前进程主窗口与 WPF Application 退出应用程序。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void ExitButtonClick(object sender, RoutedEventArgs e)
        {
            Process.GetCurrentProcess().CloseMainWindow();
            Application.Current.Shutdown();
        }

        
        
        // 代码作用：将主窗口最小化到系统托盘，隐藏任务栏按钮并创建托盘右键退出菜单。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void TrayButtonClick(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
            this.ShowInTaskbar = false;
            

            tbIcon.ContextMenu = new System.Windows.Controls.ContextMenu()
            {
                Items =
                {
                    new System.Windows.Controls.MenuItem()
                    {
                        Header = "Exit",
                        Command = new ExitCommand()
                    }
                }
            };
            tbIcon.Visibility = Visibility.Visible;
            tbIcon.TrayMouseDoubleClick += TrayIconClick;
            tbIcon.TrayRightMouseDown += TrayIconRightClick;
        }

        
        
        // 代码作用：响应托盘图标右键操作并打开托盘上下文菜单。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void TrayIconRightClick(object? sender, EventArgs e)
        {
            if (sender is TaskbarIcon icon)
            {
                icon.ContextMenu.IsOpen = true;
            }
        }

        
        
        // 代码作用：响应托盘图标双击，恢复主窗口和任务栏显示，并隐藏托盘图标。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void TrayIconClick(object? sender, EventArgs e)
        {
            this.WindowState = WindowState.Normal;
            this.ShowInTaskbar = true;
            var old = this.Topmost;
            this.Topmost = true;
            this.Topmost = old;

            if (sender is TaskbarIcon icon)
            {
                icon.Visibility = Visibility.Hidden;
                icon.TrayMouseDoubleClick -= TrayIconClick;
            }
        }

        
        
        // 代码作用：展开或收起主窗口右侧的垂直音量滑块。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void SoundButtonClick(object sender, RoutedEventArgs e)
        {
            if (VolumeSlider.Visibility == Visibility.Visible)
            {
                VolumeSlider.ElementFadeOut();
            }
            else
            {
                VolumeSlider.ElementFadeIn();
            }
        }

        private ServiceWindow? _serviceWindow;

        
        
        // 代码作用：创建或关闭设置窗口；打开时将其定位在主窗口右侧，并跟踪窗口关闭状态。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void ServiceWindowButtonClick(object sender, RoutedEventArgs e)
        {
            if (_serviceWindow != null)
            {
                _serviceWindow.Close();
                return;
            }

            var app = new ServiceWindow()
            {
                Left = this.Left + this.Width + 4,
                Top = this.Top
            };
            _serviceWindow = app;
            app.Closed += (sender2, e2) =>
            {
                if (ReferenceEquals(_serviceWindow, app))
                    _serviceWindow = null;
            };
            app.Show();
        }

        private AhkManagerWindow? _ahkWindow;
        private LoadoutSwitcherWindow? _loadoutSwitcherWindow;

        // 由配装设置快捷键打开独立窗口；复用实例，避免重复创建。
        public void ShowLoadoutSwitcherWindow()
        {
            if (_loadoutSwitcherWindow != null)
            {
                if (_loadoutSwitcherWindow.WindowState == WindowState.Minimized)
                    _loadoutSwitcherWindow.WindowState = WindowState.Normal;
                _loadoutSwitcherWindow.Activate();
                return;
            }

            var window = new LoadoutSwitcherWindow
            {
                Owner = this,
                Left = this.Left + this.Width + 4,
                Top = this.Top
            };
            _loadoutSwitcherWindow = window;
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_loadoutSwitcherWindow, window))
                    _loadoutSwitcherWindow = null;
            };
            window.Show();
        }


        
        
        // 代码作用：创建或关闭 AHK 管理窗口；窗口定位在主窗口右侧并复用同一实例引用。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        // 配装切换入口位于主窗口 AHK 图标正下方；点击时切换独立窗口的显示状态。
        private void LoadoutSwitcherClick(object sender, RoutedEventArgs e)
        {
            if (_loadoutSwitcherWindow != null)
            {
                _loadoutSwitcherWindow.Close();
                return;
            }

            ShowLoadoutSwitcherWindow();
        }

        private void AhkClick(object sender, RoutedEventArgs e)
        {
            if (_ahkWindow != null)
            {
                _ahkWindow.Close();
                return;
            }

            var app = new AhkManagerWindow()
            {
                Left = this.Left + this.Width + 4,
                Top = this.Top
            };
            _ahkWindow = app;
            app.Closed += (sender2, e2) =>
            {
                if (ReferenceEquals(_ahkWindow, app))
                    _ahkWindow = null;
            };
            app.Show();
        }

        
        
        // 代码作用：切换主窗口 Topmost 属性，并同步图钉按钮的高亮颜色。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PinClick(object sender, RoutedEventArgs e)
        {
            this.Topmost = !this.Topmost;
            Pin.FillColor = Topmost ? Pin.GlowColor : (SolidColorBrush)Application.Current.FindResource("InactiveColor");
        }

        
        
        // 代码作用：创建或关闭游戏悬浮层窗口，并根据是否存在悬浮层更新工具栏图标颜色。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayClick(object sender, RoutedEventArgs e)
        {
            if (overlay == null)
            {
                
                overlay = new OverlayWindow();
                overlay.Opacity = 0;
                overlay.Visibility = Visibility.Collapsed;
                overlay.Show();   
            }
            else
            {
                overlay.Close();
                overlay = null;
            }

            Overlay.FillColor = overlay != null ? Pin.GlowColor : (SolidColorBrush)Application.Current.FindResource("InactiveColor");
        }

        
        
        // 代码作用：根据模块启用复选框启动或停止当前模块监听，并同步模块选择图标的常驻高亮状态。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void CurrentModuleToggle(object sender, RoutedEventArgs e)
        {
            var b = FindName(CurrentModuleName.Replace(" ", "_")) as WindowControlButton;
            if (ModuleCheckbox.Checked)
            {
                CurrentModule.StartListening();
                b.stayActive = true;
                b.Border_MouseEnter();
            }
            else
            {
                CurrentModule.StopListening();
                b.stayActive = false;
                b.Border_MouseLeave();
            }
        }

        
        
        // 代码作用：处理 PVE 出站拦截复选框；只有模块已启用时才切换对应子开关。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PveOutCBClick(object sender, RoutedEventArgs e)
        {
            var m = CurrentModule as PveModule;
            if (m.IsEnabled)
            {
                m.ToggleSwitch(ref PveModule.Outbound);
            }
        }

        
        
        // 代码作用：处理 PVE 入站拦截复选框；只有模块已启用时才切换对应子开关。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PveInCBClick(object sender, RoutedEventArgs e)
        {
            var m = CurrentModule as PveModule;
            if (m.IsEnabled)
            {
                m.ToggleSwitch(ref PveModule.Inbound);
            }
        }

        
        
        // 代码作用：处理 PVE 慢速入站选项，并调用模块统一状态切换方法。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PveSlowInCBClick(object sender, RoutedEventArgs e)
        {
            var m = CurrentModule as PveModule;
            if (m.IsEnabled)
            {
                m.ToggleSwitch(ref PveModule.SlowInbound);
            }
        }

        
        
        // 代码作用：处理 PVE 慢速出站选项，并调用模块统一状态切换方法。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PveSlowOutCBClick(object sender, RoutedEventArgs e)
        {
            var m = CurrentModule as PveModule;
            if (m.IsEnabled)
            {
                m.ToggleSwitch(ref PveModule.SlowOutbound);
            }
        }

        
        
        // 代码作用：保存 PVE 自动重同步设置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PveResyncCBClick(object sender, RoutedEventArgs e)
        {
            PveModule.AutoResync = PveResyncCB.Checked;
            Config.Save();
        }

        
        
        // 代码作用：保存 PVE 自动缓存设置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PveBufferCBClick(object sender, RoutedEventArgs e)
        {
            PveModule.Buffer = PveBufferCB.Checked;
            Config.Save();
        }

        
        
        // 代码作用：处理 PVP 出站拦截选项，并委托 PvpModule 更新内部状态。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PvpOutCBClick(object sender, RoutedEventArgs e)
        {
            var m = CurrentModule as PvpModule;
            if (m.IsEnabled)
            {
                m.ToggleSwitch(ref PvpModule.Outbound);
            }
        }

        
        
        // 代码作用：处理 PVP 入站拦截选项，并委托 PvpModule 更新内部状态。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PvpInCBClick(object sender, RoutedEventArgs e)
        {
            var m = CurrentModule as PvpModule;
            if (m.IsEnabled)
            {
                m.ToggleSwitch(ref PvpModule.Inbound);
            }
        }

        
        
        // 代码作用：保存 PVP 自动重同步设置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PvpResyncCBClick(object sender, RoutedEventArgs e)
        {
            PvpModule.AutoResync = PvpResyncCB.Checked;
            Config.Save();
        }
        
        
        
        // 代码作用：保存 PVP 缓存设置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void PvpBufferCBClick(object sender, RoutedEventArgs e)
        {
            PvpModule.Buffer = PvpBufferCB.Checked;
            Config.Save();
        }

        
        
        // 代码作用：保存 30K 实例模块的缓存开关。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void InstBufferCBClick(object sender, RoutedEventArgs e)
        {
            InstanceModule.Buffer = InstBufferCB.Checked;
            Config.Save();
        }

        
        
        // 代码作用：切换 Multishot 的玩家模式，并保存配置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void MS_PlayersClick(object sender, RoutedEventArgs e)
        {
            MultishotModule.PlayersMode = MS_PVP.Checked;
            Config.Save();
        }

        
        
        // 代码作用：切换 Multishot 的射击数据包检测选项，并保存配置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void MS_DetectClick(object sender, RoutedEventArgs e)
        {
            MultishotModule.WaitShot = MS_DETECT.Checked;
            Config.Save();
        }

        
        
        // 代码作用：更新 Multishot 入站开关及其模块设置字典，并保存配置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void MS_InboundClick(object sender, RoutedEventArgs e)
        {
            Config.GetNamed(CurrentModuleName).Settings["Inbound"] = MS_INBOUND.Checked;
            MultishotModule.Inbound = MS_INBOUND.Checked;
            Config.Save();
        }

        
        
        // 代码作用：更新 Multishot 出站开关及其模块设置字典，并保存配置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void MS_OutboundClick(object sender, RoutedEventArgs e)
        {
            Config.GetNamed(CurrentModuleName).Settings["Outbound"] = MS_OUTBOUND.Checked;
            MultishotModule.Outbound = MS_OUTBOUND.Checked;
            Config.Save();
        }

        
        
        // 代码作用：切换 Multishot 是否作为可切换计时模块；关闭此属性时强制结束模块并移除主界面计时卡片。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void MS_TogglableClick(object sender, RoutedEventArgs e)
        {
            Config.GetNamed(CurrentModuleName).Settings["Togglable"] = MS_TOGGLABLE.Checked;
            (CurrentModule as MultishotModule).Togglable = MS_TOGGLABLE.Checked;
            if (!MS_TOGGLABLE.Checked)
            {
                (CurrentModule as MultishotModule).ForceDisable();
                var d = DisplayModules.FirstOrDefault(x => x.ModuleName == CurrentModuleName);
                Dispatcher.BeginInvoke(async () =>
                {
                    d.ElementDisappear();
                    await Task.Delay(animationTime);
                    DisplayModules.Remove(d);
                });
            }

            Config.Save();
        }

        
        
        // 代码作用：更新 API Block 自动停用选项并保存配置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void API_DisableClick(object sender, RoutedEventArgs e)
        {
            ApiModule.Disable = API_Disable.Checked;
            Config.Save();
        }

        
        
        // 代码作用：更新 API Block 缓存选项并保存配置。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void API_BufferClick(object sender, RoutedEventArgs e)
        {
            ApiModule.Buffer = API_Buffer.Checked;
            Config.Save();
        }

        
        
        // 代码作用：让鼠标滚轮按 Slider.TickFrequency 增减数值，并标记事件已处理，避免滚轮继续传递。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Slider_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is Slider s)
            {
                s.Value += e.Delta > 0 ? s.TickFrequency : -s.TickFrequency;
                e.Handled = true;
            }
        }

        
        
        // 代码作用：将 Multishot 时间滑块值按 0.05 秒步长取整并限制在允许区间，同时更新界面文本。
        // 软件位置：该成员归属「主窗口交互事件集合：处理模块切换、日志/设置/AHK 窗口、托盘、悬浮层及 PVE/PVP/Multishot 设置按钮事件。」组件，是该组件在软件运行流程中的具体实现。
        private void MS_MaxTimeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            MS_MaxTimeSlider.Value = MultishotModule.MaxTime = Math.Clamp(Math.Round(e.NewValue /  0.05) * 0.05, 0.5, 1.8);

            var formatted = MS_MaxTimeSlider.Value.ToString("G").Replace(',', '.');
            var i = formatted.IndexOf("000");
            if (i >= 0)
            {
                formatted = formatted[0..i];
                if (formatted[^1] == '.')
                    formatted = formatted[0..^2];
            }
            MS_MaxTime.Content = $"{formatted}sec";
        }
    }
}
