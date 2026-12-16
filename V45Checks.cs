using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
internal static class V45Checks
{
 static int passed;
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);passed++;}
 static RunState Run(int stage,int type,int seconds){return RunState.Parse("0 1 "+stage+" "+type+" "+seconds+" 20 6 2 0 1");}
 static GuideTelemetry Guide(string fields){var values=BridgeFields.Parse("roomtype=1 clear=1 owned=- red=6 gsoul=2 bones=0 rotten=0 shield=0 dmg=350 delay=1000 move=100 luck=0");if(fields.Length>0)foreach(var pair in BridgeFields.Parse(fields.Trim()))values[pair.Key]=pair.Value;return GuideTelemetry.Read(values);}
 [STAThread] static int Main(){try{
 var run=Run(2,4,500); var guide=Guide("");
 var hints=ActionGuideEngine.Hints(run,guide,null,3,-1,true,true);
 Check(hints.Any(s=>s.Contains("白火")&&s.Contains("刀柄")),"Mirror route specifies white fire and knife handle");
 hints=ActionGuideEngine.Hints(Run(4,4,500),guide,null,3,-1,true,true);
 Check(hints.Any(s=>s.Contains("矿")&&s.Contains("刀尖"))&&!hints.Any(s=>s.Contains("白火")),"Mines do not send player to mirror world");
 hints=ActionGuideEngine.Hints(Run(6,0,700),guide,null,4,11,true,true);
 Check(hints.Any(s=>s.Contains("饰品")),"Ascent tells where to leave a trinket");
 hints=ActionGuideEngine.Hints(Run(5,0,1050),guide,null,0,3,true,false);
 Check(hints.Any(s=>s.Contains("02:30")&&s.Contains("Boss")),"Three minute deadline has live countdown");
 Check(!ActionGuideEngine.Hints(Run(5,0,1050),guide,null,0,-1,false,false).Any(s=>s.Contains("关门")),"Completed marks suppress deadline");
 foreach(int route in Enumerable.Range(0,6))foreach(int stage in Enumerable.Range(1,13))foreach(int sec in new[]{500,1030,1140,1670,1740})
 foreach(string hint in ActionGuideEngine.Hints(Run(stage,stage%2==0?4:0,sec),guide,null,route,-1,true,true)) Check(hint.Length<=28,"Compact hint too long: "+hint);
 foreach(int dice in Enumerable.Range(1,6))Check(ActionGuideEngine.Dice(dice).Length<=28,"Dice hint fits one compact line");
 foreach(var challenge in ChallengeInfo.All){var challengeRun=Run(2,0,500);challengeRun.Challenge=challenge.Id;foreach(var hint in ActionGuideEngine.Hints(challengeRun,guide,null,-1,-1,false,false))Check(hint.Length<=28,"Challenge hint fits compact line");}
 var sacrificial=Guide("roomtype=13 sacrifice=6");Check(ActionGuideEngine.Hints(run,sacrificial,null,-1,-1,false,false).Any(s=>s.Contains("第7刺")),"Sacrifice predicts next key reward");
 var donor=Guide("slots=2,5,8 red=6 gsoul=0");Check(ActionGuideEngine.Donations(run,donor).Any(s=>s.Contains("2次")),"Devil beggar estimate retains a full red heart");
 var greed=Run(1,0,100);greed.Difficulty=3;var sale=Guide("roomtype=2 owned=64 steamSales=2 shopstock=90:1:3 greedJamChance=15");Check(ActionGuideEngine.Hints(greed,sale,null,5,7,false,false).Any(s=>s.Contains("双蒸汽")),"Stacked sales are not presented as guaranteed free money");
 var cat=new Catalog(); var diagnosis=BuildDiagnosis.Analyze(Guide("delay=2000 dmg=150 move=60 gsoul=0"),run,cat.Items,e=>2,null);
 Check(diagnosis.Weaknesses.Any(s=>s.Contains("射速"))&&diagnosis.Weaknesses.Any(s=>s.Contains("移速")),"Attribute weaknesses are detected");
 Check(diagnosis.Items.Length>=3&&diagnosis.Items.Length<=5&&diagnosis.Items.All(x=>x.Pool.Length>0),"3-5 recommendations include item pools");
 Check(BuildDiagnosis.Analyze(null,null,cat.Items,e=>2,null).Items.Length==0,"Missing telemetry does not invent analysis");
 var map=new[]{new SecretRoomHelper.Node{Index=83,Type=1,Shape=1,Walls=15},new SecretRoomHelper.Node{Index=71,Type=1,Shape=1,Walls=15}};
 Check(SecretRoomHelper.RedCandidates(map).Contains(84),"Red door candidate ranked from adjacent rooms");
 Check(SecretRoomHelper.RedCandidates(map).All(n=>n>=0&&n<169&&n!=83&&n!=71),"Red candidates never overlap known rooms");
 string secret=@"C:\Users\Alice\Documents\My Games\log.txt API_KEY=sk-private Authorization: Bearer private-token SteamID=76561198000000000";
 string redacted=EnvironmentDiagnostics.Redact(secret);
 Check(!redacted.Contains("Alice")&&!redacted.Contains("sk-private")&&!redacted.Contains("private-token")&&!redacted.Contains("76561198000000000"),"Diagnostics redact paths, credentials and Steam IDs");
 Check(!EnvironmentDiagnostics.Redact("{\"api_key\":\"custom-secret\",\"password\":\"user-secret\"}").Contains("custom-secret"),"JSON credentials are redacted");
 var legacy=new ManagedIsaacMod{EnglishName="Antibirth",Enabled=true,Directory="old"};
 Check(ModConflictCatalog.For(legacy,new[]{legacy},IsaacEdition.Plus10).Length>0,"Known incompatible expansion warns");
 Check(ModConflictCatalog.For(new ManagedIsaacMod{EnglishName="My Texture Pack",Enabled=true},new ManagedIsaacMod[0],IsaacEdition.Plus10).Length==0,"No speculative warning on unknown Mod");
 Check(ChallengeInfo.All.All(c=>ChallengeGuide.Rules(c).Length>0),"All 45 challenges have restrictions");
 Check(ChallengeGuide.Rules(ChallengeInfo.All.First(c=>c.Id==6)).Contains("射击"),"Challenge restriction is explicit");
 using(var settings=new UserSettings(null)){settings.ModifierBindings[0]=(int)Keys.G;var keys=OverlayShortcutInfo.Build(settings,new[]{"无限生命"},new[]{1},0,0,true,false);Check(keys.Any(k=>k.Text.Contains("G")&&k.Text.Contains("未启动")),"Unstarted bound modifier remains listed");keys=OverlayShortcutInfo.Build(settings,new[]{"无限生命"},new[]{1},1,0,true,false);Check(keys.Any(k=>k.Text.Contains("已开启")),"Enabled modifier state updates");}
 V4Checks.Run(); V41Checks.Run(); V42Checks.Run();
 V45ModImportChecks.Run(); V45OverlayChecks.Run(); V45UiChecks.Run();
 Console.WriteLine("v4.5 headless checks passed: "+passed);return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
