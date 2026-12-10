using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace InteractiveSequenceToolkit.Core
{
    public enum InteractionMode
    {
        EquipOrWear,      // Enable equipped avatar model & disable world pickup
        PickupAndHold,    // Drag / Hold with cursor or VR controller
        ToggleState,      // Click to toggle on/off (switches, buttons)
        InspectOnly       // Look / Inspect
    }

    [SelectionBase]
    [RequireComponent(typeof(Collider))]
    public class InteractableItem : MonoBehaviour
    {
        [Header("Item Identification")]
        [Tooltip("Unique ID or name for this interactable item.")]
        public string itemId = "item_1";

        [Tooltip("Display name shown in UI or logs.")]
        public string itemName = "Interactable Item";

        [Header("Interaction Mode")]
        public InteractionMode interactionMode = InteractionMode.EquipOrWear;

        [Header("Equip Settings (If Mode = EquipOrWear)")]
        [Tooltip("GameObject on the avatar/character to enable when equipped.")]
        public GameObject equippedObjectToEnable;

        [Tooltip("Hide this world object when equipped.")]
        public bool hideWorldObjectOnEquip = true;

        [Header("Hover Feedback")]
        [Tooltip("Material to highlight this item on hover (optional).")]
        public Material highlightMaterial;

        [Header("Wrong Selection Feedback")]
        public Material wrongHighlightMaterial;
        public AudioClip wrongSound;
        public AudioClip wrongVoiceover;

        [Header("Audio & SFX")]
        public AudioClip hoverSound;
        public AudioClip interactionSound;

        [Header("Events")]
        public UnityEvent onHoverStart;
        public UnityEvent onHoverEnd;
        public UnityEvent onInteracted;
        public UnityEvent onEquipped;
        public UnityEvent onReset;
        public UnityEvent onWrongInteracted;

        [Header("State")]
        [SerializeField] private bool isInteracted = false;
        public bool IsInteracted => isInteracted;

        [SerializeField] private Vector3 initialPosition;
        [SerializeField] private Quaternion initialRotation;
        [SerializeField] private Transform initialParent;
        [SerializeField] private Vector3 initialLocalScale = Vector3.one;
        [SerializeField] private bool hasCapturedInitialState = false;

        // Cached permanent original shared materials (Renderer -> Material[])
        private Dictionary<Renderer, Material[]> baseSharedMaterials = new Dictionary<Renderer, Material[]>();
        private bool isHovered = false;
        private bool isFlashingWrong = false;
        private Coroutine flashCoroutine;

        private static Material fallbackRedMat;
        private static Material fallbackHoverMat;

        private bool materialsCached = false;

        void Awake()
        {
            if (!hasCapturedInitialState || initialPosition == Vector3.zero)
            {
                CaptureInitialState(true);
            }
        }

        void Start()
        {
            if (!materialsCached)
            {
                CacheBaseMaterials();
            }
        }

        public void CaptureInitialState(bool force = false)
        {
            if (force || !hasCapturedInitialState || initialPosition == Vector3.zero)
            {
                initialPosition = transform.position;
                initialRotation = transform.rotation;
                initialParent = transform.parent;
                initialLocalScale = transform.localScale;
                hasCapturedInitialState = true;
            }

            if (!materialsCached)
            {
                CacheBaseMaterials();
            }

            if (equippedObjectToEnable != null)
            {
                equippedObjectToEnable.SetActive(false);
            }
        }

        private void CacheBaseMaterials()
        {
            baseSharedMaterials.Clear();
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r != null && r.sharedMaterials != null && r.sharedMaterials.Length > 0)
                {
                    baseSharedMaterials[r] = (Material[])r.sharedMaterials.Clone();
                }
            }
            materialsCached = true;
        }

        private bool guideOn;

        /// <summary>Practice hint: keeps this item highlighted (steady) while the hint is being spoken.</summary>
        public void SetGuide(bool on)
        {
            if (isInteracted || !gameObject.activeInHierarchy) on = false;
            if (guideOn == on) return;
            guideOn = on;
            if (isFlashingWrong) return;
            if (on) ApplyHighlight(highlightMaterial != null ? highlightMaterial : GetOrCreateFallbackHoverMaterial());
            else if (isHovered) ApplyHighlight(highlightMaterial != null ? highlightMaterial : GetOrCreateFallbackHoverMaterial());
            else RestoreBaseMaterials();
        }

        public void SetHover(bool hover)
        {
            if (isInteracted) return;
            if (isHovered == hover) return;
            isHovered = hover;

            if (isHovered)
            {
                if (!isFlashingWrong)
                {
                    ApplyHighlight(highlightMaterial != null ? highlightMaterial : GetOrCreateFallbackHoverMaterial());
                }

                if (hoverSound != null)
                    AudioSource.PlayClipAtPoint(hoverSound, transform.position);

                onHoverStart?.Invoke();
            }
            else
            {
                if (!isFlashingWrong)
                {
                    if (guideOn) ApplyHighlight(highlightMaterial != null ? highlightMaterial : GetOrCreateFallbackHoverMaterial());
                    else RestoreBaseMaterials();
                }

                onHoverEnd?.Invoke();
            }
        }

        private static AudioClip lastWrongClip;

        public void Interact()
        {
            if (isInteracted) return;

            // a correct pick cuts off the wrong-item voice at once and counts as progress for the Practice hint
            var nm = WorkflowSequenceManager.Instance;
            if (nm != null && nm.narrationAudioSource != null && lastWrongClip != null && nm.narrationAudioSource.clip == lastWrongClip && nm.narrationAudioSource.isPlaying)
                nm.narrationAudioSource.Stop();
            lastWrongClip = null;
            AluminiumPlant.Practice.PracticeSession.OnProgress();

            SetHover(false);

            if (interactionSound != null)
            {
                AudioSource.PlayClipAtPoint(interactionSound, transform.position);
            }

            switch (interactionMode)
            {
                case InteractionMode.EquipOrWear:
                    Equip();
                    break;

                case InteractionMode.ToggleState:
                    isInteracted = !isInteracted;
                    onInteracted?.Invoke();
                    NotifySequenceManager();
                    break;

                default:
                    isInteracted = true;
                    onInteracted?.Invoke();
                    NotifySequenceManager();
                    break;
            }
        }

        public void TriggerWrongFeedback()
        {
            if (flashCoroutine != null)
            {
                StopCoroutine(flashCoroutine);
            }
            flashCoroutine = StartCoroutine(WrongFeedbackRoutine());
        }

        private IEnumerator WrongFeedbackRoutine()
        {
            isFlashingWrong = true;

            // 1. Play Warning Sound
            AudioClip sfx = wrongSound != null ? wrongSound : (WorkflowSequenceManager.Instance != null ? WorkflowSequenceManager.Instance.wrongItemSfx : null);
            if (sfx != null)
            {
                AudioSource.PlayClipAtPoint(sfx, transform.position, 1.0f);
            }

            // 2. Play Voiceover
            AudioClip vo = wrongVoiceover != null ? wrongVoiceover : (WorkflowSequenceManager.Instance != null ? WorkflowSequenceManager.Instance.wrongItemVoiceover : null);
            if (vo != null && WorkflowSequenceManager.Instance != null && WorkflowSequenceManager.Instance.narrationAudioSource != null)
            {
                var audioSrc = WorkflowSequenceManager.Instance.narrationAudioSource;
                audioSrc.Stop();
                audioSrc.clip = AluminiumPlant.Content.Voice.Resolve(vo);   // wrong-item voice in the selected language
                lastWrongClip = audioSrc.clip;
                audioSrc.Play();
            }

            // 3. Flash Red Highlight
            Material redMat = wrongHighlightMaterial != null ? wrongHighlightMaterial : (WorkflowSequenceManager.Instance != null ? WorkflowSequenceManager.Instance.wrongItemHighlightMaterial : null);
            if (redMat == null) redMat = GetOrCreateFallbackRedMaterial();

            ApplyHighlight(redMat);

            onWrongInteracted?.Invoke();
            AluminiumPlant.Practice.PracticeSession.OnWrongPick();   // Practice: the hint button glows
            if (WorkflowSequenceManager.Instance != null)
            {
                WorkflowSequenceManager.Instance.NotifyWrongItemInteracted(this);
            }

            yield return new WaitForSeconds(1.3f);

            isFlashingWrong = false;

            // Restore base or hover materials depending on current hover state
            if (isHovered && !isInteracted)
            {
                ApplyHighlight(highlightMaterial != null ? highlightMaterial : GetOrCreateFallbackHoverMaterial());
            }
            else
            {
                RestoreBaseMaterials();
            }

            flashCoroutine = null;
        }

        [Header("Duplicate objects (same PPE shown more than once)")]
        [Tooltip("Set on a duplicate: picking this object equips the item below instead (it counts as the same correct PPE).")]
        public InteractableItem equipAs;
        [Tooltip("Set on the main item: its duplicates, put back on the shelf when the item is reset.")]
        public InteractableItem[] alsoHide;

        public void Equip()
        {
            if (equipAs != null && equipAs != this)
            {
                // Only this object is taken. The main item stays on the shelf (not marked as used), so once this
                // PPE is worn, selecting it counts as an incorrect pick like any other duplicate.
                isInteracted = true;
                if (hideWorldObjectOnEquip) gameObject.SetActive(false);
                var main = equipAs;
                if (main.equippedObjectToEnable != null) main.equippedObjectToEnable.SetActive(true);
                main.onInteracted?.Invoke();
                main.onEquipped?.Invoke();
                if (WorkflowSequenceManager.Instance != null) WorkflowSequenceManager.Instance.NotifyItemInteracted(main);
                return;
            }

            isInteracted = true;

            if (equippedObjectToEnable != null)
            {
                equippedObjectToEnable.SetActive(true);
            }

            if (hideWorldObjectOnEquip)
            {
                gameObject.SetActive(false);
            }

            onInteracted?.Invoke();
            onEquipped?.Invoke();

            NotifySequenceManager();
        }

        public void ResetItem()
        {
            isInteracted = false;
            isHovered = false;
            isFlashingWrong = false;

            if (flashCoroutine != null)
            {
                StopCoroutine(flashCoroutine);
                flashCoroutine = null;
            }

            if (hasCapturedInitialState && initialPosition != Vector3.zero)
            {
                if (initialParent != null)
                {
                    transform.SetParent(initialParent);
                }
                transform.position = initialPosition;
                transform.rotation = initialRotation;
                transform.localScale = initialLocalScale;
            }

            if (equippedObjectToEnable != null)
            {
                equippedObjectToEnable.SetActive(false);
            }

            RestoreBaseMaterials();
            gameObject.SetActive(true);

            if (alsoHide != null)
                foreach (var m in alsoHide)
                    if (m != null && m != this) m.ResetItem();

            onReset?.Invoke();
        }

        private void NotifySequenceManager()
        {
            if (WorkflowSequenceManager.Instance != null)
            {
                WorkflowSequenceManager.Instance.NotifyItemInteracted(this);
            }
        }

        private void ApplyHighlight(Material mat)
        {
            if (mat == null) return;
            if (!materialsCached) CacheBaseMaterials();

            foreach (var kvp in baseSharedMaterials)
            {
                if (kvp.Key != null && kvp.Value != null)
                {
                    Material[] mats = new Material[kvp.Value.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i] = mat;
                    }
                    kvp.Key.sharedMaterials = mats;
                }
            }
        }

        private void RestoreBaseMaterials()
        {
            if (!materialsCached || baseSharedMaterials.Count == 0) return;

            foreach (var kvp in baseSharedMaterials)
            {
                if (kvp.Key != null && kvp.Value != null)
                {
                    kvp.Key.sharedMaterials = (Material[])kvp.Value.Clone();
                }
            }
        }

        private static Material GetOrCreateFallbackRedMaterial()
        {
            if (fallbackRedMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("Standard");
                fallbackRedMat = new Material(s);
                fallbackRedMat.name = "PPE_WrongSelection_Red";
                fallbackRedMat.color = new Color(0.95f, 0.12f, 0.12f, 1f);
                if (fallbackRedMat.HasProperty("_BaseColor"))
                {
                    fallbackRedMat.SetColor("_BaseColor", new Color(0.95f, 0.12f, 0.12f, 1f));
                }
                if (fallbackRedMat.HasProperty("_EmissionColor"))
                {
                    fallbackRedMat.EnableKeyword("_EMISSION");
                    fallbackRedMat.SetColor("_EmissionColor", new Color(0.8f, 0.05f, 0.05f, 1f));
                }
            }
            return fallbackRedMat;
        }

        private static Material GetOrCreateFallbackHoverMaterial()
        {
            if (fallbackHoverMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("Standard");
                fallbackHoverMat = new Material(s);
                fallbackHoverMat.name = "PPE_Hover_Highlight";
                fallbackHoverMat.color = new Color(1f, 0.95f, 0.45f, 1f);
                if (fallbackHoverMat.HasProperty("_BaseColor"))
                {
                    fallbackHoverMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.45f, 1f));
                }
                if (fallbackHoverMat.HasProperty("_EmissionColor"))
                {
                    fallbackHoverMat.EnableKeyword("_EMISSION");
                    fallbackHoverMat.SetColor("_EmissionColor", new Color(0.35f, 0.32f, 0.08f, 1f));
                }
            }
            return fallbackHoverMat;
        }
    }
}
