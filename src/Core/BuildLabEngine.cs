using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

internal static class BuildLabEngine
{
    internal sealed class Preset
    {
        public string Name;
        public int[] Items;
        public Preset(string name, params int[] items) { Name = name; Items = items; }
        public override string ToString() { return Name; }
    }

    public static readonly Preset[] Defaults = {
        new Preset("妈刀 · 硫磺火 · 神圣斗篷", 114, 118, 313),
        new Preset("吐根 · 纵火狂", 149, 223),
        new Preset("科技 X · 圣心", 395, 182),
        new Preset("宝瓶座 · 圣饼 · 献祭续航", 308, 108, 313),
        new Preset("胎儿博士 · 纵火狂", 52, 223),
        new Preset("硫磺火 · 科技 X", 118, 395),
        new Preset("二十／二十 · 圣心", 245, 182)
    };

    public static string Estimate(GuideTelemetry state)
    {
        if (state == null || state.Damage < 0 || state.Delay < 0) return "进入单人局后显示理论输出";
        double dps = state.Damage / 100.0 * 30.0 / (state.Delay / 100.0 + 1);
        var text = new List<string> { "面板单弹 DPS ≈ " + dps.ToString("0.0") };
        if (state.Luck != -1)
        {
            double luck = state.Luck / 100.0;
            if (state.Owned.Contains(110)) text.Add("美瞳石化约 " + Chance(1, Math.Max(2, 5 - luck * 0.15), 0.2));
            if (state.Owned.Contains(103)) text.Add("普通感冒 " + Chance(1, Math.Max(1, 4 - luck * 0.25), 0.25));
        }
        return String.Join(" · ", text);
    }

    static string Chance(double numerator, double denominator, double floor)
    { return Math.Min(1, Math.Max(floor, numerator / denominator)).ToString("0%"); }

    public static Preset Parse(string row)
    {
        var fields = row.Split('|');
        if (fields.Length != 2 || fields[0].Length == 0 || fields[0].Length > 64 || fields[0].Any(Char.IsControl)) return null;
        var tokens = fields[1].Split(',');
        if (tokens.Length > 255) return null;
        var items = new int[tokens.Length];
        for (int i = 0; i < items.Length; i++) if (!Int32.TryParse(tokens[i], out items[i]) || items[i] < 1 || items[i] > 9999) return null;
        return new Preset(fields[0], items);
    }
    public static string Serialize(Preset preset) { return preset.Name + "|" + String.Join(",", preset.Items); }
}

internal sealed partial class PanelWindow
{
    readonly Queue<Entry> presetQueue = new Queue<Entry>();
    string presetRun;
    bool presetPending, dispatchingPreset;
    int presetPedestalCount;
    ComboBox presetChoices;
    Label presetEstimate;
    DungeonButton presetGrant;

    Control BuildLabToolbar()
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = Padding.Empty };
        presetChoices = new DungeonComboBox { Width = 205, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "流派预设" };
        StyleInput(presetChoices);
        ReloadPresets(0);
        var savePreset = new DungeonButton(); Style(savePreset, "保存本局背包", Glyph.Chest);
        savePreset.Click += delegate { SaveCurrentPreset(); };
        presetGrant = new DungeonButton(); Style(presetGrant, "给予整套", Glyph.Charge);
        presetGrant.Click += delegate { BeginPresetGrant(); };
        presetEstimate = new Label { AutoSize = true, ForeColor = DungeonTheme.Important, Margin = new Padding(8, 7, 3, 3) };
        row.Controls.AddRange(new Control[] { presetChoices, savePreset, presetGrant, presetEstimate });
        return row;
    }
    void ReloadPresets(int selected)
    {
        presetChoices.Items.Clear();
        presetChoices.Items.AddRange(BuildLabEngine.Defaults.Concat(userSettings.BuildPresets).Cast<object>().ToArray());
        presetChoices.SelectedIndex = Math.Min(selected, presetChoices.Items.Count - 1);
    }
    void SaveCurrentPreset()
    {
        var guide = LiveGuide;
        if (guide == null || !guide.KnowsOwned || guide.Owned.Length == 0) { PostActionFeedback("读取局内背包后可保存预设。"); return; }
        if (userSettings.BuildPresets.Count >= 30) { PostActionFeedback("自定义预设已达 30 套。"); return; }
        var name = "背包 " + DateTime.Now.ToString("MM-dd HH-mm-ss");
        userSettings.BuildPresets.Add(new BuildLabEngine.Preset(name, (int[])guide.Owned.Clone()));
        userSettings.Changed();
        ReloadPresets(presetChoices.Items.Count);
        PostActionFeedback("已保存「" + name + "」。");
    }
    void BeginPresetGrant()
    {
        var preset = presetChoices.SelectedItem as BuildLabEngine.Preset;
        if (!MutationAllowed || pendingItem != 0 || pendingAction != null || presetPending || preset == null) return;
        var entries = preset.Items.Select(GuideItem).ToArray();
        if (entries.Any(entry => entry == null)) { PostActionFeedback("当前游戏缺少预设中的道具，未开始给予。"); return; }
        if (MessageBox.Show(this, "将逐件给予「" + preset.Name + "」的 " + entries.Length + " 件道具。\n主动栏已满时会在角色附近生成底座，触碰即可替换。里以撒满8格时请留意道具取舍。", "给予整套", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        if (!MutationAllowed || pendingItem != 0 || pendingAction != null) return;
        presetPedestalCount=0;
        foreach (var entry in entries) presetQueue.Enqueue(entry);
        presetRun = grantRunKey;
        presetPending = true;
        PumpPresetGrant();
    }
    void PumpPresetGrant()
    {
        if (!presetPending) return;
        if (!MutationAllowed || presetRun != grantRunKey) { FinishPresetGrant("单人局状态已变化，整套给予已停止。"); return; }
        if (pendingItem != 0 || pendingAction != null) return;
        if (presetQueue.Count == 0) { FinishPresetGrant(presetPedestalCount>0?"整套给予完成，其中 "+presetPedestalCount+" 件主动道具已在角色附近生成底座，触碰即可替换。":"整套给予完成。"); return; }
        var entry = presetQueue.Dequeue();
        dispatchingPreset = true;
        try { QueueGrant(entry); }
        finally { dispatchingPreset = false; }
        if (pendingItem == 0) FinishPresetGrant("整套给予未收到确认，请检查游戏。");
    }
    void FinishPresetGrant(string text)
    {
        presetPending = false;
        presetQueue.Clear();
        presetPedestalCount=0;
        PostActionFeedback(text);
    }
    void UpdateBuildLab()
    {
        if (presetGrant == null) return;
        presetGrant.Enabled = MutationAllowed && pendingItem == 0 && pendingAction == null && !presetPending;
        string text = BuildLabEngine.Estimate(LiveGuide);
        if (presetEstimate.Text != text) presetEstimate.Text = text;
    }
}
