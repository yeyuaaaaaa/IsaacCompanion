using System;
using System.IO;
using System.Windows.Forms;
using System.IO.Compression;
using System.Linq;

internal static class V42Checks
{
    public static void Run()
    {
        string temp = Path.Combine(Path.GetTempPath(), "isaac-mod-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string game = Path.Combine(temp, "game");
            Directory.CreateDirectory(game);
            File.WriteAllText(Path.Combine(game, "isaac-ng.exe"), "");
            string zip = Path.Combine(temp, "mod.zip");
            MakeZip(zip, "example-main/../escape.lua");
            ExpectFailure(() => ModInstallerService.PrepareZip(zip));
            File.Delete(zip);
            MakeZip(zip, "example-main/main.lua");
            using (var pending = ModInstallerService.PrepareZip(zip))
            {
                Assert(pending.Info.Warning(IsaacEdition.Repentance).Contains("忏悔+"), "Plus-only decision");
                Assert(pending.Info.Warning(IsaacEdition.Plus10) == "", "Plus compatibility");
                ModInstallerService.Install(game, pending);
                ExpectFailure(() => ModInstallerService.Install(game, pending));
            }
            var mod = ModInstallerService.Installed(game, null).Single();
            Assert(Path.GetFileName(mod.Directory) == "example" && mod.Enabled, "ZIP root and initial state");
            Assert(mod.Description == "简介\n圆括内容 [REP+]\n链接", "Installed Mod description strips Steam BBCode and preserves line breaks and bracketed text");
            string log = Path.Combine(temp, "log.txt");
            File.WriteAllText(log, "[ERR] attempt to index nil\nstack traceback:\n  mods/example/main.lua:12:\n");
            Assert(ModInstallerService.Installed(game, log).Single().LogError.Length > 0, "Log stack association");
            ModInstallerService.SetEnabled(game, mod, false);
            Assert(!ModInstallerService.Installed(game, null).Single().Enabled, "Disable marker");
            ModInstallerService.SetEnabled(game, mod, true);
            string deleted = ModInstallerService.Uninstall(game, mod);
            Assert(!Directory.Exists(deleted) && !Directory.Exists(Path.Combine(game,".isaac-mod-recovery")) && !ModInstallerService.Installed(game, null).Any(), "Permanent uninstall creates no recovery directory");
            Directory.CreateDirectory(Path.Combine(game, "mods", "isaac_panel_19710"));
            var bridge = ModInstallerService.Installed(game, null).Single();
            ExpectFailure(() => ModInstallerService.SetEnabled(game, bridge, false));
            ExpectFailure(() => ModInstallerService.Uninstall(game, bridge));
            CheckInstallationHealth(temp, game);
            var parsed = ModInstallerService.ParseWorkshop("<div class='workshopItem'><a href='https://steamcommunity.com/sharedfiles/filedetails/?id=836319872'><div class='workshopItemTitle'>A &amp; B</div></a><div class='workshopItemAuthorName'>by <a>作者</a></div></div>", 1);
            Assert(parsed.Items.Single().EnglishName == "A & B" && parsed.Items.Single().Author.Contains("作者"), "Workshop fallback parsing");
            var original = parsed.Items.Single();
            var details = ModInstallerService.ParseWorkshopDetail("{\"response\":{\"publishedfiledetails\":[{\"result\":1,\"publishedfileid\":\"836319872\",\"consumer_app_id\":250900,\"title\":\"Test\",\"description\":\"[H2]Title[/H2]\\n[b][url=https://example.com]Read more[/url][/b] [RP]\\n[img]https://example.com/p.png[/img]\"}]}}", original);
            Assert(details.Description == "Title\nRead more [RP]", "Workshop detail strips Steam BBCode");
            var summary = ModInstallerService.ParseWorkshop("<div><a href='https://steamcommunity.com/sharedfiles/filedetails/?id=836319872'>Example</a><div class='workshopItemDescription'>[b]Summary[/b]<br>[i]第二行[/i]</div></div>", 1);
            Assert(summary.Items.Single().Description == "Summary\n第二行", "Workshop summary preserves text and line breaks");
            var urls = ModInstallerService.DownloadRoutes(new Uri("https://github.com/example/project/archive/main.zip"), "https://mirror.example/");
            Assert(urls.Length == 5 && urls[0].Host == "mirror.example" && urls[1].Host == "github.com", "Mirror ordering");
        }
        finally { Directory.Delete(temp, true); }
        Console.WriteLine("Mod installer, compatibility, log association and Workshop parser checks passed");
    }

    static void CheckInstallationHealth(string temp, string game)
    {
        string mods = Path.Combine(game, "mods");
        string example = Path.Combine(mods, "diagnosis");
        Directory.CreateDirectory(example);
        File.WriteAllText(Path.Combine(example, "metadata.xml"), "<metadata><name>Diagnosis</name><description>Works with REPENTOGON</description></metadata>");
        string main = Path.Combine(example, "main.lua");
        File.WriteAllText(main, "-- if not REPENTOGON then return end\nif REPENTOGON then print('extra') end\nModConfigMenu.AddText('test', 'test', 'test')");
        Directory.CreateDirectory(Path.Combine(mods, "ISAAC_PANEL_test"));
        Directory.CreateDirectory(Path.Combine(mods, "IsaacCompanionBridge"));
        var all = ModInstallerService.Installed(game, null);
        var item = all.Single(x => x.Directory == example);
        Assert(item.Compatibility(IsaacEdition.Plus10) == "适配双版本 · 可选 REPENTOGON" && item.Warning(IsaacEdition.Plus10) == "", "Optional REPENTOGON is not a hard dependency");
        Assert(all.Count(x => x.Protected && x.Compatibility(IsaacEdition.Repentance) == "内置核心桥接 · 双版本适配") == 3, "Both bridge folder conventions");
        File.WriteAllText(main, "local function optional() if not REPENTOGON then return end end");
        Assert(!ModInstallerService.Installed(game, null).Single(x => x.Directory == example).RequiresExtension, "Early return inside an optional helper");
        File.WriteAllText(main, "if not REPENTOGON then\nprint('missing')\nreturn\nend\nModConfigMenu.AddText('test', 'test', 'test')");
        Assert(ModInstallerService.Installed(game, null).Single(x => x.Directory == example).RequiresExtension, "Hard REPENTOGON startup guard");

        string options = Path.Combine(temp, "options.ini"), log = Path.Combine(temp, "health-log.txt");
        string marker = Path.Combine(example, "disable.it");
        const string original = "[Options]\r\nEnableMods = 0  \r\nMusicVolume=0.5\r\n";
        File.WriteAllText(options, original, new System.Text.UTF8Encoding(true));
        File.WriteAllText(marker, "");
        File.WriteAllText(log, "[INFO] - timeBeginPeriod( 1 )\n[ERR] mods/diagnosis/main.lua:12: previous startup\n[INFO] - timeBeginPeriod( 1 )\n[INFO] - Running Lua Script: mods/diagnosis-other/main.lua\n");
        var health = ModInstallerService.TestModInstallation(game, new[] { item }, options, log, true).Single();
        Assert(health.CanRepair && health.Worst == ModCheckLevel.Error && health.Report.Contains("Mod Config Menu"), "Disabled switches and missing menu dependency");
        Assert(!health.Report.Contains("previous startup"), "Ignore earlier session errors");
        ModInstallerService.RepairModInstallation(game, health);
        Assert(!File.Exists(marker) && File.ReadAllText(options) == original.Replace(" = 0", " = 1"), "Repair preserves unrelated options and removes disable marker");
        Assert(File.ReadAllBytes(options).Take(3).SequenceEqual(new byte[] { 239, 187, 191 }) && Directory.GetFiles(temp, "options.ini.isaac-panel-*.bak").Length == 1, "Repair retains UTF-8 BOM and keeps a backup");
        health = ModInstallerService.TestModInstallation(game, new[] { item }, options, log, true).Single();
        Assert(health.Worst == ModCheckLevel.Warning && health.Report.Contains("未找到此 Mod"), "Bridge alone cannot verify this Mod ran");
        string mcm = Path.Combine(mods, "modconfigmenu");
        Directory.CreateDirectory(mcm);
        File.WriteAllText(Path.Combine(mcm, "metadata.xml"), "<metadata><name>Mod Config Menu Pure</name></metadata>");
        File.WriteAllText(Path.Combine(mcm, "main.lua"), "ModConfigMenu = {}");
        File.AppendAllText(log, "[INFO] - Running Lua Script: mods/diagnosis/main.lua\n[ERR] mods/diagnosis/content/items.xml invalid\n");
        health = ModInstallerService.TestModInstallation(game, new[] { item }, options, log, true).Single();
        Assert(health.Worst == ModCheckLevel.Error && health.Report.Contains("items.xml invalid"), "Current Mod non-Lua error");
        File.AppendAllText(log, "[INFO] - timeBeginPeriod( 1 )\n[INFO] - Running Lua Script: mods/diagnosis/main.lua\n");
        health = ModInstallerService.TestModInstallation(game, new[] { item }, options, log, true).Single();
        Assert(health.Worst == ModCheckLevel.Warning && health.Report.Contains("此 Mod 要求 REPENTOGON"), "Hard guard still needs runtime extension confirmation");
        File.WriteAllText(main, "if REPENTOGON then print('extra') end\nModConfigMenu.AddText('test', 'test', 'test')");
        health = ModInstallerService.TestModInstallation(game, new[] { item }, options, log, true).Single();
        Assert(health.Worst == ModCheckLevel.Ok, "Installed menu and matching script launch without logged errors");
        string nested = Path.Combine(mods, "nested");
        Directory.CreateDirectory(Path.Combine(nested, "wrapper"));
        File.Copy(Path.Combine(example, "metadata.xml"), Path.Combine(nested, "wrapper", "metadata.xml"));
        File.WriteAllText(Path.Combine(nested, "disable.it"), "");
        health = ModInstallerService.TestModInstallation(game, new[] { new ManagedIsaacMod { Directory = nested } }, options, log, false).Single();
        Assert(!health.CanRepair && health.Report.Contains("多层嵌套"), "Nested ZIP structure is reported and cannot be activated by repair");
    }

    public static void CheckInstalledActions()
    {
        string game = Path.Combine(Path.GetTempPath(), "isaac-health-ui-" + Guid.NewGuid().ToString("N"));
        string mod = Path.Combine(game, "mods", "fixture");
        Directory.CreateDirectory(mod);
        try
        {
            File.WriteAllText(Path.Combine(game, "isaac-ng.exe"), "");
            File.WriteAllText(Path.Combine(mod, "metadata.xml"), "<metadata><name>Fixture</name></metadata>");
            File.WriteAllText(Path.Combine(mod, "main.lua"), "print('test')");
            string disabled = Path.Combine(mod, "disable.it");
            File.WriteAllText(disabled, "");
            using (var preferences = new UserSettings(game))
            using (var host = new Form { ClientSize = new System.Drawing.Size(610, 480) })
            using (var panel = new ModManagerPage(() => game, () => game, () => null, () => IsaacEdition.Unsupported, () => false, preferences, _ => { }))
            {
                host.Controls.Add(panel);
                panel.Dock = DockStyle.Fill;
                host.Show();
                var buttons = Descendants(panel).OfType<DungeonButton>().ToDictionary(x => x.Text);
                buttons["已装管理"].PerformClick();
                WaitFor(() => buttons["测试安装"].Visible && buttons["测试安装"].Enabled);
                var batch = buttons["一键体检全部"];
                Assert(batch.Visible && batch.Parent.ClientRectangle.Contains(batch.Bounds), "Batch check button fits the toolbar");
                if (PreviewDesktop.IsPrivate)
                    using (var picture = new System.Drawing.Bitmap(host.Width, host.Height))
                    {
                        host.DrawToBitmap(picture, new System.Drawing.Rectangle(System.Drawing.Point.Empty, picture.Size));
                        picture.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"previews","v44-mod-profiles.png"));
                    }
                RunHealthDialog(host, batch, "全部 Mod 体检", false);
                WaitFor(() => buttons["测试安装"].Enabled);
                RunHealthDialog(host, buttons["测试安装"], "测试安装 · Fixture", true);
                WaitFor(() => !File.Exists(disabled) && buttons["测试安装"].Enabled);
                Assert(!File.Exists(disabled), "One-click UI repair removed the disable marker in the fixture");
                CheckNoticeFocus(host);
            }
        }
        finally { ModInstallerService.CleanTemp(game); }
        Console.WriteLine("Mod manager batch check, single check and repair UI passed on an isolated desktop");
    }

    static void RunHealthDialog(Form host, DungeonButton button, string title, bool repair)
    {
        bool found = false, correct = false, cleanSelection = false;
        using (var timer = new Timer { Interval = 20 })
        {
            timer.Tick += delegate
            {
                var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x != host && x.Visible);
                if (dialog == null) return;
                timer.Stop();
                found = true;
                var repairButton = Descendants(dialog).OfType<DungeonButton>().FirstOrDefault(x => x.Text == "一键修复并启用");
                var report = Descendants(dialog).OfType<TextBox>().Single();
                cleanSelection = ReportOpensWithoutSelection(dialog, report, "关闭");
                correct = dialog.Text == title && report.Text.Contains("禁用") && (repairButton != null) == repair;
                if (!correct) Console.WriteLine("Unexpected modal: " + dialog.Text + " / " + report.Text);
                if (repair && correct) ClickHealthButton(repairButton);
                else dialog.Close();
            };
            timer.Start();
            ClickHealthButton(button);
            try { WaitFor(() => found && button.Enabled); } catch { Console.WriteLine(title + " found=" + found + " enabled=" + button.Enabled + " tagged=" + String.Join(" | ", Descendants(host).OfType<Label>().Select(x => x.Text))); throw; }
        }
        Assert(correct, "Health dialog content and repair action: " + title);
        Assert(cleanSelection, "Health dialog opens with focus on Close and supports manual selection: " + title);
    }

    static bool ReportOpensWithoutSelection(Form dialog, TextBox report, string closeText)
    {
        var close = Descendants(dialog).OfType<DungeonButton>().Single(x => x.Text == closeText);
        bool clean = report.ReadOnly && !report.TabStop && report.SelectionStart == 0 && report.SelectionLength == 0 && dialog.ActiveControl == close;
        report.Select(0, 2);
        return clean && report.SelectedText == report.Text.Substring(0, 2);
    }

    static void CheckNoticeFocus(Form host)
    {
        bool correct = false;
        using (var timer = new Timer { Interval = 20 })
        {
            timer.Tick += delegate
            {
                var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x != host && x.Visible);
                if (dialog == null) return;
                timer.Stop();
                var report = Descendants(dialog).OfType<TextBox>().Single();
                correct = ReportOpensWithoutSelection(dialog, report, "取消");
                ClickHealthButton(Descendants(dialog).OfType<DungeonButton>().Single(x => x.Text == "取消"));
            };
            timer.Start();
            Assert(DarkControls.Notice(host, "测试 Mod 兼容性", "Mod 兼容性确认", true) == DialogResult.No && correct,
                "Mod compatibility notice opens without selecting text");
        }
    }

    static System.Collections.Generic.IEnumerable<Control> Ancestors(Control child) { for (Control item = child; item != null; item = item.Parent) yield return item; }

    static void ClickHealthButton(DungeonButton button)
    {
        Assert(button.Visible && button.Enabled, "Health action is available: " + button.Text + " visible=" + button.Visible + " enabled=" + button.Enabled + " ancestors=" + String.Join(",", Ancestors(button).Select(x => x.GetType().Name + ":" + x.Visible + "/" + x.Enabled)));
        typeof(Button).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(button, new object[] { EventArgs.Empty });
    }

    static void WaitFor(Func<bool> done)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && elapsed.ElapsedMilliseconds < 4000) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
        Assert(done(), "Timed out waiting for the Mod Manager action");
    }

    public static void LiveWorkshop()
    {
        var first = ModInstallerService.SearchWorkshopAsync("External Item Descriptions").GetAwaiter().GetResult();
        var second = ModInstallerService.SearchWorkshopAsync("External Item Descriptions", 2).GetAwaiter().GetResult();
        Assert(first.HasNext && second.Items.Length > 0 && first.Items.First().WorkshopId != second.Items.First().WorkshopId, "Workshop pagination");
        var eid = first.Items.FirstOrDefault(x => x.WorkshopId == "836319872") ?? ModInstallerService.Featured[0];
        var details = ModInstallerService.WorkshopDetailAsync(eid).GetAwaiter().GetResult();
        Assert(details.FileSize > 0 && details.Description.Length > 0 && details.UpdatedUtc != DateTime.MinValue, "Workshop public details");
        Console.WriteLine("Steam Workshop live search, pagination and public detail passed: " + first.Items.Length + " + " + second.Items.Length + " results");
    }

    public static void CheckLayout(ModManagerPage page)
    {
        var buttons = Descendants(page).OfType<DungeonButton>().Where(button => button.Visible).ToArray();
        Assert(buttons.Any(x => x.Text == "一键下载并安装") && buttons.Any(x => x.Text == "导入本地 .zip"), "Mod actions visible: " + String.Join(", ", buttons.Select(x => x.Text)) + " page " + page.Visible + " detail " + Descendants(page).OfType<TextBox>().Last().Text + " list " + Descendants(page).OfType<ListBox>().Single().SelectedIndex + " all buttons " + String.Join(", ", Descendants(page).OfType<DungeonButton>().Select(x => x.Text + "=" + x.Bounds)));
        foreach (var button in buttons)
            Assert(button.Kind != DungeonButtonKind.Navigation && button.Parent.ClientRectangle.Contains(button.Bounds) && button.Width >= TextRenderer.MeasureText(button.Text, DungeonTheme.RailType).Width + 18, "Mod action fits: " + button.Text + " " + button.Bounds + " in " + button.Parent.ClientRectangle);
    }

    static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    static void MakeZip(string path, string script)
    {
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("example-main/metadata.xml").Open()))
                writer.Write("<metadata><name>Example</name><version>1.0</version><description><![CDATA[[h1]简介[/h1]\n[b][u][i]圆括内容[/i][/u][/b] [REP+]\n[url=https://example.com]链接[/url][img]\nart.png\n[/img]]]></description></metadata>");
            using (var writer = new StreamWriter(zip.CreateEntry(script).Open()))
                writer.Write("if REPENTANCE_PLUS then print('ok') end");
        }
    }

    static void ExpectFailure(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        catch (InvalidDataException) { return; }
        throw new Exception("Expected Mod operation to be rejected.");
    }
    static void Assert(bool yes, string name) { if (!yes) throw new Exception("Mod manager: " + name); }
}
