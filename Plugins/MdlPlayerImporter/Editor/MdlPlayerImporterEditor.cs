using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    [CustomEditor(typeof(MdlPlayerImporter))]
    [CanEditMultipleObjects]
    public sealed class MdlPlayerImporterEditor : ScriptedImporterEditor
    {
        private SerializedProperty _optionsProp;

        public override void OnEnable()
        {
            base.OnEnable();
            _optionsProp = serializedObject.FindProperty("options");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField("Half-Life MDL Player Importer", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Imports GoldSrc (.mdl v10) player models with skeletal animations, hitboxes, attachments, " +
                "and materials using Unity's Legacy Shaders/Diffuse shader.",
                MessageType.Info);

            EditorGUILayout.Space(4f);

            if (_optionsProp != null)
            {
                DrawProperty("scale", "Scale (GoldSrc -> Meters)");
                DrawProperty("skinFamily", "Skin Family");
                DrawProperty("onlyDefaultBodyPartModels", "Only Default BodyPart Models");

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Animations", EditorStyles.boldLabel);
                DrawProperty("importAnimations", "Include Animations");
                DrawProperty("animationMode", "Animation Mode");
                DrawProperty("zeroMotionBoneMovement", "Zero Motion Bone Movement");
                DrawProperty("importAnimationEvents", "Import Animation Events");

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Textures & Legacy Diffuse Materials", EditorStyles.boldLabel);
                DrawProperty("useCutoutForMaskedTextures", "Cutout Diffuse For Masked Textures");
                DrawProperty("textureFilterMode", "Texture Filter Mode");

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Player HitBoxes & Attachments", EditorStyles.boldLabel);
                DrawProperty("importHitBoxes", "Generate Hitboxes");
                DrawProperty("hitBoxCollidersAsTriggers", "HitBox Colliders As Triggers");
                DrawProperty("importAttachments", "Import Attachments");

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField("Player Weapons (p_weapons)", EditorStyles.boldLabel);
                DrawProperty("importPlayerWeapons", "Import Player p_weapons");
                DrawProperty("importViewModelWeapons", "Import Viewmodel v_weapons");
                if (GUILayout.Button("Configure Selected p_weapons & v_weapons (MDL Settings)..."))
                    MdlImportSettingsWindow.ShowWindow();
            }

            EditorGUILayout.Space(8f);
            serializedObject.ApplyModifiedProperties();
            ApplyRevertGUI();
        }

        private void DrawProperty(string relativePath, string label)
        {
            var prop = _optionsProp.FindPropertyRelative(relativePath);
            if (prop != null)
                EditorGUILayout.PropertyField(prop, new GUIContent(label));
        }
    }
}
