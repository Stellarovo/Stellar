using StellarWatch.Database;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;



// 文件职责：日志级别转换器：把数据库日志级别转换为界面可显示的文本或目标值。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows.Converters
{
    
    // 类型说明：日志级别 IValueConverter 实现；供 XAML 把 LogLevel 值转换成展示层使用的形式。
    public class LogLevelConverter : IValueConverter
    {
        
        
        // 代码作用：把 LogLevel 枚举转换为 XAML 绑定目标使用的展示值。
        // 软件位置：该成员归属「日志级别转换器：把数据库日志级别转换为界面可显示的文本或目标值。」组件，是该组件在软件运行流程中的具体实现。
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is LogLevel type) return type.ToString();
            return value.GetType().ToString();
        }

        
        
        // 代码作用：提供从界面绑定值反向还原 LogLevel 的入口。
        // 软件位置：该成员归属「日志级别转换器：把数据库日志级别转换为界面可显示的文本或目标值。」组件，是该组件在软件运行流程中的具体实现。
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
