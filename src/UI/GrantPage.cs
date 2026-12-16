using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly ComboBox grantCategory = new DungeonComboBox();
    readonly ComboBox grantEffect = new DungeonComboBox();
    readonly Label grantResultCount = new Label();
    readonly Dictionary<int, int> grantEffectsById = new Dictionary<int, int>();
    readonly TextBox grantSearch = new TextBox();
    readonly DataGridView grantGrid = Grid();
    readonly Label grantStatus = new Label();
    readonly Dictionary<int, int> liveItemTypes = new Dictionary<int, int>();
    string grantRunKey = "", grantMessage = "";
    int grantTicket, pendingItem;
    DateTime grantUntil;
    bool grantCatalogDirty, rebuildingGrantGrid;

    Panel CreateGrantPage()
    {
        var page = Page();
        var pane = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
        pane.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        pane.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pane.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var searchBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoSize = true };
        grantCategory.DropDownStyle = grantEffect.DropDownStyle = ComboBoxStyle.DropDownList;
        grantCategory.Width = 99;
        grantCategory.AccessibleName = "道具类型";
        grantCategory.Items.AddRange(new object[] { "全部类型", "主动道具", "被动道具", "跟班道具" });
        grantCategory.SelectedIndex = 0;
        grantEffect.Width = 110;
        grantEffect.AccessibleName = "道具效果";
        grantEffect.MaxDropDownItems = 15;
        foreach (var filter in GrantEffectFilter.Options) grantEffect.Items.Add(filter.Label);
        grantEffect.SelectedIndex = 0;
        grantSearch.Width = 120;
        grantSearch.AccessibleName = "搜索道具名称、编号或效果";
        grantResultCount.Size = new Size(64, 26);
        grantResultCount.TextAlign = ContentAlignment.MiddleLeft;
        grantResultCount.ForeColor = DungeonTheme.Muted;
        StyleInput(grantCategory);
        StyleInput(grantEffect);
        StyleInput(grantSearch);
        AddObjectCategory(searchBar);
        searchBar.Controls.Add(grantCategory);
        searchBar.Controls.Add(grantSources);
        searchBar.Controls.Add(grantEffect);
        searchBar.Controls.Add(grantSearch);
        searchBar.Controls.Add(grantQuickFilters);
        searchBar.Controls.Add(grantResultCount);
        searchBar.Controls.Add(BuildGalleryToggle(true));
        foreach (var item in catalog.Items.Concat(V2Catalog.Pocket)) grantEffectsById.Add(item.CollectionKey, GrantEffectFilter.Classify(item.Effect));

        Columns(grantGrid, "道具", "类型", "效果");
        grantGrid.Columns[1].FillWeight = 38;
        grantGrid.Columns[2].FillWeight = 96;
        grantGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells;
        pane.Controls.Add(PageTitle("道具给予", Glyph.Chest), 0, 0);
        pane.Controls.Add(searchBar, 0, 1);
        pane.Controls.Add(BuildItemListsBar(), 0, 2);
        pane.Controls.Add(BuildLabToolbar(), 0, 3);
        pane.Controls.Add(BuildGalleryHost(grantGrid, true), 0, 4);
        page.Controls.Add(pane);

        FillGrantGrid();
        grantCategory.SelectedIndexChanged += delegate { FillGrantGrid(); };
        grantEffect.SelectedIndexChanged += delegate { FillGrantGrid(); };
        grantSearch.TextChanged += delegate { FillGrantGrid(); };
        grantSearch.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            var entry = SelectedGrant;
            if (entry == null && grantGrid.Rows.Count > 0) { grantGrid.CurrentCell=grantGrid.Rows[0].Cells[0];grantGrid.Rows[0].Selected=true;entry=SelectedGrant; }
            if (e.Control) { if (CanQueueGrant(entry)) QueueGrant(entry); else PostActionFeedback("保护锁未放行或有请求待确认，当前无法给予。"); }
            else { if (grantIcons && grantGallery != null) grantGallery.Grid.Focus(); else grantGrid.Focus(); }
        };
        grantQuickFilters.Changed += FillGrantGrid;
        grantSources.Changed += FillGrantGrid;
        grantGrid.SelectionChanged += delegate { if (!rebuildingGrantGrid) RefreshGrant(); };
        return page;
    }

    Entry SelectedGrant
    {
        get { return grantGrid.SelectedRows.Count == 1 ? grantGrid.SelectedRows[0].Tag as Entry : null; }
    }

    void FillGrantGrid()
    {
        var previouslySelected = SelectedGrant;
        string query = grantSearch.Text.Trim();
        int category = grantCategory.SelectedIndex;
        int effect = grantEffect.SelectedIndex;
        var list = ActiveItemList;
        DataGridViewRow retained = null;
        grantQuickFilters.SetQualityAvailable(grantObjectKind.SelectedIndex == 0);
        rebuildingGrantGrid = true;
        grantGrid.SuspendLayout();
        try
        {
            grantGrid.Rows.Clear();
            foreach (var entry in GrantEntries())
            {
                if (entry.ObjectKind <= 1 && !grantSources.Matches(entry)) continue;
                int type = 0;
                bool fromGame = entry.ObjectKind == 0 && liveItemTypes.TryGetValue(entry.Id, out type);
                if (!fromGame) type = entry.ItemType;
                if (entry.ObjectKind == 0 && ((category == 1 && type != 3) || (category == 2 && type != 1) || (category == 3 && type != 4))) continue;
                int itemEffects;
                if (effect > 0 && (!grantEffectsById.TryGetValue(entry.CollectionKey, out itemEffects) || (itemEffects & (1 << effect)) == 0)) continue;
                if (onlyGrantList.Checked && (list == null || !list.Ids.Contains(entry.CollectionKey))) continue;
                if (!entry.Matches(query, entry.Effect)) continue;
                if (grantQuickFilters.Unlock != LibraryFilter.All && !ProgressForIcon(entry).Matches(grantQuickFilters.Unlock)) continue;
                if (grantQuickFilters.FiltersQuality && !grantQuickFilters.MatchesQuality(QualityForIcon(entry))) continue;
                string label = entry.ObjectKind != 0 ? V2Catalog.Categories[entry.ObjectKind] : type == 3 ? "主动" : type == 4 ? "跟班" : type == 1 && fromGame ? "被动" : type == 1 ? "被动／跟班" : "待同步";
                string star = itemLists.Lists[0].Ids.Contains(entry.CollectionKey) ? "★ " : "";
                int rowIndex = grantGrid.Rows.Add(star + entry.Display + "  #" + entry.Id, label, entry.Effect);
                var row = grantGrid.Rows[rowIndex];
                row.Tag = entry;
                if (entry == previouslySelected) retained = row;
            }
            RestoreCatalogSelection(grantGrid, previouslySelected, retained);
        }
        finally
        {
            rebuildingGrantGrid = false;
            grantGrid.ResumeLayout();
        }
        grantResultCount.Text = grantGrid.Rows.Count.ToString(CultureInfo.InvariantCulture) + " 件";
        RefreshGalleryView(true);
        RefreshGrant();
    }

    bool GrantReady
    {
        get { return MutationAllowed && grantRunKey.Length > 0 && run != null && run.Players == 1; }
    }

    bool CanQueueGrant(Entry entry)
    {
        return GrantReady && (!presetPending || dispatchingPreset) && pendingAction == null && pendingItem == 0 && entry != null && (entry.ObjectKind == 0 || HasV3) && modCatalog.CanGive(entry);
    }

    void RefreshGrant()
    {
        var entry = SelectedGrant;
        RefreshListButtons(entry);
        RefreshGallerySelection(true);
        RefreshGallerySelection(false);
        RefreshSearchActions();
        if (userSettings.Error.Length > 0) grantStatus.Text = userSettings.Error;
        else if (grantMessage.Length > 0) grantStatus.Text = grantMessage;
        else if (run != null && run.Players != 1) grantStatus.Text = "道具给予可在单人局使用。";
        else if (grantObjectKind.SelectedIndex == 0 && liveItemTypes.Count == 0 && grantCategory.SelectedIndex == 3) grantStatus.Text = "进入一局后，游戏会同步跟班分类。";
        else if (grantGrid.Rows.Count == 0) grantStatus.Text = CatalogEmptyMessage(true);
        else if (!GrantReady) grantStatus.Text = "请进入单人局并连接桥接。如刚更新桥接，请重启游戏。";
        else if (grantObjectKind.SelectedIndex > 0 && !HasV3) grantStatus.Text = "请更新桥接并重启游戏，再给予饰品或卡牌。";
        else if (entry == null) grantStatus.Text = "选择一件道具，点击详情里的「给予此物」。";
        else grantStatus.Text = "已选  " + entry.Display + (entry.ObjectKind == 0 ? "。主动栏满时会在角色附近生成底座，触碰即可替换。" : "。栏位已满时会放在角色脚下。");
    }

    void QueueGrant(Entry entry)
    {
        if (!CanQueueGrant(entry)) return;
        grantTicket++;
        pendingItem = entry.Id;
        pendingKind = entry.ObjectKind;
        grantUntil = DateTime.UtcNow.AddSeconds(30);
        grantMessage = "等待游戏确认「" + entry.Display + "」。如果游戏已暂停，请返回游戏。";
        try { Send(); }
        catch (IOException) { ClearGrant("发送中断，请先确认角色是否已收到道具。"); }
        catch (UnauthorizedAccessException) { ClearGrant("无法写入桥接目录。"); }
        RefreshGrant();
    }

    void ClearGrant(string message)
    {
        pendingItem = 0;
        grantMessage = message;
    }

    string FormatGrantCommand(string heartbeat)
    {
        if (pendingItem == 0 || grantRunKey.Length == 0) return heartbeat;
        if (pendingKind != 0 || !GrantStillPending()) return heartbeat;
        return "ISAAC_PANEL_2" + heartbeat.Substring("ISAAC_PANEL_1".Length)
            + String.Format(CultureInfo.InvariantCulture, " {0} {1} {2}", grantTicket, pendingItem, grantRunKey);
    }

    void ReadGrantReply(string[] parts)
    {
        int ticket;
        if (pendingItem == 0 || parts.Length != 4 || parts[1] != "GRANT" || !Int32.TryParse(parts[2], out ticket) || ticket != grantTicket) return;
        var item = PendingGrantEntry();
        string name = item == null ? "道具" : item.Display;
        switch (parts[3])
        {
            case "OK": ClearGrant("已给予「" + name + "」。"); break;
            case "DROPPED":
                ClearGrant(pendingKind==0?"主动栏已满，已在角色附近生成「"+name+"」底座，触碰即可替换":"栏位已满，「" + name + "」已生成在角色脚下。");
                if(presetPending&&pendingKind==0)presetPedestalCount++;
                break;
            case "OCCUPIED": ClearGrant("当前桥接仍使用旧的满栏规则，请更新桥接并重启游戏后再给予「" + name + "」。"); break;
            case "SOLO_ONLY": ClearGrant("道具给予可在单人局使用。"); break;
            case "INVALID": ClearGrant("游戏未识别该道具，或该对象没有可给予的道具类型。"); break;
            case "FAILED": ClearGrant("游戏未能加入「" + name + "」。"); break;
            default: return;
        }
        PublishGrantFeedback();
        if (presetPending && parts[3] != "OK" && parts[3] != "DROPPED") FinishPresetGrant("整套给予停止。" + grantMessage);
    }

    void ReadItemTypes(string text)
    {
        foreach (var pair in text.Split(','))
        {
            var fields = pair.Split(':');
            int id, type, previous;
            if (fields.Length != 2 || !Int32.TryParse(fields[0], out id) || id < 1 || id > 732 || !Int32.TryParse(fields[1], out type)) continue;
            if (!liveItemTypes.TryGetValue(id, out previous) || previous != type)
            {
                liveItemTypes[id] = type;
                grantCatalogDirty = true;
            }
        }
    }
}
