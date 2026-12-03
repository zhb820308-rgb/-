using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

namespace HullParametricSystem.UI.Views;

/// <summary>静水力曲线分析：排水量、TPC、KB、BM_T 随吃水变化 + 完整要素表。</summary>
public partial class HydrostaticsWindow : Window
{
    private readonly HullModel _model;
    private readonly HydrostaticService _hydrostatic = new();
    private IReadOnlyList<HydrostaticResult> _curves = Array.Empty<HydrostaticResult>();

    private static readonly Brush CurveBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0xD8));
    private static readonly Brush AxisBrush = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));

    public HydrostaticsWindow(HullModel model)
    {
        InitializeComponent();
        _model = model;

        Title = $"静水力曲线 — 设计吃水 {model.Parameters.T:F1} m";
        Loaded += (_, _) =>
        {
            _curves = _hydrostatic.CalculateCurves(model, 12);
            DrawAll();
            FillTable();
        };
    }

    private void DrawAll()
    {
        DrawCurve(VolumeCanvas, r => r.Volume, "排水体积 ∇", "m³");
        DrawCurve(TpcCanvas, r => r.TPC, "每厘米吃水吨数 TPC", "t/cm");
        DrawCurve(KbCanvas, r => r.KB, "浮心高度 KB", "m");
        DrawCurve(BmtCanvas, r => r.BMT, "横稳心半径 BM_T", "m");
    }

    private void DrawCurve(
        Canvas canvas,
        Func<HydrostaticResult, double> selector,
        string title,
        string unit)
    {
        canvas.Children.Clear();

        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width < 60 || height < 60 || _curves.Count < 2)
        {
            return;
        }

        var values = _curves.Select(selector).ToList();
        var minDraft = _curves.Min(r => r.Draft);
        var maxDraft = _curves.Max(r => r.Draft);
        var minValue = values.Min();
        var maxValue = values.Max();
        if (maxValue - minValue < 1e-9)
        {
            maxValue = minValue + 1;
        }

        var ox = 64.0;
        var oy = height - 36.0;
        var plotWidth = width - 92.0;
        var plotHeight = height - 72.0;

        double X(double draft) => ox + (draft - minDraft) / (maxDraft - minDraft) * plotWidth;
        double Y(double value) => oy - (value - minValue) / (maxValue - minValue) * plotHeight;

        // 坐标轴
        canvas.Children.Add(new Line
        {
            X1 = ox, Y1 = 24, X2 = ox, Y2 = oy,
            Stroke = AxisBrush, StrokeThickness = 1,
        });
        canvas.Children.Add(new Line
        {
            X1 = ox, Y1 = oy, X2 = ox + plotWidth, Y2 = oy,
            Stroke = AxisBrush, StrokeThickness = 1,
        });

        // 折线
        var points = new PointCollection();
        for (int i = 0; i < _curves.Count; i++)
        {
            points.Add(new Point(X(_curves[i].Draft), Y(values[i])));
        }
        canvas.Children.Add(new Polyline
        {
            Points = points,
            Stroke = CurveBrush,
            StrokeThickness = 2,
        });

        // 数据点
        foreach (var point in points)
        {
            var dot = new Ellipse
            {
                Width = 5,
                Height = 5,
                Fill = CurveBrush,
            };
            Canvas.SetLeft(dot, point.X - 2.5);
            Canvas.SetTop(dot, point.Y - 2.5);
            canvas.Children.Add(dot);
        }

        // 文本
        AddLabel(canvas, $"{title}（{unit}）", 12, 6, 12, true);
        AddLabel(canvas, maxValue.ToString("N1"), 12, Y(maxValue) - 8, 10);
        AddLabel(canvas, minValue.ToString("N1"), 12, Y(minValue) - 8, 10);
        AddLabel(canvas, $"{minDraft:F1} m", ox - 8, oy + 6, 10);
        AddLabel(canvas, $"{maxDraft:F1} m", ox + plotWidth - 34, oy + 6, 10);
        AddLabel(canvas, "吃水 →", ox + plotWidth - 44, height - 18, 10);
    }

    private void FillTable()
    {
        var dt = new DataTable();
        dt.Columns.Add("吃水(m)", typeof(double));
        dt.Columns.Add("∇(m³)", typeof(double));
        dt.Columns.Add("Δ(t)", typeof(double));
        dt.Columns.Add("A_W(m²)", typeof(double));
        dt.Columns.Add("TPC(t/cm)", typeof(double));
        dt.Columns.Add("KB(m)", typeof(double));
        dt.Columns.Add("BM_T(m)", typeof(double));
        dt.Columns.Add("LCB(m)", typeof(double));
        dt.Columns.Add("LCF(m)", typeof(double));
        dt.Columns.Add("MTC(t·m/cm)", typeof(double));
        dt.Columns.Add("Cb", typeof(double));
        dt.Columns.Add("Cwp", typeof(double));

        foreach (var r in _curves)
        {
            dt.Rows.Add(
                Math.Round(r.Draft, 2),
                Math.Round(r.Volume, 1),
                Math.Round(r.Displacement, 1),
                Math.Round(r.WaterplaneArea, 1),
                Math.Round(r.TPC, 2),
                Math.Round(r.KB, 3),
                Math.Round(r.BMT, 3),
                Math.Round(r.LCB, 2),
                Math.Round(r.LCF, 2),
                Math.Round(r.MTC, 2),
                Math.Round(r.Cb, 4),
                Math.Round(r.Cwp, 4));
        }

        HydroGrid.ItemsSource = dt.DefaultView;
    }

    private static void AddLabel(
        Canvas canvas, string text, double x, double y,
        double fontSize = 11, bool bold = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = new SolidColorBrush(Color.FromRgb(0x4B, 0x55, 0x63)),
        };
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        canvas.Children.Add(label);
    }
}
