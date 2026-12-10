using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AluminiumPlant.Content
{
    /// <summary>
    /// Adds a dynamic fallback font (Windows "Nirmala UI": Latin + Devanagari + Odia) to TextMeshPro at runtime
    /// so Hindi and Odia glyphs exist. No font assets need to be authored.
    /// </summary>
    public static class FontSetup
    {
        static TMP_FontAsset fallback;
        static bool tried;

        public static void Apply()
        {
            if (tried) return;
            tried = true;
            try
            {
                fallback = TMP_FontAsset.CreateFontAsset("Nirmala UI", "Regular", 90);
                if (fallback == null) { Debug.LogWarning("[Font] 'Nirmala UI' not found - Hindi/Odia glyphs may be missing."); return; }
                fallback.name = "RuntimeFallback_NirmalaUI";
                fallback.isMultiAtlasTexturesEnabled = true;
                if (TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(fallback))
                    TMP_Settings.fallbackFontAssets.Add(fallback);
#if UNITY_EDITOR
                // TMP_Settings is a project asset: undo the change when leaving play mode.
                UnityEditor.EditorApplication.playModeStateChanged += s =>
                {
                    if (s == UnityEditor.PlayModeStateChange.ExitingPlayMode && TMP_Settings.fallbackFontAssets != null)
                        TMP_Settings.fallbackFontAssets.Remove(fallback);
                };
#endif
            }
            catch (System.Exception e) { Debug.LogWarning("[Font] Fallback font setup failed: " + e.Message); }
        }
    }

    /// <summary>
    /// Translates every TMP text: static labels on scene load / language choice, and any text that scripts or
    /// UnityEvents (e.g. TextMeshProUGUI.set_text) assign later, via TMP's text-changed event plus a light poll.
    /// The original (English) text of each label is remembered, so translating after load always starts from English.
    /// </summary>
    public static class SceneTextLocalizer
    {
        static readonly System.Collections.Generic.Dictionary<int, string> original = new System.Collections.Generic.Dictionary<int, string>();
        static readonly System.Collections.Generic.Dictionary<int, string> applied = new System.Collections.Generic.Dictionary<int, string>();

        static readonly System.Collections.Generic.HashSet<TMP_Text> pending = new System.Collections.Generic.HashSet<TMP_Text>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            original.Clear(); applied.Clear(); pending.Clear();
        }

        class Poller : MonoBehaviour
        {
            float next;
            void LateUpdate()
            {
                // texts queued by the TMP text-changed event are translated here, OUTSIDE TMP's mesh generation
                // (assigning text inside the event callback is lost visually)
                if (pending.Count > 0)
                {
                    var list = new System.Collections.Generic.List<TMP_Text>(pending);
                    pending.Clear();
                    if (Loc.Selected) for (int i = 0; i < list.Count; i++) LocalizeOne(list[i]);
                }
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.4f;
                if (Loc.Selected) LocalizeAll();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded += (scene, mode) => { original.Clear(); applied.Clear(); LocalizeAll(); };
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            var go = new GameObject("TextLocalizerPoller");
            go.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Poller>();
            LocalizeAll();
        }

        static void OnTextChanged(Object o)
        {
            var t = o as TMP_Text;
            if (t != null && Loc.Selected) pending.Add(t);
        }

        public static void LocalizeAll()
        {
            FontSetup.Apply();
            var all = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++) LocalizeOne(all[i]);
        }

        static void LocalizeOne(TMP_Text t)
        {
            if (t == null) return;
            string cur = t.text;
            if (string.IsNullOrWhiteSpace(cur)) return;

            int id = t.GetInstanceID();
            string src;
            string ap, org;
            if (applied.TryGetValue(id, out ap) && ap == cur && original.TryGetValue(id, out org)) src = org;   // still our text
            else { src = cur; original[id] = cur; }                                                              // new / changed by a script

            string r = Loc.T(src);
            applied[id] = r;
            if (r != cur) { t.text = r; t.ForceMeshUpdate(); }
        }
    }
}
