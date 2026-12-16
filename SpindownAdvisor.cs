using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

internal sealed class AdvancedRoom
{
    public readonly Dictionary<int, int[]> Rolls = new Dictionary<int, int[]>();
    public readonly Dictionary<int, int> Quality = new Dictionary<int, int>();
    public readonly int[] Forms = new[] { -1, -1, -1, -1, -1, -1 };
    public bool ExactForms;
    public int Sacrifices;
    public bool InSacrifice, PartialSacrificeHistory;
    static readonly string[] FormFields = { "guppy", "beelzebub", "mother", "bookworm", "seraphim", "leviathan" };
    public string Signature;

    public static AdvancedRoom Read(Dictionary<string, string> fields)
    {
        var result = new AdvancedRoom();
        result.Sacrifices = BridgeFields.Number(fields, "sac", -1);
        result.InSacrifice = BridgeFields.Get(fields, "sacroom") == "1";
        result.ExactForms = BridgeFields.Get(fields, "formmethod") == "exact";
        result.PartialSacrificeHistory = BridgeFields.Get(fields, "sachistory") == "partial";
        for (int i = 0; i < FormFields.Length; i++)
        {
            int count = BridgeFields.Number(fields, FormFields[i], -1);
            if (count >= 0 && count <= 3) result.Forms[i] = count;
        }
        string rolls = BridgeFields.Get(fields, "rolls");
        foreach (string group in rolls.Split(','))
        {
            var tokens = group.Split(':');
            int id;
            if (tokens.Length < 2 || tokens.Length > 4 || !ParseId(tokens[0], out id)) continue;
            var steps = new List<int>();
            int bound = id;
            foreach (string step in tokens.Skip(1))
            {
                var pair = step.Split('.');
                int item, quality;
                if (pair.Length != 2 || !ParseId(pair[0], out item) || item >= bound || !Int32.TryParse(pair[1], out quality) || quality < 0 || quality > 4) break;
                steps.Add(item);
                result.Quality[item] = quality;
                bound = item;
            }
            result.Rolls[id] = steps.ToArray();
        }
        result.Signature = rolls + "|" + String.Join(",", result.Forms) + "|" + result.InSacrifice + "|" + result.Sacrifices + "|" + result.ExactForms + "|" + result.PartialSacrificeHistory;
        return result;
    }
    static bool ParseId(string value, out int id)
    {
        return Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0 && id <= 1000000;
    }
}

internal static class SpindownAdvisor
{
    public static IEnumerable<int> Preview(int pedestal, Func<int, bool> available)
    {
        int step = 0;
        for (int id = pedestal - 1; id > 0 && step < 3; id--)
            if (available(id)) { yield return id; step++; }
    }
}

internal static class SacrificeRewards
{
    static readonly string[] Rewards = {
        "50% 1 枚硬币，50% 无奖励。首层首领在 1 分钟内击败且无炸弹时，必得 1 枚炸弹。",
        "50% 1 枚硬币，50% 无奖励。首层首领在 1 分钟内击败且无炸弹时，必得 1 枚炸弹。",
        "67% 提高天使房机会，33% 无奖励。", "50% 随机箱子，50% 无奖励。", "67% 提高天使房机会，33% 3 枚硬币。",
        "33% 传送至天使房（本层已见恶魔房时去恶魔房），67% 随机箱子。",
        "33% 天使房道具，67% 1 颗魂心。曾交易且已解锁时，道具可能换成救赎。", "100% 生成 7 枚即爆炸弹。", "100% 出现乌列。",
        "50% 7 颗魂心，50% 30 枚硬币。", "100% 出现加百列。", "50% 传送暗室，50% 无奖励。"
    };
    public static string Next(int count) { return count < 0 ? "次数未知" : Rewards[Math.Min(count, 11)]; }
}

internal sealed class FormProgressBar : Label
{
    int count = -1;
    public PixelSymbol Symbol { get; set; }
    readonly ToolTip tips = new ToolTip();

    public FormProgressBar()
    {
        AutoSize = false;
        Size = new Size(44, 36);
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        TextAlign = ContentAlignment.TopCenter;
        BackColor = DungeonTheme.Night;
        ForeColor = DungeonTheme.Paper;
    }

    public void UpdateProgress(string name, int value, bool exact)
    {
        bool estimated = value >= 0 && value < 3 && !exact;
        string caption = name + " " + (value < 0 ? "—" : (estimated ? "≈" : "") + value + "/3");
        if (count == value && Text == caption) return;
        count = value;
        Text = caption;
        AccessibleDescription = value < 0 ? "未收到实时套装进度" : estimated ? "依据本局已观测到的道具估计" : "游戏确认的套装进度";
        tips.SetToolTip(this, caption + " · " + AccessibleDescription);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tips.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int center = Width / 2;
        PixelIconPainter.Draw(e.Graphics, Symbol, new Rectangle(center - 12, 0, 24, 24));
        using (var filled = new SolidBrush(DungeonTheme.Glow))
        using (var empty = new SolidBrush(DungeonTheme.Edge))
        {
            for (int i = 0; i < 3; i++)
                e.Graphics.FillEllipse(i < count ? filled : empty, center - 11 + i * 8, 27, 6, 6);
        }
    }
}

internal sealed partial class PanelWindow
{
    static readonly string[] FormNames = { "猫套", "苍蝇套", "妈套", "书套", "天使套", "恶魔套" };
    bool displayAdviceQuiet;
    readonly Label compactLiveAdvice = new Label();
    readonly FlowLayoutPanel runFormBars = new FlowLayoutPanel(), compactFormBars = new FlowLayoutPanel();

    AdvancedRoom CurrentAdvice
    {
        get { return ActiveRoom() != null && DateTime.UtcNow - advancedRoomSeen < TimeSpan.FromSeconds(15) ? advancedRoom : null; }
    }

    string SetHint(int id, AdvancedRoom advice, RoomSnapshot room)
    {
        int flags;
        if (advice == null || room == null || id <= 0 || !V2Catalog.FormTags.TryGetValue(id, out flags)) return "";
        if (room.Owned != null && room.Owned.Contains(id)) return "";
        var names = new List<string>();
        for (int i = 0; i < 6; i++)
            if ((flags & (1 << i)) != 0 && advice.Forms[i] >= 0 && advice.Forms[i] < 3)
                names.Add((advice.Forms[i] == 2 ? (advice.ExactForms ? "可凑齐" : "可能凑齐") : "可推进") + FormNames[i]);
        return String.Join(" · ", names);
    }

    void StyleFormBars(FlowLayoutPanel bars, bool compact)
    {
        bars.Dock = DockStyle.Fill;
        bars.WrapContents = compact;
        bars.Margin = Padding.Empty;
        bars.BackColor = DungeonTheme.Night;
        for (int i = 0; i < FormNames.Length; i++)
            bars.Controls.Add(new FormProgressBar { Symbol = (PixelSymbol)((int)PixelSymbol.Cat + i), Width = compact ? 40 : 52, Margin = new Padding(1, 0, 1, 0) });
    }

    void RefreshFormBars(FlowLayoutPanel bars, AdvancedRoom advice)
    {
        for (int i = 0; i < FormNames.Length; i++)
        {
            int count = advice == null ? -1 : advice.Forms[i];
            var meter = (FormProgressBar)bars.Controls[i];
            meter.UpdateProgress(FormNames[i], count, advice != null && advice.ExactForms);
            meter.Visible = count == 1 || count == 2;
        }
    }

    string SacrificeText(AdvancedRoom advice)
    {
        var current = ActiveRoom();
        if (advice == null || !advice.InSacrifice || current != null && current.HasLocation && current.RoomType != 13) return "";
        if (advice.Sacrifices < 0) return "献祭房 · 当前次数未知";
        if (advice.PartialSacrificeHistory)
            return "献祭房 · 续局后已踩 " + advice.Sacrifices + " 次 · 本层历史次数未知";
        string reward = SacrificeRewards.Next(advice.Sacrifices);
        if (advice.Sacrifices >= 11 && run != null && run.Challenge > 0)
            reward += " 挑战目标不在暗室时不会传送。";
        return "献祭房 · 已踩 " + advice.Sacrifices + " 次 · 第 " + (advice.Sacrifices + 1) + " 次 " + reward;
    }

    Control BuildRunVitals()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(runStatus, 0, 0);
        StyleFormBars(runFormBars, false);
        layout.Controls.Add(runFormBars, 0, 1);
        layout.Controls.Add(BuildIntelStrip(false), 0, 2);
        return layout;
    }

    void RefreshCompactVitals(RoomSnapshot room)
    {
        var advice = CurrentAdvice;
        var messages = new List<string>();
        // Current-room sacrifice count/cost/reward is rendered once by the shared context view.
        compactSacrifice.Text = LiveGuide != null ? "" : SacrificeText(advice);
        RefreshCompactSpin(room);
        RefreshFormBars(compactFormBars, advice);
        if (room != null && advice != null && !quietMode.Checked)
        {

            var nearlyComplete = room.Ids.Distinct().SelectMany(id => SetHint(id, advice, room).Split(new[] { " · " }, StringSplitOptions.RemoveEmptyEntries))
                .Where(hint => hint.Contains("凑齐")).Distinct();
            messages.AddRange(nearlyComplete.Select(hint => hint + "（2/3）"));
        }
        compactLiveAdvice.Text = String.Join(Environment.NewLine, messages);
        compactLiveAdvice.ForeColor = quietMode.Checked ? DungeonTheme.Paper : DungeonTheme.Important;
    }

}
