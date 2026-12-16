using System;
using System.Collections.Generic;
using System.Linq;

internal static class SynergyScanner
{
    internal sealed class Rule
    {
        public readonly int A, B;
        public readonly bool Risk;
        public readonly string Note;
        public Rule(int a, int b, bool risk, string note) { A = a; B = b; Risk = risk; Note = note; }
        public int Other(int id) { return id == A ? B : A; }
    }
    static readonly Rule[] Rules = {
        new Rule(118, 395, false, "蓄力射出硫磺激光环"), new Rule(118, 313, false, "护盾给蓄力留出容错"),
        new Rule(118, 182, false, "高伤害追踪激光"), new Rule(52, 223, false, "爆弹免伤并可治疗红心"),
        new Rule(52, 375, false, "免疫自己炸弹的爆炸伤害"), new Rule(149, 223, false, "爆炸免伤提高容错"),
        new Rule(149, 114, true, "刀与吐根会改写弹道，贴脸前试射"), new Rule(149, 118, true, "蓄力和爆炸交互改变手感，先试射"),
        new Rule(149, 224, true, "分裂弹可能在近身范围爆炸"), new Rule(330, 118, true, "频率和单次伤害改变，留意清房速度"),
        new Rule(330, 169, true, "连射与伤害倍率变化，强弱取决于当前构筑"), new Rule(330, 395, true, "快速小光环改变射程与蓄力节奏")
    };
    static readonly string[] Forms = { "猫套", "苍蝇套", "妈套", "书套", "天使套", "恶魔套" };
    static readonly Dictionary<int, int> Tags = V2Catalog.Rows("form_tags.tsv").Where(r => r.Length >= 2 && V2Catalog.Number(r[0]) > 0)
        .GroupBy(r => V2Catalog.Number(r[0])).ToDictionary(g => g.Key, g => g.First().Skip(1).Select(V2Catalog.Number).Where(n => n >= 0).Aggregate(0, (a, b) => a | b));
    public static Rule[] Scan(int item, int[] owned)
    { return Rules.Where(r => (r.A == item || r.B == item) && owned.Contains(r.Other(item))).OrderByDescending(r => r.Risk).ToArray(); }
    public static int Score(int item, int[] owned) { return Scan(item, owned).Sum(r => r.Risk ? -5 : 6); }
    public static int FormValue(int item, AdvancedRoom room)
    {
        int mask;
        return room != null && Tags.TryGetValue(item, out mask)
            ? Enumerable.Range(0, Forms.Length).Count(i => room.Forms[i] == 2 && (mask & (1 << i)) != 0) * 4 : 0;
    }
    public static string Sprint(int item, GuideTelemetry state, AdvancedRoom room)
    {
        int mask;
        if (room == null || !state.KnowsOwned || state.Owned.Contains(item) || !Tags.TryGetValue(item, out mask)) return "";
        var hits = Enumerable.Range(0, Forms.Length).Where(i => room.Forms[i] == 2 && (mask & (1 << i)) != 0).Select(i => Forms[i]);
        string names = String.Join("、", hits);
        return names.Length == 0 ? "" : (room.ExactForms ? "差 1 成套 · " : "预计差 1 成套 · ") + names;
    }
}
