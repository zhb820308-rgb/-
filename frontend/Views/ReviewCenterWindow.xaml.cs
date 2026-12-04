using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HullParametricSystem.Core;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

namespace HullParametricSystem.UI.Views;

/// <summary>审校中心：待审列表、只读方案详情、评审批注、通过/驳回与历史记录。</summary>
public partial class ReviewCenterWindow : Window
{
    private readonly UserSession _user;
    private readonly string _token;
    private readonly ReviewService _reviews = new();
    private readonly SchemeService _schemes = new();

    private List<PendingDisplay> _items = new();

    public ReviewCenterWindow(UserSession user, string token)
    {
        InitializeComponent();

        _user = user;
        _token = token;
        UserText.Text = $"审校员：{user.Username}";

        Loaded += (_, _) => LoadPending();
    }

    private void LoadPending()
    {
        try
        {
            var pending = _reviews.ListPending(_user.Id);
            _items = pending
                .Select(x => new PendingDisplay(
                    x.SchemeId,
                    $"{x.ProjectName}　·　{x.VersionTag} {x.SchemeName}"))
                .ToList();

            PendingList.ItemsSource = _items;
            PendingList.DisplayMemberPath = nameof(PendingDisplay.Text);

            StatusText.Text = _items.Count == 0
                ? "当前没有待审方案"
                : $"共 {_items.Count} 个待审方案";

            ClearDetail();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"加载待审列表失败：{ex.Message}");
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => LoadPending();

    private void Pending_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PendingList.SelectedItem is not PendingDisplay item)
        {
            return;
        }

        try
        {
            var snapshot = _schemes.Get(item.SchemeId, _user.Id);
            ShowDetail(snapshot);
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"加载方案详情失败：{ex.Message}");
        }
    }

    private void ShowDetail(SchemeSnapshot snapshot)
    {
        var p = snapshot.Parameters;
        DetailTitle.Text = $"{snapshot.VersionTag} · {snapshot.SchemeName}";
        DetailMeta.Text = $"方案 ID {snapshot.Id}　|　评审状态：{TranslateStatus(snapshot.ReviewStatus)}　|　创建时间：{snapshot.CreatedAt.ToLocalTime():yyyy-MM-dd HH:mm}";

        ParamText.Text = string.Join("\n",
            $"垂线间长 Lpp：{p.Lpp:F2} m　型宽 B：{p.B:F2} m　型深 D：{p.D:F2} m　设计吃水 T：{p.T:F2} m",
            $"方形系数 CB：{p.CB:F4}　中横剖面系数 CM：{p.CM:F4}　水线面系数 CWP：{p.CWP:F4}",
            $"平行中体长度比 Kpm：{p.Kpm:F3}　棱形系数 CP：{p.CP:F4}　龙骨底斜度 β：{p.Beta:F2}°");

        var h = snapshot.Hydro;
        HydroText.Text = string.Join("\n",
            $"排水体积 ∇：{h.Volume:N0} m³　海水排水量 Δ：{h.Displacement:N0} t",
            $"浮心高度 KB：{h.KB:F2} m　横稳心半径 BM_T：{h.BMT:F2} m",
            $"浮心纵向 LCB：{h.LCB:F2} m　漂心纵向 LCF：{h.LCF:F2} m",
            $"水线面面积 A_W：{h.WaterplaneArea:N0} m²　TPC：{h.TPC:F2} t/cm　MTC：{h.MTC:F2} t·m/cm",
            $"实际 Cb：{h.Cb:F4}　湿表面积 S_W：{h.WettedSurface:N0} m²");

        HistoryGrid.ItemsSource = _reviews.GetHistory(snapshot.Id, _user.Id);
        CommentBox.Text = string.Empty;
    }

    private void Approve_Click(object sender, RoutedEventArgs e) => SubmitDecision(ReviewDecision.Approved);

    private void Reject_Click(object sender, RoutedEventArgs e) => SubmitDecision(ReviewDecision.Rejected);

    private void SubmitDecision(string decision)
    {
        if (PendingList.SelectedItem is not PendingDisplay item)
        {
            ShowError("请先选择待审方案");
            return;
        }

        try
        {
            _reviews.Review(item.SchemeId, _user.Id, decision, CommentBox.Text);
            ShowInfo(decision == ReviewDecision.Approved ? "已通过该方案" : "已驳回该方案");
            LoadPending();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"提交评审失败：{ex.Message}");
        }
    }

    private void ClearDetail()
    {
        DetailTitle.Text = "请选择待审方案";
        DetailMeta.Text = string.Empty;
        ParamText.Text = string.Empty;
        HydroText.Text = string.Empty;
        HistoryGrid.ItemsSource = null;
        CommentBox.Text = string.Empty;
    }

    private static string TranslateStatus(string status) => status switch
    {
        ReviewStatus.Draft => "草稿",
        ReviewStatus.Pending => "待审",
        ReviewStatus.Approved => "已通过",
        ReviewStatus.Rejected => "已驳回",
        _ => status,
    };

    private void ShowError(string message)
    {
        MessageText.Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
        MessageText.Text = message;
    }

    private void ShowInfo(string message)
    {
        MessageText.Foreground = new SolidColorBrush(Color.FromRgb(0x05, 0x96, 0x69));
        MessageText.Text = message;
    }

    private sealed record PendingDisplay(int SchemeId, string Text);
}
