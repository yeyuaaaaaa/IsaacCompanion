using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly CheckBox settingsHotkeyBarVisible=new CheckBox();
    readonly CheckedListBox footerPinChoices=new CheckedListBox();
    readonly Label footerPinNote=new Label();
    Control BuildFooterPreferences()
    {
        var host=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};
        host.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        host.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        host.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
        settingsHotkeyBarVisible.Text="显示小窗底部热键条（右键小窗“键”可切换）";
        settingsHotkeyBarVisible.AutoSize=true;settingsHotkeyBarVisible.ForeColor=DungeonTheme.Paper;
        settingsHotkeyBarVisible.Checked=userSettings.CompactHotkeyBarVisible;
        settingsHotkeyBarVisible.CheckedChanged+=delegate{if(!synchronizingCompactSettings)SetCompactHotkeyBarVisible(settingsHotkeyBarVisible.Checked);};
        footerPinChoices.Dock=DockStyle.Fill;footerPinChoices.BackColor=DungeonTheme.Night;footerPinChoices.ForeColor=DungeonTheme.Linen;
        footerPinChoices.Font=DungeonTheme.LabelType;footerPinChoices.CheckOnClick=true;footerPinChoices.MultiColumn=true;footerPinChoices.ColumnWidth=208;
        footerPinChoices.IntegralHeight=false;footerPinChoices.BorderStyle=BorderStyle.FixedSingle;
        footerPinChoices.AccessibleName="选择最多四项小窗常驻热键";
        for(int i=0;i<ModifierState.BindingCount;i++)footerPinChoices.Items.Add("");
        UpdateFooterPinLabels();
        foreach(int index in OverlayHotkeyFooter.NormalizePins(userSettings.CompactPinnedHotkeys))footerPinChoices.SetItemChecked(index,true);
        footerPinChoices.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){
            var pins=footerPinChoices.CheckedIndices.Cast<int>().Where(i=>i!=e.Index).ToList();
            if(e.NewValue==CheckState.Checked)pins.Add(e.Index);
            if(pins.Count>4){e.NewValue=e.CurrentValue;footerPinNote.Text="最多常驻4项，请先取消一项再勾选。";return;}
            userSettings.CompactPinnedHotkeys=OverlayHotkeyFooter.NormalizePins(pins);userSettings.Changed();
            footerPinNote.Text="最多4项；未勾选时使用前4个已绑定项，未设键项暂不显示。";
            RefreshCompactHotkeyBar();RefreshCompact();
        };
        footerPinNote.Text="最多4项；未勾选时使用前4个已绑定项，未设键项暂不显示。";
        footerPinNote.Dock=DockStyle.Fill;footerPinNote.ForeColor=DungeonTheme.Muted;footerPinNote.TextAlign=ContentAlignment.MiddleLeft;footerPinNote.AutoEllipsis=true;
        host.Controls.Add(settingsHotkeyBarVisible,0,0);host.Controls.Add(footerPinChoices,0,1);host.Controls.Add(footerPinNote,0,2);
        return host;
    }
    void UpdateFooterPinLabels()
    {
        if(footerPinChoices.Items.Count!=ModifierState.BindingCount)return;
        for(int i=0;i<ModifierState.BindingCount;i++)
        {
            string text=OverlayHotkeyFooter.EffectNames[i]+" ["+(userSettings.ModifierBindings[i]==0?"未设键":ModifierHotkeyManager.Label(userSettings.ModifierBindings[i]))+"]";
            if(footerPinChoices.Items[i].ToString()!=text)footerPinChoices.Items[i]=text;
        }
    }
}
