using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly Label reportDetails = new Label();
    readonly DamageSourceCatalog damageNames = new DamageSourceCatalog();
    RunState reportRun;
    GuideTelemetry reportGuide;
    PracticeTelemetry reportSnapshot;
    Control BuildRunReport(Control grid)
    {
        var host = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var footer = new TableLayoutPanel { Dock = DockStyle.Bottom, ColumnCount = 2, Height = 68, Padding = new Padding(6), BackColor = DungeonTheme.Night };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 154));
        reportDetails.Dock = DockStyle.Fill; reportDetails.ForeColor = DungeonTheme.Paper;
        reportDetails.TextAlign = ContentAlignment.MiddleLeft; reportDetails.AutoEllipsis = false;
        reportDetails.Text = "进入单人局后记录种子、核心道具与耗时。";
        var copy = new DungeonButton { Dock = DockStyle.Fill, Height = 32 };
        Style(copy, "复制本局战报", Glyph.Book);
        copy.Click += delegate {
            try { Clipboard.SetText(FormatRunReport()); PostActionFeedback("已复制本局战报。"); }
            catch (System.Runtime.InteropServices.ExternalException) { PostActionFeedback("剪贴板暂时被占用，请重试。"); }
        };
        footer.Controls.Add(reportDetails, 0, 0); footer.Controls.Add(copy, 1, 0);
        host.Controls.Add(grid); host.Controls.Add(footer);
        return host;
    }
    void ObserveRunReport(GuideTelemetry guide)
    {
        if (run == null || guide == null) return;
        // Capture an independent run value before the live run is cleared at the menu.
        reportRun = new RunState { Player = run.Player, Difficulty = run.Difficulty, Stage = run.Stage, StageType = run.StageType,
            Seconds = run.Seconds, Coins = run.Coins, Containers = run.Containers, Soul = run.Soul, Challenge = run.Challenge, Players = run.Players };
        reportGuide = guide;
        reportSnapshot = guide.Practice;
        RefreshReportFooter();
    }
    void ObserveFinalRunReport(Dictionary<string, string> fields)
    {
        var result = PracticeTelemetry.Read(fields);
        if (reportRun == null) return;
        reportSnapshot = result;
        if (result.Summary.Length == 3)
        {
            reportRun.Stage = result.Summary[1];
            reportRun.Seconds = result.Summary[2];
        }
        RefreshReportFooter();
    }
    string LethalName(string value) { return damageNames.Describe(value); }
    void RefreshReportFooter()
    {
        string lethal = reportSnapshot == null ? "" : LethalName(reportSnapshot.Lethal);
        reportDetails.Text = lethal.Length > 0 ? "致命一击来源：" + lethal : reportRun == null ? "进入单人局后记录种子、核心道具与耗时。" :
            "本局记录 · " + reportRun.Display + " · " + TimeSpan.FromSeconds(reportRun.Seconds).ToString(@"hh\:mm\:ss") + " · 可复制分享";
        reportDetails.ForeColor = lethal.Length > 0 ? DungeonTheme.WarningText : DungeonTheme.Paper;
    }
    string FormatRunReport()
    {
        if (reportRun == null) return "【以撒随身面板 v" + CompanionRelease.Version + "】本局记录尚未就绪。";
        var lines = new List<string> { "【以撒战报】" + reportRun.Display + " · " + reportRun.Mode };
        lines.Add("楼层：" + FloorNameHelper.Describe(reportRun, null, false) + " | 用时：" + TimeSpan.FromSeconds(reportRun.Seconds).ToString(@"hh\:mm\:ss"));
        string seed = reportSnapshot != null && reportSnapshot.SeedCode.Length > 0 ? reportSnapshot.SeedCode : reportGuide == null ? "未知" : reportGuide.Seed.ToString();
        lines.Add("种子：" + seed);
        if (reportGuide != null)
            lines.Add("核心道具：" + String.Join("、", reportGuide.Owned.Distinct().OrderByDescending(id => { var item = GuideItem(id); return item == null ? -1 : sprites.Quality(item); }).Take(6).Select(GuideItemName)));
        string lethal = reportSnapshot == null ? "" : LethalName(reportSnapshot.Lethal);
        lines.Add(lethal.Length > 0 ? "阵亡 · 致命一击：" + lethal : "状态：" + (run == null ? "已结束／返回菜单" : "本局进行中"));
        if (sessionGrid.Rows.Count > 0) lines.Add("新增进度：" + String.Join("、", sessionGrid.Rows.Cast<DataGridViewRow>().Take(6).Select(r => Convert.ToString(r.Cells[1].Value))));
        return String.Join(Environment.NewLine, lines);
    }
}
