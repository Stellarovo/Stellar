using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;



// 文件职责：Revive 功能模块：根据 Players Provider 捕获的数据包识别复活相关流量，并按时间条件管理拦截与自动停用。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：Revive 模块主体；跟踪玩家连接上的特定长度数据包，记录已识别连接并运行自动关闭计时。
    public class ResModule : PacketModuleBase
    {
        PacketProviderBase provider;
        
        
        // 代码作用：设置 Revive 模块说明并绑定 Players Provider，后续用它访问玩家连接和延迟队列。
        // 软件位置：该成员归属「Revive 功能模块：根据 Players Provider 捕获的数据包识别复活相关流量，并按时间条件管理拦截与自动停用。」组件，是该组件在软件运行流程中的具体实现。
        public ResModule() : base("Revive", false, InterceptionManager.GetProvider("Players"))
        {
            Description =
@"一币多拉

勾上后可在 突袭 竞速 首日等活动
无限消耗玩家右下角的单个复活币

勾上后等待3秒 可使用单币拉所有人
不生效就是没等待 10秒后自动解勾
*宗师 割喉壮举无法生效

端口[27k]";
            provider = InterceptionManager.GetProvider("Players");
        }

        
        
        // 代码作用：切换 Revive 模块；启用时重置计时、黑名单和最高活动时间并创建取消令牌，关闭时取消任务并清空黑名单。
        // 软件位置：该成员归属「Revive 功能模块：根据 Players Provider 捕获的数据包识别复活相关流量，并按时间条件管理拦截与自动停用。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;

            if (IsActivated)
            {
                StartTime = DateTime.Now;
                disable = null;
                blacklist.Clear();
                highest = DateTime.MinValue;
                cts = new CancellationTokenSource();
            }
            else
            {
                cts.Cancel();
                blacklist.Clear();
            }
        }

        Task disable;
        CancellationTokenSource cts;
        TimeSpan delay = TimeSpan.FromSeconds(2.5);
        // 成员说明：最近高水位时间：记录 Revive 流程中最新识别到的目标包时间，辅助超时与自动停用判断。
        DateTime highest = DateTime.MinValue;
        HashSet<string> blacklist = new ();
        
        
        // 代码作用：识别指定长度的入站数据包并把连接加入黑名单；其余包按连接状态延迟或阻止，达到超时/成功条件时自动关闭模块。
        // 软件位置：该成员归属「Revive 功能模块：根据 Players Provider 捕获的数据包识别复活相关流量，并按时间条件管理拦截与自动停用。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            if (!base.AllowPacket(p)) return false;

            if (!IsActivated) return true;

            var r = p.RemoteAddress;
            var black = blacklist.Contains(r);
            var any = blacklist.Any();

            
            if (DateTime.Now - StartTime > TimeSpan.FromSeconds(10) && !any)
            {
                ForceDisable();
                Logger.Debug($"{Name}: Disabled after timeout");
                return true;
            }

            if (p.Outbound) return true;

            if (p.Length >= 1215 && p.Length <= 1225)
            {
                if (DateTime.Now > highest) highest = DateTime.Now;

                if (!black)
                {
                    blacklist.Add(r);
                    provider.Delay.RemoveAll(x => x.RemoteAddress == r);
                    Logger.Debug($"{Name}: Found at {r}");

                    disable ??= Task.Run(async () =>
                    {
                        Logger.Debug($"{Name}: Self disable timer start");

                        while (!cts.IsCancellationRequested)
                        {
                            var del = (highest + delay) - DateTime.Now;
                            if (del > TimeSpan.Zero) 
                            {
                                await Task.Delay(del, cts.Token);
                            }
                            else
                            {
                                ForceDisable();
                                Logger.Debug($"{Name}: Disabled with successful reconnect");
                            }
                        }
                    });
                }
                else Logger.Debug($"{Name}: Repeat at {r}");
                return false;
            }

            if (black || provider.Connections[r].IsReadonlyPlayerConnection()) return false;

            provider.DelayPacket(p, TimeSpan.FromSeconds(1));
            return false;
        }
    }
}
