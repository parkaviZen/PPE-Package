using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AluminiumPlant.Content;

namespace AluminiumPlant.PotRedressing
{
    /// <summary>
    /// "Collected Tools" panel: while a tool is being used (its animated tool is on screen) its card says [IN USE] with a
    /// gold outline; when the tool is not in use any more, or its work is complete, the card goes back to its original look.
    /// Creates itself in every scene that has the Collected Tools panel (Training and Practice).
    /// </summary>
    public class ToolInUseIndicator : MonoBehaviour
    {
        // animated tool object  ->  card in the Collected Tools panel
        static readonly string[,] Map =
        {
            { "Scraper_Animated",           "Aluminium Scraper" },
            { "Shovel_Animated",            "Aluminium Shovel" },
            { "Hammer_Animated",            "Crust Breaking Hammer" },
            { "Tray_Animated",              "Aluminium Tray" },
            { "LTool_Animated",             "L-Tool" },
            { "Scraper_Levelling_Animated", "Aluminium Scraper (Levelling)" },
            { "Scraper_Catwalk_Animated",   "Aluminium Scraper (Bottom Clean)" },
        };

        static readonly Color InUseOutline = new Color(0.96f, 0.80f, 0.20f, 1f);
        const string InUseBadge = "<color=#F5E038><b>{0}</b></color>";

        class Entry
        {
            public GameObject tool;
            public Transform card;
            public TMP_Text badge;
            public Image outline;
            public string originalText;
            public Color originalOutline;
            public bool inUse;
        }

        readonly List<Entry> entries = new List<Entry>();
        float nextCheck;

        // ------------------------------------------------------------------ bootstrap
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) { Ensure(); }

        static void Ensure()
        {
            if (FindFirstObjectByType<ToolInUseIndicator>() != null) return;
            if (FindContainer() == null) return;
            new GameObject("ToolInUseIndicator").AddComponent<ToolInUseIndicator>();
        }

        static Transform FindContainer()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                var t = c.transform.Find("Screen3_Tools/HUD_CornerCard/CardsContainer");
                if (t != null) return t;
            }
            return null;
        }

        void Start()
        {
            var container = FindContainer();
            if (container == null) return;

            // the animated tools are normally switched off, so search inactive objects too
            var tools = new Dictionary<string, GameObject>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!tools.ContainsKey(t.name)) tools[t.name] = t.gameObject;

            for (int i = 0; i < Map.GetLength(0); i++)
            {
                GameObject tool; tools.TryGetValue(Map[i, 0], out tool);
                var card = container.Find(Map[i, 1]);
                if (tool == null || card == null) continue;
                var e = new Entry { tool = tool, card = card };
                var badge = card.Find("Badge");
                if (badge != null) e.badge = badge.GetComponent<TMP_Text>();
                var outline = card.Find("Outline");
                if (outline != null) e.outline = outline.GetComponent<Image>();
                entries.Add(e);
            }
        }

        // ---- hint click: the cards of the collected tools pulse (gold outline + slight grow), then go back
        static float cardPulseStart = -100f, cardPulseEnd = -100f, cardPulsePeriod = 0.5f;
        readonly Dictionary<Transform, Color> pulseOriginal = new Dictionary<Transform, Color>();

        public static void PulseCards(int pulses = 3, float pulseSeconds = 0.5f)
        {
            cardPulsePeriod = Mathf.Max(0.05f, pulseSeconds);
            cardPulseStart = Time.unscaledTime; cardPulseEnd = Time.unscaledTime + pulses * cardPulsePeriod;
        }

        void UpdateCardPulse()
        {
            var container = FindContainer();
            if (container == null) return;
            bool on = Time.unscaledTime < cardPulseEnd;
            if (on && FreeToolSelection.Active) { cardPulseEnd = -100f; on = false; }   // tools selection: no card is highlighted
            float p = on ? 0.5f - 0.5f * Mathf.Cos((Time.unscaledTime - cardPulseStart) / cardPulsePeriod * Mathf.PI * 2f) : 0f;
            for (int i = 0; i < container.childCount; i++)
            {
                var card = container.GetChild(i);
                if (!card.gameObject.activeSelf) continue;
                var btn = card.GetComponent<Button>();
                bool target = btn != null && btn.interactable;   // only the card the current step is waiting for (e.g. the Shovel card), not every card
                if (!target && !pulseOriginal.ContainsKey(card)) continue;
                var ol = card.Find("Outline"); var img = ol != null ? ol.GetComponent<Image>() : null;
                if (on && target)
                {
                    if (!pulseOriginal.ContainsKey(card) && img != null) pulseOriginal[card] = img.color;
                    card.localScale = Vector3.one * (1f + 0.08f * p);
                    if (img != null && pulseOriginal.ContainsKey(card)) img.color = Color.Lerp(pulseOriginal[card], InUseOutline, p);
                }
                else if (pulseOriginal.ContainsKey(card))
                {
                    card.localScale = Vector3.one;
                    if (img != null) img.color = pulseOriginal[card];
                    pulseOriginal.Remove(card);
                }
            }
        }

        void Update()
        {
            if (Time.unscaledTime < cardPulseEnd || pulseOriginal.Count > 0) UpdateCardPulse();
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.15f;

            foreach (var e in entries)
            {
                bool use = e.tool != null && e.tool.activeInHierarchy;
                if (use && !e.inUse) SetInUse(e);
                else if (!use && e.inUse) Restore(e);
                else if (use && e.badge != null)
                {
                    string want = string.Format(InUseBadge, Loc.T("[IN USE]"));
                    if (e.badge.text != want) e.badge.text = want;   // a language change re-writes the badge: keep ours
                }
            }
        }

        static void SetInUse(Entry e)
        {
            e.inUse = true;
            if (e.badge != null) { e.originalText = e.badge.text; e.badge.text = string.Format(InUseBadge, Loc.T("[IN USE]")); }
            if (e.outline != null) { e.originalOutline = e.outline.color; e.outline.color = InUseOutline; }
        }

        static void Restore(Entry e)
        {
            e.inUse = false;
            if (e.badge != null && e.originalText != null) e.badge.text = e.originalText;
            if (e.outline != null) e.outline.color = e.originalOutline;
        }
    }
}
