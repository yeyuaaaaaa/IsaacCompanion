using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class EnvironmentDiagnostics
{
    public string Game, Options, Log;
    public IsaacEdition Edition;
    public bool Connected, GlobalOff, BridgeMissing, BridgeChanged;
    public string Report="", Errors="";
    public ModInstallationCheck[] Checks=new ModInstallationCheck[0];
    public bool CanRepair { get { return GlobalOff||BridgeMissing||BridgeChanged; } }
    public static string Redact(string text)
    {
        string value=text??"";
        value=Regex.Replace(value,@"(?i)(""(?:api[_ -]?key|access[_ -]?token|password|secret|token|authorization)""\s*:\s*)""(?:\\.|[^""\\])*""","$1\"[已脱敏]\"");
        value=Regex.Replace(value,@"(?i)\b(?:Authorization\s*:\s*Bearer\s+|Bearer\s+)[^\s,;]+","Authorization: [已脱敏]");
        value=Regex.Replace(value,@"(?i)\b(?:api[_ -]?key|access[_ -]?token|password|secret|token)\s*[:=]\s*[^\s,;]+","凭据=[已脱敏]");
        value=Regex.Replace(value,@"(?i)\bsk-[A-Za-z0-9_\-]+","[密钥已脱敏]");
        value=Regex.Replace(value,@"\b7656119\d{10}\b","[SteamID已脱敏]");
        value=Regex.Replace(value,@"(?i)[A-Z]:[\\/](?:Users|Documents and Settings)[\\/][^\\/\r\n]+","[用户目录]");
        value=Regex.Replace(value,@"(?i)(?:[A-Z]:[\\/]|\\\\[^\\\r\n]+[\\/])[^\r\n""<>|]*?(?=(?:mods|resources|scripts)[\\/])","[游戏目录]/");
        value=Regex.Replace(value,@"\b[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}\b","[邮箱已脱敏]",RegexOptions.IgnoreCase);
        return value;
    }
    static byte[] Embedded(string name)
    {
        using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var target=new MemoryStream()){source.CopyTo(target);return Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(target.ToArray()).TrimStart('\uFEFF'));}
    }
    public static EnvironmentDiagnostics Inspect(string game,IsaacEdition edition,string log,bool connected,string optionsOverride=null)
    {
        var result=new EnvironmentDiagnostics{Game=game,Edition=edition,Log=log,Connected=connected,Options=optionsOverride??ModInstallerService.ModOptionsPath(edition)};
        var lines=new List<string>{CompanionRelease.Title+" · 本机环境体检","仅检查设置、桥接和最近日志，不包含存档或账号配置。"};
        if(!GameInstallation.Valid(game)){result.Report=String.Join("\r\n",lines)+"\r\n❌ 尚未选择有效游戏目录。";return result;}
        var mods=ModInstallerService.Installed(game,log);
        result.Checks=ModInstallerService.TestModInstallation(game,mods,result.Options,log,connected);
        int global=ModInstallerService.GlobalOptionsState(result.Options);
        result.GlobalOff=global==0;
        lines.Add(global==0?"❌ EnableMods=0，全局Mod开关已关闭。":global==1?"✅ EnableMods=1，全局Mod开关已开启。":"⚠ 无法确认对应版本 options.ini 的 EnableMods，启动游戏后复查。");
        string bridge=Path.Combine(game,"mods","isaac_panel_19710");
        foreach(string file in new[]{"main.lua","metadata.xml"})
        {
            string target=Path.Combine(bridge,file);
            if(!File.Exists(target)){result.BridgeMissing=true;lines.Add("❌ 核心桥接缺少 "+file);}
            else if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0){lines.Add("⚠ 桥接为链接文件，未进行写入修复。");}
            else if(!File.ReadAllBytes(target).SequenceEqual(Embedded(file))){result.BridgeChanged=true;lines.Add("⚠ 核心桥接 "+file+" 与面板内置版本不同，更新后需重启游戏。");}
            else lines.Add("✅ 核心桥接 "+file+" 完整。");
        }
        if(File.Exists(Path.Combine(bridge,"disable.it"))){result.BridgeChanged=true;lines.Add("❌ 内置桥接被禁用。");}
        lines.Add(connected?"✅ 当前桥接有实时回应。":"⚠ 当前桥接未连接，文件完整不代表游戏已加载。");
        foreach(var check in result.Checks) lines.Add("\r\n【"+check.Mod.Name+"】"+check.Summary+"\r\n"+check.Report);
        result.Errors=ReadErrors(log);
        lines.Add(result.Errors.Length==0?"\r\n最近日志未发现可识别的报错；仍需实机确认。":"\r\n最近报错节选\r\n"+result.Errors);
        result.Report=Redact(String.Join("\r\n",lines));
        return result;
    }
    static string ReadErrors(string file)
    {
        if(String.IsNullOrEmpty(file)||!File.Exists(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return "";
        var tail=new List<string>();
        using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        using(var reader=new StreamReader(stream))
        {
            if(stream.Length>256*1024){stream.Seek(-256*1024,SeekOrigin.End);reader.ReadLine();}
            int remaining=256*1024,context=0;
            while(remaining>0&&!reader.EndOfStream)
            {
                string line=reader.ReadLine();remaining-=line.Length+1;
                if(line.StartsWith("[INFO] - Binding of Isaac:",StringComparison.Ordinal)||line.StartsWith("[INFO] - timeBeginPeriod(",StringComparison.Ordinal)){tail.Clear();context=0;}
                if(Regex.IsMatch(line,@"(?i)\[ERR(?:OR)?\]|stack traceback|lua error|\.lua:\d+:"))context=8;
                if(context-->0){tail.Add(line.Length>1200?line.Substring(0,1200):line);if(tail.Count>180)tail.RemoveAt(0);}
            }
        }
        return Redact(String.Join("\r\n",tail));
    }
    public void Export(string output)
    {
        // Explicit allowlist: never copy options.ini, raw logs, settings, keys or saves.
        using(var file=new FileStream(output,FileMode.CreateNew))
        using(var zip=new ZipArchive(file,ZipArchiveMode.Create))
        {
            Write(zip,"环境体检.txt",Redact(Report));Write(zip,"最近报错_已脱敏.txt",Redact(Errors));
            Write(zip,"说明.txt","本包仅包含体检结果及有界报错节选，已移除用户名、凭据与SteamID。\r\n无存档、个人设置、原始日志或API密钥。\r\n自动修复仅处理全局Mod开关和内置桥接；其他Mod请按作者说明核对。");
        }
    }
    static void Write(ZipArchive zip,string name,string text)
    {using(var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false)))writer.Write(text);}
    public void Repair()
    {
        if(!GameInstallation.Valid(Game))throw new IOException("游戏目录已变化，请重新体检。");
        if(GlobalOff)ModInstallerService.RepairGlobalOptions(Options);
        if(!BridgeMissing&&!BridgeChanged)return;
        string mods=Path.Combine(Game,"mods"),bridge=Path.Combine(mods,"isaac_panel_19710");
        foreach(var directory in new[]{Game,mods,bridge})if(Directory.Exists(directory)&&(File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new IOException("桥接目录为链接，需手动确认。");
        Directory.CreateDirectory(bridge);
        foreach(string name in new[]{"main.lua","metadata.xml"})
        {
            string target=Path.Combine(bridge,name);
            if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("桥接文件为链接，请手动更新。");
            byte[] bytes=Embedded(name); string temporary=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temporary,bytes);if(File.Exists(target))File.Replace(temporary,target,null);else File.Move(temporary,target);}finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        File.Delete(Path.Combine(bridge,"disable.it"));
    }
}
