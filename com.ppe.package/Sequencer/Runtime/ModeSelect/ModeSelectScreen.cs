using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AluminiumPlant.Content
{
    /// <summary>
    /// Welcome / "Select Your Mode" scene. Training -> PPE -> Seq-Pot(PC) (workplace flow).
    /// The UI is a normal "ModeCanvas" object in the scene (edit it freely in the Hierarchy / Inspector).
    /// At start this component only wires the two buttons, translates the texts and fits the stage to the window.
    /// If no ModeCanvas is assigned it builds the same UI in code (right-click the component title ->
    /// "Build UI In Scene" to create the editable objects).
    /// </summary>
    public class ModeSelectScreen : MonoBehaviour
    {
        [Tooltip("Optional override for the logo (only used when the UI is built by code). Falls back to Resources/ModeSelect/logo.")]
        public Texture2D logo;
        [Tooltip("Scene loaded on Training. PPE continues into Seq-Pot(PC) via its nextSceneToLoad.")]
        public string trainingScene = "PPE";
        [Tooltip("Scene loaded on Practice.")]
        public string practiceScene = "PPE-Practice";

        [Header("Scene UI (filled by 'Build UI In Scene')")]
        public Canvas modeCanvas;
        [Tooltip("1920x1080 container that is scaled to fit the window (keeps the layout from stretching).")]
        public RectTransform stage;
        public Button trainingButton;
        public Button practiceButton;
        public TMP_Text toast;

        Coroutine toastRoutine;
        readonly System.Collections.Generic.Dictionary<TMP_Text, string> sourceTexts = new System.Collections.Generic.Dictionary<TMP_Text, string>();
        RectTransform canvasRect;
        float lastW, lastH;

        // Module palette
        static readonly Color PanelNavy = new Color32(0x14, 0x1B, 0x34, 255);
        static readonly Color InnerNavy = new Color32(0x10, 0x17, 0x30, 255);
        static readonly Color CardBorder = new Color32(0x26, 0x30, 0x5A, 255);
        static readonly Color GreenLine = new Color32(0x4C, 0xC8, 0x3C, 255);
        static readonly Color Cyan = new Color32(0x66, 0xCC, 0xFF, 255);
        static readonly Color Green = new Color32(0x58, 0xB9, 0x47, 255);
        static readonly Color Yellow = new Color32(0xF0, 0xC8, 0x00, 255);
        static readonly Color SoftText = new Color32(0xB8, 0xC0, 0xD6, 255);

        void Awake()
        {
            FontSetup.Apply();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureEventSystem();
            if (modeCanvas == null) BuildUi();
            WireUi();

            // 1. Login (User ID + PIN from admin.json)  2. Language (English / Hindi / Odia)  3. Mode cards.
            // Someone who is already logged in with a language chosen (coming back from Training / Practice) goes straight to the modes.
            if (AluminiumPlant.Practice.PracticeRecorder.User == null)
            {
                modeCanvas.enabled = false;
                AluminiumPlant.Practice.PracticeLoginPanel.Show(AfterLogin);
            }
            else if (!Loc.Selected) { modeCanvas.enabled = false; AfterLogin(); }
        }

        void AfterLogin()
        {
            if (Loc.Selected) { RevealModes(); return; }
            LanguageBoot.ShowInScene(RevealModes);
        }

        void RevealModes()
        {
            if (modeCanvas == null) return;
            foreach (var kv in sourceTexts) if (kv.Key != null) kv.Key.text = Loc.T(kv.Value);   // the chosen language
            modeCanvas.enabled = true;
        }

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

        // Buttons, translations, stage fitting.
        void WireUi()
        {
            canvasRect = (RectTransform)modeCanvas.transform;
            if (trainingButton != null) trainingButton.onClick.AddListener(OnTraining);
            if (practiceButton != null) practiceButton.onClick.AddListener(OnPractice);
            foreach (var t in modeCanvas.GetComponentsInChildren<TMP_Text>(true))
                if (!string.IsNullOrEmpty(t.text)) { sourceTexts[t] = t.text; t.text = Loc.T(t.text); }
            lastW = lastH = -1f;
            FitStage();
        }

        // The whole screen sits on a fixed 1920x1080 stage that is scaled uniformly to the window,
        // so nothing is ever stretched or squashed, whatever the window shape is.
        void LateUpdate() { FitStage(); }

        void FitStage()
        {
            if (stage == null || canvasRect == null) return;
            var r = canvasRect.rect;
            if (Mathf.Approximately(r.width, lastW) && Mathf.Approximately(r.height, lastH)) return;
            lastW = r.width; lastH = r.height;
            float k = Mathf.Min(r.width / 1920f, r.height / 1080f);
            stage.localScale = new Vector3(k, k, 1f);
        }

        // ------------------------------------------------------------------ build (editor button or runtime fallback)
        [ContextMenu("Build UI In Scene")]
        public void BuildUiInScene()
        {
            var old = GameObject.Find("ModeCanvas");
            while (old != null) { DestroyImmediate(old); old = GameObject.Find("ModeCanvas"); }
            BuildUi();
        }

        /// <summary>Puts the login screen and the language screen into the scene too, so all three canvases (Login, Language, Mode) are GameObjects in the Hierarchy.</summary>
        [ContextMenu("Build All Canvases In Scene")]
        public void BuildAllCanvasesInScene()
        {
            foreach (var n in new[] { "PracticeLoginCanvas", "LanguageCanvas" })
            {
                var old = GameObject.Find(n);
                while (old != null) { DestroyImmediate(old); old = GameObject.Find(n); }
            }
            var login = AluminiumPlant.Practice.PracticeLoginPanel.BuildScreen(); login.SetActive(false);
            LanguageBoot.BuildIntoScene();
            if (modeCanvas != null) modeCanvas.transform.SetAsLastSibling();
        }

        void BuildUi()
        {
            var canvasGo = new GameObject("ModeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            modeCanvas = canvasGo.GetComponent<Canvas>();
            modeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            // dark backdrop (full window)
            var bg = new GameObject("Background", typeof(RectTransform), typeof(RawImage));
            bg.transform.SetParent(root, false);
            Stretch((RectTransform)bg.transform);
            var bgImg = bg.GetComponent<RawImage>();
            bgImg.texture = Resources.Load<Texture2D>("ModeSelect/bg_gradient");
            if (bgImg.texture == null) bgImg.color = new Color32(0x0F, 0x16, 0x2A, 255);
            bgImg.raycastTarget = false;

            // fixed-ratio stage
            var stageGo = new GameObject("Stage", typeof(RectTransform));
            stageGo.transform.SetParent(root, false);
            stage = (RectTransform)stageGo.transform;
            Place(stage, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920, 1080));

            // main panel
            var panel = Solid("Panel", stage, PanelNavy);
            Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 860));
            var line = Solid("TopLine", panel, GreenLine);
            line.anchorMin = new Vector2(0, 1); line.anchorMax = new Vector2(1, 1);
            line.pivot = new Vector2(0.5f, 1); line.anchoredPosition = Vector2.zero; line.sizeDelta = new Vector2(0, 8);

            var logoTex = logo != null ? logo : Resources.Load<Texture2D>("ModeSelect/logo");
            if (logoTex != null)
            {
                var l = new GameObject("Logo", typeof(RectTransform), typeof(RawImage));
                l.transform.SetParent(panel, false);
                var li = l.GetComponent<RawImage>(); li.texture = logoTex; li.raycastTarget = false;
                float aspect = (float)logoTex.width / logoTex.height;
                Place((RectTransform)l.transform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(86 * aspect, 86));
            }

            var title = NewText("Title", panel, "Select Your Mode", 44, Color.white, FontStyles.Bold | FontStyles.UpperCase);
            title.characterSpacing = 6f;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -170), new Vector2(1200, 60));
            var sub = NewText("Subtitle", panel, "Choose how you want to work through the pot redressing module.", 26, SoftText, FontStyles.Normal);
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -222), new Vector2(1300, 44));

            // inner area with the two cards
            var inner = Solid("Inner", panel, InnerNavy);
            Place(inner, new Vector2(0.5f, 1f), new Vector2(0, -262 - 280), new Vector2(1420, 560));

            const float w = 670, h = 500;
            trainingButton = CreateCard(inner, -(w * 0.5f + 20), w, h, "Training",
                "Learn the process step by step with guided instructions and voiceover.", "Start Training",
                Cyan, "icon_training");
            practiceButton = CreateCard(inner, (w * 0.5f + 20), w, h, "Practice",
                "Apply what you learned. Instructions are hidden, hints on request.", "Start Practice",
                Green, "icon_practice");

            toast = NewText("Toast", stage, "", 36, Color.white, FontStyles.Bold);
            Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(1400, 70));
        }

        Button CreateCard(RectTransform parent, float x, float w, float h, string label, string desc, string action,
            Color accent, string iconName)
        {
            var border = Solid("Card_" + label, parent, CardBorder);
            Place(border, new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(w, h));
            var btn = border.gameObject.AddComponent<Button>();
            btn.targetGraphic = border.GetComponent<Image>();
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(accent.r * 0.6f + 0.55f, accent.g * 0.6f + 0.55f, accent.b * 0.6f + 0.55f, 1f);
            cols.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            btn.colors = cols;

            var face = Solid("Face", border, PanelNavy);
            face.anchorMin = Vector2.zero; face.anchorMax = Vector2.one;
            face.offsetMin = new Vector2(2, 2); face.offsetMax = new Vector2(-2, -2);
            face.GetComponent<Image>().raycastTarget = false;

            // outlined square icon box
            var box = Solid("IconBox", face, accent);
            Place(box, new Vector2(0.5f, 1f), new Vector2(0, -105), new Vector2(120, 120));
            box.GetComponent<Image>().raycastTarget = false;
            var boxFace = Solid("IconBoxFace", box, PanelNavy);
            boxFace.anchorMin = Vector2.zero; boxFace.anchorMax = Vector2.one;
            boxFace.offsetMin = new Vector2(3, 3); boxFace.offsetMax = new Vector2(-3, -3);
            boxFace.GetComponent<Image>().raycastTarget = false;
            var tex = Resources.Load<Texture2D>("ModeSelect/" + iconName);
            if (tex != null)
            {
                var ic = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                ic.transform.SetParent(boxFace, false);
                var ri = ic.GetComponent<RawImage>(); ri.texture = tex; ri.color = accent; ri.raycastTarget = false;
                Place((RectTransform)ic.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72, 72));
            }

            var t = NewText("Label", face, label, 46, accent, FontStyles.Bold);
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(w - 60, 70));
            var d = NewText("Desc", face, desc, 28, new Color(0.88f, 0.9f, 0.95f, 1f), FontStyles.Normal);
            Place(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -65), new Vector2(w - 90, 100));

            var pill = Solid("Action", face, Yellow);
            Place(pill, new Vector2(0.5f, 0f), new Vector2(0, 62), new Vector2(330, 64));
            pill.GetComponent<Image>().raycastTarget = false;
            var pt = NewText("ActionLabel", pill, action, 25, new Color32(0x16, 0x16, 0x16, 255), FontStyles.Bold | FontStyles.UpperCase);
            pt.characterSpacing = 3f;
            Stretch(pt.rectTransform);
            return btn;
        }

        // ------------------------------------------------------------------ actions
        void OnTraining() { AluminiumPlant.Practice.PracticeSession.IsPractice = false; Go(trainingScene, "Training"); }
        void OnPractice() { AluminiumPlant.Practice.PracticeSession.IsPractice = true; Go(practiceScene, "Practice"); }

        void Go(string scene, string mode)
        {
            if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
            {
                Toast(Loc.TF("{0} - coming soon.", Loc.T(mode)));
                return;
            }
            SceneManager.LoadScene(scene);
        }

        void Toast(string msg)
        {
            if (toast == null) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(msg));
        }

        IEnumerator ToastRoutine(string msg)
        {
            toast.text = msg;
            yield return new WaitForSeconds(2.5f);
            toast.text = "";
        }

        // ------------------------------------------------------------------ helpers
        static RectTransform Solid(string name, Transform parent, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = c;
            return (RectTransform)go.transform;
        }

        static TMP_Text NewText(string name, Transform parent, string text, float size, Color c, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = c; t.fontStyle = style;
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
    }
}
