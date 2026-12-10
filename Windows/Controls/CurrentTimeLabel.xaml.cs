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
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;



// 文件职责：数字时钟控件逻辑：每秒更新时分秒数字，并通过位移动画表现数字变化。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Controls
{
    
    // 类型说明：数字时钟子控件；用六个数字标签显示 HHmmss，并在每个数字变化时播放翻动动画。
    public partial class CurrentTimeLabel : UserControl
    {
        
        
        // 代码作用：加载数字时钟 XAML，注册 Loaded 初始化事件并启动每秒触发的 DispatcherTimer。
        // 软件位置：该成员归属「数字时钟控件逻辑：每秒更新时分秒数字，并通过位移动画表现数字变化。」组件，是该组件在软件运行流程中的具体实现。
        public CurrentTimeLabel()
        {
            InitializeComponent();
            this.Loaded += OnLoad;
            var dispatcherTimer = new System.Windows.Threading.DispatcherTimer();
            dispatcherTimer.Tick += new EventHandler(Tick);
            dispatcherTimer.Interval = new TimeSpan(0, 0, 1);
            dispatcherTimer.Start();

            
        }

        
        
        // 代码作用：设置六位时钟数字的初始文本、尺寸和变换原点，避免第一次刷新时出现未初始化动画。
        // 软件位置：该成员归属「数字时钟控件逻辑：每秒更新时分秒数字，并通过位移动画表现数字变化。」组件，是该组件在软件运行流程中的具体实现。
        private void OnLoad(object sender, RoutedEventArgs e)
        {
            var current = DateTime.Now.ToString("HHmmss");
            for (int j = 0; j < 6; j++)
            {
                var curDigitLabel = FindName($"time1{j}") as Label;
                var newDigitLabel = FindName($"time0{j}") as Label;
                newDigitLabel.Opacity = 0;
                newDigitLabel.Content = "7";
                curDigitLabel.MaxWidth = curDigitLabel.MinWidth = newDigitLabel.MaxWidth = newDigitLabel.MinWidth = newDigitLabel.ActualWidth;
                curDigitLabel.HorizontalContentAlignment = newDigitLabel.HorizontalContentAlignment = curDigitLabel.HorizontalAlignment = newDigitLabel.HorizontalAlignment = HorizontalAlignment.Center;
                curDigitLabel.Content = newDigitLabel.Content = current[j].ToString();
                curDigitLabel.RenderTransform = new TranslateTransform();
                newDigitLabel.RenderTransform = new TranslateTransform();
            }
        }

        
        
        // 代码作用：每秒读取当前 HHmmss；仅对发生变化的数字标签执行新数字滑入、旧数字滑出的过渡动画。
        // 软件位置：该成员归属「数字时钟控件逻辑：每秒更新时分秒数字，并通过位移动画表现数字变化。」组件，是该组件在软件运行流程中的具体实现。
        private void Tick(object sender, EventArgs e)
        {
            var current = DateTime.Now.ToString("HHmmss");
            float animationTime = 0.7f;

            for (int i = 0; i < 6; i++)
            {
                var curDigit = int.Parse(current[i].ToString());

                var curDigitLabel = FindName($"time1{i}") as Label;
                var newDigitLabel = FindName($"time0{i}") as Label;

                if (curDigit != int.Parse(curDigitLabel.Content as string))
                {
                    IEasingFunction easeInOut = new BackEase() { EasingMode = EasingMode.EaseInOut };
                    IEasingFunction easeOut = new BackEase() { EasingMode = EasingMode.EaseOut };
                    DoubleAnimation appearMove = new DoubleAnimation(0, newDigitLabel.ActualHeight, TimeSpan.FromSeconds(animationTime - 0.1)) { EasingFunction = easeInOut };
                    DoubleAnimation disappearMove = new DoubleAnimation(curDigitLabel.RenderTransform.Value.OffsetY, newDigitLabel.ActualHeight, TimeSpan.FromSeconds(animationTime)) { EasingFunction = easeOut };

                    DoubleAnimation appear = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromSeconds(animationTime - 0.1))) { EasingFunction = easeInOut };
                    DoubleAnimation disappear = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(animationTime))) { EasingFunction = easeOut };

                    Dispatcher.BeginInvoke(async () =>
                    {
                        

                        newDigitLabel.Content = curDigit.ToString();
                        newDigitLabel.RenderTransform.BeginAnimation(TranslateTransform.YProperty, appearMove);
                        newDigitLabel.BeginAnimation(OpacityProperty, appear);

                        

                        curDigitLabel.RenderTransform.BeginAnimation(TranslateTransform.YProperty, disappearMove);
                        curDigitLabel.BeginAnimation(OpacityProperty, disappear);
                        
                        await Task.Delay(TimeSpan.FromSeconds(animationTime));
                        curDigitLabel.Content = curDigit.ToString();
                        curDigitLabel.RenderTransform = new TranslateTransform();
                        
                    });
                }
            }
        }
    }
}
