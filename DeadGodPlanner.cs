using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal static class DeadGodPlanner
{
    internal sealed class Plan
    {
        public NextRunAdvisor Tracking;
        public Entry[] Rewards, Unlocks;
        public int[] Marks;
        public int Valuable;
        public override string ToString()
        {
            if(Tracking.PrerequisiteGoal!=null)return CompletionMarks.CharacterName(Tracking.Character)+" · 先完成前置 | "+Tracking.PrerequisiteGoal.Display;
            return CompletionMarks.CharacterName(Tracking.Character) + (Tracking.RouteIndex == 5 ? " · 贪婪+" : " · 困难") + " | " + Tracking.Route.Name
                + " | " + Valuable + " 件 Q3/Q4 · " + Marks.Length + " 个标记";
        }
    }
    public static Plan[] Rank(Catalog catalog, SaveState save, Func<Entry, int> quality)
    {
        if (save == null) return new Plan[0];
        var locked = catalog.Achievements.Where(e => save.Unlocked(e.Id) == false).ToArray();
        var items = catalog.Items.ToLookup(ItemLookup.AchievementFor);
        var plans = new List<Plan>();
        for (int c = 0; c < CompletionMarks.CharacterCount; c++)
        {
            if (!NextRunAdvisor.CharacterAvailable(save, c,catalog)||RouteUnlocks.StatusOf(save,"womb",catalog)==false&&c!=0) continue;
            string character = CompletionMarks.CharacterKey(c);
            var routes = CollectionRoute.Build(catalog, save, c);
            var prerequisite=RouteUnlocks.PrerequisiteForCharacter(catalog,save,c,true,true);
            if(prerequisite!=null){int path=LiveGoalEvaluator.RouteFor(prerequisite);plans.Add(new Plan{Tracking=new NextRunAdvisor(c,path,routes[path],0,new string[0],prerequisite),Rewards=new Entry[0],Unlocks=new Entry[0],Marks=new int[0]});}
            for (int r = 0; r < routes.Length; r++)
            {
                var route = routes[r];
                if (!route.Known || !route.CanRecommend(save)) continue;
                // Entering the Void leaves the run's main route. Hush and a later upper/lower branch can coexist.
                int[] marks = route.Marks;
                // Route marks already exclude locked optional destinations.
                var missing = route.Missing.Intersect(marks).ToArray();
                var rewards = locked.Where(e => {
                    if (e.Character.Length > 0 && RunState.NormalizeCharacter(e.Character) != character) return false;
                    if (route.Unlocks.Contains(e)) return (catalog.Characters.TaintedBase(e)<0 ? marks.Any(m => CompletionMarks.Targets[m] == e.Target) : r == 4)
                        && NextRunAdvisor.IsReachableReward(e, route, save, c);
                    if (missing.Length == 0) return false;
                    if (e.Character.Length > 0 && (e.Id == 156 || e.OriginalRule.IndexOf("all Hard mode Completion Marks", StringComparison.OrdinalIgnoreCase) >= 0))
                        return Enumerable.Range(0, CompletionMarks.MarkCount).All(m => save.Mark(c, m) == 2 || marks.Contains(m));
                    if (e.Id == 547 || e.Id == 636)
                    {
                        int start = 0, characters = e.Id == 547 ? 17 : 34;
                        if (c < start || c >= characters) return false;
                        return Enumerable.Range(start, characters).All(player => Enumerable.Range(0, CompletionMarks.MarkCount).All(m => save.Mark(player, m) == 2 || player == c && marks.Contains(m)));
                    }
                    return false;
                }).ToArray();
                var direct = rewards.SelectMany(e => items[e.Id]).Distinct().OrderByDescending(quality).ThenBy(e => e.Id).ToArray();
                if (missing.Length == 0 && rewards.Length == 0) continue;
                plans.Add(new Plan { Tracking = new NextRunAdvisor(c, r, route, 0, direct.Select(x => x.Display).ToArray()),
                    Rewards = direct, Unlocks = rewards, Valuable = direct.Count(e => quality(e) >= 3), Marks = missing });
            }
        }
        return plans.OrderByDescending(p=>RouteUnlocks.IsEarlyPrerequisite(p.Tracking.PrerequisiteGoal,catalog)).ThenByDescending(p => p.Valuable).ThenByDescending(p => p.Rewards.Length).ThenByDescending(p => p.Marks.Length)
            .ThenByDescending(p => p.Unlocks.Length).ThenBy(p => p.Tracking.Character).ThenBy(p => p.Tracking.RouteIndex).ToArray();
    }
}

internal sealed partial class PanelWindow
{
    DungeonButton DeadGodButton()
    {
        var button = new DungeonButton { Height = 30 };
        Style(button, "全成就最优推荐", Glyph.Trophy);
        button.Click += delegate { ShowDeadGodPlanner(); };
        return button;
    }
    void ShowDeadGodPlanner()
    {
        var plans = DeadGodPlanner.Rank(catalog, save, sprites.Quality);
        if (plans.Length == 0)
        {
            ShowReferenceDialog("全成就最优推荐", save == null ? "请从顶部选择存档。" : "没有查到可用角色与路线的新增标记或可推算解锁。可在图鉴查看其他条件型成就。");
            return;
        }
        using (var form = new DungeonForm { Text = "全成就最优推荐", ClientSize = new Size(685, 490), StartPosition = FormStartPosition.CenterParent, BackColor = DungeonTheme.Night, Padding = new Padding(12) })
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 47));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 53));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            var header = new Label { Dock = DockStyle.Fill, ForeColor = DungeonTheme.Important,
                Text = "存档成就 " + catalog.Achievements.Count(e => save.Unlocked(e.Id) == true) + "/" + catalog.Achievements.Count + " · 按单局可解锁 Q3/Q4 道具排序" };
            var list = new ListBox { Dock = DockStyle.Fill, BackColor = DungeonTheme.Surface, ForeColor = DungeonTheme.Paper, IntegralHeight = false };
            list.Items.AddRange(plans.Cast<object>().ToArray());
            var details = CompanionText();
            var track = new DungeonButton { Dock = DockStyle.Fill };
            Style(track, "设为本局追踪", Glyph.Pin, true);
            list.SelectedIndexChanged += delegate {
                var plan = list.SelectedItem as DeadGodPlanner.Plan;
                track.Enabled = plan != null;
                if (plan == null) { details.Clear(); return; }
                if(plan.Tracking.PrerequisiteGoal!=null){details.Text=plan.Tracking.PrerequisiteGoal.Rule+"\r\n\r\n"+RouteTriggerGuide.Describe(save,RouteUnlocks.Target(plan.Tracking.PrerequisiteGoal),true);return;}
                details.Text = "待补标记 · " + String.Join("、", plan.Marks.Select(m => CompletionMarks.Names[m]))
                    + "\r\n预计解锁 · " + String.Join("、", plan.Unlocks.Select(e => e.Display)) + "\r\n道具奖励 · "
                    + String.Join("、", plan.Rewards.Select(e => "Q" + sprites.Quality(e) + " " + e.Display)) + "\r\n\r\n"
                    + plan.Tracking.Route.Hint + "\r\n条件型成就、随机入口与道具前置以当前局内情况为准。";
            };
            track.Click += delegate { var plan = list.SelectedItem as DeadGodPlanner.Plan; if (plan != null) { TrackNextRun(plan.Tracking); form.Close(); } };
            layout.Controls.Add(header, 0, 0); layout.Controls.Add(list, 0, 1);
            layout.Controls.Add(details, 0, 2); layout.Controls.Add(track, 0, 3);
            form.Controls.Add(layout);
            list.SelectedIndex = 0;
            form.ShowDialog(this);
        }
    }
}
