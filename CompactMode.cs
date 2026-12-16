using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly DungeonButton compactToggle = new DungeonButton(), compactRestore = new DungeonButton();
    readonly LinkLabel compactGoal = new LinkLabel();
    readonly Label compactItems = new Label();
    readonly FlowLayoutPanel compactItemLinks = new FlowLayoutPanel();
    readonly CheckBox quietMode = new CheckBox(), followGame = new CheckBox();
    Control fullLayout, compactLayout;
    Rectangle fullBounds, compactBounds;
    Size fullMinimum;
    FormWindowState fullWindowState;
    FormBorderStyle fullBorderStyle;
    bool compactMode, fullTopMost, fullMaximizeBox, followMinimized;
    RoomSnapshot compactRoom;
    SaveState compactSave;
    string compactRoomText;

    const int ShowMinimizedWithoutActivation = 7, ShowNormalWithoutActivation = 4;
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);

    void BuildCompactLayout()
    {
        var layout = new DungeonSurface { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 16, Padding = new Padding(10, 6, 10, 7), Visible = false };
        layout.Paint += delegate(object sender, PaintEventArgs e) {
            using (var pen = new Pen(DungeonTheme.CompactEdge))
                e.Graphics.DrawRectangle(pen, 0, 0, layout.ClientSize.Width - 1, layout.ClientSize.Height - 1);
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int row = 0; row < layout.RowCount; row++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        layout.Controls.Add(BuildCompactHeader(), 0, 0);

        ConfigureCompactLabel(compactGoal);
        StyleCompactLink(compactGoal);
        ConfigureCompactLabel(compactAction);
        compactAction.ForeColor = DungeonTheme.Linen;
        foreach (Label text in new Label[] { compactGoal, compactAction })
            text.AutoEllipsis = false;
        compactGoal.LinkClicked += delegate {
            if (trackedMark >= 0) OpenTrackedMarkDetails();
            else if (trackedRoute >= 0) OpenCompactRoute();
            else if (trackedGoal != null) { BeginCompactDetails(); OpenSearchEntry(trackedGoal); }
            else if (WaitingForSingleRun && OpeningRecommendation() != null) TrackNextRun(OpeningRecommendation());
        };
        var direction = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        direction.RowStyles.Add(new RowStyle(SizeType.Absolute));
        direction.RowStyles.Add(new RowStyle(SizeType.Absolute));
        direction.RowStyles.Add(new RowStyle(SizeType.Absolute));
        direction.Controls.Add(compactGoal, 0, 0);
        direction.Controls.Add(compactAction, 0, 1);
        direction.Controls.Add(compactTracker, 0, 2);
        MountCompactRouteTrigger(direction);
        layout.Controls.Add(direction, 0, 1);

        var roomItems = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 3, 0, 0), BackColor = DungeonTheme.Night };
        roomItems.RowStyles.Add(new RowStyle(SizeType.Absolute));
        roomItems.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        ConfigureCompactLabel(compactItems);
        compactItems.Margin = Padding.Empty;
        roomItems.Controls.Add(compactItems, 0, 0);
        compactItemLinks.Dock = DockStyle.Fill;
        compactItemLinks.AutoScroll = true;
        compactItemLinks.Padding = new Padding(6, 0, 6, 0);
        compactItemLinks.Margin = Padding.Empty;
        roomItems.Controls.Add(compactItemLinks, 0, 1);
        layout.Controls.Add(roomItems, 0, 2);

        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        quietMode.Text = "安静模式";
        quietMode.AccessibleDescription = "暂停缺件和路线高亮提示，继续更新本局和图鉴数据";
        followGame.Text = "切出游戏时收起";
        followGame.AccessibleDescription = "切到其他应用时将小窗收起到任务栏，回到游戏时恢复";
        foreach (var option in new[] { quietMode, followGame })
        {
            option.AutoSize = true;
            option.ForeColor = DungeonTheme.Paper;
            option.Margin = new Padding(5, 5, 12, 2);
            options.Controls.Add(option);
        }
        quietMode.CheckedChanged += delegate {
            if (quietMode.Checked) recentMissing = null;
            PreferencesChanged();
        };
        followGame.CheckedChanged += delegate { PreferencesChanged(); RefreshCompactForeground(); };
        ConfigureCompactLabel(compactSacrifice);
        compactSacrifice.AutoEllipsis = false;
        compactSacrifice.ForeColor = DungeonTheme.Important;
        layout.Controls.Add(compactSacrifice, 0, 3);
        ConfigureCompactLabel(compactLiveAdvice);
        compactLiveAdvice.AutoEllipsis = false;
        compactLiveAdvice.ForeColor = DungeonTheme.Important;
        layout.Controls.Add(compactLiveAdvice, 0, 4);
        layout.Controls.Add(BuildCompactCraftingRow(), 0, 5);
        layout.Controls.Add(BuildIntelStrip(true), 0, 6);
        layout.Controls.Add(options, 0, 7);
        layout.Controls.Add(BuildCompactOptions(), 0, 8);
        layout.Controls.Add(BuildRoomActions(true), 0, 9);
        SetupSpinChain(compactSpin, true);
        layout.Controls.Add(compactSpin, 0, 10);
        StyleFormBars(compactFormBars, true);
        layout.Controls.Add(compactFormBars, 0, 11);
        layout.Controls.Add(compactContext, 0, 12);
        layout.Controls.Add(compactShortcuts, 0, 13);
        MountOverlayAssistance(layout);
        LocationChanged += delegate {
            if (compactMode && !arrangingCompact && WindowState == FormWindowState.Normal) compactAnchor = Location;
        };
        compactLayout = layout;
        MountCompactFooter(layout);
        InitializeCompactAppearance();
    }

    static void ConfigureCompactLabel(Label label)
    {
        label.Dock = DockStyle.Fill;
        label.BackColor = DungeonTheme.Night;
        label.ForeColor = DungeonTheme.Paper;
        label.Margin = new Padding(0, 3, 0, 0);
        label.Padding = new Padding(8, 3, 8, 3);
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.AutoEllipsis = true;
    }

    static void StyleCompactLink(LinkLabel link)
    {
        link.LinkColor = link.VisitedLinkColor = DungeonTheme.Paper;
        link.ActiveLinkColor = DungeonTheme.Glow;
        link.LinkBehavior = LinkBehavior.AlwaysUnderline;
    }

    void SetCompactMode(bool enabled)
    {
        if (compactMode == enabled) return;
        RememberWindowLayout();
        changingWindowMode = true;
        SuspendLayout();
        try
        {
            compactMode = enabled;
            if (enabled)
            {
                CloseGlobalSearch();
                fullWindowState = WindowState;
                fullBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                fullMinimum = MinimumSize;
                fullTopMost = TopMost;
                fullMaximizeBox = MaximizeBox;
                fullBorderStyle = FormBorderStyle;
                WindowState = FormWindowState.Normal;
                fullLayout.Visible = false;
                MaximizeBox = false;
                FormBorderStyle = FormBorderStyle.None;
                using (var graphics = CreateGraphics())
                {
                    compactScale = graphics.DpiX / 96f;
                    MinimumSize = new Size(CompactPixels(300), CompactPixels(32) + compactLayout.Padding.Vertical);
                    MaximumSize = new Size(CompactPixels(600), Int32.MaxValue);
                    compactAnchor = compactBounds.IsEmpty ? fullBounds.Location : compactBounds.Location;
                    var area = Screen.FromPoint(compactAnchor).WorkingArea;
                    int width = CompactPixels(userSettings.CompactWidth);
                    compactAppliedWidth = width;
                    arrangingCompact = true;
                    try { MinimumSize=new Size(Math.Min(MinimumSize.Width,area.Width),Math.Min(MinimumSize.Height,area.Height));Bounds=OverlayWindowBounds.Fit(compactAnchor,new Size(width,MinimumSize.Height),area); }
                    finally { arrangingCompact = false; }
                }
                TopMost = true;
                compactLayout.Visible = true;
                compactHost.Visible = true;
                compactHost.BringToFront();
                RefreshCompact();
            }
            else
            {
                compactBounds = new Rectangle(compactAnchor, WindowState == FormWindowState.Normal ? Size : RestoreBounds.Size);
                followMinimized = false;
                compactHost.Visible = false;
                compactLayout.Visible = false;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = fullBorderStyle;
                MaximumSize = Size.Empty;
                MinimumSize = fullMinimum;
                MaximizeBox = fullMaximizeBox;
                Bounds = fullBounds;
                WindowState = fullWindowState;
                TopMost = fullTopMost;
                fullLayout.Visible = true;
                ShowRun();
            }
            RememberCompanionMode();
            compactToggle.Text = "精简置顶";
            compactToggle.Kind = DungeonButtonKind.Quiet;
            compactToggle.Invalidate();
            ApplyCompactWindowOptions();
        }
        finally { changingWindowMode = false; ResumeLayout(true); }
    }

    void BeginCompactDetails()
    {
        SetCompactMode(false);
        compactToggle.Text = "返回小窗";
        compactToggle.Kind = DungeonButtonKind.Primary;
        compactToggle.Invalidate();
    }

    void OpenCompactRoute()
    {
        if (!compactMode || trackedRoute < 0) return;
        BeginCompactDetails();
        ShowPage(1);
        routeCharacter.SelectedIndex = trackedCharacter + 1;
        SelectRunView(4);
        routeGrid.CurrentCell = routeGrid.Rows[trackedRoute].Cells[0];
    }

    void OpenCompactItem(int id)
    {
        if (!compactMode) return;
        BeginCompactDetails();
        OpenLibraryItem(id);
    }

    void RefreshCompactForeground()
    {
        if (!compactMode || compactHidden || !IsHandleCreated || (!followGame.Checked && !followMinimized)) return;
        var window = GetForegroundWindow();
        uint foreground;
        if (window != IntPtr.Zero && GetWindowThreadProcessId(window, out foreground) != 0)
            ApplyCompactForeground(foreground);
        else if (pid == 0 || !followGame.Checked)
            ApplyCompactForeground(0);
    }

    void ApplyCompactForeground(uint foreground)
    {
        if (!compactMode || !IsHandleCreated) return;
        bool iconic = IsIconic(Handle);
        if (followMinimized && !iconic) followMinimized = false;
        bool foreign = followGame.Checked && pid != 0 && foreground != 0 && foreground != (uint)pid && foreground != GetCurrentProcessId();
        if (foreign && !iconic && Visible)
        {
            ShowWindow(Handle, ShowMinimizedWithoutActivation);
            followMinimized = IsIconic(Handle);
        }
        else if (!foreign && followMinimized)
        {
            ShowWindow(Handle, ShowNormalWithoutActivation);
            followMinimized = false;
        }
    }

    RoomSnapshot ActiveRoom()
    {
        if (!linked || !ready || DateTime.UtcNow - roomSeen >= TimeSpan.FromSeconds(15)) return null;
        if (roomSnapshot != null && roomSnapshot.RevealedBlind && (userSettings.RespectBlind || !revealBlind || !MutationAllowed)) return roomSnapshot.Concealed();
        return roomSnapshot;
    }

    void RefreshCompact()
    {
        if (!compactMode) return;
        var room = ActiveRoom();
        RefreshRoomActions();
        RefreshCompactVitals(room);
        RefreshIntelStrips();
        var live = RefreshLiveGoalViews();
        var route = TrackedRoutePlan();
        bool offerOpening = WaitingForSingleRun && trackedGoal == null && route == null && OpeningRecommendation() != null;
        string goal = route != null ? route.Name + (route.Known ? (route.Missing.Length == 0 ? "  [标记已齐]" : "  [可补 " + route.Missing.Length + " 标记]") : "  [标记未知]")
            : trackedGoal != null ? trackedGoal.Display : offerOpening ? "追踪推荐开局" : "未追踪目标";
        bool targetLink = route != null || trackedGoal != null || offerOpening;
        if (compactGoal.Text != goal || compactGoal.TabStop != targetLink)
        {
            compactGoal.Text = goal;
            compactGoal.Links.Clear();
            if (targetLink) compactGoal.Links.Add(0, goal.Length);
            compactGoal.TabStop = targetLink;
            compactGoal.AccessibleDescription = offerOpening ? "点击追踪推荐开局" : targetLink ? "点击查看追踪详情" : "";
        }
        string next = live.Next.Length > 0 && (route == null || run == null || run.Character == CompletionMarks.CharacterKey(trackedCharacter))
            ? live.Next : CompactNextStep(room, route);
        compactAction.Text = WaitingForSingleRun ? OpeningAdvice(route) : "下一步：" + next;
        RefreshCompactRouteTrigger(route);

        if (compactRoomText == null || compactRoom != room || compactSave != save)
        {
            compactRoom = room;
            compactSave = save;
            UpdateCompactItems(room);
        }
        string alert = ActiveMissingReminder(room);
        compactItems.Text = alert == null ? compactRoomText : compactRoomText + " · 新发现";
        compactItems.ForeColor = compactMissingCount > 0 ? DungeonTheme.Important : DungeonTheme.Paper;
        RefreshCompactSections(room, goal);
    }

    void UpdateCompactItems(RoomSnapshot room)
    {
        // Preserve focus and scroll while the room refreshes with the same pedestal items.
        var items = room == null ? new Entry[0] : room.Ids.Distinct().Select(GuideItem).ToArray();
        var missing = save == null ? new Entry[0] : items.Where(item => item != null && save.Collected(item.Id) == false).ToArray();
        compactMissingCount = missing.Length;
        bool unknown = items.Any(item => item == null || save == null || !save.Collected(item.Id).HasValue);
        if (room == null) compactRoomText = "等待房间数据";
        else if (items.Length == 0) compactRoomText = "当前房间没有底座道具";
        else if (room.Ids.All(id => id == 0)) compactRoomText = "问号道具 · 身份隐藏";
        else if (save == null) compactRoomText = "房间收集状态未知 · 待读取所选存档";
        else if (missing.Length > 0) compactRoomText = "房间未收集 · " + missing.Length + " 件" + (unknown ? " · 部分状态未知" : "");
        else compactRoomText = unknown ? "没有确认未收集的道具 · 部分状态未知" : "当前房间的底座道具均已收集";

        if (compactItemLinks.Controls.Cast<Control>().Select(control => (int)control.Tag).SequenceEqual(missing.Select(item => item.Id))) return;
        compactItemLinks.SuspendLayout();
        try
        {
            foreach (Control old in compactItemLinks.Controls.Cast<Control>().ToArray()) old.Dispose();
            foreach (var item in missing)
            {
                int id = item.Id;
                var link = new LinkLabel { Text = item.Display, Tag = id, AutoSize = true, Margin = new Padding(3, 1, 9, 1), AccessibleDescription = "点击查看该道具的图鉴详情" };
                StyleCompactLink(link);
                link.LinkClicked += delegate { OpenCompactItem(id); };
                compactItemLinks.Controls.Add(link);
            }
        }
        finally { compactItemLinks.ResumeLayout(true); }
    }
}
