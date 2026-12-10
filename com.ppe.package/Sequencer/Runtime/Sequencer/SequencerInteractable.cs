using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace PotRedressing
{
    [RequireComponent(typeof(Collider))]
    public class SequencerInteractable : MonoBehaviour
    {
        [Header("Interaction Settings")]
        public string interactionId = "";
        public string interactionType = "";
        public string interactableName = "Interactable Object";
        public bool isCurrentlyActive = false;
        public bool completeTaskOnInteract = true;
        public float completionDelay = 0.5f;

        [Header("Audio Feedback")]
        public AudioClip interactionSFX;
        public AudioClip wrongInteractionVO;

        [Header("POI Marker")]
        public bool showPoiMarkerWhenActive = true;
        public PointOfInterestMarker poiMarker;

        [Header("Visual Highlight")]
        public Material highlightMaterial;
        public Material wrongMaterial;
        [Tooltip("Show the hover highlight even while this object is not the current step (e.g. every tool in the toolbox looks selectable; a wrong pick still turns red).")]
        public bool highlightWhenInactive = false;
        private Renderer[] targetRenderers;
        private Material[][] originalMaterials;
        private bool isHovered = false;
        private Coroutine wrongHighlightCoroutine;

        [Header("Pulse")]
        [Tooltip("While this is the current step the object pulses in the highlight colour, so the user sees what to pick.")]
        public bool pulseWhenActive = true;
        public float pulseSpeed = 0.7f;
        private Material pulseMaterial;
        private bool pulseApplied;

        /// <summary>Raised when the mouse starts / stops hovering an interactable (used by HoverNameLabel).</summary>
        public static event System.Action<SequencerInteractable, bool> HoverChanged;

        /// <summary>Colour of the hover highlight (also used for the name label).</summary>
        public Color HighlightColor
        {
            get
            {
                if (highlightMaterial == null) return new Color(0.2f, 0.85f, 0.35f, 1f);
                if (highlightMaterial.HasProperty("_BaseColor")) return highlightMaterial.GetColor("_BaseColor");
                if (highlightMaterial.HasProperty("_Color")) return highlightMaterial.GetColor("_Color");
                return new Color(0.2f, 0.85f, 0.35f, 1f);
            }
        }

        [Header("Quick Actions on Interact")]
        public Animator targetAnimator;
        public string animatorTrigger;
        public GameObject objectToUnhighlight;

        [Header("Events")]
        public UnityEvent OnInteracted = new UnityEvent();
        public UnityEvent OnWrongInteracted = new UnityEvent();

        [Header("Completion Options")]
        public bool disableObjectOnComplete = false;
        public GameObject cardToEnableOnComplete;
        public UnityEvent OnInteractionCompleted = new UnityEvent();

        // ---- Practice mode: no guidance (pulse / hover highlight / arrow) unless a wrong item was picked ----
        static readonly System.Collections.Generic.List<SequencerInteractable> All = new System.Collections.Generic.List<SequencerInteractable>();
        /// <summary>Tool objects that are decoys (set by the process manager); never revealed as "correct".</summary>
        public static readonly System.Collections.Generic.HashSet<GameObject> WrongObjects = new System.Collections.Generic.HashSet<GameObject>();
        private float revealUntil;
        private bool lastGuided = true;

        private bool Guided => !AluminiumPlant.Practice.PracticeSession.ActiveHere || Time.time < revealUntil;

        private bool IsWrongItem()
        {
            string id = string.IsNullOrEmpty(interactionId) ? "" : interactionId.ToLower();
            return id.Contains("wrong") || id.Contains("unsafe");
        }

        /// <summary>Practice mode: highlights (pulse + arrow) the correct item(s) for a few seconds after a wrong pick.</summary>
        public static void RevealCorrect(float seconds = 6f)
        {
            if (!AluminiumPlant.Practice.PracticeSession.ActiveHere) return;
            foreach (var i in All)
            {
                if (i == null || !i.isCurrentlyActive || i.IsWrongItem() || WrongObjects.Contains(i.gameObject)) continue;
                i.revealUntil = Time.time + seconds;
                i.UpdateMarkerState();
            }
        }

        // ---- hint click: a short pulse (same highlight as the training pulse), then off
        private float hintPulseStart = -100f, hintPulseUntil = -100f, hintPulsePeriod = 0.5f;

        /// <summary>Hint button clicked: the correct item(s) of the current step pulse <paramref name="pulses"/> times, <paramref name="pulseSeconds"/> each, and the highlight is switched off again.</summary>
        public static void PulseHint(int pulses = 3, float pulseSeconds = 0.5f)
        {
            foreach (var i in All)
            {
                if (i == null || !i.isCurrentlyActive || i.IsWrongItem() || WrongObjects.Contains(i.gameObject)) continue;
                i.hintPulseStart = Time.time; i.hintPulsePeriod = Mathf.Max(0.05f, pulseSeconds);
                i.hintPulseUntil = Time.time + pulses * i.hintPulsePeriod;
            }
        }

        /// <summary>Practice hint finished / learner moved on: stop highlighting the correct item(s).</summary>
        public static void ClearReveal()
        {
            foreach (var i in All)
            {
                if (i == null) continue;
                i.revealUntil = 0f;
                i.UpdateMarkerState();
            }
        }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }

        private void Awake()
        {
            targetRenderers = GetComponentsInChildren<Renderer>(true);
            CacheOriginalMaterials();

            if (poiMarker == null)
            {
                poiMarker = GetComponent<PointOfInterestMarker>();
                if (poiMarker == null && showPoiMarkerWhenActive)
                {
                    poiMarker = gameObject.AddComponent<PointOfInterestMarker>();
                }
            }
        }

        private void Start()
        {
            UpdateMarkerState();
        }

        private void Update()
        {
            bool guided = Guided;
            if (guided != lastGuided) { lastGuided = guided; UpdateMarkerState(); }
            bool hint = Time.time < hintPulseUntil;
            bool want = ((guided && pulseWhenActive) || hint) && isCurrentlyActive && !isHovered && wrongHighlightCoroutine == null
                        && highlightMaterial != null && targetRenderers != null && targetRenderers.Length > 0;
            if (want) { if (!pulseApplied) StartPulse(); UpdatePulse(hint); }
            else if (pulseApplied) StopPulse(true);
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (pulseApplied) StopPulse(true);
            if (isHovered) { isHovered = false; HoverChanged?.Invoke(this, false); }
        }

        private void StartPulse()
        {
            if (pulseMaterial != null) Destroy(pulseMaterial);
            pulseMaterial = new Material(highlightMaterial);
            pulseMaterial.EnableKeyword("_EMISSION");
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] == null) continue;
                var mats = new Material[targetRenderers[i].sharedMaterials.Length];
                for (int j = 0; j < mats.Length; j++) mats[j] = pulseMaterial;
                targetRenderers[i].sharedMaterials = mats;
            }
            pulseApplied = true;
        }

        private void UpdatePulse(bool hint = false)
        {
            if (pulseMaterial == null) return;
            float s = hint
                ? 0.5f - 0.5f * Mathf.Cos((Time.time - hintPulseStart) / hintPulsePeriod * Mathf.PI * 2f)   // one dim -> bright -> dim pulse per period
                : 0.5f - 0.5f * Mathf.Cos(Time.time * pulseSpeed * Mathf.PI * 2f);      // 0..1, smooth fade in / fade out
            Color c = HighlightColor;
            Color col = new Color(c.r, c.g, c.b, Mathf.Lerp(0.30f, 0.65f, s));
            if (pulseMaterial.HasProperty("_BaseColor")) pulseMaterial.SetColor("_BaseColor", col);
            if (pulseMaterial.HasProperty("_Color")) pulseMaterial.SetColor("_Color", col);
            if (pulseMaterial.HasProperty("_EmissionColor"))
            {
                Color e = highlightMaterial.HasProperty("_EmissionColor") ? highlightMaterial.GetColor("_EmissionColor") : c * 0.5f;
                pulseMaterial.SetColor("_EmissionColor", e * Mathf.Lerp(0.15f, 0.9f, s));
            }
        }

        private void StopPulse(bool restore)
        {
            if (restore) RestoreOriginalMaterials();
            pulseApplied = false;
            if (pulseMaterial != null) { Destroy(pulseMaterial); pulseMaterial = null; }
        }

        private void CacheOriginalMaterials()
        {
            if (targetRenderers == null || targetRenderers.Length == 0) return;
            originalMaterials = new Material[targetRenderers.Length][];
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] != null)
                {
                    originalMaterials[i] = targetRenderers[i].sharedMaterials;
                }
            }
        }

        public void SetActiveInteractable(bool active)
        {
            isCurrentlyActive = active;
            UpdateMarkerState();
            if (!active && isHovered)
            {
                SetHovered(false);
            }
        }

        private void UpdateMarkerState()
        {
            if (poiMarker != null)
            {
                bool show = isCurrentlyActive && showPoiMarkerWhenActive && Guided;
                poiMarker.enabled = show;
                poiMarker.SetVisible(show);
            }
        }

        public void SetHovered(bool hovered)
        {
            if (isHovered == hovered) return;
            isHovered = hovered;
            if (hovered) pulseApplied = false;      // the steady hover highlight takes over from the pulse
            HoverChanged?.Invoke(this, hovered);

            if (highlightMaterial == null || targetRenderers == null) return;

            if (hovered && ((isCurrentlyActive && Guided) || highlightWhenInactive))
            {
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    if (targetRenderers[i] != null)
                    {
                        Material[] ghostMats = new Material[targetRenderers[i].materials.Length];
                        for (int j = 0; j < ghostMats.Length; j++)
                        {
                            ghostMats[j] = highlightMaterial;
                        }
                        targetRenderers[i].materials = ghostMats;
                    }
                }
            }
            else
            {
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    if (targetRenderers[i] != null && originalMaterials != null && i < originalMaterials.Length && originalMaterials[i] != null)
                    {
                        targetRenderers[i].materials = originalMaterials[i];
                    }
                }
            }
        }

        /// <summary>Name of the wrong object that was just clicked (its GameObject name), used by the wrong-pick warning and the Practice record. Null for a correct item picked at the wrong time.</summary>
        public static string WrongPickName;

        public void Interact()
        {
            if (!isCurrentlyActive)
            {
                WrongPickName = IsWrongItem() ? gameObject.name : null;
                if (wrongInteractionVO != null && SequenceHelperFunctions.instance != null)
                {
                    SequenceHelperFunctions.instance.PlayWrongFeedback(wrongInteractionVO);
                }
                ShowWrongHighlight(1.5f);
                AluminiumPlant.Practice.PracticeSession.OnWrongPick(WrongPickName ?? interactableName);   // Practice: the hint button glows, no object is highlighted
                OnWrongInteracted?.Invoke();
                return;
            }

            // a correct pick ends any wrong-pick voice immediately and counts as progress for the hint
            if (SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.StopWrongFeedback();
            AluminiumPlant.Practice.PracticeSession.OnProgress();

            // Practice: while the previous interaction is still finishing (e.g. the first hood opening), the next click
            // is ignored. Otherwise it completes the task twice and the sequence skips ahead / gets stuck.
            if (AluminiumPlant.Practice.PracticeSession.ActiveHere && Time.time < busyUntil)
            {
                // the click is remembered and performed as soon as the previous interaction is finished
                if (!queuedClick) StartCoroutine(InteractWhenFree());
                return;
            }

            // Practice: a wrong / unsafe item that is selectable -> flag it red; the hint button glows.
            if (IsWrongItem() && AluminiumPlant.Practice.PracticeSession.ActiveHere)
            {
                ShowWrongHighlight(1.5f);
                AluminiumPlant.Practice.PracticeSession.OnWrongPick(interactableName);
            }

            AluminiumPlant.PotRedressing.FreeToolSelection.NotifyPicked(this);   // Practice tool list (no effect elsewhere)

            if (interactionSFX != null && SequenceHelperFunctions.instance != null)
            {
                SequenceHelperFunctions.instance.PlaySFX(interactionSFX);
            }

            if (targetAnimator != null)
            {
                targetAnimator.enabled = true;
                if (!string.IsNullOrEmpty(animatorTrigger))
                {
                    bool hasTrigger = false;
                    if (targetAnimator.parameters != null)
                    {
                        foreach (var param in targetAnimator.parameters)
                        {
                            if (param.name == animatorTrigger && param.type == AnimatorControllerParameterType.Trigger)
                            {
                                hasTrigger = true;
                                break;
                            }
                        }
                    }
                    if (hasTrigger)
                        targetAnimator.SetTrigger(animatorTrigger);
                    else
                        targetAnimator.Play(animatorTrigger, 0, 0f);
                }
                else
                {
                    targetAnimator.Play(0, -1, 0f);
                }
            }

            if (objectToUnhighlight != null && SequenceHelperFunctions.instance != null)
            {
                SequenceHelperFunctions.instance.UnhighlightObject(objectToUnhighlight);
            }

            if (AluminiumPlant.PotRedressing.AluminiumScraperDustController.Instance != null && 
                (!string.IsNullOrEmpty(interactionId) && (interactionId.ToLower().Contains("scraper") || interactionId.ToLower().Contains("scrapper")) || 
                 !string.IsNullOrEmpty(interactableName) && interactableName.ToLower().Contains("scraper")))
            {
                AluminiumPlant.PotRedressing.AluminiumScraperDustController.Instance.PlayFullScrapeSequence(transform.position, -transform.forward, 0.15f, targetAnimator);
            }

            OnInteracted?.Invoke();

            if (AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance != null)
            {
                AluminiumPlant.PotRedressing.PotRedressingProcessManager.Instance.OnInteractableTriggered(this);
            }

            SetActiveInteractable(false);

            if (completeTaskOnInteract)
            {
                if (completionDelay > 0f)
                {
                    StartCoroutine(DelayedTaskComplete());
                }
                else
                {
                    ExecuteCompletionActions();
                    if (SequenceHandler.instance != null)
                        SequenceHandler.instance.TaskCompleted();
                }
            }
        }

        public void ExecuteCompletionActions()
        {
            if (disableObjectOnComplete)
            {
                gameObject.SetActive(false);
            }

            if (cardToEnableOnComplete != null)
            {
                cardToEnableOnComplete.SetActive(true);
            }

            OnInteractionCompleted?.Invoke();
        }

        public void ShowWrongHighlight(float duration = 1.5f)
        {
            if (SequenceHandler.instance != null && !SequenceHandler.instance.wrongItemRedFlash) return;   // the wrong object stays visible
            if (wrongHighlightCoroutine != null) StopCoroutine(wrongHighlightCoroutine);
            wrongHighlightCoroutine = StartCoroutine(WrongHighlightRoutine(duration));
        }

        private IEnumerator WrongHighlightRoutine(float duration)
        {
            Material matToUse = wrongMaterial;
            if (matToUse == null)
            {
                matToUse = Resources.Load<Material>("Red_Transparent_Material");
#if UNITY_EDITOR
                if (matToUse == null)
                    matToUse = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Pot/Materials/Red_Transparent_Material.mat");
#endif
            }

            if (matToUse != null && targetRenderers != null)
            {
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    if (targetRenderers[i] != null)
                    {
                        Material[] redMats = new Material[targetRenderers[i].materials.Length];
                        for (int j = 0; j < redMats.Length; j++)
                        {
                            redMats[j] = matToUse;
                        }
                        targetRenderers[i].materials = redMats;
                    }
                }
            }

            yield return new WaitForSeconds(duration);

            RestoreOriginalMaterials();
            wrongHighlightCoroutine = null;
        }

        public void RestoreOriginalMaterials()
        {
            if (targetRenderers == null || originalMaterials == null) return;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] != null && i < originalMaterials.Length && originalMaterials[i] != null)
                {
                    targetRenderers[i].materials = originalMaterials[i];
                }
            }
        }

        /// <summary>
        /// The completion delays were tuned to the training narration. Practice has no narration, so the learner
        /// would stand there waiting (e.g. after the first hood opens, the next hood / tool is not selectable for ~6 s).
        /// In Practice the next task starts as soon as this object's animation has finished.
        /// </summary>
        private float EffectiveDelay()
        {
            if (!AluminiumPlant.Practice.PracticeSession.ActiveHere) return completionDelay;
            float anim = 0f;
            if (targetAnimator != null && targetAnimator.runtimeAnimatorController != null)
                foreach (var c in targetAnimator.runtimeAnimatorController.animationClips) anim = Mathf.Max(anim, c.length);
            return Mathf.Min(completionDelay, Mathf.Max(anim + 0.4f, 1.5f));
        }

        private static float busyUntil;
        private bool queuedClick;

        private IEnumerator InteractWhenFree()
        {
            queuedClick = true;
            while (Time.time < busyUntil) yield return null;
            queuedClick = false;
            if (isCurrentlyActive) Interact();
        }

        private IEnumerator DelayedTaskComplete()
        {
            float wait = EffectiveDelay();
            busyUntil = Time.time + wait + 0.1f;
            yield return new WaitForSeconds(wait);
            ExecuteCompletionActions();
            if (SequenceHandler.instance != null)
                SequenceHandler.instance.TaskCompleted();
        }
    }
}
