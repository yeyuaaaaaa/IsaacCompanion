using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

internal static class ModConflictCatalog
{
    public static string[] For(ManagedIsaacMod mod, ManagedIsaacMod[] installed, IsaacEdition edition)
    {
        if (mod == null || !mod.Enabled || mod.Protected) return new string[0];
        bool plus=edition==IsaacEdition.Plus10||edition==IsaacEdition.Plus13;
        var notes=new List<string>();
        string name=Regex.Replace(mod.EnglishName??"",@"[\s_\-()\[\]]+"," ").Trim().ToLowerInvariant();
        // Version-qualified entries only: current ports must not inherit old-release warnings.
        if(plus && (name=="antibirth" || name=="revelations afterbirth+" || name=="fiend folio afterbirth+" || name=="external item descriptions afterbirth+"))
            notes.Add("旧版内容包预警：此名称指向重生／胎衣版本，请使用作者明确适配忏悔+的发布版；不据此断言一定闪退。");
        if(plus && (mod.LegacyGuard||mod.LegacyClaim)) notes.Add("检测到旧版适配声明或阻断分支，忏悔+下需核对作者更新与最近日志。");
        if(mod.RequiresExtension)notes.Add("强制扩展器依赖：先确认对应游戏版本的 REPENTOGON 已加载。");
        if(installed.Any(other=>!Object.ReferenceEquals(other,mod) && (String.IsNullOrEmpty(mod.Directory)||!String.Equals(other.Directory,mod.Directory,StringComparison.OrdinalIgnoreCase)) && other.Enabled&&!other.Protected&&
            ((!String.IsNullOrEmpty(mod.WorkshopId)&&other.WorkshopId==mod.WorkshopId)||
            (!String.IsNullOrWhiteSpace(mod.EnglishName)&&String.Equals(other.EnglishName,mod.EnglishName,StringComparison.OrdinalIgnoreCase)))))
            notes.Add("发现同名或同工坊ID的重复启用副本，可能重复注册回调；建议仅保留一个版本。");
        return notes.Distinct().ToArray();
    }
}
