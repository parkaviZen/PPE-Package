using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
public class HandInteractionObject 
{
    [System.Serializable]
    public enum Types
    {
        Interactable,
        Non_interactable
    }

    public Types Type;
    [Tooltip("Add all the events to follow. Animation events can also be called here")]
    public UnityEvent EventsToFollow;
    [Tooltip("Name of the animation to be played when item is dropped")]
    public string AnimToDropObject;
    [Tooltip("Will become true when the object is grabbed")]
    public bool ifGrabbed;
    [Tooltip("Will become true when the object has been dropped and is locked")]
    public bool droppedAndLocked;
}


[System.Serializable]
[HideInInspector]
//Completion checks will be written for now for animation events and grabbable events only
public class Task
{
    [HideInInspector]
    public string TaskName;
    [HideInInspector]
    public enum TypeOfInteraction
    {
        /*Animatable,
        Draggable,   */    
        None
    }
    [HideInInspector]
    [Tooltip("The draggable object with collider")]
    public Transform InteractableObject;
    [Tooltip("Initial Parent of grabbable object")]
    public Transform InitialParent;
    [HideInInspector]
    [Tooltip("Initial local position of grabbable object")]
    public Vector3 InitialLocalPosition;
    [HideInInspector]
    [Tooltip("Initial local position of grabbable object")]
    public Quaternion InitialLocalRotation;
    [HideInInspector]
    [Tooltip("Destination collider of Draggable object")]
    public Transform DestinationObject;
    [HideInInspector]
    [Tooltip("Animation to be played on trigger")]
    public string AnimationToBePlayed;
    [HideInInspector]
    [Tooltip("Text to be displayed for raycast")]
    public string CallOutText;
    [HideInInspector]
    [Tooltip("Animator of the object")]
    public Animator Objectanimator;

    [HideInInspector]
    [Header("Choose the Type of interaction required for trigger if any")]
    
    [Tooltip("Type of interaction to trigger event : Choose from the options below")]
    
    public TypeOfInteraction typeOfInteraction;

   
    [Tooltip("Animator of the object")]
    public string CurrentTaskName;
    [Tooltip("Practice recording: ID of this step in the module (empty = not a recorded step, e.g. language / guide screens)")]
    public string StepId;
    [Tooltip("Practice recording: step type, e.g. PPE Selection, Tool Selection, Task, Quiz")]
    public string StepType;
    [HideInInspector]
    [Tooltip("Add all the events to follow. Animation events can also be called here")]
    public UnityEvent EventsToFollow;
    [HideInInspector]
    [Tooltip("Will become true when triggered if any triggers are chosen above")]
    public bool TriggerCompleted;
    [HideInInspector]
    [Tooltip("Will become true when task is completed")]
    public bool TaskCompleted;
    [Tooltip("Debug of the task")]
    public string Debug;
}


