using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AluminiumPlant.Practice
{
    [Serializable]
    public class ModuleStep
    {
        public string stepId;
        public string stepName;
        public string stepType;
        public string scene;      // scene the step runs in (information only)
    }

    [Serializable]
    public class ModuleDef
    {
        public string moduleName;
        public List<ModuleStep> steps = new List<ModuleStep>();
    }

    [Serializable]
    public class ModuleConfigFile
    {
        public int schemaVersion = 1;
        public List<ModuleDef> modules = new List<ModuleDef>();
    }

    /// <summary>
    /// module_config.json (StreamingAssets): the ordered list of steps of every module. The recorder lists all of them at the start of a
    /// session, so a session that is stopped midway still shows which steps were done, which one was running and which were left.
    /// Create / update it with the menu Tools > Practice > Export Module Config.
    /// </summary>
    public static class PracticeModuleConfig
    {
        public static string ConfigPath = Path.Combine(Application.streamingAssetsPath, "module_config.json");
        static ModuleConfigFile file;
        static bool warned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { file = null; warned = false; ConfigPath = Path.Combine(Application.streamingAssetsPath, "module_config.json"); }

        static bool Load()
        {
            if (file != null) return true;
            try
            {
                if (!File.Exists(ConfigPath)) return false;
                file = JsonUtility.FromJson<ModuleConfigFile>(File.ReadAllText(ConfigPath));
                return file != null && file.modules != null;
            }
            catch (Exception ex) { Debug.LogWarning("[Practice] module_config.json could not be read: " + ex.Message); file = null; return false; }
        }

        /// <summary>The step list of a module, or null (the session then records steps as they start and the total is unknown until the end).</summary>
        public static ModuleDef Find(string moduleName)
        {
            if (Load())
                foreach (var m in file.modules) if (m.moduleName == moduleName && m.steps != null && m.steps.Count > 0) return m;
            if (!warned) { warned = true; Debug.LogWarning("[Practice] No step list for module '" + moduleName + "' in module_config.json (Tools > Practice > Export Module Config). Steps are recorded as they start."); }
            return null;
        }
    }
}
