using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;



// 文件职责：TCP 标志位枚举：把 TCP 首部中的 ACK、FIN、PSH、RST、SYN、URG 等控制位统一表示为可组合标志。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Models
{
    [Flags]
    
    // 类型说明：TCP 首部标志位集合；使用 Flags 组合值表示一个包同时具有的多个 TCP 控制标志。
    public enum TcpFlags
    {
        None = 0,
        
        // 位含义：建立连接时同步序列号的标志。
        SYN = 1,
        
        // 位含义：确认号有效标志。
        ACK = 2,
        
        // 位含义：发送方结束发送的标志。
        FIN = 4,
        
        // 位含义：重置连接的标志。
        RST = 8,
        
        // 位含义：要求接收方尽快把数据交给应用层的标志。
        PSH = 16,
        
        // 位含义：紧急指针有效标志。
        URG = 32,
        ECE = 64,
        CWR = 128
    }
}
