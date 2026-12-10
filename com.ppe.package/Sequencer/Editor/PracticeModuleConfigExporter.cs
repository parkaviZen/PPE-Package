using System.Collections.Generic;
using System.IO;
using System.Linq;
using AluminiumPlant.Practice;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Practice > Export Module Config: writes StreamingAssets/module_config.json, the ordered step list of every Practice module.
/// A module is the value of SequenceHandler.moduleName; the steps are the Sequences / Tasks that have a Step Id, in the order of the
/// scenes in the Build Settings and then in the order of the Sequence list. Scenes without a module name (e.g. Training) are ignored.
/// </summary>
public static class PracticeModuleConfigExporter
{
    const string MenuPath = "Tools/Practice/Export Module Config";

    [MenuItem(MenuPath)]
    static void Export()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Debug.Log(ExportNow());
    }

    /// <summary>Opens the Build Settings scenes one after the other, collects the steps and writes the file. Returns a summary.</summary>
    public static string ExportNow()
    {
        string original = EditorSceneManager.GetActiveScene().path;
        var modules = new List<ModuleDef>();
        foreach (var bs in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            var scene = EditorSceneManager.OpenScene(bs.path, OpenSceneMode.Single);
            var h = Object.FindFirstObjectByType<SequenceHandler>();
            if (h == null || string.IsNullOrEmpty(h.moduleName)) continue;
            var def = modules.FirstOrDefault(m => m.moduleName == h.moduleName);
            if (def == null) { def = new ModuleDef { moduleName = h.moduleName }; modules.Add(def); }
            foreach (var seq in h.sequenceList)
            {
                if (seq == null) continue;
                if (!string.IsNullOrEmpty(seq.StepId))
                    def.steps.Add(new ModuleStep { stepId = seq.StepId, stepName = string.IsNullOrEmpty(seq.StepName) ? seq.SequenceName : seq.StepName, stepType = seq.StepType, scene = scene.name });
                foreach (var t in seq.TaskList)
                    if (!string.IsNullOrEmpty(t.StepId))
                        def.steps.Add(new ModuleStep { stepId = t.StepId, stepName = string.IsNullOrEmpty(t.CurrentTaskName) ? t.StepId : t.CurrentTaskName, stepType = t.StepType, scene = scene.name });
            }
        }
        if (!string.IsNullOrEmpty(original)) EditorSceneManager.OpenScene(original, OpenSceneMode.Single);

        var problems = new List<string>();
        foreach (var m in modules)
            foreach (var g in m.steps.GroupBy(s => s.stepId).Where(g => g.Count() > 1)) problems.Add("module '" + m.moduleName + "': step id '" + g.Key + "' is used " + g.Count() + " times");
        string path = Path.Combine(Application.dataPath, "StreamingAssets", "module_config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, JsonUtility.ToJson(new ModuleConfigFile { modules = modules }, true), new System.Text.UTF8Encoding(false));
        AssetDatabase.Refresh();
        return "[Practice] module_config.json written (" + modules.Count + " module(s): " + string.Join("; ", modules.Select(m => m.moduleName + " = " + m.steps.Count + " steps").ToArray()) + ")"
               + (problems.Count > 0 ? "\nWARNING: " + string.Join("\n", problems.ToArray()) : "");
    }
}
