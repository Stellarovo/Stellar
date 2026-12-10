using Microsoft.EntityFrameworkCore;

using StellarWatch.Database;
using StellarWatch.Models;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Media;

using WindivertDotnet;



// 文件职责：Reconnect 功能模块：使用最近捕获到的双向连接数据构造并发送 TCP 重置报文，触发连接重新建立。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：Reconnect 模块主体；从 30000 连接缓存中选择双向样本包，构造 RST 包并执行注入。
    public class ReconnectModule : PacketModuleBase
    {
        PacketProviderBase _30k;
        
        
        // 代码作用：初始化 Reconnect 图标、界面说明并保存 30000 Provider 引用，供后续读取最近连接样本。
        // 软件位置：该成员归属「Reconnect 功能模块：使用最近捕获到的双向连接数据构造并发送 TCP 重置报文，触发连接重新建立。」组件，是该组件在软件运行流程中的具体实现。
        public ReconnectModule() : base("Reconnect", false, InterceptionManager.GetProvider("30000"))
        {
            IsActivated = false;
            Icon = System.Windows.Application.Current.FindResource("ReconnectIcon") as Geometry ?? Icon;
            Description =
@"重新连接游戏

重置世界资源 或者保住自己的无暇标

若卡框架后导致不能走机制或怪不打你
则可使用该功能重置自己的假身状态

一般用于将自己传送至队长附近加载点
该功能可配合 30k 使用(勾10秒解)

端口[30k]";

            _30k = PacketProviders.First();
        }

        
        
        // 代码作用：触发一次短暂的重连操作：遍历近期活动连接，对满足时间窗口的连接调用 Inject，然后在短延时后关闭激活状态。
        // 软件位置：该成员归属「Reconnect 功能模块：使用最近捕获到的双向连接数据构造并发送 TCP 重置报文，触发连接重新建立。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = true;
            StartTime = DateTime.Now;

            foreach (var addr in _30k.Connections.Keys.ToArray())
            {
                try
                {
                    if (_30k.Connections.TryGetValue(addr, out var q) && q is not null && DateTime.Now - q.LastOrDefault()?.CreatedAt < TimeSpan.FromSeconds(10))
                        Inject(addr);

                }
                catch (Exception e)
                {
                    Logger.Error(e);
                }
                
            }

            Task.Run(async () =>
            {
                await Task.Delay(150);
                IsActivated = false;
            });
        }

        
        
        // 代码作用：从连接历史中分别选择出站和入站样本，复制包首部并设置 TCP RST 位，重新计算数据后注入两个方向。
        // 软件位置：该成员归属「Reconnect 功能模块：使用最近捕获到的双向连接数据构造并发送 TCP 重置报文，触发连接重新建立。」组件，是该组件在软件运行流程中的具体实现。
        unsafe void Inject(string addr)
        {
            var con = _30k.Connections[addr];
            var out_example = con.LastOrDefault(x => !x.Inbound && x.Length != 0);
            var in_example = con.LastOrDefault(x => x.Inbound && x.Length != 0);

            if (out_example is null || in_example is null)
            {
                Logger.Warning($"{Name}: Can't kill {addr}");
                return;
            }

            var p1 = out_example.BuildSameDirection();
            p1.ParseResult.TcpHeader->Rst = true;
            p1.Recalc();
            _30k.StorePacket(p1);
            _30k.SendPacket(p1, true);

            
            var p2 = in_example.BuildSameDirection();
            p2.ParseResult.TcpHeader->Rst = true;
            p2.Recalc();
            _30k.StorePacket(p2);
            _30k.SendPacket(p2, true);
        }
    }
}
