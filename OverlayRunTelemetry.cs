using System;
using System.Collections.Generic;
internal sealed class OverlayRunTelemetry
{
    public int Curses=-1, PlanetChance=-1, Skipped=-1, PassiveCount=-1, PassiveCapacity=-1;
    public bool SkipPartial;
    public bool? DevilVisited, DevilSpawned, Shopkeeper, Telescope;
    static int Number(IDictionary<string,string> f,string key,int max)
    {int n;return Int32.TryParse(BridgeFields.Get(f,key),out n)&&n>=0&&n<=max?n:-1;}
    static bool? Flag(IDictionary<string,string> f,string key)
    {string v=BridgeFields.Get(f,key);return v=="1"?true:v=="0"?(bool?)false:null;}
    public static OverlayRunTelemetry Read(IDictionary<string,string> f)
    {
        int cap=Number(f,"passiveCapacity",12);
        return new OverlayRunTelemetry{Curses=Number(f,"curses",255),PlanetChance=Number(f,"planetChance",10000),Skipped=Number(f,"planetSkipped",999),
            SkipPartial=BridgeFields.Get(f,"skipPartial")!="0",PassiveCount=Number(f,"passiveCount",999),PassiveCapacity=cap==8||cap==12?cap:-1,
            DevilVisited=Flag(f,"devilVisited"),DevilSpawned=Flag(f,"devilSpawned"),Shopkeeper=Flag(f,"shopkeeper"),Telescope=Flag(f,"telescope")};
    }
}
