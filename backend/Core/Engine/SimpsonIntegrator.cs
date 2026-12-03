using HullParametricSystem.Core.Exceptions;

namespace HullParametricSystem.Core.Engine;

/// <summary>复合辛普森数值积分器（等间距采样）。</summary>
public static class SimpsonIntegrator
{
    /// <summary>
    /// 对等间距采样值做复合辛普森积分。
    /// </summary>
    /// <param name="values">采样值序列（点数必须为奇数，即偶数个区间）。</param>
    /// <param name="spacing">采样间距。</param>
    public static double Integrate(IReadOnlyList<double> values, double spacing)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count < 3)
        {
            throw new ValidationException("辛普森积分至少需要 3 个采样点");
        }
        if (values.Count % 2 == 0)
        {
            throw new ValidationException("辛普森积分采样点数必须为奇数（偶数个区间）");
        }

        var sum = values[0] + values[^1];
        for (int i = 1; i < values.Count - 1; i++)
        {
            sum += (i % 2 == 0 ? 2.0 : 4.0) * values[i];
        }

        return sum * spacing / 3.0;
    }
}
