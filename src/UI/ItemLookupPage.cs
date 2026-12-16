using System.Drawing;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly DungeonButton lookupToggle = new DungeonButton();
    readonly TextBox lookupDetails = new TextBox();
    TableLayoutPanel libraryPane;
    bool lookupOpen;

    void BuildItemLookup(TableLayoutPanel pane)
    {
        libraryPane = pane;
        Style(lookupToggle, "缺件反查", Glyph.Search);
        lookupToggle.Size = new Size(117, 31);
        lookupToggle.Anchor = AnchorStyles.Right;
        lookupToggle.Click += delegate { SetItemLookupOpen(!lookupOpen); };

        lookupDetails.Dock = DockStyle.Fill;
        lookupDetails.Margin = new Padding(3, 6, 3, 3);
        lookupDetails.Font = DungeonTheme.LabelType;
        lookupDetails.Multiline = lookupDetails.ReadOnly = true;
        lookupDetails.ScrollBars = ScrollBars.Vertical;
        lookupDetails.AccessibleName = "道具收集、解锁条件与出现来源";
        lookupDetails.Visible = false;
        StyleInput(lookupDetails);
        pane.Controls.Add(lookupDetails, 0, 4);
        library.SelectionChanged += delegate { RefreshItemLookup(); };
        kinds.SelectedIndexChanged += delegate { if (kinds.SelectedIndex != 1) SetItemLookupOpen(false); };
    }

    void OpenLibraryItem(int id)
    {
        ShowPage(2);
        kinds.SelectedIndex = 1;
        ResetLibraryFilters();
        SetItemLookupOpen(true);
        foreach (DataGridViewRow row in library.Rows)
        {
            var item = row.Tag as Entry;
            if (item == null || item.Id != id) continue;
            library.CurrentCell = row.Cells[0];
            row.Selected = true;
            if (library.Visible) library.FirstDisplayedScrollingRowIndex = row.Index;
            break;
        }
    }

    void SetItemLookupOpen(bool open)
    {
        lookupOpen = open;
        if (open && kinds.SelectedIndex != 1)
        {
            query.Clear();
            kinds.SelectedIndex = 1;
            filters.SelectedIndex = (int)LibraryFilter.NotCollected;
        }
        lookupDetails.Visible = open;
        libraryPane.RowStyles[4].Height = open ? 142 : 0;
        lookupToggle.Kind = open ? DungeonButtonKind.Primary : DungeonButtonKind.Quiet;
        lookupToggle.Invalidate();
        RefreshItemLookup();
    }

    void RefreshItemLookup()
    {
        if (!lookupOpen) return;
        var item = SelectedLibraryEntry;
        if (item == null || !item.Item)
        {
            lookupDetails.Text = save == null && filters.SelectedIndex == (int)LibraryFilter.NotCollected
                ? "读取存档后可筛选未收集道具。想先查出现来源，可以切到「全部状态」。"
                : "在上方选中一个道具查看详情。";
            return;
        }
        bool defaultUnlock;
        var requirement = GetUnlockAchievement(item, out defaultUnlock);
        string details = item.IsMod ? GalleryDetail(item) : ItemLookup.Describe(item, save, requirement, defaultUnlock, ItemLookup.PoolFor(item.Id));
        if (lookupDetails.Text != details) lookupDetails.Text = details;
    }
}
