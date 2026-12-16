using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    ItemLists itemLists { get { return userSettings.Lists; } }
    readonly ComboBox grantList = new DungeonComboBox();
    readonly CheckBox onlyGrantList = new CheckBox();
    readonly DungeonButton toggleListItem = new DungeonButton(), newList = new DungeonButton(), deleteList = new DungeonButton();

    Control BuildItemListsBar()
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 1, 0, 0) };
        grantList.Width = 144;
        grantList.DropDownStyle = ComboBoxStyle.DropDownList;
        grantList.AccessibleName = "当前搭配清单";
        grantList.Margin = new Padding(3, 5, 3, 3);
        StyleInput(grantList);
        UpdateListChoices(itemLists.Lists[0]);
        grantList.SelectedIndexChanged += delegate { FillGrantGrid(); };

        onlyGrantList.AutoSize = true;
        onlyGrantList.Text = "只看清单";
        onlyGrantList.ForeColor = DungeonTheme.Linen;
        onlyGrantList.Margin = new Padding(7, 8, 6, 3);
        onlyGrantList.CheckedChanged += delegate { FillGrantGrid(); };

        Style(toggleListItem, "加入清单", Glyph.Pin);
        toggleListItem.Width = 113;
        toggleListItem.Click += delegate { ToggleSelectedListItem(); };
        Style(newList, "新建搭配", Glyph.Book);
        newList.Width = 113;
        newList.Click += delegate { CreateItemList(); };
        Style(deleteList, "删除搭配", Glyph.Cross);
        deleteList.Width = 113;
        deleteList.Click += delegate { DeleteSelectedList(); };
        foreach (Control control in new Control[] { grantList, onlyGrantList, toggleListItem, newList, deleteList }) bar.Controls.Add(control);
        return bar;
    }

    ItemList ActiveItemList { get { return grantList.SelectedItem as ItemList; } }

    void UpdateListChoices(ItemList selected)
    {
        grantList.BeginUpdate();
        try
        {
            grantList.Items.Clear();
            foreach (ItemList list in itemLists.Lists) grantList.Items.Add(list);
            grantList.SelectedItem = selected;
        }
        finally { grantList.EndUpdate(); }
    }

    bool SaveItemLists()
    {
        if (userSettings.Error.Length > 0) return false;
        userSettings.Changed();
        return true;
    }

    void RefreshListButtons(Entry selected)
    {
        var active = ActiveItemList;
        bool writable = userSettings.Error.Length == 0;
        bool contains = active != null && selected != null && active.Ids.Contains(selected.CollectionKey);
        toggleListItem.Enabled = writable && active != null && selected != null;
        string label = contains ? "移出清单" : "加入清单";
        if (toggleListItem.Text != label) toggleListItem.Text = label;
        newList.Enabled = writable && itemLists.Lists.Count < ItemLists.Limit;
        deleteList.Enabled = writable && active != null && active != itemLists.Lists[0];
    }

    void ToggleSelectedListItem()
    {
        var list = ActiveItemList;
        var item = SelectedGrant;
        if (list == null || item == null) return;
        bool added = list.Ids.Add(item.CollectionKey);
        if (!added) list.Ids.Remove(item.CollectionKey);
        if (!SaveItemLists())
        {
            if (added) list.Ids.Remove(item.CollectionKey); else list.Ids.Add(item.CollectionKey);
            return;
        }
        FillGrantGrid();
    }

    void CreateItemList()
    {
        if (itemLists.Lists.Count >= ItemLists.Limit) return;
        using (var dialog = new DungeonForm { Text = "新建道具搭配", ClientSize = new Size(364, 134), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, BackColor = DungeonTheme.Surface, ForeColor = DungeonTheme.Linen,
            Font = Font, Icon = Icon, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false })
        using (var label = new Label { Text = "输入搭配名称", Bounds = new Rectangle(14, 13, 330, 22) })
        using (var nameBox = new TextBox { MaxLength = 24, Bounds = new Rectangle(14, 41, 336, 26) })
        using (var accept = new DungeonButton())
        using (var cancel = new DungeonButton())
        {
            StyleInput(nameBox);
            Style(accept, "创建搭配", Glyph.Book, true);
            Style(cancel, "取消", Glyph.Cross);
            accept.Bounds = new Rectangle(216, 85, 134, 34);
            cancel.Bounds = new Rectangle(104, 85, 105, 34);
            accept.Enabled = false;
            nameBox.TextChanged += delegate {
                string name = nameBox.Text.Trim();
                bool exists = itemLists.Find(name) != null;
                label.Text = exists ? "这个名称已存在" : "输入搭配名称";
                accept.Enabled = !exists && ItemLists.ValidName(name);
            };
            accept.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            dialog.Controls.AddRange(new Control[] { label, nameBox, accept, cancel });
            dialog.AcceptButton = accept;
            dialog.CancelButton = cancel;
            dialog.ActiveControl = nameBox;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            AddNamedItemList(nameBox.Text.Trim());
        }
    }

    bool AddNamedItemList(string name)
    {
        if (itemLists.Lists.Count >= ItemLists.Limit || !ItemLists.ValidName(name) || itemLists.Find(name) != null) return false;
        var list = new ItemList(name);
        var selected = SelectedGrant;
        if (selected != null) list.Ids.Add(selected.CollectionKey);
        itemLists.Lists.Add(list);
        if (!SaveItemLists()) { itemLists.Lists.Remove(list); return false; }
        UpdateListChoices(list);
        FillGrantGrid();
        return true;
    }

    void DeleteSelectedList()
    {
        var list = ActiveItemList;
        int index = itemLists.Lists.IndexOf(list);
        if (index <= 0 || !ConfirmRisk(this, "删除自定义搭配", "删除搭配「" + list.Name + "」及其中的 " + list.Ids.Count
            + " 个条目？\r\n该搭配属于面板设置，与档 " + (slots.SelectedIndex + 1) + " 的游戏进度分开保存。")) return;
        itemLists.Lists.RemoveAt(index);
        if (!SaveItemLists()) { itemLists.Lists.Insert(index, list); return; }
        UpdateListChoices(itemLists.Lists[0]);
        FillGrantGrid();
    }
}
