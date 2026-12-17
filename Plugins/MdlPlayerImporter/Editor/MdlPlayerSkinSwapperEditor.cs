using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    [CustomEditor(typeof(MdlPlayerSkinSwapper))]
    public sealed class MdlPlayerSkinSwapperEditor : UnityEditor.Editor
    {
        private SerializedProperty _playerModelRootProp;
        private SerializedProperty _skinPrefabsProp;
        private SerializedProperty _currentSkinIndexProp;
        private SerializedProperty _applyOnStartProp;
        private SerializedProperty _createMissingExtraBonesProp;

        private void OnEnable()
        {
            _playerModelRootProp = serializedObject.FindProperty("_playerModelRoot");
            _skinPrefabsProp = serializedObject.FindProperty("_skinPrefabs");
            _currentSkinIndexProp = serializedObject.FindProperty("_currentSkinIndex");
            _applyOnStartProp = serializedObject.FindProperty("_applyOnStart");
            _createMissingExtraBonesProp = serializedObject.FindProperty("_createMissingExtraBones");
        }

        public override void OnInspectorGUI()
        {
            var swapper = (MdlPlayerSkinSwapper)target;
            serializedObject.Update();

            Transform resolvedModel = swapper.ResolvePlayerModelRoot();
            int boneCount = swapper.GetMappedBoneCount();

            EditorGUILayout.HelpBox(
                resolvedModel != null
                    ? $"Target PlayerModel: '{resolvedModel.name}' ({boneCount} Armature bones mapped).\n" +
                      "Swaps character meshes & materials by bone name without breaking bones, animations, or mounted weapons."
                    : "No PlayerModel with an Armature detected yet. Assign PlayerModel Root below.",
                resolvedModel != null && boneCount > 0 ? MessageType.Info : MessageType.Warning);

            EditorGUILayout.PropertyField(_playerModelRootProp, new GUIContent("PlayerModel Root"));
            EditorGUILayout.PropertyField(_applyOnStartProp, new GUIContent("Apply On Start"));
            EditorGUILayout.PropertyField(_createMissingExtraBonesProp, new GUIContent("Create Missing Extra Bones"));
            EditorGUILayout.PropertyField(_currentSkinIndexProp, new GUIContent("Current Skin Index"));

            EditorGUILayout.Space(4f);
            EditorGUILayout.PropertyField(_skinPrefabsProp, new GUIContent("Skin Prefabs"), true);

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Quick Skin Switch (Preserves Bones)", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(swapper.SkinPrefabs == null || swapper.SkinPrefabs.Count == 0))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("< Previous Skin", GUILayout.Height(26f)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(swapper.gameObject, "Previous Player Skin");
                    swapper.PreviousSkin();
                    EditorUtility.SetDirty(swapper);
                }
                if (GUILayout.Button("Next Skin >", GUILayout.Height(26f)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(swapper.gameObject, "Next Player Skin");
                    swapper.NextSkin();
                    EditorUtility.SetDirty(swapper);
                }
                EditorGUILayout.EndHorizontal();

                if (swapper.SkinPrefabs != null && swapper.SkinPrefabs.Count > 0)
                {
                    EditorGUILayout.Space(4f);
                    for (int i = 0; i < swapper.SkinPrefabs.Count; i++)
                    {
                        GameObject prefab = swapper.SkinPrefabs[i];
                        string label = prefab != null ? prefab.name : "<Missing Prefab>";
                        bool isCurrent = i == swapper.CurrentSkinIndex;

                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.LabelField(isCurrent ? $"● [{i}] {label}" : $"   [{i}] {label}",
                            isCurrent ? EditorStyles.boldLabel : EditorStyles.label);
                        using (new EditorGUI.DisabledScope(prefab == null))
                        {
                            if (GUILayout.Button("Swap", GUILayout.Width(64f)))
                            {
                                Undo.RegisterFullObjectHierarchyUndo(swapper.gameObject, $"Swap Skin {label}");
                                swapper.SwapSkin(i);
                                EditorUtility.SetDirty(swapper);
                            }
                        }
                        EditorGUILayout.EndHorizontal();
                    }
                }
            }

            EditorGUILayout.Space(6f);
            if (GUILayout.Button("Open Skin Swapper Tool..."))
                MdlSkinSwapperWindow.ShowWindow();
        }
    }
}
