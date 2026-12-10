using System;
using System.Windows;

namespace StellarWatch
{
    /// <summary>配装切换独立窗口；窗口外观沿用项目统一的透明深色窗口模板。</summary>
    public partial class LoadoutSwitcherWindow : Window
    {
        public LoadoutSwitcherWindow()
        {
            InitializeComponent();
            Loaded += (_, _) => LoadoutPanel.Refresh();
            Closed += (_, _) => LoadoutPanel.Shutdown();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            LoadoutPanel.Refresh();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
