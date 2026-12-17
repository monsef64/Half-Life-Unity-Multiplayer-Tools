using System;
using System.Collections.Generic;
using System.IO;
using HalfLifeTools.MdlPlayerImporter.Mdl;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    public sealed class MdlBuildResult
    {
        public GameObject Root { get; set; }
        public Avatar GenericAvatar { get; set; }
        public List<Texture2D> Textures { get; set; }
        public List<Material> Materials { get; set; }
        public List<Mesh> Meshes { get; set; }
        public List<AnimationClip> Clips { get; set; }
        public List<GameObject> AttachedWeapons { get; set; }
        public List<GameObject> AttachedViewModels { get; set; }
    }

    /// <summary>
    /// Converts parsed GoldSrc MDL v10 data into a Unity GameObject hierarchy with
    /// skeletal armature, skinned meshes, Legacy Diffuse materials, animation clips,
    /// hitboxes, and attachments.
    /// </summary>
    public static class MdlPlayerModelBuilder
    {
        public static MdlBuildResult Build(
            MdlData data,
            MdlImportOptions options = null,
            Action<AnimationClip, AnimationEvent[]> setClipEvents = null)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            options = options ?? new MdlImportOptions();
            float scale = options.scale > 0f ? options.scale : GoldSrcCoordinates.DefaultScale;

            string rootName = CleanObjectName(data.ModelName, "MDL_Player");
            var root = new GameObject(rootName);

            var bones = BuildBoneHierarchy(root, data, scale, out Transform armature);
            ApplyReferencePoseYaw(data, bones);

            var textures = MdlMaterialFactory.BuildTextures(data.Textures, options);
            var materials = MdlMaterialFactory.BuildMaterials(textures, data.Textures, options);
            var meshes = BuildBodyPartMeshes(root, data, bones, materials, options, scale);

            Avatar genericAvatar = null;
            List<AnimationClip> clips = options.importAnimations
                ? MdlAnimationBuilder.BuildAnimations(root, armature, data, bones, options, setClipEvents, out genericAvatar)
                : new List<AnimationClip>(0);

            if (CleanObjectName(data.ModelName, string.Empty).StartsWith("v_", StringComparison.OrdinalIgnoreCase))
                ApplyIdleSequencePose(data, bones, scale);

            if (options.importAttachments)
                BuildAttachments(root, data, bones, scale);

            if (options.importHitBoxes)
                BuildHitBoxes(data, bones, scale, options.hitBoxCollidersAsTriggers);

            var result = new MdlBuildResult
            {
                Root = root,
                GenericAvatar = genericAvatar,
                Textures = textures,
                Materials = materials,
                Meshes = meshes,
                Clips = clips,
                AttachedWeapons = new List<GameObject>(),
                AttachedViewModels = new List<GameObject>()
            };

            if (options.importPlayerWeapons && options.pWeaponFiles != null && options.pWeaponFiles.Count > 0)
            {
                AttachPlayerWeapons(root, data, bones, options, scale, result, setClipEvents);
            }

            if (options.importViewModelWeapons && options.vWeaponFiles != null && options.vWeaponFiles.Count > 0)
            {
                AttachViewModelWeapons(root, data, options, scale, result, setClipEvents);
            }

            return result;
        }

        #region Bones

        private static Transform[] BuildBoneHierarchy(
            GameObject root,
            MdlData data,
            float scale,
            out Transform armature)
        {
            armature = null;
            if (data.Bones == null || data.Bones.Length == 0)
                return Array.Empty<Transform>();

            var armatureObj = new GameObject("Armature");
            armatureObj.transform.SetParent(root.transform, false);
            armature = armatureObj.transform;

            int count = data.Bones.Length;
            var boneTransforms = new Transform[count];
            var boneObjs = new GameObject[count];

            // Pass 1: Create all bone GameObjects
            for (int i = 0; i < count; i++)
            {
                string boneName = string.IsNullOrWhiteSpace(data.Bones[i].Name)
                    ? $"bone_{i}"
                    : data.Bones[i].Name.Trim();

                var boneObj = new GameObject(boneName);
                boneObjs[i] = boneObj;
                boneTransforms[i] = boneObj.transform;
            }

            // Pass 2: Parent bones safely (supports any bone order) and disambiguate sibling names
            var siblingNamesByParent = new Dictionary<Transform, HashSet<string>>();
            for (int i = 0; i < count; i++)
            {
                var bone = data.Bones[i];
                Transform parent = (bone.Parent >= 0 && bone.Parent < count && bone.Parent != i)
                    ? boneTransforms[bone.Parent]
                    : armature;

                if (!siblingNamesByParent.TryGetValue(parent, out var siblingNames))
                {
                    siblingNames = new HashSet<string>(StringComparer.Ordinal);
                    siblingNamesByParent[parent] = siblingNames;
                }

                string uniqueName = boneObjs[i].name;
                if (!siblingNames.Add(uniqueName))
                {
                    int suffix = 1;
                    while (!siblingNames.Add($"{uniqueName}_{suffix}"))
                        suffix++;
                    boneObjs[i].name = $"{uniqueName}_{suffix}";
                }

                boneTransforms[i].SetParent(parent, false);
                boneTransforms[i].localPosition = GoldSrcCoordinates.PositionToUnity(
                    bone.Value[0], bone.Value[1], bone.Value[2], scale);
                boneTransforms[i].localRotation = GoldSrcCoordinates.RotationToUnity(
                    bone.Value[3], bone.Value[4], bone.Value[5]);
            }

            return boneTransforms;
        }

        private static void ApplyReferencePoseYaw(MdlData data, Transform[] bones)
        {
            if (bones == null || bones.Length == 0 || data.Sequences == null || data.Sequences.Length == 0)
                return;

            MdlParsedSequence refSeq = null;
            for (int s = 0; s < data.Sequences.Length; s++)
            {
                if (data.Sequences[s].BoneFrames != null &&
                    data.Sequences[s].BoneFrames.Length > 0 &&
                    data.Sequences[s].NumFrames > 0)
                {
                    refSeq = data.Sequences[s];
                    break;
                }
            }

            if (refSeq == null)
                return;

            var frame0 = refSeq.BoneFrames[0];
            for (int i = 0; i < bones.Length && i < frame0.Length; i++)
            {
                if (data.Bones[i].Parent >= 0)
                    continue;

                var bone = data.Bones[i];
                var frame = frame0[i];

                Quaternion qBind = GoldSrcCoordinates.RotationToUnity(bone.Value[3], bone.Value[4], bone.Value[5]);
                float rx = bone.Value[3] + frame.Rotation.X * bone.Scale[3];
                float ry = bone.Value[4] + frame.Rotation.Y * bone.Scale[4];
                float rz = bone.Value[5] + frame.Rotation.Z * bone.Scale[5];
                Quaternion qRef = GoldSrcCoordinates.RotationToUnity(rx, ry, rz);

                Quaternion qDiff = qRef * Quaternion.Inverse(qBind);
                float len = Mathf.Sqrt(qDiff.y * qDiff.y + qDiff.w * qDiff.w);
                if (len < 0.0001f)
                    continue;

                var yawOnly = new Quaternion(0f, qDiff.y / len, 0f, qDiff.w / len);
                bones[i].localRotation = yawOnly * qBind;
            }
        }

        #endregion

        #region BodyParts & Meshes

        private static List<Mesh> BuildBodyPartMeshes(
            GameObject root,
            MdlData data,
            Transform[] bones,
            List<Material> materials,
            MdlImportOptions options,
            float scale)
        {
            var builtMeshes = new List<Mesh>();
            if (data.BodyParts == null || data.BodyParts.Length == 0)
                return builtMeshes;

            var usedMeshNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int skinFamily = ClampSkinFamily(data, options.skinFamily);
            int globalMeshIdx = 0;

            for (int bpIdx = 0; bpIdx < data.BodyParts.Length; bpIdx++)
            {
                var bodyPart = data.BodyParts[bpIdx];
                if (bodyPart.Models == null || bodyPart.Models.Count == 0)
                    continue;

                Transform bodyPartParent = root.transform;
                if (data.BodyParts.Length > 1 || bodyPart.Models.Count > 1)
                {
                    string bpName = CleanObjectName(bodyPart.Name, $"bodypart_{bpIdx}");
                    var bpObj = new GameObject(bpName);
                    bpObj.transform.SetParent(root.transform, false);
                    bodyPartParent = bpObj.transform;
                }

                var usedChildNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int modelCount = options.onlyDefaultBodyPartModels ? 1 : bodyPart.Models.Count;
                for (int mIdx = 0; mIdx < modelCount; mIdx++)
                {
                    var model = bodyPart.Models[mIdx];
                    if (model.Meshes == null || model.Meshes.Count == 0)
                        continue;

                    string cleanModelName = CleanObjectName(model.Name, $"model_{mIdx}");
                    string childObjName = MakeUniqueName(cleanModelName, usedChildNames);
                    var meshObj = new GameObject(childObjName);
                    meshObj.transform.SetParent(bodyPartParent, false);
                    if (mIdx > 0)
                        meshObj.SetActive(false);

                    Mesh mesh = BuildSingleModelMesh(meshObj.transform, model, data, bones, skinFamily, scale);
                    if (mesh == null)
                    {
                        if (Application.isPlaying)
                            UnityEngine.Object.Destroy(meshObj);
                        else
                            UnityEngine.Object.DestroyImmediate(meshObj);
                        continue;
                    }

                    string meshName = MakeUniqueName(CleanObjectName(model.Name, $"mesh_{globalMeshIdx}"), usedMeshNames);
                    mesh.name = meshName;

                    var subMaterials = new Material[mesh.subMeshCount];
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        int skinRef = s < model.Meshes.Count ? model.Meshes[s].Info.SkinRef : 0;
                        int texIdx = ResolveSkinRef(data, skinRef, skinFamily);
                        subMaterials[s] = (texIdx >= 0 && texIdx < materials.Count)
                            ? materials[texIdx]
                            : (materials.Count > 0 ? materials[0] : null);
                    }

                    if (bones.Length > 0)
                    {
                        var smr = meshObj.AddComponent<SkinnedMeshRenderer>();
                        smr.sharedMesh = mesh;
                        smr.bones = bones;
                        smr.rootBone = bones[0];
                        smr.sharedMaterials = subMaterials;
                    }
                    else
                    {
                        var mf = meshObj.AddComponent<MeshFilter>();
                        mf.sharedMesh = mesh;
                        var mr = meshObj.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = subMaterials;
                    }

                    builtMeshes.Add(mesh);
                    globalMeshIdx++;
                }
            }

            return builtMeshes;
        }

        private static Mesh BuildSingleModelMesh(
            Transform meshTransform,
            MdlParsedModel model,
            MdlData data,
            Transform[] bones,
            int skinFamily,
            float scale)
        {
            var bindPoseVerts = new Vector3[model.Vertices.Length];
            for (int k = 0; k < model.Vertices.Length; k++)
            {
                int boneIdx = (model.VertexBoneIndices != null && k < model.VertexBoneIndices.Length)
                    ? model.VertexBoneIndices[k]
                    : 0;

                var v = model.Vertices[k];
                Vector3 localUnity = GoldSrcCoordinates.PositionToUnity(v.X, v.Y, v.Z, scale);

                if (boneIdx >= 0 && boneIdx < bones.Length)
                {
                    Vector3 worldPos = bones[boneIdx].TransformPoint(localUnity);
                    bindPoseVerts[k] = meshTransform.InverseTransformPoint(worldPos);
                }
                else
                {
                    bindPoseVerts[k] = localUnity;
                }
            }

            var bindPoseNorms = new Vector3[model.Normals.Length];
            for (int k = 0; k < model.Normals.Length; k++)
            {
                int boneIdx = (model.NormalBoneIndices != null && k < model.NormalBoneIndices.Length)
                    ? model.NormalBoneIndices[k]
                    : 0;

                var n = model.Normals[k];
                Vector3 localNorm = GoldSrcCoordinates.DirectionToUnity(n.X, n.Y, n.Z);

                if (boneIdx >= 0 && boneIdx < bones.Length)
                {
                    Vector3 worldNorm = bones[boneIdx].TransformDirection(localNorm);
                    bindPoseNorms[k] = meshTransform.InverseTransformDirection(worldNorm).normalized;
                }
                else
                {
                    bindPoseNorms[k] = localNorm.normalized;
                }
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var boneWeights = new List<BoneWeight>();
            var subMeshTriangles = new List<List<int>>();

            int vertexOffset = 0;
            for (int m = 0; m < model.Meshes.Count; m++)
            {
                var parsedMesh = model.Meshes[m];
                if (parsedMesh.Triangles == null || parsedMesh.Triangles.Count == 0)
                {
                    subMeshTriangles.Add(new List<int>());
                    continue;
                }

                int texWidth = 1;
                int texHeight = 1;
                bool isFlatShade = false;

                int texIdx = ResolveSkinRef(data, parsedMesh.Info.SkinRef, skinFamily);
                if (data.Textures != null && texIdx >= 0 && texIdx < data.Textures.Length)
                {
                    texWidth = Math.Max(1, data.Textures[texIdx].Width);
                    texHeight = Math.Max(1, data.Textures[texIdx].Height);
                    isFlatShade = (data.Textures[texIdx].Flags & (int)MdlTextureFlags.FlatShade) != 0;
                }

                var indices = new List<int>(parsedMesh.Triangles.Count * 3);
                for (int t = 0; t < parsedMesh.Triangles.Count; t++)
                {
                    var tri = parsedMesh.Triangles[t];
                    EmitVertex(model, tri.V0, texWidth, texHeight, bindPoseVerts, bindPoseNorms, vertices, normals, uvs, boneWeights, bones.Length);
                    EmitVertex(model, tri.V1, texWidth, texHeight, bindPoseVerts, bindPoseNorms, vertices, normals, uvs, boneWeights, bones.Length);
                    EmitVertex(model, tri.V2, texWidth, texHeight, bindPoseVerts, bindPoseNorms, vertices, normals, uvs, boneWeights, bones.Length);

                    if (isFlatShade)
                    {
                        Vector3 v0 = vertices[vertexOffset];
                        Vector3 v1 = vertices[vertexOffset + 1];
                        Vector3 v2 = vertices[vertexOffset + 2];
                        Vector3 faceNormal = Vector3.Cross(v1 - v0, v2 - v0).normalized;
                        normals[vertexOffset] = faceNormal;
                        normals[vertexOffset + 1] = faceNormal;
                        normals[vertexOffset + 2] = faceNormal;
                    }

                    indices.Add(vertexOffset);
                    indices.Add(vertexOffset + 1);
                    indices.Add(vertexOffset + 2);
                    vertexOffset += 3;
                }

                subMeshTriangles.Add(indices);
            }

            if (vertices.Count == 0)
                return null;

            var mesh = new Mesh();
            if (vertices.Count > 65535)
                mesh.indexFormat = IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);

            if (bones.Length > 0)
            {
                mesh.boneWeights = boneWeights.ToArray();
                var bindPoses = new Matrix4x4[bones.Length];
                Matrix4x4 meshToWorld = meshTransform.localToWorldMatrix;
                for (int i = 0; i < bones.Length; i++)
                    bindPoses[i] = bones[i].worldToLocalMatrix * meshToWorld;
                mesh.bindposes = bindPoses;
            }

            mesh.subMeshCount = subMeshTriangles.Count;
            for (int s = 0; s < subMeshTriangles.Count; s++)
                mesh.SetTriangles(subMeshTriangles[s], s);

            mesh.RecalculateBounds();
            return mesh;
        }

        private static void EmitVertex(
            MdlParsedModel model,
            MdlTriVertex triVert,
            int texWidth,
            int texHeight,
            Vector3[] bindPoseVerts,
            Vector3[] bindPoseNorms,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<BoneWeight> boneWeights,
            int boneCount)
        {
            if (triVert.VertexIndex >= 0 && triVert.VertexIndex < bindPoseVerts.Length)
                vertices.Add(bindPoseVerts[triVert.VertexIndex]);
            else
                vertices.Add(Vector3.zero);

            if (triVert.NormalIndex >= 0 && triVert.NormalIndex < bindPoseNorms.Length)
                normals.Add(bindPoseNorms[triVert.NormalIndex]);
            else
                normals.Add(Vector3.up);

            float u = triVert.S / (float)texWidth;
            float v = 1f - (triVert.T / (float)texHeight);
            uvs.Add(new Vector2(u, v));

            int boneIdx = 0;
            if (model.VertexBoneIndices != null &&
                triVert.VertexIndex >= 0 &&
                triVert.VertexIndex < model.VertexBoneIndices.Length)
            {
                boneIdx = model.VertexBoneIndices[triVert.VertexIndex];
            }

            if (boneCount > 0 && (boneIdx < 0 || boneIdx >= boneCount))
                boneIdx = 0;

            boneWeights.Add(new BoneWeight { boneIndex0 = boneIdx, weight0 = 1f });
        }

        private static int ClampSkinFamily(MdlData data, int requestedSkinFamily)
        {
            if (data.NumSkinFamilies <= 0)
                return 0;
            return Mathf.Clamp(requestedSkinFamily, 0, data.NumSkinFamilies - 1);
        }

        private static int ResolveSkinRef(MdlData data, int skinRef, int skinFamily)
        {
            if (data.SkinRefTable != null &&
                data.SkinRefTable.Length > 0 &&
                data.NumSkinRef > 0 &&
                skinRef >= 0 &&
                skinRef < data.NumSkinRef)
            {
                int index = skinFamily * data.NumSkinRef + skinRef;
                if (index >= 0 && index < data.SkinRefTable.Length)
                    return data.SkinRefTable[index];
            }

            return skinRef;
        }

        #endregion

        #region Attachments & HitBoxes

        private static void BuildAttachments(GameObject root, MdlData data, Transform[] bones, float scale)
        {
            if (data.Attachments == null || data.Attachments.Length == 0)
                return;

            for (int i = 0; i < data.Attachments.Length; i++)
            {
                var att = data.Attachments[i];
                string attName = CleanObjectName(att.Name, $"attachment_{i}");

                var obj = new GameObject(attName);
                Transform parent = (att.Bone >= 0 && att.Bone < bones.Length)
                    ? bones[att.Bone]
                    : root.transform;

                obj.transform.SetParent(parent, false);
                obj.transform.localPosition = GoldSrcCoordinates.PositionToUnity(att.Org.X, att.Org.Y, att.Org.Z, scale);
            }
        }

        private static void BuildHitBoxes(MdlData data, Transform[] bones, float scale, bool asTriggers)
        {
            if (data.HitBoxes == null || data.HitBoxes.Length == 0 || bones.Length == 0)
                return;

            for (int i = 0; i < data.HitBoxes.Length; i++)
            {
                var hb = data.HitBoxes[i];
                if (hb.Bone < 0 || hb.Bone >= bones.Length)
                    continue;

                var col = bones[hb.Bone].gameObject.AddComponent<BoxCollider>();
                col.isTrigger = asTriggers;

                Vector3 min = GoldSrcCoordinates.PositionToUnity(hb.BbMin.X, hb.BbMin.Y, hb.BbMin.Z, scale);
                Vector3 max = GoldSrcCoordinates.PositionToUnity(hb.BbMax.X, hb.BbMax.Y, hb.BbMax.Z, scale);

                col.center = (min + max) * 0.5f;
                col.size = new Vector3(
                    Mathf.Abs(max.x - min.x),
                    Mathf.Abs(max.y - min.y),
                    Mathf.Abs(max.z - min.z));
            }
        }

        #endregion

        #region Player p_weapons Attachment

        private static void AttachPlayerWeapons(
            GameObject playerRoot,
            MdlData playerData,
            Transform[] playerBones,
            MdlImportOptions options,
            float scale,
            MdlBuildResult playerResult,
            Action<AnimationClip, AnimationEvent[]> setClipEvents)
        {
            if (playerRoot == null || playerBones == null || playerBones.Length == 0)
                return;

            string playerModelFile = CleanObjectName(playerData.ModelName, string.Empty);
            if (playerModelFile.StartsWith("p_", StringComparison.OrdinalIgnoreCase) ||
                playerModelFile.StartsWith("v_", StringComparison.OrdinalIgnoreCase) ||
                playerModelFile.StartsWith("w_", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var playerBoneLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int b = 0; b < playerBones.Length; b++)
            {
                if (playerBones[b] == null)
                    continue;
                string key = playerBones[b].name.Trim();
                if (!playerBoneLookup.ContainsKey(key))
                    playerBoneLookup[key] = b;
            }

            int rHandIdx = FindRightHandBoneIndex(playerBones, playerBoneLookup);
            int primaryAnchorIdx = rHandIdx;
            Transform weaponsContainer = null;
            var usedWeaponNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parser = new MdlV10Parser();

            for (int i = 0; i < options.pWeaponFiles.Count; i++)
            {
                MdlWeaponFileEntry entry = options.pWeaponFiles[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.filePath) || !File.Exists(entry.filePath))
                    continue;

                MdlData wData;
                try
                {
                    wData = parser.Parse(entry.filePath);
                }
                catch
                {
                    continue;
                }

                if (wData == null || wData.IsSequenceGroupFile)
                    continue;

                var matchedWeaponToPlayer = new Dictionary<int, int>();
                var matchedWeaponBoneIndices = new HashSet<int>();
                if (wData.Bones != null)
                {
                    for (int wb = 0; wb < wData.Bones.Length; wb++)
                    {
                        string wbName = string.IsNullOrWhiteSpace(wData.Bones[wb].Name)
                            ? $"bone_{wb}"
                            : wData.Bones[wb].Name.Trim();
                        if (playerBoneLookup.TryGetValue(wbName, out int pb))
                        {
                            matchedWeaponToPlayer[wb] = pb;
                            matchedWeaponBoneIndices.Add(wb);
                        }
                    }
                }

                if (matchedWeaponToPlayer.Count == 0 && rHandIdx < 0)
                    continue;

                if (weaponsContainer == null)
                {
                    if (primaryAnchorIdx < 0)
                    {
                        foreach (var kvp in matchedWeaponToPlayer)
                        {
                            primaryAnchorIdx = kvp.Value;
                            break;
                        }
                    }

                    if (primaryAnchorIdx < 0 || primaryAnchorIdx >= playerBones.Length)
                        continue;

                    var containerObj = new GameObject("Weapons");
                    containerObj.transform.SetParent(playerBones[primaryAnchorIdx], false);
                    containerObj.transform.localPosition = Vector3.zero;
                    containerObj.transform.localRotation = Quaternion.identity;
                    containerObj.transform.localScale = Vector3.one;
                    weaponsContainer = containerObj.transform;
                }

                string rawWeaponName = !string.IsNullOrWhiteSpace(entry.weaponId)
                    ? entry.weaponId
                    : Path.GetFileNameWithoutExtension(entry.filePath);
                string weaponObjName = MakeUniqueName(CleanObjectName(rawWeaponName, $"p_weapon_{i}"), usedWeaponNames);

                var wRoot = new GameObject(weaponObjName);
                wRoot.transform.SetParent(weaponsContainer, false);
                wRoot.transform.localPosition = Vector3.zero;
                wRoot.transform.localRotation = Quaternion.identity;
                wRoot.transform.localScale = Vector3.one;

                Transform[] wBones = BuildBoneHierarchy(wRoot, wData, scale, out Transform wArmature);
                ApplyMergedBoneTransforms(wData, wBones, playerBones, matchedWeaponToPlayer);

                MdlImportOptions wOpts = options.Clone();
                wOpts.skinFamily = 0;
                wOpts.importHitBoxes = false;
                wOpts.importPlayerWeapons = false;
                wOpts.pWeaponFiles = null;

                var wTextures = MdlMaterialFactory.BuildTextures(wData.Textures, wOpts);
                var wMaterials = MdlMaterialFactory.BuildMaterials(wTextures, wData.Textures, wOpts);
                var wMeshes = BuildBodyPartMeshes(wRoot, wData, wBones, wMaterials, wOpts, scale);

                for (int m = 0; m < wMeshes.Count; m++)
                {
                    if (wMeshes[m] != null && !wMeshes[m].name.StartsWith(weaponObjName + "_", StringComparison.OrdinalIgnoreCase))
                        wMeshes[m].name = $"{weaponObjName}_{wMeshes[m].name}";
                }

                if (wOpts.importAttachments)
                    BuildAttachments(wRoot, wData, wBones, scale);

                if (wOpts.importAnimations && wData.Bones != null && matchedWeaponBoneIndices.Count < wData.Bones.Length)
                {
                    var wClips = MdlAnimationBuilder.BuildAnimations(
                        wRoot,
                        wArmature,
                        wData,
                        wBones,
                        wOpts,
                        setClipEvents,
                        matchedWeaponBoneIndices,
                        out Avatar wAvatar);

                    for (int c = 0; c < wClips.Count; c++)
                    {
                        if (wClips[c] != null)
                        {
                            wClips[c].name = $"{weaponObjName}_{wClips[c].name}";
                            playerResult.Clips.Add(wClips[c]);
                        }
                    }

                    if (wAvatar != null)
                    {
                        if (Application.isPlaying)
                            UnityEngine.Object.Destroy(wAvatar);
                        else
                            UnityEngine.Object.DestroyImmediate(wAvatar);
                    }
                }

                // Like the normal game, keep only the first weapon active initially
                wRoot.SetActive(playerResult.AttachedWeapons.Count == 0);
                playerResult.AttachedWeapons.Add(wRoot);

                if (wTextures != null) playerResult.Textures.AddRange(wTextures);
                if (wMaterials != null) playerResult.Materials.AddRange(wMaterials);
                if (wMeshes != null) playerResult.Meshes.AddRange(wMeshes);
            }
        }

        private static void ApplyMergedBoneTransforms(
            MdlData wData,
            Transform[] wBones,
            Transform[] playerBones,
            Dictionary<int, int> matchedWeaponToPlayer)
        {
            if (wBones == null || wBones.Length == 0 || wData.Bones == null)
                return;

            if (matchedWeaponToPlayer == null || matchedWeaponToPlayer.Count == 0)
            {
                for (int wb = 0; wb < wBones.Length && wb < wData.Bones.Length; wb++)
                {
                    if (wData.Bones[wb].Parent < 0)
                    {
                        wBones[wb].localPosition = Vector3.zero;
                        wBones[wb].localRotation = Quaternion.identity;
                    }
                }
                return;
            }

            // Apply matched player bone world transforms in parent-before-child order (GoldSrc StudioMergeBones)
            var applied = new bool[wBones.Length];
            for (int pass = 0; pass < wBones.Length; pass++)
            {
                bool changed = false;
                for (int wb = 0; wb < wBones.Length && wb < wData.Bones.Length; wb++)
                {
                    if (applied[wb])
                        continue;

                    int parentWb = wData.Bones[wb].Parent;
                    if (parentWb >= 0 && parentWb < wBones.Length && parentWb != wb && !applied[parentWb])
                        continue;

                    if (matchedWeaponToPlayer.TryGetValue(wb, out int pb) && pb >= 0 && pb < playerBones.Length)
                    {
                        wBones[wb].SetPositionAndRotation(playerBones[pb].position, playerBones[pb].rotation);
                    }

                    applied[wb] = true;
                    changed = true;
                }
                if (!changed)
                    break;
            }
        }

        private static int FindRightHandBoneIndex(Transform[] bones, Dictionary<string, int> boneLookup)
        {
            string[] candidates =
            {
                "Bip01 R Hand",
                "Bip01 R_Hand",
                "Bip01_R_Hand",
                "ValveBiped.Bip01_R_Hand",
                "R Hand",
                "R_Hand",
                "Hand_R",
                "RightHand",
                "Right_Hand",
                "weapon_hand"
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (boneLookup.TryGetValue(candidates[i], out int idx))
                    return idx;
            }

            for (int b = 0; b < bones.Length; b++)
            {
                if (bones[b] == null) continue;
                string lower = bones[b].name.ToLowerInvariant();
                if (lower.Contains("r hand") || lower.Contains("r_hand") || lower.Contains("righthand"))
                    return b;
            }

            return -1;
        }

        #endregion

        #region Player v_weapons (Viewmodels) Attachment

        private static void AttachViewModelWeapons(
            GameObject playerRoot,
            MdlData playerData,
            MdlImportOptions options,
            float scale,
            MdlBuildResult playerResult,
            Action<AnimationClip, AnimationEvent[]> setClipEvents)
        {
            if (playerRoot == null)
                return;

            string playerModelFile = CleanObjectName(playerData.ModelName, string.Empty);
            if (playerModelFile.StartsWith("p_", StringComparison.OrdinalIgnoreCase) ||
                playerModelFile.StartsWith("v_", StringComparison.OrdinalIgnoreCase) ||
                playerModelFile.StartsWith("w_", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Transform viewModelsContainer = null;
            var usedViewModelNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parser = new MdlV10Parser();

            for (int i = 0; i < options.vWeaponFiles.Count; i++)
            {
                MdlWeaponFileEntry entry = options.vWeaponFiles[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.filePath) || !File.Exists(entry.filePath))
                    continue;

                MdlData vData;
                try
                {
                    vData = parser.Parse(entry.filePath);
                }
                catch
                {
                    continue;
                }

                if (vData == null || vData.IsSequenceGroupFile)
                    continue;

                if (viewModelsContainer == null)
                {
                    var containerObj = new GameObject("ViewModels");
                    containerObj.transform.SetParent(playerRoot.transform, false);
                    containerObj.transform.localPosition = ResolvePlayerViewModelLocalPosition(playerData, scale);
                    containerObj.transform.localRotation = Quaternion.identity;
                    containerObj.transform.localScale = Vector3.one;
                    viewModelsContainer = containerObj.transform;
                }

                string rawWeaponName = !string.IsNullOrWhiteSpace(entry.weaponId)
                    ? entry.weaponId
                    : Path.GetFileNameWithoutExtension(entry.filePath);
                string weaponObjName = MakeUniqueName(CleanObjectName(rawWeaponName, $"v_weapon_{i}"), usedViewModelNames);

                var vRoot = new GameObject(weaponObjName);
                vRoot.transform.SetParent(viewModelsContainer, false);
                vRoot.transform.localPosition = Vector3.zero;
                vRoot.transform.localRotation = Quaternion.identity;
                vRoot.transform.localScale = Vector3.one;

                Transform[] vBones = BuildBoneHierarchy(vRoot, vData, scale, out Transform vArmature);
                ApplyReferencePoseYaw(vData, vBones);

                MdlImportOptions vOpts = options.Clone();
                vOpts.skinFamily = 0;
                vOpts.importHitBoxes = false;
                vOpts.importPlayerWeapons = false;
                vOpts.importViewModelWeapons = false;
                vOpts.pWeaponFiles = null;
                vOpts.vWeaponFiles = null;
                vOpts.zeroMotionBoneMovement = false;

                var vTextures = MdlMaterialFactory.BuildTextures(vData.Textures, vOpts);
                var vMaterials = MdlMaterialFactory.BuildMaterials(vTextures, vData.Textures, vOpts);
                var vMeshes = BuildBodyPartMeshes(vRoot, vData, vBones, vMaterials, vOpts, scale);

                for (int m = 0; m < vMeshes.Count; m++)
                {
                    if (vMeshes[m] != null && !vMeshes[m].name.StartsWith(weaponObjName + "_", StringComparison.OrdinalIgnoreCase))
                        vMeshes[m].name = $"{weaponObjName}_{vMeshes[m].name}";
                }

                if (vOpts.importAttachments)
                    BuildAttachments(vRoot, vData, vBones, scale);

                if (vOpts.importAnimations)
                {
                    var vClips = MdlAnimationBuilder.BuildAnimations(
                        vRoot,
                        vArmature,
                        vData,
                        vBones,
                        vOpts,
                        setClipEvents,
                        null,
                        out Avatar vAvatar);

                    for (int c = 0; c < vClips.Count; c++)
                    {
                        if (vClips[c] != null)
                        {
                            vClips[c].name = $"{weaponObjName}_{vClips[c].name}";
                            playerResult.Clips.Add(vClips[c]);
                        }
                    }

                    if (vAvatar != null)
                    {
                        if (Application.isPlaying)
                            UnityEngine.Object.Destroy(vAvatar);
                        else
                            UnityEngine.Object.DestroyImmediate(vAvatar);
                    }
                }

                // Pose bones to idle frame 0 so the viewmodel sits in its first-person pose in Edit Mode too.
                ApplyIdleSequencePose(vData, vBones, scale);

                // Like the normal game, keep only the first viewmodel active initially.
                vRoot.SetActive(playerResult.AttachedViewModels.Count == 0);
                playerResult.AttachedViewModels.Add(vRoot);

                if (vTextures != null) playerResult.Textures.AddRange(vTextures);
                if (vMaterials != null) playerResult.Materials.AddRange(vMaterials);
                if (vMeshes != null) playerResult.Meshes.AddRange(vMeshes);
            }
        }

        private static Vector3 ResolvePlayerViewModelLocalPosition(MdlData playerData, float scale)
        {
            if (playerData != null && playerData.Header != null)
            {
                float eyeZ = playerData.Header.EyePosition.Z;
                // Only use header EyePosition if it actually specifies a standing view height (some HL1 player MDLs leave it 0).
                if (eyeZ > 1f)
                {
                    Vector3 eyeUnity = GoldSrcCoordinates.PositionToUnity(
                        playerData.Header.EyePosition.X,
                        playerData.Header.EyePosition.Y,
                        eyeZ + GoldSrcCoordinates.PlayerViewModelVerticalOffsetUnits,
                        scale);
                    return eyeUnity;
                }
            }

            return GoldSrcCoordinates.GetViewModelLocalPosition(scale);
        }

        private static void ApplyIdleSequencePose(MdlData data, Transform[] bones, float scale)
        {
            if (data == null || bones == null || bones.Length == 0 || data.Sequences == null || data.Sequences.Length == 0)
                return;

            MdlParsedSequence idleSeq = null;
            for (int s = 0; s < data.Sequences.Length; s++)
            {
                var seq = data.Sequences[s];
                if (seq.BoneFrames == null || seq.BoneFrames.Length == 0 || seq.NumFrames <= 0)
                    continue;

                if (idleSeq == null)
                    idleSeq = seq;

                if (!string.IsNullOrEmpty(seq.Name) &&
                    (seq.Name.Equals("idle", StringComparison.OrdinalIgnoreCase) ||
                     seq.Name.Equals("idle1", StringComparison.OrdinalIgnoreCase)))
                {
                    idleSeq = seq;
                    break;
                }
            }

            if (idleSeq == null)
                return;

            var frame0 = idleSeq.BoneFrames[0];
            int count = Math.Min(bones.Length, Math.Min(data.Bones.Length, frame0.Length));
            for (int b = 0; b < count; b++)
            {
                if (bones[b] == null)
                    continue;

                var bone = data.Bones[b];
                var frame = frame0[b];

                float gx = bone.Value[0] + frame.Position.X * bone.Scale[0];
                float gy = bone.Value[1] + frame.Position.Y * bone.Scale[1];
                float gz = bone.Value[2] + frame.Position.Z * bone.Scale[2];
                bones[b].localPosition = GoldSrcCoordinates.PositionToUnity(gx, gy, gz, scale);

                float rx = bone.Value[3] + frame.Rotation.X * bone.Scale[3];
                float ry = bone.Value[4] + frame.Rotation.Y * bone.Scale[4];
                float rz = bone.Value[5] + frame.Rotation.Z * bone.Scale[5];
                bones[b].localRotation = GoldSrcCoordinates.RotationToUnity(rx, ry, rz);
            }
        }

        #endregion

        #region Helpers

        private static string CleanObjectName(string rawName, string fallback)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return fallback;

            string cleaned = rawName.Trim().TrimEnd('\0');
            int slashIdx = cleaned.LastIndexOfAny(new[] { '/', '\\' });
            if (slashIdx >= 0)
                cleaned = cleaned.Substring(slashIdx + 1);

            int dotIdx = cleaned.LastIndexOf('.');
            if (dotIdx > 0)
                cleaned = cleaned.Substring(0, dotIdx);

            cleaned = cleaned.Trim();
            return string.IsNullOrEmpty(cleaned) ? fallback : cleaned;
        }

        private static string MakeUniqueName(string baseName, HashSet<string> usedNames)
        {
            if (usedNames.Add(baseName))
                return baseName;

            int suffix = 1;
            while (!usedNames.Add($"{baseName}_{suffix}"))
                suffix++;

            return $"{baseName}_{suffix}";
        }

        #endregion
    }
}
