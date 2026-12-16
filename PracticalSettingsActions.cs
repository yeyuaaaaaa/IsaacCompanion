using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly HashSet<string> pendingSnapshots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    AutomaticSaveSnapshots AutoSnapshots { get { return new AutomaticSaveSnapshots(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups")); } }
    async void QueueAutomaticSnapshot(string path)
    {
        if (!observeGame || String.IsNullOrEmpty(path) || !File.Exists(path) || !pendingSnapshots.Add(path)) return;
        try { await Task.Run(() => AutoSnapshots.Capture(path)); }
        catch (IOException) { }
        catch (InvalidDataException) { }
        catch (UnauthorizedAccessException) { }
        finally { pendingSnapshots.Remove(path); }
    }
    void StartAutomaticSnapshots()
    {
        string game = ModGameRoot();
        for (int i = 1; i <= 3; i++) QueueAutomaticSnapshot(GameInstallation.Save(game, i));
    }
    Control PracticalSettingsButtons()
    {
        DungeonButton restore = new DungeonButton { Width = 154, Height = 32 }, reset = new DungeonButton { Width = 154, Height = 32 }, restart = new DungeonButton { Width = 126, Height = 32 };
        Style(restore, "恢复最近备份", Glyph.Book); Style(reset, "重置小窗位置", Glyph.Pin); Style(restart, "重启游戏", Glyph.Stairs);
        restore.Click += async delegate {
            string path = ResolveSave();
            try
            {
                var snapshot = AutoSnapshots.List(path).FirstOrDefault();
                if (snapshot == null) { DarkControls.Notice(this, "当前存档没有自动备份。", "恢复备份"); return; }
                if (!ConfirmRisk(this, "恢复最近备份", "将覆盖档 " + (slots.SelectedIndex + 1) + "：" + path + "\r\n备份时间：" + snapshot + "\r\n恢复前会保存当前存档。")) return;
                restore.Enabled = false;
                await Task.Run(() => AutoSnapshots.Restore(snapshot, path, IsIsaacOpen));
                LoadSave(true);
                PostActionFeedback("已恢复最近备份。");
            }
            catch (Exception ex) { DarkControls.Notice(this, ex.Message, "恢复备份"); }
            finally { if (!restore.IsDisposed) restore.Enabled = true; }
        };
        reset.Click += delegate {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            compactAnchor = new Point(area.Left + 24, area.Top + 24);
            compactBounds = new Rectangle(compactAnchor, new Size(CompactPixels(userSettings.CompactWidth), CompactPixels(70)));
            if (compactMode) { Location = compactAnchor; RefreshCompact(); }
            PostActionFeedback("小窗已重置到主屏左上角。");
        };
        restart.Click += async delegate {
            restart.Enabled = false;
            try { await RestartGame(); }
            catch (Exception ex) { DarkControls.Notice(this, ex.Message, "重启游戏"); }
            finally { if (!restart.IsDisposed) restart.Enabled = true; }
        };
        return SettingsSection("实用快捷操作 · 自动备份保留最近 5 份", restore, reset, restart, DiagnosticsButton());
    }
    async Task RestartGame()
    {
        string game = ModGameRoot();
        if (!GameInstallation.Valid(game)) { game = ChooseModGameRoot(); if (game == null) return; }
        var processes = Process.GetProcessesByName("isaac-ng");
        try
        {
            if (processes.Length > 0 && !ConfirmRisk(this, "重启游戏", "将请求正常关闭游戏后重新启动。未保存的本局进度可能受影响。")) return;
            foreach (var process in processes)
                if (!process.HasExited && !String.Equals(Path.GetDirectoryName(process.MainModule.FileName), game, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("正在运行的是另一安装目录中的游戏，请先正常退出。");
            foreach (var process in processes) if (!process.HasExited) process.CloseMainWindow();
            bool exited = await Task.Run(() => { foreach (var process in processes) if (!process.WaitForExit(12000)) return false; return true; });
            if (!exited) throw new IOException("游戏尚未正常退出，请在游戏中保存并退出后再试。");
            Process.Start(new ProcessStartInfo(Path.Combine(game, "isaac-ng.exe")) { WorkingDirectory = game, UseShellExecute = true });
            PostActionFeedback("游戏已重新启动，进入菜单后可重新连接。");
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }
}
