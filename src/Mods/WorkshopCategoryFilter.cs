using System;
using System.Text.RegularExpressions;

internal static class WorkshopCategoryFilter
{
    public const int All=0, Utility=1, Fun=2, CharacterContent=3, Visual=4, CoopConfig=5;
    public static readonly string[] Names={"全部","实用辅助","趣味整活","角色与新内容","界面与美化","联机与配置"};
    public static readonly string[] SearchTerms={"","EID map helper","fun funny random chaos","character boss new items","UI HUD character menu resprite","Mod Config Menu coop"};
    static readonly Regex[] Rules={
        null,
        new Regex(@"eid|external item descriptions|map|helper|utility|quality of life|qol|guide|tracker|teleport|fast travel|辅助|图鉴|地图|助手",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        new Regex(@"fun|funny|random|chaos|joke|meme|silly|整活|趣味|随机",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        new Regex(@"character|new item|new boss|boss|content|expansion|challenge|tainted|角色|道具|首领|扩展|新内容",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        new Regex(@"ui|hud|resprite|sprite|menu|font|visual|cosmetic|interface|美化|界面|贴图|头像",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
        new Regex(@"mod config menu|mcm|coop|co-op|multiplayer|configuration|config|联机|配置",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)
    };
    public static bool Matches(ManagedIsaacMod item,int category)
    {
        if(item==null||category==All)return true;
        string text=(item.Name+" "+item.EnglishName+" "+item.Description+" "+item.Author+" "+item.Category).Trim();
        if(category==CoopConfig)return Rules[CoopConfig].IsMatch(text);
        if(category==Visual)return Rules[Visual].IsMatch(text);
        if(category==Fun)return Rules[Fun].IsMatch(text);
        if(category==Utility)return Rules[Utility].IsMatch(text);
        return Rules[CharacterContent].IsMatch(text)&&!Rules[Visual].IsMatch(text);
    }
    public static string SearchTerm(int category){return category<0||category>=SearchTerms.Length?"":SearchTerms[category];}
    public static string EmptyMessage(int category,bool noResults)
    {
        if(noResults)return "输入关键词后按回车搜索 Steam 创意工坊。";
        if(category==All)return "这页没有匹配的工坊作品。可换个关键词或返回上一页。";
        return "当前结果中暂无“"+Names[category]+"” Mod，可点击“搜索全网工坊”按该分类检索。";
    }
}
