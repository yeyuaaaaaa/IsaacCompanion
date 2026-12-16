using System;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    static readonly Regex NativeRunSeed = new Regex(@"^RNG Start Seed: [A-Z0-9 ]{4,12} \([0-9]{1,10}\) \[(Daily|Net|New|Continue|Rerun), -?[0-9]{1,10}\]$", RegexOptions.CultureInvariant);
    string safetyMode = "", nativeSafetyMode = "";
    string EffectiveSafetyMode { get { return nativeSafetyMode.Length != 0 ? nativeSafetyMode : safetyMode; } }
    DateTime safetyUntil;
    bool MutationAllowed { get { return Edition != IsaacEdition.Unsupported && linked && ready && HasV3 && EffectiveSafetyMode == "solo" && DateTime.UtcNow < safetyUntil; } }
    string SafetyMessage
    {
        get
        {
            switch (EffectiveSafetyMode)
            {
                case "online": return "当前为联机，修改功能已自动锁定。";
                case "daily": return "当前为每日挑战，修改功能已自动锁定。";
                case "coop": return "当前为多人局，修改功能已自动锁定。";
                default: return "等待桥接协议确认单人局，修改功能已锁定。";
            }
        }
    }

    bool ReadNativeSafety(string line)
    {
        const string prefix = "RNG Start Seed: ";
        int start = line.IndexOf(prefix, StringComparison.Ordinal);
        if (start < 0) return false;
        var match = NativeRunSeed.Match(line.Substring(start));
        if (!match.Success) return false;
        string marker = match.Groups[1].Value;
        nativeSafetyMode = marker == "Daily" ? "daily" : marker == "Net" ? "online" : "";
        ResetSafety();
        if (!readingInitialLog) RefreshSafetyControls();
        return true;
    }

    void ResetSafety()
    {
        safetyMode = "";
        safetyUntil = DateTime.MinValue;
        ClearAction();
        mask = pace = fireRate = 0;
    }

    void ObserveSafety(string mode)
    {
        if (mode != "solo" && mode != "online" && mode != "daily" && mode != "coop") return;
        safetyMode = mode;
        safetyUntil = DateTime.UtcNow.AddSeconds(3);
        EnforceSafety();
        RefreshSafetyControls();
    }

    void RefreshSafetyControls()
    {
        RefreshSwitches();
        RefreshTestActions();
        RefreshGrant();
        RefreshConnectionState();
    }

    void EnforceSafety()
    {
        if (!bridgeFireRateSupported && fireRate != 0) { fireRate = 0; revision++; }
        if (MutationAllowed) return;
        if (mask != 0 || pace != 0 || fireRate != 0) revision++;
        mask = pace = fireRate = 0;
        if (pendingItem != 0) ClearGrant(SafetyMessage);
        ClearAction();
    }

    readonly Control[] oneShotButtons = new Control[6];
    string pendingAction;
    int actionTicket;
    DateTime actionUntil;

    Control BuildTestActions()
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = Padding.Empty };
        for (int i = 0; i < 3; i++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
        for (int i = 0; i < 2; i++) row.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var keys = new[] { "clear", "charge", "curse", "coins", "bombs", "keys" };
        var labels = new[] { "清除本房敌人", "主动满充能", "移除本层诅咒", "生成 10 硬币", "生成 10 炸弹", "生成 10 钥匙" };
        var glyphs = new[] { Glyph.Cross, Glyph.Charge, Glyph.Shield, Glyph.Coin, Glyph.Bomb, Glyph.Key };
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            var button = new DungeonButton { Enabled = false };
            Style(button, labels[i], glyphs[i]);
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(2, 1, 4, 2);
            button.Click += delegate { QueueAction(key); };
            row.Controls.Add(ModifierBadge(button, i + 9), i % 3, i / 3);
            oneShotButtons[i] = button;
        }
        return row;
    }

    void QueueAction(string action)
    {
        if (!MutationAllowed || presetPending || pendingAction != null || pendingItem != 0) return;
        pendingAction = action;
        actionTicket++;
        actionUntil = DateTime.UtcNow.AddSeconds(12);
        PostActionFeedback("等待游戏执行单次动作。");
        Changed();
    }

    void RefreshTestActions()
    {
        if (pendingAction != null && DateTime.UtcNow >= actionUntil)
        {
            ClearAction();
            PostActionFeedback("单次动作未收到确认，请先检查游戏中的结果。");
        }
        bool enabled = MutationAllowed && !presetPending && pendingAction == null && pendingItem == 0;
        foreach (Control button in oneShotButtons) if (button != null) button.Enabled = enabled;
    }

    void ClearAction() { pendingAction = null; }

    string AppendActionCommand(string command)
    {
        if (pendingAction == null || !MutationAllowed || DateTime.UtcNow >= actionUntil) return command;
        return String.Format(CultureInfo.InvariantCulture, "{0} action={1} actionTicket={2} run={3}",
            command, pendingAction, actionTicket, grantRunKey);
    }

    void ReadActionReply(System.Collections.Generic.Dictionary<string, string> packet)
    {
        if (pendingAction == null || BridgeFields.Number(packet, "actionTicket", -1) != actionTicket) return;
        string result = BridgeFields.Get(packet, "result");
        ClearAction();
        switch (result)
        {
            case "OK": PostActionFeedback("已执行单次测试动作。"); break;
            case "EMPTY": PostActionFeedback("当前没有可处理的敌人、主动道具或楼层诅咒。"); break;
            case "LOCKED": PostActionFeedback(SafetyMessage); break;
            default: PostActionFeedback("游戏未能执行该动作。"); break;
        }
    }

    void PostActionFeedback(string message)
    {
        recentGrantFeedback = message;
        grantFeedbackUntil = DateTime.UtcNow.AddSeconds(7);
        RefreshConnectionState();
    }
}
