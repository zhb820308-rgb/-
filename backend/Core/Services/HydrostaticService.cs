using HullParametricSystem.Core.Engine;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Geometry;
using HullParametricSystem.Core.Models;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// M5 静水力计算服务（功能点 5-1）：
/// 基于站面型线沿船长做复合辛普森积分，求解排水体积、浮心、水线面惯性矩与稳心半径等要素。
/// </summary>
public class HydrostaticService
{
    /// <summary>海水密度（t/m³）。</summary>
    public const double SeaWaterDensity = 1.025;

    /// <summary>站面内按型线采样点做梯形积分（型线点为弧长均匀，舭部与底部已自动加密）。</summary>

    /// <summary>单吃水工况求解全套静水力要素。</summary>
    public HydrostaticResult Calculate(HullModel model, double draft)
    {
        ArgumentNullException.ThrowIfNull(model);

        var p = model.Parameters;
        if (draft <= 0 || draft > p.D + 1e-9)
        {
            throw new ValidationException($"吃水 {draft:F3} 超出 (0, {p.D:F3}]");
        }

        var sections = model.Sections;
        var count = sections.Count;
        var spacing = p.Lpp / (count - 1);

        var xCoords = new double[count];
        var areas = new double[count];
        var verticalMoments = new double[count];
        var halfBreadths = new double[count];
        var wettedLengths = new double[count];

        for (int i = 0; i < count; i++)
        {
            var section = sections[i];
            xCoords[i] = section.X;

            var (area, moment, wetted) = AnalyzeSection(section.HalfWidth, draft);
            areas[i] = area;
            verticalMoments[i] = moment;
            halfBreadths[i] = SectionSlicerService.HalfWidthAt(section.HalfWidth, draft);
            wettedLengths[i] = wetted;
        }

        // 沿船长积分
        var volume = SimpsonIntegrator.Integrate(areas, spacing);
        if (!(volume > 0))
        {
            throw new ComputationException("排水体积计算失败（结果非正）");
        }

        var kb = SimpsonIntegrator.Integrate(verticalMoments, spacing) / volume;

        var lcbMoments = new double[count];
        for (int i = 0; i < count; i++)
        {
            lcbMoments[i] = areas[i] * xCoords[i];
        }
        var lcb = SimpsonIntegrator.Integrate(lcbMoments, spacing) / volume;

        var waterplaneArea = 2 * SimpsonIntegrator.Integrate(halfBreadths, spacing);

        var lcfMoments = new double[count];
        for (int i = 0; i < count; i++)
        {
            lcfMoments[i] = halfBreadths[i] * xCoords[i];
        }
        var lcf = 2 * SimpsonIntegrator.Integrate(lcfMoments, spacing) / waterplaneArea;

        var itValues = new double[count];
        var ilValues = new double[count];
        for (int i = 0; i < count; i++)
        {
            var y = halfBreadths[i];
            itValues[i] = y * y * y;
            var dx = xCoords[i] - lcf;
            ilValues[i] = y * dx * dx;
        }

        var it = 2.0 / 3.0 * SimpsonIntegrator.Integrate(itValues, spacing);
        var il = 2 * SimpsonIntegrator.Integrate(ilValues, spacing);

        var wettedSurface = 2 * SimpsonIntegrator.Integrate(wettedLengths, spacing);

        var displacement = SeaWaterDensity * volume;
        var tpc = SeaWaterDensity * waterplaneArea / 100;
        var bmt = it / volume;
        var bml = il / volume;
        var mtc = displacement * bml / (100 * p.Lpp);

        var midArea = areas[count / 2];
        var cb = volume / (p.Lpp * p.B * draft);
        var cp = midArea > 0 ? volume / (midArea * p.Lpp) : 0;
        var cwp = waterplaneArea / (p.Lpp * p.B);

        return new HydrostaticResult(
            draft, volume, displacement, waterplaneArea, tpc, wettedSurface,
            lcb, kb, lcf, it, il, bmt, bml, mtc, cb, cp, cwp);
    }

    /// <summary>
    /// 站面分析：沿型线点做梯形积分到指定吃水，返回完整剖面面积、垂向矩与单侧湿周长。
    /// 直接用型线点（弧长均匀，底部与舭部密集），避免等 z 重采样把底部斜升误判为长斜坡。
    /// </summary>
    private static (double Area, double VerticalMoment, double WettedLength) AnalyzeSection(
        IReadOnlyList<Point2D> halfWidth, double draft)
    {
        var area = 0.0;
        var moment = 0.0;
        var length = 0.0;

        for (int k = 0; k < halfWidth.Count - 1; k++)
        {
            var z0 = halfWidth[k].X;
            if (z0 >= draft)
            {
                break;
            }

            var z1 = Math.Min(halfWidth[k + 1].X, draft);
            if (z1 <= z0)
            {
                continue;
            }

            var y0 = halfWidth[k].Y;
            var span = halfWidth[k + 1].X - z0;
            var t = span > 1e-12 ? (z1 - z0) / span : 0;
            var y1 = y0 + (halfWidth[k + 1].Y - y0) * t;

            area += (y0 + y1) * 0.5 * (z1 - z0);
            moment += (z0 * y0 + z1 * y1) * 0.5 * (z1 - z0);
            length += Math.Sqrt((z1 - z0) * (z1 - z0) + (y1 - y0) * (y1 - y0));
        }

        return (2 * area, 2 * moment, length);
    }

    /// <summary>全吃水梯度批量计算（默认 0.2D ~ 0.95D 共 12 个梯度）。</summary>
    public IReadOnlyList<HydrostaticResult> CalculateCurves(
        HullModel model,
        int steps = 12,
        double minDraftRatio = 0.2,
        double maxDraftRatio = 0.95)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (steps < 2)
        {
            throw new ValidationException("吃水梯度数量至少为 2");
        }
        if (minDraftRatio <= 0 || maxDraftRatio > 1 || minDraftRatio >= maxDraftRatio)
        {
            throw new ValidationException("吃水比例区间无效（要求 0 < min < max ≤ 1）");
        }

        var results = new List<HydrostaticResult>(steps);
        for (int i = 0; i < steps; i++)
        {
            var ratio = minDraftRatio + (maxDraftRatio - minDraftRatio) * i / (steps - 1);
            results.Add(Calculate(model, model.Parameters.D * ratio));
        }
        return results;
    }
}
