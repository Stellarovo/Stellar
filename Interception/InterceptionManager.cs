using StellarWatch.Interception.Modules;
using StellarWatch.Interception.PacketProviders;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;



// 文件职责：网络拦截总控注册表：集中创建数据包 Provider 和功能 Module，并根据配置启停各模块。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception
{
    
    // 类型说明：网络拦截模块注册中心；Provider 负责捕获端口流量，Module 订阅 Provider 并决定具体包的放行规则。
    public static class InterceptionManager
    {
        
        // 字段说明：全局 Provider 列表：保存端口捕获器实例，所有功能模块都从这里查找并订阅数据源。
        public static List<PacketProviderBase> Providers = new List<PacketProviderBase>();
        
        // 字段说明：全局 Module 列表：保存可在主界面选择和启停的功能模块。
        public static List<PacketModuleBase> Modules = new List<PacketModuleBase>();

        
        
        // 代码作用：按完整名称优先、名称前缀其次查找功能模块，供界面及模块间引用目标模块。
        // 软件位置：该成员归属「网络拦截总控注册表：集中创建数据包 Provider 和功能 Module，并根据配置启停各模块。」组件，是该组件在软件运行流程中的具体实现。
        public static PacketModuleBase GetModule(string name)
        {
            return Modules.FirstOrDefault(x => x.Name == name) ?? Modules.FirstOrDefault(x => x.Name.StartsWith(name));
        }

        
        
        // 代码作用：按名称前缀查找网络 Provider，便于模块按端口用途取得相应捕获器。
        // 软件位置：该成员归属「网络拦截总控注册表：集中创建数据包 Provider 和功能 Module，并根据配置启停各模块。」组件，是该组件在软件运行流程中的具体实现。
        public static PacketProviderBase GetProvider(string name)
        {
            return Providers.FirstOrDefault(x => x.Name.StartsWith(name));
        }

        private static bool init = false;
        
        
        // 代码作用：只执行一次模块初始化：注册四种 Provider 和各功能 Module，再根据配置中的 Enabled 状态调整订阅，并设置默认当前模块。
        // 软件位置：该成员归属「网络拦截总控注册表：集中创建数据包 Provider 和功能 Module，并根据配置启停各模块。」组件，是该组件在软件运行流程中的具体实现。
        public static void Init()
        {
            if (init) return;
            init = true;

            Providers.Add(new PlayersProvider());
            Providers.Add(new XboxProvider());
            Providers.Add(new _30000_Provider());
            Providers.Add(new _7500_Provider());

            Modules.Add(new PveModule());
            Modules.Add(new MultishotModule());
            Modules.Add(new ReconnectModule());
            Modules.Add(new ResModule());
            Modules.Add(new ApiModule());
            Modules.Add(new TimerModule());
            Modules.Add(new PauserModule());
            Modules.Add(new SoloModule());
            Modules.Add(new PvpModule());
            Modules.Add(new InstanceModule());

            // 清理旧版本曾注册到主窗口模块列表的配装模块配置；原有 AHK 模块及其脚本列表不受影响。
            var obsoleteLoadoutModuleNames = new[] { "配装切换", "Loadout Switch", "LoadoutSwitcher", "Loadout Switcher" };
            var obsoleteSavedNames = Config.Instance.Modules.Keys
                .Where(savedName => obsoleteLoadoutModuleNames.Any(name => savedName.Equals(name, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
            foreach (var obsoleteName in obsoleteSavedNames)
                Config.Instance.Modules.Remove(obsoleteName);
            if (obsoleteLoadoutModuleNames.Any(name => string.Equals(Config.Instance.CurrentModule, name, StringComparison.OrdinalIgnoreCase)))
                Config.Instance.CurrentModule = Modules[0].Name;
            var enabledNames = Config.Instance.Modules.Where(x => x.Value.Enabled).Select(x => x.Key);
            foreach (var disable in Modules.Where(x => x.IsEnabled && !enabledNames.Contains(x.Name)).ToArray())
                disable.StopListening();
            foreach (var module in Modules)
             {
               if (!module.IsEnabled)
                module.StartListening();
             }
            foreach (var enable in Modules.Where(x => enabledNames.Contains(x.Name)).ToArray())
                enable.StartListening();

            if (string.IsNullOrWhiteSpace(Config.Instance.CurrentModule) ||
                !Modules.Any(x => x.Name.Equals(Config.Instance.CurrentModule, StringComparison.OrdinalIgnoreCase)))
                Config.Instance.CurrentModule = Modules[0].Name;
        }
    }
}
