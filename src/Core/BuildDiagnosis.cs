using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class BuildDiagnosis
{
    internal sealed class Recommendation
    {
        public Entry Item;
        public string Pool, Why;
        public int Score;
    }
    public string[] Weaknesses = new string[0];
    public Recommendation[] Items = new Recommendation[0];
    public static BuildDiagnosis Analyze(GuideTelemetry state, RunState run, IEnumerable<Entry> catalog, Func<Entry,int> quality, AdvancedRoom forms)
    {
        var result = new BuildDiagnosis();
        if (state == null || run == null || !state.KnowsOwned) return result;
        var gaps = new List<string>();
        if (state.Delay > 1200) gaps.Add("射速偏低，蓄力流需结合武器手感判断");
        if (state.Damage >= 0 && state.Damage < 300) gaps.Add("基础伤害偏低，优先稳定输出增益");
        if (state.Speed >= 0 && state.Speed < 90) gaps.Add("移速偏低，优先补走位空间");
        if (state.ShotSpeed >= 0 && state.ShotSpeed < 80) gaps.Add("弹速偏低，留意远程命中与回弹风险");
        if (state.Luck < 0 && state.LuckKnown) gaps.Add("幸运为负，概率触发效果较不稳定");
        bool fragile = state.Red >= 0 && state.Soul >= 0 && state.Red + state.Soul <= 4 && state.Shield <= 0 && !state.Owned.Contains(313);
        if (fragile) gaps.Add("容错较低，优先保命与魂心来源");
        bool crowd = state.Owned.Any(i => new[]{52,114,118,149,169,395,619,224,395,681}.Contains(i));
        if (!crowd && run.Stage >= 3) gaps.Add("尚未识别稳定清群手段，留意穿透或分裂");
        if (gaps.Count == 0) gaps.Add("基础面板暂无明显短板，优先协同与续航");
        result.Weaknesses = gaps.ToArray();
        result.Items = catalog.Where(e => e.Item && e.ObjectKind == 0 && !state.Owned.Contains(e.Id))
            .Select(e => {
                int synergy = SynergyScanner.Score(e.Id,state.Owned), form = SynergyScanner.FormValue(e.Id,forms);
                string effect=e.Effect??"";
                int gap=0; string why="通用补强";
                if(state.Delay>1200 && effect.Contains("射速")){gap+=5;why="补射速";}
                if(state.Speed>=0 && state.Speed<90 && effect.Contains("移速")){gap+=5;why="补移速";}
                if(state.Damage>=0 && state.Damage<300 && effect.Contains("伤害")){gap+=5;why="补输出";}
                if(fragile && (effect.Contains("魂心")||effect.Contains("护盾")||e.Id==313)){gap+=7;why="补容错";}
                if(!crowd && (effect.Contains("穿透")||effect.Contains("分裂"))){gap+=4;why="补清群";}
                if(form>0)why="推进套装"; if(synergy>0)why="已有道具协同";
                return new Recommendation{Item=e,Pool=ItemLookup.PoolFor(e.Id)??"",Why=why,Score=quality(e)*2+gap+synergy+form};
            }).Where(x=>x.Pool.Length>0 && SynergyScanner.Score(x.Item.Id,state.Owned)>=0 && HighRiskSynergies.Warnings(x.Item.Id,state,run).Length==0)
            .OrderByDescending(x=>x.Score).ThenBy(x=>x.Item.Id).Take(5).ToArray();
        return result;
    }
    public string Describe()
    {
        if(Weaknesses.Length==0)return "进入单人局并读取背包后，显示构筑短板与协同推荐。";
        return "构筑诊断（参考，不含全部 Mod 交互）\r\n"+String.Join("\r\n",Weaknesses.Select(s=>"• "+s))
            +"\r\n\r\n协同与补强目标\r\n"+String.Join("\r\n",Items.Select(x=>x.Item.Display+" · "+x.Why+"\r\n道具池："+x.Pool));
    }
}
