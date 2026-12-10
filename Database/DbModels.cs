using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;



// 文件职责：数据库实体定义：把网络数据包、运行日志及日志级别映射为 SQLite 表结构，供日志窗口和数据记录功能使用。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Database
{
    
    // 类型说明：网络包数据库实体；一条记录对应一个捕获的数据包，保存原始负载、地址端口、方向、发送状态和时间。
    public class DbPacket
    {
        
        // 字段说明：数据包负载与网络元数据字段：Payload 保存捕获时的原始数据内容，地址/端口描述端点，方向和发送状态描述包的处理结果。
        public byte[] Payload { get; set; }
        // 成员说明：TCP 标志文本：保存包的 ACK/FIN/PSH/RST/SYN/URG 等标志摘要；UDP 包或无标志包可为空。
        public string? Flags { get; set; }
        // 成员说明：负载长度：记录捕获时 Payload 的字节数，便于日志列表按包大小展示和筛选。
        public int Length { get; set; }

        // 成员说明：源 IP 地址：记录数据包网络层的发送端地址。
        public string SrcAddr { get; set; }
        // 成员说明：目标 IP 地址：记录数据包网络层的接收端地址。
        public string DstAddr { get; set; }
        // 成员说明：源端口：记录传输层发送端端口；因协议/解析情况可能为空。
        public int? SrcPort { get; set; }
        // 成员说明：目标端口：记录传输层接收端端口；日志窗口据此识别 3074 等游戏流量。
        public int? DstPort { get; set; }

        // 成员说明：入站方向标记：表示数据包是否按 Provider 端口范围判定为进入本机的流量。
        public bool IsInbound { get; set; }
        // 成员说明：发送状态：表示捕获包最终是否已被重新注入网络，供日志查看器区分放行和阻止状态。
        public bool IsSent { get; set; }
        [Key]
        
        // 字段说明：数据库主键字段：由 EF Core 标记为 Key，用于唯一定位每条数据包或日志记录。
        public ulong Id { get; set; }

        // 成员说明：捕获时间：保存数据包被程序记录时的本地时间，供日志排序、日期筛选和活动时间计算。
        public DateTime CreatedAt { get; set; }
    }

    
    // 类型说明：日志数据库实体；保存单条程序日志的级别、文本内容和产生时间。
    public class DbLog
    {
        [Key]
        
        // 字段说明：数据库主键字段：由 EF Core 标记为 Key，用于唯一定位每条数据包或日志记录。
        public ulong Id { get; set; }
        
        // 字段说明：日志记录字段：Type 决定日志等级，Text 保存具体内容，CreatedAt 记录发生时间。
        public LogLevel Type { get; set; }
        // 成员说明：日志正文：保存 Logger 产生的消息文本，供日志窗口展示和关键字过滤。
        public string? Text { get; set; }
        // 成员说明：捕获时间：保存数据包被程序记录时的本地时间，供日志排序、日期筛选和活动时间计算。
        public DateTime CreatedAt { get; set; }
    }

    
    // 类型说明：数据库日志类别；用于区分调试、普通信息、警告、错误、致命错误和按键记录。
    public enum LogLevel
    {
        Debug,
        Info,
        Warning,
        Error,
        Fatal,
        Keypresses
    }
}
