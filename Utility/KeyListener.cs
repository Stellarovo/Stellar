using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using static System.Runtime.CompilerServices.RuntimeHelpers;



// 文件职责：全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Utility
{
    
    // 类型说明：系统级键鼠监听器；在后台线程安装低级 Hook，并通过 Channel 将输入事件安全地转交给应用事件处理流程。
    public class KeyListener : IDisposable
    {
        // 键鼠 Hook 原生接口区：连接 user32/kernel32，完成状态查询、低级钩子注册/卸载和钩子链转发。
        #region DLL_IMPORT
        [DllImport("user32.dll")]
        // 成员说明：键盘状态查询接口：读取指定虚拟键当前状态，供键盘输入辅助判断。
        static extern Int16 GetKeyState(int vKey);
        [DllImport("user32.dll")]
        // 成员说明：异步键盘状态查询接口：读取指定虚拟键的即时按下状态。
        static extern ushort GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        // 成员说明：低级输入 Hook 安装接口：向 Windows 注册键盘/鼠标钩子及回调函数。
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelInputProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        // 成员说明：输入 Hook 卸载接口：移除已安装的系统级钩子，释放监听资源。
        static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        // 成员说明：钩子链转发接口：把当前输入消息继续交给后续 Hook 处理程序。
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        // 成员说明：模块句柄接口：取得当前进程模块句柄，作为 SetWindowsHookEx 的模块参数。
        static extern IntPtr GetModuleHandle(string lpModuleName);
        #endregion

        // Windows 输入消息常量区：定义键盘/鼠标 Hook 类型编号和按下、抬起、移动消息编号，回调据此区分事件。
        #region CONSTANTS
        // 成员说明：低级键盘 Hook 类型编号：告诉 SetWindowsHookEx 安装全局低级键盘钩子。
        const int WH_KEYBOARD_LL = 13;
        const int WM_SYSKEYDOWN = 0x0104;
        const int WM_SYSKEYUP = 0x0105;
        const int WM_KEYDOWN = 0x0100;
        const int WM_KEYUP = 0x0101;

        // 成员说明：低级鼠标 Hook 类型编号：告诉 SetWindowsHookEx 安装全局低级鼠标钩子。
        const int WH_MOUSE_LL = 14;
        const int WM_MOUSEMOVE = 0x0200;
        const int WM_LBUTTONDOWN = 0x0201;
        const int WM_LBUTTONUP = 0x0202;
        const int WM_RBUTTONDOWN = 0x0204;
        const int WM_RBUTTONUP = 0x0205;
        const int WM_MBUTTONDOWN = 0x0207;
        const int WM_MBUTTONUP = 0x0208;
        const int WM_XBUTTONDOWN = 0x020B;
        const int WM_XBUTTONUP = 0x020C;

        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：Windows 鼠标钩子坐标结构，记录屏幕坐标的 X/Y 整数值。
        public struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：Windows 低级鼠标钩子事件结构，包含坐标、扩展按键数据、标志、时间和额外信息。
        public struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }
        #endregion

        
        // 类型说明：内部键盘/鼠标事件模型；Keycode 标识具体按键，IsKeyUp 区分抬起事件和按下事件。
        struct KeyEvent
        {
            public Keycode Keycode;
            public bool IsKeyUp;
        }

        
        // 字段说明：输入事件通道：Hook 回调只负责快速写入事件，后台消费者再统一处理，避免在系统 Hook 回调中执行复杂逻辑。
        private static Channel<KeyEvent> _eventChannel = Channel.CreateUnbounded<KeyEvent>();

        // 低级 Hook 回调委托类型：其参数与 Windows 钩子回调 ABI 对应，分别由键盘和鼠标回调实例赋值。
        delegate IntPtr LowLevelInputProc(int nCode, IntPtr wParam, IntPtr lParam);
        
        
        // 代码作用：Windows 键盘低级 Hook 回调：提取虚拟键码和按下/抬起状态，写入 Channel 后继续传递系统钩子链。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        static IntPtr KeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0) return CallNextHookEx(_kbHook, nCode, wParam, lParam);

            var keycode = (Keycode)Marshal.ReadInt32(lParam);
            var type = wParam.ToInt32();
            var isKeyUp = type == WM_KEYUP || type == WM_SYSKEYUP;
            var keyEvent = new KeyEvent { Keycode = keycode, IsKeyUp = isKeyUp };

            _eventChannel.Writer.TryWrite(keyEvent);

            return CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        
        
        // 代码作用：Windows 鼠标低级 Hook 回调：把左右键、中键和侧键转换为 Keycode 事件；鼠标移动消息不作为快捷键输入。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        static IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0) return CallNextHookEx(_mouseHook, nCode, wParam, lParam);

            KeyEvent keyEvent;
            switch (wParam.ToInt32())
            {
                case WM_MOUSEMOVE: break;
                case WM_LBUTTONDOWN:
                    keyEvent = new KeyEvent { Keycode = Keycode.VK_LMB, IsKeyUp = false };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
                case WM_LBUTTONUP:
                    keyEvent = new KeyEvent { Keycode = Keycode.VK_LMB, IsKeyUp = true };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
                case WM_RBUTTONDOWN:
                    keyEvent = new KeyEvent { Keycode = Keycode.VK_RMB, IsKeyUp = false };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
                case WM_RBUTTONUP:
                    keyEvent = new KeyEvent { Keycode = Keycode.VK_RMB, IsKeyUp = true };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
                case WM_XBUTTONDOWN:
                    var mouseStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    var keycode = (mouseStruct.mouseData >> 16) == 1 ? Keycode.VK_M4 : Keycode.VK_M5;
                    keyEvent = new KeyEvent { Keycode = keycode, IsKeyUp = false };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
                case WM_XBUTTONUP:
                    var _mouseStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    var _keycode = (_mouseStruct.mouseData >> 16) == 1 ? Keycode.VK_M4 : Keycode.VK_M5;
                    keyEvent = new KeyEvent { Keycode = _keycode, IsKeyUp = true };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
                case WM_MBUTTONDOWN:
                    keyEvent = new KeyEvent { Keycode = Keycode.VK_MMB, IsKeyUp = false };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
                case WM_MBUTTONUP:
                    keyEvent = new KeyEvent { Keycode = Keycode.VK_MMB, IsKeyUp = true };
                    _eventChannel.Writer.TryWrite(keyEvent);
                    break;
            }

            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        // 成员说明：事件处理取消源：控制 Channel 消费任务在监听器释放时停止。
        private static CancellationTokenSource _cts = new CancellationTokenSource();
        
        
        // 代码作用：启动后台事件消费任务，顺序读取 Channel 中的键鼠事件并调用 RaiseEvent；单个事件异常只记日志不终止循环。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        private void StartEventProcessor()
        {
            Task.Run(async () =>
            {
                await foreach (var keyEvent in _eventChannel.Reader.ReadAllAsync(_cts.Token))
                {
                    try
                    {
                        RaiseEvent(keyEvent);
                    }
                    catch (Exception e)
                    {
                        Logger.Error(e, "at input handling");
                    }
                }
            });
        }

        
        
        // 代码作用：维护当前按下键集合；按下时去重并发布完整按键组合，抬起时从集合中移除对应键。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        static void RaiseEvent(KeyEvent keyEvent)
        {
            if (!keyEvent.IsKeyUp)
            {
                if (CurrentPressed.Contains(keyEvent.Keycode)) return;

                CurrentPressed.AddLast(keyEvent.Keycode);
                KeysPressed?.Invoke(new LinkedList<Keycode>(CurrentPressed.ToArray()));
                return;
            }

            CurrentPressed.Remove(keyEvent.Keycode);
        }

        // 成员说明：快捷键事件委托：定义按键组合事件的数据形式，参数为当前全部按下的 Keycode 集合。
        public delegate void KeysPressedEventHandler(LinkedList<Keycode> keycodes);
        
        // 字段说明：全局按键组合事件：每次新增按下键时向订阅者发布当前完整的按下键集合，模块据此匹配快捷键。
        public static event KeysPressedEventHandler KeysPressed;
        
        // 字段说明：当前按下键集合：保存尚未收到抬起消息的键，顺序对应事件到达顺序。
        public static LinkedList<Keycode> CurrentPressed = new ();
        
        
        // 代码作用：实例化监听器时立即安装键盘和鼠标低级 Hook。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        public KeyListener()
        {
            Hook();
        }
        ~KeyListener()
        {
            Dispose();
        }

        // 成员说明：键盘 Hook 句柄：保存成功安装的低级键盘钩子，卸载时传给 UnhookWindowsHookEx。
        static IntPtr _kbHook = IntPtr.Zero;
        // 成员说明：鼠标 Hook 句柄：保存成功安装的低级鼠标钩子。
        static IntPtr _mouseHook = IntPtr.Zero;
        // 成员说明：键盘回调委托根引用：防止低级 Hook 回调委托被 GC 回收。
        static LowLevelInputProc _kbCallback;
        // 成员说明：鼠标回调委托根引用：防止低级 Hook 回调委托被 GC 回收。
        static LowLevelInputProc _mouseCallback;
        
        
        // 代码作用：通过当前进程模块句柄安装指定类型的 Windows 低级输入 Hook。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        private static IntPtr SetHook(LowLevelInputProc proc, IntPtr hookId)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
                return SetWindowsHookEx((int)hookId, proc, GetModuleHandle(curModule.ModuleName), 0);
        }

        
        
        // 代码作用：创建两个后台消息线程分别安装键盘和鼠标 Hook，并启动统一事件处理任务。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        void Hook()
        {
            if (_kbCallback is null || _mouseCallback is null)
            {
                Thread keyboardHookThread = new Thread(() =>
                {
                    _kbCallback = KeyboardCallback;
                    _kbHook = SetHook(_kbCallback, new IntPtr(WH_KEYBOARD_LL));
                    Dispatcher.Run();
                });

                Thread mouseHookThread = new Thread(() =>
                {
                    _mouseCallback = MouseCallback;
                    _mouseHook = SetHook(_mouseCallback, new IntPtr(WH_MOUSE_LL));
                    Dispatcher.Run();
                });

                keyboardHookThread.IsBackground = true;
                mouseHookThread.IsBackground = true;

                keyboardHookThread.Start();
                mouseHookThread.Start();
                StartEventProcessor();
            }
        }

        
        
        // 代码作用：从 Windows 解除已安装的键盘和鼠标 Hook，阻止继续接收系统输入事件。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        void Unhook()
        {
            if (_kbCallback is not null && _mouseCallback is not null)
            {
                UnhookWindowsHookEx(_kbHook);
                UnhookWindowsHookEx(_mouseHook);
            }
        }

        
        
        // 代码作用：取消输入事件处理任务并解除系统 Hook，释放 CancellationTokenSource。
        // 软件位置：该成员归属「全局键鼠输入监听器：通过低级 Windows Hook 获取按键按下/抬起事件，转换为 Keycode 并统一分发给快捷键订阅者。」组件，是该组件在软件运行流程中的具体实现。
        public void Dispose()
        {
            Unhook();
            _cts.Cancel();
            _cts.Dispose();
        }
    }
}
