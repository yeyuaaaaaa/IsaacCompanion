using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

internal sealed class GuideTelemetry
{
    public PracticeTelemetry Practice = new PracticeTelemetry();
    public OverlayRunTelemetry Extra = new OverlayRunTelemetry();
    public bool? RedHeartExposed {get{return Soul>0||Black>0||Red==0?(bool?)false:Practice.RedExposed;}}
    public int DealDoor, BossId;
    public int Type, Index, Dice, Sacrifice, Red, Soul, Black, Bones, Rotten, Shield, Damage, Delay, Speed, Luck;
    public uint Seed, RoomSeed;
    public bool? Clear;
    public bool Partial, KnowsOwned, LuckKnown;
    public int ShotSpeed = -1, SteamSales = -1;
    public int[] Slots = new int[0];
    public int[][] ShopStock = new int[0][];
    public int[] Owned, Active, Trinkets, Cards;
    public int[][] Pills, Pickups, Prices;
    public SecretRoomHelper.Node[] Map;

    public static GuideTelemetry Read(Dictionary<string, string> fields)
    {
        var practice = PracticeTelemetry.Read(fields);
        int type = Number(fields, "roomtype", 0, 60);
        if (type < 0) type = practice.RoomType;
        if (type < 0) return null;
        string clear = BridgeFields.Get(fields, "clear");
        string owned = BridgeFields.Get(fields, "owned");
        string topology = BridgeFields.Get(fields, "topology");
        int parsedLuck;
        bool luckKnown = Int32.TryParse(BridgeFields.Get(fields, "luck"), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out parsedLuck) && parsedLuck >= -1000000 && parsedLuck <= 1000000;
        uint seed, roomSeed;
        uint.TryParse(BridgeFields.Get(fields, "startseed"), NumberStyles.None, CultureInfo.InvariantCulture, out seed);
        uint.TryParse(BridgeFields.Get(fields, "roomseed"), NumberStyles.None, CultureInfo.InvariantCulture, out roomSeed);
        return new GuideTelemetry {
            Practice = practice, Extra = OverlayRunTelemetry.Read(fields),
            LuckKnown = luckKnown,
            ShotSpeed = Number(fields, "shotspeed", 0, 1000000), SteamSales = Number(fields,"steamSales",0,999),
            Slots = Vector(BridgeFields.Get(fields, "slots"), 32, 1, 1000).Distinct().ToArray(),
            ShopStock = Triples(BridgeFields.Get(fields, "shopstock")),
            Type = type, Index = Number(fields, "index", 0, 168), Dice = Number(fields, "dice", 1, 6) < 0 ? practice.Dice : Number(fields, "dice", 1, 6),
            Clear = clear == "1" ? true : clear == "0" ? (bool?)false : null,
            BossId = Number(fields, "bossid", 0, 999),
            DealDoor = Number(fields, "dealdoor", 14, 15),
            Sacrifice = Number(fields, "sacrifice", 0, 9999) < 0 ? practice.Sacrifice : Number(fields, "sacrifice", 0, 9999), Partial = BridgeFields.Get(fields, "sacpartial") == "1",
            Red = Number(fields, "red", 0, 999), Soul = Number(fields, "gsoul", 0, 999), Black = Number(fields, "blackcount", 0, 999),
            Bones = Number(fields, "bones", 0, 999), Rotten = Number(fields, "rotten", 0, 999), Shield = Number(fields, "shield", 0, 999),
            Damage = Number(fields, "dmg", 0, 1000000), Delay = Number(fields, "delay", 0, 1000000),
            Speed = Number(fields, "move", 0, 1000000), Luck = Number(fields, "luck", -1000000, 1000000), Seed = seed, RoomSeed = roomSeed,
            KnowsOwned = owned == "-" || owned.Length > 0 && owned != "?",
            Owned = Vector(owned, 255, 1, 9999), Active = Vector(BridgeFields.Get(fields, "active"), 4, 1, 65535),
            Trinkets = Vector(BridgeFields.Get(fields, "trinkets"), 2, 0, 65535),
            Cards = Vector(BridgeFields.Get(fields, "cards"), 4, 0, 65535),
            Pills = Pairs(fields, "pillslots", 4), Pickups = Pairs(fields, "pickups", 128), Prices = Pairs(fields, "prices", 40),
            Map = topology.Split(',').Take(169).Select(SecretRoomHelper.Node.Parse).Where(n => n != null).ToArray()
        };
    }

    static int[][] Triples(string text)
    {
        var values=new List<int[]>();
        foreach(string token in text.Split(',').Take(64))
        {
            string[] parts=token.Split(':');int a,b,c;
            if(parts.Length==3&&Int32.TryParse(parts[0],out a)&&Int32.TryParse(parts[1],out b)&&Int32.TryParse(parts[2],out c)
                &&a>=0&&a<=1000&&b>=0&&b<=65535&&c>=-1000&&c<=9999) values.Add(new[]{a,b,c});
        }
        return values.ToArray();
    }

    static int Number(IDictionary<string, string> fields, string key, int min, int max)
    {
        int value;
        return Int32.TryParse(BridgeFields.Get(fields, key), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value)
            && value >= min && value <= max ? value : -1;
    }

    static int[] Vector(string value, int limit, int min, int max)
    {
        return value.Split(',').Take(limit).Select(x => {
            int id;
            return Int32.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out id) ? id : -1;
        }).Where(x => x >= min && x <= max).ToArray();
    }

    static int[][] Pairs(IDictionary<string, string> fields, string key, int limit)
    {
        var pairs = new List<int[]>();
        foreach (var token in BridgeFields.Get(fields, key).Split(',').Take(limit))
        {
            var parts = token.Split(':');
            int first, second;
            if (parts.Length == 2 && Int32.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out first)
                && Int32.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out second)
                && first <= 65535 && second >= -1000 && second <= 65535) pairs.Add(new[] { first, second });
        }
        return pairs.ToArray();
    }
}
