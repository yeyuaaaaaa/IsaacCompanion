using System;
using System.Linq;
internal static class UnlockPriorityPlanner
{
    internal sealed class Pick
    {
        public Entry Goal;
        public int Character=-1,Priority;
        public bool Unlocked,Available;
        public string Route="",Note="";
        public string Caption {get{return (Unlocked?"✓ ":"")+(Character<0?((Goal.Target??"").StartsWith("challenge_")?"挑战 #"+Goal.Target.Replace("challenge_",""):"角色待确认"):CompletionMarks.CharacterName(Character)+" · 困难")+" → "+Route+" → "+Goal.Display;}}
    }
    // IDs refer to achievement gates, not collectible IDs. Catalogue supplies the exact unlock rule.
    static readonly int[] Priorities={29,463,502,90,103,43,108,126,433,190,186,49,53};
    public static Pick[] All(Catalog catalog,SaveState save)
    {
        return Priorities.Select((id,index)=>{
            Entry goal;if(!catalog.ByAchievement.TryGetValue(id,out goal))return null;
            int character=String.IsNullOrEmpty(goal.Character)?-1:catalog.Characters.Index(goal.Character);
            bool roleKnown=String.IsNullOrEmpty(goal.Character)||character>=0;
            bool roleAvailable=roleKnown&&(character<0||NextRunAdvisor.CharacterAvailable(save,character,catalog));
            bool available=save!=null&&roleAvailable;
            available=available&&RouteUnlocks.CanGoal(save,goal,catalog);
            string route=goal.Target=="isaac"?"大教堂(以撒)":goal.Target=="satan"?"阴间·撒但":goal.Target=="beast"?"回家·祸兽":goal.Target=="hush"?"蓝子宫·死寂":goal.Target=="boss_rush"?"20分钟·车轮战":goal.Target=="blue_baby"?"宝箱层·蓝人":goal.Target=="lamb"?"黑暗层·羔羊":"妈腿";
            return new Pick{Goal=goal,Character=character,Priority=index,Route=route,Unlocked=save!=null&&save.Unlocked(id)==true,Available=available,
                Note=(roleAvailable?available?"":"入口未解锁："+RouteUnlocks.Requirement(save,RouteUnlocks.Target(goal,catalog),catalog)+"；":character>=0?"角色未解锁："+catalog.Characters.AvailabilityRequirement(save,character)+"；":"未识别到角色解锁定义；")+goal.Rule+"\r\n"+RouteTriggerGuide.Describe(save,RouteUnlocks.Target(goal),true)};
        }).Where(p=>p!=null).ToArray();
    }
    public static Pick[] Build(Catalog catalog,SaveState save)
    {
        if(save!=null&&RouteUnlocks.StatusOf(save,"womb",catalog)==false)
        {var goal=RouteUnlocks.EarlyPrerequisite(catalog,save,0);return goal==null?new Pick[0]:new[]{new Pick{Goal=goal,Character=0,Priority=-1,Available=true,Route="妈腿 · 开启主线",Note=goal.Rule}};}
        var picks=All(catalog,save).Where(p=>!p.Unlocked&&p.Available&&save!=null&&save.Unlocked(p.Goal.Id)==false).OrderBy(p=>p.Priority).Take(3).ToList();
        var early=save==null?null:Enumerable.Range(0,CompletionMarks.CharacterCount).Where(c=>NextRunAdvisor.CharacterAvailable(save,c,catalog)).Select(c=>new{Character=c,Goal=RouteUnlocks.EarlyPrerequisite(catalog,save,c)}).FirstOrDefault(p=>p.Goal!=null);
        if(early!=null)picks.Insert(0,new Pick{Goal=early.Goal,Character=early.Character,Priority=-1,Available=true,Route="妈心 · 凑满10/11次",Note=early.Goal.Rule});
        if(save!=null&&picks.Count<3)
        {
            for(int character=0;character<CompletionMarks.CharacterCount&&picks.Count<3;character++)
            {
                if(!NextRunAdvisor.CharacterAvailable(save,character,catalog))continue;
                var goal=RouteUnlocks.PrerequisiteForCharacter(catalog,save,character,true,true);
                if(goal==null||picks.Any(p=>p.Goal.Id==goal.Id))continue;
                picks.Add(new Pick{Goal=goal,Character=character,Priority=100,Available=true,Route=RouteTriggerGuide.Name(RouteUnlocks.Target(goal)),Note=goal.Rule});
            }
        }
        return picks.Take(3).ToArray();
    }
}
internal static class OverlayMenuHints
{
    static readonly string[] ShortMarks={"妈心","大教堂(以撒)","撒但","车轮战","蓝人","羔羊","超撒","贪婪+","死寂","百变怪","母亲","祸兽"};
    public static string[] MissingTerms(SaveState save,int character)
    {
        if(save==null||character<0||character>=CompletionMarks.CharacterCount)return new string[0];
        string[] routes={"子宫","教堂","阴间","车轮","教堂","阴间","金门","贪婪+","蓝子宫","虚空","母亲支线","回家"};
        return Enumerable.Range(0,12).Where(m=>save.Mark(character,m).HasValue&&save.Mark(character,m)<2)
            .Select(m=>ShortMarks[m]+(!RouteUnlocks.CanMark(save,m)?"[锁]":"")+"→"+routes[m]).ToArray();
    }
    public static string Describe(Catalog c,SaveState save,int character,bool automatic)
    {
        if(character<0||character>=34)return "尚无可用角色：请在路线与标记选择规划角色";
        string provenance=automatic?"选人跟随":"手动规划";
        if(save==null)return provenance+" · "+CompletionMarks.CharacterName(character)+"\n先在顶部读取存档，显示该角色困难印记缺口";
        int[] missing=Enumerable.Range(0,12).Where(m=>save.Mark(character,m).HasValue&&save.Mark(character,m)<2).ToArray();
        bool known=Enumerable.Range(0,12).All(m=>save.Mark(character,m).HasValue);
        string marks=!known?"困难印记数据未知":missing.Length==0?"困难印记已齐":"困难缺："+String.Join(" · ",MissingTerms(save,character));
        int own=c.Achievements.Count(e=>RunState.NormalizeCharacter(e.Character)==CompletionMarks.CharacterKey(character)&&save.Unlocked(e.Id)==false);
        bool? state=character>=17?(bool?)null:c.Characters.State(save,character+17);
        string tainted=character>=17?"":state==false?" · 里角色未解":state==true?" · 里角色已解":" · 里角色进度未知";
        int global=c.Achievements.Count(e=>save.Unlocked(e.Id)==false);
        return provenance+" · "+CompletionMarks.CharacterName(character)+"\n"+marks+"\n专属待解"+own+"项"+tainted+" · 全局缺"+global+"成就";
    }
    public static string ToolTip(SaveState save,int character,bool automatic)
    {
        if(character<0||character>=CompletionMarks.CharacterCount)return "请先选择规划角色";
        if(save==null)return "未读到解锁状态：先读取当前存档；入口暂按未知放行";
        var missing=Enumerable.Range(0,12).Where(m=>save.Mark(character,m).HasValue&&save.Mark(character,m)<2).ToArray();
        var lines=new System.Collections.Generic.List<string>();
        lines.Add((automatic?"选人跟随":"手动规划")+" · "+CompletionMarks.CharacterName(character)+" · 困难缺口");
        if(missing.Length==0)lines.Add(Enumerable.Range(0,12).All(m=>save.Mark(character,m).HasValue)?"困难印记已齐":"困难印记未读全，请先读取当前存档");
        foreach(int mark in missing)lines.Add(RouteTriggerGuide.Describe(save,RouteUnlocks.MarkTarget(mark)));
        if(character<17&&Catalog.Installed.Characters.State(save,character+17)==false)lines.Add(TaintedToolTip(save,character));
        return String.Join("\r\n",lines);
    }
    public static string TaintedToolTip(SaveState save,int character)
    {
        if(character<0||character>=17)return "";
        bool? unlocked=Catalog.Installed.Characters.State(save,character+17);
        string state=!unlocked.HasValue?"未读到解锁状态":unlocked==true?"对应里角色已解锁":"对应里角色未解锁";
        return state+"\r\n"+RouteTriggerGuide.Describe(save,"tainted",true);
    }
    public static string Routes(SaveState save,int character)
    {return save==null?"":String.Join("\r\n",Enumerable.Range(0,12).Where(m=>save.Mark(character,m)<2).Select(m=>RouteTriggerGuide.Describe(save,RouteUnlocks.MarkTarget(m),true)));}
}
