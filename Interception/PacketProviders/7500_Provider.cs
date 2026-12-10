using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WindivertDotnet;



// 文件职责：7500 端口 Provider：通过 WinDivert 捕获 TCP 7500–7509 端口范围内的网络数据包。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.PacketProviders
{
    
    // 类型说明：7500 端口捕获器实现；仅负责创建对应 TCP 端口范围的 WinDivert 捕获实例。
    public class _7500_Provider : PacketProviderBase
    {
        
        
        // 代码作用：注册名为 7500 的 Provider，并设定捕获端口范围为 7500 至 7509。
        // 软件位置：该成员归属「7500 端口 Provider：通过 WinDivert 捕获 TCP 7500–7509 端口范围内的网络数据包。」组件，是该组件在软件运行流程中的具体实现。
        public _7500_Provider() : base("7500", 7500, 7509, true)
        {
        }

        
        
        // 代码作用：创建只匹配 TCP 且远端端口位于 7500–7509 的 WinDivert 网络层过滤器。
        // 软件位置：该成员归属「7500 端口 Provider：通过 WinDivert 捕获 TCP 7500–7509 端口范围内的网络数据包。」组件，是该组件在软件运行流程中的具体实现。
        protected override WinDivert CreateInstance()
        {
            return Divert = new WinDivert(Filter.True.And(x => x.IsTcp && x.Network.RemotePort >= 7500 && x.Network.RemotePort <= 7509), WinDivertLayer.Network);
        }
    }
}
