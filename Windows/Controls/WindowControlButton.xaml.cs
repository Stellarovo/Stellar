using OxyPlot.Wpf;

using StellarWatch.Utility;

using System;
using System.Collections.Generic;
using System.Globalization;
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



// 文件职责：窗口图标按钮控件：把几何图标、缩放比例和发光颜色组合为可复用的窗口工具栏按钮。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Controls
{
    
    // 类型说明：窗口图标按钮；用于主窗口和子窗口的关闭、隐藏、设置、模块入口等图标化操作。
    public partial class WindowControlButton : UserControl
    {
        public double MaxScale
        {
            get { return (double)GetValue(MaxScaleProperty); }
            set { SetValue(MaxScaleProperty, value); }
        }
        public static readonly DependencyProperty MaxScaleProperty =
            DependencyProperty.Register("MaxScale", typeof(double), typeof(WindowControlButton), new PropertyMetadata(1.25));



        public double Scale
        {
            get { return (double)GetValue(ScaleProperty); }
            set { SetValue(ScaleProperty, value); }
        }
        public static readonly DependencyProperty ScaleProperty =
            DependencyProperty.Register("Scale", typeof(double), typeof(WindowControlButton), new PropertyMetadata(0.9));




        public Geometry PathData
        {
            get { return (Geometry)GetValue(PathDataProperty); }
            set { SetValue(PathDataProperty, value); }
        }
        public static readonly DependencyProperty PathDataProperty =
            DependencyProperty.Register("PathData", typeof(Geometry), typeof(WindowControlButton),
                new PropertyMetadata(Geometry.Parse("M 0 0 L 10 0 L 10 10 L 0 10 Z")));


        public Brush GlowColor
        {
            get { return (Brush)GetValue(GlowColorProperty); }
            set { SetValue(GlowColorProperty, value); }
        }
        public static readonly DependencyProperty GlowColorProperty =
            DependencyProperty.Register("GlowColor", typeof(Brush), typeof(WindowControlButton),
                new PropertyMetadata(Brushes.White));


        public Brush FillColor
        {
            get { return (Brush)GetValue(FillColorProperty); }
            set { SetValue(FillColorProperty, value); }
        }
        public static readonly DependencyProperty FillColorProperty =
            DependencyProperty.Register("FillColor", typeof(Brush), typeof(WindowControlButton),
                new PropertyMetadata(Brushes.LightGray));


        
        
        
        // 代码作用：加载图标按钮 XAML，并在 Loaded 时调用 RefreshAppearance 初始化图标与缩放效果。
        // 软件位置：该成员归属「窗口图标按钮控件：把几何图标、缩放比例和发光颜色组合为可复用的窗口工具栏按钮。」组件，是该组件在软件运行流程中的具体实现。
        public WindowControlButton() 
        {
            InitializeComponent();
            this.Loaded += RefreshAppearance;
        }

        
        
        // 代码作用：根据 PathData、FillColor、GlowColor 和 Scale 属性更新几何图标、阴影及基础缩放；若 stayActive 为真则保持悬停外观。
        // 软件位置：该成员归属「窗口图标按钮控件：把几何图标、缩放比例和发光颜色组合为可复用的窗口工具栏按钮。」组件，是该组件在软件运行流程中的具体实现。
        public void RefreshAppearance(object sender, RoutedEventArgs e)
        {
            Icon.Data = PathData;
            Icon.Fill = FillColor;
            Icon.Effect = new DropShadowEffect()
            {
                ShadowDepth = 0,
                BlurRadius = 10,
                Color = GlowColor.ToOxyColor().ToColor(),
                Opacity = 0.0,
            };

            ScaleTransform defaultScale = new ScaleTransform(Scale, Scale);
            Grid.RenderTransformOrigin = new Point(0.5, 0.5);
            Grid.RenderTransform = defaultScale;

            if (stayActive)
                Border_MouseEnter(null, null);
        }


        
        
        // 代码作用：鼠标进入时放大图标、将图标颜色过渡到发光色并显示柔和阴影。
        // 软件位置：该成员归属「窗口图标按钮控件：把几何图标、缩放比例和发光颜色组合为可复用的窗口工具栏按钮。」组件，是该组件在软件运行流程中的具体实现。
        public void Border_MouseEnter(object sender = null, MouseEventArgs e = null)
        {
            DoubleAnimation sizeIncrease = new DoubleAnimation((Grid.RenderTransform as ScaleTransform).ScaleX, MaxScale, new Duration(TimeSpan.FromSeconds(0.2)));

            Grid.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, sizeIncrease);
            Grid.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, sizeIncrease);

            Icon.Fill = new SolidColorBrush((Icon.Fill as SolidColorBrush).Color);
            Icon.Fill.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation((GlowColor as SolidColorBrush).Color, new Duration(TimeSpan.FromSeconds(0.3))));

            DoubleAnimation shadowOpacity = new DoubleAnimation(0.4, new Duration(TimeSpan.FromSeconds(0.3)));
            (Icon.Effect as DropShadowEffect).BeginAnimation(DropShadowEffect.OpacityProperty, shadowOpacity);
        }

        public bool stayActive = false;
        
        
        // 代码作用：非锁定状态下缩小图标、隐藏阴影并恢复原填充颜色；stayActive 为真时保持高亮。
        // 软件位置：该成员归属「窗口图标按钮控件：把几何图标、缩放比例和发光颜色组合为可复用的窗口工具栏按钮。」组件，是该组件在软件运行流程中的具体实现。
        public void Border_MouseLeave(object sender = null, MouseEventArgs e = null)
        {
            if (stayActive)
                return;

            DoubleAnimation sizeDecrease = new DoubleAnimation((Grid.RenderTransform as ScaleTransform).ScaleX, Scale, new Duration(TimeSpan.FromSeconds(0.1)));

            Grid.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, sizeDecrease);
            Grid.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, sizeDecrease);

            DoubleAnimation shadowOpacity = new DoubleAnimation(0, new Duration(TimeSpan.FromSeconds(0.5)));
            (Icon.Effect as DropShadowEffect).BeginAnimation(DropShadowEffect.OpacityProperty, shadowOpacity);

            Icon.Fill = new SolidColorBrush((Icon.Fill as SolidColorBrush).Color);
            Icon.Fill.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation((FillColor as SolidColorBrush).Color, new Duration(TimeSpan.FromSeconds(0.3))));
        }


        public event RoutedEventHandler Click;
        
        
        // 代码作用：检测左键点击并触发 RoutedEventHandler Click，供主窗口处理按钮业务。
        // 软件位置：该成员归属「窗口图标按钮控件：把几何图标、缩放比例和发光颜色组合为可复用的窗口工具栏按钮。」组件，是该组件在软件运行流程中的具体实现。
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
