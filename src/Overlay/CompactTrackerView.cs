using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class CompactTrackerView : Control
{
    const int RowHeight = 23;
    LiveGoalState state = new LiveGoalState();
    string signature = "";
    public bool HasProgress { get { return state.Threshold > 0; } }

    public CompactTrackerView()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Font = DungeonTheme.LabelType;
        BackColor = DungeonTheme.Night;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AccessibleName = "实时追踪进度";
    }

    public void Bind(LiveGoalState next)
    {
        var nextSignature = String.Join("|", next.Nodes.Select(node => node.Text + node.Done + node.Current)) +
            "|" + next.Progress + "|" + String.Join("|", next.Badges) + "|" + next.Hint;
        if (nextSignature == signature) return;
        state = next;
        signature = nextSignature;
        AccessibleDescription = String.Join(" → ", state.Nodes.Select(node => Caption(node))) + " " + state.Progress + " " + String.Join("、", state.Badges) + " " + state.Hint;
        Invalidate();
    }

    static string Caption(LiveGoalState.Node node) { return (node.Done ? "✓ " : node.Current ? "▶ " : "") + node.Text; }

    int DrawNodes(Graphics graphics, int width)
    {
        int x = 4, y = 2;
        for (int i = 0; i < state.Nodes.Length; i++)
        {
            var node = state.Nodes[i];
            string text = Caption(node);
            int arrow = i == 0 ? 0 : 15;
            int w = Math.Min(width - 8 - arrow, TextRenderer.MeasureText(text, Font).Width + 8);
            if (x > 4 && x + arrow + w > width - 4) { x = 4; y += RowHeight; }
            if (graphics != null && arrow > 0)
                DungeonTheme.Text(graphics, "→", Font, DungeonTheme.Muted, new Rectangle(x, y, arrow, RowHeight - 4));
            x += arrow;
            if (graphics != null)
            {
                var rectangle = new Rectangle(x, y, w - 1, RowHeight - 4);
                Color accent = node.Done ? DungeonTheme.Success : node.Current ? DungeonTheme.Important : DungeonTheme.Muted;
                using (var fill = new SolidBrush(node.Current ? DungeonTheme.TableSelection : DungeonTheme.TableBase)) graphics.FillRectangle(fill, rectangle);
                using (var outline = new Pen(node.Current || node.Done ? accent : DungeonTheme.Edge)) graphics.DrawRectangle(outline, rectangle);
                DungeonTheme.Text(graphics, text, Font, accent, rectangle, TextFormatFlags.HorizontalCenter);
            }
            x += w + 5;
        }
        return state.Nodes.Length == 0 ? 0 : y + RowHeight;
    }

    int DrawBadges(Graphics graphics, int width, int top)
    {
        if (state.Badges.Length == 0) return 0;
        const int badgeHeight = 21;
        int x = 4, y = top + 2;
        foreach (string text in state.Badges)
        {
            int w = Math.Min(width - 8, TextRenderer.MeasureText(text, Font).Width + 8);
            if (x > 4 && x + w > width - 4) { x = 4; y += badgeHeight; }
            if (graphics != null)
            {
                var rect = new Rectangle(x, y, w, badgeHeight - 4);
                bool obtained = text.EndsWith("已拿", StringComparison.Ordinal) || text.EndsWith("已进", StringComparison.Ordinal) || text.EndsWith("2/2", StringComparison.Ordinal);
                Color accent = obtained ? DungeonTheme.Success : DungeonTheme.Paper;
                using (var fill = new SolidBrush(DungeonTheme.Surface)) graphics.FillRectangle(fill, rect);
                using (var outline = new Pen(obtained ? DungeonTheme.SuccessInk : DungeonTheme.Edge)) graphics.DrawRectangle(outline, rect);
                DungeonTheme.Text(graphics, text, Font, accent, rect, TextFormatFlags.HorizontalCenter);
            }
            x += w + 5;
        }
        return y - top + badgeHeight;
    }

    int WrapHeight(string text, int width)
    {
        return text.Length == 0 ? 0 : TextRenderer.MeasureText(text, Font, new Size(width, 4096), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 3;
    }

    public int HeightAt(int width)
    {
        if (width <= 24) return 0;
        return DrawNodes(null, width) + (state.Progress.Length == 0 ? 0 : 28) + DrawBadges(null, width, 0) + WrapHeight(state.Hint, width - 8);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 24) return;
        int y = DrawNodes(e.Graphics, Width);
        if (state.Progress.Length != 0)
        {
            decimal fraction = Math.Min(1m, (state.Value ?? 0) / state.Threshold);
            Color color = fraction == 1 ? DungeonTheme.Success : fraction >= .75m ? DungeonTheme.Important : DungeonTheme.Glow;
            DungeonTheme.Text(e.Graphics, state.Progress, Font, state.Value.HasValue ? color : DungeonTheme.Muted, new Rectangle(4, y, Width - 8, 19));
            var bar = new Rectangle(4, y + 20, Width - 8, 5);
            using (var background = new SolidBrush(DungeonTheme.Edge)) e.Graphics.FillRectangle(background, bar);
            using (var fill = new SolidBrush(color)) e.Graphics.FillRectangle(fill, bar.X, bar.Y, (int)(bar.Width * fraction), bar.Height);
            y += 28;
        }
        y += DrawBadges(e.Graphics, Width, y);
        DrawWrapped(e.Graphics, state.Hint, y, DungeonTheme.Important);
    }

    int DrawWrapped(Graphics graphics, string text, int y, Color color)
    {
        int height = WrapHeight(text, Width - 8);
        if (height != 0) TextRenderer.DrawText(graphics, text, Font, new Rectangle(4, y, Width - 8, height), color,
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        return height;
    }
}

internal sealed partial class PanelWindow
{
    readonly CompactTrackerView compactTracker = new CompactTrackerView(), mainTracker = new CompactTrackerView();
    LiveGoalTelemetry liveGoalTelemetry;
    SaveState recommendationSave;
    NextRunAdvisor cachedOpening;

    NextRunAdvisor OpeningRecommendation()
    {
        if(trackingSlotPending||SaveSelectionPending)return null;
        if (recommendationSave != save)
        {
            recommendationSave = save;
            cachedOpening = NextRunAdvisor.Recommend(catalog, save);
        }
        return cachedOpening;
    }

    Entry LiveTrackedRequirement()
    {
        if (trackedGoal == null || !trackedGoal.Item) return trackedGoal;
        bool defaultUnlock;
        return UnlockForCatalogEntry(trackedGoal, out defaultUnlock);
    }

    bool WaitingForSingleRun { get { return run == null && linked && !restartPending && !bridgeSoloOnly && EffectiveSafetyMode != "online" && EffectiveSafetyMode != "daily" && EffectiveSafetyMode != "coop"; } }

    string OpeningAdvice(CollectionRoute plan)
    {
        Entry goal = plan == null ? LiveTrackedRequirement() ?? trackedGoal : null;
        return LiveGoalEvaluator.StartAdvice(goal, trackedCharacter, plan, goal == null && plan == null ? OpeningRecommendation() : null);
    }

    LiveGoalState RefreshLiveGoalViews()
    {
        var intel = LiveIntel;
        var data = intel == null ? null : liveGoalTelemetry;
        var plan=TrackedRoutePlan();
        Entry evaluatedGoal=plan==null?LiveTrackedRequirement():new Entry{Target=plan.Target,Character="",OriginalRule="",Rule=""};
        var state = LiveGoalEvaluator.Evaluate(evaluatedGoal, trackedRoute, run, ActiveRoom(), intel, data,save);
        var actions = CurrentTacticalHints();
        if (actions.Length > 0) state.Next = actions[0];
        string warning=TrackedEntranceWarning();
        if(warning.Length>0){state.Hint=warning;state.Next=warning;}
        else if((save==null||RouteUnlocks.Available(save,TrackedEntranceTarget())==null)&&(trackedGoal!=null||plan!=null))state.Hint="未读到解锁状态（保守放行）"+(state.Hint.Length==0?"":" · "+state.Hint);
        compactTracker.Bind(state);
        mainTracker.Bind(state);
        if (!compactMode && runPane != null && (runView == 0 || runView == 1)) ResizeTrackingCard();
        return state;
    }

    void ResizeTrackingCard()
    {
        int height = mainTracker.HeightAt(Math.Max(1, goalBanner.ClientSize.Width - goalBanner.Padding.Horizontal));
        var style = runPane.RowStyles[2];
        mainTracker.Visible = height > 0;
        if (goalBanner.RowStyles[2].Height != height) goalBanner.RowStyles[2].Height = height;
        var savedProgressRow = ((TableLayoutPanel)goalProgress.Parent).RowStyles[1];
        int savedProgressHeight = mainTracker.HasProgress ? 0 : 9;
        if (savedProgressRow.Height != savedProgressHeight) savedProgressRow.Height = savedProgressHeight;
        int headerHeight = height > 0 && (trackedGoal != null || trackedRoute >= 0) ? 79 : 92;
        if (style.Height != headerHeight + height) style.Height = headerHeight + height;
    }
}
