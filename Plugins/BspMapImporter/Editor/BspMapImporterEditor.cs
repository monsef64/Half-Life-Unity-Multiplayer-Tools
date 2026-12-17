using UnityEditor;
using UnityEngine;
#if UNITY_2020_2_OR_NEWER
using UnityEditor.AssetImporters;
#else
using UnityEditor.Experimental.AssetImporters;
#endif

namespace HalfLifeTools.BspMapImporter.Editor
{
    [CustomEditor(typeof(BspMapImporter))]
    public sealed class BspMapImporterEditor : ScriptedImporterEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            if (!HalfLifeToolsSettings.IsValidHalfLifeFolder())
            {
                EditorGUILayout.HelpBox(
                    "Half-Life installation folder is not configured. External WAD textures, skyboxes, and entity .mdl models " +
                    "may not resolve until you configure Half-Life Tools > Settings.",
                    MessageType.Warning);
                if (GUILayout.Button("Open Half-Life Settings..."))
                    HalfLifeSettingsWindow.ShowWindow();
                EditorGUILayout.Space(4f);
            }

            SerializedProperty opts = serializedObject.FindProperty("options");
            if (opts != null)
            {
                EditorGUILayout.PropertyField(opts, true);
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Open BSP Map Import Settings..."))
                BspMapImportSettingsWindow.ShowWindow();

            serializedObject.ApplyModifiedProperties();
            ApplyRevertGUI();
        }
    }
}
