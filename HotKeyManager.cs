using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class HotKeyManager : IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
    readonly Dictionary<int, Action> actions = new Dictionary<int, Action>();
    readonly IntPtr handle;
    public HotKeyManager(IntPtr handle) { this.handle = handle; }
    public bool Add(Keys key, Action action)
    {
        int id = (int)key;
        uint mods=0x4000;
        if((key&Keys.Alt)!=0)mods|=1;
        if((key&Keys.Control)!=0)mods|=2;
        if((key&Keys.Shift)!=0)mods|=4;
        if (actions.ContainsKey(id) || !RegisterHotKey(handle, id, mods, (uint)(key&Keys.KeyCode))) return false;
        actions.Add(id, action);
        return true;
    }
    public bool Dispatch(Message message)
    {
        Action action;
        if (message.Msg != 0x0312 || !actions.TryGetValue(message.WParam.ToInt32(), out action)) return false;
        action();
        return true;
    }
    public void Dispose()
    {
        foreach (int id in actions.Keys) UnregisterHotKey(handle, id);
        actions.Clear();
    }
}

internal sealed partial class PanelWindow
{
    const int TransparentWindow = 0x20, LayeredWindow = 0x80000;
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetExtendedStyle(IntPtr handle, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetExtendedStyle(IntPtr handle, int index, int value);
    UserSettings userSettings;
    HotKeyManager hotKeys;
    string hotKeyWarning = "", preferencesWarning = "";
    bool settingsLive, compactHidden, showWithoutFocus, updatingPreferences;
    readonly ComboBox compactOpacity = new DungeonComboBox();
    readonly CheckBox compactPassThrough = new CheckBox();
    NotifyIcon compactTray;

    void InitializePreferences(bool live)
    {
        settingsLive = live;
        userSettings = new UserSettings(live ? AppDomain.CurrentDomain.BaseDirectory : null);
        userSettings.Load();
        userSettings.WriteFailed += note => preferencesWarning = note;
        HandleCreated += delegate { if (settingsLive) AttachHotKeys(); };
        HandleDestroyed += delegate { if (hotKeys != null) { hotKeys.Dispose(); hotKeys = null; } };
        Disposed += delegate { if (compactTray != null) compactTray.Dispose(); userSettings.Dispose(); };
    }

    void ApplyPreferences()
    {
        updatingPreferences = true;
        quietMode.Checked = userSettings.Quiet;
        followGame.Checked = userSettings.Follow;
        compactPassThrough.Checked = userSettings.ClickThrough;
        SyncCompactOpacityPicker();
        updatingPreferences = false;
        UpdateCompactSettingsMirror();
    }

    void PreferencesChanged()
    {
        if (updatingPreferences) return;
        userSettings.Quiet = quietMode.Checked;
        userSettings.Follow = followGame.Checked;
        userSettings.ClickThrough = compactPassThrough.Checked;
        userSettings.Changed();
        ApplyCompactWindowOptions();
        UpdateCompactSettingsMirror();
        RefreshOverlayLockState();
        NotifyCompanionState();
    }

    Control BuildCompactOptions()
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        SyncCompactOpacityPicker();
        compactOpacity.Width = 67;
        compactOpacity.Margin = new Padding(3, 2, 9, 0);
        compactOpacity.DropDownStyle = ComboBoxStyle.DropDownList;
        compactOpacity.AccessibleName = "小窗透明度";
        StyleInput(compactOpacity);
        compactOpacity.SelectedIndexChanged += delegate {
            if(updatingPreferences||compactOpacity.SelectedItem==null)return;
            int value;if(Int32.TryParse(compactOpacity.SelectedItem.ToString().TrimEnd('%'),out value))SetCompactOpacity(value);
        };
        compactPassThrough.Text = "鼠标穿透";
        compactPassThrough.ForeColor = DungeonTheme.Paper;
        compactPassThrough.AutoSize = true;
        compactPassThrough.CheckedChanged += delegate { PreferencesChanged(); };
        row.Controls.Add(new Label { Text = "透明度", ForeColor = DungeonTheme.Paper, AutoSize = true, Margin = new Padding(4, 6, 3, 0) });
        row.Controls.Add(compactOpacity);
        row.Controls.Add(compactPassThrough);
        return row;
    }

    void AttachHotKeys()
    {
        if (hotKeys != null) hotKeys.Dispose();
        hotKeys = new HotKeyManager(Handle);
        var conflicts = new List<string>();
        Action[] actions = { ToggleCompactByHotKey, () => quietMode.Checked = !quietMode.Checked, () => {if(ModifierHotkeyManager.ForegroundIsaac())DisableAllSwitches();} };
        for (int i = 0; i < actions.Length; i++)
        {
            Keys key = (Keys)userSettings.Shortcuts[i];
            if (!hotKeys.Add(key, actions[i])) conflicts.Add(key.ToString());
        }
        if (!hotKeys.Add((Keys)userSettings.OverlayLockKey, ToggleOverlayLock)) conflicts.Add(OverlayLockLabel);
        RefreshOverlayLockState();
        hotKeyWarning = conflicts.Count == 0 ? "" : String.Join("、", conflicts) + " 全局热键不可用，可继续点击面板操作。";
        UpdateHotKeyLabels();
        RefreshConnectionState();
    }

    protected override bool ShowWithoutActivation { get { return showWithoutFocus; } }

    protected override void WndProc(ref Message message)
    {
        if (compactMode && compactPassThrough.Checked && message.Msg == 0x21) { message.Result = new IntPtr(3); return; }
        if (HandleCompactResize(ref message)) return;
        if (hotKeys == null || !hotKeys.Dispatch(message)) base.WndProc(ref message);
    }

    void DisableAllSwitches()
    {
        if (presetPending) { ClearGrant(""); FinishPresetGrant("已停止整套给予。"); }
        mask = pace = fireRate = 0;
        Changed();
    }

    void ToggleCompactByHotKey()
    {
        if (!compactMode) { SetCompactMode(true); return; }
        if (compactHidden) { RevealCompact(); return; }
        if (compactPassThrough.Checked) compactPassThrough.Checked = false;
        Hide();
        compactHidden = true;
        userSettings.CompactWasHidden = true; userSettings.Changed();
        ApplyCompactWindowOptions();
    }

    void RevealCompact()
    {
        compactPassThrough.Checked = false;
        if (compactHidden)
        {
            compactHidden = false;
            userSettings.CompactWasHidden = false; userSettings.Changed();
            showWithoutFocus = true;
            try { Show(); }
            finally { showWithoutFocus = false; }
        }
        if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, ShowNormalWithoutActivation);
        ApplyCompactWindowOptions();
    }

    void ApplyCompactWindowOptions()
    {
        UpdateCompactHoverTimer();
        if (!IsHandleCreated) return;
        bool transparent = compactMode && compactPassThrough.Checked;
        ApplyCompactAlpha();
        int style = GetExtendedStyle(Handle, -20);
        const int NoActivateWindow = 0x08000000;
        int wanted = transparent ? style | TransparentWindow | LayeredWindow | NoActivateWindow : style & ~(TransparentWindow | NoActivateWindow);
        if (wanted != style) SetExtendedStyle(Handle, -20, wanted);
        // Transparency at nominal 100% still needs an initialized alpha layer for hit testing.
        if (transparent && Opacity == 1.0) Opacity = 254.0 / 255;
        if (settingsLive && (transparent || compactHidden) && compactTray == null)
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("恢复小窗并解除穿透", null, delegate { RevealCompact(); });
            menu.Items.Add("回到主面板", null, delegate { RevealCompact(); SetCompactMode(false); });
            compactTray = new NotifyIcon { Icon = Icon, Text = "以撒随身面板", ContextMenuStrip = menu };
            compactTray.DoubleClick += delegate { RevealCompact(); };
            Disposed += delegate { menu.Dispose(); };
        }
        if (compactTray != null) compactTray.Visible = transparent || compactHidden;
    }
}
