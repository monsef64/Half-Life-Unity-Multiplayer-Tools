using System;
using System.IO;
using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    /// <summary>
    /// Editor window under Half-Life Tools > Player Setup that sets up a Player into the active scene
    /// with hierarchy: Root > PlayerModel (localPosition.y = 1.0 by default to align feet to Root),
    /// without creating or attaching any scripts.
    /// </summary>
    public sealed class MdlPlayerSetupWindow : EditorWindow
    {
        private enum ModelSourceMode
        {
            ExistingPrefab = 0,
            ImportMdlFile = 1
        }

        [SerializeField] private ModelSourceMode _sourceMode = ModelSourceMode.ImportMdlFile;
        [SerializeField] private GameObject _playerModelPrefab;
        [SerializeField] private string _mdlFilePath = string.Empty;
        [SerializeField] private string _outputFolder = "Assets/HalfLifeModels";

        [SerializeField] private string _rootName = "Root";
        [SerializeField] private string _playerModelName = "PlayerModel";
        [SerializeField] private float _playerModelYOffset = 1.0f;
        [SerializeField] private Vector3 _spawnPosition = Vector3.zero;

        [SerializeField] private bool _includeAnimations = true;
        [SerializeField] private bool _generateHitBoxes = false;
        [SerializeField] private bool _importPlayerWeapons = false;
        [SerializeField] private bool _importViewModelWeapons = false;

        [SerializeField] private bool _createViewModelCamera = true;
        [SerializeField] private string _cameraName = "ViewModelCamera";
        [SerializeField] private float _cameraEyeYOffset = GoldSrcCoordinates.PlayerStandingViewOffsetUnits * GoldSrcCoordinates.DefaultScale;
        [SerializeField] private float _cameraFieldOfView = 74f;
        [SerializeField] private float _cameraNearClip = 0.01f;
        [SerializeField] private bool _parentViewModelsToCamera = true;
        [SerializeField] private bool _attachSkinSwapperOnRoot = false;

        private Vector2 _scrollPos;
        private string _lastStatus;
        private MessageType _lastStatusType = MessageType.Info;

        [MenuItem("Half-Life Tools/Player Setup", priority = 15)]
        public static void ShowWindow()
        {
            var window = GetWindow<MdlPlayerSetupWindow>("Player Setup");
            window.minSize = new Vector2(440f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            MdlImportOptions defs = MdlImportSettings.LoadDefaultOptions();
            _outputFolder = MdlImportSettings.DefaultModelOutputFolder;
            _includeAnimations = defs.importAnimations;
            _generateHitBoxes = defs.importHitBoxes;
            _importPlayerWeapons = defs.importPlayerWeapons;
            _importViewModelWeapons = defs.importViewModelWeapons;
            _cameraEyeYOffset = GoldSrcCoordinates.GetPlayerEyeLocalPosition(defs.scale).y;

            if (_playerModelPrefab == null && Selection.activeObject is GameObject selectedGo)
            {
                _playerModelPrefab = selectedGo;
                _sourceMode = ModelSourceMode.ExistingPrefab;
            }
        }

        private void OnGUI()
        {
            HandleDragAndDrop();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Half-Life Player Setup", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Sets up a Player into the active scene with hierarchy:\n" +
                "  Root > PlayerModel (Y = 1 to match player foot)\n" +
                "Optionally creates a first-person Camera for v_weapons at player eye height.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            EditorGUILayout.LabelField("Player Model Source", EditorStyles.boldLabel);
            _sourceMode = (ModelSourceMode)GUILayout.Toolbar(
                (int)_sourceMode,
                new[] { "Use Existing Prefab / Model", "Import from .mdl File" });

            EditorGUILayout.Space(4f);

            if (_sourceMode == ModelSourceMode.ExistingPrefab)
            {
                _playerModelPrefab = (GameObject)EditorGUILayout.ObjectField(
                    "Player Model Prefab",
                    _playerModelPrefab,
                    typeof(GameObject),
                    true);
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                _mdlFilePath = EditorGUILayout.TextField("MDL Path", _mdlFilePath);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string initialDir = MdlModelImporterWindow.GetInitialMdlBrowseDirectory(_mdlFilePath);
                    string picked = EditorUtility.OpenFilePanel("Select Half-Life Player .mdl File", initialDir, "mdl");
                    if (!string.IsNullOrEmpty(picked))
                        _mdlFilePath = picked;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string pickedFolder = EditorUtility.OpenFolderPanel("Select Output Folder Inside Assets", Application.dataPath, string.Empty);
                    if (!string.IsNullOrEmpty(pickedFolder))
                    {
                        string rel = MdlModelImporterWindow.ToProjectRelativeAssetsPath(pickedFolder);
                        if (!string.IsNullOrEmpty(rel))
                            _outputFolder = rel;
                        else
                            EditorUtility.DisplayDialog("Invalid Output Folder", "Please select a folder inside this Unity project's Assets folder.", "OK");
                    }
                }
                EditorGUILayout.EndHorizontal();

                _includeAnimations = EditorGUILayout.ToggleLeft("Include Animations", _includeAnimations);
                _generateHitBoxes = EditorGUILayout.ToggleLeft("Generate Hitboxes", _generateHitBoxes);
                _importPlayerWeapons = EditorGUILayout.ToggleLeft("Import Player p_weapons", _importPlayerWeapons);
                _importViewModelWeapons = EditorGUILayout.ToggleLeft("Import Viewmodel v_weapons", _importViewModelWeapons);

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Uses defaults from MDL Import Settings", EditorStyles.miniLabel);
                if (GUILayout.Button("MDL Settings...", GUILayout.Width(110f)))
                    MdlImportSettingsWindow.ShowWindow();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Scene Hierarchy & Alignment", EditorStyles.boldLabel);
            _rootName = EditorGUILayout.TextField("Root Name", _rootName);
            _playerModelName = EditorGUILayout.TextField("PlayerModel Name", _playerModelName);

            EditorGUILayout.BeginHorizontal();
            _playerModelYOffset = EditorGUILayout.FloatField("PlayerModel Y Offset", _playerModelYOffset);
            if (GUILayout.Button("Y = 1", GUILayout.Width(60f)))
                _playerModelYOffset = 1.0f;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            _spawnPosition = EditorGUILayout.Vector3Field("Spawn Position", _spawnPosition);
            if (GUILayout.Button("Scene Pivot", GUILayout.Width(86f)) && SceneView.lastActiveSceneView != null)
                _spawnPosition = SceneView.lastActiveSceneView.pivot;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Viewmodel Camera (v_weapons)", EditorStyles.boldLabel);
            _createViewModelCamera = EditorGUILayout.ToggleLeft("Create Camera for v_weapons", _createViewModelCamera);
            if (_createViewModelCamera)
            {
                EditorGUI.indentLevel++;
                _cameraName = EditorGUILayout.TextField("Camera Name", _cameraName);

                EditorGUILayout.BeginHorizontal();
                _cameraEyeYOffset = EditorGUILayout.FloatField("Eye Y Offset (vs PlayerModel)", _cameraEyeYOffset);
                if (GUILayout.Button("Eye (0.7112)", GUILayout.Width(96f)))
                    _cameraEyeYOffset = GoldSrcCoordinates.GetPlayerEyeLocalPosition().y;
                EditorGUILayout.EndHorizontal();

                _cameraFieldOfView = EditorGUILayout.Slider("Field of View", _cameraFieldOfView, 40f, 120f);
                _cameraNearClip = EditorGUILayout.FloatField("Near Clip Plane", _cameraNearClip);
                _parentViewModelsToCamera = EditorGUILayout.ToggleLeft("Parent ViewModels under Camera (if present)", _parentViewModelsToCamera);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Skin Swapper (Optional)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _attachSkinSwapperOnRoot = EditorGUILayout.ToggleLeft("Attach MdlPlayerSkinSwapper on Root", _attachSkinSwapperOnRoot);
            if (GUILayout.Button("Skin Swapper...", GUILayout.Width(115f)))
                MdlSkinSwapperWindow.ShowWindow();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(12f);

            bool canSetup = _sourceMode == ModelSourceMode.ExistingPrefab
                ? _playerModelPrefab != null
                : (!string.IsNullOrWhiteSpace(_mdlFilePath) && File.Exists(_mdlFilePath));

            using (new EditorGUI.DisabledScope(!canSetup))
            {
                if (GUILayout.Button("Setup Player to Scene", GUILayout.Height(34f)))
                    SetupPlayerInScene();
            }

            if (!string.IsNullOrEmpty(_lastStatus))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.HelpBox(_lastStatus, _lastStatusType);
            }

            EditorGUILayout.EndScrollView();
        }

        private void HandleDragAndDrop()
        {
            Event evt = Event.current;
            if (evt == null || (evt.type != EventType.DragUpdated && evt.type != EventType.DragPerform))
                return;

            if (DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0)
            {
                if (DragAndDrop.objectReferences[0] is GameObject draggedGo)
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        _sourceMode = ModelSourceMode.ExistingPrefab;
                        _playerModelPrefab = draggedGo;
                        Repaint();
                    }
                    evt.Use();
                    return;
                }
            }

            if (DragAndDrop.paths != null && DragAndDrop.paths.Length > 0)
            {
                string path = DragAndDrop.paths[0];
                if (path.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        _sourceMode = ModelSourceMode.ImportMdlFile;
                        _mdlFilePath = path;
                        Repaint();
                    }
                    evt.Use();
                }
            }
        }

        private void SetupPlayerInScene()
        {
            GameObject sourceModel = _playerModelPrefab;

            if (_sourceMode == ModelSourceMode.ImportMdlFile)
            {
                MdlImportOptions options = MdlImportSettings.LoadDefaultOptions();
                options.importAnimations = _includeAnimations;
                options.importHitBoxes = _generateHitBoxes;
                options.importPlayerWeapons = _importPlayerWeapons;
                options.importViewModelWeapons = _importViewModelWeapons;
                if (options.importPlayerWeapons)
                    options.pWeaponFiles = MdlImportSettings.ResolveSelectedPWeaponEntries(_mdlFilePath);
                if (options.importViewModelWeapons)
                    options.vWeaponFiles = MdlImportSettings.ResolveSelectedVWeaponEntries(_mdlFilePath);

                sourceModel = MdlModelImporterWindow.ImportMdlToPrefabAsset(
                    _mdlFilePath,
                    _outputFolder,
                    options,
                    out string prefabPath,
                    out _,
                    out _);

                if (sourceModel == null)
                {
                    _lastStatus = "Failed to import .mdl model.";
                    _lastStatusType = MessageType.Error;
                    return;
                }

                _playerModelPrefab = sourceModel;
            }

            if (sourceModel == null)
            {
                _lastStatus = "Select a Player Model Prefab or .mdl file first.";
                _lastStatusType = MessageType.Warning;
                return;
            }

            string cleanRootName = string.IsNullOrWhiteSpace(_rootName) ? "Root" : _rootName.Trim();
            string cleanModelName = string.IsNullOrWhiteSpace(_playerModelName) ? "PlayerModel" : _playerModelName.Trim();

            var rootObj = new GameObject(cleanRootName);
            rootObj.transform.position = _spawnPosition;
            rootObj.transform.rotation = Quaternion.identity;
            rootObj.transform.localScale = Vector3.one;

            GameObject modelInstance = null;
            if (PrefabUtility.IsPartOfPrefabAsset(sourceModel))
                modelInstance = PrefabUtility.InstantiatePrefab(sourceModel) as GameObject;

            if (modelInstance == null)
                modelInstance = Instantiate(sourceModel);

            modelInstance.name = cleanModelName;
            modelInstance.transform.SetParent(rootObj.transform, false);
            modelInstance.transform.localPosition = new Vector3(0f, _playerModelYOffset, 0f);
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            string cameraSummary = string.Empty;
            if (_createViewModelCamera)
            {
                string cleanCamName = string.IsNullOrWhiteSpace(_cameraName) ? "ViewModelCamera" : _cameraName.Trim();
                var camObj = new GameObject(cleanCamName);
                camObj.transform.SetParent(rootObj.transform, false);
                camObj.transform.localPosition = new Vector3(0f, _playerModelYOffset + _cameraEyeYOffset, 0f);
                camObj.transform.localRotation = Quaternion.identity;
                camObj.transform.localScale = Vector3.one;

                var cam = camObj.AddComponent<Camera>();
                cam.fieldOfView = Mathf.Clamp(_cameraFieldOfView, 1f, 179f);
                cam.nearClipPlane = Mathf.Max(0.001f, _cameraNearClip);

                if (_parentViewModelsToCamera)
                {
                    Transform viewModels = modelInstance.transform.Find("ViewModels");
                    if (viewModels != null)
                    {
                        if (PrefabUtility.IsPartOfPrefabInstance(modelInstance))
                        {
                            PrefabUtility.UnpackPrefabInstance(
                                modelInstance,
                                PrefabUnpackMode.OutermostRoot,
                                InteractionMode.AutomatedAction);
                        }
                        viewModels.SetParent(camObj.transform, true);
                    }
                }

                cameraSummary = $" + '{cleanCamName}' (Y={_playerModelYOffset + _cameraEyeYOffset:0.####}, near={cam.nearClipPlane:0.###})";
            }

            if (_attachSkinSwapperOnRoot)
            {
                var swapper = rootObj.AddComponent<MdlPlayerSkinSwapper>();
                swapper.PlayerModelRoot = modelInstance.transform;
            }

            Undo.RegisterCreatedObjectUndo(rootObj, $"Setup {cleanRootName}");
            Selection.activeGameObject = rootObj;
            EditorGUIUtility.PingObject(rootObj);

            _lastStatus = $"Created '{cleanRootName} > {cleanModelName}' in scene at {_spawnPosition} (PlayerModel local Y = {_playerModelYOffset:0.###}){cameraSummary}.";
            _lastStatusType = MessageType.Info;
        }
    }
}
