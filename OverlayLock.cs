using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
internal static class OverlayLockShortcut
{
    public const int Default=(int)(Keys.Control|Keys.Shift|Keys.L);
    public static bool Valid(Keys value)
    {
        Keys key=value&Keys.KeyCode,mods=value&Keys.Modifiers;
        return (value&~(Keys.KeyCode|Keys.Control|Keys.Alt|Keys.Shift))==0&&(mods&(Keys.Control|Keys.Alt))!=0
            &&((key>=Keys.A&&key<=Keys.Z)||(key>=Keys.F1&&key<=Keys.F12))&&value!=(Keys.Control|Keys.K);
    }
}
internal sealed partial class PanelWindow
{
    readonly DungeonButton unlockOverlay=new DungeonButton();
    readonly TextBox overlayLockInput=new TextBox();
    string OverlayLockLabel {get{return ModifierHotkeyManager.Label(userSettings.OverlayLockKey);}}
    void ToggleOverlayLock(){compactPassThrough.Checked=!compactPassThrough.Checked;}
    Control BuildOverlayHeaderActions()
    {
        var buttons=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty};
        buttons.RowStyles.Add(new RowStyle(SizeType.Percent,52));buttons.RowStyles.Add(new RowStyle(SizeType.Percent,48));
        compactToggle.Dock=DockStyle.Fill;compactToggle.Margin=Padding.Empty;
        Style(unlockOverlay,"解除小窗穿透",Glyph.None);unlockOverlay.Dock=DockStyle.Fill;unlockOverlay.Margin=Padding.Empty;
        unlockOverlay.Font=DungeonTheme.LabelType;unlockOverlay.AccessibleName="解除小窗鼠标穿透锁定";
        unlockOverlay.Click+=delegate{compactPassThrough.Checked=false;};
        buttons.Controls.Add(compactToggle,0,0);buttons.Controls.Add(unlockOverlay,0,1);return buttons;
    }
    Control BuildOverlayLockSetting()
    {
        var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,2,0,0)};
        row.Controls.Add(new Label{Text="穿透锁定热键",AutoSize=true,ForeColor=DungeonTheme.Paper,Margin=new Padding(4,6,4,0)});
        overlayLockInput.ReadOnly=true;overlayLockInput.Width=160;overlayLockInput.Text=OverlayLockLabel;overlayLockInput.AccessibleName="点击后按组合键设置小窗穿透锁定热键";StyleInput(overlayLockInput);
        overlayLockInput.KeyDown+=delegate(object sender,KeyEventArgs e){
            e.SuppressKeyPress=true;
            if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu)return;
            int candidate=e.KeyCode==Keys.Escape?OverlayLockShortcut.Default:(int)e.KeyData;
            if(!OverlayLockShortcut.Valid((Keys)candidate)||userSettings.ModifierBindings.Contains(candidate)||userSettings.Shortcuts.Contains(candidate))
            {PostActionFeedback("穿透热键需含Ctrl或Alt，且不能与已有热键重复");return;}
            userSettings.OverlayLockKey=candidate;userSettings.Changed();overlayLockInput.Text=OverlayLockLabel;
            if(settingsLive&&IsHandleCreated)AttachHotKeys();RefreshOverlayLockState();
        };
        row.Controls.Add(overlayLockInput);
        row.Controls.Add(new Label{Text="点框后按键；Esc恢复默认",AutoSize=true,ForeColor=DungeonTheme.Muted,Margin=new Padding(4,6,0,0)});return row;
    }
    void RefreshOverlayLockState()
    {
        bool locked=compactPassThrough.Checked;
        unlockOverlay.Enabled=locked;
        unlockOverlay.Text=locked?"解除小窗穿透":"穿透未锁定";
        compactPass.Text=locked?"已锁":"锁";
        compactPass.IconOnly=false;compactPass.CompactBadge=true;
        compactPass.Kind=locked?DungeonButtonKind.Primary:DungeonButtonKind.Quiet;
        compactPass.ForeColor=locked?DungeonTheme.Important:DungeonTheme.Linen;
        compactPass.IsLit=locked;compactPass.Invalidate();
        string tip=locked?"鼠标穿透已锁定，按 "+OverlayLockLabel+" 解锁":"开启鼠标穿透锁定 ("+OverlayLockLabel+")";
        compactPass.AccessibleName=tip;compactTips.SetToolTip(compactPass,tip);
        compactTips.SetToolTip(unlockOverlay,"清除小窗穿透锁定；也可按"+OverlayLockLabel);
    }
}
