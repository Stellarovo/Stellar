using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;



// 文件职责：日志过滤复选框控件：提供带图标、颜色和圆角参数的筛选开关，并通过动画呈现勾选状态。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Controls
{
    
    // 类型说明：日志筛选控件；提供文本、几何图标、颜色、圆角和 Checked 依赖属性。
    public partial class FilterCheckbox : UserControl
    {
        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }
        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register("Text", typeof(string), typeof(FilterCheckbox), new PropertyMetadata(""));

        public Geometry Geometry
        {
            get { return (Geometry)GetValue(GeometryProperty); }
            set { SetValue(GeometryProperty, value); }
        }
        public static readonly DependencyProperty GeometryProperty =
            DependencyProperty.Register("Geometry", typeof(Geometry), typeof(WindowControlButton),
                new PropertyMetadata(Geometry.Parse("M 0 0")));

        public Brush Color
        {
            get { return (Brush)GetValue(ColorProperty); }
            set { SetValue(ColorProperty, value); }
        }
        public static readonly DependencyProperty ColorProperty =
            DependencyProperty.Register("Color", typeof(Brush), typeof(FilterCheckbox), new PropertyMetadata(Brushes.White));

        
        public CornerRadius CornerRadius
        {
            get { return (CornerRadius)GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, value); }
        }
        public static readonly DependencyProperty CornerRadiusProperty = 
            DependencyProperty.Register("CornerRadius", typeof(CornerRadius), typeof(FilterCheckbox), new PropertyMetadata(new CornerRadius(11)));



        public bool Checked
        {
            get { return (bool)GetValue(CheckedProperty); }
            set { SetValue(CheckedProperty, value); }
        }

        public static readonly DependencyProperty CheckedProperty =
            DependencyProperty.Register("Checked", typeof(bool), typeof(FilterCheckbox), new PropertyMetadata(false));



        public double AnimationTime = 0.3;
        
        
        // 代码作用：加载筛选复选框 XAML，并在 Loaded 阶段把依赖属性同步到实际图标和边框。
        // 软件位置：该成员归属「日志过滤复选框控件：提供带图标、颜色和圆角参数的筛选开关，并通过动画呈现勾选状态。」组件，是该组件在软件运行流程中的具体实现。
        public FilterCheckbox()
        {
            InitializeComponent();
            Loaded += FilterCheckbox_Loaded;
        }

        
        
        // 代码作用：把 Text、Geometry、Color、CornerRadius 和 Checked 等属性应用到内部 Label、Path 与 Border。
        // 软件位置：该成员归属「日志过滤复选框控件：提供带图标、颜色和圆角参数的筛选开关，并通过动画呈现勾选状态。」组件，是该组件在软件运行流程中的具体实现。
        private void FilterCheckbox_Loaded(object sender, RoutedEventArgs e)
        {
            Border.BorderBrush = Color;
            Border.CornerRadius = CornerRadius;

            Label.Content = Text;
            
            Icon.Data = Geometry;
            Icon.Fill = Color;
            Icon.StrokeThickness = 5;

            ScaleTransform defaultScale = new ScaleTransform(1, 1);
            Icon.RenderTransformOrigin = new Point(0.5, 0.5);
            Icon.RenderTransform = defaultScale;

            Border.Background = Checked ? Color : tinted;
        }

        public event RoutedEventHandler CheckboxChecked;
        DateTime latestTrigger = DateTime.MinValue;
        double brightness = 0.35;
        SolidColorBrush tinted => new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x77,
            (byte)((Color as SolidColorBrush).Color.R * brightness),
            (byte)((Color as SolidColorBrush).Color.G * brightness),
            (byte)((Color as SolidColorBrush).Color.B * brightness)));
        
        
        // 代码作用：处理筛选项左键点击，节流防止连续双击，切换 Checked 并播放背景颜色过渡后触发 CheckboxChecked。
        // 软件位置：该成员归属「日志过滤复选框控件：提供带图标、颜色和圆角参数的筛选开关，并通过动画呈现勾选状态。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && DateTime.Now - latestTrigger > TimeSpan.FromSeconds(0.5))
            {
                latestTrigger = DateTime.Now;
                Checked = !Checked;

                var border = FindName("Border") as Border;
                var label = FindName("Label") as Label;

                
                var cur = (Color as SolidColorBrush).Color;
                var finishBackgroundColor = Checked ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x77, cur.R, cur.G, cur.B)) : tinted;
                

                var colorAnim = new ColorAnimation((border.Background as SolidColorBrush).Color, finishBackgroundColor.Color, TimeSpan.FromSeconds(AnimationTime));
                

                var currentBackgroundColor = new SolidColorBrush((border.Background as SolidColorBrush).Color);
                var currentTextColor = new SolidColorBrush((label.Foreground as SolidColorBrush).Color);

                border.Background = currentBackgroundColor;
                label.Foreground = currentTextColor;
                label.FontWeight = Checked ? FontWeights.Bold : FontWeights.Normal;

                currentBackgroundColor.BeginAnimation(SolidColorBrush.ColorProperty, colorAnim);
                

                if (CheckboxChecked != null)
                    CheckboxChecked(this, e);
            }
        }

        
        
        // 代码作用：在外部筛选条件初始化后同步 Checked 与真实视觉样式，避免只改变数据而未更新控件外观。
        // 软件位置：该成员归属「日志过滤复选框控件：提供带图标、颜色和圆角参数的筛选开关，并通过动画呈现勾选状态。」组件，是该组件在软件运行流程中的具体实现。
        public void FixInitState(bool ischecked)
        {
            Checked = ischecked;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var cur = new SolidColorBrush((Color as SolidColorBrush).Color);
                Border.Background = cur;
                Border.Background = Checked ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x77, cur.Color.R, cur.Color.G, cur.Color.B)) : tinted;
                
                
                Label.FontWeight = Checked ? FontWeights.Bold : FontWeights.Normal;
            }));
        }



        
        
        // 代码作用：鼠标进入筛选项时提升边框透明度，形成轻量悬停效果。
        // 软件位置：该成员归属「日志过滤复选框控件：提供带图标、颜色和圆角参数的筛选开关，并通过动画呈现勾选状态。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseEnter(object sender, MouseEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var border = sender as Border;
                var anim = new DoubleAnimation(border.Opacity, 0.95, TimeSpan.FromSeconds(AnimationTime));
                border.BeginAnimation(OpacityProperty, anim);
            }));

        }
        
        
        // 代码作用：鼠标离开筛选项时恢复常态透明度。
        // 软件位置：该成员归属「日志过滤复选框控件：提供带图标、颜色和圆角参数的筛选开关，并通过动画呈现勾选状态。」组件，是该组件在软件运行流程中的具体实现。
        private void Border_MouseLeave(object sender, MouseEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var border = sender as Border;
                var anim = new DoubleAnimation(border.Opacity, 0.7, TimeSpan.FromSeconds(AnimationTime));
                border.BeginAnimation(OpacityProperty, anim);
            }));
        }
    }
}
