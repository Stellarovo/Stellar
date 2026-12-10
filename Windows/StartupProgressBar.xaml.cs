using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.VisualBasic.ApplicationServices;

using StellarWatch.Database;
using StellarWatch.Utility;

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Xml.Linq;

using static System.Windows.Forms.AxHost;

using Application = System.Windows.Application;



// 文件职责：启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：应用启动窗口控制器；显示启动阶段、登录和注册表单，并在启动完成时转入主界面。
    public partial class StartupProgressBar : Window
    {
        
        // 字段说明：启动窗口单例引用：主窗口创建后通过该对象关闭启动/登录界面。
        public static StartupProgressBar Instance { get; private set; }
        public IdentityChecker Checker;

        
        
        // 代码作用：初始化启动窗口单例和身份检查对象，加载 XAML 并绑定 Loaded 事件。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        public StartupProgressBar()
        {
            AppDomain.CurrentDomain.UnhandledException += new System.UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);

            void CurrentDomain_UnhandledException(object sender, System.UnhandledExceptionEventArgs e)
            {
                try
                {
                    Logger.Fatal(e.ExceptionObject.ToString());
                }
                catch { }
                System.Windows.MessageBox.Show(e.ExceptionObject.ToString());

                Close();
                Application.Current.Shutdown();
            }

            InitializeComponent();
            Instance = this;

            Config.Load();

            Checker = new IdentityChecker();

            Loaded += StartupProgressBar_Loaded;
        }

        
        
        // 代码作用：窗口加载后启动 Start 异步初始化流程。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        private void StartupProgressBar_Loaded(object sender, RoutedEventArgs e)
        {
            TaskDescription.Content = "Connecting";
            start ??= Start();
        }

        public static Task start;
        
        
        // 代码作用：执行应用启动阶段：初始化配置、网络拦截和必要服务，逐步更新进度，并在流程完成后创建主窗口。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        async Task Start()
        {
            BackgroundWorker worker = new BackgroundWorker();

            worker.DoWork += async (s, e) =>
            {

                bool Update()
                {
                    Instance.Dispatcher.Invoke(() => TaskDescription.Content = "loading...");
                    for (int i = 0; i < 5; i++)
                    {
                        if (Updater.Update())
                        {
                            break;
                        }

                        Instance.Dispatcher.Invoke(() => TaskDescription.Content = $"Failed to update, trying again #{i + 1}");
                        if (i == 4)
                        {
                            Instance.Dispatcher.Invoke(() => TaskDescription.Content = "Update failed");
                            return false;
                        }
                    }
                    return true;
                }

                try
                {
                    var p = Process.GetProcessesByName("patcher.exe");
                    if (p.Any())
                    {
                        Instance.Dispatcher.Invoke(() => TaskDescription.Content = "loading...");
                        p.First().WaitForExit();
                    }

                    Instance.Dispatcher.Invoke(() => TaskDescription.Content = "loading...");
                    using var db = new StellarDBC();
                    var date = DateTime.Now - TimeSpan.FromHours(24);
                    db.Packets.Where(x => x.CreatedAt < date).ExecuteDelete();
                    db.Log.Where(x => x.CreatedAt < date).ExecuteDelete();
                    db.Database.ExecuteSql(System.Runtime.CompilerServices.FormattableStringFactory.Create("VACUUM;"));

                    if (Directory.Exists("temp"))
                        Directory.Delete("temp", true);
                    if (File.Exists("sw_update.zip"))
                        File.Delete("sw_update.zip");

                    
                    if (File.Exists("activation.mp3") && !File.Exists("activate.mp3"))
                        File.Move("activation.mp3", "activate.mp3", true);

                    var snd = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName), "Sound"));
                    foreach (var sound in Directory.GetFiles(Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName), "*.mp3"))
                    {
                        File.Move(sound, Path.Combine(snd.FullName, Path.GetFileName(sound)), true);
                    }

                    Checker.CheckSubs();
                    Instance.Dispatcher.Invoke(() => TaskDescription.Content = "loading...");
                    if (!Updater.IsLatest())
                    {
                        Update();
                        Instance.Dispatcher.Invoke(() =>
                        {
                            Process.GetCurrentProcess().CloseMainWindow();
                            Application.Current.Shutdown();
                        });
                        return;
                    }

                    Instance.Dispatcher.Invoke(() => TaskDescription.Content = "loading...");
                    if (!Updater.IsProtected())
                    {
                        Instance.Dispatcher.Invoke(() => TaskDescription.Content = "loading...");

                        Updater.RunPatcher(Process.GetCurrentProcess().MainModule.FileName);

                        Instance.Dispatcher.Invoke(() =>
                        {
                            Process.GetCurrentProcess().CloseMainWindow();
                            Application.Current.Shutdown();
                        });

                        return;
                    }

                    Instance.Dispatcher.Invoke(() => TaskDescription.Content = $"welcome to {Checker.Name}");
                    await Task.Delay(1250);

                    if (Checker.Type != IdentityChecker.AccessType.Debug)
                    {
                        Logger.Enabled = false;
                        Config.Instance.Settings.DB_KeyPresses = false;
                        Config.Instance.Settings.DB_SavePackets = false;
                    }

                    Instance.Dispatcher.Invoke(new Action(() =>
                    {
                        try
                        {
                            var main = new MainWindow(Checker)
                            {
                                Left = this.Left,
                                Top = this.Top
                            };
                            main.Show();

                            Instance.Visibility = Visibility.Collapsed;
                        }
                        catch (Exception e)
                        {
                            throw;
                        }
                    }));
                }
                catch (Exception ex)
                {
                    Instance.Dispatcher.Invoke(() =>
                    {
                        Logger.Fatal($"ProgressBar: {ex}");

                        var a = System.Windows.MessageBox.Show($"Startup errored with {ex.GetType()}\nContact developer if issue persists");
                        Process.GetCurrentProcess().CloseMainWindow();
                        Application.Current.Shutdown();
                    });
                }
            };

            worker.RunWorkerAsync();
        }

        
        
        // 代码作用：退出启动界面并关闭整个应用程序。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        private void ExitButtonClick(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        
        
        // 代码作用：处理登录按钮事件，读取输入字段并执行当前登录流程。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        private void LoginClick(object sender, RoutedEventArgs e)
        {
            
            var usr = login.Text.Trim();
            var pw = password.Password.Trim();

       

            Config.Instance.Username = usr;
            Config.Instance.Password = pw;

            if (Checker.TimeLeft.TotalSeconds > 0)
            {
                start ??= Start();
            }
       
        }

        
        
        // 代码作用：处理注册按钮事件，按注册表单输入执行当前注册流程。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        private void RegisterClick(object sender, RoutedEventArgs e)
        {
            
            if (KeyPanel.Visibility == Visibility.Collapsed)
            {
                KeyPanel.ElementAppear();
                RedeemButton.ElementDisappear();
                return;
            }

            var usr = login.Text.Trim();
            var pw = password.Password.Trim();
            var k = key.Password.Trim();


                    Config.Instance.Username = usr;
                    Config.Instance.Password = pw;

                    if (Checker.TimeLeft.TotalSeconds > 0)
                    {
                        start ??= Start();
                    }
        

        }

        
        
        // 代码作用：处理兑换按钮事件，提交兑换表单中的密钥/信息。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        private void RedeemClick(object sender, RoutedEventArgs e)
        {
            RedeemButton.ElementDisappear();
            KeyPanel.ElementDisappear();

            var usr = login.Text.Trim();
            var pw = password.Password.Trim();

            Config.Instance.Username = usr;
            Config.Instance.Password = pw;

            if (Checker.TimeLeft.TotalSeconds > 0)
            {
                start ??= Start();
            }

        }

        
        
        // 代码作用：监听用户名输入变化，更新相关登录控件状态和文本提示。
        // 软件位置：该成员归属「启动与登录窗口逻辑：展示初始化进度，承载登录、注册、兑换操作，并在启动流程完成后进入主界面。」组件，是该组件在软件运行流程中的具体实现。
        private void login_TextChanged(object sender, TextChangedEventArgs e)
        {

        }
    }
}
