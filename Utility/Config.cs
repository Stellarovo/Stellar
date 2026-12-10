using StellarWatch.Models;
using StellarWatch.Utility;
using StellarWatch.Interception;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using StellarWatch.Interception.Modules;
using System.Xml.Linq;
using System.Reflection;
using System.Diagnostics;



// 文件职责：全局配置管理器：负责读取、创建、访问和保存 Stellar.cfg，并把各功能模块的运行参数同步回配置模型。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：全局配置入口；其他模块通过 Instance 获取当前配置，通过 GetNamed 获取指定模块配置。
    public static class Config
    {
        static string ConfigPath = "Stellar.cfg";
        // 成员说明：全局配置实例：在应用运行期间保存当前加载的 Stellar.cfg 内容，其他模块通过此属性读取全局设置。
        public static ConfigModel Instance { get; set; }

        
        
        // 代码作用：确定 Stellar.cfg 的绝对路径；若文件存在则反序列化，若不存在则创建默认配置并设定初始音量。
        // 软件位置：该成员归属「全局配置管理器：负责读取、创建、访问和保存 Stellar.cfg，并把各功能模块的运行参数同步回配置模型。」组件，是该组件在软件运行流程中的具体实现。
        static Config()
        {
            ConfigPath = Path.Combine(App.ExeDirectory, ConfigPath);
            Instance = File.Exists(ConfigPath)
                ? File.ReadAllText(ConfigPath).Deserialize<ConfigModel>()
                : Instance ?? new ConfigModel() { Volume = 30 };
        }

        
        
        // 代码作用：按模块名称取得配置；未找到时创建并登记默认 ModuleSettingsBase，保证模块总有可写设置对象。
        // 软件位置：该成员归属「全局配置管理器：负责读取、创建、访问和保存 Stellar.cfg，并把各功能模块的运行参数同步回配置模型。」组件，是该组件在软件运行流程中的具体实现。
        public static ModuleSettingsBase GetNamed(string name)
        {
            if (Instance == null)
                Load();

            if (Instance.Modules.TryGetValue(name, out var module))
                return module;

            Instance.Modules[name] = new ModuleSettingsBase();
            return Instance.Modules[name];
        }

        
        
        // 代码作用：重新从 Stellar.cfg 读取配置；文件不存在时沿用现有对象或创建默认对象，并记录加载日志。
        // 软件位置：该成员归属「全局配置管理器：负责读取、创建、访问和保存 Stellar.cfg，并把各功能模块的运行参数同步回配置模型。」组件，是该组件在软件运行流程中的具体实现。
        public static void Load()
        {
            Instance = File.Exists(ConfigPath)
                ? File.ReadAllText(ConfigPath).Deserialize<ConfigModel>()
                : Instance ?? new ConfigModel() { Volume = 30 };

            Logger.Info("Config loaded");
        }

        
        
        // 代码作用：将运行中的各模块参数同步进配置字典后序列化写回磁盘；模块尚未初始化或保存失败时提前返回/记录异常。
        // 软件位置：该成员归属「全局配置管理器：负责读取、创建、访问和保存 Stellar.cfg，并把各功能模块的运行参数同步回配置模型。」组件，是该组件在软件运行流程中的具体实现。
        public static void Save()
        {
            if (Instance == null || InterceptionManager.Modules.Count < 8)
                return;

            try
            {
                GetNamed("PVE").Settings["Buffer"] = PveModule.Buffer;
                GetNamed("PVE").Settings["AutoResync"] = PveModule.AutoResync;
                GetNamed("PVE").Settings["OutboundKeybind"] = PveModule.OutboundKeybind;
                GetNamed("PVE").Settings["SlowInboundKeybind"] = PveModule.SlowInboundKeybind;
                GetNamed("PVE").Settings["SlowOutboundKeybind"] = PveModule.SlowOutboundKeybind;

                GetNamed("PVP").Settings["OutboundKeybind"] = PvpModule.OutboundKeybind;
                GetNamed("PVP").Settings["Buffer"] = PvpModule.Buffer;
                GetNamed("PVP").Settings["AutoResync"] = PvpModule.AutoResync;

                GetNamed("API Block").Settings["SelfDisable"] = ApiModule.Disable;
                GetNamed("API Block").Settings["Buffer"] = ApiModule.Buffer;
                GetNamed("З0K").Settings["Buffer"] = InstanceModule.Buffer;

                GetNamed("Multishot").Settings["Inbound"] = MultishotModule.Inbound;
                GetNamed("Multishot").Settings["Outbound"] = MultishotModule.Outbound;
                GetNamed("Multishot").Settings["TimeLimit"] = MultishotModule.MaxTime;
                GetNamed("Multishot").Settings["PlayersMode"] = MultishotModule.PlayersMode;
                GetNamed("Multishot").Settings["ShotDetection"] = MultishotModule.WaitShot;
                GetNamed("Multishot").Settings["Togglable"] = InterceptionManager.GetModule("Multishot").Togglable;
                GetNamed("Multishot").Settings["PlayersKeybind"] = MultishotModule.PlayersKeybind;
                File.WriteAllText(ConfigPath, Instance.Serialize(true));
                Logger.Info($"Config saved");
            }

            catch (Exception e)
            {
                Logger.Error(e, additionalInfo: "Config save");
            }
        }
    }
}
