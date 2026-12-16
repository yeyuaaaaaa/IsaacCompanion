using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class AutomaticSaveSnapshots
{
    readonly string directory;
    static readonly object Gate = new object();
    const int Limit = 8 * 1024 * 1024;
    public AutomaticSaveSnapshots(string directory) { this.directory = Path.GetFullPath(directory); }
    public sealed class Snapshot
    {
        public string Source { get; set; }
        public string Hash { get; set; }
        public long Time { get; set; }
        public string File;
        public override string ToString() { return new DateTime(Time, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"); }
    }
    static void CheckPath(string path)
    {
        for (var item = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path))); item != null; item = item.Parent)
            if (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("存档或备份目录包含链接。");
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("存档或备份文件包含链接。");
    }
    static bool SaveName(string path)
    {
        string name = Path.GetFileName(path);
        return Enumerable.Range(1,3).Any(i => new[] { "rep+persistentgamedata", "persistentgamedata", "abp_persistentgamedata", "ab_persistentgamedata" }
            .Any(prefix => String.Equals(name, prefix + i + ".dat", StringComparison.OrdinalIgnoreCase)));
    }
    static string Hash(byte[] bytes)
    { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""); }
    static byte[] Read(string path)
    {
        if (!SaveName(path)) throw new InvalidDataException("请选择对应的长期进度存档。");
        CheckPath(path);
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var reader = new BinaryReader(file))
        {
            if (file.Length < 80 || file.Length > Limit) throw new InvalidDataException("存档大小异常。");
            byte[] bytes = reader.ReadBytes((int)file.Length);
            SaveState.Parse(bytes);
            return bytes;
        }
    }
    public Snapshot[] List(string source)
    {
        if (String.IsNullOrWhiteSpace(source) || !Directory.Exists(directory)) return new Snapshot[0];
        source = Path.GetFullPath(source);
        return Directory.EnumerateFiles(directory, "auto-*.zip").Select(ReadInfo).Where(s => s != null && String.Equals(s.Source, source, StringComparison.OrdinalIgnoreCase)).OrderByDescending(s => s.Time).ToArray();
    }
    Snapshot ReadInfo(string file)
    {
        try
        {
            CheckPath(file);
            if (new FileInfo(file).Length > Limit + 65536) return null;
            using (var zip = ZipFile.OpenRead(file))
            {
                var entry = zip.GetEntry("snapshot.json");
                if (entry == null || entry.Length > 8192) return null;
                using (var reader = new StreamReader(entry.Open()))
                {
                    var row = new JavaScriptSerializer().Deserialize<Snapshot>(reader.ReadToEnd());
                    if (row == null || String.IsNullOrEmpty(row.Source) || row.Hash == null || row.Hash.Length != 64 || row.Time <= 0 || row.Time > DateTime.MaxValue.Ticks) return null;
                    row.File = file;
                    return row;
                }
            }
        }
        catch (IOException) { }
        catch (InvalidDataException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        return null;
    }
    public Snapshot Capture(string source)
    {
        lock (Gate)
        {
            source = Path.GetFullPath(source);
            var bytes = Read(source);
            string hash = Hash(bytes);
            var previous = List(source).FirstOrDefault();
            if (previous != null && previous.Hash == hash) return previous;
            CheckPath(Path.Combine(directory, "snapshot.zip"));
            Directory.CreateDirectory(directory);
            var snapshot = new Snapshot { Source = source, Hash = hash, Time = DateTime.UtcNow.Ticks };
            string target = Path.Combine(directory, "auto-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff") + "-" + Guid.NewGuid().ToString("N") + ".zip");
            string temporary = target + ".tmp";
            try
            {
                using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
                {
                    using (var writer = new StreamWriter(zip.CreateEntry("snapshot.json").Open(), new UTF8Encoding(false))) writer.Write(new JavaScriptSerializer().Serialize(snapshot));
                    using (var output = zip.CreateEntry("save.dat", CompressionLevel.Optimal).Open()) output.Write(bytes, 0, bytes.Length);
                }
                File.Move(temporary, target);
                snapshot.File = target;
                // Only rotate automatic snapshots. Manual snapshots are unaffected.
                foreach (string old in Directory.EnumerateFiles(directory, "auto-*.zip").OrderByDescending(File.GetLastWriteTimeUtc).Skip(5))
                { CheckPath(old); File.Delete(old); }
                return snapshot;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
    public void Restore(Snapshot snapshot, string source, Func<bool> gameOpen)
    {
        lock (Gate)
        {
            if (gameOpen()) throw new IOException("请完全退出游戏后恢复存档。");
            source = Path.GetFullPath(source);
            if (snapshot == null || !String.Equals(snapshot.Source, source, StringComparison.OrdinalIgnoreCase) || !SaveName(source) ||
                !String.Equals(Path.GetDirectoryName(Path.GetFullPath(snapshot.File)), directory, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("备份与当前存档不匹配。");
            CheckPath(source); CheckPath(snapshot.File);
            byte[] bytes;
            using (var zip = ZipFile.OpenRead(snapshot.File))
            {
                var entry = zip.GetEntry("save.dat");
                if (entry == null || entry.Length < 80 || entry.Length > Limit) throw new InvalidDataException("备份内容异常。");
                using (var input = new BinaryReader(entry.Open())) bytes = input.ReadBytes(Limit + 1);
                if (bytes.Length != entry.Length || bytes.Length > Limit) throw new InvalidDataException("备份解压长度异常。");
            }
            if (Hash(bytes) != snapshot.Hash) throw new InvalidDataException("备份校验失败。");
            SaveState.Parse(bytes);
            if (File.Exists(source)) Capture(source);
            string temporary = source + ".panel-" + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                if (gameOpen()) throw new IOException("游戏已启动，已中止恢复。");
                if (File.Exists(source)) File.Replace(temporary, source, null); else File.Move(temporary, source);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
