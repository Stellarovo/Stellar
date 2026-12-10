using StellarWatch.Interception.Modules;
using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;



// 文件职责：TCP 序列与确认号缓存：按连接和传输方向维护序列号、ACK 与被拦截数据包，用于处理延迟/放行时的 TCP 状态。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception
{
    
    // 类型说明：单条远端连接的 TCP 缓存容器，按 Local/Remote 两个方向分别保存序列号和被拦截包。
    public class TcpCache
    {
        
        // 类型说明：单个 TCP 方向的状态数据，记录已观察到的最大序列号/ACK、最近负载长度及被阻止的数据包列表。
        public class Data
        {
            
            // 字段说明：该方向目前记录的最大 TCP 序列号，用于预测后续包应使用的序列号位置。
            public uint HighSeq { get; set; }
            
            // 字段说明：该方向目前记录的最大确认号，用于补齐或校准后续 TCP ACK。
            public uint HighAck { get; set; }
            // 成员说明：最近已放行负载长度：与 HighSeq 相加可估算下一段数据应使用的序列号偏移。
            public uint LastLength { get; set; }

            
            // 字段说明：此方向被功能模块拦截后暂存的数据包副本；需要恢复传输时可从此列表取出。
            public List<Packet> Blocked { get; set; } = new List<Packet>();
            // 成员说明：丢弃/阻止计数：为 TCP 方向状态保留的累计计数值，当前代码路径主要通过 Blocked 列表记录包。
            public uint Dropped { get; set; }
        }

        
        // 字段说明：连接的双向 TCP 状态字典，分别维护本机发出和远端发出的序列空间。
        public Dictionary<FlagType, Data> Location { get; set; } = new Dictionary<FlagType, Data>();
    }

    
    // 类型说明：TCP 流方向标识；Local 表示本机发出的方向，Remote 表示远端发出的方向。
    public enum FlagType
    {
        Local,
        Remote
    }

    
    // 类型说明：TCP 状态维护器；为被拦截或延迟的数据包跟踪序列号、确认号和缓存包，以减少流状态不一致。
    public static class TcpReordering
    {
        // 成员说明：TCP 连接状态总表：以 Packet.RemoteAddress 为键，维护每条 TCP 连接的双向 Seq/Ack 估计值和被阻止数据包。
        public static Dictionary<string, TcpCache> Cache = new Dictionary<string, TcpCache>();

        
        
        // 代码作用：为尚未出现过的远端地址创建 Local/Remote 两份 TCP 状态缓存，保证后续序列号维护有容器可写。
        // 软件位置：该成员归属「TCP 序列与确认号缓存：按连接和传输方向维护序列号、ACK 与被拦截数据包，用于处理延迟/放行时的 TCP 状态。」组件，是该组件在软件运行流程中的具体实现。
        static void InitValues(string addr)
        {
            if (Cache.ContainsKey(addr)) return;

            Cache[addr] = new TcpCache
            {
                Location = new Dictionary<FlagType, TcpCache.Data>()
            };
            Cache[addr].Location.Add(FlagType.Local, new TcpCache.Data());
            Cache[addr].Location.Add(FlagType.Remote, new TcpCache.Data());
        }

        
        
        // 代码作用：新包入队时更新或补齐 TCP 序列号与 ACK 信息；延迟包和无连接索引的包不参与状态推算。
        // 软件位置：该成员归属「TCP 序列与确认号缓存：按连接和传输方向维护序列号、ACK 与被拦截数据包，用于处理延迟/放行时的 TCP 状态。」组件，是该组件在软件运行流程中的具体实现。
        public static unsafe void onNewPacket(this Packet p)
        {
            var r = p.RemoteAddress;

            if (p.Delayed || !p.SourceProvider.Connections.ContainsKey(r)) return;
            var con = p.SourceProvider.Connections[r];

            var type = p.Inbound ? FlagType.Remote : FlagType.Local;
            var otherType = p.Inbound ? FlagType.Local : FlagType.Remote;

            InitValues(r);

            var cache = Cache[r];

            // 初始序列信息补全：当包的 Seq 和 Ack 都缺失时先把 Seq 设为零，后续再用连接缓存中的高水位推算。
            if (!p.SeqNum.HasValue && !p.AckNum.HasValue)
            {
                p.SeqNum = 0;
            }

            if (p.SeqNum == 0)
            {
                p.SeqNum = p.ParseResult.TcpHeader->SeqNum = cache.Location[type].HighSeq + cache.Location[type].LastLength;
                Logger.Debug($"Seq set to {p.ParseResult.TcpHeader->SeqNum}");
            }

            if (!p.AckNum.HasValue)
            {
                Logger.Debug("No ack packet");
                p.Recalc();
                return;
            }

            // ACK 修正：仅当 TCP ACK 标志已设置但确认号为零时，使用该方向记录的 HighAck 填入确认号。
            if (p.Flags.HasFlag(TcpFlags.ACK) && p.AckNum == 0)
            {
                p.ParseResult.TcpHeader->AckNum = cache.Location[type].HighAck;
                Logger.Debug($"Ack set to {p.ParseResult.TcpHeader->AckNum}");
            }
            p.Recalc();
        }

        
        
        // 代码作用：数据包被模块阻止时保存其副本；同一序列号存在更大或等长包时保留已有包，否则替换被新包完整覆盖的旧包。
        // 软件位置：该成员归属「TCP 序列与确认号缓存：按连接和传输方向维护序列号、ACK 与被拦截数据包，用于处理延迟/放行时的 TCP 状态。」组件，是该组件在软件运行流程中的具体实现。
        public static unsafe void onBlock(this Packet p)
        {
            var type = p.Inbound ? FlagType.Remote : FlagType.Local;
            var otherType = p.Inbound ? FlagType.Local : FlagType.Remote;
            var r = p.RemoteAddress;
            var cache = Cache[r];

            var existingPacket = cache.Location[type].Blocked.FirstOrDefault(x => x.SeqNum == p.SeqNum);

            if (existingPacket != null && existingPacket.Length >= p.Length)
            {
                return; 
            }

            
            
            var min = p.SeqNum.Value;
            var max = p.SeqNum.Value + (uint)p.Length;

            // 覆盖包清理：计算新包覆盖的序列号区间，找出完全落在该区间内的旧阻止包，避免缓存重复保存被覆盖的数据。
            var remove = cache.Location[type].Blocked
                .Where(x => x.SeqNum >= min && x.SeqNum + x.Length <= max).ToArray();

            var copy = p.Clone();
            copy.Delayed = true;
            cache.Location[type].Blocked.Add(copy);
            
            if (remove.Any())
            {
                foreach (var pr in remove)
                {
                    cache.Location[type].Blocked.Remove(pr);
                    pr.Dispose();
                }

                Logger.Debug($"Updated {remove.Length} packets with stacked");
            }
        }
        
        
        
        // 代码作用：数据包实际放行时更新对应方向的最高 Seq/Ack 与数据长度，为后续包的序列号/确认号校准提供参考。
        // 软件位置：该成员归属「TCP 序列与确认号缓存：按连接和传输方向维护序列号、ACK 与被拦截数据包，用于处理延迟/放行时的 TCP 状态。」组件，是该组件在软件运行流程中的具体实现。
        public static unsafe void onPass(this Packet p)
        {
            if (p.Delayed) return;

            var type = p.Inbound ? FlagType.Remote : FlagType.Local;
            var otherType = p.Inbound ? FlagType.Local : FlagType.Remote;
            var r = p.RemoteAddress;
            var cache = Cache[r];

            // 序列号高水位更新：新包位于当前最大序列号之后时，记录新的 Seq 和本包长度，作为后续缺失 Seq 的推算依据。
            if (p.SeqNum > cache.Location[type].HighSeq) 
            {
                cache.Location[type].HighSeq = p.SeqNum.Value;
                cache.Location[type].LastLength = (uint)p.Length;
            }

            else if (p.SeqNum == cache.Location[type].HighSeq) 
            {
                cache.Location[type].LastLength = (uint)p.Length;
            }

            else if (cache.Location[type].HighSeq - p.SeqNum > reset)
            {
                cache.Location[type].HighSeq = p.SeqNum.Value;
                cache.Location[type].LastLength = (uint)p.Length;
            }

            // 确认号维护前置判断：未解析到 ACK 或 ACK 为零时不更新确认号缓存，避免用无效值覆盖历史状态。
            if (!p.AckNum.HasValue || p.AckNum == 0) return;

            if (p.AckNum >= cache.Location[type].HighAck) 
            {
                cache.Location[type].HighAck = p.AckNum.Value;
            }

            else if (cache.Location[type].HighAck - p.AckNum > reset)
            {
                cache.Location[type].HighAck = p.AckNum.Value;
                cache.Location[type].LastLength = (uint)p.Length;
            }

            if (p.Length == 0) return;

            if (cache.Location[type].Blocked.Any())
            {
                var sum = cache.Location[type].Blocked .Sum(x => x.Length);
            }

            if (cache.Location[otherType].Blocked.Any())
            {
                var sum = cache.Location[otherType].Blocked.Sum(x => x.Length);
            }

            p.Recalc();
        }
        const uint reset = 20000;
    }
}
