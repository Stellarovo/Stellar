// 着色器职责：实现 WPF 悬浮/窗口视觉效果使用的桶形（pincushion/barrel）采样坐标畸变。
// 软件位置：由 Windows/Converters/PincushionEffect.cs 加载编译后的 .ps 文件；Input、Width、Height、Power 与 C0-C2 参数一一对应。

// 输入图像采样器：从 WPF 传入的纹理/画刷读取待显示像素。
sampler2D input : register(s0);

// 渲染目标宽度：用于把像素坐标换算为 0–1 的纹理坐标。
float width : register(C0);
// 渲染目标高度：与 width 配合完成纵向坐标归一化。
float height : register(C1);
// 畸变强度参数：经 sin 变换后作为坐标弯曲系数。
float power : register(C2);

// 纹理坐标畸变函数：以画面中心附近为基准，按离中心的半径调整 Y 方向坐标。
float2 barrelPincushion(float2 uv, float k)
{
    float2 st = uv - 0.5;
    st.y += 0.75;
    float radius = sqrt(dot(st, st));
    st.y *= 1.0 + k * pow(radius, 2.0);
    st.y -= 0.75;

    return 0.5 + st;
}

// 像素着色器入口：将屏幕片元坐标归一化，执行畸变采样并返回输入纹理对应的颜色。
float4 main(float4 fragCoord : SV_POSITION) : SV_TARGET
{
    float2 st = fragCoord.xy / float2(width, height);

    float k = sin(power);
    st = barrelPincushion(st, k);

    return tex2D(input, st);
}