using Microsoft.EntityFrameworkCore.Diagnostics;
using StellarWatch.Database;
using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WindivertDotnet;



// 文件职责：数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：数据包扩展方法集合；将重复出现的包识别、构造、克隆及 TCP 标志格式化逻辑集中复用。
    public static class PacketExtensions
    {
        static int[] InReconnect = new int[] { 58 };
        static int[] Reconnect = new int[] { 1300, 100, 315, 305, 306, 307, 308, 309, 310 };
        static int[] PVE_Reconnect = new int[] { 42, 128, 136 };
        static int[] PVE_Service = new int[] { 36, 42, 43, 51, 57, 64, 128, 136, 233 };
        const int PVE_ReconnectRequestLength = 1166;

        
        
        // 代码作用：依据连接最初的数据包长度组合判断是否属于新玩家连接；该判定供玩家相关模块区分重连握手与普通流量。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static bool IsNewPlayerConnection(this IEnumerable<Packet> packets)
        {
            if (packets.Count() < 5)
                return packets.All(x => Reconnect.Contains(x.Length) || InReconnect.Contains(x.Length));

            var flag = packets.Take(4).All(x => Reconnect.Contains(x.Length) || InReconnect.Contains(x.Length));
            var flag2 = packets.Skip(4).All(x => !x.IsSent);

            return flag && flag2;
        }
        
        
        // 代码作用：检查最近一批数据包是否全部为短入站包，用于识别只读/低活动的玩家连接。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static bool IsReadonlyPlayerConnection(this IEnumerable<Packet> packets)
        {
            try
            {
                return packets.TakeLast(50).All(x => x.Inbound && x.Length < 100);
            }
            catch (Exception)
            {
                return false;
            }
        }
        public static bool IsOutboundShot(this Packet p) => p.Outbound && p.Length <= 1235 && p.Length >= 1205; 
        public static bool IsInboundShot(this Packet p) => p.Inbound && p.Length <= 1235 && p.Length >= 1205;
        // 成员说明：PVE 重连请求判定：依据当前数据包长度是否属于已知重连请求长度集合，供 Xbox Provider / PVE 模块识别协议阶段。
        public static bool IsPveReconnectRequest(this Packet p) => PVE_Reconnect.Contains(p.Length);
        public static bool IsPveQuestionableReconnectRequest(this Packet p) => p.Outbound && p.Length == PVE_ReconnectRequestLength;
        // 成员说明：PVE 服务包判定：依据负载长度匹配 PVE 服务数据包集合，供重同步过程决定是否放行。
        public static bool IsPveService(this Packet p) => PVE_Service.Contains(p.Length);

        
        
        // 代码作用：从运行时 Packet 的负载前四个字节按当前协议字节顺序解析 PVE 标识；数据长度不足或读取异常时返回 null。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static uint? GetPveId(this Packet packet)
        {
            try
            {
                var Payload = packet.Payload;
                if (Payload.Length < 4)
                    return null;
                return BitConverter.ToUInt32(new byte[] { Payload[3], Payload[2], Payload[1], Payload[0] }, 0);
            }
            catch (Exception e)
            {
                Logger.Error(e);
            }
            return null;
        }

        
        
        // 代码作用：对数据库中已保存的包执行相同的 PVE 标识解析，供日志查看器识别历史数据包。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static uint GetPveId(this DbPacket packet)
        {
            try
            {
                var Payload = packet.Payload;
                if (Payload.Length < 4)
                    return 0;
                return BitConverter.ToUInt32(new byte[] { Payload[3], Payload[2], Payload[1], Payload[0] }, 0);
            }
            catch (Exception e)
            {
                Logger.Error(e);
            }
            return 0;
        }

        
        
        // 代码作用：依据样本包构造一个相同网络方向的新包，复制 IP/TCP 或 UDP 的必要首部字段并重新计算校验和。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static unsafe Packet BuildSameDirection(this Packet p)
        {
            var id = p.SourceProvider.Connections[p.RemoteAddress].Last(x => x.Inbound == p.Inbound).ParseResult.IPV4Header->Id;
            
            var ipHeader = new IPV4Header
            {
                TTL = 128,
                Version =  IPVersion.V4,
                DstAddr = p.ParseResult.IPV4Header->DstAddr,
                SrcAddr = p.ParseResult.IPV4Header->SrcAddr,
                FragmentFlags = p.ParseResult.IPV4Header->FragmentFlags,
                FragOff0 = p.ParseResult.IPV4Header->FragOff0,
                Protocol = ProtocolType.Tcp,
                HdrLength = (byte)(sizeof(IPV4Header) / 4),
                Length = (ushort)(sizeof(IPV4Header) + sizeof(TcpHeader)),
                Id = ++id,
            };

            var packet = new WinDivertPacket(ipHeader.Length);
            var router = new WinDivertRouter(p.ParseResult.IPV4Header->DstAddr, p.ParseResult.IPV4Header->SrcAddr);
            var addr = router.CreateAddress();
            var writer = packet.GetWriter();
            writer.Write(ipHeader);

            if (p.ParseResult.TcpHeader is not null)
            {
                var tcpHeader = new TcpHeader
                {
                    Ack = false,
                    SrcPort = p.ParseResult.TcpHeader->SrcPort,
                    DstPort = p.ParseResult.TcpHeader->DstPort,
                    SeqNum = 0,
                    AckNum = 0,
                    Window = p.ParseResult.TcpHeader->Window,
                    HdrLength = (byte)(sizeof(TcpHeader) / 4),
                };
                writer.Write(tcpHeader);
            }

            if (p.ParseResult.UdpHeader is not null)
            {
                var udpHeader = new UdpHeader
                {
                    DstPort = p.ParseResult.UdpHeader->DstPort,
                    SrcPort = p.ParseResult.UdpHeader->SrcPort,
                    Length = (byte)(sizeof(UdpHeader) / 4),
                };
                writer.Write(udpHeader);
            }

            packet.CalcChecksums(addr);
            return new Packet(packet, addr, p.SourceProvider.PortRangeStart, p.SourceProvider.PortRangeEnd, p.SourceProvider)
            {
                Inbound = p.Inbound,
                IsSent = false,
                IsSaved = false,
            };
        }

        
        
        // 代码作用：复制原始 WinDivert 数据包和地址对象，保留方向与时间信息，供延迟队列或 TCP 缓存独立持有包副本。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static unsafe Packet Clone(this Packet p)
        {
            var addr = p.Addr.Clone();
            var pack = p.OriginalPacket.Clone();
            return new Packet(pack, addr, p.SourceProvider.PortRangeStart, p.SourceProvider.PortRangeEnd, p.SourceProvider)
            {
                Inbound = p.Inbound,
                CreatedAt = p.CreatedAt,
                IsSent = false,
                IsSaved = false
            };
        }

        
        
        // 代码作用：清除 TCP 首部中的控制标志和 ACK 数值；调用者可在后续重新设置首部状态。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static Packet ClearTcpFlags(this Packet p)
        {
            unsafe
            {
                p.ParseResult.TcpHeader->Rst = false;
                p.ParseResult.TcpHeader->Psh = false;
                p.ParseResult.TcpHeader->Syn = false;
                p.ParseResult.TcpHeader->Urg = false;
                p.ParseResult.TcpHeader->Fin = false;
                p.ParseResult.TcpHeader->Ack = false;
                p.ParseResult.TcpHeader->AckNum = 0;
            }
            return p;
        }

        
        
        // 代码作用：将序列号、确认号及 PSH/FIN/SYN/URG/RST 等 TCP 标志组合成日志文本，供数据库和日志界面显示。
        // 软件位置：该成员归属「数据包扩展工具：集中封装连接识别、游戏数据包类型判断、数据包复制/构造，以及 TCP 标志文本化等通用操作。」组件，是该组件在软件运行流程中的具体实现。
        public static string BuildTcpFlagsString(this Packet p)
        {
            var flags = p.Flags;
            var sb = new StringBuilder();
            if (p.SeqNum.HasValue) 
                sb.Append($"SEQ {p.SeqNum}.");
            if (flags.HasFlag(TcpFlags.ACK))
                sb.Append($"ACK {p.AckNum}.");
            if (flags.HasFlag(TcpFlags.PSH))
                sb.Append("PSH.");
            if (flags.HasFlag(TcpFlags.FIN))
                sb.Append("FIN.");
            if (flags.HasFlag(TcpFlags.SYN))
                sb.Append("SYN.");
            if (flags.HasFlag(TcpFlags.URG))
                sb.Append("URG.");
            if (flags.HasFlag(TcpFlags.RST))
                sb.Append("RST.");
            return sb.Length > 0 ? sb.ToString().Replace('.', ' ').Trim() : null;
        }
    }
}
