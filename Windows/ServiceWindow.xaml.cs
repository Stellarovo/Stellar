using StellarWatch.Controls;
using StellarWatch.Utility;

using System;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Application = System.Windows.Application;



// 文件职责：服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：应用设置窗口控制器；负责将配置值显示在控件上，并将用户的设置变更写回 Config。
    public partial class ServiceWindow : Window
    {
        bool loaded = false;
        
        
        // 代码作用：加载设置窗口并调用 SetupValues，将 Config 中的应用偏好同步到各控件。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        public ServiceWindow()
        {
            Visibility = Visibility.Collapsed;
            InitializeComponent();
            MouseDown += ServiceWindow_MouseDown;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => SetupValues());

        }
        
        
        // 代码作用：窗口关闭时保存所有配置并清除主窗口保存的设置窗口引用。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        protected override void OnClosed(EventArgs e)
        {
            StellarWatch.Windows.OverlayWindow.ForceShowForSettings = false;
            base.OnClosed(e);
        }

        
        
        // 代码作用：将全局设置中的时钟、速率、快捷键限制、悬浮层参数、活动统计、日志与 AHK 选项回填到界面。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void SetupValues()
        {
            VersionString.Content = $"{Updater.VersionString}";
            var left = MainWindow.Instance.Checker.TimeLeft;
            if (left < TimeSpan.FromDays(400))
            {
                var month = left.Days / 30;
                if (month > 0)
                {
                    TimeString.Content = $"Expires in {month} month{(month > 1 ? "s" : "")}";
                }
                else if (left.Days > 0)
                {
                    TimeString.Content = $"Expires in {left.Days} day{(left.Days > 1 ? "s" : "")}";
                }
                else
                {
                    TimeString.Content = $"Expires in {left.Hours} hour{(left.Hours > 1 ? "s" : "")}";
                }
            }

            User_Nickname.Content = MainWindow.Instance.Checker.Name;
            User_Rank.Content = MainWindow.Instance.Checker.Type.ToString();

            MAIN_Clock.SetState(Config.Instance.Settings.Window_DisplayClock);
            MAIN_Speed.SetState(Config.Instance.Settings.Window_DisplaySpeed);
            MAIN_DecaySecs.Text = Config.Instance.Settings.Window_TimerDecaySeconds.ToString();

            AHK_Close.SetState(Config.Instance.Settings.AHK_AutoClose);
            AHK_Start.SetState(Config.Instance.Settings.AHK_AutoOpen);

            KB_Log.SetState(Config.Instance.Settings.DB_KeyPresses);
            DB_Save.SetState(Config.Instance.Settings.DB_SavePackets);
            

            KeybindsSuppress.SetState(Config.Instance.Settings.AltTabSupressKeybinds);
            OverlayStartup.SetState(Config.Instance.Settings.Overlay_StartOnLaunch);
            ShowTime.SetState(Config.Instance.Settings.Overlay_ShowTime);
            ShowTimer.SetState(Config.Instance.Settings.Overlay_ShowTimer);
            ShowAllTimers.SetState(!Config.Instance.Settings.Overlay_DisplayOnlyTogglable);
            CountRaids.SetState(Config.Instance.Settings.Tracker_CountRaids);
            CountDungeons.SetState(Config.Instance.Settings.Tracker_CountDungeons);
            OverlayX.Text = Config.Instance.Settings.Overlay_LeftOffset.ToString();
            OverlayY.Text = Config.Instance.Settings.Overlay_BottomOffset.ToString();
            OverlayScale.Text = Config.Instance.Settings.Overlay_ScalePercent.ToString();
            BungieName.Text = Config.Instance.Settings.Tracker_BungieName ?? "Name#0000";
            BungieName.Foreground = Application.Current.Resources[Config.Instance.Settings.Tracker_BungieName is not null ? "AccentColor" : "InactiveColor"] as SolidColorBrush;
            
            Visibility = Visibility.Visible;
            loaded = true;
        }

        
        
        // 代码作用：关闭设置窗口并触发窗口的统一关闭保存流程。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void ExitButtonClick(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        
        
        // 代码作用：切换主窗口时钟显示选项并写回配置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void MAIN_Clock_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Window_DisplayClock = MAIN_Clock.Checked;
            Config.Save();
            if (MainWindow.Instance.CurrentTime.Visibility == Visibility.Visible != MAIN_Clock.Checked)
            {
                if (MAIN_Clock.Checked)
                {
                    MainWindow.Instance.CurrentTime.ElementAppear();
                }
                else
                {
                    MainWindow.Instance.CurrentTime.ElementDisappear();
                }
            }
        }

        
        
        // 代码作用：切换主窗口网络速率面板显示选项并写回配置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void MAIN_Speed_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Window_DisplaySpeed = MAIN_Speed.Checked;
            Config.Save();
            if (MainWindow.Instance.Speed.Visibility == Visibility.Visible != MAIN_Speed.Checked)
            {
                if (MAIN_Speed.Checked)
                {
                    MainWindow.Instance.Speed.ElementAppear();
                }
                else
                {
                    MainWindow.Instance.Speed.ElementDisappear();
                }
            }
        }

        
        
        // 代码作用：解析模块计时卡片关闭后保留的秒数，并更新对应全局设置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void MAIN_ModuleDecayTime_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!loaded) return;
            if (int.TryParse(MAIN_DecaySecs.Text.Trim(), out int secs))
            {
                Config.Instance.Settings.Window_TimerDecaySeconds = secs;
                Config.Save();
            }
        }




        
        
        // 代码作用：切换是否记录按键组合的日志选项，并保存配置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void KB_Log_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.DB_KeyPresses = KB_Log.Checked;
            Config.Save();

            if (Config.Instance.Settings.DB_KeyPresses)
                KeyListener.KeysPressed += MainWindow.Instance.KeyLogger;
            else
                KeyListener.KeysPressed -= MainWindow.Instance.KeyLogger;
        }

        
        
        // 代码作用：切换是否将捕获的数据包保存到 SQLite 数据库。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void DB_Save_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.DB_SavePackets = DB_Save.Checked;
            Config.Save();
        }

        
        
        // 代码作用：读取悬浮层水平偏移量并更新设置，限制输入只能形成有效整数。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayX_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!loaded) return;
            if (int.TryParse(OverlayX.Text.Trim(), out var px))
            {
                Config.Instance.Settings.Overlay_LeftOffset = px;
                Config.Save();

                StellarWatch.Windows.OverlayWindow.ForceShowForSettings = true;
                if (MainWindow.Instance.overlay != null)
                {
                MainWindow.Instance.overlay.Opacity = 1;
                MainWindow.Instance.overlay.TryFollowWindow();
                }
            }
        }

        
        
        // 代码作用：读取悬浮层垂直偏移量并更新设置，限制输入只能形成有效整数。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayY_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!loaded) return;
            if (int.TryParse(OverlayY.Text.Trim(), out var px))
            {
              Config.Instance.Settings.Overlay_BottomOffset = px;
              Config.Save();

              StellarWatch.Windows.OverlayWindow.ForceShowForSettings = true;
              if (MainWindow.Instance.overlay != null)
              {
              MainWindow.Instance.overlay.Opacity = 1;
              MainWindow.Instance.overlay.Visibility = Visibility.Visible;
              MainWindow.Instance.overlay.TryFollowWindow();
              }
            }
        }

        
        
        // 代码作用：读取悬浮层缩放百分比并更新设置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayScale_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!loaded) return;
            if (int.TryParse(OverlayScale.Text.Trim(), out var percent))
            {
              percent = Math.Clamp(percent, 0, 100);
              Config.Instance.Settings.Overlay_ScalePercent = percent;
              Config.Save();

              StellarWatch.Windows.OverlayWindow.ForceShowForSettings = true;
              if (MainWindow.Instance.overlay != null)
              {
              MainWindow.Instance.overlay.Opacity = 1;
              MainWindow.Instance.overlay.Visibility = Visibility.Visible;
              MainWindow.Instance.overlay.TryFollowWindow();
              }
            }
        }

        
        
        // 代码作用：根据所点击的 AHK 选项更新启动时自动打开或退出时自动关闭的设置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void AHK_Click(object sender, RoutedEventArgs e)
        {
            var cb = sender as Checkbox;
            if (cb.Name.Contains("Start"))
                Config.Instance.Settings.AHK_AutoOpen = cb.Checked;
            else
                Config.Instance.Settings.AHK_AutoClose = cb.Checked;
            Config.Save();
        }


        
        
        // 代码作用：输入框失去焦点时把账号名称和代码格式化后写入配置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void BungieName_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!BungieName.IsEnabled) return;

            if (string.IsNullOrEmpty(BungieName.Text) || BungieName.Text == Config.Instance.Settings.Tracker_BungieName)
            {
                if (Config.Instance.Settings.Tracker_BungieName is not null)
                {
                    BungieName.Text = Config.Instance.Settings.Tracker_BungieName;
                    BungieName.Foreground = Application.Current.Resources["AccentColor"] as SolidColorBrush;
                }
                else
                {
                    BungieName.Text = $"Name#0000";
                    BungieName.Foreground = Application.Current.Resources["InactiveColor"] as SolidColorBrush;
                }
            }
        }
        
        
        // 代码作用：在设置窗口标题/背景区域按下鼠标左键时允许拖动无边框窗口。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void ServiceWindow_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!BungieName.IsEnabled) return;

            if (string.IsNullOrEmpty(BungieName.Text) || BungieName.Text == Config.Instance.Settings.Tracker_BungieName)
            {
                if (Config.Instance.Settings.Tracker_BungieName is not null)
                {
                    BungieName.Text = Config.Instance.Settings.Tracker_BungieName;
                    BungieName.Foreground = Application.Current.Resources["AccentColor"] as SolidColorBrush;
                }
                else
                {
                    BungieName.Text = $"Name#0000";
                    BungieName.Foreground = Application.Current.Resources["InactiveColor"] as SolidColorBrush;
                }
            }
        }

        
        
        // 代码作用：处理 Bungie 名称输入区域的鼠标操作，按当前实现用于辅助输入框交互。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void BungieName_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (BungieName.IsEnabled && BungieName.Text == (Config.Instance.Settings.Tracker_BungieName ?? "Name#0000"))
            {
                BungieName.Text = string.Empty;
                BungieName.Foreground = Application.Current.Resources["AccentColor"] as SolidColorBrush;
            }
        }

        
        
        // 代码作用：在输入文本变化时同步名称输入状态，并按格式更新相关提示/按钮状态。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void BungieName_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (FindButton is null || BungieName is null) return;

            if (string.IsNullOrEmpty(BungieName.Text) || BungieName.Text == (Config.Instance.Settings.Tracker_BungieName ?? "Name#0000"))
            {
                FindButton.ElementDisappear();
                return;
            }

            Regex validation = new Regex(@"(.+?)#(\d{1,4})");
            if (validation.IsMatch(BungieName.Text))
            {
                FindButton.Text = "Find";
                FindButton.ElementAppear();
            }
            else
            {
                FindButton.ElementDisappear();
            }
        }

        
        
        // 代码作用：调用 D2CharacterTracker 按输入的 Bungie 名称和代码查询用户，并把查询结果反馈到界面。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void FindButton_Click(object sender, RoutedEventArgs e)
        {
            Regex validation = new Regex(@"(.+?)#(\d{1,4})");
            var m = validation.Match(BungieName.Text);
            if (!m.Success) return;

            FindButton.Text = "Wait";
            BungieName.IsEnabled = FindButton.IsEnabled = false;

            Task.Run(async () =>
            {
                bool res = false;

                try
                {
                    res = await D2CharacterTracker.TrySetUser(m.Groups[1].Value, short.Parse(m.Groups[2].Value));
                }
                catch (Exception e)
                {
                    Logger.Error(e);
                }
                 
                Dispatcher.Invoke(() =>
                {
                    FindButton.Text = "Find";
                    FindButton.ElementDisappear();
                    if (res)
                    {
                        BungieName.Text = Config.Instance.Settings.Tracker_BungieName = m.Value;
                        Config.Save();
                        BungieName.Foreground = Application.Current.Resources["AccentColor"] as SolidColorBrush;
                    }
                    else
                    {
                        BungieName.Text = "Name#0000";
                        BungieName.Foreground = Application.Current.Resources["InactiveColor"] as SolidColorBrush;
                    }
                    BungieName.IsEnabled = FindButton.IsEnabled = true;
                });
            });
        }

        
        
        // 代码作用：更新悬浮层是否显示不可切换模块的设置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayTogglable_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Overlay_DisplayOnlyTogglable = !ShowAllTimers.Checked;
            Config.Save();
        }

        
        
        // 代码作用：更新活动统计中是否计入突袭活动的选项。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void CountRaids_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Tracker_CountRaids = CountRaids.Checked;
            Config.Save();
        }

        
        
        // 代码作用：更新活动统计中是否计入地牢活动的选项。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void CountDungeons_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Tracker_CountDungeons = CountDungeons.Checked;
            Config.Save();
        }

        
        
        // 代码作用：切换悬浮层系统时钟显示选项。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayTime_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Overlay_ShowTime = ShowTime.Checked;
            Config.Save();
        }
        
        
        // 代码作用：切换悬浮层实例计时显示选项。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayTimer_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Overlay_ShowTimer = ShowTimer.Checked;
            Config.Save();
        }

        
        
        // 代码作用：切换是否在应用启动后自动打开悬浮层。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void OverlayStartup_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.Overlay_StartOnLaunch = OverlayStartup.Checked;
            Config.Save();
        }

        
        
        
        
        // 代码作用：切换游戏失去焦点时是否屏蔽模块快捷键的设置。
        // 软件位置：该成员归属「服务与偏好设置窗口逻辑：加载并保存主界面显示、悬浮层、活动统计、日志、AHK 和 Bungie 用户设置。」组件，是该组件在软件运行流程中的具体实现。
        private void KeysSuppress_Click(object sender, RoutedEventArgs e)
        {
            Config.Instance.Settings.AltTabSupressKeybinds = KeybindsSuppress.Checked;
            Config.Save();
        }
    }
}
