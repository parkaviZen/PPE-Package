using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace AluminiumPlant.Content
{
    [Serializable]
    public class ContentEntry
    {
        public string key;      // texts: "t_xxxxxxxx" (hash of the original English). voices: audio clip name.
        public string source;   // original English (read-only reference for translators)
        public string text;     // the text that is shown (texts) or spoken (voices). EDIT THIS.
    }

    [Serializable]
    public class ContentFile
    {
        public string language = "en";
        public List<ContentEntry> texts = new List<ContentEntry>();
        public List<ContentEntry> voices = new List<ContentEntry>();
    }

    /// <summary>
    /// JSON-driven text for English / Hindi / Odia (no Unity Localization).
    /// Files live in  %USERPROFILE%\AppData\LocalLow\&lt;Company&gt;\&lt;Product&gt;\Content\{en,hi,or}.json
    /// and are seeded from StreamingAssets/Content on first run (missing keys are merged in on later runs,
    /// existing user edits are never overwritten).
    /// </summary>
    public static class Loc
    {
        public const string English = "en";
        public static readonly string[] Languages = { "en", "hi", "or" };

        public static string Language { get; private set; } = English;
        /// <summary>True once the user has picked a language on a language panel (this run).</summary>
        public static bool Selected { get; private set; }
        /// <summary>True while a language panel is on screen and no language has been chosen yet: no guide audio may play.</summary>
        public static bool AwaitingLanguage { get; set; }
        public static event Action OnLanguageChanged;

        // Play Mode without domain reload keeps statics alive: always start every run in English / not selected
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            Language = English; Selected = false; AwaitingLanguage = false; loaded = false; OnLanguageChanged = null;
            texts = new Dictionary<string, string>(); voices = new Dictionary<string, string>(); enTexts = new Dictionary<string, string>();
        }

        static bool loaded;
        static Dictionary<string, string> texts = new Dictionary<string, string>();
        static Dictionary<string, string> voices = new Dictionary<string, string>();
        static Dictionary<string, string> enTexts = new Dictionary<string, string>();

        public static string ContentDir { get { return Path.Combine(Application.persistentDataPath, "Content"); } }
        public static string DefaultsDir { get { return Path.Combine(Application.streamingAssetsPath, "Content"); } }
        public static string UserFile(string lang) { return Path.Combine(ContentDir, lang + ".json"); }
        public static string DefaultFile(string lang) { return Path.Combine(DefaultsDir, lang + ".json"); }

        // ------------------------------------------------------------------ keys
        public static string Normalize(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : s.Replace("\r\n", "\n").Trim();
        }

        /// <summary>Stable key for a piece of source (English) text. Same function is used by the editor exporter.</summary>
        public static string TextKey(string english)
        {
            uint h = 2166136261;
            byte[] bytes = Encoding.UTF8.GetBytes(Normalize(english));
            for (int i = 0; i < bytes.Length; i++) { h ^= bytes[i]; h *= 16777619; }
            return "t_" + h.ToString("x8");
        }

        // ------------------------------------------------------------------ loading
        /// <summary>Called by the language panels when the user presses a language button.</summary>
        public static void Select(string lang)
        {
            Selected = true;
            AwaitingLanguage = false;
            Load(lang);
        }

        public static void Load(string lang)
        {
            if (string.IsNullOrEmpty(lang)) lang = English;
            Language = lang;

            enTexts = ReadTexts(English, null);
            if (lang == English)
            {
                texts = enTexts;
                voices = ReadVoices(English);
                AluminiumPlant.PPE.PPEScript.ApplyVoices(voices);   // PPE audio words are edited in PPEScript.cs
            }
            else
            {
                texts = ReadTexts(lang, null);
                voices = ReadVoices(lang);
            }
            loaded = true;
            Debug.Log("[Content] Language '" + lang + "': " + texts.Count + " texts, " + voices.Count + " voice lines. Folder: " + ContentDir);
            if (OnLanguageChanged != null) OnLanguageChanged();
        }

        public static void EnsureLoaded()
        {
            if (!loaded) Load(Language);
        }

        static ContentFile ReadFile(string lang)
        {
            try
            {
                Directory.CreateDirectory(ContentDir);
                string user = UserFile(lang);
                string def = DefaultFile(lang);

                ContentFile defFile = null;
                if (File.Exists(def)) defFile = Parse(def);

                if (!File.Exists(user))
                {
                    var created = defFile ?? new ContentFile { language = lang };
                    created.language = lang;
                    Write(user, created);
                    return created;
                }

                ContentFile userFile = Parse(user);
                if (userFile == null) return defFile ?? new ContentFile { language = lang };   // broken JSON: don't overwrite the user's file

                if (defFile != null && Merge(userFile, defFile)) Write(user, userFile);
                return userFile;
            }
            catch (Exception e)
            {
                Debug.LogError("[Content] Could not read content for '" + lang + "': " + e.Message);
                return new ContentFile { language = lang };
            }
        }

        static ContentFile Parse(string path)
        {
            try { return JsonUtility.FromJson<ContentFile>(File.ReadAllText(path, Encoding.UTF8)); }
            catch (Exception e) { Debug.LogError("[Content] Invalid JSON in " + path + " : " + e.Message); return null; }
        }

        static void Write(string path, ContentFile f)
        {
            File.WriteAllText(path, JsonUtility.ToJson(f, true), new UTF8Encoding(false));
        }

        // adds keys that exist in the shipped defaults but not in the user's file
        static bool Merge(ContentFile user, ContentFile def)
        {
            bool changed = false;
            changed |= MergeList(user.texts, def.texts);
            changed |= MergeList(user.voices, def.voices, true);   // narration texts always follow the shipped JSON, so the generated audio (hashed from that text) matches
            return changed;
        }

        static bool MergeList(List<ContentEntry> user, List<ContentEntry> def, bool followDefault = false)
        {
            if (def == null) return false;
            if (user == null) return false;
            var have = new Dictionary<string, ContentEntry>();
            foreach (var e in user) if (e != null && e.key != null) have[e.key] = e;
            bool changed = false;
            foreach (var d in def)
            {
                if (d == null || d.key == null) continue;
                ContentEntry u;
                if (!have.TryGetValue(d.key, out u))
                {
                    user.Add(d);
                    changed = true;
                }
                else if (followDefault && !string.IsNullOrWhiteSpace(d.text) && u.text != d.text)
                {
                    u.text = d.text;
                    changed = true;
                }
                else if (string.IsNullOrWhiteSpace(u.text) && !string.IsNullOrWhiteSpace(d.text))
                {
                    u.text = d.text;   // blank in the user's file: fill from shipped default (edits are never overwritten)
                    changed = true;
                }
            }
            return changed;
        }

        static Dictionary<string, string> ReadTexts(string lang, object unused)
        {
            var f = ReadFile(lang);
            var map = new Dictionary<string, string>();
            if (f != null && f.texts != null)
                foreach (var e in f.texts)
                    if (e != null && !string.IsNullOrEmpty(e.key) && !string.IsNullOrWhiteSpace(e.text)) map[e.key] = e.text;
            return map;
        }

        static Dictionary<string, string> ReadVoices(string lang)
        {
            var f = ReadFile(lang);
            var map = new Dictionary<string, string>();
            if (f != null && f.voices != null)
                foreach (var e in f.voices)
                    if (e != null && !string.IsNullOrEmpty(e.key) && !string.IsNullOrWhiteSpace(e.text)) map[e.key] = e.text;
            return map;
        }

        // ------------------------------------------------------------------ lookups
        /// <summary>Translate/lookup a source (English) string. Unknown strings are returned unchanged.</summary>
        public static string T(string english)
        {
            if (string.IsNullOrEmpty(english)) return english;
            EnsureLoaded();
            string key = TextKey(english);
            string v;
            // Practice: a few texts are worded differently (nothing is highlighted in Practice) - stored with the key "p_<key>"
            if (AluminiumPlant.Practice.PracticeSession.ActiveHere && texts.TryGetValue("p_" + key, out v)) return v;
            if (texts.TryGetValue(key, out v)) return v;
            if (Language != English && enTexts.TryGetValue(key, out v)) return v;
            return english;
        }

        public static string TF(string englishFormat, params object[] args)
        {
            string f = T(englishFormat);
            try { return string.Format(f, args); } catch (FormatException) { return string.Format(englishFormat, args); }
        }

        /// <summary>Narration script for an audio clip (by clip name). False = no script, keep the recorded clip.</summary>
        public static bool TryGetVoiceText(string clipName, out string text)
        {
            EnsureLoaded();
            return voices.TryGetValue(clipName, out text);
        }

        public static IEnumerable<KeyValuePair<string, string>> VoiceLines()
        {
            EnsureLoaded();
            return voices;
        }
    }
}
