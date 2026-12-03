namespace HullParametricSystem.Core.Models;

/// <summary>
/// 船体主尺度、船型系数与局部线型参数（对应实施方案 §2.2）。
/// 主尺度与船型系数无默认值，必须由模板或用户显式提供；局部线型参数给出典型中速船默认值。
/// </summary>
public class HullParameters
{
    // ---- 主尺度（m） ----
    /// <summary>垂线间长 Lpp（m）。</summary>
    public double Lpp { get; set; }

    /// <summary>型宽 B（m）。</summary>
    public double B { get; set; }

    /// <summary>型深 D（m）。</summary>
    public double D { get; set; }

    /// <summary>设计吃水 T（m）。</summary>
    public double T { get; set; }

    // ---- 船型系数（无量纲） ----
    /// <summary>方形系数 CB。</summary>
    public double CB { get; set; }

    /// <summary>中横剖面系数 CM。</summary>
    public double CM { get; set; }

    /// <summary>水线面系数 CWP。</summary>
    public double CWP { get; set; }

    /// <summary>平行中体长度比 Kpm。</summary>
    public double Kpm { get; set; } = 0.65;

    // ---- 局部线型参数 ----
    /// <summary>舭部圆弧半径比 rb（相对型宽）。</summary>
    public double Rb { get; set; } = 0.15;

    /// <summary>船首进水半角 αE（度）。</summary>
    public double AlphaE { get; set; } = 25;

    /// <summary>船尾去流半角 αR（度）。</summary>
    public double AlphaR { get; set; } = 12;

    /// <summary>甲板舷弧高度 hs（m）。</summary>
    public double Hs { get; set; } = 0.6;

    /// <summary>龙骨底斜度 β（度）。</summary>
    public double Beta { get; set; }

    /// <summary>棱形系数 CP = CB / CM（CM 无效时返回 0）。</summary>
    public double CP => CM > 0 ? CB / CM : 0;
}
