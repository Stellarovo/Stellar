using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;



// 文件职责：计时器模块：提供不依赖网络 Provider 的模块激活状态，用于主界面及悬浮层计时显示。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：计时模块主体；仅切换 IsActivated 状态，不绑定网络 Provider。
    public class TimerModule : PacketModuleBase
    {
        
        
        // 代码作用：加载计时器图标和不使用端口的说明，创建纯 UI 计时模块。
        // 软件位置：该成员归属「计时器模块：提供不依赖网络 Provider 的模块激活状态，用于主界面及悬浮层计时显示。」组件，是该组件在软件运行流程中的具体实现。
        public TimerModule() : base("Timer", true, null)
        {
            Icon = System.Windows.Application.Current.FindResource("Clock") as Geometry;
            Description = "计时器 不使用任何端口❤";
        }

        
        
        // 代码作用：只翻转激活状态，主窗口和悬浮层据此显示/隐藏模块计时。
        // 软件位置：该成员归属「计时器模块：提供不依赖网络 Provider 的模块激活状态，用于主界面及悬浮层计时显示。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;
        }
    }
}
