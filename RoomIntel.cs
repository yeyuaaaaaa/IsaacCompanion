using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class RoomIntel
{
    static readonly string[] PillColors = { "", "全蓝", "白蓝", "全橙", "全白", "白底红点／红", "粉红",
        "深蓝浅蓝", "黄橙", "橙点白", "白浅蓝", "黑黄", "白黑", "白黄" };
    static readonly string[] PillEffects = { "毒屁", "损伤身体", "钢铁双蛋", "炸弹变钥匙", "爆炸性腹泻", "回满血",
        "心容器↓", "心容器↑", "我找到药了", "青春期", "漂亮苍蝇", "射程↓", "射程↑", "移速↓", "移速↑", "射速↓", "射速↑",
        "幸运↓", "幸运↑", "传送胶囊", "充能电池", "呕血", "麻痹", "透视", "费洛蒙", "失忆", "柠檬派对", "巫师", "镇痛药",
        "上瘾", "放松", "？？？", "变大", "变小", "孵化蜘蛛", "孵化苍蝇", "力量", "像素视野", "一生挚友", "泻药", "出问题了",
        "困倦", "兴奋", "吞下饰品", "吐弹", "阳光", "反刍", "弹速↓", "弹速↑", "实验性胶囊" };
    public static string PillEffectName(int effect) { return effect >= 0 && effect < PillEffects.Length ? PillEffects[effect] : "效果 #" + effect; }
    public static string PillColorName(int color) { return color > 0 && color < PillColors.Length ? PillColors[color] : "未知颜色"; }
    public readonly string[] Pills;
    public readonly bool? DevilDeal, Treasure;
    public readonly bool PillsKnown;

    RoomIntel(string[] pills, bool? devil, bool? treasure, bool known)
    { Pills = pills; DevilDeal = devil; Treasure = treasure; PillsKnown = known; }

    public static RoomIntel Read(Dictionary<string, string> fields)
    {
        string raw = BridgeFields.Get(fields, "pills");
        var pills = new SortedDictionary<int, string>();
        if (raw.Length <= 180 && raw != "-")
            foreach (string pair in raw.Split(','))
            {
                var parts = pair.Split(':'); int color, effect;
                if (parts.Length != 2 || !Int32.TryParse(parts[0], out color) || color <= 0 || color >= PillColors.Length
                    || !Int32.TryParse(parts[1], out effect) || effect < 0 || effect > 999) continue;
                string name = effect < PillEffects.Length ? PillEffects[effect] : "效果 #" + effect;
                pills[color] = PillColors[color] + " = " + name;
            }
        return new RoomIntel(pills.Values.ToArray(), Flag(fields, "devil"), Flag(fields, "treasure"), raw == "-" || pills.Count > 0);
    }

    static bool? Flag(Dictionary<string, string> fields, string key)
    {
        string value = BridgeFields.Get(fields, key);
        return value == "1" ? (bool?)true : value == "0" ? (bool?)false : null;
    }

    public string RoomState(bool planetarium,bool? planetUnlocked=null)
    {
        string deal = DevilDeal == true ? "已交易 · 常规天使房受限" : DevilDeal == false ? "未交易 · 天使房仍有机会" : "交易状态未知";
        string treasure = Treasure == true ? "本层已进宝箱房" : Treasure == false ? "本层未进宝箱房" : "宝箱房访问未知";
        return deal + "  /  " + treasure + (planetarium && Treasure == false ? "\r\n星象房目标 · "+(planetUnlocked==true?"跳过本层宝箱房可提高后续出现机会":planetUnlocked==false?PlanetariumGuide.LockedHint:PlanetariumGuide.UnknownHint) : "");
    }
}

internal sealed partial class PanelWindow
{
    RoomIntel roomIntel;
    DateTime intelSeen;
    readonly Label runIntel = new Label(), compactIntel = new Label();
    readonly DungeonButton runCrafting = new DungeonButton(), compactCrafting = new DungeonButton();

    RoomIntel LiveIntel { get { return linked && DateTime.UtcNow - intelSeen < TimeSpan.FromSeconds(8) ? roomIntel : null; } }
    bool IsTaintedCain { get { return run != null && run.Character == "tainted_cain"; } }

    void ClearRoomIntel() { roomIntel = null; guideTelemetry = null; liveGoalTelemetry = null; intelSeen = DateTime.MinValue; }
    void ObserveRoomIntel(Dictionary<string, string> fields)
    {
        roomIntel = RoomIntel.Read(fields);
        guideTelemetry = GuideTelemetry.Read(fields);
        liveGoalTelemetry = LiveGoalTelemetry.Read(fields);
        if(run!=null&&guideTelemetry!=null)run.Curses=guideTelemetry.Extra.Curses;
        ObserveRunReport(guideTelemetry);
        intelSeen = DateTime.UtcNow;
    }

    bool TrackingPlanetarium()
    {
        if (quietMode.Checked || trackedGoal == null||run!=null&&(!PlanetariumGuide.Visible(run)||runConditions.Ineligible)) return false;
        if (!trackedGoal.Item) return trackedGoal.Id == RouteUnlocks.Definition("planetarium",catalog).Id;
        return (ItemLookup.PoolFor(trackedGoal.Id) ?? "").Contains("星象房");
    }

    Control BuildIntelStrip(bool compact)
    {
        var pane = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = compact ? 1 : 2,
            RowCount = compact ? 2 : 1, Margin = Padding.Empty };
        pane.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        if (compact) pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        else pane.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 229));
        var label = compact ? compactIntel : runIntel;
        ConfigureCompactLabel(label);
        label.UseCompatibleTextRendering = true;
        label.AutoEllipsis = false;
        label.TextAlign = ContentAlignment.TopLeft;
        pane.Controls.Add(label, 0, 0);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
        var all = new DungeonButton(); Style(all, "本局速查", Glyph.Book); all.Height = 27;
        if (!compact) all.Width = 103;
        all.Click += delegate { ShowIntelDialog(); }; buttons.Controls.Add(all);
        if (!compact)
        {
            PrepareCraftingButton(runCrafting);
            runCrafting.Width = 113;
            buttons.Controls.Add(runCrafting);
        }
        pane.Controls.Add(buttons, compact ? 0 : 1, compact ? 1 : 0);
        RefreshIntelStrips();
        return pane;
    }

    void PrepareCraftingButton(DungeonButton crafting)
    {
        Style(crafting, "合成袋速查", Glyph.Chest);
        crafting.Height = 27;
        crafting.Click += delegate { ShowCraftingDialog(); };
    }

    void RefreshIntelStrips()
    {
        RoomIntel intel = LiveIntel;
        string text = IntelText(intel, 2);
        if (runIntel.Text != text) runIntel.Text = text;
        if (compactIntel.Text != text) compactIntel.Text = text;
        ResizeRunVitals();
        runCrafting.Visible = IsTaintedCain;
        RefreshRoomGuide();
        RefreshBuildDiagnosis();
    }

    void ResizeRunVitals()
    {
        if (runPane == null) return;
        int height = 0;
        if (runView < 2)
        {
            var vitals = (TableLayoutPanel)runVitals;
            vitals.RowStyles[1].Height = (LiveGuide == null || !LiveGuide.Practice.HasCurrent) && CurrentAdvice != null && CurrentAdvice.Forms.Any(n => n == 1 || n == 2) ? 37 : 0;
            var intelPane = (TableLayoutPanel)runIntel.Parent;
            intelPane.ColumnStyles[1].Width = IsTaintedCain ? 229 : 113;
            int buttonWidth = (int)intelPane.ColumnStyles[1].Width;
            int width = Math.Max(1, runPane.ClientSize.Width - vitals.Margin.Horizontal - intelPane.Margin.Horizontal - runIntel.Margin.Horizontal - buttonWidth);
            int textHeight = runIntel.GetPreferredSize(new Size(width, 0)).Height + runIntel.Margin.Vertical;
            height = (int)(vitals.RowStyles[0].Height + vitals.RowStyles[1].Height)
                + Math.Max(33, textHeight) + vitals.Margin.Vertical + intelPane.Margin.Vertical;
        }
        if (runPane.RowStyles[1].Height != height) runPane.RowStyles[1].Height = height;
    }

    string IntelText(RoomIntel intel, int max)
    {
        if (intel == null) return "已鉴定胶囊与房态 · 等待本局数据";
        if (max <= 2 && LiveGuide != null && LiveGuide.Practice.HasCurrent) return PracticeHeaderText(LiveGuide, intel, max);
        string pills = !intel.PillsKnown ? "等待鉴定数据" : intel.Pills.Length == 0 ? "暂无" : String.Join("  ·  ", intel.Pills.Take(max));
        if (intel.Pills.Length > max) pills += "  ·  另有 " + (intel.Pills.Length - max) + " 种";
        string practice = PracticeBanner(LiveGuide);
        return (practice.Length == 0 ? "" : practice + "\r\n") + intel.RoomState(TrackingPlanetarium(),PlanetariumGuide.Status(save,catalog)) + "\r\n已鉴定胶囊 · " + pills;
    }

    void ShowIntelDialog()
    {
        ShowReferenceDialog("本局速查", IntelText(LiveIntel, 13) + "\r\n\r\n金胶囊的效果会变化。胶囊速查按游戏当前已鉴定状态显示。");
    }

    void ShowReferenceDialog(string title, string text)
    {
        using (var form = new DungeonForm { Text = title, ClientSize = new Size(560, 390), StartPosition = FormStartPosition.CenterParent,
            BackColor = DungeonTheme.Night, Padding = new Padding(12), ShowInTaskbar = false })
        {
            var content = CompanionText(); content.Text = text; content.Dock = DockStyle.Fill;
            form.Controls.Add(content);
            form.ShowDialog(this);
        }
    }
}
