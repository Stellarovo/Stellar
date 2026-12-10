using Microsoft.Extensions.Logging.Abstractions;
using StellarWatch.Database;
using StellarWatch.Interception.Modules;
using StellarWatch.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.DirectoryServices;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using WindivertDotnet;

using static System.Net.Mime.MediaTypeNames;



// 文件职责：网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception
{
    
    // 类型说明：端口级网络捕获器基类；一个实例对应一组端口过滤规则，并管理其订阅模块、连接缓存和后台处理任务。
    public abstract class PacketProviderBase : IDisposable
    {
        // 成员说明：Provider 名称：标识当前捕获器所负责的端口类别，并用于日志前缀和调试输出。
        public string Name { get; set; }
        // 成员说明：WinDivert 捕获句柄：保存实际拦截/转发网络数据包的底层对象。
        public WinDivert Divert { get; set; }
        // 成员说明：Provider 运行状态属性：只要当前至少有一个功能模块订阅该捕获器，就表示此 Provider 正在被功能链路使用。
        public bool IsEnabled => subs.Any();
        
        
        // 字段说明：当前内存包队列：保存最近捕获的包，供模块判断、数据速率统计与延迟/保存任务查询。
        public List<Packet> CurrentQueue { get; set; }
        
        // 字段说明：连接索引：键为 RemoteAddress，值为该远端连接近期捕获的包序列。
        public Dictionary<string, List<Packet>> Connections { get; set; }
        
        // 字段说明：内存保留时长：超过该秒数且不再延迟的包可被移出当前队列并落库或释放。
        public int BufferSeconds = 5;
        // 成员说明：捕获端口范围起点：构造 Provider 时写入，Packet 封装时用于判断包方向。
        public int PortRangeStart;
        // 成员说明：捕获端口范围终点：与起点共同表示本 Provider 所负责的本地/远端端口范围。
        public int PortRangeEnd;
        // 成员说明：传输协议模式：决定该 Provider 是否额外执行 TCP 序列号缓存与重排状态维护。
        bool isTcp;

        
        // 字段说明：延迟发送队列：保存已克隆并设置未来发送时间的数据包，由 DelayPoll 统一调度。
        public List<Packet> Delay { get; set; }

        // 成员说明：捕获句柄创建抽象入口：由各具体 Provider 提供不同端口和协议的 WinDivert 过滤表达式，并返回实际捕获句柄。
        protected abstract WinDivert CreateInstance();

        
        
        // 代码作用：设置捕获器名称、端口范围和 TCP/UDP 处理模式，并初始化当前包队列与连接索引。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public PacketProviderBase(string name, int fromPort, int toPort, bool isTcp = false)
        {
            Name = name;
            PortRangeStart = fromPort;
            PortRangeEnd = toPort;
            this.isTcp = isTcp;

            CurrentQueue = new List<Packet>();
            Connections = new Dictionary<string, List<Packet>>();
        }

        // 成员说明：模块订阅集合：保存注册到该 Provider 的功能模块；AllowPacket 会逐个询问这些模块是否允许当前数据包通过。
        private HashSet<PacketModuleBase> subs = new HashSet<PacketModuleBase>();
        // 成员说明：后台任务取消源：协调捕获、保存和延迟发送三个循环的停止、重启与资源释放。
        private CancellationTokenSource cts;

        
        
        // 代码作用：把原始 WinDivert 包重新注入网络；普通发送会验证包对象有效且未发送，成功后更新 IsSent/IsSaved/Delayed 状态。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public async Task SendPacket(Packet packet, bool force = false)
        {
            if (!force && (packet.OriginalPacket is null || packet.Addr == null || packet.IsSent))
            {
                Logger.Debug($"{Name} provider: Unable to inject the packet");
                return;
            }

            if (isTcp) packet.onPass();

            await Divert.SendAsync(packet.OriginalPacket, packet.Addr);
            packet.IsSent = true;
            packet.IsSaved = packet.Delayed = false;
        }

        
        
        // 代码作用：依次询问订阅该 Provider 的所有模块；只要任一模块拒绝包，Provider 就不放行该包。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public virtual bool AllowPacket(Packet p)
        {
            return !subs.Any(x => !x.AllowPacket(p));
        }

        
        
        // 代码作用：把包加入全局捕获队列和对应远端连接列表；TCP 包还会更新 TcpReordering 的状态缓存。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public virtual void StorePacket(Packet p)
        {
            CurrentQueue.Add(p);
            var r = p.RemoteAddress;
            if (!Connections.ContainsKey(r)) 
                Connections[r] = new List<Packet>();

            Connections[r].Add(p);

            if (isTcp)
            {
                try
                {
                    p.onNewPacket();
                }
                catch (Exception e)
                {
                    Logger.Error(e);
                }
            }
        }

        
        
        // 代码作用：核心捕获循环：创建 WinDivert 句柄、持续接收包、封装为 Packet、保存后交由模块判定放行或阻止；异常过多时重建后台任务。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        private async Task PacketPoll(CancellationToken ct)
        {
            Dictionary<Type, int> exceptionsCounter = new Dictionary<Type, int>();
            WinDivertPacket packet = null;
            WinDivertAddress addr = null;
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    CreateInstance();
                    break;
                }
                catch (Exception e)
                {
                    if (i == 5)
                    {
                        Logger.Error(e);
                        throw e;
                    }
                    await Task.Delay(100);
                }
            }

            Logger.Debug($"{Name} provider: Started");
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    packet = new WinDivertPacket();
                    addr = new WinDivertAddress();

                    var recvLength = await Divert.RecvAsync(packet, addr, ct);

                    if (ct.IsCancellationRequested)
                        break;

                    // 把 WinDivert 接收的原始内存包与地址信息解析为项目统一 Packet 模型；后续模块判断、队列缓存和日志记录都使用该对象。
                    var p = new Packet(packet, addr, PortRangeStart, PortRangeEnd, this);

                    StorePacket(p);

                    // 过滤决策点：综合所有订阅模块的 AllowPacket 返回值；允许时重新注入网络，不允许时保留为阻止状态并同步 TCP 缓存。
                    if (AllowPacket(p))
                    {
                        SendPacket(p);
                    }
                    else
                    {
                        if (isTcp) p.onBlock();
                    }
                }
                catch (TaskCanceledException) { }
                catch (Exception e)
                {
                    var t = e.GetType();
                    exceptionsCounter.TryGetValue(t, out var currentCount);
                    exceptionsCounter[t] = currentCount + 1;
                    // 连续异常保护：同一异常类型累计超过阈值时销毁当前 WinDivert 句柄、清理队列并重启捕获/保存/延迟任务，避免捕获线程永久失效。
                    if (exceptionsCounter[t] > 10)
                    {
                        Divert.Dispose();
                        await FinalizePackets(CurrentQueue.Where(x => !x.IsSaved));
                        CurrentQueue.Clear();
                        Connections.Clear();
                        cts.Cancel();

                        cts = new CancellationTokenSource();
                        Task.Run(() => PacketPoll(cts.Token));
                        Task.Run(() => SavePoll(cts.Token));
                        Task.Run(() => DelayPoll(cts.Token));

                        return;
                    }

                    Logger.Error($"{Name} provider: {e}");
                }
            }


            Divert.Dispose();

            await FinalizePackets(CurrentQueue.Where(x => !x.IsSaved));
            CurrentQueue.ToList().ForEach(x => x.Dispose());
            CurrentQueue.Clear();
            Connections.Clear();

            packet.Dispose();
            addr.Dispose();
            Logger.Debug($"{Name} provider: Stopped");
        }

        
        
        // 代码作用：后台清理/落库循环：超过 BufferSeconds 且未保存、未延迟的包会从内存连接队列移出，并按数据库开关写入 SQLite 或释放。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        private async Task SavePoll(CancellationToken ct)
        {
            while (CurrentQueue is null || Connections is null)
            {
                await Task.Delay(500);
                Logger.Debug($"{Name} provider: Awaiting variables initialization");
            }

            Logger.Debug($"{Name} provider: Started saving packets");
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    Packet[] copy = CurrentQueue.ToArray();

                    var remove = copy.Where(x => 
                        x.CreatedAt < DateTime.Now - TimeSpan.FromSeconds(BufferSeconds) && 
                        !x.IsSaved && !x.Delayed);

                    if (remove.Any())
                    {
                        foreach (var r in remove)
                        {
                            CurrentQueue.Remove(r);

                            var addr = r.RemoteAddress;
                            Connections[addr].Remove(r);
                            if (!Connections[addr].Any())
                            {
                                Connections.Remove(addr);
                            }
                        }

                        if (Config.Instance.Settings.DB_SavePackets)
                        {
                            await FinalizePackets(remove);
                        }
                        else
                        {
                            foreach (var r in remove)
                            {
                                r.Dispose();
                            }
                        }
                    }

                    await Task.Delay(750, ct);
                }
                catch (TaskCanceledException) { }
                catch (NullReferenceException) 
                {
                    for (int i = 0; i < 5; i++)
                    {
                        try
                        {
                            var copy = CurrentQueue.Where(x => x is null).ToList();
                            foreach (var c in copy)
                                CurrentQueue.Remove(c);
                            break;
                        }
                        catch { }
                    }
                }
                catch (Exception e)
                {
                    Logger.Error($"{Name} provider: Packet save {e}");
                }
            }

            Logger.Debug($"{Name} provider: Stopped saving packets");
        }

        
        
        // 代码作用：延迟队列调度器：持续查找到期的数据包，将其重新存入连接队列并执行发送；退出时清空剩余延迟包。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        private async Task DelayPoll(CancellationToken ct)
        {
            Delay = new List<Packet>();

            Logger.Debug($"{Name} provider: Delay poll started");
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    if (ct.IsCancellationRequested)
                        break;

                    
                    if (!Delay.Any(x => x.CreatedAt <= DateTime.Now))
                    {
                        await Task.Delay(50, ct);
                        continue;
                    }

                    
                    var p = Delay.MinBy(x => x.CreatedAt);
                    Delay.Remove(p);
                    StorePacket(p);
                    SendPacket(p);
                }
                catch (TaskCanceledException) { }
                catch (Exception e)
                {
                    Logger.Error($"{Name} delay: {e}");
                }
            }

            ClearDelayQueue();
            Logger.Debug($"{Name} delay: Stopped");
        }

        
        
        // 代码作用：完成一批数据包的最终处理：按配置写入数据库，然后标记已保存并释放底层 WinDivert 资源。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        private async Task FinalizePackets(IEnumerable<Packet> unsaved)
        {
            if (unsaved.Count() == 0)
                return;

            if (Config.Instance.Settings.DB_SavePackets)
            {
                var temp = unsaved.Where(x => !x.IsSaved)
                .Select(x => new DbPacket()
                {
                    CreatedAt = x.CreatedAt,
                    Payload = x.Payload.ToArray(),
                    Length = x.Length,
                    IsInbound = x.Inbound,
                    IsSent = x.IsSent,
                    SrcAddr = x.SrcAddr.ToString(),
                    DstAddr = x.DstAddr.ToString(),
                    SrcPort = x.SrcPort,
                    DstPort = x.DstPort,
                    Flags = x.BuildTcpFlagsString(),
                });

                using var db = new StellarDBC();
                db.ChangeTracker.AutoDetectChangesEnabled = false;
                db.Packets.AddRange(temp);
                await db.SaveChangesAsync();
            }

            foreach (var p in unsaved)
            {
                p.IsSaved = true;
                p.Dispose();
            }
        }

        static Dictionary<string, DateTime> lastDelays = new ();
        
        
        // 代码作用：克隆指定包并设置未来的发送时间；支持从同一连接已有延迟包的时间点继续排队，并限制缓存增长。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public void DelayPacket(Packet packet, TimeSpan delay = default, bool addFromLatest = false, bool sameDirection = false)
        {
            if (Delay.Count > 2048)
            {
                Logger.Warning($"{Name}: Delay buffer is at capacity");
                var remove = Delay.Take(16);
                Delay.RemoveRange(0, 16);
                Task.Run(async () => await FinalizePackets(remove));
            }

            if (delay == default)
            {
                delay = TimeSpan.FromSeconds(1);
            }

            var clone = packet.Clone();

            if (addFromLatest)
            {
                var con = Delay.Where(x => x.RemoteAddress == packet.RemoteAddress).ToArray();
                if (sameDirection)
                {
                    con = con.Where(x => x.Inbound == packet.Inbound).ToArray();
                }

                var last = con.LastOrDefault();
                if (lastDelays.TryGetValue($"{packet.RemoteAddress}{packet.Inbound}", out var lastDelay) && 
                    DateTime.Now - lastDelay < TimeSpan.FromMilliseconds(10))
                    delay = TimeSpan.FromMilliseconds(10);

                clone.CreatedAt = (last ?? clone).CreatedAt.Add(delay);
            }
            else
            {
                clone.CreatedAt = clone.CreatedAt.Add(delay);
            }

            clone.Delayed = true;
            lastDelays[$"{packet.RemoteAddress}{packet.Inbound}"] = DateTime.Now;

            Delay.Add(clone);
        }

        
        
        // 代码作用：清理指定连接或全部连接的延迟包；可选择按顺序重新注入缓存包，也可直接丢弃并释放资源。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public async Task ClearDelayQueue(string addr = null, bool sendSaved = false, int delay = 25)
        {
            var copy = Delay.ToList();
            if (addr is not null)
            {
                copy = copy.Where(x => x.RemoteAddress == addr).ToList();
            }

            Delay.RemoveAll(x => copy.Contains(x));

            if (sendSaved)
            {
                var groupped = copy.GroupBy(x => x.RemoteAddress);
                var sendTasks = groupped.Select(x => Task.Run(async () =>
                {
                    var connection = x.OrderBy(x => x.CreatedAt);
                    foreach (var p in connection)
                    {
                        p.CreatedAt = DateTime.Now;
                        StorePacket(p);
                        SendPacket(p, true);
                        p.Delayed = false;

                        await Task.Delay(delay);
                    }
                }));

                await Task.WhenAll(sendTasks);
                Logger.Debug($"{Name}: Sent {copy.Count} packets from buffer");
            }
            else
            {
                foreach (var p in copy)
                {
                    p.Dispose();
                }
            }
        }

        
        
        // 代码作用：注册一个功能模块作为当前 Provider 的订阅者；第一个订阅者到来时启动捕获、保存和延迟三个后台循环。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public void Subscribe(PacketModuleBase module)
        {
            if (subs.Contains(module))
                return;

            subs.Add(module);
            if (subs.Count == 1)
            {
                cts = new CancellationTokenSource();
                Task.Run(() => PacketPoll(cts.Token));
                Task.Run(() => SavePoll(cts.Token));
                Task.Run(() => DelayPoll(cts.Token));
            }
        }

        
        
        // 代码作用：移除模块订阅；最后一个订阅者离开时取消后台循环，使 Provider 停止捕获。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public void Unsubscribe(PacketModuleBase module)
        {
            if (!subs.Contains(module))
                return;

            subs.Remove(module);
            if (!subs.Any())
            {
                cts.Cancel();
            }
        }

        
        
        // 代码作用：释放 Provider：撤销所有模块订阅、关闭 WinDivert 句柄，并同步完成尚未保存的数据包。
        // 软件位置：该成员归属「网络数据包捕获基类：负责通过 WinDivert 接收、过滤、转发、延迟、缓存和保存不同端口范围的数据包。」组件，是该组件在软件运行流程中的具体实现。
        public void Dispose()
        {
            subs.ToList().ForEach(s => Unsubscribe(s));
            Divert.Dispose();
            FinalizePackets(CurrentQueue).GetAwaiter().GetResult();
        }
    }
}
