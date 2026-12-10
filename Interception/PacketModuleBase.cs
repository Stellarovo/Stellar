using Microsoft.EntityFrameworkCore.Metadata;
using StellarWatch.Database;
using StellarWatch.Models;
using StellarWatch.Utility;
using StellarWatch.Windows;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using WindivertDotnet;



// 文件职责：拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：所有功能模块的共同基类；派生模块只需实现 Toggle，并可重写 AllowPacket 来定义自己的包处理规则。
    public abstract class PacketModuleBase : IDisposable
    {
        public MediaPlayer EnableSound;
        public MediaPlayer DisableSound;
        // 成员说明：模块订阅的 Provider 集合：记录此模块需要参与过滤的端口捕获器；基类会把模块注册到每个 Provider。
        public HashSet<PacketProviderBase> PacketProviders { get; set; } = new HashSet<PacketProviderBase>();

        // 成员说明：模块图标路径：引用 Icons.xaml 中的 Geometry 资源，用于主窗口模块按钮和悬浮层图标。
        public Geometry Icon { get; set; }
        // 成员说明：模块状态颜色：供模块列表和计时控件绘制该功能的视觉标识色。
        public SolidColorBrush Color { get; set; }

        // 成员说明：模块可用状态：表示模块是否具备启用条件；与 IsActivated 的当前运行状态区分。
        public bool IsEnabled { get; set; } = false;
        // 成员说明：模块激活状态：表示模块当前是否处于实际拦截/处理工作周期。
        public bool IsActivated { get; set; }

        // 成员说明：模块显示名称：作为配置字典键、日志前缀和界面模块选择项的统一标识。
        public string Name { get; set; }
        // 成员说明：模块说明文本：显示在主窗口模块设置区域，解释当前功能的用途或状态。
        public string Description { get; set; }

        public bool Togglable {get; set; } = false;
        // 成员说明：激活起始时间：记录模块最近一次进入激活状态的时间，主窗口与悬浮层据此计算运行时长。
        public DateTime StartTime { get; set; }

        
        
        // 代码作用：初始化模块的名称、默认图标、颜色、可切换属性及声音资源，并记录模块关联的 Provider 集合。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public PacketModuleBase(string name, bool togglable = false, params PacketProviderBase[] providers) 
        {
            Name = name;
            StartTime = DateTime.MinValue;

            Icon = Application.Current.FindResource("DefaultIcon") as Geometry;
            Color = Brushes.White;

            Togglable = togglable;

            EnableSound = new MediaPlayer();
            EnableSound.Volume = 0;
            EnableSound.Open(new Uri(Path.Combine("Sound", Togglable ? "enable.mp3" : "activate.mp3"), UriKind.Relative));
            EnableSound.MediaOpened += async (s, e) => 
            { 
                EnableSound.Stop(); 
                EnableSound.Position = TimeSpan.Zero;
                await Task.Delay(1000);
                EnableSound.Volume = Config.Instance.Volume / 100d; 
            };
            EnableSound.MediaEnded += (s, e) => 
            { 
                EnableSound.Pause(); 
                EnableSound.Position = TimeSpan.Zero; 
            };
            EnableSound.MediaFailed += (s, e) =>
            {
                Logger.Error(e.ErrorException);
            };

            DisableSound = new MediaPlayer();
            DisableSound.Volume = 0;
            DisableSound.Open(new Uri(Path.Combine("Sound", Togglable ? "disable.mp3" : "deactivate.mp3"), UriKind.Relative));
            DisableSound.MediaOpened += async (s, e) => 
            { 
                EnableSound.Stop(); 
                EnableSound.Position = TimeSpan.Zero;
                await Task.Delay(1000);
                DisableSound.Volume = Config.Instance.Volume / 100d; 
            };
            DisableSound.MediaEnded += (s, e) =>
            { 
                DisableSound.Pause(); 
                DisableSound.Position = TimeSpan.Zero; 
            };
            DisableSound.MediaFailed += (s, e) =>
            {
                Logger.Error(e.ErrorException);
            };

            if (providers is not null && providers.Length > 0)
                providers.ToList().ForEach(provider => PacketProviders.Add(provider));
        }

        protected bool hooked = false;
        
        
        // 代码作用：将模块的快捷键处理器订阅到全局键盘/鼠标事件；重复调用不会重复注册。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public void HookKeybind()
        {
            if (hooked) return;
            KeyListener.KeysPressed += KeybindPressedHandler;
            hooked = true;
        }

        
        
        // 代码作用：解除当前模块的全局输入事件订阅，避免模块停止监听后仍响应快捷键。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public void UnhookKeybind()
        {
            if (!hooked) return;
            KeyListener.KeysPressed -= KeybindPressedHandler;
            hooked = false;
        }

        
        
        // 代码作用：启用模块监听：更新配置状态、挂接快捷键、订阅关联 Provider，并写入启动日志。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public virtual void StartListening()
        {
            if (IsEnabled)
                return;

            IsEnabled = true;
            Config.GetNamed(Name).Enabled = true;

            HookKeybind();
            foreach (var p in PacketProviders)
                p.Subscribe(this);

            Logger.Info($"{Name}: Started");
        }

        
        
        // 代码作用：停止模块监听：取消快捷键和 Provider 订阅；若可切换模块仍处于激活态则先强制关闭。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public virtual void StopListening()
        {
            if (!IsEnabled)
                return;

            UnhookKeybind();
            IsEnabled = false;
            if (IsActivated && Togglable)
                ForceDisable();

            Config.GetNamed(Name).Enabled = false;

            foreach (var p in PacketProviders)
                p.Unsubscribe(this);

            Logger.Info($"{Name}: Finished");
        }

        // 成员说明：模块切换抽象入口：派生类实现具体的启用/停用行为，主窗口和快捷键处理统一调用该方法。
        public abstract void Toggle();
        
        
        // 代码作用：基类默认过滤规则：不允许已经由本程序注入发送的数据包再次作为普通捕获包通过。派生类可在此基础上增加规则。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public virtual bool AllowPacket(Packet packet)
        {
            return !packet.IsSent;
        }

        protected DateTime latestTrigger = DateTime.MinValue;
        
        
        // 代码作用：执行快捷键通用门槛检查，包括模块是否启用、是否已挂钩、触发冷却时间，以及是否允许在游戏失去焦点时响应。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        protected bool KeybindChecks()
        {
            if (!IsEnabled || !hooked) return false;

            if (DateTime.Now - latestTrigger < TimeSpan.FromSeconds(0.25)) return false;

            if (Config.Instance.Settings.AltTabSupressKeybinds && !OverlayWindow.CheckGameFocus()) return false;

            return true;
        }

        
        
        // 代码作用：接收全局当前按键集合，判断是否完整包含本模块配置的快捷键；匹配后异步调用 Toggle 并处理状态计时、声音和日志。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        private void KeybindPressedHandler(LinkedList<Keycode> keycodes)
        {
            if (!KeybindChecks()) return;

            var bind = Config.GetNamed(Name).Keybind;
            if (!bind.Any() || 
                keycodes.Count < bind.Count || 
                !bind.All(x => keycodes.Contains(x))) return;

            Task.Run(() =>
            {
                Logger.Info($"{Name}: Hotkey fired");
                latestTrigger = DateTime.Now;

                var savedState = IsActivated;
                var savedTime = StartTime;
                Toggle();
                var newState = IsActivated;

                if (savedState == newState) return; 

                if (Togglable)
                {
                    if (!IsActivated) Logger.Info($"{Name}: Worked for {DateTime.Now - savedTime}");

                    StartTime = latestTrigger;
                    MainWindow.Instance.Dispatcher.BeginInvoke(() => (IsActivated ? EnableSound : DisableSound).Play());
                }
                else if (!Togglable && IsActivated)
                {
                    StartTime = latestTrigger;
                    MainWindow.Instance.Dispatcher.BeginInvoke(() => EnableSound.Play());
                }
            });
        }

        
        
        // 代码作用：在模块需要自动结束时安全地关闭当前激活状态，并在可切换模块上播放关闭音效、记录持续时间。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public void ForceDisable()
        {
            if (!IsActivated)
                return;
            Toggle();
            if (Togglable)
            {
                MainWindow.Instance.Dispatcher.BeginInvoke(() => DisableSound.Play());
                Logger.Info($"{Name}: Worked for {DateTime.Now - StartTime}");
                StartTime = DateTime.Now;
            }
        }

        
        
        // 代码作用：在外部流程要求打开模块时调用 Toggle，并为可切换模块更新开始时间和启用音效。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public void ForceEnable()
        {
            if (IsActivated)
                return;
            Toggle();

            if (Togglable)
            {
                MainWindow.Instance.Dispatcher.BeginInvoke(() => EnableSound.Play());
                StartTime = DateTime.Now;
            }
        }

        
        
        // 代码作用：释放模块资源：停止订阅并关闭启用/关闭声音播放器。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public void Dispose()
        {
            StopListening();
            EnableSound.Close();
            DisableSound.Close();
        }
        
        
        // 代码作用：让模块对象在日志或字符串上下文中显示其 Name，而不是默认类型名称。
        // 软件位置：该成员归属「拦截功能模块基类：统一管理模块启用状态、快捷键监听、数据包订阅、声音反馈和模块生命周期。」组件，是该组件在软件运行流程中的具体实现。
        public override string ToString()
        {
            return Name ?? "null";
        }
    }
}
