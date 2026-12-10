using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;



// 文件职责：Kick 功能模块：依据 Players Provider 中的连接数据包与方向条件决定是否放行连接流量。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：Kick 模块主体；根据玩家连接包长度、方向及模块状态计算当前包是否允许通过。
    public class KickModule : PacketModuleBase
    {
        // 成员说明：Host 模式标志：控制 Kick 模块采用主机侧连接包序列判定还是普通玩家侧判定。
        public bool Host { get; set; }
        
        
        // 代码作用：初始化 Kick 模块并关联 Players Provider，同时加载断开连接图标。
        // 软件位置：该成员归属「Kick 功能模块：依据 Players Provider 中的连接数据包与方向条件决定是否放行连接流量。」组件，是该组件在软件运行流程中的具体实现。
        public KickModule() : base("Kick", true, InterceptionManager.GetProvider("Players"))
        {
            Icon = System.Windows.Application.Current.FindResource("DisconnectIcon") as Geometry;
        }
        
        
        // 代码作用：切换 Kick 模块状态，并重置上一条入站包时间记录，避免沿用上次操作的判定状态。
        // 软件位置：该成员归属「Kick 功能模块：依据 Players Provider 中的连接数据包与方向条件决定是否放行连接流量。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;
            inLast = DateTime.MinValue;
        }

        DateTime inLast;
        int[] Reconnect = new int[] { 1300, 100, 315 };
        
        
        // 代码作用：根据玩家连接包长度、包方向、Host 状态和已识别的重连序列决定当前包是否通过。
        // 软件位置：该成员归属「Kick 功能模块：依据 Players Provider 中的连接数据包与方向条件决定是否放行连接流量。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            if (!base.AllowPacket(p)) return false;

            if (!IsActivated)
                return true;

            int[] inRecon = new int[] { 39, 58 };

            int[] c = new int[] { 9, 1300, 11, 25 }; 

            if (Host)
            {
                if (p.Outbound && inLast == DateTime.MinValue && p.Length == 1300)
                    inLast = DateTime.Now;

                if (DateTime.Now - StartTime > TimeSpan.FromSeconds(27))
                {
                    ForceDisable();
                    return true;
                }

                return p.Outbound || p.Length == 1300;
            }
            else
            {
                if (p.Outbound && inLast == DateTime.MinValue && p.Length == 1300)
                    inLast = DateTime.Now;

                if (inLast != DateTime.MinValue && DateTime.Now - inLast > TimeSpan.FromSeconds(26)) 
                {
                    Logger.Debug($"{Name}: Disabled cuz timeout");
                    ForceDisable();
                    return true;
                }

                return p.Outbound && c.Contains(p.Length) || p.Length == 1300;
            }
            return true;
        }
    }
}
