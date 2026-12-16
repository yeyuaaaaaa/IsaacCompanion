using System;
using System.Collections.Generic;
using System.Linq;

internal sealed partial class PanelWindow
{
    string RareNames(PracticeTelemetry details)
    { return String.Join("、", details.Rare.Select(id => V2Catalog.Pocket.FirstOrDefault(e => e.ObjectKind >= 2 && e.Id == id)).Where(e => e != null).Select(e => e.Display)); }
    string PracticeBanner(GuideTelemetry guide)
    {
        if (guide == null || run == null) return "";
        var extra = guide.Practice;
        var lines = new List<string>();
        int challenge = extra.Challenge > 0 ? extra.Challenge : run.Challenge;
        if (challenge > 0)
        {
            var info = ChallengeInfo.All.FirstOrDefault(c => c.Id == challenge);
            lines.Add(info == null ? "挑战 #" + challenge + " · 按挑战限制通关" : "挑战「" + info.Chinese + "」 · 目标：" + info.Goal + "\n" + info.Tip);
        }
        if (extra.SpecialRooms.Length > 0) lines.Add(extra.SpecialLine());
        string rare = RareNames(extra);
        if (rare.Length > 0) lines.Add("稀有掉落 · " + rare);
        if (run.IsGreed)
        {
            if (extra.Jam >= 0) lines.Add("贪婪机卡币率：" + extra.Jam + "%");
        }
        else
        {
            if (guide.RedHeartExposed.HasValue) lines.Add(guide.RedHeartExposed.Value ? "红心裸露（受击影响双房掉率）" : guide.Red > 0 ? "红心受保护" : "当前无红心可受伤");
            if (extra.DevilLocked == true) lines.Add("已锁定恶魔交易 · 常规天使房受限，可尝试忏悔室／献祭房");
        }
        return String.Join("\n", lines);
    }
    string PracticeHeaderText(GuideTelemetry guide, RoomIntel intel, int pillLimit)
    {
        var extra = guide.Practice;
        var lines = new List<string>();
        var challenge = ChallengeInfo.All.FirstOrDefault(c => c.Id == (extra.Challenge > 0 ? extra.Challenge : run.Challenge));
        if (challenge != null) lines.Add("挑战「" + challenge.Chinese + "」 · 目标：" + challenge.Goal);
        string rare = String.Join("、", extra.Rare.Take(2).Select(id => V2Catalog.Pocket.FirstOrDefault(e => e.ObjectKind >= 2 && e.Id == id)).Where(e => e != null).Select(e => e.Display));
        if (extra.Rare.Length > 2) rare += "等 " + extra.Rare.Length + " 种";
        string specials = extra.SpecialLine();
        if (specials.Length > 0 || rare.Length > 0) lines.Add(String.Join(" | ", new[] { specials, rare.Length == 0 ? "" : "稀有掉落：" + rare }.Where(t => t.Length > 0)));
        var health = new List<string>();
        if (run.IsGreed && extra.Jam >= 0) health.Add("贪婪机卡币率：" + extra.Jam + "%");
        else if (guide.RedHeartExposed.HasValue) health.Add(guide.RedHeartExposed.Value ? "红心裸露（受击影响掉率）" : guide.Red > 0 ? "红心受保护" : "无红心");
        if (extra.DevilLocked == true) health.Add("恶魔已锁（献祭／忏悔室可转天使）");
        if (intel.Treasure.HasValue) health.Add(intel.Treasure.Value ? "已进宝箱房" : "未进宝箱房");
        if (health.Count > 0) lines.Add(String.Join(" · ", health));
        string forms = extra.FormLine();
        if (forms.Length > 0) lines.Add(forms);
        if (intel.Pills.Length > 0) lines.Add("已鉴定胶囊：" + String.Join(" · ", intel.Pills.Take(pillLimit)));
        string additional = AdditionalRunInformation();
        if (additional.Length > 0) lines.Add(additional);
        return String.Join("\r\n", lines);
    }

    string PracticeHints(GuideTelemetry guide, bool includeForms = true)
    {
        if (guide == null || run == null || quietMode.Checked) return "";
        var lines = new List<string>();
        var extra = guide.Practice;
        string forms = includeForms ? extra.FormLine() : "";
        if (forms.Length > 0) lines.Add(forms);
        string timer = MissingDeadline();
        if (timer.Length > 0) lines.Add(timer);
        if (extra.NeedTrinket == true && MissingTaintedCharacter()) lines.Add("记得在 Boss 房／宝箱房丢一枚饰品，回溯合成裂开的钥匙");
        if (run.Character == "tainted_isaac" && extra.SafeDrop.Length > 0)
            lines.Add("可安全替换 · " + String.Join("、", extra.SafeDrop.Select(GuideItemName)) + "（仅指拾取奖励与基础属性）");
        return String.Join("\n", lines);
    }
    bool MissingTaintedCharacter()
    {
        if (run == null || save == null || run.Character.StartsWith("tainted_", StringComparison.Ordinal)) return false;
        int index = Array.FindIndex(CompletionMarks.Characters, name => name == run.Display);
        if (index < 0) return false;
        return catalog.Characters.State(save,index+17)==false;
    }
    string MissingDeadline()
    {
        var room=ActiveRoom();
        return RunDeadlineGuide.Describe(run,save,DeadlineTarget,liveGoalTelemetry,runConditions,room==null?0:room.Phase);
    }
    void CheckPracticeAnnouncements(GuideTelemetry guide)
    {
        string room = grantRunKey + "/" + run.Stage + "/" + run.StageType + "/" + guide.RoomSeed + "/" + guide.Index;
        var notices = new List<string>();
        Action<string, string> once = (key, message) => {
            if (spokenAt.ContainsKey(key)) return;
            spokenAt[key] = DateTime.UtcNow;
            notices.Add(message);
        };
        if (guide.Type == 21 && guide.Dice >= 1) once("dice/" + room, RunAdvisorEngine.DiceRoom(guide.Dice).Replace('\n', ' '));
        string rare = RareNames(guide.Practice);
        if (rare.Length > 0) once("rare/" + room, "稀有掉落：" + rare);
        string deadline = MissingDeadline();
        if (deadline.Contains("车轮战")&&run.Seconds>=1020&&run.Seconds<1200) once("deadline20/" + (run.Seconds >= 1140 ? "1/" : "3/") + grantRunKey, "车轮战常规入口即将关闭，剩余" + RunState.Clock(1200-run.Seconds));
        if (deadline.Contains("蓝子宫")&&run.Seconds>=1620&&run.Seconds<1800) once("deadline30/" + (run.Seconds >= 1740 ? "1/" : "3/") + grantRunKey, "蓝子宫常规入口即将关闭，剩余" + RunState.Clock(1800-run.Seconds));
        if (notices.Count > 0) Announce("practice/" + room + "/" + String.Join("|", notices), String.Join("。", notices));
    }
}
