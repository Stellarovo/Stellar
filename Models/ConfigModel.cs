using StellarWatch.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;



// 文件职责：配置数据模型：定义当前模块、应用设置、模块单独设置、已打开 AHK 脚本等配置文件字段。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Models
{
    
    // 类型说明：完整配置根对象；序列化到 Stellar.cfg，保存当前界面模块、音量、账户字段和各模块设置。
    public class ConfigModel
    {
        
        // 字段说明：记录主窗口上次选中的模块名称，应用启动后据此恢复当前模块页面。
        public string CurrentModule { get; set; }
        
        // 字段说明：应用统一音量百分比，模块提示音播放器会将其换算为 0–1 音量值。
        public double Volume { get; set; }
        // 成员说明：配置中的用户名字段：保存应用账户/身份模型使用的名称字符串。
        public string Username { get; set; }
        // 成员说明：配置中的密码字段：保存身份模型对应的密码字符串；本注释不改变其既有存储方式。
        public string Password { get; set; }

        
        // 字段说明：全局设置对象：与具体功能模块分离，保存窗口、悬浮层、日志、活动统计和 AHK 行为。
        public Settings Settings { get; set; } = new Settings();
        
        // 字段说明：按模块名称索引各模块配置，模块运行状态和自定义选项存放在此字典。
        public Dictionary<string, ModuleSettingsBase> Modules { get; set; } = new Dictionary<string, ModuleSettingsBase>();
        
        // 字段说明：保存应用上次退出时仍处于运行状态的 AHK 脚本名，供下次启动按设置恢复。
        public List<string> LastOpenAhks { get; set; } = new List<string>();
    }

    
    // 类型说明：应用全局偏好设置；包含活动跟踪、快捷键焦点限制、悬浮层、主窗口、数据库和 AHK 的选项。
    public class Settings
    {
        // 设置项说明：Bungie 用户标识：供 D2CharacterTracker 查询当前账号角色与活动记录；为空时不按指定 Bungie 名称查询。
        public string? Tracker_BungieName { get; set; } = null; 
        // 设置项说明：突袭统计开关：决定活动跟踪器是否把 Raid（突袭）活动计入主界面统计。
        public bool Tracker_CountRaids { get; set; } = true; 
        // 设置项说明：地牢统计开关：决定活动跟踪器是否把 Dungeon（地牢）活动计入统计。
        public bool Tracker_CountDungeons { get; set; } = true; 
        // 设置项说明：失焦时屏蔽快捷键：开启后，游戏或主窗口失去前台焦点时不让模块快捷键继续触发。
        public bool AltTabSupressKeybinds { get; set; } = true; 

        // 设置项说明：启动时显示悬浮层：决定应用启动完成后是否立即启用游戏内信息悬浮窗口。
        public bool Overlay_StartOnLaunch { get; set; } = true; 
        // 设置项说明：悬浮层时钟显示开关：控制游戏覆盖层顶部是否显示当前本地时间。
        public bool Overlay_ShowTime { get; set; } = false; 
        // 设置项说明：悬浮层计时器显示开关：控制悬浮层是否显示正在运行的模块持续时间。
        public bool Overlay_ShowTimer { get; set; } = true; 
        // 设置项说明：仅显示可切换模块：开启后悬浮层过滤掉不能由用户直接切换的模块计时项。
        public bool Overlay_DisplayOnlyTogglable { get; set; } = false; 
        // 设置项说明：悬浮层水平偏移量：以像素/布局单位调整覆盖层相对于游戏窗口左侧的显示位置。
        public int Overlay_LeftOffset { get; set; } = 0; 
        // 设置项说明：悬浮层垂直偏移量：调整覆盖层相对于游戏窗口底部的显示位置。
        public int Overlay_BottomOffset { get; set; } = 0; 
        // 设置项说明：悬浮层缩放百分比：控制覆盖层整体内容尺寸，供 OverlayWindow 的缩放变换使用。
        public int Overlay_ScalePercent { get; set; } = 0; 

        // 设置项说明：主窗口时钟显示开关：决定主界面顶部是否显示当前时间。
        public bool Window_DisplayClock { get; set; } = true; 
        // 设置项说明：主窗口网络速率显示开关：决定是否呈现各 Provider 的上传/下载速度面板。
        public bool Window_DisplaySpeed { get; set; } = true; 
        // 设置项说明：模块计时消退秒数：模块停止后，顶部/悬浮层计时标签保留的过渡时间。
        public int Window_TimerDecaySeconds { get; set; } = 0; 

        // 设置项说明：数据包落库开关：默认关闭；开启后 Provider 清理过期包时将其写入 SQLite 数据库，供日志窗口回看。
        public bool DB_SavePackets { get; set; } = false;
        // 设置项说明：按键日志开关：开启后主窗口订阅全局按键事件并把按键组合写入日志数据库。
        public bool DB_KeyPresses { get; set; } = false; 

        // 设置项说明：退出时关闭 AHK：决定 StellarWatch 退出时是否停止由 AHK 管理器启动的脚本进程。
        public bool AHK_AutoClose { get; set; } = true; 
        // 设置项说明：启动时恢复 AHK：决定 StellarWatch 启动时是否重新运行上次退出时记录的 AHK 脚本。
        public bool AHK_AutoOpen { get; set; } = false; 
    }

    
    // 类型说明：每个功能模块的通用配置容器；保存是否启用、通用快捷键及模块自定义键值设置。
    public class ModuleSettingsBase
    {
        public bool Enabled = true;
        // 快捷键列表：保存该模块的通用按键组合；KeyListener 将当前按下键集合与此列表匹配。
        public List<Keycode> Keybind = new List<Keycode>();
        // 模块专属设置字典：以字符串键保存模块自身参数；具体类型由各模块调用 GetSettings<T> 时确定。
        public Dictionary<string, object> Settings = new Dictionary<string, object>();

        
        
        // 代码作用：按设置名称读取模块自定义字典；若键不存在或类型不匹配，则使用调用方提供的泛型类型进行转换/默认处理。
        // 软件位置：该成员归属「配置数据模型：定义当前模块、应用设置、模块单独设置、已打开 AHK 脚本等配置文件字段。」组件，是该组件在软件运行流程中的具体实现。
        public T GetSettings<T>(string name)
        {
            if (!Settings.ContainsKey(name))
            {
                Settings[name] = default(T);
                if (name == "Inbound" || name == "SelfDisable" || name == "Buffer" || name == "AutoResync")
                    Settings[name] = true;
                else if (name.Contains("Keybind"))
                    Settings[name] = new List<Keycode>();
                else if (name == "TimeLimit")
                    Settings[name] = 1.8d;

                Config.Save();
            }

            if (Settings[name] is JsonElement e)
            {
                if (name.Contains("Keybind"))
                {
                    return JsonSerializer.Deserialize<T>(e);
                }

                if (typeof(T).Equals(typeof(bool)))
                {
                    return (T)Convert.ChangeType(e.GetBoolean(), typeof(T));
                }

                if (typeof(T).Equals(typeof(double)))
                {
                    return (T)Convert.ChangeType(e.GetDouble(), typeof(T));
                }
            }

            return (T)Convert.ChangeType(Settings[name], typeof(T));
        }
    }
}
