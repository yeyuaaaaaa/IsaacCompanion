using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly Label trackingTitle = new Label(), trackingHint = new Label(), runViewStatus = new Label();
    readonly DungeonButton trackRecommended = new DungeonButton(), pickGoal = new DungeonButton();
    readonly Panel goalProgress = new Panel { BackColor = DungeonTheme.Edge };
    int goalProgressValue, goalProgressTotal = 1;
    FlowLayoutPanel runLocalTabs;
    readonly DungeonButton trackSelected = new DungeonButton(), untrack = new DungeonButton();
    readonly DungeonButton[] runTabs = new DungeonButton[5];
    readonly DataGridView roomGrid = Grid(), marksGrid = Grid(), sessionGrid = Grid();
    readonly Control[] runGrids = new Control[5];
    Entry trackedGoal;
    RoomSnapshot roomSnapshot, displayedRoom;
    SaveState roomSave, marksSave;
    DateTime roomSeen;
    int runView;
    bool marksRendered;
    string displayedDecision = "";
    TableLayoutPanel runPane, goalBanner;
    Panel runHeading;
    Control guideHeading, marksHeading, summaryHeading, runVitals;
    Control roomContent, roomEmpty;

    SaveState baselineSave, summaryBaseline, comparedSave;
    string baselinePath, summaryPath, summaryText = "从开局起保持面板打开，回到菜单后查看本局新增进度。";
    DateTime summaryUntil;

    void BuildRunContent(TableLayoutPanel pane)
    {
        runPane = pane;
        pane.SizeChanged += delegate { ResizeRunVitals(); };
        var tracking = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = DungeonTheme.Night, ColumnCount = 2, RowCount = 3, Padding = new Padding(9, 3, 9, 4) };
        tracking.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tracking.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 182));
        tracking.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
        tracking.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tracking.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        trackingTitle.Dock = trackingHint.Dock = DockStyle.Fill;
        trackingTitle.TextAlign = trackingHint.TextAlign = ContentAlignment.MiddleLeft;
        trackingTitle.Font = DungeonTheme.RailType;
        trackingTitle.ForeColor = DungeonTheme.Paper;
        trackingHint.ForeColor = DungeonTheme.Muted;
        trackingHint.AutoEllipsis = true;
        trackingHint.Margin = new Padding(3, 2, 3, 3);
        trackingHint.Font = DungeonTheme.LabelType;
        Style(untrack, "取消追踪", Glyph.Cross);
        untrack.Click += delegate {
            MarkTrackingManual();
            if (trackedRoute >= 0) { trackedMark = -1; trackedRoute = trackedCharacter = -1; UpdateRouteDetails(); NotifyCompanionState(); }
            else SetTrackedGoal(null);
        };
        Style(trackRecommended, "一键追踪推荐目标", Glyph.Pin, true);
        Style(pickGoal, "去图鉴挑选", Glyph.Book);
        trackRecommended.Click += delegate { TrackRecommendedGoal(); };
        pickGoal.Click += delegate { ShowPage(2); };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        foreach (var button in new[] { trackRecommended, pickGoal, untrack })
        {
            button.Size = new Size(180, 32);
            button.Margin = new Padding(0, 2, 0, 0);
            actions.Controls.Add(button);
        }
        var detail = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        detail.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        detail.RowStyles.Add(new RowStyle(SizeType.Absolute, 9));
        detail.Controls.Add(trackingHint, 0, 0);
        goalProgress.Dock = DockStyle.Fill;
        goalProgress.Margin = new Padding(4, 2, 10, 3);
        goalProgress.Paint += delegate(object sender, PaintEventArgs e) {
            using (var brush = new SolidBrush(DungeonTheme.Success))
                e.Graphics.FillRectangle(brush, 0, 0, goalProgress.Width * goalProgressValue / goalProgressTotal, goalProgress.Height);
        };
        detail.Controls.Add(goalProgress, 0, 1);
        tracking.Controls.Add(trackingTitle, 0, 0);
        tracking.Controls.Add(detail, 0, 1);
        tracking.Controls.Add(actions, 1, 0);
        tracking.SetRowSpan(actions, 2);
        tracking.Controls.Add(mainTracker, 0, 2);
        tracking.SetColumnSpan(mainTracker, 2);
        goalBanner = tracking;
        pane.Controls.Add(tracking, 0, 2);
        tracking.SizeChanged += delegate { if (runView == 0 || runView == 1) ResizeTrackingCard(); };

        var tabs = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 1, 0, 0) };
        runLocalTabs = tabs;
        string[] labels = { "本局指引", "房间道具", "通关标记", "", "路线列表" };
        Glyph[] glyphs = { Glyph.Stairs, Glyph.Chest, Glyph.Trophy, Glyph.Book, Glyph.Pin };
        for (int i = 0; i < labels.Length; i++)
        {
            if (i == 3) continue;
            int index = i;
            var button = new DungeonButton();
            Style(button, labels[i], glyphs[i]);
            button.Size = new Size(119, 29);
            button.Click += delegate { SelectRunView(index); };
            runTabs[i] = button;
            tabs.Controls.Add(button);
        }
        pane.Controls.Add(tabs, 0, 3);

        runViewStatus.Dock = DockStyle.Fill;
        runViewStatus.ForeColor = DungeonTheme.Muted;
        runViewStatus.TextAlign = ContentAlignment.MiddleLeft;
        runViewStatus.AutoEllipsis = true;
        pane.Controls.Add(runViewStatus, 0, 4);

        Columns(roomGrid, "底座道具", "效果", "图鉴收集");
        roomGrid.Columns[2].FillWeight = 25;
        roomGrid.Columns[2].MinimumWidth = 88;
        Columns(sessionGrid, "类别", "新增项目", "说明");
        sessionGrid.Columns[0].Width = 118;
        sessionGrid.Columns[1].FillWeight = 40;
        sessionGrid.Columns[2].FillWeight = 60;
        ConfigureMarksGrid();
        var grids = new Panel { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 3) };
        ConfigureRunTargets();
        runGrids[0] = BuildAnalysisView(todays);
        var roomHost = new Panel { Dock = DockStyle.Fill, BackColor = DungeonTheme.Night, AutoScroll = true };
        roomContent = BuildRoomGuidePanel(BuildRoomTools(roomGrid));
        roomContent.Dock = DockStyle.Top;
        roomHost.SizeChanged += delegate { RefreshRoomGuide(); };
        roomEmpty = new Label {
            Dock = DockStyle.Fill, Padding = new Padding(24), TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = DungeonTheme.Paper, BackColor = DungeonTheme.Night,
            Text = "进入单人局后，这里会自动显示房间底座道具、计数骰推演与缺件预警。"
        };
        roomHost.Controls.Add(roomContent);
        roomHost.Controls.Add(roomEmpty);
        runGrids[1] = roomHost;
        runGrids[2] = BuildPostItPage();
        runGrids[3] = BuildRunReport(sessionGrid);
        runGrids[4] = BuildRoutePlanner();
        foreach (var grid in runGrids) grids.Controls.Add(grid);
        pane.Controls.Add(grids, 0, 5);
        RefreshTrackedGoal();
        RefreshIntelStrips();
        SelectRunView(0);
    }

    void AddTrackingControl(TableLayoutPanel pane)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 4, RowCount = 1,MinimumSize=new Size(0,50) };
        row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        Style(trackSelected, "追踪所选目标", Glyph.Pin);
        trackSelected.Anchor = AnchorStyles.Right;
        trackSelected.Height = 31;
        trackSelected.Enabled = false;
        trackSelected.Click += delegate {
            var target = SelectedLibraryEntry;
            if (target == null) return;
            if(!SetTrackedGoal(target))return;
            ShowPage(1);
        };
        ConfigureUnlockChain();
        library.SelectionChanged += delegate { unlockChain.Enabled = trackSelected.Enabled = LibraryKind == 0 && SelectedLibraryEntry != null && !SelectedLibraryEntry.IsMod; };
        saveStatus.Margin=new Padding(3,0,10,0);saveStatus.Padding=Padding.Empty;
        row.Controls.Add(saveStatus, 0, 0);
        row.Controls.Add(unlockChain, 1, 0);
        row.Controls.Add(lookupToggle, 2, 0);
        row.Controls.Add(trackSelected, 3, 0);
        pane.Controls.Add(row, 0, 2);
    }

    Entry SelectedLibraryEntry
    {
        get { return library.SelectedRows.Count == 1 ? library.SelectedRows[0].Tag as Entry : null; }
    }

    void RefreshTrackedGoal()
    {
        var live = RefreshLiveGoalViews();
        var route = TrackedRoutePlan();
        bool hasTarget = trackedGoal != null || route != null;
        trackRecommended.Visible = pickGoal.Visible = !hasTarget;
        untrack.Visible = hasTarget;
        untrack.Enabled = hasTarget;
        if (trackedGoal == null || route != null)
        {
            trackingTitle.Text = route == null ? "未追踪目标" : "正在追踪  ·  " + route.Name;
            trackingHint.Text = route == null ? "追踪后可在这里与置顶小窗查看下一步。" : CompletionMarks.CharacterName(trackedCharacter) + " · " + (route.Known ? "剩余 " + route.Missing.Length + " 个标记" : "通关标记未知");
            if (WaitingForSingleRun) trackingHint.Text = OpeningAdvice(route);
            else if (live.Next.Length > 0) trackingHint.Text = live.Next;
            if (route != null && route.Known) ShowGoalProgress(route.Marks.Length - route.Missing.Length, route.Marks.Length);
            else goalProgress.Visible = false;
            return;
        }
        if (ShowTrackedMarkProgress()) return;
        trackingTitle.Text = "正在追踪  ·  " + trackedGoal.Display;
        if (trackedGoal.ObjectKind != 0)
        {
            trackingHint.Text = WaitingForSingleRun ? OpeningAdvice(null) : trackedGoal.Effect + "\r\n这类物品的收集进度不可用。";
            goalProgress.Visible = false;
            return;
        }
        bool defaultUnlock = false;
        Entry requirement = trackedGoal.Item ? GetUnlockAchievement(trackedGoal, out defaultUnlock) : trackedGoal;
        string condition = requirement != null ? requirement.Rule : defaultUnlock ? "默认解锁" : "";
        string progress = requirement != null && save != null && save.Unlocked(requirement.Id) == true ? "已解锁" : null;
        if (trackedGoal.Item && save != null && save.Collected(trackedGoal.Id) == true) progress = "已收集";
        if (progress == null && run != null && requirement != null)
        {
            progress = run.NextStep(requirement);
            if (progress == null && !run.IsGreed && run.Challenge == 0 && (requirement.Character.Length == 0 || RunState.NormalizeCharacter(requirement.Character) == run.Character))
            {
                if (requirement.Target == "boss_rush" && run.Seconds >= 1200) progress = "已过车轮战的常规时间门槛";
                if (requirement.Target == "hush" && run.Seconds >= 1800) progress = "已过死寂的常规时间门槛";
            }
        }
        if (progress == null)
        {
            if (trackedGoal.Item && (requirement == null || (save != null && save.Collected(trackedGoal.Id) == false && save.Unlocked(requirement.Id) == true)))
                progress = save == null ? "待读取图鉴收集状态" : save.Collected(trackedGoal.Id) == false ? "未收集，留意房间底座" : "收集状态未知";
            else progress = run == null ? "进局后更新进度" : "本局暂无可自动显示的进度";
        }
        if (trackedGoal.Item && progress == "已解锁" && save.Collected(trackedGoal.Id) == false) progress = "已解锁，尚未收集";
        if (WaitingForSingleRun) trackingHint.Text = OpeningAdvice(null);
        else if (condition.Length == 0) trackingHint.Text = progress;
        else trackingHint.Text = progress + (mainTracker.HasProgress ? " · " : "\n") + condition;
        bool? complete = save == null ? (bool?)null : trackedGoal.Item ? save.Collected(trackedGoal.Id) : save.Unlocked(trackedGoal.Id);
        if (mainTracker.HasProgress) goalProgress.Visible = false;
        else if (complete == true) ShowGoalProgress(1, 1);
        else if (complete == false) ShowGoalProgress(0, 1);
        else goalProgress.Visible = false;
    }

    void ShowGoalProgress(int current, int total)
    {
        current = Math.Min(total, current);
        if (goalProgressValue != current || goalProgressTotal != total)
        {
            goalProgressValue = current;
            goalProgressTotal = Math.Max(1, total);
            goalProgress.Invalidate();
        }
        goalProgress.AccessibleName = "追踪进度 " + current + " / " + total;
        goalProgress.Visible = true;
    }

    void TrackRecommendedGoal()
    {
        // Prefer a goal actionable in the current run since this button lives on the run page.
        var target = RunTargets().FirstOrDefault();
        if (target != null) SetTrackedGoal(target);
        else
        {
            var recommendation = NextRunAdvisor.Recommend(catalog, save);
            if (recommendation != null) TrackNextRun(recommendation);
            else status.Text = "暂无可推荐的目标，进入一局或读取存档后再试，也可以去图鉴挑选。";
        }
    }

    Entry GetUnlockAchievement(Entry item, out bool defaultUnlock)
    {
        if (item.IsMod) { defaultUnlock = true; return null; }
        int id;
        if (!liveItemLocks.TryGetValue(item.Id, out id)) id = ItemLookup.AchievementFor(item);
        defaultUnlock = id == -1;
        Entry achievement;
        return id > 0 && catalog.ByAchievement.TryGetValue(id, out achievement) ? achievement : null;
    }

    void SelectRunView(int index)
    {
        SaveNavigationBefore();
        runView = index;
        bool guiding = index == 0 || index == 1;
        bool routes = index == 2 || index == 4;
        guideHeading.Visible = guiding;
        marksHeading.Visible = routes;
        summaryHeading.Visible = !guiding && !routes;
        runVitals.Visible = guiding;
        ResizeRunVitals();
        goalBanner.Visible = guiding;
        if (guiding) ResizeTrackingCard(); else runPane.RowStyles[2].Height = 0;
        runLocalTabs.Visible = guiding || routes;
        runPane.RowStyles[3].Height = guiding || routes ? 40 : 0;
        for (int i = 0; i < runGrids.Length; i++)
        {
            runGrids[i].Visible = i == index;
            if (runTabs[i] == null) continue;
            runTabs[i].Visible = i <= 1 ? guiding : routes;
            runTabs[i].Kind = i == index ? DungeonButtonKind.Primary : DungeonButtonKind.Quiet;
            runTabs[i].Invalidate();
        }
        RefreshRunView();
        RefreshSidebarSelection();
        RememberNavigation();
    }

    void RefreshRunView()
    {
        if (runView != 1) runViewStatus.ForeColor = DungeonTheme.Muted;
        if (runView == 1) { ShowRoomItems(); RefreshRoomGuide(); }
        else if (runView == 2)
        {
            RefreshPostIt();
            ShowMarks();
            if (!showMarkTable) runViewStatus.Text = save == null ? "从顶部选择存档以查看通关标记。" : "切换角色，点击便签图标查看通关状态与奖励。";
        }
        else if (runView == 3) runViewStatus.Text = summaryText;
        else if (runView == 4) RefreshPlanner();
        else runViewStatus.Text = run == null ? "进局后会显示当前可尝试的解锁目标。" : todays.Rows.Count == 0 ? "当前没有匹配目标。" : "双击可做目标即可追踪。";
    }

    void ConfigureRunTargets()
    {
        todays.BackgroundColor = DungeonTheme.Night;
        todays.GridColor = DungeonTheme.Edge;
        todays.DefaultCellStyle.BackColor = DungeonTheme.Surface;
        todays.DefaultCellStyle.ForeColor = DungeonTheme.Linen;
        todays.AlternatingRowsDefaultCellStyle.BackColor = DungeonTheme.TableAlternate;
        todays.DefaultCellStyle.SelectionBackColor = DungeonTheme.TableSelection;
        todays.DefaultCellStyle.Padding = new Padding(10, 7, 10, 7);
        todays.Columns[0].DefaultCellStyle.Padding = new Padding(33, 7, 8, 7);
        todays.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        todays.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        todays.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e) {
            if (e.RowIndex < 0) return;
            var target = todays.Rows[e.RowIndex].Tag as Entry;
            if (target != null) SetTrackedGoal(target);
        };
    }

    IEnumerable<Entry> RunTargets()
    {
        return run == null ? Enumerable.Empty<Entry>() : catalog.Achievements.Where(entry => entry.Id < 638
            && (save == null || save.Unlocked(entry.Id) != true) && RouteUnlocks.CanGoal(save,entry) && run.NextStep(entry) != null);
    }

    void RefreshRunTargets()
    {
        var entries = RunTargets().ToArray();
        // A clock update usually changes hints but not membership. Keep scroll and selection in that case.
        if (todays.Rows.Count == entries.Length && todays.Rows.Cast<DataGridViewRow>().Select(row => row.Tag).SequenceEqual(entries.Cast<object>()))
        {
            for (int i = 0; i < entries.Length; i++)
            {
                string hint = run.NextStep(entries[i]);
                var cell = todays.Rows[i].Cells[2];
                if (!Equals(cell.Value, hint)) cell.Value = hint;
            }
            return;
        }
        int scroll = todays.FirstDisplayedScrollingRowIndex;
        todays.Rows.Clear();
        foreach (var entry in entries)
        {
            int row = todays.Rows.Add(entry.Display, entry.Rule, run.NextStep(entry));
            todays.Rows[row].Tag = entry;
        }
        if (scroll >= 0 && scroll < todays.Rows.Count) todays.FirstDisplayedScrollingRowIndex = scroll;
    }

    void ReadRoom(string data)
    {
        if (!linked || !ready || readingInitialLog) return;
        ObserveRoom(RoomSnapshot.Parse(data, nonce, grantRunKey));
    }

    void ObserveRoom(RoomSnapshot snapshot)
    {
        if (snapshot == null) return;
        var now = DateTime.UtcNow;
        // The current bridge also emits legacy packets so older panels can still show room items.
        if (!snapshot.Extended && roomSnapshot != null && roomSnapshot.Extended
            && snapshot.RunKey == roomSnapshot.RunKey && now - roomSeen < TimeSpan.FromSeconds(15)) return;
        roomSeen = now;
        if (roomSnapshot == null || !roomSnapshot.SameContent(snapshot)) roomSnapshot = snapshot;
    }

    void ShowRoomItems()
    {
        var activeRoom = ActiveRoom();
        bool noRun = run == null && activeRoom == null;
        roomEmpty.Visible = noRun;
        roomContent.Visible = !noRun;
        RefreshRoomActions();
        var advice = CurrentAdvice;
        RefreshFormBars(runFormBars, advice);
        string decision=activeRoom==null?"":String.Join("|",activeRoom.Ids.Select(id=>ActionGuideEngine.Decision(GuideItem(id),LiveGuide,run)));
        if (decision != displayedDecision || activeRoom != displayedRoom || save != roomSave || advice != renderedRoomAdvice || displayAdviceQuiet != quietMode.Checked || displayedRisk != HighRiskWarnings(activeRoom, LiveGuide))
        {
            displayedDecision = decision;
            displayedRisk = HighRiskWarnings(activeRoom, LiveGuide);
            renderedRoomAdvice = advice;
            displayAdviceQuiet = quietMode.Checked;
            roomSave = save;
            int? previousPedestal = roomGrid.SelectedRows.Count == 1 ? roomGrid.SelectedRows[0].Tag as int? : null;
            if (activeRoom == null || displayedRoom == null || activeRoom.RoomKey != displayedRoom.RoomKey) previousPedestal = null;
            displayedRoom = activeRoom;
            roomGrid.Rows.Clear();
            if (activeRoom != null)
            {
                var items = activeRoom.Ids.GroupBy(id => id)
                    .Select(group => new { Id = group.Key, Count = group.Count(), Entry = GuideItem(group.Key) })
                    .Select(x => new { x.Id, x.Count, x.Entry, Collected = x.Entry == null || save == null ? null : save.Collected(x.Id) })
                    .OrderBy(x => x.Collected == false ? 0 : x.Collected == true ? 2 : 1);
                foreach (var item in items)
                {
                    string title = item.Entry != null ? item.Entry.Display : item.Id == 0 ? "问号道具" : "未知道具 #" + item.Id;
                    if (item.Count > 1) title += " ×" + item.Count;
                    string description = item.Entry == null ? (item.Id == 0 ? "道具身份被遮挡" : "图鉴无对应条目") : item.Entry.Effect;
                    string shortDecision = ActionGuideEngine.Decision(item.Entry, LiveGuide, run);
                    if (shortDecision.Length > 0) description += Environment.NewLine + shortDecision;
                    string suit = SetHint(item.Id, advice, activeRoom);
                    if (suit.Length != 0) description += Environment.NewLine + suit;
                    var risks = HighRiskSynergies.Warnings(item.Id, LiveGuide, run);
                    if (!quietMode.Checked && risks.Length > 0) description += Environment.NewLine + "⚠ 冲突预警：" + String.Join("；", risks);
                    int row = roomGrid.Rows.Add(title, description, item.Collected == false ? "未收集" : item.Collected == true ? "已收集" : "未知");
                    roomGrid.Rows[row].Tag = item.Id;
                    if (item.Collected.HasValue)
                        roomGrid.Rows[row].Cells[2].Style.ForeColor = item.Collected.Value ? DungeonTheme.Success : DungeonTheme.Important;
                    if (!quietMode.Checked && (suit.Length != 0 || risks.Length > 0))
                        roomGrid.Rows[row].Cells[1].Style.ForeColor = DungeonTheme.Important;
                }
                roomGrid.ClearSelection();
                if (previousPedestal.HasValue)
                    foreach (DataGridViewRow row in roomGrid.Rows)
                        if (Equals(row.Tag, previousPedestal.Value)) { roomGrid.CurrentCell = row.Cells[0]; row.Selected = true; break; }
            }
        }
        runViewStatus.Text = activeRoom == null ? "请连接新版桥接并进入单人局。" : activeRoom.Ids.Length == 0 ? "当前房间没有底座道具。" :
            "当前房间  ·  " + activeRoom.Ids.Length + " 件底座道具  ·  收集状态以图鉴所选存档为准";
        RefreshRoomSpin();
        string alert = ActiveMissingReminder(activeRoom);
        runViewStatus.ForeColor = alert == null ? DungeonTheme.Muted : DungeonTheme.Important;
        if (alert != null) runViewStatus.Text = alert;
        else if (activeRoom != null && !activeRoom.Extended)
            runViewStatus.Text += "  ·  更新桥接可使用房间标记";
    }

    void ConfigureMarksGrid()
    {
        marksGrid.EnableHeadersVisualStyles = false;
        marksGrid.ColumnHeadersDefaultCellStyle.BackColor = DungeonTheme.Night;
        marksGrid.ColumnHeadersDefaultCellStyle.ForeColor = DungeonTheme.Linen;
        marksGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        marksGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        marksGrid.DefaultCellStyle.BackColor = DungeonTheme.TableBase;
        marksGrid.GridColor = DungeonTheme.Edge;
        marksGrid.DefaultCellStyle.ForeColor = DungeonTheme.Linen;
        marksGrid.DefaultCellStyle.SelectionBackColor = DungeonTheme.Red;
        marksGrid.DefaultCellStyle.SelectionForeColor = DungeonTheme.Linen;
        marksGrid.AlternatingRowsDefaultCellStyle.BackColor = DungeonTheme.TableAlternate;
        marksGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        marksGrid.ColumnHeadersHeight = 42;
        marksGrid.RowTemplate.MinimumHeight = 29;
        marksGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        marksGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "角色", Width = 103 });
        var brief = new[] { "妈心", "以撒", "撒但", "车轮战", "???", "羔羊", "超撒", "贪婪", "死寂", "百变怪", "母亲", "祸兽" };
        for (int i = 0; i < brief.Length; i++) marksGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = brief[i], ToolTipText = CompletionMarks.Names[i], AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 32 });
        foreach (DataGridViewColumn column in marksGrid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        marksGrid.CellEnter += delegate(object sender, DataGridViewCellEventArgs e) { ShowMarkDetails(e.RowIndex, e.ColumnIndex); };
    }

    void ShowMarks()
    {
        if (marksRendered && marksSave == save) return;
        int previousRow = marksGrid.CurrentCell == null ? -1 : marksGrid.CurrentCell.RowIndex;
        int previousColumn = marksGrid.CurrentCell == null ? -1 : marksGrid.CurrentCell.ColumnIndex;
        marksSave = save;
        marksRendered = true;
        marksGrid.Rows.Clear();
        for (int i = 0; i < CompletionMarks.CharacterCount; i++)
        {
            int row = marksGrid.Rows.Add(CompletionMarks.CharacterName(i));
            for (int m = 0; m < CompletionMarks.MarkCount; m++)
            {
                var cell = marksGrid.Rows[row].Cells[m + 1];
                int? value = save == null ? null : save.Mark(i, m);
                cell.Value = value == 2 ? "困难" : value == 1 ? "普通" : value == 0 ? "—" : "?";
                if (value == 2) cell.Style.ForeColor = DungeonTheme.Success;
                if (value == 1) cell.Style.ForeColor = DungeonTheme.Important;
                cell.ToolTipText = MarkDetails(i, m);
            }
        }
        if (previousRow >= 0) marksGrid.CurrentCell = marksGrid.Rows[previousRow].Cells[previousColumn];
        else ShowMarkDetails(-1, 0);
    }

    string MarkDetails(int character, int mark)
    {
        string key = CompletionMarks.CharacterKey(character);
        var rewards = catalog.Achievements.Where(x => x.Target == CompletionMarks.Targets[mark] && RunState.NormalizeCharacter(x.Character) == key)
            .Select(x => x.Display).Distinct().ToArray();
        return CompletionMarks.CharacterName(character) + " · " + CompletionMarks.Names[mark] + " · " + CompletionMarks.Difficulty(save == null ? null : save.Mark(character, mark))
            + "\n" + CompletionMarks.Routes[mark] + (rewards.Length > 0 ? " 解锁项  " + String.Join("、", rewards) : "");
    }

    void ShowMarkDetails(int row, int column)
    {
        if (runView != 2) return;
        runViewStatus.Text = column > 0 && row >= 0 ? MarkDetails(row, column - 1) :
            (save == null || save.Mark(0, 0) == null ? "先在图鉴选择可读取的存档。" : "点击标记格查看路线和关联解锁项。");
    }

    void BeginRunComparison()
    {
        if (readingInitialLog) return;
        reportRun = null; reportGuide = null; reportSnapshot = null; RefreshReportFooter();
        baselineSave = save;
        baselinePath = currentSave;
        summaryBaseline = null;
        summaryUntil = DateTime.MinValue;
    }

    void FinishRunComparison()
    {
        if (readingInitialLog) return;
        summaryBaseline = baselineSave;
        summaryPath = baselinePath;
        baselineSave = null;
        baselinePath = null;
        comparedSave = null;
        sessionGrid.Rows.Clear();
        summaryUntil = summaryBaseline == null ? DateTime.MinValue : DateTime.UtcNow.AddSeconds(18);
        summaryText = summaryBaseline == null ? "本局开局时尚未捕捉存档，下一局可以对比。" : "正在等待存档写入……";
    }

    void UpdateRunComparison()
    {
        if (summaryBaseline == null) { if (runView == 3) runViewStatus.Text = summaryText; return; }
        if (DateTime.UtcNow > summaryUntil)
        {
            summaryBaseline = null;
            if (summaryText == "正在等待存档写入……") summaryText = "未检测到新的存档进度。";
        }
        else if (save != null && String.Equals(currentSave, summaryPath, StringComparison.OrdinalIgnoreCase) && comparedSave != save)
        {
            comparedSave = save;
            var changes = ProgressChange.Compare(catalog, summaryBaseline, save);
            sessionGrid.Rows.Clear();
            foreach (var change in changes) sessionGrid.Rows.Add(change.Kind, change.Name, change.Details);
            summaryText = changes.Count == 0 ? "正在等待存档写入……" : "本局新增存档记录  ·  " + changes.Count + " 项";
        }
        if (runView == 3) runViewStatus.Text = summaryText;
    }
}
