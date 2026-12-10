using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;



// 文件职责：虚拟按键码枚举：将 Windows 键盘和鼠标按键映射为统一 Keycode 值，供全局输入钩子与快捷键设置使用。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Utility
{
    
    // 类型说明：按键虚拟码枚举；数值采用 Windows Virtual-Key 编码，供低级键鼠 Hook 与模块快捷键列表共用。
    public enum Keycode : int
    {
        
        
        
        
        // 按键含义：鼠标左键，常用于游戏开火或界面左键操作。
        VK_LMB = 0x1,

        
        
        
        
        // 按键含义：鼠标右键。
        VK_RMB = 0x2,

        
        
        
        
        // 按键含义：Control-Break 中断键。
        VK_CANCEL = 0x3,

        
        
        
        
        // 按键含义：鼠标中键/滚轮按键。
        VK_MMB = 0x4,

        
        
        
        
        // 按键含义：鼠标侧键 4。
        VK_M4 = 0x05,

        
        
        
        
        // 按键含义：鼠标侧键 5。
        VK_M5 = 0x06,

        
        
        
        
        // 按键含义：退格键。
        VK_BACK = 0x8,

        
        
        
        
        // 按键含义：Tab 制表/焦点切换键。
        VK_TAB = 0x9,

        
        
        
        
        // 按键含义：数字键盘清除键。
        VK_CLEAR = 0x0C,

        
        
        
        
        // 按键含义：Enter 回车键。
        VK_RETURN = 0x0D,

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        
        // 按键含义：Pause 暂停键。
        VK_PAUSE = 0x13,

        
        
        
        
        // 按键含义：Caps Lock 大小写锁定键。
        VK_CAPS = 0x14,

        
        
        
        
        // 按键含义：Esc 退出/取消键。
        VK_ESC = 0x1B,

        
        
        
        
        // 按键含义：空格键。
        VK_SPACE = 0x20,

        
        
        
        
        // 按键含义：Page Up 向上翻页键。
        VK_PGUP = 0x21,

        
        
        
        
        // 按键含义：Page Down 向下翻页键。
        VK_PGDN = 0x22,

        
        
        
        
        // 按键含义：End 行尾/末尾键。
        VK_END = 0x23,

        
        
        
        
        // 按键含义：Home 行首/起始键。
        VK_HOME = 0x24,

        
        
        
        
        // 按键含义：键盘左方向键。
        VK_LEFT = 0x25,

        
        
        
        
        // 按键含义：键盘上方向键。
        VK_UP = 0x26,

        
        
        
        
        // 按键含义：键盘右方向键。
        VK_RIGHT = 0x27,

        
        
        
        
        // 按键含义：键盘下方向键。
        VK_DOWN = 0x28,

        
        
        
        
        // 按键含义：Select 选择键。
        VK_SELECT = 0x29,

        
        
        
        
        // 按键含义：Print 打印键。
        VK_PRINT = 0x2A,

        
        
        
        
        // 按键含义：Execute 执行键。
        VK_EXECUTE = 0x2B,

        
        
        
        
        // 按键含义：Print Screen 屏幕截图键。
        VK_SNAPSHOT = 0x2C,

        
        
        
        
        // 按键含义：Insert 插入键。
        VK_INS = 0x2D,

        
        
        
        
        // 按键含义：Delete 删除键。
        VK_DEL = 0x2E,

        
        
        
        
        // 按键含义：Help 帮助键。
        VK_HELP = 0x2F,

        
        
        
        
        // 按键含义：主键盘数字 0；数值为 Windows 虚拟键码 0x30，与数字键盘区的 VK_NUM* 不同。
        VK_0 = 0x30,

        
        
        
        
        // 按键含义：主键盘数字 1；数值为 Windows 虚拟键码 0x31，与数字键盘区的 VK_NUM* 不同。
        VK_1 = 0x31,

        
        
        
        
        // 按键含义：主键盘数字 2；数值为 Windows 虚拟键码 0x32，与数字键盘区的 VK_NUM* 不同。
        VK_2 = 0x32,

        
        
        
        
        // 按键含义：主键盘数字 3；数值为 Windows 虚拟键码 0x33，与数字键盘区的 VK_NUM* 不同。
        VK_3 = 0x33,

        
        
        
        
        // 按键含义：主键盘数字 4；数值为 Windows 虚拟键码 0x34，与数字键盘区的 VK_NUM* 不同。
        VK_4 = 0x34,

        
        
        
        
        // 按键含义：主键盘数字 5；数值为 Windows 虚拟键码 0x35，与数字键盘区的 VK_NUM* 不同。
        VK_5 = 0x35,

        
        
        
        
        // 按键含义：主键盘数字 6；数值为 Windows 虚拟键码 0x36，与数字键盘区的 VK_NUM* 不同。
        VK_6 = 0x36,

        
        
        
        
        // 按键含义：主键盘数字 7；数值为 Windows 虚拟键码 0x37，与数字键盘区的 VK_NUM* 不同。
        VK_7 = 0x37,

        
        
        
        
        // 按键含义：主键盘数字 8；数值为 Windows 虚拟键码 0x38，与数字键盘区的 VK_NUM* 不同。
        VK_8 = 0x38,

        
        
        
        
        // 按键含义：主键盘数字 9；数值为 Windows 虚拟键码 0x39，与数字键盘区的 VK_NUM* 不同。
        VK_9 = 0x39,

        
        
        
        
        // 按键含义：主键盘字母 A；数值为 Windows 虚拟键码 0x41。
        VK_A = 0x41,

        
        
        
        
        // 按键含义：主键盘字母 B；数值为 Windows 虚拟键码 0x42。
        VK_B = 0x42,

        
        
        
        
        // 按键含义：主键盘字母 C；数值为 Windows 虚拟键码 0x43。
        VK_C = 0x43,

        
        
        
        
        // 按键含义：主键盘字母 D；数值为 Windows 虚拟键码 0x44。
        VK_D = 0x44,

        
        
        
        
        // 按键含义：主键盘字母 E；数值为 Windows 虚拟键码 0x45。
        VK_E = 0x45,

        
        
        
        
        // 按键含义：主键盘字母 F；数值为 Windows 虚拟键码 0x46。
        VK_F = 0x46,

        
        
        
        
        // 按键含义：主键盘字母 G；数值为 Windows 虚拟键码 0x47。
        VK_G = 0x47,

        
        
        
        
        // 按键含义：主键盘字母 H；数值为 Windows 虚拟键码 0x48。
        VK_H = 0x48,

        
        
        
        
        // 按键含义：主键盘字母 I；数值为 Windows 虚拟键码 0x49。
        VK_I = 0x49,

        
        
        
        
        // 按键含义：主键盘字母 J；数值为 Windows 虚拟键码 0x4A。
        VK_J = 0x4A,

        
        
        
        
        // 按键含义：主键盘字母 K；数值为 Windows 虚拟键码 0x4B。
        VK_K = 0x4B,

        
        
        
        
        // 按键含义：主键盘字母 L；数值为 Windows 虚拟键码 0x4C。
        VK_L = 0x4C,

        
        
        
        
        // 按键含义：主键盘字母 M；数值为 Windows 虚拟键码 0x4D。
        VK_M = 0x4D,

        
        
        
        
        // 按键含义：主键盘字母 N；数值为 Windows 虚拟键码 0x4E。
        VK_N = 0x4E,

        
        
        
        
        // 按键含义：主键盘字母 O；数值为 Windows 虚拟键码 0x4F。
        VK_O = 0x4F,

        
        
        
        
        // 按键含义：主键盘字母 P；数值为 Windows 虚拟键码 0x50。
        VK_P = 0x50,

        
        
        
        
        // 按键含义：主键盘字母 Q；数值为 Windows 虚拟键码 0x51。
        VK_Q = 0x51,

        
        
        
        
        // 按键含义：主键盘字母 R；数值为 Windows 虚拟键码 0x52。
        VK_R = 0x52,

        
        
        
        
        // 按键含义：主键盘字母 S；数值为 Windows 虚拟键码 0x53。
        VK_S = 0x53,

        
        
        
        
        // 按键含义：主键盘字母 T；数值为 Windows 虚拟键码 0x54。
        VK_T = 0x54,

        
        
        
        
        // 按键含义：主键盘字母 U；数值为 Windows 虚拟键码 0x55。
        VK_U = 0x55,

        
        
        
        
        // 按键含义：主键盘字母 V；数值为 Windows 虚拟键码 0x56。
        VK_V = 0x56,

        
        
        
        
        // 按键含义：主键盘字母 W；数值为 Windows 虚拟键码 0x57。
        VK_W = 0x57,

        
        
        
        
        // 按键含义：主键盘字母 X；数值为 Windows 虚拟键码 0x58。
        VK_X = 0x58,

        
        
        
        
        // 按键含义：主键盘字母 Y；数值为 Windows 虚拟键码 0x59。
        VK_Y = 0x59,

        
        
        
        
        // 按键含义：主键盘字母 Z；数值为 Windows 虚拟键码 0x5A。
        VK_Z = 0x5A,

        
        
        
        
        // 按键含义：左 Windows 系统键。
        VK_LWIN = 0x5B,

        
        
        
        
        // 按键含义：右 Windows 系统键。
        VK_RWIN = 0x5C,

        
        
        
        
        // 按键含义：应用程序菜单键（通常用于打开右键菜单）。
        VK_APPS = 0x5D,

        
        
        
        
        // 按键含义：计算机睡眠键。
        VK_SLEEP = 0x5F,

        
        
        
        
        // 按键含义：数字键盘数字 0；数值为 Windows 虚拟键码 0x60，与主键盘数字键分开识别。
        VK_NUM0 = 0x60,

        
        
        
        
        // 按键含义：数字键盘数字 1；数值为 Windows 虚拟键码 0x61，与主键盘数字键分开识别。
        VK_NUM1 = 0x61,

        
        
        
        
        // 按键含义：数字键盘数字 2；数值为 Windows 虚拟键码 0x62，与主键盘数字键分开识别。
        VK_NUM2 = 0x62,

        
        
        
        
        // 按键含义：数字键盘数字 3；数值为 Windows 虚拟键码 0x63，与主键盘数字键分开识别。
        VK_NUM3 = 0x63,

        
        
        
        
        // 按键含义：数字键盘数字 4；数值为 Windows 虚拟键码 0x64，与主键盘数字键分开识别。
        VK_NUM4 = 0x64,

        
        
        
        
        // 按键含义：数字键盘数字 5；数值为 Windows 虚拟键码 0x65，与主键盘数字键分开识别。
        VK_NUM5 = 0x65,

        
        
        
        
        // 按键含义：数字键盘数字 6；数值为 Windows 虚拟键码 0x66，与主键盘数字键分开识别。
        VK_NUM6 = 0x66,

        
        
        
        
        // 按键含义：数字键盘数字 7；数值为 Windows 虚拟键码 0x67，与主键盘数字键分开识别。
        VK_NUM7 = 0x67,

        
        
        
        
        // 按键含义：数字键盘数字 8；数值为 Windows 虚拟键码 0x68，与主键盘数字键分开识别。
        VK_NUM8 = 0x68,

        
        
        
        
        // 按键含义：数字键盘数字 9；数值为 Windows 虚拟键码 0x69，与主键盘数字键分开识别。
        VK_NUM9 = 0x69,

        
        
        
        
        // 按键含义：数字键盘乘号键。
        VK_MULTIPLY = 0x6A,

        
        
        
        
        // 按键含义：数字键盘加号键。
        VK_ADD = 0x6B,


        
        
        
        
        // 按键含义：数字键盘分隔符键。
        VK_SEPARATOR = 0x6C,

        
        
        
        
        // 按键含义：数字键盘减号键。
        VK_SUBTRACT = 0x6D,

        
        
        
        
        // 按键含义：数字键盘小数点键。
        VK_DECIMAL = 0x6E,

        
        
        
        
        // 按键含义：数字键盘除号键。
        VK_DIVIDE = 0x6F,

        
        
        
        
        // 按键含义：功能键 F1；数值为 Windows 虚拟键码 0x70。
        VK_F1 = 0x70,

        
        
        
        
        // 按键含义：功能键 F2；数值为 Windows 虚拟键码 0x71。
        VK_F2 = 0x71,

        
        
        
        
        // 按键含义：功能键 F3；数值为 Windows 虚拟键码 0x72。
        VK_F3 = 0x72,

        
        
        
        
        // 按键含义：功能键 F4；数值为 Windows 虚拟键码 0x73。
        VK_F4 = 0x73,

        
        
        
        
        // 按键含义：功能键 F5；数值为 Windows 虚拟键码 0x74。
        VK_F5 = 0x74,

        
        
        
        
        // 按键含义：功能键 F6；数值为 Windows 虚拟键码 0x75。
        VK_F6 = 0x75,

        
        
        
        
        // 按键含义：功能键 F7；数值为 Windows 虚拟键码 0x76。
        VK_F7 = 0x76,

        
        
        
        
        // 按键含义：功能键 F8；数值为 Windows 虚拟键码 0x77。
        VK_F8 = 0x77,

        
        
        
        
        // 按键含义：功能键 F9；数值为 Windows 虚拟键码 0x78。
        VK_F9 = 0x78,

        
        
        
        
        // 按键含义：功能键 F10；数值为 Windows 虚拟键码 0x79。
        VK_F10 = 0x79,

        
        
        
        
        // 按键含义：功能键 F11；数值为 Windows 虚拟键码 0x7A。
        VK_F11 = 0x7A,

        
        
        
        
        // 按键含义：功能键 F12；数值为 Windows 虚拟键码 0x7B。
        VK_F12 = 0x7B,

        
        
        
        
        // 按键含义：功能键 F13；数值为 Windows 虚拟键码 0x7C。
        VK_F13 = 0x7C,

        
        
        
        
        // 按键含义：功能键 F14；数值为 Windows 虚拟键码 0x7D。
        VK_F14 = 0x7D,

        
        
        
        
        // 按键含义：功能键 F15；数值为 Windows 虚拟键码 0x7E。
        VK_F15 = 0x7E,

        
        
        
        
        // 按键含义：功能键 F16；数值为 Windows 虚拟键码 0x7F。
        VK_F16 = 0x7F,

        
        
        
        
        // 按键含义：功能键 F17；数值为 Windows 虚拟键码 0x80。
        VK_F17 = 0x80,

        
        
        
        
        // 按键含义：功能键 F18；数值为 Windows 虚拟键码 0x81。
        VK_F18 = 0x81,

        
        
        
        
        // 按键含义：功能键 F19；数值为 Windows 虚拟键码 0x82。
        VK_F19 = 0x82,

        
        
        
        
        // 按键含义：功能键 F20；数值为 Windows 虚拟键码 0x83。
        VK_F20 = 0x83,

        
        
        
        
        // 按键含义：功能键 F21；数值为 Windows 虚拟键码 0x84。
        VK_F21 = 0x84,

        
        
        
        
        // 按键含义：功能键 F22；数值为 Windows 虚拟键码 0x85。
        VK_F22 = 0x85,

        
        
        
        
        // 按键含义：功能键 F23；数值为 Windows 虚拟键码 0x86。
        VK_F23 = 0x86,

        
        
        
        
        // 按键含义：功能键 F24；数值为 Windows 虚拟键码 0x87。
        VK_F24 = 0x87,

        
        
        
        
        // 按键含义：Num Lock 数字键盘锁定键。
        VK_NUMLOCK = 0x90,

        
        
        
        
        // 按键含义：Scroll Lock 滚动锁定键。
        VK_SCROLL = 0x91,

        
        
        
        
        // 按键含义：左 Shift 修饰键。
        VK_LSHIFT = 0xA0,

        
        
        
        
        // 按键含义：右 Shift 修饰键。
        VK_RSHIFT = 0xA1,

        
        
        
        
        // 按键含义：左 Ctrl 修饰键。
        VK_LCTRL = 0xA2,

        
        
        
        
        // 按键含义：右 Ctrl 修饰键。
        VK_RCTRL = 0xA3,

        
        
        
        
        // 按键含义：左 Alt 修饰键。
        VK_LALT = 0xA4,

        
        
        
        
        // 按键含义：右 Alt 修饰键。
        VK_RALT = 0xA5,

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        
        // 按键含义：系统音量静音键。
        VK_VOLUME_MUTE = 0xAD,

        
        
        
        
        // 按键含义：系统音量减小键。
        VK_VOLUME_DOWN = 0xAE,

        
        
        
        
        // 按键含义：系统音量增大键。
        VK_VOLUME_UP = 0xAF,

        
        
        
        
        // 按键含义：媒体播放器下一曲键。
        VK_MEDIA_NEXT_TRACK = 0xB0,

        
        
        
        
        // 按键含义：媒体播放器上一曲键。
        VK_MEDIA_PREV_TRACK = 0xB1,

        
        
        
        
        // 按键含义：媒体播放器停止键。
        VK_MEDIA_STOP = 0xB2,

        
        
        
        
        // 按键含义：媒体播放器播放/暂停键。
        VK_MEDIA_PLAY_PAUSE = 0xB3,

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        
        // 按键含义：分号/冒号键（键盘布局相关）。
        VK_SEMICOLON = 0xBA,

        
        
        
        
        // 按键含义：加号键（键盘布局相关）。
        VK_PLUS = 0xBB,

        
        
        
        
        // 按键含义：逗号/小于号键（键盘布局相关）。
        VK_COMMA = 0xBC,

        
        
        
        
        // 按键含义：减号/下划线键（键盘布局相关）。
        VK_MINUS = 0xBD,

        
        
        
        
        // 按键含义：句点/大于号键（键盘布局相关）。
        VK_PERIOD = 0xBE,

        
        
        
        
        // 按键含义：斜杠/问号键（键盘布局相关）。
        VK_SLASH = 0xBF,

        
        
        
        
        // 按键含义：反引号/波浪号键（键盘布局相关）。
        VK_TILDE = 0xC0,

        
        
        
        
        // 按键含义：左方括号/左花括号键。
        VK_BRACEOPEN = 0xDB,

        
        
        
        
        // 按键含义：反斜杠/竖线键。
        VK_BACKSLASH = 0xDC,

        
        
        
        
        // 按键含义：右方括号/右花括号键。
        VK_BRACECLOSE = 0xDD,

        
        
        
        
        // 按键含义：单引号/双引号键。
        VK_QUOTE = 0xDE,

        
        
        
        
        // 按键含义：OEM 兼容键；实际字符取决于键盘布局。
        VK_OEM_8 = 0xDF,

        
        
        
        
        // 按键含义：102 键键盘上的额外 OEM 键，常见为尖括号或反斜杠键。
        VK_OEM_102 = 0xE2,

        
        
        
        
        // 按键含义：输入法处理键，由 IME 用于组合输入过程。
        VK_PROCESSKEY = 0xE5,

        
        
        
        
        // 按键含义：Unicode 字符输入包键，供非传统键盘输入路径传递字符。
        VK_PACKET = 0xE7,

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        

        
        
        
        
        // 按键含义：Play 播放键。
        VK_PLAY = 0xFA,

        
        
        
        
        // 按键含义：Zoom 缩放键。
        VK_ZOOM = 0xFB,

        
        
        
        

        
        
        
        

        
        
        
        
        // 按键含义：OEM Clear 清除键。
        VK_OEM_CLEAR = 0xFE
    }
}
