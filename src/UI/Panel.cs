using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed partial class PanelWindow : DungeonForm
{
    const string BridgeName = "isaac_panel_19710";
    string gameVersion = "", bridgeEdition = "";
    IsaacEdition Edition { get { return GameInstallation.Classify(gameVersion, bridgeEdition); } }
    bool DeploymentPending { get { return restartPending; } }
    const string Marker = "[IsaacPanel] ";
    readonly Catalog catalog = Catalog.Installed;
    readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer();
    readonly Label status = new Label(), saveStatus = new Label(), runStatus = new Label();
    readonly DungeonButton connect = new DungeonButton();
    readonly DungeonButton[] switches = new DungeonButton[9];
    readonly int[] bits = { 1, 2, 128, 4, 8, 16, 0, 0, 64 };
    readonly string[] features = { "无限生命", "无限护盾", "一击必杀", "无限硬币", "无限炸弹", "无限钥匙", "超级攻速", "超级移速", "主动道具自动充能" };
    readonly ComboBox kinds = new DungeonComboBox(), filters = new DungeonComboBox(), slots = new DungeonComboBox();
    readonly TextBox query = new TextBox();
    readonly DataGridView library = Grid(), todays = Grid();
    readonly CheckBox pin = new CheckBox();
    readonly string docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Binding of Isaac Repentance+");
    string root, playLog, nonce = "", manualSave, currentSave, logRemainder = "";
    bool linked, ready, soundPlayed, readingInitialLog;
    bool restartPending, bridgeLoaded, bridgeRunActive, bridgeSoloOnly;
    string connectionError;
    long logOffset;
    int pid, tick, revision, confirmedRevision, mask, pace, cycles;
    bool libraryDirty, rebuildingLibraryGrid;
    readonly System.Collections.Generic.Dictionary<int, int> liveItemLocks = new System.Collections.Generic.Dictionary<int, int>();
    DateTime saveStamp, lastResolve, logBorn, gameStarted;
    SaveState save;
    RunState run;

    public PanelWindow() : this(true) {}

    readonly bool observeGame;

    internal PanelWindow(bool observeGame)
    {
        this.observeGame = observeGame;
        Text = CompanionRelease.Title;
        StartPosition = FormStartPosition.CenterScreen;
        InitializePreferences(observeGame);
        ReloadSprites();
        Disposed += delegate { sprites.Dispose(); voice.Dispose(); };
        BuildDungeonShell();
        ApplyPreferences();
        InitializeModifierHotkeys();
        AttachWindowLayoutSettings();
        InitializeSessionNavigation();
        RefreshConnectionState();
        InitializeSaveReload();
        playLog = Path.Combine(docs, "log.txt");
        if (observeGame)
        {
            ScanModSources(GameInstallation.Find(userSettings.GameDirectory), false);
            pulse.Interval = 550;
            pulse.Tick += delegate { Poll(); };
            pulse.Start();
            Shown += delegate { StartAutomaticSnapshots(); Poll(); if (!userSettings.HasShownQuickGuide) BeginInvoke((Action)ShowQuickGuide); };
        }
        FormClosing += delegate { pulse.Stop(); ClearGrant(""); mask = pace = fireRate = 0; if (linked) { try { Send(); } catch (IOException) {} catch (UnauthorizedAccessException) {} } };
    }

    Panel CreateTrainer()
    {
        var page = Page();
        page.AutoScroll = true;
        var stack = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 5, Margin = Padding.Empty };
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 312));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        var notes = new Label { Text = "连接桥接并进入单人局后，即可点击卡片启用。", ForeColor = DungeonTheme.Muted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        var board = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, Margin = new Padding(0, 1, 0, 1), Padding = Padding.Empty };
        for (int i = 0; i < 3; i++)
        {
            board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            board.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        }
        for (int i = 0; i < switches.Length; i++)
        {
            int index = i;
            var button = new DungeonButton { Dock = DockStyle.Fill, Margin = new Padding(2, 2, 4, 4), Text = features[i],
                Kind = DungeonButtonKind.Card, Emblem = FeatureEmblems[i], Accent = FeatureAccents[i], BackColor = DungeonTheme.Surface };
            switches[i] = button;
            button.Click += delegate { ToggleModifier(index); };
            board.Controls.Add(ModifierBadge(button, i), i % 3, i / 3);
        }
        var footer = BuildTrainerFooter();
        stack.Controls.Add(PageTitle("修改器", Glyph.Heart), 0, 0);
        stack.Controls.Add(notes, 0, 1);
        stack.Controls.Add(board, 0, 2);
        stack.Controls.Add(BuildTestActions(), 0, 3);
        stack.Controls.Add(footer, 0, 4);
        page.Controls.Add(stack);
        RefreshSwitches();
        return page;
    }

    static DataGridView Grid()
    {
        return DarkControls.Grid(new BufferedGrid { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells, BorderStyle = BorderStyle.None });
    }

    void Columns(DataGridView grid, string one, string two, string three)
    {
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = DungeonTheme.Night;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = DungeonTheme.Linen;
        grid.ColumnHeadersDefaultCellStyle.Font = DungeonTheme.RailType;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(9, 0, 3, 0);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 35;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = DungeonTheme.Edge;
        grid.DefaultCellStyle.BackColor = DungeonTheme.TableBase;
        grid.DefaultCellStyle.ForeColor = DungeonTheme.Linen;
        grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.DefaultCellStyle.Padding = new Padding(10, 5, 8, 5);
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.SelectionBackColor = DungeonTheme.TableSelection;
        grid.DefaultCellStyle.SelectionForeColor = DungeonTheme.Linen;
        grid.AlternatingRowsDefaultCellStyle.BackColor = DungeonTheme.TableAlternate;
        grid.RowTemplate.MinimumHeight = 40;
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = one, MinimumWidth = 125, FillWeight = 55 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = two, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 68 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = three, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 32 });
    }

    Panel CreateRun()
    {
        var page = Page();
        var pane = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
        pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int height in new[] { 53, 155, 83, 40, 30 }) pane.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        pane.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        runStatus.Text = "等待游戏内数据。连接桥接后进入一局。";
        runStatus.Dock = DockStyle.Fill;
        runStatus.ForeColor = DungeonTheme.Muted;
        runStatus.TextAlign = ContentAlignment.MiddleLeft;
        Columns(todays, "可尝试的目标", "解锁条件", "进度／路线前提");
        runHeading = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        guideHeading = PageTitle("本局可做", Glyph.Stairs);
        marksHeading = PageTitle("路线与通关标记", Glyph.Pin);
        summaryHeading = PageTitle("本局结算", Glyph.Book);
        runHeading.Controls.AddRange(new[] { guideHeading, marksHeading, summaryHeading });
        pane.Controls.Add(runHeading, 0, 0);
        runVitals = BuildRunVitals();
        pane.Controls.Add(runVitals, 0, 1);
        BuildRunContent(pane);
        page.Controls.Add(pane);
        return page;
    }

    Panel CreateLibrary()
    {
        var page = Page();
        var pane = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
        pane.RowStyles.Add(new RowStyle(SizeType.AutoSize)); pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); pane.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        var search = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoSize = true, Padding = new Padding(0, 2, 0, 0) };
        kinds.DropDownStyle = filters.DropDownStyle = slots.DropDownStyle = ComboBoxStyle.DropDownList;
        kinds.Items.AddRange(new object[] { "成就", "收集道具", "角色", "饰品", "卡牌与符文", "魂石" });
        slots.Items.AddRange(new object[] { "存档 1", "存档 2", "存档 3" });
        kinds.Width = 105; filters.Width = 114; slots.Width = 90; query.Width = 142;
        foreach (var input in new Control[] { kinds, filters, slots, query }) StyleInput(input);
        kinds.SelectedIndex = slots.SelectedIndex = 0;
        UpdateLibraryFilters();
        var browse = new DungeonButton(); Style(browse, "选择存档文件", Glyph.Book);
        search.Controls.Add(kinds);
        search.Controls.Add(librarySources);
        librarySources.Changed += ShowLibrary;
        search.Controls.Add(BuildCollectionFilter());
        search.Controls.Add(new Label { Text = "搜索", AutoSize = true, ForeColor = DungeonTheme.Muted, Margin = new Padding(6, 6, 0, 0) });
        search.Controls.Add(query);
        search.Controls.Add(libraryQuickFilters);
        search.Controls.Add(libraryResultCount);
        search.Controls.Add(browse);
        search.Controls.Add(BuildGalleryToggle(false));
        kinds.SelectedIndexChanged += delegate { UpdateLibraryFilters(); ShowLibrary(); };
        filters.SelectedIndexChanged += delegate { OnLibraryDropdownChanged(); };
        libraryQuickFilters.Changed += OnLibraryQuickFilterChanged;
        query.TextChanged += delegate { if (!synchronizingLibraryFilters) ShowLibrary(); };
        slots.SelectedIndexChanged += delegate { manualSave = null; ResetTrackingForSlot(); LoadSave(true); };
        browse.Click += delegate {
            using (var dialog = new OpenFileDialog { Title = "选择 persistentgamedata 存档", Filter = "以撒存档 (*.dat)|*.dat", CheckFileExists = true })
                if (dialog.ShowDialog(this) == DialogResult.OK) { manualSave = dialog.FileName; LoadSave(true); }
        };
        saveStatus.Dock = DockStyle.Fill; saveStatus.TextAlign = ContentAlignment.MiddleLeft; saveStatus.AutoEllipsis = false; saveStatus.ForeColor = DungeonTheme.Muted;
        Columns(library, "名称", "解锁条件／说明", "存档状态");
        pane.Controls.Add(BuildLibraryHeading(), 0, 0);
        pane.Controls.Add(search, 0, 1);
        AddTrackingControl(pane);
        pane.Controls.Add(BuildGalleryHost(library, false), 0, 3);
        RefreshGalleryView(false);
        BuildItemLookup(pane);
        page.Controls.Add(pane);
        return page;
    }

    void Locate()
    {
        int nextPid = 0;
        string nextVersion = "";
        string nextRoot = null;
        DateTime nextStarted = DateTime.MinValue;
        foreach (var process in Process.GetProcessesByName("isaac-ng"))
        using (process)
        {
            try {
                string executable = process.MainModule.FileName;
                string directory = Path.GetDirectoryName(executable);
                nextVersion = process.Id == pid && gameVersion.Length > 0 ? gameVersion : GameInstallation.VersionOf(executable, process.MainWindowTitle);
                DateTime started = process.StartTime.ToUniversalTime();
                nextRoot = directory;
                nextPid = process.Id;
                nextStarted = started;
            } catch (System.ComponentModel.Win32Exception) {} catch (InvalidOperationException) {}
        }
        if (nextPid != 0) gameVersion = nextVersion;
        if (pid != nextPid || gameStarted != nextStarted)
        {
            gameStarted = nextStarted;
            bridgeEdition = "";
            playLog = GameInstallation.DetectLog(nextRoot, Edition, nextStarted);
            nativeSafetyMode = "";
            restartPending = bridgeLoaded = bridgeRunActive = bridgeSoloOnly = false;
            connectionError = null;
            liveItemLocks.Clear(); libraryDirty = true;
            ClearRoomTools();
            ResetAdvancedBridge();
            if (nextRoot != null) ScanModSources(nextRoot, true);
            roomSnapshot = null; baselineSave = null; baselinePath = null;
            liveItemTypes.Clear(); grantCatalogDirty = true; grantRunKey = ""; ClearGrant("");
            pid = nextPid; linked = ready = false; run = null; logOffset = 0; logRemainder = ""; mask = pace = fireRate = 0;
            if (nextRoot != null && root != nextRoot) { root = nextRoot; ReloadSprites(); lastResolve = DateTime.MinValue; LoadSave(true); }
            ShowRun(); RefreshSwitches();
        }
    }

    string ModDirectory { get { return Path.Combine(root, "mods", BridgeName); } }
    void Connect()
    {
        Locate();
        connectionError = null;
        if (pid == 0)
        {
            root = GameInstallation.Find(userSettings.GameDirectory);
            if (root == null)
            {
                using (var dialog = new FolderBrowserDialog { Description = "选择包含 isaac-ng.exe 的游戏目录", ShowNewFolderButton = false })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    if (!GameInstallation.Valid(dialog.SelectedPath)) { status.Text = "目录中没有 isaac-ng.exe。"; return; }
                    root = dialog.SelectedPath;
                }
            }
            gameVersion = GameInstallation.VersionOf(Path.Combine(root, "isaac-ng.exe"), "");
        }
        if (root == null) return;
        if (Edition == IsaacEdition.Unsupported) { connectionError = "当前游戏版本不受支持：" + gameVersion; RefreshConnectionState(); return; }
        ScanModSources(root, false);
        userSettings.GameDirectory = root;
        userSettings.Changed();
        LoadSave(true);
        try
        {
            var program = Assembly.GetExecutingAssembly();
            Directory.CreateDirectory(ModDirectory);
            foreach (var name in new[] { "main.lua", "metadata.xml" })
            using (var source = program.GetManifestResourceStream(name))
            using (var memory = new MemoryStream())
            {
                source.CopyTo(memory);
                byte[] data = new UTF8Encoding(false).GetBytes(Encoding.UTF8.GetString(memory.ToArray()).TrimStart('\uFEFF'));
                string path = Path.Combine(ModDirectory, name);
                if (WriteBridgeIfChanged(path, data)) restartPending = true;
            }
            if (pid == 0) restartPending = true;
            if (restartPending)
            {
                linked = ready = false;
                mask = pace = fireRate = 0;
                roomSnapshot = null;
                ClearGrant("");
                RefreshSwitches();
                RefreshConnectionState();
                return;
            }
            ClearGrant(""); grantTicket = 0;
            ResetSafety();
            nonce = Guid.NewGuid().ToString("N").Substring(0, 8); tick = revision = 0; confirmedRevision = -1;
            linked = true; ready = false; soundPlayed = false; bridgeSoloOnly = false;
            roomSnapshot = null;
            mask = pace = fireRate = 0; RefreshSwitches(); Send();
        }
        catch (IOException ex) { linked = ready = false; connectionError = "桥接文件写入失败。" + ex.Message; }
        catch (UnauthorizedAccessException) { linked = ready = false; connectionError = "当前账户无法写入桥接目录。"; }
        RefreshSwitches();
        RefreshConnectionState();
    }

    static bool WriteBridgeIfChanged(string path, byte[] bytes)
    {
        var existing = new FileInfo(path);
        if (existing.Exists && existing.Length == bytes.Length && File.ReadAllBytes(path).SequenceEqual(bytes)) return false;
        PutFile(path, bytes);
        return true;
    }

    static void PutFile(string path, byte[] data)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            if (File.Exists(path)) File.Replace(temp, path, null, true); else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    void Send()
    {
        EnforceSafety();
        if (!observeGame) return;
        string dataDir = Path.Combine(root, "data", BridgeName);
        Directory.CreateDirectory(dataDir);
        string data = String.Format(CultureInfo.InvariantCulture, "ISAAC_PANEL_1 {0} {1} {2} {3} {4}", nonce, ++tick, revision, mask, pace);
        data = HasV3 ? FormatV3Command(tick) : FormatGrantCommand(data);
        for (int slot = 1; slot <= 3; slot++) PutFile(Path.Combine(dataDir, "save" + slot + ".dat"), Encoding.ASCII.GetBytes(data));
    }

    void Changed()
    {
        revision++; RefreshSwitches();
        NotifyCompanionState();
        if (!linked) return;
        try { Send(); } catch (IOException ex) { status.Text = "暂时无法写入桥接。" + ex.Message; }
        catch (UnauthorizedAccessException) { status.Text = "无法写入桥接目录。"; }
    }

    void RefreshSwitches()
    {
        for (int i = 0; i < switches.Length; i++)
        {
            if (switches[i] == null) continue;
            bool on = ModifierIsActive(i);
            switches[i].Enabled = MutationAllowed && (i != ModifierState.AttackIndex || bridgeFireRateSupported);
            string detail = i == ModifierState.AttackIndex ? (bridgeFireRateSupported ? ModifierState.FireRateCaption(fireRate) : "需更新桥接") : i == 7 ? new[] { "已关闭", "一档 1.75", "二档 2.00" }[pace] : (on ? "已开启" : "已关闭");
            if (switches[i].IsLit != on || switches[i].Detail != detail)
            {
                switches[i].IsLit = on;
                switches[i].Detail = detail;
                switches[i].AccessibleDescription = detail;
                switches[i].Invalidate();
            }
        }
        RefreshStopTimer();
    }

    void Poll()
    {
        try
        {
            if (cycles++ % 3 == 0) Locate();
            RefreshModCatalog();
            ReadLog();
            RefreshModCatalog();
            EnforceSafety();
            if (modifierHotkeys != null) modifierHotkeys.SetActive(MutationAllowed);
            if (linked) Send();
            RefreshSwitches();
            RefreshTestActions();
            RefreshIntelStrips();
            RefreshQualityFilters();
            if (grantCatalogDirty) { grantCatalogDirty = false; using (KeepNavigationScroll()) FillGrantGrid(); }
            RefreshGrant();
            PumpPresetGrant();
            UpdateBuildLab();
            RefreshConnectionState();
            if (cycles % 4 == 1) LoadSave(false);
            TryAutoTrackCurrentMark();
            if (!compactMode) RefreshLiveGoalViews();
            if (runView == 1 && !compactMode) ShowRoomItems();
            else RefreshRoomActions();
            CheckLiveAnnouncements();
            RefreshCompact();
            UpdateRunComparison();
        }
        catch (IOException ex) { status.Text = "文件暂不可读写。" + ex.Message; }
        catch (UnauthorizedAccessException) { status.Text = "文件访问被系统拒绝。"; }
        finally { RefreshCompactForeground(); }
    }

    void ReadLog()
    {
        if (pid == 0) return;
        if (logOffset == 0 && gameVersion.Length == 0)
        {
            playLog = GameInstallation.DetectLog(root, Edition, gameStarted);
            if (File.Exists(playLog) && File.GetLastWriteTimeUtc(playLog) >= gameStarted) gameVersion = GameInstallation.LogVersion(playLog);
        }
        if (!File.Exists(playLog)) return;
        var created = File.GetCreationTimeUtc(playLog);
        if (logBorn != created) { logBorn = created; logOffset = 0; logRemainder = ""; ResetSafety(); }
        using (var file = new FileStream(playLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            if (file.Length < logOffset) { logOffset = 0; logRemainder = ""; ResetSafety(); }
            if (file.Length == logOffset) return;
            readingInitialLog = logOffset == 0;
            bool priorSession = readingInitialLog && File.GetLastWriteTimeUtc(playLog) < gameStarted;
            if (readingInitialLog && file.Length > 262144) { logOffset = file.Length - 262144; logRemainder = ""; }
            file.Position = logOffset;
            using (var reader = new StreamReader(file, Encoding.UTF8, true))
            {
                string[] lines = (logRemainder + reader.ReadToEnd()).Split('\n');
                logRemainder = priorSession ? "" : lines[lines.Length - 1];
                if (!priorSession)
                    for (int i = 0; i < lines.Length - 1; i++) OnLine(lines[i].TrimEnd('\r'));
                logOffset = file.Position;
            }
            readingInitialLog = false; ShowRun(); RefreshSwitches();
            if (libraryDirty)
            {
                libraryDirty = false;
                using (KeepNavigationScroll()) ShowLibrary();
                if (grantQuickFilters.Unlock != LibraryFilter.All) grantCatalogDirty = true;
            }
        }
    }

    void OnLine(string line)
    {
        if (ReadNativeSafety(line)) return;
        int pos = line.IndexOf(Marker, StringComparison.Ordinal);
        if (pos < 0) return;
        string text = line.Substring(pos + Marker.Length);
        if (ReadAdvancedBridge(text)) return;
        if (text == "BRIDGE_LOADED") { bridgeLoaded = true; return; }
        if (text == "RUN_STARTED" || text == "RUN_ENDED")
        {
            bridgeLoaded = true;
            bridgeSoloOnly = false;
            bridgeRunActive = text == "RUN_STARTED";
            if(bridgeRunActive)saveMenuObserved=false;
            if(bridgeRunActive&&!readingInitialLog)StartAutomaticTrackingRun();
            if (bridgeRunActive) BeginRunComparison(); else FinishRunComparison();
            RequestSaveTransitionCheck();
            ClearRoomTools();
            ResetAdvancedBridge();
            roomSnapshot = null;
            run = null;
            grantRunKey = "";
            ClearGrant(pendingItem != 0 ? "本局已结束，已停止发送道具。" : "");
            if (!readingInitialLog && text == "RUN_ENDED") { ready = false; mask = pace = fireRate = 0; revision++; }
        }
        else if (Regex.IsMatch(text, @"^GRANT_V2 [0-9]{1,10}-[0-9]{1,10}$")) grantRunKey = text.Substring(9);
        else if (text.StartsWith("ROOM_V1 ", StringComparison.Ordinal) || text.StartsWith("ROOM_V2 ", StringComparison.Ordinal)) ReadRoom(text.Substring(8));
        else if (text.StartsWith("TYPES ", StringComparison.Ordinal)) ReadItemTypes(text.Substring(6));
        else if (text.StartsWith("RUN ", StringComparison.Ordinal)) ObserveLiveRun(RunState.Parse(text.Substring(4)));
        else if (text.StartsWith("ITEMS ", StringComparison.Ordinal))
        {
            foreach (var pair in text.Substring(6).Split(','))
            {
                var fields = pair.Split(':'); int item, secret;
                if (fields.Length == 2 && Int32.TryParse(fields[0], out item) && Int32.TryParse(fields[1], out secret)) liveItemLocks[item] = secret;
            }
            libraryDirty = true;
        }
        else if (linked && text.StartsWith(nonce + " ", StringComparison.Ordinal))
        {
            var parts = text.Split(' ');
            if (parts.Length == 4 && parts[1] == "GRANT") { ReadGrantReply(parts); return; }
            if (parts.Length != 3 || !Int32.TryParse(parts[1], out confirmedRevision)) return;
            ready = parts[2] == "READY";
            bridgeSoloOnly = parts[2] == "SOLO_ONLY";
            if (ready || bridgeSoloOnly) bridgeLoaded = bridgeRunActive = true;
            if (ready && confirmedRevision == revision && (mask != 0 || pace != 0 || fireRate != 0) && !soundPlayed) { soundPlayed = true; SystemSounds.Asterisk.Play(); }
        }
    }

    string ResolveSave()
    {
        if (!String.IsNullOrEmpty(manualSave)) return manualSave;
        return GameInstallation.Save(root ?? userSettings.GameDirectory, slots.SelectedIndex + 1);
    }

    void UpdateLibraryFilters()
    {
        int filter = filters.SelectedIndex;
        synchronizingLibraryFilters = true;
        filters.BeginUpdate();
        try
        {
            filters.Items.Clear();
            filters.Items.AddRange(new object[] { "全部状态", "已解锁", "未解锁" });
            if (kinds.SelectedIndex == 1) filters.Items.AddRange(new object[] { "已收集", "未收集", "解锁状态未知" });
            filters.SelectedIndex = filter > (int)LibraryFilter.Locked && filter < filters.Items.Count
                ? filter : (int)libraryQuickFilters.Unlock;
            libraryQuickFilters.SetQualityAvailable(kinds.SelectedIndex == 1);
            librarySources.Visible = kinds.SelectedIndex == 1 || kinds.SelectedIndex == 3;
        }
        finally
        {
            filters.EndUpdate();
            synchronizingLibraryFilters = false;
        }
    }

    void ShowLibrary()
    {
        var previousSelection = SelectedLibraryEntry;
        rebuildingLibraryGrid = true;
        library.SuspendLayout();
        try
        {
            library.Rows.Clear();
            lookupToggle.Enabled = LibraryKind == 0;
            if (LibraryKind != 0) ShowPocketLibrary(LibraryKind);
            else AddLibraryRows();
            FinishLibraryResults(previousSelection);
        }
        finally
        {
            rebuildingLibraryGrid = false;
            library.ResumeLayout();
        }
        RefreshItemLookup();
        RefreshGalleryView(false);
    }

    void AddLibraryRows()
    {
        bool collectibles = kinds.SelectedIndex == 1;
        IEnumerable<Entry> list = collectibles ? CatalogObjects(0) : catalog.Achievements;
        int achievements = save == null ? 0 : catalog.Achievements.Count(x => save.Unlocked(x.Id) == true);
        int items = save == null ? 0 : catalog.Items.Count(x => save.Collected(x.Id) == true);
        string from = currentSave != null && currentSave.IndexOf("save_backups", StringComparison.OrdinalIgnoreCase) >= 0 ? "备份  ·  " : "";
        saveStatus.Text = save == null ? "未读取存档。可选择存档文件。" : from + save.EditionLabel + " · 成就 " + achievements + " / " + save.AchievementCount + "  |  道具收集 " + items + " / " + catalog.Items.Count + "\r\n最近更新 " + saveStamp.ToLocalTime().ToString("MM-dd HH:mm:ss");
        if(SaveSelectionPending)saveStatus.Text="所选档正在同步，暂显示上一次有效快照 · "+saveStatus.Text;
        string text = query.Text.Trim();
        foreach (Entry row in list)
        {
            if (kinds.SelectedIndex == 2 && !row.IsCharacter) continue;
            if (collectibles && !librarySources.Matches(row)) continue;
            bool defaultUnlock = false;
            Entry unlock = row.Item ? GetUnlockAchievement(row, out defaultUnlock) : null;
            string rule = row.IsMod ? row.ModSource + " · " + row.Effect : row.Item ? ItemLookup.UnlockRule(unlock, defaultUnlock) : row.Rule;
            if (!row.Matches(text, rule) && (unlock == null || unlock.OriginalRule.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0)) continue;
            var progress = LibraryProgress.For(row, save, unlock, defaultUnlock);
            if (filters.SelectedIndex > (int)LibraryFilter.Locked && !progress.Matches((LibraryFilter)filters.SelectedIndex)) continue;
            if (!MatchesCatalogFilters(libraryQuickFilters, row, progress)) continue;
            int index = library.Rows.Add(row.Display, rule, progress.Display);
            library.Rows[index].Tag = row;
            if (progress.Matches(LibraryFilter.Collected) || (!row.Item && progress.Matches(LibraryFilter.Unlocked)))
                library.Rows[index].Cells[2].Style.ForeColor = DungeonTheme.Success;
            else if (progress.Matches(LibraryFilter.NotCollected))
                library.Rows[index].Cells[2].Style.ForeColor = DungeonTheme.Important;
        }
    }

    void ShowRun()
    {
        RefreshTrackedGoal();
        RefreshIntelStrips();
        runStatus.Text = LiveRunStatus(true) + (LiveGuide == null ? "" : "  ·  " + BuildLabEngine.Estimate(LiveGuide));
        if (compactMode) { RefreshCompact(); return; }
        RefreshFormBars(runFormBars, CurrentAdvice);
        if (run == null)
        {
            if (todays.Rows.Count > 0) todays.Rows.Clear();
            RefreshRunView();
            return;
        }
        RefreshRunTargets();
        RefreshRunView();
    }
}

internal static class Program
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--verify-save")
        {
            var catalog = new Catalog(); var save = SaveState.Read(args[1]);
            File.WriteAllText(args[2], String.Format("{0}/{1} achievements; {2}/{3} collectibles", catalog.Achievements.Count(x => save.Unlocked(x.Id) == true), catalog.Achievements.Count, catalog.Items.Count(x => save.Collected(x.Id) == true), catalog.Items.Count));
            return;
        }
        using (var mutex = new Mutex(false, @"Local\IsaacPanel19710"))
        {
            if (!mutex.WaitOne(0)) { DarkControls.Notice(null, "以撒随身面板已打开。", "以撒随身面板"); return; }
            try { SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new PanelWindow()); }
            finally { mutex.ReleaseMutex(); }
        }
    }
}
