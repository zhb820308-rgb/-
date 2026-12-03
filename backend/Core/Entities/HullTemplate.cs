namespace HullParametricSystem.Core.Entities;

/// <summary>母型船参数模板实体：4 类预设模板（散货船/集装箱船/巡逻艇/工程船）。</summary>
public class HullTemplate
{
    public int Id { get; set; }

    public string TemplateName { get; set; } = string.Empty;

    public string ShipType { get; set; } = string.Empty;

    public string ParamsJson { get; set; } = "{}";
}
