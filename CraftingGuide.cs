using System;
using System.Collections.Generic;
using System.Linq;

internal static class CraftingGuide
{
    static readonly string[][] Rows = V2Catalog.Rows("crafting.tsv").Where(row => row[0] != "#" && !row[0].StartsWith("#", StringComparison.Ordinal)).ToArray();
    static readonly Dictionary<int, string[]> Components = Rows.Where(row => row[0] == "C").ToDictionary(row => V2Catalog.Number(row[1]));
    public static int FixedResult(params int[] components)
    {
        if (components.Length != 8) return -1;
        string key = String.Join(",", components.OrderBy(id => id));
        var row = Rows.FirstOrDefault(fields => fields[0] == "R" && fields[1] == key);
        return row == null ? -1 : V2Catalog.Number(row[2]);
    }

    public static string Text(Catalog catalog)
    {
        var recipes = Rows.Where(row => row[0] == "R").Select(row => {
            var item = catalog.Items.Find(entry => entry.Id == V2Catalog.Number(row[2]));
            string ingredients = String.Join(" + ", row[1].Split(',').GroupBy(V2Catalog.Number)
                .Select(group => group.Count() + " × " + Components[group.Key][3]));
            return ingredients + "  →  " + (item == null ? "道具 #" + row[2] : item.Display);
        });
        var weights = Components.Values.OrderBy(row => V2Catalog.Number(row[2])).ThenBy(row => V2Catalog.Number(row[1]))
            .Select(row => row[2] + " 分  ·  " + row[3] + (row[4].Length == 0 ? "" : "  ·  " + row[4]));
        return "固定配方 · 8 槽材料，顺序不限\r\n未解锁的道具可能由随机道具替代。其他配方取决于本局种子。\r\n\r\n"
            + String.Join("\r\n", recipes) + "\r\n\r\n材料权重\r\n" + String.Join("\r\n", weights);
    }
}

internal sealed partial class PanelWindow
{
    void ShowCraftingDialog()
    {
        var state = LiveGuide;
        if (!IsTaintedCain || state == null || state.Pickups.Length == 0)
        {
            ShowReferenceDialog("里该隐 · 合成袋速查", CraftingGuide.Text(catalog));
            return;
        }
        ShowRoomRecipes(state);
    }
}
