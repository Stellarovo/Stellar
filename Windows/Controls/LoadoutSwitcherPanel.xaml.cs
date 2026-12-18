using StellarWatch.Interception;
using StellarWatch.Models;
using StellarWatch.Utility;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace StellarWatch.Windows.Controls
{
    /// <summary>配装切换设置面板；由主窗口右侧 AHK 图标下方的独立入口打开。</summary>
    public partial class LoadoutSwitcherPanel : UserControl
    {
        private LoadoutSwitcherSettings _settings;
        private readonly List<StellarWatch.Controls.Checkbox> _loadoutChecks = new();
        private readonly Dictionary<int, (TextBox X, TextBox Y)> _coordinateInputs = new();
        private sealed class HotkeyCaptureState
        {
            public List<Keycode> Keys { get; } = new();
            public bool HasInput { get; set; }
            public bool ClearRequested { get; set; }
        }

        private readonly Dictionary<StellarWatch.Controls.Button, HotkeyCaptureState> _captureSessions = new();
        private readonly DispatcherTimer _coordinateCaptureStartTimer;
        private readonly DispatcherTimer _statusTimer;
        private readonly DispatcherTimer _autoSaveTimer;
        private bool _isLoadingControls;
        private readonly Dictionary<int, (int X, int Y)> _capturedCoordinates = new();
        private bool _captureWasPaused;
        private bool _isCapturingCoordinates;
        private bool _coordinateCaptureListening;
        private bool _coordinateCaptureWasPaused;
        private bool _isShutdown;

        public LoadoutSwitcherPanel()
        {
            InitializeComponent();
            // 延迟挂接鼠标 Hook，避免将点击“开始采集”按钮本身误记为第 1 格坐标。
            _coordinateCaptureStartTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _coordinateCaptureStartTimer.Tick += (_, _) => BeginCoordinateCaptureListening();
            _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _autoSaveTimer.Tick += (_, _) => { _autoSaveTimer.Stop(); SaveAndApplySilently(); };
            _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _statusTimer.Tick += (_, _) => { if (IsVisible) RefreshStatus(); };
            _statusTimer.Start();
            Unloaded += (_, _) => Shutdown();
            _settings = LoadoutSwitcherService.Settings;
            BuildPresetButtons();
            BuildLoadoutChecks();
            BuildCoordinateInputs();
            LoadControlsFromSettings();
            // 文本数值采用防抖自动保存，避免每敲一个字符就重启引擎。
            foreach (var box in new[] { End3074Text, End27kText, EndBothText, EndNoPortText, SwapTimeText, SwapTime27kText, SwapTimeNoneText, DelayText, UntickDelayText, BridgePollText })
                box.TextChanged += SettingText_Changed;
            foreach (var pair in _coordinateInputs.Values)
            {
                pair.X.TextChanged += CoordinateText_Changed;
                pair.Y.TextChanged += CoordinateText_Changed;
            }
        }


        /// <summary>窗口关闭时停止计时器并解除键盘/坐标采集事件，防止后台残留监听。</summary>
        public void Shutdown()
        {
            if (_isShutdown) return;
            _isShutdown = true;
            _coordinateCaptureStartTimer.Stop();
            _statusTimer.Stop();
            _autoSaveTimer.Stop();
            KeyListener.KeysPressed -= OnCoordinateCaptureKeyPressed;
            if (_captureSessions.Count > 0)
                CancelAllCaptures();
            if (_isCapturingCoordinates)
            {
                _isCapturingCoordinates = false;
                _coordinateCaptureListening = false;
                LoadoutSwitcherService.SetCaptureMode(_coordinateCaptureWasPaused);
                InterceptionManager.Modules.ForEach(x => { if (x.IsEnabled) x.HookKeybind(); });
            }
        }

        /// <summary>窗口打开或点击刷新时重新载入配置和状态。</summary>
        public void Refresh()
        {
            _settings = LoadoutSwitcherService.Settings;
            LoadControlsFromSettings();
        }

        private void BuildPresetButtons()
        {
            for (var preset = 1; preset <= 3; preset++)
            {
                var button = new StellarWatch.Controls.Button
                {
                    Text = $"预设 {preset}",
                    Tag = preset,
                    Width = 82,
                    Height = 23,
                    Margin = new Thickness(2, 1, 2, 1),
                    Foreground = (System.Windows.Media.SolidColorBrush)Application.Current.FindResource("TitleColor"),
                    Background = (System.Windows.Media.SolidColorBrush)Application.Current.FindResource("LightBackColor"),
                    CornerRadius = new CornerRadius(6)
                };
                button.Click += Preset_Click;
                PresetButtons.Children.Add(button);
            }
        }

        private void BuildLoadoutChecks()
        {
            for (var i = 1; i <= 20; i++)
            {
                var host = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 1, 1, 1) };
                var check = new StellarWatch.Controls.Checkbox { Width = 14, Height = 14, Tag = i };
                check.Click += LoadoutCheck_Click;
                host.Children.Add(check);
                host.Children.Add(new TextBlock
                {
                    Text = i.ToString(CultureInfo.InvariantCulture),
                    Foreground = (Brush)Application.Current.FindResource("TitleColor"),
                    FontSize = 10,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3, 0, 0, 0)
                });
                LoadoutsGrid.Children.Add(host);
                _loadoutChecks.Add(check);
            }
        }

        private void BuildCoordinateInputs()
        {
            for (var i = 1; i <= 20; i++)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 1, 1, 1) };
                row.Children.Add(new TextBlock
                {
                    Text = $"{i,2}:",
                    Width = 23,
                    Foreground = (Brush)Application.Current.FindResource("TitleColor"),
                    FontSize = 9,
                    VerticalAlignment = VerticalAlignment.Center
                });
                var x = CreateCoordinateBox();
                var y = CreateCoordinateBox();
                row.Children.Add(x);
                row.Children.Add(new TextBlock { Text = ",", Foreground = Brushes.White, FontSize = 9, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(y);
                CoordinatesGrid.Children.Add(row);
                _coordinateInputs[i] = (x, y);
            }
        }

        private static TextBox CreateCoordinateBox() => new TextBox
        {
            Width = 42,
            Height = 18,
            FontSize = 9,
            Padding = new Thickness(2, 0, 2, 0),
            Margin = new Thickness(1, 0, 1, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            ContextMenu = null
        };

        private void LoadControlsFromSettings()
        {
            _isLoadingControls = true;
            var preset = _settings.CurrentPreset;
            for (var i = 0; i < 20; i++) _loadoutChecks[i].SetState(preset.Loadouts[i]);
            LoadoutCountText.Text = $"{preset.Loadouts.Count(x => x)}/20";

            // 终点配装使用数字输入框，沿用窗口现有 TextBox 深色主题样式。
            End3074Text.Text = preset.DamageLoadout3074.ToString(CultureInfo.InvariantCulture);
            End27kText.Text = preset.DamageLoadout27k.ToString(CultureInfo.InvariantCulture);
            EndBothText.Text = preset.DamageLoadoutBoth.ToString(CultureInfo.InvariantCulture);
            EndNoPortText.Text = preset.DamageLoadoutNone.ToString(CultureInfo.InvariantCulture);

            SwapTimeText.Text = preset.SwapTimeOverall.ToString(CultureInfo.InvariantCulture);
            SwapTime27kText.Text = preset.SwapTime27k.ToString(CultureInfo.InvariantCulture);
            SwapTimeNoneText.Text = preset.SwapTimeNone.ToString(CultureInfo.InvariantCulture);
            DelayText.Text = preset.DelayBetweenLoadouts.ToString(CultureInfo.InvariantCulture);
            UntickDelayText.Text = preset.UntickDelay.ToString(CultureInfo.InvariantCulture);
            BridgePollText.Text = _settings.StopwatchBridgePollMs.ToString(CultureInfo.InvariantCulture);

            F1AfterCB.SetState(preset.F1AfterSwaps);
            ShowTimerCB.SetState(preset.ShowSwapTimer);
            AutoBufferCB.SetState(preset.AutoDisableBuffering);
            Use3074DlCB.SetState(preset.Use3074Dl);
            EnhancedDelayCB.SetState(preset.EnhancedLoadoutTime);
            BridgeEnabledCB.SetState(_settings.StopwatchBridgeEnabled);

            SetHotkeyText(Hotkey3074Button, _settings.Hotkey3074Ul);
            SetHotkeyText(Hotkey27kButton, _settings.Hotkey27kUl);
            SetHotkeyText(HotkeyBothButton, _settings.HotkeyBoth);
            SetHotkeyText(HotkeyNoPortButton, _settings.HotkeyNoPort);
            SetGameBindText(Bind3074UlButton, _settings.Bind3074Ul);
            SetGameBindText(Bind3074DlButton, _settings.Bind3074Dl);
            SetGameBindText(Bind27kUlButton, _settings.Bind27kUl);

            var coordinates = LoadoutSwitcherService.LoadCoordinates();
            foreach (var item in _coordinateInputs)
            {
                item.Value.X.Text = coordinates[item.Key].X.ToString(CultureInfo.InvariantCulture);
                item.Value.Y.Text = coordinates[item.Key].Y.ToString(CultureInfo.InvariantCulture);
            }

            HighlightPresetButtons();
            RefreshStatus();
            _isLoadingControls = false;
        }

        private void RefreshStatus()
        {
            var running = LoadoutSwitcherService.IsRunning();
            StatusText.Text = LoadoutSwitcherService.EngineStatus;
            StatusText.Foreground = (Brush)Application.Current.FindResource(running ? "AccentColor" : "TitleColor");
            HookStatusText.Text = $"键盘：{(LoadoutSwitcherService.IsKeyboardHookInstalled ? "已安装" : "未安装")} · 鼠标：{(LoadoutSwitcherService.IsMouseHookInstalled ? "已安装" : "未安装")}";
            SwitchStatusText.Text = LoadoutSwitcherService.IsSwitching ? "执行状态：切换中" : "执行状态：空闲";
            BridgeStatusText.Text = !running ? "Bridge：未运行" : !LoadoutSwitcherService.IsBridgeEnabled
                ? "Bridge：已关闭" : LoadoutSwitcherService.IsBridgePolling ? "Bridge：轮询中" : "Bridge：未运行";
            PauseStatusText.Text = !running ? "输入监听：停止" : LoadoutSwitcherService.IsPaused ? "输入监听：已暂停" : "输入监听：监听中";
            LastTriggerText.Text = $"最近触发：{LoadoutSwitcherService.LastTriggerDescription}";
            var binds = LoadoutSwitcherService.Settings;
            static string ShowBind(string value) => string.IsNullOrWhiteSpace(value) ? "未设置" : FormatHotkeyDisplay(value);
            InputBindingSummaryText.Text = $"游戏键位：3074 UL [{ShowBind(binds.Bind3074Ul)}] · 3074 DL [{ShowBind(binds.Bind3074Dl)}] · 27K UL [{ShowBind(binds.Bind27kUl)}]";
            StatisticsText.Text = LoadoutSwitcherService.GetStatisticsSummary();
            DetailedStatisticsText.Text = LoadoutSwitcherService.GetStatisticsDetails();

            // 原生输入使用物理屏幕像素；WPF 的 PrimaryScreenWidth 会受 DPI 缩放影响。
            var screenBounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds;
            var width = screenBounds?.Width ?? (int)SystemParameters.PrimaryScreenWidth;
            var height = screenBounds?.Height ?? (int)SystemParameters.PrimaryScreenHeight;
            var knownResolution = (width == 1920 && height == 1080) || (width == 2560 && height == 1440) || (width == 1280 && height == 768);
            StartCoordinateCaptureButton.IsEnabled = !knownResolution;
            // 增强延迟检测允许用户在所有分辨率下手动开关；底层像素检测仍由引擎按支持的分辨率决定是否执行。
            EnhancedDelayCB.IsEnabled = true;
            EnhancedDelayCB.ToolTip = "可在所有分辨率下开启；增强像素检测仅在 1920×1080、2560×1440、1280×768 下执行。";
            if (knownResolution)
                CoordinateHint.Text = $"当前分辨率 {width}×{height} 有内置坐标，无需采集；自定义坐标文件仅用于其他分辨率。";
            else if (!System.IO.File.Exists(LoadoutSwitcherService.CoordinatesFile))
                CoordinateHint.Text = $"当前分辨率 {width}×{height} 没有内置坐标。点击采集后切回游戏，按 1→20 的顺序逐个点击配装格中心。";
            else
                CoordinateHint.Text = $"当前分辨率 {width}×{height} 将使用自定义坐标。可重新点击采集，按 1→20 的顺序逐个点击配装格中心。";
        }

        private void HighlightPresetButtons()
        {
            foreach (var element in PresetButtons.Children)
            {
                if (element is StellarWatch.Controls.Button button && button.Tag is int preset)
                {
                    button.Background = (System.Windows.Media.SolidColorBrush)Application.Current.FindResource(
                        preset == _settings.ActivePreset ? "AccentColor" : "LightBackColor");
                    button.Foreground = preset == _settings.ActivePreset
                        ? System.Windows.Media.Brushes.Black
                        : (System.Windows.Media.SolidColorBrush)Application.Current.FindResource("TitleColor");
                }
            }
        }

        private static void SetHotkeyText(StellarWatch.Controls.Button button, string? value)
        {
            button.Text = string.IsNullOrWhiteSpace(value) || value == "None" ? "未设置" : FormatHotkeyDisplay(value);
        }

        private static void SetGameBindText(StellarWatch.Controls.Button button, string? value)
        {
            button.Text = string.IsNullOrWhiteSpace(value) || value == "None" || value == "ERROR" ? "自动检测" : FormatHotkeyDisplay(value);
        }

        /// <summary>把引擎保存的 AHK 风格修饰符转换成与主界面一致的可读按键标签。</summary>
        private static string FormatHotkeyDisplay(string value)
        {
            var modifiers = new List<string>();
            if (value.Contains('^')) modifiers.Add("Ctrl");
            if (value.Contains('+')) modifiers.Add("Shift");
            if (value.Contains('!')) modifiers.Add("Alt");
            if (value.Contains('#')) modifiers.Add("Win");
            var key = value.Replace("^", "").Replace("+", "").Replace("!", "").Replace("#", "").Trim();
            key = key.ToUpperInvariant() switch
            {
                "LBUTTON" => "鼠标左键", "RBUTTON" => "鼠标右键", "MBUTTON" => "鼠标中键",
                "XBUTTON1" => "鼠标侧键 1", "XBUTTON2" => "鼠标侧键 2",
                "ESC" => "Esc", "RETURN" => "Enter", "PGUP" => "Page Up", "PGDN" => "Page Down",
                _ when key.StartsWith("VK", StringComparison.OrdinalIgnoreCase) => "VK " + key[2..].ToUpperInvariant(),
                _ => key.ToUpperInvariant()
            };
            if (key.Length > 0) modifiers.Add(key);
            return modifiers.Count == 0 ? "未设置" : string.Join(" + ", modifiers);
        }

        private void Preset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not StellarWatch.Controls.Button button || button.Tag is not int presetIndex) return;
            if (!TryCollectCurrentPreset(showMessage: true, requireLoadout: false)) return;
            SaveAndApplySilently();
            _settings.ActivePreset = presetIndex;
            LoadControlsFromSettings();
            SaveAndApplySilently();
        }

        private void LoadoutCheck_Click(object sender, RoutedEventArgs e)
        {
            LoadoutCountText.Text = $"{_loadoutChecks.Count(x => x.Checked)}/20";
            QueueAutoSave();
        }

        private void OptionCheckbox_Click(object sender, RoutedEventArgs e)
        {
            // 自定义 Checkbox 点击后已经自行切换 Checked 状态，自动保存并应用。
            QueueAutoSave();
        }

        // 所有设置统一走自动保存；输入框停止编辑 500ms 后才保存并重载引擎。
        private void SettingText_Changed(object sender, TextChangedEventArgs e) => QueueAutoSave();

        private void CoordinateText_Changed(object sender, TextChangedEventArgs e)
        {
            if (!_isLoadingControls) QueueAutoSave();
        }

        private void QueueAutoSave()
        {
            if (_isLoadingControls || _isShutdown) return;
            _autoSaveTimer.Stop();
            _autoSaveTimer.Start();
        }

        private void SaveAndApplySilently()
        {
            if (_isLoadingControls || _isShutdown) return;
            try
            {
                if (!TryCollectCurrentPreset(showMessage: false)) return;
                LoadoutSwitcherService.Save(_settings);
                // 自定义分辨率坐标也随输入自动保存；空值/无效值不会覆盖上次有效坐标。
                if (!IsBuiltInResolution())
                {
                    var coordinates = new Dictionary<int, (int X, int Y)>();
                    foreach (var item in _coordinateInputs)
                    {
                        if (!int.TryParse(item.Value.X.Text, out var x) || !int.TryParse(item.Value.Y.Text, out var y) || x <= 0 || y <= 0)
                        {
                            LoadoutSwitcherService.ApplySettings(_settings);
                            return;
                        }
                        coordinates[item.Key] = (x, y);
                    }
                    LoadoutSwitcherService.SaveCoordinates(coordinates);
                    LoadoutSwitcherService.ApplySettings(_settings, coordinates);
                }
                else
                {
                    LoadoutSwitcherService.ApplySettings(_settings);
                }
                RefreshStatus();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "自动保存配装切换配置失败");
                StatusText.Text = "自动保存失败";
                StatusText.ToolTip = ex.Message;
            }
        }

        private bool IsBuiltInResolution()
        {
            var bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds;
            var width = bounds?.Width ?? (int)SystemParameters.PrimaryScreenWidth;
            var height = bounds?.Height ?? (int)SystemParameters.PrimaryScreenHeight;
            return (width == 1920 && height == 1080) || (width == 2560 && height == 1440) || (width == 1280 && height == 768);
        }

        private bool TryCollectCurrentPreset(bool showMessage, bool requireLoadout = true)
        {
            var preset = _settings.CurrentPreset;
            if (!TryReadInt(End3074Text, "3074 UL 终点配装", 1, 20, out var end3074) ||
                !TryReadInt(End27kText, "27K UL 终点配装", 1, 20, out var end27k) ||
                !TryReadInt(EndBothText, "双 UL 终点配装", 1, 20, out var endBoth) ||
                !TryReadInt(EndNoPortText, "无 Port 终点配装", 1, 20, out var endNoPort) ||
                !TryReadInt(SwapTimeText, "3074 总时长", 0, 120000, out var swapTime) ||
                !TryReadInt(SwapTime27kText, "27K 时长", 0, 120000, out var swapTime27k) ||
                !TryReadInt(SwapTimeNoneText, "无 Port 时长", 0, 120000, out var swapTimeNone) ||
                !TryReadInt(DelayText, "格间延迟", 0, 2000, out var delay) ||
                !TryReadInt(UntickDelayText, "解除延迟", 0, 10000, out var untick) ||
                !TryReadInt(BridgePollText, "Bridge 轮询", 50, 2000, out var bridgePoll))
            {
                if (showMessage) MessageBox.Show("请检查数值输入：终点配装编号必须为 1–20；时间必须为非负整数，Bridge 轮询范围为 50–2000 ms。", "配装切换", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            var enabledCount = _loadoutChecks.Count(x => x.Checked);
            if (requireLoadout && enabledCount == 0)
            {
                if (showMessage) MessageBox.Show("至少启用一个配装格。", "配装切换", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            preset.Loadouts = _loadoutChecks.Select(x => x.Checked).ToArray();
            preset.DamageLoadout3074 = end3074;
            preset.DamageLoadout27k = end27k;
            preset.DamageLoadoutBoth = endBoth;
            preset.DamageLoadoutNone = endNoPort;
            preset.SwapTimeOverall = swapTime;
            preset.SwapTime27k = swapTime27k;
            preset.SwapTimeNone = swapTimeNone;
            preset.DelayBetweenLoadouts = delay;
            preset.UntickDelay = untick;
            preset.F1AfterSwaps = F1AfterCB.Checked;
            preset.ShowSwapTimer = ShowTimerCB.Checked;
            preset.AutoDisableBuffering = AutoBufferCB.Checked;
            preset.Use3074Dl = Use3074DlCB.Checked;
            preset.EnhancedLoadoutTime = EnhancedDelayCB.Checked;
            _settings.StopwatchBridgeEnabled = BridgeEnabledCB.Checked;
            _settings.StopwatchBridgePollMs = bridgePoll;
            return true;
        }

        private static bool TryReadInt(TextBox box, string label, int minimum, int maximum, out int value)
        {
            if (int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= minimum && value <= maximum)
            {
                box.ClearValue(Control.BorderBrushProperty);
                box.ToolTip = null;
                return true;
            }
            box.BorderBrush = Brushes.OrangeRed;
            box.ToolTip = $"{label} 必须在 {minimum}–{maximum} 之间";
            return false;
        }

        private void HotkeyButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not StellarWatch.Controls.Button button) return;

            if (_captureSessions.ContainsKey(button))
            {
                FinishCapture(button);
                return;
            }

            if (_captureSessions.Count == 0)
            {
                _captureWasPaused = LoadoutSwitcherService.IsPaused;
                LoadoutSwitcherService.SetCaptureMode(true);
                InterceptionManager.Modules.ForEach(x => x.UnhookKeybind());
                KeyListener.KeysPressed += OnCaptureKeyPressed;
            }

            _captureSessions.Add(button, new HotkeyCaptureState());
            button.ButtonBorder.BorderThickness = new Thickness(1.75);
            button.ButtonBorder.BorderBrush = Brushes.White;
            button.ButtonBorder.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                ShadowDepth = 0,
                Color = Colors.White,
                BlurRadius = 8
            };
        }

        private void OnCaptureKeyPressed(LinkedList<Keycode> keycodes)
        {
            if (keycodes.Count == 1 && keycodes.First.Value == Keycode.VK_LMB)
                return;

            var pressedKeys = keycodes.ToList();
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                foreach (var capture in _captureSessions)
                {
                    var state = capture.Value;
                    state.Keys.Clear();
                    state.HasInput = true;
                    state.ClearRequested = pressedKeys.Count == 1 && pressedKeys[0] == Keycode.VK_ESC;
                    if (state.ClearRequested)
                    {
                        capture.Key.Text = capture.Key.Tag?.ToString().StartsWith("Bind", StringComparison.Ordinal) == true
                            ? "自动检测"
                            : "未设置";
                        continue;
                    }

                    if (pressedKeys.Count == 0)
                        continue;

                    state.Keys.AddRange(pressedKeys);
                    capture.Key.Text = string.Join(" + ", state.Keys.Select(x => x.ToString().Replace("VK_", "")));
                }
            }));
        }

        private void CancelAllCaptures()
        {
            if (_captureSessions.Count == 0) return;

            var buttons = _captureSessions.Keys.ToArray();
            _captureSessions.Clear();
            KeyListener.KeysPressed -= OnCaptureKeyPressed;
            foreach (var button in buttons)
            {
                button.ButtonBorder.BorderThickness = new Thickness(0);
                button.ButtonBorder.BorderBrush = Brushes.Transparent;
                button.ButtonBorder.Effect = null;
                SetButtonText(button, GetFieldValue(button.Tag?.ToString() ?? string.Empty));
            }

            InterceptionManager.Modules.ForEach(x => x.HookKeybind());
            LoadoutSwitcherService.SetPaused(_captureWasPaused);
        }

        private void FinishCapture(StellarWatch.Controls.Button button)
        {
            if (!_captureSessions.TryGetValue(button, out var capture)) return;

            _captureSessions.Remove(button);
            button.ButtonBorder.BorderThickness = new Thickness(0);
            button.ButtonBorder.BorderBrush = Brushes.Transparent;
            button.ButtonBorder.Effect = null;

            var propertyName = button.Tag?.ToString() ?? "";
            var key = ToAhkHotkey(capture.Keys);
            var acceptCapturedValue = true;
            if (!capture.ClearRequested && !string.IsNullOrEmpty(key) && IsModeHotkeyProperty(propertyName) &&
                TryFindDuplicateModeHotkey(propertyName, key, out var duplicateName))
            {
                acceptCapturedValue = false;
                MessageBox.Show($"该快捷键已分配给 {duplicateName}。四种切换模式必须使用不同快捷键，避免 3074 和 27K 误触发。",
                    "快捷键冲突", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            if (capture.ClearRequested || (capture.HasInput && string.IsNullOrEmpty(key)))
                SetFieldValue(propertyName, propertyName.StartsWith("Bind", StringComparison.Ordinal) ? string.Empty : "None");
            else if (capture.HasInput && acceptCapturedValue && !string.IsNullOrEmpty(key))
                SetFieldValue(propertyName, key);

            SetButtonText(button, GetFieldValue(propertyName));

            LoadoutSwitcherService.Save(_settings);
            if (_captureSessions.Count == 0)
            {
                KeyListener.KeysPressed -= OnCaptureKeyPressed;
                InterceptionManager.Modules.ForEach(x => x.HookKeybind());
                LoadoutSwitcherService.SetPaused(_captureWasPaused);
            }
            RefreshStatus();
        }

        private static void SetButtonText(StellarWatch.Controls.Button button, string? value)
        {
            if (button.Tag?.ToString().StartsWith("Bind", StringComparison.Ordinal) == true)
                SetGameBindText(button, value);
            else
                SetHotkeyText(button, value);
        }

        private static bool IsModeHotkeyProperty(string propertyName) => propertyName is
            "Hotkey3074Ul" or "Hotkey27kUl" or "HotkeyBoth" or "HotkeyNoPort";

        private bool TryFindDuplicateModeHotkey(string propertyName, string candidate, out string duplicateName)
        {
            var modeHotkeys = new (string Property, string Label, string Value)[]
            {
                ("Hotkey3074Ul", "3074 UL", _settings.Hotkey3074Ul),
                ("Hotkey27kUl", "27K UL", _settings.Hotkey27kUl),
                ("HotkeyBoth", "双 UL", _settings.HotkeyBoth),
                ("HotkeyNoPort", "无 Port", _settings.HotkeyNoPort)
            };
            var normalized = NormalizeHotkeyForCompare(candidate);
            foreach (var item in modeHotkeys)
            {
                if (item.Property == propertyName || string.IsNullOrWhiteSpace(item.Value) || item.Value == "None") continue;
                if (NormalizeHotkeyForCompare(item.Value) == normalized)
                {
                    duplicateName = item.Label;
                    return true;
                }
            }
            duplicateName = string.Empty;
            return false;
        }

        private static string NormalizeHotkeyForCompare(string value) => value
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .ToUpperInvariant();

        private void SetFieldValue(string propertyName, string value)
        {
            switch (propertyName)
            {
                case "Hotkey3074Ul": _settings.Hotkey3074Ul = value; break;
                case "Hotkey27kUl": _settings.Hotkey27kUl = value; break;
                case "HotkeyBoth": _settings.HotkeyBoth = value; break;
                case "HotkeyNoPort": _settings.HotkeyNoPort = value; break;
                case "Bind3074Ul": _settings.Bind3074Ul = value; break;
                case "Bind3074Dl": _settings.Bind3074Dl = value; break;
                case "Bind27kUl": _settings.Bind27kUl = value; break;
            }
        }

        private string GetFieldValue(string propertyName) => propertyName switch
        {
            "Hotkey3074Ul" => _settings.Hotkey3074Ul,
            "Hotkey27kUl" => _settings.Hotkey27kUl,
            "HotkeyBoth" => _settings.HotkeyBoth,
            "HotkeyNoPort" => _settings.HotkeyNoPort,
            "Bind3074Ul" => _settings.Bind3074Ul,
            "Bind3074Dl" => _settings.Bind3074Dl,
            "Bind27kUl" => _settings.Bind27kUl,
            _ => "None"
        };

        /// <summary>把项目 Keycode 虚拟键码转换为原生引擎兼容的快捷键表示。</summary>
        private static string ToAhkHotkey(IReadOnlyCollection<Keycode> keys)
        {
            if (keys.Count == 0) return string.Empty;
            var modifiers = "";
            string main = "";
            foreach (var key in keys)
            {
                var code = (int)key;
                if (key == Keycode.VK_LCTRL || key == Keycode.VK_RCTRL) modifiers += "^";
                else if (key == Keycode.VK_LSHIFT || key == Keycode.VK_RSHIFT) modifiers += "+";
                else if (key == Keycode.VK_LALT || key == Keycode.VK_RALT) modifiers += "!";
                else if (key == Keycode.VK_LWIN || key == Keycode.VK_RWIN) modifiers += "#";
                else main = ToAhkKeyName(code);
            }
            if (string.IsNullOrEmpty(main)) return string.Empty;
            return modifiers + main;
        }

        private static string ToAhkKeyName(int code)
        {
            if (code >= 0x41 && code <= 0x5A) return ((char)code).ToString().ToLowerInvariant();
            if (code >= 0x30 && code <= 0x39) return ((char)code).ToString();
            if (code >= 0x70 && code <= 0x87) return $"F{code - 0x6F}";
            if (code >= 0x60 && code <= 0x69) return $"Numpad{code - 0x60}";
            return code switch
            {
                0x01 => "LButton", 0x02 => "RButton", 0x04 => "MButton", 0x05 => "XButton1", 0x06 => "XButton2",
                0x08 => "Backspace", 0x09 => "Tab", 0x0D => "Enter", 0x13 => "Pause", 0x14 => "CapsLock",
                0x1B => "Esc", 0x20 => "Space", 0x21 => "PgUp", 0x22 => "PgDn", 0x23 => "End", 0x24 => "Home",
                0x25 => "Left", 0x26 => "Up", 0x27 => "Right", 0x28 => "Down", 0x2D => "Insert", 0x2E => "Delete",
                0x90 => "NumLock", 0x91 => "ScrollLock", 0x6A => "NumpadMult", 0x6B => "NumpadAdd",
                0x6D => "NumpadSub", 0x6E => "NumpadDot", 0x6F => "NumpadDiv", _ => $"vk{code:x2}"
            };
        }

        /// <summary>启动或取消 20 格坐标采集；点击位置直接使用物理屏幕像素。</summary>
        private void StartCoordinateCapture_Click(object sender, RoutedEventArgs e)
        {
            if (_isCapturingCoordinates)
            {
                FinishCoordinateCapture(save: false);
                return;
            }

            _capturedCoordinates.Clear();
            _isCapturingCoordinates = true;
            _coordinateCaptureListening = false;
            _coordinateCaptureWasPaused = LoadoutSwitcherService.IsPaused;
            StartCoordinateCaptureButton.Text = "采集中（ESC 取消）";
            CoordinateHint.Text = "准备采集：请切回 Destiny 2 配装界面，稍后依次点击 1–20 格的中心位置。按 ESC 可取消。";
            LoadoutSwitcherService.SetCaptureMode(true);
            InterceptionManager.Modules.ForEach(x => x.UnhookKeybind());
            _coordinateCaptureStartTimer.Stop();
            _coordinateCaptureStartTimer.Start();
        }

        private void BeginCoordinateCaptureListening()
        {
            _coordinateCaptureStartTimer.Stop();
            if (!_isCapturingCoordinates) return;
            _coordinateCaptureListening = true;
            KeyListener.KeysPressed += OnCoordinateCaptureKeyPressed;
            CoordinateHint.Text = "正在采集：请按 1→20 的顺序点击各配装格中心；按 ESC 可取消。";
        }

        private void OnCoordinateCaptureKeyPressed(LinkedList<Keycode> keycodes)
        {
            if (!_isCapturingCoordinates) return;
            if (keycodes.Contains(Keycode.VK_ESC))
            {
                Dispatcher.BeginInvoke(new Action(() => FinishCoordinateCapture(save: false)));
                return;
            }
            if (!keycodes.Contains(Keycode.VK_LMB)) return;

            // 在 Hook 线程立即读取光标位置，避免切回 UI 线程后光标已移动。
            var point = System.Windows.Forms.Cursor.Position;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_isCapturingCoordinates || !_coordinateCaptureListening) return;
                var slot = _capturedCoordinates.Count + 1;
                _capturedCoordinates[slot] = (point.X, point.Y);
                _coordinateInputs[slot].X.Text = point.X.ToString(CultureInfo.InvariantCulture);
                _coordinateInputs[slot].Y.Text = point.Y.ToString(CultureInfo.InvariantCulture);
                CoordinateHint.Text = $"已采集 {_capturedCoordinates.Count}/20 格。请继续按顺序点击下一格中心位置。";
                if (_capturedCoordinates.Count == 20)
                    FinishCoordinateCapture(save: true);
            }));
        }

        private void FinishCoordinateCapture(bool save)
        {
            if (!_isCapturingCoordinates) return;
            _coordinateCaptureStartTimer.Stop();
            if (_coordinateCaptureListening)
                KeyListener.KeysPressed -= OnCoordinateCaptureKeyPressed;
            _coordinateCaptureListening = false;
            _isCapturingCoordinates = false;
            StartCoordinateCaptureButton.Text = "点击采集 20 格";

            LoadoutSwitcherService.SetPaused(_coordinateCaptureWasPaused);
            InterceptionManager.Modules.ForEach(x => { if (x.IsEnabled) x.HookKeybind(); });

            if (save && _capturedCoordinates.Count == 20)
            {
                LoadoutSwitcherService.SaveCoordinates(_capturedCoordinates);
                LoadoutSwitcherService.ApplySettings(_settings, _capturedCoordinates);
                RefreshStatus();
                CoordinateHint.Text = "20 格坐标已保存并重新加载。坐标为屏幕物理像素。";
                MessageBox.Show("已采集并保存全部 20 格配装坐标。", "配装坐标", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                RefreshStatus();
                CoordinateHint.Text = "坐标采集已取消，未覆盖现有坐标文件。";
            }
        }

    }
}
