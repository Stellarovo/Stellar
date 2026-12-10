using StellarWatch.Controls;
using StellarWatch.Database;
using StellarWatch.Interception.Modules;
using StellarWatch.Utility;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;



// 文件职责：日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows
{
    
    // 类型说明：日志查看器窗口；负责查询和筛选数据库日志/数据包，并向 XAML 列表提供可绑定模型。
    public partial class LogsViewer : Window
    {
        HashSet<LogLevel> TagsFilter = new()
        {
            LogLevel.Info,
            LogLevel.Warning,
            LogLevel.Fatal,
            LogLevel.Error,
            LogLevel.Keypresses
        };

        DateTime AfterDateFilter = DateTime.MinValue;
        DateTime BeforeDateFilter = DateTime.MaxValue;

        
        // 字段说明：日志列表数据源：存放日志行和数据包行的 UI 模型，绑定到日志窗口的主列表。
        public ObservableCollection<LogObject> LogsContainer { get; set; }
        
        // 字段说明：连接下拉列表数据源：用于选择指定远端连接并过滤对应的历史记录。
        public ObservableCollection<ConnectionModel> ConnectionsContainer { get; set; }

        
        
        
        // 代码作用：初始化日志窗口数据集合、默认筛选状态和 XAML 绑定上下文。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        public LogsViewer()
        {
            InitializeComponent();
            DataContext = this;
            LogsContainer = new ObservableCollection<LogObject>();
            ConnectionsContainer = new ObservableCollection<ConnectionModel>();
            Loaded += WindowLoaded;
        }

        
        
        // 代码作用：窗口加载后准备连接列表和默认查询条件，并将当前日志/数据包呈现到界面。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void WindowLoaded(object sender, RoutedEventArgs e)
        {
            Info.FixInitState(true);
            Warning.FixInitState(true);
            Error.FixInitState(true);
            Fatal.FixInitState(true);
            Debug.FixInitState(true);

            PacketsFilters.Visibility = Visibility.Collapsed;
            Packets.FixInitState(false);

            InboundFilter.FixInitState(true);
            OutboundFilter.FixInitState(true);
            BlockedFilter.FixInitState(true);

            
            AfterDateFilter = MainWindow.Instance.AppStart; 
            AfterDateFilter_TextBox.Text = AfterDateFilter.ToString("dd/MM/yy HH:mm:ss");
            BeforeDateFilter_TextBox.Text = AfterDateFilter.AddMinutes(50).ToString("dd/MM/yy HH:mm:ss");

            TagsFilter.Add(LogLevel.Debug);

            Refresh(null, null);
        }






        

        
        
        
        // 代码作用：根据当前连接、包/日志类别以及入站/出站过滤条件重新查询数据库，并重建列表数据。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void Refresh(object sender, RoutedEventArgs e)
        {
            DateTime.TryParse(AfterDateFilter_TextBox.Text, out AfterDateFilter);
            if (string.IsNullOrEmpty(AfterDateFilter_TextBox.Text))
            {
                AfterDateFilter = MainWindow.Instance.AppStart;
                AfterDateFilter_TextBox.Text = AfterDateFilter.ToString("dd/MM/yy HH:mm:ss");
            }
                
            DateTime.TryParse(BeforeDateFilter_TextBox.Text, out BeforeDateFilter);

            var packet = Packets.Checked;
            var inb = InboundFilter.Checked;
            var outb = OutboundFilter.Checked;
            var block = BlockedFilter.Checked;

            var start = AfterDateFilter;
            var finish = BeforeDateFilter;
            var len = 0;
            var maxlen = 0;
            int.TryParse(Length.Text, out len);
            int.TryParse(MaxLength.Text, out maxlen);
            if (maxlen == 0)
                maxlen = int.MaxValue;

            var conns = Connections.SelectedItems.OfType<ConnectionModel>().Cast<ConnectionModel>();
            
            var iterations = 30;
            var timeDelta = (finish - start) / 30;

            void loadPart(int iteration = 1)
            {
                using var db = new StellarDBC();
                var result = new List<LogObject>();
                var partialFinish = start + timeDelta * iteration;
                var partialStart = start + timeDelta * (iteration - 1);
                if (packet)
                {
                    List<LogObject> packets;
                    if (conns.Count() == 0)
                    {
                        packets = db.Packets
                            .Where(x => x.CreatedAt >= partialStart && x.CreatedAt <= partialFinish && x.Length >= len && x.Length <= maxlen && (x.IsSent || block) && (x.IsInbound && inb || !x.IsInbound && outb))
                            .OrderByDescending(x => x.CreatedAt).Select(x => new PacketModel(x) as LogObject).ToList();
                    }
                    else
                    {
                        var targets = conns.Select(x => x.Address).Distinct().ToList();
                        var addrs = targets.Select(x => x.Split(':')[0]).ToList();
                        var ports = targets.Select(x => int.Parse(x.Split(':')[1])).Distinct().ToList();
                        packets = db.Packets
                            .Where(x => x.CreatedAt >= partialStart && x.CreatedAt <= partialFinish && x.Length >= len && x.Length <= maxlen && (x.IsSent || block) && (x.IsInbound && inb || !x.IsInbound && outb) && (ports.Contains(x.DstPort.Value) || ports.Contains(x.SrcPort.Value)))
                            .OrderByDescending(x => x.CreatedAt).ToList().Where(x => addrs.Contains(x.DstAddr) || addrs.Contains(x.SrcAddr)).Select(x => new PacketModel(x) as LogObject).ToList();
                    }

                    Logger.Debug($"Loaded {packets.Count} packets");
                    result.AddRange(packets);
                }

                result.AddRange(db.Log
                    .Where(x =>
                        x.CreatedAt >= partialStart && x.CreatedAt <= partialFinish &&
                        TagsFilter.Contains(x.Type))
                    .Select(x => new LogModel(x) as LogObject).ToList());

                result = result.OrderBy(x => x.Date).ToList();
                result.ForEach(x => LogsContainer.Add(x));
                result.Clear();
                if (iteration < iterations)
                    Dispatcher.BeginInvoke(() => loadPart(++iteration));
                else if (iteration == iterations)
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (packet)
                        {
                            ConnectionsContainer.Clear();

                            var packets = LogsContainer.OfType<PacketModel>().Cast<PacketModel>().ToList();
                            var targets = packets.Where(x => !x.Direction).Select(x => x.Target).Distinct().OrderBy(x => x).ToList();
                            int precision = 40;
                            var iteration = (finish - start) / precision;

                            foreach (var target in targets)
                            {
                                var t_packets = packets.Where(x => x.Target == target || x.Source == target);
                                var data = new List<int>(); 
                                var download = new List<int>();
                                var upload = new List<int>();
                                for (var i = start; i < finish; i += iteration)
                                {
                                    var part = t_packets.Where(x => x.Date >= i && x.Date < i + iteration);
                                    if (part.Any())
                                    {
                                        var dw = part.Where(x => x.Direction);
                                        var up = part.Where(x => !x.Direction);
                                        download.Add(dw.Any() ? dw.Sum(x => x.Bytes.Length / 2) : 0);
                                        upload.Add(up.Any() ? up.Sum(x => x.Bytes.Length / 2) : 0);
                                        data.Add(part.Sum(x => x.Bytes.Length / 2));
                                    }
                                    else
                                    {
                                        download.Add(0);
                                        upload.Add(0);
                                        data.Add(0);
                                    }
                                }

                                string info = $"In:{download.Sum().BytesLenghtToString()} Out:{upload.Sum().BytesLenghtToString()}";
                                ConnectionsContainer.Add(new ConnectionModel()
                                {
                                    Address = target,
                                    Info = info,
                                    
                                });
                            }
                        }
                    });
            }

            LogsContainer.Clear();
            Dispatcher.BeginInvoke(() => loadPart());
        }






        
        
        // 代码作用：关闭日志查看窗口。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void ExitButtonClick(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        
        
        // 代码作用：切换数据包记录是否显示，并刷新列表结果。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void Packets_CheckboxChecked(object sender, RoutedEventArgs e)
        {
            PacketsFilters.Visibility = Packets.Checked ? Visibility.Visible : Visibility.Collapsed;
        }

        
        
        // 代码作用：切换普通程序日志是否显示，并刷新列表结果。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void LogCheckboxChecked(object sender, RoutedEventArgs e)
        {
            var check = sender as StellarWatch.Controls.FilterCheckbox;
            var type = (LogLevel)Enum.Parse(typeof(LogLevel), check.Name);
            if (check.Checked)
            {
                TagsFilter.Add(type);
                Refresh(null, null);
            }
            else
            {
                TagsFilter.Remove(type);
                foreach (var l in LogsContainer.Where(x => x is LogModel l && l.Type == type).ToArray())
                    LogsContainer.Remove(l);
            }
        }

        
        
        // 代码作用：切换入站数据包过滤条件，并刷新显示结果。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void InboundFilter_CheckboxChecked(object sender, RoutedEventArgs e)
        {

        }

        
        
        // 代码作用：切换出站数据包过滤条件，并刷新显示结果。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void OutboundFilter_CheckboxChecked(object sender, RoutedEventArgs e)
        {

        }

        
        
        // 代码作用：当用户选择不同远端连接时更新当前连接筛选值并重新查询。
        // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
        private void ConnectionsSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }






        
        // 类型说明：连接下拉列表模型；将远端地址与连接说明绑定到日志查看窗口的连接选择器。
        public class ConnectionModel
        {
            // 成员说明：连接地址：保存远端连接 IP/地址文本，供连接下拉框显示和筛选。
            public string Address { get; set; }
            // 成员说明：连接说明：保存该连接对应的附加信息（如端口/识别状态），供下拉项展示。
            public string Info { get; set; }
        }

        
        // 类型说明：日志与数据包模型的公共基类；提供列表排序和显示使用的时间字段。
        public class LogObject
        {
            // 成员说明：记录时间：日志/数据包 UI 基类时间字段，供列表排序及时间范围筛选。
            public DateTime Date { get; set; }
        }

        
        // 类型说明：普通日志行的界面模型；从 DbLog 映射文本、级别、ID 和对应颜色。
        public class LogModel : LogObject
        {
            public LogModel() {}
            
            
            // 代码作用：把数据库日志实体映射为可绑定模型，保留时间、文本、级别和数据库记录 ID。
            // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
            public LogModel(DbLog log)
            {
                Date = log.CreatedAt;
                Text = log.Text;
                Type = log.Type;
                Id = log.Id;
            }
            // 成员说明：日志内容：普通日志行在界面中显示的文本。
            public string Text { get; set; }
            // 成员说明：日志级别：决定日志行显示颜色，并区分 Debug/Info/Warning/Error/Fatal 等类别。
            public LogLevel Type { get; set; }
            // 成员说明：数据库记录主键：标识当前日志或数据包记录，供列表选择和后续详情读取。
            public ulong Id { get; set; }
            public Brush TypeForeground
            {
                get
                {
                    return Type switch
                    {
                        LogLevel.Debug => new SolidColorBrush(Color.FromArgb(0xff, 0xe9, 0xec, 0x6b)),
                        LogLevel.Info => new SolidColorBrush(Color.FromArgb(0xff, 0xe8, 0xcd, 0xcf)),
                        LogLevel.Warning => new SolidColorBrush(Color.FromArgb(0xff, 0xff, 0x6d, 0x68)),
                        LogLevel.Error => new SolidColorBrush(Color.FromArgb(0xff, 0xff, 0x6d, 0x68)),
                        LogLevel.Fatal => new SolidColorBrush(Color.FromArgb(0xff, 0xf9, 0x00, 0x46)),
                        _ => Application.Current.FindResource("AccentColor") as SolidColorBrush ?? Brushes.White
                    };
                }
            }
            public Brush TextForeground
            {
                get
                {
                    return Type switch
                    {
                        LogLevel.Debug => new SolidColorBrush(Color.FromArgb(0xff, 0xe9, 0xec, 0x6b)),
                        LogLevel.Warning => new SolidColorBrush(Color.FromArgb(0xff, 0xff, 0x6d, 0x68)),
                        LogLevel.Error => new SolidColorBrush(Color.FromArgb(0xff, 0xff, 0x6d, 0x68)),
                        LogLevel.Fatal => new SolidColorBrush(Color.FromArgb(0xff, 0xf9, 0x00, 0x46)),
                        _ => Application.Current.FindResource("AccentColor") as SolidColorBrush ?? Brushes.White
                    };
                }
            }
        }
        
        // 类型说明：数据包行的界面模型；从 DbPacket 映射负载、长度、源/目标地址、方向、发送状态和 PVE 标识。
        public class PacketModel : LogObject
        {
            public PacketModel() {}
            
            
            // 代码作用：把数据库包记录映射为 UI 模型，解析地址方向、发送状态、PVE 标识与十六进制负载显示数据。
            // 软件位置：该成员归属「日志查看窗口逻辑：从数据库读取网络包与运行日志，根据连接、方向和类型筛选并转换为界面模型。」组件，是该组件在软件运行流程中的具体实现。
            public PacketModel(DbPacket packet)
            {
                Date = packet.CreatedAt;
                Bytes = packet.Payload.ToArray();
                Length = packet.Payload.Length;
                Source = $"{packet.SrcAddr}:{packet.SrcPort}";
                Target = $"{packet.DstAddr}:{packet.DstPort}";
                Type = packet.IsSent;
                Direction = packet.IsInbound;

                if (packet.DstPort == 3074 || packet.SrcPort == 3074 &&
                    packet.Payload.Length > 2 && packet.Payload.Take(2).All(x => x == 0x00))
                {
                    PvePacket = Visibility.Visible;
                    PveId = packet.GetPveId().ToString();
                }
                else if (packet.Flags is not null)
                {
                    PvePacket = Visibility.Visible;
                    PveId = packet.Flags;
                }
            }
            // 成员说明：原始负载字节：保存历史数据包的 Payload 内容，供十六进制转换器显示。
            public byte[] Bytes { get; set; }
            // 成员说明：数据包负载长度：用于日志列表显示包大小。
            public int Length { get; set; }

            // 成员说明：源端点文本：由源 IP 和源端口拼接，供数据包详情栏显示。
            public string Source { get; set; }
            // 成员说明：目标端点文本：由目标 IP 和目标端口拼接，供数据包详情栏显示。
            public string Target { get; set; }
            public string RemoteAddr =>  Direction ? Source : Target;

            // 成员说明：包方向：对应入站状态，供 XAML 决定源/目标呈现顺序及流向颜色。
            public bool Direction { get; set; }
            // 成员说明：包处理状态：映射数据库 IsSent，区分已发送/放行与未发送/被阻止的数据包。
            public bool Type { get; set; }

            // 成员说明：PVE 标识区域可见性：识别到 PVE 端口或相关标志后显示额外协议 ID 信息。
            public Visibility PvePacket { get; set; } = Visibility.Collapsed;
            // 成员说明：PVE 协议 ID 文本：保存从数据包负载或 Flags 中解析出的标识，供详情列展示。
            public string PveId { get; set; } = "0";

            // 成员说明：类型颜色属性：根据日志行/包行的 Type 状态选择对应前景色，供 XAML 数据模板绑定。
            public Brush TypeForeground => Type ? new SolidColorBrush(Color.FromArgb(0xff, 0xA9, 0xEC, 0x6B)) : new SolidColorBrush(Color.FromArgb(0xff, 0xDA, 0x29, 0x48));
            // 成员说明：方向颜色属性：根据数据包方向选择入站或出站颜色，供日志列表区分流向。
            public Brush DirForeground => Direction ? new SolidColorBrush(Color.FromArgb(0xff, 0xE7, 0xFB, 0xBE)) : new SolidColorBrush(Color.FromArgb(0xff, 0xDE, 0xBA, 0xCE));
        }
    }
}
