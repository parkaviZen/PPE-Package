using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AluminiumPlant.Content
{
    /// <summary>
    /// Generated-voice cache.  File name = clipName + hash(language, voice, speed, text) so a change in the
    /// JSON text produces a new file name, which is regenerated on the next language selection.
    /// </summary>
    public static class Voice
    {
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public static string AudioDir(string lang) { return Path.Combine(Application.persistentDataPath, "Audio", lang); }

        public static string FileName(string lang, string clipName, string text)
        {
            string raw = lang + "|" + TtsService.VoiceId(lang) + "|" + TtsService.Speed.ToString("F2") + "|" + Loc.Normalize(text);
            using (var sha = SHA1.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var sb = new StringBuilder(Sanitize(clipName)).Append('_');
                for (int i = 0; i < 4; i++) sb.Append(h[i].ToString("x2"));
                return sb.Append(".wav").ToString();
            }
        }

        public static string PathFor(string lang, string clipName, string text)
        {
            return Path.Combine(AudioDir(lang), FileName(lang, clipName, text));
        }

        // ---- audio shipped inside the project: Assets/StreamingAssets/Audio/<lang>/<clip>_<hash>.wav
        // (made by Tools/generate_audio.py from the JSON; hash = SHA1("<lang>|tts|<text>"))
        public static string ShippedDir(string lang) { return Path.Combine(Application.streamingAssetsPath, "Audio", lang); }

        public static string ShippedPath(string lang, string clipName, string text, string engine = "tts")
        {
            string raw = lang + "|" + engine + "|" + Loc.Normalize(text);
            using (var sha = SHA1.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var sb = new StringBuilder(Sanitize(clipName)).Append('_');
                for (int i = 0; i < 4; i++) sb.Append(h[i].ToString("x2"));
                return Path.Combine(ShippedDir(lang), sb.Append(".wav").ToString());
            }
        }

        static string Sanitize(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        /// <summary>
        /// Returns the generated clip for the recorded clip's name when a script exists for it and the file
        /// has been generated; otherwise returns the original clip untouched.
        /// </summary>
        public static AudioClip Resolve(AudioClip original)
        {
            if (original == null) return null;
            return ResolveName(original.name, original);
        }

        /// <summary>Generated clip for a voice line that has no recorded AudioClip (e.g. quiz questions). Null when not generated.</summary>
        public static AudioClip ResolveKey(string key)
        {
            return string.IsNullOrEmpty(key) ? null : ResolveName(key, null);
        }

        static AudioClip ResolveName(string clipName, AudioClip original)
        {
            string text;
            // Practice: a narration that is worded differently in Practice (e.g. no "highlighted") is stored as "<clip>__practice"
            if (AluminiumPlant.Practice.PracticeSession.ActiveHere && Loc.TryGetVoiceText(clipName + "__practice", out text)) clipName = clipName + "__practice";
            else if (!Loc.TryGetVoiceText(clipName, out text)) return original;

            string path = PathFor(Loc.Language, clipName, text);
            AudioClip c;
            if (clips.TryGetValue(path, out c) && c != null) return c;
            if (!File.Exists(path))
            {
                path = ShippedPath(Loc.Language, clipName, text);   // pre-generated audio in StreamingAssets
                if (clips.TryGetValue(path, out c) && c != null) return c;
                if (!File.Exists(path))
                {
                    path = ShippedPath(Loc.Language, clipName, text, "espeak");   // older robotic files, if still present
                    if (clips.TryGetValue(path, out c) && c != null) return c;
                    if (!File.Exists(path)) return original;
                }
            }

            c = LoadWav(path, clipName);
            if (c == null) return original;
            clips[path] = c;
            return c;
        }

        /// <summary>Delete generated files that no longer match any current voice line (old text, removed keys).</summary>
        public static void PruneOrphans(string lang)
        {
            try
            {
                string dir = AudioDir(lang);
                if (!Directory.Exists(dir)) return;
                var keep = new HashSet<string>();
                foreach (var kv in Loc.VoiceLines()) keep.Add(FileName(lang, kv.Key, kv.Value));
                foreach (string f in Directory.GetFiles(dir, "*.wav"))
                    if (!keep.Contains(Path.GetFileName(f))) { try { File.Delete(f); } catch { } }
                foreach (string f in Directory.GetFiles(dir, "*.tmp")) { try { File.Delete(f); } catch { } }
            }
            catch (Exception e) { Debug.LogWarning("[Voice] Prune failed: " + e.Message); }
        }

        public static void ClearMemoryCache() { clips.Clear(); }

        // ------------------------------------------------------------------ WAV I/O
        public static void WriteWav16(string path, float[] samples, int sampleRate)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                int dataBytes = samples.Length * 2;
                bw.Write(Encoding.ASCII.GetBytes("RIFF")); bw.Write(36 + dataBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt ")); bw.Write(16);
                bw.Write((short)1); bw.Write((short)1);
                bw.Write(sampleRate); bw.Write(sampleRate * 2);
                bw.Write((short)2); bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data")); bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    float s = Mathf.Clamp(samples[i], -1f, 1f);
                    bw.Write((short)(s * 32767f));
                }
            }
        }

        public static AudioClip LoadWav(string path, string name)
        {
            try
            {
                byte[] b = File.ReadAllBytes(path);
                if (b.Length < 44 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF") return null;

                int pos = 12, channels = 1, rate = 22050, bits = 16, format = 1;
                int dataPos = -1, dataLen = 0;
                while (pos + 8 <= b.Length)
                {
                    string id = Encoding.ASCII.GetString(b, pos, 4);
                    int len = BitConverter.ToInt32(b, pos + 4);
                    int body = pos + 8;
                    if (id == "fmt ")
                    {
                        format = BitConverter.ToInt16(b, body);
                        channels = BitConverter.ToInt16(b, body + 2);
                        rate = BitConverter.ToInt32(b, body + 4);
                        bits = BitConverter.ToInt16(b, body + 14);
                    }
                    else if (id == "data")
                    {
                        dataPos = body;
                        dataLen = Math.Min(len, b.Length - body);
                        break;
                    }
                    pos = body + len + (len & 1);
                }
                if (dataPos < 0 || channels < 1) return null;

                int count = dataLen / (bits / 8);
                float[] data = new float[count];
                if (bits == 16)
                    for (int i = 0; i < count; i++) data[i] = BitConverter.ToInt16(b, dataPos + i * 2) / 32768f;
                else if (bits == 32 && format == 3)
                    for (int i = 0; i < count; i++) data[i] = BitConverter.ToSingle(b, dataPos + i * 4);
                else
                    return null;

                var clip = AudioClip.Create(name, count / channels, channels, rate, false);
                clip.SetData(data, 0);
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voice] Could not load " + path + " : " + e.Message);
                return null;
            }
        }
    }
}
