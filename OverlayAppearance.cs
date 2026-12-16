using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal static class OverlayOpacityPolicy
{
    public static int Clamp(int value){return Math.Max(35,Math.Min(100,value));}
    public static double Effective(int value,bool hover,bool locked)
    {int chosen=Clamp(value);return (!locked&&hover?Math.Max(92,chosen):chosen)/100.0;}
}

internal sealed partial class PanelWindow
{
    static readonly int[] CompactOpacityPresets={45,60,75,90,100};
    readonly Timer compactHoverTimer=new Timer{Interval=100};
    bool compactHoverReadable;
    DateTime compactHoverUntil=DateTime.MinValue;
    ContextMenuStrip compactMenu;
    void InitializeCompactAppearance()
    {
        compactHoverTimer.Tick+=delegate{UpdateCompactPointerAppearance();};
        VisibleChanged+=delegate{UpdateCompactHoverTimer();};
        Disposed+=delegate{compactHoverTimer.Stop();compactHoverTimer.Dispose();};
    }
    void SyncCompactOpacityPicker()
    {
        int value=OverlayOpacityPolicy.Clamp(userSettings.Opacity);
        var values=CompactOpacityPresets.Concat(new[]{value}).Distinct().OrderByDescending(n=>n).Select(n=>(object)(n+"%")).ToArray();
        bool previous=updatingPreferences;updatingPreferences=true;
        try
        {
            if(!compactOpacity.Items.Cast<object>().SequenceEqual(values))
            {compactOpacity.Items.Clear();compactOpacity.Items.AddRange(values);}
            compactOpacity.SelectedItem=value+"%";
        }
        finally{updatingPreferences=previous;}
    }
    void SetCompactOpacity(int value)
    {
        value=OverlayOpacityPolicy.Clamp(value);
        if(userSettings.Opacity!=value){userSettings.Opacity=value;userSettings.Changed();}
        SyncCompactOpacityPicker();UpdateCompactSettingsMirror();ApplyCompactWindowOptions();RefreshCompact();
    }
    void UpdateCompactHoverTimer()
    {
        bool enabled=settingsLive&&compactMode&&Visible&&!compactHidden&&!compactPassThrough.Checked;
        compactHoverTimer.Enabled=enabled;
        if(!enabled)
        {
            compactHoverReadable=false;compactHoverUntil=DateTime.MinValue;
            if(IsHandleCreated&&!IsDisposed)ApplyCompactAlpha();
        }
    }
    static bool PointerInMenu(ToolStripDropDown menu,Point pointer)
    {
        if(menu==null||!menu.Visible)return false;
        if(menu.Bounds.Contains(pointer))return true;
        foreach(var item in menu.Items.OfType<ToolStripMenuItem>())
            if(item.HasDropDownItems&&PointerInMenu(item.DropDown,pointer))return true;
        return false;
    }
    void UpdateCompactPointerAppearance()
    {
        if(!settingsLive||!compactMode||!Visible||compactHidden||compactPassThrough.Checked)
        {UpdateCompactHoverTimer();return;}
        Point pointer=Cursor.Position;
        bool inside=Bounds.Contains(pointer)||PointerInMenu(compactMenu,pointer)||CompactToolTips.PointerOverTooltip(pointer);
        if(inside)compactHoverUntil=DateTime.UtcNow.AddMilliseconds(180);
        bool readable=inside||DateTime.UtcNow<compactHoverUntil;
        if(compactHoverReadable==readable)return;
        compactHoverReadable=readable;ApplyCompactAlpha();
    }
    void ApplyCompactAlpha()
    {
        double value=compactMode?CompactOpacity():1.0;
        // A fully initialized alpha layer is required by Win32 for click-through at nominal 100%.
        if(compactMode&&compactPassThrough.Checked&&value==1.0)value=254.0/255;
        if(Math.Abs(Opacity-value)>0.001)Opacity=value;
    }
}
