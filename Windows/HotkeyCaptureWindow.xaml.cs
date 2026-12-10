using System;
using System.Windows;

namespace StellarWatch
{
    /// <summary>用于配装切换快捷键录入的紧凑弹窗，显示录入目标和实时按键结果。</summary>
    public partial class HotkeyCaptureWindow : Window
    {
        /// <summary>用户主动取消或关闭录入窗口时触发。</summary>
        public event EventHandler? CancelRequested;

        public HotkeyCaptureWindow(string targetName)
        {
            InitializeComponent();
            TargetText.Text = $"正在设置：{targetName}";
        }

        /// <summary>刷新当前检测到的组合键文本。</summary>
        public void UpdateCapturedKey(string keyText)
        {
            CapturedKeyText.Text = string.IsNullOrWhiteSpace(keyText) ? "等待按键…" : keyText;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            CancelRequested?.Invoke(this, EventArgs.Empty);
            Close();
        }
    }
}
