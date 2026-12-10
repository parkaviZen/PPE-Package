using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace AluminiumPlant.PotRedressing
{
    [System.Serializable]
    public class ToolCardItem
    {
        public string toolId;
        public string toolDisplayName;
        public GameObject cardRoot;
        public Image cardBackground;
        public Image cardOutline;
        public Image iconImage;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI badgeText;
        public Button button;
        public bool isCollected;
    }

    public class PotRedressingUIManager : MonoBehaviour
    {
        public static PotRedressingUIManager Instance { get; private set; }

        [Header("Screens / Modals")]
        public GameObject controlGuidelinesModal;
        public GameObject potRedressingModal;
        public GameObject hudPanel;
        public GameObject faultReportingModal;
        public GameObject finalInspectionModal;
        public GameObject completionModal;
        public GameObject warningPopupModal;

        [Header("HUD Elements")]
        public TextMeshProUGUI hudTitleText;
        public TextMeshProUGUI hudDescText;
        public TextMeshProUGUI hudProgressText;
        public TextMeshProUGUI actionPromptText;
        public GameObject actionPromptContainer;

        [Header("Performing Progress Bar (0-100%)")]
        public GameObject progressBarContainer;
        public Slider progressSlider;
        public TextMeshProUGUI progressPercentText;

        [Header("Cover Height Gauge")]
        public GameObject coverHeightContainer;
        public TextMeshProUGUI coverHeightText;
        public Slider coverHeightSlider;

        [Header("RHS Tool Inventory Panel (8 Tools)")]
        public GameObject rhsInventoryPanel;
        public List<ToolCardItem> toolCards = new List<ToolCardItem>();
        public bool isCardSelectionActive = false;

        [Header("Fault Reporting Modal Elements")]
        public TextMeshProUGUI faultTitleText;
        public TextMeshProUGUI faultDescText;
        public List<Button> faultOptionButtons = new List<Button>();
        public List<TextMeshProUGUI> faultOptionTexts = new List<TextMeshProUGUI>();
        public TextMeshProUGUI faultFeedbackText;

        [Header("Final Inspection Modal Elements")]
        public GameObject finalInspectionListContainer;
        public GameObject finalInspectionItemPrefab;
        public Button submitFinalInspectionButton;

        [Header("Warning Popup Elements")]
        public TextMeshProUGUI warningTitleText;
        public TextMeshProUGUI warningDescText;

        [Header("Buttons")]
        public Button nextButton;
        public Button startButton;
        public Button restartGuideButton;
        public Button resetStepButton;
        public Button exitButton;
        public Button restartTrainingButton;

        [Header("Audio")]
        public AudioSource guideAudioSource;
        public AudioClip controlGuidelinesVoiceover;
        public AudioClip potRedressingVoiceover;
        public AudioClip completionVoiceover;
        public AudioClip wrongToolVoiceover;
        public AudioClip completionSFX;
        public AudioClip pickToolSFX;

        [Header("Checklist Panel (Completion)")]
        public GameObject checklistContainer;
        public GameObject checklistItemPrefab;

        [Header("Player & Sequencer References")]
        public WalkthroughController playerController;
        public SequenceHandler sequenceHandler;

        private Coroutine warningCoroutine;
        private Coroutine cardFlashCoroutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (nextButton != null) nextButton.onClick.AddListener(OnNextClicked);
            if (startButton != null) startButton.onClick.AddListener(OnStartClicked);
            if (restartGuideButton != null) restartGuideButton.onClick.AddListener(ShowControlGuidelines);
            if (resetStepButton != null) resetStepButton.onClick.AddListener(OnResetStepClicked);
            if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);
            if (restartTrainingButton != null) restartTrainingButton.onClick.AddListener(OnRestartTrainingClicked);
            if (submitFinalInspectionButton != null) submitFinalInspectionButton.onClick.AddListener(OnSubmitFinalInspectionClicked);

            SetupToolCardListeners();
        }

        private void Start()
        {
            if (playerController == null)
                playerController = FindFirstObjectByType<WalkthroughController>();

            if (sequenceHandler == null)
                sequenceHandler = FindFirstObjectByType<SequenceHandler>();

            ShowControlGuidelines();
        }

        private void SetupToolCardListeners()
        {
            foreach (var card in toolCards)
            {
                if (card != null && card.button != null)
                {
                    string id = card.toolId;
                    card.button.onClick.AddListener(() => OnToolCardClicked(id));
                }
            }
        }

        public void ShowControlGuidelines()
        {
            if (controlGuidelinesModal != null) controlGuidelinesModal.SetActive(true);
            if (potRedressingModal != null) potRedressingModal.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(false);
            if (rhsInventoryPanel != null) rhsInventoryPanel.SetActive(false);
            if (faultReportingModal != null) faultReportingModal.SetActive(false);
            if (finalInspectionModal != null) finalInspectionModal.SetActive(false);
            if (completionModal != null) completionModal.SetActive(false);

            if (playerController != null)
                playerController.IsMovementLocked = true;

            if (guideAudioSource != null && controlGuidelinesVoiceover != null)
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
            if (hudPanel != null) hudPanel.SetActive(false);
            if (rhsInventoryPanel != null) rhsInventoryPanel.SetActive(false);

            if (playerController != null)
                playerController.IsMovementLocked = true;

            if (guideAudioSource != null && potRedressingVoiceover != null)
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
            if (hudPanel != null) hudPanel.SetActive(true);
            if (rhsInventoryPanel != null) rhsInventoryPanel.SetActive(true);
            if (completionModal != null) completionModal.SetActive(false);

            if (guideAudioSource != null)
                guideAudioSource.Stop();

            if (playerController != null)
                playerController.IsMovementLocked = false;

            ResetInventory();

            if (sequenceHandler != null)
            {
                sequenceHandler.SequenceSelect(1); // Start directly at Step 02: Tool Selection
            }
            else if (PotRedressingProcessManager.Instance != null)
            {
                PotRedressingProcessManager.Instance.SetupToolSelectionStep();
            }
        }

        public void ShowWorkplaceIntro()
        {
            OnNextClicked();
        }

        public void ResetInventory()
        {
            isCardSelectionActive = false;
            foreach (var card in toolCards)
            {
                if (card != null)
                {
                    card.isCollected = false;
                    if (card.cardRoot != null) card.cardRoot.SetActive(false);
                    if (card.button != null) card.button.interactable = false;
                    if (card.cardOutline != null) card.cardOutline.color = new Color(0.14f, 0.22f, 0.35f, 0.85f);
                    if (card.badgeText != null) card.badgeText.text = "<color=#58B947><b>[COLLECTED]</b></color>";
                }
            }
        }

        public void MarkToolCollected(string toolId)
        {
            var card = toolCards.Find(c => c.toolId.Equals(toolId, System.StringComparison.OrdinalIgnoreCase));
            if (card != null)
            {
                card.isCollected = true;
                if (card.cardRoot != null) card.cardRoot.SetActive(true);
                if (card.button != null) card.button.interactable = false;
                if (card.badgeText != null) card.badgeText.text = "<color=#58B947><b>[COLLECTED]</b></color>";
            }
        }

        public void EnableCardSelectionMode()
        {
            isCardSelectionActive = true;
            foreach (var card in toolCards)
            {
                if (card != null)
                {
                    if (card.cardRoot != null) card.cardRoot.SetActive(true);
                    if (card.button != null) card.button.interactable = true;
                    if (card.badgeText != null) card.badgeText.text = "<color=#F5E038><b>[CLICK TO EQUIP]</b></color>";
                    if (card.cardOutline != null) card.cardOutline.color = new Color(0.20f, 0.50f, 0.85f, 0.90f);
                }
            }
        }

        public void OnToolCardClicked(string toolId)
        {
            if (!isCardSelectionActive) return;

            var card = toolCards.Find(c => c.toolId.Equals(toolId, System.StringComparison.OrdinalIgnoreCase));
            if (card == null) return;

            if (card.cardOutline != null) card.cardOutline.color = new Color(0.35f, 0.78f, 0.30f, 1f);
            if (card.badgeText != null) card.badgeText.text = "<color=#58B947><b>[EQUIPPED]</b></color>";

            if (pickToolSFX != null && guideAudioSource != null)
            {
                guideAudioSource.PlayOneShot(pickToolSFX);
            }
        }

        public void UpdateStepDisplay(int stepNumber, int totalSteps, string title, string description)
        {
            if (controlGuidelinesModal != null) controlGuidelinesModal.SetActive(false);
            if (potRedressingModal != null) potRedressingModal.SetActive(false);
            if (completionModal != null) completionModal.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(true);

            if (hudTitleText != null) hudTitleText.text = AluminiumPlant.Content.Loc.T(title);
            if (hudDescText != null) hudDescText.text = AluminiumPlant.Content.Loc.T(description);
            if (hudProgressText != null)
            {
                hudProgressText.text = AluminiumPlant.Content.Loc.TF("STEP {0:D2} / {1:D2}", stepNumber, totalSteps);
            }
        }

        public void SetActionPrompt(string prompt)
        {
            if (actionPromptContainer != null) actionPromptContainer.SetActive(!string.IsNullOrEmpty(prompt));
            if (actionPromptText != null) actionPromptText.text = AluminiumPlant.Content.Loc.T(prompt);
        }

        public void ShowProgressBar(bool show, float initialValue = 0f)
        {
            if (progressBarContainer != null) progressBarContainer.SetActive(show);
            if (progressSlider != null) progressSlider.value = initialValue / 100f;
            if (progressPercentText != null) progressPercentText.text = $"{initialValue:F0}%";
        }

        public void UpdateProgressBar(float valuePercent)
        {
            if (progressSlider != null) progressSlider.value = valuePercent / 100f;
            if (progressPercentText != null) progressPercentText.text = $"{valuePercent:F0}%";
        }

        public void ShowCoverHeightGauge(bool show, float initialHeight = 9.5f)
        {
            if (coverHeightContainer != null) coverHeightContainer.SetActive(show);
            UpdateCoverHeightGauge(initialHeight);
        }

        public void UpdateCoverHeightGauge(float heightCm)
        {
            if (coverHeightText != null)
            {
                bool inRange = (heightCm >= 6.0f && heightCm <= 7.0f);
                string colorHex = inRange ? "#58B947" : "#F5E038";
                coverHeightText.text = $"Cover Height: <color={colorHex}><b>{heightCm:F1} cm</b></color> (Target: 6.0 - 7.0 cm)";
            }
            if (coverHeightSlider != null)
            {
                coverHeightSlider.value = Mathf.InverseLerp(12f, 4f, heightCm);
            }
        }

        public void ShowWarningPopup(string title, string message)
        {
            if (warningCoroutine != null) StopCoroutine(warningCoroutine);
            warningCoroutine = StartCoroutine(WarningPopupRoutine(title, message));
        }

        private IEnumerator WarningPopupRoutine(string title, string message)
        {
            if (warningPopupModal != null)
            {
                warningPopupModal.SetActive(true);
                if (warningTitleText != null) warningTitleText.text = AluminiumPlant.Content.Loc.T(title);
                if (warningDescText != null) warningDescText.text = AluminiumPlant.Content.Loc.T(message);
            }

            yield return new WaitForSeconds(3.5f);

            if (warningPopupModal != null) warningPopupModal.SetActive(false);
            warningCoroutine = null;
        }

        public void ShowFaultReportingModal(FaultReportQuestion q)
        {
            if (faultReportingModal == null) return;
            faultReportingModal.SetActive(true);

            if (faultTitleText != null) faultTitleText.text = AluminiumPlant.Content.Loc.T(q.defectTitle);
            if (faultDescText != null) faultDescText.text = AluminiumPlant.Content.Loc.T(q.defectDescription);
            if (faultFeedbackText != null) faultFeedbackText.text = "";

            for (int i = 0; i < faultOptionButtons.Count; i++)
            {
                if (i < q.options.Length)
                {
                    faultOptionButtons[i].gameObject.SetActive(true);
                    if (faultOptionTexts.Count > i && faultOptionTexts[i] != null)
                        faultOptionTexts[i].text = AluminiumPlant.Content.Loc.T(q.options[i]);

                    int optionIndex = i;
                    faultOptionButtons[i].onClick.RemoveAllListeners();
                    faultOptionButtons[i].onClick.AddListener(() =>
                    {
                        if (PotRedressingProcessManager.Instance != null)
                            PotRedressingProcessManager.Instance.OnFaultAnswerSubmitted(optionIndex);
                    });
                }
                else
                {
                    faultOptionButtons[i].gameObject.SetActive(false);
                }
            }
        }

        public void ShowFaultFeedback(bool isCorrect, string message)
        {
            if (faultFeedbackText != null)
            {
                string colorHex = isCorrect ? "#58B947" : "#FF4444";
                faultFeedbackText.text = $"<color={colorHex}>" + AluminiumPlant.Content.Loc.T(message) + "</color>";
            }
        }

        public void CloseFaultReportingModal()
        {
            if (faultReportingModal != null) faultReportingModal.SetActive(false);
        }

        public void ShowFinalInspectionModal(List<FinalInspectionCriterion> criteria)
        {
            if (finalInspectionModal == null) return;
            finalInspectionModal.SetActive(true);

            if (finalInspectionListContainer != null && finalInspectionItemPrefab != null)
            {
                for (int i = finalInspectionListContainer.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = finalInspectionListContainer.transform.GetChild(i);
                    if (child.gameObject != finalInspectionItemPrefab)
                    {
                        if (Application.isPlaying) Destroy(child.gameObject);
                        else DestroyImmediate(child.gameObject);
                    }
                }

                for (int i = 0; i < criteria.Count; i++)
                {
                    int index = i;
                    var itemObj = Instantiate(finalInspectionItemPrefab, finalInspectionListContainer.transform);
                    itemObj.SetActive(true);

                    var label = itemObj.GetComponentInChildren<TextMeshProUGUI>();
                    if (label != null) label.text = "<b>" + AluminiumPlant.Content.Loc.T(criteria[i].criterionName) + ":</b> " + AluminiumPlant.Content.Loc.T(criteria[i].expectedCondition);

                    var toggle = itemObj.GetComponentInChildren<Toggle>();
                    if (toggle != null)
                    {
                        toggle.isOn = criteria[i].isVerified;
                        toggle.onValueChanged.AddListener((isOn) =>
                        {
                            if (isOn && PotRedressingProcessManager.Instance != null)
                            {
                                PotRedressingProcessManager.Instance.OnFinalInspectionCriterionVerified(index);
                            }
                        });
                    }
                }
            }
        }

        public void CloseFinalInspectionModal()
        {
            if (finalInspectionModal != null) finalInspectionModal.SetActive(false);
        }

        public void OnSubmitFinalInspectionClicked()
        {
            if (PotRedressingProcessManager.Instance != null)
            {
                PotRedressingProcessManager.Instance.OnFinalInspectionSubmitted();
            }
        }

        public void DisplayCompletion()
        {
            if (controlGuidelinesModal != null) controlGuidelinesModal.SetActive(false);
            if (potRedressingModal != null) potRedressingModal.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(false);
            if (rhsInventoryPanel != null) rhsInventoryPanel.SetActive(false);
            if (faultReportingModal != null) faultReportingModal.SetActive(false);
            if (finalInspectionModal != null) finalInspectionModal.SetActive(false);
            if (completionModal != null) completionModal.SetActive(true);

            if (playerController != null)
                playerController.IsMovementLocked = true;

            PopulateCompletionChecklist();

            if (completionSFX != null && guideAudioSource != null)
            {
                guideAudioSource.PlayOneShot(completionSFX);
            }

            if (completionVoiceover != null && guideAudioSource != null)
            {
                guideAudioSource.Stop();
                guideAudioSource.clip = AluminiumPlant.Content.Voice.Resolve(completionVoiceover);
                guideAudioSource.Play();
            }
        }

        private void PopulateCompletionChecklist()
        {
            if (checklistContainer == null || checklistItemPrefab == null) return;

            for (int i = checklistContainer.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = checklistContainer.transform.GetChild(i);
                if (child != null && child.gameObject != checklistItemPrefab)
                {
                    if (Application.isPlaying) Destroy(child.gameObject);
                    else DestroyImmediate(child.gameObject);
                }
            }

            string[] checklistTasks = new string[]
            {
                "Workplace Introduction & Safety Overview",
                "Standard Equipment Collection (8/8 Tools Verified)",
                "Assigned Pot 3308 Identification & Verification",
                "Pre-Work Surrounding Hazard Verification",
                "Workstation Pot Number Confirmation",
                "Pot Hoods Door 3 & Door 2 Safely Opened",
                "Beam Top Surface Cleaned to 100%",
                "Riser Top Deposited Material Cleared",
                "Web Plate Cleaned with Internal Material Containment",
                "Exposed Pot Top Abnormal Conditions Identified",
                "Hard Bath Crust Broken with Hammer Strikes",
                "Solid Bath Boulders Removed from Work Area",
                "All Boulders Placed in Collection Trolley",
                "Anode Cover Profile Levelled to 6-7 cm Target",
                "L-Shaped Tool Continuous Gap Carved",
                "Side Flare-Up Identified & Controlled with Powder",
                "Rim Plate Cleaned & Cleared",
                "Unobstructed Central Channel Created",
                "Breaker Hole Blockage Cleared",
                "Feeder Hole Inspected & Alumina Restored",
                "Side Wall Solids Handled & Profile Restored",
                "Workplace Housekeeping & Debris Cleared",
                "Defect Observations & S.O.P. Actions Logged",
                "All Pot Hoods Closed and Aligned Flush",
                "Final Quality & Safety Gates Validated"
            };

            for (int i = 0; i < checklistTasks.Length; i++)
            {
                GameObject itemObj = Instantiate(checklistItemPrefab, checklistContainer.transform);
                itemObj.SetActive(true);
                TextMeshProUGUI label = itemObj.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null)
                {
                    label.text = $"<color=#58B947><b>[√]</b></color>  <color=#FFFFFF>{AluminiumPlant.Content.Loc.T(checklistTasks[i])}</color>  <color=#58B947><size=80%><b>[COMPLETED]</b></size></color>";
                }
            }
        }

        public void OnResetStepClicked()
        {
            if (sequenceHandler != null)
            {
                sequenceHandler.ReloadSequence();
            }
        }

        public void OnRestartTrainingClicked()
        {
            if (sequenceHandler != null)
            {
                sequenceHandler.Init();
            }
            ShowControlGuidelines();
        }

        public void OnExitClicked()
        {
            Debug.Log("[PotRedressingUIManager] Exiting simulation...");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
