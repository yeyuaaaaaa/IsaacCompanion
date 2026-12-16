using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

internal enum ModCheckLevel { Ok, Warning, Error }

internal sealed class ModInstallationCheck
{
    readonly List<string> lines = new List<string>();
    public readonly ManagedIsaacMod Mod;
    public readonly string OptionsPath;
    public ModCheckLevel Worst { get; private set; }
    public bool CanRepair { get { return StructureValid && (Disabled || GlobalOff); } }
    public string Summary { get { return Worst == ModCheckLevel.Error ? "发现问题" : Worst == ModCheckLevel.Warning ? "待确认" : "检测通过"; } }
    public string Report { get { return String.Join(Environment.NewLine + Environment.NewLine, lines); } }
    internal bool StructureValid, Disabled, GlobalOff;

    public ModInstallationCheck(ManagedIsaacMod mod, string optionsPath) { Mod = mod; OptionsPath = optionsPath; }
    public void Add(ModCheckLevel level, string text)
    {
        if (level > Worst) Worst = level;
        lines.Add((level == ModCheckLevel.Ok ? "✅ " : level == ModCheckLevel.Warning ? "⚠️ " : "❌ ") + text);
    }
}

internal static partial class ModInstallerService
{
    static readonly Regex LuaNonCode = new Regex(@"--\[(=*)\[[\s\S]*?\]\1\]|--[^\r\n]*|\[(=*)\[[\s\S]*?\]\2\]|""(?:\\[\s\S]|[^""\\])*""|'(?:\\[\s\S]|[^'\\])*'", RegexOptions.Compiled);
    static readonly Regex LuaWords = new Regex(@"[A-Za-z_][A-Za-z_0-9]*", RegexOptions.Compiled);
    static readonly Regex ExtensionReference = new Regex(@"\bREPENTOGON\b");
    static readonly Regex ExtensionGuard = new Regex(@"\Gif\s*\(*\s*(?:not\s*\(*\s*REPENTOGON|REPENTOGON\s*==\s*(?:nil|false))\s*\)*\s*then\b");
    static readonly Regex LuaErrorCall = new Regex(@"\Gerror\s*\(");
    static readonly Regex MenuCall = new Regex(@"\bModConfigMenu\s*[.:]\s*[A-Za-z_]\w*\s*\(");
    static readonly Regex MenuName = new Regex(@"modconfigmenu|modconfigurationmenu|模组配置菜单|模组设置菜单", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex IniKey = new Regex(@"^[ \t]*EnableMods[ \t]*=[^\r\n]*", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
    static readonly Regex IniValue = new Regex(@"=[ \t]*(?<value>[01])(?=[ \t]*(?:[;#].*)?$)");
    static readonly Regex LogErrorMarker = new Regex(@"\[ERR(?:OR)?\]|\bstack traceback\b|\blua error\b|\.lua:\d+:\s*(?:attempt to|bad argument|unexpected|syntax error|error loading|module .+ not found)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static string LuaCode(string source) { return LuaNonCode.Replace(source, " "); }

    static bool HasRequiredExtensionGuard(string code)
    {
        int depth = 0;
        bool inGuard = false;
        foreach (Match token in LuaWords.Matches(code))
        {
            string word = token.Value;
            if (word == "if" && depth == 0) inGuard = ExtensionGuard.IsMatch(code, token.Index);
            if (inGuard && depth == 1)
            {
                if (word == "return") return true;
                if (word == "error" && LuaErrorCall.IsMatch(code, token.Index)) return true;
                if (word == "else" || word == "elseif" || word == "end") inGuard = false;
            }
            if (word == "if" || word == "function" || word == "do" || word == "repeat") depth++;
            else if (word == "end" || word == "until") depth = Math.Max(0, depth - 1);
        }
        return false;
    }

    sealed class ModStartupLog
    {
        public bool Readable;
        public readonly List<string> Errors = new List<string>(), Loads = new List<string>();
    }

    static ModStartupLog ReadStartupLog(string path)
    {
        var result = new ModStartupLog();
        try
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return result;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
            {
                if (stream.Length > 2L * TextLimit) { stream.Seek(-2L * TextLimit, SeekOrigin.End); reader.ReadLine(); }
                int context = 0;
                // Cap the read even if the live game keeps writing to the log.
                for (int remaining = 2 * TextLimit; remaining > 0 && !reader.EndOfStream;)
                {
                    string line = reader.ReadLine();
                    remaining -= line.Length + 1;
                    if (line.StartsWith("[INFO] - timeBeginPeriod(", IgnoreCase) || line.StartsWith("[INFO] - Binding of Isaac:", IgnoreCase))
                    { result.Errors.Clear(); result.Loads.Clear(); context = 0; }
                    bool scriptStarted = line.IndexOf("Running Lua Script:", IgnoreCase) >= 0;
                    if (scriptStarted && result.Loads.Count < EntryLimit) result.Loads.Add(line);
                    if (LogErrorMarker.IsMatch(line)) context = 12;
                    else if (scriptStarted || (line.StartsWith("[INFO]", IgnoreCase) && line.IndexOf("Lua Debug:", IgnoreCase) < 0)) context = 0;
                    if (context > 0)
                    {
                        if (result.Errors.Count < EntryLimit) result.Errors.Add(line.Substring(0, Math.Min(1200, line.Length)).Trim());
                        context--;
                    }
                }
            }
            result.Readable = true;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result;
    }

    static string FindModLogLine(IEnumerable<string> lines, string directory)
    {
        string folder = Path.GetFileName(directory);
        if (String.IsNullOrEmpty(folder)) return "";
        string relative = "mods/" + folder + "/";
        string absolute = directory.Replace('\\', '/').TrimEnd('/') + "/";
        foreach (string original in lines)
        {
            string line = original.Replace('\\', '/');
            if (line.IndexOf(absolute, IgnoreCase) >= 0) return original;
            int index = line.IndexOf(relative, IgnoreCase);
            if (index == 0 || (index > 0 && (Char.IsWhiteSpace(line[index - 1]) || "@:'\"[".IndexOf(line[index - 1]) >= 0))) return original;
        }
        return "";
    }

    public static string ModOptionsPath(IsaacEdition edition)
    {
        string plus = Path.Combine(GameInstallation.Documents(true), "options.ini");
        string rep = Path.Combine(GameInstallation.Documents(false), "options.ini");
        if (edition == IsaacEdition.Plus10 || edition == IsaacEdition.Plus13) return plus;
        if (edition == IsaacEdition.Repentance) return rep;
        if (edition == IsaacEdition.Unknown && File.Exists(plus) != File.Exists(rep)) return File.Exists(plus) ? plus : rep;
        return null;
    }

    sealed class ModIni
    {
        public readonly Encoding Encoding;
        public readonly byte[] Original;
        public readonly string Text;
        public readonly int State = -1, ValueOffset;
        public ModIni(string path)
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
            SafeDirectory(Path.GetDirectoryName(Path.GetFullPath(path)), false);
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length > TextLimit) return;
                Original = new byte[(int)file.Length];
                int offset = 0;
                while (offset < Original.Length)
                {
                    int size = file.Read(Original, offset, Original.Length - offset);
                    if (size == 0) throw new IOException("options.ini 读取不完整。");
                    offset += size;
                }
            }
            using (var reader = new StreamReader(new MemoryStream(Original), Encoding.GetEncoding(28591), true))
            {
                Text = reader.ReadToEnd();
                Encoding = reader.CurrentEncoding;
            }
            var keys = IniKey.Matches(Text);
            if (keys.Count != 1) return;
            var match = IniValue.Match(keys[0].Value);
            if (!match.Success) return;
            State = match.Groups["value"].Value == "1" ? 1 : 0;
            ValueOffset = keys[0].Index + match.Groups["value"].Index;
        }
    }

    public static ModInstallationCheck[] TestModInstallation(string root, IEnumerable<ManagedIsaacMod> mods, string options, string log, bool bridgeConnected)
    {
        var startup = ReadStartupLog(log);
        int global = -1;
        try { global = new ModIni(options).State; }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        var targets = mods.ToArray();
        bool menuInstalled = HasEnabledMenu(root);
        IsaacEdition edition=options!=null && String.Equals(options,ModOptionsPath(IsaacEdition.Plus10),IgnoreCase)?IsaacEdition.Plus10:IsaacEdition.Unknown;
        var results=targets.Select(mod => TestModInstallation(root, mod, options, global, startup, menuInstalled, bridgeConnected)).ToArray();
        var installed=Installed(root,null);
        foreach(var result in results)
            foreach(string warning in ModConflictCatalog.For(result.Mod,installed,edition)) result.Add(ModCheckLevel.Warning,warning);
        return results;
    }

    static bool HasEnabledMenu(string root)
    {
        string mods = SafeDirectory(Path.Combine(Game(root), "mods"), false);
        if (!Directory.Exists(mods)) return false;
        foreach (string folder in Directory.EnumerateDirectories(mods))
        {
            try
            {
                if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0 || File.Exists(Path.Combine(folder, "disable.it"))) continue;
                var metadata = ReadModMetadata(folder);
                string name = (string)(metadata == null ? null : metadata.Element("name"));
                string script = Path.Combine(folder, "main.lua");
                if (!String.IsNullOrWhiteSpace(name) && File.Exists(script) && (File.GetAttributes(script) & FileAttributes.ReparsePoint) == 0 &&
                    MenuName.IsMatch(Regex.Replace(name + Path.GetFileName(folder), @"[\s_-]+", ""))) return true;
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            catch (XmlException) { }
            catch (UnauthorizedAccessException) { }
        }
        return false;
    }

    static string DiagnosticDirectory(string root, ManagedIsaacMod mod)
    {
        string mods = SafeDirectory(Path.Combine(Game(root), "mods"), false);
        string directory = SafeDirectory(mod.Directory, false);
        if (!Directory.Exists(directory) || !String.Equals(Path.GetDirectoryName(directory), mods, IgnoreCase))
            throw new IOException("已装目录发生变化，请刷新列表。");
        return directory;
    }

    static bool RootPayload(string directory)
    {
        return new[] { "main.lua", "content", "resources", "resources-dlc3" }.Any(name => {
            string entry = Path.Combine(directory, name);
            if (name == "main.lua") return File.Exists(entry) && (File.GetAttributes(entry) & FileAttributes.ReparsePoint) == 0 && new FileInfo(entry).Length > 0;
            return Directory.Exists(entry) && (File.GetAttributes(entry) & FileAttributes.ReparsePoint) == 0 && Tree(entry, false).Take(EntryLimit).Any(File.Exists);
        });
    }

    static ModInstallationCheck TestModInstallation(string root, ManagedIsaacMod mod, string options, int global, ModStartupLog startup, bool menuInstalled, bool bridgeConnected)
    {
        var result = new ModInstallationCheck(mod, options);
        try
        {
            string directory = DiagnosticDirectory(root, mod);
            XElement metadata = null;
            try { metadata = ReadModMetadata(directory); }
            catch (XmlException) { }
            catch (InvalidDataException) { }
            bool validName = metadata != null && !String.IsNullOrWhiteSpace((string)metadata.Element("name"));
            if (validName) result.Add(ModCheckLevel.Ok, "根目录 metadata.xml 可读，名称为「" + (string)metadata.Element("name") + "」。");
            else if (!File.Exists(Path.Combine(directory, "metadata.xml")) && Tree(directory, false).Take(EntryLimit).Any(x => String.Equals(Path.GetFileName(x), "metadata.xml", IgnoreCase) && File.Exists(x)))
                result.Add(ModCheckLevel.Error, "存在多层嵌套文件夹，游戏无法识别。请把实际 Mod 文件夹直接放在 mods 下。");
            else result.Add(ModCheckLevel.Error, "根目录缺少有效的 metadata.xml 或 <name>。");
            bool payload = RootPayload(directory);
            result.Add(payload ? ModCheckLevel.Ok : ModCheckLevel.Error, payload ? "已找到入口脚本或内容/资源目录。" : "缺少有效的 main.lua、content 或 resources，可能是空包。");
            result.StructureValid = validName && payload;
            result.Disabled = File.Exists(Path.Combine(directory, "disable.it"));
            result.Add(result.Disabled ? ModCheckLevel.Error : ModCheckLevel.Ok, result.Disabled ? "此 Mod 已禁用（存在 disable.it）。" : "此 Mod 已启用。");
            result.GlobalOff = global == 0;
            if (global == 0) result.Add(ModCheckLevel.Error, "游戏全局 Mod 总开关未开启，进游戏所有 Mod 均不生效（EnableMods=0）。");
            else if (global == 1) result.Add(ModCheckLevel.Ok, "游戏全局 Mod 总开关已开启（EnableMods=1）。");
            else result.Add(ModCheckLevel.Warning, "无法确认全局 Mod 开关。请检查当前游戏版本对应的 options.ini。");
            string code = LuaCode(ReadSmall(Path.Combine(directory, "main.lua"), TextLimit));
            if (MenuCall.IsMatch(code) && !MenuName.IsMatch(Regex.Replace(mod.Name + Path.GetFileName(directory), @"[\s_-]+", "")))
                result.Add(menuInstalled ? ModCheckLevel.Ok : ModCheckLevel.Warning, menuInstalled ? "已发现启用的 Mod Config Menu。" : "main.lua 调用了 Mod Config Menu，本地未发现启用的菜单 Mod。请核对依赖。");
            if (HasRequiredExtensionGuard(code)) result.Add(ModCheckLevel.Warning, "此 Mod 要求 REPENTOGON。请在游戏中确认扩展器已加载。");
            string error = FindModLogLine(startup.Errors, directory);
            string load = FindModLogLine(startup.Loads, directory);
            if (error.Length > 0) result.Add(ModCheckLevel.Error, "最近启动日志发现此 Mod 相关报错。\r\n" + error);
            else if (load.Length > 0) result.Add(ModCheckLevel.Ok, "最近启动日志记录了此 Mod 的脚本启动，未发现关联错误。");
            else if (bridgeConnected && Bridge(Path.GetFileName(directory))) result.Add(ModCheckLevel.Ok, "内置桥接有实时回应。");
            else result.Add(ModCheckLevel.Warning, startup.Readable ? "最近启动日志中未找到此 Mod 的脚本启动记录。资源型 Mod 可能没有脚本日志。" : "待运行验证。启动或重启游戏后可复查日志。");
            result.Add(bridgeConnected ? ModCheckLevel.Ok : ModCheckLevel.Warning,
                bridgeConnected ? "当前面板桥接在线。" : "当前面板桥接尚未连接。启动游戏并连接后可复查。");
        }
        catch (IOException ex) { result.StructureValid = false; result.Add(ModCheckLevel.Error, "检查目录失败。\r\n" + ex.Message); }
        catch (UnauthorizedAccessException ex) { result.StructureValid = false; result.Add(ModCheckLevel.Error, "无法读取目录。\r\n" + ex.Message); }
        return result;
    }

    public static void RepairModInstallation(string root, ModInstallationCheck check)
    {
        if (!check.CanRepair) throw new InvalidOperationException("当前体检结果没有可自动修复的开关。");
        string directory = DiagnosticDirectory(root, check.Mod);
        var metadata = ReadModMetadata(directory);
        if (metadata == null || String.IsNullOrWhiteSpace((string)metadata.Element("name")) || !RootPayload(directory))
            throw new IOException("Mod 结构已变化，请重新体检。");
        if (check.GlobalOff) EnableGlobalMods(check.OptionsPath);
        if (check.Disabled) File.Delete(Path.Combine(directory, "disable.it"));
    }

    public static int GlobalOptionsState(string path) { try { return new ModIni(path).State; } catch (IOException) { return -1; } catch (UnauthorizedAccessException) { return -1; } }

    public static void RepairGlobalOptions(string path) { EnableGlobalMods(path); }

    static void EnableGlobalMods(string path)
    {
        var ini = new ModIni(path);
        if (ini.State == 1) return;
        if (ini.State != 0) throw new IOException("options.ini 的 EnableMods 无法确认，请重新体检。");
        int position = ini.Encoding.GetPreamble().Length + ini.Encoding.GetByteCount(ini.Text.Substring(0, ini.ValueOffset));
        // Replace only the encoded digit, preserving every other byte of the user's options.
        byte[] enabled = (byte[])ini.Original.Clone();
        byte[] zero = ini.Encoding.GetBytes("0"), one = ini.Encoding.GetBytes("1");
        if (!enabled.Skip(position).Take(zero.Length).SequenceEqual(zero)) throw new IOException("options.ini 编码无法安全更新。");
        Buffer.BlockCopy(one, 0, enabled, position, one.Length);
        string stem = path + ".isaac-panel-" + Guid.NewGuid().ToString("N");
        string temporary = stem + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew)) file.Write(enabled, 0, enabled.Length);
            if (!File.ReadAllBytes(path).SequenceEqual(ini.Original)) throw new IOException("options.ini 正在被修改，请关闭游戏后再修复。");
            File.Replace(temporary, path, stem + ".bak");
        }
        finally { File.Delete(temporary); }
    }
}
