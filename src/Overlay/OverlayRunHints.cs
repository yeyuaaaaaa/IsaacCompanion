using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
internal static class OverlayRunHints
{
    static string Hearts(int halves){return (halves/2m).ToString("0.#",CultureInfo.InvariantCulture);}
    public static int CharacterIndex(RunState run)
    {return run==null?-1:Array.FindIndex(Enumerable.Range(0,34).Select(CompletionMarks.CharacterKey).ToArray(),s=>s==run.Character);}
    public static bool TaintedMissing(SaveState save,RunState run)
    {int i=CharacterIndex(run);return save!=null&&i>=0&&i<17&&Catalog.Installed.Characters.State(save,i+17)==false;}
    public static string[] Critical(RunState run,GuideTelemetry g,SaveState save)
    {
        var lines=new List<string>();if(run==null||g==null)return lines.ToArray();
        if(run.Character=="tainted_lost"&&g.Shield==0)lines.Add("危险：里游魂无神圣卡护盾，先保命再推进");
        if(run.Character=="tainted_isaac"&&g.Extra.PassiveCapacity>0&&g.Extra.PassiveCount>=g.Extra.PassiveCapacity)
            lines.Add("里以撒"+g.Extra.PassiveCapacity+"格已满，拾取前选好替换项");
        if(run.Stage==13&&TaintedMissing(save,run))lines.Add("里角色未解：用裂开／红钥匙开左廊壁橱并触碰");
        if(g.Extra.Curses>=0&&(g.Extra.Curses&8)!=0&&g.Red>=0&&g.Soul>=0&&g.Black>=0)
            lines.Add("未知诅咒：红心"+Hearts(g.Red)+"·魂心"+Hearts(Math.Max(0,g.Soul-g.Black))+"·黑心"+Hearts(g.Black));
        if(g.Extra.Curses>=0&&(g.Extra.Curses&4)!=0)lines.Add("迷失诅咒：打开房间与追踪的小地图雷达");
        return lines.ToArray();
    }
    public static string VoidAdvice(int seconds,int stage)
    {return stage==9?"击败死寂后进虚空门，常规开门率100%":stage>=12?"已到虚空，沿房间雷达寻找百变怪":seconds<1800&&stage<=8?"限时30分进蓝子宫，死寂虚空门100%":"超时优先超级撒但，虚空门50%";}
    public const string VoidTable="虚空门：死寂100% · 超级撒但50% · 蓝人／羔羊20% · 以撒／撒但15%（特殊规则、Mod可改）";
    public static string[] Decisions(RunState run,GuideTelemetry g,RoomIntel intel,Entry goal,SaveState save=null)
    {
        var lines=new List<string>();if(run==null||g==null||run.IsGreed||run.Challenge!=0)return lines.ToArray();
        if(goal!=null&&goal.Target=="delirium")lines.Add(VoidAdvice(run.Seconds,run.Stage));
        if(run.Stage>=2&&run.Stage<=8&&g.Type==2&&g.Extra.Shopkeeper==true)lines.Add("可炸店主提双房权重，保留通路与补给炸弹");
        if(g.Extra.DevilSpawned==true&&g.Extra.DevilVisited==false&&g.Practice.DevilLocked==false&&run.Stage<=8)
            lines.Add("首个恶魔房不进，下次生成双房优先转天使");
        if(run.Stage<=2&&intel!=null&&intel.Treasure==false)
            lines.Add(PlanetariumGuide.SkipAdvice(save));
        return lines.ToArray();
    }
    public static string Planetarium(GuideTelemetry g,SaveState save=null)
    {return PlanetariumGuide.Describe(g,save);}
    public static string Sacrifice(RunState run,GuideTelemetry g)
    {
        if(g==null||g.Type!=13)return "";
        if(g.Partial||g.Sacrifice<0)return "献祭历史不全，先核对刺数，勿据此连续踩刺";
        bool special=run==null||run.Character.Contains("lost")||run.Character.Contains("keeper")||run.Character.Contains("forgotten")||run.Character.Contains("bethany")||run.Character=="tainted_jacob"||run.Character=="tainted_lazarus"||g.Bones!=0||g.Rotten!=0;
        int safe=special?-1:RunAdvisorEngine.SafeSpikes(g.Red,g.Soul,g.Bones,g.Rotten);
        string cost=safe<0?"特殊或未知血量，勿按血量连踩":"1心/刺 · 安全可踩 "+safe;
        string next=g.Sacrifice<6?"第6刺33%传天使房 / 第7刺33%道具":g.Sacrifice<7?"第7刺33%道具 / 第9刺天使":g.Sacrifice<9?"第9刺乌列":g.Sacrifice<10?"第10刺魂心/币":g.Sacrifice<11?"第11刺加百列":"第12刺起50%暗室";
        return "献祭 "+g.Sacrifice+"/12 · "+cost+" · "+next;
    }
}
