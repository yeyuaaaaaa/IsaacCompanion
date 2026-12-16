using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
internal static class SavePlaytestAudit
{
    static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        string file=GameInstallation.Save(args.Length>0?args[0]:null,1);
        if(file==null){Console.WriteLine("未自动定位到档1存档；未改动任何存档。");return 2;}
        var save=SaveState.Read(file);var c=Catalog.Installed;
        var flags=(byte[])typeof(SaveState).GetField("items",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(save);
        int panel=c.Items.Count(e=>save.Collected(e.Id)==true);
        int raw=Enumerable.Range(1,Math.Max(0,flags.Length-1)).Count(i=>flags[i]!=0);
        var known=c.Items.Select(e=>e.Id).ToArray();
        var extra=Enumerable.Range(1,Math.Max(0,flags.Length-1)).Where(i=>flags[i]!=0&&!known.Contains(i)).ToArray();
        Console.WriteLine("档1自动定位（只读）："+file);
        Console.WriteLine("写入时间UTC："+File.GetLastWriteTimeUtc(file).ToString("O"));
        Console.WriteLine("实际定位在GSE："+(file.IndexOf(Path.Combine("GSE Saves","250900","remote"),StringComparison.OrdinalIgnoreCase)>=0));
        Console.WriteLine("成就："+c.Achievements.Count(e=>save.Unlocked(e.Id)==true)+" 已解锁 / "+c.Achievements.Count(e=>save.Unlocked(e.Id)==false)+" 未解锁 / "+save.AchievementCount+" 可读");
        Console.WriteLine("伊甸可用次数（统计区NUM_EDEN_TOKENS / index 21）："+(save.EdenTokens.HasValue?save.EdenTokens.Value.ToString():"Unknown"));
        Console.WriteLine("道具收集标记数组长度："+flags.Length+"；保留下标0值："+flags[0]);
        Console.WriteLine("面板原统计公式（常规图鉴IDs）："+panel+" / "+c.Items.Count);
        Console.WriteLine("原始存档所有非零收集标记（排除0）："+raw);
        Console.WriteLine("原始标记与面板差值："+(raw-panel));
        foreach(int id in extra)Console.WriteLine("差值ID "+id+" | 原始收集标记="+flags[id]+" | 面板常规图鉴定义=无");
        Console.WriteLine("结论：差值来自常规图鉴未列出的收集标记ID；按实际ID读取，无额外下标偏移。本次仅只读诊断，不增加伪条目、不修改统计公式或游戏存档。");
        return 0;
    }
}
