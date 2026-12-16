using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class ItemGallery : TableLayoutPanel
{
    public readonly IconGridView Grid = new IconGridView();
    public readonly DungeonButton Track = new DungeonButton(), Give = new DungeonButton(), Favorite = new DungeonButton();
    readonly Label title = new Label(), subtitle = new Label();
    readonly TextBox effect = new TextBox();
    readonly Panel illustration = new Panel();
    readonly Panel results = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
    readonly TableLayoutPanel detailCard;
    Entry entry;
    TextBox buildAnalysis;
    public void AttachAnalysis()
    {
        if (buildAnalysis != null) return;
        buildAnalysis = new TextBox { Multiline=true, ReadOnly=true, Dock=DockStyle.Fill, ScrollBars=ScrollBars.Vertical, BorderStyle=BorderStyle.None, TabStop=false, AccessibleName="实时构筑诊断与协同道具池" };
        DarkControls.Input(buildAnalysis);
        int row=detailCard.RowCount++;detailCard.RowStyles.Add(new RowStyle(SizeType.Absolute,138));
        detailCard.Controls.Add(buildAnalysis,0,row);detailCard.SetColumnSpan(buildAnalysis,2);
    }
    public void UpdateAnalysis(string text) { if (buildAnalysis != null && buildAnalysis.Text != text) buildAnalysis.Text=text; }
    public Entry Selection { get { return entry; } }

    public ItemGallery()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        ColumnCount = 2;
        RowCount = 1;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 312));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        results.Controls.Add(Grid);
        Controls.Add(results, 0, 0);
        var card = detailCard = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(7, 0, 0, 0), Padding = new Padding(10),
            BackColor = DungeonTheme.Night, ColumnCount = 2, RowCount = 3 };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 75));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        illustration.Dock = DockStyle.Fill;
        illustration.Margin = Padding.Empty;
        illustration.Paint += delegate(object sender, PaintEventArgs e) {
            if (entry != null) Grid.Sprites.Draw(e.Graphics, entry, Grid.ItemType(entry), new Rectangle(2, 5, 64, 64));
            else PixelIconPainter.Draw(e.Graphics, PixelSymbol.Passive, new Rectangle(12, 16, 40, 40));
        };
        card.Controls.Add(illustration, 0, 0);
        var names = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        names.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        names.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        title.Dock = subtitle.Dock = DockStyle.Fill;
        title.Font = DungeonTheme.CardType;
        title.ForeColor = DungeonTheme.Linen;
        title.TextAlign = ContentAlignment.MiddleLeft;
        title.AutoEllipsis = subtitle.AutoEllipsis = true;
        subtitle.ForeColor = DungeonTheme.Muted;
        names.Controls.Add(title, 0, 0);
        names.Controls.Add(subtitle, 0, 1);
        card.Controls.Add(names, 1, 0);
        DarkControls.Input(effect);
        effect.Multiline = effect.ReadOnly = true;
        effect.ScrollBars = ScrollBars.Vertical;
        effect.BorderStyle = BorderStyle.None;
        effect.Dock = DockStyle.Fill;
        effect.AccessibleName = "完整效果与解锁前置";
        card.Controls.Add(effect, 0, 1);
        card.SetColumnSpan(effect, 2);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 4), WrapContents = true, AutoSize = true };
        foreach (DungeonButton button in new[] { Track, Give, Favorite })
        {
            button.Size = new Size(89, 30);
            button.Kind = DungeonButtonKind.Quiet;
            button.Margin = new Padding(0, 4, 3, 0);
            actions.Controls.Add(button);
        }
        Track.Text = "追踪目标";
        Give.Text = "给予此物";
        Give.Kind = DungeonButtonKind.Primary;
        Favorite.Text = "☆ 收藏";
        card.Controls.Add(actions, 0, 2);
        card.SetColumnSpan(actions, 2);
        Controls.Add(card, 1, 0);
    }

    public void AttachGrantList(DataGridView list, Label status)
    {
        results.Controls.Add(list);
        status.Dock = DockStyle.Fill;
        status.Padding = new Padding(1, 2, 1, 0);
        status.TextAlign = ContentAlignment.TopLeft;
        status.Font = DungeonTheme.LabelType;
        status.ForeColor = DungeonTheme.Muted;
        detailCard.RowCount = 4;
        detailCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        detailCard.Controls.Add(status, 0, 3);
        detailCard.SetColumnSpan(status, 2);
    }

    public void Render(Entry selected, string detail, bool canGive, bool canFavorite)
    {
        bool imageChanged = entry != selected;
        entry = selected;
        string caption = selected == null ? "选择道具" : selected.Display;
        if (title.Text != caption) title.Text = caption;
        int quality = selected == null ? -1 : Grid.Quality(selected);
        string sub = selected == null ? "" : selected.Name + " · #" + selected.Id + (quality >= 0 ? " · Q" + quality : "");
        if (subtitle.Text != sub) subtitle.Text = sub;
        subtitle.ForeColor = quality >= 0 ? SpriteAssetManager.QualityColor(quality) : DungeonTheme.Muted;
        if (effect.Text != detail) effect.Text = detail;
        Track.Enabled = selected != null;
        Give.Enabled = canGive;
        Favorite.Enabled = canFavorite;
        Favorite.Text = canFavorite && Grid.Starred(selected) ? "★ 收藏" : "☆ 收藏";
        if (imageChanged) illustration.Invalidate();
    }

    public void ReloadArt() { illustration.Invalidate(); Grid.Invalidate(); }
}

internal sealed partial class PanelWindow
{
    readonly DungeonButton collectionFilter = new DungeonButton { Width = 98 };

    Control BuildCollectionFilter()
    {
        // Preserve the collected-only and unknown filters without duplicating unlock controls.
        var button = collectionFilter;
        Style(button, "收集状态", Glyph.Book);
        var menu = new ContextMenuStrip { BackColor = DungeonTheme.Night, ForeColor = DungeonTheme.Paper };
        foreach (var pair in new[] { Tuple.Create("不限收集状态", 0), Tuple.Create("已收集", 3), Tuple.Create("未收集", 4), Tuple.Create("解锁状态未知", 5) })
        {
            var option = menu.Items.Add(pair.Item1);
            option.Click += delegate { filters.SelectedIndex = pair.Item2; };
        }
        menu.Opening += delegate { for (int i = 0; i < menu.Items.Count; i++) ((ToolStripMenuItem)menu.Items[i]).Checked = i == Math.Max(0, filters.SelectedIndex - 2); };
        button.Click += delegate { menu.Show(button, new Point(0, button.Height)); };
        button.Disposed += delegate { menu.Dispose(); };
        filters.SelectedIndexChanged += delegate { button.Text = filters.SelectedIndex >= 3 ? (filters.SelectedIndex == 5 ? "状态未知" : filters.Text) : "收集状态"; };
        button.Visible = kinds.SelectedIndex == 1;
        kinds.SelectedIndexChanged += delegate { button.Visible = kinds.SelectedIndex == 1; };
        return button;
    }


    readonly SpriteAssetManager sprites = new SpriteAssetManager(AppDomain.CurrentDomain.BaseDirectory);
    ItemGallery libraryGallery, grantGallery;
    DungeonButton libraryView, grantView;
    Label libraryEmpty, grantEmpty;
    bool libraryIcons = true, grantIcons = true;

    Control BuildGalleryHost(DataGridView list, bool isGrant)
    {
        var host = new Panel { Dock = DockStyle.Fill, BackColor = DungeonTheme.Night };
        var gallery = new ItemGallery { Visible = false };
        gallery.Grid.Sprites = sprites;
        gallery.Grid.ItemType = ItemTypeForIcon;
        gallery.Grid.Quality = QualityForIcon;
        gallery.Grid.Missing = entry => { var progress = ProgressForIcon(entry); return progress.Matches(LibraryFilter.Unlocked) && progress.Matches(LibraryFilter.NotCollected); };
        gallery.Grid.Locked = entry => ProgressForIcon(entry).Matches(LibraryFilter.Locked);
        gallery.Grid.Starred = entry => itemLists.Lists[0].Ids.Contains(entry.CollectionKey);
        gallery.Grid.Activated += entry => {
            list.ClearSelection();
            SelectSearchRow(list, entry);
            RefreshGallerySelection(isGrant);
        };
        gallery.Track.Click += delegate { if (gallery.Selection != null) TrackSearchTarget(gallery.Selection); };
        gallery.Give.Click += delegate { QueueGrant(gallery.Selection); };
        gallery.Favorite.Click += delegate { ToggleGalleryFavorite(gallery.Selection); };
        list.SelectionChanged += delegate { if (!(isGrant ? rebuildingGrantGrid : rebuildingLibraryGrid)) RefreshGallerySelection(isGrant); };
        if (isGrant)
        {
            gallery.AttachGrantList(list, grantStatus);
            grantGallery = gallery;
        }
        else
        {
            host.Controls.Add(list);
            libraryGallery = gallery;
            gallery.AttachAnalysis();
            gallery.UpdateAnalysis(diagnosis.Describe());
        }
        host.Controls.Add(gallery);
        var empty = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = DungeonTheme.Muted, BackColor = DungeonTheme.Night, Padding = new Padding(14), Visible = false };
        host.Controls.Add(empty);
        if (isGrant) grantEmpty = empty; else libraryEmpty = empty;
        return host;
    }

    DungeonButton BuildGalleryToggle(bool isGrant)
    {
        var button = new DungeonButton { Width = 99, Height = 29 };
        Style(button, "切换列表", Glyph.None);
        button.Click += delegate {
            if (isGrant) grantIcons = !grantIcons;
            else libraryIcons = !libraryIcons;
            RefreshGalleryView(isGrant);
        };
        if (isGrant) grantView = button;
        else libraryView = button;
        return button;
    }

    void RefreshGalleryView(bool isGrant)
    {
        var gallery = isGrant ? grantGallery : libraryGallery;
        var list = isGrant ? grantGrid : library;
        var toggle = isGrant ? grantView : libraryView;
        if (gallery == null) return;
        bool supportsIcons = isGrant || kinds.SelectedIndex == 1 || LibraryKind > 0;
        bool icons = supportsIcons && (isGrant ? grantIcons : libraryIcons);
        toggle.Visible = supportsIcons;
        toggle.Text = icons ? "切换列表" : "图标网格";
        toggle.AccessibleName = icons ? "当前图标网格，切换为列表" : "当前列表，切换为图标网格";
        gallery.Visible = isGrant || icons;
        gallery.Grid.Visible = icons;
        list.Visible = !icons;
        if (icons)
        {
            gallery.BringToFront();
            gallery.Grid.Bind(list.Rows.Cast<DataGridViewRow>().Select(row => row.Tag as Entry).Where(entry => entry != null && entry.Item).ToArray(),
                    isGrant ? SelectedGrant : SelectedLibraryEntry);
        }
        else list.BringToFront();
        var empty = isGrant ? grantEmpty : libraryEmpty;
        if (empty != null)
        {
            empty.Text = CatalogEmptyMessage(isGrant);
            empty.Visible = list.Rows.Count == 0 && empty.Text == ModSourceFilter.NoMods;
            if (empty.Visible) empty.BringToFront();
        }
        RefreshGallerySelection(isGrant);
    }

    void RefreshGallerySelection(bool isGrant)
    {
        var gallery = isGrant ? grantGallery : libraryGallery;
        if (gallery == null || (!isGrant && kinds.SelectedIndex != 1 && LibraryKind == 0)) return;
        var selected = isGrant ? SelectedGrant : SelectedLibraryEntry;
        gallery.Grid.ShowSelection(selected);
        bool canGive = CanQueueGrant(selected);
        if (gallery.Selection != selected || gallery.Visible)
            gallery.Render(selected, (isGrant ? grantGrid : library).Rows.Count == 0
                ? CatalogEmptyMessage(isGrant) : GalleryDetail(selected), canGive, selected != null && userSettings.Error.Length == 0);
        else gallery.Give.Enabled = canGive;
    }

    string GalleryDetail(Entry entry)
    {
        if (entry == null) return "选择左侧道具，查看效果与解锁条件。";
        if (entry.IsMod) return entry.Display + (entry.Display == entry.Name ? "" : " · " + entry.Name) + "\r\n来源 · " + entry.ModSource + "\r\n\r\n" + entry.Effect;
        bool defaultUnlock;
        var unlock = UnlockForCatalogEntry(entry, out defaultUnlock);
        var progress = LibraryProgress.For(entry, save, unlock, defaultUnlock);
        string chain = unlock == null ? ItemLookup.UnlockRule(unlock, defaultUnlock) : UnlockChain.Describe(catalog, unlock, save);
        string source = entry.ObjectKind == 0 ? "出现来源 · " + ItemLookup.PoolFor(entry.Id) : V2Catalog.Categories[entry.ObjectKind];
        return entry.Effect + "\r\n\r\n" + source + "\r\n" + progress.Display + "\r\n解锁前置\r\n" + chain;
    }

    int ItemTypeForIcon(Entry entry)
    {
        int type;
        return entry.ObjectKind == 0 && liveItemTypes.TryGetValue(entry.Id, out type) ? type : entry.ItemType;
    }

    int QualityForIcon(Entry entry)
    {
        int quality;
        var advice = CurrentAdvice;
        return entry.ObjectKind == 0 && advice != null && advice.Quality.TryGetValue(entry.Id, out quality) ? quality : sprites.Quality(entry);
    }

    LibraryProgress ProgressForIcon(Entry entry)
    {
        bool defaultUnlock;
        var unlock = UnlockForCatalogEntry(entry, out defaultUnlock);
        return LibraryProgress.For(entry, save, unlock, defaultUnlock);
    }

    Entry UnlockForCatalogEntry(Entry entry, out bool defaultUnlock)
    {
        if (entry.ObjectKind == 0) return GetUnlockAchievement(entry, out defaultUnlock);
        defaultUnlock = entry.Unlock == -1;
        Entry achievement;
        return entry.Unlock > 0 && catalog.ByAchievement.TryGetValue(entry.Unlock, out achievement) ? achievement : null;
    }

    void ToggleGalleryFavorite(Entry entry)
    {
        if (entry == null) return;
        var ids = itemLists.Lists[0].Ids;
        bool added = ids.Add(entry.CollectionKey);
        if (!added) ids.Remove(entry.CollectionKey);
        if (SaveItemLists()) FillGrantGrid();
        else if (added) ids.Remove(entry.CollectionKey);
        else ids.Add(entry.CollectionKey);
        if (libraryGallery != null) libraryGallery.Grid.Invalidate();
        RefreshGallerySelection(false);
        RefreshGallerySelection(true);
    }

    void ReloadSprites(bool refresh = false)
    {
        string gameDirectory = root;
        if (gameDirectory == null)
        {
            string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") as string;
            if (String.IsNullOrWhiteSpace(steam)) steam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            gameDirectory = Path.Combine(steam, "steamapps", "common", "The Binding of Isaac Rebirth");
        }
        sprites.Configure(userSettings.SpriteDirectory, gameDirectory, refresh);
        if (libraryGallery != null) libraryGallery.ReloadArt();
        if (grantGallery != null) grantGallery.ReloadArt();
        if (libraryGallery != null && libraryQuickFilters.FiltersQuality) ShowLibrary();
        if (grantGallery != null && grantQuickFilters.FiltersQuality) FillGrantGrid();
    }
}
