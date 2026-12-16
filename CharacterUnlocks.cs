using System;
using System.Linq;

// Identity comes from catalogue rows; completion-mark positions never double as achievement IDs.
internal sealed class CharacterUnlocks
{
    static readonly string[] Names={"","Magdalene","Cain","Judas","???","Eve","Samson","Azazel","Lazarus","Eden","The Lost","Lilith","Keeper","Apollyon","The Forgotten","Bethany","Jacob and Esau"};
    readonly Entry[] definitions=new Entry[CompletionMarks.CharacterCount];
    public CharacterUnlocks(Catalog catalog)
    {
        for(int i=1;i<17;i++)
        {
            string name=Names[i];var matches=catalog.Achievements.Where(e=>String.Equals(e.Name,name,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(matches.Length==1)definitions[i]=matches[0];
        }
        for(int i=0;i<17;i++)
        {
            string key=CompletionMarks.CharacterKey(i);
            var matches=catalog.Achievements.Where(e=>RunState.NormalizeCharacter(e.Character)==key&&(e.OriginalRule??"").StartsWith("Use Red Key",StringComparison.OrdinalIgnoreCase)).ToArray();
            if(matches.Length==1)definitions[i+17]=matches[0];
        }
    }
    public Entry Definition(int character){return character>=0&&character<definitions.Length?definitions[character]:null;}
    public int Index(string key){return Array.FindIndex(Enumerable.Range(0,CompletionMarks.CharacterCount).Select(CompletionMarks.CharacterKey).ToArray(),k=>k==RunState.NormalizeCharacter(key));}
    public bool? State(SaveState save,int character)
    {return character==0?(bool?)true:character<0||character>=definitions.Length||save==null?null:save.Unlocked(Definition(character));}
    public bool CanRecommend(SaveState save,int character){return State(save,character)==true&&((character!=9&&character!=26)||save!=null&&save.EdenTokens>0);}
    public string AvailabilityRequirement(SaveState save,int character)
    {return (character==9||character==26)&&State(save,character)==true&&!(save!=null&&save.EdenTokens>0)?save==null||!save.EdenTokens.HasValue?"未读到伊甸代币，暂不推荐开局":"伊甸代币为0，可先用其他角色通关积攒":Requirement(character);}
    public string Requirement(int character)
    {var row=Definition(character);return character==0?"以撒默认可用":row==null?"未读到角色解锁定义":RouteUnlocks.CleanClause(row.Rule);}
    public int TaintedBase(Entry entry)
    {
        if(entry==null||entry.Item)return -1;
        for(int i=17;i<definitions.Length;i++)if(definitions[i]!=null&&definitions[i].Id==entry.Id)return i-17;
        return -1;
    }
}
