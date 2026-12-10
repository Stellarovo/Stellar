using StellarWatch.Database;
using StellarWatch.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TaskbarClock;



// 文件职责：通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：全项目共享的扩展方法集合；被界面动画、配置读写、日志展示和网络数据处理调用。
    public static class ExtensionMethods
    {
        
        
        // 代码作用：把任意对象序列化为 JSON；支持缩进输出，并允许选择是否忽略默认值。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static string Serialize(this object obj, bool spaces = false, bool ignore_default = false)
        {
            return JsonSerializer.Serialize(obj, new JsonSerializerOptions() 
            { 
                IncludeFields = true, 
                WriteIndented = spaces, 
                DefaultIgnoreCondition = ignore_default 
                    ? System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault 
                    : System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            });
        }

        
        
        // 代码作用：把 JSON 文本反序列化为指定类型，并启用字段反序列化以兼容当前配置模型。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static T Deserialize<T>(this string obj)
        {
            return JsonSerializer.Deserialize<T>(obj, new JsonSerializerOptions() { IncludeFields = true });
        }

        // 成员说明：默认动画时长：为元素出现、消失和淡入淡出扩展方法提供统一的半秒默认时间。
        private static TimeSpan animationTime = TimeSpan.FromSeconds(0.5);
        // 成员说明：淡入动画登记表：记录正在执行出现动画的 WPF 元素，防止重复触发。
        private static List<UIElement> inAppear = new List<UIElement>();
        // 成员说明：淡出动画登记表：记录正在执行消失动画的 WPF 元素，供动画冲突检查使用。
        private static List<UIElement> inDisappear = new List<UIElement>();
        
        
        // 代码作用：为 WPF 元素执行淡出/收缩动画；记录正在退出的元素以避免重复启动同一动画。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static void ElementDisappear(this UIElement e, TimeSpan timeOverride = default, bool shrink = true, bool checkOverride = false)
        {
            if (e.Visibility == Visibility.Collapsed) return;
            if (timeOverride == default)
                timeOverride = animationTime;

            if (inDisappear.Contains(e) && !checkOverride) return;
            inDisappear.Add(e);

            var ease = new QuadraticEase() { EasingMode = EasingMode.EaseInOut };
            e.Opacity = 1;
            var opacity_anim = new DoubleAnimation(1, 0, timeOverride) { EasingFunction = ease };
            opacity_anim.Completed += (s, a) => e.Visibility = Visibility.Collapsed;
            e.BeginAnimation(UIElement.OpacityProperty, opacity_anim);

            if (shrink)
            {
                ScaleTransform trans = new ScaleTransform();
                if (e is FrameworkElement ee)
                {
                    ee.LayoutTransform = trans;
                }
                else
                {
                    e.RenderTransform = trans;
                    e.RenderTransformOrigin = new Point(0.5, 0.5);
                }

                DoubleAnimation anim = new DoubleAnimation(1, 0, timeOverride);
                anim.Completed += (s, a) =>
                {
                    inDisappear.Remove(e);
                    e.Visibility = Visibility.Collapsed;
                };
                trans.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                trans.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            }

            return;
        }

        
        
        // 代码作用：为 WPF 元素执行淡入/展开动画；恢复可见性并避免重复进入动画互相覆盖。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static void ElementAppear(this UIElement e, TimeSpan timeOverride = default, bool shrink = true, bool checkOverride = false)
        {
            if (e.Visibility == Visibility.Visible) return;
            if (timeOverride == default)
                timeOverride = animationTime;

            if (inDisappear.Contains(e) && !checkOverride) return;
            if (inAppear.Contains(e) && !checkOverride) return;
            inAppear.Add(e);

            var ease = new QuadraticEase() { EasingMode = EasingMode.EaseInOut };
            e.Visibility = Visibility.Visible;
            e.Opacity = 0;
            var opacity_anim = new DoubleAnimation(0, 1, timeOverride) { EasingFunction = ease };
            opacity_anim.Completed += (s, a) => inAppear.Remove(e);
            e.BeginAnimation(UIElement.OpacityProperty, opacity_anim);

            if (shrink)
            {
                ScaleTransform trans = new ScaleTransform();
                if (e is FrameworkElement ee)
                {
                    ee.LayoutTransform = trans;
                }
                else
                {
                    e.RenderTransform = trans;
                    e.RenderTransformOrigin = new Point(0.5, 0.5);
                }

                DoubleAnimation anim = new DoubleAnimation(0, 1, timeOverride);
                trans.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
                trans.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
            } 

            return;
        }

        
        
        // 代码作用：仅执行元素透明度淡出动画，供主窗口页面切换使用。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static void ElementFadeOut(this UIElement e, TimeSpan timeOverride = default, bool checkOverride = false)
        {
            if (e.Visibility == Visibility.Collapsed) return;
            if (timeOverride == default)
                timeOverride = animationTime;

            if (inDisappear.Contains(e) && !checkOverride) return;
            inDisappear.Add(e);

            var ease = new QuadraticEase() { EasingMode = EasingMode.EaseOut };
            var disappear = new DoubleAnimation(1, 0, timeOverride) { EasingFunction = ease };

            disappear.Completed += (s, a) =>
            {
                inDisappear.Remove(e);
                e.Visibility = Visibility.Collapsed;
            };
            e.BeginAnimation(UIElement.OpacityProperty, disappear);
        }

        
        
        // 代码作用：仅执行元素透明度淡入动画，供模块选择页和面板切换使用。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static void ElementFadeIn(this UIElement e, TimeSpan timeOverride = default, bool checkOverride = false)
        {
            if (e.Visibility == Visibility.Visible && e.Opacity != 0) return;
            if (timeOverride == default)
                timeOverride = animationTime;

            if (inDisappear.Contains(e) && !checkOverride) return;
            if (inAppear.Contains(e) && !checkOverride) return;
            inAppear.Add(e);

            e.Opacity = 0;
            e.Visibility = Visibility.Visible;

            var ease = new QuadraticEase() { EasingMode = EasingMode.EaseOut };
            var appear = new DoubleAnimation(0, 1, timeOverride) { EasingFunction = ease };
            appear.Completed += (s, a) => inAppear.Remove(e);
            e.BeginAnimation(UIElement.OpacityProperty, appear);
        }

        // 成员说明：文本分段工具：按指定字符长度上限把多行字符串拆成多个片段，供需要限制单次文本长度的调用处使用。
        public static string[] SplitLinesOnLimit(this string input, int limit = 2048)
        {
            var result = new List<string>();
            var lines = input.Split('\n');
            var currentString = string.Empty;
            for (int i = 0; i < lines.Length; i++)
            {
                if (currentString.Length + lines[i].Length >= limit)
                {
                    result.Add(currentString);
                    currentString = lines[i] + '\n';
                }
                else
                {
                    currentString += lines[i] + '\n';
                }
            }

            if (currentString.Length > 0)
                result.Add(currentString);

            return result.ToArray();
        }

        
        
        // 代码作用：把字节数换算为合适的 KB/MB 等可读单位，供网络速率面板格式化流量。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static string BytesLenghtToString(this int len)
        {
            if (len >= 1048576 / 2) 
            {
                return (len / 1048576).ToString("0.##") + "MB";
            }
            else if (len >= 1024) 
            {
                return (len / 1024).ToString("0.##") + "KB";
            }
            else
            {
                return len + "B";
            }
        }

        
        
        // 代码作用：把字节数组转换成连续十六进制文本，供校验值和数据包日志显示。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static string ToHexString(this byte[] bytes)
        {
            return string.Join("", bytes.Select(x => x.ToString("x2")));
        }
        
        
        // 代码作用：把文本按当前扩展方法约定编码为字节数组，供加密和更新清单处理。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        public static byte[] ToBytes(this string bytes)
        {
            return Enumerable.Range(0, bytes.Length)
                                 .Where(x => x % 2 == 0)
                                 .Select(x => Convert.ToByte(bytes.Substring(x, 2), 16))
                                 .ToArray();
        }

        // 成员说明：容错下载工具：最多尝试三次从 URL 下载文本；连续失败到最后一次时重新抛出异常。
        public static string ResilientDownloadString(this WebClient wc, string url)
        {
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    return wc.DownloadString(url);
                }
                catch (WebException)
                {
                    if (i == 2)
                        throw;

                    continue;
                }
            }
            return String.Empty;
        }

        
        
        // 代码作用：将色相、饱和度和亮度参数转换为 WPF/系统 Color，用于根据主题色生成弱化色。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        static public Color ColorFromHSL(float h, float s, float v)
        {
            if (s == 0)
            { 
                byte L = (byte)v; 
                return Color.FromArgb(255, L, L, L); 
            }

            double min, max, hh;
            hh = h / 360d;

            max = v < 0.5d ? v * (1 + s) : (v + s) - (v * s);
            min = (v * 2d) - max;

            Color c = Color.FromArgb(255, (byte)(255 * RGBChannelFromHue(min, max, hh + 1 / 3d)),
                                          (byte)(255 * RGBChannelFromHue(min, max, hh)),
                                          (byte)(255 * RGBChannelFromHue(min, max, hh - 1 / 3d)));
            return c;
        }

        
        
        // 代码作用：计算 HSL 色彩模型中单个 RGB 通道的数值，是 ColorFromHSL 的内部插值函数。
        // 软件位置：该成员归属「通用扩展方法库：提供 JSON 序列化、WPF 元素动画、字节/字符串转换、网络与颜色处理等跨模块辅助能力。」组件，是该组件在软件运行流程中的具体实现。
        static double RGBChannelFromHue(double m1, double m2, double h)
        {
            h = (h + 1d) % 1d;
            if (h < 0) h += 1;
            if (h * 6 < 1) return m1 + (m2 - m1) * 6 * h;
            else if (h * 2 < 1) return m2;
            else if (h * 3 < 2) return m1 + (m2 - m1) * 6 * (2d / 3d - h);
            else return m1;

        }
    }
}
