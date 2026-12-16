using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class VoiceNotifier : IDisposable
{
    readonly AutoResetEvent signal = new AutoResetEvent(false);
    readonly object gate = new object();
    Thread worker;
    bool stopping;
    string pending;
    int volume, rate;

    public void Speak(string text, int volume, int rate)
    {
        lock (gate)
        {
            if (stopping) return;
            pending = text;
            this.volume = Math.Max(0, Math.Min(100, volume));
            this.rate = Math.Max(-5, Math.Min(8, rate));
            if (worker == null)
            {
                worker = new Thread(Work) { IsBackground = true, Name = "Isaac Panel SAPI" };
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
            }
            signal.Set();
        }
    }

    public void Mute()
    {
        lock (gate) if (worker != null && !stopping) { pending = ""; signal.Set(); }
    }
    void Work()
    {
        object voice = null;
        try
        {
            while (true)
            {
                signal.WaitOne();
                string text;
                int loud, speed;
                lock (gate)
                {
                    if (stopping) return;
                    text = pending; loud = volume; speed = rate;
                }
                try
                {
                    if (voice == null)
                    {
                        var type = Type.GetTypeFromProgID("SAPI.SpVoice");
                        if (type == null) continue;
                        voice = Activator.CreateInstance(type);
                        var chinese = Call(voice, "GetVoices", BindingFlags.InvokeMethod, "Language=804", "");
                        try
                        {
                            if (Convert.ToInt32(Call(chinese, "Count", BindingFlags.GetProperty), CultureInfo.InvariantCulture) > 0)
                            {
                                var token = Call(chinese, "Item", BindingFlags.InvokeMethod, 0);
                                try { Call(voice, "Voice", BindingFlags.SetProperty, token); }
                                finally { Release(token); }
                            }
                        }
                        finally { Release(chinese); }
                    }
                    Call(voice, "Volume", BindingFlags.SetProperty, loud);
                    Call(voice, "Rate", BindingFlags.SetProperty, speed);
                    Call(voice, "Speak", BindingFlags.InvokeMethod, text, 3);
                }
                catch (COMException) { }
                catch (TargetInvocationException) { }
                catch (MissingMemberException) { }
            }
        }
        finally { Release(voice); signal.Dispose(); }
    }
    static object Call(object target, string name, BindingFlags operation, params object[] args)
    { return target.GetType().InvokeMember(name, operation, null, target, args, CultureInfo.InvariantCulture); }
    static void Release(object value) { if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }
    public void Dispose()
    {
        lock (gate)
        {
            if (stopping) return;
            stopping = true;
            if (worker == null) signal.Dispose(); else signal.Set();
        }
    }
}

internal sealed partial class PanelWindow
{
    readonly VoiceNotifier voice = new VoiceNotifier();
    readonly System.Collections.Generic.Dictionary<string, DateTime> spokenAt = new System.Collections.Generic.Dictionary<string, DateTime>();
    string voiceRun = "", voiceNotice = "", voiceDoor = "", voiceTarget = "", voiceCraftKey = "";
    DateTime voiceNoticeUntil;
    int previousGameSecond = -1;
    bool previousSprint, previousThreshold, previousCraft, evaluatingCraft;
    string VoiceNotice { get { return DateTime.UtcNow < voiceNoticeUntil ? voiceNotice : ""; } }
    bool VoiceQuiet { get { return quietMode.Checked || LiveGuide != null && LiveGuide.Type == 5 && LiveGuide.Clear == false; } }

    void Announce(string kind, string message)
    {
        DateTime last;
        DateTime now = DateTime.UtcNow;
        if (spokenAt.TryGetValue(kind, out last) && now - last < TimeSpan.FromSeconds(15)) return;
        spokenAt[kind] = now;
        voiceNotice = message;
        voiceNoticeUntil = now.AddSeconds(3);
        if (observeGame && userSettings.VoiceEnabled && !VoiceQuiet) voice.Speak(message, userSettings.VoiceVolume, userSettings.VoiceRate);
    }

    void CheckLiveAnnouncements()
    {
        if (VoiceQuiet) voice.Mute();
        var guide = LiveGuide;
        if (guide == null || run == null) { voiceRun = ""; return; }
        bool newRun = voiceRun != grantRunKey;
        if (newRun)
        {
            voiceRun = grantRunKey;
            voiceCraftKey = "";
            previousCraft = false;
            spokenAt.Clear();
        }
        var room = ActiveRoom();
        bool sprint = room != null && room.Ids.Any(id => SynergyScanner.Sprint(id, guide, CurrentAdvice).Length != 0);
        if (sprint && (newRun || !previousSprint)) Announce("sprint", "注意，差一件成套");
        previousSprint = sprint;
        string door = guide.DealDoor == 15 ? "天使房" : guide.DealDoor == 14 ? "恶魔房" : "";
        if (door.Length > 0 && (newRun || voiceDoor != door)) Announce("door", "已开启" + door);
        voiceDoor = door;
        var requirement = trackedRoute >= 0 ? null : LiveTrackedRequirement();
        var goal = LiveGoalEvaluator.Evaluate(requirement, trackedRoute, run, room, null, liveGoalTelemetry);
        bool reached = goal.Threshold > 0 && goal.Value.HasValue && goal.Value.Value >= goal.Threshold;
        string target = requirement == null ? "" : requirement.CollectionKey.ToString(CultureInfo.InvariantCulture);
        if (reached && !newRun && target == voiceTarget && !previousThreshold) Announce("goal", "追踪目标已达成");
        previousThreshold = reached; voiceTarget = target;
        int current = liveGoalTelemetry != null && liveGoalTelemetry.Seconds.HasValue ? liveGoalTelemetry.Seconds.Value : run.Seconds;
        if (!newRun && !run.IsGreed && run.Challenge == 0 && previousGameSecond >= 0)
        {
            if (run.Stage <= 6 && (liveGoalTelemetry == null || !liveGoalTelemetry.Beat("mom"))) CheckCountdown(current, 1200, "车轮战");
            if (run.Stage <= 8 && (liveGoalTelemetry == null || !liveGoalTelemetry.Beat("heart") && !liveGoalTelemetry.Beat("it_lives"))) CheckCountdown(current, 1800, "死寂门");
        }
        CheckPracticeAnnouncements(guide);
        previousGameSecond = current;
        CheckCraftAnnouncement(guide);
    }

    void CheckCountdown(int now, int deadline, string title)
    {
        if (!PracticeTelemetry.MissingMark(save, run, deadline == 1200 ? 3 : 8)) return;
        foreach (int seconds in new[] { 90, 30 })
        {
            int threshold = deadline - seconds;
            string key = title + seconds;
            if (previousGameSecond < threshold && now >= threshold && now <= threshold + 4 && !spokenAt.ContainsKey(key))
                Announce(key, title + "还剩" + (seconds == 90 ? "九十" : "三十") + "秒");
        }
    }

    async void CheckCraftAnnouncement(GuideTelemetry guide)
    {
        if (!IsTaintedCain || guide.Pickups.Length == 0) { previousCraft = false; voiceCraftKey = ""; return; }
        if (evaluatingCraft) return;
        string key = grantRunKey + "/" + guide.RoomSeed + "/" + String.Join(",", guide.Pickups.Select(p => p[0] + "." + p[1]));
        if (key == voiceCraftKey) return;
        voiceCraftKey = key;
        var current = save;
        var qualities = catalog.Items.Concat(modCatalog.LiveEntries.Where(item => item.ObjectKind == 0)).ToDictionary(e => e.Id, sprites.Quality);
        var entries = catalog;
        var mods = modCatalog.LiveEntries.Where(item => item.ObjectKind == 0).ToArray();
        string gamePath = root;
        bool seeded = guide.Seed != 0 && run != null && !run.IsGreed && run.Challenge == 0;
        evaluatingCraft = true;
        try
        {
            bool high = await Task.Run(() => {
                bool limited;
                var additions = seeded ? CraftingPoolCalibration.Load(gamePath, mods) : null;
                bool canEstimate = seeded && (mods.Length == 0 || additions.Length > 0);
                return TaintedAssistant.Recipes(guide, entries, current, e => qualities[e.Id], canEstimate, out limited, mods, additions).Any(r => r.Quality == 4);
            });
            if (IsDisposed || voiceCraftKey != key || voiceRun != grantRunKey) return;
            if (high && !previousCraft) Announce("craft", "地面已凑出四级配方");
            previousCraft = high;
        }
        catch (InvalidOperationException) { }
        finally { evaluatingCraft = false; }
    }

    Control VoiceSettingsSection()
    {
        var enabled = SettingsCheck("开启语音微播报"); enabled.Checked = userSettings.VoiceEnabled;
        var blind = SettingsCheck("尊重盲眼诅咒"); blind.Checked = userSettings.RespectBlind;
        var reveal = SettingsCheck("单人透视"); reveal.Checked = false; reveal.Enabled = !blind.Checked;
        enabled.CheckedChanged += delegate { userSettings.VoiceEnabled = enabled.Checked; if (!enabled.Checked) voice.Mute(); userSettings.Changed(); };
        blind.CheckedChanged += delegate { userSettings.RespectBlind = blind.Checked; userSettings.Changed(); };
        reveal.CheckedChanged += delegate {
            revealBlind = reveal.Checked;
            RefreshCompact();
            if (runView == 1 && !compactMode) ShowRoomItems();
        };
        blind.CheckedChanged += delegate { reveal.Enabled = !blind.Checked; if (blind.Checked) reveal.Checked = false; };
        var volume = new TrackBar { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, AutoSize = false, Height = 28, Width = 108, Value = userSettings.VoiceVolume, AccessibleName = "语音音量" };
        var rate = new TrackBar { Minimum = -5, Maximum = 8, TickStyle = TickStyle.None, AutoSize = false, Height = 28, Width = 108, Value = userSettings.VoiceRate, AccessibleName = "语音语速" };
        var volumeLabel = new Label { AutoSize = true, ForeColor = DungeonTheme.Paper, Text = "音量 " + volume.Value };
        var rateLabel = new Label { AutoSize = true, ForeColor = DungeonTheme.Paper, Text = "语速 " + rate.Value };
        volume.ValueChanged += delegate { userSettings.VoiceVolume = volume.Value; volumeLabel.Text = "音量 " + volume.Value; userSettings.Changed(); };
        rate.ValueChanged += delegate { userSettings.VoiceRate = rate.Value; rateLabel.Text = "语速 " + rate.Value; userSettings.Changed(); };
        var preview = new DungeonButton(); Style(preview, "试听效果", Glyph.Charge);
        preview.Click += delegate { voice.Speak("以撒随身面板，语音试听", volume.Value, rate.Value); };
        return SettingsSection("置顶小窗 · 语音与显示", enabled, blind, reveal, volumeLabel, volume, rateLabel, rate, preview);
    }
    bool revealBlind;
}
