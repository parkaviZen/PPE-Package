using System;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AluminiumPlant.Practice
{
    /// <summary>Small screens of the Practice mode, built in code (no scene setup): login, start-up error, end report.</summary>
    public static class PracticeUI
    {
        static readonly Color CardBg = new Color(0.04f, 0.07f, 0.12f, 1f);
        static readonly Color Accent = new Color(0.35f, 0.78f, 0.30f, 1f);
        static readonly Color Muted = new Color(0.56f, 0.64f, 0.72f, 1f);
        static readonly Color Light = new Color(0.88f, 0.94f, 1f, 1f);

        internal static string T(string s) { return Content.Loc.T(s); }

        internal static RectTransform Canvas(string name, int order)
        {
            Content.FontSetup.Apply();
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            return (RectTransform)go.transform;
        }

        internal static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return (RectTransform)go.transform;
        }

        internal static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }

        internal static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
        }

        internal static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = align; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        internal static Button Button(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color bg, UnityAction onClick)
        {
            var rt = Rect(name, parent); Place(rt, new Vector2(0.5f, 0.5f), pos, size);
            var img = rt.gameObject.AddComponent<Image>(); img.color = bg;
            var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(onClick);
            var l = Text("Label", rt, label, 28, Color.white, FontStyles.Bold); Stretch(l.rectTransform);
            return b;
        }

        internal static TMP_InputField Input(string name, Transform parent, string placeholder, bool pin, Vector2 pos, Vector2 size)
        {
            var rt = Rect(name, parent); Place(rt, new Vector2(0.5f, 0.5f), pos, size);
            var img = rt.gameObject.AddComponent<Image>(); img.color = new Color(0.10f, 0.15f, 0.23f, 1f);
            var area = Rect("Text Area", rt); Stretch(area); area.offsetMin = new Vector2(16, 6); area.offsetMax = new Vector2(-16, -6);
            area.gameObject.AddComponent<RectMask2D>();
            var ph = Text("Placeholder", area, placeholder, 28, Muted, FontStyles.Italic, TextAlignmentOptions.MidlineLeft); Stretch(ph.rectTransform);
            var tx = Text("Text", area, "", 30, Color.white, FontStyles.Normal, TextAlignmentOptions.MidlineLeft); Stretch(tx.rectTransform);
            tx.raycastTarget = true;
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area; input.textComponent = tx; input.placeholder = ph;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = pin ? TMP_InputField.ContentType.Pin : TMP_InputField.ContentType.Standard;
            input.characterLimit = pin ? 12 : 32;
            return input;
        }

        internal static RectTransform Card(RectTransform root, Vector2 size, out RectTransform dim)
        {
            dim = Rect("Dim", root); Stretch(dim); dim.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.07f, 0.97f);   // opaque: hides the scene behind
            var card = Rect("Card", root); Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            card.gameObject.AddComponent<Image>().color = CardBg;
            var bar = Rect("TopAccent", card); bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1); bar.pivot = new Vector2(0.5f, 1); bar.sizeDelta = new Vector2(0, 6);
            bar.gameObject.AddComponent<Image>().color = Accent;
            return card;
        }

        // the player must not walk / look around while typing (W A S D are letters here)
        internal static void LockPlayer(bool on)
        {
            foreach (var w in UnityEngine.Object.FindObjectsByType<WalkthroughController>(FindObjectsSortMode.None)) { w.LockWalking = on; w.LockLooking = on; }
        }

        internal static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        internal static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        // ------------------------------------------------------------------ colours for the screens
        internal static Color AccentColor { get { return Accent; } }
        internal static Color MutedColor { get { return Muted; } }
        internal static Color LightColor { get { return Light; } }
    }

    /// <summary>Practice login: User ID + PIN checked against admin.json. Name, agency and department come from the file.</summary>
    public static class PracticeLoginPanel
    {
        static GameObject shown;
        public static bool IsShown { get { return shown != null; } }

        /// <summary>Builds the login screen (canvas, card, fields, button). Used at run time, and by "Build All Canvases In Scene" to put it into a scene as ordinary GameObjects.</summary>
        public static GameObject BuildScreen()
        {
            var root = PracticeUI.Canvas("PracticeLoginCanvas", 800);
            RectTransform dim; var card = PracticeUI.Card(root, new Vector2(900, 640), out dim);
            var title = PracticeUI.Text("Title", card, PracticeUI.T("PRACTICE LOGIN"), 44, Color.white, FontStyles.Bold);
            PracticeUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(800, 70));
            var sub = PracticeUI.Text("Subtitle", card, PracticeUI.T("Enter your User ID and PIN"), 26, PracticeUI.MutedColor, FontStyles.Normal);
            PracticeUI.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -135), new Vector2(800, 40));
            PracticeUI.Input("UserIdInput", card, PracticeUI.T("User ID"), false, new Vector2(0, 55), new Vector2(620, 70));
            PracticeUI.Input("PinInput", card, PracticeUI.T("PIN"), true, new Vector2(0, -40), new Vector2(620, 70));
            var msg = PracticeUI.Text("Message", card, "", 24, new Color(1f, 0.42f, 0.42f, 1f), FontStyles.Normal);
            PracticeUI.Place(msg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -115), new Vector2(760, 50));
            PracticeUI.Button("LoginBtn", card, PracticeUI.T("LOGIN"), new Vector2(0, -205), new Vector2(420, 72), new Color(0.16f, 0.45f, 0.78f, 1f), () => { });
            return root.gameObject;
        }

        static bool fromScene;

        public static void Show(Action onSuccess)
        {
            if (shown != null) return;
            if (!PracticeAuth.Load()) { ShowError("Cannot start Practice", PracticeAuth.LoadError + "\nAsk the administrator to provide a valid admin.json."); return; }

            // a login canvas that was put into the scene (Mode Select) is used as it is; otherwise the screen is built now
            GameObject existing = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.isRootCanvas && c.name == "PracticeLoginCanvas" && c.transform.Find("Card/LoginBtn") != null) { existing = c.gameObject; break; }
            fromScene = existing != null;
            if (fromScene) { Content.FontSetup.Apply(); existing.SetActive(true); }
            shown = fromScene ? existing : BuildScreen();
            var card = shown.transform.Find("Card");
            var id = card.Find("UserIdInput").GetComponent<TMP_InputField>();
            var pin = card.Find("PinInput").GetComponent<TMP_InputField>();
            var msg = card.Find("Message").GetComponent<TMP_Text>();
            id.text = ""; pin.text = ""; msg.text = "";

            UnityAction login = () =>
            {
                AdminUser user; string m;
                if (PracticeAuth.TryLogin(id.text, pin.text, out user, out m))
                {
                    PracticeRecorder.User = user;
                    PracticeUI.LockPlayer(false);
                    if (fromScene) shown.SetActive(false); else UnityEngine.Object.Destroy(shown);
                    shown = null;
                    if (onSuccess != null) onSuccess();
                }
                else { msg.text = PracticeUI.T(m); pin.text = ""; pin.ActivateInputField(); }
            };
            var btn = card.Find("LoginBtn").GetComponent<Button>();
            btn.onClick.RemoveAllListeners(); btn.onClick.AddListener(login);
            id.onSubmit.RemoveAllListeners(); id.onSubmit.AddListener(_ => pin.ActivateInputField());
            pin.onSubmit.RemoveAllListeners(); pin.onSubmit.AddListener(_ => login());
            PracticeUI.LockPlayer(true);
            id.ActivateInputField();
        }

        /// <summary>Start-up error (missing or broken admin.json): the app stops here.</summary>
        public static void ShowError(string heading, string message)
        {
            if (shown != null) UnityEngine.Object.Destroy(shown);
            var root = PracticeUI.Canvas("PracticeErrorCanvas", 800); shown = root.gameObject;
            RectTransform dim; var card = PracticeUI.Card(root, new Vector2(900, 460), out dim);
            var t = PracticeUI.Text("Title", card, PracticeUI.T(heading), 42, Color.white, FontStyles.Bold);
            PracticeUI.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(800, 70));
            var m = PracticeUI.Text("Message", card, message, 28, PracticeUI.LightColor, FontStyles.Normal);
            PracticeUI.Place(m.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(780, 160));
            PracticeUI.Button("QuitBtn", card, PracticeUI.T("QUIT"), new Vector2(0, -150), new Vector2(300, 70), new Color(0.30f, 0.34f, 0.42f, 1f), PracticeUI.Quit);
            PracticeUI.LockPlayer(true);
        }
    }

    /// <summary>The Practice report: shown once, after the module is completed (never when the session is stopped early).</summary>
    public static class PracticeReportPanel
    {
        static GameObject shown;
        public static bool IsShown { get { return shown != null; } }

        public static string BuildText(PracticeRecord r, string saveError)
        {
            var sb = new StringBuilder();
            var fb = r.feedback;
            sb.AppendLine("<b><color=#58B947>" + PracticeUI.T("User") + ":</color></b> " + r.userName + " (" + r.userId + ")     <b><color=#58B947>" + PracticeUI.T("Module") + ":</color></b> " + r.moduleName);
            sb.AppendLine("<b><color=#58B947>" + PracticeUI.T("Attempt") + ":</color></b> " + r.attempt + "     <b><color=#58B947>" + PracticeUI.T("Duration") + ":</color></b> " + PracticeUI.Clock(r.durationSeconds) + "     <b><color=#58B947>" + PracticeUI.T("Date") + ":</color></b> " + r.date);
            sb.AppendLine();
            sb.AppendLine("<b>" + PracticeUI.T("Steps: attempts and feedback") + "</b>");
            int n = 0;
            foreach (var s in fb.steps.Where(x => x.status != "skipped" && x.status != "not_started"))
            {
                n++;
                string mark = (s.attempts <= 1 && s.mistakes == 0 && s.hintClicks == 0) ? "<color=#58B947>" : "<color=#FFD84A>";
                sb.AppendLine(mark + "<b>" + n + ". " + s.stepName + "</b></color>     " + PracticeUI.T("Attempts") + ": <b>" + s.attempts + "</b>     <color=#8FA3B8>(" + PracticeUI.Clock(s.seconds) + ")</color>");
                sb.AppendLine("      <color=#B8C7D6>" + PracticeUI.T("Feedback") + ": " + (string.IsNullOrEmpty(s.feedback) ? "-" : s.feedback) + "</color>");
            }
            sb.AppendLine();
            if (fb.mistakeList.Count > 0) sb.AppendLine("<b>" + PracticeUI.T("Mistakes made") + "</b>: " + string.Join(", ", fb.mistakeList.ToArray()));
            else sb.AppendLine("<b>" + PracticeUI.T("Mistakes made") + "</b>: " + PracticeUI.T("none"));
            sb.AppendLine("<b>" + PracticeUI.T("Hints used") + "</b>: " + fb.totalHintClicks);
            sb.AppendLine("<b>" + PracticeUI.T("Steps that needed a retry") + "</b>: " + (fb.stepsNeededRetry.Count > 0 ? string.Join(", ", fb.stepsNeededRetry.ToArray()) : PracticeUI.T("none")));
            sb.AppendLine();
            sb.Append(string.IsNullOrEmpty(saveError)
                ? "<color=#8FA3B8>" + PracticeUI.T("Your result was saved (practice.json).") + "</color>"
                : "<color=#FF6B6B>" + PracticeUI.T("Your result could not be saved yet. It will be tried again.") + "</color>");
            return sb.ToString();
        }

        public static void Show(PracticeRecord r, string saveError, Action onClose)
        {
            if (shown != null || r == null) return;
            var root = PracticeUI.Canvas("PracticeReportCanvas", 750); shown = root.gameObject;
            RectTransform dim; var card = PracticeUI.Card(root, new Vector2(1500, 900), out dim);
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);   // the completion screen stays visible behind the report
            var title = PracticeUI.Text("Title", card, PracticeUI.T("PRACTICE REPORT"), 48, Color.white, FontStyles.Bold);
            PracticeUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(1300, 70));
            var body = PracticeUI.Text("Body", card, BuildText(r, saveError), 28, PracticeUI.LightColor, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            body.enableAutoSizing = true; body.fontSizeMin = 16; body.fontSizeMax = 28; body.richText = true;
            PracticeUI.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1340, 640));
            PracticeUI.Button("CloseBtn", card, PracticeUI.T("CONTINUE"), new Vector2(0, -385), new Vector2(380, 76), new Color(0.16f, 0.45f, 0.78f, 1f), () =>
            {
                UnityEngine.Object.Destroy(shown); shown = null;
                if (onClose != null) onClose();
            });
        }
    }
}
