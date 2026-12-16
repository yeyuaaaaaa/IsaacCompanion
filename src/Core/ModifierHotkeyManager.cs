using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class ModifierHotkeyManager : NativeWindow, IDisposable
{
    const int BaseId = 4800, Count = ModifierState.BindingCount, NoRepeat = 0x4000;
    readonly int[] bindings;
    readonly bool[] registered = new bool[Count];
    readonly Action<int> fire;
    readonly Action<string> feedback;
    bool active, recording, disposed;
    readonly ForegroundEvent foregroundEvent;
    readonly Timer foregroundPoll = new Timer { Interval = 150 };
    IntPtr foregroundHook;
    bool wasForeground;
    delegate void ForegroundEvent(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, ForegroundEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    public ModifierHotkeyManager(int[] bindings, Action<int> fire, Action<string> feedback)
    {
        this.bindings = bindings;
        this.fire = fire;
        this.feedback = feedback;
        CreateHandle(new CreateParams { Caption = "Isaac Panel Modifier Shortcuts", Parent = new IntPtr(-3) });
        foregroundEvent = delegate { RefreshForeground(); };
        foregroundHook = SetWinEventHook(3, 3, IntPtr.Zero, foregroundEvent, 0, 0, 0);
        foregroundPoll.Tick += delegate { RefreshForeground(); };
        if (foregroundHook == IntPtr.Zero) foregroundPoll.Start();
    }

    public static bool Accept(Keys value, int[] reserved)
    {
        Keys key = value & Keys.KeyCode;
        Keys mods = value & Keys.Modifiers;
        if ((int)value != (int)(key | (mods & (Keys.Control | Keys.Alt | Keys.Shift)))) return false;
        if (value == (Keys.Control | Keys.K) || reserved.Contains((int)key) || key == Keys.F12 || key == Keys.Escape || key == Keys.None || key == Keys.Menu || key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.ProcessKey) return false;
        if (mods == Keys.None && new[] { Keys.W, Keys.A, Keys.S, Keys.D, Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Space, Keys.E, Keys.Q, Keys.Tab, Keys.R }.Contains(key)) return false;
        return (int)key >= 8 && (int)key <= 254;
    }

    public static string Label(int value)
    {
        if (value == 0) return "设键";
        Keys key = (Keys)value & Keys.KeyCode;
        string name = key >= Keys.NumPad0 && key <= Keys.NumPad9 ? "Num" + (key - Keys.NumPad0) : key.ToString();
        return ((((Keys)value & Keys.Control) != 0) ? "Ctrl+" : "") + ((((Keys)value & Keys.Alt) != 0) ? "Alt+" : "")
            + ((((Keys)value & Keys.Shift) != 0) ? "Shift+" : "") + name;
    }

    bool Register(int index, int value)
    {
        Keys keys = (Keys)value;
        uint mods = NoRepeat;
        if ((keys & Keys.Alt) != 0) mods |= 1;
        if ((keys & Keys.Control) != 0) mods |= 2;
        if ((keys & Keys.Shift) != 0) mods |= 4;
        return RegisterHotKey(Handle, BaseId + index, mods, (uint)(keys & Keys.KeyCode));
    }

    public bool Available(int index, int candidate)
    {
        if (candidate == 0) return true;
        if (!Register(index, candidate)) return false;
        UnregisterHotKey(Handle, BaseId + index);
        return true;
    }

    public void SetRecording(bool value) { recording = value; Apply(false); }
    public void SetActive(bool value) { if (active != value) { active = value; Apply(false); } }
    public void Apply(bool report)
    {
        if (disposed) return;
        for (int i = 0; i < Count; i++)
        {
            if (registered[i]) UnregisterHotKey(Handle, BaseId + i);
            registered[i] = false;
        }
        wasForeground = ForegroundIsaac();
        if (!active || recording || !wasForeground) return;
        for (int i = 0; i < Count; i++)
        {
            if (bindings[i] == 0) continue;
            registered[i] = Register(i, bindings[i]);
            if (!registered[i] && report) feedback("快捷键已被占用 · " + Label(bindings[i]));
        }
    }
    void RefreshForeground()
    {
        if (disposed) return;
        bool current = ForegroundIsaac();
        if (current != wasForeground) Apply(false);
    }
    protected override void WndProc(ref Message message)
    {
        int index = message.WParam.ToInt32() - BaseId;
        if (message.Msg == 0x0312 && !recording && active && index >= 0 && index < Count && registered[index]) { if (ForegroundIsaac()) fire(index); return; }
        base.WndProc(ref message);
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    internal static bool AcceptForeground(uint foreground,uint own,string processName)
    {return foreground!=0&&(foreground==own||String.Equals(processName,"isaac-ng",StringComparison.OrdinalIgnoreCase));}
    internal static bool ForegroundIsaac()
    {
        uint process;
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out process) == 0 || process == 0) return false;
        if(AcceptForeground(process,GetCurrentProcessId(),null))return true;
        try { using (var current = System.Diagnostics.Process.GetProcessById((int)process)) return AcceptForeground(process,GetCurrentProcessId(),current.ProcessName); }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
    public void Dispose()
    {
        active = false;
        Apply(false);
        disposed = true;
        foregroundPoll.Stop(); foregroundPoll.Dispose();
        if (foregroundHook != IntPtr.Zero) { UnhookWinEvent(foregroundHook); foregroundHook = IntPtr.Zero; }
        DestroyHandle();
    }
}

internal sealed partial class PanelWindow
{
    ModifierHotkeyManager modifierHotkeys;
    readonly DungeonButton[] modifierBadges = new DungeonButton[ModifierState.BindingCount];
    readonly ToolTip modifierBadgeTips = new ToolTip();
    static readonly string[] TestActionKeys = { "clear", "charge", "curse", "coins", "bombs", "keys" };

    void InitializeModifierHotkeys()
    {
        Disposed += delegate { modifierBadgeTips.Dispose(); };
        if (!observeGame) return;
        modifierHotkeys = new ModifierHotkeyManager(userSettings.ModifierBindings, FireModifierHotkey, PostActionFeedback);
        FormClosed += delegate { modifierHotkeys.Dispose(); modifierHotkeys = null; };
    }
    void FireModifierHotkey(int index)
    {
        if (!MutationAllowed) return;
        if (index < 9 || index == ModifierState.TimerIndex)
        {
            if(index==ModifierState.AttackIndex&&!bridgeFireRateSupported){PostActionFeedback("超级攻速需更新桥接并重启游戏");return;}
            ToggleModifier(index);
            string name=index==ModifierState.TimerIndex?"停止计时":features[index];
            PostActionFeedback("热键 · " + name + (index == 7 ? " · 档位 " + pace : index==ModifierState.AttackIndex?" · "+ModifierState.FireRateCaption(fireRate):ModifierIsActive(index)?" · 开启":" · 关闭"));
        }
        else QueueAction(TestActionKeys[index - 9]);
    }
    void ToggleModifier(int index)
    {
        if (!MutationAllowed) return;
        if(index==ModifierState.AttackIndex)
        {if(!bridgeFireRateSupported){PostActionFeedback("超级攻速需更新桥接并重启游戏");return;}fireRate=(fireRate+1)%4;}
        else if (index == 7) pace = (pace + 1) % 3;
        else if(index==ModifierState.TimerIndex)mask^=ModifierState.TimerBit;
        else mask ^= bits[index];
        Changed();
    }

    Control ModifierBadge(Control button, int index)
    {
        var wrapper = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, Margin = button.Margin };
        button.Margin = Padding.Empty;
        button.Dock = DockStyle.Fill;
        wrapper.Controls.Add(button);
        bool card = index < switches.Length;
        var badge = new DungeonButton { Text = ModifierHotkeyManager.Label(userSettings.ModifierBindings[index]),
            AccessibleName = "设置修改快捷键", TabStop = true };
        modifierBadges[index] = badge;
        if (card)
        {
            badge.Size = new Size(48, 24);
            badge.CompactBadge = true;
            badge.Kind = DungeonButtonKind.Quiet;
            badge.ForeColor = Color.FromArgb(0xd6, 0xcc, 0xc2);
            button.Controls.Add(badge);
            button.Layout += delegate { badge.Location = new Point(Math.Max(1, button.ClientSize.Width - badge.Width - 7), 5); };
        }
        else
        {
            wrapper.Controls.Add(badge);
            badge.Width = 66;
            badge.Dock = DockStyle.Right;
        }
        badge.BringToFront();
        Action updateTip = () => modifierBadgeTips.SetToolTip(badge, "快捷键 · " + badge.Text);
        badge.TextChanged += delegate { updateTip(); };
        updateTip();
        badge.Click += delegate { RecordModifier(index); };
        button.MouseUp += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Right) RecordModifier(index); };
        return wrapper;
    }

    void RecordModifier(int index)
    {
        if (modifierHotkeys != null) modifierHotkeys.SetRecording(true);
        try
        {
            using (var dialog = new DungeonForm { Text = "修改热键", Width = 425, Height = 145, StartPosition = FormStartPosition.CenterParent, KeyPreview = true, MinimizeBox = false, MaximizeBox = false })
            {
                var caption = new Label { Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter, ForeColor = DungeonTheme.Paper, Text = "请按键 · Esc 清除" };
                dialog.Controls.Add(caption);
                dialog.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu) return;
                    e.SuppressKeyPress = true;
                    int candidate = e.KeyCode == Keys.Escape ? 0 : (int)e.KeyData;
                    if (candidate != 0 && (candidate == userSettings.OverlayLockKey || !ModifierHotkeyManager.Accept(e.KeyData, userSettings.Shortcuts) ||
                        userSettings.ModifierBindings.Where((value, i) => i != index).Contains(candidate) ||
                        modifierHotkeys != null && !modifierHotkeys.Available(index, candidate)))
                    { caption.Text = "此键不可用或已占用，请换一个按键"; return; }
                    userSettings.ModifierBindings[index] = candidate;
                    modifierBadges[index].Text = index==ModifierState.TimerIndex?"设":ModifierHotkeyManager.Label(candidate);
                    if(index==ModifierState.TimerIndex)RefreshStopTimer();
                    userSettings.Changed();
                    RefreshHotkeyPreferences();
                    dialog.Close();
                };
                dialog.ShowDialog(this);
            }
        }
        finally { if (modifierHotkeys != null) modifierHotkeys.SetRecording(false); }
    }

    Control ClearModifierKeysButton()
    {
        var button = new DungeonButton();
        Style(button, "清空热键", Glyph.Cross);
        button.Click += delegate {
            Array.Clear(userSettings.ModifierBindings, 0, userSettings.ModifierBindings.Length);
            foreach (var badge in modifierBadges) if (badge != null) badge.Text = "设键";
            RefreshStopTimer();
            if (modifierHotkeys != null) modifierHotkeys.Apply(true);
            userSettings.Changed();
            RefreshHotkeyPreferences();
            PostActionFeedback("已清空修改热键。");
        };
        return button;
    }
}
