using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class ModSourceFilter : Panel
{
    sealed class Choice
    {
        public string Id, Title;
        public override string ToString() { return Title; }
    }
    static readonly Choice[] BaseChoices = {
        new Choice { Id = "all", Title = "全部来源" }, new Choice { Id = "base", Title = "仅看原版" }, new Choice { Id = "mods", Title = "全部 Mod" }
    };
    public const string NoMods = "未检测到新增道具的 Mod（纯功能/美化类 Mod 无独立道具条目）";
    readonly ComboBox options = new DungeonComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "道具来源" };
    readonly ToolTip tips = new ToolTip();
    bool updating;
    string Selected { get { var choice = options.SelectedItem as Choice; return choice == null ? "all" : choice.Id; } }
    public bool OnlyMods { get { return Selected != "all" && Selected != "base"; } }
    public event Action Changed;

    public ModSourceFilter()
    {
        Width = 207;
        MinimumSize = new Size(165, 0);
        Height = 25;
        DarkControls.Input(options);
        Controls.Add(options);
        ResetChoices(Enumerable.Empty<Entry>());
        options.SelectedIndexChanged += delegate {
            tips.SetToolTip(options, options.Text);
            if (!updating && Changed != null) Changed();
        };
        Disposed += delegate { tips.Dispose(); };
    }

    static string SourceKey(Entry entry) { return entry.ModFolder == null ? "group:" + entry.ModSource : "folder:" + entry.ModFolder; }

    public bool Matches(Entry entry)
    {
        string choice = Selected;
        if (choice == "all") return true;
        if (choice == "base") return !entry.IsMod;
        return entry.IsMod && (choice == "mods" || String.Equals(choice, SourceKey(entry), StringComparison.OrdinalIgnoreCase));
    }

    public void ResetChoices(IEnumerable<Entry> entries)
    {
        string previous = Selected;
        var choices = BaseChoices.Concat(entries.Where(entry => entry.IsMod)
            .GroupBy(SourceKey, StringComparer.OrdinalIgnoreCase).OrderByDescending(group => group.Count())
            .ThenBy(group => group.First().ModSource, StringComparer.CurrentCulture).ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new Choice { Id = group.Key, Title = group.First().ModSource })).ToArray();
        if (choices.Length == options.Items.Count && choices.Select((choice, i) => {
            var current = (Choice)options.Items[i]; return choice.Id == current.Id && choice.Title == current.Title;
        }).All(equal => equal)) return;
        updating = true;
        options.BeginUpdate();
        try
        {
            options.Items.Clear();
            options.Items.AddRange(choices);
            int selection = Array.FindIndex(choices, choice => choice.Id.Equals(previous, StringComparison.OrdinalIgnoreCase));
            options.SelectedIndex = selection >= 0 ? selection : 2;
            options.DropDownWidth = Math.Max(Width, choices.Max(choice => TextRenderer.MeasureText(choice.Title, options.Font).Width) + 30);
        }
        finally { options.EndUpdate(); updating = false; }
    }

    public void ResetSelection()
    {
        updating = true;
        try { options.SelectedIndex = 0; }
        finally { updating = false; }
    }
}

internal sealed partial class PanelWindow
{
    readonly ModSourceFilter grantSources = new ModSourceFilter(), librarySources = new ModSourceFilter();

    void RefreshModSourceFilters()
    {
        librarySources.ResetChoices(modCatalog.Entries);
        grantSources.ResetChoices(modCatalog.Entries);
        if (globalSearchOpen) RenderGlobalSearch();
    }

    string CatalogEmptyMessage(bool grant)
    {
        var sources = grant ? grantSources : librarySources;
        bool hasMods = modCatalog.Entries.Any();
        bool filterApplies = grant ? grantObjectKind.SelectedIndex <= 1 : kinds.SelectedIndex == 1 || kinds.SelectedIndex == 3;
        return filterApplies && sources.OnlyMods && !hasMods ? ModSourceFilter.NoMods : "没有符合当前筛选条件的条目。";
    }
}
