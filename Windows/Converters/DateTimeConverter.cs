using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;



// 文件职责：日期时间绑定转换器：把绑定中的 DateTime 值转换为界面文本，并定义反向转换入口。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows.Converters
{
    
    // 类型说明：日期时间 IValueConverter 实现；用于把 DateTime 绑定值转成显示文本。
    public class DateTimeToStringConverter : IValueConverter
    {
        
        
        // 代码作用：把绑定源 DateTime 转换为界面所需的字符串显示格式。
        // 软件位置：该成员归属「日期时间绑定转换器：把绑定中的 DateTime 值转换为界面文本，并定义反向转换入口。」组件，是该组件在软件运行流程中的具体实现。
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DateTime dateTime) return dateTime.ToString("dd/MM HH:mm:ss.fff");
            return value.GetType().ToString();
        }

        
        
        // 代码作用：定义从界面文本回写 DateTime 的转换入口；具体解析规则以方法实现为准。
        // 软件位置：该成员归属「日期时间绑定转换器：把绑定中的 DateTime 值转换为界面文本，并定义反向转换入口。」组件，是该组件在软件运行流程中的具体实现。
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
