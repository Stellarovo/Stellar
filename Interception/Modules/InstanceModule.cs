using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;



// 文件职责：30K 实例连接模块：挂接 30000 端口 Provider，控制实例连接方向的数据包放行与拦截，并按设置释放缓存。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：实例连接模块主体；基于 30000 Provider 控制传输方向，并在关闭时按缓冲设置处理尚未放行的包。
    public class InstanceModule : PacketModuleBase
    {
        PacketProviderBase provider;
        
        
        // 代码作用：初始化 30K 模块图标、用途说明、关联 Provider 和自动缓存配置。
        // 软件位置：该成员归属「30K 实例连接模块：挂接 30000 端口 Provider，控制实例连接方向的数据包放行与拦截，并按设置释放缓存。」组件，是该组件在软件运行流程中的具体实现。
        public InstanceModule() : base("З0K", true, InterceptionManager.GetProvider("30000"))
        {
            Icon = System.Windows.Application.Current.FindResource("Traveller") as Geometry;
            Description = @"保持重新连接状态 阻止加入友军

在加入友军前勾住30K即可呆在外场
该功能一般配合 重新连接 使用
可使玩家进入最新的开门加载点

端口 [30k]";
            provider = PacketProviders.First();
            Buffer = Config.GetNamed(Name).GetSettings<bool>("Buffer");
        }

        
        
        // 代码作用：切换 30K 模块；关闭时异步遍历 30000 端口连接并释放此前阻止的远端数据包。
        // 软件位置：该成员归属「30K 实例连接模块：挂接 30000 端口 Provider，控制实例连接方向的数据包放行与拦截，并按设置释放缓存。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;
            if (!IsActivated)
            {
                Task.Run(async () =>
                {
                    foreach (var addr in TcpReordering.Cache.Keys.Where(x => x.Contains(":300")).ToArray())
                    {
                        try
                        {
                            var send = TcpReordering.Cache[addr].Location[FlagType.Remote].Blocked.ToArray();
                            TcpReordering.Cache[addr].Location[FlagType.Remote].Blocked.Clear();

                            if (!send.Any()) continue;

                            foreach (var p in send)
                            {
                                p.CreatedAt = DateTime.Now;
                                p.Delayed = false;
                                p.AckNum = 0; 
                                p.SourceProvider.StorePacket(p);
                                if (Buffer && !p.Flags.HasFlag(TcpFlags.FIN) && !p.Flags.HasFlag(TcpFlags.RST)) await p.SourceProvider.SendPacket(p, true);

                                Logger.Debug($"{Name}: Seq dist {TcpReordering.Cache[addr].Location[FlagType.Remote].HighSeq - p.SeqNum}");
                            }

                            Logger.Debug($"{Name}: Sent {send.Length} on {addr}");

                        }
                        catch (Exception e)
                        {
                            Logger.Error(e, "at 30k");
                        }
                    }
                });
            }
        }

        public static bool Buffer;
        
        
        // 代码作用：模块激活时按当前实现放行出站包和空负载包，阻止其余入站负载包。
        // 软件位置：该成员归属「30K 实例连接模块：挂接 30000 端口 Provider，控制实例连接方向的数据包放行与拦截，并按设置释放缓存。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            if (!base.AllowPacket(p)) return false;

            if (!IsActivated) return true;

            if (p.Outbound || p.Length == 0) return true;

            return false;
        }
    }
}
