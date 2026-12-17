using System;
using System.Collections.Generic;
using System.IO;
using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    /// <summary>
    /// Settings window under Half-Life Tools > MDL Import Settings for configuring default
    /// MDL import options and selecting which player p_weapons to attach on player models.
    /// </summary>
    public sealed class MdlImportSettingsWindow : EditorWindow
    {
        private MdlImportOptions _options;
        private string _defaultOutputFolder;
        private List<MdlPWeaponInfo> _availableWeapons = new List<MdlPWeaponInfo>();
        private HashSet<string> _selectedWeaponIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private List<MdlPWeaponInfo> _availableViewModels = new List<MdlPWeaponInfo>();
        private HashSet<string> _selectedViewModelIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Vector2 _scrollPos;

        [MenuItem("Half-Life Tools/MDL Import Settings", priority = 101)]
        public static void ShowWindow()
        {
            var window = GetWindow<MdlImportSettingsWindow>("MDL Import Settings");
            window.minSize = new Vector2(480f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            ReloadFromSettings();
        }

        private void ReloadFromSettings()
        {
            _options = MdlImportSettings.LoadDefaultOptions();
            _defaultOutputFolder = MdlImportSettings.DefaultModelOutputFolder;
            _availableWeapons = MdlImportSettings.GetAvailablePWeapons();
            _selectedWeaponIds = MdlImportSettings.GetSelectedPWeaponIds();
            _availableViewModels = MdlImportSettings.GetAvailableVWeapons();
            _selectedViewModelIds = MdlImportSettings.GetSelectedVWeaponIds();
        }

        private void OnGUI()
        {
            if (_options == null)
                ReloadFromSettings();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("MDL Import Settings (Defaults)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Default settings applied when opening Half-Life Tools > Model Importer and when importing new .mdl assets into Assets/.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            EditorGUI.BeginChangeCheck();

            // Output folder
            EditorGUILayout.LabelField("Destination", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _defaultOutputFolder = EditorGUILayout.TextField("Default Model Output", _defaultOutputFolder);
            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string picked = EditorUtility.OpenFolderPanel("Select Default Output Folder Inside Assets", Application.dataPath, string.Empty);
                if (!string.IsNullOrEmpty(picked))
                {
                    string norm = Path.GetFullPath(picked).Replace('\\', '/').TrimEnd('/');
                    string data = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
                    if (string.Equals(norm, data, StringComparison.OrdinalIgnoreCase))
                        _defaultOutputFolder = "Assets";
                    else if (norm.StartsWith(data + "/", StringComparison.OrdinalIgnoreCase))
                        _defaultOutputFolder = "Assets" + norm.Substring(data.Length);
                    else
                        EditorUtility.DisplayDialog("Invalid Folder", "Please select a folder inside this project's Assets directory.", "OK");
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Model & Mesh", EditorStyles.boldLabel);
            _options.scale = EditorGUILayout.FloatField("Scale (GoldSrc -> Meters)", _options.scale);
            _options.skinFamily = EditorGUILayout.IntField("Skin Family", _options.skinFamily);
            _options.onlyDefaultBodyPartModels = EditorGUILayout.Toggle("Only Default BodyPart Models", _options.onlyDefaultBodyPartModels);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Animations", EditorStyles.boldLabel);
            _options.importAnimations = EditorGUILayout.Toggle("Include Animations", _options.importAnimations);
            _options.animationMode = (MdlAnimationMode)EditorGUILayout.EnumPopup("Animation Mode", _options.animationMode);
            _options.zeroMotionBoneMovement = EditorGUILayout.Toggle("Zero Motion Bone Movement", _options.zeroMotionBoneMovement);
            _options.importAnimationEvents = EditorGUILayout.Toggle("Import Animation Events", _options.importAnimationEvents);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Textures & Legacy Diffuse Materials", EditorStyles.boldLabel);
            _options.useCutoutForMaskedTextures = EditorGUILayout.Toggle("Cutout Diffuse For Masked", _options.useCutoutForMaskedTextures);
            _options.textureFilterMode = (MdlTextureFilterMode)EditorGUILayout.EnumPopup("Texture Filter Mode", _options.textureFilterMode);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Player HitBoxes & Attachments", EditorStyles.boldLabel);
            _options.importHitBoxes = EditorGUILayout.Toggle("Generate Hitboxes", _options.importHitBoxes);
            _options.hitBoxCollidersAsTriggers = EditorGUILayout.Toggle("HitBox Colliders As Triggers", _options.hitBoxCollidersAsTriggers);
            _options.importAttachments = EditorGUILayout.Toggle("Import Attachments", _options.importAttachments);

            if (EditorGUI.EndChangeCheck())
            {
                MdlImportSettings.DefaultModelOutputFolder = _defaultOutputFolder;
                MdlImportSettings.SaveDefaultOptions(_options);
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Player p_weapons (World Held Models)", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            _options.importPlayerWeapons = EditorGUILayout.ToggleLeft(
                "Import Player p_weapons (ordered & mounted to right hand like normal game)",
                _options.importPlayerWeapons);
            if (EditorGUI.EndChangeCheck())
                MdlImportSettings.SaveDefaultOptions(_options);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select All"))
            {
                for (int i = 0; i < _availableWeapons.Count; i++)
                    _selectedWeaponIds.Add(_availableWeapons[i].Id);
                MdlImportSettings.SetSelectedPWeaponIds(_selectedWeaponIds);
            }
            if (GUILayout.Button("Select None"))
            {
                _selectedWeaponIds.Clear();
                MdlImportSettings.SetSelectedPWeaponIds(_selectedWeaponIds);
            }
            if (GUILayout.Button("Refresh Mod Weapons"))
            {
                _availableWeapons = MdlImportSettings.GetAvailablePWeapons();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Select p_weapons to Import (ordered by game slot):", EditorStyles.miniBoldLabel);

            EditorGUI.BeginChangeCheck();
            int half = (_availableWeapons.Count + 1) / 2;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical();
            for (int i = 0; i < half && i < _availableWeapons.Count; i++)
                DrawWeaponCheckbox(_availableWeapons[i]);
            EditorGUILayout.EndVertical();

            EditorGUILayout.BeginVertical();
            for (int i = half; i < _availableWeapons.Count; i++)
                DrawWeaponCheckbox(_availableWeapons[i]);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            if (EditorGUI.EndChangeCheck())
                MdlImportSettings.SetSelectedPWeaponIds(_selectedWeaponIds);

            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("Viewmodel Weapons (v_weapons / First-Person)", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            _options.importViewModelWeapons = EditorGUILayout.ToggleLeft(
                "Import Player v_weapons (adjusted to player eye/view origin)",
                _options.importViewModelWeapons);
            if (EditorGUI.EndChangeCheck())
                MdlImportSettings.SaveDefaultOptions(_options);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select All"))
            {
                for (int i = 0; i < _availableViewModels.Count; i++)
                    _selectedViewModelIds.Add(_availableViewModels[i].Id);
                MdlImportSettings.SetSelectedVWeaponIds(_selectedViewModelIds);
            }
            if (GUILayout.Button("Select None"))
            {
                _selectedViewModelIds.Clear();
                MdlImportSettings.SetSelectedVWeaponIds(_selectedViewModelIds);
            }
            if (GUILayout.Button("Refresh Mod Viewmodels"))
            {
                _availableViewModels = MdlImportSettings.GetAvailableVWeapons();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Select v_weapons to Import (ordered by game slot):", EditorStyles.miniBoldLabel);

            EditorGUI.BeginChangeCheck();
            int vHalf = (_availableViewModels.Count + 1) / 2;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical();
            for (int i = 0; i < vHalf && i < _availableViewModels.Count; i++)
                DrawWeaponCheckbox(_availableViewModels[i], _selectedViewModelIds);
            EditorGUILayout.EndVertical();

            EditorGUILayout.BeginVertical();
            for (int i = vHalf; i < _availableViewModels.Count; i++)
                DrawWeaponCheckbox(_availableViewModels[i], _selectedViewModelIds);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            if (EditorGUI.EndChangeCheck())
                MdlImportSettings.SetSelectedVWeaponIds(_selectedViewModelIds);

            EditorGUILayout.Space(12f);
            if (GUILayout.Button("Reset MDL Settings to Defaults", GUILayout.Height(26f)))
            {
                MdlImportSettings.ResetToDefaults();
                ReloadFromSettings();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawWeaponCheckbox(MdlPWeaponInfo w)
        {
            DrawWeaponCheckbox(w, _selectedWeaponIds);
        }

        private static void DrawWeaponCheckbox(MdlPWeaponInfo w, HashSet<string> selectedSet)
        {
            bool wasChecked = selectedSet.Contains(w.Id);
            bool nowChecked = EditorGUILayout.ToggleLeft(w.Label, wasChecked);
            if (nowChecked != wasChecked)
            {
                if (nowChecked)
                    selectedSet.Add(w.Id);
                else
                    selectedSet.Remove(w.Id);
            }
        }
    }
}
