
using UnityEngine;
using UnityEditor;
using UnityEditorInternal;

[CustomEditor(typeof(Sequence))]
public class TaskListArrayEditor : Editor
{
    private ReorderableList reorderableList;
    private Sequence sequence;
    public SerializedProperty typeofInteraction;
    float offset;
    private Sequence listExample
    {
        get
        {
            return target as Sequence;
        }
    }
    private void OnEnable()
    {
        sequence = (Sequence)target;
        // Create the list
        reorderableList = new ReorderableList(serializedObject, serializedObject.FindProperty("TaskList"), true, true, true, true);


        /*GameObject obj1 = new GameObject("CenterEYEAnchor");
        SerializedObject tagManager1 = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags1 = tagManager1.FindProperty("tags");
        tags1.InsertArrayElementAtIndex(tags1.arraySize);
        SerializedProperty newTag1 = tags1.GetArrayElementAtIndex(tags1.arraySize - 1);
        newTag1.stringValue = "CenterEYEAnchor";
        tagManager1.ApplyModifiedProperties();
        obj1.tag = "CenterEYEAnchor";
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags = tagManager.FindProperty("tags");
        tags.InsertArrayElementAtIndex(tags.arraySize);
        SerializedProperty newTag = tags.GetArrayElementAtIndex(tags.arraySize - 1);
        newTag.stringValue = "UIAnchor";
        tagManager.ApplyModifiedProperties();
        GameObject obj = new GameObject("UIAnchor");
        obj.tag = "UIAnchor";*/
    }
    private void DrawList()
    {
        // Draw header label
        reorderableList.drawHeaderCallback = (Rect rect) =>
        {
            EditorGUI.LabelField(rect, "Sequence");
        };

        // Draw each element in the list
        reorderableList.drawElementCallback =
            (Rect rect, int index, bool isActive, bool isFocused) =>
            {
                var element = reorderableList.serializedProperty.GetArrayElementAtIndex(index);
                rect.y += 10;
                offset = 0;

                Task item = listExample.TaskList[index];
                //item.typeOfInteraction = (Task.TypeOfInteraction)EditorGUI.EnumPopup(new Rect(rect.x, rect.y, 300, 15), "Trigger for the event", item.typeOfInteraction);
                Task.TypeOfInteraction st = (Task.TypeOfInteraction)element.FindPropertyRelative("typeOfInteraction").enumValueIndex;
                switch (st)
                {
                    /* case Task.TypeOfInteraction.Draggable:                        
                         EditorGUI.PropertyField(
                        new Rect(rect.x, rect.y+25, rect.width - 30, EditorGUIUtility.singleLineHeight),
                       element.FindPropertyRelative("InteractableObject"), new GUIContent("Draggable Object"));
                         EditorGUI.PropertyField(
                       new Rect(rect.x, rect.y + 50, rect.width - 30, EditorGUIUtility.singleLineHeight),
                      element.FindPropertyRelative("DestinationObject"), new GUIContent("Destination Collider"));
                         offset = 50;
                         break;
                     case Task.TypeOfInteraction.Animatable:
                         EditorGUI.PropertyField(
                        new Rect(rect.x, rect.y + 25, rect.width - 30, EditorGUIUtility.singleLineHeight),
                       element.FindPropertyRelative("Objectanimator"), new GUIContent("Interactable Object"));
                         EditorGUI.PropertyField(
                       new Rect(rect.x, rect.y + 50, rect.width - 30, EditorGUIUtility.singleLineHeight),
                      element.FindPropertyRelative("AnimationToBePlayed"), new GUIContent("Animation ClipName"));
                         offset = 50;
                         break;*/

                    //case Task.TypeOfInteraction.Raycast_Select:
                    //    EditorGUI.PropertyField(
                    //   new Rect(rect.x, rect.y + 25, rect.width - 30, EditorGUIUtility.singleLineHeight),
                    //  element.FindPropertyRelative("InteractableObject"), new GUIContent("Interactable Object"));
                    //    EditorGUI.PropertyField(
                    //  new Rect(rect.x, rect.y + 50, rect.width - 30, EditorGUIUtility.singleLineHeight),
                    // element.FindPropertyRelative("CallOutText"), new GUIContent("CallOutText"));
                    //    offset = 50;
                    //    break;
                    case Task.TypeOfInteraction.None:
                        offset = 0;
                        break;

                }

                EditorGUI.PropertyField(
                 new Rect(rect.x, rect.y + 10 + offset, rect.width - 30, EditorGUIUtility.singleLineHeight),
                element.FindPropertyRelative("CurrentTaskName"), new GUIContent("Task Name"));
                /*EditorGUI.PropertyField(
                   new Rect(rect.x, rect.y + 25 + offset, rect.width - 30, EditorGUIUtility.singleLineHeight),
                  element.FindPropertyRelative("TriggerCompleted"), new GUIContent("Trigger Completed"));*/
                EditorGUI.PropertyField(
                 new Rect(rect.x, rect.y + 35 + offset, rect.width - 30, EditorGUIUtility.singleLineHeight),
                 element.FindPropertyRelative("TaskCompleted"), new GUIContent("Task Completed"));
                EditorGUI.PropertyField(
                  new Rect(rect.x, rect.y + 30 + offset + EditorGUIUtility.singleLineHeight + 10, rect.width - 30, EditorGUI.GetPropertyHeight(element, true)),
                  element.FindPropertyRelative("EventsToFollow"), new GUIContent("Events To Follow"));


            };

        reorderableList.elementHeightCallback = (int index) =>
        {
            var elementHeight = sequence.TaskList[index].EventsToFollow.GetPersistentEventCount();
            if (elementHeight >= 1)
                elementHeight--;
            var element = reorderableList.serializedProperty.GetArrayElementAtIndex(index);
            Task.TypeOfInteraction st = (Task.TypeOfInteraction)element.FindPropertyRelative("typeOfInteraction").enumValueIndex;
            switch (st)
            {
                /* case Task.TypeOfInteraction.Draggable:
                     offset = 50;
                     break;
                 case Task.TypeOfInteraction.Animatable: 
                     offset = 50;
                     break;*/
                //case Task.TypeOfInteraction.Raycast_Select:
                //    offset = 25;
                //    break;
                case Task.TypeOfInteraction.None:
                    offset = 0;
                    break;
            }

            return (EditorGUIUtility.singleLineHeight * 5 + elementHeight * EditorGUIUtility.singleLineHeight * 2.7f + 75 + offset);
        };
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawList();
        reorderableList.DoLayoutList();
        serializedObject.ApplyModifiedProperties();
    }
}
