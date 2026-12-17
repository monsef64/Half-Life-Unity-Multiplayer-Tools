using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    /// <summary>
    /// Attach to a Player Root (or PlayerModel) to swap Half-Life character skins/models
    /// at runtime or in Edit Mode without breaking the Armature bones, Animation/Animator,
    /// HitBoxes, or mounted p_weapons / ViewModels.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Half-Life Tools/MDL Player Skin Swapper")]
    public sealed class MdlPlayerSkinSwapper : MonoBehaviour
    {
        [Tooltip("Optional explicit reference to PlayerModel. Auto-detected from child 'PlayerModel' or Armature if left empty.")]
        [SerializeField] private Transform _playerModelRoot;

        [Tooltip("List of imported GoldSrc player skin prefabs (e.g. gordon, barney, gina, hgrunt, helmet).")]
        [SerializeField] private List<GameObject> _skinPrefabs = new List<GameObject>();

        [Tooltip("Currently active skin index in Skin Prefabs.")]
        [SerializeField] private int _currentSkinIndex = -1;

        [Tooltip("Automatically apply Current Skin Index on Start() if >= 0.")]
        [SerializeField] private bool _applyOnStart = false;

        [Tooltip("If a skin prefab introduces extra bones missing from the active Armature, create them under their matching parent bone.")]
        [SerializeField] private bool _createMissingExtraBones = true;

        public Transform PlayerModelRoot
        {
            get => ResolvePlayerModelRoot();
            set => _playerModelRoot = value;
        }

        public List<GameObject> SkinPrefabs => _skinPrefabs;
        public int CurrentSkinIndex => _currentSkinIndex;

        private void Start()
        {
            if (_applyOnStart && _currentSkinIndex >= 0 && _currentSkinIndex < _skinPrefabs.Count)
                SwapSkin(_currentSkinIndex);
        }

        /// <summary>Swaps to the skin prefab at <paramref name="index"/> without breaking bones.</summary>
        public bool SwapSkin(int index)
        {
            if (_skinPrefabs == null || index < 0 || index >= _skinPrefabs.Count)
                return false;

            GameObject prefab = _skinPrefabs[index];
            if (prefab == null)
                return false;

            if (!ApplySkinPrefab(prefab))
                return false;

            _currentSkinIndex = index;
            return true;
        }

        /// <summary>Swaps to the first skin prefab whose name matches <paramref name="skinName"/> (case-insensitive).</summary>
        public bool SwapSkin(string skinName)
        {
            if (string.IsNullOrWhiteSpace(skinName) || _skinPrefabs == null)
                return false;

            string target = skinName.Trim();
            for (int i = 0; i < _skinPrefabs.Count; i++)
            {
                if (_skinPrefabs[i] != null &&
                    _skinPrefabs[i].name.Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    return SwapSkin(i);
                }
            }

            return false;
        }

        /// <summary>Cycles to the next skin prefab in the list.</summary>
        [ContextMenu("Next Skin")]
        public bool NextSkin()
        {
            if (_skinPrefabs == null || _skinPrefabs.Count == 0)
                return false;

            int next = (_currentSkinIndex + 1) % _skinPrefabs.Count;
            if (next < 0) next = 0;
            return SwapSkin(next);
        }

        /// <summary>Cycles to the previous skin prefab in the list.</summary>
        [ContextMenu("Previous Skin")]
        public bool PreviousSkin()
        {
            if (_skinPrefabs == null || _skinPrefabs.Count == 0)
                return false;

            int prev = _currentSkinIndex <= 0 ? _skinPrefabs.Count - 1 : _currentSkinIndex - 1;
            return SwapSkin(prev);
        }

        /// <summary>
        /// Applies all character bodypart meshes and materials from <paramref name="skinPrefab"/>
        /// onto the active PlayerModel while rebinding every SkinnedMeshRenderer's bones by name
        /// to the active Armature.
        /// </summary>
        public bool ApplySkinPrefab(GameObject skinPrefab)
        {
            if (skinPrefab == null)
                return false;

            Transform targetModelRoot = ResolvePlayerModelRoot();
            if (targetModelRoot == null)
            {
                Debug.LogWarning("[MdlPlayerSkinSwapper] Could not locate PlayerModel root with an Armature.", this);
                return false;
            }

            Transform sourceModelRoot = UnwrapSkinSourceRoot(skinPrefab.transform);
            if (sourceModelRoot == null)
                return false;

            Transform targetArmature = FindChildIgnoreCase(targetModelRoot, "Armature");
            var targetBones = CollectBoneLookup(targetModelRoot, targetArmature, out Transform fallbackRootBone);
            if (targetBones.Count == 0)
            {
                Debug.LogWarning($"[MdlPlayerSkinSwapper] Target '{targetModelRoot.name}' has no bones to bind to.", this);
                return false;
            }

            if (_createMissingExtraBones)
                EnsureMissingBones(sourceModelRoot, targetArmature, targetBones);

            // Collect existing character bodypart renderer GameObjects on target (never touching Armature, Weapons, ViewModels)
            var existingRenderers = new List<Renderer>();
            CollectCharacterRenderers(targetModelRoot, existingRenderers);

            var existingByRelPath = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            var unusedRenderers = new HashSet<GameObject>();
            for (int i = 0; i < existingRenderers.Count; i++)
            {
                if (existingRenderers[i] == null)
                    continue;

                GameObject go = existingRenderers[i].gameObject;
                string rel = GetRelativePath(targetModelRoot, go.transform);
                if (!existingByRelPath.ContainsKey(rel))
                    existingByRelPath[rel] = go;
                unusedRenderers.Add(go);
            }

            // Collect source bodypart renderers from skinPrefab
            var sourceRenderers = new List<Renderer>();
            CollectCharacterRenderers(sourceModelRoot, sourceRenderers);

            if (sourceRenderers.Count == 0)
            {
                Debug.LogWarning($"[MdlPlayerSkinSwapper] Skin prefab '{skinPrefab.name}' has no character renderers.", this);
                return false;
            }

            for (int i = 0; i < sourceRenderers.Count; i++)
            {
                Renderer srcRenderer = sourceRenderers[i];
                if (srcRenderer == null)
                    continue;

                string relPath = GetRelativePath(sourceModelRoot, srcRenderer.transform);
                GameObject dstObj = GetOrCreateBodyPartNode(targetModelRoot, relPath, existingByRelPath);
                unusedRenderers.Remove(dstObj);

                dstObj.SetActive(srcRenderer.gameObject.activeSelf);

                if (srcRenderer is SkinnedMeshRenderer srcSmr)
                {
                    var mr = dstObj.GetComponent<MeshRenderer>();
                    if (mr != null) mr.enabled = false;

                    var dstSmr = dstObj.GetComponent<SkinnedMeshRenderer>();
                    if (dstSmr == null)
                        dstSmr = dstObj.AddComponent<SkinnedMeshRenderer>();
                    dstSmr.enabled = true;

                    Transform[] srcBones = srcSmr.bones;
                    var remappedBones = new Transform[srcBones != null ? srcBones.Length : 0];
                    for (int b = 0; b < remappedBones.Length; b++)
                    {
                        Transform sb = srcBones[b];
                        if (sb != null && targetBones.TryGetValue(sb.name, out Transform matched))
                            remappedBones[b] = matched;
                        else
                            remappedBones[b] = fallbackRootBone;
                    }

                    Transform remappedRootBone = fallbackRootBone;
                    if (srcSmr.rootBone != null && targetBones.TryGetValue(srcSmr.rootBone.name, out Transform matchedRoot))
                        remappedRootBone = matchedRoot;

                    dstSmr.sharedMesh = srcSmr.sharedMesh;
                    dstSmr.sharedMaterials = srcSmr.sharedMaterials;
                    dstSmr.bones = remappedBones;
                    dstSmr.rootBone = remappedRootBone;
                    dstSmr.updateWhenOffscreen = srcSmr.updateWhenOffscreen;
                    dstSmr.localBounds = srcSmr.localBounds;
                    dstSmr.shadowCastingMode = srcSmr.shadowCastingMode;
                    dstSmr.receiveShadows = srcSmr.receiveShadows;
                }
                else if (srcRenderer is MeshRenderer srcMr)
                {
                    var smr = dstObj.GetComponent<SkinnedMeshRenderer>();
                    if (smr != null) smr.enabled = false;

                    var srcMf = srcRenderer.GetComponent<MeshFilter>();
                    var dstMf = dstObj.GetComponent<MeshFilter>();
                    if (dstMf == null)
                        dstMf = dstObj.AddComponent<MeshFilter>();
                    dstMf.sharedMesh = srcMf != null ? srcMf.sharedMesh : null;

                    var dstMr = dstObj.GetComponent<MeshRenderer>();
                    if (dstMr == null)
                        dstMr = dstObj.AddComponent<MeshRenderer>();
                    dstMr.enabled = true;
                    dstMr.sharedMaterials = srcMr.sharedMaterials;
                    dstMr.shadowCastingMode = srcMr.shadowCastingMode;
                    dstMr.receiveShadows = srcMr.receiveShadows;
                }
            }

            // Disable leftover renderers from any previous skin with more bodyparts (safe on prefab instances)
            foreach (GameObject leftover in unusedRenderers)
            {
                if (leftover != null)
                    leftover.SetActive(false);
            }

            return true;
        }

        /// <summary>Returns the number of mapped bones currently detected on the target PlayerModel.</summary>
        public int GetMappedBoneCount()
        {
            Transform targetModelRoot = ResolvePlayerModelRoot();
            if (targetModelRoot == null)
                return 0;

            Transform targetArmature = FindChildIgnoreCase(targetModelRoot, "Armature");
            return CollectBoneLookup(targetModelRoot, targetArmature, out _).Count;
        }

        public Transform ResolvePlayerModelRoot()
        {
            if (_playerModelRoot != null)
                return _playerModelRoot;

            Transform namedPlayerModel = FindChildIgnoreCase(transform, "PlayerModel");
            if (namedPlayerModel != null)
                return namedPlayerModel;

            if (FindChildIgnoreCase(transform, "Armature") != null || HasDirectCharacterRenderer(transform))
                return transform;

            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (FindChildIgnoreCase(child, "Armature") != null)
                    return child;
            }

            return transform;
        }

        private static Transform UnwrapSkinSourceRoot(Transform sourceRoot)
        {
            if (sourceRoot == null)
                return null;

            Transform childPlayerModel = FindChildIgnoreCase(sourceRoot, "PlayerModel");
            if (childPlayerModel != null && FindChildIgnoreCase(childPlayerModel, "Armature") != null)
                return childPlayerModel;

            return sourceRoot;
        }

        private static Dictionary<string, Transform> CollectBoneLookup(
            Transform modelRoot,
            Transform armature,
            out Transform fallbackRootBone)
        {
            var lookup = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            fallbackRootBone = null;

            if (armature != null)
            {
                CollectBonesRecursive(armature, lookup, ref fallbackRootBone);
                return lookup;
            }

            var smr = modelRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.bones != null)
            {
                for (int i = 0; i < smr.bones.Length; i++)
                {
                    Transform b = smr.bones[i];
                    if (b == null) continue;
                    if (fallbackRootBone == null) fallbackRootBone = b;
                    if (!lookup.ContainsKey(b.name))
                        lookup[b.name] = b;
                }
                if (smr.rootBone != null)
                    fallbackRootBone = smr.rootBone;
            }

            return lookup;
        }

        private static void CollectBonesRecursive(
            Transform current,
            Dictionary<string, Transform> lookup,
            ref Transform fallbackRootBone)
        {
            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (IsReservedAttachmentContainer(child.name))
                    continue;

                if (fallbackRootBone == null)
                    fallbackRootBone = child;

                if (!lookup.ContainsKey(child.name))
                    lookup[child.name] = child;

                CollectBonesRecursive(child, lookup, ref fallbackRootBone);
            }
        }

        private static void EnsureMissingBones(
            Transform sourceModelRoot,
            Transform targetArmature,
            Dictionary<string, Transform> targetBones)
        {
            if (targetArmature == null)
                return;

            Transform sourceArmature = FindChildIgnoreCase(sourceModelRoot, "Armature");
            if (sourceArmature == null)
                return;

            EnsureBonesRecursive(sourceArmature, targetArmature, targetBones);
        }

        private static void EnsureBonesRecursive(
            Transform sourceParent,
            Transform targetParent,
            Dictionary<string, Transform> targetBones)
        {
            for (int i = 0; i < sourceParent.childCount; i++)
            {
                Transform srcBone = sourceParent.GetChild(i);
                if (IsReservedAttachmentContainer(srcBone.name))
                    continue;

                if (!targetBones.TryGetValue(srcBone.name, out Transform dstBone))
                {
                    var newBone = new GameObject(srcBone.name);
                    newBone.transform.SetParent(targetParent, false);
                    newBone.transform.localPosition = srcBone.localPosition;
                    newBone.transform.localRotation = srcBone.localRotation;
                    newBone.transform.localScale = srcBone.localScale;
                    dstBone = newBone.transform;
                    targetBones[srcBone.name] = dstBone;
                }

                EnsureBonesRecursive(srcBone, dstBone, targetBones);
            }
        }

        private static void CollectCharacterRenderers(Transform modelRoot, List<Renderer> results)
        {
            for (int i = 0; i < modelRoot.childCount; i++)
                CollectCharacterRenderersRecursive(modelRoot.GetChild(i), results);
        }

        private static void CollectCharacterRenderersRecursive(Transform current, List<Renderer> results)
        {
            if (current == null)
                return;

            if (current.name.Equals("Armature", StringComparison.OrdinalIgnoreCase) ||
                IsReservedAttachmentContainer(current.name))
            {
                return;
            }

            var renderer = current.GetComponent<Renderer>();
            if (renderer != null && (renderer is SkinnedMeshRenderer || renderer is MeshRenderer))
                results.Add(renderer);

            for (int i = 0; i < current.childCount; i++)
                CollectCharacterRenderersRecursive(current.GetChild(i), results);
        }

        private static bool HasDirectCharacterRenderer(Transform root)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name.Equals("Armature", StringComparison.OrdinalIgnoreCase) ||
                    IsReservedAttachmentContainer(c.name))
                    continue;
                if (c.GetComponent<SkinnedMeshRenderer>() != null)
                    return true;
            }
            return false;
        }

        private static bool IsReservedAttachmentContainer(string name)
        {
            return name.Equals("Weapons", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("ViewModels", StringComparison.OrdinalIgnoreCase);
        }

        private static GameObject GetOrCreateBodyPartNode(
            Transform modelRoot,
            string relativePath,
            Dictionary<string, GameObject> existingByRelPath)
        {
            if (existingByRelPath.TryGetValue(relativePath, out GameObject existing) && existing != null)
                return existing;

            string[] parts = relativePath.Split('/');
            Transform parent = modelRoot;
            for (int i = 0; i < parts.Length; i++)
            {
                string partName = parts[i];
                Transform found = parent.Find(partName);
                if (found == null)
                {
                    var node = new GameObject(partName);
                    node.transform.SetParent(parent, false);
                    found = node.transform;
                }
                parent = found;
            }

            existingByRelPath[relativePath] = parent.gameObject;
            return parent.gameObject;
        }

        private static Transform FindChildIgnoreCase(Transform parent, string childName)
        {
            if (parent == null)
                return null;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name.Equals(childName, StringComparison.OrdinalIgnoreCase))
                    return c;
            }
            return null;
        }

        private static string GetRelativePath(Transform root, Transform target)
        {
            var stack = new Stack<string>();
            Transform cur = target;
            while (cur != null && cur != root)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack);
        }
    }
}
