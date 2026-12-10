using System;
using System.Collections.Generic;
using System.Linq;

namespace StellarWatch.Models
{
    /// <summary>配装切换器在应用内保存的总配置；数据由原生 C# 服务层保存为本地配置文件。</summary>
    public sealed class LoadoutSwitcherSettings
    {
        public const int PresetCount = 3;
        public int ActivePreset { get; set; } = 1;
        public string Bind3074Ul { get; set; } = string.Empty;
        public string Bind3074Dl { get; set; } = string.Empty;
        public string Bind27kUl { get; set; } = string.Empty;
        public string Hotkey3074Ul { get; set; } = "None";
        public string Hotkey27kUl { get; set; } = "None";
        public string HotkeyBoth { get; set; } = "None";
        public string HotkeyNoPort { get; set; } = "None";
        public bool StopwatchBridgeEnabled { get; set; } = true;
        public int StopwatchBridgePollMs { get; set; } = 150;
        public List<LoadoutPresetSettings> Presets { get; set; } = CreatePresets();

        public LoadoutPresetSettings CurrentPreset
        {
            get
            {
                if (Presets == null)
                    Presets = CreatePresets();
                // 从旧版八预设配置迁移时保留前三组，不再向界面暴露其余预设。
                if (Presets.Count > PresetCount)
                    Presets = Presets.Take(PresetCount).ToList();
                while (Presets.Count < PresetCount)
                    Presets.Add(new LoadoutPresetSettings());
                ActivePreset = Math.Clamp(ActivePreset, 1, PresetCount);
                return Presets[ActivePreset - 1];
            }
        }

        private static List<LoadoutPresetSettings> CreatePresets()
        {
            var result = new List<LoadoutPresetSettings>();
            for (var i = 0; i < PresetCount; i++) result.Add(new LoadoutPresetSettings());
            return result;
        }
    }

    /// <summary>一套配装预设；完全映射原脚本的 20 个格子、四种模式终点与计时参数。</summary>
    public sealed class LoadoutPresetSettings
    {
        public bool[] Loadouts { get; set; } = new bool[20];
        public int DamageLoadout3074 { get; set; } = 1;
        public int DamageLoadout27k { get; set; } = 1;
        public int DamageLoadoutBoth { get; set; } = 1;
        public int DamageLoadoutNone { get; set; } = 1;
        public int SwapTimeOverall { get; set; }
        public int SwapTime27k { get; set; }
        public int SwapTimeNone { get; set; }
        public int DelayBetweenLoadouts { get; set; } = 40;
        public int UntickDelay { get; set; }
        public bool F1AfterSwaps { get; set; }
        public bool ShowSwapTimer { get; set; }
        public bool AutoDisableBuffering { get; set; }
        public bool Use3074Dl { get; set; }
        public bool EnhancedLoadoutTime { get; set; }
        public int DebugDone { get; set; }
        public double DebugCountTotal { get; set; }
    }
}
