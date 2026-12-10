using UnityEngine;
using UnityEditor;
using InteractiveSequenceToolkit.Core;

namespace InteractiveSequenceToolkit.EditorTools
{
    [CustomEditor(typeof(WorkflowSequenceManager))]
    public class WorkflowSequenceManagerEditor : Editor
    {
        private WorkflowSequenceManager manager;

        private void OnEnable()
        {
            manager = (WorkflowSequenceManager)target;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("⚡ Interactive Sequence Manager", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Configure your training, inspection, or gameplay steps below. The toolkit automatically manages step transitions, user interactions, and UI progress.", MessageType.Info);

            EditorGUILayout.Space(5);

            DrawDefaultInspector();

            EditorGUILayout.Space(10);

            if (Application.isPlaying)
            {
                EditorGUILayout.LabelField("🎮 Live Playback Controls", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();

                if (GUILayout.Button("⏮ Previous Step", GUILayout.Height(30)))
                {
                    manager.PreviousStep();
                }

                if (GUILayout.Button("✔ Complete Step", GUILayout.Height(30)))
                {
                    manager.CompleteCurrentStep();
                }

                if (GUILayout.Button("⏭ Next Step", GUILayout.Height(30)))
                {
                    manager.NextStep();
                }

                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(5);
                if (GUILayout.Button("🔄 Restart / Reset Sequence", GUILayout.Height(25)))
                {
                    manager.ResetSequence();
                }
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
