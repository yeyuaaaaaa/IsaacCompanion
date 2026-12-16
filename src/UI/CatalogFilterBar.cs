using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

internal sealed class CatalogFilterBar : FlowLayoutPanel
{
    static readonly string[] StateLabels = { "状态：全部", "仅已解锁", "仅未解锁" };
    readonly FilterButton state = new FilterButton(92, false);
    readonly FlowLayoutPanel qualities = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
    readonly FilterButton[] buttons = new FilterButton[5];
    int qualityMask;
    bool supportsQuality = true;

    public event Action Changed;
    public LibraryFilter Unlock { get; private set; }
    public bool FiltersQuality { get { return supportsQuality && qualityMask != 0; } }

    public CatalogFilterBar()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = false;
        Margin = new Padding(0, 0, 3, 0);
        Controls.Add(state);
        Controls.Add(qualities);
        SetUnlock(LibraryFilter.All);
        state.Click += delegate {
            SetUnlock((LibraryFilter)(((int)Unlock + 1) % StateLabels.Length));
            NotifyChanged();
        };
        qualities.AccessibleName = "品质多选筛选";
        for (int i = 4; i >= 0; i--)
        {
            int quality = i;
            var button = buttons[i] = new FilterButton(35, true) { Text = "Q" + i };
            qualities.Controls.Add(button);
            UpdateQualityButton(i);
            button.Click += delegate {
                qualityMask ^= 1 << quality;
                UpdateQualityButton(quality);
                NotifyChanged();
            };
        }
    }

    public void SetUnlock(LibraryFilter filter)
    {
        Unlock = filter;
        state.Text = StateLabels[(int)filter];
        state.AccessibleName = "解锁筛选 · " + state.Text;
        state.ShowState(filter != LibraryFilter.All, filter == LibraryFilter.Locked ? DungeonTheme.Glow : DungeonTheme.Success);
    }

    public void SetQualityAvailable(bool available)
    {
        supportsQuality = available;
        qualities.Visible = available;
    }

    public void ClearQuality()
    {
        qualityMask = 0;
        for (int i = 0; i < buttons.Length; i++) UpdateQualityButton(i);
    }

    public bool MatchesQuality(int quality)
    {
        return !FiltersQuality || (quality >= 0 && quality < buttons.Length && (qualityMask & (1 << quality)) != 0);
    }

    void UpdateQualityButton(int quality)
    {
        var button = buttons[quality];
        bool selected = (qualityMask & (1 << quality)) != 0;
        button.AccessibleName = button.Text + (selected ? " · 已选" : " · 未选");
        button.ShowState(selected, SpriteAssetManager.QualityColor(quality));
    }

    void NotifyChanged()
    {
        if (Changed != null) Changed();
    }

    sealed class FilterButton : Button
    {
        readonly bool capsule;
        bool selected, hover;
        Color accent;

        public FilterButton(int width, bool capsule)
        {
            this.capsule = capsule;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            Size = new Size(width, 27);
            Margin = new Padding(2, 2, 2, 2);
            Font = DungeonTheme.LabelType;
            BackColor = DungeonTheme.Night;
        }

        public void ShowState(bool active, Color color)
        {
            selected = active;
            accent = color;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            if (bounds.Width < 14 || bounds.Height < 14) return;
            Color surface = DungeonTheme.Surface;
            Color fill = selected ? Color.FromArgb((surface.R * 4 + accent.R) / 5, (surface.G * 4 + accent.G) / 5, (surface.B * 4 + accent.B) / 5) : surface;
            if (hover) fill = ControlPaint.Light(fill, .20f);
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(selected ? accent : DungeonTheme.Edge))
            {
                if (capsule)
                {
                    int diameter = bounds.Height;
                    path.AddArc(bounds.X, bounds.Y, diameter, diameter, 90, 180);
                    path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 180);
                    path.CloseFigure();
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                }
                else path.AddRectangle(bounds);
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            DungeonTheme.Text(e.Graphics, Text, Font, selected ? accent : DungeonTheme.Linen, bounds, TextFormatFlags.HorizontalCenter);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -4, -4));
        }
    }
}

internal sealed partial class PanelWindow
{
    readonly CatalogFilterBar libraryQuickFilters = new CatalogFilterBar(), grantQuickFilters = new CatalogFilterBar();
    readonly Label libraryResultCount = new Label { AutoSize = true, ForeColor = DungeonTheme.Muted, Margin = new Padding(5, 7, 5, 0) };
    bool synchronizingLibraryFilters;
    AdvancedRoom lastCatalogAdvice;

    void OnLibraryQuickFilterChanged()
    {
        synchronizingLibraryFilters = true;
        try
        {
            int current = filters.SelectedIndex;
            if (current <= (int)LibraryFilter.Locked ||
                (current == (int)LibraryFilter.UnknownUnlock && libraryQuickFilters.Unlock != LibraryFilter.All))
                filters.SelectedIndex = (int)libraryQuickFilters.Unlock;
        }
        finally { synchronizingLibraryFilters = false; }
        ShowLibrary();
    }

    void OnLibraryDropdownChanged()
    {
        if (synchronizingLibraryFilters || filters.SelectedIndex < 0) return;
        var filter = (LibraryFilter)filters.SelectedIndex;
        libraryQuickFilters.SetUnlock(filter <= LibraryFilter.Locked ? filter : LibraryFilter.All);
        ShowLibrary();
    }

    void ResetLibraryFilters()
    {
        synchronizingLibraryFilters = true;
        try
        {
            libraryQuickFilters.SetUnlock(LibraryFilter.All);
            libraryQuickFilters.ClearQuality();
            librarySources.ResetSelection();
            filters.SelectedIndex = (int)LibraryFilter.All;
            query.Clear();
        }
        finally { synchronizingLibraryFilters = false; }
        ShowLibrary();
    }

    void FinishLibraryResults(Entry previous)
    {
        DataGridViewRow retained = null;
        if (previous != null)
            foreach (DataGridViewRow row in library.Rows)
            {
                if (!Object.ReferenceEquals(row.Tag, previous)) continue;
                retained = row;
                break;
            }
        RestoreCatalogSelection(library, previous, retained);
        libraryResultCount.Text = library.Rows.Count + " 件";
        unlockChain.Enabled = trackSelected.Enabled = LibraryKind == 0 && SelectedLibraryEntry != null && !SelectedLibraryEntry.IsMod;
    }

    void RefreshQualityFilters()
    {
        var advice = CurrentAdvice;
        var previous = lastCatalogAdvice;
        if (previous == advice) return;
        lastCatalogAdvice = advice;
        if (!libraryQuickFilters.FiltersQuality && !grantQuickFilters.FiltersQuality) return;
        if (previous != null && advice != null && previous.Quality.Count == advice.Quality.Count &&
            previous.Quality.All(pair => {
                int quality;
                return advice.Quality.TryGetValue(pair.Key, out quality) && quality == pair.Value;
            })) return;
        if (libraryQuickFilters.FiltersQuality) ShowLibrary();
        if (grantQuickFilters.FiltersQuality) grantCatalogDirty = true;
    }

    bool MatchesCatalogFilters(CatalogFilterBar controls, Entry entry, LibraryProgress progress)
    {
        return progress.Matches(controls.Unlock) &&
            (!controls.FiltersQuality || controls.MatchesQuality(QualityForIcon(entry)));
    }

    static void RestoreCatalogSelection(DataGridView grid, Entry previous, DataGridViewRow retained)
    {
        grid.ClearSelection();
        if (retained == null && previous != null)
            retained = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(row => {
                var item = row.Tag as Entry;
                return item != null && item.CollectionKey == previous.CollectionKey && item.Item == previous.Item && item.Name == previous.Name && item.ModFolder == previous.ModFolder;
            });
        if (retained == null && previous != null && grid.Rows.Count > 0) retained = grid.Rows[0];
        if (retained == null) return;
        grid.CurrentCell = retained.Cells[0];
        retained.Selected = true;
    }
}
