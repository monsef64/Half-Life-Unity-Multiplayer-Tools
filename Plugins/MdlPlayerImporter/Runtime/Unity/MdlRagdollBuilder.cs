using System;
using System.Collections.Generic;
using HalfLifeTools.MdlPlayerImporter.Mdl;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    /// <summary>
    /// Generates a Unity physics ragdoll (Rigidbodies, Colliders, and CharacterJoints)
    /// for GoldSrc Half-Life player skeletons (Bip01 / standard humanoid bone naming).
    /// </summary>
    public static class MdlRagdollBuilder
    {
        public static bool BuildRagdoll(
            GameObject root,
            MdlData data,
            Transform[] bones,
            float scale,
            bool startActive)
        {
            if (root == null || bones == null || bones.Length == 0)
                return false;

            Transform pelvis = FindBone(bones, "Bip01 Pelvis", "Pelvis", "hips");
            Transform spine = FindBestBone(bones, "Bip01 Spine2", "Bip01 Spine1", "Bip01 Spine", "Chest", "Spine");
            Transform head = FindBone(bones, "Bip01 Head", "Head");

            Transform lUpperArm = FindBone(bones, "Bip01 L UpperArm", "L UpperArm", "LeftUpperArm", "LeftArm");
            Transform lForearm = FindBone(bones, "Bip01 L Forearm", "L Forearm", "LeftForearm", "LeftLowerArm");
            Transform lHand = FindBone(bones, "Bip01 L Hand", "L Hand", "LeftHand");

            Transform rUpperArm = FindBone(bones, "Bip01 R UpperArm", "R UpperArm", "RightUpperArm", "RightArm");
            Transform rForearm = FindBone(bones, "Bip01 R Forearm", "R Forearm", "RightForearm", "RightLowerArm");
            Transform rHand = FindBone(bones, "Bip01 R Hand", "R Hand", "RightHand");

            Transform lThigh = FindBone(bones, "Bip01 L Thigh", "L Thigh", "LeftUpLeg", "LeftThigh");
            Transform lCalf = FindBone(bones, "Bip01 L Calf", "L Calf", "LeftLeg", "LeftCalf");
            Transform lFoot = FindBone(bones, "Bip01 L Foot", "L Foot", "LeftFoot");

            Transform rThigh = FindBone(bones, "Bip01 R Thigh", "R Thigh", "RightUpLeg", "RightThigh");
            Transform rCalf = FindBone(bones, "Bip01 R Calf", "R Calf", "RightLeg", "RightCalf");
            Transform rFoot = FindBone(bones, "Bip01 R Foot", "R Foot", "RightFoot");

            if (pelvis == null)
            {
                Debug.LogWarning($"[MdlRagdollBuilder] Could not find Pelvis/Hips bone on '{root.name}'. Ragdoll generation skipped.");
                return false;
            }

            float unitScale = scale > 0f ? scale : GoldSrcCoordinates.DefaultScale;
            float unitFactor = unitScale / GoldSrcCoordinates.DefaultScale;

            var bodies = new List<Rigidbody>();
            var colliders = new List<Collider>();
            var boneIndexLookup = BuildBoneIndexLookup(bones);

            // Pelvis (root ragdoll body)
            Rigidbody pelvisRb = AddBoxBody(
                pelvis,
                FindHitBoxBounds(data, boneIndexLookup, pelvis, unitScale),
                new Vector3(0.28f, 0.20f, 0.22f) * unitFactor,
                18f,
                bodies,
                colliders);

            // Spine / Chest
            Rigidbody chestRb = pelvisRb;
            if (spine != null && spine != pelvis)
            {
                chestRb = AddBoxBody(
                    spine,
                    FindHitBoxBounds(data, boneIndexLookup, spine, unitScale),
                    new Vector3(0.32f, 0.28f, 0.22f) * unitFactor,
                    18f,
                    bodies,
                    colliders);

                AddJoint(spine.gameObject, pelvisRb, Vector3.right, Vector3.forward, -25f, 25f, 25f, 20f);
            }

            // Head
            if (head != null)
            {
                AddSphereBody(
                    head,
                    FindHitBoxBounds(data, boneIndexLookup, head, unitScale),
                    0.12f * unitFactor,
                    6f,
                    bodies,
                    colliders);

                AddJoint(head.gameObject, chestRb, Vector3.right, Vector3.forward, -35f, 35f, 30f, 25f);
            }

            // Left Arm
            Rigidbody lUpperArmRb = AddLimbSegment(
                lUpperArm, lForearm, 0.065f * unitFactor, 0.26f * unitFactor, 4f,
                chestRb, -70f, 70f, 75f, 35f, bodies, colliders);
            AddLimbSegment(
                lForearm, lHand, 0.055f * unitFactor, 0.25f * unitFactor, 3f,
                lUpperArmRb, -90f, 10f, 25f, 20f, bodies, colliders);

            // Right Arm
            Rigidbody rUpperArmRb = AddLimbSegment(
                rUpperArm, rForearm, 0.065f * unitFactor, 0.26f * unitFactor, 4f,
                chestRb, -70f, 70f, 75f, 35f, bodies, colliders);
            AddLimbSegment(
                rForearm, rHand, 0.055f * unitFactor, 0.25f * unitFactor, 3f,
                rUpperArmRb, -90f, 10f, 25f, 20f, bodies, colliders);

            // Left Leg
            Rigidbody lThighRb = AddLimbSegment(
                lThigh, lCalf, 0.085f * unitFactor, 0.38f * unitFactor, 8f,
                pelvisRb, -60f, 75f, 45f, 25f, bodies, colliders);
            AddLimbSegment(
                lCalf, lFoot, 0.068f * unitFactor, 0.38f * unitFactor, 5f,
                lThighRb, -95f, 10f, 15f, 10f, bodies, colliders);

            // Right Leg
            Rigidbody rThighRb = AddLimbSegment(
                rThigh, rCalf, 0.085f * unitFactor, 0.38f * unitFactor, 8f,
                pelvisRb, -60f, 75f, 45f, 25f, bodies, colliders);
            AddLimbSegment(
                rCalf, rFoot, 0.068f * unitFactor, 0.38f * unitFactor, 5f,
                rThighRb, -95f, 10f, 15f, 10f, bodies, colliders);

            var controller = root.GetComponent<MdlRagdollController>();
            if (controller == null)
                controller = root.AddComponent<MdlRagdollController>();

            controller.Initialize(bodies, colliders, startActive);
            return true;
        }

        private static Rigidbody AddLimbSegment(
            Transform bone,
            Transform childBone,
            float radius,
            float fallbackLength,
            float mass,
            Rigidbody parentBody,
            float lowTwist,
            float highTwist,
            float swing1,
            float swing2,
            List<Rigidbody> bodies,
            List<Collider> colliders)
        {
            if (bone == null)
                return null;

            Vector3 localDir = Vector3.right * fallbackLength;
            if (childBone != null)
            {
                Vector3 toChild = bone.InverseTransformPoint(childBone.position);
                if (toChild.sqrMagnitude > 0.0001f)
                    localDir = toChild;
            }

            float length = Mathf.Max(localDir.magnitude, radius * 2f);
            int directionAxis = GetMajorAxis(localDir);

            var cap = bone.gameObject.AddComponent<CapsuleCollider>();
            cap.isTrigger = false;
            cap.direction = directionAxis;
            cap.radius = radius;
            cap.height = length;
            cap.center = localDir * 0.5f;
            colliders.Add(cap);

            Rigidbody rb = AddRigidbody(bone.gameObject, mass, bodies);

            if (parentBody != null)
            {
                Vector3 primary = localDir.normalized;
                Vector3 ortho1 = Mathf.Abs(Vector3.Dot(primary, Vector3.up)) < 0.9f
                    ? Vector3.Cross(primary, Vector3.up).normalized
                    : Vector3.Cross(primary, Vector3.forward).normalized;
                Vector3 ortho2 = Vector3.Cross(primary, ortho1).normalized;

                AddJoint(bone.gameObject, parentBody, ortho1, ortho2, lowTwist, highTwist, swing1, swing2);
            }

            return rb;
        }

        private static Rigidbody AddBoxBody(
            Transform bone,
            Bounds? hitBoxBounds,
            Vector3 fallbackSize,
            float mass,
            List<Rigidbody> bodies,
            List<Collider> colliders)
        {
            var box = bone.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = false;
            if (hitBoxBounds.HasValue)
            {
                box.center = hitBoxBounds.Value.center;
                box.size = Vector3.Max(hitBoxBounds.Value.size, fallbackSize * 0.5f);
            }
            else
            {
                box.center = Vector3.zero;
                box.size = fallbackSize;
            }
            colliders.Add(box);
            return AddRigidbody(bone.gameObject, mass, bodies);
        }

        private static Rigidbody AddSphereBody(
            Transform bone,
            Bounds? hitBoxBounds,
            float fallbackRadius,
            float mass,
            List<Rigidbody> bodies,
            List<Collider> colliders)
        {
            var sphere = bone.gameObject.AddComponent<SphereCollider>();
            sphere.isTrigger = false;
            if (hitBoxBounds.HasValue)
            {
                sphere.center = hitBoxBounds.Value.center;
                Vector3 s = hitBoxBounds.Value.size;
                sphere.radius = Mathf.Max(fallbackRadius * 0.75f, Mathf.Max(s.x, Mathf.Max(s.y, s.z)) * 0.5f);
            }
            else
            {
                sphere.center = new Vector3(fallbackRadius * 0.5f, 0f, 0f);
                sphere.radius = fallbackRadius;
            }
            colliders.Add(sphere);
            return AddRigidbody(bone.gameObject, mass, bodies);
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

        private static void AddJoint(
            GameObject go,
            Rigidbody connectedBody,
            Vector3 axis,
            Vector3 swingAxis,
            float lowTwist,
            float highTwist,
            float swing1,
            float swing2)
        {
            if (connectedBody == null)
                return;

            var joint = go.AddComponent<CharacterJoint>();
            joint.connectedBody = connectedBody;
            joint.axis = axis;
            joint.swingAxis = swingAxis;
            joint.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            joint.highTwistLimit = new SoftJointLimit { limit = highTwist };
            joint.swing1Limit = new SoftJointLimit { limit = swing1 };
            joint.swing2Limit = new SoftJointLimit { limit = swing2 };
            joint.enableProjection = true;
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

        private static Bounds? FindHitBoxBounds(
            MdlData data,
            Dictionary<Transform, int> boneIndexLookup,
            Transform bone,
            float scale)
        {
            if (data == null || data.HitBoxes == null || !boneIndexLookup.TryGetValue(bone, out int boneIdx))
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

        private static Dictionary<Transform, int> BuildBoneIndexLookup(Transform[] bones)
        {
            var dict = new Dictionary<Transform, int>(bones.Length);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && !dict.ContainsKey(bones[i]))
                    dict[bones[i]] = i;
            }
            return dict;
        }

        private static Transform FindBone(Transform[] bones, params string[] aliases)
        {
            for (int a = 0; a < aliases.Length; a++)
            {
                string alias = aliases[a];
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null &&
                        string.Equals(bones[i].name, alias, StringComparison.OrdinalIgnoreCase))
                        return bones[i];
                }
            }

            for (int a = 0; a < aliases.Length; a++)
            {
                string alias = aliases[a];
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null &&
                        bones[i].name.IndexOf(alias, StringComparison.OrdinalIgnoreCase) >= 0)
                        return bones[i];
                }
            }

            return null;
        }

        private static Transform FindBestBone(Transform[] bones, params string[] orderedPriorityNames)
        {
            for (int p = 0; p < orderedPriorityNames.Length; p++)
            {
                Transform match = FindBone(bones, orderedPriorityNames[p]);
                if (match != null)
                    return match;
            }
            return null;
        }
    }
}
