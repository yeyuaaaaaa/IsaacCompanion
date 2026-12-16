using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

internal static class V44Checks
{
    static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException("v4.4: " + message); }
    public static void Run(string source)
    {
        var damage = new DamageSourceCatalog();
        Assert(damage.Describe("entity:218:0:0") == "爬墙蜘蛛" && damage.Describe("entity:85:1:0") == "蜘蛛", "Common enemies have readable Chinese names");
        Assert(damage.Describe("entity:10:0:0") == "裂口尸" && damage.Describe("entity:13:0:0") == "苍蝇", "Monster IDs use EntityType rather than room BossID");
        Assert(damage.Describe("entity:45:0:0") == "妈妈（妈腿）" && damage.Describe("entity:20:0:0") == "萌死戳", "Mom and Monstro IDs are not swapped");
        Assert(damage.Describe("entity:102:1:0") == "???（蓝人）" && damage.Describe("entity:406:1:0") == "究极贪婪+", "Boss variants remain identifiable");
        Assert(new[]{84,273,274,275,407,412,900,901,902,903,904,905,906,907,908,909,910,911,912,913,914,915,916,917,918,950,951}
            .All(id => !damage.Describe("entity:"+id+":0:0").StartsWith("未知怪物",StringComparison.Ordinal)), "Main and alternate route bosses are covered");
        Assert(damage.Describe("entity:9999:8:4") == "未知怪物 (ID 9999)" && damage.Describe("敌人 / 实体 #218.0.0") == "爬墙蜘蛛", "Unknown and legacy sources lose the raw suffix");
        Assert(damage.Describe("cursed_door") == "诅咒房门" && damage.Describe("blood_machine") == "献血机" && damage.Describe("sacrifice_spikes") == "献祭房尖刺", "Environment damage has Chinese labels");
        var old = PracticeTelemetry.Read(BridgeFields.Parse("roomtype=1"));
        Assert(old.Forms.Count == 0 && old.Jam == -1 && !old.RedExposed.HasValue && old.SafeDrop.Length == 0, "Legacy bridge safely omits new state");
        var details = PracticeTelemetry.Read(BridgeFields.Parse("transformations=guppy:2,bookworm:1,mother:3,bob:0,unknown:2 transformationsMethod=exact unvisitedSpecialRooms=24,12,21,20,7 greedJamChance=15 redHeartExposed=1 currentRoomMeta=21:5:6 taintedIsaacSafeDropIds=25,428,344 rareConsumables=33,42,42,999"));
        Assert(details.FormLine() == "猫咪 2/3 · 书虫 1/3" && details.SpecialRooms.Length == 4 && details.Dice == 6 && details.Sacrifice == 5, "Only incomplete forms and supported special rooms are shown");
        Assert(details.SafeDrop.SequenceEqual(new[] { 428,344 }) && details.Rare.SequenceEqual(new[] { 33,42 }), "Conservative safe-drop list and bounded rare IDs");
        var guide = GuideTelemetry.Read(BridgeFields.Parse("currentRoomMeta=21:5:6 transformations=spun:1"));
        Assert(guide != null && guide.Type == 21 && guide.Dice == 6 && guide.Sacrifice == 5, "Named metadata falls back without fixed indices");
        Assert(PracticeTelemetry.Decode("e5b096e588ba") == "尖刺" && PracticeTelemetry.Decode("zz") == "", "Hex text safely decoded");
        guide.KnowsOwned = true; guide.Owned = new[] { 149 };
        Assert(HighRiskSynergies.Warnings(533, guide, null).Length > 0, "Pedestal conflict detected");
        guide.Owned = new[] {149,223};
        Assert(HighRiskSynergies.Warnings(533, guide, null).Length == 0, "Explosion immunity suppresses explosion warning");
        guide.Owned = new int[0];
        Assert(HighRiskSynergies.Warnings(316, guide, null).Length == 1, "Cursed Eye without Black Candle");
        guide.Owned = new[] {260};
        Assert(HighRiskSynergies.Warnings(316, guide, null).Length == 0, "Black Candle removes Cursed Eye teleport warning");
        Assert(HighRiskSynergies.Warnings(721, guide, null).Length == 1 && HighRiskSynergies.Warnings(258, guide, null).Length == 1, "Uncontrolled reroll warnings");
        string temp = Path.Combine(Path.GetTempPath(), "isaac-v44-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try { CheckProfiles(temp); CheckSnapshots(temp, source); }
        finally { ModInstallerService.CleanTemp(temp); }
        Console.WriteLine("v4.4 telemetry, conservative risk rules, Mod profile isolation/rollback and compressed snapshot recovery checks passed");
    }
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Set(PanelWindow panel, string field, object value) { typeof(PanelWindow).GetField(field, Members).SetValue(panel, value); }
    static T Read<T>(PanelWindow panel, string field) { return (T)typeof(PanelWindow).GetField(field, Members).GetValue(panel); }
    static object Call(PanelWindow panel, string method, params object[] args) { return typeof(PanelWindow).GetMethod(method, Members).Invoke(panel, args); }
    static void Preview(Form form, string directory, string name)
    {
        form.PerformLayout(); Application.DoEvents();
        using (var picture = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size)); picture.Save(Path.Combine(directory,name)); }
    }
    public static void CheckUi(string source, string previews)
    {
        using (var panel = new PanelWindow(false))
        {
            var save = SaveState.Read(source);
            var marks = new byte[34,12];
            typeof(SaveState).GetField("marks", Members).SetValue(save, marks);
            typeof(SaveState).GetField("achievements", Members).SetValue(save, new byte[642]);
            Set(panel,"save",save); Set(panel,"linked",true); Set(panel,"nonce","1234abcd");
            Call(panel,"OnLine","[IsaacPanel] DATA_V3 event=hello token=1234abcd run=44-1");
            Call(panel,"OnLine","[IsaacPanel] RUN 0 1 6 4 1090 25 8 0 0 1");
            Set(panel,"ready",true);
            Call(panel,"ObserveSafety","solo");
            Call(panel,"OnLine","[IsaacPanel] DATA_V3 event=room run=44-1 token=1234abcd floor=44 index=84 seed=99 stage=6 stageType=4 bombs=2 keys=2 phase=0 roomType=21 ids=533 owned=149 guppy=2 formmethod=exact sac=0 sacroom=0 rolls=-");
            const string fields = " roomtype=21 clear=1 dice=6 sacrifice=0 roomseed=99 index=84 owned=149 transformations=guppy:2,bookworm:1 transformationsMethod=exact unvisitedSpecialRooms=24,12 rareConsumables=33,42 devilDealLocked=1 redHeartExposed=1 greedJamChance=-1 needAscentTrinketHint=1 seedCode=414243442045464748 runSummary=0,6,1090";
            Call(panel,"OnLine","[IsaacPanel] DATA_V3 event=intel run=44-1 token=1234abcd"+fields);
            panel.Size=panel.MinimumSize; panel.Show();
            Call(panel,"ShowPage",1); Call(panel,"SelectRunView",1); Call(panel,"RefreshIntelStrips");
            string banner=Read<Label>(panel,"runIntel").Text;
            Assert(banner.Contains("星球房") && banner.Contains("红心裸露") && banner.Contains("稀有掉落"),"Embedded room banner shows live tactical data");
            Assert(banner.Contains("猫咪 2/3") && !Read<CompactContextRenderer>(panel,"roomContextGuide").AccessibleDescription.Contains("猫咪 2/3"),
                "Main room shows the generic form progress only in its top status area");
            Preview(panel,previews,"v44-room-hints.png");
            string deadline=(string)Call(panel,"MissingDeadline");
            Assert(deadline.Contains("车轮战"),"Missing mark enables two-minute deadline");
            marks[0,3]=2;
            Assert(((string)Call(panel,"MissingDeadline")).Length==0,"Completed mark remains silent");
            marks[0,3]=0;
            Call(panel,"SetCompactMode",true);
            string compact=Read<CompactContextRenderer>(panel,"compactContext").AccessibleDescription;
            Assert(compact.Contains("猫咪 2/3") && compact.Contains("书虫 1/3") && compact.Contains("骰子房 6 点") && compact.Contains("裂开的钥匙") && compact.Contains("冲突预警"),"Overlay shows incomplete forms, room risks and ascent hint");
            Preview(panel,previews,"v44-overlay-hints.png");
            Call(panel,"SetCompactMode",false);
            Call(panel,"OnLine","[IsaacPanel] DATA_V3 event=summary run=44-1 token=1234abcd runSummary=0,6,1200 seedCode=414243442045464748 lethalSource=7370696b6573");
            string report=(string)Call(panel,"FormatRunReport");
            Assert(report.Contains("ABCD EFGH") && report.Contains("尖刺陷阱") && report.Contains("20:00"),"Share report retains final seed, elapsed time and confirmed lethal source");
            Call(panel,"SelectRunView",3);
            Preview(panel,previews,"v44-run-report.png");
            Call(panel,"ShowPage",5);
            Preview(panel,previews,"v44-settings.png");
        }
        Console.WriteLine("v4.4 embedded room/overlay/report views and missing-mark countdown checks passed");
    }

    static void Mod(string game, string name)
    {
        string path = Path.Combine(game, "mods", name);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "metadata.xml"), "<metadata><name>" + name + "</name></metadata>");
        File.WriteAllText(Path.Combine(path, "main.lua"), "print('fixture')");
    }
    static void CheckProfiles(string temp)
    {
        string game = Path.Combine(temp, "game"), file = Path.Combine(temp, "mod_profiles.json");
        Directory.CreateDirectory(game); File.WriteAllText(Path.Combine(game, "isaac-ng.exe"), "");
        Mod(game,"a_example"); Mod(game,"isaac_panel_new"); Mod(game,"z_example");
        string first = Path.Combine(game,"mods","a_example","disable.it"), core = Path.Combine(game,"mods","isaac_panel_new","disable.it"), last = Path.Combine(game,"mods","z_example","disable.it");
        ModInstallerService.SaveProfile(file, game, "原版练习");
        File.WriteAllText(first, ""); File.WriteAllText(core, "");
        var profile = ModInstallerService.Profiles(file, game).Single();
        ModInstallerService.ApplyProfile(game, profile);
        Assert(!File.Exists(first) && !File.Exists(core), "Profile switch enables requested Mod and always protects bridge");
        Mod(game,"new_mod"); File.WriteAllText(Path.Combine(game,"mods","new_mod","disable.it"), "");
        ModInstallerService.ApplyProfile(game, profile);
        Assert(File.Exists(Path.Combine(game,"mods","new_mod","disable.it")), "Newly installed Mods retain current state");
        string game2 = Path.Combine(temp, "game2"); Directory.CreateDirectory(game2); File.WriteAllText(Path.Combine(game2,"isaac-ng.exe"), ""); Mod(game2,"other");
        ModInstallerService.SaveProfile(file,game2,"第二安装");
        Assert(ModInstallerService.Profiles(file,game2).Length == 1 && ModInstallerService.Profiles(file,game).Length == 1, "Profiles isolate and preserve different installations");
        profile.States["a_example"] = false;
        File.WriteAllBytes(last, new byte[1024*1024+1]);
        bool failed = false;
        try { ModInstallerService.ApplyProfile(game,profile); } catch (IOException) { failed=true; }
        Assert(failed && !File.Exists(first), "Failed batch toggle rolls back changes already applied");
        ModInstallerService.DeleteProfile(file,game,"原版练习");
        Assert(ModInstallerService.Profiles(file,game).Length == 0 && ModInstallerService.Profiles(file,game2).Length == 1, "Delete only selected installation profile");
    }
    static void CheckSnapshots(string temp, string source)
    {
        if (!File.Exists(source)) throw new InvalidOperationException("Missing save fixture for snapshot recovery tests.");
        string save = Path.Combine(temp,"rep+persistentgamedata1.dat"), backups = Path.Combine(temp,"Backups");
        byte[] original = File.ReadAllBytes(source);
        File.WriteAllBytes(save,original);
        var manager = new AutomaticSaveSnapshots(backups);
        var first = manager.Capture(save);
        Assert(manager.Capture(save).File == first.File && manager.List(save).Length == 1, "Unchanged save does not create duplicate snapshot");
        File.WriteAllText(Path.Combine(backups,"manual.snapshot"),"keep");
        for (int i=1;i<=7;i++) { var changed=(byte[])original.Clone(); changed[32]=(byte)i; File.WriteAllBytes(save,changed); manager.Capture(save); System.Threading.Thread.Sleep(3); }
        Assert(Directory.GetFiles(backups,"auto-*.zip").Length == 5 && File.Exists(Path.Combine(backups,"manual.snapshot")), "Automatic retention keeps five and preserves manual snapshots");
        var latest=manager.List(save).First();
        File.WriteAllBytes(save,original);
        bool stopped=false;
        try { manager.Restore(latest,save,()=>true); } catch (IOException) { stopped=true; }
        Assert(stopped && File.ReadAllBytes(save).SequenceEqual(original), "Cannot restore while game runs");
        manager.Restore(latest,save,()=>false);
        Assert(File.ReadAllBytes(save)[32] == 7, "Compressed snapshot restores original bytes after integrity check");
        var wrong=Path.Combine(temp,"rep+persistentgamedata2.dat"); File.WriteAllBytes(wrong,original);
        stopped=false;
        try { manager.Restore(latest,wrong,()=>false); } catch (InvalidDataException) { stopped=true; }
        Assert(stopped && manager.List(wrong).Length == 0, "Cannot restore into a different save slot");
    }
}
