using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

internal static class TaintedAssistant
{
    public sealed class Recipe
    {
        public Entry Item;
        public int[] Materials;
        public int Quality;
        public bool Fixed;
        public override string ToString() { return (Quality < 0 ? "" : "Q" + Quality + " · ") + Item.Display + (Fixed ? "（固定）" : "（推演）"); }
    }
    static readonly string[][] Rows = V2Catalog.Rows("crafting_pools.tsv").ToArray();
    static readonly Dictionary<string, int> Fixed = Rows.Where(r => r[0] == "R").ToDictionary(r => r[1], r => V2Catalog.Number(r[2]));
    static readonly int[] Weights = { 0,1,4,5,5,5,5,1,1,3,5,8,2,7,5,2,7,10,2,4,8,2,2,4,4,2,7,7,7,0 };
    // Component-indexed xorshift parameters used by the run-seeded Bag of Crafting.
    static readonly int[,] Shifts = { {1,5,16},{1,5,19},{1,9,29},{1,11,6},{1,11,16},{1,19,3},{1,21,20},{1,27,27},{2,5,15},{2,5,21},
        {2,7,7},{2,7,9},{2,7,25},{2,9,15},{2,15,17},{2,15,25},{2,21,9},{3,1,14},{3,3,26},{3,3,28},
        {3,3,29},{3,5,20},{3,5,22},{3,5,25},{3,7,29},{3,13,7},{3,23,25},{3,25,24},{3,27,11},{4,3,17} };
    sealed class PoolEntry { public int Id, Quality; public float Weight; }
    static readonly ILookup<int, PoolEntry> Pools = Rows.Where(r => r[0] == "P").ToLookup(r => V2Catalog.Number(r[1]),
        r => new PoolEntry { Id = V2Catalog.Number(r[2]), Quality = V2Catalog.Number(r[3]), Weight = Single.Parse(r[4], CultureInfo.InvariantCulture) });
    static readonly Dictionary<int, string> Names = V2Catalog.Rows("crafting.tsv").Where(r => r[0] == "C").ToDictionary(r => V2Catalog.Number(r[1]), r => r[3]);
    static readonly Dictionary<int, int[][]> Materials = new Dictionary<int, int[][]> {
        {10, new[] { null, new[]{1},new[]{1},new[]{2},new[]{4},new[]{1,1},new[]{3},new[]{5},new[]{2},new[]{1},new[]{1,2},new[]{6},new[]{7} }},
        {20, new[] { null, new[]{8},new[]{9},new[]{10},new[]{8,8},new[]{11},new[]{9},new[]{26} }},
        {30, new[] { null, new[]{12},new[]{13},new[]{12,12},new[]{14} }},
        {40, new[] { null, new[]{15},new[]{15,15},null,new[]{16},null,null,new[]{17} }},
        {90, new[] { null, new[]{19},new[]{18},new[]{20},new[]{28} }}
    };
    static IEnumerable<int> Components(int[] pair)
    {
        int type = pair[0], id = pair[1];
        int[][] list;
        if (Materials.TryGetValue(type, out list)) return id >= 0 && id < list.Length && list[id] != null ? list[id] : new int[0];
        if (type == 42 && id >= 0 && id <= 1) return new[] { 29 };
        if (type == 70 && id > 0) return new[] { (id & 2047) == 14 ? 27 : 22 };
        if (type == 300 && id > 0) return new[] { id == 49 ? 24 : id == 78 ? 25 : (id >= 32 && id <= 41 || id == 55 || id >= 81 && id <= 97) ? 23 : 21 };
        return new int[0];
    }
    static uint Step(uint seed, int row)
    {
        seed ^= seed >> Shifts[row, 0];
        seed ^= seed << Shifts[row, 1];
        return seed ^ (seed >> Shifts[row, 2]);
    }
    internal static int Roll(int[] recipe, uint seed, Func<int, bool> unlocked)
    {
        return Roll(recipe, seed, unlocked, null);
    }
    static int Roll(int[] recipe, uint seed, Func<int, bool> unlocked, ILookup<int, CraftingPoolCalibration.Addition> additions)
    {
        var counts = new int[30];
        int totalQuality = 0;
        foreach (int i in recipe) { counts[i]++; totalQuality += Weights[i]; seed = Step(seed, i); }
        var weights = new[] { 1, 2, 2, counts[3]*10, counts[4]*10, counts[6]*5, 0, counts[29]*10, counts[5]*10, counts[25]*10, 0, 0, counts[7]*10 };
        var distribution = new float[additions == null ? 733 : 10000];
        float sum = 0;
        foreach (int pool in Enumerable.Range(0, weights.Length).Concat(new[] { 26 }))
        {
            int multiplier = pool == 26 ? counts[1] + counts[8] + counts[12] + counts[15] == 0 ? counts[23]*10 : 0 : weights[pool];
            if (multiplier == 0) continue;
            int q = totalQuality - (pool >= 3 && pool <= 5 ? 5 : 0);
            int min = q > 34 ? 4 : q > 26 ? 3 : q > 18 ? 2 : q > 14 ? 1 : 0;
            int max = q > 22 ? 4 : q > 18 ? 3 : q > 8 ? 2 : 1;
            foreach (var item in Pools[pool])
            {
                if (item.Quality < min || item.Quality > max || item.Id <= 0 || item.Id >= distribution.Length) continue;
                float weight = item.Weight * multiplier;
                distribution[item.Id] += weight;
                sum += weight;
            }
            if (additions != null)
                foreach (var item in additions[pool])
                {
                    if (item.Quality < min || item.Quality > max) continue;
                    float weight = item.Weight * multiplier;
                    distribution[item.Id] += weight;
                    sum += weight;
                }
        }
        if (sum <= 0) return 0;
        for (int attempt = 0; attempt < 20; attempt++)
        {
            seed = Step(seed, 6);
            float target = (float)(seed * 2.3283061589829401E-10) * sum;
            for (int id = 1; id < distribution.Length; id++)
            {
                target -= distribution[id];
                if (target >= 0) continue;
                if (unlocked(id)) return id;
                break;
            }
        }
        return 25;
    }
    public static Recipe[] Recipes(GuideTelemetry state, Catalog catalog, SaveState save, Func<Entry, int> quality, bool seeded, out bool limited,
        Entry[] mods = null, CraftingPoolCalibration.Addition[] extra = null)
    {
        var items = catalog.Items.Concat(mods ?? new Entry[0]).ToDictionary(e => e.Id);
        var additions = extra == null || extra.Length == 0 ? null : extra.ToLookup(entry => entry.Pool);
        Func<int, bool> available = id => {
            Entry entry;
            if (!items.TryGetValue(id, out entry)) return false;
            if (entry.IsMod) return true;
            int gate = ItemLookup.AchievementFor(entry);
            return gate < 0 || gate == 0 && save == null || save != null && (gate == 0 || save.Unlocked(gate) == true);
        };
        var counts = state.Pickups.SelectMany(Components).GroupBy(id => id).OrderByDescending(g => Weights[g.Key]).ThenBy(g => g.Key).ToArray();
        var best = new Dictionary<int, Recipe>();
        foreach (var fixedRecipe in Fixed)
        {
            if (!available(fixedRecipe.Value)) continue;
            var material = fixedRecipe.Key.Split(',').Select(V2Catalog.Number).ToArray();
            if (material.GroupBy(id => id).All(group => counts.Any(have => have.Key == group.Key && have.Count() >= group.Count())))
                best[fixedRecipe.Value] = new Recipe { Item = items[fixedRecipe.Value], Materials = material, Fixed = true, Quality = quality(items[fixedRecipe.Value]) };
        }
        var buffer = new int[8];
        int seen = 0;
        int limit = additions == null ? 1400 : 350;
        Action<int, int> visit = null;
        visit = (index, size) => {
            if (seen >= limit) return;
            if (size == 8)
            {
                seen++;
                var material = buffer.OrderBy(id => id).ToArray();
                int resultId;
                bool fixedRecipe = Fixed.TryGetValue(String.Join(",", material), out resultId) && available(resultId);
                if (!fixedRecipe) resultId = Roll(material, state.Seed, available, additions);
                if (!available(resultId) || best.ContainsKey(resultId)) return;
                best[resultId] = new Recipe { Item = items[resultId], Materials = material, Fixed = fixedRecipe, Quality = quality(items[resultId]) };
                return;
            }
            if (index >= counts.Length) return;
            int max = Math.Min(8 - size, counts[index].Count());
            for (int i = 0; i < max; i++) buffer[size + i] = counts[index].Key;
            for (int use = max; use >= 0; use--) visit(index + 1, size + use);
        };
        if (seeded && state.Seed != 0 && save != null && counts.Sum(g => g.Count()) >= 8) visit(0, 0);
        limited = seen >= limit;
        return best.Values.OrderByDescending(r => r.Quality).ThenByDescending(r => r.Fixed).ThenBy(r => r.Item.Id).Take(30).ToArray();
    }
    public static string Ingredients(Recipe recipe)
    { return String.Join("\r\n", recipe.Materials.GroupBy(i => i).Select(g => "◆ " + g.Count() + " × " + Names[g.Key])); }

    public static Entry Weakest(int[] owned, Entry incoming, Catalog catalog, Func<Entry, int> quality, AdvancedRoom room)
    {
        return Weakest(owned, incoming, catalog.Items, quality, room);
    }
    public static Entry Weakest(int[] owned, Entry incoming, IEnumerable<Entry> items, Func<Entry, int> quality, AdvancedRoom room)
    {
        var distinct = new HashSet<int>(owned);
        var passives = items.Where(e => distinct.Contains(e.Id) && SlotItem(e)).ToArray();
        if (owned.Count(id => passives.Any(e => e.Id == id)) < (owned.Contains(619) ? 12 : 8) || !SlotItem(incoming)) return null;
        var weakest = passives.OrderBy(e => Score(e, owned, quality, room)).ThenBy(e => e.Id).First();
        var remaining = owned.ToList();
        remaining.Remove(weakest.Id);
        remaining.Add(incoming.Id);
        return Score(incoming, remaining.ToArray(), quality, room) > Score(weakest, owned, quality, room) ? weakest : null;
    }
    static bool SlotItem(Entry item) { return item.ItemType != 3 && Array.IndexOf(new[] { 238, 239, 327, 328, 550, 551, 552, 619, 626, 627, 633, 668 }, item.Id) < 0; }
    static int Score(Entry item, int[] owned, Func<Entry, int> quality, AdvancedRoom room)
    { return Math.Max(0, quality(item)) * 5 + SynergyScanner.Score(item.Id, owned) + SynergyScanner.FormValue(item.Id, room); }
}

internal sealed partial class PanelWindow
{
    void ShowRoomRecipes(GuideTelemetry initial)
    {
        using (var form = new DungeonForm { Text = "里该隐 · 本房合成表", ClientSize = new Size(642, 440),
            StartPosition = FormStartPosition.CenterParent, BackColor = DungeonTheme.Night, Padding = new Padding(12) })
        using (var timer = new Timer { Interval = 500 })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            var hint = new Label { Dock = DockStyle.Fill, ForeColor = DungeonTheme.Important };
            var recipes = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, BackColor = DungeonTheme.Surface, ForeColor = DungeonTheme.Paper };
            var details = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = DungeonTheme.Surface,
                ForeColor = DungeonTheme.Paper, BorderStyle = BorderStyle.FixedSingle, Font = DungeonTheme.LabelType,
                AccessibleName = "配方需要的八格材料" };
            var reference = new DungeonButton { Dock = DockStyle.Fill };
            Style(reference, "固定配方与材料权重", Glyph.Book);
            reference.Click += delegate { ShowReferenceDialog("合成袋速查", CraftingGuide.Text(catalog)); };
            recipes.SelectedIndexChanged += delegate {
                var selected = recipes.SelectedItem as TaintedAssistant.Recipe;
                details.Clear();
                if (selected == null) return;
                details.AppendText(selected.Item.Display + " · 收集以下 8 格材料\r\n\r\n");
                int start = details.TextLength;
                details.AppendText(TaintedAssistant.Ingredients(selected));
                details.Select(start, details.TextLength - start);
                details.SelectionColor = DungeonTheme.Important;
                details.Select(details.TextLength, 0);
                details.SelectionColor = DungeonTheme.Paper;
                details.AppendText("\r\n\r\n" + (selected.Fixed ? "固定配方" : "种子推演 · 根据存档及可读取的 Mod 池估算")
                    + "\r\n计算以空袋为起点。复合掉落物可能同时提供两格材料。");
                details.Select(0, 0);
            };
            layout.Controls.Add(hint, 0, 0); layout.SetColumnSpan(hint, 2);
            layout.Controls.Add(recipes, 0, 1); layout.Controls.Add(details, 1, 1);
            layout.Controls.Add(reference, 0, 2); layout.SetColumnSpan(reference, 2);
            form.Controls.Add(layout);
            string signature = null;
            SaveState lastSave = null;
            bool busy = false;
            Func<GuideTelemetry, System.Threading.Tasks.Task> refresh = async state => {
                if (busy || form.IsDisposed) return;
                var currentSave = save;
                string next = state == null ? "none" : state.Index + "/" + state.Seed + "/" + String.Join(",", state.Pickups.Select(p => p[0] + ":" + p[1]).OrderBy(p => p));
                next += "/" + modCatalog.LiveEntries.Count();
                if (signature == next && ReferenceEquals(lastSave, currentSave)) return;
                signature = next; lastSave = currentSave;
                var previous = (recipes.SelectedItem as TaintedAssistant.Recipe);
                recipes.Items.Clear();
                if (state == null) { hint.Text = "等待里该隐单人局的本房材料。"; return; }
                var mods = modCatalog.LiveEntries.Where(item => item.ObjectKind == 0).ToArray();
                string gamePath = root;
                var qualities = catalog.Items.Concat(mods).ToDictionary(item => item.Id, sprites.Quality);
                bool seeded = run != null && !run.IsGreed && run.Challenge == 0 && currentSave != null && state.Seed != 0;
                busy = true;
                hint.Text = "正在计算本房材料组合…";
                try
                {
                    var result = await System.Threading.Tasks.Task.Run(() => {
                        bool limited;
                        var additions = seeded ? CraftingPoolCalibration.Load(gamePath, mods) : null;
                        bool canEstimate = seeded && (mods.Length == 0 || additions.Length > 0);
                        var entries = TaintedAssistant.Recipes(state, catalog, currentSave, e => qualities[e.Id], canEstimate, out limited, mods, additions);
                        return Tuple.Create(entries, limited);
                    });
                    if (form.IsDisposed) return;
                    recipes.Items.AddRange(result.Item1.Cast<object>().ToArray());
                    if (recipes.Items.Count > 0)
                    {
                        int selected = previous == null ? -1 : Array.FindIndex(result.Item1, x => x.Item.Id == previous.Item.Id);
                        recipes.SelectedIndex = Math.Max(0, selected);
                    }
                    hint.Text = result.Item1.Length == 0 ? "本房暂无可显示的 8 格组合。选择存档可启用种子推演。"
                        : "按道具品质排序 · " + (result.Item1.Any(r => !r.Fixed) ? "固定配方与种子推演" : "仅显示当前可确认的固定配方")
                        + (result.Item2 ? " · 材料较多，优先搜索高分组合" : "");
                }
                catch (InvalidOperationException) { if (!form.IsDisposed) hint.Text = "当前道具池无法推演，保留固定配方参考。"; }
                finally { busy = false; }
            };
            form.Shown += async delegate { timer.Start(); await refresh(initial); };
            timer.Tick += async delegate { await refresh(IsTaintedCain ? LiveGuide : null); };
            form.ShowDialog(this);
        }
    }
}
