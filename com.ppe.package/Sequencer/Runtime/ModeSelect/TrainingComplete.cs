using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AluminiumPlant.Content
{
    /// <summary>
    /// End of the Training flow: a simple completion card (no checklist, no quiz - the quiz belongs to Practice).
    /// Built in code, so no scene setup is needed. "Back to Mode Select" returns to the start panel.
    /// </summary>
    public static class TrainingComplete
    {
        const string ModeScene = "ModeSelect";
        static GameObject shown;

        /// <summary>True while a completion card is on screen.</summary>
        public static bool IsShown { get { return shown != null; } }

        public static void Show()
        {
            HideInfo();   // the completed card gives way to the mode selection card (Back to Mode Select / Exit)
            Build("POT REDRESSING TRAINING COMPLETED", "Would you like to go back to Mode Select?", true);
        }

        /// <summary>End of Practice: asks whether to go back to the mode selection (or exit).</summary>
        public static void ShowPracticeEnd()
        {
            Build("PRACTICE COMPLETED", "Would you like to go back to Mode Select?", true);
        }

        static GameObject infoGo;
        public static bool InfoShown { get { return infoGo != null; } }

        /// <summary>Message-only card (no buttons), e.g. the "Pot Redressing Completed" text while its narration plays.</summary>
        public static void ShowInfo(string title, string message) { Build(title, message, false, true); }
        public static void HideInfo() { if (infoGo != null) Object.Destroy(infoGo); infoGo = null; }

        static void Build(string titleEn, string messageEn, bool withExit, bool infoOnly = false)
        {
            if (infoOnly ? infoGo != null : shown != null) return;
            FontSetup.Apply();

            var canvasGo = new GameObject(infoOnly ? "CompletionInfoCanvas" : "TrainingCompleteCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (infoOnly) infoGo = canvasGo; else shown = canvasGo;
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            if (!infoOnly) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

            // dim backdrop (also blocks clicks to the 3D scene)
            var dim = Rect("Dim", root);
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            // card, same look as the other HUD cards
            var card = Rect("Card", root);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(920, 440);
            card.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.07f, 0.12f, 1f);
            var bar = Rect("TopAccent", card);
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1); bar.pivot = new Vector2(0.5f, 1);
            bar.sizeDelta = new Vector2(0, 6);
            bar.gameObject.AddComponent<Image>().color = new Color(0.35f, 0.78f, 0.30f, 1f);

            var brand = Text("Brand", card, Loc.T("VEDANTA ALUMINIUM"), 22, new Color(0.35f, 0.78f, 0.30f, 1f), FontStyles.Bold);
            Place(brand, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(800, 36));
            var title = Text("Title", card, Loc.T(titleEn), 44, Color.white, FontStyles.Bold);
            Place(title, new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(840, 120));
            var msg = Text("Message", card, Loc.T(messageEn), 28, new Color(0.88f, 0.94f, 1f), FontStyles.Normal);
            Place(msg, new Vector2(0.5f, 0.5f), new Vector2(0, infoOnly ? -55 : -35), new Vector2(800, infoOnly ? 200 : 80));
            if (infoOnly) { title.fontSize = 40; msg.fontSize = 26; return; }

            var btnRt = Rect("BackBtn", card);
            btnRt.anchorMin = btnRt.anchorMax = new Vector2(0.5f, 0f);
            btnRt.anchoredPosition = new Vector2(withExit ? -170 : 0, 80); btnRt.sizeDelta = new Vector2(withExit ? 460 : 420, 70);
            var bimg = btnRt.gameObject.AddComponent<Image>(); bimg.color = new Color(0.16f, 0.45f, 0.78f, 1f);
            var btn = btnRt.gameObject.AddComponent<Button>(); btn.targetGraphic = bimg;
            btn.onClick.AddListener(() => SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(ModeScene) ? ModeScene : SceneManager.GetActiveScene().name));
            var bl = Text("Label", btnRt, Loc.T("BACK TO MODE SELECT"), 28, Color.white, FontStyles.Bold);
            Stretch(bl.rectTransform);

            if (withExit)
            {
                var exRt = Rect("ExitBtn", card);
                exRt.anchorMin = exRt.anchorMax = new Vector2(0.5f, 0f);
                exRt.anchoredPosition = new Vector2(300, 80); exRt.sizeDelta = new Vector2(240, 70);
                var eimg = exRt.gameObject.AddComponent<Image>(); eimg.color = new Color(0.30f, 0.34f, 0.42f, 1f);
                var ebtn = exRt.gameObject.AddComponent<Button>(); ebtn.targetGraphic = eimg;
                ebtn.onClick.AddListener(() =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });
                var el = Text("Label", exRt, Loc.T("EXIT"), 28, Color.white, FontStyles.Bold);
                Stretch(el.rectTransform);
            }
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        static void Place(TMP_Text t, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = t.rectTransform;
            r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos; r.sizeDelta = size;
        }

        static TMP_Text Text(string name, Transform parent, string text, float size, Color c, FontStyles style)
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
    }
}
