using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly Panel[] pages = new Panel[8];
    readonly Panel pageHost = new Panel();
    readonly Label connectionState = new Label();
    int selectedPage;

    static readonly Glyph[] FeatureEmblems = { Glyph.Heart, Glyph.Shield, Glyph.Bolt, Glyph.Coin, Glyph.Bomb, Glyph.Key, Glyph.Tear, Glyph.Boot, Glyph.Charge };
    static readonly Color[] FeatureAccents = { Color.FromArgb(225, 112, 100), Color.FromArgb(164, 190, 204), Color.FromArgb(232, 160, 94), Color.FromArgb(232, 181, 91), Color.FromArgb(209, 130, 120), Color.FromArgb(223, 196, 130), Color.FromArgb(166, 193, 188), Color.FromArgb(201, 157, 122), Color.FromArgb(166, 191, 135) };

    static readonly Icon CandleIcon = LoadCandleIcon();

    static Icon LoadCandleIcon()
    {
        using (var stream = typeof(PanelWindow).Assembly.GetManifestResourceStream("DungeonCandle.ico"))
        using (var icon = new Icon(stream))
            return (Icon)icon.Clone();
    }

    void BuildDungeonShell()
    {
        Icon = CandleIcon;
        Font = new Font("Microsoft YaHei UI", 10f);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = DungeonTheme.Night;
        ForeColor = DungeonTheme.Linen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        Size = new Size(1120, 766);
        MinimumSize = new Size(960, 640);
        var layout = new DungeonSurface { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Padding = new Padding(13, 8, 13, 9) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        fullLayout = layout;
        Controls.Add(layout);
        BuildCompactLayout();
        layout.Controls.Add(BuildHeader(), 0, 0);
        layout.Controls.Add(BuildGlobalStatus(), 0, 1);
        layout.Controls.Add(BuildModificationWarning(), 0, 2);

        var corridor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0), BackColor = DungeonTheme.Edge, Padding = new Padding(1) };
        corridor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 163));
        corridor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        corridor.Controls.Add(BuildNavigation(), 0, 0);
        pageHost.Dock = DockStyle.Fill;
        pageHost.Margin = new Padding(1, 0, 0, 0);
        pageHost.BackColor = DungeonTheme.Surface;
        corridor.Controls.Add(pageHost, 1, 0);

        pages[0] = CreateTrainer();
        pages[1] = CreateRun();
        pages[2] = CreateLibrary();
        pages[3] = CreateGrantPage();
        pages[4] = CreateChallengesPage();
        pages[5] = CreateSettingsPage();
        pages[6] = CreateAiGuidePage();
        pages[7] = CreateModManagerPage();
        foreach (var page in pages)
        {
            page.Dock = DockStyle.Fill;
            pageHost.Controls.Add(page);
        }
        layout.Controls.Add(corridor, 0, 3);
        layout.Controls.Add(BuildStatusBar(), 0, 4);
        BuildSearchOverlay();
        CompanionStateChanged += RefreshTrackedGoal;
        CompanionStateChanged += RefreshCompact;
        CompanionStateChanged += RefreshGlobalStatus;
        ShowPage(0);
        BufferedControls.EnableTree(this);
    }

    Control BuildHeader()
    {
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, Margin = new Padding(0, 0, 0, 6), BackColor = Color.Transparent };
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 109));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 173));
        var emblem = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0, 3, 6, 3) };
        emblem.Paint += delegate(object sender, PaintEventArgs e) {
            var disc = new Rectangle(5, (emblem.Height - 46) / 2, 46, 46);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(DungeonTheme.Night)) e.Graphics.FillEllipse(fill, disc);
            using (var ring = new Pen(DungeonTheme.Glow, 1)) e.Graphics.DrawEllipse(ring, disc);
            DungeonIcons.Paint(e.Graphics, Glyph.Candle, Rectangle.Inflate(disc, -7, -7), DungeonTheme.Paper, DungeonTheme.Red);
        };
        var wordmark = new Label {
            Text = "以撒随身面板", Font = DungeonTheme.BrandType, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = DungeonTheme.Linen,
            BackColor = Color.Transparent, Margin = new Padding(2, 0, 0, 0)
        };
        pin.Text = "窗口置顶"; pin.ForeColor = DungeonTheme.Linen; pin.AutoSize = true; pin.Anchor = AnchorStyles.None;
        pin.CheckedChanged += delegate { TopMost = pin.Checked; };
        Style(connect, "连接 / 安装桥接", Glyph.Link, true);
        connect.Size = new Size(173, 41); connect.Anchor = AnchorStyles.Right;
        connect.Click += delegate { Connect(); };
        header.Controls.Add(emblem, 0, 0); header.Controls.Add(wordmark, 1, 0); header.Controls.Add(BuildQuickGuideButton(), 2, 0); header.Controls.Add(pin, 3, 0); header.Controls.Add(BuildOverlayHeaderActions(), 4, 0); header.Controls.Add(connect, 5, 0);
        Style(compactToggle, "精简置顶", Glyph.Pin);
        compactToggle.Size = new Size(120, 41);
        compactToggle.Anchor = AnchorStyles.None;
        compactToggle.Click += delegate { CloseGlobalSearch(); SetCompactMode(true); };
        return header;
    }

    void ShowPage(int index)
    {
        SaveNavigationBefore();
        CloseGlobalSearch();
        selectedPage = index;
        if (index == 4) RefreshChallenges();
        pageHost.SuspendLayout();
        try
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visible = i == index;

            }
            pages[index].BringToFront();
            RefreshSidebarSelection();
        }
        finally { pageHost.ResumeLayout(true); }
        if (index == 7 && modManagerPage != null) modManagerPage.PageEntered();
        RememberNavigation();
    }

    Control BuildStatusBar()
    {
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 8, 0, 0), BackColor = DungeonTheme.Night };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 134));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        status.Dock = DockStyle.Fill; status.TextAlign = ContentAlignment.MiddleLeft; status.AutoEllipsis = true;
        status.Margin = new Padding(10, 0, 5, 0); status.ForeColor = DungeonTheme.Muted; status.Font = DungeonTheme.LabelType;
        connectionState.AutoSize = false; connectionState.Dock = DockStyle.Fill; connectionState.TextAlign = ContentAlignment.MiddleCenter;
        connectionState.Margin = new Padding(0); connectionState.Font = DungeonTheme.RailType;
        connectionState.BackColor = DungeonTheme.Surface;
        RefreshConnectionState();
        bar.Controls.Add(connectionState, 0, 0); bar.Controls.Add(status, 1, 0);
        return bar;
    }

    void RefreshConnectionState()
    {
        string badge, hint;
        Color color = DungeonTheme.Glow;
        if (connectionError != null || Edition == IsaacEdition.Unsupported)
        {
            badge = "连接失败";
            hint = connectionError ?? "当前游戏版本不受支持：" + gameVersion;
        }
        else if (DeploymentPending)
        {
            badge = "等待重启";
            hint = "桥接已部署。请退出并重开游戏，在 MODS 菜单按 Tab 启用 Mod，再连接。打过一次妈腿后开 Mod 可正常解锁成就。";
        }
        else if (pid == 0)
        {
            badge = "未找到游戏";
            hint = "请启动忏悔或忏悔+，也可以先安装桥接。";
            color = DungeonTheme.Muted;
        }
        else if (EffectiveSafetyMode == "daily" || EffectiveSafetyMode == "online" || EffectiveSafetyMode == "coop")
        {
            badge = "修改已锁定";
            color = DungeonTheme.WarningText;
            hint = SafetyMessage;
        }
        else if (!linked)
        {
            badge = "等待连接";
            hint = "已找到游戏。请点击「连接 / 安装桥接」。";
        }
        else if (bridgeSoloOnly)
        {
            badge = "等待单人局";
            hint = "桥接仅在单人局中提供实时数据和修改。";
        }
        else if (!ready)
        {
            badge = bridgeLoaded && !bridgeRunActive ? "已连接 · 等进局" : "等待桥接";
            hint = bridgeLoaded && !bridgeRunActive ? "游戏已加载桥接。进入单人局后开始更新房间数据。"
                : "等待游戏回应。请确认 Mods 已启用，并进入单人局。";
        }
        else if (!MutationAllowed)
        {
            badge = "修改已锁定";
            hint = SafetyMessage;
        }
        else if (ActiveRoom() == null)
        {
            badge = roomSnapshot == null ? "等待房间数据" : "房间数据暂停";
            hint = roomSnapshot == null ? "已连接到本局。正在等待第一份房间数据。"
                : "暂未收到新的房间数据。切回游戏后可继续更新。";
        }
        else
        {
            badge = "房间实时更新";
            color = DungeonTheme.Success;
            hint = confirmedRevision != revision ? "开关已发送，等待游戏确认。"
                : mask != 0 || pace != 0 || fireRate != 0 ? "房间数据正在更新 · 修改已开启" : "房间数据正在更新 · 所有修改关闭";
        }
        connectionState.Text = badge;
        connectionState.ForeColor = color;
        string warnings = String.Join(" ", new[] { hotKeyWarning, preferencesWarning }.Where(message => !String.IsNullOrEmpty(message)));
        if (MutationAllowed) hint = FooterHint(hint);
        status.Text = warnings.Length == 0 ? hint : warnings + "  " + hint;
        NotifyCompanionState();
    }

    static void Style(DungeonButton button, string text, Glyph glyph, bool primary = false)
    {
        button.Text = text;
        button.Emblem = glyph;
        button.Size = new Size(text.Length > 6 ? 151 : 132, 34);
        button.Kind = primary ? DungeonButtonKind.Primary : DungeonButtonKind.Quiet;
    }

    static void StyleInput(Control field)
    {
        DarkControls.Input(field);
    }

    static Panel Page()
    {
        return new Panel { BackColor = DungeonTheme.Surface, Padding = new Padding(17, 11, 17, 10) };
    }

    static Control PageTitle(string title, Glyph glyph)
    {
        var heading = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 5), BackColor = DungeonTheme.Surface };
        heading.Paint += delegate(object sender, PaintEventArgs e) {
            DungeonIcons.Paint(e.Graphics, glyph, new Rectangle(1, 7, 30, 30), DungeonTheme.Paper, DungeonTheme.Night);
            DungeonTheme.Text(e.Graphics, title, DungeonTheme.PageType, DungeonTheme.Linen, new Rectangle(40, 0, heading.Width - 41, 43));
            using (var pen = new Pen(DungeonTheme.Edge)) e.Graphics.DrawLine(pen, 0, heading.Height - 1, heading.Width, heading.Height - 1);
        };
        heading.AccessibleName = title;
        return heading;
    }
}
