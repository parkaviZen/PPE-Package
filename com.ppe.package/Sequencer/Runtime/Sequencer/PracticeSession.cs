using UnityEngine;
using UnityEngine.SceneManagement;

namespace AluminiumPlant.Practice
{
    /// <summary>
    /// Tracks whether the app is in Practice mode and stores the current step's training text,
    /// which becomes the hint. In Practice the on-screen step instructions are masked: the learner
    /// only sees them when they ask for a hint.
    /// </summary>
    public static class PracticeSession
    {
        public const string PracticeScene = "PotRedressing-Practice";
        const string ModeScene = "ModeSelect";

        /// <summary>Set by the mode-select screen (true for Practice, false for Training).</summary>
        public static bool IsPractice;

        /// <summary>Current step text from the training flow (used as the hint).</summary>
        public static string StepTitle = "";
        public static string StepDescription = "";
        /// <summary>Changes every time a new step starts; the hint system restarts its timers on change.</summary>
        public static int StepStamp;

        /// <summary>Practice scenes. Training scenes (PPE, Seq-Pot(PC)) are never practice, whatever the flag says.</summary>
        public const string PracticePpeScene = "PPE-Practice";

        public static bool ActiveHere
        {
            get
            {
                string n = SceneManager.GetActiveScene().name;
                // any scene named "<Module>-Practice" (the Training Module Builder uses this naming); the two existing names also end with it
                return n == PracticeScene || n == PracticePpeScene || n.EndsWith("-Practice");
            }
        }

        /// <summary>Training narration of the current step. In Practice it is not played automatically; the hint plays it.</summary>
        public static AudioClip StepVoice;

        public static void ResetStep()
        {
            StepTitle = ""; StepDescription = ""; StepStamp = 0; StepVoice = null; voiceSeq = -1;
        }

        /// <summary>Practice: keeps the step's training narration for the hint. Returns true when the caller must NOT play it.</summary>
        static int voiceSeq = -1;

        static int CurrentSeq()
        {
            return SequenceHandler.instance != null ? SequenceHandler.instance.currentSequence : -1;
        }

        /// <summary>True once the Completion sequence (end message, checklist, quiz) has started.</summary>
        public static bool AtCompletion { get { return InCompletion(); } }

        static bool IsInstructionSequence()
        {
            var h = SequenceHandler.instance;
            if (h == null || h.currentSequence < 0 || h.currentSequence >= h.sequenceList.Count) return false;
            string n = h.sequenceList[h.currentSequence].name;
            return n == "ControllerGuide" || n == "About" || n == "Completion";
        }

        static bool InCompletion()
        {
            var h = SequenceHandler.instance;
            return h != null && h.currentSequence >= 0 && h.currentSequence < h.sequenceList.Count
                   && h.sequenceList[h.currentSequence].name == "Completion";
        }

        public static bool HoldVoice(AudioClip clip)
        {
            if (!ActiveHere) return false;
            if (IsInstructionSequence()) return false;   // welcome / controls / about / end message are instructions: always spoken
            if (AluminiumPlant.PotRedressing.FreeToolSelection.Active)
            {   // tools can be picked in any order: the hint speaks the first tool still to pick
                StepVoice = AluminiumPlant.PotRedressing.FreeToolSelection.NextVoice(); voiceSeq = CurrentSeq();
                return true;
            }
            if (clip != null) { StepVoice = clip; voiceSeq = CurrentSeq(); }
            return true;
        }

        public static void OnStepTitle(string title)
        {
            StepTitle = AluminiumPlant.PotRedressing.FreeToolSelection.Active ? AluminiumPlant.PotRedressing.FreeToolSelection.Title : (title ?? "");
            // a step made of several tasks keeps its narration for the hint; a new sequence drops the old one
            if (voiceSeq != CurrentSeq()) StepVoice = null;
        }

        public static void OnStepDescription(string desc)
        {
            string d = AluminiumPlant.PotRedressing.FreeToolSelection.Active ? AluminiumPlant.PotRedressing.FreeToolSelection.Description : (desc ?? "");
            if (d != StepDescription) StepVoice = null;   // a new step never inherits the previous step's narration (it is re-held right after)
            StepDescription = d;
            StepStamp++;
        }

        /// <summary>Increases whenever the learner does something / a task completes. The hint closes and its timers restart.</summary>
        /// <summary>Increases on every wrong pick (tool or PPE): the hint button glows, nothing in the scene is highlighted.</summary>
        public static int WrongStamp;
        public static void OnWrongPick(string item = null) { WrongStamp++; PracticeRecorder.WrongPick(item); }

        public static int ProgressStamp;
        public static void OnProgress() { ProgressStamp++; }

        public static string MaskTitle(string original)
        {
            return ActiveHere ? AluminiumPlant.Content.Loc.T("Practice Task") : original;
        }

        public static string MaskDescription(string original)
        {
            return ActiveHere ? AluminiumPlant.Content.Loc.T("Complete this task on your own.\nStuck? Tap the bulb for a hint.") : original;
        }
    }
}
