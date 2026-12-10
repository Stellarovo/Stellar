using StellarWatch.Interception;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using WindivertDotnet;



// 文件职责：数据包运行时模型：把 WinDivert 原始包解析为方向、地址、端口、负载、TCP 标志和生命周期状态等可访问字段。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Models
{
    
    // 类型说明：运行时数据包对象；封装原始 WinDivert 包、解析结果、网络元数据及后续缓存/发送状态。
    public class Packet : IDisposable
    {
        
        // 字段说明：数据长度属性：直接从解析结果的 DataSpan 读取负载长度，不单独维护一份可能过期的数值。
        public int Length => Payload.Length;
        
        // 字段说明：只读负载视图：引用解析结果中的数据区域，避免为了检查包内容而额外复制字节数组。
        public ReadOnlySpan<byte> Payload => ParseResult!.DataSpan;

        
        // 字段说明：底层原始包对象：实际转发或重新注入网络时使用。
        public WinDivertPacket OriginalPacket;
        public WinDivertAddress Addr;
        public WinDivertParseResult ParseResult;

        
        // 字段说明：远端地址键：入站包使用源地址/源端口，出站包使用目标地址/目标端口，作为连接字典索引。
        public string RemoteAddress => Inbound ? $"{SrcAddr}:{SrcPort}" : $"{DstAddr}:{DstPort}";
        public IPAddress? SrcAddr;
        public IPAddress? DstAddr;
        public ushort SrcPort;
        public ushort DstPort;

        
        // 字段说明：方向标识：true 表示目标端口范围判定为入站方向，false 时 Outbound 属性返回 true。
        public bool Inbound;
        public bool Outbound => !Inbound;

        
        // 字段说明：捕获时间：用于排序、连接活动判断、缓存过期和计时器计算。
        public DateTime CreatedAt;
        public PacketProviderBase SourceProvider;

        
        // 字段说明：延迟状态标志：标记该包是否已放入延迟队列，避免保存/重排逻辑把它当作普通已完成包处理。
        public bool Delayed = false;
        public uint? AckNum;
        public uint? SeqNum;
        public TcpFlags Flags;

        // 成员说明：空数据包构造入口：初始化一个可供内部构造/复制流程填充的 Packet 对象。
        public Packet()
        {
        }

        
        
        // 代码作用：从 WinDivert 收到的原始包创建运行时模型，解析首部、计算校验和并按端口范围判定方向。
        // 软件位置：该成员归属「数据包运行时模型：把 WinDivert 原始包解析为方向、地址、端口、负载、TCP 标志和生命周期状态等可访问字段。」组件，是该组件在软件运行流程中的具体实现。
        public unsafe Packet(WinDivertPacket packet, WinDivertAddress addr, int start, int finish, PacketProviderBase source)
        {
            CreatedAt = DateTime.Now;
            SourceProvider = source;
            OriginalPacket = packet;
            Addr = addr;
            ParseResult = OriginalPacket.GetParseResult();
            Recalc();
            Inbound = SrcPort >= start && SrcPort <= finish;
        }

        
        
        // 代码作用：重新计算原始包校验和，并从 IPv4/IPv6、UDP/TCP 首部同步源/目标地址和端口等属性。
        // 软件位置：该成员归属「数据包运行时模型：把 WinDivert 原始包解析为方向、地址、端口、负载、TCP 标志和生命周期状态等可访问字段。」组件，是该组件在软件运行流程中的具体实现。
        public unsafe void Recalc()
        {
            if (ParseResult is null)
                throw new ArgumentNullException(nameof(ParseResult));

            OriginalPacket.CalcChecksums(Addr);

            SrcAddr = ParseResult.IPV4Header != null
                ? ParseResult.IPV4Header->SrcAddr
                : ParseResult.IPV6Header->SrcAddr;

            DstAddr = ParseResult.IPV4Header != null
                ? ParseResult.IPV4Header->DstAddr
                : ParseResult.IPV6Header->DstAddr;

            if (ParseResult.UdpHeader != null)
            {
                SrcPort = ParseResult.UdpHeader->SrcPort;
                DstPort = ParseResult.UdpHeader->DstPort;
            }

            if (ParseResult.TcpHeader != null)
            {
                ParseTcpFlags();
                DstPort = ParseResult.TcpHeader->DstPort;
                SrcPort = ParseResult.TcpHeader->SrcPort;
            }
        }

        
        
        // 代码作用：读取 TCP 首部的序列号、确认号和控制位，将它们转换为 TcpFlags 及对应的数值字段。
        // 软件位置：该成员归属「数据包运行时模型：把 WinDivert 原始包解析为方向、地址、端口、负载、TCP 标志和生命周期状态等可访问字段。」组件，是该组件在软件运行流程中的具体实现。
        public unsafe void ParseTcpFlags()
        {
            Flags = TcpFlags.None;
            if (ParseResult.TcpHeader->Ack)
            {
                Flags |= TcpFlags.ACK;
                AckNum = ParseResult.TcpHeader->AckNum;
            }
            SeqNum = ParseResult.TcpHeader->SeqNum;
            if (ParseResult.TcpHeader->Fin)
                Flags |= TcpFlags.FIN;
            if (ParseResult.TcpHeader->Psh)
                Flags |= TcpFlags.PSH;
            if (ParseResult.TcpHeader->Rst)
                Flags |= TcpFlags.RST;
            if (ParseResult.TcpHeader->Syn)
                Flags |= TcpFlags.SYN;
            if (ParseResult.TcpHeader->Urg)
                Flags |= TcpFlags.URG;
        }

        // 成员说明：数据库保存状态：避免清理循环重复写入同一条数据包记录。
        public bool IsSaved;
        // 成员说明：网络发送状态：标记原始包是否已经重新注入，防止普通发送路径重复发送。
        public bool IsSent;

        
        
        // 代码作用：释放底层 WinDivertPacket 和 WinDivertAddress，结束该 Packet 对非托管资源的占用。
        // 软件位置：该成员归属「数据包运行时模型：把 WinDivert 原始包解析为方向、地址、端口、负载、TCP 标志和生命周期状态等可访问字段。」组件，是该组件在软件运行流程中的具体实现。
        public void Dispose()
        {
            OriginalPacket?.Dispose();
            Addr?.Dispose();
        }
    }
}
