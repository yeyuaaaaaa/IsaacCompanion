using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
internal sealed class OverlayAssistView : Control
{
    const TextFormatFlags Wrap=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    public sealed class Line{public string Text="",Tip="",Prefix="";public string[] Terms;public bool Danger,Link,Muted;public int MaxLines;}
    Line[] lines=new Line[0];
    readonly ToolTip tips=new ToolTip{InitialDelay=250,AutoPopDelay=6000,BackColor=DungeonTheme.Surface,ForeColor=DungeonTheme.Linen};
    readonly OverlayCharacterPicker picker=new OverlayCharacterPicker();
    bool showPicker;string key="",defaultTip="",activeTip="";
    public event Action FollowRecommendation;
    public event Action<int> PreviewCharacter;
    public OverlayAssistView()
    {
        Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=DungeonTheme.Night;Font=DungeonTheme.LabelType;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        AccessibleName="实时防漏、口袋速查与开局建议";
        CompactToolTips.Configure(tips);
        picker.Visible=false;Controls.Add(picker);
        picker.Step+=delegate(int direction){if(PreviewCharacter!=null)PreviewCharacter(direction);};
    }
    string[] TermRows(Line line,int width)
    {return OverlayTextLayout.WrapTerms(line.Prefix,line.Terms,Math.Max(1,width-12),text=>TextRenderer.MeasureText(text,Font,Size.Empty,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width);}
    int TextRowHeight {get{return TextRenderer.MeasureText("国Ag",Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Height;}}
    int HeightOf(Line line,int width)
    {
        if(line.Terms!=null)return TermRows(line,width).Length*TextRowHeight+6;
        int height=Math.Max(TextRowHeight,TextRenderer.MeasureText(line.Text,Font,new Size(Math.Max(1,width-12),4096),Wrap).Height);
        return (line.MaxLines>0?Math.Min(height,line.MaxLines*TextRowHeight):height)+6;
    }
    int ContentTop(int width){return showPicker?picker.HeightAt(Math.Max(1,width-12))+6:2;}
    public int HeightAt(int width)
    {return lines.Length==0&&!showPicker?0:ContentTop(width)+lines.Sum(l=>HeightOf(l,width))+6;}
    public void Bind(Line[] next,string detail,string characterTitle="")
    {
        string nextKey=String.Join("|",next.Select(l=>l.Text+l.Danger+l.Link+l.Muted+l.Tip+l.MaxLines+l.Prefix+(l.Terms==null?"":String.Join("|",l.Terms))))+detail+characterTitle;if(key==nextKey)return;
        key=nextKey;lines=next;showPicker=characterTitle.Length>0;picker.Text=characterTitle;picker.Visible=showPicker;LayoutPicker();
        AccessibleDescription=characterTitle+"；"+String.Join("；",lines.Select(l=>l.Text));
        defaultTip=detail;activeTip=detail;tips.SetToolTip(this,detail);Cursor=lines.Any(l=>l.Link)?Cursors.Hand:Cursors.Default;Invalidate();
    }
    void LayoutPicker(){if(showPicker)picker.SetBounds(6,2,Math.Max(1,Width-12),picker.HeightAt(Math.Max(1,Width-12)));}
    protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);LayoutPicker();}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);int y=ContentTop(Width);
        foreach(var line in lines)
        {
            int height=HeightOf(line,Width);
            Color color=line.Danger?DungeonTheme.WarningText:line.Link||line.Text.Contains("诅咒")?DungeonTheme.Important:line.Muted?Color.FromArgb(179,150,114):DungeonTheme.Paper;
            if(line.Terms!=null)
            {
                int rowTop=y+2;
                foreach(string row in TermRows(line,Width))
                {TextRenderer.DrawText(e.Graphics,row,Font,new Rectangle(6,rowTop,Math.Max(1,Width-12),TextRowHeight),color,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);rowTop+=TextRowHeight;}
            }
            else TextRenderer.DrawText(e.Graphics,line.Text,Font,new Rectangle(6,y+2,Math.Max(1,Width-12),height-4),color,Wrap|(line.MaxLines>0?TextFormatFlags.EndEllipsis:0));
            y+=height;
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;int y=ContentTop(Width);
        foreach(var line in lines){int h=HeightOf(line,Width);if(e.Y>=y&&e.Y<y+h&&line.Link&&FollowRecommendation!=null){FollowRecommendation();return;}y+=h;}
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);string tip=defaultTip;int y=ContentTop(Width);
        foreach(var line in lines){int h=HeightOf(line,Width);if(e.Y>=y&&e.Y<y+h){if(line.Tip.Length>0)tip=line.Tip;break;}y+=h;}
        if(tip!=activeTip){activeTip=tip;tips.SetToolTip(this,tip);}
    }
    protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
}
internal sealed partial class PanelWindow
{
    readonly OverlayAssistView overlayAssist=new OverlayAssistView();
    readonly TransformationStatusView overlayForms=new TransformationStatusView();
    int menuPlayer=-1, menuPreviewCharacter=-1;DateTime menuSeen;
    bool TracksDelirium { get { return trackedRoute==2 && TrackedRoutePlan()!=null && TrackedRoutePlan().Marks.Contains(9) || trackedMark==9 || LiveTrackedRequirement()!=null && LiveTrackedRequirement().Target=="delirium"; } }
    void ReadMenuTelemetry(System.Collections.Generic.Dictionary<string,string> data)
    {
        Version version;
        if(!linked||readingInitialLog||run!=null||!Version.TryParse(BridgeFields.Get(data,"bridge"),out version)||version.Major!=4)return;
        int player;
        if(!Int32.TryParse(BridgeFields.Get(data,"player"),out player)||player< -1||player>40)return;
        menuPlayer=player;menuSeen=DateTime.UtcNow;bridgeLoaded=true;
        if(compactMode)RefreshCompact();
    }
    int MenuCharacter(out bool automatic)
    {
        automatic=false;
        if(menuPreviewCharacter>=0&&menuPreviewCharacter<CompletionMarks.CharacterCount)return menuPreviewCharacter;
        automatic=menuPlayer>=0&&DateTime.UtcNow-menuSeen<TimeSpan.FromSeconds(5);
        if(automatic){var selected=RunState.Parse(menuPlayer+" 1 1 0 0 0 0 0 0 1");int index=OverlayRunHints.CharacterIndex(selected);if(index>=0)return index;automatic=false;}
        if(routeCharacter.SelectedIndex>0)return routeCharacter.SelectedIndex-1;
        if(trackedCharacter>=0)return trackedCharacter;
        var goal=LiveTrackedRequirement();
        if(goal!=null){int i=Array.FindIndex(Enumerable.Range(0,34).Select(CompletionMarks.CharacterKey).ToArray(),k=>k==RunState.NormalizeCharacter(goal.Character??""));if(i>=0)return i;}
        return Math.Max(0,postItCharacter.SelectedIndex);
    }
    void PreviewMenuCharacter(int character)
    {
        menuPreviewCharacter=Math.Max(0,Math.Min(CompletionMarks.CharacterCount-1,character));
        NotifyCompanionState();
    }
    void CycleMenuCharacter(int direction)
    {
        if(!WaitingForSingleRun)return;
        bool automatic;int character=MenuCharacter(out automatic),count=CompletionMarks.CharacterCount;
        PreviewMenuCharacter((character+direction+count)%count);
    }
    void FollowMenuCharacter(){menuPreviewCharacter=-1;NotifyCompanionState();}
    void MountOverlayAssistance(TableLayoutPanel layout)
    {
        layout.Controls.Add(overlayAssist,0,14);layout.Controls.Add(overlayForms,0,15);
        overlayAssist.PreviewCharacter+=CycleMenuCharacter;
        overlayAssist.FollowRecommendation+=delegate{var pick=PriorityPicks().FirstOrDefault();if(pick!=null)TrackPriorityUnlock(pick);};
    }
    int RefreshOverlayAssistance(int width,bool collapsed)
    {
        var rows=new List<OverlayAssistView.Line>();string detail="",title="";var g=LiveGuide;
        if(run!=null)menuPreviewCharacter=-1;
        if(WaitingForSingleRun)
        {
            bool automatic;int character=MenuCharacter(out automatic);
            string text=OverlayMenuHints.Describe(catalog,save,character,automatic);
            var parts=text.Split(new[]{'\n'},2);title=parts[0];
            if(parts.Length>1)
            {
                var statusLines=parts[1].Split('\n');
                if(statusLines.Length>0)
                {
                    var terms=OverlayMenuHints.MissingTerms(save,character);
                    rows.Add(new OverlayAssistView.Line{Text=statusLines[0],Tip=OverlayMenuHints.ToolTip(save,character,automatic),Terms=terms.Length>0?terms:null,Prefix="困难缺："});
                }
                if(statusLines.Length>1)rows.Add(new OverlayAssistView.Line{Text=statusLines[1],Tip=OverlayMenuHints.TaintedToolTip(save,character)});
            }
            detail=OverlayMenuHints.ToolTip(save,character,automatic);
            var picks=PriorityPicks();var pick=picks.FirstOrDefault();
            if(pick!=null)
            {
                rows.Add(new OverlayAssistView.Line{Text="优先开局："+(pick.Character<0?"挑战 #"+pick.Goal.Target.Replace("challenge_",""):CompletionMarks.CharacterName(pick.Character))+" · "+pick.Goal.Display,Link=true,Tip=pick.Note+"\r\n点击设为本局追踪"});
                string target=RouteUnlocks.Target(pick.Goal);
                string brief=RouteTriggerGuide.Brief(save,target),topBrief=RouteTriggerGuide.Brief(save,OpeningTriggerTarget(TrackedRoutePlan()));
                if(!RouteTriggerGuide.SameTrigger(topBrief,brief))rows.Add(new OverlayAssistView.Line{Text="触发："+brief,Muted=true,MaxLines=2,Tip=RouteTriggerGuide.Describe(save,target,true)});
            }
        }
        else if(g!=null&&!quietMode.Checked)
        {
            foreach(string s in OverlayRunHints.Critical(run,g,save))rows.Add(new OverlayAssistView.Line{Text=s,Danger=s.Contains("危险")||s.Contains("未解")||s.Contains("已满")});
            var pocket=PocketReference.Held(g);string planet=PlanetariumGuide.Visible(run)&&!runConditions.Ineligible?OverlayRunHints.Planetarium(g,save):"";
            var secondary=pocket.Concat(planet.Length>0?new[]{planet}:new string[0]).ToArray();
            if(secondary.Length>0)rows.Add(new OverlayAssistView.Line{Text=secondary[(int)(DateTime.UtcNow.Ticks/TimeSpan.TicksPerSecond/5%secondary.Length)]});
            detail=String.Join("\r\n",rows.Select(r=>r.Text).Concat(secondary));
            if(TracksDelirium)detail+="\r\n"+OverlayRunHints.VoidTable;
        }
        overlayAssist.Bind(rows.ToArray(),detail,title);
        overlayForms.Bind(g==null||quietMode.Checked?null:g.Practice,GuideItemName);
        return collapsed?0:overlayAssist.HeightAt(width);
    }
    string AdditionalRunInformation()
    {
        var g=LiveGuide;if(g==null||run==null)return "";
        var lines=OverlayRunHints.Critical(run,g,save).Concat(PocketReference.Held(g)).ToList();
        if(PlanetariumGuide.Visible(run)&&!runConditions.Ineligible){string planet=OverlayRunHints.Planetarium(g,save);if(planet.Length>0)lines.Add(planet);}
        if(TracksDelirium)lines.Add(OverlayRunHints.VoidTable);
        return String.Join("\r\n",lines);
    }
}
