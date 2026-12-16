using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly Label compactSummary = new Label(), compactSacrifice = new Label(), compactAction = new Label();
    readonly DungeonButton compactFold = new DungeonButton(), compactToolsToggle = new DungeonButton(), compactPass = new DungeonButton();
    readonly ToolTip compactTips = new ToolTip();
    Point compactAnchor;
    float compactScale = 1;
    int compactMissingCount;
    bool arrangingCompact, compactToolsOpen;

    Control BuildCompactHeader()
    {
        CompactToolTips.Configure(compactTips);
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, Margin = Padding.Empty, BackColor = DungeonTheme.Night };
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 31));
        compactSummary.TextAlign = ContentAlignment.MiddleLeft;
        compactSummary.Dock = DockStyle.Fill;
        compactSummary.Margin = new Padding(5, 0, 4, 0);
        compactSummary.Font = DungeonTheme.LabelType;
        compactSummary.AutoEllipsis = true;
        EnableCompactDrag(compactSummary);
        EnableCompactDrag(header);
        header.Controls.Add(compactSummary, 0, 0);

        var menu = BuildCompactMenu();compactMenu=menu;
        AddCompactButton(header, compactPass, 1, "锁", "开启鼠标穿透锁定 (" + OverlayLockLabel + ")", () => compactPassThrough.Checked = !compactPassThrough.Checked);
        AddCompactButton(header, compactToolsToggle, 2, "⚙", "工具：透明度、安静模式与本局速查", () => menu.Show(compactToolsToggle, new Point(0, compactToolsToggle.Height)));
        AddCompactButton(header, compactFold, 3, "−", "折叠为单行状态条", ToggleCompactFold);
        AddCompactButton(header, compactRestore, 4, "▣", "返回主面板", () => SetCompactMode(false));
        AddContextToggle(header);
        AddShortcutToggle(header);
        Disposed += delegate { menu.Dispose(); compactTips.Dispose(); };
        var host=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
        host.RowStyles.Add(new RowStyle(SizeType.Absolute,32));host.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        ConfigureCompactLabel(compactSafetyMessage);compactSafetyMessage.ForeColor=DungeonTheme.WarningText;compactSafetyMessage.AutoEllipsis=false;
        compactSafetyMessage.AccessibleName="成就与印记安全提醒";compactSafetyMessage.Margin=new Padding(4,0,4,3);
        host.Controls.Add(header,0,0);host.Controls.Add(compactSafetyMessage,0,1);
        return host;
    }

    void AddCompactButton(TableLayoutPanel header, DungeonButton button, int column, string icon, string tip, Action action)
    {
        Style(button, icon, Glyph.None);
        button.IconOnly = true;
        button.Dock = DockStyle.Fill;
        button.Margin = new Padding(1, 2, 1, 2);
        button.AccessibleName = tip;
        compactTips.SetToolTip(button, tip);
        button.Click += delegate { action(); };
        header.Controls.Add(button, column, 0);
    }

    ContextMenuStrip BuildCompactMenu()
    {
        var menu = new DungeonContextMenu();
        var opacity = new ToolStripMenuItem("透明度（悬停临时提亮）");
        foreach(int percent in CompactOpacityPresets)
        {
            int value=percent;
            opacity.DropDownItems.Add(new ToolStripMenuItem(value+"%",null,delegate{SetCompactOpacity(value);}));
        }
        opacity.DropDown.Renderer=menu.Renderer;opacity.DropDown.BackColor=DungeonTheme.Night;opacity.DropDown.ForeColor=DungeonTheme.Linen;
        menu.Items.Add(opacity);
        var footer=new ToolStripMenuItem("显示底部热键条",null,delegate{SetCompactHotkeyBarVisible(!userSettings.CompactHotkeyBarVisible);});
        menu.Items.Add(footer);
        var quiet = new ToolStripMenuItem("安静模式", null, delegate { quietMode.Checked = !quietMode.Checked; });
        var follow = new ToolStripMenuItem("切出游戏时收起", null, delegate { followGame.Checked = !followGame.Checked; });
        var details = new ToolStripMenuItem("在小窗展开胶囊、房态和房间工具", null, delegate {
            compactToolsOpen = !compactToolsOpen;
            if (compactToolsOpen && userSettings.CompactCollapsed) ToggleCompactFold();
            else RefreshCompact();
        });
        menu.Items.Add(quiet);
        menu.Items.Add(follow);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("本局胶囊与房态速查", null, delegate { ShowIntelDialog(); });
        menu.Items.Add(details);
        var planning = new ToolStripMenuItem("手动规划角色（原生菜单备用）");
        for (int i = 0; i < CompletionMarks.CharacterCount; i++)
        {
            int character = i;
            planning.DropDownItems.Add(CompletionMarks.CharacterName(i), null, delegate { routeCharacter.SelectedIndex = character + 1; PreviewMenuCharacter(character); });
        }
        menu.Items.Add(planning);
        menu.Items.Add("恢复选人跟随", null, delegate { FollowMenuCharacter(); });
        menu.Opening += delegate {
            for (int i = 0; i < CompactOpacityPresets.Length; i++) ((ToolStripMenuItem)opacity.DropDownItems[i]).Checked = userSettings.Opacity == CompactOpacityPresets[i];
            opacity.Text="透明度 · "+userSettings.Opacity+"%";footer.Checked=userSettings.CompactHotkeyBarVisible;
            quiet.Checked = quietMode.Checked;
            follow.Checked = followGame.Checked;
            details.Checked = compactToolsOpen;
        };
        return menu;
    }

    void EnableCompactDrag(Control surface)
    {
        Point origin = Point.Empty, start = Point.Empty;
        bool dragging = false;
        surface.Cursor = Cursors.SizeAll;
        surface.MouseDown += delegate(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left) return;
            origin = surface.PointToScreen(e.Location);
            start = Location;
            dragging = false;
            surface.Capture = true;
        };
        surface.MouseMove += delegate(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left || !surface.Capture) return;
            Point pointer = surface.PointToScreen(e.Location);
            Size offset = new Size(pointer.X - origin.X, pointer.Y - origin.Y);
            if (!dragging && Math.Abs(offset.Width) < SystemInformation.DragSize.Width / 2
                && Math.Abs(offset.Height) < SystemInformation.DragSize.Height / 2) return;
            dragging = true;
            Location = ClampCompactLocation(Point.Add(start, offset), Screen.FromPoint(pointer).WorkingArea, Size);
        };
        surface.MouseUp += delegate { surface.Capture = false; };
        surface.DoubleClick += delegate { if (!dragging) ToggleCompactFold(); };
    }

    string LiveRunStatus(bool showNumber)
    {
        if (run != null) return FloorNameHelper.Status(run, ActiveRoom(), showNumber);
        if (!restartPending && !bridgeSoloOnly && EffectiveSafetyMode != "online" && EffectiveSafetyMode != "daily"
            && EffectiveSafetyMode != "coop" && (ready || (linked && bridgeLoaded))) return "已连接 · 等待进入单人局";
        return connectionState.Text;
    }

    string CompactNextStep(RoomSnapshot room, CollectionRoute route)
    {
        if (route == null)
        {
            if (trackedGoal != null)
            {
                if (TrackingPlanetarium() && LiveIntel != null && LiveIntel.Treasure == false)
                    return PlanetariumGuide.SkipAdvice(save,catalog);
                var requirement = LiveTrackedRequirement();
                if (run != null && requirement != null && mainTracker.HasProgress)
                {
                    string step = run.NextStep(requirement);
                    if (!String.IsNullOrEmpty(step)) return step;
                    if (!String.IsNullOrEmpty(requirement.Rule)) return requirement.Rule;
                }
                return trackingHint.Text.Split('\n')[0];
            }
            return "打开主面板，追踪推荐目标或在图鉴中挑选。";
        }
        if (run == null) return "使用" + CompletionMarks.CharacterName(trackedCharacter) + "进局，开始追踪这条路线。";
        if (run.Character != CompletionMarks.CharacterKey(trackedCharacter))
            return "下局用" + CompletionMarks.CharacterName(trackedCharacter) + "走所追踪的路线。";
        return RouteReminder.ActionFor(trackedRoute, run, room, route);
    }

    Control BuildCompactCraftingRow()
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        PrepareCraftingButton(compactCrafting);
        row.Controls.Add(compactCrafting);
        return row;
    }

    void ToggleCompactFold()
    {
        if (!compactMode) return;
        var context = CurrentContext(ActiveRoom());
        if (context != CompactContextRenderer.Mode.Default)
        {
            userSettings.AutoContext = false;
            userSettings.CompactCollapsed = context != CompactContextRenderer.Mode.Combat && context != CompactContextRenderer.Mode.BossCombat;
        }
        else userSettings.CompactCollapsed = !userSettings.CompactCollapsed;
        userSettings.Changed();
        NotifyCompanionState();
    }

    int CompactPixels(int pixels) { return (int)Math.Round(pixels * compactScale); }

    static Point ClampCompactLocation(Point anchor, Rectangle area, Size size)
    {
        return new Point(Math.Max(area.Left, Math.Min(anchor.X, area.Right - size.Width)),
            Math.Max(area.Top, Math.Min(anchor.Y, area.Bottom - size.Height)));
    }

    void RefreshCompactSections(RoomSnapshot room, string goal)
    {
        var mode = CurrentContext(room);
        var guide = LiveGuide;
        bool tactical = mode == CompactContextRenderer.Mode.Combat || mode == CompactContextRenderer.Mode.BossCombat;
        bool collapsed = tactical || mode == CompactContextRenderer.Mode.Default && userSettings.CompactCollapsed;
        bool focused = mode == CompactContextRenderer.Mode.Dice || mode == CompactContextRenderer.Mode.Sacrifice;
        string advice = mode == CompactContextRenderer.Mode.BossClear ? BossNext(guide) : RunAdvisorEngine.Advice(guide, run, GuideItemName, Edition);
        BindGuide(compactContext, quietMode.Checked ? null : guide, room, quietMode.Checked ? "" : advice);
        RefreshContextToggle();
        ApplyCompactAlpha();
        bool tools = !collapsed && compactToolsOpen;
        bool showMissing = !quietMode.Checked && (compactMissingCount > 0 || room != null && room.Ids.Contains(0));
        int changes = EnabledModificationCount();
        string modification = changes == 0 ? "修改关" : (confirmedRevision == revision && ready ? "生效 " : "待确认 ") + changes + " 项";
        string missing = room == null || save == null ? "缺件 ?" : "缺件 " + compactMissingCount;
        string status = tactical ? RunAdvisorEngine.Combat(run, guide, liveGoalTelemetry,MissingDeadline()) : collapsed ? modification + " · " + missing + " · " + goal : LiveRunStatus(false);
        var danger = OverlayRunHints.Critical(run,guide,save).FirstOrDefault(s => s.Contains("危险") || s.Contains("未解") || s.Contains("已满"));
        if (collapsed && !quietMode.Checked && danger != null) status = danger;
        else if (!quietMode.Checked && VoiceNotice.Length > 0) status = VoiceNotice;
        else if (collapsed && !quietMode.Checked && MissingDeadline().Length > 0) status = MissingDeadline();
        string entranceWarning=TrackedEntranceWarning();
        if(entranceWarning.Length>0)status="入口未解锁 · 先完成前置";
        string notice=PrimaryRunNotice;if(notice.Length==0)notice=TrackingCompletionNotice;
        compactSafetyMessage.Text=notice;compactSafetyMessage.ForeColor=notice==TrackingCompletionNotice?DungeonTheme.Important:DungeonTheme.WarningText;
        if(notice.Length>0)status=notice==RunSafetyRules.BeginnerWarning?"首胜妈腿前请关闭Mod":ActiveCharacterNotice==notice?"角色变更 · "+(run==null?"":run.Display):notice;
        if (compactPassThrough.Checked) status = "穿透锁定·" + OverlayLockLabel + "解锁 | " + status;
        if (compactSummary.Text != status)
        {
            compactSummary.Text = status;
            compactTips.SetToolTip(compactSummary, status + "\r\n按住拖动 · 双击折叠或展开");
        }
        compactTips.SetToolTip(compactSummary,(notice.Length>0?notice:entranceWarning.Length>0?entranceWarning:status)+"\r\n按住拖动 · 双击折叠或展开");
        compactSummary.AutoEllipsis = collapsed||notice.Length>0;
        compactSummary.ForeColor = notice.Length>0||entranceWarning.Length>0 ? notice==TrackingCompletionNotice&&entranceWarning.Length==0?DungeonTheme.Important:DungeonTheme.WarningText : collapsed && !quietMode.Checked && danger != null ? DungeonTheme.WarningText : !quietMode.Checked && VoiceNotice.Length > 0 ? DungeonTheme.Important : changes > 0 && collapsed ? DungeonTheme.WarningText : DungeonTheme.Paper;
        string foldTip = collapsed ? "展开置顶小窗" : "折叠为单行状态条";
        compactFold.Text = collapsed ? "+" : "−";
        if (compactFold.AccessibleName != foldTip)
        {
            compactFold.AccessibleName = foldTip;
            compactTips.SetToolTip(compactFold, foldTip);
        }
        RefreshOverlayLockState();
        var header = (TableLayoutPanel)compactSummary.Parent;
        int buttonWidth = CompactPixels(ClientSize.Width < CompactPixels(350) ? 24 : 31);
        for (int i = 1; i < header.ColumnCount; i++)
        {
            int controlWidth = i == 1 ? Math.Max(CompactPixels(36), buttonWidth) : buttonWidth;
            if (header.ColumnStyles[i].Width != controlWidth) header.ColumnStyles[i].Width = controlWidth;
        }

        var layout = (TableLayoutPanel)compactLayout;
        layout.SuspendLayout();
        try
        {
            int width = Math.Max(1, ClientSize.Width - layout.Padding.Horizontal-(layout.VerticalScroll.Visible?SystemInformation.VerticalScrollBarWidth:0));
            var direction = (TableLayoutPanel)compactGoal.Parent;
            int goalHeight = CompactTextHeight(compactGoal, width);
            direction.RowStyles[0].Height = goalHeight;
            int actionHeight = CompactTextHeight(compactAction, width);
            int trackerHeight = compactTracker.HeightAt(width);
            direction.RowStyles[1].Height = actionHeight;
            int triggerHeight=Math.Min(CompactTextHeight(compactRouteTrigger,width),compactRouteTrigger.Font.Height*2+compactRouteTrigger.Padding.Vertical+compactRouteTrigger.Margin.Vertical);
            direction.RowStyles[2].Height=triggerHeight;
            direction.RowStyles[3].Height = trackerHeight;
            compactTracker.Visible = !collapsed && trackerHeight > 0;
            var items = (TableLayoutPanel)compactItems.Parent;
            int missingHeight = CompactTextHeight(compactItems, width) + CompactPixels(2);
            items.RowStyles[0].Height = missingHeight;
            int linkHeight = 0;
            if (compactMissingCount > 0 && (showMissing || tools))
                linkHeight = Math.Min(CompactPixels(62), Math.Max(CompactPixels(24), compactItemLinks.GetPreferredSize(new Size(Math.Max(1, width - CompactPixels(26)), 0)).Height));
            int headerWidth = width - (int)header.ColumnStyles.Cast<ColumnStyle>().Skip(1).Sum(style => style.Width) - compactSummary.Margin.Horizontal;
            int titleHeight=collapsed||notice.Length>0?CompactPixels(32):Math.Max(CompactPixels(32),CompactTextHeight(compactSummary,Math.Max(1,headerWidth))+CompactPixels(4));
            int noticeHeight=CompactTextHeight(compactSafetyMessage,width);
            ((TableLayoutPanel)header.Parent).RowStyles[0].Height=titleHeight;compactSafetyMessage.Visible=noticeHeight>0;
            int headerHeight=titleHeight+noticeHeight;
            int[] heights = {
                headerHeight,
                collapsed || focused ? 0 : goalHeight + actionHeight + triggerHeight + trackerHeight,
                !collapsed && (showMissing || tools) ? missingHeight + linkHeight + items.Margin.Vertical : 0,
                collapsed || focused ? 0 : CompactTextHeight(compactSacrifice, width),
                collapsed || focused ? 0 : CompactTextHeight(compactLiveAdvice, width),
                !collapsed && IsTaintedCain ? CompactPixels(34) : 0,
                tools ? Math.Max(CompactPixels(70), CompactTextHeight(compactIntel, width) + CompactPixels(34)) : 0, tools ? CompactPixels(32) : 0,
                tools ? CompactPixels(31) : 0, tools ? CompactRoomActionsHeight(layout, width) : 0,
                !collapsed && compactSpin.HasChain ? CompactPixels(79) : 0,
                tools && CurrentAdvice != null && CurrentAdvice.Forms.Any(n => n == 1 || n == 2) ? CompactPixels(38) : 0,
                collapsed && mode != CompactContextRenderer.Mode.BossClear ? 0 : compactContext.HeightAt(width),
                RefreshCompactShortcuts(width),
                RefreshOverlayAssistance(width, collapsed),
                !collapsed && !quietMode.Checked ? overlayForms.HeightAt(width) : 0
            };
            for (int row = 0; row < heights.Length; row++)
            {
                if (layout.RowStyles[row].Height != heights[row]) layout.RowStyles[row].Height = heights[row];
                layout.GetControlFromPosition(0, row).Visible = heights[row] != 0;
            }
            if (WindowState == FormWindowState.Normal)
            {
                var area=Screen.FromPoint(compactAnchor).WorkingArea;
                MinimumSize=new Size(Math.Min(CompactPixels(300),area.Width),Math.Min(CompactPixels(32)+layout.Padding.Vertical,area.Height));
                int footerHeight=userSettings.CompactHotkeyBarVisible?compactHotkeyBar.HeightAt(width):0;
                int bodyHeight=heights.Sum()+layout.Padding.Vertical;
                int contentHeight=Math.Max(MinimumSize.Height,bodyHeight+footerHeight);
                layout.AutoScroll=true;layout.AutoScrollMinSize=new Size(0,bodyHeight);
                var bounds=OverlayWindowBounds.Fit(compactAnchor,new Size(ClientSize.Width,contentHeight),area);
                if (Bounds != bounds)
                {
                    arrangingCompact = true;
                    try { Bounds = bounds; }
                    finally { arrangingCompact = false; }
                }
            }
        }
        finally { layout.ResumeLayout(true); }
    }

    static int CompactRoomActionsHeight(TableLayoutPanel layout, int width)
    {
        var actions = layout.GetControlFromPosition(0, 9);
        return actions.GetPreferredSize(new Size(width, 0)).Height + actions.Margin.Vertical + 2;
    }

    static int CompactTextHeight(Label label, int width)
    {
        if (String.IsNullOrEmpty(label.Text)) return 0;
        return label.GetPreferredSize(new Size(Math.Max(1, width - label.Margin.Horizontal), 0)).Height + label.Margin.Vertical;
    }
}
