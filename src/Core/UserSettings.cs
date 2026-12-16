using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

internal sealed class UserSettings : IDisposable
{
    readonly string path, legacyPath;
    readonly Timer timer = new Timer { Interval = 700 };
    bool dirty;
    public readonly ItemLists Lists = new ItemLists();
    public int LastPage, LastRunView, LastModView;
    public bool CompactEnabled, CompactKeysExpanded, CompactWasHidden;
    public readonly System.Collections.Generic.Dictionary<string,int[]> ScrollViews = new System.Collections.Generic.Dictionary<string,int[]>();
    public int OverlayLockKey = OverlayLockShortcut.Default;
    public int Opacity = 85;
    public bool CompactHotkeyBarVisible = true;
    public int[] CompactPinnedHotkeys = new int[0];
    public int WindowWidth = 1120, WindowHeight = 766, CompactWidth = 430;
    public int WindowX = Int32.MinValue, WindowY = Int32.MinValue;
    public bool WindowMaximized;
    public string SpriteDirectory = "", GameDirectory = "", CustomGithubMirror = "";
    public bool ClickThrough, Quiet, Follow, CompactCollapsed;
    public readonly int[] Shortcuts = { (int)Keys.F8, (int)Keys.F9, (int)Keys.F10 };
    public readonly System.Collections.Generic.List<BuildLabEngine.Preset> BuildPresets = new System.Collections.Generic.List<BuildLabEngine.Preset>();
    public readonly int[] ModifierBindings = new int[ModifierState.BindingCount];
    public bool AutoContext = true, RespectBlind = true, VoiceEnabled, HasShownQuickGuide;
    public int VoiceVolume = 60, VoiceRate = 2;
    public bool AiCompatible;
    public string AiBase = "http://localhost:11434", AiModel = "", AiProtectedKey = "";
    public string Error = "";
    public event Action<string> WriteFailed;

    public UserSettings(string directory)
    {
        ModifierBindings[ModifierState.AttackIndex]=(int)Keys.NumPad7;
        if (directory != null)
        {
            path = Path.Combine(directory, "settings-v2.txt");
            legacyPath = Path.Combine(directory, "item-lists.tsv");
        }
        timer.Tick += delegate { Flush(); };
    }

    public void Load()
    {
        if (path == null) return;
        try
        {
            if (!File.Exists(path))
            {
                string legacySettings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IsaacPanel", "settings-v2.txt");
                if (String.Equals(Path.GetDirectoryName(legacySettings), AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)) legacySettings = "";
                if (String.Equals(path, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings-v2.txt"), StringComparison.OrdinalIgnoreCase) && File.Exists(legacySettings))
                {
                    File.Copy(legacySettings, path, false);
                    Load();
                    return;
                }
                Lists.Read(legacyPath);
                if (File.Exists(legacyPath)) Changed();
                return;
            }
            if (new FileInfo(path).Length > 300000) throw new InvalidDataException();
            var lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length < 5 || lines[0] != "ISAAC_SETTINGS_2") throw new InvalidDataException();
            int modifierLayout=1;bool loadedBindings=false;
            foreach (string line in lines)
            {
                var fields = line.Split(new[] { '=' }, 2);
                if (fields.Length != 2) continue;
                switch (fields[0])
                {
                    case "lastPage": LastPage=SettingInt(fields[1],0,7,0); break;
                    case "lastModView": LastModView=SettingInt(fields[1],0,2,0); break;
                    case "lastRunView": LastRunView=SettingInt(fields[1],0,4,0); break;
                    case "compactWasHidden": CompactWasHidden=fields[1]=="1"; break;
                    case "compactEnabled": CompactEnabled=fields[1]=="1"; break;
                    case "compactKeysExpanded": CompactKeysExpanded=fields[1]=="1"; break;
                    case "compactHotkeyBarVisible": CompactHotkeyBarVisible=fields[1]!="0"; break;
                    case "compactPinnedHotkeys": CompactPinnedHotkeys=OverlayHotkeyFooter.ParsePins(fields[1]); break;
                    case "viewScroll":
                        var parts=fields[1].Split('|');
                        if(parts.Length==2 && parts[0].Length<150 && System.Text.RegularExpressions.Regex.IsMatch(parts[0],@"^[0-9/]+$") && ScrollViews.Count<256)
                        {
                            var offset=parts[1].Split(',');int x,y;
                            if(offset.Length==2&&Int32.TryParse(offset[0],out x)&&Int32.TryParse(offset[1],out y)&&x>=0&&y>=0&&x<=1000000&&y<=1000000)ScrollViews[parts[0]]=new[]{x,y};
                        }
                        break;
                    case "overlayLockKey": int overlayKey; if(Int32.TryParse(fields[1],out overlayKey)&&OverlayLockShortcut.Valid((Keys)overlayKey)) OverlayLockKey=overlayKey; break;
                    case "autoContext": AutoContext = fields[1] != "0"; break;
                    case "aiCompatible": AiCompatible = fields[1] == "1"; break;
                    case "aiBase": AiBase = CleanSetting(fields[1], 2048); break;
                    case "aiModel": AiModel = CleanSetting(fields[1], 256); break;
                    case "aiKey": AiProtectedKey = CleanSetting(fields[1], 16000); break;
                    case "opacity": int opacity; if (Int32.TryParse(fields[1], out opacity)) Opacity = OverlayOpacityPolicy.Clamp(opacity); break;
                    case "clickThrough": ClickThrough = fields[1] == "1"; break;
                    case "quiet": Quiet = fields[1] == "1"; break;
                    case "follow": Follow = fields[1] == "1"; break;
                    case "compactCollapsed": CompactCollapsed = fields[1] == "1"; break;
                    case "windowWidth": WindowWidth = SettingInt(fields[1], 960, 32768, WindowWidth); break;
                    case "windowHeight": WindowHeight = SettingInt(fields[1], 640, 32768, WindowHeight); break;
                    case "windowX": WindowX = SettingInt(fields[1], -32768, 32768, WindowX); break;
                    case "windowY": WindowY = SettingInt(fields[1], -32768, 32768, WindowY); break;
                    case "compactWidth": CompactWidth = SettingInt(fields[1], 300, 600, CompactWidth); break;
                    case "windowMaximized": WindowMaximized = fields[1] == "1"; break;
                    case "voiceEnabled": VoiceEnabled = fields[1] == "1"; break;
                    case "voiceVolume": VoiceVolume = SettingInt(fields[1], 0, 100, 60); break;
                    case "voiceRate": VoiceRate = SettingInt(fields[1], -5, 8, 2); break;
                    case "respectBlind": RespectBlind = fields[1] != "0"; break;
                    case "quickGuide": HasShownQuickGuide = fields[1] == "1"; break;
                    case "buildPreset":
                        var preset = BuildLabEngine.Parse(fields[1]);
                        if (preset != null && BuildPresets.Count < 30) BuildPresets.Add(preset);
                        break;
                    case "modifierLayout": modifierLayout=SettingInt(fields[1],1,2,1); break;
                    case "modifierBindings":
                        Array.Clear(ModifierBindings,0,ModifierBindings.Length);loadedBindings=true;
                        var keys = fields[1].Split(',');
                        for (int i = 0; i < Math.Min(keys.Length, ModifierBindings.Length); i++)
                        {
                            int key;
                            if (Int32.TryParse(keys[i], out key) && ModifierHotkeyManager.Accept((Keys)key, Shortcuts) && !ModifierBindings.Contains(key)) ModifierBindings[i] = key;
                        }
                        break;
                    case "customGithubMirror": CustomGithubMirror = CleanSetting(fields[1], 600); break;
                    case "gameDirectory": GameDirectory = CleanSetting(fields[1], 4096); break;
                    case "spriteDirectory":
                        if (fields[1].Length <= 4096 && !fields[1].Any(Char.IsControl)) SpriteDirectory = fields[1];
                        break;
                    case "shortcuts": LoadShortcuts(fields[1]); break;
                }
            }
            if(modifierLayout<2){if(loadedBindings)ModifierState.UpgradeBindings(ModifierBindings);Changed();}
            // The limit applies to list rows, not additional preference keys.
            Lists.LoadLines(lines.Skip(5).Where(line => line.IndexOf('\t') >= 0));
        }
        catch (InvalidDataException) { Error = "本地设置损坏，原文件已保留。"; }
        catch (IOException) { Error = "无法读取本地设置，原文件已保留。"; }
        catch (UnauthorizedAccessException) { Error = "没有读取本地设置的权限。"; }
    }

    static string CleanSetting(string value, int limit)
    { return value.Length <= limit && !value.Any(Char.IsControl) ? value : ""; }

    static int SettingInt(string text, int min, int max, int fallback)
    {
        int value;
        return Int32.TryParse(text, out value) && value >= min && value <= max ? value : fallback;
    }

    void LoadShortcuts(string text)
    {
        var tokens = text.Split(',');
        if (tokens.Length != Shortcuts.Length) return;
        var values = new int[tokens.Length];
        for (int i = 0; i < values.Length; i++)
        {
            if (!Int32.TryParse(tokens[i], out values[i]) || values[i] < (int)Keys.F8 || values[i] > (int)Keys.F12
                || Array.IndexOf(values, values[i], 0, i) >= 0) return;
        }
        Array.Copy(values, Shortcuts, values.Length);
    }

    public void Changed()
    {
        if (path == null || Error.Length != 0) return;
        dirty = true;
        timer.Stop();
        timer.Start();
    }

    public void Flush()
    {
        timer.Stop();
        if (!dirty || path == null) return;
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string text = "ISAAC_SETTINGS_2\nopacity=" + OverlayOpacityPolicy.Clamp(Opacity) + "\nclickThrough=" + Flag(ClickThrough) + "\nquiet=" + Flag(Quiet) + "\nfollow=" + Flag(Follow) + "\ncompactCollapsed=" + Flag(CompactCollapsed)
                + "\ncompactHotkeyBarVisible=" + Flag(CompactHotkeyBarVisible) + "\ncompactPinnedHotkeys=" + String.Join(",", OverlayHotkeyFooter.NormalizePins(CompactPinnedHotkeys))
                + "\noverlayLockKey=" + OverlayLockKey
                + "\nwindowWidth=" + WindowWidth + "\nwindowHeight=" + WindowHeight + "\nwindowX=" + WindowX + "\nwindowY=" + WindowY
                + "\nwindowMaximized=" + Flag(WindowMaximized) + "\ncompactWidth=" + CompactWidth + "\nspriteDirectory=" + SpriteDirectory
                + "\nautoContext=" + Flag(AutoContext) + "\naiCompatible=" + Flag(AiCompatible)
                + "\naiBase=" + CleanSetting(AiBase, 2048) + "\naiModel=" + CleanSetting(AiModel, 256)
                + "\naiKey=" + CleanSetting(AiProtectedKey, 16000)
                + "\ncustomGithubMirror=" + CleanSetting(CustomGithubMirror, 600)
                + "\ngameDirectory=" + CleanSetting(GameDirectory, 4096) + "\nshortcuts=" + String.Join(",", Shortcuts)
                + "\nmodifierLayout=2\nmodifierBindings=" + String.Join(",", ModifierBindings) + "\nrespectBlind=" + Flag(RespectBlind)
                + "\nvoiceEnabled=" + Flag(VoiceEnabled) + "\nvoiceVolume=" + VoiceVolume + "\nvoiceRate=" + VoiceRate
                + "\nlastPage="+LastPage+"\nlastRunView="+LastRunView+"\nlastModView="+LastModView+"\ncompactEnabled="+Flag(CompactEnabled)+"\ncompactKeysExpanded="+Flag(CompactKeysExpanded)+"\ncompactWasHidden="+Flag(CompactWasHidden)
                + String.Concat(ScrollViews.Take(256).Select(pair=>"\nviewScroll="+pair.Key+"|"+String.Join(",",pair.Value)))
                + "\nquickGuide=" + Flag(HasShownQuickGuide)
                + String.Concat(BuildPresets.Select(p => "\nbuildPreset=" + BuildLabEngine.Serialize(p))) + "\n" + Lists.Serialize();
            File.WriteAllText(temporary, text, Encoding.UTF8);
            if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
            dirty = false;
        }
        catch (IOException) { NotifyFailure(); }
        catch (UnauthorizedAccessException) { NotifyFailure(); }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    void NotifyFailure() { if (WriteFailed != null) WriteFailed("无法保存本地设置，下次变更时会重试。"); }
    static int Flag(bool value) { return value ? 1 : 0; }
    public void Dispose() { Flush(); timer.Dispose(); }
}
