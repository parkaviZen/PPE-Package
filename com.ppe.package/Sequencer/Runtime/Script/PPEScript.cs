using System.Collections.Generic;
using InteractiveSequenceToolkit.Core;

namespace AluminiumPlant.PPE
{
    /// <summary>
    /// ===========================================================================================
    ///  PPE SCRIPT  -  the ONE place to edit the PPE training words.
    /// ===========================================================================================
    ///  Each row below is one PPE step:
    ///
    ///     Line( "PPE_01_EquipHelmet",             <- audio clip name of the step (do NOT change)
    ///           "Step 1: Equip Safety Helmet",    <- TITLE      shown on screen
    ///           "Locate and click ...",           <- ON-SCREEN  instruction shown under the title
    ///           "Inspect the cabinet ..." )       <- AUDIO      the exact words that are spoken
    ///
    ///  HOW TO CHANGE SOMETHING
    ///   * Change a title / on-screen text / audio words in quotes, save, press Play. Nothing else to do.
    ///   * Audio: the new words are spoken by the built-in voice (TTS). The new audio file is made the next
    ///     time a language is selected (same as the other voice lines). Until it exists, the old recorded
    ///     clip plays.
    ///   * Leave a text as "" to keep what is already set in the scene / language file.
    ///   * English only. Hindi / Odia keep their own text in StreamingAssets/Content/hi.json / or.json.
    ///
    ///  The PPE Manager (WorkflowSequenceManager, "Use PPE Script" ticked) reads this table when the scene
    ///  starts. Steps are matched by their audio clip name, so re-ordering steps in the scene is fine.
    /// </summary>
    public static class PPEScript
    {
        public sealed class Line
        {
            public readonly string Id, Title, OnScreen, Audio;
            public Line(string id, string title, string onScreen, string audio)
            { Id = id; Title = title; OnScreen = onScreen; Audio = audio; }
        }

        // ------------------------------------------------------------------------------------
        //  EDIT HERE  -  the 9 PPE steps
        // ------------------------------------------------------------------------------------
        public static readonly Line[] Steps =
        {
            new Line("PPE_01_EquipHelmet",
                "Step 1: Equip Safety Helmet",
                "Locate and click on the industrial safety helmet on the cabinet shelf.",
                "Inspect the cabinet shelves and select the standard safety helmet."),

            new Line("PPE_02_EquipShoes",
                "Step 2: Equip Safety Shoes",
                "Select the heat-resistant industrial safety shoes on the lower rack.",
                "Select the heat-resistant industrial safety shoes on the lower rack."),

            new Line("PPE_03_EquipFaceShield",
                "Step 3: Equip Face Shield",
                "Select the face shield to protect against radiant heat.",
                "Select the face shield to protect against radiant heat."),

            new Line("PPE_04_EquipDustMask",
                "Step 4: Equip Dust Mask",
                "Select the particulate dust mask respirator.",
                "Select the particulate dust mask respirator."),

            new Line("PPE_05_EquipGloves",
                "Step 5: Equip Gloves",
                "Select the heavy-duty thermal heat-resistant gloves.",
                "Select the heavy-duty thermal heat-resistant gloves."),

            new Line("PPE_06_EquipSafetyGoggles",
                "Step 6: Equip Safety Goggles",
                "Select the safety goggles for close eye protection.",
                "Select the safety goggles for close eye protection."),

            new Line("PPE_07_EquipBalaclava",
                "Step 7: Equip Balaclava",
                "Select the flame-retardant balaclava hood.",
                "Select the flame-retardant balaclava hood."),

            new Line("PPE_08_EquipAluSafe",
                "Step 8: Equip Alu Safe Coat",
                "Select the aluminized thermal protection Alu Safe coat.",
                "Select the aluminized thermal protection Alu Safe coat."),

            new Line("PPE_09_EquipLegGuard",
                "Step 9: Equip Leg Guard",
                "Select the thermal leg guard protection.",
                "Select the thermal leg guard protection."),
        };

        // ------------------------------------------------------------------------------------
        //  EDIT HERE  -  end of the PPE module (completion message + its audio)
        // ------------------------------------------------------------------------------------
        public const string CompleteAudioId = "PPE_11_Complete";
        public const string CompleteMessage =
            "All mandatory Personal Protective Equipment items have been properly equipped and verified. Now you are to move to the workplace.";
        public const string CompleteAudio =
            "All mandatory Personal Protective Equipment items have been properly equipped and verified. Now you are to move to the workplace.";

        // ------------------------------------------------------------------------------------
        //  Engine (no need to edit below)
        // ------------------------------------------------------------------------------------
        static Dictionary<string, Line> byId;

        public static bool TryGet(string id, out Line line)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, Line>();
                foreach (var l in Steps) if (l != null && !string.IsNullOrEmpty(l.Id)) byId[l.Id] = l;
            }
            line = null;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out line);
        }

        /// <summary>Puts the title / on-screen text of every step, and the completion message, on the manager.</summary>
        public static void ApplyTo(WorkflowSequenceManager manager)
        {
            if (manager == null) return;
            int applied = 0;
            if (manager.sequenceSteps != null)
            {
                foreach (var step in manager.sequenceSteps)
                {
                    if (step == null || step.voiceoverClip == null) continue;
                    Line l;
                    if (!TryGet(step.voiceoverClip.name, out l)) continue;
                    if (!string.IsNullOrWhiteSpace(l.Title)) step.title = l.Title;
                    if (!string.IsNullOrWhiteSpace(l.OnScreen)) step.description = l.OnScreen;
                    applied++;
                }
            }
            if (!string.IsNullOrWhiteSpace(CompleteMessage)) manager.completionMessage = CompleteMessage;
            UnityEngine.Debug.Log("[PPEScript] Applied title / text to " + applied + " of " + (manager.sequenceSteps == null ? 0 : manager.sequenceSteps.Count) + " PPE steps.");
        }

        /// <summary>Called by Loc for English: the spoken words of this script replace the ones in en.json.</summary>
        public static void ApplyVoices(Dictionary<string, string> voices)
        {
            if (voices == null) return;
            foreach (var l in Steps)
                if (l != null && !string.IsNullOrWhiteSpace(l.Audio)) voices[l.Id] = l.Audio;
            if (!string.IsNullOrWhiteSpace(CompleteAudio)) voices[CompleteAudioId] = CompleteAudio;
        }
    }
}
