using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly TextBox runBuildAdvice=CompanionText();
    string diagnosisKey="";
    BuildDiagnosis diagnosis=new BuildDiagnosis();
    Control BuildAnalysisView(Control normal)
    {
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,165));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.SizeChanged+=delegate{
            int height=Math.Min(165,Math.Max(55,layout.ClientSize.Height/3));
            if(layout.RowStyles[0].Height!=height)layout.RowStyles[0].Height=height;
        };
        runBuildAdvice.TabStop=false;runBuildAdvice.AccessibleName="当前构筑短板与高协同道具池推荐";
        runBuildAdvice.Text=diagnosis.Describe();layout.Controls.Add(runBuildAdvice,0,0);layout.Controls.Add(normal,0,1);
        return layout;
    }
    string[] CurrentTacticalHints()
    {
        string safety=CurrentRunWarning;if(safety.Length>0)return new[]{safety};
        int route=trackedRoute>=0?trackedRoute:LiveGoalEvaluator.RouteFor(LiveTrackedRequirement());
        if(trackedCharacter>=0&&run!=null&&run.Character!=CompletionMarks.CharacterKey(trackedCharacter))route=-1;
        bool rush=route>=0&&route<3&&RouteUnlocks.CanTarget(save,"boss_rush")&&PracticeTelemetry.MissingMark(save,run,3),hush=route>=0&&route<3&&RouteUnlocks.CanTarget(save,"hush")&&PracticeTelemetry.MissingMark(save,run,8);
        var room=ActiveRoom();
        var baseHints=ActionGuideEngine.Hints(run,LiveGuide,LiveIntel==null?null:liveGoalTelemetry,route,trackedMark,rush,hush,room==null?0:room.Phase);
        string entranceWarning=TrackedEntranceWarning();
        if(entranceWarning.Length>0)return new[]{entranceWarning};
        var extra=OverlayRunHints.Decisions(run,LiveGuide,LiveIntel,TracksDelirium ? new Entry{Target="delirium"} : LiveTrackedRequirement(),save);
        if(LiveGuide!=null&&LiveGuide.Type==13)return new string[0];
        string action=TrackedRouteAction();
        return (action.Length==0?new string[0]:new[]{action}).Concat(extra.Where(s=>!s.Contains("虚空"))).Concat(baseHints).Where(s=>s.Length>0).Distinct().ToArray();
    }
    void RefreshBuildDiagnosis()
    {
        var state=LiveGuide;
        string key=state==null?"none":String.Join(",",state.Owned)+"/"+state.Damage+"/"+state.Delay+"/"+state.Speed+"/"+state.ShotSpeed+"/"+state.Luck+"/"+state.Red+"/"+state.Soul+"/"+state.Shield+"/"+(run==null?"":run.Character+":"+run.Stage)+"/"+(CurrentAdvice==null?"":String.Join(",",CurrentAdvice.Forms));
        key+="/"+(save==null?0:save.GetHashCode());
        if(key==diagnosisKey)return;
        diagnosisKey=key;
        diagnosis=BuildDiagnosis.Analyze(state,run,catalog.Items.Where(e=>!ProgressForIcon(e).Matches(LibraryFilter.Locked)),QualityForIcon,CurrentAdvice);
        string text=diagnosis.Describe();
        if(runBuildAdvice.Text!=text)runBuildAdvice.Text=text;
        if(libraryGallery!=null)libraryGallery.UpdateAnalysis(text);
    }
    void OpenTrackedMarkDetails()
    {
        if(compactMode)BeginCompactDetails();
        ShowPage(1);postItCharacter.SelectedIndex=Math.Max(0,trackedCharacter);SelectRunView(2);
    }
}
