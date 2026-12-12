using System;
using System.Collections.Generic;
using HalfLifeTools.MdlPlayerImporter.Mdl;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    /// <summary>
    /// Generates a full-body Unity physics ragdoll (Rigidbodies, Colliders, and CharacterJoints)
    /// covering all major skeletal body parts of a GoldSrc Half-Life model (Pelvis, Spine segments,
    /// Neck, Head, Clavicles, UpperArms, Forearms, Hands, Thighs, Calves, Feet, and any additional
    /// hitbox/skinned body part bones).
    /// </summary>
    public static class MdlRagdollBuilder
    {
        private enum BoneRole
        {
            Generic,
            Pelvis,
            Spine,
            Neck,
            Head,
            Clavicle,
            UpperArm,
            Forearm,
            Hand,
            Thigh,
            Calf,
            Foot
        }

        private struct RagdollBoneEntry
        {
            public int Index;
            public BoneRole Role;
            public Transform Child;
        }

        public static bool BuildRagdoll(
            GameObject root,
            MdlData data,
            Transform[] bones,
            float scale,
            bool startActive)
        {
            if (root == null || bones == null || bones.Length == 0)
                return false;

            float unitScale = scale > 0f ? scale : GoldSrcCoordinates.DefaultScale;
            float unitFactor = unitScale / GoldSrcCoordinates.DefaultScale;

            int[] vertCounts = CountSkinnedVerticesPerBone(data, bones.Length);
            bool[] hasHitBox = BuildHitBoxBoneMask(data, bones.Length);
            var childrenByBone = BuildChildrenMap(bones);

            int rootRagdollBoneIdx = FindRagdollRootBoneIndex(bones, hasHitBox, vertCounts);
            if (rootRagdollBoneIdx < 0)
            {
                Debug.LogWarning($"[MdlRagdollBuilder] Could not determine a root bone for '{root.name}'. Ragdoll generation skipped.");
                return false;
            }

            var bodies = new List<Rigidbody>();
            var colliders = new List<Collider>();
            var rigidbodyByBone = new Dictionary<int, Rigidbody>();
            var includedBones = new List<RagdollBoneEntry>();

            // Pass 1: Create Colliders and Rigidbodies for all body-part bones
            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                if (bone == null)
                    continue;

                BoneRole role = ClassifyBone(bone.name);
                bool isRoot = i == rootRagdollBoneIdx;

                if (!isRoot && !ShouldIncludeBone(bone.name, role, hasHitBox[i], vertCounts[i], childrenByBone[i].Count))
                    continue;

                Bounds? hitBoxBounds = FindHitBoxBounds(data, i, unitScale);
                Transform primaryChild = GetPrimaryChild(bones, childrenByBone[i]);

                Collider col = CreateColliderForBone(bone, primaryChild, role, hitBoxBounds, unitFactor);
                if (col != null)
                    colliders.Add(col);

                float mass = GetMassForRole(role);
                Rigidbody rb = AddRigidbody(bone.gameObject, mass, bodies);
                rigidbodyByBone[i] = rb;
                includedBones.Add(new RagdollBoneEntry { Index = i, Role = role, Child = primaryChild });
            }

            if (bodies.Count == 0 || !rigidbodyByBone.TryGetValue(rootRagdollBoneIdx, out Rigidbody rootRb))
            {
                Debug.LogWarning($"[MdlRagdollBuilder] No ragdoll body parts were generated for '{root.name}'.");
                return false;
            }

            // Pass 2: Connect every non-root ragdoll bone to its nearest ancestor Rigidbody (or rootRb)
            for (int k = 0; k < includedBones.Count; k++)
            {
                var entry = includedBones[k];
                if (entry.Index == rootRagdollBoneIdx)
                    continue;

                Rigidbody parentRb = FindNearestAncestorRigidbody(data, bones, entry.Index, rigidbodyByBone) ?? rootRb;
                if (parentRb != null && parentRb != rigidbodyByBone[entry.Index])
                    AddJointForRole(bones[entry.Index], entry.Child, parentRb, entry.Role);
            }

            var controller = root.GetComponent<MdlRagdollController>();
            if (controller == null)
                controller = root.AddComponent<MdlRagdollController>();

            controller.Initialize(bodies, colliders, startActive);
            return true;
        }

        private static int FindRagdollRootBoneIndex(Transform[] bones, bool[] hasHitBox, int[] vertCounts)
        {
            // Prefer Pelvis/Hips if present
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                if (ClassifyBone(bones[i].name) == BoneRole.Pelvis)
                    return i;
            }

            // If bone 0 is a wrapper like "Bip01" whose child has hitboxes/children, check children first
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                if (hasHitBox[i] || vertCounts[i] > 0)
                    return i;
            }

            return bones.Length > 0 ? 0 : -1;
        }

        private static bool ShouldIncludeBone(
            string boneName,
            BoneRole role,
            bool hasHitBox,
            int skinnedVertCount,
            int childCount)
        {
            if (IsIgnoredLeafDetailBone(boneName))
                return false;

            if (role != BoneRole.Generic)
                return true;

            if (hasHitBox)
                return true;

            return skinnedVertCount > 0 && childCount > 0;
        }

        private static bool IsIgnoredLeafDetailBone(string boneName)
        {
            if (string.IsNullOrEmpty(boneName))
                return false;

            return boneName.IndexOf("Finger", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   boneName.IndexOf("Toe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   boneName.IndexOf("Dummy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   boneName.IndexOf("Nub", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   boneName.IndexOf("Attachment", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static BoneRole ClassifyBone(string boneName)
        {
            if (string.IsNullOrEmpty(boneName))
                return BoneRole.Generic;

            if (ContainsAny(boneName, "Pelvis", "Hips"))
                return BoneRole.Pelvis;
            if (ContainsAny(boneName, "Spine", "Chest", "Torso"))
                return BoneRole.Spine;
            if (ContainsAny(boneName, "Neck"))
                return BoneRole.Neck;
            if (ContainsAny(boneName, "Head"))
                return BoneRole.Head;
            if (ContainsAny(boneName, "Clavicle", "Collar"))
                return BoneRole.Clavicle;
            if (ContainsAny(boneName, "UpperArm", "UpArm", "Shoulder"))
                return BoneRole.UpperArm;
            if (ContainsAny(boneName, "Forearm", "LowerArm", "LoArm", "Elbow"))
                return BoneRole.Forearm;
            if (ContainsAny(boneName, "Hand", "Wrist"))
                return BoneRole.Hand;
            if (ContainsAny(boneName, "Thigh", "UpLeg", "UpperLeg"))
                return BoneRole.Thigh;
            if (ContainsAny(boneName, "Calf", "Shin", "LowerLeg", "LoLeg", "Knee"))
                return BoneRole.Calf;
            if (ContainsAny(boneName, "Foot", "Ankle"))
                return BoneRole.Foot;

            return BoneRole.Generic;
        }

        private static Collider CreateColliderForBone(
            Transform bone,
            Transform primaryChild,
            BoneRole role,
            Bounds? hitBoxBounds,
            float unitFactor)
        {
            if (role == BoneRole.Head)
            {
                var sphere = bone.gameObject.AddComponent<SphereCollider>();
                sphere.isTrigger = false;
                float minRadius = 0.09f * unitFactor;
                if (hitBoxBounds.HasValue)
                {
                    sphere.center = hitBoxBounds.Value.center;
                    Vector3 s = hitBoxBounds.Value.size;
                    sphere.radius = Mathf.Max(minRadius, Mathf.Max(s.x, Mathf.Max(s.y, s.z)) * 0.48f);
                }
                else
                {
                    sphere.center = new Vector3(0.06f * unitFactor, 0f, 0f);
                    sphere.radius = 0.11f * unitFactor;
                }
                return sphere;
            }

            if (role == BoneRole.Pelvis || role == BoneRole.Spine || role == BoneRole.Hand || role == BoneRole.Foot)
            {
                var box = bone.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = false;
                Vector3 fallbackSize = GetFallbackBoxSize(role, unitFactor);

                if (hitBoxBounds.HasValue)
                {
                    box.center = hitBoxBounds.Value.center;
                    // Slightly inset spine boxes so multi-segment spines don't overlap at rest
                    float shrink = role == BoneRole.Spine ? 0.85f : 0.95f;
                    box.size = Vector3.Max(hitBoxBounds.Value.size * shrink, fallbackSize * 0.4f);
                }
                else
                {
                    Vector3 localToChild = GetLocalDirectionToChild(bone, primaryChild, fallbackSize.magnitude * 0.5f);
                    box.center = (role == BoneRole.Hand || role == BoneRole.Foot) ? localToChild * 0.5f : Vector3.zero;
                    box.size = fallbackSize;
                }
                return box;
            }

            // Limbs, neck, clavicles, generic bones -> CapsuleCollider
            float fallbackRadius = GetFallbackCapsuleRadius(role, unitFactor);
            float fallbackLength = GetFallbackCapsuleLength(role, unitFactor);

            var cap = bone.gameObject.AddComponent<CapsuleCollider>();
            cap.isTrigger = false;

            if (hitBoxBounds.HasValue)
            {
                Vector3 size = hitBoxBounds.Value.size;
                int majorAxis = GetMajorAxis(size);
                float majorLen = size[majorAxis];
                float minorMax = 0f;
                for (int a = 0; a < 3; a++)
                {
                    if (a != majorAxis)
                        minorMax = Mathf.Max(minorMax, size[a]);
                }

                float radius = Mathf.Max(fallbackRadius * 0.5f, minorMax * 0.45f);
                cap.direction = majorAxis;
                cap.center = hitBoxBounds.Value.center;
                cap.radius = radius;
                cap.height = Mathf.Max(majorLen * 0.95f, radius * 2f);
            }
            else
            {
                Vector3 localDir = GetLocalDirectionToChild(bone, primaryChild, fallbackLength);
                cap.direction = GetMajorAxis(localDir);
                cap.center = localDir * 0.5f;
                cap.radius = fallbackRadius;
                cap.height = Mathf.Max(localDir.magnitude, fallbackRadius * 2f);
            }

            return cap;
        }

        private static void AddJointForRole(Transform bone, Transform primaryChild, Rigidbody connectedBody, BoneRole role)
        {
            Vector3 localDir = GetLocalDirectionToChild(bone, primaryChild, 0.2f);
            Vector3 primary = localDir.sqrMagnitude > 0.0001f ? localDir.normalized : Vector3.right;
            Vector3 axis = Mathf.Abs(Vector3.Dot(primary, Vector3.up)) < 0.9f
                ? Vector3.Cross(primary, Vector3.up).normalized
                : Vector3.Cross(primary, Vector3.forward).normalized;
            Vector3 swingAxis = Vector3.Cross(primary, axis).normalized;

            GetJointLimitsForRole(role, out float lowTwist, out float highTwist, out float swing1, out float swing2);

            var joint = bone.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = connectedBody;
            joint.axis = axis;
            joint.swingAxis = swingAxis;
            joint.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            joint.highTwistLimit = new SoftJointLimit { limit = highTwist };
            joint.swing1Limit = new SoftJointLimit { limit = swing1 };
            joint.swing2Limit = new SoftJointLimit { limit = swing2 };
            joint.enableProjection = true;
            joint.enableCollision = false;
        }

        private static void GetJointLimitsForRole(
            BoneRole role,
            out float lowTwist,
            out float highTwist,
            out float swing1,
            out float swing2)
        {
            switch (role)
            {
                case BoneRole.Spine:
                    lowTwist = -20f; highTwist = 20f; swing1 = 20f; swing2 = 15f; break;
                case BoneRole.Neck:
                    lowTwist = -25f; highTwist = 25f; swing1 = 25f; swing2 = 20f; break;
                case BoneRole.Head:
                    lowTwist = -35f; highTwist = 35f; swing1 = 30f; swing2 = 25f; break;
                case BoneRole.Clavicle:
                    lowTwist = -15f; highTwist = 15f; swing1 = 15f; swing2 = 15f; break;
                case BoneRole.UpperArm:
                    lowTwist = -70f; highTwist = 70f; swing1 = 75f; swing2 = 40f; break;
                case BoneRole.Forearm:
                    lowTwist = -95f; highTwist = 10f; swing1 = 20f; swing2 = 15f; break;
                case BoneRole.Hand:
                    lowTwist = -35f; highTwist = 35f; swing1 = 35f; swing2 = 25f; break;
                case BoneRole.Thigh:
                    lowTwist = -60f; highTwist = 75f; swing1 = 45f; swing2 = 25f; break;
                case BoneRole.Calf:
                    lowTwist = -95f; highTwist = 10f; swing1 = 15f; swing2 = 10f; break;
                case BoneRole.Foot:
                    lowTwist = -35f; highTwist = 35f; swing1 = 25f; swing2 = 20f; break;
                default:
                    lowTwist = -35f; highTwist = 35f; swing1 = 35f; swing2 = 30f; break;
            }
        }

        private static float GetMassForRole(BoneRole role)
        {
            switch (role)
            {
                case BoneRole.Pelvis: return 14f;
                case BoneRole.Spine: return 7f;
                case BoneRole.Neck: return 2f;
                case BoneRole.Head: return 5f;
                case BoneRole.Clavicle: return 2f;
                case BoneRole.UpperArm: return 3.5f;
                case BoneRole.Forearm: return 2.5f;
                case BoneRole.Hand: return 1f;
                case BoneRole.Thigh: return 7f;
                case BoneRole.Calf: return 4.5f;
                case BoneRole.Foot: return 1.5f;
                default: return 2f;
            }
        }

        private static Vector3 GetFallbackBoxSize(BoneRole role, float unitFactor)
        {
            switch (role)
            {
                case BoneRole.Pelvis: return new Vector3(0.26f, 0.18f, 0.20f) * unitFactor;
                case BoneRole.Spine: return new Vector3(0.26f, 0.16f, 0.18f) * unitFactor;
                case BoneRole.Hand: return new Vector3(0.10f, 0.05f, 0.08f) * unitFactor;
                case BoneRole.Foot: return new Vector3(0.12f, 0.08f, 0.20f) * unitFactor;
                default: return new Vector3(0.14f, 0.14f, 0.14f) * unitFactor;
            }
        }

        private static float GetFallbackCapsuleRadius(BoneRole role, float unitFactor)
        {
            switch (role)
            {
                case BoneRole.Thigh: return 0.085f * unitFactor;
                case BoneRole.Calf: return 0.065f * unitFactor;
                case BoneRole.UpperArm: return 0.062f * unitFactor;
                case BoneRole.Forearm: return 0.052f * unitFactor;
                case BoneRole.Clavicle: return 0.055f * unitFactor;
                case BoneRole.Neck: return 0.055f * unitFactor;
                default: return 0.05f * unitFactor;
            }
        }

        private static float GetFallbackCapsuleLength(BoneRole role, float unitFactor)
        {
            switch (role)
            {
                case BoneRole.Thigh: return 0.38f * unitFactor;
                case BoneRole.Calf: return 0.38f * unitFactor;
                case BoneRole.UpperArm: return 0.26f * unitFactor;
                case BoneRole.Forearm: return 0.25f * unitFactor;
                case BoneRole.Clavicle: return 0.14f * unitFactor;
                case BoneRole.Neck: return 0.10f * unitFactor;
                default: return 0.16f * unitFactor;
            }
        }

        private static Rigidbody AddRigidbody(GameObject go, float mass, List<Rigidbody> bodies)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null)
                rb = go.AddComponent<Rigidbody>();

            rb.mass = mass;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.2f;
            rb.angularDamping = 0.5f;
#else
            rb.drag = 0.2f;
            rb.angularDrag = 0.5f;
#endif
            bodies.Add(rb);
            return rb;
        }

        private static Rigidbody FindNearestAncestorRigidbody(
            MdlData data,
            Transform[] bones,
            int boneIdx,
            Dictionary<int, Rigidbody> rigidbodyByBone)
        {
            if (data != null && data.Bones != null && boneIdx >= 0 && boneIdx < data.Bones.Length)
            {
                int current = data.Bones[boneIdx].Parent;
                int safety = 0;
                while (current >= 0 && current < bones.Length && safety++ < bones.Length)
                {
                    if (rigidbodyByBone.TryGetValue(current, out Rigidbody rb))
                        return rb;

                    int next = data.Bones[current].Parent;
                    if (next == current)
                        break;
                    current = next;
                }
            }

            Transform t = bones[boneIdx].parent;
            while (t != null)
            {
                var rb = t.GetComponent<Rigidbody>();
                if (rb != null)
                    return rb;
                t = t.parent;
            }

            return null;
        }

        private static Vector3 GetLocalDirectionToChild(Transform bone, Transform childBone, float fallbackLen)
        {
            if (childBone != null)
            {
                Vector3 toChild = bone.InverseTransformPoint(childBone.position);
                if (toChild.sqrMagnitude > 0.0001f)
                    return toChild;
            }
            return Vector3.right * fallbackLen;
        }

        private static Transform GetPrimaryChild(Transform[] bones, List<int> childIndices)
        {
            if (childIndices == null || childIndices.Count == 0)
                return null;

            for (int i = 0; i < childIndices.Count; i++)
            {
                int idx = childIndices[i];
                if (!IsIgnoredLeafDetailBone(bones[idx].name))
                    return bones[idx];
            }

            return bones[childIndices[0]];
        }

        private static List<int>[] BuildChildrenMap(Transform[] bones)
        {
            var indexMap = new Dictionary<Transform, int>(bones.Length);
            var children = new List<int>[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                children[i] = new List<int>();
                if (bones[i] != null && !indexMap.ContainsKey(bones[i]))
                    indexMap[bones[i]] = i;
            }

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null || bones[i].parent == null)
                    continue;
                if (indexMap.TryGetValue(bones[i].parent, out int parentIdx))
                    children[parentIdx].Add(i);
            }

            return children;
        }

        private static int[] CountSkinnedVerticesPerBone(MdlData data, int boneCount)
        {
            var counts = new int[boneCount];
            if (data == null || data.BodyParts == null)
                return counts;

            for (int bp = 0; bp < data.BodyParts.Length; bp++)
            {
                var models = data.BodyParts[bp].Models;
                if (models == null) continue;
                for (int m = 0; m < models.Count; m++)
                {
                    var boneIndices = models[m].VertexBoneIndices;
                    if (boneIndices == null) continue;
                    for (int v = 0; v < boneIndices.Length; v++)
                    {
                        byte b = boneIndices[v];
                        if (b < boneCount)
                            counts[b]++;
                    }
                }
            }

            return counts;
        }

        private static bool[] BuildHitBoxBoneMask(MdlData data, int boneCount)
        {
            var mask = new bool[boneCount];
            if (data == null || data.HitBoxes == null)
                return mask;

            for (int i = 0; i < data.HitBoxes.Length; i++)
            {
                int b = data.HitBoxes[i].Bone;
                if (b >= 0 && b < boneCount)
                    mask[b] = true;
            }
            return mask;
        }

        private static Bounds? FindHitBoxBounds(MdlData data, int boneIdx, float scale)
        {
            if (data == null || data.HitBoxes == null)
                return null;

            bool found = false;
            Bounds combined = new Bounds();

            for (int i = 0; i < data.HitBoxes.Length; i++)
            {
                var hb = data.HitBoxes[i];
                if (hb.Bone != boneIdx)
                    continue;

                Vector3 min = GoldSrcCoordinates.PositionToUnity(hb.BbMin.X, hb.BbMin.Y, hb.BbMin.Z, scale);
                Vector3 max = GoldSrcCoordinates.PositionToUnity(hb.BbMax.X, hb.BbMax.Y, hb.BbMax.Z, scale);
                Vector3 center = (min + max) * 0.5f;
                Vector3 size = new Vector3(
                    Mathf.Abs(max.x - min.x),
                    Mathf.Abs(max.y - min.y),
                    Mathf.Abs(max.z - min.z));

                Bounds b = new Bounds(center, size);
                if (!found)
                {
                    combined = b;
                    found = true;
                }
                else
                {
                    combined.Encapsulate(b);
                }
            }

            return found ? combined : (Bounds?)null;
        }

        private static int GetMajorAxis(Vector3 v)
        {
            float ax = Mathf.Abs(v.x);
            float ay = Mathf.Abs(v.y);
            float az = Mathf.Abs(v.z);

            if (ax >= ay && ax >= az) return 0;
            if (ay >= ax && ay >= az) return 1;
            return 2;
        }

        private static bool ContainsAny(string text, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (text.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
