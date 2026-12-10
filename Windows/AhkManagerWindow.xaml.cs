using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using System.Xml.Linq;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Management;
using System.Text.RegularExpressions;
using System.Reflection;
using StellarWatch.Utility;



// 文件职责：AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：AHK 脚本进程管理器；维护脚本文件名与进程 ID 的映射，并负责启动、停止和扫描脚本。
    public static class AhkManager
    {
        // 成员说明：运行中脚本索引：以 AHK 文件名为键、进程 ID 为值，供列表刷新、停止脚本和恢复脚本使用。
        public static Dictionary<string, int> Ahks = new Dictionary<string, int>();

        const string folderName = "Ahk";
        public static string directory;
        static bool init = false;

        // 旧配装 AHK 会通过 WinActivate 激活 Stopwatch/S_re 窗口；只保留普通 AHK 脚本，旧配装脚本交由原生 C# 引擎处理。
        private static readonly Regex AhkScriptArgumentRegex = new Regex(
            "(?i)(?:\\\"(?<path>[^\\\"]+\\.ahk)\\\"|(?<path>[^\\s\\\"]+\\.ahk))",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>判断文件是否为旧版配装切换脚本，兼容复制、重命名后的文件名。</summary>
        private static bool IsLegacyLoadoutScript(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            var fileName = Path.GetFileNameWithoutExtension(path);
            if (fileName.StartsWith("loadouts peak v3_2", StringComparison.OrdinalIgnoreCase)) return true;
            if (!File.Exists(path)) return false;
            try
            {
                // 通过脚本特征识别旧版本，避免用户改名或 Windows 自动追加 (1) 后绕过过滤。
                var content = File.ReadAllText(path);
                return content.Contains("StopwatchBridge_Init()", StringComparison.OrdinalIgnoreCase)
                    && content.Contains("AutodisableBufferingTest", StringComparison.OrdinalIgnoreCase)
                    && content.Contains("LoadoutSettings.ini", StringComparison.OrdinalIgnoreCase)
                    && content.Contains("Swaps(", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                Logger.Warning($"检查 AHK 脚本类型失败：{Path.GetFileName(path)}；{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 扫描 Windows 进程命令行并终止旧配装 AHK 实例。
        /// 旧脚本通过 WinActivate 切换到 Stopwatch/S_re 窗口；只结束命令行指向配装脚本的 AHK 进程，不影响其他 AHK 脚本。
        /// </summary>
        private static void StopLegacyLoadoutAhkProcesses()
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, Name, CommandLine FROM Win32_Process WHERE CommandLine IS NOT NULL");
                using var processes = searcher.Get();
                foreach (ManagementObject item in processes)
                {
                    using (item)
                    {
                        var processName = item["Name"]?.ToString() ?? string.Empty;
                        var commandLine = item["CommandLine"]?.ToString() ?? string.Empty;
                        if (!processName.Contains("AutoHotkey", StringComparison.OrdinalIgnoreCase)
                            && !commandLine.Contains("AutoHotkey", StringComparison.OrdinalIgnoreCase))
                            continue;

                        var isLegacy = commandLine.Contains("loadouts peak v3_2", StringComparison.OrdinalIgnoreCase);
                        if (!isLegacy)
                        {
                            foreach (Match match in AhkScriptArgumentRegex.Matches(commandLine))
                            {
                                var scriptPath = match.Groups["path"].Value.Trim('"');
                                if (IsLegacyLoadoutScript(scriptPath))
                                {
                                    isLegacy = true;
                                    break;
                                }
                            }
                        }
                        if (!isLegacy) continue;

                        if (!uint.TryParse(item["ProcessId"]?.ToString(), out var processId) || processId == 0)
                            continue;
                        try
                        {
                            using var process = Process.GetProcessById((int)processId);
                            process.Kill(true);
                            process.WaitForExit(2000);
                            Logger.Warning($"已终止旧版配装 AHK 进程 PID={processId}，避免旧脚本激活外部窗口造成切屏。");
                        }
                        catch (ArgumentException) { }
                        catch (Exception ex)
                        {
                            Logger.Warning($"无法终止旧版配装 AHK 进程 PID={processId}：{ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warning($"扫描旧版配装 AHK 进程失败：{ex.Message}");
            }
        }

        
        
        // 代码作用：只初始化一次 AHK 管理路径和脚本清单；按配置决定是否自动启动上次运行的脚本。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        public static void Init()
        {
            if (init) return;
            init = true;

            directory = Path.Combine(App.ExeDirectory, folderName);
            if (!File.Exists(directory))
                Directory.CreateDirectory(directory);

            Logger.Debug($"Ahk dir: {directory}");
            ReloadAhksFromDirectory();

            if (Config.Instance.Settings.AHK_AutoOpen)
            {
                foreach (var ahk in Config.Instance.LastOpenAhks)
                {
                    TryStartAhk(ahk);
                }
            }
        }


        
        
        // 代码作用：若脚本未处于运行状态且文件存在，则以独立进程启动该 .ahk 文件并记录进程 ID。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        public static bool TryStartAhk(string name)
        {
            // 配装切换已迁移到原生 C#；禁止以原名、复制名或改名后的形式启动旧 AHK 脚本。
            var candidatePath = Path.Combine(directory, name);
            if (IsLegacyLoadoutScript(candidatePath))
            {
                Logger.Warning($"已阻止启动旧版配装 AHK：{name}");
                return false;
            }
            if (Ahks.ContainsKey(name) && Ahks[name] > 0)
                return false;

            var path = Path.Combine(directory, name);
            if (!File.Exists(path))
                return false;

            var p = new Process();
            p.StartInfo = new ProcessStartInfo(path) { UseShellExecute = true };
            p.Start();
            Ahks[name] = p.Id;
            Logger.Debug($"Started {name} with pid {Ahks[name]}");
            return true;
        }
        
        
        // 代码作用：按记录的进程 ID 终止 AHK 进程树并等待退出；进程已不存在时按已停止处理。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        public static bool TryStopAhk(string name)
        {
            if (Ahks.ContainsKey(name))
            {
                try
                {
                    var p = Process.GetProcessById((int)Ahks[name]);
                    p.Kill(true);
                    p.WaitForExit();
                    Ahks[name] = 0;
                    Logger.Debug($"Killed {name}");
                    return true;
                }
                catch (ArgumentException)
                {
                    return true;
                }
                catch (Exception ex)
                {
                    Logger.Error(ex);
                }
            }

            Logger.Debug($"{name} not found");
            return false;
        }


        
        
        // 代码作用：重新扫描 Ahk 目录下的 .ahk 文件并重建映射，再调用窗口枚举逻辑识别仍在运行的脚本。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        public static void ReloadAhksFromDirectory()
        {
            StopLegacyLoadoutAhkProcesses();
            Ahks.Clear();
            var query = Directory.GetFiles(directory, "*.ahk")
                .Where(path => !IsLegacyLoadoutScript(path))
                .Select(Path.GetFileName);
            foreach (string file in query)
                Ahks[file] = 0;

            PopulateOpenAhks();
            Logger.Debug($"Found {Ahks.Count} ahk scripts, {Ahks.Values.Where(x => x > 0).Count()} active");
        }

        
        
        // 代码作用：枚举顶层 Windows 窗口，筛选标题包含 AutoHotkey 且路径属于脚本目录的窗口，再回填其进程 ID。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        static void PopulateOpenAhks()
        {
            [DllImport("USER32.DLL")]
            static extern IntPtr GetShellWindow();

            [DllImport("USER32.DLL")]
            static extern int GetWindowTextLength(IntPtr IntPtr);

            [DllImport("USER32.DLL")]
            static extern int GetWindowText(IntPtr IntPtr, StringBuilder lpString, int nMaxCount);

            [DllImport("USER32.DLL")]
            static extern bool EnumWindows(EnumWindowsProc enumFunc, int lParam);

            [DllImport("user32.dll", SetLastError = true)]
            static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

            IntPtr shellWindow = GetShellWindow();

            EnumWindows(delegate (IntPtr IntPtr, int lParam)
            {
                if (IntPtr == shellWindow) return true;

                int length = GetWindowTextLength(IntPtr);
                if (length == 0) return true;

                StringBuilder builder = new StringBuilder(length);
                GetWindowText(IntPtr, builder, length + 1);

                var title = builder.ToString();
                if (title.Equals("S_re_AhkBridge", StringComparison.OrdinalIgnoreCase))
                {
                    uint bridgePid = 0;
                    GetWindowThreadProcessId(IntPtr, out bridgePid);
                    if (bridgePid > 0)
                    {
                        try
                        {
                            using var legacy = Process.GetProcessById((int)bridgePid);
                            if (legacy.ProcessName.Contains("AutoHotkey", StringComparison.OrdinalIgnoreCase))
                            {
                                legacy.Kill(true);
                                legacy.WaitForExit(1500);
                                Logger.Warning($"通过旧版 Bridge 隐藏窗口终止配装 AHK 进程 PID={bridgePid}。");
                            }
                        }
                        catch (Exception ex) { Logger.Warning($"终止旧版 Bridge 进程失败：{ex.Message}"); }
                    }
                    return true;
                }
                var split = title.Split(" - ");

                if (split.Length < 2 || !split[1].Contains("AutoHotkey")) return true;

                if (!split[0].Contains(directory) && !directory.Contains(split[0]))
                {
                    if (!split[0].Contains("launcher"))
                        Logger.Debug($"Wrong dir: {split[0]}");
                    return true;
                }

                var name = Path.GetFileName(split[0]);
                uint processID = 0;
                GetWindowThreadProcessId(IntPtr, out processID);
                if (IsLegacyLoadoutScript(split[0]) || IsLegacyLoadoutScript(Path.Combine(directory, name)))
                {
                    try
                    {
                        using var legacy = Process.GetProcessById((int)processID);
                        legacy.Kill(true);
                        legacy.WaitForExit(1500);
                        Logger.Warning($"已终止正在运行的旧版配装 AHK：{name}（PID={processID}）。");
                    }
                    catch (Exception ex) { Logger.Warning($"终止旧版配装 AHK 失败：{name}；{ex.Message}"); }
                    return true;
                }
                Logger.Debug($"Found working {name}");
                Ahks[name] = (int)processID;
                return true;

            }, 0);
        }
        delegate bool EnumWindowsProc(IntPtr IntPtr, int lParam);
    }

    
    // 类型说明：AHK 管理窗口；把 AhkManager 的脚本状态呈现为列表复选框，并处理刷新、开关和目录打开操作。
    public partial class AhkManagerWindow : Window
    {
        const string tempvar = "q7i";
        Dictionary<string, int> Ahks => AhkManager.Ahks;
        
        
        
        // 代码作用：加载 AHK 管理窗口 XAML，并在控件完成 Loaded 阶段后刷新脚本列表。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        public AhkManagerWindow()
        {
            InitializeComponent();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => Refresh());
        }

        
        
        // 代码作用：重新扫描脚本目录并刷新窗口列表。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        void Refresh()
        {
            AhkManager.ReloadAhksFromDirectory();
            UpdateList();
        }

        
        
        // 代码作用：清空旧列表，为每个发现的脚本生成一个开关复选框和名称文本，再按文件名排序显示。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        void UpdateList()
        {
            Listing.Children.Clear();
            foreach (var s in Ahks.OrderBy(x => x.Key))
            {
                var name = s.Key.Replace(".ahk", "");
                var sp = new StackPanel();
                var cb = new Controls.Checkbox() { Name = tempvar + name.Replace(" ", tempvar) };
                cb.Click += Checkbox_Click;
                var tb = new TextBlock() { Text = name, Foreground = Application.Current.Resources["AccentColor"] as SolidColorBrush, Opacity = 0.8 };

                cb.SetState(s.Value > 0);
                sp.Children.Add(cb);
                sp.Children.Add(tb);
                Listing.Children.Add(sp);
            }
        }

        

        
        
        // 代码作用：处理脚本列表开关点击：根据复选框状态启动或停止脚本，失败时恢复原状态，并短暂禁用控件避免重复操作。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        private void Checkbox_Click(object sender, RoutedEventArgs e)
        {
            var checkbox = sender as Controls.Checkbox;
            checkbox.IsEnabled = false;
            var name = checkbox.Name[tempvar.Length..].Replace(tempvar, " ") + ".ahk";

            var result = checkbox.Checked ? AhkManager.TryStartAhk(name) : AhkManager.TryStopAhk(name);
            if (!result)
            {
                checkbox.SetState(!checkbox.Checked);
            }

            Dispatcher.BeginInvoke(async () =>
            {
                await Task.Delay(300);
                checkbox.IsEnabled = true;
            });
        }

        
        
        // 代码作用：关闭 AHK 管理窗口，不会直接终止整个 Stellar 主程序。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        
        
        // 代码作用：响应刷新按钮，重新扫描目录并更新脚本列表。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            Refresh();
        }

        
        
        // 代码作用：调用 Windows Explorer 打开当前 AHK 脚本目录，方便用户放入或编辑脚本文件。
        // 软件位置：该成员归属「AutoHotkey 管理功能：扫描 Ahk 目录、启动/停止脚本并识别已运行脚本，同时为 AHK 管理窗口提供列表交互。」组件，是该组件在软件运行流程中的具体实现。
        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            Process.Start("explorer.exe", AhkManager.directory);
        }



    }
}
