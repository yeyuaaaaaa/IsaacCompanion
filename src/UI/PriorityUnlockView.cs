using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
internal sealed partial class PanelWindow
{
    readonly DataGridView priorityUnlockGrid=Grid();
    readonly CheckBox priorityShowAll=new CheckBox();
    SaveState prioritySave, priorityRenderedSave;
    bool priorityAll;
    UnlockPriorityPlanner.Pick[] priorityPicks=new UnlockPriorityPlanner.Pick[0];
    Control BuildPriorityUnlocks()
    {
        var box=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0,3,0,4)};
        box.RowStyles.Add(new RowStyle(SizeType.Absolute,28));box.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var header=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty};
        header.Controls.Add(new Label{Text="神装解锁 · 优先推荐打的3局",AutoSize=true,ForeColor=DungeonTheme.Important,Margin=new Padding(2,5,12,0)});
        priorityShowAll.Text="显示已解锁与待开放项";priorityShowAll.ForeColor=DungeonTheme.Paper;priorityShowAll.AutoSize=true;
        priorityShowAll.CheckedChanged+=delegate{RefreshPriorityUnlocks(true);};header.Controls.Add(priorityShowAll);box.Controls.Add(header,0,0);
        Columns(priorityUnlockGrid,"角色／挑战 → 目标路线 → 解锁奖励","状态","行动");
        priorityUnlockGrid.Columns.RemoveAt(2);
        priorityUnlockGrid.ColumnHeadersVisible=false;priorityUnlockGrid.Columns[0].FillWeight=88;priorityUnlockGrid.Columns[1].FillWeight=12;
        priorityUnlockGrid.Columns.Add(new DataGridViewButtonColumn{HeaderText="行动",Text="设为本局目标",UseColumnTextForButtonValue=true,Width=125,FlatStyle=FlatStyle.Flat});
        priorityUnlockGrid.CellContentClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex<0||e.ColumnIndex!=2)return;var pick=priorityUnlockGrid.Rows[e.RowIndex].Tag as UnlockPriorityPlanner.Pick;if(pick!=null&&!pick.Unlocked&&pick.Available)TrackPriorityUnlock(pick);};
        priorityUnlockGrid.CellDoubleClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex>=0){var pick=priorityUnlockGrid.Rows[e.RowIndex].Tag as UnlockPriorityPlanner.Pick;if(pick!=null&&!pick.Unlocked&&pick.Available)TrackPriorityUnlock(pick);}};
        box.Controls.Add(priorityUnlockGrid,0,1);return box;
    }
    UnlockPriorityPlanner.Pick[] PriorityPicks()
    {if(trackingSlotPending||SaveSelectionPending)return new UnlockPriorityPlanner.Pick[0];if(prioritySave!=save){prioritySave=save;priorityPicks=UnlockPriorityPlanner.Build(catalog,save);}return priorityPicks;}
    void RefreshPriorityUnlocks(bool force=false)
    {
        bool changed=priorityRenderedSave!=save;var best=PriorityPicks();
        if(!force&&!changed&&priorityAll==priorityShowAll.Checked&&priorityUnlockGrid.Rows.Count>0)return;
        priorityRenderedSave=save;priorityAll=priorityShowAll.Checked;priorityUnlockGrid.Rows.Clear();
        var rows=priorityAll?UnlockPriorityPlanner.All(catalog,save):best;
        foreach(var p in rows)
        {
            int index=priorityUnlockGrid.Rows.Add(p.Caption,p.Unlocked?"已解锁":p.Available?"可开局":"待前置");var row=priorityUnlockGrid.Rows[index];row.Tag=p;row.Cells[0].ToolTipText=p.Note;
            if(p.Unlocked){row.DefaultCellStyle.ForeColor=DungeonTheme.Success;row.Cells[0].Style.Font=priorityDoneFont;}
            if(p.Unlocked||!p.Available){row.Cells[2]=new DataGridViewTextBoxCell{Value=p.Unlocked?"已完成":"先解前置"};}
        }
        if(rows.Length==0)priorityUnlockGrid.Rows.Add(save==null?"先读取存档，再计算未解锁神装":"当前优先清单已完成，可展开全部项目或使用全成就规划","","");
    }
    readonly Font priorityDoneFont=new Font(DungeonTheme.LabelType,FontStyle.Strikeout);
    void TrackPriorityUnlock(UnlockPriorityPlanner.Pick pick)
    {
        if(pick==null||pick.Unlocked||!pick.Available)return;
        if(!SetTrackedGoal(pick.Goal))return;
        trackedCharacter=pick.Character;
        if(pick.Character>=0)routeCharacter.SelectedIndex=pick.Character+1;
        NotifyCompanionState();PostActionFeedback("已追踪神装解锁："+pick.Goal.Display);
    }
}
