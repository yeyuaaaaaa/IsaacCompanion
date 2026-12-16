using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class RoomJournal
{
    internal sealed class Note
    {
        public readonly RoomSnapshot Location;
        public string Text;
        public Note(RoomSnapshot location) { Location = location; Text = "稍后回来"; }
        public override string ToString() { return RoomName(Location.RoomType) + " #" + Location.RoomIndex + " · " + Text; }

        static string RoomName(int roomType)
        {
            switch (roomType)
            {
                case 2: return "商店";
                case 4: return "宝箱房";
                case 5: return "首领房";
                case 7: return "隐藏房";
                case 8: return "超级隐藏房";
                case 12: return "图书馆";
                case 14: return "恶魔房";
                case 15: return "天使房";
                case 24: return "星象房";
                case 29: return "究极隐藏房";
                default: return "房间";
            }
        }
    }

    readonly Dictionary<string, Note> notes = new Dictionary<string, Note>();
    readonly Dictionary<string, HashSet<int>> seen = new Dictionary<string, HashSet<int>>();

    public void Clear() { notes.Clear(); seen.Clear(); }
    public void ClearReminders() { seen.Clear(); }
    public Note Find(RoomSnapshot room)
    {
        Note note;
        return room != null && room.HasLocation && notes.TryGetValue(room.RoomKey, out note) ? note : null;
    }
    public Note Toggle(RoomSnapshot room)
    {
        if (room == null || !room.HasLocation) return null;
        if (notes.Remove(room.RoomKey)) return null;
        var note = new Note(room);
        notes.Add(room.RoomKey, note);
        return note;
    }
    public void Remove(Note note) { notes.Remove(note.Location.RoomKey); }
    public IEnumerable<Note> OnFloor(RoomSnapshot room)
    {
        return room == null || !room.HasLocation ? Enumerable.Empty<Note>() : notes.Values.Where(note => note.Location.FloorKey == room.FloorKey)
            .OrderBy(note => note.Location.RoomIndex);
    }
    public int[] NewMissing(RoomSnapshot room, SaveState save, Catalog catalog)
    {
        if (room == null || !room.HasLocation || save == null) return new int[0];
        HashSet<int> items;
        if (!seen.TryGetValue(room.RoomKey, out items)) seen.Add(room.RoomKey, items = new HashSet<int>());
        return room.Ids.Distinct().Where(id => save.Collected(id) == false && catalog.Items.Any(item => item.Id == id) && items.Add(id)).ToArray();
    }
}

internal static class RouteReminder
{
    public static string For(int route, RunState run, RoomSnapshot room)
    {
        if (run == null || run.Players != 1 || run.Challenge != 0 || route < 0) return null;
        if (route == 5) return run.IsGreed ? (run.Difficulty == 3 ? "当前是贪婪+，可补困难贪婪标记。" : "当前是贪婪模式，可补普通贪婪标记。") : "下局从菜单选择贪婪或贪婪+。";
        if (run.IsGreed) return "当前是贪婪模式，所追踪路线需开主线局。";
        if (route == 3)
        {
            int stage = RunFloorProgress.EffectiveStage(run);
            int stageType = room == null ? run.StageType : room.StageType;
            bool alternate = stageType == 4 || stageType == 5;
            if (stage <= 2 && !alternate) return "下水道入口需 1 把钥匙" + Have(room == null ? (int?)null : room.Keys, "把");
            if (alternate && stage <= 2)
                return room != null && room.Owned != null && room.Owned.Contains(626)
                    ? "已拿刀柄。接下来为矿洞入口留 2 枚炸弹" + Have(room.Bombs, "枚")
                    : "下水道留意镜像房，进矿洞前留 2 枚炸弹" + Have(room == null ? (int?)null : room.Bombs, "枚");
            if (stage <= 4 && !alternate) return "进矿洞的门需 2 枚炸弹" + Have(room == null ? (int?)null : room.Bombs, "枚");
            if (stage <= 4) return "矿洞留意开关、矿车和刀尖。开陵墓门前预留血量。";
            if (alternate && stage <= 6)
                return room == null || room.Owned == null ? "准备刀柄和刀尖，留意妈腿战后的血肉之门。" :
                    room.Owned.Contains(626) && room.Owned.Contains(627) ? "刀柄和刀尖已齐，妈腿战后留意血肉之门。" : "检查刀柄和刀尖是否齐全，血肉之门需要完整的刀。";
            if (stage <= 6) return "母亲路线需要走替代层，检查是否已取得两块刀片。";
            return "如果已进入尸宫，继续推进到母亲。";
        }
        if (route == 4)
        {
            if (run.Stage == 13) return "已到家。需要里角色时，先用钥匙开壁橱。";
            if (room != null && (room.Phase == 2 || (room.Owned != null && room.Owned.Contains(668)))) return "已开始返程。需要里角色时，记得取碎裂的钥匙。";
            if (room != null && room.Phase == 1) return "找到爸爸的便条，开始返程。";
            if (RunFloorProgress.EffectiveStage(run) < 6) return "想解锁里角色，可先在首领房或宝箱房留一个饰品。";
            return "炸X头骨留愚者，妈腿拿全家福／底片后传回起点开光门。";
        }
        if (run.Stage <= 6 && run.Seconds < 1200) return "车轮战常规门槛剩 " + RunState.Clock(1200 - run.Seconds);
        if (run.Stage <= 8 && run.Seconds < 1800) return "死寂常规门槛剩 " + RunState.Clock(1800 - run.Seconds);
        if (route == 2) return run.Stage >= 12 ? "当前已到后段，继续寻找百变怪。" : run.Stage == 9 ? "打完死寂，按追踪目标选择后续出口。" : "已过死寂常规时限，留意特殊开门手段或其他虚空入口。";
        return route == 0 ? "妈心后进光柱去大教堂，携全家福进宝箱层。" : "妈心后跳坑进阴间，携底片进黑暗层。";
    }
    public static string ActionFor(int route, RunState run, RoomSnapshot room, CollectionRoute plan)
    {
        if (run.Players != 1 || run.Challenge != 0) return "当前模式下请按本局规则推进，单人主线局可继续这条路线。";
        if (run.IsGreed || route == 5) return For(route, run, room);
        if (route >= 3) return For(route, run, room);
        bool rush = !plan.Known || plan.Missing.Contains(3);
        bool hush = plan.Target=="delirium" || !plan.Known || plan.Missing.Contains(8);
        if (run.Stage <= 6 && rush && run.Seconds < 1200)
            return "正常发育，争取 20 分钟内打倒妈腿并进入车轮战" + (route == 0 ? "，走宝箱线时拿【全家福】。" : route == 1 ? "，走黑暗层线时拿【底片】。" : "。");
        if (run.Stage <= 8 && hush && run.Seconds < 1800)
            return "争取 30 分钟内打倒妈心，进入蓝子宫挑战死寂" + (route == 2 ? plan.Target=="hush"?"，首杀死寂解锁虚空。":"，随后进虚空。" : "。");
        if (route == 2) return For(route, run, room);
        if (run.Stage <= 6)
            return "推进至妈腿，准备" + (route == 0 ? "【全家福】，妈心后进光柱去大教堂。" : "【底片】，妈心后跳坑进阴间。");
        if (run.Stage <= 8) return route == 0 ? "妈心后进光柱去大教堂，携全家福进宝箱层。" : "妈心后跳坑进阴间，携底片进黑暗层。";
        if (run.Stage == 9) return "打完死寂后选择" + (route == 0 ? "光柱前往大教堂，携全家福进宝箱层。" : "坑道前往阴间，携底片进黑暗层。");
        if (run.Stage == 10)
            return "击败本层首领，带" + (route == 0 ? "【全家福】进宝箱层。" : "【底片】进黑暗层。");
        if (run.Stage == 11)
            return "推进本层首领，补超级撒但标记时留意金门的开门条件。";
        return "继续挑战当前层首领，并在结算时查看新增标记。";
    }

    static string Have(int? count, string unit) { return count.HasValue ? "，当前有 " + count + " " + unit + "。" : "。"; }
}

internal static class ItemInteractions
{
    sealed class Pair
    {
        public readonly int A, B;
        public readonly string Hint;
        public Pair(int a, int b, string hint) { A = a; B = b; Hint = hint; }
    }
    static readonly Pair[] Pairs = {
        new Pair(3, 118, "追踪可作用于硫磺火光束。"),
        new Pair(118, 182, "圣心提供伤害和追踪，可作用于硫磺火光束。"),
        new Pair(52, 223, "爆炸免疫可保护你免受自己发出的炸弹伤害。"),
        new Pair(52, 375, "爆炸免疫可保护你免受自己发出的炸弹伤害。"),
        new Pair(149, 223, "爆炸免疫可保护你免受吐根酊的自伤。"),
        new Pair(149, 375, "爆炸免疫可保护你免受吐根酊的自伤。"),
        new Pair(168, 223, "爆炸免疫可保护你免受火箭的爆炸。"),
        new Pair(168, 375, "爆炸免疫可保护你免受火箭的爆炸。"),
        new Pair(304, 330, "天秤座会重新分配豆奶带来的属性变化。"),
    };
    public static string For(Entry item, int[] owned, Catalog catalog, bool active)
    {
        if (owned == null) return "等待桥接读取已持有的道具。";
        var hints = new List<string>();
        foreach (var pair in Pairs)
        {
            int other = item.Id == pair.A ? pair.B : item.Id == pair.B ? pair.A : 0;
            if (other > 0 && owned.Contains(other)) hints.Add(Name(catalog, other) + " · " + pair.Hint);
        }
        if (active)
        {
            if (owned.Contains(534)) hints.Add("书包 · 可以保留第二件主动道具，注意目前主动栏是否已满。");
            if (owned.Contains(356)) hints.Add("车载电池 · 许多主动道具会触发额外效果，具体看道具。");
            if (owned.Contains(647)) hints.Add("4.5伏特 · 主动道具通过对敌人造成伤害充能。");
            if (owned.Contains(584) && item.Id != 584) hints.Add("美德之书 · 配合主动道具可能生成对应的魂火。");
        }
        return hints.Count == 0 ? "暂无与已持有道具对应的联动提示。" : String.Join("\r\n", hints);
    }
    static string Name(Catalog catalog, int id)
    {
        var entry = catalog.Items.Find(item => item.Id == id);
        return entry == null ? "#" + id : entry.Display;
    }
}
