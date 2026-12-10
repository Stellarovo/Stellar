using OxyPlot.Wpf;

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
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;



// 文件职责：通用开关复选框控件：维护选中状态、图标和视觉反馈，并将鼠标点击转换为 Click 事件。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Controls
{
    
    // 类型说明：项目自定义复选框控件；通过 SetState 同步外部状态，并向宿主窗口回传点击事件。
    public partial class Checkbox : UserControl
    {
        public Geometry Geometry
        {
            get { return (Geometry)GetValue(GeometryProperty); }
            set { SetValue(GeometryProperty, value); }
        }
        public static readonly DependencyProperty GeometryProperty =
            DependencyProperty.Register("Geometry", typeof(Geometry), typeof(Checkbox),
                new PropertyMetadata(Geometry.Parse("M 0 20 A 1 1 0 0 0 40 20 A 1 1 0 0 0 0 20")));


        // 成员说明：控件勾选状态：保存当前复选框的开关值，SetState 会同步此值与图标/边框视觉状态。
        public bool Checked { get; set; } = false;
        
        
        // 代码作用：设置控件自身为 DataContext 并加载复选框 XAML。
        // 软件位置：该成员归属「通用开关复选框控件：维护选中状态、图标和视觉反馈，并将鼠标点击转换为 Click 事件。」组件，是该组件在软件运行流程中的具体实现。
        public Checkbox()
        {
            DataContext = this;
            InitializeComponent();
        }

        
        
        // 代码作用：由宿主代码设置勾选状态，同时刷新图标透明度、底色和启用时的阴影效果。
        // 软件位置：该成员归属「通用开关复选框控件：维护选中状态、图标和视觉反馈，并将鼠标点击转换为 Click 事件。」组件，是该组件在软件运行流程中的具体实现。
        public void SetState(bool enabled)
        {
            Checked = enabled;
            
            Icon.Data = Geometry;
            Icon.Opacity = enabled ? 1.0 : 0.35;
            ButtonBorder.Background = (SolidColorBrush)Application.Current.FindResource(Checked ? "InactiveColor" : "LightBackColor");
            ButtonBorder.Effect = enabled ? new DropShadowEffect()
            {
                ShadowDepth = 0,
                Color = Colors.White,
                BlurRadius = 6
            } : null;
        }

        
        
        // 代码作用：鼠标进入复选框时平滑提高控件透明度。
        // 软件位置：该成员归属「通用开关复选框控件：维护选中状态、图标和视觉反馈，并将鼠标点击转换为 Click 事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseEnter(object sender, MouseEventArgs e)
        {
            var lightOn = new DoubleAnimation(ButtonBorder.Opacity, 1.0, TimeSpan.FromSeconds(0.35)) { EasingFunction = new BackEase() { EasingMode = EasingMode.EaseOut } };
            ButtonBorder.BeginAnimation(OpacityProperty, lightOn);
        }

        
        
        // 代码作用：鼠标离开复选框时平滑降低控件透明度。
        // 软件位置：该成员归属「通用开关复选框控件：维护选中状态、图标和视觉反馈，并将鼠标点击转换为 Click 事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseLeave(object sender, MouseEventArgs e)
        {
            var lightOff = new DoubleAnimation(ButtonBorder.Opacity, 0.7, TimeSpan.FromSeconds(0.35)) { EasingFunction = new BackEase() { EasingMode = EasingMode.EaseOut } };
            ButtonBorder.BeginAnimation(OpacityProperty, lightOff);
        }

        public event RoutedEventHandler Click;
        
        
        // 代码作用：左键点击时先切换 Checked 状态并刷新外观，再触发 Click 事件通知所属窗口。
        // 软件位置：该成员归属「通用开关复选框控件：维护选中状态、图标和视觉反馈，并将鼠标点击转换为 Click 事件。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                SetState(!Checked);
                if (Click != null)
                    Click(this, e);
            }
        }
    }
}
