using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using AluminiumPlant.Content;
using AluminiumPlant.Practice;

namespace AluminiumPlant.PotRedressing
{
    /// <summary>
    /// Practice only: the five tools of the "ToolsSelection" sequence can be picked in ANY order (like the PPE list),
    /// instead of one after the other. All five are selectable at the start; a tool that is already picked can not be
    /// enabled again by the next task; the hint shows a tools checklist; the collected-tools cards are listed in pick order.
    /// Nothing else changes: the sequence still moves on once five picks are done.
    /// </summary>
    public class FreeToolSelection : MonoBehaviour
    {
        [Serializable]
        public class ToolEntry
        {
            public global::PotRedressing.SequencerInteractable interactable;   // the tool on the rack
            public string displayName;                                         // English name (also the card name)
            public AudioClip voice;                                            // its training narration (used by the hint)
            [NonSerialized] public bool picked;
            [NonSerialized] public int order;
            [NonSerialized] public RectTransform card;
        }

        public string sequenceName = "ToolsSelection";
        public ToolEntry[] tools = new ToolEntry[0];

        public const string TitleEn = "Select Your Tools";
        public const string DescriptionEn = "Pick up each tool from the rack. You can choose them in any order.";

        public static FreeToolSelection Instance;
        bool started;
        int pickCount;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>True while the learner is in the tool selection of the Practice scene.</summary>
        public static bool Active
        {
            get
            {
                var i = Instance;
                if (i == null || !PracticeSession.ActiveHere) return false;
                var h = SequenceHandler.instance;
                return h != null && h.currentSequence >= 0 && h.currentSequence < h.sequenceList.Count
                       && h.sequenceList[h.currentSequence].name == i.sequenceName;
            }
        }

        public static string Title { get { return Loc.T(TitleEn); } }
        public static string Description { get { return Loc.T(DescriptionEn); } }

        // ------------------------------------------------------------------ queries / hooks
        ToolEntry Find(global::PotRedressing.SequencerInteractable s)
        {
            foreach (var t in tools) if (t != null && t.interactable == s) return t;
            return null;
        }

        /// <summary>The next task tries to enable a tool: not when it was picked already.</summary>
        public static bool IsPicked(GameObject go)
        {
            var i = Instance;
            if (i == null || go == null || !Active) return false;
            foreach (var t in i.tools) if (t != null && t.picked && t.interactable != null && t.interactable.gameObject == go) return true;
            return false;
        }

        /// <summary>Called by SequencerInteractable when a (correct) interaction happens.</summary>
        public static void NotifyPicked(global::PotRedressing.SequencerInteractable s)
        {
            var i = Instance;
            if (i == null || !Active) return;
            var e = i.Find(s);
            if (e == null || e.picked) return;
            e.picked = true;
            e.order = ++i.pickCount;
            PracticeSession.StepVoice = NextVoice();
        }

        /// <summary>Narration of the first tool that is still to be picked (the hint speaks it).</summary>
        public static AudioClip NextVoice()
        {
            var i = Instance;
            if (i == null) return null;
            foreach (var t in i.tools) if (t != null && !t.picked && t.voice != null) return Voice.Resolve(t.voice);
            return null;
        }

        /// <summary>Hint checklist: a tick for every tool that has been picked.</summary>
        public static string BuildChecklist()
        {
            var i = Instance;
            if (i == null) return null;
            var sb = new StringBuilder();
            foreach (var t in i.tools)
            {
                if (t == null) continue;
                string name = Loc.T(t.displayName);
                sb.AppendLine(t.picked
                    ? "<color=#58B947><b>[ √ ]</b></color>  " + name
                    : "<color=#8FA3B8>[     ]</color>  " + name);
            }
            return sb.Length == 0 ? null : sb.ToString().TrimEnd();
        }

        // ------------------------------------------------------------------ behaviour
        void Start()
        {
            Transform container = null;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas) continue;
                container = c.transform.Find("Screen3_Tools/HUD_CornerCard/CardsContainer");
                if (container != null) break;
            }
            if (container == null) return;

            // Collected Tools list: cards stack one under the other from the top (fixed gap) instead of being
            // spread over the whole panel height when only a few are collected.
            var vlg = container.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.childForceExpandHeight = false;
                vlg.childControlHeight = false;
                vlg.childAlignment = TextAnchor.UpperCenter;
                vlg.spacing = 14f;
            }
            foreach (var t in tools)
            {
                if (t == null) continue;
                var card = container.Find(t.displayName);
                if (card != null) t.card = card as RectTransform;
            }
        }

        void Update()
        {
            bool act = Active;
            if (act && !started)
            {
                started = true; pickCount = 0;
                foreach (var t in tools) if (t != null) { t.picked = false; t.order = 0; }
                foreach (var t in tools) if (t != null && t.interactable != null) t.interactable.SetActiveInteractable(true);   // every tool can be picked now
                PracticeSession.StepVoice = NextVoice();
            }
            else if (!act && started) started = false;

            if (act) RestackCards();
        }

        /// <summary>Collected cards are listed from the top in the order they were picked (no gaps).</summary>
        void RestackCards()
        {
            var picked = new List<ToolEntry>();
            foreach (var t in tools) if (t != null && t.picked && t.card != null) picked.Add(t);
            picked.Sort((a, b) => a.order.CompareTo(b.order));
            // the container is a VerticalLayoutGroup: the sibling order is the list order
            for (int r = 0; r < picked.Count; r++)
                if (picked[r].card.GetSiblingIndex() != r) picked[r].card.SetSiblingIndex(r);
        }
    }
}
