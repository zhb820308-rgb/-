using HullParametricSystem.Core.Engine;
using HullParametricSystem.Core.Models;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// M3 三维参数化建模服务（功能点 3-2）：
/// 先执行船型参数校验（40001/40002），再调用几何引擎生成闭合船体网格。
/// </summary>
public class ModelingService
{
    private readonly ParameterValidator _validator;

    public ModelingService(ParameterValidator? validator = null)
    {
        _validator = validator ?? new ParameterValidator();
    }

    /// <summary>
    /// 生成三维船体网格。
    /// </summary>
    /// <param name="parameters">已定义的主尺度与线型参数。</param>
    /// <param name="resolution">快速预览（21×16）或高精度（41×32）。</param>
    public HullModel Generate(
        HullParameters parameters,
        ModelingResolution resolution = ModelingResolution.Preview)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        _validator.EnsureValid(parameters);
        return HullSurfaceBuilder.Build(parameters, resolution);
    }
}
