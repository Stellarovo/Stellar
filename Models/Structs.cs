using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;



// 文件职责：Windows 原生结构体映射：定义与系统 API 交互时需要按内存布局传递的进程、线程、调试与字符串结构。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Models
{
    
    // 类型说明：Windows 原生 API 互操作结构定义集合；字段布局必须与系统定义一致，供 P/Invoke 封送数据使用。
    class Structs
    {
        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：线程上下文调试寄存器结构映射，用于读取 Windows 线程上下文中的调试寄存器字段。
        public struct CONTEXT
        {
            public uint P1Home;
            public uint P2Home;
            public uint P3Home;
            public uint P4Home;
            public uint P5Home;
            public uint P6Home;
            public long ContextFlags;
            public uint Dr0;
            public uint Dr1;
            public uint Dr2;
            public uint Dr3;
            public uint Dr4;
            public uint Dr5;
            public uint Dr6;
            public uint Dr7;
        }

        
        // 类型说明：进程二进制签名缓解策略结构，向 Windows 进程缓解 API 传递签名限制选项。
        public struct PROCESS_MITIGATION_BINARY_SIGNATURE_POLICY
        {
            public uint MicrosoftSignedOnly;
        }

        [StructLayout(LayoutKind.Explicit)]
        
        // 类型说明：系统代码完整性状态结构，承载查询系统代码完整性配置时使用的长度和选项字段。
        public struct SYSTEM_CODEINTEGRITY_INFORMATION
        {
            [FieldOffset(0)]
            public ulong Length;

            [FieldOffset(4)]
            public uint CodeIntegrityOptions;
        }

        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：进程基本信息结构映射，包含 PEB 地址、进程 ID 和父进程 ID 等原生字段。
        public struct PROCESS_BASIC_INFORMATION
        {
            internal IntPtr Reserved1;
            internal IntPtr PebBaseAddress;
            internal IntPtr Reserved2_0;
            internal IntPtr Reserved2_1;
            internal IntPtr UniqueProcessId;
            internal IntPtr InheritedFromUniqueProcessId;
        }

        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：系统内核调试器状态结构，表示内核调试器是否启用及是否不存在。
        public struct SYSTEM_KERNEL_DEBUGGER_INFORMATION
        {
            [MarshalAs(UnmanagedType.U1)]
            public bool KernelDebuggerEnabled;

            [MarshalAs(UnmanagedType.U1)]
            public bool KernelDebuggerNotPresent;
        }

        [StructLayout(LayoutKind.Sequential)]
        
        // 类型说明：Windows UNICODE_STRING 结构映射，使用长度和缓冲区指针描述 Unicode 字符串。
        public struct UNICODE_STRING
        {
            public ushort Length;
            public ushort MaximumLength;
            public IntPtr Buffer;
        }

        
        // 类型说明：Windows ANSI_STRING 结构映射，使用长度和缓冲区字段描述 ANSI 字符串。
        public struct ANSI_STRING
        {
            public short Length;
            public short MaximumLength;
            public string Buffer;
        }
    }
}
