using RateLimiter;
using StellarWatch.Models;
using StellarWatch.Utility;
using StellarWatch.Windows;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media;



// 文件职责：Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules 
{
    
    // 类型说明：Multishot 模块主体；监听玩家输入与两个网络 Provider，并在限定时间内按模式拦截或延迟数据包。
    public class MultishotModule : PacketModuleBase
    {
        PacketProviderBase playersProvider;
        PacketProviderBase xboxProvider;

        public static double MaxTime;
        public static bool PlayersMode;
        public static bool WaitShot;
        public static bool Inbound;
        public static bool Outbound;

        
        
        // 代码作用：取得 Players 与 Xbox 两个 Provider，读取射击时间限制、玩家模式、检测选项和方向开关，并注册额外快捷键监听器。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        public MultishotModule() : base("Multishot", false, InterceptionManager.GetProvider("Players"), InterceptionManager.GetProvider("Xbox"))
        {
            Icon = System.Windows.Application.Current.FindResource("CrosshairIcon") as Geometry;
            Description = "[PATCHED]";

            playersProvider = InterceptionManager.GetProvider("Players");
            xboxProvider = InterceptionManager.GetProvider("Xbox");

            MaxTime = Math.Clamp(Config.GetNamed(Name).GetSettings<double>("TimeLimit"), 0.5, 1.8);
            PlayersMode = Config.GetNamed(Name).GetSettings<bool>("PlayersMode");
            WaitShot = Config.GetNamed(Name).GetSettings<bool>("ShotDetection");
            Inbound = Config.GetNamed(Name).GetSettings<bool>("Inbound");
            Outbound = Config.GetNamed(Name).GetSettings<bool>("Outbound");
            Togglable = Config.GetNamed(Name).GetSettings<bool>("Togglable");

            KeyListener.KeysPressed += PlayersKeybindHandler;
            KeyListener.KeysPressed += ShootButtonTracker;

            PlayersKeybind.AddRange(Config.GetNamed(Name).GetSettings<List<Keycode>>("PlayersKeybind"));
        }

        
        
        // 代码作用：监视鼠标左键按下事件；在游戏有焦点且模块条件满足时记录最近一次射击触发时间并进入拦截状态。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        private void ShootButtonTracker(LinkedList<Keycode> keycode)
        {
            if (keycode.Any(x => x == Keycode.VK_LMB))
            {
                lastLMB = DateTime.Now;

                if (!block && IsActivated && (Outbound || Inbound) &&
                    (DateTime.Now - correction < TimeSpan.FromSeconds(0.5) || !WaitShot) &&
                    OverlayWindow.CheckGameFocus())
                {
                    lastShot = StartTime = DateTime.Now;
                    block = true;
                    if (Togglable) MainWindow.Instance.Dispatcher.BeginInvoke(() => EnableSound.Play());
                    Logger.Debug($"{Name}: Recent start found");
                }
            }
        }

        // 成员说明：玩家模式快捷键：单独于模块主快捷键，用于切换 Multishot 的 PlayersMode 行为。
        public static List<Keycode> PlayersKeybind = new List<Keycode>();
        
        
        // 代码作用：监听专用的玩家模式快捷键；匹配后切换 PlayersMode，并同步播放提示音和更新界面复选框。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        private void PlayersKeybindHandler(LinkedList<Keycode> keycodes)
        {
            if (!KeybindChecks()) return;

            if (!PlayersKeybind.Any() || keycodes.Count < PlayersKeybind.Count) return;

            if (PlayersKeybind.All(x => keycodes.Contains(x)))
            {
                PlayersMode = !PlayersMode;
                
                MainWindow.Instance.Dispatcher.BeginInvoke(() =>
                {
                    EnableSound.Play();
                    MainWindow.Instance.MS_PVP.SetState(PlayersMode);
                });
            }
        }

        
        
        // 代码作用：打开或关闭 Multishot；启用时清空连接计数并根据射击检测设置判断是否已有近期射击，关闭时调用 Disable 清理状态。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;
            if (!IsActivated)
            {
                Disable();
                return;
            }

            addrMap.Clear();
            StartTime = DateTime.Now;

            if (!WaitShot) 
            {
                if (DateTime.Now - lastLMB < shotTimeout)
                {
                    block = true;
                    lastShot = DateTime.Now;

                    Logger.Debug($"{Name}: Recent lmb found");
                }
                else
                {
                    lastShot = DateTime.Now;
                    correction = DateTime.Now;
                }

                return;
            }

            correction = DateTime.Now;

            var date = DateTime.Now - shotTimeout;
            var shots = playersProvider.CurrentQueue.Where(x => x.CreatedAt > date).ToArray().Where(x => x.IsOutboundShot());
            if (shots.Any())
            {
                foreach (var addr in shots.Select(x => x.RemoteAddress).Distinct())
                    addrMap[addr] = 0;

                lastShot = DateTime.Now;
                block = true;

                Logger.Debug($"{Name}: Found recent shot, starting immediately");
            }
        }

        
        
        // 代码作用：结束当前 Multishot 周期，清空连接计数/输入时间状态，按模式释放延迟队列，并在非可切换模式下执行强制关闭。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        void Disable()
        {
            addrMap.Clear();
            block = false;
            lastLMB = DateTime.MinValue;
            correction = DateTime.MinValue;

            StartTime = DateTime.Now;
            cooldown = DateTime.Now + TimeSpan.FromSeconds(0.1);

            if (PlayersMode)
            {
                playersProvider.ClearDelayQueue(null, true, 0);
            }
            else
            {
                xboxProvider.ClearDelayQueue(null, true, 0);
            }

            if (!Togglable)
            {
                ForceDisable();
                return;
            }
        }

        bool block;
        DateTime cooldown;
        DateTime lastLMB;
        DateTime lastShot;
        Dictionary<string, int> addrMap = new();

        TimeSpan shotTimeout = TimeSpan.FromSeconds(0.75);
        TimeSpan timeLimit => TimeSpan.FromSeconds(MaxTime);
        
        
        // 代码作用：统筹 Multishot 的退出条件（重同步、无后续射击、时间上限），再根据 Provider 名称分发到 3074 或玩家端口处理函数。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        public override bool AllowPacket(Packet p)
        {
            if (!base.AllowPacket(p)) return false;

            
            if (block)
            {
                
                if (PlayersMode && p.SourceProvider == playersProvider && p.Outbound && p.Length == 1185)
                {
                    Logger.Debug($"{Name}: Encountered reconnect packet [{DateTime.Now - StartTime}]");
                    Disable();
                    return false;
                }

                if (PlayersMode && DateTime.Now - lastShot > shotTimeout)
                {
                    Logger.Debug($"{Name}: No shots are being made [{DateTime.Now - StartTime}]");
                    Disable();
                    return false;
                }
                

                if (DateTime.Now - StartTime > timeLimit)
                {
                    Logger.Debug($"{Name}: Timelimit hit [{DateTime.Now - StartTime}]");
                    Disable();
                    return false;
                }
            }


            return p.SourceProvider.Name switch
            {
                "Players" => Handle27K(p),
                "Xbox" => Handle3074(p),
                _ => true
            };
        }

        const int pveDropPacketsAmount = 20; 
        
        
        // 代码作用：处理 Xbox/3074 流量：遇到重新连接请求或计数/时间条件时结束拦截，并按方向设置延迟或放行策略。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        bool Handle3074(Packet p)
        {
            if (!IsActivated || !block || PlayersMode) return true;

            if (p.IsPveQuestionableReconnectRequest() || p.IsPveReconnectRequest())
            {
                Disable();
                Logger.Debug($"{Name}: Pve reconnect");
                return true;
            }

            if (p.Inbound) return !Inbound;

            if (cooldown - DateTime.Now > TimeSpan.Zero) return true;

            var r = p.RemoteAddress;
            if (!addrMap.ContainsKey(r)) addrMap[r] = 0;
            addrMap[r]++;

            if (addrMap[r] >= pveDropPacketsAmount) 
            {
                Disable();
                Logger.Debug($"{Name}: Drop amount exceeded");
            }

            if (Outbound) xboxProvider.DelayPacket(p, TimeSpan.FromSeconds(10));
            return !Outbound;
        }

        // 成员说明：射击检测校正时间：记录模块启动/检测基准时间，用于判断玩家开火事件是否处于有效触发窗口。
        DateTime correction = DateTime.MinValue;
        
        
        // 代码作用：处理 Players/27K 流量：识别玩家射击包、更新触发时间和连接计数，并按当前模式决定入站拦截或出站延迟。
        // 软件位置：该成员归属「Multishot 功能模块：综合鼠标开火输入、玩家端口和游戏端口数据包，管理短时拦截、延迟与自动关闭逻辑。」组件，是该组件在软件运行流程中的具体实现。
        bool Handle27K(Packet p)
        {
            if (!PlayersMode && !WaitShot) return true;

            if (p.Inbound && !block) return true;

            var r = p.RemoteAddress;
            var con = playersProvider.Connections[r];
            if (con.IsReadonlyPlayerConnection()) return true;

            
            var shot = p.IsOutboundShot();
            if (shot)
            {
                lastShot = DateTime.Now;

                
                if (IsActivated && !block &&
                    DateTime.Now - lastLMB < TimeSpan.FromSeconds(1.5) &&
                    cooldown <= DateTime.Now)
                {
                    StartTime = DateTime.Now;
                    if (Togglable) MainWindow.Instance.Dispatcher.BeginInvoke(() => EnableSound.Play());
                    block = WaitShot || Togglable;
                }
                
                else
                {
                    correction = DateTime.Now;
                }

                
                if (!addrMap.ContainsKey(r)) addrMap[r] = 0;

                if (PlayersMode && block) addrMap[r]++;
                Logger.Debug($"{Name}: Shot x{addrMap[r]}");
            }
            
            if (PlayersMode && block)
            {
                if (p.Inbound && Inbound)
                {
                    return false;
                }

                if (p.Outbound && Outbound)
                {
                    playersProvider.DelayPacket(p, TimeSpan.FromSeconds(10));
                    return false;
                }
            }

            return true;
        }
    }
}
