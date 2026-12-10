using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;



// 文件职责：数据包方向转换器：将布尔方向状态转换为界面使用的方向值。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows.Converters
{
    
    // 类型说明：数据包方向 IValueConverter 实现；把方向布尔值转换为 XAML 目标属性需要的值。
    public class PacketDirectionBoolConverter : IValueConverter
    {
        
        
        // 代码作用：将数据包方向布尔值转换为 XAML 绑定目标需要的显示值。
        // 软件位置：该成员归属「数据包方向转换器：将布尔方向状态转换为界面使用的方向值。」组件，是该组件在软件运行流程中的具体实现。
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool dir) return dir ? "In" : "Out";
            return value.GetType().ToString();
        }

        
        
        // 代码作用：将界面方向值反向转换为数据模型中的布尔方向状态。
        // 软件位置：该成员归属「数据包方向转换器：将布尔方向状态转换为界面使用的方向值。」组件，是该组件在软件运行流程中的具体实现。
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
