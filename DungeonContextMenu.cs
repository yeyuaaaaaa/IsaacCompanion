using System.Drawing;
using System.Windows.Forms;

internal sealed class DungeonMenuColors : ProfessionalColorTable
{
    public DungeonMenuColors(){UseSystemColors=false;}
    public override Color ToolStripDropDownBackground{get{return DungeonTheme.Night;}}
    public override Color ImageMarginGradientBegin{get{return DungeonTheme.Night;}}
    public override Color ImageMarginGradientMiddle{get{return DungeonTheme.Night;}}
    public override Color ImageMarginGradientEnd{get{return DungeonTheme.Night;}}
    public override Color ImageMarginRevealedGradientBegin{get{return DungeonTheme.Night;}}
    public override Color ImageMarginRevealedGradientMiddle{get{return DungeonTheme.Night;}}
    public override Color ImageMarginRevealedGradientEnd{get{return DungeonTheme.Night;}}
    public override Color MenuBorder{get{return DungeonTheme.CompactEdge;}}
    public override Color MenuItemBorder{get{return DungeonTheme.ImportantInk;}}
    public override Color MenuItemSelected{get{return DungeonTheme.TableSelection;}}
    public override Color MenuItemSelectedGradientBegin{get{return DungeonTheme.TableSelection;}}
    public override Color MenuItemSelectedGradientEnd{get{return DungeonTheme.TableSelection;}}
    public override Color MenuItemPressedGradientBegin{get{return DungeonTheme.Surface;}}
    public override Color MenuItemPressedGradientMiddle{get{return DungeonTheme.Surface;}}
    public override Color MenuItemPressedGradientEnd{get{return DungeonTheme.Surface;}}
    public override Color CheckBackground{get{return DungeonTheme.Surface;}}
    public override Color CheckSelectedBackground{get{return DungeonTheme.TableSelection;}}
    public override Color CheckPressedBackground{get{return DungeonTheme.Surface;}}
    public override Color SeparatorDark{get{return DungeonTheme.Edge;}}
    public override Color SeparatorLight{get{return DungeonTheme.Surface;}}
}
internal sealed class DungeonMenuRenderer : ToolStripProfessionalRenderer
{
    public DungeonMenuRenderer():base(new DungeonMenuColors()){RoundedEdges=false;}
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {using(var brush=new SolidBrush(DungeonTheme.Night))e.Graphics.FillRectangle(brush,e.AffectedBounds);}
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {using(var brush=new SolidBrush(DungeonTheme.Night))e.Graphics.FillRectangle(brush,e.AffectedBounds);}
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {using(var pen=new Pen(DungeonTheme.CompactEdge))e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {e.TextColor=e.Item.Enabled?DungeonTheme.Linen:DungeonTheme.Muted;base.OnRenderItemText(e);}
}
internal sealed class DungeonContextMenu : ContextMenuStrip
{
    public DungeonContextMenu()
    {
        Renderer=new DungeonMenuRenderer();BackColor=DungeonTheme.Night;ForeColor=DungeonTheme.Linen;
        Font=DungeonTheme.RailType;ShowImageMargin=true;ShowCheckMargin=false;ShowItemToolTips=true;
    }
}
