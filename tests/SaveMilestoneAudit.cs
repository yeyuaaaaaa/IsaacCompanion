using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
internal static class SaveMilestoneAudit
{
    static void Row(SaveState save,Entry achievement,string label)
    {
        if(achievement==null){Console.WriteLine("Unknown | "+label+" | 成就定义缺失或不唯一 | Unknown");return;}
        bool? state=save.Unlocked(achievement);
        Console.WriteLine(achievement.Id+" | "+label+" | "+achievement.Display+" | "+achievement.Name+" | "+(state.HasValue?state.Value.ToString():"Unknown"));
    }
    static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        var catalog=Catalog.Installed;string root=args.Length>0?args[0]:null;
        string file=GameInstallation.Save(root,1);
        if(file==null){Console.WriteLine("未定位到档1存档；未修改任何文件。");return 2;}
        var save=SaveState.Read(file);
        var flags=(byte[])typeof(SaveState).GetField("achievements",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(save);
        int unlocked=catalog.Achievements.Count(e=>save.Unlocked(e)==true),locked=catalog.Achievements.Count(e=>save.Unlocked(e)==false),unknown=catalog.Achievements.Count(e=>!save.Unlocked(e).HasValue);
        Console.WriteLine("档1（只读）："+file);
        Console.WriteLine("主面板同一成就库：已解锁="+unlocked+"；未解锁="+locked+"；可读取合计="+(unlocked+locked)+"；库中额外未知定义="+unknown);
        Console.WriteLine("原始成就数组长度="+flags.Length+"；下标0="+flags[0]+"（保留）；解析直接使用 flags[成就ID]，与主面板相同；不额外偏移。");
        Console.WriteLine("成就 ID | 中文门禁 | 成就库中文名 | 原名 | 实际解锁布尔值");
        Row(save,catalog.Milestones.Get("womb").Achievement,"子宫（1次妈腿／车轮战前提）");
        Row(save,catalog.Characters.Definition(4),"???（蓝人）");
        foreach(var gate in catalog.Milestones.Values.Where(g=>g.Key!="womb"&&g.Key!="planetarium"))Row(save,gate.Achievement,gate.Name);
        Row(save,catalog.Milestones.Get("planetarium").Achievement,"星球房（Planetarium）");
        string cross=catalog.Milestones.CrossCheck(save);
        Console.WriteLine(cross.Length>0?cross:"交叉核对：蓝子宫与???布尔值一致；保留各自实际值，不推断解锁。");
        if(unknown>0)Console.WriteLine("未知定义："+String.Join("、",catalog.Achievements.Where(e=>!save.Unlocked(e).HasValue).Select(e=>"#"+e.Id+" "+e.Display+"（"+e.Name+"）")));
        return 0;
    }
}
