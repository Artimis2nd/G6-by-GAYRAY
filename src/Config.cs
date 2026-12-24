using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace G6Tool
{
    // The G6 inputs that reach Windows and can be remapped (Fire/DPI/RGB never leave the mouse).
    public enum G6Button { Left, Right, Middle, Back, Forward, WheelUp, WheelDown, Web, Desktop }

    public enum ActionKind
    {
        Default, Disable,
        MouseLeft, MouseRight, MouseMiddle, MouseBack, MouseForward, DoubleClick, WheelUp, WheelDown,
        Keys, ShowDesktop, BrowserHome,
        MediaPlayPause, MediaNext, MediaPrev, VolumeUp, VolumeDown, VolumeMute,
        SwitchLanguage, FixLanguage, NextProfile, Screenshot,
        Run, Text, Macro
    }

    [DataContract]
    public class ButtonAction
    {
        public ActionKind Kind = ActionKind.Default;

        // stored by name so the JSON stays valid if the enum order changes
        [DataMember(Order = 1, Name = "Kind")]
        string KindName
        {
            get { return Kind.ToString(); }
            set { ActionKind k; Kind = Enum.TryParse(value, out k) ? k : ActionKind.Default; }
        }

        // Keys: "Ctrl+Shift+V" · Run: path/URL · Text: text to type
        [DataMember(Order = 2, EmitDefaultValue = false)] public string Value;

        // Macro: the steps, and whether holding the button loops them (otherwise one pass per press)
        [DataMember(Order = 3, EmitDefaultValue = false)] public List<MacroStep> Steps;
        [DataMember(Order = 4, EmitDefaultValue = false)] public bool RepeatWhileHeld;

        public ButtonAction() { }
        public ButtonAction(ActionKind kind, string value = null) { Kind = kind; Value = value; }

        public ButtonAction Clone()
        {
            return new ButtonAction(Kind, Value)
            {
                Steps = Steps == null ? null : Steps.Where(s => s != null).Select(s => new MacroStep(s.Kind, s.Value)).ToList(),
                RepeatWhileHeld = RepeatWhileHeld
            };
        }
    }

    // what the editor edits: a profile, or one program's overrides inside profile 5
    public interface IButtonSet
    {
        ButtonAction Get(G6Button b);
        void Set(G6Button b, ButtonAction a);
    }

    // Profile 5 "per program" overrides for one exe; buttons left unset follow profile 5.
    [DataContract]
    public class AppRule : IButtonSet
    {
        [DataMember(Order = 1)] public string Exe; // file name only, e.g. "ARCHICAD.exe"
        [DataMember(Order = 2)] public Dictionary<string, ButtonAction> Buttons = new Dictionary<string, ButtonAction>();

        public AppRule() { }
        public AppRule(string exe) { Exe = exe; }

        public ButtonAction Get(G6Button b)
        {
            ButtonAction a;
            return Buttons != null && Buttons.TryGetValue(b.ToString(), out a) && a != null ? a : new ButtonAction();
        }

        public void Set(G6Button b, ButtonAction a)
        {
            if (Buttons == null) Buttons = new Dictionary<string, ButtonAction>();
            if (a == null || a.Kind == ActionKind.Default) Buttons.Remove(b.ToString());
            else Buttons[b.ToString()] = a;
        }

        public AppRule Clone()
        {
            var r = new AppRule(Exe);
            if (Buttons != null) foreach (var kv in Buttons) if (kv.Value != null) r.Buttons[kv.Key] = kv.Value.Clone();
            return r;
        }
    }

    // One set of button actions. There are always exactly AppConfig.ProfileCount of them.
    [DataContract]
    public class Profile : IButtonSet
    {
        [DataMember(Order = 1)] public string Name;
        [DataMember(Order = 3)] public Dictionary<string, ButtonAction> Buttons = new Dictionary<string, ButtonAction>();
        // profile 5 only: when ticked, programs in Apps override the buttons they set.
        // Apps is replaced, never changed in place, because the hook thread reads it.
        [DataMember(Order = 4, EmitDefaultValue = false)] public bool PerApp;
        [DataMember(Order = 5, EmitDefaultValue = false)] public List<AppRule> Apps;

        public Profile() { }
        public Profile(string name) { Name = name; }

        public ButtonAction Get(G6Button b)
        {
            ButtonAction a;
            return Buttons != null && Buttons.TryGetValue(b.ToString(), out a) && a != null ? a : new ButtonAction();
        }

        public void Set(G6Button b, ButtonAction a)
        {
            if (Buttons == null) Buttons = new Dictionary<string, ButtonAction>();
            if (a == null || a.Kind == ActionKind.Default) Buttons.Remove(b.ToString());
            else Buttons[b.ToString()] = a;
        }

        // replace this profile's buttons with a copy of another profile's
        public void CopyFrom(Profile other)
        {
            Buttons = new Dictionary<string, ButtonAction>();
            foreach (var kv in other.Buttons) Buttons[kv.Key] = kv.Value.Clone();
        }
    }

    [DataContract]
    public class AppConfig
    {
        // fixed number of profiles; the user just picks one, the same for every program
        public const int ProfileCount = 5;

        [DataMember(Order = 1)] public int Version = 3;
        [DataMember(Order = 2)] public bool RemapEnabled = true;
        // v1 kept one set of buttons here; moved into profile 1 on load
        [DataMember(Order = 3, EmitDefaultValue = false)] public Dictionary<string, ButtonAction> Buttons;
        // "start with Windows" is switched on once, the first time the program runs
        [DataMember(Order = 4)] public bool StartupDefaultApplied;
        [DataMember(Order = 5)] public List<Profile> Profiles = new List<Profile>();
        // index (0-4) of the profile in use; read by the hook thread
        [DataMember(Order = 6)] public volatile int ActiveProfile;
        // UI language: "en" = English, anything else = Thai. A machine setting: Import leaves it alone.
        [DataMember(Order = 7, EmitDefaultValue = false)] public string Language;

        public AppConfig() { Normalize(); }

        // the only profile that can follow the foreground program
        public const int AppProfile = 4;

        public Profile Active { get { return Profiles[ActiveProfile]; } }

        public ButtonAction Get(G6Button b) { return Active.Get(b); }
        public void Set(G6Button b, ButtonAction a) { Active.Set(b, a); }

        // true when the active profile wants to know the foreground program
        public bool UsesApps
        {
            get { var p = Active; var apps = p.Apps; return ActiveProfile == AppProfile && p.PerApp && apps != null && apps.Count > 0; }
        }

        public AppRule RuleFor(string exe)
        {
            if (!UsesApps || string.IsNullOrEmpty(exe)) return null;
            return Active.Apps.FirstOrDefault(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase));
        }

        // what button b does now: the foreground program's override if profile 5 has one, else the profile's.
        // exe is only asked for when needed, since it costs a process lookup.
        public ButtonAction Resolve(G6Button b, Func<string> exe)
        {
            if (UsesApps)
            {
                var r = RuleFor(exe());
                if (r != null)
                {
                    var a = r.Get(b);
                    if (a.Kind != ActionKind.Default) return a;
                }
            }
            return Active.Get(b);
        }

        public static string ProfileName(int index) { return "Profile " + (index + 1); }

        // DataContract skips constructors and field initialisers, so repair everything here.
        // v2 files (named profiles tied to programs) keep their first five profiles in order.
        void Normalize()
        {
            if (Profiles == null) Profiles = new List<Profile>();
            Profiles.RemoveAll(p => p == null);
            if (Profiles.Count > ProfileCount) Profiles.RemoveRange(ProfileCount, Profiles.Count - ProfileCount);
            while (Profiles.Count < ProfileCount) Profiles.Add(new Profile());
            for (int i = 0; i < ProfileCount; i++)
            {
                Profiles[i].Name = ProfileName(i);
                if (Profiles[i].Buttons == null) Profiles[i].Buttons = new Dictionary<string, ButtonAction>();
                if (i != AppProfile) { Profiles[i].PerApp = false; Profiles[i].Apps = null; }
                else if (Profiles[i].Apps != null)
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    Profiles[i].Apps = Profiles[i].Apps.Where(r => r != null && !string.IsNullOrWhiteSpace(r.Exe) && seen.Add(r.Exe)).ToList();
                    foreach (var r in Profiles[i].Apps) if (r.Buttons == null) r.Buttons = new Dictionary<string, ButtonAction>();
                }
            }
            if (Buttons != null)
            {
                foreach (var kv in Buttons)
                    if (kv.Value != null && !Profiles[0].Buttons.ContainsKey(kv.Key)) Profiles[0].Buttons[kv.Key] = kv.Value;
                Buttons = null;
            }
            if (ActiveProfile < 0 || ActiveProfile >= ProfileCount) ActiveProfile = 0;
            Version = 3;
        }

        // take the profiles (and the chosen one) from an exported file; returns false if unreadable
        public bool ImportFrom(string path)
        {
            if (!File.Exists(path)) return false;
            AppConfig src;
            try
            {
                using (var fs = File.OpenRead(path)) src = (AppConfig)Serializer().ReadObject(fs);
                src.Normalize();
            }
            catch (Exception ex)
            {
                Log.Write("import failed: " + ex.Message);
                return false;
            }
            for (int i = 0; i < ProfileCount; i++) Profiles[i].CopyFrom(src.Profiles[i]);
            var p5 = src.Profiles[AppProfile];
            Profiles[AppProfile].PerApp = p5.PerApp;
            Profiles[AppProfile].Apps = p5.Apps == null ? null : p5.Apps.Select(r => r.Clone()).ToList();
            ActiveProfile = src.ActiveProfile;
            return true;
        }

        public static string DefaultPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "G6Tool.json"); }
        }

        public static AppConfig Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    AppConfig c;
                    using (var fs = File.OpenRead(path)) c = (AppConfig)Serializer().ReadObject(fs);
                    if (c.Version < 3)
                    {
                        string bak = Path.ChangeExtension(path, ".v" + c.Version + ".bak.json");
                        if (!File.Exists(bak)) File.Copy(path, bak);
                    }
                    c.Normalize();
                    return c;
                }
            }
            catch (Exception ex)
            {
                Log.Write("config load failed: " + ex.Message);
            }
            return new AppConfig();
        }

        public void Save(string path)
        {
            string tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var w = JsonReaderWriterFactory.CreateJsonWriter(fs, Encoding.UTF8, true, true))
                Serializer().WriteObject(w, this);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        static DataContractJsonSerializer Serializer()
        {
            return new DataContractJsonSerializer(typeof(AppConfig),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
        }
    }

    internal static class Log
    {
        public static bool Enabled;
        static readonly object Gate = new object();

        public static void Write(string msg)
        {
            if (!Enabled) return;
            try
            {
                lock (Gate)
                    File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "G6Tool.log"),
                        DateTime.Now.ToString("HH:mm:ss.fff ") + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
