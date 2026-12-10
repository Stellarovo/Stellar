using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;

using WindivertDotnet;



// 文件职责：Solo 功能模块：挂接 Players Provider，根据模块开关决定是否允许该 Provider 的数据包继续通过。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：Solo 模块主体；作为 Players Provider 的简单总开关，激活时阻止该 Provider 的普通包放行。
    public class SoloModule : PacketModuleBase
    {
        
        
        // 代码作用：初始化 Solo 图标、端口说明并绑定 Players Provider。
        // 软件位置：该成员归属「Solo 功能模块：挂接 Players Provider，根据模块开关决定是否允许该 Provider 的数据包继续通过。」组件，是该组件在软件运行流程中的具体实现。
        public SoloModule() : base("Solo", true, InterceptionManager.GetProvider("Players"))
        {
            Icon = System.Windows.Application.Current.FindResource("LonelyIcon") as Geometry;
            Description = "使用端口[443]阻止匹配队友";
        }

        
        
        // 代码作用：切换 Solo 功能的激活状态。
        // 软件位置：该成员归属「Solo 功能模块：挂接 Players Provider，根据模块开关决定是否允许该 Provider 的数据包继续通过。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;
        }

        
        
        // 代码作用：先执行基类发送状态判断，再根据 IsActivated 返回是否允许当前玩家端口包继续通过。
        // 软件位置：该成员归属「Solo 功能模块：挂接 Players Provider，根据模块开关决定是否允许该 Provider 的数据包继续通过。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet packet)
        {
            if (!base.AllowPacket(packet)) return false;

            return !IsActivated;
        }
    }
}
