using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

namespace HullParametricSystem.UI.Views;

/// <summary>二维型线三视图：横剖线、半宽水线、纵剖线与标准型值表。</summary>
public partial class LinesPlanWindow : Window
{
    private readonly HullModel _model;
    private readonly SectionSlicerService _slicer = new();

    private static readonly Brush LineBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0x4E, 0xD8));
    private static readonly Brush AxisBrush = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
    private static readonly Brush CenterBrush = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));

    public LinesPlanWindow(HullModel model)
    {
        InitializeComponent();
        _model = model;

        Title = $"二维型线图 — {model.Parameters.Lpp:F1} m × {model.Parameters.B:F1} m × {model.Parameters.D:F1} m";
        Loaded += (_, _) => DrawCurrentTab();
        FillOffsetTable();
    }

    private void FillOffsetTable()
    {
        var table = _slicer.GetOffsetTable(_model, 8);
        var dt = new DataTable();
        dt.Columns.Add("站号", typeof(int));
        dt.Columns.Add("x(m)", typeof(double));
        foreach (var z in table.WaterlineHeights)
        {
            dt.Columns.Add($"z={z:F2}", typeof(double));
        }

        for (int i = 0; i < table.StationX.Count; i++)
        {
            var row = dt.NewRow();
            row[0] = i;
            row[1] = Math.Round(table.StationX[i], 2);
            for (int j = 0; j < table.WaterlineHeights.Count; j++)
            {
                row[j + 2] = Math.Round(table.HalfWidths[i, j], 3);
            }
            dt.Rows.Add(row);
        }

        OffsetGrid.ItemsSource = dt.DefaultView;
    }

    private void Tab_Changed(object sender, SelectionChangedEventArgs e) => DrawCurrentTab();

    private void DrawCurrentTab()
    {
        if (!IsLoaded)
        {
            return;
        }

        switch (Tabs.SelectedIndex)
        {
            case 0:
                DrawBodyPlan();
                break;
            case 1:
                DrawWaterlines();
                break;
            case 2:
                DrawButtocks();
                break;
        }
    }

    /// <summary>横剖线图：船中为界，右半船首站线、左半船尾站线。</summary>
    private void DrawBodyPlan()
    {
        var canvas = BodyCanvas;
        canvas.Children.Clear();

        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width < 50 || height < 50)
        {
            return;
        }

        var sections = _slicer.GetBodyPlan(_model);
        var maxY = _model.Parameters.B / 2;
        var maxZ = _model.Parameters.D;
        var scaleX = width * 0.44 / maxY;
        var scaleY = height * 0.86 / maxZ;
        var cx = width / 2;
        var cy = height * 0.92;

        DrawAxis(canvas, cx, 0, cx, height);
        DrawAxis(canvas, 0, cy, width, cy);

        var lpp = _model.Parameters.Lpp;
        foreach (var section in sections)
        {
            var mirror = section.X > lpp / 2 ? 1 : -1;
            var points = new PointCollection();
            foreach (var p in section.HalfWidth)
            {
                points.Add(new Point(cx + mirror * p.Y * scaleX, cy - p.X * scaleY));
            }

            canvas.Children.Add(new Polyline
            {
                Points = points,
                Stroke = LineBrush,
                StrokeThickness = section.X > lpp / 2 ? 1.3 : 1.0,
            });
        }

        AddLabel(canvas, "船中", cx + 6, 8);
        AddLabel(canvas, "船首 →", cx + width * 0.18, 8);
        AddLabel(canvas, "← 船尾", cx - width * 0.18, 8);
        AddLabel(canvas, $"半宽 ±{maxY:F1} m / 型深 {maxZ:F1} m", 12, 8);
    }

    /// <summary>半宽水线图：x 沿横轴，半宽沿纵轴。</summary>
    private void DrawWaterlines()
    {
        var canvas = WaterlineCanvas;
        canvas.Children.Clear();

        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width < 50 || height < 50)
        {
            return;
        }

        var waterlines = _slicer.GetWaterlines(_model, 8);
        var lpp = _model.Parameters.Lpp;
        var maxY = _model.Parameters.B / 2;
        var ox = 56.0;
        var oy = height - 36.0;
        var scaleX = (width - 90) / lpp;
        var scaleY = (height - 80) / maxY;

        DrawAxis(canvas, ox, 0, ox, height - 20);
        DrawAxis(canvas, 0, oy, width - 10, oy);

        for (int i = 0; i < waterlines.Count; i++)
        {
            var wl = waterlines[i];
            var points = new PointCollection();
            foreach (var p in wl.Points)
            {
                points.Add(new Point(ox + p.X * scaleX, oy - p.Y * scaleY));
            }

            var alpha = 0.45 + 0.55 * (i + 1) / waterlines.Count;
            canvas.Children.Add(new Polyline
            {
                Points = points,
                Stroke = LineBrush,
                StrokeThickness = 1.1,
                Opacity = alpha,
            });

            AddLabel(canvas, $"z={wl.Z:F2}", ox + wl.Points[0].X * scaleX - 40, oy - wl.Points[0].Y * scaleY - 14);
        }

        AddLabel(canvas, "0（尾）", ox - 8, oy + 4);
        AddLabel(canvas, $"{lpp:F0} m（首）", ox + lpp * scaleX - 30, oy + 4);
        AddLabel(canvas, "半宽 →", 8, 8);
    }

    /// <summary>纵剖线图：x 沿横轴，高度沿纵轴。</summary>
    private void DrawButtocks()
    {
        var canvas = SheerCanvas;
        canvas.Children.Clear();

        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (width < 50 || height < 50)
        {
            return;
        }

        var buttocks = _slicer.GetButtocks(_model, 5);
        var lpp = _model.Parameters.Lpp;
        var maxZ = _model.Parameters.D;
        var ox = 56.0;
        var oy = height - 36.0;
        var scaleX = (width - 90) / lpp;
        var scaleY = (height - 80) / maxZ;

        DrawAxis(canvas, ox, 0, ox, height - 20);
        DrawAxis(canvas, 0, oy, width - 10, oy);

        // 设计水线
        var designDraft = _model.Parameters.T;
        var draftY = oy - designDraft * scaleY;
        canvas.Children.Add(new Line
        {
            X1 = ox, Y1 = draftY, X2 = ox + lpp * scaleX, Y2 = draftY,
            Stroke = CenterBrush, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 6, 4 },
        });
        AddLabel(canvas, $"设计水线 T={designDraft:F1}", ox + lpp * scaleX - 130, draftY - 16);

        foreach (var buttock in buttocks)
        {
            if (buttock.Points.Count < 2)
            {
                continue;
            }

            var points = new PointCollection();
            foreach (var p in buttock.Points)
            {
                points.Add(new Point(ox + p.X * scaleX, oy - p.Y * scaleY));
            }

            canvas.Children.Add(new Polyline
            {
                Points = points,
                Stroke = LineBrush,
                StrokeThickness = 1.2,
            });

            AddLabel(canvas, $"y={buttock.Y:F1}", ox + buttock.Points[^1].X * scaleX + 6, oy - buttock.Points[^1].Y * scaleY - 8);
        }

        AddLabel(canvas, "0（尾）", ox - 8, oy + 4);
        AddLabel(canvas, $"{lpp:F0} m（首）", ox + lpp * scaleX - 30, oy + 4);
        AddLabel(canvas, "高度 →", 8, 8);
    }

    private static void DrawAxis(Canvas canvas, double x1, double y1, double x2, double y2)
    {
        canvas.Children.Add(new Line
        {
            X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
            Stroke = AxisBrush, StrokeThickness = 1,
        });
    }

    private static void AddLabel(Canvas canvas, string text, double x, double y)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x80)),
        };
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        canvas.Children.Add(label);
    }
}
