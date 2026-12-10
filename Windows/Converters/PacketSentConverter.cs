using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;



// 文件职责：数据包发送状态转换器：将数据包是否已发送的布尔状态映射为界面显示值。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows.Converters
{
    
    // 类型说明：数据包发送状态 IValueConverter 实现；把 IsSent 状态转换为界面显示值。
    public class PacketSentConverter : IValueConverter
    {
        
        
        // 代码作用：将 Packet.IsSent 状态转换为界面使用的显示值。
        // 软件位置：该成员归属「数据包发送状态转换器：将数据包是否已发送的布尔状态映射为界面显示值。」组件，是该组件在软件运行流程中的具体实现。
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool sent) return sent ? "Sent" : "Block";
            return value.GetType().ToString();
        }

        
        
        // 代码作用：提供从界面绑定目标回写发送状态的转换入口。
        // 软件位置：该成员归属「数据包发送状态转换器：将数据包是否已发送的布尔状态映射为界面显示值。」组件，是该组件在软件运行流程中的具体实现。
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
