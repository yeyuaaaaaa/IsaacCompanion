using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

internal enum IsaacEdition { Unknown, Unsupported, Repentance, Plus10, Plus13 }

internal static class GameInstallation
{
    static readonly Regex VersionToken = new Regex(@"(?<![\d.])1\.\d+\.\d+(?:\.\d+|[a-z])?(?!\d|\.\d)", RegexOptions.IgnoreCase);
    public static IsaacEdition Classify(string text, string edition)
    {
        Match match = VersionToken.Match(text ?? "");
        if (!match.Success || match.Value == "1.0.0.0") return IsaacEdition.Unknown;
        string token = match.Value.ToLowerInvariant();
        if (token == "1.7.9b" || token == "1.7.9.2" || token == "1.7.9.0" || token == "1.7.9")
            return edition == "plus" ? IsaacEdition.Unsupported : IsaacEdition.Repentance;
        Version version;
        if (!Version.TryParse(token, out version) || version.Major != 1 || version < new Version(1, 9, 7, 10) || edition == "rep" ||
            (edition != "plus" && (version.Minor != 9 || version.Build != 7)))
            return IsaacEdition.Unsupported;
        return version >= new Version(1, 9, 7, 13) ? IsaacEdition.Plus13 : IsaacEdition.Plus10;
    }

    public static string VersionOf(string executable, string title)
    {
        var info = FileVersionInfo.GetVersionInfo(executable);
        foreach (string value in new[] { info.ProductVersion, info.FileVersion, title })
        {
            var match = VersionToken.Match(value ?? "");
            if (match.Success && match.Value != "1.0.0.0") return match.Value;
        }
        return "";
    }

    public static string Documents(bool plus)
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Binding of Isaac Repentance" + (plus ? "+" : ""));
    }

    public static string DetectLog(string root, IsaacEdition edition, DateTime started)
    {
        var plus = Path.Combine(Documents(true), "log.txt");
        var rep = Path.Combine(Documents(false), "log.txt");
        var candidates = new List<string> { plus, rep };
        if (Valid(root)) candidates.Add(Path.Combine(root, "log.txt"));
        if (edition == IsaacEdition.Repentance) candidates.Remove(plus);
        else if (edition == IsaacEdition.Plus10 || edition == IsaacEdition.Plus13) candidates.Remove(rep);
        return candidates.Where(File.Exists).Where(file => File.GetLastWriteTimeUtc(file) >= started)
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() ?? (edition == IsaacEdition.Repentance ? rep : plus);
    }

    public static string LogVersion(string path)
    {
        try
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(file))
                for (int line = 0; line < 160 && !reader.EndOfStream; line++)
                {
                    string text = reader.ReadLine();
                    if (text.IndexOf("Binding of Isaac:", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var match = VersionToken.Match(text);
                    if (match.Success) return match.Value;
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return "";
    }

    public static bool Valid(string directory)
    {
        return !String.IsNullOrWhiteSpace(directory) && File.Exists(Path.Combine(directory, "isaac-ng.exe"));
    }

    static IEnumerable<string> SteamRoots()
    {
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        foreach (string key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam" })
        {
            string root = null;
            try { root = Registry.GetValue(key, "SteamPath", null) as string ?? Registry.GetValue(key, "InstallPath", null) as string; }
            catch (System.Security.SecurityException) { }
            if (!String.IsNullOrEmpty(root)) yield return root;
        }
    }

    static string ReadText(string path)
    {
        try { return File.Exists(path) && new FileInfo(path).Length <= 4 * 1024 * 1024 ? File.ReadAllText(path) : ""; }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
    }

    static IEnumerable<string> SteamLibraries()
    {
        foreach (string steam in SteamRoots().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            yield return steam;
            foreach (Match match in Regex.Matches(ReadText(Path.Combine(steam, "steamapps", "libraryfolders.vdf")), "\"(?:path|[0-9]+)\"\\s+\"([^\"]+)\""))
            {
                string candidate = match.Groups[1].Value.Replace("\\\\", "\\");
                if (Path.IsPathRooted(candidate)) yield return candidate;
            }
        }
    }

    public static string Find(string saved)
    {
        if (Valid(saved)) return saved;
        foreach (string library in SteamLibraries().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string apps = Path.Combine(library, "steamapps");
            Match dir = Regex.Match(ReadText(Path.Combine(apps, "appmanifest_250900.acf")), "\"installdir\"\\s+\"([^\"]+)\"");
            string game = Path.Combine(apps, "common", dir.Success ? dir.Groups[1].Value : "The Binding of Isaac Rebirth");
            if (Valid(game)) return game;
        }
        return null;
    }

    public static string WorkshopCache(string gameRoot, string workshopId)
    {
        if (!ModInstallerService.WorkshopIdValid(workshopId)) return null;
        var libraries = SteamLibraries();
        if (Valid(gameRoot))
        {
            var common = Directory.GetParent(Path.GetFullPath(gameRoot));
            if (common != null && common.Name.Equals("common", StringComparison.OrdinalIgnoreCase) && common.Parent != null &&
                common.Parent.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase) && common.Parent.Parent != null)
                libraries = new[] { common.Parent.Parent.FullName }.Concat(libraries);
        }
        return libraries.Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(x => Path.Combine(x, "steamapps", "workshop", "content", "250900", workshopId)).FirstOrDefault(Directory.Exists);
    }

    static string[] Directories(string path)
    {
        try { return Directory.Exists(path) ? Directory.GetDirectories(path) : new string[0]; }
        catch (IOException) { return new string[0]; }
        catch (UnauthorizedAccessException) { return new string[0]; }
    }

    public static string Save(string root, int slot)
    {
        var paths = new List<string> { Documents(true), Documents(false),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments), "Steam", "CODEX", "250900", "remote"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Goldberg SteamEmu Saves", "250900", "remote"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GSE Saves", "250900", "remote"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GSE Saves", "250900", "remote"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Goldberg SteamEmu Saves", "250900", "remote") };
        if (root != null)
            paths.AddRange(new[] { "", "saves", "OfflineStorage", "Profile", @"Valve\250900\remote" }.Select(dir => Path.Combine(root, dir)));
        var cloudPaths=SteamLibraries().Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(steam=>Directories(Path.Combine(steam,"userdata"))).Select(account=>Path.Combine(account,"250900","remote")).ToArray();
        paths.AddRange(cloudPaths);
        string name = "persistentgamedata" + slot + ".dat";
        string[] names = { name, "rep+" + name, "rep_" + name };
        bool cloud= new[]{Documents(true),Documents(false)}.Any(dir=>Regex.IsMatch(ReadText(Path.Combine(dir,"options.ini")),@"(?im)^\s*SteamCloud\s*=\s*1\s*$"));
        var active=SaveFileLocator.Choose(paths,slot,cloud?cloudPaths:new[]{Documents(true),Documents(false)});
        if (active != null) return active;
        return new[] { Documents(true), Documents(false) }.Select(dir => Path.Combine(dir, "save_backups"))
            .Where(Directory.Exists).SelectMany(dir => Directory.GetFiles(dir, "*.dat"))
            .Where(file => names.Any(expected => file.EndsWith("." + expected, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }
}
