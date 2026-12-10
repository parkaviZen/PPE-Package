using System.Collections;
using System.Collections.Generic;
using UnityEngine;



[System.Serializable]
public class Sequence : MonoBehaviour
{
    public string SequenceName;
    [Tooltip("Practice recording: ID of this step in the module (empty = not a recorded step). The whole Sequence is one step.")]
    public string StepId;
    [Tooltip("Practice recording: name shown in the report, e.g. Hood Opening")]
    public string StepName;
    [Tooltip("Practice recording: step type, e.g. Tool Selection, Task, Quiz")]
    public string StepType;
    [Tooltip("Create Tasks for sequence")]
    public List<Task> TaskList = new List<Task>();
    
}
