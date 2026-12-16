using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    bool sessionReady, restoringSession, navigationInitialPending;
    string NavigationKey {get{return selectedPage+"/"+(selectedPage==1?runView:0);}}
    IEnumerable<KeyValuePair<string,Control>> NavigationControls(Control parent,string key)
    {
        yield return new KeyValuePair<string,Control>(key,parent);
        for(int i=0;i<parent.Controls.Count;i++)foreach(var pair in NavigationControls(parent.Controls[i],key+"/"+i))yield return pair;
    }
    void InitializeSessionNavigation()
    {
        if(!observeGame)return;
        sessionReady=true;restoringSession=true;navigationInitialPending=true;
        int page=userSettings.LastPage,view=userSettings.LastRunView;
        bool compact=userSettings.CompactEnabled;
        try{SelectRunView(view);ShowPage(page);}finally{restoringSession=false;}
        Shown+=delegate{
            BeginInvoke((Action)delegate{RestoreNavigationScroll();if(compact){SetCompactMode(true);if(userSettings.CompactWasHidden){Hide();compactHidden=true;ApplyCompactWindowOptions();}}});
        };
        foreach(var pageControl in pages)
            foreach(var pair in NavigationControls(pageControl,""))
            {
                var list=pair.Value as ListBox;
                if(list!=null)list.SelectedIndexChanged+=delegate{SaveNavigationBefore();};
                var grid=pair.Value as DataGridView;
                if(grid!=null)grid.Scroll+=delegate{SaveNavigationBefore();};
                var scroll=pair.Value as ScrollableControl;
                if(scroll!=null)scroll.Scroll+=delegate{SaveNavigationBefore();};
            }
        FormClosing+=delegate{SaveNavigationBefore();userSettings.CompactEnabled=compactMode;userSettings.Changed();};
    }
    void SaveNavigationBefore()
    {
        if(!sessionReady||restoringSession||navigationInitialPending||compactMode||changingWindowMode||pages[selectedPage]==null)return;
        foreach(var pair in NavigationControls(pages[selectedPage],NavigationKey))
        {
            if(!pair.Value.IsHandleCreated)continue;
            var list=pair.Value as ListBox;
            if(list!=null){userSettings.ScrollViews[pair.Key]=new[]{list.TopIndex,0};continue;}
            var grid=pair.Value as DataGridView;
            if(grid!=null)
            {
                int row=grid.FirstDisplayedScrollingRowIndex;
                if(row>=0)userSettings.ScrollViews[pair.Key]=new[]{row,grid.HorizontalScrollingOffset};
            }
            else
            {
                var scroll=pair.Value as ScrollableControl;
                if(scroll!=null&&scroll.AutoScroll)userSettings.ScrollViews[pair.Key]=new[]{-scroll.AutoScrollPosition.X,-scroll.AutoScrollPosition.Y};
            }
        }
        userSettings.Changed();
    }
    void RememberNavigation()
    {
        if(!sessionReady||restoringSession||compactMode||changingWindowMode)return;
        userSettings.LastPage=selectedPage;userSettings.LastRunView=runView;userSettings.Changed();
        if(IsHandleCreated)BeginInvoke((Action)RestoreNavigationScroll);
    }
    void RestoreNavigationScroll()
    {
        if(!sessionReady||restoringSession||compactMode||IsDisposed||pages[selectedPage]==null)return;
        restoringSession=true;
        try
        {
            foreach(var pair in NavigationControls(pages[selectedPage],NavigationKey))
            {
                int[] position;if(!userSettings.ScrollViews.TryGetValue(pair.Key,out position))continue;
                var list=pair.Value as ListBox;
                if(list!=null){if(list.Items.Count>0)list.TopIndex=Math.Min(position[0],list.Items.Count-1);continue;}
                var grid=pair.Value as DataGridView;
                if(grid!=null)
                {
                    if(grid.Rows.Count>0){int row=Math.Min(position[0],grid.Rows.Count-1);if(grid.Rows[row].Visible&&!grid.Rows[row].Frozen)grid.FirstDisplayedScrollingRowIndex=row;}
                    grid.HorizontalScrollingOffset=position[1];
                }
                else{var scroll=pair.Value as ScrollableControl;if(scroll!=null&&scroll.AutoScroll)scroll.AutoScrollPosition=new Point(position[0],position[1]);}
            }
        }
        catch(InvalidOperationException){}
        catch(ArgumentOutOfRangeException){}
        finally{restoringSession=false;navigationInitialPending=false;}
    }
    sealed class NavigationRefreshLease : IDisposable
    {
        readonly PanelWindow owner;
        readonly bool previous;
        public NavigationRefreshLease(PanelWindow owner)
        {this.owner=owner;owner.SaveNavigationBefore();previous=owner.restoringSession;owner.restoringSession=true;}
        public void Dispose()
        {owner.restoringSession=previous;if(!previous&&!owner.navigationInitialPending)owner.RestoreNavigationScroll();}
    }
    IDisposable KeepNavigationScroll() {return new NavigationRefreshLease(this);}

    void RememberCompanionMode()
    {
        if(!sessionReady)return;
        userSettings.CompactEnabled=compactMode;
        if(!compactMode)userSettings.CompactWasHidden=false;
        userSettings.Changed();
    }
}
