using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

using WindivertDotnet;



// 文件职责：Players Provider：捕获 UDP 27015–27200 玩家连接流量，并为玩家连接同步状态保留数据结构。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.PacketProviders
{
    
    // 类型说明：玩家网络捕获器；定义 UDP 玩家端口过滤器，并保存每条连接的重同步时间与标识信息。
    public class PlayersProvider : PacketProviderBase
    {
        
        
        
        // 代码作用：创建 Players Provider，并指定玩家 UDP 流量使用的本地端口范围。
        // 软件位置：该成员归属「Players Provider：捕获 UDP 27015–27200 玩家连接流量，并为玩家连接同步状态保留数据结构。」组件，是该组件在软件运行流程中的具体实现。
        public PlayersProvider() : base ("Players", 27015, 27200)
        {
        }

        
        // 类型说明：单条玩家连接的重同步状态；记录关闭、开始、入站结束、出站结束时间及关联标识。
        public class ResyncInfo
        {
            // 成员说明：最近关闭时间：记录该玩家连接最近一次被识别为结束/关闭的时刻。
            public DateTime LastClosed { get; set; }
            // 成员说明：重同步开始时间：记录当前玩家连接这一轮双向同步开始的时刻。
            public DateTime LastStart { get; set; }
            // 成员说明：入站结束时间：记录远端到本机方向的重同步阶段结束时刻。
            public DateTime LastEndInbound { get; set; }
            // 成员说明：出站结束时间：记录本机到远端方向的重同步阶段结束时刻。
            public DateTime LastEndOutbound { get; set; }

            // 成员说明：连接标识列表：保存从该玩家连接重同步过程中收集到的协议 ID，供连接状态关联和调试使用。
            public List<string> Ids { get; set; } = new ();

            public bool InboundActive => LastEndInbound < LastStart;
            public bool OutboundActive => LastEndOutbound < LastStart;
            public bool Active => InboundActive && OutboundActive;
        }

        // 成员说明：玩家连接重同步字典：以 RemoteAddress 为键，为每条 UDP 玩家连接保存独立的重同步状态。
        public Dictionary<string, ResyncInfo> Resyncs { get; set; } = new();
        
        
        // 代码作用：当前实现沿用 Provider 基类的订阅模块聚合规则；保留重写点以便扩展玩家包过滤。
        // 软件位置：该成员归属「Players Provider：捕获 UDP 27015–27200 玩家连接流量，并为玩家连接同步状态保留数据结构。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            return base.AllowPacket(p);
        }

        
        
        // 代码作用：创建 UDP 过滤器，只捕获远端端口位于 27015–27200 的玩家连接数据包。
        // 软件位置：该成员归属「Players Provider：捕获 UDP 27015–27200 玩家连接流量，并为玩家连接同步状态保留数据结构。」组件，是该组件在软件运行流程中的具体实现。
        protected override WinDivert CreateInstance()
        {
            return Divert = new WinDivert(Filter.True.And(x => x.IsUdp && x.Network.RemotePort >= 27015 && x.Network.RemotePort <= 27200), WinDivertLayer.Network);
        }
    }
}
