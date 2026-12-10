using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace InteractiveSequenceToolkit.Core
{
    public class WorkflowSequenceManager : MonoBehaviour
    {
        private static WorkflowSequenceManager instance;
        public static WorkflowSequenceManager Instance
        {
            get
            {
                if (instance == null)
                    instance = UnityEngine.Object.FindFirstObjectByType<WorkflowSequenceManager>();
                return instance;
            }
            private set { instance = value; }
        }

        [Header("Sequence Identification")]
        public string workflowTitle = "Interactive Safety & Operation Flow";

        [TextArea(2, 3)]
        public string welcomeMessage = "Welcome! Follow the onscreen instructions to complete the process.";

        [TextArea(2, 3)]
        public string completionMessage = "Congratulations! All steps have been completed successfully.";

        [Header("PPE Script")]
        [Tooltip("ON: titles, on-screen text and audio words come from the PPEScript.cs table (Runtime/Script). OFF: use what is typed in the steps below.")]
        public bool usePPEScript = true;

        [Header("Steps Configuration")]
        [Tooltip("Ordered list of steps in this sequence.")]
        public List<SequenceStep> sequenceSteps = new List<SequenceStep>();

        [Header("Settings")]
        public bool autoStart = false;
        public float autoStartDelay = 3f;
        public bool enforceStepOrder = true;
        [Tooltip("Next scene to load upon completion (e.g. Seq-Pot(PC)).")]
        public string nextSceneToLoad = "Seq-Pot(PC)";

        [Header("UI & Audio References")]
        public SequenceUIController uiController;
        public AudioSource narrationAudioSource;
        private bool isAdvancing;   // current step is done, waiting for its narration to end
        public AudioClip completionVoiceover;
        public AudioClip completionSfx;

        [Header("Wrong Item Feedback References")]
        public AudioClip wrongItemSfx;
        public AudioClip wrongItemVoiceover;
        public Material wrongItemHighlightMaterial;
        public UnityEvent<InteractableItem> onWrongItemInteracted;

        [Header("Global Events")]
        public UnityEvent onSequenceStarted;
        public UnityEvent onSequenceCompleted;
        public UnityEvent<int, SequenceStep> onStepChanged;

        [Header("Runtime State")]
        [SerializeField] private int currentStepIndex = -1;
        [SerializeField] private bool isSequenceRunning = false;

        public int CurrentStepIndex => currentStepIndex;
        public bool IsRunning => isSequenceRunning;
        public SequenceStep CurrentStep => (currentStepIndex >= 0 && currentStepIndex < sequenceSteps.Count) ? sequenceSteps[currentStepIndex] : null;

        private Coroutine activeStepCoroutine;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (usePPEScript) AluminiumPlant.PPE.PPEScript.ApplyTo(this);
        }

        void Start()
        {
            if (uiController == null)
            {
                uiController = FindFirstObjectByType<SequenceUIController>();
            }

            if (autoStart)
            {
                StartCoroutine(AutoStartRoutine());
            }
            else
            {
                ShowWelcome();
            }
        }

        private IEnumerator AutoStartRoutine()
        {
            ShowWelcome();
            yield return new WaitForSeconds(autoStartDelay);
            StartSequence();
        }

        public void ShowWelcome()
        {
            currentStepIndex = -1;
            isSequenceRunning = false;
            if (uiController != null)
            {
                uiController.DisplayWelcome(workflowTitle, welcomeMessage, autoStartDelay);
            }
        }

        public void StartSequence()
        {
            if (sequenceSteps == null || sequenceSteps.Count == 0)
            {
                Debug.LogWarning("[WorkflowSequenceManager] No sequence steps configured!");
                return;
            }

            if (FreeOrder) { StartFreeOrder(); return; }

            isSequenceRunning = true;
            currentStepIndex = 0;
            onSequenceStarted?.Invoke();
            ExecuteStep(currentStepIndex);
        }

        // ------------------------------------------------------------------ Practice: free-order PPE
        /// <summary>Practice mode: every item can be picked in any order; the sequence ends when all are done.</summary>
        private bool FreeOrder => AluminiumPlant.Practice.PracticeSession.ActiveHere;

        private SequenceStep FindOpenStep(InteractableItem item)
        {
            foreach (var st in sequenceSteps)
                if (st != null && !st.isCompleted && st.IsMatchingItem(item)) return st;
            return null;
        }

        private void StartFreeOrder()
        {
            foreach (var st in sequenceSteps) if (st != null) st.isCompleted = false;
            isSequenceRunning = true;
            currentStepIndex = 0;
            onSequenceStarted?.Invoke();
            RefreshFreeOrder();
        }

        private void RefreshFreeOrder()
        {
            int total = sequenceSteps.Count, done = 0;
            foreach (var st in sequenceSteps) if (st != null && st.isCompleted) done++;

            string title = AluminiumPlant.Content.Loc.T("Wear Your PPE");
            string desc = AluminiumPlant.Content.Loc.T("Pick up each PPE item from the cabinet and wear it. You can choose them in any order.");
            if (uiController != null)
            {
                uiController.UpdateStepDisplay(0, total, null);            // hides welcome / start, shows HUD
                if (uiController.titleText != null) uiController.titleText.text = title;
                if (uiController.descriptionText != null) uiController.descriptionText.text = desc;
                if (uiController.progressText != null) uiController.progressText.text = AluminiumPlant.Content.Loc.TF("Worn {0} of {1}", done, total);
            }
            // the hint shows the same instruction + the live checklist; every item worn restarts the hint timers
            AluminiumPlant.Practice.PracticeSession.OnStepTitle(title);
            AluminiumPlant.Practice.PracticeSession.OnStepDescription(desc);

            // the hint speaks the training narration of the next PPE item that is still to be worn
            foreach (var st in sequenceSteps)
            {
                if (st == null || st.isCompleted || st.voiceoverClip == null) continue;
                AluminiumPlant.Practice.PracticeSession.HoldVoice(AluminiumPlant.Content.Voice.Resolve(st.voiceoverClip));
                break;
            }
        }

        private void HandleFreeItem(InteractableItem item)
        {
            var step = FindOpenStep(item);
            if (step == null) return;
            step.isCompleted = true;
            if (step.stepIndicatorObject != null) step.stepIndicatorObject.SetActive(false);
            if (step.targetDropZone != null) step.targetDropZone.ShowGhostPreview(false);
            step.onStepComplete?.Invoke();

            foreach (var st in sequenceSteps) if (st != null && !st.isCompleted) { RefreshFreeOrder(); return; }
            CompleteSequence();
        }

        public void ExecuteStep(int index)
        {
            if (index < 0 || index >= sequenceSteps.Count)
            {
                CompleteSequence();
                return;
            }

            currentStepIndex = index;
            SequenceStep step = sequenceSteps[currentStepIndex];
            step.isCompleted = false;

            if (activeStepCoroutine != null)
            {
                StopCoroutine(activeStepCoroutine);
                activeStepCoroutine = null;
            }

            // Update UI
            if (uiController != null)
            {
                uiController.UpdateStepDisplay(currentStepIndex, sequenceSteps.Count, step);
            }

            // Step Indicator / Ghost Object
            if (step.stepIndicatorObject != null)
            {
                step.stepIndicatorObject.SetActive(true);
            }

            // Target Drop Zone
            if (step.targetDropZone != null)
            {
                step.targetDropZone.ShowGhostPreview(true);
            }

            // Narration Audio
            AudioClip stepVoice = AluminiumPlant.Content.Voice.Resolve(step.voiceoverClip);   // generated voice (JSON text) or the recorded clip
            if (stepVoice != null && AluminiumPlant.Practice.PracticeSession.HoldVoice(stepVoice))
            {
                // Practice: the training narration is kept for the hint button instead of auto-playing.
                if (step.advanceAfterAudio) activeStepCoroutine = StartCoroutine(WaitAudioAndComplete(0f));
            }
            else if (stepVoice != null && narrationAudioSource != null)
            {
                narrationAudioSource.clip = stepVoice;
                narrationAudioSource.Play();

                if (step.advanceAfterAudio)
                {
                    activeStepCoroutine = StartCoroutine(WaitAudioAndComplete(stepVoice.length));
                }
            }

            // Timer Auto-advance
            if (step.completionType == StepCompletionType.TimerDelay)
            {
                activeStepCoroutine = StartCoroutine(TimerDelayRoutine(step.delayDuration));
            }

            step.onStepEnter?.Invoke();
            onStepChanged?.Invoke(currentStepIndex, step);

            Debug.Log($"<color=green>[SequenceManager]</color> Starting Step {currentStepIndex + 1}: {step.title}");
        }

        private IEnumerator WaitAudioAndComplete(float duration)
        {
            yield return new WaitForSeconds(duration + 0.5f);
            CompleteCurrentStep();
        }

        private IEnumerator TimerDelayRoutine(float duration)
        {
            yield return new WaitForSeconds(duration);
            CompleteCurrentStep();
        }

        public void CompleteCurrentStep()
        {
            if (currentStepIndex < 0 || currentStepIndex >= sequenceSteps.Count) return;

            SequenceStep step = sequenceSteps[currentStepIndex];
            step.isCompleted = true;

            if (step.stepIndicatorObject != null)
            {
                step.stepIndicatorObject.SetActive(false);
            }

            if (step.targetDropZone != null)
            {
                step.targetDropZone.ShowGhostPreview(false);
            }

            step.onStepComplete?.Invoke();
            Debug.Log($"<color=cyan>[SequenceManager]</color> Completed Step {currentStepIndex + 1}: {step.title}");

            // The next step (and its narration) only starts after the current narration has been spoken to the end.
            if (narrationAudioSource != null && narrationAudioSource.isPlaying)
            {
                isAdvancing = true;
                if (activeStepCoroutine != null) StopCoroutine(activeStepCoroutine);
                activeStepCoroutine = StartCoroutine(AdvanceAfterNarration());
            }
            else
            {
                NextStep();
            }
        }

        private IEnumerator AdvanceAfterNarration()
        {
            while (narrationAudioSource != null && narrationAudioSource.isPlaying) yield return null;
            yield return new WaitForSeconds(0.4f);
            isAdvancing = false;
            activeStepCoroutine = null;
            NextStep();
        }

        public void NextStep()
        {
            if (currentStepIndex + 1 < sequenceSteps.Count)
            {
                ExecuteStep(currentStepIndex + 1);
            }
            else
            {
                CompleteSequence();
            }
        }

        public void PreviousStep()
        {
            if (currentStepIndex > 0)
            {
                ExecuteStep(currentStepIndex - 1);
            }
        }

        public void CompleteSequence()
        {
            isSequenceRunning = false;
            currentStepIndex = sequenceSteps.Count;

            if (uiController != null)
            {
                uiController.PopulateChecklist(sequenceSteps);
                uiController.DisplayCompletion(workflowTitle, completionMessage);
            }

            if (completionSfx != null)
            {
                AudioSource.PlayClipAtPoint(completionSfx, Camera.main != null ? Camera.main.transform.position : transform.position, 1.0f);
            }

            if (narrationAudioSource != null && completionVoiceover != null)
            {
                narrationAudioSource.Stop();
                narrationAudioSource.clip = AluminiumPlant.Content.Voice.Resolve(completionVoiceover);
                narrationAudioSource.Play();
            }

            onSequenceCompleted?.Invoke();
            Debug.Log("<color=yellow>[SequenceManager] Entire sequence completed successfully!</color>");
        }

        /// <summary>
        /// Called by InteractableItem when clicked/equipped/triggered.
        /// </summary>
        public void NotifyItemInteracted(InteractableItem item)
        {
            if (FreeOrder) { if (isSequenceRunning) HandleFreeItem(item); return; }
            if (!isSequenceRunning || CurrentStep == null) return;

            if (CurrentStep.completionType == StepCompletionType.InteractWithItem)
            {
                if (CurrentStep.IsMatchingItem(item))
                {
                    CompleteCurrentStep();
                }
            }
        }

        /// <summary>
        /// Called when user clicks or triggers an invalid or wrong item for the current step.
        /// </summary>
        public void NotifyWrongItemInteracted(InteractableItem item)
        {
            if (uiController != null)
            {
                uiController.ShowWrongSelectionWarning(item != null ? item.itemName : "Equipment");
            }
            onWrongItemInteracted?.Invoke(item);
            Debug.Log($"<color=red>[SequenceManager]</color> Wrong item selected: {(item != null ? item.itemName : "Unknown")}");
        }

        /// <summary>
        /// Validates if a specific item is allowed to be interacted with at the current step.
        /// </summary>
        public bool CanInteractWith(InteractableItem item)
        {
            if (FreeOrder) return isSequenceRunning && FindOpenStep(item) != null;
            if (!isSequenceRunning || CurrentStep == null || isAdvancing) return false;
            if (!enforceStepOrder) return true;

            if (CurrentStep.completionType == StepCompletionType.InteractWithItem)
            {
                return CurrentStep.IsMatchingItem(item);
            }

            return false;
        }

        public void ResetSequence()
        {
            StopAllCoroutines();
            isAdvancing = false;

            if (narrationAudioSource != null)
            {
                narrationAudioSource.Stop();
            }

            foreach (var step in sequenceSteps)
            {
                step.isCompleted = false;
                if (step.stepIndicatorObject != null) step.stepIndicatorObject.SetActive(false);
                if (step.targetDropZone != null) step.targetDropZone.ShowGhostPreview(false);

                foreach (var item in step.requiredItems)
                {
                    if (item != null) item.ResetItem();
                }
            }

            ShowWelcome();
        }

        public void ExitApplication()
        {
            string next = nextSceneToLoad;   // PPE -> Seq-Pot(PC); PPE-Practice -> PotRedressing-Practice (set in each scene)
            if (!string.IsNullOrEmpty(next))
            {
                Debug.Log($"<color=green>[WorkflowSequenceManager]</color> Transitioning to scene: {next}");
                UnityEngine.SceneManagement.SceneManager.LoadScene(next);
            }
            else
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }
    }
}
