using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace StellarWatch.Utility
{
    /// <summary>
    /// 配装切换服务：管理原生 C# 执行引擎、配置、坐标和统计数据。
    /// </summary>
    public static class LoadoutSwitcherService
    {
        // 旧版配装脚本文件名：仅用于兼容 AHK 管理器的过滤和历史自启动记录，不会执行该脚本。
        public const string ScriptFileName = "loadouts peak v3_2.ahk";
        public static readonly string DataDirectory = Path.Combine(App.ExeDirectory, "Loadouts");
        public static readonly string SettingsFile = Path.Combine(DataDirectory, "LoadoutSettings.ini");
        public static readonly string StatisticsFile = Path.Combine(DataDirectory, "statistics.dat");
        public static readonly string CoordinatesFile = Path.Combine(DataDirectory, "CustomLoadoutsCoordinates.ini");

        private static readonly object FileGate = new();
        private static readonly object EngineGate = new();
        private static LoadoutSwitcherSettings _settings;
        // 由主界面维护原生引擎的暂停状态。
        private static bool _paused;
        private static NativeLoadoutEngine? _engine;
        public static string? DestinyConfigFile { get; private set; }
        public static string BridgeDirectory => DestinyConfigFile != null ? Path.GetDirectoryName(DestinyConfigFile)! : App.ExeDirectory;

        private static string _lastTriggerDescription = "暂无";
        public static string LastTriggerDescription => Volatile.Read(ref _lastTriggerDescription);
        internal static void RecordHotkeyMatch(string mode, string binding, int virtualKey)
        {
            var description = $"{mode} · {binding} · VK 0x{virtualKey:X2}";
            Volatile.Write(ref _lastTriggerDescription, description);
            Logger.Info($"配装快捷键命中：模式={mode}，绑定={binding}，VK=0x{virtualKey:X2}");
        }
        internal static void RecordHotkeyConflict(string firstMode, string secondMode, string binding, int virtualKey)
        {
            var description = $"快捷键冲突：{firstMode} / {secondMode}（{binding}）";
            Volatile.Write(ref _lastTriggerDescription, description);
            Logger.Warning($"配装快捷键冲突：{firstMode} 与 {secondMode} 使用相同绑定 {binding}；VK=0x{virtualKey:X2}，本次不执行切换。");
        }

        /// <summary>应用启动时读取配装配置；必要时从原 AHK 目录迁移历史配置。</summary>
        static LoadoutSwitcherService()
        {
            Directory.CreateDirectory(DataDirectory);
            var legacySettings = FindLegacySettingsFile();
            if (!File.Exists(SettingsFile) && legacySettings != null)
            {
                // 迁移时保留原文件，避免覆盖用户的旧配置。
                _settings = MigrateLegacySettings(legacySettings);
                Save(_settings);
                MigrateLegacySupportFiles(Path.GetDirectoryName(legacySettings));
                MigrateLegacySupportFiles(FindLegacyLoadoutsDirectory());
                Logger.Info("已将原配装配置迁移到原生 C# 配装模块");
            }
            else
            {
                _settings = Load();
                if (!File.Exists(SettingsFile)) Save(_settings);
                MigrateLegacySupportFiles(FindLegacyLoadoutsDirectory());
            }
            RefreshDestinyBindings();
        }

        private static string? FindLegacySettingsFile()
        {
            var candidates = new[]
            {
                Path.Combine(App.ExeDirectory, "Ahk", "loadouts_d2", "LoadoutSettings.ini"),
                Path.Combine(App.ExeDirectory, "loadouts_d2", "LoadoutSettings.ini"),
                Path.Combine(App.ExeDirectory, "Ahk", "SwapperSettings.ini"),
                Path.Combine(App.ExeDirectory, "SwapperSettings.ini")
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        private static string? FindLegacyLoadoutsDirectory()
        {
            var candidates = new[]
            {
                Path.Combine(App.ExeDirectory, "Ahk", "loadouts_d2"),
                Path.Combine(App.ExeDirectory, "loadouts_d2")
            };
            return candidates.FirstOrDefault(Directory.Exists);
        }

        private static void MigrateLegacySupportFiles(string? legacyDirectory)
        {
            if (string.IsNullOrWhiteSpace(legacyDirectory) || !Directory.Exists(legacyDirectory)) return;
            foreach (var name in new[] { "CustomLoadoutsCoordinates.ini", "statistics.dat" })
            {
                var source = Path.Combine(legacyDirectory, name);
                var destination = Path.Combine(DataDirectory, name);
                if (File.Exists(source) && !File.Exists(destination))
                    File.Copy(source, destination, overwrite: false);
            }
        }

        public static LoadoutSwitcherSettings Settings => _settings;

        /// <summary>按原脚本优先从计时器进程目录或用户配置目录定位 Destiny 配置，并读取 PVE/PVP 键位。</summary>
        public static void RefreshDestinyBindings()
        {
            DestinyConfigFile = DestinyConfigIntegration.FindConfigFile();
            if (DestinyConfigFile == null) return;
            try
            {
                var binds = DestinyConfigIntegration.Read(DestinyConfigFile);
                // 对应原脚本：PVE Outbound -> 3074 UL，PVE Keybind -> 3074 DL，PVP Outbound -> 27K UL。
                // 与原脚本一致：仅在用户没有手动保存键位时，才从 Destiny 配置自动填入默认值。
                if (string.IsNullOrWhiteSpace(_settings.Bind3074Ul) && !string.IsNullOrWhiteSpace(binds.PveOutbound) && binds.PveOutbound != "None") _settings.Bind3074Ul = binds.PveOutbound;
                if (string.IsNullOrWhiteSpace(_settings.Bind3074Dl) && !string.IsNullOrWhiteSpace(binds.PveKey) && binds.PveKey != "None") _settings.Bind3074Dl = binds.PveKey;
                if (string.IsNullOrWhiteSpace(_settings.Bind27kUl) && !string.IsNullOrWhiteSpace(binds.PvpOutbound) && binds.PvpOutbound != "None") _settings.Bind27kUl = binds.PvpOutbound;
                Logger.Info($"已读取 Destiny 配置：{Path.GetFileName(DestinyConfigFile)}；PVE/PVP 键位已导入");
            }
            catch (Exception ex) { Logger.Warning($"读取 Destiny 配置失败：{ex.Message}"); }
        }

        /// <summary>把早期单预设配置迁移到新版八预设结构；旧文件保留作备份。</summary>
        private static LoadoutSwitcherSettings MigrateLegacySettings(string path)
        {
            var ini = ReadIni(path);
            var settings = new LoadoutSwitcherSettings
            {
                Bind3074Ul = NormalizeGameBind(ReadString(ini, "settings", "3074_ul_bind", string.Empty)),
                Bind3074Dl = NormalizeGameBind(ReadString(ini, "settings", "3074_dl_bind", string.Empty)),
                Bind27kUl = NormalizeGameBind(ReadString(ini, "settings", "27k_ul_bind", string.Empty)),
                Hotkey3074Ul = ReadString(ini, "settings", "SwapperHotkey", "None"),
                Hotkey27kUl = ReadString(ini, "settings", "27k_ul_swap", "None"),
                HotkeyBoth = ReadString(ini, "settings", "both_swap", "None"),
                HotkeyNoPort = ReadString(ini, "settings", "none_swap", "None"),
                StopwatchBridgeEnabled = ReadBool(ini, "settings", "StopwatchBridgeEnabled", true),
                StopwatchBridgePollMs = Math.Clamp(ReadInt(ini, "settings", "StopwatchBridgePollMs", 150), 50, 2000),
                ActivePreset = Math.Clamp(ReadInt(ini, "settings", "ActivePreset", 1), 1, LoadoutSwitcherSettings.PresetCount)
            };

            var preset = settings.Presets[0];
            for (var i = 1; i <= 20; i++)
                preset.Loadouts[i - 1] = ReadBool(ini, "settings", $"Loadout{i}", false);

            // 旧版本只保存了 3074 的终点配装；其他模式使用安全的默认终点 1。
            preset.DamageLoadout3074 = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout", 1));
            preset.DamageLoadout27k = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout27k", 1));
            preset.DamageLoadoutBoth = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout_both", 1));
            preset.DamageLoadoutNone = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout_none", 1));
            preset.SwapTimeOverall = Math.Max(0, ReadInt(ini, "settings", "SwapTimeOverall", 0));
            preset.SwapTime27k = Math.Max(0, ReadInt(ini, "settings", "SwapTime27k", 0));
            preset.SwapTimeNone = Math.Max(0, ReadInt(ini, "settings", "SwapTime_none", 0));
            preset.DelayBetweenLoadouts = Math.Max(0, ReadInt(ini, "settings", "DelayBetweenLoadouts", 40));
            preset.UntickDelay = Math.Max(0, ReadInt(ini, "settings", "untick_delay", 0));
            preset.F1AfterSwaps = ReadBool(ini, "settings", "F1AfterSwaps", false);
            preset.ShowSwapTimer = ReadBool(ini, "settings", "swap_timer", false);
            preset.AutoDisableBuffering = ReadBool(ini, "settings", "AutodisableBuffering", false);
            preset.Use3074Dl = ReadBool(ini, "settings", "3074_dl", false);
            preset.EnhancedLoadoutTime = ReadBool(ini, "settings", "enhanced_loadout_time", false);

            // 原脚本将每组完整预设分别保存在 Preset1.txt–Preset8.txt；新版仅保留前三组。
            var legacyDirectory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(legacyDirectory))
            {
                for (var i = 1; i <= LoadoutSwitcherSettings.PresetCount; i++)
                {
                    var presetPath = Path.Combine(legacyDirectory, $"Preset{i}.txt");
                    if (File.Exists(presetPath)) settings.Presets[i - 1] = ReadPreset(presetPath);
                }
            }
            return settings;
        }

        /// <summary>读取全局快捷键和三组预设；旧版多余预设不再载入。</summary>
        public static LoadoutSwitcherSettings Load()
        {
            lock (FileGate)
            {
                Directory.CreateDirectory(DataDirectory);
                var ini = ReadIni(SettingsFile);
                var result = new LoadoutSwitcherSettings
                {
                    ActivePreset = ReadInt(ini, "settings", "ActivePreset", 1),
                        Bind3074Ul = NormalizeGameBind(ReadString(ini, "settings", "3074_ul_bind", string.Empty)),
                    Bind3074Dl = NormalizeGameBind(ReadString(ini, "settings", "3074_dl_bind", string.Empty)),
                    Bind27kUl = NormalizeGameBind(ReadString(ini, "settings", "27k_ul_bind", string.Empty)),
                    Hotkey3074Ul = ReadString(ini, "settings", "SwapperHotkey", "None"),
                    Hotkey27kUl = ReadString(ini, "settings", "27k_ul_swap", "None"),
                    HotkeyBoth = ReadString(ini, "settings", "both_swap", "None"),
                    HotkeyNoPort = ReadString(ini, "settings", "none_swap", "None"),
                    StopwatchBridgeEnabled = ReadBool(ini, "settings", "StopwatchBridgeEnabled", true),
                    StopwatchBridgePollMs = ReadInt(ini, "settings", "StopwatchBridgePollMs", 150)
                };

                result.ActivePreset = Math.Clamp(result.ActivePreset, 1, LoadoutSwitcherSettings.PresetCount);
                result.StopwatchBridgePollMs = Math.Clamp(result.StopwatchBridgePollMs, 50, 2000);
                for (var i = 1; i <= LoadoutSwitcherSettings.PresetCount; i++)
                    result.Presets[i - 1] = ReadPreset(Path.Combine(DataDirectory, $"Preset{i}.txt"));
                return result;
            }
        }

        /// <summary>保存三组预设和全局快捷键。</summary>
        public static void Save(LoadoutSwitcherSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            lock (FileGate)
            {
                Directory.CreateDirectory(DataDirectory);
                settings.ActivePreset = Math.Clamp(settings.ActivePreset, 1, LoadoutSwitcherSettings.PresetCount);
                settings.StopwatchBridgePollMs = Math.Clamp(settings.StopwatchBridgePollMs, 50, 2000);
                if (settings.Presets == null)
                    settings.Presets = new List<LoadoutPresetSettings>();
                if (settings.Presets.Count > LoadoutSwitcherSettings.PresetCount)
                    settings.Presets = settings.Presets.Take(LoadoutSwitcherSettings.PresetCount).ToList();
                while (settings.Presets.Count < LoadoutSwitcherSettings.PresetCount)
                    settings.Presets.Add(new LoadoutPresetSettings());

                for (var i = 1; i <= LoadoutSwitcherSettings.PresetCount; i++)
                    WritePreset(Path.Combine(DataDirectory, $"Preset{i}.txt"), settings.Presets[i - 1]);

                var lines = new List<string>
                {
                    "[settings]",
                    $"3074_ul_bind={NormalizeGameBind(settings.Bind3074Ul)}",
                    $"3074_dl_bind={NormalizeGameBind(settings.Bind3074Dl)}",
                    $"27k_ul_bind={NormalizeGameBind(settings.Bind27kUl)}",
                    $"SwapperHotkey={NormalizeHotkey(settings.Hotkey3074Ul)}",
                    $"27k_ul_swap={NormalizeHotkey(settings.Hotkey27kUl)}",
                    $"both_swap={NormalizeHotkey(settings.HotkeyBoth)}",
                    $"none_swap={NormalizeHotkey(settings.HotkeyNoPort)}",
                    $"StopwatchBridgeEnabled={(settings.StopwatchBridgeEnabled ? 1 : 0)}",
                    $"StopwatchBridgePollMs={settings.StopwatchBridgePollMs}",
                    $"ActivePreset={settings.ActivePreset}",
                    "idkhowtonameit=0",
                    "NativeEngine=1",
                    "[version]",
                    "version=3"
                };
                WriteAtomic(SettingsFile, string.Join(Environment.NewLine, lines) + Environment.NewLine);
                    _settings = settings;
                Logger.Info("配装切换配置已保存");
            }
        }

        /// <summary>启动纯 C# 配装引擎；不启动脚本、不创建外部解释器进程。</summary>
        public static bool Start()
        {
            lock (EngineGate)
            {
                try
                {
                    Save(_settings);
                    if (_engine?.IsRunning == true) return true;
                    _engine?.Dispose();
                    _engine = new NativeLoadoutEngine(_settings, LoadCoordinates());
                    _engine.Start();
                    _paused = false;
                    Logger.Info("原生 C# 配装切换引擎已启动");
                    return true;
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "启动原生配装切换引擎失败");
                    _engine?.Dispose(); _engine = null;
                    return false;
                }
            }
        }

        /// <summary>停止原生引擎并释放全局键鼠钩子及可能按下的输入。</summary>
        public static void Stop()
        {
            lock (EngineGate)
            {
                _engine?.Dispose(); _engine = null;
                _paused = false;
                Logger.Info("原生 C# 配装切换引擎已停止");
            }
        }

        public static void SetCaptureMode(bool enabled) => SetPaused(enabled);
        public static void SetPaused(bool paused)
        {
            lock (EngineGate)
            {
                _paused = paused;
                _engine?.SetPaused(paused);
            }
        }

        public static void ApplySettings(LoadoutSwitcherSettings settings, Dictionary<int, (int X, int Y)>? coordinates = null)
        {
            lock (EngineGate)
            {
                _settings = settings;
                if (_engine?.IsRunning == true)
                {
                    _engine.UpdateSettings(settings);
                    if (coordinates != null)
                        _engine.UpdateCoordinates(coordinates);
                }
            }
        }

        public static void Restart()
        {
            lock (EngineGate)
            {
                var wasRunning = _engine?.IsRunning == true;
                var wasPaused = _paused;
                if (!wasRunning) return;
                Stop();
                Start();
                if (wasPaused) SetPaused(true);
            }
        }

        public static bool IsRunning() { lock (EngineGate) return _engine?.IsRunning == true; }
        /// <summary>原生引擎当前是否正在执行配装切换。</summary>
        public static bool IsSwitching { get { lock (EngineGate) return _engine?.IsBusy == true; } }
        /// <summary>原生全局键盘钩子是否已安装。</summary>
        public static bool IsKeyboardHookInstalled { get { lock (EngineGate) return _engine?.IsKeyboardHookInstalled == true; } }
        public static bool IsMouseHookInstalled { get { lock (EngineGate) return _engine?.IsMouseHookInstalled == true; } }
        /// <summary>Stopwatch Bridge 后台轮询是否正常运行。</summary>
        public static bool IsBridgePolling { get { lock (EngineGate) return _engine?.IsBridgePolling == true; } }
        public static bool IsBridgeEnabled { get { lock (EngineGate) return _settings.StopwatchBridgeEnabled; } }
        public static double RemainingSeconds { get { lock (EngineGate) return _engine?.RemainingSeconds ?? 0; } }
        public static bool IsPaused { get { lock (EngineGate) return _paused; } }

        /// <summary>当前引擎状态文本，供状态面板显示。</summary>
        public static string EngineStatus
        {
            get
            {
                if (!IsRunning()) return "未启动";
                if (IsPaused) return "已暂停";
                if (IsSwitching && _settings.CurrentPreset.ShowSwapTimer)
                    return $"正在切换 · 剩余 {RemainingSeconds:0.0}s";
                return IsSwitching ? "正在切换" : "运行中";
            }
        }

        /// <summary>将原生执行结果累积到与旧统计文件兼容的统计格式。</summary>
        internal static void RecordNativeSwap(string mode, int[] slots, long totalElapsedMs, long elapsed3074Ms, long elapsed27kMs)
        {
            // 与原 AHK UpdateStats 一致：No Port 不计入 UL 伤害切换次数、时间及配装使用统计。
            if (mode == "NoPort") return;
            lock (FileGate)
            {
                var stats = ReadIni(StatisticsFile);
                int Read(string key) => ReadInt(stats, "stats", key, 0);
                double ReadTime(string key) => ReadDouble(stats, "stats", key, 0);
                var both3074 = mode is "Ul3074" or "Both";
                var both27k = mode is "Ul27K" or "Both";
                var lines = new List<string>
                {
                    "[stats]",
                    $"totalswaps={Read("totalswaps") + 1}",
                    $"totalswaps74ul={Read("totalswaps74ul") + (both3074 ? 1 : 0)}",
                    $"totalswaps27k={Read("totalswaps27k") + (both27k ? 1 : 0)}",
                    $"totaltimespent={(ReadTime("totaltimespent") + totalElapsedMs).ToString(CultureInfo.InvariantCulture)}",
                    $"totaltimespent74ul={(ReadTime("totaltimespent74ul") + (both3074 ? elapsed3074Ms : 0)).ToString(CultureInfo.InvariantCulture)}",
                    $"totaltimespent27k={(ReadTime("totaltimespent27k") + (both27k ? elapsed27kMs : 0)).ToString(CultureInfo.InvariantCulture)}",
                    $"totalloadouts={Read("totalloadouts") + slots.Length}"
                };
                for (var i = 1; i <= 20; i++) lines.Add($"total{i}loadouts={Read($"total{i}loadouts") + (slots.Contains(i) ? 1 : 0)}");
                WriteAtomic(StatisticsFile, string.Join(Environment.NewLine, lines) + Environment.NewLine);
            }
        }

        public static string GetStatisticsSummary()
        {
            var stats = ReadIni(StatisticsFile);
            var total = ReadInt(stats, "stats", "totalswaps", 0);
            var ul3074 = ReadInt(stats, "stats", "totalswaps74ul", 0);
            var ul27k = ReadInt(stats, "stats", "totalswaps27k", 0);
            var favorite = 0;
            var favoriteCount = 0;
            for (var i = 1; i <= 20; i++)
            {
                var count = ReadInt(stats, "stats", $"total{i}loadouts", 0);
                if (count > favoriteCount) { favoriteCount = count; favorite = i; }
            }
            var favoriteText = favorite == 0 ? "暂无记录" : $"#{favorite}";
            return $"总切换 {total:N0}  ·  3074 UL {ul3074:N0}  ·  27K UL {ul27k:N0}  ·  常用配装 {favoriteText}";
        }

        /// <summary>读取原 AHK 统计窗口中的全部指标，供主界面内嵌统计面板展示。</summary>
        public static string GetStatisticsDetails()
        {
            var stats = ReadIni(StatisticsFile);
            var totalTime = FormatDuration(ReadDouble(stats, "stats", "totaltimespent", 0));
            var time3074 = FormatDuration(ReadDouble(stats, "stats", "totaltimespent74ul", 0));
            var time27k = FormatDuration(ReadDouble(stats, "stats", "totaltimespent27k", 0));
            var totalLoadouts = ReadInt(stats, "stats", "totalloadouts", 0);
            var counts = Enumerable.Range(1, 20)
                .Select(i => ReadInt(stats, "stats", $"total{i}loadouts", 0))
                .ToArray();

            var lines = new List<string>
            {
                $"累计耗时：总计 {totalTime}  |  3074 UL {time3074}  |  27K UL {time27k}",
                $"已切换配装总数：{totalLoadouts:N0}",
                "各格配装使用次数："
            };
            for (var row = 0; row < 5; row++)
            {
                var cells = Enumerable.Range(row * 4 + 1, 4)
                    .Select(slot => $"{slot,2}: {counts[slot - 1],-6:N0}");
                lines.Add(string.Join("   ", cells));
            }
            return string.Join(Environment.NewLine, lines);
        }

        private static string FormatDuration(double milliseconds)
        {
            if (!double.IsFinite(milliseconds) || milliseconds < 0) milliseconds = 0;
            var totalSeconds = (long)Math.Floor(milliseconds / 1000d);
            var hours = totalSeconds / 3600;
            var minutes = (totalSeconds % 3600) / 60;
            var seconds = totalSeconds % 60;
            var parts = new List<string>();
            if (hours > 0) parts.Add($"{hours}h");
            if (minutes > 0) parts.Add($"{minutes}m");
            if (seconds > 0 || parts.Count == 0) parts.Add($"{seconds}s");
            return string.Join(" ", parts);
        }

        public static Dictionary<int, (int X, int Y)> LoadCoordinates()
        {
            var result = new Dictionary<int, (int X, int Y)>();
            var bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds;
            var width = bounds?.Width ?? 0; var height = bounds?.Height ?? 0;
            var builtInResolution = (width == 1920 && height == 1080) ||
                                    (width == 2560 && height == 1440) ||
                                    (width == 1280 && height == 768);
            var coordinatePath = CoordinatesFile;
            if (!File.Exists(coordinatePath))
            {
                var legacyDirectory = FindLegacyLoadoutsDirectory();
                if (legacyDirectory != null)
                    coordinatePath = Path.Combine(legacyDirectory, "CustomLoadoutsCoordinates.ini");
            }
            // 与原脚本一致：内置分辨率固定使用内置坐标，只有其他分辨率才读取自定义坐标文件。
            var ini = builtInResolution
                ? new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                : ReadIni(coordinatePath);
            var scale = height / 1080d;
            var offset = (width - 1920d * scale) / 2d;
            for (var i = 1; i <= 20; i++)
            {
                var x = ReadInt(ini, "settings", $"loadout{i}_x", 0);
                var y = ReadInt(ini, "settings", $"loadout{i}_y", 0);
                if (x == 0 || y == 0)
                {
                    var col = (i - 1) % 4; var row = (i - 1) / 4;
                    if (width == 1920 && height == 1080) { x = 110 + col * 100; y = 380 + row * 100; }
                    else if (width == 2560 && height == 1440) { x = (int)Math.Round((110 + col * 100) * scale + offset); y = (int)Math.Round((380 + row * 100) * scale + offset); }
                    else if (width == 1280 && height == 768) { x = new[] { 75, 143, 207, 268 }[col]; y = new[] { 300, 360, 430, 490, 555 }[row]; }
                }
                result[i] = (x, y);
            }
            return result;
        }

        public static void SaveCoordinates(Dictionary<int, (int X, int Y)> coordinates)
        {
            var lines = new List<string> { "[settings]" };
            for (var i = 1; i <= 20; i++)
            {
                var pair = coordinates.TryGetValue(i, out var value) ? value : (X: 0, Y: 0);
                lines.Add($"loadout{i}_x={Math.Max(0, pair.X)}");
                lines.Add($"loadout{i}_y={Math.Max(0, pair.Y)}");
            }
            WriteAtomic(CoordinatesFile, string.Join(Environment.NewLine, lines) + Environment.NewLine);
        }

        private static LoadoutPresetSettings ReadPreset(string path)
        {
            var ini = ReadIni(path);
            var preset = new LoadoutPresetSettings();
            for (var i = 1; i <= 20; i++)
                preset.Loadouts[i - 1] = ReadBool(ini, "settings", $"Loadout{i}", false);
            preset.DamageLoadout3074 = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout3074", 1));
            preset.DamageLoadout27k = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout27k", 1));
            preset.DamageLoadoutBoth = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout_both", 1));
            preset.DamageLoadoutNone = ClampLoadout(ReadInt(ini, "settings", "DamageLoadout_none", 1));
            preset.SwapTimeOverall = Math.Max(0, ReadInt(ini, "settings", "SwapTimeOverall", 0));
            preset.SwapTime27k = Math.Max(0, ReadInt(ini, "settings", "SwapTime27k", 0));
            preset.SwapTimeNone = Math.Max(0, ReadInt(ini, "settings", "SwapTime_none", 0));
            preset.DelayBetweenLoadouts = Math.Max(0, ReadInt(ini, "settings", "DelayBetweenLoadouts", 20));
            preset.UntickDelay = Math.Max(0, ReadInt(ini, "settings", "untick_delay", 0));
            preset.F1AfterSwaps = ReadBool(ini, "settings", "F1AfterSwaps", false);
            preset.ShowSwapTimer = ReadBool(ini, "settings", "swap_timer", false);
            preset.AutoDisableBuffering = ReadBool(ini, "settings", "AutodisableBuffering", false);
            preset.Use3074Dl = ReadBool(ini, "settings", "3074_dl", false);
            preset.EnhancedLoadoutTime = ReadBool(ini, "settings", "enhanced_loadout_time", false);
            preset.DebugDone = Math.Max(0, ReadInt(ini, "settings", "debug_done", 0));
            preset.DebugCountTotal = Math.Max(0, ReadDouble(ini, "settings", "debug_count_total", 0));
            return preset;
        }

        private static void WritePreset(string path, LoadoutPresetSettings preset)
        {
            // AHK 脚本会在运行期间调整 debug_done/debug_count_total；保存界面配置时保留脚本更新过的较大值。
            var old = ReadIni(path);
            preset.DebugDone = Math.Max(preset.DebugDone, ReadInt(old, "settings", "debug_done", 0));
            preset.DebugCountTotal = Math.Max(preset.DebugCountTotal, ReadDouble(old, "settings", "debug_count_total", 0));
            var lines = new List<string> { "[settings]" };
            for (var i = 1; i <= 20; i++)
                lines.Add($"Loadout{i}={(preset.Loadouts != null && preset.Loadouts.Length >= i && preset.Loadouts[i - 1] ? 1 : 0)}");
            lines.Add($"DamageLoadout3074={ClampLoadout(preset.DamageLoadout3074)}");
            lines.Add($"DamageLoadout27k={ClampLoadout(preset.DamageLoadout27k)}");
            lines.Add($"DamageLoadout_both={ClampLoadout(preset.DamageLoadoutBoth)}");
            lines.Add($"DamageLoadout_none={ClampLoadout(preset.DamageLoadoutNone)}");
            lines.Add($"SwapTimeOverall={Math.Max(0, preset.SwapTimeOverall)}");
            lines.Add($"SwapTime27k={Math.Max(0, preset.SwapTime27k)}");
            lines.Add($"SwapTime_none={Math.Max(0, preset.SwapTimeNone)}");
            lines.Add($"DelayBetweenLoadouts={Math.Max(0, preset.DelayBetweenLoadouts)}");
            lines.Add($"F1AfterSwaps={(preset.F1AfterSwaps ? 1 : 0)}");
            lines.Add($"swap_timer={(preset.ShowSwapTimer ? 1 : 0)}");
            lines.Add($"untick_delay={Math.Max(0, preset.UntickDelay)}");
            lines.Add($"AutodisableBuffering={(preset.AutoDisableBuffering ? 1 : 0)}");
            lines.Add($"enhanced_loadout_time={(preset.EnhancedLoadoutTime ? 1 : 0)}");
            lines.Add($"3074_dl={(preset.Use3074Dl ? 1 : 0)}");
            lines.Add($"debug_done={preset.DebugDone}");
            lines.Add($"debug_count_total={preset.DebugCountTotal.ToString(CultureInfo.InvariantCulture)}");
            WriteAtomic(path, string.Join(Environment.NewLine, lines) + Environment.NewLine);
        }

        private static void WriteAtomic(string path, string content)
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp, content);
            if (File.Exists(path))
            {
                try { File.Replace(temp, path, null); }
                catch { File.Delete(path); File.Move(temp, path); }
            }
            else File.Move(temp, path);
        }

        private static Dictionary<string, Dictionary<string, string>> ReadIni(string path)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return result;
            string section = "";
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line[1..^1].Trim();
                    if (!result.ContainsKey(section)) result[section] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    continue;
                }
                var separator = line.IndexOf('=');
                if (separator <= 0) continue;
                if (!result.ContainsKey(section)) result[section] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                result[section][line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
            return result;
        }

        private static string ReadString(Dictionary<string, Dictionary<string, string>> ini, string section, string key, string fallback)
            => ini.TryGetValue(section, out var values) && values.TryGetValue(key, out var value) ? value : fallback;
        private static int ReadInt(Dictionary<string, Dictionary<string, string>> ini, string section, string key, int fallback)
            => int.TryParse(ReadString(ini, section, key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;
        private static double ReadDouble(Dictionary<string, Dictionary<string, string>> ini, string section, string key, double fallback)
            => double.TryParse(ReadString(ini, section, key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
        private static bool ReadBool(Dictionary<string, Dictionary<string, string>> ini, string section, string key, bool fallback)
        {
            var value = ReadString(ini, section, key, fallback ? "1" : "0");
            return value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        private static int ClampLoadout(int value) => Math.Clamp(value, 1, 20);
        private static string NormalizeHotkey(string? value) => string.IsNullOrWhiteSpace(value) ? "None" : value.Trim();

        // 游戏内按键留空时，原脚本会尝试从 Destiny 配置文件中自动读取 PVE/PVP 键位。
        private static string NormalizeGameBind(string? value)
            => string.IsNullOrWhiteSpace(value) || value.Equals("None", StringComparison.OrdinalIgnoreCase) || value.Equals("ERROR", StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : value.Trim();
    }
}
