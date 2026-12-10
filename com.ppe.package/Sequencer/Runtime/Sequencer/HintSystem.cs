using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using InteractiveSequenceToolkit.Core;

namespace AluminiumPlant.Practice
{
    /// <summary>
    /// Bulb hint button for the Practice flow (PPE + PotRedressing-Practice).
    /// - Bulb is always visible.
    /// - No step change for glowDelay seconds  -> the bulb glows.
    /// - Still stuck arrowDelay more seconds   -> an arrow points at the bulb.
    /// - Clicking the bulb shows the training text of the current step as the hint.
    /// Creates itself (and its whole UI) in code, so no scene setup is needed.
    /// </summary>
    public class HintSystem : MonoBehaviour
    {
        public float glowDelay = 10f;
        public float arrowDelay = 5f;

        static readonly Color Gold = new Color(1f, 0.85f, 0.25f, 1f);

        static readonly Color CardBg = new Color(0.04f, 0.07f, 0.12f, 0.96f);
        static readonly Color Accent = new Color(0.35f, 0.78f, 0.30f, 1f);

        RectTransform bulbRt, arrowRt, glowRt, panelRt;
        Image bulbBg, glowImg;
        bool bgIsImage;
        // with an image the picture keeps its own colours (white tint); the drawn fallback is tinted dark blue
        Color BaseCol { get { return bgIsImage ? Color.white : new Color(0.06f, 0.16f, 0.34f, 0.95f); } }
        TMP_Text hintTitle, hintBody, hintHead;
        CanvasGroup panelGroup;
        global::PotRedressing.PotRedressingCompletionQuiz quiz;
        RectTransform toolsCard;
        CanvasGroup toolsGroup;
        Vector2 bulbAnchor = new Vector2(1, 0), bulbPos = new Vector2(-110, 110);
        float panelH = 240f, openT, autoCloseAt;
        bool voiceStarted;
        int lastStamp = -1, lastProgress, lastWrong;
        bool wrongGlow;
        float stepStartTime;
        bool panelOpen;

        const float BulbSize = 96f, EdgeGap = 24f, PanelW = 470f;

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
            if (!PracticeSession.ActiveHere) return;
            if (FindFirstObjectByType<HintSystem>() != null) return;
            new GameObject("HintSystem").AddComponent<HintSystem>();
        }

        void Awake()
        {
            PracticeSession.ResetStep();
            lastStamp = -1;
            lastProgress = PracticeSession.ProgressStamp;
            lastWrong = PracticeSession.WrongStamp;
            stepStartTime = Time.unscaledTime;
            Content.FontSetup.Apply();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
            SetupLayout();
            BuildUi();
        }

        /// <summary>Pot practice scene: hide the left step panel, move the collected-tools card to the left,
        /// and put the bulb where the tools card used to be.</summary>
        void SetupLayout()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                var left = c.transform.Find("Screen2_ConstantHUD/HUD_CornerCard");
                var tools = c.transform.Find("Screen3_Tools/HUD_CornerCard") as RectTransform;
                if (left != null)
                {
                    CanvasGroup g;
                    if (!left.TryGetComponent(out g)) g = left.gameObject.AddComponent<CanvasGroup>();
                    g.alpha = 0f; g.interactable = false; g.blocksRaycasts = false;
                }
                if (tools != null)
                {
                    toolsCard = tools;
                    if (!tools.TryGetComponent(out toolsGroup)) toolsGroup = tools.gameObject.AddComponent<CanvasGroup>();
                    toolsGroup.blocksRaycasts = true; toolsGroup.interactable = true;   // the tool cards are buttons
                    var old = tools.anchoredPosition;
                    ApplyToolsLeft();
                    bulbAnchor = new Vector2(1, 0.5f);
                    bulbPos = new Vector2(-(EdgeGap + BulbSize * 0.5f), old.y);
                }
            }
            if (toolsCard == null)
            {
                // PPE practice scene: same bulb spot (right edge, middle) so both Practice scenes look alike
                bulbAnchor = new Vector2(1, 0.5f);
                bulbPos = new Vector2(-(EdgeGap + BulbSize * 0.5f), 65f);
            }
        }

        void ApplyToolsLeft()
        {
            if (toolsCard == null) return;
            float y = toolsCard.anchoredPosition.y;
            toolsCard.anchorMin = toolsCard.anchorMax = new Vector2(0, 0.5f);
            toolsCard.pivot = new Vector2(0, 0.5f);
            toolsCard.anchoredPosition = new Vector2(EdgeGap, y);
        }

        // ------------------------------------------------------------------ UI
        void BuildUi()
        {
            var canvasGo = new GameObject("HintCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            var circle = MakeCircle(128, false);
            var soft = MakeCircle(128, true);
            var rounded = MakeRounded();

            // glow (behind bulb)
            glowRt = NewRect("Glow", root, bulbAnchor, bulbPos, new Vector2(BulbSize * 1.4f, BulbSize * 1.4f));
            glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = soft; glowImg.color = new Color(Gold.r, Gold.g, Gold.b, 0f); glowImg.raycastTarget = false;

            // bulb button
            bulbRt = NewRect("HintButton", root, bulbAnchor, bulbPos, new Vector2(BulbSize, BulbSize));
            bulbBg = bulbRt.gameObject.AddComponent<Image>();
            // Round background is an image too: Assets/Resources/Hint/bulb_bg.png (replace the file to change it).
            var bgSprite = Resources.Load<Sprite>("Hint/bulb_bg");
            bgIsImage = bgSprite != null;
            bulbBg.sprite = bgIsImage ? bgSprite : circle; bulbBg.color = BaseCol;
            var btn = bulbRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bulbBg;
            var cols = btn.colors; cols.highlightedColor = new Color(1.3f, 1.3f, 1.3f); cols.pressedColor = new Color(0.8f, 0.8f, 0.8f); btn.colors = cols;
            btn.onClick.AddListener(OnBulbClicked);
            var icon = NewRect("Icon", bulbRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68, 68));
            var raw = icon.gameObject.AddComponent<RawImage>();
            // The bulb is an image: Assets/Resources/Hint/bulb.png (replace the file to change it). Drawn in code only if missing.
            var bulbTex = Resources.Load<Texture2D>("Hint/bulb");
            raw.texture = bulbTex != null ? bulbTex : MakeBulb(); raw.raycastTarget = false;

            // arrow (points right at the bulb)
            arrowRt = NewRect("Arrow", root, bulbAnchor, ArrowPos(0f), new Vector2(110, 72));
            var arrowRaw = arrowRt.gameObject.AddComponent<RawImage>();
            arrowRaw.texture = MakeArrow(); arrowRaw.raycastTarget = false;
            arrowRt.gameObject.SetActive(false);

            // hint panel: flat dark card with a green top accent, like the other HUD cards, attached to the bulb
            panelRt = NewRect("HintPanel", root, bulbAnchor, PanelPos(0f), new Vector2(PanelW, panelH));
            panelRt.pivot = new Vector2(1, 0.5f);
            var pimg = panelRt.gameObject.AddComponent<Image>();
            pimg.color = CardBg;
            panelGroup = panelRt.gameObject.AddComponent<CanvasGroup>();
            panelGroup.interactable = false; panelGroup.blocksRaycasts = false;
            var bar = NewRect("TopAccent", panelRt, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Anchor(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -4), Vector2.zero);
            var barImg = bar.gameObject.AddComponent<Image>(); barImg.color = Accent; barImg.raycastTarget = false;
            var head = NewText("Head", panelRt, Content.Loc.T("HINT"), 14, Accent, FontStyles.Bold);
            hintHead = head;
            Anchor(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, -14), new Vector2(-16, -36));
            head.alignment = TextAlignmentOptions.Left;
            hintTitle = NewText("StepTitle", panelRt, "", 20, Color.white, FontStyles.Bold);
            Anchor(hintTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, -38), new Vector2(-16, -68));
            hintTitle.alignment = TextAlignmentOptions.Left;
            hintBody = NewText("StepBody", panelRt, "", 17, new Color(0.88f, 0.94f, 1f), FontStyles.Normal);
            Anchor(hintBody.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, 14), new Vector2(-16, -74));
            hintBody.alignment = TextAlignmentOptions.TopLeft;

            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0f;
            ApplyPanelAnim();
        }

        AudioSource voice;

        Vector2 PanelPos(float slide)
        {
            return new Vector2(bulbPos.x - BulbSize * 0.5f - 16f + slide, bulbPos.y);
        }

        Vector2 ArrowPos(float bob)
        {
            return new Vector2(bulbPos.x - BulbSize * 0.5f - 70f + bob, bulbPos.y);
        }

        /// <summary>Opening/closing animation: the card fades and slides out of the bulb.</summary>
        void ApplyPanelAnim()
        {
            float e = openT * openT * (3f - 2f * openT);
            panelGroup.alpha = e;
            panelRt.anchoredPosition = PanelPos((1f - e) * 50f);
            panelRt.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
            bool vis = openT > 0.001f;
            if (panelRt.gameObject.activeSelf != vis) panelRt.gameObject.SetActive(vis);
        }

        /// <summary>Plays the training narration of the current step (Practice never auto-plays it).</summary>
        void PlayHintVoice()
        {
            voiceStarted = false;
            var clip = PracticeSession.StepVoice;
            if (voice == null || clip == null) return;
            voice.Stop();
            voice.clip = clip;
            voice.Play();
        }

        // ------------------------------------------------------------------ behaviour
        void Update()
        {
            if (toolsCard != null && toolsCard.anchorMin.x > 0.01f) ApplyToolsLeft();

            // Collected Tools panel appears only once the first correct tool has been collected
            if (toolsCard != null && toolsGroup != null)
            {
                bool any = false;
                var cont = toolsCard.Find("CardsContainer");
                if (cont != null) foreach (Transform c in cont) if (c.gameObject.activeSelf) { any = true; break; }
                toolsGroup.alpha = any ? 1f : 0f;
                toolsGroup.blocksRaycasts = any;     // hidden panel must not swallow clicks; visible one must accept them
                toolsGroup.interactable = any;
            }

            // The bulb exists only while a step is running (hidden on language / welcome screens)
            if (quiz == null) quiz = FindFirstObjectByType<global::PotRedressing.PotRedressingCompletionQuiz>();
            bool panelsOpen = quiz != null && ((quiz.completionPanel != null && quiz.completionPanel.activeInHierarchy) ||
                                               (quiz.quizPanel != null && quiz.quizPanel.activeInHierarchy));
            bool quizOpen = Content.TrainingComplete.IsShown || panelsOpen;

            // End of the module: show the "completed" panel while its narration plays, then the checklist takes over
            if (PracticeSession.AtCompletion && !quizOpen && PracticeSession.StepStamp > 0)
            {
                if (!Content.TrainingComplete.InfoShown) Content.TrainingComplete.ShowInfo(PracticeSession.StepTitle, PracticeSession.StepDescription);
            }
            else if (Content.TrainingComplete.InfoShown) Content.TrainingComplete.HideInfo();

            // any progress (a pick, a completed task) ends the hint at once and restarts the idle timers
            if (PracticeSession.ProgressStamp != lastProgress)
            {
                lastProgress = PracticeSession.ProgressStamp;
                stepStartTime = Time.unscaledTime;
                wrongGlow = false;
                if (panelOpen) ClosePanel();
            }
            // a wrong pick (tool / PPE): the hint button glows until it is clicked or the learner does the right thing
            if (PracticeSession.WrongStamp != lastWrong) { lastWrong = PracticeSession.WrongStamp; wrongGlow = true; }
            bool stepsOn = PracticeSession.StepStamp > 0 && !PracticeSession.AtCompletion && !quizOpen;   // off on welcome screens and during checklist / quiz
            if (bulbRt.gameObject.activeSelf != stepsOn)
            {
                if (!stepsOn && panelOpen) ClosePanel();
                bulbRt.gameObject.SetActive(stepsOn);
                glowRt.gameObject.SetActive(stepsOn);
            }

            if (PracticeSession.StepStamp != lastStamp)
            {
                lastStamp = PracticeSession.StepStamp;
                RestartTimers();
            }

            if (panelOpen)
            {
                RefreshPanel();   // keeps the PPE checklist ticks live
                CheckAutoClose();
            }
            float target = panelOpen ? 1f : 0f;
            if (!Mathf.Approximately(openT, target))
            {
                openT = Mathf.MoveTowards(openT, target, Time.unscaledDeltaTime / 0.28f);
                ApplyPanelAnim();
            }

            float elapsed = Time.unscaledTime - stepStartTime;
            bool started = stepsOn;   // glow / arrow only while the bulb itself is available
            // 10 s idle -> glow; +5 s -> arrow. Both stay off until then (a click before that shows neither).
            // While the hint is open the bulb glows with the audio, and goes back to normal when the panel closes.
            bool glow = panelOpen || (started && (wrongGlow || elapsed >= glowDelay));
            bool arrow = started && !panelOpen && elapsed >= glowDelay + arrowDelay;

            float t = Time.unscaledTime;
            if (glow)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(t * 5f);
                glowRt.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.7f, p);
                glowImg.color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Lerp(0.85f, 0.15f, p));
                bulbBg.color = Color.Lerp(BaseCol, bgIsImage ? new Color(1f, 0.88f, 0.55f, 1f) : new Color(0.35f, 0.28f, 0.05f, 1f), p);
            }
            else
            {
                glowImg.color = new Color(Gold.r, Gold.g, Gold.b, 0f);
                bulbBg.color = BaseCol;
            }

            if (arrowRt.gameObject.activeSelf != arrow) arrowRt.gameObject.SetActive(arrow);
            if (arrow) arrowRt.anchoredPosition = ArrowPos(Mathf.Sin(t * 6f) * -18f);
        }

        void RestartTimers()
        {
            stepStartTime = Time.unscaledTime;   // (a wrong pick also re-writes the step text: its glow must survive that)
            if (panelOpen) ClosePanel();   // the learner moved on: close the hint together with its audio
        }

        void OnBulbClicked()
        {
            if (panelOpen) { ClosePanel(); return; }
            PracticeRecorder.HintClick();   // counted per step in the Practice record
            var hh = SequenceHandler.instance;
            if (hh == null || hh.hintHighlight) global::PotRedressing.SequencerInteractable.PulseHint(3, 0.5f);   // the object(s) of the step pulse 3 x 0.5 s, then off (not in PPE)
            if (hh == null || hh.hintHighlight) AluminiumPlant.PotRedressing.ToolInUseIndicator.PulseCards(3, 0.5f);   // the collected tools (cards) pulse too
            panelOpen = true;
            RefreshPanel();
            PlayHintVoice();   // the hint is also spoken, using the training narration (no object is highlighted)
            wrongGlow = false;
            var clip = PracticeSession.StepVoice;
            int chars = (hintBody.text != null ? hintBody.text.Length : 0);
            autoCloseAt = Time.unscaledTime + (clip != null ? clip.length + 1.5f : Mathf.Max(6f, chars / 12f));
        }

        /// <summary>Closes the hint when its audio has finished, or when the learner acts before that.</summary>
        void CheckAutoClose()
        {
            var clip = PracticeSession.StepVoice;
            if (clip != null && voice != null && voice.clip == clip)
            {
                if (voice.isPlaying) voiceStarted = true;
                else if (voiceStarted) { ClosePanel(); return; }
            }
            if (Time.unscaledTime >= autoCloseAt) { ClosePanel(); return; }

            // a click anywhere outside the UI (picking an object) closes the hint and stops the audio
            bool pressed;
#if ENABLE_INPUT_SYSTEM
            pressed = UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
#else
            pressed = Input.GetMouseButtonDown(0);
#endif
            if (pressed && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) ClosePanel();
        }

        // ---- while the hint is spoken, the object it talks about is highlighted
        float nextHighlight;

        void UpdateHighlights()
        {
            nextHighlight = Time.unscaledTime + 0.3f;
            // Pot scene: pulse + arrow on the correct interactable(s) of the current step
            global::PotRedressing.SequencerInteractable.RevealCorrect(1f);

            // PPE scene: highlight every PPE item (and its duplicates) that is not worn yet
            var m = WorkflowSequenceManager.Instance;
            if (m == null || m.sequenceSteps == null || m.sequenceSteps.Count == 0) return;
            foreach (var it in FindObjectsByType<InteractableItem>(FindObjectsSortMode.None))
            {
                bool target = false;
                foreach (var st in m.sequenceSteps)
                    if (st != null && !st.isCompleted && st.IsMatchingItem(it)) { target = true; break; }
                it.SetGuide(target);
            }
        }

        void ClearHighlights()
        {
            global::PotRedressing.SequencerInteractable.ClearReveal();
            foreach (var it in FindObjectsByType<InteractableItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) it.SetGuide(false);
        }

        void ClosePanel()
        {
            if (voice != null) voice.Stop();
            ClearHighlights();
            panelOpen = false;
            stepStartTime = Time.unscaledTime;   // give the learner a fresh window after reading the hint
        }

        void RefreshPanel()
        {
            bool has = PracticeSession.StepStamp > 0;
            string title = has ? PracticeSession.StepTitle : "";
            string body = has ? PracticeSession.StepDescription : Content.Loc.T("Hints appear once the task starts.");
            if (hintHead != null) { string hh = Content.Loc.T("HINT"); if (hintHead.text != hh) hintHead.text = hh; }

            bool toolMode = global::AluminiumPlant.PotRedressing.FreeToolSelection.Active;
            string list = toolMode ? global::AluminiumPlant.PotRedressing.FreeToolSelection.BuildChecklist() : BuildPpeChecklist();
            bool hasList = !string.IsNullOrEmpty(list);
            if (hasList) body += "\n\n<b><color=#59C74D>" + Content.Loc.T(toolMode ? "TOOLS CHECKLIST" : "PPE CHECKLIST") + "</color></b>\n" + list;
            float h = hasList ? 400f : 240f;
            if (!Mathf.Approximately(h, panelH)) { panelH = h; panelRt.sizeDelta = new Vector2(PanelW, panelH); }
            hintBody.fontSize = hasList ? 16f : 17f;

            if (hintTitle.text != title) hintTitle.text = title;
            if (hintBody.text != body) hintBody.text = body;
        }

        /// <summary>PPE scene: one line per PPE item, ticked when worn, empty box when not.</summary>
        static string BuildPpeChecklist()
        {
            // Sequencer pick list (free-order checklist kept by SequenceHelperFunctions)
            var sh = SequenceHelperFunctions.instance;
            if (sh != null && sh.PickListCount > 0)
            {
                var psb = new System.Text.StringBuilder();
                for (int i = 0; i < sh.PickListCount; i++)
                {
                    string pn = Content.Loc.T(sh.PickListItemName(i));
                    psb.AppendLine(sh.PickListItemIsDone(i)
                        ? "<color=#58B947><b>[ √ ]</b></color>  " + pn
                        : "<color=#8FA3B8>[     ]</color>  " + pn);
                }
                return psb.ToString().TrimEnd();
            }
            var m = WorkflowSequenceManager.Instance;
            if (m == null || m.sequenceSteps == null || m.sequenceSteps.Count == 0) return null;
            var sb = new System.Text.StringBuilder();
            foreach (var step in m.sequenceSteps)
            {
                if (step == null || step.requiredItems == null || step.requiredItems.Count == 0) continue;
                var item = step.requiredItems[0];
                if (item == null || item.interactionMode != InteractionMode.EquipOrWear) continue;
                bool worn = step.isCompleted;
                foreach (var it in step.requiredItems) if (it != null && it.IsInteracted) worn = true;
                string name = Content.Loc.T(item.itemName);
                sb.AppendLine(worn
                    ? "<color=#58B947><b>[ √ ]</b></color>  " + name
                    : "<color=#8FA3B8>[     ]</color>  " + name);
            }
            return sb.Length == 0 ? null : sb.ToString().TrimEnd();
        }

        // ------------------------------------------------------------------ helpers
        static RectTransform NewRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static void Anchor(RectTransform r, Vector2 min, Vector2 max, Vector2 pivot, Vector2 offMin, Vector2 offMax)
        {
            r.anchorMin = min; r.anchorMax = max; r.pivot = pivot;
            r.offsetMin = offMin; r.offsetMax = offMax;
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

        static Sprite MakeCircle(int s, bool soft)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float r = s * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float a = soft ? Mathf.Clamp01(1f - d) : Mathf.Clamp01((1f - d) * r);
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeRounded()
        {
            const int s = 64, r = 20;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, s - r), cy = Mathf.Clamp(y + 0.5f, r, s - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        /// <summary>Light-bulb icon: glass globe + neck + screw base.</summary>
        static Texture2D MakeBulb()
        {
            const int s = 128;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color glass = new Color(1f, 0.88f, 0.30f, 1f), metal = new Color(0.82f, 0.86f, 0.92f, 1f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    Color c = Color.clear;
                    // globe
                    float dg = Vector2.Distance(new Vector2(px, py), new Vector2(64, 78)) - 38f;
                    float ag = Mathf.Clamp01(0.5f - dg);
                    // neck (tapering from globe to base)
                    float neckHalf = Mathf.Lerp(14f, 22f, Mathf.InverseLerp(30f, 52f, py));
                    float an = (py >= 30f && py <= 54f) ? Mathf.Clamp01(neckHalf - Mathf.Abs(px - 64f) + 0.5f) : 0f;
                    float a = Mathf.Max(ag, an);
                    if (a > 0f) c = new Color(glass.r, glass.g, glass.b, a);
                    // screw base: three bars
                    for (int i = 0; i < 3; i++)
                    {
                        float y0 = 12f + i * 7f;
                        float w = i == 2 ? 11f : 17f;
                        if (py >= y0 && py <= y0 + 5f && Mathf.Abs(px - 64f) <= w) c = metal;
                    }
                    // filament
                    if (py > 60f && py < 82f && Mathf.Abs(px - 64f) < 3.5f) c = new Color(1f, 1f, 1f, 0.9f);
                    if (py > 74f && py < 84f && Mathf.Abs(Mathf.Abs(px - 64f) - 8f) < 3f) c = new Color(1f, 1f, 1f, 0.9f);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        /// <summary>Right-pointing arrow.</summary>
        static Texture2D MakeArrow()
        {
            const int w = 128, h = 80;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    bool shaft = px >= 4 && px <= 78 && Mathf.Abs(py - 40f) <= 12f;
                    float headHalf = Mathf.Lerp(38f, 0f, Mathf.InverseLerp(70f, 124f, px));
                    bool head = px >= 70 && px <= 124 && Mathf.Abs(py - 40f) <= headHalf;
                    Color c = (shaft || head) ? Gold : Color.clear;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }
    }
}
