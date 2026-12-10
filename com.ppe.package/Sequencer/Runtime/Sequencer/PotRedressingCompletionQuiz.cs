using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PotRedressing
{
    /// <summary>
    /// End of the Pot Redressing training:
    ///   1. Completion checklist - the operator confirms every verification item (click = verified).
    ///   2. "MOVE TO QUIZ SECTION" becomes clickable when all items are verified.
    ///   3. MCQ quiz loaded from Resources/pot_redressing_mcq.json (question, options A-D, correct_answer).
    ///   4. Result: "Score: xx%  Status: PASS/FAIL" + Exit (Retry is offered on FAIL).
    /// All button listeners are added at runtime, so the Button OnClick lists in the scene stay empty.
    /// </summary>
    public class PotRedressingCompletionQuiz : MonoBehaviour
    {
        [Header("Completion checklist")]
        public GameObject completionPanel;
        public Button[] checklistButtons;
        public TMP_Text[] checklistLabels;
        public string[] checklistItems =
        {
            "Hood alignment",
            "Cover height maintained at 6-7 cm",
            "Gap making completed",
            "Channel made properly",
            "No side flame",
            "No loose tools",
            "No hard boulders left behind",
            "Housekeeping completed"
        };
        public Button moveToQuizButton;
        public TMP_Text checklistStatusText;

        [Header("Quiz")]
        public GameObject quizPanel;
        public string questionsResource = "pot_redressing_mcq";
        public bool removeDuplicateQuestions = true;
        [Range(0, 100)] public float passPercentage = 70f;
        public TMP_Text questionText;
        public TMP_Text progressText;
        public TMP_Text feedbackText;
        public GameObject answersRoot;
        public Button[] optionButtons;
        public TMP_Text[] optionLabels;
        public Button nextButton;
        public TMP_Text nextButtonLabel;
        public TMP_Text resultText;
        public Button retryButton;
        public Button exitButton;

        [Header("Audio (optional)")]
        public AudioClip checklistVO;
        public AudioClip quizVO;
        public AudioClip passVO;
        public AudioClip failVO;
        public AudioClip correctSFX;
        public AudioClip wrongSFX;

        [Header("Colours")]
        public Color optionNormal = Color.white;
        public Color optionCorrect = new Color(0.30f, 0.80f, 0.38f, 1f);
        public Color optionWrong = new Color(0.90f, 0.30f, 0.30f, 1f);

        [Serializable] public class McqOptions { public string A, B, C, D; }
        [Serializable] public class McqItem { public string question; public McqOptions options; public string correct_answer; }
        [Serializable] private class McqList { public McqItem[] items; }

        static readonly string[] Letters = { "A", "B", "C", "D" };
        readonly List<McqItem> questions = new List<McqItem>();
        bool[] verified;
        int current;
        int correctCount;
        bool answered;

        void Awake()
        {
            verified = new bool[checklistItems.Length];
            if (checklistButtons != null)
                for (int i = 0; i < checklistButtons.Length; i++)
                {
                    int idx = i;
                    if (checklistButtons[i] != null) checklistButtons[i].onClick.AddListener(() => VerifyItem(idx));
                }
            if (moveToQuizButton != null) moveToQuizButton.onClick.AddListener(OpenQuiz);
            if (optionButtons != null)
                for (int i = 0; i < optionButtons.Length; i++)
                {
                    int idx = i;
                    if (optionButtons[i] != null) optionButtons[i].onClick.AddListener(() => SelectOption(idx));
                }
            if (nextButton != null) nextButton.onClick.AddListener(NextQuestion);
            if (retryButton != null) retryButton.onClick.AddListener(RetryQuiz);
            if (exitButton != null) exitButton.onClick.AddListener(ExitTraining);
        }

        // ------------------------------------------------------------------ checklist
        /// <summary>Called by the Completion sequence after both hoods are closed.</summary>
        public void ShowChecklist()
        {
            // The checklist + quiz belong to Practice only; Training just ends with a completion card.
            if (!AluminiumPlant.Practice.PracticeSession.ActiveHere)
            {
                AluminiumPlant.Content.TrainingComplete.Show();
                return;
            }

            for (int i = 0; i < verified.Length; i++) verified[i] = false;
            for (int i = 0; i < checklistItems.Length; i++) RefreshItem(i);
            if (moveToQuizButton != null) moveToQuizButton.interactable = false;
            UpdateChecklistStatus();
            if (quizPanel != null) quizPanel.SetActive(false);
            if (completionPanel != null) completionPanel.SetActive(true);
            PlayVO(checklistVO);
        }

        public void VerifyItem(int index)
        {
            if (index < 0 || index >= verified.Length || verified[index]) return;
            verified[index] = true;
            RefreshItem(index);
            PlaySFX(correctSFX);
            UpdateChecklistStatus();
        }

        void RefreshItem(int i)
        {
            if (checklistLabels == null || i >= checklistLabels.Length || checklistLabels[i] == null) return;
            string item = AluminiumPlant.Content.Loc.T(checklistItems[i]);
            string tVerified = AluminiumPlant.Content.Loc.T("[VERIFIED]"), tClick = AluminiumPlant.Content.Loc.T("(click to verify)");
            checklistLabels[i].text = verified[i]
                ? $"<color=#58B947><b>[√]</b></color>  <color=#FFFFFF>{item}</color>  <color=#58B947><size=80%><b>{tVerified}</b></size></color>"
                : $"<color=#8FA3B8><b>[  ]</b></color>  <color=#D0D8E0>{item}</color>  <color=#F5E038><size=80%>{tClick}</size></color>";
            if (checklistButtons != null && i < checklistButtons.Length && checklistButtons[i] != null)
            {
                var cb = checklistButtons[i].colors; cb.disabledColor = cb.normalColor; checklistButtons[i].colors = cb;
                checklistButtons[i].interactable = !verified[i];
            }
        }

        void UpdateChecklistStatus()
        {
            int n = 0;
            foreach (bool v in verified) if (v) n++;
            bool all = n == verified.Length;
            if (moveToQuizButton != null) moveToQuizButton.interactable = all;
            if (checklistStatusText != null)
                checklistStatusText.text = all
                    ? AluminiumPlant.Content.Loc.T("All items verified. Move to the quiz section.")
                    : AluminiumPlant.Content.Loc.TF("Before completion, verify every item ({0} / {1} verified).", n, verified.Length);
        }

        // ------------------------------------------------------------------ quiz
        public void OpenQuiz()
        {
            if (completionPanel != null) completionPanel.SetActive(false);
            if (quizPanel != null) quizPanel.SetActive(true);
            LoadQuestions();
            current = 0; correctCount = 0;
            SetResultMode(false);
            PlayVO(quizVO);
            ShowQuestion();
        }

        void LoadQuestions()
        {
            questions.Clear();
            TextAsset ta = Resources.Load<TextAsset>(questionsResource);
            if (ta == null) { Debug.LogError($"[Quiz] Resources/{questionsResource}.json not found"); return; }
            string json = ta.text.Trim();
            if (json.StartsWith("[")) json = "{\"items\":" + json + "}";
            McqList list = JsonUtility.FromJson<McqList>(json);
            if (list == null || list.items == null) { Debug.LogError("[Quiz] could not parse questions"); return; }
            var seen = new HashSet<string>();
            foreach (var q in list.items)
            {
                if (q == null || string.IsNullOrEmpty(q.question) || q.options == null) continue;
                string key = q.question.Trim().ToLowerInvariant();
                if (removeDuplicateQuestions && !seen.Add(key)) continue;
                questions.Add(q);
            }
        }

        void ShowQuestion()
        {
            answered = false;
            if (questions.Count == 0) { ShowResult(); return; }
            McqItem q = questions[current];
            if (progressText != null) progressText.text = AluminiumPlant.Content.Loc.TF("Question {0} / {1}", current + 1, questions.Count);
            if (questionText != null) questionText.text = "Q" + (current + 1) + ". " + AluminiumPlant.Content.Loc.T(q.question);
            string[] opts = { AluminiumPlant.Content.Loc.T(q.options.A), AluminiumPlant.Content.Loc.T(q.options.B), AluminiumPlant.Content.Loc.T(q.options.C), AluminiumPlant.Content.Loc.T(q.options.D) };
            for (int i = 0; i < optionButtons.Length; i++)
            {
                bool has = i < opts.Length && !string.IsNullOrEmpty(opts[i]);
                optionButtons[i].gameObject.SetActive(has);
                optionButtons[i].interactable = true;
                SetButtonColor(optionButtons[i], optionNormal);
                if (optionLabels != null && i < optionLabels.Length && optionLabels[i] != null)
                    optionLabels[i].text = has ? $"<b>{Letters[i]}.</b>  {opts[i]}" : "";
            }
            if (feedbackText != null) feedbackText.text = AluminiumPlant.Content.Loc.T("Select the correct answer.");
            if (nextButton != null) nextButton.gameObject.SetActive(false);
            if (questionVoiceRoutine != null) StopCoroutine(questionVoiceRoutine);
            questionVoiceRoutine = StartCoroutine(SpeakQuestion(current));
        }

        Coroutine questionVoiceRoutine;

        /// <summary>Reads the question and its options aloud (voice line "PotQuiz_Q{n}" in the JSON, any language).</summary>
        IEnumerator SpeakQuestion(int index)
        {
            float wait = 0.2f;
            if (index == 0 && quizVO != null)
            {
                AudioClip intro = AluminiumPlant.Content.Voice.Resolve(quizVO);
                if (intro != null) wait = intro.length + 0.4f;   // let the quiz introduction finish first
            }
            yield return new WaitForSeconds(wait);
            if (index != current || answered || quizPanel == null || !quizPanel.activeInHierarchy) yield break;
            AudioClip clip = AluminiumPlant.Content.Voice.ResolveKey("PotQuiz_Q" + (index + 1));
            if (clip != null && SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.PlayVoiceOverAlways(clip);
        }

        public void SelectOption(int index)
        {
            if (answered || questions.Count == 0) return;
            answered = true;
            McqItem q = questions[current];
            int correct = Array.IndexOf(Letters, (q.correct_answer ?? "").Trim().ToUpperInvariant());
            bool ok = index == correct;
            if (ok) correctCount++;
            for (int i = 0; i < optionButtons.Length; i++)
            {
                optionButtons[i].interactable = false;
                if (i == correct) SetButtonColor(optionButtons[i], optionCorrect);
                else if (i == index) SetButtonColor(optionButtons[i], optionWrong);
            }
            string correctText = correct >= 0 && optionLabels != null && correct < optionLabels.Length ? $"{Letters[correct]}" : q.correct_answer;
            if (feedbackText != null)
                feedbackText.text = ok
                    ? AluminiumPlant.Content.Loc.T("<color=#58B947><b>Correct!</b></color>")
                    : AluminiumPlant.Content.Loc.TF("<color=#E84C4C><b>Incorrect.</b></color>  Correct answer: <b>{0}</b>", correctText);
            if (!ok) AluminiumPlant.Practice.PracticeRecorder.Mistake("Quiz question " + (current + 1));   // Practice record
            PlaySFX(ok ? correctSFX : wrongSFX);
            if (nextButton != null)
            {
                nextButton.gameObject.SetActive(true);
                if (nextButtonLabel != null) nextButtonLabel.text = AluminiumPlant.Content.Loc.T(current + 1 < questions.Count ? "NEXT QUESTION  ➔" : "SHOW RESULT  ➔").Replace("➔", "").Trim();   // the arrow glyph is not in the font (square box)
            }
        }

        public void NextQuestion()
        {
            if (!answered) return;
            current++;
            if (current < questions.Count) ShowQuestion();
            else if (AluminiumPlant.Practice.PracticeSession.ActiveHere) GoToReport();   // Practice: straight to the report (no score page)
            else ShowResult();
        }

        /// <summary>Practice: the quiz is over - the record is saved and the report is shown (instead of the score page).</summary>
        void GoToReport()
        {
            SetResultMode(true);
            if (resultText != null) resultText.gameObject.SetActive(false);
            if (exitButton != null) exitButton.gameObject.SetActive(false);
            HideQuizPanel();
            if (SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.FinishPractice();   // saves practice.json and shows the report
            AluminiumPlant.Content.TrainingComplete.ShowPracticeEnd();
        }

        void ShowResult()
        {
            int total = Mathf.Max(1, questions.Count);
            float pct = 100f * correctCount / total;
            bool pass = pct >= passPercentage;
            SetResultMode(true);
            if (questionText != null) questionText.text = AluminiumPlant.Content.Loc.T("Pot Redressing Assessment Result");
            if (progressText != null) progressText.text = AluminiumPlant.Content.Loc.TF("{0} / {1} correct", correctCount, questions.Count);
            if (resultText != null)
                resultText.text = AluminiumPlant.Content.Loc.TF("Score: <b>{0}%</b>\nStatus: ", Mathf.RoundToInt(pct)) +
                                  (pass ? AluminiumPlant.Content.Loc.T("<color=#58B947><b>PASS</b></color>") : AluminiumPlant.Content.Loc.T("<color=#E84C4C><b>FAIL</b></color>"));
            if (feedbackText != null)
                feedbackText.text = pass
                    ? AluminiumPlant.Content.Loc.T("Well done. You have completed the Pot Redressing training.")
                    : AluminiumPlant.Content.Loc.TF("Pass mark is {0}%. Review the procedure and retry the quiz.", Mathf.RoundToInt(passPercentage));
            if (retryButton != null) retryButton.gameObject.SetActive(!pass);
            PlayVO(pass ? passVO : failVO);
            if (pass && AluminiumPlant.Practice.PracticeSession.ActiveHere) StartCoroutine(AskModeSelectAfterPass());
        }

        /// <summary>Practice finished: after the result has been shown (and the pass message spoken) ask to return to Mode Select.</summary>
        IEnumerator AskModeSelectAfterPass()
        {
            float wait = 3f;
            if (passVO != null) { var c = AluminiumPlant.Content.Voice.Resolve(passVO); if (c != null) wait = c.length + 1.5f; }
            yield return new WaitForSeconds(wait);
            if (SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.FinishPractice();   // saves practice.json and shows the report
            AluminiumPlant.Content.TrainingComplete.ShowPracticeEnd();
        }

        /// <summary>The quiz is over: its whole panel (the screen directly under the Canvas) is switched off so nothing of it stays behind the report.</summary>
        void HideQuizPanel()
        {
            if (quizPanel != null) quizPanel.SetActive(false);
            if (completionPanel != null) completionPanel.SetActive(false);
        }

        void SetResultMode(bool result)
        {
            if (answersRoot != null) answersRoot.SetActive(!result);
            if (resultText != null) resultText.gameObject.SetActive(result);
            if (exitButton != null) exitButton.gameObject.SetActive(result);
            if (retryButton != null) retryButton.gameObject.SetActive(false);
            if (nextButton != null) nextButton.gameObject.SetActive(false);
        }

        public void RetryQuiz() { AluminiumPlant.Practice.PracticeRecorder.RetryStep(); OpenQuiz(); }

        public void ExitTraining()
        {
            // Practice complete: ask whether to go back to the mode selection (or exit)
            if (AluminiumPlant.Practice.PracticeSession.ActiveHere)
            {
                if (SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.FinishPractice();
                AluminiumPlant.Content.TrainingComplete.ShowPracticeEnd();
                return;
            }
            PlayerPrefs.SetInt("Module", 0);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ helpers
        static void SetButtonColor(Button b, Color c)
        {
            if (b == null) return;
            var g = b.targetGraphic;
            if (g != null) g.color = c;
            var cb = b.colors; cb.disabledColor = Color.white; b.colors = cb;   // keep feedback colour visible while locked
        }

        static void PlayVO(AudioClip clip)
        {
            if (clip != null && SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.PlayVoiceOverAlways(clip);
        }

        static void PlaySFX(AudioClip clip)
        {
            if (clip != null && SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.PlaySFX(clip);
        }
    }
}
