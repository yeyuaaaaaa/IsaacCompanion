using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly TextBox globalQuery = new TextBox();
    readonly FlowLayoutPanel globalResults = new FlowLayoutPanel();
    readonly Timer globalSearchDelay = new Timer { Interval = 125 };
    readonly List<KeyValuePair<DungeonButton, Entry>> searchGrants = new List<KeyValuePair<DungeonButton, Entry>>();
    Panel globalOverlay;
    bool globalSearchOpen;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string text);

    const int EditSetCueBanner = 0x1501;

    Control BuildGlobalSearchBox()
    {
        var box = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(5, 0, 0, 0) };
        box.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        box.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 144));
        globalQuery.MaxLength = 100;
        globalQuery.AccessibleName = "全局搜索，Ctrl+K";
        globalQuery.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        globalQuery.Margin = new Padding(0, 2, 3, 2);
        globalQuery.BackColor = DungeonTheme.Night;
        globalQuery.ForeColor = DungeonTheme.Linen;
        globalQuery.BorderStyle = BorderStyle.None;
        const string prompt = "搜道具名 / 俗称(妈刀) / 拼音(lhh)...";
        globalQuery.AccessibleDescription = prompt;
        globalQuery.HandleCreated += delegate { SendMessage(globalQuery.Handle, EditSetCueBanner, IntPtr.Zero, prompt); };
        var input = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 5, 3, 5), Padding = new Padding(6, 3, 6, 2), BackColor = DungeonTheme.Night };
        input.Paint += delegate(object sender, PaintEventArgs e) {
            using (var pen = new Pen(globalQuery.Focused ? DungeonTheme.CompactEdge : DungeonTheme.Edge))
                e.Graphics.DrawRectangle(pen, 0, 0, input.Width - 1, input.Height - 1);
        };
        globalQuery.Dock = DockStyle.Fill;
        globalQuery.GotFocus += delegate { input.Invalidate(); };
        globalQuery.LostFocus += delegate { input.Invalidate(); };
        input.Controls.Add(globalQuery);
        var search = new DungeonButton { Dock = DockStyle.Fill, Margin = new Padding(2, 0, 0, 0), AccessibleName = "全局搜索 Ctrl+K" };
        Style(search, "搜索 Ctrl+K", Glyph.Search);
        search.Click += delegate { FocusGlobalSearch(); };
        globalQuery.TextChanged += delegate { globalSearchDelay.Stop(); globalSearchDelay.Start(); };
        globalSearchDelay.Tick += delegate { globalSearchDelay.Stop(); RenderGlobalSearch(); };
        Disposed += delegate { globalSearchDelay.Dispose(); };
        box.Controls.Add(input, 0, 0);
        box.Controls.Add(search, 1, 0);
        return box;
    }

    void BuildSearchOverlay()
    {
        globalOverlay = new Panel { Visible = false, BackColor = DungeonTheme.Important, Padding = new Padding(1) };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = DungeonTheme.Night, Padding = new Padding(9, 4, 9, 8) };
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var title = new Label { Text = "全局搜索  ·  中英文 / 俗称 / 拼音首字母", ForeColor = DungeonTheme.Important, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
        var close = new DungeonButton { Dock = DockStyle.Fill, Margin = Padding.Empty };
        Style(close, "关闭 Esc", Glyph.None);
        close.Click += delegate { DismissGlobalSearch(); };
        var heading = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2, RowCount = 1 };
        heading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        heading.Controls.Add(title, 0, 0);
        heading.Controls.Add(close, 1, 0);
        body.Controls.Add(heading, 0, 0);
        globalResults.Dock = DockStyle.Fill;
        globalResults.Margin = Padding.Empty;
        globalResults.AutoScroll = true;
        globalResults.FlowDirection = FlowDirection.TopDown;
        globalResults.WrapContents = false;
        body.Controls.Add(globalResults, 0, 1);
        globalOverlay.Controls.Add(body);
        Controls.Add(globalOverlay);
        Resize += delegate { if (globalSearchOpen && !compactMode) PlaceGlobalSearch(); };
        Deactivate += delegate { CloseGlobalSearch(); };
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.K))
        {
            if (compactMode) BeginCompactDetails();
            FocusGlobalSearch();
            return true;
        }
        if ((globalSearchOpen || globalQuery.Focused) && keyData == Keys.Escape) { ClearGlobalSearchAndReturn(); return true; }
        if (globalSearchOpen && globalQuery.Focused && (keyData == Keys.Down || keyData == Keys.Enter))
        {
            globalSearchDelay.Stop();
            RenderGlobalSearch();
            var first = globalResults.Controls.Cast<Control>().SelectMany(c => c.Controls.OfType<DungeonButton>()).FirstOrDefault(b => b.Enabled);
            if (first != null) { if (keyData == Keys.Enter) first.PerformClick(); else first.Focus(); }
            return true;
        }
        return base.ProcessCmdKey(ref message, keyData);
    }

    void FocusGlobalSearch()
    {
        globalQuery.Focus();
        globalQuery.SelectAll();
        RenderGlobalSearch();
    }

    void CloseGlobalSearch()
    {
        globalSearchDelay.Stop();
        globalSearchOpen = false;
        if (globalOverlay != null) globalOverlay.Hide();
    }

    void DismissGlobalSearch() { ClearGlobalSearchAndReturn(); }

    void ClearGlobalSearchAndReturn()
    {
        globalQuery.Clear();
        CloseGlobalSearch();
        if (pages[selectedPage] != null) { ActiveControl = pages[selectedPage]; pages[selectedPage].SelectNextControl(null, true, true, true, false); }
    }

    void PlaceGlobalSearch()
    {
        Point start = PointToClient(globalQuery.PointToScreen(new Point(0, globalQuery.Height + 6)));
        int width = Math.Min(692, ClientSize.Width - 30);
        var desired = new Rectangle(Math.Max(13, ClientSize.Width - width - 16), start.Y, width, Math.Min(470, Math.Max(156, ClientSize.Height - start.Y - 44)));
        if (globalOverlay.Bounds != desired) globalOverlay.Bounds = desired;
        int rowWidth = Math.Max(420, width - 44);
        foreach (Control row in globalResults.Controls) if (row.Width != rowWidth) row.Width = rowWidth;
    }

    void RenderGlobalSearch()
    {
        globalSearchDelay.Stop();
        if (compactMode || globalOverlay == null) return;
        string text = globalQuery.Text.Trim();
        globalResults.SuspendLayout();
        try
        {
            searchGrants.Clear();
            foreach (Control child in globalResults.Controls.Cast<Control>().ToArray()) child.Dispose();
            if (text.Length == 0) AddSearchCaption("输入道具、成就或挑战名称开始搜索。");
            else
            {
                AddEntryGroup("收集道具", catalog.Items, text);
                AddEntryGroup("饰品", V2Catalog.Pocket.Where(x => x.ObjectKind == 1), text);
                AddEntryGroup("卡牌 / 符文 / 魂石", V2Catalog.Pocket.Where(x => x.ObjectKind >= 2), text);
                AddEntryGroup("第三方 Mod", modCatalog.Entries, text);
                AddEntryGroup("成就", catalog.Achievements, text);
                var challenges = ChallengeInfo.All.Where(c => c.Id.ToString() == text || AliasSearch.MatchesName(c.Chinese, text) || AliasSearch.MatchesName(c.English, text) || AliasSearch.MatchesName(c.Reward, text)).ToArray();
                if (challenges.Length != 0)
                {
                    AddSearchCaption(GroupTitle("挑战", challenges.Length));
                    foreach (var challenge in challenges.Take(8))
                    {
                        var row = AddSearchRow(challenge, challenge.Chinese, "#" + challenge.Id + "  " + challenge.Reward);
                        AddSearchButton(row, "查看", () => OpenSearchChallenge(challenge));
                        Entry target;
                        if (catalog.ByAchievement.TryGetValue(challenge.Achievement, out target)) AddSearchButton(row, "追踪", () => TrackSearchTarget(target));
                    }
                }
                if (globalResults.Controls.Count == 0) AddSearchCaption("无匹配结果。试试更短的名称、俗称或编号。");
            }
            globalSearchOpen = true;
            PlaceGlobalSearch();
            globalOverlay.Show();
            globalOverlay.BringToFront();
        }
        finally { globalResults.ResumeLayout(true); }
        RefreshSearchActions();
    }

    static string GroupTitle(string group, int count) { return group + "  ·  " + count + (count > 8 ? "（显示前 8 条，可继续缩小搜索）" : ""); }

    void AddEntryGroup(string group, IEnumerable<Entry> entries, string text)
    {
        var matches = entries.Where(e => (e.IsMod && e.Matches(text, e.Effect)) || e.Id.ToString() == text || AliasSearch.For(e, text)
            || AliasSearch.MatchesName(e.Name, text)).OrderBy(e => AliasSearch.Rank(e, text)).ToArray();
        if (matches.Length == 0) return;
        AddSearchCaption(GroupTitle(group, matches.Length));
        foreach (var entry in matches.Take(8))
        {
            var row = AddSearchRow(entry, entry.Display, "#" + entry.Id + "  " + entry.Name + (entry.IsMod ? " · " + entry.ModSource : ""));
            AddSearchButton(row, "查看", () => OpenSearchEntry(entry));
            if (!entry.IsMod && (!entry.Item || entry.ObjectKind == 0)) AddSearchButton(row, "追踪", () => TrackSearchTarget(entry));
            if (entry.Item)
            {
                var give = AddSearchButton(row, "给予", () => QueueGrant(entry));
                give.AccessibleDescription = "仅在保护锁确认单人局后可给予";
                searchGrants.Add(new KeyValuePair<DungeonButton, Entry>(give, entry));
                DungeonButton favorite = null;
                favorite = AddSearchButton(row, FavoriteLabel(entry), () => {
                    var ids = itemLists.Lists[0].Ids;
                    bool added = ids.Add(entry.CollectionKey);
                    if (!added) ids.Remove(entry.CollectionKey);
                    if (SaveItemLists()) FillGrantGrid();
                    else if (added) ids.Remove(entry.CollectionKey); else ids.Add(entry.CollectionKey);
                    favorite.Text = FavoriteLabel(entry);
                });
                favorite.Enabled = userSettings.Error.Length == 0;
            }
        }
    }

    string FavoriteLabel(Entry entry) { return itemLists.Lists[0].Ids.Contains(entry.CollectionKey) ? "★ 收藏" : "☆ 收藏"; }

    void AddSearchCaption(string text)
    {
        globalResults.Controls.Add(new Label { Text = text, Height = 27, Width = 480, ForeColor = DungeonTheme.Important,
            Margin = new Padding(2, 4, 0, 0), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true });
    }

    TableLayoutPanel AddSearchRow(object value, string title, string detail)
    {
        var row = new TableLayoutPanel {
            Tag = value, Height = 49, Width = 550, ColumnCount = 1, RowCount = 1,
            Margin = new Padding(1, 0, 0, 3), BackColor = DungeonTheme.Surface, Padding = new Padding(7, 5, 5, 5)
        };
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var name = new Label { Text = title + "\n" + detail, ForeColor = DungeonTheme.Linen,
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        row.Controls.Add(name, 0, 0);
        globalResults.Controls.Add(row);
        BufferedControls.EnableTree(row);
        return row;
    }

    static DungeonButton AddSearchButton(TableLayoutPanel row, string text, Action action)
    {
        var button = new DungeonButton { Dock = DockStyle.Fill, Margin = new Padding(2, 1, 0, 1) };
        Style(button, text, Glyph.None);
        button.Click += delegate { action(); };
        int column = row.ColumnCount;
        row.ColumnCount++;
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 67));
        row.Controls.Add(button, column, 0);
        return button;
    }

    void RefreshSearchActions()
    {
        if (!globalSearchOpen) return;
        foreach (var pair in searchGrants)
        {
            bool enabled = CanQueueGrant(pair.Value);
            if (pair.Key.Enabled != enabled) pair.Key.Enabled = enabled;
        }
    }

    void OpenSearchEntry(Entry entry)
    {
        if (entry.IsMod)
        {
            using (var dialog = CompanionDialog(entry.Display, 480, 270))
            {
                var details = new Label { Dock = DockStyle.Fill, ForeColor = DungeonTheme.Paper, Padding = new Padding(12), Text =
                    entry.ModSource + " · #" + entry.Id + (entry.ModQuality < 0 ? "" : " · Q" + entry.ModQuality) + "\r\n\r\n" + entry.Effect };
                dialog.Controls.Add(details);
                dialog.ShowDialog(this);
            }
            return;
        }
        if (entry.Item && entry.ObjectKind == 0) { OpenLibraryItem(entry.Id); return; }
        ShowPage(2);
        kinds.SelectedIndex = entry.Item ? entry.ObjectKind + 2 : 0;
        ResetLibraryFilters();
        SelectSearchRow(library, entry);
    }

    void OpenSearchChallenge(ChallengeInfo challenge)
    {
        ShowPage(4);
        challengeKinds.SelectedIndex = 0;
        challengeQuery.Clear();
        SelectSearchRow(challengeGrid, challenge);
    }

    static void SelectSearchRow(DataGridView grid, object value)
    {
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (!Object.ReferenceEquals(row.Tag, value)) continue;
            grid.CurrentCell = row.Cells[0];
            row.Selected = true;
            if (grid.Visible) grid.FirstDisplayedScrollingRowIndex = row.Index;
            break;
        }
    }

    bool SetTrackedGoal(Entry entry)
    {
        if(entry!=null&&!trackingSlotPending&&!SaveSelectionPending&&TrackedGoalCompletion.Complete(catalog,save,entry))
        {PostActionFeedback(entry.Item?"该目标已收集":"该目标已解锁");return false;}
        ClearTrackingCompletionNotice();
        MarkTrackingManual();
        trackedMark = -1; trackedRoute = trackedCharacter = -1;
        trackedGoal = entry;
        NotifyCompanionState();
        return true;
    }

    void TrackSearchTarget(Entry entry)
    {
        if(!SetTrackedGoal(entry))return;
        CloseGlobalSearch();
        ShowPage(1);
        SelectRunView(0);
    }
}
