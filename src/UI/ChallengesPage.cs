using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class ChallengeInfo
{
    public readonly int Id, Achievement;
    public readonly string Chinese, English, Reward, Kind, Priority, Prerequisite, Goal, Tip;
    public static readonly List<ChallengeInfo> All = V2Catalog.Rows("challenges.tsv").Select(fields => new ChallengeInfo(fields)).ToList();
    ChallengeInfo(string[] fields)
    {
        Id = V2Catalog.Number(fields[0]); Chinese = fields[1]; English = fields[2]; Achievement = V2Catalog.Number(fields[3]);
        Reward = fields[4]; Kind = fields[5]; Priority = fields[6]; Prerequisite = fields[7]; Goal = fields[8]; Tip = fields[9];
    }
    public int PriorityRank
    {
        get
        {
            switch (Priority.Trim().ToUpperInvariant())
            {
                case "S": return 0;
                case "A": return 1;
                case "B": return 2;
                default: return 3;
            }
        }
    }
    public bool? Completed(SaveState save) { return save == null ? null : save.Unlocked(Achievement); }
}

internal sealed partial class PanelWindow
{
    readonly ComboBox challengeSort = new DungeonComboBox(), challengeKinds = new DungeonComboBox();
    readonly DataGridView challengeGrid = Grid();
    readonly TextBox challengeQuery = new TextBox(), challengeDetails = CompanionText();
    readonly Label challengeProgress = new Label();

    Panel CreateChallengesPage()
    {
        var page = Page();
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 138));
        layout.Controls.Add(PageTitle("挑战清单", Glyph.Trophy), 0, 0);
        var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoSize = true, Margin = Padding.Empty };
        challengeSort.Items.AddRange(new object[] { "未完成优先（同级）", "按推荐优先级", "按挑战编号" });
        challengeKinds.Items.AddRange(new object[] { "全部奖励", "收集道具", "饰品", "卡牌／符文", "角色／掉落物" });
        foreach (ComboBox picker in new[] { challengeSort, challengeKinds })
        {
            picker.Width = 155;
            picker.DropDownStyle = ComboBoxStyle.DropDownList;
            picker.SelectedIndex = 0;
            StyleInput(picker);
            filters.Controls.Add(picker);
            picker.SelectedIndexChanged += delegate { RefreshChallenges(); };
        }
        challengeQuery.Width = 183;
        challengeQuery.AccessibleName = "搜索挑战或奖励";
        StyleInput(challengeQuery);
        challengeQuery.TextChanged += delegate { RefreshChallenges(); };
        filters.Controls.Add(new Label { Text = "搜索", AutoSize = true, ForeColor = DungeonTheme.Muted, Margin = new Padding(7, 6, 1, 0) });
        filters.Controls.Add(challengeQuery);
        layout.Controls.Add(filters, 0, 1);
        challengeProgress.Dock = DockStyle.Fill;
        challengeProgress.ForeColor = DungeonTheme.Muted;
        layout.Controls.Add(challengeProgress, 0, 2);
        Columns(challengeGrid, "挑战", "奖励", "完成状态");
        challengeGrid.Columns[0].FillWeight = 31;
        challengeGrid.Columns[1].FillWeight = 42;
        challengeGrid.Columns[2].FillWeight = 15;
        challengeGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "推荐", FillWeight = 12, MinimumWidth = 65, SortMode = DataGridViewColumnSortMode.NotSortable });
        foreach (DataGridViewColumn column in challengeGrid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
        challengeGrid.CurrentCellChanged += delegate { ShowChallengeDetails(); };
        layout.Controls.Add(challengeGrid, 0, 3);
        challengeDetails.AccessibleName = "挑战解锁前置和通关要点";
        layout.Controls.Add(challengeDetails, 0, 4);
        page.Controls.Add(layout);
        RefreshChallenges();
        return page;
    }

    void RefreshChallenges()
    {
        if (challengeSort.SelectedIndex < 0 || challengeKinds.SelectedIndex < 0) return;
        string query = challengeQuery.Text.Trim();
        string kind = challengeKinds.SelectedItem.ToString();
        IEnumerable<ChallengeInfo> rows = ChallengeInfo.All.Where(entry => (challengeKinds.SelectedIndex == 0 || entry.Kind == kind)
            && (query.Length == 0 || AliasSearch.MatchesName(entry.Chinese, query) || AliasSearch.MatchesName(entry.Reward, query)
                || AliasSearch.MatchesName(entry.English, query) || entry.Id.ToString() == query));
        if (challengeSort.SelectedIndex == 0) rows = rows.OrderBy(entry => entry.PriorityRank).ThenBy(entry => entry.Completed(save) == true).ThenBy(entry => entry.Id);
        else if (challengeSort.SelectedIndex == 1) rows = rows.OrderBy(entry => entry.PriorityRank).ThenBy(entry => entry.Id);
        else rows = rows.OrderBy(entry => entry.Id);
        challengeGrid.Rows.Clear();
        foreach (ChallengeInfo entry in rows)
        {
            bool? complete = entry.Completed(save);
            int row = challengeGrid.Rows.Add("#" + entry.Id + "  " + entry.Chinese, entry.Reward,
                complete == true ? "已完成" : complete == false ? "未完成" : "未知", entry.Priority + " 级");
            challengeGrid.Rows[row].Tag = entry;
        }
        challengeGrid.ClearSelection();
        if (challengeGrid.Rows.Count > 0)
        {
            challengeGrid.CurrentCell = challengeGrid.Rows[0].Cells[0];
            challengeGrid.Rows[0].Selected = true;
            if (challengeGrid.IsHandleCreated && challengeGrid.DisplayedRowCount(false) > 0) challengeGrid.FirstDisplayedScrollingRowIndex = 0;
        }
        int done = ChallengeInfo.All.Count(entry => entry.Completed(save) == true);
        challengeProgress.Text = save == null ? "在成就与图鉴选择存档后可查看完成状态。" : "所选存档完成 " + done + " / 45  ·  推荐等级按奖励实用性排列";
        ShowChallengeDetails();
    }

    void ShowChallengeDetails()
    {
        var row = challengeGrid.CurrentRow;
        var entry = row == null ? null : row.Tag as ChallengeInfo;
        challengeDetails.Text = ChallengeGuide.Describe(entry);
    }
}
