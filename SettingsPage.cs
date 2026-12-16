using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly ComboBox[] shortcutInputs = { new DungeonComboBox(), new DungeonComboBox(), new DungeonComboBox() };
    readonly Label shortcutStatus = new Label();
    DungeonButton warningOff;
    bool synchronizingCompactSettings;
    TrackBar settingsOpacity;
    readonly Label settingsOpacityValue=new Label();
    CheckBox settingsPassThrough, settingsQuiet, settingsFollow;

    Panel CreateSettingsPage()
    {
        var page = Page();
        page.AutoScroll = true;
        var stack = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, RowCount = 8, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int height in new[] { 53, 81, 300, 155, 97, 96, 150, 155 }) stack.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        stack.Controls.Add(PageTitle("存档与设置", Glyph.Key), 0, 0);

        var slot = new DungeonComboBox { Width = 87 };
        InitializeSlotSelector(slot);
        slot.Dock = DockStyle.None;
        slot.Margin = new Padding(3, 8, 8, 1);
        var gameSave = SettingsSection("长期进度存档", slot, SaveBackupButton());
        stack.Controls.Add(gameSave, 0, 1);

        var shortcuts = SettingsSection("全局热键");
        var labels = new[] { "显示 / 隐藏小窗", "切换安静模式", "关闭全部修改" };
        var keyRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty };
        for (int i = 0; i < shortcutInputs.Length; i++)
        {
            int index = i;
            var input = shortcutInputs[i];
            input.Width = 83;
            input.DropDownStyle = ComboBoxStyle.DropDownList;
            input.AccessibleName = labels[i];
            input.Items.AddRange(new object[] { "F8", "F9", "F10", "F11", "F12" });
            StyleInput(input);
            input.SelectedIndex = userSettings.Shortcuts[i] - (int)Keys.F8;
            input.SelectedIndexChanged += delegate { SetShortcut(index); };
            var group = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 10, 3) };
            group.Controls.Add(new Label { Text = labels[i], ForeColor = DungeonTheme.Paper, AutoSize = true, Margin = new Padding(3, 7, 2, 0) });
            group.Controls.Add(input);
            keyRow.Controls.Add(group);
        }
        var keySummary = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        keySummary.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        keySummary.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        keySummary.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        shortcutStatus.Dock = DockStyle.Fill;
        shortcutStatus.ForeColor = DungeonTheme.Important;
        shortcutStatus.AutoEllipsis = true;
        keySummary.Controls.Add(keyRow, 0, 0);
        keySummary.Controls.Add(shortcutStatus, 0, 1);
        keySummary.Controls.Add(BuildFooterPreferences(),0,2);
        shortcuts.Controls.Add(keySummary, 0, 1);
        stack.Controls.Add(shortcuts, 0, 2);

        settingsOpacity = new TrackBar { Minimum=35,Maximum=100,Value=OverlayOpacityPolicy.Clamp(userSettings.Opacity),SmallChange=1,LargeChange=5,TickStyle=TickStyle.None,AutoSize=false,Width=150,Height=27,BackColor=DungeonTheme.Night,AccessibleName="小窗透明度（35%至100%）",Margin=new Padding(0,3,0,0) };
        settingsOpacityValue.Width=45;settingsOpacityValue.Height=26;settingsOpacityValue.ForeColor=DungeonTheme.Linen;settingsOpacityValue.TextAlign=ContentAlignment.MiddleLeft;settingsOpacityValue.Text=userSettings.Opacity+"%";
        settingsPassThrough = SettingsCheck("鼠标穿透");
        settingsQuiet = SettingsCheck("安静模式");
        settingsFollow = SettingsCheck("切出游戏时收起");
        settingsOpacity.ValueChanged += delegate { if (!synchronizingCompactSettings) SetCompactOpacity(settingsOpacity.Value); };
        settingsPassThrough.CheckedChanged += delegate { if (!synchronizingCompactSettings) compactPassThrough.Checked = settingsPassThrough.Checked; };
        settingsQuiet.CheckedChanged += delegate { if (!synchronizingCompactSettings) quietMode.Checked = settingsQuiet.Checked; };
        settingsFollow.CheckedChanged += delegate { if (!synchronizingCompactSettings) followGame.Checked = settingsFollow.Checked; };
        var opacityLabel = new Label { Text = "透明度", ForeColor = DungeonTheme.Paper, AutoSize = true, Margin = new Padding(3, 7, 3, 0) };
        stack.Controls.Add(SettingsSection("置顶小窗", opacityLabel, settingsOpacity, settingsOpacityValue, settingsPassThrough, settingsQuiet, settingsFollow, BuildOverlayLockSetting()), 0, 3);

        var vocabulary = new Label { Text = CatalogOverrides.AliasStatus + "\r\n" + CatalogOverrides.CatalogStatus,
            AutoSize = true, ForeColor = DungeonTheme.Paper, Margin = new Padding(4) };
        stack.Controls.Add(SettingsSection("外置词库 · 重启面板后生效", vocabulary), 0, 4);
        var spriteStatus = new Label { AutoSize = true, ForeColor = DungeonTheme.Muted, MaximumSize = new Size(440, 34), AutoEllipsis = true };
        Action update = () => spriteStatus.Text = String.IsNullOrWhiteSpace(userSettings.SpriteDirectory)
            ? "自动查找 EXE 旁的 Assets/sprites 与游戏资源" : userSettings.SpriteDirectory;
        var chooseSprites = new DungeonButton { Width = 160, Height = 30 };
        Style(chooseSprites, "指定本地贴图目录", Glyph.Chest);
        chooseSprites.Click += delegate {
            using (var folder = new FolderBrowserDialog { Description = "选择包含 collectibles、trinkets、cards 子目录的贴图目录", ShowNewFolderButton = false })
            {
                if (System.IO.Directory.Exists(userSettings.SpriteDirectory)) folder.SelectedPath = userSettings.SpriteDirectory;
                if (folder.ShowDialog(this) != DialogResult.OK) return;
                userSettings.SpriteDirectory = folder.SelectedPath;
                userSettings.Changed();
                ReloadSprites(true);
                update();
            }
        };
        var resetSprites = new DungeonButton { Width = 91, Height = 30 };
        Style(resetSprites, "恢复自动", Glyph.None);
        resetSprites.Click += delegate { userSettings.SpriteDirectory = ""; userSettings.Changed(); ReloadSprites(true); update(); };
        update();
        stack.Controls.Add(SettingsSection("本地像素贴图", chooseSprites, resetSprites, spriteStatus), 0, 5);
        stack.Controls.Add(VoiceSettingsSection(), 0, 6);
        stack.Controls.Add(PracticalSettingsButtons(), 0, 7);
        page.Controls.Add(stack);
        return page;
    }

    static TableLayoutPanel SettingsSection(string title, params Control[] controls)
    {
        var section = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            BackColor = DungeonTheme.Night, Margin = new Padding(0, 0, 0, 7), Padding = new Padding(9, 4, 9, 4) };
        section.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        section.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        section.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, ForeColor = DungeonTheme.Important,
            Font = DungeonTheme.RailType, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        if (controls.Length != 0)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = true };
            row.Controls.AddRange(controls);
            section.Controls.Add(row, 0, 1);
        }
        return section;
    }

    static CheckBox SettingsCheck(string title)
    {
        return new CheckBox { Text = title, ForeColor = DungeonTheme.Paper, AutoSize = true, Margin = new Padding(8, 6, 4, 3) };
    }

    void UpdateCompactSettingsMirror()
    {
        if (settingsOpacity == null) return;
        synchronizingCompactSettings = true;
        try
        {
            settingsOpacity.Value=OverlayOpacityPolicy.Clamp(userSettings.Opacity);
            settingsOpacityValue.Text=settingsOpacity.Value+"%";
            settingsHotkeyBarVisible.Checked=userSettings.CompactHotkeyBarVisible;
            settingsPassThrough.Checked = compactPassThrough.Checked;
            settingsQuiet.Checked = quietMode.Checked;
            settingsFollow.Checked = followGame.Checked;
        }
        finally { synchronizingCompactSettings = false; }
    }

    void SetShortcut(int index)
    {
        if (updatingPreferences || shortcutInputs[index].SelectedIndex < 0) return;
        int key = (int)Keys.F8 + shortcutInputs[index].SelectedIndex;
        if (userSettings.Shortcuts[index] == key) return;
        if (userSettings.Shortcuts.Contains(key) || userSettings.ModifierBindings.Any(binding => (binding & (int)Keys.KeyCode) == key))
        {
            shortcutInputs[index].SelectedIndex = userSettings.Shortcuts[index] - (int)Keys.F8;
            shortcutStatus.Text = "该按键已绑定到面板的另一项操作。";
            return;
        }
        userSettings.Shortcuts[index] = key;
        userSettings.Changed();
        if (settingsLive && IsHandleCreated) AttachHotKeys();
        else UpdateHotKeyLabels();
    }

    void UpdateHotKeyLabels()
    {
        if (warningOff != null) warningOff.Text = "一键全关 (" + (Keys)userSettings.Shortcuts[2] + ")";
        shortcutStatus.Text = hotKeyWarning;
        if(compactHost!=null)RefreshCompactHotkeyBar();
    }

    static bool ConfirmRisk(IWin32Window owner, string title, string body)
    {
        return DarkControls.Notice(owner, body, title, true) == DialogResult.Yes;
    }
}
