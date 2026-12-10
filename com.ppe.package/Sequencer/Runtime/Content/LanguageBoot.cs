using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AluminiumPlant.Content
{
    /// <summary>
    /// First scene of the app. Shows the language panel (English / Hindi / Odia) on every launch, loads that
    /// language's JSON, generates any missing voice audio with the local TTS, then loads the mode-select (Welcome) scene (Training -> PPE -> Seq-Pot(PC))
    /// scene. The PPE scene continues into Seq-Pot(PC) through its existing nextSceneToLoad.
    /// The whole UI is built in code so the Boot scene only needs this one component.
    /// </summary>
    public class LanguageBoot : MonoBehaviour
    {
        [Tooltip("Scene to load after the language is chosen and voices are ready.")]
        public string firstScene = "ModeSelect";

        [SerializeField] GameObject panelButtons;
        [SerializeField] GameObject panelProgress;
        [SerializeField] TMP_Text statusText;
        [SerializeField] TMP_Text detailText;
        [SerializeField] RectTransform fillRect;
        bool busy;
        GameObject canvasRoot;
        System.Action onDone;

        /// <summary>Shows the language panel (English / Hindi / Odia) inside the current scene; when the language is chosen and its voices are ready the panel closes and <paramref name="done"/> is called (no scene is loaded).</summary>
        public static void ShowInScene(System.Action done)
        {
            // a language canvas that was put into the scene (Mode Select) is used as it is
            foreach (var existing in FindObjectsByType<LanguageBoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (existing.panelButtons != null)
                {
                    existing.firstScene = ""; existing.onDone = done;
                    existing.gameObject.SetActive(true);
                    return;
                }
            var go = new GameObject("LanguageBoot");
            go.SetActive(false);
            var lb = go.AddComponent<LanguageBoot>();
            lb.firstScene = ""; lb.onDone = done;
            go.SetActive(true);
        }

        void Awake()
        {
            FontSetup.Apply();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureEventSystem();
            if (panelButtons != null) { canvasRoot = gameObject; WireSceneButtons(); }   // built into the scene as GameObjects
            else BuildUi();
        }

        void WireSceneButtons()
        {
            foreach (var b in panelButtons.GetComponentsInChildren<Button>(true))
            {
                string n = b.name; string lang = n.EndsWith("_en") ? "en" : n.EndsWith("_hi") ? "hi" : n.EndsWith("_or") ? "or" : null;
                if (lang == null) continue;
                b.onClick.RemoveAllListeners(); string l = lang; b.onClick.AddListener(() => Choose(l));
            }
        }

        /// <summary>Puts the language screen into the open scene as ordinary GameObjects (Tools: "Build All Canvases In Scene" on the Mode Select object).</summary>
        public static GameObject BuildIntoScene()
        {
            var go = new GameObject("LanguageCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var lb = go.AddComponent<LanguageBoot>();
            lb.firstScene = "";
            lb.BuildInto(go);
            go.SetActive(false);
            return go;
        }

        // ------------------------------------------------------------------ UI
        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        // look of the Mode Select screen (same palette, panel, cards)
        static readonly Color PanelNavy = new Color32(0x14, 0x1B, 0x34, 255);
        static readonly Color InnerNavy = new Color32(0x10, 0x17, 0x30, 255);
        static readonly Color CardBorder = new Color32(0x26, 0x30, 0x5A, 255);
        static readonly Color GreenLine = new Color32(0x4C, 0xC8, 0x3C, 255);
        static readonly Color Cyan = new Color32(0x66, 0xCC, 0xFF, 255);
        static readonly Color Green = new Color32(0x58, 0xB9, 0x47, 255);
        static readonly Color Orange = new Color32(0xFF, 0xA8, 0x40, 255);
        static readonly Color Yellow = new Color32(0xF0, 0xC8, 0x00, 255);
        static readonly Color SoftText = new Color32(0xB8, 0xC0, 0xD6, 255);

        RectTransform stage, canvasRect;
        float lastW, lastH;

        void LateUpdate()
        {
            if (stage == null || canvasRect == null) return;
            var r = canvasRect.rect;
            if (Mathf.Approximately(r.width, lastW) && Mathf.Approximately(r.height, lastH)) return;
            lastW = r.width; lastH = r.height;
            float k = Mathf.Min(r.width / 1920f, r.height / 1080f);
            stage.localScale = new Vector3(k, k, 1f);
        }

        void BuildUi()
        {
            var canvasGo = new GameObject("LanguageCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            BuildInto(canvasGo);
        }

        void BuildInto(GameObject canvasGo)
        {
            canvasRoot = canvasGo;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)canvasGo.transform;

            // dark backdrop (full window)
            var grad = Resources.Load<Texture2D>("ModeSelect/bg_gradient");
            if (grad != null)
            {
                var g = new GameObject("Background", typeof(RectTransform), typeof(RawImage));
                g.transform.SetParent(canvasGo.transform, false);
                Stretch((RectTransform)g.transform);
                g.GetComponent<RawImage>().texture = grad;
            }
            else
            {
                var bg = NewImage("Background", canvasGo.transform, new Color32(0x0F, 0x16, 0x2A, 255));
                Stretch(bg.rectTransform);
            }

            // fixed-ratio stage
            var stageGo = new GameObject("Stage", typeof(RectTransform));
            stageGo.transform.SetParent(canvasGo.transform, false);
            stage = (RectTransform)stageGo.transform;
            Place(stage, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920, 1080));

            // main panel
            var panel = NewImage("Panel", stage, PanelNavy);
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 860));
            var line = NewImage("TopLine", panel.transform, GreenLine);
            line.rectTransform.anchorMin = new Vector2(0, 1); line.rectTransform.anchorMax = new Vector2(1, 1);
            line.rectTransform.pivot = new Vector2(0.5f, 1); line.rectTransform.anchoredPosition = Vector2.zero; line.rectTransform.sizeDelta = new Vector2(0, 8);

            var logoTex = Resources.Load<Texture2D>("ModeSelect/logo");
            if (logoTex != null)
            {
                var l = new GameObject("Logo", typeof(RectTransform), typeof(RawImage));
                l.transform.SetParent(panel.transform, false);
                var li = l.GetComponent<RawImage>(); li.texture = logoTex; li.raycastTarget = false;
                float aspect = (float)logoTex.width / logoTex.height;
                Place((RectTransform)l.transform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(86 * aspect, 86));
            }

            var title = NewText("Title", panel.transform, "SELECT YOUR LANGUAGE", 44, Color.white);
            title.fontStyle = FontStyles.Bold; title.characterSpacing = 6f;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -170), new Vector2(1200, 60));
            var sub = NewText("Subtitle", panel.transform, "Choose your language  /  भाषा चुनें  /  ଭାଷା ବାଛନ୍ତୁ", 26, SoftText);
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -222), new Vector2(1300, 44));

            // inner area with the three language cards
            var inner = NewImage("Inner", panel.transform, InnerNavy);
            Place(inner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -262 - 280), new Vector2(1420, 560));

            panelButtons = new GameObject("Buttons", typeof(RectTransform));
            panelButtons.transform.SetParent(inner.transform, false);
            Stretch((RectTransform)panelButtons.transform);
            MakeButton(panelButtons.transform, "English", "English", -460, "en", Cyan);
            MakeButton(panelButtons.transform, "हिन्दी", "Hindi", 0, "hi", Green);
            MakeButton(panelButtons.transform, "ଓଡ଼ିଆ", "Odia", 460, "or", Orange);

            panelProgress = new GameObject("Progress", typeof(RectTransform));
            panelProgress.transform.SetParent(inner.transform, false);
            Stretch((RectTransform)panelProgress.transform);

            statusText = NewText("Status", panelProgress.transform, "", 40, Color.white);
            Place(statusText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(1300, 80));

            var barBg = NewImage("BarBg", panelProgress.transform, new Color(1, 1, 1, 0.15f));
            Place(barBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1100, 28));
            var fill = NewImage("BarFill", barBg.transform, GreenLine);
            fillRect = fill.rectTransform;
            fillRect.offsetMin = Vector2.zero; fillRect.offsetMax = Vector2.zero;
            SetFill(0f);

            detailText = NewText("Detail", panelProgress.transform, "", 26, new Color(1, 1, 1, 0.65f));
            Place(detailText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(1300, 120));

            panelProgress.SetActive(false);
        }

        // a card like the Mode Select cards: border, navy face, big name in the language, English name, yellow pill
        void MakeButton(Transform parent, string nativeName, string englishName, float x, string lang, Color accent)
        {
            var border = NewImage("Btn_" + lang, parent, CardBorder);
            Place(border.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(420, 440));
            var btn = border.gameObject.AddComponent<Button>();
            btn.targetGraphic = border;
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(accent.r * 0.6f + 0.55f, accent.g * 0.6f + 0.55f, accent.b * 0.6f + 0.55f, 1f);
            cols.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            btn.colors = cols;

            var face = NewImage("Face", border.transform, PanelNavy);
            face.rectTransform.anchorMin = Vector2.zero; face.rectTransform.anchorMax = Vector2.one;
            face.rectTransform.offsetMin = new Vector2(2, 2); face.rectTransform.offsetMax = new Vector2(-2, -2);
            face.raycastTarget = false;

            var t = NewText("Label", face.transform, nativeName, 62, accent);
            t.fontStyle = FontStyles.Bold;
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(380, 110));
            var d = NewText("EnglishName", face.transform, englishName, 30, new Color(0.88f, 0.9f, 0.95f, 1f));
            Place(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -35), new Vector2(380, 50));

            var pill = NewImage("Action", face.transform, Yellow);
            Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 62), new Vector2(260, 64));
            pill.raycastTarget = false;
            var pt = NewText("ActionLabel", pill.transform, "SELECT", 25, new Color32(0x16, 0x16, 0x16, 255));
            pt.fontStyle = FontStyles.Bold; pt.characterSpacing = 3f;
            Stretch(pt.rectTransform);
            btn.onClick.AddListener(() => Choose(lang));
        }

        static Image NewImage(string name, Transform parent, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>();
            im.color = c;
            return im;
        }

        static TMP_Text NewText(string name, Transform parent, string text, float size, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        void SetFill(float f)
        {
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(Mathf.Clamp01(f), 1f);
        }

        // ------------------------------------------------------------------ flow
        void Choose(string lang)
        {
            if (busy) return;
            busy = true;
            StartCoroutine(Run(lang));
        }

        IEnumerator Run(string lang)
        {
            panelButtons.SetActive(false);
            panelProgress.SetActive(true);
            SetFill(0f);
            detailText.text = "";

            statusText.text = "Loading content...";
            yield return null;
            Loc.Select(lang);
            Voice.ClearMemoryCache();
            SceneTextLocalizer.LocalizeAll();   // translate this screen too

            statusText.text = "Preparing voice...";
            string problem = null;
            yield return TtsService.GenerateMissing(lang,
                (done, total, clip) =>
                {
                    SetFill(total > 0 ? (float)done / total : 1f);
                    statusText.text = total > 0 ? "Preparing voice  (" + done + " / " + total + ")" : "Ready";
                    detailText.text = clip;
                },
                msg => problem = msg);

            SetFill(1f);
            if (problem != null)
            {
                statusText.text = "Voice not available - using recorded audio";
                detailText.text = problem;
                yield return new WaitForSeconds(3f);
            }
            else
            {
                statusText.text = "Starting...";
                yield return new WaitForSeconds(0.3f);
            }

            if (string.IsNullOrEmpty(firstScene))
            {   // used inside the Mode Select scene: close the panel and carry on
                var cb = onDone; onDone = null;
                if (panelButtons != null && canvasRoot == gameObject)
                {   // scene object: switch it off again (it stays in the scene)
                    panelButtons.SetActive(true); panelProgress.SetActive(false); SetFill(0f); busy = false;
                    gameObject.SetActive(false);
                }
                else { if (canvasRoot != null) Destroy(canvasRoot); Destroy(gameObject); }
                if (cb != null) cb();
                yield break;
            }
            SceneManager.LoadScene(firstScene);
        }
    }
}
