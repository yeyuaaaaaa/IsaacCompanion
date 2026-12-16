using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class NextRunAdvisor
{
    static readonly HashSet<int> TierFour = new HashSet<int> { 105, 118, 182, 331, 395, 628, 636, 678, 689, 698, 723 };
    static readonly HashSet<int> PriorityRewards = new HashSet<int> { 33, 69, 114, 313, 520, 579, 643, 685, 706 };

    public readonly int Character, RouteIndex, Score;
    public readonly CollectionRoute Route;
    public readonly string[] Rewards;
    public readonly Entry PrerequisiteGoal;
    public string Caption { get { return PrerequisiteGoal==null?Route.Name:PrerequisiteGoal.Display+"（先完成此项以解锁后续路线）"; } }

    internal NextRunAdvisor(int character, int routeIndex, CollectionRoute route, int score, string[] rewards, Entry prerequisiteGoal=null)
    { Character = character; RouteIndex = routeIndex; Route = route; Score = score; Rewards = rewards; PrerequisiteGoal=prerequisiteGoal; }

    public static NextRunAdvisor Recommend(Catalog catalog, SaveState save)
    {
        if (save == null) return null;
        if(RouteUnlocks.StatusOf(save,"womb",catalog)==false)
        {var goal=RouteUnlocks.EarlyPrerequisite(catalog,save,0);return goal==null?null:new NextRunAdvisor(0,0,CollectionRoute.Build(catalog,save,0)[0],Int32.MaxValue,new string[0],goal);}
        var items = catalog.Items.ToLookup(ItemLookup.AchievementFor);
        NextRunAdvisor best = null;
        for (int character = 0; character < CompletionMarks.CharacterCount; character++)
        {
            if (!CharacterAvailable(save, character,catalog)) continue;
            var routes = CollectionRoute.Build(catalog, save, character);
            var prerequisite=RouteUnlocks.PrerequisiteForCharacter(catalog,save,character,true,true);
            int prerequisiteScore=RouteUnlocks.IsEarlyPrerequisite(prerequisite,catalog)?100000:50;
            if(prerequisite!=null&&(best==null||best.Score<prerequisiteScore))
            { int path=LiveGoalEvaluator.RouteFor(prerequisite);best=new NextRunAdvisor(character,path,routes[path],prerequisiteScore,new string[0],prerequisite); }
            for (int index = 0; index < routes.Length; index++)
            {
                var route = routes[index];
                if (!route.Known || !route.CanRecommend(save)) continue;
                var rewards = route.Unlocks.Where(entry => IsReachableReward(entry, route, save, character)).ToArray();
                if (route.Missing.Length == 0 && rewards.Length == 0) continue;
                var directItems = rewards.SelectMany(entry => items[entry.Id]).Distinct().ToArray();
                int score = route.Missing.Length * 6 + rewards.Length * 2 + directItems.Select(item => PowerBonus(item)).Sum();
                if (best == null || score > best.Score)
                {
                    var names = directItems.OrderByDescending(PowerBonus)
                        .Select(entry => (TierFour.Contains(entry.Id) ? "T4 " : "") + entry.Display)
                        .Concat(rewards.Where(entry => !items[entry.Id].Any()).Select(entry => entry.Display)).Distinct().ToArray();
                    best = new NextRunAdvisor(character, index, route, score, names);
                }
            }
        }
        return best;
    }

    internal static bool CharacterAvailable(SaveState save, int character,Catalog catalog=null)
    {return save!=null&&(catalog??Catalog.Installed).Characters.CanRecommend(save,character);}

    static int PowerBonus(Entry entry) { return TierFour.Contains(entry.Id) ? 30 : PriorityRewards.Contains(entry.Id) ? 14 : 3; }

    internal static bool IsReachableReward(Entry entry, CollectionRoute route, SaveState save, int character)
    {
        if (Catalog.Installed.Characters.TaintedBase(entry)>=0) return true;
        string condition = entry.OriginalRule ?? "";
        if (condition.IndexOf("all", StringComparison.OrdinalIgnoreCase) >= 0 && entry.Target.Length == 0) return false;
        if (condition.IndexOf("and The Lamb", StringComparison.OrdinalIgnoreCase) >= 0)
            return new[] { 1, 2, 4, 5 }.All(mark => route.Marks.Contains(mark) || save.Mark(character, mark) > 0);
        if (condition.IndexOf("Hush and Boss Rush", StringComparison.OrdinalIgnoreCase) >= 0)
            return new[] { 3, 8 }.All(mark => route.Marks.Contains(mark) || save.Mark(character, mark) > 0);
        return true;
    }
}

internal sealed partial class PanelWindow
{
    DungeonButton NextRunButton()
    {
        var button = new DungeonButton(); Style(button, "推荐下一局", Glyph.Pin);
        button.Height = 30;
        button.Click += delegate { ShowNextRun(); };
        return button;
    }

    void ShowNextRun()
    {
        var recommendation = NextRunAdvisor.Recommend(catalog, save);
        if (recommendation == null)
        {
            ShowReferenceDialog("推荐下一局", "请先读取带通关标记的存档。推荐会筛选已解锁角色和可走的路线。");
            return;
        }
        string title = "推荐用【" + CompletionMarks.CharacterName(recommendation.Character) + "】走【" + recommendation.Caption + "】";
        using (var form = new DungeonForm { Text = "推荐下一局", ClientSize = new Size(565, 320), StartPosition = FormStartPosition.CenterParent,
            BackColor = DungeonTheme.Night, Padding = new Padding(12), ShowInTaskbar = false })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            var details = CompanionText();
            layout.Controls.Add(new Label { Text = title, ForeColor = DungeonTheme.Important,
                Dock = DockStyle.Fill, Font = DungeonTheme.RailType, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            details.Text = (recommendation.PrerequisiteGoal==null?"可补标记（含分支） · "+recommendation.Route.Progress:"先完成此项以解锁后续路线 · "+recommendation.PrerequisiteGoal.Rule) + "\r\n对应奖励 · "
                + (recommendation.Rewards.Length == 0 ? "暂无额外奖励" : String.Join("、", recommendation.Rewards)) + "\r\n\r\n"
                + (recommendation.PrerequisiteGoal==null?recommendation.Route.Hint:recommendation.PrerequisiteGoal.Rule+"\r\n"+RouteTriggerGuide.Describe(save,RouteUnlocks.Target(recommendation.PrerequisiteGoal),true)) + "\r\n\r\n排序综合缺失标记、关联解锁和重点道具。按游戏的解锁条件与路线前置推进。";
            layout.Controls.Add(details, 0, 1);
            var track = new DungeonButton(); Style(track, "追踪推荐路线", Glyph.Pin, true);
            track.Click += delegate { TrackNextRun(recommendation); form.Close(); };
            layout.Controls.Add(track, 0, 2);
            form.Controls.Add(layout);
            form.ShowDialog(this);
        }
    }

    void TrackNextRun(NextRunAdvisor recommendation)
    {
        if(recommendation.PrerequisiteGoal!=null){if(!SetTrackedGoal(recommendation.PrerequisiteGoal))return;trackedCharacter=recommendation.Character;NotifyCompanionState();return;}
        ClearTrackingCompletionNotice();
        MarkTrackingManual();
        trackedGoal = null; trackedMark = -1;
        trackedCharacter = recommendation.Character;
        trackedRoute = recommendation.RouteIndex;
        routeCharacter.SelectedIndex = trackedCharacter + 1;
        RefreshPlanner();
        routeGrid.CurrentCell = routeGrid.Rows[trackedRoute].Cells[0];
        UpdateRouteDetails();
        NotifyCompanionState();
    }
}
