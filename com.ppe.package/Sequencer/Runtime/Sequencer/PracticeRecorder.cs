using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AluminiumPlant.Practice
{
    // ------------------------------------------------------------------ data (what is written to practice.json)
    [Serializable]
    public class PracticeStepRecord
    {
        public string stepId;
        public string stepName;
        public string stepType;
        public int order;               // position of the step in the module
        public string status = "not_started";   // not_started | in_progress | completed | skipped
        public int attempts = 1;        // 1 = done at the first attempt; every wrong attempt / retry adds one (0 = not started)
        public string feedback;         // short text for the report, e.g. "Needed 3 attempts. Wrong: Ear_plug x2."
        public int mistakes;
        public int hintClicks;
        public bool neededRetry;
        public bool completed;
        public float seconds;
        public List<string> wrongItems = new List<string>();
    }

    [Serializable]
    public class PracticeFeedback
    {
        public int totalMistakes;
        public int totalHintClicks;
        public List<string> stepsNeededRetry = new List<string>();
        public List<string> mistakeList = new List<string>();   // "Ear_plug (Incorrect) x2"
        public List<PracticeStepRecord> steps = new List<PracticeStepRecord>();
    }

    [Serializable]
    public class PracticeRecord
    {
        public string sessionId;
        public string mode = "Practice";
        public string userId;
        public string userName;
        public string agency;
        public string department;
        public string moduleName;
        public string deviceName;
        public string date;             // yyyy-MM-dd
        public string startTime;        // ISO 8601
        public float durationSeconds;
        public int attempt;
        public bool completed;          // false = the session was stopped before the last step
        public int schemaVersion = 2;
        public string endReason = "in_progress";   // in_progress | completed | quit | paused
        public string lastUpdated;      // ISO 8601, written at every save
        public bool outlineFound;       // true when the module's step list came from module_config.json
        public int stepsTotal;          // steps of the module (skipped steps not counted)
        public int stepsCompleted;
        public int progressPercent;     // stepsCompleted of stepsTotal
        public string stoppedAtStep;    // step in progress, or the next step to do, when the session is not completed
        public PracticeFeedback feedback = new PracticeFeedback();
    }

    [Serializable]
    public class PracticeFile
    {
        public int schemaVersion = 2;
        public string mode = "Practice";
        public List<PracticeRecord> records = new List<PracticeRecord>();
    }

    // ------------------------------------------------------------------ one place that saves results
    /// <summary>All saving goes through this interface, so moving from a local file to a server later is one change.</summary>
    public interface IResultStore
    {
        /// <summary>Adds the record, or replaces the record with the same sessionId.</summary>
        bool Save(PracticeRecord record, out string error);
        List<PracticeRecord> LoadAll();
    }

    public class LocalFileResultStore : IResultStore
    {
        readonly string path;
        public LocalFileResultStore(string filePath = null)
        {
            path = string.IsNullOrEmpty(filePath) ? Path.Combine(Application.persistentDataPath, "practice.json") : filePath;
        }
        public string FilePath { get { return path; } }

        PracticeFile Read()
        {
            if (!File.Exists(path)) return new PracticeFile();
            try
            {
                var f = JsonUtility.FromJson<PracticeFile>(File.ReadAllText(path));
                return f ?? new PracticeFile();
            }
            catch
            {
                // never lose earlier results: keep the unreadable file next to the new one
                try { File.Move(path, path + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); } catch { }
                return new PracticeFile();
            }
        }

        public List<PracticeRecord> LoadAll() { return Read().records; }

        public bool Save(PracticeRecord record, out string error)
        {
            error = null;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    var f = Read();
                    int i = f.records.FindIndex(r => r.sessionId == record.sessionId);
                    if (i >= 0) f.records[i] = record; else f.records.Add(record);
                    string tmp = path + ".tmp";
                    File.WriteAllText(tmp, JsonUtility.ToJson(f, true), new System.Text.UTF8Encoding(false));
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmp, path);
                    return true;
                }
                catch (Exception ex) { error = ex.Message; }
            }
            return false;
        }
    }

    // ------------------------------------------------------------------ the session
    /// <summary>
    /// Records one Practice session: who, which module, how long, which attempt, and per step the mistakes,
    /// hint clicks and retries. The Sequencer feeds it (step start / end, wrong picks, hint clicks) and
    /// SequenceHelperFunctions.FinishPractice() closes it, saves practice.json and shows the report.
    /// </summary>
    public static class PracticeRecorder
    {
        public static IResultStore Store = new LocalFileResultStore();
        public static AdminUser User;
        public static string LastSaveError;

        static PracticeRecord rec;
        static PracticeStepRecord cur;
        static float stepStart, moduleStart;
        static bool active, finished;

        public static bool Active { get { return active; } }
        public static PracticeRecord Current { get { return rec; } }
        public static PracticeStepRecord CurrentStep { get { return cur; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { rec = null; cur = null; active = false; finished = false; LastSaveError = null; }

        public static void Logout() { User = null; rec = null; cur = null; active = false; finished = false; }

        public static void BeginModule(string moduleName)
        {
            if (User == null || active) return;
            if (string.IsNullOrEmpty(moduleName)) moduleName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            int done = 0;
            try { done = Store.LoadAll().Count(r => r.userId == User.userId && r.moduleName == moduleName); } catch { }   // every earlier session of this user in this module (finished, quit or paused) is an attempt
            rec = new PracticeRecord
            {
                sessionId = Guid.NewGuid().ToString("N"),
                userId = User.userId, userName = User.userName, agency = User.agency, department = User.department,
                moduleName = moduleName,
                deviceName = SystemInfo.deviceName,
                date = DateTime.Now.ToString("yyyy-MM-dd"),
                startTime = DateTime.Now.ToString("o"),
                attempt = done + 1,
            };
            moduleStart = Time.realtimeSinceStartup;
            active = true; finished = false; cur = null;
            // every step of the module is listed from the start (not_started), so a session that is stopped midway still shows what was left
            var def = PracticeModuleConfig.Find(moduleName);
            rec.outlineFound = def != null;
            if (def != null)
                for (int i = 0; i < def.steps.Count; i++)
                    rec.feedback.steps.Add(new PracticeStepRecord { order = i, stepId = def.steps[i].stepId, stepName = def.steps[i].stepName, stepType = def.steps[i].stepType, status = "not_started", attempts = 0 });
            Runner.Ensure();
        }

        public static void OnTaskStart(Task t, string moduleName)
        {
            if (t == null || string.IsNullOrEmpty(t.StepId)) return;
            BeginModule(moduleName);
            if (!active) return;
            if (cur != null && cur.stepId == t.StepId) return;
            CloseCurrent();
            StepBeginInternal(t.StepId, string.IsNullOrEmpty(t.CurrentTaskName) ? t.StepId : t.CurrentTaskName, t.StepType);
        }

        public static void OnSequenceStart(Sequence s, string moduleName)
        {
            if (s == null || string.IsNullOrEmpty(s.StepId)) return;
            if (cur != null && cur.stepId == s.StepId) return;   // already running (the handler can ask twice)
            BeginModule(moduleName);
            if (!active) return;
            CloseCurrent();
            StepBeginInternal(s.StepId, string.IsNullOrEmpty(s.StepName) ? (string.IsNullOrEmpty(s.SequenceName) ? s.StepId : s.SequenceName) : s.StepName, s.StepType);
        }

        public static void OnSequenceComplete(Sequence s)
        {
            if (!active || cur == null || s == null || s.StepId != cur.stepId) return;
            CloseCurrent();
            Checkpoint();
        }

        static void CloseCurrent()
        {
            if (cur == null) return;
            cur.completed = true; cur.status = "completed";
            cur.seconds = Time.realtimeSinceStartup - stepStart;
            cur = null;
        }

        static void StepBeginInternal(string id, string name, string type)
        {
            var s = rec.feedback.steps.FirstOrDefault(x => x.stepId == id);
            if (s == null)
            {
                s = new PracticeStepRecord { order = rec.feedback.steps.Count, stepId = id, stepName = name, stepType = type };
                rec.feedback.steps.Add(s);
                if (rec.outlineFound) Debug.LogWarning("[Practice] Step '" + id + "' is not in module_config.json for module '" + rec.moduleName + "' (export the module config again).");
            }
            if (string.IsNullOrEmpty(s.stepName)) s.stepName = name;
            if (string.IsNullOrEmpty(s.stepType)) s.stepType = type;
            if (s.status != "completed") { s.status = "in_progress"; if (s.attempts < 1) s.attempts = 1; }
            cur = s;
            stepStart = Time.realtimeSinceStartup - s.seconds;   // a step that is entered again keeps adding to its time
            Checkpoint();
        }

        public static void OnTaskComplete(Task t)
        {
            if (!active || cur == null || t == null || t.StepId != cur.stepId) return;
            CloseCurrent();
            Checkpoint();
        }

        /// <summary>A wrong pick in the current step (never resets the hint timer; it is only recorded).</summary>
        public static void WrongPick(string item)
        {
            if (!active || cur == null) return;
            cur.mistakes++; cur.attempts++; cur.neededRetry = true;
            cur.wrongItems.Add(string.IsNullOrEmpty(item) ? "(unknown)" : item);
        }

        /// <summary>A mistake that is not a new attempt (e.g. a wrong quiz answer).</summary>
        public static void Mistake(string what)
        {
            if (!active || cur == null) return;
            cur.mistakes++; cur.neededRetry = true;
            cur.wrongItems.Add(string.IsNullOrEmpty(what) ? "(unknown)" : what);
        }

        /// <summary>The learner starts the current step again (e.g. retries the quiz).</summary>
        public static void RetryStep()
        {
            if (!active || cur == null) return;
            cur.attempts++; cur.neededRetry = true;
        }

        public static void HintClick()
        {
            if (!active || cur == null) return;
            cur.hintClicks++;
        }

        static string StepFeedback(PracticeStepRecord s)
        {
            if (s.status == "not_started") return "Not started.";
            if (s.status == "skipped") return "Not needed in this session.";
            var parts = new List<string>();
            if (s.status == "in_progress") parts.Add("In progress.");
            if (s.attempts <= 1 && s.mistakes == 0) { if (s.status != "in_progress") parts.Add("Completed correctly at the first attempt."); }
            else
            {
                if (s.attempts > 1) parts.Add("Needed " + s.attempts + " attempts.");
                if (s.wrongItems.Count > 0)
                    parts.Add("Wrong: " + string.Join(", ", s.wrongItems.GroupBy(x => x).Select(g => g.Count() > 1 ? g.Key + " x" + g.Count() : g.Key).ToArray()) + ".");
            }
            if (s.hintClicks > 0) parts.Add("Hint used " + s.hintClicks + (s.hintClicks == 1 ? " time." : " times."));
            return string.Join(" ", parts.ToArray());
        }

        static void Totals()
        {
            var fb = rec.feedback;
            foreach (var s in fb.steps) s.feedback = StepFeedback(s);
            fb.totalMistakes = fb.steps.Sum(s => s.mistakes);
            fb.totalHintClicks = fb.steps.Sum(s => s.hintClicks);
            fb.stepsNeededRetry = fb.steps.Where(s => s.neededRetry).Select(s => s.stepName).ToList();
            fb.mistakeList = fb.steps.SelectMany(s => s.wrongItems).GroupBy(x => x)
                               .Select(g => g.Count() > 1 ? g.Key + " x" + g.Count() : g.Key).ToList();
            rec.durationSeconds = Time.realtimeSinceStartup - moduleStart;
            rec.stepsTotal = fb.steps.Count(x => x.status != "skipped");
            rec.stepsCompleted = fb.steps.Count(x => x.status == "completed");
            rec.progressPercent = rec.stepsTotal > 0 ? Mathf.RoundToInt(100f * rec.stepsCompleted / rec.stepsTotal) : 0;
            var at = fb.steps.FirstOrDefault(x => x.status == "in_progress") ?? fb.steps.FirstOrDefault(x => x.status == "not_started");
            rec.stoppedAtStep = at != null ? at.stepName : "";
            rec.lastUpdated = DateTime.Now.ToString("o");
        }

        /// <summary>Saves the session so far (after every step starts and ends): a crash loses at most the step in progress.</summary>
        static void Checkpoint()
        {
            if (!active || finished || rec == null) return;
            rec.completed = false; rec.endReason = "in_progress";
            Totals();
            Save();
        }

        /// <summary>The last step is done: stops the timer, saves the record as completed and returns it (for the report).</summary>
        public static PracticeRecord Finish()
        {
            if (rec == null || finished) return null;   // the report is given once
            CloseCurrent();
            foreach (var x in rec.feedback.steps) if (x.status == "not_started") { x.status = "skipped"; x.attempts = 0; }   // a branch that was not needed
            rec.completed = true; rec.endReason = "completed";
            Totals();
            Save();
            finished = true; active = false;
            return rec;
        }

        /// <summary>Quit / pause before the end: the partial session is saved as incomplete (it does not count as an attempt).</summary>
        public static void SaveIncomplete(string reason = "quit")
        {
            if (!active || finished || rec == null || !rec.feedback.steps.Any(x => x.status != "not_started")) return;
            rec.completed = false; rec.endReason = reason;
            Totals();
            Save();
        }

        static void Save()
        {
            string err;
            bool ok = Store.Save(rec, out err);
            LastSaveError = ok ? null : err;
            if (!ok) Debug.LogWarning("[Practice] Could not save the result: " + err);
        }

        // saves a partial session when the app is paused or closed
        class Runner : MonoBehaviour
        {
            static Runner instance;
            public static void Ensure()
            {
                if (instance != null) return;
                var go = new GameObject("PracticeRecorderRunner"); go.hideFlags = HideFlags.HideAndDontSave;
                DontDestroyOnLoad(go); instance = go.AddComponent<Runner>();
            }
            void OnApplicationPause(bool paused) { if (paused) SaveIncomplete("paused"); }
            void OnApplicationQuit() { SaveIncomplete("quit"); }
        }
    }
}
