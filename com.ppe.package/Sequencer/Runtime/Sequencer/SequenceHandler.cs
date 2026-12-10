using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SequenceHandler : MonoBehaviour
{
    public static SequenceHandler instance;
    [Tooltip("Practice recording: name of the module as written to practice.json")]
    public string moduleName = "";
    [Tooltip("Practice hint button: the object(s) of the step pulse when the hint is clicked (on in the practice room, off in PPE).")]
    public bool hintHighlight = true;
    [Tooltip("A wrong item that is clicked turns red / see-through for 1.5 s. Off = the wrong object stays visible as it is (PPE).")]
    public bool wrongItemRedFlash = true;
    public bool autostart = false;

    [Tooltip("The sequence list is referred from the scriptable objects here.")]
    public List<Sequence> sequenceList = new List<Sequence>();
    [SerializeField]
    public int currentSequence, currentTask;
    public bool WaitForTrigger;
    public bool isSequenceMode;
    public bool lockSequence = false;

    public void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
    }
    public void Start()
    {
        //if (autostart)
            Init();
    }
    public void DelayedStart(float s)
    {
        Invoke(nameof(Init), s);
    }

    public void Init()
    {
        currentSequence = 0;
        currentTask = 0;
        //if (isSequenceMode)
            NextTask();
    }

    [Tooltip("The next task / step only starts after the narration that is playing has finished.")]
    public bool waitForNarration = true;

    [Tooltip("Seconds to wait after a narration ends before the next step starts.")]
    public float pauseAfterNarration = 0.4f;

    // A task only ends after the narration that is playing has been spoken to the end.
    public void TaskCompleted()
    {
        var helper = SequenceHelperFunctions.instance;
        if (waitForNarration && helper != null && helper.IsNarrating)
        {
            StartCoroutine(CompleteAfterNarration(helper));
            return;
        }
        CompleteTaskNow();
    }

    private IEnumerator CompleteAfterNarration(SequenceHelperFunctions helper)
    {
        yield return new WaitUntil(() => !helper.IsNarrating);
        if (pauseAfterNarration > 0f) yield return new WaitForSeconds(pauseAfterNarration);
        // a new narration may have been started meanwhile (e.g. by an event): let it finish too
        while (helper.IsNarrating) yield return null;
        CompleteTaskNow();
    }

    private void CompleteTaskNow()
    {
        AluminiumPlant.Practice.PracticeSession.OnProgress();
        if (currentTask < sequenceList[currentSequence].TaskList.Count)
        {
            AluminiumPlant.Practice.PracticeRecorder.OnTaskComplete(sequenceList[currentSequence].TaskList[currentTask]);
            sequenceList[currentSequence].TaskList[currentTask].TaskCompleted = true;
            Debug.Log("Current task num : " + currentTask + " completed by " + gameObject.name);
            currentTask++;
        }
        NextTask();
    }

    public void CurrentTaskCompleted()
    {
        AluminiumPlant.Practice.PracticeSession.OnProgress();
        if (currentTask < sequenceList[currentSequence].TaskList.Count)
        {
            sequenceList[currentSequence].TaskList[currentTask].TaskCompleted = true;
            currentTask++;
        }
    }

    /*public void SkipSequence()
    {
        for (int i = 0; i < sequenceList[currentSequence].TaskList.Count; i++)
        {
            sequenceList[currentSequence].TaskList[i].TaskCompleted = true;
        }
        currentTask = sequenceList[currentSequence].TaskList.Count;
        lockSequence = true;
        this.GetComponent<AudioSource>().Stop();
    }*/

    public void SkipSequence()
    {
        // Complete all remaining tasks in current sequence
        for (int i = 0; i < sequenceList[currentSequence].TaskList.Count; i++)
        {
            sequenceList[currentSequence].TaskList[i].TaskCompleted = true;
            sequenceList[currentSequence].TaskList[i].TriggerCompleted = true;
        }

        // Stop audio if available
        AudioSource audioSource = GetComponent<AudioSource>();
        if (audioSource != null)
        {
            audioSource.Stop();
        }

        Debug.Log("Skipping Sequence : " + currentSequence);

        // Move directly to next sequence
        currentSequence++;

        if (currentSequence >= sequenceList.Count)
        {
            Debug.Log("All sequences completed.");
            return;
        }

        currentTask = 0;

        // Start next sequence
        NextTask();
    }

    public void SequenceSelect(int n)
    {
        currentSequence = n;
        currentTask = 0;
        NextTask();
    }

    public void NextTask()
    {
        Debug.Log(currentSequence.CompareTo(currentTask));
        if (currentTask == 0 && currentSequence >= 0 && currentSequence < sequenceList.Count)
        {
            AluminiumPlant.Practice.PracticeRecorder.OnSequenceStart(sequenceList[currentSequence], moduleName);
            // the completion screen (completed panel / checklist) is shown alone: the working panels are switched off
            string seqName = sequenceList[currentSequence].SequenceName;
            if (!string.IsNullOrEmpty(seqName) && seqName.IndexOf("complet", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Practice / PPE scenes have their own completed panel + checklist: the working panels go off.
                // Pot Redressing Training shows the completed message as a card (then the mode selection card with Exit).
                if (AluminiumPlant.Practice.PracticeSession.ActiveHere || SequenceHelperFunctions.SceneHasCompletionPanel()) SequenceHelperFunctions.HideWorkingPanels();
                else if (SequenceHelperFunctions.instance != null) SequenceHelperFunctions.instance.ShowTrainingCompletedPanel();
            }
        }
        if (currentTask >= sequenceList[currentSequence].TaskList.Count)
        {
            if (!lockSequence)
            {
                NextSequence();
            }
            else
            {
                Debug.Log("Sequence is locked. Not moving to next sequence");
            }
            return;
        }

        switch (sequenceList[currentSequence].TaskList[currentTask].typeOfInteraction)
        {
            case Task.TypeOfInteraction.None:
                WaitForTrigger = false;
                break;
            default:
                break;
        }

        if (!WaitForTrigger)
        {
            AluminiumPlant.Practice.PracticeRecorder.OnTaskStart(sequenceList[currentSequence].TaskList[currentTask], moduleName);
            sequenceList[currentSequence].TaskList[currentTask].EventsToFollow.Invoke();
        }
    }

    private void PlayCurrentTask()
    {
        if (currentSequence >= 0 && currentSequence < sequenceList.Count &&
            currentTask >= 0 && currentTask < sequenceList[currentSequence].TaskList.Count)
        {
            Debug.Log($"Playing task {currentTask} in sequence {currentSequence}");

            switch (sequenceList[currentSequence].TaskList[currentTask].typeOfInteraction)
            {
                case Task.TypeOfInteraction.None:
                    WaitForTrigger = false;
                    break;
                default:
                    break;
            }

            if (!WaitForTrigger)
            {
                sequenceList[currentSequence].TaskList[currentTask].EventsToFollow.Invoke();
            }
        }
        else
        {
            Debug.LogWarning($"Attempted to play invalid task: Sequence {currentSequence}, Task {currentTask}");
        }
    }

    public void NextSequence()
    {
        if (currentSequence >= 0 && currentSequence < sequenceList.Count)
            AluminiumPlant.Practice.PracticeRecorder.OnSequenceComplete(sequenceList[currentSequence]);
        currentSequence++;
        if (currentSequence >= sequenceList.Count)
        {
            return;
        }
        currentTask = 0;
        NextTask();
    }

    public void PreviousSequence()
    {
        currentSequence--;
        if (currentSequence < 0)
        {
            return;
        }
        currentTask = 0;
        NextTask();
    }

    public void ReloadSequence()
    {
        if (currentSequence >= 0 && currentSequence < sequenceList.Count)
        {
            currentTask = 0;
            Debug.Log("Reload Sequence" + currentSequence);
            PlayCurrentTask();
        }
    }

    public void TriggerForTaskDone()
    {
        switch (sequenceList[currentSequence].TaskList[currentTask].typeOfInteraction)
        {
            case Task.TypeOfInteraction.None:
                WaitForTrigger = false;
                break;
            default:
                break;

        }
        sequenceList[currentSequence].TaskList[currentTask].TriggerCompleted = true;

        sequenceList[currentSequence].TaskList[currentTask].EventsToFollow.Invoke();

        WaitForTrigger = false;
    }

    public void LoadScene(string name)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(name);
    }

    public void ApplicationExit()
    {
        Application.Quit();
    }
}