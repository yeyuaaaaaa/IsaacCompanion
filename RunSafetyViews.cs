using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    RunConditions runConditions=new RunConditions();
    readonly Label compactSafetyMessage=new Label();
    bool BridgePresent
    {
        get
        {
            if(linked||bridgeLoaded||ready)return true;
            string game=root??userSettings.GameDirectory;if(String.IsNullOrEmpty(game))return false;
            try
            {
                string mods=Path.Combine(game,"mods");
                return Directory.Exists(mods)&&Directory.EnumerateDirectories(mods).Where(d=>Path.GetFileName(d).StartsWith("isaac_panel",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(d).Equals("IsaacCompanionBridge",StringComparison.OrdinalIgnoreCase)).Any(d=>File.Exists(Path.Combine(d,"main.lua")));
            }
            catch(ArgumentException){return false;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }
    }
    bool TrackingHardMark
    {
        get
        {
            if(trackedMark>=0)return trackedMarkHard;
            if(trackedRoute>=0)return true;
            var goal=LiveTrackedRequirement();
            return goal!=null&&goal.Type=="character_completion"&&(goal.OriginalRule??"").IndexOf("hard",StringComparison.OrdinalIgnoreCase)>=0;
        }
    }
    string CurrentRunWarning
    {
        get
        {
            string warning=RunSafetyRules.Warning(SaveSelectionPending?null:save,BridgePresent,run,TrackingHardMark,runConditions,catalog);
            if(warning.Length==0&&run!=null&&EffectiveSafetyMode=="daily")warning="每日挑战不计常规角色印记，请按每日挑战规则通关";
            return warning;
        }
    }
    void ObserveRunConditions(System.Collections.Generic.IDictionary<string,string> fields)
    {runConditions=RunConditions.Read(fields);}
    string ActiveCharacterNotice {get{return DateTime.UtcNow<runCharacterNoticeUntil?runCharacterNotice:"";}}
    string PrimaryRunNotice {get{string warning=CurrentRunWarning;return warning.Length>0?warning:ActiveCharacterNotice;}}
    string DeadlineTarget
    {get{var plan=TrackedRoutePlan();return plan==null?RouteUnlocks.Target(LiveTrackedRequirement()):plan.Target;}}
}
