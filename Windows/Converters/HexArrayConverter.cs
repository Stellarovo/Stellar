using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;



// 文件职责：字节数组十六进制转换器：用于日志界面把数据包字节内容显示为十六进制文本。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows.Converters
{
    
    // 类型说明：字节数组 IValueConverter 实现；将原始 byte[] 转换为日志窗口可读的十六进制文本。
    public class HexArrayConverter : IValueConverter
    {
        
        
        // 代码作用：把 byte[] 数据转换成十六进制文本，供数据包负载列显示。
        // 软件位置：该成员归属「字节数组十六进制转换器：用于日志界面把数据包字节内容显示为十六进制文本。」组件，是该组件在软件运行流程中的具体实现。
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is byte[] bytes) return bytes.ToHexString().ToUpper();
            return value.GetType().ToString();
        }

        
        
        // 代码作用：提供从绑定目标值反向转换为字节数组的入口。
        // 软件位置：该成员归属「字节数组十六进制转换器：用于日志界面把数据包字节内容显示为十六进制文本。」组件，是该组件在软件运行流程中的具体实现。
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
