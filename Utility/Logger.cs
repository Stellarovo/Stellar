using StellarWatch.Controls;
using StellarWatch.Database;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

using static System.Net.Mime.MediaTypeNames;



// 文件职责：日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch
{
    
    // 类型说明：统一日志入口；根据 Enabled 开关把不同级别的消息转换为 DbLog 并异步存入数据库。
    public static class Logger
    {
        public static bool Enabled = false;
        
        
        // 代码作用：统一写日志的底层方法；Enabled 为 false 时不产生数据库写入，否则异步创建上下文并保存 DbLog。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        private static void Log(string text, LogLevel level)
        {
            if (!Enabled) return;

            
            Task.Run(async () =>
            {
                using var db = new StellarDBC();
                db.ChangeTracker.AutoDetectChangesEnabled = false;
                db.Log.Add(new DbLog() { Text = text, CreatedAt = DateTime.Now, Type = level });
                await db.SaveChangesAsync();
            });
        }

        
        
        // 代码作用：把按键组合记为 Keypresses 类型日志，供可选的快捷键审计记录使用。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        public static void Key(string text)
        {
            Log(text, LogLevel.Keypresses);
        }

        
        
        // 代码作用：写入 Debug 级别日志，主要记录网络包处理和内部流程诊断。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        public static void Debug(string text)
        {
            Log(text, LogLevel.Debug);
        }

        
        
        // 代码作用：写入 Info 级别日志，主要记录模块或程序的正常状态变化。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        public static void Info(string text)
        {
            Log(text, LogLevel.Info);
        }

        
        
        // 代码作用：写入 Warning 级别日志，记录可恢复但需要关注的异常状态。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        public static void Warning(string text)
        {
            Log(text, LogLevel.Warning);
        }

        
        
        // 代码作用：把异常类型、消息、堆栈和附加说明组合成文本，再交由字符串错误日志入口写入。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        public static void Error(Exception ex, string additionalInfo = null)
        {
            var message =
                $"{additionalInfo ?? string.Empty}\n" +
                $"\n{ex.GetType()}:{ex.Message}\n" +
                $"\n{ex.StackTrace}";

            Error(message.SplitLinesOnLimit(1024)[0]);
        }

        
        
        // 代码作用：写入 Error 级别日志，并将文本限制在单行长度上限内。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        public static void Error(string text)
        {
            Log(text.SplitLinesOnLimit(1024)[0], LogLevel.Error);
        }

        
        
        // 代码作用：写入 Fatal 级别日志，表示严重故障信息。
        // 软件位置：该成员归属「日志门面：统一提供调试、信息、警告、错误、致命错误和按键日志入口，并将启用的日志异步写入数据库。」组件，是该组件在软件运行流程中的具体实现。
        public static void Fatal(string text)
        {
            Log(text, LogLevel.Fatal);
        }
    }
}
