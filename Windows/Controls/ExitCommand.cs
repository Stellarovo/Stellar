using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;



// 文件职责：托盘菜单退出命令：实现 WPF ICommand，使系统托盘菜单能够执行应用退出操作。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows.Controls
{
    
    // 类型说明：托盘退出命令实现；CanExecute 始终允许执行，Execute 调用应用退出流程。
    public class ExitCommand : ICommand
    {
        public event EventHandler CanExecuteChanged;

        
        
        // 代码作用：告知 WPF 命令系统该托盘菜单命令当前始终可执行。
        // 软件位置：该成员归属「托盘菜单退出命令：实现 WPF ICommand，使系统托盘菜单能够执行应用退出操作。」组件，是该组件在软件运行流程中的具体实现。
        public bool CanExecute(object parameter)
        {
            return true;
        }

        
        
        // 代码作用：执行退出动作，关闭 Stellar 应用程序。
        // 软件位置：该成员归属「托盘菜单退出命令：实现 WPF ICommand，使系统托盘菜单能够执行应用退出操作。」组件，是该组件在软件运行流程中的具体实现。
        public void Execute(object parameter)
        {
            Process.GetCurrentProcess().CloseMainWindow();
            Application.Current.Shutdown();
        }
    }
}
