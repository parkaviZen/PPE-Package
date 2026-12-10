using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AluminiumPlant.Content
{
    /// <summary>
    /// Finds the scene's existing "LanguagePanel" (buttons English-Btn / Hindi-Btn / Odia-Btn) and wires it up -
    /// no scene editing needed. On click: load that language's JSON, translate the screen, generate any missing
    /// voice audio (progress overlay), hide the panel and restart the guide so it is spoken in that language.
    /// </summary>
    public static class LanguagePanelBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded += (s, m) => TryBind();
            TryBind();
        }

        static void TryBind()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t != null && t.name == "LanguagePanel" && t.gameObject.activeSelf && t.GetComponent<LanguagePanelBinder>() == null)   // a panel that is switched off in the scene (PPE) is not used
                {
                    if (!Loc.Selected) Loc.AwaitingLanguage = true;   // before any Start(): guide audio must wait for the choice
                    t.gameObject.AddComponent<LanguagePanelBinder>();
                }
            }
        }
    }

    public class LanguagePanelBinder : MonoBehaviour
    {
        GameObject overlay;
        TMP_Text status, detail;
        RectTransform fillRect;
        bool busy;

        void Awake()
        {
            if (!Loc.Selected) StopGuideAudio();
        }

        /// <summary>Set by the PPE package (PPEOnboardingManager) so this script has no dependency on it.</summary>
        public static System.Action StopGuideHook, RestartGuideHook;

        static void StopGuideAudio()
        {
            StopGuideHook?.Invoke();
        }

        void Start()
        {
            // already chosen (e.g. through the Boot scene) -> no panel
            if (Loc.Selected) { gameObject.SetActive(false); return; }

            transform.SetAsLastSibling();   // always on top of the guide panels

            int wired = 0;
            foreach (var b in GetComponentsInChildren<Button>(true))
            {
                string n = b.name.ToLowerInvariant();
                string lang = n.Contains("english") ? "en" : n.Contains("hindi") ? "hi" : (n.Contains("odia") || n.Contains("oriya")) ? "or" : null;
                if (lang == null) continue;
                string l = lang;
                b.onClick.AddListener(() => Choose(l));
                wired++;
            }
            Debug.Log("[LanguagePanel] Wired " + wired + " language buttons.");

            BuildOverlay();
            StartCoroutine(SilenceGuideUntilChosen());
        }

        // the guide's voice starts automatically in Start() - hold it until a language is chosen
        IEnumerator SilenceGuideUntilChosen()
        {
            // hold the guide's voice until a language is chosen (also covers AudioSources set to Play On Awake)
            while (!Loc.Selected)
            {
                StopGuideAudio();
                yield return null;
            }
        }

        void Choose(string lang)
        {
            Debug.Log("[LanguagePanel] Language chosen: " + lang);
            if (busy) return;
            busy = true;
            StartCoroutine(Run(lang));
        }

        IEnumerator Run(string lang)
        {
            overlay.SetActive(true);
            overlay.transform.SetAsLastSibling();
            SetFill(0f);
            detail.text = "";
            status.text = "Loading...";
            yield return null;

            Loc.Select(lang);
            Voice.ClearMemoryCache();
            SceneTextLocalizer.LocalizeAll();

            status.text = "Preparing voice...";
            string problem = null;
            yield return TtsService.GenerateMissing(lang,
                (done, total, clip) =>
                {
                    SetFill(total > 0 ? (float)done / total : 1f);
                    status.text = total > 0 ? "Preparing voice  (" + done + " / " + total + ")" : "Ready";
                    detail.text = clip;
                },
                msg => problem = msg);

            SetFill(1f);
            if (problem != null)
            {
                status.text = "Voice not available - using recorded audio";
                detail.text = problem;
                yield return new WaitForSeconds(3f);
            }

            gameObject.SetActive(false);

            // restart the guide so its text and voice come from the chosen language
            RestartGuideHook?.Invoke();
        }

        // ------------------------------------------------------------------ progress overlay (built in code)
        void BuildOverlay()
        {
            overlay = new GameObject("LoadingOverlay", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(transform, false);
            var r = (RectTransform)overlay.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.12f, 0.96f);   // also blocks clicks underneath

            status = MakeText("Status", 44, new Vector2(0, 60), new Vector2(1400, 90), Color.white);
            detail = MakeText("Detail", 26, new Vector2(0, -80), new Vector2(1400, 100), new Color(1, 1, 1, 0.65f));

            var bg = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(overlay.transform, false);
            var br = (RectTransform)bg.transform;
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 0.5f);
            br.sizeDelta = new Vector2(1000, 26);
            br.anchoredPosition = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(1, 1, 1, 0.15f);

            var fill = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bg.transform, false);
            fillRect = (RectTransform)fill.transform;
            fillRect.offsetMin = Vector2.zero; fillRect.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = new Color(0.35f, 0.75f, 0.30f, 1f);
            SetFill(0f);

            overlay.SetActive(false);
        }

        TMP_Text MakeText(string name, float size, Vector2 pos, Vector2 box, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(overlay.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = box; rt.anchoredPosition = pos;
            var t = go.GetComponent<TextMeshProUGUI>();
            t.fontSize = size; t.color = c; t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            return t;
        }

        void SetFill(float f)
        {
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(Mathf.Clamp01(f), 1f);
        }
    }
}
