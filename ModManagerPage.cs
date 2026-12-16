using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class ModManagerPage : Panel
{
    readonly Func<string> gameRoot, chooseRoot, logPath;
    readonly Func<IsaacEdition> gameEdition;
    readonly Func<bool> bridgeConnected;
    readonly UserSettings settings;
    readonly Action<string> changed;
    readonly DungeonButton[] tabs = new DungeonButton[3];
    readonly DungeonButton import, mirror, search, previous, next, find, refresh, checkAll, cancel;
    readonly DungeonButton direct, subscribe, synchronize, downloader, toggle, remove, checkInstall;
    readonly TextBox keyword = new TextBox();
    readonly ComboBox category = new DungeonComboBox();
    readonly ListBox list = new ListBox();
    readonly TextBox detail = new TextBox();
    readonly FlowLayoutPanel commands = Flow();
    readonly RowStyle toolsRow = new RowStyle(SizeType.Absolute, 39);
    readonly RowStyle workshopCategoryRow = new RowStyle(SizeType.Absolute, 0);
    readonly FlowLayoutPanel workshopCategories = new FlowLayoutPanel();
    readonly DungeonButton[] workshopCategoryButtons = new DungeonButton[WorkshopCategoryFilter.Names.Length];
    readonly Label status = new Label(), pageLabel = new Label();
    readonly Dictionary<string, ManagedIsaacMod> workshopDetails = new Dictionary<string, ManagedIsaacMod>();
    ManagedIsaacMod[] installed = new ManagedIsaacMod[0];
    IsaacWorkshopPage results;
    CancellationTokenSource download;
    int view, page = 1, detailRevision, workshopCategory;
    string searched = "";
    bool busy, populating;
    IsaacEdition shownEdition;
    bool hasLocation;

    public ModManagerPage(Func<string> gameRoot, Func<string> chooseRoot, Func<string> logPath, Func<IsaacEdition> edition, Func<bool> bridgeConnected, UserSettings settings, Action<string> changed)
    {
        this.gameRoot = gameRoot; this.chooseRoot = chooseRoot; this.logPath = logPath;
        gameEdition = edition; this.bridgeConnected = bridgeConnected; this.settings = settings; this.changed = changed;
        BackColor = DungeonTheme.Night;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12), BackColor = DungeonTheme.Night };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        layout.RowStyles.Add(toolsRow);
        layout.RowStyles.Add(workshopCategoryRow);
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        var top = Flow();
        string[] names = { "精选推荐", "创意工坊搜索", "已装管理" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int selected = i;
            tabs[i] = Button(names[i], () => Open(selected));
            top.Controls.Add(tabs[i]);
        }
        var topRight = Flow();
        topRight.FlowDirection = FlowDirection.RightToLeft;
        topRight.WrapContents = false;
        mirror = Button("加速镜像设置", SetMirror);
        import = Button("导入本地 Mod ▾", ShowImportMenu);
        topRight.Controls.AddRange(new Control[] { mirror, import });
        var header = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, mirror.Width + import.Width + mirror.Margin.Horizontal + import.Margin.Horizontal));
        header.Controls.Add(top, 0, 0); header.Controls.Add(topRight, 1, 0);
        layout.Controls.Add(header, 0, 0);

        var tools = Flow();
        category.DropDownStyle = ComboBoxStyle.DropDownList; category.Width = 140; category.AccessibleName = "精选分类";
        DarkControls.Input(category);
        category.Items.AddRange(new object[] { "全部分类", "功能辅助", "界面增强", "大型扩展" }); category.SelectedIndex = 0;
        category.SelectedIndexChanged += delegate { RenderList(); };
        keyword.Width = 180; keyword.MaxLength = 120; keyword.Margin = new Padding(0, 5, 6, 4); keyword.AccessibleName = "工坊关键词";
        StyleText(keyword);
        keyword.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (!busy) SearchAt(1, QueryForSearch()); }
        };
        search = Button("搜索全网工坊", () => SearchAt(1, QueryForSearch()));
        previous = Button("上一页", () => SearchAt(page - 1, searched));
        next = Button("下一页", () => SearchAt(page + 1, searched));
        pageLabel.AutoSize = true; pageLabel.ForeColor = DungeonTheme.Muted; pageLabel.Margin = new Padding(2, 8, 7, 0);
        find = Button("选择游戏目录", () => { if (chooseRoot() != null) WithBusy(LoadInstalled); });
        refresh = Button("刷新已装列表", () => WithBusy(LoadInstalled));
        checkAll = Button("一键体检全部", () => WithBusy(CheckAllInstallations));
        cancel = Button("取消下载", () => { if (download != null) download.Cancel(); });
        tools.Controls.AddRange(new Control[] { category, keyword, search, previous, pageLabel, next, find, refresh, checkAll, cancel });
        AddProfileToolbar(tools);
        layout.Controls.Add(tools, 0, 1);
        BuildWorkshopCategoryBar();
        layout.Controls.Add(workshopCategories, 0, 2);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 7, 0, 0) };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        list.Dock = DockStyle.Fill; list.ItemHeight = 76; list.IntegralHeight = false; list.DrawMode = DrawMode.OwnerDrawFixed;
        DarkControls.NativeTheme(list);
        list.BackColor = DungeonTheme.Surface; list.ForeColor = DungeonTheme.Linen; list.AccessibleName = "Mod 列表";
        list.BorderStyle = BorderStyle.FixedSingle; list.DrawItem += DrawMod;
        list.SelectedIndexChanged += delegate { if (!populating) RenderDetail(true); };
        body.Controls.Add(list, 0, 0);
        var inspector = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = new Padding(8, 3, 0, 3) };
        inspector.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        inspector.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detail.Dock = DockStyle.Fill; detail.Multiline = true; detail.ReadOnly = true; detail.ScrollBars = ScrollBars.Vertical;
        detail.AccessibleName = "Mod 详情"; detail.Margin = Padding.Empty; StyleText(detail);
        direct = Button("一键下载并安装", () => WithSelection(item => WithBusy(() => Download(item))));
        subscribe = Button("Steam 订阅", OpenSteamSubscription);
        synchronize = Button("同步工坊缓存", () => WithSelection(item => WithBusy(() => Sync(item))));
        downloader = Button("工坊解析下载 ▾", ShowDownloadMenu);
        downloader.Width = Math.Max(TextRenderer.MeasureText("工坊解析下载", DungeonTheme.RailType).Width + 25, TextRenderer.MeasureText(downloader.Text, DungeonTheme.RailType).Width + 20);
        downloader.MinimumSize = new Size(downloader.Width,30);
        toggle = Button("禁用", () => WithSelection(item => WithBusy(() => Toggle(item))));
        remove = Button("卸载", () => WithSelection(item => WithBusy(() => Remove(item))));
        checkInstall = Button("测试安装", () => WithSelection(item => WithBusy(() => CheckInstallation(item))));
        commands.Controls.AddRange(new Control[] { direct, subscribe, synchronize, downloader, toggle, remove, checkInstall });
        inspector.Controls.Add(detail, 0, 0); inspector.Controls.Add(commands, 0, 1);
        body.Controls.Add(inspector, 1, 0);
        layout.Controls.Add(body, 0, 3);
        status.Dock = DockStyle.Fill; status.ForeColor = DungeonTheme.Muted; status.TextAlign = ContentAlignment.MiddleLeft;
        status.AutoEllipsis = true; status.AccessibleName = "Mod 操作状态";
        layout.Controls.Add(status, 0, 4);
        Controls.Add(layout);
        SetupImportAndDownloadMenus();
        Disposed += delegate { if (download != null) download.Cancel(); };
        Open(settings.LastModView);
    }

    static FlowLayoutPanel Flow()
    {
        return new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Dock = DockStyle.Fill, Margin = Padding.Empty };
    }
    static void StyleText(TextBox text)
    {
        DarkControls.Input(text);
        text.BackColor = DungeonTheme.Surface; text.ForeColor = DungeonTheme.Linen; text.BorderStyle = BorderStyle.FixedSingle;
        text.Font = DungeonTheme.RailType;
    }
    void BuildWorkshopCategoryBar()
    {
        workshopCategories.Dock=DockStyle.Fill; workshopCategories.FlowDirection=FlowDirection.LeftToRight; workshopCategories.WrapContents=false; workshopCategories.AutoSize=false; workshopCategories.Margin=new Padding(0,2,0,0); workshopCategories.Padding=Padding.Empty; workshopCategories.BackColor=DungeonTheme.Night;
        for(int i=0;i<WorkshopCategoryFilter.Names.Length;i++)
        {
            int index=i;
            var button=Button(WorkshopCategoryFilter.Names[i],()=>SelectWorkshopCategory(index));
            button.Height=30; button.MinimumSize=new Size(Math.Max(66,TextRenderer.MeasureText(button.Text,DungeonTheme.RailType).Width+24),30); button.Margin=new Padding(0,0,6,0);
            workshopCategoryButtons[i]=button; workshopCategories.Controls.Add(button);
        }
        RenderWorkshopCategories();
    }
    string QueryForSearch()
    {
        string text=(keyword.Text??"").Trim();
        return text.Length==0&&workshopCategory>WorkshopCategoryFilter.All?WorkshopCategoryFilter.SearchTerm(workshopCategory):text;
    }
    void SelectWorkshopCategory(int index)
    {
        workshopCategory=Math.Max(WorkshopCategoryFilter.All,Math.Min(WorkshopCategoryFilter.Names.Length-1,index));
        RenderWorkshopCategories();
        if(view!=1||busy)return;
        if(results==null||results.Items.Length==0)
        {
            string term=QueryForSearch();
            if(term.Length>0){keyword.Text=term;SearchAt(1,term);}
            else RenderList(false);
            return;
        }
        RenderList(false);
        if(list.Items.Count==0)status.Text=WorkshopCategoryFilter.EmptyMessage(workshopCategory,false);
        else status.Text="当前结果 · "+WorkshopCategoryFilter.Names[workshopCategory]+" · "+list.Items.Count+" 条";
    }
    void RenderWorkshopCategories()
    {
        for(int i=0;i<workshopCategoryButtons.Length;i++)
        {
            var button=workshopCategoryButtons[i]; if(button==null)continue;
            bool active=i==workshopCategory; button.IsLit=active; button.Kind=active?DungeonButtonKind.Primary:DungeonButtonKind.Quiet; button.Enabled=!busy; button.Invalidate();
        }
    }
    static DungeonButton Button(string text, Action action)
    {
        var measured = new Size(TextRenderer.MeasureText(text, DungeonTheme.RailType).Width + 25, 30);
        var button = new DungeonButton { Text = text, Kind = DungeonButtonKind.Quiet, Size = measured, MinimumSize = measured, Margin = new Padding(0, 2, 6, 3) };
        button.Click += delegate { action(); };
        return button;
    }

    public void PageEntered()
    {
        if (view == 2 && !busy) WithBusy(LoadInstalled, false);
        else if (!busy) WithBusy(async () => { await LoadKnownInstalled(); if (!IsDisposed) RenderList(); }, false);
    }

    void Open(int mode)
    {
        view = mode;
        settings.LastModView = mode; settings.Changed();
        status.Text = "";
        RenderList();
        if (mode == 2) WithBusy(LoadInstalled, false);
    }

    void RenderToolbar()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].IsLit = i == view;
            tabs[i].Kind = i == view ? DungeonButtonKind.Primary : DungeonButtonKind.Quiet;
            tabs[i].Enabled = !busy;
            tabs[i].Invalidate();
        }
        category.Visible = view == 0; category.Enabled = !busy;
        workshopCategories.Visible = view == 1;
        workshopCategoryRow.Height = view == 1 ? 35 : 0;
        RenderWorkshopCategories();
        keyword.Visible = search.Visible = previous.Visible = next.Visible = pageLabel.Visible = view == 1;
        keyword.Enabled = search.Enabled = !busy;
        previous.Enabled = !busy && page > 1;
        next.Enabled = !busy && results != null && results.HasNext;
        pageLabel.Text = "第 " + page + " 页";
        find.Visible = view == 2 || !hasLocation;
        refresh.Visible = checkAll.Visible = view == 2; find.Enabled = refresh.Enabled = !busy;
        checkAll.Enabled = !busy && hasLocation;
        import.Enabled = mirror.Enabled = !busy;
        cancel.Visible = download != null;
        RenderProfileToolbar();
        toolsRow.Height = view == 2 ? 112 : view == 1 && download != null ? 73 : 39;
        foreach (Control button in commands.Controls) button.Enabled = !busy;
    }

    ManagedIsaacMod Selected { get { return list.SelectedItem as ManagedIsaacMod; } }
    string SelectionKey(ManagedIsaacMod item)
    {
        if (item == null) return "";
        return view == 2 ? item.Directory : item.WorkshopId;
    }

    void RenderList(bool preserve = true)
    {
        var oldKey = preserve ? SelectionKey(Selected) : "";
        IEnumerable<ManagedIsaacMod> rows;
        if (view == 0) rows = ModInstallerService.Featured.Where(x => category.SelectedIndex <= 0 || x.Category == (string)category.SelectedItem);
        else if (view == 1) rows = results == null ? new ManagedIsaacMod[0] : results.Items.Where(item=>WorkshopCategoryFilter.Matches(item,workshopCategory));
        else rows = installed;
        populating = true;
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            list.Items.AddRange(rows.Cast<object>().ToArray());
            if (list.Items.Count > 0)
            {
                int selected = Array.FindIndex(list.Items.Cast<ManagedIsaacMod>().ToArray(), x => SelectionKey(x) == oldKey);
                list.SelectedIndex = Math.Max(0, selected);
            }
        }
        finally { list.EndUpdate(); populating = false; }
        RenderDetail(true);
    }

    ManagedIsaacMod InstalledMatch(ManagedIsaacMod item)
    {
        return item.WorkshopId.Length == 0 ? null : installed.FirstOrDefault(x => x.WorkshopId == item.WorkshopId ||
            Path.GetFileName(x.Directory).EndsWith("_" + item.WorkshopId, StringComparison.OrdinalIgnoreCase));
    }

    string Source(ManagedIsaacMod item)
    {
        var existing = view == 2 ? item : InstalledMatch(item);
        if (existing != null) return existing.Enabled ? "已安装 · 已启用" : "已安装 · 已禁用";
        return item.DirectZipUrl.Length == 0 ? "创意工坊" : "镜像直装";
    }

    void DrawMod(object sender, DrawItemEventArgs args)
    {
        if (args.Index < 0 || args.Index >= list.Items.Count) return;
        var item = (ManagedIsaacMod)list.Items[args.Index];
        ManagedIsaacMod cached;
        if (view != 2 && workshopDetails.TryGetValue(item.WorkshopId, out cached)) item = cached;
        bool selected = (args.State & DrawItemState.Selected) != 0;
        using (var brush = new SolidBrush(selected ? DungeonTheme.TableSelection : args.Index % 2 == 0 ? DungeonTheme.Surface : DungeonTheme.Night))
            args.Graphics.FillRectangle(brush, args.Bounds);
        var rect = Rectangle.Inflate(args.Bounds, -9, -3);
        var compat = item.Compatibility(shownEdition);
        var color = item.Protected ? DungeonTheme.Success : item.LogError.Length > 0 ? DungeonTheme.WarningText : item.Warning(shownEdition).Length > 0 || item.LegacyGuard || item.LegacyClaim ? DungeonTheme.Important :
            item.MediaOnly || item.PlusOnly || item.PlusClaim || item.SupportsBoth || item.OptionalExtension ? DungeonTheme.Success : DungeonTheme.Muted;
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(args.Graphics, item.Name, DungeonTheme.CardType, new Rectangle(rect.X, rect.Y, rect.Width, 24), DungeonTheme.Linen, flags);
        TextRenderer.DrawText(args.Graphics, Source(item) + "  |  " + compat, DungeonTheme.LabelType, new Rectangle(rect.X, rect.Y + 24, rect.Width, 21), color, flags);
        string desc = (item.Description ?? "").Replace('\n', ' ').Replace('\r', ' ');
        TextRenderer.DrawText(args.Graphics, desc.Length > 0 ? desc : "暂无简介", DungeonTheme.LabelType, new Rectangle(rect.X, rect.Y + 46, rect.Width, 21), DungeonTheme.Muted, flags);
        args.DrawFocusRectangle();
    }

    ManagedIsaacMod CurrentItem()
    {
        ManagedIsaacMod item = Selected, cached;
        return view != 2 && item != null && workshopDetails.TryGetValue(item.WorkshopId, out cached) ? cached : item;
    }

    void WithSelection(Action<ManagedIsaacMod> action)
    {
        var item = CurrentItem();
        if (item != null) action(item);
    }

    void RenderDetail(bool fetch)
    {
        hasLocation = gameRoot() != null;
        shownEdition = hasLocation ? gameEdition() : IsaacEdition.Unknown;
        var item = CurrentItem();
        int revision = ++detailRevision;
        commands.SuspendLayout();
        try
        {
            bool remote = item != null && view != 2;
            direct.Visible = remote && item.DirectZipUrl.Length > 0;
            subscribe.Visible = synchronize.Visible = downloader.Visible = remote;
            bool manageable = item != null && view == 2 && !item.Protected;
            toggle.Visible = remove.Visible = manageable;
            checkInstall.Visible = item != null && view == 2;
            if (manageable) toggle.Text = item.Enabled ? "禁用" : "启用";
            if (item != null) detail.Text = Describe(item);
            else detail.Text = view == 1 ? WorkshopCategoryFilter.EmptyMessage(workshopCategory,results == null) :
                view == 2 ? (!hasLocation ? "请选择包含 isaac-ng.exe 的游戏目录。" : "当前游戏的 mods 文件夹里还没有可管理的 Mod。") : "没有符合该分类的推荐。";
        }
        finally { commands.ResumeLayout(true); RenderToolbar(); }
        if (fetch && view == 1 && item != null && !workshopDetails.ContainsKey(item.WorkshopId)) FetchDetail(item, revision);
    }

    string Describe(ManagedIsaacMod item)
    {
        var lines = new List<string> { item.Name, Source(item), "兼容性 · " + item.Compatibility(shownEdition) };
        if (item.WorkshopId.Length > 0) lines.Add("工坊 ID · " + item.WorkshopId);
        if (item.Author.Length > 0) lines.Add("作者 · " + item.Author);
        if (item.Version.Length > 0) lines.Add("版本 · " + item.Version);
        if (item.UpdatedUtc != DateTime.MinValue) lines.Add("更新日期 · " + item.UpdatedUtc.ToLocalTime().ToString("yyyy-MM-dd"));
        if (item.FileSize > 0) lines.Add("文件大小 · " + (item.FileSize / 1048576d).ToString("0.##") + " MiB");
        if (item.Directory.Length > 0) lines.Add("目录 · " + item.Directory);
        if (item.Protected) lines.Add("桥接由主面板的连接按钮管理。");
        var warning = item.Warning(shownEdition);
        if (warning.Length > 0) lines.Add("注意 · " + warning);
        lines.Add(""); lines.Add(item.Description.Length > 0 ? item.Description : "作者未提供简介。");
        return String.Join("\r\n", lines).Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    async void FetchDetail(ManagedIsaacMod item, int revision)
    {
        try
        {
            var loaded = await ModInstallerService.WorkshopDetailAsync(item);
            if (IsDisposed) return;
            if (workshopDetails.Count >= 150) workshopDetails.Clear();
            workshopDetails[item.WorkshopId] = loaded;
            if (revision == detailRevision) { list.Invalidate(); RenderDetail(false); }
        }
        catch (Exception ex)
        {
            if (!IsDisposed && revision == detailRevision) detail.AppendText("\r\n\r\n完整工坊详情暂不可用 · " + ex.Message);
        }
    }

    async void WithBusy(Func<Task> work, bool showDialog = true)
    {
        if (busy) return;
        busy = true; RenderToolbar();
        try { await work(); }
        catch (OperationCanceledException) { if (!IsDisposed) status.Text = "请求已取消或网络超时。"; }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                status.Text = "操作未完成 · " + ex.Message;
                if (showDialog) DarkControls.Notice(this, ex.Message, "Mod 加装");
            }
        }
        finally { busy = false; if (!IsDisposed) RenderToolbar(); }
    }

    void SearchAt(int index, string term)
    {
        term=(term??"").Trim();
        if(term.Length==0&&workshopCategory>WorkshopCategoryFilter.All)term=WorkshopCategoryFilter.SearchTerm(workshopCategory);
        WithBusy(async () => {
            status.Text = "正在查询 Steam 创意工坊…";
            var found = await ModInstallerService.SearchWorkshopAsync(term, index);
            if (IsDisposed) return;
            page = index; results = found; searched = term;
            RenderList(false);
            status.Text = list.Items.Count==0 ? WorkshopCategoryFilter.EmptyMessage(workshopCategory,false) : "第 " + page + " 页 · " + list.Items.Count + " 条" + (workshopCategory==WorkshopCategoryFilter.All?"工坊结果":"“"+WorkshopCategoryFilter.Names[workshopCategory]+"”结果");
        });
    }

    async Task LoadKnownInstalled()
    {
        string root = gameRoot(), log = logPath();
        installed = await Task.Run(() => ModInstallerService.Installed(root, log));
        if (!IsDisposed) ReloadProfiles(root);
    }

    async Task LoadInstalled()
    {
        status.Text = "正在读取已装 Mod…";
        await LoadKnownInstalled();
        if (IsDisposed) return;
        RenderList(); status.Text = "已装 Mod · " + installed.Length + " 个";
    }

    bool ConfirmCompatibility(ManagedIsaacMod mod, string action, string earlier = "")
    {
        string warning = mod.Warning(gameEdition());
        return warning.Length == 0 || warning == earlier || DarkControls.Notice(this, "【" + mod.Name + "】\r\n\r\n" + warning.Replace("\n", "\r\n") + "\r\n\r\n继续" + action + "？",
            "Mod 兼容性确认", true) == DialogResult.Yes;
    }

    async Task Download(ManagedIsaacMod item)
    {
        string root = gameRoot() ?? chooseRoot();
        if (root == null || !ConfirmCompatibility(item, "下载")) return;
        string prior = item.Warning(gameEdition());
        PreparedIsaacMod package;
        using (var pending = new CancellationTokenSource())
        {
            download = pending; RenderToolbar();
            try { package = await ModInstallerService.DownloadAsync(item, settings.CustomGithubMirror,
                new Progress<string>(message => { if (!IsDisposed) status.Text = message; }), pending.Token); }
            finally { download = null; if (!IsDisposed) RenderToolbar(); }
        }
        using (package) await Install(root, package, prior);
    }

    async Task Sync(ManagedIsaacMod item)
    {
        string root = gameRoot() ?? chooseRoot();
        if (root == null || !ConfirmCompatibility(item, "同步")) return;
        string source = await Task.Run(() => GameInstallation.WorkshopCache(root, item.WorkshopId));
        if (source == null) throw new IOException("未找到此作品的本地工坊缓存。请在 Steam 订阅并等它下载完成后再同步。");
        status.Text = "正在检查 Steam 本地缓存…";
        using (var package = await Task.Run(() => ModInstallerService.PrepareCache(source, item))) await Install(root, package, item.Warning(gameEdition()));
    }

    async Task<bool> Install(string root, PreparedIsaacMod package, string earlier)
    {
        if (IsDisposed) return false;
        if (!ConfirmCompatibility(package.Info, "安装并启用", earlier)) { status.Text = "已取消安装。"; return false; }
        if (!String.Equals(root, gameRoot(), StringComparison.OrdinalIgnoreCase)) throw new IOException("游戏目录已变化，请重新选择安装目标。");
        string target=await Task.Run(()=>ModInstallerService.InstallTarget(root,package));
        if(IsDisposed)return false;
        bool overwrite=Directory.Exists(target);
        if(overwrite&&DarkControls.Notice(this,"已存在同名 Mod（"+Path.GetFileName(target)+"），是否覆盖更新？\r\n\r\n将替换此目录的旧文件；更新失败会尝试恢复原版本。","确认覆盖 Mod",true)!=DialogResult.Yes)
        {status.Text="已取消覆盖更新。";return false;}
        string directory = await Task.Run(() => ModInstallerService.Install(root, package,overwrite));
        await AfterChange(root, "已安装「" + package.Info.Name + "」。正在体检…");
        if (IsDisposed) return true;
        var item = installed.FirstOrDefault(x => String.Equals(x.Directory, directory, StringComparison.OrdinalIgnoreCase));
        if (item == null) item = new ManagedIsaacMod { EnglishName = package.Info.Name, Directory = directory };
        var result = (await RunInstallationChecks(root, new[] { item }, false)).Single();
        lastInstallCheck=" · "+InstallCheckStatus(result);
        if (!IsDisposed) status.Text = lastInstallCheck.TrimStart(' ','·') + " · 重启游戏，在 MODS 菜单确认启用";
        return true;
    }

    Task<ModInstallationCheck[]> RunInstallationChecks(string root, ManagedIsaacMod[] items, bool includeStartupLog = true)
    {
        string options = ModInstallerService.ModOptionsPath(gameEdition());
        string log = includeStartupLog ? logPath() : null;
        bool connected = bridgeConnected();
        return Task.Run(() => ModInstallerService.TestModInstallation(root, items, options, log, connected));
    }

    static string InstallCheckStatus(ModInstallationCheck result)
    {
        string hint = result.GlobalOff ? " · 全局 Mod 已关闭" : result.Disabled ? " · Mod 已禁用" : "";
        return "安装体检 · " + result.Summary + hint;
    }

    async Task CheckAllInstallations()
    {
        string root = gameRoot();
        if (root == null) return;
        await LoadKnownInstalled();
        if (IsDisposed) return;
        RenderList();
        if (installed.Length == 0) { status.Text = "当前没有已安装的 Mod 可体检。"; return; }
        status.Text = "正在体检全部 Mod…";
        var checks = await RunInstallationChecks(root, installed);
        if (IsDisposed) return;
        status.Text = checks.Count(x => x.Worst == ModCheckLevel.Ok) + " 通过 · " +
            checks.Count(x => x.Worst == ModCheckLevel.Warning) + " 待确认 · " +
            checks.Count(x => x.Worst == ModCheckLevel.Error) + " 发现问题";
        ShowInstallationCheck("全部 Mod 体检", status.Text + "\r\n\r\n" + String.Join("\r\n\r\n", checks
            .OrderByDescending(x => x.Worst).Select(x => "【" + x.Mod.Name + "】" + x.Summary + "\r\n\r\n" + x.Report)), null);
    }

    async Task CheckInstallation(ManagedIsaacMod item)
    {
        string root = gameRoot();
        if (root == null) return;
        status.Text = "正在体检「" + item.Name + "」…";
        var result = (await RunInstallationChecks(root, new[] { item })).Single();
        if (IsDisposed) return;
        status.Text = InstallCheckStatus(result);
        if (ShowInstallationCheck("测试安装 · " + item.Name, result.Summary + "\r\n\r\n" + result.Report, result) != DialogResult.Yes) return;
        status.Text = "正在修复「" + item.Name + "」…";
        await Task.Run(() => ModInstallerService.RepairModInstallation(root, result));
        await AfterChange(root, "已修复并启用「" + item.Name + "」。重启游戏后复查运行状态。");
    }

    DialogResult ShowInstallationCheck(string title, string report, ModInstallationCheck check)
    {
        using (var dialog = new DungeonForm { Text = title, ClientSize = new Size(590, 430), MinimumSize = new Size(475, 325),
            BackColor = DungeonTheme.Night, ForeColor = DungeonTheme.Linen, StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, Padding = new Padding(14) })
        {
            var text = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                Text = report, AccessibleName = "安装体检结果" };
            StyleText(text);
            var row = Flow();
            row.Dock = DockStyle.Bottom;
            row.FlowDirection = FlowDirection.RightToLeft;
            var close = Button("关闭", () => dialog.DialogResult = DialogResult.OK);
            row.Controls.Add(close);
            dialog.AcceptButton = dialog.CancelButton = close;
            if (check != null && check.CanRepair)
            {
                var repair = Button("一键修复并启用", () => dialog.DialogResult = DialogResult.Yes);
                repair.Kind = DungeonButtonKind.Primary;
                row.Controls.Add(repair);
            }
            dialog.Controls.Add(text);
            if (check != null && check.CanRepair && check.GlobalOff)
            {
                var note = new Label { Text = "修复会打开游戏全局 Mod 开关，并备份原 options.ini。", Dock = DockStyle.Bottom,
                    Height = 32, ForeColor = DungeonTheme.Important, TextAlign = ContentAlignment.MiddleLeft };
                dialog.Controls.Add(note);
            }
            dialog.Controls.Add(row);
            DarkControls.FocusDialogButton(dialog, text, close);
            return dialog.ShowDialog(this);
        }
    }

    async Task Toggle(ManagedIsaacMod item)
    {
        string root = gameRoot();
        if (!item.Enabled && !ConfirmCompatibility(item, "启用")) return;
        await Task.Run(() => ModInstallerService.SetEnabled(root, item, !item.Enabled));
        await AfterChange(root, (item.Enabled ? "已禁用「" : "已启用「") + item.Name + "」。如果游戏已打开，请重启游戏。");
    }

    async Task Remove(ManagedIsaacMod item)
    {
        string root = gameRoot();
        if (MessageBox.Show(this, "确定永久删除 Mod「" + item.Name + "」？删除后无法恢复。\n\n" + item.Directory,
            "卸载 Mod", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        await Task.Run(() => ModInstallerService.Uninstall(root, item));
        await AfterChange(root, "已永久删除该 Mod。若游戏已打开，请重启游戏。");
    }

    async Task AfterChange(string root, string message)
    {
        if (IsDisposed) return;
        changed(root);
        status.Text = message;
        await LoadKnownInstalled();
        if (!IsDisposed) RenderList();
    }

    void SetMirror()
    {
        using (var dialog = new DungeonForm { Text = "GitHub 加速镜像", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(500, 126), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            BackColor = DungeonTheme.Night, ForeColor = DungeonTheme.Linen, Padding = new Padding(12) })
        {
            var input = new TextBox { Dock = DockStyle.Top, MaxLength = 600, Text = settings.CustomGithubMirror, AccessibleName = "自定义镜像地址" };
            StyleText(input);
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 38 };
            var save = Button("保存", () => {
                string value = input.Text.Trim();
                if (!ModInstallerService.MirrorValid(value)) { MessageBox.Show(dialog, "请输入 HTTPS 镜像前缀。留空可使用内置线路。"); return; }
                settings.CustomGithubMirror = value; settings.Changed(); dialog.DialogResult = DialogResult.OK;
            });
            save.Dock = DockStyle.Right; foot.Controls.Add(save);
            var help = new Label { Text = "可选 HTTPS 镜像前缀。留空时使用 GitHub 与内置备用线路。", Dock = DockStyle.Top, Height = 34 };
            dialog.Controls.Add(foot); dialog.Controls.Add(input); dialog.Controls.Add(help);
            dialog.AcceptButton = save;
            if (dialog.ShowDialog(this) == DialogResult.OK) status.Text = "加速镜像设置已保存。";
        }
    }

    void OpenLink(string link)
    {
        try { Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "无法打开链接"); }
    }
}

internal sealed partial class PanelWindow
{
    ModManagerPage modManagerPage;

    Panel CreateModManagerPage()
    {
        modManagerPage = new ModManagerPage(ModGameRoot, ChooseModGameRoot, ModGameLog, ModGameEdition, () => pid != 0 && linked && bridgeLoaded && !restartPending, userSettings,
            directory => ScanModSources(directory, true));
        return modManagerPage;
    }

    string ModGameRoot()
    {
        if (GameInstallation.Valid(root)) return root;
        return observeGame ? GameInstallation.Find(userSettings.GameDirectory) : null;
    }

    string ChooseModGameRoot()
    {
        using (var dialog = new FolderBrowserDialog { Description = "选择包含 isaac-ng.exe 的游戏目录", ShowNewFolderButton = false })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return null;
            if (!GameInstallation.Valid(dialog.SelectedPath)) { MessageBox.Show(this, "所选目录没有 isaac-ng.exe。", "Mod 加装"); return null; }
            if (pid != 0 && !String.Equals(root, dialog.SelectedPath, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "切换到另一个游戏目录前，请先关闭当前游戏。", "Mod 加装"); return null;
            }
            root = dialog.SelectedPath;
            userSettings.GameDirectory = root;
            userSettings.Changed();
            LoadSave(true);
            ScanModSources(root, true);
            return root;
        }
    }

    IsaacEdition ModGameEdition()
    {
        if (pid != 0) return Edition;
        string directory = ModGameRoot();
        if (directory == null) return IsaacEdition.Unknown;
        try { return GameInstallation.Classify(GameInstallation.VersionOf(Path.Combine(directory, "isaac-ng.exe"), directory), ""); }
        catch (IOException) { return IsaacEdition.Unknown; }
        catch (System.ComponentModel.Win32Exception) { return IsaacEdition.Unknown; }
    }

    string ModGameLog()
    {
        if (pid != 0 && File.Exists(playLog)) return playLog;
        string directory = ModGameRoot();
        if (directory == null) return "";
        string local = Path.Combine(directory, "log.txt");
        return File.Exists(local) ? local : GameInstallation.DetectLog(directory, ModGameEdition(), DateTime.MinValue);
    }
}
