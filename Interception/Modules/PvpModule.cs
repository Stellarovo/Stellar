using StellarWatch.Models;
using StellarWatch.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media;



// 文件职责：PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：PVP 模块主体；组合玩家流量方向开关、快捷键、重同步检测和延迟缓存策略。
    public class PvpModule : PacketModuleBase
    {
        PacketProviderBase players;
        
        
        // 代码作用：初始化玩家端口 Provider、图标和使用说明，注册出站快捷键处理器并读取自动同步/缓存等配置。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        public PvpModule() : base("PVP", true, InterceptionManager.GetProvider("Players"))
        {
            players = PacketProviders.First();
            Icon = System.Windows.Application.Current.FindResource("MeleeIcon") as Geometry;
            Description = 
@"阻止玩家状态更新 友军击杀
阻止别的玩家加入你的队伍

手持一把霰弹枪 打开背包
鼠标放在另一把霰弹枪上
勾UL DL 装备另一把霰弹枪
喷队友两枪 解勾UL DL
恭喜你成功击杀队友!
*该方式比7500成功率更高

如果你是房主在轨道勾
可使所有玩家无法进入地图且断开连接

*去掉自动同步与自动缓冲
*图内勾UL DL 35秒后可使所有人掉线

端口 [27k]";

            KeyListener.KeysPressed += OutboundHandler;

            AutoResync = Config.GetNamed(Name).GetSettings<bool>("AutoResync");
            Buffer = Config.GetNamed(Name).GetSettings<bool>("Buffer");
            OutboundKeybind.AddRange(Config.GetNamed(Name).GetSettings<List<Keycode>>("OutboundKeybind"));
        }

        
        
        // 代码作用：启动基类监听后，如果方向开关已有开启项，则恢复 PVP 模块整体激活状态和起始时间。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        public override void StartListening()
        {
            base.StartListening();
            if (Inbound || Outbound)
            {
                StartTime = DateTime.Now;
                IsActivated = true;
            }
        }
        
        
        // 代码作用：清除 PVP 激活状态，然后由基类解除输入和网络数据订阅。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        public override void StopListening()
        {
            IsActivated = false;
            base.StopListening();
        }

        
        
        // 代码作用：把通用模块开关绑定到 PVP 入站控制子开关。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            ToggleSwitch(ref Inbound);
        }

        public static bool Inbound = false;
        public static bool Outbound = false;
        public static bool AutoResync;
        public static bool Buffer;
        
        
        // 代码作用：切换 PVP 入站或出站选项；首次开启时启动整体模块，全部关闭时清理延迟队列并关闭模块，同时刷新两个复选框。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        public void ToggleSwitch(ref bool target, bool? enable = null)
        {
            var currentIn = Inbound;
            var currentOut = Outbound;

            var old = target;
            target = enable ?? !target;
            if (old != target)
            {
                if (target && !IsActivated)
                {
                    IsActivated = true;
                    StartTime = DateTime.Now;
                    breatheConnections.Clear();
                }
                else if (!Outbound && !Inbound && IsActivated)
                {
                    if (Buffer)
                    {
                        try
                        {
                            foreach (var addr in players.Connections.Where(x => x.Value.Any() && DateTime.Now - x.Value.Last().CreatedAt < TimeSpan.FromSeconds(5))
                                                                    .Select(x => x.Key).Distinct().ToArray())
                            {
                                players.ClearDelayQueue(addr, true, 10);
                            }
                        }
                        catch { }
                    }
                    players.ClearDelayQueue();

                    IsActivated = false;
                    StartTime = DateTime.Now;
                }

                var save = target;
                MainWindow.Instance.Dispatcher.BeginInvoke(() =>
                {
                    (save ? EnableSound : DisableSound).Play();
                    MainWindow.Instance.PvpInCB.SetState(Inbound);
                    MainWindow.Instance.PvpOutCB.SetState(Outbound);
                });
            }
        }

        // 成员说明：PVP 出站快捷键：快捷键匹配后切换 Outbound 状态，控制 Players Provider 的出站流量。
        public static List<Keycode> OutboundKeybind = new List<Keycode>();
        
        
        // 代码作用：监听 PVP 专用出站快捷键；组合键匹配后切换 Outbound 子开关。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        private void OutboundHandler(LinkedList<Keycode> keycodes)
        {
            if (!KeybindChecks()) return;

            if (!OutboundKeybind.Any() || keycodes.Count < OutboundKeybind.Count) return;

            if (OutboundKeybind.All(x => keycodes.Contains(x)))
            {
                ToggleSwitch(ref Outbound);
            }
        }

        Dictionary<string, DateTime> breatheConnections = new();
        
        
        // 代码作用：结束同一批次重同步连接的跟踪记录；时间接近的连接会作为同一轮重同步一起移除。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        void DisableBreathe(string key)
        {
            var time = breatheConnections[key];
            foreach (var k in breatheConnections.Keys.ToArray())
            {
                var duration = (time - breatheConnections[k]).Duration();
                if (duration < TimeSpan.FromSeconds(0.005))
                {
                    Logger.Debug($"{Name}: {k} Finish");
                    breatheConnections.Remove(k);
                }
            }
        }

        
        
        // 代码作用：依据连接是否只读、是否处于自动同步窗口及方向开关，决定包放行或延迟缓存；新同步序列会重置该连接延迟队列。
        // 软件位置：该成员归属「PVP 网络控制模块：按上传/下载方向控制 Players 端口流量，并管理连接重新同步与延迟包缓存。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            if (!base.AllowPacket(p)) return false;

            if (!IsActivated) return true;

            var addr = p.RemoteAddress;
            var con = players.Connections[addr];

            if (con.IsReadonlyPlayerConnection()) return true;

            bool breathe = breatheConnections.TryGetValue(addr, out var time) && AutoResync;
            if (breathe && DateTime.Now - time > TimeSpan.FromSeconds(5))
            {
                breathe = false;
                DisableBreathe(addr);
            }

            if (breathe)
            {
                if (p.Outbound && p.Length > 1175 && p.Length < 1195) 
                {
                    DisableBreathe(addr);
                    if (!Outbound)
                    {
                        if (Buffer) players.DelayPacket(p, TimeSpan.FromMinutes(30));
                        return false;
                    }
                }

                if (p.Inbound && p.Length > 1100 && p.Length < 1300)
                {
                    DisableBreathe(addr);
                    if (!Inbound)
                    {
                        if (Buffer) players.DelayPacket(p, TimeSpan.FromMinutes(30));
                        return false;
                    }
                }

                return true;
            }

            var result = false;
            if (p.Outbound)
            {
                if (!breathe && p.Length == 1300)
                {
                    players.ClearDelayQueue(p.RemoteAddress);
                    breatheConnections[addr] = DateTime.Now;
                    Logger.Debug($"{Name}: {addr} Start");
                    result = true;
                }

                result = !Outbound;
            }
            else
            {
                result = !Inbound;
            }

            if (!result && Buffer)
                players.DelayPacket(p, TimeSpan.FromMinutes(30));

            return result;
        }
    }
}
