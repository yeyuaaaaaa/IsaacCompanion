using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

internal static class V2Catalog
{
    // Repentance+ 1.9.7.10 items.xml and pocketitems.xml achievement attributes, keyed by CollectionKey.
    // A known node without an achievement uses -1, matching the collectible catalog.
    static readonly Dictionary<int, int> PocketUnlocks = Rows("pocket_unlocks.tsv").ToDictionary(f => Number(f[0]), f => Number(f[1]));
    public static readonly List<Entry> Pocket = Rows("pocket_objects.tsv").Select(f => new Entry { Item = true,
        ObjectKind = Number(f[0]), Id = Number(f[1]), Name = f[2], Chinese = f[3], Effect = f[4] }).Select(item => {
            int unlock;
            if (PocketUnlocks.TryGetValue(item.CollectionKey, out unlock)) item.Unlock = unlock;
            return item;
        }).ToList();
    public static readonly Dictionary<int, int> FormTags = Rows("form_tags.tsv").ToDictionary(f => Number(f[0]), f => Number(f[1]));
    public static readonly string[] Categories = { "收集道具", "饰品", "卡牌与符文", "魂石" };
    public static int Number(string value) { return Int32.Parse(value, CultureInfo.InvariantCulture); }
    public static IEnumerable<string[]> Rows(string resource)
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource), Encoding.UTF8))
        {
            string line;
            while ((line = reader.ReadLine()) != null) if (line.Length > 0) yield return line.Split('\t');
        }
    }
}

internal sealed partial class PanelWindow
{
    readonly ComboBox grantObjectKind = new DungeonComboBox();
    int pendingKind;

    void AddObjectCategory(FlowLayoutPanel bar)
    {
        grantObjectKind.DropDownStyle = ComboBoxStyle.DropDownList;
        grantObjectKind.AccessibleName = "给予分类";
        grantObjectKind.Width = 112;
        grantObjectKind.Items.AddRange(V2Catalog.Categories);
        grantObjectKind.SelectedIndex = 0;
        StyleInput(grantObjectKind);
        bar.Controls.Add(grantObjectKind);
        grantObjectKind.SelectedIndexChanged += delegate {
            grantCategory.Enabled = grantObjectKind.SelectedIndex == 0;
            grantSources.Visible = grantObjectKind.SelectedIndex <= 1;
            FillGrantGrid();
        };
    }

    IEnumerable<Entry> GrantEntries()
    {
        return CatalogObjects(Math.Max(0, grantObjectKind.SelectedIndex));
    }

    IEnumerable<Entry> CatalogObjects(int kind)
    {
        IEnumerable<Entry> core = kind == 0 ? catalog.Items : V2Catalog.Pocket.Where(item => item.ObjectKind == kind);
        return core.Concat(modCatalog.Entries.Where(item => item.ObjectKind == kind));
    }

    int LibraryKind { get { return kinds.SelectedIndex < 3 ? 0 : kinds.SelectedIndex - 2; } }

    void ShowPocketLibrary(int category)
    {
        saveStatus.Text = V2Catalog.Categories[category] + " · 中文名、英文名、编号与效果";
        string text = query.Text.Trim();
        foreach (Entry item in CatalogObjects(category))
        {
            if ((category == 1 && !librarySources.Matches(item)) || !item.Matches(text, item.Effect)) continue;
            var progress = ProgressForIcon(item);
            if (!MatchesCatalogFilters(libraryQuickFilters, item, progress)) continue;
            int index = library.Rows.Add(item.Display + "  #" + item.Id, item.Effect, progress.Display);
            var row = library.Rows[index];
            row.Tag = item;
            if (progress.Matches(LibraryFilter.Unlocked)) row.Cells[2].Style.ForeColor = DungeonTheme.Success;
        }
        unlockChain.Enabled = trackSelected.Enabled = lookupToggle.Enabled = false;
    }

    bool GrantStillPending()
    {
        if (DateTime.UtcNow < grantUntil) return true;
        ClearGrant("游戏未返回确认。请先查看角色与脚下，再决定是否重试。");
        if (presetPending) FinishPresetGrant(grantMessage);
        return false;
    }

    Entry PendingGrantEntry()
    {
        return pendingKind == 0 ? GuideItem(pendingItem)
            : V2Catalog.Pocket.Find(item => item.ObjectKind == pendingKind && item.Id == pendingItem) ?? modCatalog.Find(pendingItem, pendingKind);
    }
}
