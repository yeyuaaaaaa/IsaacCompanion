using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class SecretRoomHelper : Control
{
    public sealed class Node
    {
        public int Index, Type, Shape, Walls, Doors;
        public static Node Parse(string value)
        {
            var tokens = value.Split(':');
            if (tokens.Length != 4 && tokens.Length != 5) return null;
            int[] n = new int[tokens.Length];
            for (int i = 0; i < n.Length; i++) if (!Int32.TryParse(tokens[i], out n[i]) || n[i] < 0) return null;
            if (n[0] >= 169 || n[1] > 60 || n[2] < 1 || n[2] > 12 || n[3] > 255 || (n.Length == 5 && n[4] > 255)) return null;
            return new Node { Index = n[0], Type = n[1], Shape = n[2], Walls = n[3], Doors = n.Length == 5 ? n[4] : 0 };
        }
    }

    static readonly int[] Offsets = { -1, -13, 1, 13 };
    static readonly int[][] Shapes = { null, new[] { 0 }, new[] { 0 }, new[] { 0 }, new[] { 0, 13 }, new[] { 0, 13 },
        new[] { 0, 1 }, new[] { 0, 1 }, new[] { 0, 1, 13, 14 }, new[] { 1, 13, 14 }, new[] { 0, 13, 14 }, new[] { 0, 1, 14 }, new[] { 0, 1, 13 } };

    static int Neighbor(int cell, int direction)
    {
        if (cell < 0 || cell >= 169 || direction == 0 && cell % 13 == 0 || direction == 2 && cell % 13 == 12) return -1;
        int result = cell + Offsets[direction];
        return result >= 0 && result < 169 ? result : -1;
    }

    static IEnumerable<int> Cells(Node n)
    {
        return Shapes[n.Shape].Where(offset => n.Index + offset < 169 && (offset % 13 == 0 || n.Index % 13 < 12)).Select(offset => n.Index + offset);
    }

    public static int[] Rank(Node[] map, bool super)
    {
        var occupied = new HashSet<int>(map.SelectMany(Cells));
        var boss = map.Where(n => n.Type == 5).ToArray();
        var votes = new Dictionary<int, int>();
        foreach (var n in map.Where(n => n.Shape <= 3 && n.Type != 5 && n.Type != 7 && n.Type != 8 && n.Type != 14 && n.Type != 29))
            for (int d = 0; d < 4; d++)
            {
                int cell = Neighbor(n.Index, d);
                if (cell < 0 || occupied.Contains(cell) || (n.Walls & (1 << d)) == 0 || (n.Doors & (1 << d)) != 0) continue;
                int total;
                votes.TryGetValue(cell, out total);
                votes[cell] = total + 1;
            }
        return votes.Where(v => super ? v.Value == 1 && boss.Length > 0 && Enumerable.Range(0, 4).Count(d => occupied.Contains(Neighbor(v.Key, d))) == 1 : v.Value >= 2)
            .OrderByDescending(v => v.Value).ThenBy(v => super ? boss.Min(n => Math.Abs(n.Index / 13 - v.Key / 13) + Math.Abs(n.Index % 13 - v.Key % 13)) : 0)
            .ThenBy(v => v.Key).Select(v => v.Key).ToArray();
    }

    public static int[] RedCandidates(Node[] map)
    {
        if(map==null)return new int[0];
        var occupied=new HashSet<int>(map.SelectMany(Cells));
        var scores=new Dictionary<int,int>();
        foreach(var room in map.Where(n=>n.Shape<=3 && n.Type!=29 && n.Type!=14))
            for(int d=0;d<4;d++)
            {
                int cell=Neighbor(room.Index,d);
                if(cell<0||occupied.Contains(cell)||(room.Walls&(1<<d))==0||(room.Doors&(1<<d))!=0)continue;
                scores[cell]=Enumerable.Range(0,4).Count(side=>occupied.Contains(Neighbor(cell,side)));
            }
        // This ranks explored-wall opportunities; hidden topology and special-room rolls remain unknown.
        return scores.OrderByDescending(p=>p.Value).ThenBy(p=>p.Key).Take(8).Select(p=>p.Key).ToArray();
    }

    public static string RedDirections(GuideTelemetry state)
    {
        if (!state.Active.Contains(580) && !state.Owned.Contains(580) && !state.Cards.Contains(78)) return "";
        var room = state.Map.FirstOrDefault(n => n.Index == state.Index && n.Shape <= 3);
        if (room == null) return "红钥匙方向待确认";
        var occupied = new HashSet<int>(state.Map.SelectMany(Cells));
        var names = new[] { "左", "上", "右", "下" };
        string[] directions = Enumerable.Range(0, 4).Where(d => Neighbor(room.Index, d) >= 0 && !occupied.Contains(Neighbor(room.Index, d))
            && (room.Walls & (1 << d)) != 0 && (room.Doors & (1 << d)) == 0).Select(d => names[d]).ToArray();
        if (directions.Length == 0) return "本房暂无红门候选";
        var special = new HashSet<int>(state.Map.Where(n => n.Type == 2 || n.Type == 4 || n.Type == 7 || n.Type == 8 || n.Type == 24).SelectMany(Cells));
        var preferred = Enumerable.Range(0, 4).Where(d => directions.Contains(names[d]) && Enumerable.Range(0, 4).Any(turn => {
            int intermediate = Neighbor(room.Index, d), target = Neighbor(intermediate, turn);
            return target >= 0 && !occupied.Contains(target) && Enumerable.Range(0, 4).Any(edge => special.Contains(Neighbor(target, edge)));
        })).Select(d => names[d]).ToArray();
        return "红门候选：" + String.Join(" / ", directions) + (preferred.Length == 0 ? "" : " · 靠近特殊房，可优先探 " + String.Join(" / ", preferred))
            + "（究极隐藏房位置待确认）";
    }

    GuideTelemetry state;
    string signature;
    public SecretRoomHelper()
    {
        BackColor = DungeonTheme.Night;
        Dock = DockStyle.Fill;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        AccessibleName = "楼层地图：已探索房间与隐藏房候选";
    }
    public void Bind(GuideTelemetry value)
    {
        string next = value == null ? "" : value.Index + "/" + String.Join(",", value.Map.Select(n => n.Index + ":" + n.Type + ":" + n.Shape + ":" + n.Walls + ":" + n.Doors));
        state = value;
        if (signature != next) { signature = next; Invalidate(); }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (state == null || state.Map.Length == 0) return;
        int size = Math.Max(1, Math.Min(Width, Height) / 13);
        int left = (Width - size * 13) / 2, top = (Height - size * 13) / 2;
        Action<int, Color> draw = (cell, color) => {
            using (var brush = new SolidBrush(color)) e.Graphics.FillRectangle(brush, left + cell % 13 * size, top + cell / 13 * size, Math.Max(1, size - 1), Math.Max(1, size - 1));
        };
        foreach (var n in state.Map) foreach (int cell in Cells(n)) draw(cell, n.Type == 5 ? DungeonTheme.WarningText : DungeonTheme.Edge);
        foreach (int cell in Rank(state.Map, false)) draw(cell, DungeonTheme.Important);
        foreach (int cell in Rank(state.Map, true).Take(3)) draw(cell, Color.MediumPurple);
        using(var red=new SolidBrush(DungeonTheme.WarningText))
            foreach(int cell in RedCandidates(state.Map)) e.Graphics.FillRectangle(red,left+cell%13*size,top+cell/13*size,Math.Max(2,size/3),Math.Max(2,size/3));
        if (state.Index >= 0) draw(state.Index, DungeonTheme.Paper);
    }
}
