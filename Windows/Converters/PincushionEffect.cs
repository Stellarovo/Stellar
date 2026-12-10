using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Effects;



// 文件职责：WPF 像素着色器效果封装：把输入画刷、渲染尺寸和畸变强度绑定到 PincushionDistortion 像素着色器。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Windows
{
    
    // 类型说明：像素着色器效果类；将 HLSL 编译后的像素着色器接入 WPF ShaderEffect 属性系统。
    public class PincushionEffect : ShaderEffect
    {
        
        
        // 代码作用：初始化像素着色器资源 URI，使 WPF 能加载编译后的 PincushionDistortion.ps。
        // 软件位置：该成员归属「WPF 像素着色器效果封装：把输入画刷、渲染尺寸和畸变强度绑定到 PincushionDistortion 像素着色器。」组件，是该组件在软件运行流程中的具体实现。
        static PincushionEffect()
        {
            _pixelShader.UriSource = MakePackUri("Windows/Converters/PincushionDistortion.ps");
        }

        // 成员说明：像素着色器实例：在静态初始化时关联编译后的 .ps 资源，并由每个 PincushionEffect 实例复用。
        private static PixelShader _pixelShader = new PixelShader();
        
        
        // 代码作用：创建 ShaderEffect 实例，并把输入图像采样器和宽、高、畸变强度绑定到着色器常量寄存器。
        // 软件位置：该成员归属「WPF 像素着色器效果封装：把输入画刷、渲染尺寸和畸变强度绑定到 PincushionDistortion 像素着色器。」组件，是该组件在软件运行流程中的具体实现。
        public PincushionEffect()
        {
            PixelShader = _pixelShader;
            UpdateShaderValue(InputProperty);
        }


        public Brush Input
        {
            get { return (Brush)GetValue(InputProperty); }
            set { SetValue(InputProperty, value); }
        }
        // 成员说明：输入画刷依赖属性：把要进行畸变采样的 WPF 图像/画刷绑定到像素着色器采样器 s0。
        public static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty("Input", typeof(PincushionEffect), 0);


        public float Width
        {
            get { return (float)GetValue(WidthProperty); }
            set { SetValue(WidthProperty, value); }
        }
        // 成员说明：渲染宽度依赖属性：映射到像素着色器常量寄存器 C0，参与片元坐标归一化。
        public static readonly DependencyProperty WidthProperty = DependencyProperty.Register("Width", typeof(float), typeof(PincushionEffect), new UIPropertyMetadata(0.0f, PixelShaderConstantCallback(0)));

        public float Height
        {
            get { return (float)GetValue(HeightProperty); }
            set { SetValue(HeightProperty, value); }
        }
        // 成员说明：渲染高度依赖属性：映射到像素着色器常量寄存器 C1。
        public static readonly DependencyProperty HeightProperty = DependencyProperty.Register("Height", typeof(float), typeof(PincushionEffect), new UIPropertyMetadata(0.0f, PixelShaderConstantCallback(1)));

        public float Power
        {
            get { return (float)GetValue(PowerProperty); }
            set { SetValue(PowerProperty, value); }
        }
        // 成员说明：畸变强度依赖属性：映射到像素着色器常量寄存器 C2，控制桶形/枕形畸变幅度。
        public static readonly DependencyProperty PowerProperty = DependencyProperty.Register("Power", typeof(float), typeof(PincushionEffect), new UIPropertyMetadata(0.0f, PixelShaderConstantCallback(2)));


        
        
        // 代码作用：将相对资源路径转换为 pack URI，供 WPF 从程序集资源中定位像素着色器文件。
        // 软件位置：该成员归属「WPF 像素着色器效果封装：把输入画刷、渲染尺寸和畸变强度绑定到 PincushionDistortion 像素着色器。」组件，是该组件在软件运行流程中的具体实现。
        public static Uri MakePackUri(string relativeFile)
        {
            System.Reflection.Assembly a = typeof(PincushionEffect).Assembly;
            string assemblyShortName = a.ToString().Split(',')[0];
            string uriString = "pack://application:,,,/" + assemblyShortName + ";component/" + relativeFile;
            return new Uri(uriString);
        }
    }
}
