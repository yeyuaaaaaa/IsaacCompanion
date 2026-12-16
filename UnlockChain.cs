using System;
using System.Collections.Generic;
using System.Linq;

internal static class UnlockChain
{
    static bool Is(Catalog catalog,Entry goal,string key)
    {var gate=RouteUnlocks.Definition(key,catalog);return gate!=null&&gate.Id>0&&goal.Id==gate.Id;}
    static int[] Ids(Catalog catalog,params string[] keys)
    {return keys.Select(k=>RouteUnlocks.Definition(k,catalog)).Where(g=>g!=null&&g.Achievement!=null).Select(g=>g.Id).ToArray();}
    static IEnumerable<int[]> Prerequisites(Catalog catalog,Entry goal)
    {
        string target=RouteUnlocks.Target(goal,catalog);
        var lost=catalog.Characters.Definition(10);
        if(lost!=null&&goal.Id==lost.Id)
        {var posters=catalog.Achievements.Where(e=>e.Name=="Missing Poster").ToArray();if(posters.Length==1)yield return new[]{posters[0].Id};}
        if(Is(catalog,goal,"strange_door")||target=="mother")yield return Ids(catalog,"secret_exit");
        if(Is(catalog,goal,"secret_exit")||target=="hush")yield return Ids(catalog,"blue_womb");
        if(target=="delirium")yield return Ids(catalog,"void");
        if(target=="mega_satan"){yield return Ids(catalog,"angels");yield return Ids(catalog,"polaroid","negative");}
        if(Is(catalog,goal,"angels"))yield return Ids(catalog,"polaroid","negative");
        else if(target=="blue_baby"&&goal.Name!="The Left Hand")yield return Ids(catalog,"polaroid");
        if(target=="lamb")yield return Ids(catalog,"negative");
        if(target=="isaac"||target=="satan"||target=="blue_baby"||target=="lamb")yield return Ids(catalog,"it_lives");
        if(target=="beast"||target=="tainted")
        {yield return Ids(catalog,"strange_door");yield return Ids(catalog,"polaroid","negative");}
        if(target=="greedier")yield return Ids(catalog,"greedier");
        if(target!="mom"&&target!="greed"&&target!="greedier"&&(target.Length>0||goal==catalog.Milestones.BlueBaby))yield return Ids(catalog,"womb");
        int index=catalog.Characters.Index(goal.Character);var character=catalog.Characters.Definition(index);
        if(character!=null&&character.Id!=goal.Id)yield return new[]{character.Id};
    }

    public static string Describe(Catalog catalog, Entry goal, SaveState save)
    {
        if (goal == null) return "暂无已核实的解锁条件。";
        var rows = new List<string>();
        var visited = new HashSet<int>();
        string first = null;
        Append(catalog, goal, save, visited, rows, ref first);
        string start = first == null ? "" : (save == null ? "从这一步查起  ·  " : "常规路线下一项  ·  ") + first + "\r\n\r\n";
        return start + String.Join("\r\n\r\n", rows);
    }

    static void Append(Catalog catalog, Entry goal, SaveState save, HashSet<int> visited, List<string> rows, ref string first)
    {
        if (!visited.Add(goal.Id)) return;
        bool? unlocked = save == null ? null : save.Unlocked(goal.Id);
        if (unlocked != true)
        {
            foreach (int[] group in Prerequisites(catalog,goal))
            {
                if (group.Length == 1)
                {
                    Entry step;
                    if (catalog.ByAchievement.TryGetValue(group[0], out step)) Append(catalog, step, save, visited, rows, ref first);
                }
                else
                {
                    var choices = group.Where(catalog.ByAchievement.ContainsKey).Select(id => catalog.ByAchievement[id]).ToArray();
                    if (choices.Length == 0) continue;
                    bool done = save != null && choices.Any(step => save.Unlocked(step.Id) == true);
                    string names = String.Join(" 或 ", choices.Select(x => x.Display));
                    rows.Add((done ? "已满足 · " : "任选其一 · ") + names + "\r\n" + String.Join("\r\n", choices.Select(x => x.Display + " · " + x.Rule)));
                    if (!done && first == null) first = names;
                }
            }
        }
        if (first == null && unlocked != true) first = goal.Display + " · " + goal.Rule;
        rows.Add((unlocked == true ? "已解锁" : unlocked == false ? "待完成" : "状态待确认") + "  ·  " + goal.Display + "\r\n" + goal.Rule);
    }
}
