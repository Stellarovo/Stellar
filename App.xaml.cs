using Hardcodet.Wpf.TaskbarNotification.Interop;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

using Rectangle = System.Drawing.Rectangle;



// 文件职责：应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：WPF 应用程序对象；集中提供跨窗口共享的 Windows 原生视觉效果和应用路径信息。
    public partial class App : System.Windows.Application
    {
        #region winBlur

        [DllImport("user32.dll")]
        
        
        // 代码作用：调用 user32.dll 修改指定窗口的合成属性；EnableBlur 通过它提交模糊背景策略。
        // 软件位置：该成员归属「应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。」组件，是该组件在软件运行流程中的具体实现。
        internal static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：与 SetWindowCompositionAttribute 对应的原生参数结构，描述要设置的窗口属性、数据指针和数据长度。
        internal struct WindowCompositionAttributeData
        {
            public WindowCompositionAttribute Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }
        
        // 类型说明：Windows DWM 窗口合成属性编号；当前只使用 ACCENT_POLICY 这一项来启用背景效果。
        internal enum WindowCompositionAttribute
        {
            WCA_ACCENT_POLICY = 19
        }
        
        // 类型说明：Windows 背景强调效果状态枚举，决定窗口是否透明、模糊或使用亚克力效果。
        internal enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_GRADIENT = 1,
            ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4,
            ACCENT_INVALID_STATE = 5
        }
        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：传递给 Windows 的背景强调策略结构，包含效果类型、颜色和模糊强度等字段。
        internal struct AccentPolicy
        {
            public AccentState AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
            public int BlurRadius;
        }
        

        
        
        // 代码作用：为传入的 WPF 窗口申请 Windows 模糊背景效果；把 AccentPolicy 封送到非托管内存后调用系统接口，并释放临时内存。
        // 软件位置：该成员归属「应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。」组件，是该组件在软件运行流程中的具体实现。
        public void EnableBlur(Window window)
        {
            var windowHelper = new WindowInteropHelper(window);

            var accent = new AccentPolicy();
            var accentStructSize = Marshal.SizeOf(accent);
            accent.AccentState = AccentState.ACCENT_ENABLE_BLURBEHIND;

            var accentPtr = Marshal.AllocHGlobal(accentStructSize);
            Marshal.StructureToPtr(accent, accentPtr, false);

            var data = new WindowCompositionAttributeData();
            data.Attribute = WindowCompositionAttribute.WCA_ACCENT_POLICY;
            data.SizeOfData = accentStructSize;
            data.Data = accentPtr;

            SetWindowCompositionAttribute(windowHelper.Handle, ref data);

            Marshal.FreeHGlobal(accentPtr);
        }

        #endregion

        #region corners
        [DllImport("dwmapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        
        
        // 代码作用：调用 DWM API 设置窗口属性；此处用于指定系统标题栏/窗口边缘采用何种圆角。
        // 软件位置：该成员归属「应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。」组件，是该组件在软件运行流程中的具体实现。
        internal static extern void DwmSetWindowAttribute(IntPtr hwnd,
                                                 DWMWINDOWATTRIBUTE attribute,
                                                 ref DWM_WINDOW_CORNER_PREFERENCE pvAttribute,
                                                 uint cbAttribute);

        
        // 类型说明：DWM 窗口属性编号枚举；DWMWA_WINDOW_CORNER_PREFERENCE 用于设置系统窗口圆角策略。
        public enum DWMWINDOWATTRIBUTE
        {
            DWMWA_WINDOW_CORNER_PREFERENCE = 33
        }

        
        // 类型说明：DWM 窗口圆角偏好枚举，区分系统默认、禁用圆角、普通圆角和小圆角。
        public enum DWM_WINDOW_CORNER_PREFERENCE
        {
            DWMWCP_DEFAULT = 0,
            DWMWCP_DONOTROUND = 1,
            DWMWCP_ROUND = 2,
            DWMWCP_ROUNDSMALL = 3
        }

        
        
        // 代码作用：将窗口圆角偏好设为普通圆角，使主窗口及使用该方法的窗口融入现代 Windows 外观。
        // 软件位置：该成员归属「应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。」组件，是该组件在软件运行流程中的具体实现。
        public void EnableRoundedCorners(Window window)
        {
            var windowHelper = new WindowInteropHelper(window);
            var preference = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
            DwmSetWindowAttribute(windowHelper.Handle, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(uint));
        }
        #endregion

        
        // 字段说明：这是全局程序目录入口，配置文件、声音、AHK 文件夹和更新器均以该目录作为路径基准。
        public static string ExeDirectory => getExePath();

        static string dir;
        
        
        // 代码作用：定位程序入口程序集所在目录，并把它设为当前工作目录；后续配置、声音、脚本和补丁文件均以此为基准。
        // 软件位置：该成员归属「应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。」组件，是该组件在软件运行流程中的具体实现。
        static string getExePath()
        {
            if (dir is not null) return dir;

            var currentDirectory = Path.GetDirectoryName(Assembly.GetEntryAssembly()?.Location);
            if (currentDirectory != null)
            {
                Directory.SetCurrentDirectory(currentDirectory);
                return dir = currentDirectory;
            }

            return dir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
        }


        
        
        // 代码作用：窗口 Loaded 事件处理器；当加载对象确实是 Window 时启用背景模糊效果。
        // 软件位置：该成员归属「应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。」组件，是该组件在软件运行流程中的具体实现。
        private void TransparentWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is Window window)
            {
                EnableBlur(window);
            }
        }

        
        
        // 代码作用：无边框窗口的拖动入口；仅在鼠标左键按下时调用 Window.DragMove，让用户可拖动窗口。
        // 软件位置：该成员归属「应用程序入口与 Windows 窗口外观适配层：封装系统级模糊背景、圆角窗口、程序运行目录定位，以及窗口拖动等基础行为。」组件，是该组件在软件运行流程中的具体实现。
        private void BorderMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is Grid b && e.ChangedButton == MouseButton.Left && e.LeftButton == MouseButtonState.Pressed)
            {
                Window.GetWindow(b).DragMove();
            }
        }
    }
}
