using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace InteractiveSequenceToolkit.Core
{
    public enum StepCompletionType
    {
        InteractWithItem,      // Click / Equip / Select specific item(s)
        PlaceInDropZone,       // Drag & Drop / Snap into target zone
        TimerDelay,            // Auto-advance after duration
        CustomEventTrigger,    // Triggered externally by code or custom event
        ManualConfirm          // User clicks Continue/Next button
    }

    [System.Serializable]
    public class SequenceStep
    {
        [Header("Step Identification")]
        [Tooltip("Unique ID or key for this step.")]
        public string stepId = "step_1";

        [Tooltip("Title shown in the UI.")]
        public string title = "Step 1";

        [TextArea(2, 4)]
        [Tooltip("Detailed instructions displayed to the user.")]
        public string description = "Perform the required action to complete this step.";

        [Header("Completion Criteria")]
        [Tooltip("How this step gets completed.")]
        public StepCompletionType completionType = StepCompletionType.InteractWithItem;

        [Tooltip("Interactable item(s) required for this step (if completion type is InteractWithItem).")]
        public List<InteractableItem> requiredItems = new List<InteractableItem>();

        [Tooltip("Target drop zone (if completion type is PlaceInDropZone).")]
        public GhostDropZone targetDropZone;

        [Tooltip("Time in seconds to wait if completion type is TimerDelay.")]
        public float delayDuration = 3f;

        [Header("Audio & Narration (Optional)")]
        [Tooltip("Audio clip / voiceover to play when entering this step.")]
        public AudioClip voiceoverClip;

        [Tooltip("If true, the step automatically advances when the voiceover audio finishes playing.")]
        public bool advanceAfterAudio = false;

        [Header("Ghost / Highlight Object (Optional)")]
        [Tooltip("Ghost or indicator object to enable during this step.")]
        public GameObject stepIndicatorObject;

        [Header("Events")]
        [Tooltip("Invoked when this step starts.")]
        public UnityEvent onStepEnter;

        [Tooltip("Invoked when this step is successfully completed.")]
        public UnityEvent onStepComplete;

        [HideInInspector]
        public bool isCompleted = false;

        /// <summary>
        /// Checks if a given item matches any required item for this step.
        /// </summary>
        public bool IsMatchingItem(InteractableItem item)
        {
            if (item == null) return false;
            if (requiredItems.Contains(item)) return true;
            if (item.equipAs != null && requiredItems.Contains(item.equipAs)) return true;   // duplicate of a required PPE

            // Fallback matching by Item ID or Item Name
            foreach (var req in requiredItems)
            {
                if (req != null && !string.IsNullOrEmpty(req.itemId) && req.itemId.Equals(item.itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
