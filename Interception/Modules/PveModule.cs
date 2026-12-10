using DotNetBungieAPI.Models.Destiny.Components;
using StellarWatch.Interception.PacketProviders;
using StellarWatch.Models;
using StellarWatch.Utility;
using StellarWatch.Windows;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Media;
using WindivertDotnet;



// 文件职责：PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：PVE 模块主体；组合上传、下载、慢速上传/下载、自动同步和缓存策略来处理 3074 端口流量。
    public class PveModule : PacketModuleBase
    {
        PacketProviderBase xbox;
        
        
        // 代码作用：加载 PVE 图标与说明，注册 Xbox Provider 和三组快捷键回调，并从配置恢复缓存、自动同步及方向热键。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        public PveModule() : base("PVE", true, InterceptionManager.GetProvider("Xbox"))
        {
            Icon = System.Windows.Application.Current.FindResource("ArcIcon") as Geometry;
            Description = 
@"暂停游戏世界 停止加载所有资源

可让门直接消失 或 BUFF多塞 卡旗
3074 DL可以卡旗 勾旗 多塞BUFF

3074 UL可以卡框架 VOG尾王单打神域 
别忘了去花园勾30个荧光!

端口 [3074]";

            xbox = InterceptionManager.GetProvider("Xbox");

            KeyListener.KeysPressed += OutboundHandler;
            KeyListener.KeysPressed += SlowInboundHandler;
            KeyListener.KeysPressed += SlowOutboundHandler;

            Buffer = Config.GetNamed(Name).GetSettings<bool>("Buffer");
            AutoResync = Config.GetNamed(Name).GetSettings<bool>("AutoResync");

            OutboundKeybind.AddRange(Config.GetNamed(Name).GetSettings<List<Keycode>>("OutboundKeybind"));
            SlowInboundKeybind.AddRange(Config.GetNamed(Name).GetSettings<List<Keycode>>("SlowInboundKeybind"));
            SlowOutboundKeybind.AddRange(Config.GetNamed(Name).GetSettings<List<Keycode>>("SlowOutboundKeybind"));
        }

        
        
        // 代码作用：先执行基类 Provider/快捷键订阅；若 PVE 的相关方向开关已经打开，则恢复模块激活计时状态。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        public override void StartListening()
        {
            base.StartListening();
            if (Inbound || Outbound || SlowInbound)
            {
                StartTime = DateTime.Now;
                IsActivated = true;
            }
        }

        
        
        // 代码作用：停止监听前先清除激活状态，再由基类解除 Provider 和快捷键订阅。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        public override void StopListening()
        {
            IsActivated = false;
            base.StopListening();
        }
        
        
        
        
        // 代码作用：处理出站 PVE 快捷键；组合键满足配置时切换 Outbound 开关。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        private void OutboundHandler(LinkedList<Keycode> keycodes)
        {
            if (!KeybindChecks()) return;

            if (!OutboundKeybind.Any() || keycodes.Count < OutboundKeybind.Count) return;

            if (OutboundKeybind.All(x => keycodes.Contains(x)))
            {
                ToggleSwitch(ref Outbound);
            }
        }

        
        
        // 代码作用：处理慢速入站快捷键；组合键满足配置时切换 SlowInbound 开关。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        private void SlowInboundHandler(LinkedList<Keycode> keycodes)
        {
            if (!KeybindChecks()) return;

            if (!SlowInboundKeybind.Any() || keycodes.Count < SlowInboundKeybind.Count) return;

            if (SlowInboundKeybind.All(x => keycodes.Contains(x)))
            {
                ToggleSwitch(ref SlowInbound);
            }
        }

        
        
        // 代码作用：处理慢速出站快捷键；组合键满足配置时切换 SlowOutbound 开关。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        private void SlowOutboundHandler(LinkedList<Keycode> keycodes)
        {
            if (!KeybindChecks()) return;

            if (!SlowOutboundKeybind.Any() || keycodes.Count < SlowOutboundKeybind.Count) return;

            if (SlowOutboundKeybind.All(x => keycodes.Contains(x)))
            {
                ToggleSwitch(ref SlowOutbound);
            }
        }

        
        public static bool Inbound = false;
        public static bool Outbound = false;
        public static bool SlowInbound = false;
        public static bool SlowOutbound = false;
        public static bool Buffer;
        public static bool AutoResync;

        // 成员说明：慢速入站快捷键：触发 PVE SlowInbound 子模式，影响 Xbox Provider 入站包处理。
        public static List<Keycode> SlowInboundKeybind = new List<Keycode>();
        // 成员说明：慢速出站快捷键：触发 PVE SlowOutbound 子模式，影响 Xbox Provider 出站包处理。
        public static List<Keycode> SlowOutboundKeybind = new List<Keycode>();
        // 成员说明：普通出站快捷键：切换 PVE Outbound 子开关，控制游戏上传方向的数据包。
        public static List<Keycode> OutboundKeybind = new List<Keycode>();

        
        
        // 代码作用：统一切换 PVE 的方向/慢速子开关，协调互斥选项、模块整体激活状态、缓存释放、界面勾选状态和声音反馈。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        public void ToggleSwitch(ref bool target, bool? enable = null)
        {
            var currentIn = Inbound;
            var currentOut = Outbound;
            var currentSlowIn = SlowInbound;
            var currentSlowOut = SlowOutbound;

            var old = target;
            target = enable ?? !target;
            if (old != target)
            {
                if (target && !IsActivated)
                {
                    IsActivated = true;
                    StartTime = DateTime.Now;
                }
                else if (!Outbound && !Inbound && !SlowInbound && !SlowOutbound && IsActivated)
                {
                    IsActivated = false;
                    StartTime = DateTime.Now;
                    xbox.ClearDelayQueue(null, Buffer, Buffer ? 0 : 0); 
                }

                if (!currentIn && Inbound) SlowInbound = false;
                if (!currentOut && Outbound) SlowOutbound = false;
                if (!currentSlowIn && SlowInbound) Inbound = false;
                if (!currentSlowOut && SlowOutbound) Outbound = false;

                var save = target;
                MainWindow.Instance.Dispatcher.BeginInvoke(() =>
                {
                    MainWindow.Instance.PveInCB.SetState(Inbound);
                    MainWindow.Instance.PveSlowInCB.SetState(SlowInbound);
                    MainWindow.Instance.PveOutCB.SetState(Outbound);
                    MainWindow.Instance.PveSlowOutCB.SetState(SlowOutbound);
                    (save ? EnableSound : DisableSound).Play();
                });
            }
        }

        
        
        // 代码作用：把基类通用 Toggle 行为映射到 PVE 默认的入站控制开关。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            ToggleSwitch(ref Inbound);
        }

        
        
        // 代码作用：根据数据包方向和当前 PVE 子开关，决定放行、直接拦截或放入延迟队列；同时过滤可疑重连请求。
        // 软件位置：该成员归属「PVE 网络控制模块：按上传/下载及慢速模式分别控制 Xbox 游戏端口的数据包，并提供缓存、快捷键和状态切换。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            if (!base.AllowPacket(p)) return false;

            if (!IsActivated) return true;

            if (p.IsPveQuestionableReconnectRequest()) return false;

            if (p.Inbound)
            {
                if (Inbound)
                {
                    if (Buffer) xbox.DelayPacket(p, TimeSpan.FromSeconds(35));
                    return false;
                }
                if (SlowInbound)
                {
                    xbox.DelayPacket(p, TimeSpan.FromSeconds(1), true, true);
                    return false;
                }
            }
            else 
            {
                if (Outbound)
                {
                    if (Buffer) xbox.DelayPacket(p, TimeSpan.FromSeconds(35));
                    return false;
                }
                if (SlowOutbound)
                {
                    xbox.DelayPacket(p, TimeSpan.FromSeconds(1), true, true);
                    return false;
                }
            }

            return true;
        }
    }
}
