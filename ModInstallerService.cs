using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

internal sealed class ManagedIsaacMod
{
    public string Id = "", ChineseName = "", EnglishName = "", Category = "", Description = "", WorkshopId = "";
    public string DirectZipUrl = "", Author = "", Version = "", Directory = "", LogError = "";
    public bool Enabled, Protected, RequiresExtension, OptionalExtension, PlusOnly, LegacyGuard, MediaOnly, PlusClaim, LegacyClaim, SupportsBoth;
    public DateTime UpdatedUtc;
    public long FileSize;
    public string Name { get { return ChineseName.Length == 0 ? EnglishName : ChineseName + " (" + EnglishName + ")"; } }
    public string Compatibility(IsaacEdition edition)
    {
        if (Protected) return "内置核心桥接 · 双版本适配";
        if (LogError.Length > 0) return "运行报错 · 待排查";
        if (RequiresExtension) return "需 REPENTOGON";
        if (MediaOnly) return "两版本通用 · 资源替换";
        if (PlusOnly) return "仅限忏悔+ · 脚本特征";
        if (PlusClaim) return edition == IsaacEdition.Repentance ? "标注适配忏悔+ · 旧版需确认" : "适配忏悔+ · 工坊说明";
        if (LegacyGuard || LegacyClaim) return "旧版忏悔 · 忏悔+ 需确认";
        if (OptionalExtension) return "适配双版本 · 可选 REPENTOGON";
        return SupportsBoth ? "作者标注支持两个版本" : "适配未确认";
    }
    public string Warning(IsaacEdition edition)
    {
        if (Protected) return "";
        var reasons = new List<string>();
        if (RequiresExtension) reasons.Add("源码或说明指向 REPENTOGON 扩展器，请确认有对应版本并已正确加载。");
        if ((PlusOnly || PlusClaim) && edition == IsaacEdition.Repentance) reasons.Add("检测到忏悔+ 版本特征或适配声明，当前游戏为旧版忏悔。");
        if ((LegacyGuard || LegacyClaim) && (edition == IsaacEdition.Plus10 || edition == IsaacEdition.Plus13))
            reasons.Add("源码含旧版 REPENTANCE 判定或作者标注旧版专用，当前忏悔+ 可能无法加载。");
        if (LogError.Length > 0) reasons.Add("游戏日志里发现该 Mod 相关报错，原因可能是版本、依赖或与其他 Mod 冲突。\n" + LogError);
        return String.Join("\n\n", reasons);
    }
}

internal sealed class PreparedIsaacMod : IDisposable
{
    internal readonly string Temp, Folder, SourceRoot;
    readonly string cleanupRoot;
    public readonly ManagedIsaacMod Info;
    internal PreparedIsaacMod(string temp, string folder, ManagedIsaacMod info, string cleanup = null, string source = "") { Temp = temp; Folder = folder; Info = info; cleanupRoot = cleanup ?? temp; SourceRoot = source; }
    public void Dispose() { ModInstallerService.CleanTemp(cleanupRoot); }
}

internal static partial class ModInstallerService
{
    const long Limit = 512L * 1024 * 1024;
    const int EntryLimit = 22000, TextLimit = 1024 * 1024;
    static readonly StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;
    static readonly Regex Reserved = new Regex(@"^(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³])(?:\.|$)", RegexOptions.IgnoreCase);
    static readonly Regex LuaRepGuard = new Regex(@"\bnot\s+REPENTANCE\b|\bREPENTANCE\s*==\s*nil\b");
    static readonly string[] MediaExtensions = { ".png", ".jpg", ".jpeg", ".ogg", ".wav", ".mp3", ".anm2" };

    const RegexOptions BbCodeOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    static readonly Regex BbCodeMedia = new Regex(
        @"\[(?<tag>img|previewyoutube|youtube|video)(?:=[^\]\r\n]*)?\](?:(?!\[/?(?:img|previewyoutube|youtube|video)\b)[\s\S])*\[/\k<tag>\]", BbCodeOptions);
    static readonly Regex BbCodeFormatting = new Regex(
        @"\[/?(?:h[1-6]|b|u|i|s|strike|spoiler|noparse|url|list|olist|quote|code|table|tr|th|td|color|size|center|hr|img|previewyoutube|youtube|video)(?:=[^\]\r\n]*)?\]", BbCodeOptions);
    static readonly Regex BbCodeBreak = new Regex(@"\[br\s*/?\]", BbCodeOptions);

    static string CleanDescription(string text)
    {
        // Preserve bracketed version names and the original line breaks in the description.
        string content = BbCodeMedia.Replace(text ?? "", "");
        content = BbCodeBreak.Replace(content, "\n");
        return BbCodeFormatting.Replace(content, "").Replace("[*]", "• ").Trim();
    }

    static string Part(string name)
    {
        if (name.Length == 0 || name.Length > 180 || name == "." || name == ".." || name.EndsWith(".") || name.EndsWith(" ") ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Reserved.IsMatch(name)) throw new InvalidDataException("压缩包含不安全的文件名。");
        return name;
    }

    static bool Bridge(string name)
    {
        return name.StartsWith("isaac_panel", IgnoreCase) || String.Equals(name, "IsaacCompanionBridge", IgnoreCase);
    }

    static string FolderName(string name)
    {
        string folder = Part(Regex.Replace(name ?? "", "-(master|main)$", "", RegexOptions.IgnoreCase));
        if (Bridge(folder.Trim()) || folder.StartsWith(".isaac-", IgnoreCase)) throw new InvalidDataException("该名称由面板保留。");
        return folder;
    }

    static string SafeDirectory(string path, bool create)
    {
        path = Path.GetFullPath(path);
        // Check existing ancestors before creating children inside the game directory.
        for (var directory = new DirectoryInfo(path); directory != null; directory = directory.Parent)
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("目录包含联接或符号链接：" + directory.FullName);
        if (create) Directory.CreateDirectory(path);
        return path;
    }

    static string Game(string root)
    {
        if (!GameInstallation.Valid(root)) throw new IOException("请选择包含 isaac-ng.exe 的游戏目录。");
        return SafeDirectory(root, false);
    }

    static string NewTemp()
    {
        return SafeDirectory(Path.Combine(Path.GetTempPath(), "isaac-package-" + Guid.NewGuid().ToString("N")), true);
    }

    internal static void CleanTemp(string path)
    {
        try { if (path != null && Directory.Exists(path) && SafeDirectory(path, false) == path) Directory.Delete(path, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static string RelativeZipPath(string path)
    {
        string normal = path.Replace('\\', '/').TrimEnd('/');
        if (normal.Length > 480) throw new InvalidDataException("包内路径过长。");
        return String.Join("/", normal.Split('/').Select(Part));
    }

    static bool IsDirectory(ZipArchiveEntry entry) { return entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"); }

    public static PreparedIsaacMod PrepareZip(string archive)
    {
        using(var batch=PrepareZipBatch(archive))return batch.Single();
    }

    static long CopyLimited(Stream input, Stream output, long max)
    {
        var buffer = new byte[65536];
        long total = 0;
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > max) throw new InvalidDataException("文件大小超过限制。");
            output.Write(buffer, 0, read);
        }
        return total;
    }

    static void ValidateSignature(string file)
    {
        using (var input = File.OpenRead(file))
            if (input.Length > Limit || input.ReadByte() != 0x50 || input.ReadByte() != 0x4b)
                throw new InvalidDataException("文件不是有效的 ZIP，或超过 512 MiB。");
    }

    static void CopyTree(string source, string target)
    {
        long left = Limit;
        int count = 0;
        foreach (string path in Tree(source, true))
        {
            if (++count > EntryLimit) throw new InvalidDataException("Mod 文件数量超限。");
            string output = Path.Combine(target, path.Substring(source.Length + 1));
            if (Directory.Exists(path)) { Directory.CreateDirectory(output); continue; }
            using (var input = File.OpenRead(path))
            using (var file = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None)) left -= CopyLimited(input, file, left);
        }
    }

    static IEnumerable<string> Tree(string directory, bool rejectLinks)
    {
        var pending = new Stack<string>();
        pending.Push(directory);
        while (pending.Count > 0)
            foreach (string entry in Directory.EnumerateFileSystemEntries(pending.Pop()))
            {
                var attrs = File.GetAttributes(entry);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    if (rejectLinks) throw new IOException("Mod 含目录联接或链接。");
                    continue;
                }
                yield return entry;
                if ((attrs & FileAttributes.Directory) != 0) pending.Push(entry);
            }
    }

    public static PreparedIsaacMod PrepareCache(string source, ManagedIsaacMod workshop)
    {
        string temp = NewTemp();
        try
        {
            CopyTree(SafeDirectory(source, false), temp);
            var package = PrepareImportRoot(temp,temp,workshop.Id.Length>0?workshop.Id:workshop.EnglishName,Canonical(source));
            if (package.Info.WorkshopId.Length > 0 && package.Info.WorkshopId != workshop.WorkshopId) throw new InvalidDataException("缓存的工坊 ID 与选中作品不一致。");
            package.Info.WorkshopId = workshop.WorkshopId;
            var metadata=ReadModMetadata(temp);metadata.SetElementValue("id",workshop.WorkshopId);metadata.Save(Path.Combine(temp,"metadata.xml"));
            return package;
        }
        catch { CleanTemp(temp); throw; }
    }

    public static string Install(string root, PreparedIsaacMod package, bool overwrite = false)
    {
        root=Game(root);string target=InstallTarget(root,package);
        if(File.Exists(target))throw new IOException("同名目标是文件，无法部署 Mod，请更换目录名。");
        bool exists=Directory.Exists(target);
        if(exists&&!overwrite)throw new IOException("同名 Mod 已存在，请确认覆盖更新。");
        if(exists&&Inspect(target,null,false).Protected)throw new InvalidDataException("面板桥接 Mod 受保护。");
        if(package.Info.WorkshopId.Length>0&&Installed(root,null).Any(x=>x.WorkshopId==package.Info.WorkshopId&&!String.Equals(x.Directory,target,IgnoreCase)))
            throw new IOException("这个工坊 ID 已安装到其他目录，请先在已装管理中处理旧版本。");
        SafeDirectory(Path.Combine(root,"mods"),true);
        string stage=SafeDirectory(Path.Combine(root,".isaac-install-"+Guid.NewGuid().ToString("N")),true);
        string previous=null;
        try
        {
            CopyTree(package.Temp,stage);
            File.Delete(Path.Combine(stage,"disable.it"));
            // Only move the old directory after staging succeeds. A failed promotion restores it.
            InstallTarget(root,package);
            if(Directory.Exists(target))
            {
                if(!overwrite)throw new IOException("同名 Mod 在导入期间出现，请重试并确认是否覆盖。");
                if(Inspect(target,null,false).Protected)throw new InvalidDataException("面板桥接 Mod 受保护。");
                foreach(string path in Tree(target,true)) { if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("旧目录含目录链接。"); }
                previous=Path.Combine(root,".isaac-previous-"+Guid.NewGuid().ToString("N"));
                Directory.Move(target,previous);
            }
            Directory.Move(stage,target);
            if(previous!=null)CleanTemp(previous);
            return target;
        }
        catch(Exception error)
        {
            if(!(error is IOException||error is UnauthorizedAccessException))throw;
            if(previous!=null&&Directory.Exists(previous))
            {
                try
                {
                    if(Directory.Exists(target)||File.Exists(target))throw new IOException("目标在更新时被其他进程占用。");
                    Directory.Move(previous,target);
                }
                catch(Exception restore)
                {
                    if(!(restore is IOException||restore is UnauthorizedAccessException))throw;
                    throw new IOException("更新失败，原 Mod 保留在恢复目录："+previous+"。请关闭游戏后再处理。",error);
                }
            }
            throw new IOException("目标 Mod 文件正被游戏占用，请先关闭游戏后重试（或检查目录写入权限）。",error);
        }
        finally{CleanTemp(stage);}
    }

    static string Existing(string root, ManagedIsaacMod mod)
    {
        string mods = SafeDirectory(Path.Combine(Game(root), "mods"), false);
        string directory = SafeDirectory(mod.Directory, false);
        if (!String.Equals(Path.GetDirectoryName(directory), mods, IgnoreCase) || !Directory.Exists(directory)) throw new IOException("已装目录发生变化，请刷新列表。");
        if (mod.Protected || Inspect(directory, null, false).Protected) throw new IOException("面板桥接 Mod 受保护。");
        return directory;
    }

    public static void SetEnabled(string root, ManagedIsaacMod mod, bool enable)
    {
        string marker = Path.Combine(Existing(root, mod), "disable.it");
        if (enable) File.Delete(marker);
        else if (!File.Exists(marker)) using (new FileStream(marker, FileMode.CreateNew)) { }
    }

    public static string Uninstall(string root, ManagedIsaacMod mod)
    {
        string directory = Existing(root, mod);
        // Existing validates the direct child, every ancestor and the protected bridge.
        foreach(string entry in Tree(directory,true))
            if((File.GetAttributes(entry)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Mod 内含目录链接，已阻止递归删除。");
        directory=Existing(root,mod);
        try{Directory.Delete(directory,true);}
        catch(IOException error){throw new IOException("Mod 文件正被游戏占用，请先关闭游戏后再卸载",error);}
        catch(UnauthorizedAccessException error){throw new IOException("Mod 文件正被游戏占用，请先关闭游戏后再卸载",error);}
        return directory;
    }

    public static ManagedIsaacMod[] Installed(string root, string log)
    {
        if (!GameInstallation.Valid(root)) return new ManagedIsaacMod[0];
        string mods = SafeDirectory(Path.Combine(Game(root), "mods"), false);
        if (!Directory.Exists(mods)) return new ManagedIsaacMod[0];
        var latest = ReadStartupLog(log);
        var result = new List<ManagedIsaacMod>();
        foreach (var dir in Directory.EnumerateDirectories(mods))
        {
            try
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) == 0) result.Add(Inspect(dir, latest.Errors, false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return result.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    static string ReadSmall(string path, int max)
    {
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return "";
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var reader = new StreamReader(stream))
        {
            char[] chars = new char[max];
            return new String(chars, 0, reader.ReadBlock(chars, 0, max));
        }
    }

    static XElement ReadModMetadata(string directory)
    {
        string xml = ReadSmall(Path.Combine(directory, "metadata.xml"), TextLimit);
        if (xml.Length == 0) return null;
        using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = TextLimit }))
        {
            var metadata = XDocument.Load(reader).Root;
            if (metadata == null || metadata.Name.LocalName != "metadata") throw new InvalidDataException("metadata.xml 根节点无效。");
            return metadata;
        }
    }

    static ManagedIsaacMod Inspect(string directory, IEnumerable<string> logs, bool requireMetadata)
    {
        string name = Path.GetFileName(directory);
        var info = new ManagedIsaacMod { EnglishName = name, Directory = directory, Enabled = !File.Exists(Path.Combine(directory, "disable.it")), Protected = Bridge(name) };
        try
        {
            var metadata = ReadModMetadata(directory);
            if (metadata != null)
            {
                info.EnglishName = (string)metadata.Element("name") ?? name;
                info.Id = ((string)metadata.Element("directory") ?? "").Trim();
                info.WorkshopId = ((string)metadata.Element("id") ?? "").Trim();
                if (!WorkshopIdValid(info.WorkshopId)) info.WorkshopId = "";
                info.Description = CleanDescription((string)metadata.Element("description"));
                info.Author = (string)metadata.Element("author") ?? "";
                info.Version = (string)metadata.Element("version") ?? "";
                info.Protected |= Bridge(info.Id) || Bridge(info.EnglishName);
            }
            else if (requireMetadata) throw new InvalidDataException("Mod 根目录缺少 metadata.xml。");
        }
        catch (XmlException ex)
        {
            if (requireMetadata) throw new InvalidDataException("无法读取 Mod 的 metadata.xml。", ex);
            info.Description = "无法解析此 Mod 的 metadata.xml。";
        }
        catch (InvalidDataException) { if (requireMetadata) throw; }

        bool anyScript = false, anyMedia = false, allMedia = true, plus = false, rep = false, legacy = false;
        int inspected = 0, scriptBudget = 3 * TextLimit;
        string entry = Path.Combine(directory, "main.lua");
        bool hasEntry = File.Exists(entry);
        if (hasEntry)
        {
            string lua = LuaCode(ReadSmall(entry, TextLimit));
            info.RequiresExtension = HasRequiredExtensionGuard(lua);
            info.OptionalExtension = ExtensionReference.IsMatch(lua);
        }
        foreach (string path in Tree(directory, requireMetadata))
        {
            if (++inspected > EntryLimit) { allMedia = false; break; }
            if (Directory.Exists(path)) continue;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            string relative = path.Substring(directory.Length + 1);
            if (ext == ".lua")
            {
                anyScript = true;
                if (scriptBudget <= 0) continue;
                string raw = ReadSmall(path, Math.Min(scriptBudget, TextLimit));
                string lua = LuaCode(raw);
                scriptBudget -= Math.Min(scriptBudget, TextLimit / 64 + raw.Length);
                plus |= Regex.IsMatch(lua, @"\bREPENTANCE_PLUS\b");
                rep |= Regex.IsMatch(lua, @"\bREPENTANCE\b");
                legacy |= LuaRepGuard.IsMatch(lua);
                info.OptionalExtension |= ExtensionReference.IsMatch(lua);
                if (!hasEntry) info.RequiresExtension |= HasRequiredExtensionGuard(lua);
            }
            bool resourceMedia = (relative.StartsWith("resources\\", IgnoreCase) || relative.StartsWith("resources-dlc3\\", IgnoreCase)) && MediaExtensions.Contains(ext);
            anyMedia |= resourceMedia;
            allMedia &= resourceMedia || (!relative.Contains("\\") && (ext == ".md" || ext == ".txt" || new[] { "metadata.xml", "disable.it", "preview.png", "LICENSE" }.Contains(relative, StringComparer.OrdinalIgnoreCase)));
        }
        info.PlusOnly = plus && !rep;
        info.LegacyGuard = legacy && !plus;
        info.MediaOnly = !anyScript && anyMedia && allMedia;
        if (logs != null) info.LogError = FindModLogLine(logs, directory);
        return info;
    }
}
