using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class ModProfile
{
    public string Name { get; set; }
    public string Game { get; set; }
    public Dictionary<string, bool> States { get; set; }
    public override string ToString() { return Name; }
}

internal static partial class ModInstallerService
{
    public static ModProfile[] Profiles(string file, string root)
    {
        try
        {
            if (!File.Exists(file) || new FileInfo(file).Length > TextLimit) return new ModProfile[0];
            var rows = new JavaScriptSerializer().Deserialize<ModProfile[]>(File.ReadAllText(file)) ?? new ModProfile[0];
            return rows.Where(p => p != null && p.Name != null && p.States != null && p.States.Count <= EntryLimit &&
                String.Equals(p.Game, Path.GetFullPath(root), IgnoreCase)).OrderBy(p => p.Name).ToArray();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        return new ModProfile[0];
    }
    static void StoreProfiles(string file, ModProfile[] rows)
    {
        if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new IOException("方案文件为链接，无法安全更新。");
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(rows), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temporary, file, null); else File.Move(temporary, file);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public static void SaveProfile(string file, string root, string name)
    {
        root = Game(root);
        name = (name ?? "").Trim();
        if (name.Length == 0 || name.Length > 60 || name.Any(Char.IsControl)) throw new InvalidDataException("方案名请使用 1～60 个可见字符。");
        var entries = Installed(root, null);
        var row = new ModProfile { Name = name, Game = root, States = entries.ToDictionary(m => Path.GetFileName(m.Directory), m => m.Protected || m.Enabled, StringComparer.OrdinalIgnoreCase) };
        // Preserve profiles for other installations when updating this game's list.
        var existing = ReadAllProfiles(file);
        StoreProfiles(file, existing.Where(p => !String.Equals(p.Game, root, IgnoreCase) || !String.Equals(p.Name, name, IgnoreCase)).Concat(new[] { row }).Take(200).ToArray());
    }
    static ModProfile[] ReadAllProfiles(string file)
    {
        if (!File.Exists(file)) return new ModProfile[0];
        if (new FileInfo(file).Length > TextLimit) throw new IOException("方案文件过大。");
        try { return (new JavaScriptSerializer().Deserialize<ModProfile[]>(File.ReadAllText(file)) ?? new ModProfile[0]).Where(p => p != null).ToArray(); }
        catch (ArgumentException ex) { throw new InvalidDataException("方案文件格式异常，请先保留该文件再重试。", ex); }
        catch (InvalidOperationException ex) { throw new InvalidDataException("方案文件格式异常。", ex); }
    }
    public static void DeleteProfile(string file, string root, string name)
    {
        root = Game(root);
        StoreProfiles(file, ReadAllProfiles(file).Where(p => !String.Equals(p.Game, root, IgnoreCase) || !String.Equals(p.Name, name, IgnoreCase)).ToArray());
    }
    public static void ApplyProfile(string root, ModProfile profile)
    {
        root = Game(root);
        if (profile == null || profile.States == null || !String.Equals(profile.Game, root, IgnoreCase)) throw new InvalidDataException("方案与当前游戏目录不匹配。");
        var changes = new List<KeyValuePair<string, byte[]>>();
        try
        {
            foreach (var mod in Installed(root, null))
            {
                bool enable;
                if (!profile.States.TryGetValue(Path.GetFileName(mod.Directory), out enable) && !mod.Protected) continue;
                enable |= mod.Protected;
                string directory = DiagnosticDirectory(root, mod), marker = Path.Combine(directory, "disable.it");
                if (File.Exists(marker) && (File.GetAttributes(marker) & FileAttributes.ReparsePoint) != 0) throw new IOException("禁用标记包含链接。");
                if (File.Exists(marker) && new FileInfo(marker).Length > TextLimit) throw new IOException("禁用标记大小异常。");
                byte[] old = File.Exists(marker) ? File.ReadAllBytes(marker) : null;
                if ((old == null) == enable) continue;
                changes.Add(new KeyValuePair<string, byte[]>(marker, old));
                if (enable) File.Delete(marker); else using (new FileStream(marker, FileMode.CreateNew)) { }
            }
        }
        catch
        {
            foreach (var change in changes.AsEnumerable().Reverse())
            { if (change.Value == null) File.Delete(change.Key); else File.WriteAllBytes(change.Key, change.Value); }
            throw;
        }
    }
}
