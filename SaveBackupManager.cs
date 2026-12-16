using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

internal sealed class SaveBackupManager
{
    const int MaxSave = 8 * 1024 * 1024;
    const string Format = "ISAAC_PANEL_SNAPSHOT_1";
    readonly string directory;
    public SaveBackupManager(string directory) { this.directory = directory; }

    internal sealed class Snapshot
    {
        public string Path, Note;
        public DateTime Date;
        public int Slot;
        public override string ToString() { return Date.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") + "  ·  " + Note; }
    }

    static bool ValidSlotPath(int slot, string path)
    {
        return slot >= 1 && slot <= 3 && !String.IsNullOrWhiteSpace(path)
            && String.Equals(Path.GetFileName(path), "rep+persistentgamedata" + slot + ".dat", StringComparison.OrdinalIgnoreCase);
    }

    static string SourceKey(string path)
    {
        using (var sha = SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())));
    }

    static byte[] Digest(byte[] bytes) { using (var sha = SHA256.Create()) return sha.ComputeHash(bytes); }

    static byte[] ReadSave(string path)
    {
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var reader = new BinaryReader(file))
        {
            if (file.Length > MaxSave) throw new InvalidDataException("存档超过可备份大小。");
            byte[] bytes = reader.ReadBytes((int)file.Length);
            SaveState.Parse(bytes);
            return bytes;
        }
    }

    public Snapshot Create(int slot, string path, string note)
    {
        if (!ValidSlotPath(slot, path)) throw new InvalidDataException("请选择与存档位匹配的 Repentance+ 长期进度文件。");
        byte[] bytes = ReadSave(path);
        var time = DateTime.UtcNow;
        note = new string((note ?? "").Where(ch => !Char.IsControl(ch)).Take(80).ToArray()).Trim();
        if (note.Length == 0) note = "手动快照";
        Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, "slot" + slot + "-" + time.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture)
            + "-" + Guid.NewGuid().ToString("N") + ".snapshot");
        string temporary = destination + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Format);
                writer.Write(slot);
                writer.Write(time.Ticks);
                writer.Write(SourceKey(path));
                writer.Write(note);
                writer.Write(bytes.Length);
                writer.Write(Digest(bytes));
                writer.Write(bytes);
                writer.Flush();
                stream.Flush(true);
            }
            File.Move(temporary, destination);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        return new Snapshot { Slot = slot, Path = destination, Note = note, Date = time };
    }

    static bool ReadHeader(BinaryReader reader, int slot, string key, out DateTime time, out string note)
    {
        time = DateTime.MinValue; note = "";
        if (reader.ReadString() != Format || reader.ReadInt32() != slot) return false;
        long ticks = reader.ReadInt64();
        if (ticks <= 0 || ticks > DateTime.MaxValue.Ticks || reader.ReadString() != key) return false;
        time = new DateTime(ticks, DateTimeKind.Utc);
        note = reader.ReadString();
        return note.Length <= 80 && !note.Any(Char.IsControl);
    }

    public Snapshot[] List(int slot, string path)
    {
        if (!ValidSlotPath(slot, path) || !Directory.Exists(directory)) return new Snapshot[0];
        string key = SourceKey(path);
        var snapshots = new List<Snapshot>();
        foreach (string file in Directory.EnumerateFiles(directory, "slot" + slot + "-*.snapshot"))
        {
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new BinaryReader(stream, Encoding.UTF8))
                {
                    DateTime time;
                    string note;
                    // Reading a listing does not load the save payload.
                    using (var header = new BinaryReader(new MemoryStream(reader.ReadBytes(512)), Encoding.UTF8))
                        if (ReadHeader(header, slot, key, out time, out note))
                            snapshots.Add(new Snapshot { Slot = slot, Path = file, Note = note, Date = time });
                }
            }
            catch (IOException) { }
            catch (FormatException) { }
            catch (UnauthorizedAccessException) { }
        }
        return snapshots.OrderByDescending(item => item.Date).ToArray();
    }

    public void Restore(Snapshot snapshot, int slot, string path, Func<bool> gameOpen)
    {
        if (snapshot == null || snapshot.Slot != slot || !ValidSlotPath(slot, path)) throw new InvalidDataException("快照与当前存档不匹配。");
        if (gameOpen()) throw new InvalidOperationException("请完全退出游戏后再还原，避免游戏覆盖刚还原的进度。");
        byte[] bytes;
        using (var stream = new FileStream(snapshot.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var reader = new BinaryReader(stream, Encoding.UTF8))
        {
            if (stream.Length > MaxSave + 512) throw new InvalidDataException("快照大小异常。");
            DateTime time;
            string note;
            if (!ReadHeader(reader, slot, SourceKey(path), out time, out note)) throw new InvalidDataException("快照与当前存档不匹配。");
            int size = reader.ReadInt32();
            if (size < 80 || size > MaxSave || stream.Length - stream.Position != size + 32L) throw new InvalidDataException("快照长度异常。");
            byte[] hash = reader.ReadBytes(32);
            bytes = reader.ReadBytes(size);
            if (!hash.SequenceEqual(Digest(bytes))) throw new InvalidDataException("快照校验失败。");
            SaveState.Parse(bytes);
        }
        Create(slot, path, "还原前自动备份");
        string temporary = path + ".panel-restore-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
            if (gameOpen()) throw new InvalidOperationException("检测到游戏已启动，已中止还原。");
            File.Replace(temporary, path, null, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}

internal sealed partial class PanelWindow
{
    DungeonButton SaveBackupButton()
    {
        var button = new DungeonButton();
        Style(button, "存档快照", Glyph.Book);
        button.Click += delegate { ShowSaveBackups(); };
        return button;
    }

    static bool IsIsaacOpen()
    {
        var processes = Process.GetProcessesByName("isaac-ng");
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }

    void ShowSaveBackups()
    {
        try
        {
            int slot = slots.SelectedIndex + 1;
            string path = ResolveSave();
            if (!File.Exists(path) || !String.Equals(Path.GetFileName(path), "rep+persistentgamedata" + slot + ".dat", StringComparison.OrdinalIgnoreCase))
            {
                DarkControls.Notice(this, "请选择与编号匹配的当前长期进度存档。", "存档快照");
                return;
            }
            var manager = new SaveBackupManager(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups"));
            using (var dialog = new DungeonForm { Text = "存档快照 · 存档 " + slot, ClientSize = new Size(570, 350), StartPosition = FormStartPosition.CenterParent,
                BackColor = DungeonTheme.Night, ForeColor = DungeonTheme.Paper, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12) };
                foreach (int size in new[] { 65, 32, 38 }) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, size));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
                layout.Controls.Add(new Label { Text = "长期进度（解锁、收集、通关标记） · 请在退出游戏后还原\r\n" + path,
                    Dock = DockStyle.Fill, AutoEllipsis = true }, 0, 0);
                var note = new TextBox { MaxLength = 80, Dock = DockStyle.Fill, AccessibleName = "快照备注" }; StyleInput(note);
                layout.Controls.Add(note, 0, 1);
                var create = new DungeonButton(); Style(create, "创建快照", Glyph.Book, true);
                layout.Controls.Add(create, 0, 2);
                var list = new ListBox { Dock = DockStyle.Fill, BackColor = DungeonTheme.Surface, ForeColor = DungeonTheme.Paper };
                layout.Controls.Add(list, 0, 3);
                var restore = new DungeonButton(); Style(restore, "还原所选快照", Glyph.Clock);
                layout.Controls.Add(restore, 0, 4);
                Action refresh = delegate {
                    list.Items.Clear(); list.Items.AddRange(manager.List(slot, path));
                    if (list.Items.Count > 0) list.SelectedIndex = 0;
                    restore.Enabled = list.SelectedItem != null;
                };
                list.SelectedIndexChanged += delegate { restore.Enabled = list.SelectedItem != null; };
                create.Click += delegate { TryBackupOperation(dialog, delegate { manager.Create(slot, path, note.Text); note.Clear(); refresh(); }); };
                restore.Click += delegate {
                    var snapshot = list.SelectedItem as SaveBackupManager.Snapshot;
                    if (snapshot == null) return;
                    if (!ConfirmRisk(dialog, "确认还原存档 " + slot, "将覆盖档 " + slot + " 的长期进度，面板会先给当前进度留一个快照。\r\n快照时间与备注 · " + snapshot + "\r\n" + path)) return;
                    TryBackupOperation(dialog, delegate {
                        manager.Restore(snapshot, slot, path, IsIsaacOpen); LoadSave(true); refresh();
                        DarkControls.Notice(dialog, "还原完成。", "存档快照");
                    });
                };
                dialog.Controls.Add(layout); refresh(); dialog.ShowDialog(this);
            }
        }
        catch (IOException ex) { DarkControls.Notice(this, ex.Message, "存档快照"); }
        catch (UnauthorizedAccessException ex) { DarkControls.Notice(this, ex.Message, "存档快照"); }
    }

    static void TryBackupOperation(IWin32Window owner, Action action)
    {
        try { action(); }
        catch (IOException ex) { DarkControls.Notice(owner, ex.Message, "存档快照"); }
        catch (FormatException ex) { DarkControls.Notice(owner, ex.Message, "存档快照"); }
        catch (InvalidDataException ex) { DarkControls.Notice(owner, ex.Message, "存档快照"); }
        catch (InvalidOperationException ex) { DarkControls.Notice(owner, ex.Message, "存档快照"); }
        catch (UnauthorizedAccessException ex) { DarkControls.Notice(owner, ex.Message, "存档快照"); }
    }
}
