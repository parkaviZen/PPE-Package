using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
#if SHERPA_ONNX
using SherpaOnnx;
#endif

namespace AluminiumPlant.Content
{
    [Serializable]
    public class TtsModelInfo
    {
        public string language;   // en / hi / or
        public string folder;     // folder under StreamingAssets/TTS/models/
        public string url;        // download URL (used by Tools > Voice > Install Voice Engine and Models)
        public int speakerId = 0;
    }

    [Serializable]
    public class TtsConfig
    {
        public float speed = 1.0f;
        public List<TtsModelInfo> models = new List<TtsModelInfo>();

        public static string Folder { get { return Path.Combine(Application.streamingAssetsPath, "TTS"); } }
        public static string FilePath { get { return Path.Combine(Folder, "tts_config.json"); } }
        public static string ModelsFolder { get { return Path.Combine(Folder, "models"); } }

        const string Base = "https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/";

        public static TtsConfig Defaults()
        {
            var c = new TtsConfig();
            c.models.Add(new TtsModelInfo { language = "en", folder = "vits-mms-eng", url = Base + "vits-mms-eng.tar.bz2" });
            c.models.Add(new TtsModelInfo { language = "hi", folder = "vits-mms-hin", url = Base + "vits-mms-hin.tar.bz2" });
            c.models.Add(new TtsModelInfo { language = "or", folder = "vits-mms-ory", url = Base + "vits-mms-ory.tar.bz2" });
            return c;
        }

        static TtsConfig cached;
        public static TtsConfig Load()
        {
            if (cached != null) return cached;
            try
            {
                if (File.Exists(FilePath))
                {
                    var c = JsonUtility.FromJson<TtsConfig>(File.ReadAllText(FilePath));
                    if (c != null && c.models != null && c.models.Count > 0) { cached = c; return c; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[TTS] tts_config.json invalid: " + e.Message); }
            cached = Defaults();
            return cached;
        }

        public TtsModelInfo For(string lang)
        {
            foreach (var m in models) if (m.language == lang) return m;
            return null;
        }
    }

    /// <summary>
    /// Local offline text-to-speech (sherpa-onnx VITS / MMS models, run from StreamingAssets/TTS).
    /// The engine DLLs are installed by  Tools > Voice > Install Voice Engine and Models  which also adds the
    /// SHERPA_ONNX scripting define. Without it the project still compiles and plays the recorded clips.
    /// </summary>
    public static class TtsService
    {
        public static float Speed { get { return Mathf.Max(0.5f, TtsConfig.Load().speed); } }

        public static string VoiceId(string lang)
        {
            var m = TtsConfig.Load().For(lang);
            return m != null ? m.folder + "#" + m.speakerId : "none";
        }

        public static string ModelDir(string lang)
        {
            var m = TtsConfig.Load().For(lang);
            return m == null ? null : Path.Combine(TtsConfig.ModelsFolder, m.folder);
        }

        public static bool EngineCompiled
        {
            get
            {
#if SHERPA_ONNX
                return true;
#else
                return false;
#endif
            }
        }

        public static bool ModelReady(string lang, out string error)
        {
            error = null;
            string dir = ModelDir(lang);
            if (dir == null) { error = "No voice model configured for '" + lang + "' in tts_config.json."; return false; }
            if (!Directory.Exists(dir)) { error = "Voice model folder not found: " + dir; return false; }
            if (FindFile(dir, "*.onnx") == null || !File.Exists(Path.Combine(dir, "tokens.txt")))
            { error = "Voice model incomplete (needs *.onnx and tokens.txt): " + dir; return false; }
            return true;
        }

        static string FindFile(string dir, string pattern)
        {
            var files = Directory.GetFiles(dir, pattern);
            return files.Length > 0 ? files[0] : null;
        }

        class JobState
        {
            public volatile int done;
            public volatile bool finished;
            public string error;
            public string current = "";
        }

        /// <summary>
        /// Generates every voice line of the current language whose cached WAV is missing (new language,
        /// or text edited in the JSON). progress(done, total, clipName).
        /// </summary>
        public static IEnumerator GenerateMissing(string lang, Action<int, int, string> progress, Action<string> message)
        {
            Voice.PruneOrphans(lang);

            var jobs = new List<KeyValuePair<string, string>>();   // clipName -> text
            foreach (var kv in Loc.VoiceLines())
                if (!File.Exists(Voice.PathFor(lang, kv.Key, kv.Value)) && !File.Exists(Voice.ShippedPath(lang, kv.Key, kv.Value))) jobs.Add(kv);

            if (jobs.Count == 0) { if (progress != null) progress(0, 0, ""); yield break; }

#if SHERPA_ONNX
            string err;
            if (!ModelReady(lang, out err))
            {
                if (message != null) message(err);
                Debug.LogWarning("[TTS] " + err);
                yield break;
            }

            Directory.CreateDirectory(Voice.AudioDir(lang));
            var state = new JobState();
            string modelDir = ModelDir(lang);
            int sid = TtsConfig.Load().For(lang).speakerId;
            float speed = Speed;
            string audioDir = Voice.AudioDir(lang);

            Task.Run(() =>
            {
                try
                {
                    var cfg = new OfflineTtsConfig();
                    cfg.Model.Vits.Model = FindFile(modelDir, "*.onnx");
                    cfg.Model.Vits.Tokens = Path.Combine(modelDir, "tokens.txt");
                    string lex = Path.Combine(modelDir, "lexicon.txt");
                    if (File.Exists(lex)) cfg.Model.Vits.Lexicon = lex;
                    string data = Path.Combine(modelDir, "espeak-ng-data");
                    if (Directory.Exists(data)) cfg.Model.Vits.DataDir = data;
                    cfg.Model.NumThreads = 2;
                    cfg.Model.Provider = "cpu";

                    using (var tts = new OfflineTts(cfg))
                    {
                        foreach (var job in jobs)
                        {
                            state.current = job.Key;
                            using (var audio = tts.Generate(job.Value, speed, sid))
                            {
                                string finalPath = Path.Combine(audioDir, Voice.FileName(lang, job.Key, job.Value));
                                string tmp = finalPath + ".tmp";
                                Voice.WriteWav16(tmp, audio.Samples, audio.SampleRate);
                                if (File.Exists(finalPath)) File.Delete(finalPath);
                                File.Move(tmp, finalPath);
                            }
                            state.done++;
                        }
                    }
                }
                catch (Exception e) { state.error = e.Message; }
                state.finished = true;
            });

            while (!state.finished)
            {
                if (progress != null) progress(state.done, jobs.Count, state.current);
                yield return null;
            }
            if (progress != null) progress(state.done, jobs.Count, "");
            if (state.error != null)
            {
                Debug.LogError("[TTS] Generation failed: " + state.error);
                if (message != null) message("Voice generation failed: " + state.error);
            }
            Voice.ClearMemoryCache();
#else
            const string msg = "Voice engine is not installed in this build (Tools > Voice > Install Voice Engine and Models). Using recorded audio.";
            Debug.LogWarning("[TTS] " + msg);
            if (message != null) message(msg);
            yield break;
#endif
        }
    }
}
