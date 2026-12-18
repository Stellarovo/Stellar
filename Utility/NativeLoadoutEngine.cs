using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;

namespace StellarWatch.Utility
{
    /// <summary>原生配装执行引擎：以 Win32 输入、屏幕采样和 Stopwatch 调度替代脚本运行时。</summary>
    internal sealed class NativeLoadoutEngine : IDisposable
    {
        private const int WhKeyboardLl = 13, WhMouseLl = 14;
        private const int WmKeyDown = 0x0100, WmKeyUp = 0x0101, WmSysKeyDown = 0x0104, WmSysKeyUp = 0x0105;
        private const int WmLeftButtonDown = 0x0201, WmRightButtonDown = 0x0204, WmMiddleButtonDown = 0x0207, WmMouseWheel = 0x020A, WmXButtonDown = 0x020B, WmMouseHWheel = 0x020E;
        private const uint InputMouse = 0, InputKeyboard = 1;
        private const uint MouseLeftDown = 0x0002, MouseLeftUp = 0x0004;
        private Dictionary<int, (int X, int Y)> _coordinates;
        private readonly LowLevelKeyboardProc _hookProc;
        private readonly LowLevelMouseProc _mouseHookProc;
        private IntPtr _hook;
        private IntPtr _mouseHook;
        private Task? _bridgeTask;
        private Task? _activeSwapTask;
        private readonly object _swapTaskGate = new();
        private readonly object _pressedKeysGate = new();
        private readonly HashSet<int> _pressedKeys = new();
        private CancellationTokenSource? _cts;
        private HwndSource? _bridgeWindow;
        private uint _noSwapMessage;
        private string _bridgeDirectory = App.ExeDirectory;
        private LoadoutSwitcherSettings _settings;
        private volatile bool _paused;
        private long _lastTrigger;
        private long _swapDeadline;
        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        public bool IsRunning => _cts != null;
        public bool IsPaused => _paused;
        /// <summary>当前是否正在执行一次配装切换。</summary>
        public bool IsBusy => Volatile.Read(ref _swapBusy) != 0;
        /// <summary>Stopwatch Bridge 后台轮询是否仍在运行。</summary>
        public bool IsBridgePolling => _bridgeTask != null && !_bridgeTask.IsCompleted;
        public double RemainingSeconds => Math.Max(0, Interlocked.Read(ref _swapDeadline) - Clock.ElapsedMilliseconds) / 1000d;
        /// <summary>键盘钩子是否已成功安装。</summary>
        public bool IsKeyboardHookInstalled => _hook != IntPtr.Zero;
        public bool IsMouseHookInstalled => _mouseHook != IntPtr.Zero;

        public NativeLoadoutEngine(LoadoutSwitcherSettings settings, Dictionary<int, (int X, int Y)> coordinates)
        {
            _settings = settings;
            _coordinates = coordinates;
            _hookProc = KeyboardHook;
            _mouseHookProc = MouseHook;
        }

        public void Start()
        {
            if (IsRunning) return;
            lock (_pressedKeysGate) _pressedKeys.Clear();
            _cts = new CancellationTokenSource();
            try
            {
                LoadoutSwitcherService.RefreshDestinyBindings();
                _bridgeDirectory = LoadoutSwitcherService.BridgeDirectory;
                InitializeBridgeFiles();
                InvokeOnUiThread(StartWindowMessageBridge);
                _hook = SetWindowsHookEx(WhKeyboardLl, _hookProc, GetModuleHandle(null), 0);
                if (_hook == IntPtr.Zero)
                    throw new InvalidOperationException("无法安装全局键盘钩子。");
                _mouseHook = SetWindowsHookEx(WhMouseLl, _mouseHookProc, GetModuleHandle(null), 0);
                if (_mouseHook == IntPtr.Zero)
                    throw new InvalidOperationException("无法安装全局鼠标钩子。");
                _bridgeTask = PollStopwatchBridgeAsync(_cts.Token);
            }
            catch
            {
                InvokeOnUiThread(StopWindowMessageBridge);
                if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
                if (_mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
                _cts.Dispose(); _cts = null;
                throw;
            }
        }

        public void Stop()
        {
            _cts?.Cancel();
            Task? activeSwap;
            lock (_swapTaskGate) activeSwap = _activeSwapTask;
            try { activeSwap?.Wait(2000); } catch { }
            try { _bridgeTask?.Wait(500); } catch { }
            _activeSwapTask = null;
            _bridgeTask = null;
            InvokeOnUiThread(StopWindowMessageBridge);
            _cts?.Dispose(); _cts = null;
            if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
            if (_mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
            lock (_pressedKeysGate) _pressedKeys.Clear();
            ReleaseInputs();
        }

        public void SetPaused(bool value) => _paused = value;
        public void UpdateSettings(LoadoutSwitcherSettings value) => _settings = value;
        public void UpdateCoordinates(Dictionary<int, (int X, int Y)> value) => _coordinates = new Dictionary<int, (int X, int Y)>(value);

        private IntPtr KeyboardHook(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0)
            {
                var messageCode = message.ToInt32();
                var key = Marshal.ReadInt32(data);
                if (messageCode == WmKeyDown || messageCode == WmSysKeyDown)
                {
                    lock (_pressedKeysGate) _pressedKeys.Add(key);
                    ProcessHotkey(key);
                }
                else if (messageCode == WmKeyUp || messageCode == WmSysKeyUp)
                {
                    lock (_pressedKeysGate) _pressedKeys.Remove(key);
                }
            }
            return CallNextHookEx(_hook, code, message, data);
        }

        private IntPtr MouseHook(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0)
            {
                var messageCode = message.ToInt32();
                var key = messageCode switch
                {
                    WmLeftButtonDown => 0x01,
                    WmRightButtonDown => 0x02,
                    WmMiddleButtonDown => 0x04,
                    WmXButtonDown => (int)((Marshal.PtrToStructure<MouseHookStruct>(data).MouseData >> 16) == 1 ? 0x05 : 0x06),
                    WmMouseWheel => (short)(Marshal.PtrToStructure<MouseHookStruct>(data).MouseData >> 16) >= 0 ? 0x10001 : 0x10002,
                    WmMouseHWheel => (short)(Marshal.PtrToStructure<MouseHookStruct>(data).MouseData >> 16) >= 0 ? 0x10004 : 0x10003,
                    _ => 0
                };
                if (key != 0) ProcessHotkey(key);
            }
            return CallNextHookEx(_mouseHook, code, message, data);
        }

        /// <summary>统一处理键盘与鼠标热键，防止两套 Hook 的触发逻辑出现差异。</summary>
        private void ProcessHotkey(int key)
        {
            if (_paused || !IsDestinyForeground()) return;
            var now = Environment.TickCount64;
            if (now - Interlocked.Read(ref _lastTrigger) <= 350) return;

            var mode = MatchMode(key);
            if (!mode.HasValue) return;
            Interlocked.Exchange(ref _lastTrigger, now);
            StartSwap(mode.Value, _cts?.Token ?? CancellationToken.None);
        }

        /// <summary>把游戏输入执行放到线程池，避免异步切换任务占用 WPF UI 消息线程。</summary>
        private void StartSwap(SwapMode mode, CancellationToken token)
        {
            lock (_swapTaskGate)
            {
                if (token.IsCancellationRequested || _paused || (_activeSwapTask?.IsCompleted == false) || Volatile.Read(ref _swapBusy) != 0)
                    return;
                _activeSwapTask = Task.Run(() => ExecuteAsync(mode, token), token);
            }
        }

        private enum SwapMode { Ul3074, Ul27K, Both, NoPort }
        private SwapMode? MatchMode(int vk)
        {
            // 不使用“第一个匹配就执行”的隐式优先级；若配置冲突，明确拒绝执行并记录原因。
            var matches = new List<(SwapMode Mode, string Label, string Binding)>();
            if (Matches(_settings.Hotkey3074Ul, vk)) matches.Add((SwapMode.Ul3074, "3074 UL", _settings.Hotkey3074Ul));
            if (Matches(_settings.Hotkey27kUl, vk)) matches.Add((SwapMode.Ul27K, "27K UL", _settings.Hotkey27kUl));
            if (Matches(_settings.HotkeyBoth, vk)) matches.Add((SwapMode.Both, "双 UL", _settings.HotkeyBoth));
            if (Matches(_settings.HotkeyNoPort, vk)) matches.Add((SwapMode.NoPort, "无 Port", _settings.HotkeyNoPort));
            if (matches.Count > 1)
            {
                LoadoutSwitcherService.RecordHotkeyConflict(matches[0].Label, matches[1].Label, matches[0].Binding, vk);
                return null;
            }
            if (matches.Count == 0) return null;

            var match = matches[0];
            LoadoutSwitcherService.RecordHotkeyMatch(match.Label, match.Binding, vk);
            return match.Mode;
        }

        private bool Matches(string binding, int vk)
        {
            if (string.IsNullOrWhiteSpace(binding) || binding.Equals("None", StringComparison.OrdinalIgnoreCase)) return false;
            // 同时兼容面板生成的 ^a/+a/!a/#a 语法和 Ctrl+A 形式。
            var ctrlRequired = binding.Contains('^') || binding.Contains("Ctrl", StringComparison.OrdinalIgnoreCase);
            var altRequired = binding.Contains('!') || binding.Contains("Alt", StringComparison.OrdinalIgnoreCase);
            var shiftRequired = binding.Contains('+') || binding.Contains("Shift", StringComparison.OrdinalIgnoreCase);
            var winRequired = binding.Contains('#') || binding.Contains("Win", StringComparison.OrdinalIgnoreCase);
            var mainText = binding.Replace("Ctrl", "", StringComparison.OrdinalIgnoreCase).Replace("Alt", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Shift", "", StringComparison.OrdinalIgnoreCase).Replace("Win", "", StringComparison.OrdinalIgnoreCase)
                .Replace("^", "").Replace("!", "").Replace("+", "").Replace("#", "").Trim();
            if (!TryVk(mainText, out var main) || main != vk) return false;
            bool IsDown(params int[] keys)
            {
                lock (_pressedKeysGate) return keys.Any(_pressedKeys.Contains);
            }
            var ctrl = IsDown(0x11, 0xA2, 0xA3);
            var alt = IsDown(0x12, 0xA4, 0xA5);
            var shift = IsDown(0x10, 0xA0, 0xA1);
            var win = IsDown(0x5B, 0x5C);
            return ctrl == ctrlRequired && alt == altRequired && shift == shiftRequired && win == winRequired;
        }

        private static string GetModeLabel(SwapMode mode) => mode switch
        {
            SwapMode.Ul3074 => "3074 UL",
            SwapMode.Ul27K => "27K UL",
            SwapMode.Both => "双 UL",
            _ => "无 Port"
        };

        private async Task ExecuteAsync(SwapMode mode, CancellationToken token)
        {
            // 与原 Swaps() 一样，同一时刻只允许一轮配装切换。
            if (Interlocked.Exchange(ref _swapBusy, 1) != 0) return;
            var preset = _settings.CurrentPreset;
            var enabled = Enumerable.Range(1, 20).Where(i => preset.Loadouts != null && preset.Loadouts.Length >= i && preset.Loadouts[i - 1]).ToArray();
            if (enabled.Length == 0) { Logger.Warning("配装切换已取消：请至少启用一个配装格。"); Interlocked.Exchange(ref _swapBusy, 0); return; }
            var finalSlot = mode switch { SwapMode.Ul3074 => preset.DamageLoadout3074, SwapMode.Ul27K => preset.DamageLoadout27k, SwapMode.Both => preset.DamageLoadoutBoth, _ => preset.DamageLoadoutNone };
            if (finalSlot < 1 || finalSlot > 20 || !_coordinates.TryGetValue(finalSlot, out var finalPoint) || finalPoint.X <= 0 || finalPoint.Y <= 0)
            { Logger.Warning("配装切换已取消：最终配装格缺少有效坐标。"); Interlocked.Exchange(ref _swapBusy, 0); return; }
            foreach (var slot in enabled)
                if (!_coordinates.TryGetValue(slot, out var p) || p.X <= 0 || p.Y <= 0) { Logger.Warning($"配装切换已取消：第 {slot} 格坐标未设置。"); Interlocked.Exchange(ref _swapBusy, 0); return; }

            var started = Clock.ElapsedMilliseconds;
            var is3074 = mode is SwapMode.Ul3074 or SwapMode.Both;
            var is27k = mode is SwapMode.Ul27K or SwapMode.Both;
            var useDl = preset.Use3074Dl && (is3074 || is27k);
            var dlPressed = false;
            var dlReleased = false;
            var twentySevenDone = false;
            var debugClicks = 0;
            var bufferingNeedsRestore = false;
            try
            {
                if (_paused) { ReleaseInputs(); return; }
                // 原脚本按键阶段顺序：3074 UL -> 3074 DL -> 27K UL。每条输入均由选中的模式显式控制。
                if (mode is SwapMode.Ul3074 or SwapMode.Both)
                {
                    Logger.Info($"模式 {GetModeLabel(mode)}：发送 3074 UL 游戏绑定 [{_settings.Bind3074Ul}]。");
                    SendBinding(_settings.Bind3074Ul);
                    await PreciseDelayAsync(10, token);
                }
                if (_paused) { ReleaseInputs(); return; }
                if (useDl)
                {
                    Logger.Info($"模式 {GetModeLabel(mode)}：发送 3074 DL 游戏绑定 [{_settings.Bind3074Dl}]。");
                    SendBinding(_settings.Bind3074Dl);
                    dlPressed = true;
                }
                if (mode is SwapMode.Ul27K or SwapMode.Both)
                {
                    Logger.Info($"模式 {GetModeLabel(mode)}：发送 27K UL 游戏绑定 [{_settings.Bind27kUl}]。");
                    SendBinding(_settings.Bind27kUl);
                }

                // 原脚本先检测背包/加载界面像素；检测失败时仍执行 500ms 超时路径。
                var bufferingManaged = preset.AutoDisableBuffering && is3074 && LoadoutSwitcherService.DestinyConfigFile != null;
                var invLeave = false;
                for (var i = 0; i < 10; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var a = ReadPixel(InventoryPixel1()); var b = ReadPixel(InventoryPixel2()); var c = ReadPixel(LoadoutStatePixel());
                    if (!LooksLikeInventory(a) && !LooksLikeInventory(b) && !LooksLikeInventory(c)) { invLeave = true; break; }
                }
                if (invLeave)
                {
                    TapKey(0x70); await PreciseDelayAsync(10, token);
                    if (_paused) { ReleaseInputs(); return; }
                    if (bufferingManaged)
                    {
                        DestinyConfigIntegration.SetBuffering(true, LoadoutSwitcherService.DestinyConfigFile);
                        bufferingNeedsRestore = true;
                    }
                    if (_paused) { ReleaseInputs(); return; }
                    for (var i = 0; i < 40; i++)
                    {
                        SetCursorPos(ScaleX(5), Math.Max(1, System.Windows.Forms.Screen.PrimaryScreen!.Bounds.Height / 2));
                        SendKey(0x25, true); SendKey(0x25, false);
                        if (i == 0)
                        {
                            // 启动绑定紧跟第一次方向左；后续界面检测重试不重复发送。
                            await SendInitialBindingsAsync();
                            if (_paused) { ReleaseInputs(); return; }
                        }
                        ClickLeft();
                        await PreciseDelayAsync(1, token);
                        if (IsPanelReady()) break;
                    }
                }
                else
                {
                    if (bufferingManaged)
                    {
                        DestinyConfigIntegration.SetBuffering(true, LoadoutSwitcherService.DestinyConfigFile);
                        bufferingNeedsRestore = true;
                    }
                    SendKey(0x25, true); SendKey(0x25, false);
                    SetCursorPos(50, System.Windows.Forms.Screen.PrimaryScreen!.Bounds.Height / 2);
                    await Task.Delay(0, token);
                    if (_paused) { ReleaseInputs(); return; }
                }

                var waitStart = Clock.ElapsedMilliseconds;
                while (!IsPanelReady() && Clock.ElapsedMilliseconds - waitStart < 30)
                    await PreciseDelayAsync(1, token);

                var start = Clock.ElapsedMilliseconds;
                var stage27kEnd = 0L;
                var swapTime = mode == SwapMode.NoPort ? preset.SwapTimeNone : (is27k ? Math.Max(preset.SwapTimeOverall, preset.SwapTime27k) : preset.SwapTimeOverall);
                var time74 = start + Math.Max(0, swapTime);
                Interlocked.Exchange(ref _swapDeadline, time74);
                var time27 = start + Math.Max(0, preset.SwapTime27k);
                var time74Fix = time74;
                var delayBetween = Math.Max(0, preset.DelayBetweenLoadouts);
                var dontSaveDebug = mode == SwapMode.NoPort || (is27k && preset.SwapTimeOverall < preset.SwapTime27k);
                if (dontSaveDebug)
                    time74Fix = start + swapTime - 30L * enabled.Length * 5;
                else if (delayBetween <= 37 || preset.EnhancedLoadoutTime)
                    time74Fix = start + swapTime - 37L * enabled.Length * 3;
                else if (delayBetween <= 50)
                    time74Fix = start + swapTime - (long)(delayBetween * enabled.Length * 2);
                else if (delayBetween <= 80)
                    time74Fix = start + swapTime - (long)(delayBetween * enabled.Length * 1.5);
                else
                    time74Fix = start + swapTime - (long)(delayBetween * enabled.Length);
                if (enabled.Length <= 2) time74Fix = time74;

                var halfPoint = enabled.Length / 2d;
                var damagePosition = enabled.Count(x => x < finalSlot);
                var direction = damagePosition < halfPoint ? 1 : -1;
                SendKey(0x25, true); SendKey(0x25, false);
                var column = 0;
                var enhancedSkips = false;
                var debugDone = preset.DebugDone;
                var debugTotal = preset.DebugCountTotal;
                var extended = false;

                while (Clock.ElapsedMilliseconds < time74)
                {
                    token.ThrowIfCancellationRequested();
                    if (_paused) { ReleaseInputs(); return; }
                    for (var n = 0; n < 20; n++)
                    {
                        var slot = direction == 1 ? n + 1 : 20 - n;
                        if (!preset.Loadouts[slot - 1]) continue;
                        var now = Clock.ElapsedMilliseconds;
                        if (now >= time74) break;
                        var point = _coordinates[slot];
                        var slotColumn = (slot - 1) % 4 + 1;
                        var useColumnGrouping = preset.EnhancedLoadoutTime || IsGreenResolution();
                        var useEnhancedPixelDetection = preset.EnhancedLoadoutTime && IsGreenResolution();
                        if (useColumnGrouping)
                        {
                            if (column == slotColumn)
                            {
                                enhancedSkips = true;
                                await PreciseDelayAsync(delayBetween / 2d, token);
                            }
                            else column = slotColumn;
                        }
                        if (point.X == finalPoint.X && point.Y == finalPoint.Y && Clock.ElapsedMilliseconds >= time74Fix) continue;
                        SetCursorPos(point.X, point.Y);
                        if (useEnhancedPixelDetection && !enhancedSkips)
                        {
                            var testX = GetEnhancedColumnX(slotColumn);
                            for (var attempt = 0; attempt < 4; attempt++)
                            {
                                token.ThrowIfCancellationRequested();
                                if (IsBrightTestPixel(ReadPixel(new Point(testX, ScalePixelY(740)))) ||
                                    IsBrightTestPixel(ReadPixel(new Point(testX, ScalePixelY(350)))) ||
                                    IsBrightTestPixel(ReadPixel(new Point(testX, ScalePixelY(430)))) ||
                                    IsBrightTestPixel(ReadPixel(new Point(testX, ScalePixelY(470))))) { break; }
                            }
                            // 与 AHK 一样最多检测四次，超时后仍点击，避免卡死在等待循环。
                            ClickLeft(); debugClicks++; enhancedSkips = false;
                        }
                        else
                        {
                            await PreciseDelayAsync(delayBetween / 2d, token);
                            ClickLeft(); debugClicks++;
                            enhancedSkips = false;
                        }
                        if (!preset.EnhancedLoadoutTime || !IsGreenResolution())
                            await PreciseDelayAsync(delayBetween / 2d, token);
                    }
                    if (is27k && !twentySevenDone && Clock.ElapsedMilliseconds >= time27 && time27 < time74)
                    {
                        Logger.Info($"模式 {GetModeLabel(mode)}：进入 27K UL 阶段，发送游戏绑定 [{_settings.Bind27kUl}]。");
                        SendBinding(_settings.Bind27kUl); twentySevenDone = true; stage27kEnd = Clock.ElapsedMilliseconds;
                        if (!is3074 && useDl && dlPressed) { SendBinding(_settings.Bind3074Dl); dlReleased = true; dlPressed = false; }
                    }
                    if (!extended && !dontSaveDebug && Clock.ElapsedMilliseconds >= time74 - swapTime * 0.1 && debugDone >= 5 && debugTotal > 0)
                    {
                        if (debugClicks <= debugTotal / debugDone * 0.9)
                        {
                            time74 += (long)(swapTime * 0.2); time74Fix += (long)(swapTime * 0.2); extended = true;
                            Interlocked.Exchange(ref _swapDeadline, time74);
                            preset.DebugDone++; preset.DebugCountTotal += debugClicks * 1.09;
                        }
                    }
                }
                // 最终配装确认点击的延时序列与脚本保持一致。
                SetCursorPos(finalPoint.X, finalPoint.Y);
                foreach (var wait in new[] { 50, 50, 50, 10, 1, 1, 1, 1, 1 })
                { await PreciseDelayAsync(wait, token); ClickLeft(); }
                if (preset.F1AfterSwaps) TapKey(0x70);
                if (preset.UntickDelay > 0) await PreciseDelayAsync(preset.UntickDelay, token);
                if (is27k && !twentySevenDone)
                {
                    Logger.Info($"模式 {GetModeLabel(mode)}：补发 27K UL 游戏绑定 [{_settings.Bind27kUl}]。");
                    SendBinding(_settings.Bind27kUl);
                }
                if (is3074)
                {
                    Logger.Info($"模式 {GetModeLabel(mode)}：结束阶段释放 3074 UL 游戏绑定 [{_settings.Bind3074Ul}]。");
                    SendBinding(_settings.Bind3074Ul);
                    await PreciseDelayAsync(10, token);
                }
                if (useDl && !dlReleased && dlPressed) SendBinding(_settings.Bind3074Dl);
                if (bufferingManaged)
                {
                    SendMouseButton(false);
                    DestinyConfigIntegration.SetBuffering(false, LoadoutSwitcherService.DestinyConfigFile);
                    bufferingNeedsRestore = false;
                }

                var completedAt = Clock.ElapsedMilliseconds;
                Interlocked.Exchange(ref _swapDeadline, 0);
                // 原脚本 TrueStart 在 Swaps() 开始处记录，阶段耗时也从该时刻起算。
                var elapsed3074 = is3074 ? completedAt - started : 0;
                var elapsed27k = is27k ? (stage27kEnd > 0 ? stage27kEnd : completedAt) - started : 0;
                LoadoutSwitcherService.RecordNativeSwap(mode.ToString(), enabled, completedAt - started, elapsed3074, elapsed27k);
                if (!dontSaveDebug && !extended)
                {
                    preset.DebugDone++;
                    preset.DebugCountTotal += debugClicks;
                    LoadoutSwitcherService.Save(_settings);
                }
                Logger.Info($"配装切换完成：模式={mode}，格数={enabled.Length}，执行点击={debugClicks}，耗时={Clock.ElapsedMilliseconds - started}ms");
            }
            catch (OperationCanceledException) { Logger.Warning("配装切换已取消"); ReleaseInputs(); }
            catch (Exception ex) { Logger.Error(ex, "原生配装切换执行失败"); ReleaseInputs(); }
            finally
            {
                // 即使切换中断，也尽力恢复原脚本要求的 Buffering 开启状态。
                if (bufferingNeedsRestore)
                    DestinyConfigIntegration.SetBuffering(false, LoadoutSwitcherService.DestinyConfigFile);
                Interlocked.Exchange(ref _swapDeadline, 0);
                Interlocked.Exchange(ref _swapBusy, 0);
            }
        }

        private int _swapBusy;

        // QueryPerformanceCounter 对应的忙等精确延时，保留原脚本 PreciseSleep 的亚毫秒调度能力。
        private static async Task PreciseDelayAsync(double milliseconds, CancellationToken token)
        {
            if (milliseconds <= 0) return;
            // 先启动总计时，再用 Task.Delay 粗等，最后忙等补足剩余时间，避免把延迟重复计算两次。
            var sw = Stopwatch.StartNew();
            if (milliseconds >= 3)
                await Task.Delay(Math.Max(1, (int)Math.Floor(milliseconds) - 2), token);
            while (sw.Elapsed.TotalMilliseconds < milliseconds)
            {
                token.ThrowIfCancellationRequested();
                Thread.SpinWait(32);
            }
        }

        private static void TapKey(ushort key) { SendKey(key, true); SendKey(key, false); }
        private static void SendMouseButton(bool down) { mouse_event(down ? MouseLeftDown : MouseLeftUp, 0, 0, 0, UIntPtr.Zero); }
        private static bool IsPanelReady()
        {
            var c = ReadPixel(LoadoutStatePixel());
            return IsBrightEdge(c);
        }
        private static bool IsBrightEdge(System.Drawing.Color c) => c.R >= 0xD0 && c.G >= 0xD0 && c.B >= 0xD0;
        // 原脚本的 F.F.F. 模式表示 RGB 三通道的高位十六进制均为 F。
        private static bool IsBrightTestPixel(System.Drawing.Color c) => c.R >= 0xF0 && c.G >= 0xF0 && c.B >= 0xF0;
        private static bool LooksLikeInventory(System.Drawing.Color c) => IsBrightEdge(c);
        private static System.Drawing.Color ReadPixel(Point p)
        {
            using var bmp = new System.Drawing.Bitmap(1, 1);
            using var g = System.Drawing.Graphics.FromImage(bmp);
            g.CopyFromScreen((int)p.X, (int)p.Y, 0, 0, new System.Drawing.Size(1, 1));
            return bmp.GetPixel(0, 0);
        }
        private static Point LoadoutStatePixel()
        {
            var bounds = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            // 2560×1440 的原脚本使用手工取整坐标 102,139，而非简单四舍五入后的 103,139。
            if (bounds.Width == 2560 && bounds.Height == 1440) return new Point(102, 139);
            return PixelPoint(77, 104);
        }
        private static Point InventoryPixel1() => PixelPoint(960, 1035);
        private static Point InventoryPixel2()
        {
            var bounds = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            if (bounds.Width == 2560 && bounds.Height == 1440) return new Point(1280, 1351);
            return PixelPoint(960, 1014);
        }
        // 原脚本的 1280×768 分支使用未缩放的像素采样点；其他分辨率按比例和横向留边缩放。
        private static Point PixelPoint(double x, double y)
        {
            var bounds = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            if (bounds.Width == 1280 && bounds.Height == 768) return new Point(x, y);
            return ScaledPixel(x, y);
        }
        private static Point ScaledPixel(double x, double y)
        {
            var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            var scale = b.Height / 1080d;
            var offset = (b.Width - 1920d * scale) / 2d;
            return new Point(x * scale + offset, y * scale + offset);
        }
        // 鼠标光标移动遵循原脚本的 hwMultiplier；增强检测像素点则遵循分辨率分支的实际坐标。
        private static int ScaleX(double x) => (int)Math.Round(ScaledPixel(x, 0).X);
        private static int ScalePixelY(double y) => (int)Math.Round(PixelPoint(0, y).Y);
        private static int GetEnhancedColumnX(int column) => (int)Math.Round(PixelPoint(120 + column * 100, 0).X);
        private static bool IsGreenResolution()
        {
            var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
            return (b.Width == 1920 && b.Height == 1080) || (b.Width == 2560 && b.Height == 1440) || (b.Width == 1280 && b.Height == 768);
        }

        /// <summary>创建 Stopwatch Bridge 文件端点，保持与原脚本一致的文件通信约定。</summary>
        private void InitializeBridgeFiles()
        {
            Directory.CreateDirectory(_bridgeDirectory);
            foreach (var fileName in new[] { "ahk_bridge.cmd", "ahk_bridge.rsp" })
            {
                var path = System.IO.Path.Combine(_bridgeDirectory, fileName);
                if (!System.IO.File.Exists(path)) System.IO.File.WriteAllText(path, string.Empty);
            }
        }

        /// <summary>HwndSource 必须由 WPF STA UI 线程创建和释放；模块快捷键可能来自后台线程。</summary>
        private static void InvokeOnUiThread(Action action)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess()) action();
            else dispatcher.Invoke(action);
        }

        // 注册与原脚本完全相同的跨进程窗口消息名，供 S_re/Stopwatch 低延迟触发 No Port。
        private void StartWindowMessageBridge()
        {
            _noSwapMessage = RegisterWindowMessage("S_re_AhkBridge_NoSwap");
            if (_noSwapMessage == 0) throw new InvalidOperationException("无法注册 Stopwatch Bridge 窗口消息。");
            var parameters = new HwndSourceParameters("S_re_AhkBridge") { Width = 1, Height = 1, WindowStyle = unchecked((int)0x80000000) };
            _bridgeWindow = new HwndSource(parameters);
            SetWindowText(_bridgeWindow.Handle, "S_re_AhkBridge");
            _bridgeWindow.AddHook(BridgeWindowProc);
        }

        private IntPtr BridgeWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if ((uint)msg == _noSwapMessage)
            {
                handled = true;
                var token = _cts?.Token ?? CancellationToken.None;
                var accepted = IsDestinyForeground() && Volatile.Read(ref _swapBusy) == 0;
                if (accepted) StartSwap(SwapMode.NoPort, token);
                // 与原脚本窗口消息协议一致，调用方可读取 NOSWAP OK / NOSWAP SKIP。
                try
                {
                    var response = System.IO.Path.Combine(_bridgeDirectory, "ahk_bridge.rsp");
                    System.IO.File.WriteAllText(response, accepted ? "NOSWAP OK" : "NOSWAP SKIP");
                }
                catch (Exception ex) { Logger.Warning($"写入 Stopwatch Bridge 响应失败：{ex.Message}"); }
                return new IntPtr(1);
            }
            return IntPtr.Zero;
        }

        private void StopWindowMessageBridge()
        {
            if (_bridgeWindow == null) return;
            try { _bridgeWindow.RemoveHook(BridgeWindowProc); _bridgeWindow.Dispose(); } catch { }
            _bridgeWindow = null;
            _noSwapMessage = 0;
        }

        // Stopwatch Bridge 文件协议：读取 ahk_bridge.cmd 并写入 ahk_bridge.rsp；不依赖 AHK。
        private async Task PollStopwatchBridgeAsync(CancellationToken token)
        {
            var baseFolder = _bridgeDirectory;
            var commandFile = System.IO.Path.Combine(baseFolder, "ahk_bridge.cmd");
            var responseFile = System.IO.Path.Combine(baseFolder, "ahk_bridge.rsp");
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (_settings.StopwatchBridgeEnabled && System.IO.File.Exists(commandFile))
                    {
                        var command = (await System.IO.File.ReadAllTextAsync(commandFile, token)).Trim();
                        try { System.IO.File.Delete(commandFile); } catch { }
                        if (command.Equals("PING", StringComparison.OrdinalIgnoreCase))
                            await System.IO.File.WriteAllTextAsync(responseFile, "PONG", token);
                        else if (command.Equals("NOSWAP", StringComparison.OrdinalIgnoreCase) || command.Equals("NOSWAP FORCE", StringComparison.OrdinalIgnoreCase))
                        {
                            var force = command.EndsWith("FORCE", StringComparison.OrdinalIgnoreCase);
                            if (force || _settings.StopwatchBridgeEnabled)
                            {
                                var accepted = IsDestinyForeground() && Volatile.Read(ref _swapBusy) == 0;
                                if (accepted) StartSwap(SwapMode.NoPort, token);
                                await System.IO.File.WriteAllTextAsync(responseFile, accepted ? "NOSWAP OK" : "NOSWAP SKIP", token);
                            }
                        }
                        else if (command.Length > 0)
                            await System.IO.File.WriteAllTextAsync(responseFile, "UNKNOWN " + command, token);
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { Logger.Warning($"Stopwatch Bridge 轮询失败：{ex.Message}"); }
                try { await Task.Delay(Math.Clamp(_settings.StopwatchBridgePollMs, 50, 2000), token); }
                catch (OperationCanceledException) { break; }
            }
        }

        private static void SendBinding(string binding)
        {
            if (string.IsNullOrWhiteSpace(binding)) return;
            var ctrl = binding.Contains('^'); var shift = binding.Contains('+'); var alt = binding.Contains('!'); var win = binding.Contains('#');
            var clean = binding.Replace("^", "").Replace("+", "").Replace("!", "").Replace("#", "").Trim();
            var tokens = System.Text.RegularExpressions.Regex.Matches(clean, "[A-Za-z0-9]+")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToArray();
            var keys = new List<int>();
            foreach (var token in tokens)
            {
                if (TrySendMouseBinding(token)) continue;
                if (IsNamedKey(token) && TryVk(token, out var named)) keys.Add(named);
                else foreach (var ch in token) if (TryVk(ch.ToString(), out var character)) keys.Add(character);
            }
            if (ctrl) SendKey(0x11, true); if (shift) SendKey(0x10, true); if (alt) SendKey(0x12, true); if (win) SendKey(0x5B, true);
            foreach (var key in keys) SendKey((ushort)key, true);
            foreach (var key in keys.AsEnumerable().Reverse()) SendKey((ushort)key, false);
            if (win) SendKey(0x5B, false); if (alt) SendKey(0x12, false); if (shift) SendKey(0x10, false); if (ctrl) SendKey(0x11, false);
        }

        /// <summary>发送原脚本支持的鼠标按键与滚轮绑定。</summary>
        private static bool TrySendMouseBinding(string key)
        {
            const uint LeftDown = 0x0002, LeftUp = 0x0004, RightDown = 0x0008, RightUp = 0x0010;
            const uint MiddleDown = 0x0020, MiddleUp = 0x0040, XDown = 0x0080, XUp = 0x0100, Wheel = 0x0800, HorizontalWheel = 0x1000;
            switch (key.ToUpperInvariant())
            {
                case "LBUTTON": mouse_event(LeftDown, 0, 0, 0, UIntPtr.Zero); mouse_event(LeftUp, 0, 0, 0, UIntPtr.Zero); return true;
                case "RBUTTON": mouse_event(RightDown, 0, 0, 0, UIntPtr.Zero); mouse_event(RightUp, 0, 0, 0, UIntPtr.Zero); return true;
                case "MBUTTON": mouse_event(MiddleDown, 0, 0, 0, UIntPtr.Zero); mouse_event(MiddleUp, 0, 0, 0, UIntPtr.Zero); return true;
                case "XBUTTON1": mouse_event(XDown, 0, 0, 1, UIntPtr.Zero); mouse_event(XUp, 0, 0, 1, UIntPtr.Zero); return true;
                case "XBUTTON2": mouse_event(XDown, 0, 0, 2, UIntPtr.Zero); mouse_event(XUp, 0, 0, 2, UIntPtr.Zero); return true;
                case "WHEELUP": mouse_event(Wheel, 0, 0, 120, UIntPtr.Zero); return true;
                case "WHEELDOWN": mouse_event(Wheel, 0, 0, unchecked((uint)-120), UIntPtr.Zero); return true;
                case "WHEELLEFT": mouse_event(HorizontalWheel, 0, 0, unchecked((uint)-120), UIntPtr.Zero); return true;
                case "WHEELRIGHT": mouse_event(HorizontalWheel, 0, 0, 120, UIntPtr.Zero); return true;
                default: return false;
            }
        }

        private static bool IsNamedKey(string key) => System.Text.RegularExpressions.Regex.IsMatch(key,
            "^(LButton|MButton|RButton|XButton1|XButton2|WheelDown|WheelUp|WheelLeft|WheelRight|CapsLock|Space|Tab|Enter|Return|Backspace|BS|Delete|Del|Insert|Ins|Home|End|PgUp|PgDn|Up|Down|Left|Right|ScrollLock|PrintScreen|Pause|Break|Escape|Esc|NumLock|Numpad\\d|NumpadDot|NumpadEnter|NumpadMult|NumpadDiv|NumpadAdd|NumpadSub|F\\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static bool TryVk(string key, out int vk)
        {
            vk = key.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => 0x11, "ALT" => 0x12, "SHIFT" => 0x10, "SPACE" => 0x20,
                "LBUTTON" => 0x01, "RBUTTON" => 0x02, "MBUTTON" => 0x04, "XBUTTON1" => 0x05, "XBUTTON2" => 0x06,
                "WHEELUP" => 0x10001, "WHEELDOWN" => 0x10002, "WHEELLEFT" => 0x10003, "WHEELRIGHT" => 0x10004,
                "ENTER" or "RETURN" => 0x0D, "TAB" => 0x09, "ESC" or "ESCAPE" => 0x1B, "BACKSPACE" or "BS" => 0x08,
                "UP" => 0x26, "DOWN" => 0x28, "LEFT" => 0x25, "RIGHT" => 0x27,
                "DELETE" or "DEL" => 0x2E, "INSERT" or "INS" => 0x2D, "HOME" => 0x24, "END" => 0x23,
                "PGUP" => 0x21, "PGDN" => 0x22, "SPACEBAR" => 0x20, "CAPSLOCK" => 0x14, "NUMLOCK" => 0x90,
                "SCROLLLOCK" => 0x91, "PRINTSCREEN" => 0x2C, "PAUSE" or "BREAK" => 0x13,
                "NUMPAD0" => 0x60, "NUMPAD1" => 0x61, "NUMPAD2" => 0x62, "NUMPAD3" => 0x63,
                "NUMPAD4" => 0x64, "NUMPAD5" => 0x65, "NUMPAD6" => 0x66, "NUMPAD7" => 0x67,
                "NUMPAD8" => 0x68, "NUMPAD9" => 0x69, "NUMPADDOT" => 0x6E, "NUMPADENTER" => 0x0D,
                "NUMPADMULT" => 0x6A, "NUMPADDIV" => 0x6F, "NUMPADADD" => 0x6B, "NUMPADSUB" => 0x6D,
                "F1" => 0x70, "F2" => 0x71, "F3" => 0x72, "F4" => 0x73, "F5" => 0x74, "F6" => 0x75,
                "F7" => 0x76, "F8" => 0x77, "F9" => 0x78, "F10" => 0x79, "F11" => 0x7A, "F12" => 0x7B,
                "F13" => 0x7C, "F14" => 0x7D, "F15" => 0x7E, "F16" => 0x7F, "F17" => 0x80, "F18" => 0x81,
                "F19" => 0x82, "F20" => 0x83, "F21" => 0x84, "F22" => 0x85, "F23" => 0x86, "F24" => 0x87,
                _ when key.Length == 1 && char.IsLetterOrDigit(key[0]) => char.ToUpperInvariant(key[0]),
                _ when key.StartsWith("VK", StringComparison.OrdinalIgnoreCase) && int.TryParse(key.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out var parsed) => parsed,
                _ => 0
            };
            return vk != 0;
        }
        private static void SendKey(ushort vk, bool down)
        {
            // 方向键、导航键和右侧修饰键需要扩展键标志，否则部分游戏不会正确识别。
            const uint KeyUp = 0x0002, Extended = 0x0001;
            var extended = vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28
                or 0x2D or 0x2E or 0x5B or 0x5C or 0x6F or 0x90 or 0xA3 or 0xA5;
            var flags = (down ? 0u : KeyUp) | (extended ? Extended : 0u);
            keybd_event((byte)vk, 0, flags, UIntPtr.Zero);
        }
        private static void ClickLeft() { mouse_event(MouseLeftDown, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(10); mouse_event(MouseLeftUp, 0, 0, 0, UIntPtr.Zero); }
        private static void ReleaseInputs()
        {
            // 中断时释放鼠标与所有可能由本引擎按下的修饰键，避免游戏内输入卡住。
            mouse_event(MouseLeftUp | 0x0010, 0, 0, 0, UIntPtr.Zero); // 左键抬起 + 右键抬起
            foreach (ushort key in new ushort[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }) SendKey(key, false);
        }
        private static bool IsDestinyForeground() { var h = GetForegroundWindow(); var b = new System.Text.StringBuilder(256); GetWindowText(h, b, b.Capacity); return GetWindowThreadProcessId(h, out var pid) != 0 && ProcessName(pid).Equals("Destiny2", StringComparison.OrdinalIgnoreCase); }
        private static string ProcessName(uint pid) { try { return System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { return ""; } }
        public void Dispose() => Stop();

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MouseHookStruct { public NativePoint Point; public uint MouseData; public uint Flags; public uint Time; public UIntPtr ExtraInfo; }
        [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string? name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetWindowText(IntPtr hwnd, string text);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, System.Text.StringBuilder text, int max);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    }
}
