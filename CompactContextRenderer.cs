using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class CompactContextRenderer : Control
{
    public enum Mode { Default, Combat, Pedestal, Sacrifice, Dice, BossCombat, BossClear }
    public static Mode Select(GuideTelemetry state, bool enabled, bool quiet, bool pedestal)
    {
        if (state == null || !enabled || quiet) return Mode.Default;
        if (state.Type == 13) return Mode.Sacrifice;
        if (state.Type == 21) return Mode.Dice;
        if (state.Type == 5 && state.Clear.HasValue) return state.Clear.Value ? Mode.BossClear : Mode.BossCombat;
        if (state.Type == 1 && state.Clear == false) return Mode.Combat;
        return pedestal ? Mode.Pedestal : Mode.Default;
    }

    string message = "", form = "", note = "";
    Entry first, second;
    bool risk;
    SpriteAssetManager sprites;
    const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    public CompactContextRenderer()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Font = DungeonTheme.LabelType;
        BackColor = DungeonTheme.Night;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }
    int sacrificeCount = -1, safeSpikes = -1;
    bool diceRisk, healthyDice;
    static readonly int[] Milestones = { 6, 7, 10 };
    static readonly string[] MilestoneLabels = { "第6下 传送", "第7下 道具", "第10下 7魂心／30币" };
    public void SetRoomMode(GuideTelemetry state)
    {
        int count = state != null && state.Type == 13 && !state.Partial ? state.Sacrifice : -1;
        int safe = state == null || state.Type != 13 ? -1 : RunAdvisorEngine.SafeSpikes(state.Red, state.Soul, state.Bones, state.Rotten);
        bool risk = state != null && state.Type == 21 && (state.Dice == 1 || state.Dice >= 5);
        bool calm = state != null && state.Type == 21 && state.Dice >= 2 && state.Dice <= 4;
        if (sacrificeCount == count && safeSpikes == safe && diceRisk == risk && healthyDice == calm) return;
        sacrificeCount = count; safeSpikes = safe; diceRisk = risk; healthyDice = calm;
        Invalidate();
    }
    public int HeightAt(int width)
    {
        return LineHeight(message, width - 14) + LineHeight(form, width - 14)
            + LineHeight(note, first == null ? width - 14 : width - 62, first == null ? 0 : 30)
            + MilestoneHeight(width);
    }
    int MilestoneHeight(int width)
    {
        if (sacrificeCount < 0) return 0;
        int badgeWidth = Math.Max(1, (width - 14) / Milestones.Length);
        return MilestoneLabels.Max(text => LineHeight(text, badgeWidth - 8)) + 4;
    }
    int LineHeight(string text, int width, int minimum = 0)
    { return text.Length == 0 ? 0 : Math.Max(minimum, TextRenderer.MeasureText(text, Font, new Size(Math.Max(1, width), 2048), Wrap).Height + 5); }
    public void Bind(string message, string form, string note, Entry first, Entry second, bool risk, SpriteAssetManager sprites)
    {
        if (this.message == message && this.form == form && this.note == note && this.first == first && this.second == second && this.risk == risk) return;
        this.message = message; this.form = form; this.note = note;
        this.first = first; this.second = second; this.risk = risk; this.sprites = sprites;
        AccessibleDescription = String.Join("；", new[] { message, form, note }.Where(s => s.Length > 0));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int y = 0;
        DrawLine(e.Graphics, message, diceRisk || message.Contains("冲突预警") ? DungeonTheme.Important : safeSpikes == 0 ? DungeonTheme.WarningText : healthyDice ? DungeonTheme.Success : DungeonTheme.Paper, 7, ref y);
        int milestoneHeight = MilestoneHeight(Width);
        if (milestoneHeight > 0)
        {
            int width = Math.Max(1, (Width - 14) / Milestones.Length);
            for (int i = 0; i < Milestones.Length; i++)
            {
                Color color = sacrificeCount >= Milestones[i] ? DungeonTheme.Success
                    : safeSpikes >= 0 && sacrificeCount + safeSpikes >= Milestones[i] ? DungeonTheme.Important : DungeonTheme.Muted;
                var rect = new Rectangle(7 + i * width, y + 1, Math.Max(1, width - 3), milestoneHeight - 3);
                using (var fill = new SolidBrush(DungeonTheme.TableBase)) e.Graphics.FillRectangle(fill, rect);
                TextRenderer.DrawText(e.Graphics, MilestoneLabels[i], Font, rect, color, Wrap | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            y += milestoneHeight;
        }
        DrawLine(e.Graphics, form, DungeonTheme.Important, 7, ref y);
        if (first != null && second != null)
        {
            sprites.Draw(e.Graphics, first, first.ItemType, new Rectangle(5, y + 2, 24, 24));
            sprites.Draw(e.Graphics, second, second.ItemType, new Rectangle(30, y + 2, 24, 24));
        }
        DrawLine(e.Graphics, note, risk ? DungeonTheme.WarningText : DungeonTheme.Important, first == null ? 7 : 60, ref y);
    }
    void DrawLine(Graphics g, string text, Color color, int x, ref int y)
    {
        int height = LineHeight(text, Width - x - 2);
        if (height == 0) return;
        TextRenderer.DrawText(g, text, Font, new Rectangle(x, y + 2, Width - x - 2, height), color, Wrap);
        y += height;
    }
}

internal sealed partial class PanelWindow
{
    readonly DungeonButton compactAutoContext = new DungeonButton(), guideCrafting = new DungeonButton();
    readonly CompactContextRenderer compactContext = new CompactContextRenderer(), roomContextGuide = new CompactContextRenderer();
    readonly SecretRoomHelper guideMap = new SecretRoomHelper();
    readonly Label guideMapCaption = new Label();
    TableLayoutPanel guideRoomPanel;
    GuideTelemetry guideTelemetry;

    GuideTelemetry LiveGuide
    {
        get
        {
            if (LiveIntel == null || !ready || EffectiveSafetyMode != "solo" || guideTelemetry == null) return null;
            var room = ActiveRoom();
            return room != null && room.HasLocation && guideTelemetry.RoomSeed != 0 && room.RoomSeed != guideTelemetry.RoomSeed ? null : guideTelemetry;
        }
    }
    Entry GuideItem(int id) { return catalog.Items.Find(item => item.Id == id) ?? modCatalog.FindLive(id, 0); }
    string GuideItemName(int id) { var item = GuideItem(id); return item == null ? "道具 #" + id : item.Display; }

    CompactContextRenderer.Mode CurrentContext(RoomSnapshot room)
    { return CompactContextRenderer.Select(LiveGuide, userSettings.AutoContext, quietMode.Checked, room != null && room.Ids.Length > 0); }
    void AddContextToggle(TableLayoutPanel header)
    {
        AddCompactButton(header, compactAutoContext, 5, "A", "自动变形", delegate {
            userSettings.AutoContext = !userSettings.AutoContext;
            userSettings.Changed();
            RefreshCompact();
        });
    }
    void RefreshContextToggle()
    {
        string title = userSettings.AutoContext ? "关闭自动变形" : "开启自动变形";
        if (compactAutoContext.AccessibleName == title) return;
        compactAutoContext.IsLit = userSettings.AutoContext;
        compactAutoContext.AccessibleName = title;
        compactTips.SetToolTip(compactAutoContext, title);
        compactAutoContext.Invalidate();
    }
    double CompactOpacity()
    {
        return OverlayOpacityPolicy.Effective(userSettings.Opacity,compactHoverReadable,compactPassThrough.Checked);
    }
    void BindGuide(CompactContextRenderer view, GuideTelemetry state, RoomSnapshot room, string advice)
    {
        string form = "", note = "";
        Entry offered = null, owned = null;
        SynergyScanner.Rule best = null;
        if (state != null && room != null)
        {
            foreach (int id in room.Ids.Where(i => i > 0).Distinct())
            {
                var match = SynergyScanner.Scan(id, state.Owned).FirstOrDefault();
                if (match != null && (best == null || match.Risk && !best.Risk))
                { best = match; offered = GuideItem(id); owned = GuideItem(match.Other(id)); }
                string sprint = SynergyScanner.Sprint(id, state, CurrentAdvice);
                if (sprint.Length > 0 && form.Length == 0) form = GuideItemName(id) + " · " + sprint;
            }
            if (run != null && run.Character == "tainted_isaac")
            {
                var incoming = room.Ids.Select(GuideItem).FirstOrDefault(i => i != null);
                var weak = incoming == null ? null : TaintedAssistant.Weakest(state.Owned, incoming, catalog.Items.Concat(modCatalog.LiveEntries.Where(e => e.ObjectKind == 0)), sprites.Quality, CurrentAdvice);
                if (weak != null) advice = (advice.Length == 0 ? "" : advice + "\n") + "里以撒 · 可考虑用「" + incoming.Display + "」换下「" + weak.Display + "」。";
            }
            if (best != null) note = (best.Risk ? "冲突提醒 · " : "协同 · ") + GuideItemName(best.A) + "＋" + GuideItemName(best.B) + " · " + best.Note;
        }
        if (state != null)
        {
            string hint = PracticeHints(state, view != roomContextGuide);
            if (hint.Length > 0) form = String.Join("\n", new[] { form, hint }.Where(t => t.Length > 0));
            if (view == compactContext)
            {
                string banner = PracticeBanner(state);
                if (banner.Length > 0) advice = String.Join("\n", new[] { advice, banner }.Where(t => t.Length > 0));
            }
            var risk = HighRiskWarnings(ActiveRoom(), state);
            if (risk.Length > 0)
            {
                if (view == roomContextGuide) advice = String.Join("\n", new[] { risk, advice }.Where(t => t.Length > 0));
                else note = String.Join("\n", new[] { note, risk }.Where(t => t.Length > 0));
            }
        }
        var tactical = CurrentTacticalHints();
        if (view == compactContext)
        {
            string full = String.Join("\n",new[]{advice,form,note}.Where(t=>t.Length>0));
            compactTips.SetToolTip(view,full);
            advice = quietMode.Checked ? "" : String.Join("\n",tactical.Skip(state != null && (state.Type == 13 || state.Type == 21) ? 0 : 1).Take(1));
            if (state != null && !quietMode.Checked)
            {
                form=form.Contains("差 1 成套") ? "本房散件可凑套装，悬停查看完整散件提示" : "";
            }
            if (best != null) note=best.Risk?"冲突预警：此底座改变现有构筑，拾取前先核对":"已有道具可协同此底座，悬停查看完整组合说明";
            else if (HighRiskWarnings(room,state).Length>0) note="高危反协同：先核对底座与已有道具，再决定拿法";
            if (form.Length>48) form="多套装正在积累，悬停查看完整套装与散件提示";
            if (!quietMode.Checked && note.Length==0 && state!=null && room!=null)
            {
                var pedestal=room.Ids.Select(GuideItem).FirstOrDefault(i=>i!=null);
                note=ActionGuideEngine.Decision(pedestal,state,run);
            }
            if (!quietMode.Checked && note.Length==0 && state!=null && state.Practice.SafeDrop.Length>0)
                note="里以撒有一次性奖励道具可换，替换前先核对";
        }
        else if (!quietMode.Checked && tactical.Length>0)
            advice=String.Join("\n",tactical.Take(4))+ (advice.Length>0?"\n"+advice:"");
        if (state != null && state.Type == 13) { advice = quietMode.Checked ? "" : OverlayRunHints.Sacrifice(run,state); form = ""; }
        view.SetRoomMode(state != null && state.Type == 13 ? null : state);
        view.Bind(advice, form, note, owned == null ? null : offered, owned, best != null && best.Risk, sprites);
    }
    string BossNext(GuideTelemetry state)
    {
        if (state == null || run == null) return "";
        if ((run.Stage == 6 || run.Stage == 7 && run.StageType >= 4) && state.Clear == true)
        {
            var bosses = liveGoalTelemetry == null ? null : liveGoalTelemetry.Bosses;
            if (bosses == null || !bosses.Contains("mom")) return "";
            if (trackedRoute == 4 && state.Cards.Contains(1)) return "拿全家福或底片，再用愚者";
            return RouteUnlocks.StatusOf(save,"polaroid")==false&&RouteUnlocks.StatusOf(save,"negative")==false?"照片尚未解锁，妈心后按可用出口推进":"先拿照片，再决定车轮战";
        }
        if ((Edition == IsaacEdition.Plus10 || Edition == IsaacEdition.Plus13) && save != null && RouteUnlocks.StatusOf(save,"void") == true && state.Clear == true && liveGoalTelemetry != null)
        {
            int boss = state.BossId;
            if (boss == 40 && liveGoalTelemetry.Beat("blue") || boss == 54 && liveGoalTelemetry.Beat("lamb") ||
                boss == 55 && liveGoalTelemetry.Beat("mega") || boss == 88 && liveGoalTelemetry.Beat("mother") &&
                Enumerable.Range(0, CompletionMarks.CharacterCount).Any(character => save.Mark(character, 10) > 0)) return "查找战后的虚空入口";
        }
        if (RouteUnlocks.CanTarget(save,"hush") && run.Stage == 8 && state.Clear == true && liveGoalTelemetry != null && (liveGoalTelemetry.Beat("heart") || liveGoalTelemetry.Beat("it_lives")) && run.Seconds <= 1800)
            return "找蓝子宫入口，准备打死寂";
        return state.Type == 5 && state.Clear == true ? compactAction.Text : "";
    }
    Control BuildRoomGuidePanel(Control normal)
    {
        guideRoomPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = DungeonTheme.Night };
        guideRoomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        guideRoomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
        guideRoomPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        guideRoomPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        guideRoomPanel.Controls.Add(normal, 0, 1);
        guideRoomPanel.Controls.Add(roomContextGuide, 0, 0);
        guideRoomPanel.SetColumnSpan(roomContextGuide, 2);
        var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(3) };
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        side.Controls.Add(guideMap, 0, 0);
        guideMapCaption.ForeColor = DungeonTheme.Paper; guideMapCaption.AutoSize = true;
        guideMapCaption.MaximumSize = new Size(150, 0);
        guideMapCaption.Text = "金：隐藏房候选\n紫：超级隐藏房候选\n红：红门候选（参考）\n白：当前房间";
        side.Controls.Add(guideMapCaption, 0, 1);
        Style(guideCrafting, "本房合成表", Glyph.Chest);
        guideCrafting.Click += delegate { ShowCraftingDialog(); };
        side.Controls.Add(guideCrafting, 0, 2);
        guideRoomPanel.Controls.Add(side, 1, 1);
        guideRoomPanel.SizeChanged += delegate { RefreshRoomGuide(); };
        return guideRoomPanel;
    }
    void RefreshRoomGuide()
    {
        if (guideRoomPanel == null || compactMode || selectedPage != 1 || runView != 1) return;
        var guide = LiveGuide;
        BindGuide(roomContextGuide, guide, ActiveRoom(), RunAdvisorEngine.Advice(guide, run, GuideItemName, Edition));
        int height = roomContextGuide.HeightAt(guideRoomPanel.ClientSize.Width);
        int desired = Math.Max(guideRoomPanel.Parent.ClientSize.Height, height + 230);
        if (guideRoomPanel.Height != desired) guideRoomPanel.Height = desired;
        if (guideRoomPanel.RowStyles[0].Height != height) guideRoomPanel.RowStyles[0].Height = height;
        bool mapVisible = guide != null && (guide.Map.Length > 0 || IsTaintedCain);
        int width = mapVisible ? 160 : 0;
        if (guideRoomPanel.ColumnStyles[1].Width != width) guideRoomPanel.ColumnStyles[1].Width = width;
        guideMap.Bind(guide);
        guideMapCaption.Visible = guide != null && guide.Map.Length > 0;
        guideCrafting.Visible = guide != null && IsTaintedCain && guide.Pickups.Length > 0;
    }
}
