using StellarWatch.Interception;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;



// 文件职责：连接速率面板逻辑：定时汇总各 Provider 最近一秒已发送的数据量，并在主窗口显示下载/上传速率。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Controls
{
    
    // 类型说明：主窗口的网络速率子控件；每半秒统计各 Provider 最近一秒发送的字节量。
    public partial class ConnectionInfoPanel : UserControl
    {
        DispatcherTimer loop;
        
        
        // 代码作用：加载连接速率控件，并注册 Loaded 事件以等待 Provider 初始化完成。
        // 软件位置：该成员归属「连接速率面板逻辑：定时汇总各 Provider 最近一秒已发送的数据量，并在主窗口显示下载/上传速率。」组件，是该组件在软件运行流程中的具体实现。
        public ConnectionInfoPanel()
        {
            InitializeComponent();
            Loaded += ConnectionInfoPanel_Loaded;
        }

        
        
        // 代码作用：等待网络 Provider 注册完毕后建立 Provider 与界面标签的映射，并启动每 0.5 秒刷新一次的 DispatcherTimer。
        // 软件位置：该成员归属「连接速率面板逻辑：定时汇总各 Provider 最近一秒已发送的数据量，并在主窗口显示下载/上传速率。」组件，是该组件在软件运行流程中的具体实现。
        private async void ConnectionInfoPanel_Loaded(object sender, System.Windows.RoutedEventArgs e)
        {
            while (!InterceptionManager.Providers.Any())
                await Task.Delay(500);

            providers.Add(InterceptionManager.GetProvider("Xbox"), (_3074, _3074DL, _3074UL));
            providers.Add(InterceptionManager.GetProvider("7500"), (_7500, _7500DL, _7500UL));
            providers.Add(InterceptionManager.GetProvider("Players"), (_27k, _27kDL, _27kUL));
            providers.Add(InterceptionManager.GetProvider("30000"), (_30k, _30kDL, _30kUL));

            loop = new DispatcherTimer();
            loop.Interval = TimeSpan.FromSeconds(0.5d);
            loop.Tick += Loop_Tick;
            loop.Start();
        }

        Dictionary<PacketProviderBase, (Border border, Label dl, Label ul)> providers = new();
        
        
        // 代码作用：遍历各 Provider，显示/隐藏对应端口行，并根据最近一秒已发送包的字节总量更新 DL/UL 速率文本。
        // 软件位置：该成员归属「连接速率面板逻辑：定时汇总各 Provider 最近一秒已发送的数据量，并在主窗口显示下载/上传速率。」组件，是该组件在软件运行流程中的具体实现。
        private void Loop_Tick(object? sender, EventArgs ev)
        {
            foreach (var p in providers)
            {
                try
                {
                    var provider = p.Key;
                    var border = p.Value.border;
                    var dl = p.Value.dl;
                    var ul = p.Value.ul;

                    if (border.Visibility == System.Windows.Visibility.Visible != provider.IsEnabled)
                    {
                        if (provider.IsEnabled)
                        {
                            border.ElementAppear();
                            if (Top.Visibility == System.Windows.Visibility.Collapsed)
                            {
                                Top.ElementAppear();
                            }
                        }
                        else
                        {
                            border.ElementDisappear();
                            if (providers.Count(x => x.Value.border.Visibility != System.Windows.Visibility.Collapsed) == 1) 
                            {
                                Top.ElementDisappear();
                            }
                        }
                    }

                    if (!provider.IsEnabled) continue;

                    var date = DateTime.Now - TimeSpan.FromSeconds(1);
                    var all = provider.CurrentQueue.TakeLast(200).Where(x => x.CreatedAt > date && x.IsSent).ToArray();
                    var inAmount = all.Where(x => x.Inbound).Sum(x => x.Length);
                    var outAmount = all.Where(x => !x.Inbound).Sum(x => x.Length);
                    Dispatcher.BeginInvoke(() =>
                    {
                        dl.Content = $"{inAmount.BytesLenghtToString()}/s";
                        dl.Opacity = inAmount == 0 ? 0.5 : 1;
                        
                        ul.Content = $"{outAmount.BytesLenghtToString()}/s";
                        ul.Opacity = outAmount == 0 ? 0.5 : 1;
                        
                    });
                }
                catch (Exception e)
                {
                    Logger.Error($"Connection panel ({p.Key.Name}): {e}");
                }
            }
        }
    }
}
