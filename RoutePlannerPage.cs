using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly ComboBox routeCharacter = new DungeonComboBox();
    readonly DataGridView routeGrid = Grid();
    readonly TextBox routeDetails = new TextBox();
    readonly DungeonButton routeTrack = new DungeonButton();
    SaveState plannedSave;
    int plannedCharacter = -1, trackedRoute = -1, trackedCharacter = -1;
    CollectionRoute[] plans, pinnedPlans;
    SaveState pinnedSave;
    int pinnedCharacter = -1;

    Control BuildRoutePlanner()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 164));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 61));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 39));
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoSize = true };
        toolbar.Controls.Add(new Label { Text = "规划角色", AutoSize = true, ForeColor = DungeonTheme.Paper, Margin = new Padding(2, 8, 6, 0) });
        routeCharacter.Width = 173;
        routeCharacter.AccessibleName = "规划角色";
        routeCharacter.DropDownStyle = ComboBoxStyle.DropDownList;
        StyleInput(routeCharacter);
        routeCharacter.Items.Add("自动 · 当前角色 / 以撒");
        for (int i = 0; i < CompletionMarks.CharacterCount; i++) routeCharacter.Items.Add(CompletionMarks.CharacterName(i));
        routeCharacter.SelectedIndex = 0;
        routeCharacter.SelectedIndexChanged += delegate { RefreshPlanner(); };
        toolbar.Controls.Add(routeCharacter);
        Style(routeTrack, "追踪此路线", Glyph.Pin);
        routeTrack.Height = 30;
        routeTrack.Click += delegate {
            int index = SelectedRoute();
            if (index < 0) return;
            ClearTrackingCompletionNotice();
            MarkTrackingManual();
            trackedMark = -1; trackedGoal = null;
            bool clear = trackedRoute == index && trackedCharacter == plannedCharacter;
            trackedRoute = clear ? -1 : index;
            trackedCharacter = clear ? -1 : plannedCharacter;
            UpdateRouteDetails();
            RefreshPlanner();
            NotifyCompanionState();
        };
        toolbar.Controls.Add(routeTrack);
        toolbar.Controls.Add(NextRunButton());
        toolbar.Controls.Add(DeadGodButton());
        panel.Controls.Add(toolbar, 0, 0);
        Columns(routeGrid, "单局路线", "待补通关标记", "关联解锁");
        routeGrid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="入口状态",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill});
        routeGrid.Columns[3].FillWeight=38;routeGrid.Columns[3].MinimumWidth=128;
        routeGrid.Columns[0].Width = 155;
        routeGrid.Columns[1].FillWeight = 28;
        routeGrid.Columns[2].FillWeight = 28;
        routeGrid.Columns[2].MinimumWidth = 91;
        foreach (DataGridViewColumn column in routeGrid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        routeGrid.SelectionChanged += delegate { UpdateRouteDetails(); };
        panel.Controls.Add(BuildPriorityUnlocks(), 0, 1);
        Disposed += delegate { priorityDoneFont.Dispose(); };
        panel.Controls.Add(routeGrid, 0, 2);
        routeDetails.Dock = DockStyle.Fill;
        routeDetails.Margin = new Padding(0, 6, 0, 0);
        routeDetails.Multiline = routeDetails.ReadOnly = true;
        routeDetails.ScrollBars = ScrollBars.Vertical;
        routeDetails.AccessibleName = "路线走法、前置与关联解锁";
        StyleInput(routeDetails);
        panel.Controls.Add(routeDetails, 0, 3);
        return panel;
    }

    int SelectedRoute()
    {
        return routeGrid.SelectedRows.Count == 1 ? routeGrid.SelectedRows[0].Index : -1;
    }

    void RefreshPlanner()
    {
        RefreshPriorityUnlocks();
        int character = routeCharacter.SelectedIndex - 1;
        if (character < 0)
        {
            character = 0;
            if (run != null)
                for (int i = 0; i < CompletionMarks.CharacterCount; i++)
                    if (run.Character == CompletionMarks.CharacterKey(i)) { character = i; break; }
        }
        if (plans == null || plannedCharacter != character || plannedSave != save)
        {
            int selected = Math.Max(0, SelectedRoute());
            plannedCharacter = character;
            plannedSave = save;
            plans = CollectionRoute.Build(catalog, save, character);
            routeGrid.Rows.Clear();
            foreach (var plan in plans)
            {
                int row=routeGrid.Rows.Add(plan.Name,!plan.CanRecommend(save)?"入口未解锁":!plan.Known?"未知":plan.Missing.Length==0?"标记已齐":"待补 "+plan.Missing.Length+" 枚",save==null?"未知":plan.Unlocks.Length+" 项",plan.GateState(save));
                routeGrid.Rows[row].Cells[0].ToolTipText=plan.Hint;
                if(!plan.CanRecommend(save))routeGrid.Rows[row].DefaultCellStyle.ForeColor=DungeonTheme.WarningText;
            }
            routeGrid.CurrentCell = routeGrid.Rows[selected].Cells[0];
            UpdateRouteDetails();
        }
        string liveHint = CurrentRouteReminder(ActiveRoom());
        runViewStatus.ForeColor = liveHint != null && !quietMode.Checked ? DungeonTheme.Important : DungeonTheme.Muted;
        if (liveHint != null && !quietMode.Checked) { runViewStatus.Text = "路线提醒 · " + liveHint; return; }
        runViewStatus.Text = CompletionMarks.CharacterName(character) + "  ·  " + (save == null ? "待读取图鉴所选存档" : "以图鉴所选存档为准") + "  ·  点击路线查看走法与前置";
    }

    void UpdateRouteDetails()
    {
        int index = SelectedRoute();
        routeTrack.Enabled = index >= 0;
        routeTrack.Text = index >= 0 && trackedRoute == index && trackedCharacter == plannedCharacter ? "取消路线追踪" : "追踪此路线";
        if (index < 0 || plans == null) { routeDetails.Text = ""; return; }
        var plan = plans[index];
        routeDetails.Text = plan.Hint + "\r\n\r\n所选存档 · 十一项入口与场景解锁\r\n"+RouteUnlocks.Summary(save)+ (plan.Unlocks.Length == 0 ? "" : "\r\n\r\n关联解锁（含可能另有条件的项目）\r\n" +
            String.Join("\r\n", plan.Unlocks.Select(x => x.Display + " · " + x.Rule)));
    }

    string CurrentRouteReminder(RoomSnapshot room)
    {
        if (!linked || !ready || run == null || trackedRoute < 0) return null;
        if (run.Character != CompletionMarks.CharacterKey(trackedCharacter))
            return "当前角色与所追踪路线不同。";
        string warning=TrackedEntranceWarning();
        return warning.Length>0?warning:TrackedRouteAction();
    }

    CollectionRoute TrackedRoutePlan()
    {
        if (trackedRoute < 0 || trackedCharacter < 0) return null;
        if (pinnedPlans == null || pinnedSave != save || pinnedCharacter != trackedCharacter)
        {
            pinnedSave = save;
            pinnedCharacter = trackedCharacter;
            pinnedPlans = CollectionRoute.Build(catalog, save, trackedCharacter);
        }
        return pinnedPlans[trackedRoute];
    }

    string TrackedRouteText()
    {
        var plan = TrackedRoutePlan();
        if (plan == null) return null;
        return CompletionMarks.CharacterName(trackedCharacter) + " · " + plan.Name + "\n" + plan.Progress;
    }
}
