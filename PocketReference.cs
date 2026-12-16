using System;
using System.Collections.Generic;
using System.Linq;
internal static class PocketReference
{
    static readonly string[] Reversed={
        "逆愚者：丢血与资源仅留半心，战斗中慎用", "逆魔术师：短时排斥敌人与弹幕", "逆女祭司：妈腿追踩一分钟，留足躲避空间", "逆皇后：暂时加两红心容器，效果结束会回退",
        "逆皇帝：传额外Boss房，确认血量再开战", "逆教皇：生成两骨心，魂心角色先看能否拿", "逆恋人：换一道具并添碎心，永久损失容量", "逆战车：原地高射速输出，留意无法移动风险",
        "逆正义：生成金箱，先准备钥匙", "逆隐者：变卖本房底座与掉落，先拿关键物", "逆命运轮：随机骰子房效果，强构筑慎用", "逆力量：短时减速敌人并提高其所受伤害", "逆倒吊人：短时碰怪换币，首领面前慎用",
        "逆死亡：把遗骸化为骨头跟班", "逆节制：连吃五种随机药，可能出现负效果", "逆恶魔：短时获得撒拉弗跟班", "逆塔：生成石头障碍，注意别堵住路线",
        "逆星星：销毁最早非初始被动，换两件底座", "逆月亮：传究极隐藏房，沿红房返回", "逆太阳：短时黑暗加伤，红心转骨心", "逆审判：生成补货机，先看本房道具池", "逆世界：生成暗门，先清理危险敌人"};
    static readonly string[] Souls={
        "以撒魂石：底座双选一，拿前看清轮换", "抹大拉魂石：击杀掉临时半红心，及时拾取", "该隐魂石：开门并造红房，可找究极隐藏房", "犹大魂石：短时暗仪，穿过敌弹叠伤害", "蓝人魂石：毒气加炸弹，退开防爆炸自伤", "夏娃魂石：本房召死鸟攻击敌人", "参孙魂石：短时狂怒近战，击杀可续时", "阿撒泻勒魂石：持续喷巨型血激光柱", "拉撒路魂石：死亡自动半心复活，留作保命", "伊甸魂石：重随底座与掉落，先拿关键物", "游魂魂石：本房变游魂，出房前避免冒险", "莉莉丝魂石：永久获得一个随机跟班", "店主魂石：生成随机硬币，保留商店预算", "亚玻伦魂石：召随机蝗虫清房", "遗骸魂石：本房召遗骸副手", "伯大尼魂石：生成美德魂火，避免撞散", "雅各魂石：本房召以扫，注意双人走位"};
    public static string Card(int id)
    {
        if(id==40)return "空白符文：随机符文效果，关键底座前慎用";
        if(id==55)return "符文碎片：随机弱化符文效果，别赌关键路线";
        if(id>=56&&id<=77)return Reversed[id-56];
        if(id>=81&&id<=97)return Souls[id-81];
        return "";
    }
    public static string Pill(int color,int effect)
    {
        if(color<=0||effect<0||(color&2047)==14)return "";
        string name=RoomIntel.PillEffectName(effect);
        bool bad=new[]{1,4,6,11,13,15,17,21,22,25,27,29,42,47}.Contains(effect);
        return ((color&2048)!=0?"超级":"")+RoomIntel.PillColorName(color&2047)+"药："+name+(bad?"，负效慎吃":"");
    }
    public static string[] Held(GuideTelemetry guide)
    {
        if(guide==null)return new string[0];var lines=new List<string>();
        for(int i=0;i<(guide.Cards??new int[0]).Length;i++)
        {string text=Card(guide.Cards[i]);if(text.Length>0)lines.Add((i==0?"手持 · ":"副手"+i+" · ")+text);}
        for(int i=0;i<(guide.Pills??new int[0][]).Length;i++)
        {var p=guide.Pills[i];string text=Pill(p[0],p[1]);if(text.Length>0)lines.Add((i==0?"手持 · ":"副手"+i+" · ")+text);}
        return lines.Distinct().ToArray();
    }
}
