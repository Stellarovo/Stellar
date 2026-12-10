using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

using WindivertDotnet;



// 文件职责：30000 端口 Provider：捕获 TCP 30000–30009 端口流量，并从负载中提取可读标识写入调试日志。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.PacketProviders
{
    
    // 类型说明：30000 端口捕获器实现；定义 TCP 过滤表达式，并记录负载中识别出的实例/流量文本。
    public class _30000_Provider : PacketProviderBase
    {
        
        
        // 代码作用：设置 30000 Provider 名称和端口范围，并把内存包保留窗口延长为 20 秒。
        // 软件位置：该成员归属「30000 端口 Provider：捕获 TCP 30000–30009 端口流量，并从负载中提取可读标识写入调试日志。」组件，是该组件在软件运行流程中的具体实现。
        public _30000_Provider() : base("30000", 30000, 30009, true)
        {
            BufferSeconds = 20;
        }

        
        
        // 代码作用：创建 TCP 过滤器，只捕获远端端口在 30000–30009 范围内的数据包。
        // 软件位置：该成员归属「30000 端口 Provider：捕获 TCP 30000–30009 端口流量，并从负载中提取可读标识写入调试日志。」组件，是该组件在软件运行流程中的具体实现。
        protected override WinDivert CreateInstance()
        {
            return Divert = new WinDivert(Filter.True.And(x => x.IsTcp && x.Network.RemotePort >= 30000 && x.Network.RemotePort <= 30009), WinDivertLayer.Network);
        }

        
        
        // 代码作用：把数据包负载按 ASCII 解码并提取连续标识文本，写入调试日志后继续执行订阅模块的过滤规则。
        // 软件位置：该成员归属「30000 端口 Provider：捕获 TCP 30000–30009 端口流量，并从负载中提取可读标识写入调试日志。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            var text = Encoding.ASCII.GetString(p.Payload);
            var matchesAny = Regex.Matches(text, @"(?!\d)[A-Z|a-z|\d]{7,}");
            if (matchesAny.Any())
            {
                string message = matchesAny[0].Value;

                if (message.StartsWith("DESTINY"))
                {
                    message = $"{Name}: New instance";
                }
                else
                {
                    message = $"{Name}: {(p.Inbound ? "DL" : "UL")} {p.Length} - {string.Join(" > ", matchesAny.Select(x => x.Value))}";
                }

                Logger.Debug(message);
            }

            return base.AllowPacket(p);
        }
    }
}
