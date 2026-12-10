using StellarWatch.Interception.Modules;
using StellarWatch.Models;
using StellarWatch.Utility;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Navigation;

using WindivertDotnet;



// 文件职责：Xbox Provider：捕获 UDP 3074 游戏流量，跟踪重同步流程，并向角色活动跟踪器提供实例计时数据。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.PacketProviders
{
    
    // 类型说明：3074 游戏网络捕获器；识别重同步过程、清理延迟包，并结合活动 API 更新当前实例计时。
    public class XboxProvider : PacketProviderBase
    {
        
        
        
        // 代码作用：创建 Xbox Provider，绑定游戏 UDP 3074 端口。
        // 软件位置：该成员归属「Xbox Provider：捕获 UDP 3074 游戏流量，跟踪重同步流程，并向角色活动跟踪器提供实例计时数据。」组件，是该组件在软件运行流程中的具体实现。
        public XboxProvider() : base("Xbox", 3074, 3074)
        {
        }

        
        
        // 代码作用：创建仅匹配 UDP 且远端端口等于 3074 的 WinDivert 网络层过滤器。
        // 软件位置：该成员归属「Xbox Provider：捕获 UDP 3074 游戏流量，跟踪重同步流程，并向角色活动跟踪器提供实例计时数据。」组件，是该组件在软件运行流程中的具体实现。
        protected override WinDivert CreateInstance()
        {
            return Divert = new WinDivert(Filter.True.And(x => x.IsUdp && x.Network.RemotePort == 3074), WinDivertLayer.Network);
        }

        
        // 类型说明：3074 连接重同步状态；记录重同步开始时间以及入站/出站方向分别结束的时间。
        public class ResyncInfo
        {
            // 成员说明：重同步开始时间：记录当前 Xbox 3074 连接的 PVE 同步阶段起始时刻。
            public DateTime LastStart { get; set; }
            // 成员说明：入站阶段结束时间：用于判断远端到本机的数据是否仍处于重同步窗口。
            public DateTime LastEndInbound { get; set; }
            // 成员说明：出站阶段结束时间：用于判断本机到远端的数据是否仍处于重同步窗口。
            public DateTime LastEndOutbound { get; set; }

            public bool InboundActive => LastEndInbound < LastStart;
            public bool OutboundActive => LastEndOutbound < LastStart;
            public bool Active => InboundActive || OutboundActive;
        }

        // 成员说明：Xbox 连接重同步字典：按远端连接地址保存 3074 端口双向同步阶段及开始/结束时间。
        public Dictionary<string, ResyncInfo> Resyncs { get; set; } = new ();
        
        
        // 代码作用：解析 PVE 标识并维护连接重同步状态；识别重同步起止包、选择性放行服务包，同时在同步结束时清理该连接延迟队列。
        // 软件位置：该成员归属「Xbox Provider：捕获 UDP 3074 游戏流量，跟踪重同步流程，并向角色活动跟踪器提供实例计时数据。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            var id = p.GetPveId();
            if (!id.HasValue) return true;

            if (!Resyncs.TryGetValue(p.RemoteAddress, out var resync))
                resync = Resyncs[p.RemoteAddress] = new ResyncInfo();

            
            if (id < 4 && !resync.Active &&
                (PveModule.AutoResync || PveModule.SlowInbound || PveModule.SlowOutbound))
            {
                Logger.Debug($"{Name}: Start {p.RemoteAddress}");
                resync.LastStart = DateTime.Now;
            }

            
            if ((p.Inbound && resync.InboundActive) || (p.Outbound && resync.OutboundActive))
            {
                var con = Connections[p.RemoteAddress].TakeLast(100).Where(x => resync.LastStart <= x.CreatedAt).ToArray();

                if (p.Inbound && resync.InboundActive)
                {
                    var inbound = con.Where(x => x.Inbound).ToList();

                    if (id < 5) return true;

                    
                    if (id > 40 && 
                        (p.Length == 233 || !con.Any(x => x.Length == 233)) && 
                        p.CreatedAt - resync.LastStart < TimeSpan.FromSeconds(1))
                        return p.Length == 42 || p.Length == 128 || p.Length == 136 || p.Length == 233;

                    if (p.Length == 1258) return true; 

                    if (inbound.Count > 1)
                    {
                        
                        if (!resync.OutboundActive && inbound.Count > 2 && 
                            p.CreatedAt - resync.LastStart > TimeSpan.FromSeconds(1.5) && 
                            inbound.TakeLast(3).All(x => x.Length < 52))
                        {
                            var ul = con.FirstOrDefault(x => x.Outbound && !x.IsSent);
                            if (ul != null) SendPacket(ul);
                        }

                        if (inbound[^2].Length != 1258 && p.IsPveService()) return true;
                    }

                    resync.LastEndInbound = p.CreatedAt;
                    Logger.Debug($"{Name}: Finish in {p.RemoteAddress}");
                    ClearDelayQueue(p.RemoteAddress);
                    return true;
                }

                if (p.Outbound && resync.OutboundActive)
                {
                    if (id < 5) return true;

                    if (p.IsPveQuestionableReconnectRequest()) return true;

                    if (p.IsPveService()) return true;

                    if (p.Length == 1258) return true;

                    resync.LastEndOutbound = p.CreatedAt;
                    Logger.Debug($"{Name}: Finish out {p.RemoteAddress}");
                    ClearDelayQueue(p.RemoteAddress);
                    return true;
                }
            }

            
            else if ((PveModule.AutoResync || PveModule.SlowInbound || PveModule.SlowOutbound) && p.IsPveReconnectRequest())
            {
                var dir = Connections[p.RemoteAddress].TakeLast(100).Where(x => x.Inbound == p.Inbound).ToList();
                if (dir.Count > 1 && dir[^2].IsPveReconnectRequest() && dir[^2].Length != p.Length)
                {
                    if (!dir[^2].IsSent) SendPacket(dir[^2]);
                    Logger.Debug($"{Name}: Start {p.RemoteAddress}");
                    Resyncs[p.RemoteAddress].LastStart = DateTime.Now;
                    return true;
                }
            }

            return base.AllowPacket(p);
        }

        Task poll;
        CancellationTokenSource cts;
        
        
        // 代码作用：保存数据包后检测当前连接活动间隔；出现新实例活动时重置 Bungie 活动轮询任务并更新实例开始时间参考。
        // 软件位置：该成员归属「Xbox Provider：捕获 UDP 3074 游戏流量，跟踪重同步流程，并向角色活动跟踪器提供实例计时数据。」组件，是该组件在软件运行流程中的具体实现。
        public override void StorePacket(Packet p)
        {
            base.StorePacket(p);

            if ((DateTime.Now - last).TotalSeconds > 10)
            {
                InstanceStarted = DateTime.Now;

                if (cts is not null)
                {
                    cts.Cancel();
                }

                cts = new CancellationTokenSource();
                poll = Task.Run(async () =>
                {
                    var token = cts.Token;
                    for (int i = 0; i < 20; i++)
                    {
                        if (token.IsCancellationRequested || (D2CharacterTracker.User is null && !await D2CharacterTracker.TryLoadFromConfig())) return;

                        await D2CharacterTracker.Update();
                        await Task.Delay(20000, cts.Token);
                    }
                });
            }

            last = p.CreatedAt;
        }

        TimeSpan lastResult = TimeSpan.Zero;
        
        
        // 代码作用：根据最近包的时间间隔计算当前实例持续时间；长时间无流量时返回零，短暂间隔内复用上次计算值以稳定 UI。
        // 软件位置：该成员归属「Xbox Provider：捕获 UDP 3074 游戏流量，跟踪重同步流程，并向角色活动跟踪器提供实例计时数据。」组件，是该组件在软件运行流程中的具体实现。
        public TimeSpan InstanceDuration()
        {
            var dif = DateTime.Now - last;
            if (dif.TotalSeconds > 10) return TimeSpan.Zero;

            if (dif.TotalSeconds > 1) return lastResult;

            lastResult = DateTime.Now - InstanceStarted;

            return lastResult;
        }

        static DateTime start = DateTime.MinValue;
        public static DateTime InstanceStarted
        {
            get { return start; }
            set 
            {
                if (start == value) return;
                start = value;
                Logger.Debug($"Instance start set to {value}");
            }
        }
        DateTime last;
    }
}
