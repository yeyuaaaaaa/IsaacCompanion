using System;
using System.Linq;

// Resolves the same Entry objects shown by the achievement gallery. No gate ID table.
internal sealed class AchievementMilestones
{
    readonly Catalog catalog;
    public readonly RouteUnlocks.Milestone[] Values;
    public readonly Entry BlueBaby;
    public AchievementMilestones(Catalog source)
    {
        catalog=source;
        Values=new[]{
            Bind("womb","子宫／主线","击败1次妈腿","mom",new[]{"The Womb"}),
            Bind("blue_womb","蓝子宫／死寂","累计击败10次妈心","moms_heart",new[]{"Blue Womb"}),
            Bind("it_lives","它还活着／稳定教堂阴间","累计击败11次妈心","moms_heart",new[]{"It Lives!"}),
            Bind("polaroid","全家福／宝箱层","累计击败5次以撒","isaac",new[]{"The Polaroid"}),
            Bind("negative","底片／黑暗层","累计击败5次撒但","satan",new[]{"The Negative"}),
            Bind("angels","天使／金门","击败1次蓝人或羔羊","blue_baby",new[]{"Angels"}),
            Bind("void","虚空区域","击败1次死寂","hush",new[]{"New Area","The Void","Void"},e=>String.IsNullOrEmpty(e.Character)&&(e.Target=="hush"||(e.OriginalRule??"").Trim().Equals("Defeat Hush",StringComparison.OrdinalIgnoreCase))),
            Bind("secret_exit","秘密出口／母亲支线","击败3次死寂","hush",new[]{"A Secret Exit"}),
            Bind("strange_door","奇怪的门／回家","击败1次母亲","mother",new[]{"A Strange Door"}),
            Bind("greedier","贪婪+","向贪婪捐款机累计捐500币","greed",new[]{"Greedier!"}),
            Bind("planetarium","星象房／星球房","单局拾取3件占星道具","",new[]{"The Planetarium"})
        };
        BlueBaby=Resolve(new[]{"???"},e=>e.IsCharacter);
    }
    static string Identity(string text){return (text??"").Trim().TrimEnd('!').ToLowerInvariant();}
    Entry Resolve(string[] names,Func<Entry,bool> predicate=null)
    {
        var rows=catalog.Achievements.Where(e=>names.Any(n=>Identity(n)==Identity(e.Name))&&(predicate==null||predicate(e))).ToArray();
        return rows.Length==1?rows[0]:null;
    }
    RouteUnlocks.Milestone Bind(string key,string name,string requirement,string target,string[] aliases,Func<Entry,bool> predicate=null)
    {return new RouteUnlocks.Milestone(key,Resolve(aliases,predicate),name,requirement,target);}
    public RouteUnlocks.Milestone Get(string key){return Values.FirstOrDefault(g=>g.Key==key);}
    public string CrossCheck(SaveState save)
    {
        var womb=Get("blue_womb");bool? a=save==null?null:save.Unlocked(womb.Achievement),b=save==null?null:save.Unlocked(BlueBaby);
        return a.HasValue&&b.HasValue&&a!=b?"蓝子宫与???均为10次妈心，但本档布尔值不同；请核对存档槽位，保持各自原值，不推断解锁。":"";
    }
}
