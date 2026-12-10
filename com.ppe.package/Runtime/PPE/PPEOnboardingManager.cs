using UnityEngine;
using UnityEngine.UI;
using TMPro;
using InteractiveSequenceToolkit.Core;

namespace AluminiumPlant.PPE
{
    public class PPEOnboardingManager : MonoBehaviour
    {
        public static PPEOnboardingManager Instance { get; private set; }

        [Header("Screens / Panels")]
        [Tooltip("Screen 1: Control Guidelines")]
        public GameObject controlGuidelinesModal;

        [Tooltip("Screen 2: Pot Redressing Explanation")]
        public GameObject potRedressingModal;

        [Tooltip("Screen 3: PPE Training Top HUD")]
        public GameObject ppeTrainingHUD;

        [Header("Buttons")]
        public Button nextButton;
        public Button startButton;

        [Header("Audio & Voiceover")]
        public AudioSource guideAudioSource;
        public AudioClip controlGuidelinesVoiceover;
        public AudioClip potRedressingVoiceover;

        [Header("Controllers Reference")]
        public PPEWalkthroughController playerController;
        public WorkflowSequenceManager sequenceManager;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            AluminiumPlant.Content.LanguagePanelBinder.StopGuideHook = () => { if (guideAudioSource != null) guideAudioSource.Stop(); };
            AluminiumPlant.Content.LanguagePanelBinder.RestartGuideHook = ShowControlGuidelines;

            if (nextButton != null) nextButton.onClick.AddListener(OnNextClicked);
            if (startButton != null) startButton.onClick.AddListener(OnStartClicked);
        }

        private void Start()
        {
            if (playerController == null)
                playerController = FindFirstObjectByType<PPEWalkthroughController>();

            if (sequenceManager == null)
                sequenceManager = FindFirstObjectByType<WorkflowSequenceManager>();

            ShowControlGuidelines();
        }

        public void ShowControlGuidelines()
        {
            if (controlGuidelinesModal != null) controlGuidelinesModal.SetActive(true);
            if (potRedressingModal != null) potRedressingModal.SetActive(false);
            if (ppeTrainingHUD != null) ppeTrainingHUD.SetActive(false);
            if (sequenceManager != null && sequenceManager.uiController != null && sequenceManager.uiController.completionPanel != null)
            {
                sequenceManager.uiController.completionPanel.SetActive(false);
            }

            if (playerController != null)
            {
                playerController.IsMovementLocked = true;
            }

            if (guideAudioSource != null && controlGuidelinesVoiceover != null && !AluminiumPlant.Content.Loc.AwaitingLanguage)
            {
                guideAudioSource.Stop();
                guideAudioSource.clip = AluminiumPlant.Content.Voice.Resolve(controlGuidelinesVoiceover);
                guideAudioSource.Play();
            }
        }

        public void OnNextClicked()
        {
            if (controlGuidelinesModal != null) controlGuidelinesModal.SetActive(false);
            if (potRedressingModal != null) potRedressingModal.SetActive(true);
            if (ppeTrainingHUD != null) ppeTrainingHUD.SetActive(false);
            if (sequenceManager != null && sequenceManager.uiController != null && sequenceManager.uiController.completionPanel != null)
            {
                sequenceManager.uiController.completionPanel.SetActive(false);
            }

            if (playerController != null)
            {
                playerController.IsMovementLocked = true;
            }

            if (guideAudioSource != null && potRedressingVoiceover != null && !AluminiumPlant.Content.Loc.AwaitingLanguage)
            {
                guideAudioSource.Stop();
                guideAudioSource.clip = AluminiumPlant.Content.Voice.Resolve(potRedressingVoiceover);
                guideAudioSource.Play();
            }
        }

        public void OnStartClicked()
        {
            if (controlGuidelinesModal != null) controlGuidelinesModal.SetActive(false);
            if (potRedressingModal != null) potRedressingModal.SetActive(false);
            if (ppeTrainingHUD != null) ppeTrainingHUD.SetActive(true);
            if (sequenceManager != null && sequenceManager.uiController != null && sequenceManager.uiController.completionPanel != null)
            {
                sequenceManager.uiController.completionPanel.SetActive(false);
            }

            if (guideAudioSource != null)
            {
                guideAudioSource.Stop();
            }

            if (playerController != null)
            {
                playerController.IsMovementLocked = false;
            }

            if (sequenceManager != null)
            {
                sequenceManager.StartSequence();
            }
        }

        public void ResetToGuide()
        {
            if (sequenceManager != null)
            {
                sequenceManager.ResetSequence();
            }
            ShowControlGuidelines();
        }
    }
}
