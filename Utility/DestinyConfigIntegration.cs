using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StellarWatch.Utility
{
    /// <summary>读取 Destiny 2 配置并执行原脚本的 Buffering 自动切换兼容逻辑。</summary>
    internal static class DestinyConfigIntegration
    {
        private static readonly string[] RelatedProcesses =
        {
            "stopwatch", "kanye4king", "daisy", "louis_stopball", "chungus",
            "10k", "BitcoinMiner", "estrogen", "seawatch", "S_re"
        };

        public static string? FindConfigFile()
        {
            foreach (var processName in RelatedProcesses)
            {
                foreach (var process in SafeProcesses(processName))
                {
                    try
                    {
                        var path = process.MainModule?.FileName;
                        if (string.IsNullOrWhiteSpace(path)) continue;
                        var directory = Path.GetDirectoryName(path)!;
                        var localConfig = Directory.Exists(directory)
                            ? Directory.EnumerateFiles(directory, "*.cfg", SearchOption.TopDirectoryOnly).FirstOrDefault()
                            : null;
                        if (localConfig != null) return localConfig;
                        var baseName = Path.GetFileNameWithoutExtension(path);
                        var roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), baseName, "Settings.cfg");
                        if (File.Exists(roaming)) return roaming;
                        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), baseName, "Settings.cfg");
                        if (File.Exists(local)) return local;
                    }
                    catch { /* 受保护进程可能拒绝读取模块路径，继续尝试其他进程。 */ }
                }
            }
            return null;
        }

        private static IEnumerable<Process> SafeProcesses(string name)
        {
            try { return Process.GetProcessesByName(name); }
            catch { return Array.Empty<Process>(); }
        }

        public static (string PveKey, string PveOutbound, string PvpOutbound, bool? Buffer) Read(string path)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            var pve = FindProperty(root, "PVE");
            var pvp = FindProperty(root, "PVP");
            return (ReadBind(pve, "Keybind"), ReadBind(pve, "OutboundKeybind"), ReadBind(pvp, "OutboundKeybind"), ReadBoolean(pve, "Buffer"));
        }

        private static JsonElement FindProperty(JsonElement element, string name)
        {
            if (element.ValueKind == JsonValueKind.Object)
                foreach (var property in element.EnumerateObject())
                    if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return property.Value;
            return default;
        }

        private static string ReadBind(JsonElement section, string property)
        {
            var value = FindProperty(section, property);
            if (value.ValueKind != JsonValueKind.Array) return "None";
            var codes = value.EnumerateArray().Where(x => x.TryGetInt32(out _)).Select(x => x.GetInt32()).ToArray();
            var modifiers = new List<string>();
            var main = "None";
            foreach (var code in codes)
            {
                if (code is 162 or 163 or 17) { if (!modifiers.Contains("^")) modifiers.Add("^"); }
                else if (code is 164 or 165 or 18) { if (!modifiers.Contains("!")) modifiers.Add("!"); }
                else if (code is 160 or 161 or 16) { if (!modifiers.Contains("+")) modifiers.Add("+"); }
                else if (code is 91 or 92) { if (!modifiers.Contains("#")) modifiers.Add("#"); }
                else main = KeyName(code);
            }
            return main == "None" ? "None" : string.Concat(modifiers) + main;
        }

        private static string KeyName(int code) => code switch
        {
            >= 48 and <= 57 => ((char)code).ToString(), >= 65 and <= 90 => char.ToLowerInvariant((char)code).ToString(),
            >= 112 and <= 135 => "F" + (code - 111), >= 96 and <= 105 => "Numpad" + (code - 96),
            8 => "Backspace", 9 => "Tab", 13 => "Enter", 27 => "Esc", 32 => "Space", 37 => "Left", 38 => "Up", 39 => "Right", 40 => "Down",
            160 => "LShift", 161 => "RShift", 162 => "LCtrl", 163 => "RCtrl", 164 => "LAlt", 165 => "RAlt", 91 => "LWin", 92 => "RWin",
            _ => "vk" + code.ToString("x")
        };

        private static bool? ReadBoolean(JsonElement section, string property)
        {
            var value = FindProperty(section, property);
            if (value.ValueKind == JsonValueKind.True) return true;
            if (value.ValueKind == JsonValueKind.False) return false;
            return null;
        }

        /// <summary>
        /// 按原脚本语义切换 Buffer 状态，但直接修改配置文件，绝不激活外部计时器窗口。
        /// 旧实现会 SetForegroundWindow 外部窗口再点击控件，因此切装时会出现桌面焦点/画面切换。
        /// </summary>
        public static bool SetBuffering(bool expectedCurrentState, string? configPath)
        {
            if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath)) return false;

            string? tempPath = null;
            try
            {
                var json = File.ReadAllText(configPath);
                var root = JsonNode.Parse(json) as JsonObject;
                if (root == null)
                {
                    Logger.Warning("自动切换 Buffering 失败：配置文件根节点不是 JSON 对象。");
                    return false;
                }

                var pveKey = root.Select(x => x.Key)
                    .FirstOrDefault(x => x.Equals("PVE", StringComparison.OrdinalIgnoreCase));
                if (pveKey == null || root[pveKey] is not JsonObject pve)
                {
                    Logger.Warning("自动切换 Buffering 失败：配置文件中没有 PVE 对象。");
                    return false;
                }

                var bufferKey = pve.Select(x => x.Key)
                    .FirstOrDefault(x => x.Equals("Buffer", StringComparison.OrdinalIgnoreCase));
                if (bufferKey == null || pve[bufferKey] is not JsonValue bufferValue ||
                    !bufferValue.TryGetValue<bool>(out var currentState))
                {
                    Logger.Warning("自动切换 Buffering 失败：PVE.Buffer 不是布尔值。");
                    return false;
                }

                // 当前值已经不是期望值时，视为外部已完成切换，避免重复反转。
                if (currentState != expectedCurrentState) return true;

                pve[bufferKey] = !expectedCurrentState;
                var updatedJson = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                tempPath = configPath + ".stellar.tmp";
                File.WriteAllText(tempPath, updatedJson, new System.Text.UTF8Encoding(false));
                File.Move(tempPath, configPath, true);
                tempPath = null;

                Logger.Info($"已直接更新配置文件中的 PVE.Buffer：{expectedCurrentState} -> {!expectedCurrentState}（未切换前台窗口）。");
                return true;
            }
            catch (Exception ex)
            {
                Logger.Warning($"直接更新 Buffering 配置失败（未激活外部窗口）：{ex.Message}");
                return false;
            }
            finally
            {
                if (tempPath != null)
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                    catch { /* 临时文件清理失败不覆盖原始错误。 */ }
                }
            }
        }

    }

}
