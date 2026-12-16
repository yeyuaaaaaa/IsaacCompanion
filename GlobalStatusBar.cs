using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly ComboBox statusSlots = new DungeonComboBox();
    readonly Label statusBridge = new Label(), statusSafety = new Label(), statusModCount = new Label();
    readonly Label activeWarning = new Label();
    TableLayoutPanel warningStrip;
    readonly ToolTip warningTip = new ToolTip();
    bool changingSlot;
    event Action CompanionStateChanged;

    Control BuildGlobalStatus()
    {
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1,
            Margin = new Padding(0, 0, 0, 5), Padding = new Padding(7, 3, 7, 3), BackColor = DungeonTheme.Night };
        bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (int width in new[] { 76, 125, 134, 82 }) bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        InitializeSlotSelector(statusSlots);
        bar.Controls.Add(statusSlots, 0, 0);
        var chips = new[] { statusBridge, statusSafety, statusModCount };
        for (int i = 0; i < chips.Length; i++)
        {
            chips[i].Dock = DockStyle.Fill;
            chips[i].TextAlign = ContentAlignment.MiddleCenter;
            chips[i].AutoEllipsis = true;
            chips[i].Font = DungeonTheme.LabelType;
            bar.Controls.Add(chips[i], i + 1, 0);
        }
        bar.Controls.Add(BuildGlobalSearchBox(), 4, 0);
        return bar;
    }

    void InitializeSlotSelector(ComboBox selector)
    {
        selector.Items.AddRange(new object[] { "档 1", "档 2", "档 3" });
        selector.AccessibleName = "所选存档";
        selector.DropDownStyle = ComboBoxStyle.DropDownList;
        selector.Dock = DockStyle.Fill;
        StyleInput(selector);
        selector.SelectedIndex = Math.Max(0, slots.SelectedIndex);
        selector.SelectedIndexChanged += delegate {
            if (!changingSlot && selector.SelectedIndex >= 0) slots.SelectedIndex = selector.SelectedIndex;
        };
        slots.SelectedIndexChanged += delegate {
            changingSlot = true;
            try { selector.SelectedIndex = slots.SelectedIndex; }
            finally { changingSlot = false; }
        };
    }

    Control BuildModificationWarning()
    {
        warningStrip = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            Margin = new Padding(0, 0, 0, 5), BackColor = DungeonTheme.WarningSurface, Visible = false };
        warningStrip.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        warningStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        warningStrip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 171));
        Disposed += delegate { warningTip.Dispose(); };
        activeWarning.Dock = DockStyle.Fill;
        activeWarning.ForeColor = DungeonTheme.WarningText;
        activeWarning.TextAlign = ContentAlignment.MiddleLeft;
        activeWarning.AutoEllipsis = true;
        activeWarning.Margin = new Padding(9, 0, 4, 0);
        warningStrip.Controls.Add(activeWarning, 0, 0);
        var off = warningOff = new DungeonButton { Dock = DockStyle.Fill, Margin = new Padding(2, 2, 4, 2) };
        Style(off, "一键全关 (F10)", Glyph.Cross, true);
        off.Click += delegate { DisableAllSwitches(); };
        warningStrip.Controls.Add(off, 1, 0);
        UpdateHotKeyLabels();
        return warningStrip;
    }

    int EnabledModificationCount()
    {
        return EnabledModificationNames().Length;
    }

    void NotifyCompanionState()
    {
        if (CompanionStateChanged != null) CompanionStateChanged();
    }

    void RefreshGlobalStatus()
    {
        if (warningStrip == null) return;
        int count = EnabledModificationCount();
        statusBridge.Text = restartPending ? "桥接 · 需重启" : ready ? "桥接 · 已连接" : pid == 0 ? "桥接 · 等待游戏" : linked ? "桥接 · 等待回应" : "桥接 · 待连接";
        statusBridge.ForeColor = ready && !restartPending ? DungeonTheme.Success : DungeonTheme.Important;
        statusSafety.Text = MutationAllowed ? "单人 · 可修改" : EffectiveSafetyMode == "online" ? "已锁 · 联机"
            : EffectiveSafetyMode == "daily" ? "已锁 · 每日挑战" : EffectiveSafetyMode == "coop" ? "已锁 · 多人" : "修改 · 未授权";
        statusSafety.ForeColor = MutationAllowed ? DungeonTheme.Success : DungeonTheme.WarningText;
        bool confirmed = ready && confirmedRevision == revision;
        statusModCount.Text = count == 0 ? "修改 · 0 项" : (confirmed ? "生效 · " : "待确认 · ") + count + " 项";
        statusModCount.ForeColor = count == 0 ? DungeonTheme.Paper : DungeonTheme.WarningText;
        string notice=PrimaryRunNotice;
        string modification=count==0?"":(confirmed?"修改生效中":"修改待确认")+" · "+count+" 项（"+String.Join("、",EnabledModificationNames())+"）";
        string warning=notice.Length==0?modification:notice+(modification.Length==0?"":"\r\n"+modification);
        if(activeWarning.Text!=warning)
        {activeWarning.Text=warning;activeWarning.AccessibleDescription=warning;warningTip.SetToolTip(activeWarning,warning);}
        warningOff.Visible=count>0;warningStrip.ColumnStyles[1].Width=count>0?171:0;
        activeWarning.AutoEllipsis=false;
        var shell=(TableLayoutPanel)fullLayout;
        int textWidth=Math.Max(80,warningStrip.ClientSize.Width-(count>0?171:0)-activeWarning.Margin.Horizontal);
        int height=warning.Length==0?0:Math.Max(39,activeWarning.GetPreferredSize(new Size(textWidth,0)).Height+10);
        if(shell.RowStyles[2].Height!=height)shell.RowStyles[2].Height=height;
        warningStrip.Visible=warning.Length>0;
        RefreshSearchActions();
    }
}
