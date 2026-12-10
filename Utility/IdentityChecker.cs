using StellarWatch.Models;
using StellarWatch.Utility;
using System;
using System.ServiceProcess;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Linq.Expressions;



// 文件职责：身份与运行环境检查组件：保存当前应用的访问级别信息，并声明 Windows 原生检查接口；当前访问级别由 CheckSubs 设置。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：当前运行身份信息容器；持有名称、访问级别和运行期数据，启动流程会读取这些字段决定主界面行为。
    public class IdentityChecker
    {
        // 成员说明：上次身份文本缓存：身份检查类保留的内部字符串字段，当前流程未在 CheckSubs 中更新。
        string last = string.Empty;
        // 成员说明：应用身份名称：用于主窗口标题和日志标识，当前 CheckSubs 会把它设为 Stellar。
        public string Name { get; set; } = "null";
        // 成员说明：访问级别：主窗口按该枚举决定部分调试入口或受限功能的可见性。
        public AccessType Type { get; set; }
        // 成员说明：剩余时间属性：当前固定返回极长有效期，作为旧订阅/授权模型兼容字段。
        public TimeSpan TimeLeft => TimeSpan.FromDays(9999);
        // 成员说明：运行环境数据容器：承载调试器及其他环境标记枚举，供运行身份检查逻辑使用。
        RuntimeData data;

        
        
        // 代码作用：创建运行期数据容器；启动窗口将通过 IdentityChecker 获取应用名称与访问级别。
        // 软件位置：该成员归属「身份与运行环境检查组件：保存当前应用的访问级别信息，并声明 Windows 原生检查接口；当前访问级别由 CheckSubs 设置。」组件，是该组件在软件运行流程中的具体实现。
        public IdentityChecker()
        {
            data = new RuntimeData();
        }

        
        // 类型说明：运行环境检测结果的标记定义容器；枚举用于区分调试器、虚拟机、驱动及其他环境特征。
        public class RuntimeData
        {
            [Flags]
            
            // 类型说明：调试环境检查结果位标志；每一位代表一种检测类别或检测失败状态。
            public enum DebugTags
            {
                FAILED = -1,
                DIAG = 1,
                REMOTE = 2,
                API = 4,
                NT_FLAGS = 8,
                NT_PORT = 16,
                NT_HANDLE = 32,
                CLOSE_INVALID = 64,
                CLOSE_PROTECTED = 128,
                ANTI_ATTACH = 256,
            }
            [Flags]
            
            // 类型说明：其他环境检查结果位标志；用于标记硬件断点、驱动、沙箱、虚拟机和模拟环境等特征。
            public enum MiscTags
            {
                FAILED = -1,
                HW_BREAKS = 1,
                HIDE_THREADS = 2,
                DRIVERS_UNSIGNED = 4,
                DRIVERS_TEST = 8,
                DRIVERS_KERNEL = 16,
                SANDBOXIE = 32,
                SANDBOX_COMODO = 64,
                SANDBOX_QIHOO = 128,
                SANDBOX_CUCKOO = 256,
                EMULATION = 512,
                WINE = 1024,
                BAD_INSTRUCTIONS = 2048,
                BLACKLIST_USERNAME = 4096,
                VM_WAREBOX = 8192,
                VM_KVM = 16384,
                VM_PORTS = 16384 * 2,
                VM_HYPERV = 16384 * 4,
                VM_FILES = 16384 * 8,
                NO_LOADER = 16384 * 16,
            }
        }

        
        
        // 代码作用：设置当前实现使用的身份名称和 Debug 访问级别；当前代码并未在此处执行外部订阅校验。
        // 软件位置：该成员归属「身份与运行环境检查组件：保存当前应用的访问级别信息，并声明 Windows 原生检查接口；当前访问级别由 CheckSubs 设置。」组件，是该组件在软件运行流程中的具体实现。
        public void CheckSubs()
        {
            
            Name = "Stellar";
            Type = AccessType.Debug;
            
        }
        
        
        // 类型说明：应用访问等级枚举；主窗口会依据等级显示或隐藏部分调试/日志入口。
        public enum AccessType
        {
            Free = 0,
            Lite = 1,
            Basic = 2,
            Full = 3,
            Debug = 4
        }

        // 常量与原生标志定义：集中存放系统信息查询类别和线程上下文标志，供后续 Windows API 调用传参。
        #region DEFINITIONS
        private static uint SystemCodeIntegrityInformation = 0x67;
        const long CONTEXT_DEBUG_REGISTERS = 0x00010000L | 0x00000010L;
        internal readonly object Calc;
        #endregion

        // Windows 原生接口声明：通过 P/Invoke 连接 ntdll、kernel32 和 user32，用于进程、线程、模块、窗口及调试环境信息查询。
        #region IMPORTS
        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：代码完整性状态查询接口：调用 ntdll 查询系统 Code Integrity 配置，结果写入 SYSTEM_CODEINTEGRITY_INFORMATION 结构。
        private static extern uint NtQuerySystemInformation(uint SystemInformationClass, ref Structs.SYSTEM_CODEINTEGRITY_INFORMATION SystemInformation, uint SystemInformationLength, out uint ReturnLength);

        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：内核调试器状态查询接口：同名重载将结果写入 SYSTEM_KERNEL_DEBUGGER_INFORMATION，用于查询内核调试器是否存在/启用。
        private static extern uint NtQuerySystemInformation(uint SystemInformationClass, ref Structs.SYSTEM_KERNEL_DEBUGGER_INFORMATION SystemInformation, uint SystemInformationLength, out uint ReturnLength);

        [DllImport("ntdll.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        // 成员说明：Unicode 字符串初始化接口：把托管字符串转换为 Windows UNICODE_STRING 结构，供 ntdll 原生函数使用。
        private static extern void RtlInitUnicodeString(out Structs.UNICODE_STRING DestinationString, string SourceString);

        [DllImport("ntdll.dll", SetLastError = true, CharSet = CharSet.Ansi)]
        // 成员说明：字符串编码转换接口：把 UNICODE_STRING 转成 ANSI_STRING，供需要 ANSI 参数的原生加载器函数调用。
        private static extern void RtlUnicodeStringToAnsiString(out Structs.ANSI_STRING DestinationString, Structs.UNICODE_STRING UnicodeString, bool AllocateDestinationString);

        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：模块句柄查询接口：由 ntdll 加载器按库名称取得已加载 DLL 的句柄。
        private static extern uint LdrGetDllHandle([MarshalAs(UnmanagedType.LPWStr)] string DllPath, [MarshalAs(UnmanagedType.LPWStr)] string DllCharacteristics, Structs.UNICODE_STRING LibraryName, ref IntPtr DllHandle);

        [DllImport("ntdll.dll", SetLastError = true, CharSet = CharSet.Ansi)]
        // 成员说明：导出函数地址查询接口：按函数名或序号从 DLL 模块中查找原生函数入口地址。
        private static extern uint LdrGetProcedureAddress(IntPtr Module, Structs.ANSI_STRING ProcedureName, ushort ProcedureNumber, out IntPtr FunctionHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：句柄标志设置接口：修改 Windows HANDLE 的继承等标记。
        private static extern bool SetHandleInformation(IntPtr hObject, uint dwMask, uint dwFlags);

        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：原生句柄关闭接口：通过 ntdll 关闭指定内核对象句柄。
        private static extern bool NtClose(IntPtr Handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：互斥体创建接口：创建或打开命名 Mutex，可用于进程实例互斥。
        private static extern IntPtr CreateMutexA(IntPtr lpMutexAttributes, bool bInitialOwner, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：本地调试器检测接口：查询当前进程是否被用户态调试器附加。
        private static extern bool IsDebuggerPresent();

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：远程调试器检测接口：查询指定进程句柄对应进程是否存在调试器。
        private static extern bool CheckRemoteDebuggerPresent(IntPtr Handle, ref bool CheckBool);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：模块句柄接口：获取当前进程中指定已加载模块的句柄。
        private static extern IntPtr GetModuleHandle(string lib);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：导出函数解析接口：根据模块句柄和函数名取得函数指针。
        private static extern IntPtr GetProcAddress(IntPtr ModuleHandle, string Function);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：进程内存写入接口（SafeHandle 版本）：向目标进程指定地址写入字节数据。
        private static extern bool WriteProcessMemory(SafeHandle ProcHandle, IntPtr BaseAddress, byte[] Buffer, uint size, int NumOfBytes);

        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：线程信息设置接口：向 ntdll 提交线程信息类别及其参数。
        private static extern uint NtSetInformationThread(IntPtr ThreadHandle, uint ThreadInformationClass, IntPtr ThreadInformation, int ThreadInformationLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：线程打开接口：按线程 ID 和访问权限取得线程句柄。
        private static extern IntPtr OpenThread(uint DesiredAccess, bool InheritHandle, int ThreadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：系统运行计时接口：返回 Windows 启动后的毫秒计数，供时间异常检测函数比较。
        private static extern uint GetTickCount();

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：调试输出接口：向 Windows 调试输出通道写入 ANSI 文本。
        private static extern void OutputDebugStringA(string Text);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：当前线程伪句柄接口：取得调用线程的伪句柄，供线程上下文检查使用。
        private static extern IntPtr GetCurrentThread();

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：线程上下文读取接口：读取指定线程寄存器上下文，当前结构映射包含调试寄存器字段。
        private static extern bool GetThreadContext(IntPtr hThread, ref Structs.CONTEXT Context);

        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：进程信息查询接口：按不同输出结构重载读取进程基本信息或指定信息类别。
        private static extern uint NtQueryInformationProcess(SafeHandle hProcess, uint ProcessInfoClass, out uint ProcessInfo, uint nSize, uint ReturnLength);

        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：进程信息查询接口：按不同输出结构重载读取进程基本信息或指定信息类别。
        private static extern uint NtQueryInformationProcess(SafeHandle hProcess, uint ProcessInfoClass, out IntPtr ProcessInfo, uint nSize, uint ReturnLength);

        [DllImport("ntdll.dll", SetLastError = true)]
        // 成员说明：进程信息查询接口：按不同输出结构重载读取进程基本信息或指定信息类别。
        private static extern uint NtQueryInformationProcess(SafeHandle hProcess, uint ProcessInfoClass, ref Structs.PROCESS_BASIC_INFORMATION ProcessInfo, uint nSize, uint ReturnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：进程映像路径查询接口：读取指定进程对应的可执行文件路径。
        private static extern int QueryFullProcessImageNameA(SafeHandle hProcess, uint Flags, byte[] lpExeName, Int32[] lpdwSize);

        [DllImport("user32.dll", SetLastError = true)]
        // 成员说明：前台窗口查询接口：获取当前桌面前台窗口句柄。
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        // 成员说明：窗口标题长度查询接口：根据窗口句柄取得标题文本缓冲区所需长度。
        private static extern int GetWindowTextLengthA(IntPtr HWND);

        [DllImport("user32.dll", SetLastError = true)]
        // 成员说明：窗口标题读取接口：把指定窗口标题复制到 ANSI 字符串缓冲区。
        private static extern int GetWindowTextA(IntPtr HWND, StringBuilder WindowText, int nMaxCount);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：进程内存写入接口（SafeHandle 版本）：向目标进程指定地址写入字节数据。
        private static extern bool WriteProcessMemory(IntPtr ProcHandle, IntPtr BaseAddress, byte[] Buffer, uint size, int NumOfBytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：关键进程状态查询接口：检查指定进程是否被系统标记为关键进程。
        private static extern bool IsProcessCritical(IntPtr Handle, ref bool BoolToCheck);

        [DllImport("kernel32.dll", SetLastError = true)]
        // 成员说明：进程缓解策略设置接口：向 Windows 设置进程签名验证等缓解策略结构。
        static extern bool SetProcessMitigationPolicy(int policy, ref Structs.PROCESS_MITIGATION_BINARY_SIGNATURE_POLICY lpBuffer, int size);
        #endregion

        // 调试环境检查方法区：封装基于 Windows 系统状态的调试器/时间特征检查函数。
        #region DEBUG
        
        
        // 代码作用：通过前后两次读取系统 TickCount 的耗时差异，返回一个简单的时间异常检测结果。
        // 软件位置：该成员归属「身份与运行环境检查组件：保存当前应用的访问级别信息，并声明 Windows 原生检查接口；当前访问级别由 CheckSubs 设置。」组件，是该组件在软件运行流程中的具体实现。
        public static bool GetTickCountAntiDebug()
        {
            uint Start = GetTickCount();
            return (GetTickCount() - Start) > 0x10;
        }
        #endregion

        // 其他进程检查接口区：保留进程信息设置类的 ntdll 原生方法声明。
        #region MISC
        [DllImport("ntdll.dll")]
        // 成员说明：进程信息设置接口：向 ntdll 提交进程信息类别及相应数值参数。
        private static extern int NtSetInformationProcess(IntPtr process, int process_cass, ref int process_value, int length);
        #endregion
    }
}
