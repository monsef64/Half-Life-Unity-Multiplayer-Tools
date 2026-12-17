using System;
using System.Collections.Generic;
using System.IO;
using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    /// <summary>
    /// Editor tool window under Half-Life Tools > Skin Swapper for configuring
    /// MdlPlayerSkinSwapper on a Player Root, batch-importing Half-Life player skin .mdl files,
    /// and swapping character skins without breaking Armature bones or animations.
    /// </summary>
    public sealed class MdlSkinSwapperWindow : EditorWindow
    {
        [SerializeField] private GameObject _targetPlayerObject;
        [SerializeField] private string _skinsOutputFolder = "Assets/HalfLifeModels/PlayerSkins";
        [SerializeField] private string _sourceSkinsFolder = string.Empty;

        private Vector2 _scrollPos;
        private string _lastStatus;
        private MessageType _lastStatusType = MessageType.Info;

        [MenuItem("Half-Life Tools/Skin Swapper", priority = 20)]
        public static void ShowWindow()
        {
            var window = GetWindow<MdlSkinSwapperWindow>("Skin Swapper");
            window.minSize = new Vector2(440f, 440f);
            window.Show();
        }

        private void OnEnable()
        {
            if (_targetPlayerObject == null && Selection.activeGameObject != null)
                _targetPlayerObject = Selection.activeGameObject;

            if (string.IsNullOrEmpty(_sourceSkinsFolder))
                _sourceSkinsFolder = GuessDefaultPlayerSkinsFolder();
        }

        private void OnGUI()
        {
            HandleDragAndDrop();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Half-Life Player Skin Swapper", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Attaches and configures MdlPlayerSkinSwapper on your Player Root.\n" +
                "Swaps meshes and materials while rebinding SkinnedMeshRenderer bones by name to the live Armature so bones, animations, and p_weapons never break.",
                MessageType.Info);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Target Player (Root or PlayerModel)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _targetPlayerObject = (GameObject)EditorGUILayout.ObjectField(
                "Target Player",
                _targetPlayerObject,
                typeof(GameObject),
                true);
            if (GUILayout.Button("Use Selected", GUILayout.Width(96f)) && Selection.activeGameObject != null)
                _targetPlayerObject = Selection.activeGameObject;
            EditorGUILayout.EndHorizontal();

            MdlPlayerSkinSwapper swapper = ResolveSwapperFromTarget();

            if (_targetPlayerObject != null && swapper == null)
            {
                EditorGUILayout.Space(4f);
                if (GUILayout.Button("Attach MdlPlayerSkinSwapper Script to Target", GUILayout.Height(28f)))
                {
                    swapper = Undo.AddComponent<MdlPlayerSkinSwapper>(_targetPlayerObject);
                    EditorUtility.SetDirty(_targetPlayerObject);
                    _lastStatus = $"Attached MdlPlayerSkinSwapper to '{_targetPlayerObject.name}'.";
                    _lastStatusType = MessageType.Info;
                }
            }

            if (swapper != null)
            {
                Transform modelRoot = swapper.ResolvePlayerModelRoot();
                int boneCount = swapper.GetMappedBoneCount();
                EditorGUILayout.LabelField(
                    $"Active Swapper: '{swapper.gameObject.name}' -> Model: '{(modelRoot != null ? modelRoot.name : "None")}' ({boneCount} bones)",
                    EditorStyles.miniLabel);

                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField("Batch Import Player Skins (.mdl Folder)", EditorStyles.boldLabel);

                EditorGUILayout.BeginHorizontal();
                _sourceSkinsFolder = EditorGUILayout.TextField("HL Skins Folder", _sourceSkinsFolder);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string initial = Directory.Exists(_sourceSkinsFolder) ? _sourceSkinsFolder : Application.dataPath;
                    string picked = EditorUtility.OpenFolderPanel("Select Half-Life Player Skins Folder (e.g. valve/models/player)", initial, string.Empty);
                    if (!string.IsNullOrEmpty(picked))
                        _sourceSkinsFolder = picked;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                _skinsOutputFolder = EditorGUILayout.TextField("Assets Output", _skinsOutputFolder);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Select Output Folder Inside Assets", Application.dataPath, string.Empty);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        string rel = MdlModelImporterWindow.ToProjectRelativeAssetsPath(picked);
                        if (!string.IsNullOrEmpty(rel))
                            _skinsOutputFolder = rel;
                        else
                            EditorUtility.DisplayDialog("Invalid Folder", "Please select a folder inside Assets.", "OK");
                    }
                }
                EditorGUILayout.EndHorizontal();

                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_sourceSkinsFolder) || !Directory.Exists(_sourceSkinsFolder)))
                {
                    if (GUILayout.Button("Import All Skin .mdl Files from Folder & Add to Swapper", GUILayout.Height(26f)))
                        ImportSkinsFromFolder(swapper);
                }

                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField("Registered Skin Prefabs (Drag Prefabs or .mdl Here)", EditorStyles.boldLabel);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("< Previous", GUILayout.Height(24f)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(swapper.gameObject, "Previous Player Skin");
                    swapper.PreviousSkin();
                    EditorUtility.SetDirty(swapper);
                }
                if (GUILayout.Button("Next >", GUILayout.Height(24f)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(swapper.gameObject, "Next Player Skin");
                    swapper.NextSkin();
                    EditorUtility.SetDirty(swapper);
                }
                if (GUILayout.Button("Clear List", GUILayout.Width(84f), GUILayout.Height(24f)))
                {
                    Undo.RecordObject(swapper, "Clear Skin Prefabs");
                    swapper.SkinPrefabs.Clear();
                    EditorUtility.SetDirty(swapper);
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4f);

                if (swapper.SkinPrefabs.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        "No skin prefabs registered yet.\n" +
                        "Drag imported player Prefabs (or .mdl files) onto this window, or use Batch Import above.",
                        MessageType.None);
                }
                else
                {
                    for (int i = 0; i < swapper.SkinPrefabs.Count; i++)
                    {
                        GameObject prefab = swapper.SkinPrefabs[i];
                        bool isCurrent = i == swapper.CurrentSkinIndex;

                        EditorGUILayout.BeginHorizontal();
                        EditorGUI.BeginChangeCheck();
                        var updated = (GameObject)EditorGUILayout.ObjectField(
                            isCurrent ? $"● Skin {i}" : $"Skin {i}",
                            prefab,
                            typeof(GameObject),
                            false);
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(swapper, "Change Skin Prefab");
                            swapper.SkinPrefabs[i] = updated;
                            EditorUtility.SetDirty(swapper);
                        }

                        using (new EditorGUI.DisabledScope(updated == null))
                        {
                            if (GUILayout.Button("Swap", GUILayout.Width(58f)))
                            {
                                Undo.RegisterFullObjectHierarchyUndo(swapper.gameObject, $"Swap Skin {updated.name}");
                                swapper.SwapSkin(i);
                                EditorUtility.SetDirty(swapper);
                                _lastStatus = $"Swapped to skin '{updated.name}' without breaking bones.";
                                _lastStatusType = MessageType.Info;
                            }
                        }

                        if (GUILayout.Button("X", GUILayout.Width(24f)))
                        {
                            Undo.RecordObject(swapper, "Remove Skin Prefab");
                            swapper.SkinPrefabs.RemoveAt(i);
                            EditorUtility.SetDirty(swapper);
                            i--;
                        }

                        EditorGUILayout.EndHorizontal();
                    }
                }
            }

            if (!string.IsNullOrEmpty(_lastStatus))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(_lastStatus, _lastStatusType);
            }

            EditorGUILayout.EndScrollView();
        }

        private MdlPlayerSkinSwapper ResolveSwapperFromTarget()
        {
            if (_targetPlayerObject == null)
                return null;

            var swapper = _targetPlayerObject.GetComponent<MdlPlayerSkinSwapper>();
            if (swapper != null)
                return swapper;

            return _targetPlayerObject.GetComponentInParent<MdlPlayerSkinSwapper>();
        }

        private void HandleDragAndDrop()
        {
            Event evt = Event.current;
            if (evt == null || (evt.type != EventType.DragUpdated && evt.type != EventType.DragPerform))
                return;

            MdlPlayerSkinSwapper swapper = ResolveSwapperFromTarget();

            if (DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0)
            {
                bool hasGameObject = false;
                for (int i = 0; i < DragAndDrop.objectReferences.Length; i++)
                {
                    if (DragAndDrop.objectReferences[i] is GameObject)
                    {
                        hasGameObject = true;
                        break;
                    }
                }

                if (hasGameObject)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        if (swapper == null)
                        {
                            if (DragAndDrop.objectReferences[0] is GameObject firstGo)
                                _targetPlayerObject = firstGo;
                        }
                        else
                        {
                            Undo.RecordObject(swapper, "Add Skin Prefabs");
                            for (int i = 0; i < DragAndDrop.objectReferences.Length; i++)
                            {
                                if (DragAndDrop.objectReferences[i] is GameObject skinGo &&
                                    skinGo != swapper.gameObject &&
                                    !swapper.SkinPrefabs.Contains(skinGo))
                                {
                                    swapper.SkinPrefabs.Add(skinGo);
                                }
                            }
                            EditorUtility.SetDirty(swapper);
                        }
                        Repaint();
                    }
                    evt.Use();
                    return;
                }
            }

            if (swapper != null && DragAndDrop.paths != null && DragAndDrop.paths.Length > 0)
            {
                bool hasMdl = false;
                for (int i = 0; i < DragAndDrop.paths.Length; i++)
                {
                    if (DragAndDrop.paths[i].EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
                    {
                        hasMdl = true;
                        break;
                    }
                }

                if (hasMdl)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        ImportMdlPathsIntoSwapper(swapper, DragAndDrop.paths);
                        Repaint();
                    }
                    evt.Use();
                }
            }
        }

        private void ImportSkinsFromFolder(MdlPlayerSkinSwapper swapper)
        {
            if (swapper == null || string.IsNullOrWhiteSpace(_sourceSkinsFolder) || !Directory.Exists(_sourceSkinsFolder))
                return;

            string[] allMdls = Directory.GetFiles(_sourceSkinsFolder, "*.mdl", SearchOption.AllDirectories);
            var mainMdls = new List<string>();
            for (int i = 0; i < allMdls.Length; i++)
            {
                if (IsCompanionMdlFile(allMdls[i]))
                    continue;
                mainMdls.Add(allMdls[i]);
            }

            mainMdls.Sort(StringComparer.OrdinalIgnoreCase);
            ImportMdlPathsIntoSwapper(swapper, mainMdls.ToArray());
        }

        private void ImportMdlPathsIntoSwapper(MdlPlayerSkinSwapper swapper, string[] paths)
        {
            MdlImportOptions skinOpts = MdlImportSettings.LoadDefaultOptions();
            skinOpts.importAnimations = false;
            skinOpts.importHitBoxes = false;
            skinOpts.importAttachments = false;
            skinOpts.importPlayerWeapons = false;
            skinOpts.importViewModelWeapons = false;
            skinOpts.pWeaponFiles = null;
            skinOpts.vWeaponFiles = null;

            int added = 0;
            Undo.RecordObject(swapper, "Import Skin Prefabs");

            for (int i = 0; i < paths.Length; i++)
            {
                string p = paths[i];
                if (string.IsNullOrWhiteSpace(p) || !p.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) || !File.Exists(p))
                    continue;

                if (IsCompanionMdlFile(p))
                    continue;

                GameObject prefab = MdlModelImporterWindow.ImportMdlToPrefabAsset(
                    p,
                    _skinsOutputFolder,
                    skinOpts,
                    out _,
                    out _,
                    out _);

                if (prefab != null && !swapper.SkinPrefabs.Contains(prefab))
                {
                    swapper.SkinPrefabs.Add(prefab);
                    added++;
                }
            }

            EditorUtility.SetDirty(swapper);
            _lastStatus = $"Imported and added {added} skin prefab(s) to '{swapper.gameObject.name}'.";
            _lastStatusType = added > 0 ? MessageType.Info : MessageType.Warning;
        }

        private static bool IsCompanionMdlFile(string fullPath)
        {
            string stem = Path.GetFileNameWithoutExtension(fullPath);
            if (string.IsNullOrEmpty(stem))
                return true;

            // *T.mdl external texture file (only treat as companion if <base>.mdl exists alongside it, so 'scientist.mdl' / 'hgrunt.mdl' are kept!)
            if (stem.EndsWith("t", StringComparison.OrdinalIgnoreCase) && stem.Length > 1)
            {
                string dir = Path.GetDirectoryName(fullPath);
                string baseMdl = Path.Combine(dir ?? string.Empty, stem.Substring(0, stem.Length - 1) + ".mdl");
                if (File.Exists(baseMdl))
                    return true;
            }

            // Sequence group file (e.g. barney01.mdl) when <base>.mdl exists
            if (stem.Length >= 3 &&
                char.IsDigit(stem[stem.Length - 2]) &&
                char.IsDigit(stem[stem.Length - 1]))
            {
                string dir = Path.GetDirectoryName(fullPath);
                string baseMdl = Path.Combine(dir ?? string.Empty, stem.Substring(0, stem.Length - 2) + ".mdl");
                if (File.Exists(baseMdl))
                    return true;
            }

            return false;
        }

        private static string GuessDefaultPlayerSkinsFolder()
        {
            string hlFolder = EditorPrefs.GetString(MdlImportSettings.PrefHalfLifeFolder, string.Empty);
            if (!string.IsNullOrWhiteSpace(hlFolder) && Directory.Exists(hlFolder))
            {
                string mod = EditorPrefs.GetString(MdlImportSettings.PrefModFolder, "valve");
                string modPlayer = Path.Combine(hlFolder, string.IsNullOrWhiteSpace(mod) ? "valve" : mod.Trim(), "models", "player");
                if (Directory.Exists(modPlayer))
                    return modPlayer;

                string valvePlayer = Path.Combine(hlFolder, "valve", "models", "player");
                if (Directory.Exists(valvePlayer))
                    return valvePlayer;
            }
            return string.Empty;
        }
    }
}
