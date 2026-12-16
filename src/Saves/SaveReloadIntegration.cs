using System;
using System.IO;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    SaveReloadMonitor saveReload;
    string saveReloadTarget,saveReloadSelection="",saveObservedRun="",saveSummaryRun="";
    bool saveMenuObserved;
    bool SaveSelectionPending {get{return saveReload!=null&&!String.Equals(saveReloadTarget,currentSave,StringComparison.OrdinalIgnoreCase);}}

    void InitializeSaveReload()
    {
        if(!observeGame)return;
        saveReload=new SaveReloadMonitor();
        saveReload.Reloaded+=ReceiveSaveReload;
        Shown+=delegate{LoadSave(true);};
        Disposed+=delegate{saveReload.Dispose();};
    }
    string SaveSelectionKey()
    {return (slots.SelectedIndex+1)+"|"+(manualSave??"")+"|"+(root??"")+"|"+(userSettings.GameDirectory??"");}
    void LoadSave(bool force)
    {
        if(saveReload==null||IsDisposed||Disposing)return;
        try
        {
            string selection=SaveSelectionKey();bool changed=selection!=saveReloadSelection;
            string path=saveReloadTarget;
            if(changed||path==null&&(force||DateTime.UtcNow-lastResolve>=TimeSpan.FromSeconds(2))||String.IsNullOrEmpty(manualSave)&&path!=null&&File.Exists(path)&&DateTime.UtcNow-lastResolve>=TimeSpan.FromSeconds(5))
            {
                string resolved=ResolveSave();lastResolve=DateTime.UtcNow;
                // Keep rename/write gaps on the selected target; switch only to a newer valid active file.
                if(changed||path==null||SaveFileLocator.Newer(resolved,path))path=resolved;
                saveReloadSelection=selection;
            }
            if(path!=null)path=Path.GetFullPath(path);
            if(!String.Equals(path,saveReloadTarget,StringComparison.OrdinalIgnoreCase))
            {
                saveReloadTarget=path;saveReload.SetTarget(path);
                if(SaveSelectionPending)saveStatus.Text="正在读取档 "+(slots.SelectedIndex+1)+(save==null?"":" · 暂显示上一次有效存档快照");
            }
            if(path==null)
            {
                if(force||changed)saveStatus.Text=save==null?"未找到所选存档，可选择存档文件。":"未找到所选存档 · 保留上一次有效快照";
                return;
            }
            if(force)saveReload.Reload();else saveReload.RequestCheck();
        }
        catch(IOException ex){SaveReloadDiagnostics.Write("存档定位暂不可用："+ex.GetType().Name+" "+ex.Message);}
        catch(UnauthorizedAccessException ex){SaveReloadDiagnostics.Write("存档定位无权限："+ex.Message);}
        catch(ArgumentException ex){SaveReloadDiagnostics.Write("存档路径不可用："+ex.Message);}
    }
    void RequestSaveTransitionCheck()
    {
        if(readingInitialLog||saveReload==null)return;
        LoadSave(false);
        saveReload.RequestCheck();
    }
    void ObserveSaveMenu()
    {
        if(saveMenuObserved||readingInitialLog)return;
        saveMenuObserved=true;RequestSaveTransitionCheck();
    }
    void ObserveSaveRun(string key)
    {
        if(key==saveObservedRun)return;
        saveObservedRun=key;saveMenuObserved=false;RequestSaveTransitionCheck();
    }
    void ObserveSaveSummary(string key)
    {
        if(key==saveSummaryRun)return;
        saveSummaryRun=key;RequestSaveTransitionCheck();
    }
    void ReceiveSaveReload(SaveReloadSnapshot snapshot)
    {
        if(IsDisposed||Disposing||!IsHandleCreated)return;
        try
        {
            BeginInvoke((Action)delegate
            {
                if(IsDisposed||Disposing||!saveReload.IsCurrent(snapshot)||!String.Equals(snapshot.Path,saveReloadTarget,StringComparison.OrdinalIgnoreCase))return;
                try{ApplySaveReload(snapshot);}
                catch(Exception ex){SaveReloadDiagnostics.Write("存档界面刷新失败，保留有效快照："+ex.GetType().Name+" "+ex.Message);}
            });
        }
        catch(InvalidOperationException){/* Closing the panel may destroy its handle before dispatch. */}
    }
    void ApplySaveReload(SaveReloadSnapshot snapshot)
    {
        string completion="";
        using(KeepNavigationScroll())
        {
            save=snapshot.State;currentSave=snapshot.Path;saveStamp=snapshot.WriteTimeUtc;trackingSlotPending=false;
            completion=AdvanceCompletedTracking();
            ShowLibrary();FillGrantGrid();RefreshChallenges();
            RefreshPostIt();ShowMarks();RefreshMissingMarkTargets();RefreshPlanner();
            TryAutoTrackCurrentMark();ShowRun();RefreshLiveGoalViews();RefreshCompact();UpdateRunComparison();
            QueueAutomaticSnapshot(snapshot.Path);
            NotifyCompanionState();
        }
        PostActionFeedback(completion.Length>0?completion:"已同步最新存档");
        if(observeGame)SaveReloadDiagnostics.Write("已同步最新存档 · "+Path.GetFileName(snapshot.Path));
    }
    string trackingCompletionNotice="";
    DateTime trackingCompletionUntil;
    string TrackingCompletionNotice {get{return DateTime.UtcNow<trackingCompletionUntil?trackingCompletionNotice:"";}}
    void ClearTrackingCompletionNotice(){trackingCompletionNotice="";trackingCompletionUntil=DateTime.MinValue;}
    string AdvanceCompletedTracking()
    {
        var route=TrackedRoutePlan();
        bool done=trackedGoal!=null?TrackedGoalCompletion.Complete(catalog,save,trackedGoal,trackedCharacter,trackedMark,trackedMarkHard):TrackedGoalCompletion.CompleteRoute(route,save);
        if(!done)return "";
        string title=trackedGoal==null?CompletionMarks.CharacterName(trackedCharacter)+" · "+route.Name:trackedGoal.Display;
        if(title.StartsWith("自动 · ",StringComparison.Ordinal))title=title.Substring("自动 · ".Length);
        var next=PrerequisiteProgression.AfterCompletion(catalog,save,run);
        bool wasApplying=applyingAutomaticGoal;applyingAutomaticGoal=true;
        try
        {
            trackedGoal=null;trackedMark=trackedRoute=trackedCharacter=-1;
            automaticTrackingManual=automaticTrackingManualBeforeKey=false;
            automaticTrackingAssigned=automaticTrackingGoal=false;
            if(next.Recommendation!=null)TrackNextRun(next.Recommendation);
            else if(next.Mark>=0&&!runConditions.Ineligible)SetCompletionMarkTarget(next.Character,next.Mark,next.Hard,true);
            else if(next.Goal!=null&&!runConditions.Ineligible){if(SetTrackedGoal(next.Goal))trackedCharacter=next.Character;}
            automaticTrackingAssigned=automaticTrackingGoal=trackedGoal!=null||trackedRoute>=0;
            automaticTrackingObservedSave=save;automaticTrackingSavePath=currentSave??"";
        }
        finally{applyingAutomaticGoal=wasApplying;}
        trackingCompletionNotice="已完成："+RouteUnlocks.CleanClause(title)+(trackedGoal!=null||trackedRoute>=0?"，已自动切换推荐":"，已回到自由游玩");
        trackingCompletionUntil=DateTime.UtcNow.AddSeconds(9);
        return trackingCompletionNotice;
    }
}
