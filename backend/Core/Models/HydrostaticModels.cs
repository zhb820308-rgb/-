namespace HullParametricSystem.Core.Models;

/// <summary>单吃水工况静水力计算结果（海水密度 1.025 t/m³）。</summary>
public sealed class HydrostaticResult
{
    public HydrostaticResult(
        double draft,
        double volume,
        double displacement,
        double waterplaneArea,
        double tpc,
        double wettedSurface,
        double lcb,
        double kb,
        double lcf,
        double it,
        double il,
        double bmt,
        double bml,
        double mtc,
        double cb,
        double cp,
        double cwp)
    {
        Draft = draft;
        Volume = volume;
        Displacement = displacement;
        WaterplaneArea = waterplaneArea;
        TPC = tpc;
        WettedSurface = wettedSurface;
        LCB = lcb;
        KB = kb;
        LCF = lcf;
        IT = it;
        IL = il;
        BMT = bmt;
        BML = bml;
        MTC = mtc;
        Cb = cb;
        Cp = cp;
        Cwp = cwp;
    }

    /// <summary>吃水 T（m）。</summary>
    public double Draft { get; }

    /// <summary>型排水体积 ∇（m³）。</summary>
    public double Volume { get; }

    /// <summary>海水排水量 Δ = 1.025·∇（t）。</summary>
    public double Displacement { get; }

    /// <summary>水线面面积 A_W（m²）。</summary>
    public double WaterplaneArea { get; }

    /// <summary>每厘米吃水吨数 TPC（t/cm）。</summary>
    public double TPC { get; }

    /// <summary>湿表面积 S_W（m²）。</summary>
    public double WettedSurface { get; }

    /// <summary>浮心纵向位置 LCB（m，距尾）。</summary>
    public double LCB { get; }

    /// <summary>浮心垂向位置 KB（m）。</summary>
    public double KB { get; }

    /// <summary>漂心纵向位置 LCF（m，距尾）。</summary>
    public double LCF { get; }

    /// <summary>水线面横向惯性矩 I_T（m⁴）。</summary>
    public double IT { get; }

    /// <summary>水线面纵向惯性矩 I_L（m⁴，关于漂心）。</summary>
    public double IL { get; }

    /// <summary>横稳心半径 BM_T = I_T/∇（m）。</summary>
    public double BMT { get; }

    /// <summary>纵稳心半径 BM_L = I_L/∇（m）。</summary>
    public double BML { get; }

    /// <summary>每厘米纵倾力矩 MTC = Δ·BM_L/(100·Lpp)（t·m/cm）。</summary>
    public double MTC { get; }

    /// <summary>实际方形系数 Cb = ∇/(Lpp·B·T)。</summary>
    public double Cb { get; }

    /// <summary>实际棱形系数 Cp = ∇/(A_mid·Lpp)。</summary>
    public double Cp { get; }

    /// <summary>实际水线面系数 Cwp = A_W/(Lpp·B)。</summary>
    public double Cwp { get; }
}
