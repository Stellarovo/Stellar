using Microsoft.EntityFrameworkCore.ValueGeneration.Internal;
using StellarWatch.Interception.PacketProviders;
using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Media;



// 文件职责：API Block 功能模块：挂接 7500 端口 Provider，处理该模块的数据包拦截、缓存释放和自动停用条件。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：API Block 模块主体；负责在 7500 Provider 上执行该模块的开关、包过滤、缓存释放与定时停用。
    public class ApiModule : PacketModuleBase
    {
        
        
        // 代码作用：加载 API Block 的图标和说明，从模块配置读取自动停用及缓冲选项，并绑定 7500 Provider。
        // 软件位置：该成员归属「API Block 功能模块：挂接 7500 端口 Provider，处理该模块的数据包拦截、缓存释放和自动停用条件。」组件，是该组件在软件运行流程中的具体实现。
        public ApiModule() : base("API Block", true, InterceptionManager.GetProvider("7500"))
        {
            Icon = System.Windows.Application.Current.FindResource("ApiblockIcon") as Geometry;
            Description = 
@"老牌卡框架端口 常用于卡象与洛

配合3074卡旗 勾住2秒后可以无限摸旗
主要功能是提前给BOSS造成伤害

拿洛勾住切二象性 并按住鼠标左右键
瞄头解勾 成功开枪则可提前造成伤害
同时也可以在SE尾王 狙切狙 打扣子

*可以用象与洛杀队友

端口 [7500]";

            Disable = Config.GetNamed(Name).GetSettings<bool>("SelfDisable");
            Buffer = Config.GetNamed(Name).GetSettings<bool>("Buffer");
        }

        public static bool Disable;
        public static bool Buffer;

        
        
        // 代码作用：切换拦截状态；开启时启动容量/时间监控，关闭时取消监控并按连接逐条释放 TCP 重排缓存。
        // 软件位置：该成员归属「API Block 功能模块：挂接 7500 端口 Provider，处理该模块的数据包拦截、缓存释放和自动停用条件。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;

            if (IsActivated)
            {
                reachedCapacity = DateTime.MaxValue;
                captured = false;

                cts = new CancellationTokenSource();
                Task.Run(async () =>
                {
                    while (IsActivated && !cts.IsCancellationRequested)
                    {
                        if (!captured)
                        {
                            await Task.Delay(5000, cts.Token);
                            continue;
                        }

                        if (!Disable)
                        {
                            await Task.Delay(500, cts.Token);
                            continue;
                        }

                        var cap = DateTime.Now - reachedCapacity;
                        var last = DateTime.Now - latest;

                        if (cap.TotalSeconds > 54 || (cap.TotalSeconds > 19 && last.TotalSeconds > 24))
                        {
                            Logger.Debug($"{Name}: Timed trigger [2]");
                            ForceDisable();
                        }

                        await Task.Delay(1000, cts.Token);
                    }
                    cts.Dispose();
                });
            }
            else
            {
                cts.Cancel();
                Task.Run(async () =>
                {
                    Logger.Debug($"{Name}: {(DateTime.Now - latest).TotalSeconds}sec since latest");
                    Logger.Debug($"{Name}: {(DateTime.Now - reachedCapacity).TotalSeconds}sec since first 1460");
                    foreach (var addr in TcpReordering.Cache.Keys.Where(x => x.Contains(":750")).ToArray())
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
                                if (Buffer) await p.SourceProvider.SendPacket(p, true);

                                Logger.Debug($"{Name}: Seq dist {TcpReordering.Cache[addr].Location[FlagType.Remote].HighSeq - p.SeqNum}");
                            }

                            Logger.Debug($"{Name}: Sent {send.Length} on {addr}");

                        }
                        catch (Exception e)
                        {
                            Logger.Error(e, "at API Block");
                        }
                    }
                });
            }
        }

        bool captured = false;
        DateTime latest;
        DateTime reachedCapacity;
        CancellationTokenSource cts;
        
        
        // 代码作用：执行 API Block 包过滤：识别复位包、捕获状态、被缓存的入站数据和容量边界，并决定是否拦截当前数据包。
        // 软件位置：该成员归属「API Block 功能模块：挂接 7500 端口 Provider，处理该模块的数据包拦截、缓存释放和自动停用条件。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            if (!base.AllowPacket(p)) return false;

            if (!IsActivated) return true;

            if (p.Inbound && p.Flags.HasFlag(TcpFlags.RST) && Disable)
            {
                Logger.Debug($"{Name}: Weasel :<");
                ForceDisable();
                return true;
            }

            if (!captured && TcpReordering.Cache[p.RemoteAddress].Location[FlagType.Remote].Blocked.Any())
            {
                var last = TcpReordering.Cache[p.RemoteAddress].Location[FlagType.Remote].Blocked.Max(x => x.CreatedAt);
                if (p.CreatedAt - last > TimeSpan.FromMilliseconds(100))
                {
                    captured = true;
                    Logger.Debug($"{Name}: Captured");
                }
            }

            if (p.Inbound)
            {
                if (!captured && p.Flags.HasFlag(TcpFlags.PSH) && p.Length > 0)
                {
                    return false;
                }

                if (captured && TcpReordering.Cache[p.RemoteAddress].Location[FlagType.Remote].Blocked.Any(x => x.SeqNum == p.SeqNum))
                {
                    latest = p.CreatedAt;

                    if (reachedCapacity == DateTime.MaxValue)
                    {
                        var min = TcpReordering.Cache[p.RemoteAddress].Location[FlagType.Remote].Blocked.Min(x => x.SeqNum);
                        var limit = min + 1460;

                        if (p.SeqNum + p.Length == limit)
                        {
                            Logger.Debug($"{Name}: Capacity");
                            reachedCapacity = p.CreatedAt;
                        }
                    }

                    return false;
                }
            }

            return true;
        }
    }
}
