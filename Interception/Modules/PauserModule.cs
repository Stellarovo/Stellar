using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;



// 文件职责：游戏进程暂停模块：通过 Windows 线程 API 暂停或恢复 Destiny 2 进程中的线程。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Interception.Modules
{
    
    // 类型说明：进程暂停模块主体；不订阅网络 Provider，而是通过枚举游戏进程线程实现暂停和恢复。
    internal class PauserModule : PacketModuleBase
    {
        
        
        // 代码作用：初始化进程暂停模块的图标和界面说明；该模块不使用端口 Provider。
        // 软件位置：该成员归属「游戏进程暂停模块：通过 Windows 线程 API 暂停或恢复 Destiny 2 进程中的线程。」组件，是该组件在软件运行流程中的具体实现。
        public PauserModule() : base("GamePauser", true)
        {
            Icon = System.Windows.Application.Current.FindResource("PauseIcon") as Geometry;
            Description =
@"冻结游戏进程

使用Windows系统组件 暂停游戏
该功能大多用于阻止加入友军
在加入友军剩余2秒时勾住10秒
该功能同样可用于KF躲避Oryx召唤暗影";
        }

        
        
        // 代码作用：切换游戏暂停状态；查找 destiny2 进程，找到后暂停或恢复线程，未找到时复位开关并记录警告。
        // 软件位置：该成员归属「游戏进程暂停模块：通过 Windows 线程 API 暂停或恢复 Destiny 2 进程中的线程。」组件，是该组件在软件运行流程中的具体实现。
        public override void Toggle()
        {
            IsActivated = !IsActivated;
            var p = Process.GetProcessesByName("destiny2");
            if (p.Length == 0)
            {
                IsActivated = false;
                Logger.Warning($"{Name}: Did not find game process");
                return;
            }

            if (IsActivated)
            {
                SuspendProcess(p[0]);
            }
            else
            {
                ResumeProcess(p[0]);
            }
        }

        
        
        // 代码作用：遍历目标进程的线程，使用 OpenThread 获取暂停权限后调用 SuspendThread，完成后关闭线程句柄。
        // 软件位置：该成员归属「游戏进程暂停模块：通过 Windows 线程 API 暂停或恢复 Destiny 2 进程中的线程。」组件，是该组件在软件运行流程中的具体实现。
        private static void SuspendProcess(Process p)
        {
            foreach (ProcessThread pT in p.Threads)
            {
                var pOpenThread = OpenThread(ThreadAccess.SUSPEND_RESUME, false, (uint)pT.Id);

                if (pOpenThread == IntPtr.Zero)
                    continue;

                SuspendThread(pOpenThread);
                CloseHandle(pOpenThread);
            }
        }

        
        
        // 代码作用：逐个打开目标进程线程，并循环调用 ResumeThread 直到挂起计数归零，最后释放线程句柄。
        // 软件位置：该成员归属「游戏进程暂停模块：通过 Windows 线程 API 暂停或恢复 Destiny 2 进程中的线程。」组件，是该组件在软件运行流程中的具体实现。
        public static void ResumeProcess(Process p)
        {
            if (p.ProcessName == string.Empty)
                return;

            foreach (ProcessThread pT in p.Threads)
            {
                IntPtr pOpenThread = OpenThread(ThreadAccess.SUSPEND_RESUME, false, (uint)pT.Id);

                if (pOpenThread == IntPtr.Zero)
                    continue;

                var suspendCount = 0;
                do
                {
                    suspendCount = ResumeThread(pOpenThread);
                } while (suspendCount > 0);

                CloseHandle(pOpenThread);
            }
        }

        [Flags]
        
        // 类型说明：OpenThread 所使用的线程访问权限标志；本模块需要 SUSPEND_RESUME 权限以暂停/恢复线程。
        public enum ThreadAccess : int
        {
            TERMINATE = (0x0001),
            SUSPEND_RESUME = (0x0002),
            GET_CONTEXT = (0x0008),
            SET_CONTEXT = (0x0010),
            SET_INFORMATION = (0x0020),
            QUERY_INFORMATION = (0x0040),
            SET_THREAD_TOKEN = (0x0080),
            IMPERSONATE = (0x0100),
            DIRECT_IMPERSONATION = (0x0200)
        }

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenThread(ThreadAccess dwDesiredAccess, bool bInheritHandle, uint dwThreadId);
        [DllImport("kernel32.dll")]
        static extern uint SuspendThread(IntPtr hThread);
        [DllImport("kernel32.dll")]
        static extern int ResumeThread(IntPtr hThread);
        [DllImport("kernel32", CharSet = CharSet.Auto, SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);
    }
}
