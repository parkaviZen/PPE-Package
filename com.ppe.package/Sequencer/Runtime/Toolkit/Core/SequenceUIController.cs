using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace InteractiveSequenceToolkit.Core
{
    public class SequenceUIController : MonoBehaviour
    {
        [Header("Header / Text Display")]
        [Tooltip("Text field for the current step title.")]
        public TMP_Text titleText;

        [Tooltip("Text field for step instructions.")]
        public TMP_Text descriptionText;

        [Tooltip("Optional text field for progress percentage or step count.")]
        public TMP_Text progressText;

        [Header("Controls & Action Buttons")]
        public Button startButton;
        public Button nextButton;
        public Button previousButton;
        public Button resetButton;
        public Button exitButton;

        [Header("Screens & Panels")]
        [Tooltip("Welcome / Intro overlay panel (optional).")]
        public GameObject welcomePanel;

        [Tooltip("Completion overlay panel.")]
        public GameObject completionPanel;

        [Tooltip("Checklist / Task summary panel.")]
        public GameObject checklistPanel;
        public Transform checklistItemsContainer;
        public GameObject checklistItemPrefab;

        [Header("Screen Fade (Optional)")]
        public CanvasGroup fadeCanvasGroup;
        public float fadeDuration = 0.5f;

        private List<GameObject> activeChecklistEntries = new List<GameObject>();

        void Awake()
        {
            if (startButton != null) startButton.onClick.AddListener(OnStartClicked);
            if (nextButton != null) nextButton.onClick.AddListener(OnNextClicked);
            if (previousButton != null) previousButton.onClick.AddListener(OnPreviousClicked);
            if (resetButton != null) resetButton.onClick.AddListener(OnResetClicked);
            if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);

            ClearChecklistContainer();
        }

        private void ClearChecklistContainer()
        {
            if (checklistItemsContainer != null)
            {
                for (int i = checklistItemsContainer.childCount - 1; i >= 0; i--)
                {
                    Transform child = checklistItemsContainer.GetChild(i);
                    if (child != null)
                    {
                        if (Application.isPlaying)
                            Destroy(child.gameObject);
                        else
                            DestroyImmediate(child.gameObject);
                    }
                }
            }
            activeChecklistEntries.Clear();
        }

        public void DisplayWelcome(string title, string welcomeMsg, float autoStartDelay = 0f)
        {
            if (welcomePanel != null) welcomePanel.SetActive(true);
            if (completionPanel != null) completionPanel.SetActive(false);
            if (checklistPanel != null) checklistPanel.SetActive(false);

            if (titleText != null) titleText.text = AluminiumPlant.Content.Loc.T(title);
            if (descriptionText != null) descriptionText.text = AluminiumPlant.Content.Loc.T(welcomeMsg);
            if (startButton != null) startButton.gameObject.SetActive(true);
        }

        public void UpdateStepDisplay(int stepIndex, int totalSteps, SequenceStep step)
        {
            if (welcomePanel != null) welcomePanel.SetActive(false);
            if (completionPanel != null) completionPanel.SetActive(false);
            if (startButton != null) startButton.gameObject.SetActive(false);

            if (step != null)
            {
                string t = AluminiumPlant.Content.Loc.T(step.title);
                string d = AluminiumPlant.Content.Loc.T(step.description);
                AluminiumPlant.Practice.PracticeSession.OnStepTitle(t);          // training text = practice hint
                AluminiumPlant.Practice.PracticeSession.OnStepDescription(d);
                if (titleText != null) titleText.text = AluminiumPlant.Practice.PracticeSession.MaskTitle(t);
                if (descriptionText != null) descriptionText.text = AluminiumPlant.Practice.PracticeSession.MaskDescription(d);
            }

            if (progressText != null)
            {
                progressText.text = AluminiumPlant.Content.Loc.TF("Step {0} of {1}", stepIndex + 1, totalSteps);
            }

            if (previousButton != null) previousButton.gameObject.SetActive(stepIndex > 0);
        }

        private Coroutine warningCoroutine;

        public void ShowWrongSelectionWarning(string itemName)
        {
            if (warningCoroutine != null) StopCoroutine(warningCoroutine);
            warningCoroutine = StartCoroutine(WrongWarningRoutine(itemName));
        }

        private IEnumerator WrongWarningRoutine(string itemName)
        {
            if (descriptionText != null)
            {
                string targetStepName = (WorkflowSequenceManager.Instance != null && WorkflowSequenceManager.Instance.CurrentStep != null) 
                    ? AluminiumPlant.Content.Loc.T(WorkflowSequenceManager.Instance.CurrentStep.title)
                    : AluminiumPlant.Content.Loc.T("the correct equipment");

                descriptionText.text = AluminiumPlant.Content.Loc.TF("<color=#FF4444>⚠️ <b>Incorrect Selection: {0}!</b></color>\n<color=#FFFFFF>Please locate and select the <b>{1}</b> on the shelf.</color>", AluminiumPlant.Content.Loc.T(itemName), targetStepName);
            }

            yield return new WaitForSeconds(3.0f);

            if (descriptionText != null && WorkflowSequenceManager.Instance != null && WorkflowSequenceManager.Instance.CurrentStep != null)
            {
                descriptionText.text = AluminiumPlant.Practice.PracticeSession.MaskDescription(AluminiumPlant.Content.Loc.T(WorkflowSequenceManager.Instance.CurrentStep.description));
            }
            warningCoroutine = null;
        }

        public void DisplayCompletion(string title, string completionMsg)
        {
            if (welcomePanel != null) welcomePanel.SetActive(false);
            if (completionPanel != null) completionPanel.SetActive(true);
            if (checklistPanel != null) checklistPanel.SetActive(true);

            if (titleText != null) titleText.text = AluminiumPlant.Content.Loc.T(title);
            if (descriptionText != null) descriptionText.text = AluminiumPlant.Content.Loc.T(completionMsg);
            if (exitButton != null) exitButton.gameObject.SetActive(true);
        }

        public void PopulateChecklist(List<SequenceStep> steps)
        {
            if (checklistItemsContainer == null || checklistItemPrefab == null) return;

            ClearChecklistContainer();

            string[] requiredEquipmentList = new string[]
            {
                "Safety Helmet",
                "Safety Shoes",
                "Face Shield",
                "Dust Mask",
                "Gloves",
                "Safety Goggles",
                "Bala Clava",
                "Alu Safe",
                "Leg Guard"
            };

            for (int i = 0; i < requiredEquipmentList.Length; i++)
            {
                GameObject itemObj = Instantiate(checklistItemPrefab, checklistItemsContainer);
                itemObj.SetActive(true);
                activeChecklistEntries.Add(itemObj);

                TMP_Text label = itemObj.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    string equipName = AluminiumPlant.Content.Loc.T(requiredEquipmentList[i]);
                    label.text = $"<color=#58B947><b>[√]</b></color>  <color=#FFFFFF>{equipName}</color>  <color=#58B947><size=80%><b>[WEARED]</b></size></color>";
                }
            }
        }

        public void FadeIn(System.Action onComplete = null) => StartCoroutine(FadeRoutine(1f, 0f, onComplete));
        public void FadeOut(System.Action onComplete = null) => StartCoroutine(FadeRoutine(0f, 1f, onComplete));

        private IEnumerator FadeRoutine(float startAlpha, float targetAlpha, System.Action onComplete)
        {
            if (fadeCanvasGroup == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                fadeCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / fadeDuration);
                elapsed += Time.deltaTime;
                yield return null;
            }
            fadeCanvasGroup.alpha = targetAlpha;
            onComplete?.Invoke();
        }

        private void OnStartClicked()
        {
            if (WorkflowSequenceManager.Instance != null)
                WorkflowSequenceManager.Instance.StartSequence();
        }

        private void OnNextClicked()
        {
            if (WorkflowSequenceManager.Instance != null)
                WorkflowSequenceManager.Instance.NextStep();
        }

        private void OnPreviousClicked()
        {
            if (WorkflowSequenceManager.Instance != null)
                WorkflowSequenceManager.Instance.PreviousStep();
        }

        private void OnResetClicked()
        {
            if (WorkflowSequenceManager.Instance != null)
                WorkflowSequenceManager.Instance.ResetSequence();
        }

        private void OnExitClicked()
        {
            if (WorkflowSequenceManager.Instance != null)
                WorkflowSequenceManager.Instance.ExitApplication();
        }
    }
}
