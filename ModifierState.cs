using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

internal static class ModifierState
{
    public const int AttackIndex=6, SpeedIndex=7, TimerIndex=15, BindingCount=16, TimerBit=32;
    public static bool Active(int index,int[] bits,int mask,int speed,int fireRate)
    {return index==AttackIndex?fireRate!=0:index==SpeedIndex?speed!=0:index==TimerIndex?(mask&TimerBit)!=0:index>=0&&index<bits.Length&&(mask&bits[index])!=0;}
    public static string FireRateCaption(int tier)
    {return new[]{"已关闭","一档 8.0","二档 15.0","三档 30.0"}[Math.Max(0,Math.Min(3,tier))];}
    public static void UpgradeBindings(int[] keys)
    {
        int previousTimer=keys[AttackIndex];keys[AttackIndex]=0;
        if(previousTimer!=(int)Keys.NumPad7)keys[TimerIndex]=previousTimer;
        if(!keys.Contains((int)Keys.NumPad7))keys[AttackIndex]=(int)Keys.NumPad7;
    }
}
internal sealed partial class PanelWindow
{
    int fireRate;
    bool bridgeFireRateSupported;
    readonly DungeonButton stopTimerToggle=new DungeonButton();
    bool ModifierIsActive(int index){return ModifierState.Active(index,bits,mask,pace,fireRate);}
    string[] EnabledModificationNames()
    {
        var names=Enumerable.Range(0,features.Length).Where(ModifierIsActive)
            .Select(i=>features[i]+(i==ModifierState.AttackIndex?"（"+fireRate+"档）":"")).ToList();
        if(ModifierIsActive(ModifierState.TimerIndex))names.Add("停止计时");
        return names.ToArray();
    }
    Control BuildTrainerFooter()
    {
        var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Padding=new Padding(2,5,4,5),Margin=Padding.Empty,MinimumSize=new Size(0,46)};
        row.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,196));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<3;i++)row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,108));
        var timer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty};
        timer.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
        timer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));timer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,35));
        Style(stopTimerToggle,"停止计时 · 关",Glyph.Clock);stopTimerToggle.Dock=DockStyle.Fill;stopTimerToggle.Margin=Padding.Empty;stopTimerToggle.MinimumSize=new Size(0,34);stopTimerToggle.MaximumSize=new Size(Int32.MaxValue,36);
        stopTimerToggle.CompactBadge=true;stopTimerToggle.Click+=delegate{ToggleModifier(ModifierState.TimerIndex);};
        var bind=new DungeonButton{Text="设",CompactBadge=true,Kind=DungeonButtonKind.Quiet,ForeColor=DungeonTheme.Linen,Dock=DockStyle.Fill,Margin=new Padding(3,0,0,0),MinimumSize=new Size(0,34),MaximumSize=new Size(Int32.MaxValue,36),AccessibleName="设置停止计时快捷键"};
        modifierBadges[ModifierState.TimerIndex]=bind;
        modifierBadgeTips.SetToolTip(bind,"停止计时默认不占数字键；点击录制快捷键");
        bind.Click+=delegate{RecordModifier(ModifierState.TimerIndex);};
        timer.Controls.Add(stopTimerToggle,0,0);timer.Controls.Add(bind,1,0);row.Controls.Add(timer,0,0);
        var clear=ClearModifierKeysButton();var backup=SaveBackupButton();var off=new DungeonButton();
        Style(off,"全部关闭",Glyph.Cross);off.Click+=delegate{DisableAllSwitches();};
        int column=2;foreach(var button in new Control[]{clear,backup,off}){button.Dock=DockStyle.Fill;button.Margin=new Padding(3,0,0,0);button.MinimumSize=new Size(0,34);button.MaximumSize=new Size(Int32.MaxValue,36);row.Controls.Add(button,column++,0);}
        return row;
    }
    void RefreshStopTimer()
    {
        bool active=ModifierIsActive(ModifierState.TimerIndex);stopTimerToggle.Enabled=MutationAllowed;
        stopTimerToggle.Text="停止计时 · "+(active?"开":"关");
        stopTimerToggle.Kind=active?DungeonButtonKind.Primary:DungeonButtonKind.Quiet;
        stopTimerToggle.ForeColor=active?DungeonTheme.ShortcutActive:DungeonTheme.Muted;stopTimerToggle.Invalidate();
        var badge=modifierBadges[ModifierState.TimerIndex];
        if(badge!=null){badge.Text="设";modifierBadgeTips.SetToolTip(badge,"停止计时快捷键："+ModifierHotkeyManager.Label(userSettings.ModifierBindings[ModifierState.TimerIndex]));}
    }
}
