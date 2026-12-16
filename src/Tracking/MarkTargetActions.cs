using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly DataGridView missingMarkTargets=Grid();
    int trackedMark=-1;
    SaveState markTargetSave;
    int markTargetCharacter=-1;
    TableLayoutPanel markTargetSplit;
    Control BuildMarkTargetSplit(Control display)
    {
        markTargetSplit=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        markTargetSplit.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        markTargetSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));markTargetSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
        markTargetSplit.Controls.Add(display,0,0);markTargetSplit.Controls.Add(BuildMissingMarkTargets(),1,0);
        return markTargetSplit;
    }
    void AdjustMarkTargetSplit()
    {
        if(markTargetSplit==null)return;
        markTargetSplit.ColumnStyles[0].Width=showMarkTable?100:58;
        markTargetSplit.ColumnStyles[1].Width=showMarkTable?0:42;
        markTargetSplit.GetControlFromPosition(1,0).Visible=!showMarkTable;
    }
    Control BuildMissingMarkTargets()
    {
        var box=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
        box.RowStyles.Add(new RowStyle(SizeType.Absolute,25));box.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        box.Controls.Add(new Label{Dock=DockStyle.Fill,ForeColor=DungeonTheme.Important,Text="尚缺困难印记 · 点击即可锁定本局路线",TextAlign=ContentAlignment.MiddleLeft},0,0);
        missingMarkTargets.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="未完成印记",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill});
        missingMarkTargets.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="路线",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill});
        missingMarkTargets.Columns.Add(new DataGridViewButtonColumn{HeaderText="行动",Text="设为本局目标",UseColumnTextForButtonValue=true,Width=128,FlatStyle=FlatStyle.Flat});
        missingMarkTargets.AccessibleName="当前角色未完成的困难印记与路线";
        missingMarkTargets.CellContentClick+=delegate(object sender,DataGridViewCellEventArgs e){if(e.RowIndex>=0&&e.ColumnIndex==2)TrackMarkTarget(Math.Max(0,postItCharacter.SelectedIndex),(int)missingMarkTargets.Rows[e.RowIndex].Tag);};
        box.Controls.Add(missingMarkTargets,0,1);return box;
    }
    static int MarkRoute(int mark)
    {return mark==2||mark==5?1:mark==8||mark==9?2:mark==10?3:mark==11?4:mark==7?5:0;}
    void RefreshMissingMarkTargets()
    {
        int character=Math.Max(0,postItCharacter.SelectedIndex);
        int[] missing=Enumerable.Range(0,CompletionMarks.MarkCount).Where(m=>save!=null&&save.Mark(character,m).HasValue&&save.Mark(character,m)<2).ToArray();
        if(markTargetSave==save&&markTargetCharacter==character&&missingMarkTargets.Rows.Count==missing.Length&&missingMarkTargets.Rows.Cast<DataGridViewRow>().Select(r=>(int)r.Tag).SequenceEqual(missing))return;
        markTargetSave=save;markTargetCharacter=character;
        missingMarkTargets.Rows.Clear();
        foreach(int mark in missing)
        {
            string route=mark==7?"菜单选贪婪+":new[]{"大教堂／宝箱","阴间／黑暗层","蓝子宫／虚空","替代层／母亲","回程／家","贪婪+"}[MarkRoute(mark)];
            int row=missingMarkTargets.Rows.Add(CompletionMarks.Names[mark]+(save.Mark(character,mark)==1?" · 缺困难":" · 未取得"),route);
            missingMarkTargets.Rows[row].Tag=mark;
            string target=RouteUnlocks.MarkTarget(mark);
            missingMarkTargets.Rows[row].Cells[1].Value=RouteTriggerGuide.Name(target)+" ["+RouteUnlocks.StateText(save,target)+"]";
            foreach(DataGridViewCell cell in missingMarkTargets.Rows[row].Cells)cell.ToolTipText=RouteTriggerGuide.Describe(save,target,true);
            if(!RouteUnlocks.CanMark(save,mark))missingMarkTargets.Rows[row].DefaultCellStyle.ForeColor=DungeonTheme.WarningText;
        }
    }
    void TrackMarkTarget(int character,int mark)
    {
        SetCompletionMarkTarget(character,mark,true,false);
    }
    bool ShowTrackedMarkProgress()
    {
        if(trackedMark<0||trackedCharacter<0)return false;
        trackingTitle.Text="正在追踪 · "+trackedGoal.Display;
        int? mark=save==null?null:save.Mark(trackedCharacter,trackedMark);
        trackingHint.Text=run==null?OpeningAdvice(null):CurrentTacticalHints().FirstOrDefault()??"沿节点推进，通关后自动核对所选存档。";
        if(mark.HasValue)ShowGoalProgress(mark>=(trackedMarkHard?2:1)?1:0,1);else goalProgress.Visible=false;
        return true;
    }
}
