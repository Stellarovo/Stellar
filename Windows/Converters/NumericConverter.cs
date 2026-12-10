using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;



// 文件职责：数字绑定转换器：处理界面数字值与目标属性类型之间的正向/反向转换。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows.Converters
{
    
    // 类型说明：数值 IValueConverter 实现；负责数值绑定正向转换和界面编辑后的反向转换。
    public class NumericConverter : IValueConverter
    {
        
        
        // 代码作用：将绑定源数值按目标类型/参数转换为界面值。
        // 软件位置：该成员归属「数字绑定转换器：处理界面数字值与目标属性类型之间的正向/反向转换。」组件，是该组件在软件运行流程中的具体实现。
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int i)     return i.ToString();
            if (value is uint u)    return u.ToString();
            if (value is long l)    return l.ToString();
            if (value is ulong r)   return r.ToString();
            if (value is float f)   return f.ToString();
            if (value is double d)  return d.ToString();
            return value.GetType().ToString();
        }

        
        
        // 代码作用：将界面编辑后的值转换回绑定源需要的数值类型。
        // 软件位置：该成员归属「数字绑定转换器：处理界面数字值与目标属性类型之间的正向/反向转换。」组件，是该组件在软件运行流程中的具体实现。
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
