using StellarWatch.Utility;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

using UserControl = System.Windows.Controls.UserControl;



// 文件职责：通用按钮控件逻辑：为 XAML 按钮外观提供可绑定文本、前景色、背景色、圆角和鼠标交互事件。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Controls
{
    
    // 类型说明：项目自定义按钮控件；以 UserControl 形式封装 XAML 外观和可绑定的按钮属性。
    public partial class Button : UserControl
    {
        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register("Text", typeof(string), typeof(Button), new PropertyMetadata("None"));

        public TextBlock TextBlock => ButtonText;

        new public SolidColorBrush Foreground
        {
            get { return (SolidColorBrush)GetValue(ForegroundProperty); }
            set { SetValue(ForegroundProperty, value); }
        }

        public static readonly DependencyProperty ForegroundProperty =
            DependencyProperty.Register("Foreground", typeof(SolidColorBrush), typeof(Button), new PropertyMetadata(Brushes.White));


        new public SolidColorBrush Background 
        {
            get { return (SolidColorBrush)GetValue(BackgroundProperty); }
            set { SetValue(BackgroundProperty, value); }
        }

        public static readonly DependencyProperty BackgroundProperty =
            DependencyProperty.Register("Background", typeof(SolidColorBrush), typeof(Button), new PropertyMetadata(new SolidColorBrush(Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF))));


        public CornerRadius CornerRadius
        {
            get { return (CornerRadius)GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, value); }
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register("CornerRadius", typeof(CornerRadius), typeof(Button), new PropertyMetadata(new CornerRadius { BottomLeft = 9, BottomRight = 9, TopLeft = 9, TopRight = 9}));




        
        
        // 代码作用：初始化按钮控件；未指定背景时使用应用强调色，并将自身设为 DataContext 以供 XAML 绑定。
        // 软件位置：该成员归属「通用按钮控件逻辑：为 XAML 按钮外观提供可绑定文本、前景色、背景色、圆角和鼠标交互事件。」组件，是该组件在软件运行流程中的具体实现。
        public Button()
        {
            if (Background == Brushes.White) Background = System.Windows.Application.Current.Resources["AccentColor"] as SolidColorBrush;
            InitializeComponent();
            DataContext = this;
        }

        
        
        // 代码作用：鼠标进入按钮区域时将边框透明度动画提升，形成悬停高亮反馈。
        // 软件位置：该成员归属「通用按钮控件逻辑：为 XAML 按钮外观提供可绑定文本、前景色、背景色、圆角和鼠标交互事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var lightOn = new DoubleAnimation(ButtonBorder.Opacity, 1.0, TimeSpan.FromSeconds(0.35)) { EasingFunction = new BackEase() { EasingMode = EasingMode.EaseOut } };
            ButtonBorder.BeginAnimation(OpacityProperty, lightOn);
        }

        
        
        // 代码作用：鼠标离开按钮区域时将边框透明度恢复到常态。
        // 软件位置：该成员归属「通用按钮控件逻辑：为 XAML 按钮外观提供可绑定文本、前景色、背景色、圆角和鼠标交互事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            var lightOff = new DoubleAnimation(ButtonBorder.Opacity, 0.7, TimeSpan.FromSeconds(0.35)) { EasingFunction = new BackEase() { EasingMode = EasingMode.EaseOut } };
            ButtonBorder.BeginAnimation(OpacityProperty, lightOff);
        }


        public event RoutedEventHandler Click;
        
        
        // 代码作用：仅响应鼠标左键，并通过 Click 事件把点击通知发送给宿主窗口。
        // 软件位置：该成员归属「通用按钮控件逻辑：为 XAML 按钮外观提供可绑定文本、前景色、背景色、圆角和鼠标交互事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                if (Click != null)
                    Click(this, e);
            }
        }
    }
}
