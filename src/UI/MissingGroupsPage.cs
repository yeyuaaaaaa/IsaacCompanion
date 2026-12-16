using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    sealed class MissingGroup
    {
        public readonly string Name;
        public readonly string Rule;
        public readonly List<Entry> Items = new List<Entry>();

        public MissingGroup(string name, string rule = "") { Name = name; Rule = rule; }
        public override string ToString() { return Name + "  ·  " + Items.Count + " 件"; }
    }

    readonly DungeonButton missingGroups = new DungeonButton();

    Control BuildLibraryHeading()
    {
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 127));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 127));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.Controls.Add(PageTitle("成就与图鉴", Glyph.Book), 0, 0);
        Style(missingGroups, "缺件分组", Glyph.Search);
        missingGroups.Dock = DockStyle.Fill;
        missingGroups.Margin = new Padding(7, 6, 3, 11);
        missingGroups.Click += delegate {
            using (var dialog = CreateMissingGroupsDialog())
                if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Tag is int)
                    OpenLibraryItem((int)dialog.Tag);
        };
        header.Controls.Add(missingGroups, 1, 0);
        var backup = SaveBackupButton();
        backup.Dock = DockStyle.Fill;
        backup.Margin = missingGroups.Margin;
        header.Controls.Add(backup, 2, 0);
        return header;
    }

    List<MissingGroup>[] BuildMissingGroups()
    {
        var locked = new Dictionary<int, MissingGroup>();
        var pools = new Dictionary<string, MissingGroup>(StringComparer.Ordinal);
        var unknown = new MissingGroup("解锁状态未知", "图鉴目前无法确认这些道具的解锁状态。");
        if (save != null)
        foreach (var item in catalog.Items)
        {
            if (save.Collected(item.Id) != false) continue;
            bool defaultUnlock;
            var requirement = GetUnlockAchievement(item, out defaultUnlock);
            var progress = LibraryProgress.For(item, save, requirement, defaultUnlock);
            if (progress.Matches(LibraryFilter.Locked))
            {
                MissingGroup group;
                if (!locked.TryGetValue(requirement.Id, out group))
                    locked.Add(requirement.Id, group = new MissingGroup(requirement.Display, requirement.Rule));
                group.Items.Add(item);
            }
            else if (progress.Matches(LibraryFilter.Unlocked))
            {
                foreach (string pool in ItemLookup.RegularPools(item.Id))
                {
                    MissingGroup group;
                    if (!pools.TryGetValue(pool, out group)) pools.Add(pool, group = new MissingGroup(pool));
                    group.Items.Add(item);
                }
            }
            else unknown.Items.Add(item);
        }
        return new[] {
            locked.Values.OrderByDescending(group => group.Items.Count).ThenBy(group => group.Name, StringComparer.CurrentCulture).ToList(),
            pools.Values.OrderByDescending(group => group.Items.Count).ThenBy(group => group.Name, StringComparer.CurrentCulture).ToList(),
            unknown.Items.Count == 0 ? new List<MissingGroup>() : new List<MissingGroup> { unknown }
        };
    }

    Form CreateMissingGroupsDialog()
    {
        var groups = BuildMissingGroups();
        var dialog = CompanionDialog("缺件分组", 738, 465);
        dialog.MinimumSize = new Size(630, 350);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(13) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        int missingCount = groups.SelectMany(list => list).SelectMany(group => group.Items).Select(item => item.Id).Distinct().Count();
        var summary = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = DungeonTheme.Paper, AutoEllipsis = true,
            Text = save == null ? "请先在图鉴中选择并读取一个存档。" : "所选存档 · 确认未收集 " + missingCount + " 件 · 同一道具只计一次" };
        layout.Controls.Add(summary, 0, 0);

        var selectors = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        selectors.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 227));
        selectors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var category = new DungeonComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "缺件分组类型" };
        category.Items.AddRange(new object[] { "未解锁 · 按条件", "已解锁 · 按常规道具池", "解锁状态未知" });
        var groupPicker = new DungeonComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "缺件分组" };
        StyleInput(category);
        StyleInput(groupPicker);
        selectors.Controls.Add(category, 0, 0);
        selectors.Controls.Add(groupPicker, 1, 0);
        layout.Controls.Add(selectors, 0, 1);

        var details = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = DungeonTheme.Muted, AutoEllipsis = true };
        layout.Controls.Add(details, 0, 2);
        var items = Grid();
        Columns(items, "未收集道具", "解锁条件／分组", "编号");
        layout.Controls.Add(items, 0, 3);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var open = new DungeonButton();
        Style(open, "查看道具详情", Glyph.Book, true);
        actions.Controls.Add(open);
        layout.Controls.Add(actions, 0, 4);
        dialog.Controls.Add(layout);

        Action openSelection = delegate {
            if (items.SelectedRows.Count != 1) return;
            dialog.Tag = items.SelectedRows[0].Tag;
            dialog.DialogResult = DialogResult.OK;
        };
        open.Click += delegate { openSelection(); };
        items.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) openSelection(); };
        items.SelectionChanged += delegate { open.Enabled = items.SelectedRows.Count == 1; };
        Action refreshItems = delegate {
            var group = groupPicker.SelectedItem as MissingGroup;
            items.Rows.Clear();
            if (group == null) details.Text = save == null ? "读取存档后可查看缺件。" : "该分类没有确认的缺件。";
            else
            {
                details.Text = category.SelectedIndex == 1 ? "包含在多个常规道具池的道具会出现在多个分组中。" : group.Rule;
                foreach (var item in group.Items)
                {
                    int index = items.Rows.Add(item.Display, String.IsNullOrEmpty(group.Rule) ? group.Name : group.Rule, "#" + item.Id);
                    items.Rows[index].Tag = item.Id;
                }
            }
            open.Enabled = items.SelectedRows.Count == 1;
        };
        groupPicker.SelectedIndexChanged += delegate { refreshItems(); };
        category.SelectedIndexChanged += delegate {
            if (category.SelectedIndex < 0) return;
            var available = groups[category.SelectedIndex];
            groupPicker.Items.Clear();
            groupPicker.Items.AddRange(available.ToArray());
            groupPicker.Enabled = available.Count > 0;
            if (available.Count > 0) groupPicker.SelectedIndex = 0;
            else refreshItems();
        };
        category.SelectedIndex = groups[0].Count > 0 || groups[1].Count == 0 ? 0 : 1;
        return dialog;
    }
}
