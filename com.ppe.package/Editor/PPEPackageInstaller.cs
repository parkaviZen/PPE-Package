using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AluminiumPlant.Content;

namespace Vedanta.PPE.EditorTools
{
    /// <summary>
    /// A package cannot write into Assets/StreamingAssets, so the language files and the generated voice-over audio
    /// ship inside the package (StreamingAssets~) and this installer copies / merges them into the project.
    /// Runs automatically once per package version; existing project content is never overwritten, only missing
    /// entries and files are added. Menu: Tools > PPE Training.
    /// </summary>
    [InitializeOnLoad]
    public static class PPEPackageInstaller
    {
        public const string ScenePath = "Packages/com.ppe.package/Scenes/PPE.unity";
        static readonly string[] Languages = { "en", "hi", "or" };
        const string MarkerFile = "Library/PPETrainingContentInstalled.txt";

        static PPEPackageInstaller()
        {
            EditorApplication.delayCall += AutoInstall;
        }

        static UnityEditor.PackageManager.PackageInfo Info()
        {
            return UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PPEPackageInstaller).Assembly);
        }

        // GitHub does not accept files over 100 MB, so very large files are stored in LargeFiles~ as
        // <name>.part1, <name>.part2 ... (+ <name>.meta.bak). They are joined back into the package here.
        static readonly string[][] LargeFiles =
        {
            new[] { "PPE_Only_Room.fbx", "Art/Models/18102026" },
        };

        [MenuItem("Tools/PPE Package/Join Large Files")]
        static void MenuJoin() { JoinLargeFiles(true); }

        static void JoinLargeFiles(bool verbose)
        {
            var info = Info();
            if (info == null) return;
            string dir = Path.Combine(info.resolvedPath, "LargeFiles~");
            if (!Directory.Exists(dir)) return;
            bool changed = false;
            foreach (var lf in LargeFiles)
            {
                string name = lf[0];
                string dest = Path.Combine(info.resolvedPath, lf[1], name);
                if (File.Exists(dest) && new FileInfo(dest).Length > 1024 * 1024) continue;   // already joined
                try
                {
                    string tmp = dest + ".joining";
                    int n = 0;
                    using (var output = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                    {
                        for (int i = 1; ; i++)
                        {
                            string part = Path.Combine(dir, name + ".part" + i);
                            if (!File.Exists(part)) break;
                            using (var input = File.OpenRead(part)) input.CopyTo(output);
                            n++;
                        }
                    }
                    if (n == 0) { File.Delete(tmp); continue; }
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(tmp, dest);
                    string metaBak = Path.Combine(dir, name + ".meta.bak");
                    string metaDest = dest + ".meta";
                    if (File.Exists(metaBak) && !File.Exists(metaDest)) File.Copy(metaBak, metaDest);
                    changed = true;
                    Debug.Log("[PPE] Joined " + n + " parts into " + lf[1] + "/" + name);
                }
                catch (Exception e)
                {
                    Debug.LogError("[PPE] Could not join " + name + ": " + e.Message + " (the package folder must be writable: copy it into the project's Packages folder).");
                }
            }
            if (changed) AssetDatabase.Refresh();
            else if (verbose) Debug.Log("[PPE] Large files are already joined.");
        }

        static void AutoInstall()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            var info = Info();
            if (info == null) return;
            JoinLargeFiles(false);
            try
            {
                if (File.Exists(MarkerFile) && File.ReadAllText(MarkerFile) == info.version) return;
            }
            catch { }
            InstallContent(false);
        }

        [MenuItem("Tools/PPE Package/Install Content (languages + audio)")]
        static void MenuInstall() { InstallContent(true); }

        [MenuItem("Tools/PPE Package/Open PPE Scene")]
        static void OpenScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/PPE Package/Add PPE Scene To Build Settings")]
        static void AddToBuild() { AddSceneToBuild(ScenePath); }

        public static void AddSceneToBuild(string path)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in list) if (s.path == path) { Debug.Log("[PPE] Scene is already in the Build Settings: " + path); return; }
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[PPE] Added " + path + " to the Build Settings.");
        }

        public static void InstallContent(bool verbose)
        {
            var info = Info();
            if (info == null) { if (verbose) Debug.LogWarning("[PPE] Package folder not found."); return; }
            string src = Path.Combine(info.resolvedPath, "StreamingAssets~");
            string dst = Path.Combine(Application.dataPath, "StreamingAssets");
            int texts = 0, voices = 0, clips = 0;

            foreach (string lang in Languages)
            {
                // ---- texts + voice scripts: add what the project does not have yet
                string from = Path.Combine(src, "Content", lang + ".json");
                string to = Path.Combine(dst, "Content", lang + ".json");
                if (!File.Exists(from)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (!File.Exists(to))
                {
                    File.Copy(from, to);
                    var f = JsonUtility.FromJson<ContentFile>(File.ReadAllText(from));
                    texts += f.texts.Count; voices += f.voices.Count;
                }
                else
                {
                    var add = JsonUtility.FromJson<ContentFile>(File.ReadAllText(from));
                    var cur = JsonUtility.FromJson<ContentFile>(File.ReadAllText(to));
                    var haveT = new System.Collections.Generic.HashSet<string>();
                    var haveV = new System.Collections.Generic.HashSet<string>();
                    foreach (var e in cur.texts) haveT.Add(e.key);
                    foreach (var e in cur.voices) haveV.Add(e.key);
                    foreach (var e in add.texts) if (haveT.Add(e.key)) { cur.texts.Add(e); texts++; }
                    foreach (var e in add.voices) if (haveV.Add(e.key)) { cur.voices.Add(e); voices++; }
                    File.WriteAllText(to, JsonUtility.ToJson(cur, true));
                }

                // ---- generated voice-over audio
                string audioFrom = Path.Combine(src, "Audio", lang);
                if (Directory.Exists(audioFrom))
                {
                    string audioTo = Path.Combine(dst, "Audio", lang);
                    Directory.CreateDirectory(audioTo);
                    foreach (string wav in Directory.GetFiles(audioFrom, "*.wav"))
                    {
                        string target = Path.Combine(audioTo, Path.GetFileName(wav));
                        if (!File.Exists(target)) { File.Copy(wav, target); clips++; }
                    }
                }
            }

            ImportTmpEssentialsIfMissing();

            try { File.WriteAllText(MarkerFile, info.version); } catch { }
            AssetDatabase.Refresh();
            Debug.Log("[PPE] Content installed into Assets/StreamingAssets: +" + texts + " texts, +" + voices + " voice scripts, +" + clips + " audio files.");
        }

        // The PPE UI uses the default TextMesh Pro font (LiberationSans SDF) from the TMP Essential Resources.
        static void ImportTmpEssentialsIfMissing()
        {
            if (Directory.Exists(Path.Combine(Application.dataPath, "TextMesh Pro"))) return;
            try
            {
                var t = Type.GetType("TMPro.EditorUtilities.TMP_PackageResourceImporter, Unity.TextMeshPro.Editor");
                var m = t != null ? t.GetMethod("ImportResources", new[] { typeof(bool), typeof(bool), typeof(bool) }) : null;
                if (m != null) m.Invoke(null, new object[] { true, false, false });
                else Debug.LogWarning("[PPE] Please import the TMP Essential Resources: Window > TextMeshPro > Import TMP Essential Resources.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PPE] Could not import TMP Essential Resources automatically (" + e.Message + "). Use Window > TextMeshPro > Import TMP Essential Resources.");
            }
        }
    }
}
