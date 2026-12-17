using System;
using System.Collections.Generic;
using HalfLifeTools.MdlPlayerImporter.Mdl;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    public static class MdlAnimationBuilder
    {
        public static List<AnimationClip> BuildAnimations(
            GameObject root,
            Transform armature,
            MdlData data,
            Transform[] bones,
            MdlImportOptions options,
            out Avatar genericAvatar)
        {
            return BuildAnimations(root, armature, data, bones, options, null, out genericAvatar);
        }

        public static List<AnimationClip> BuildAnimations(
            GameObject root,
            Transform armature,
            MdlData data,
            Transform[] bones,
            MdlImportOptions options,
            Action<AnimationClip, AnimationEvent[]> setClipEvents,
            out Avatar genericAvatar)
        {
            return BuildAnimations(root, armature, data, bones, options, setClipEvents, null, out genericAvatar);
        }

        public static List<AnimationClip> BuildAnimations(
            GameObject root,
            Transform armature,
            MdlData data,
            Transform[] bones,
            MdlImportOptions options,
            Action<AnimationClip, AnimationEvent[]> setClipEvents,
            HashSet<int> skipBoneIndices,
            out Avatar genericAvatar)
        {
            genericAvatar = null;
            var clips = new List<AnimationClip>();

            if (data == null || data.Sequences == null || data.Sequences.Length == 0 || bones == null || bones.Length == 0)
                return clips;

            options = options ?? new MdlImportOptions();
            bool isLegacy = options.animationMode == MdlAnimationMode.Legacy;
            float scale = options.scale > 0f ? options.scale : GoldSrcCoordinates.DefaultScale;

            Animation legacyAnim = isLegacy ? root.AddComponent<Animation>() : null;
            var usedClipNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var bonePaths = new string[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                bonePaths[i] = GetRelativePath(root.transform, bones[i]);

            AnimationClip preferredDefaultClip = null;

            for (int seqIdx = 0; seqIdx < data.Sequences.Length; seqIdx++)
            {
                var seq = data.Sequences[seqIdx];
                if (seq.BoneFrames == null || seq.BoneFrames.Length == 0 || seq.NumFrames <= 0)
                    continue;

                var clip = new AnimationClip
                {
                    legacy = isLegacy,
                    name = MakeUniqueClipName(seq.Name, seqIdx, usedClipNames)
                };

                float fps = seq.Fps > 0f ? seq.Fps : 30f;
                clip.frameRate = fps;
                float frameDuration = 1f / fps;
                int numBones = Math.Min(bones.Length, seq.BoneFrames[0].Length);

                bool stripMotion = options.zeroMotionBoneMovement &&
                                   seq.Descriptor != null &&
                                   seq.Descriptor.MotionBone >= 0 &&
                                   seq.Descriptor.MotionBone < numBones;
                int motionBone = stripMotion ? seq.Descriptor.MotionBone : -1;
                int motionType = stripMotion ? seq.Descriptor.MotionType : 0;

                for (int boneIdx = 0; boneIdx < numBones; boneIdx++)
                {
                    if (skipBoneIndices != null && skipBoneIndices.Contains(boneIdx))
                        continue;

                    var bone = data.Bones[boneIdx];
                    string bonePath = bonePaths[boneIdx];

                    bool stripX = boneIdx == motionBone && (motionType & MdlConstants.MotionX) != 0;
                    bool stripY = boneIdx == motionBone && (motionType & MdlConstants.MotionY) != 0;
                    bool stripZ = boneIdx == motionBone && (motionType & MdlConstants.MotionZ) != 0;

                    var posX = new Keyframe[seq.NumFrames];
                    var posY = new Keyframe[seq.NumFrames];
                    var posZ = new Keyframe[seq.NumFrames];
                    var rotX = new Keyframe[seq.NumFrames];
                    var rotY = new Keyframe[seq.NumFrames];
                    var rotZ = new Keyframe[seq.NumFrames];
                    var rotW = new Keyframe[seq.NumFrames];

                    for (int f = 0; f < seq.NumFrames; f++)
                    {
                        float time = f * frameDuration;
                        var frame = seq.BoneFrames[f][boneIdx];

                        float gx = stripX ? bone.Value[0] : bone.Value[0] + frame.Position.X * bone.Scale[0];
                        float gy = stripY ? bone.Value[1] : bone.Value[1] + frame.Position.Y * bone.Scale[1];
                        float gz = stripZ ? bone.Value[2] : bone.Value[2] + frame.Position.Z * bone.Scale[2];

                        Vector3 pos = GoldSrcCoordinates.PositionToUnity(gx, gy, gz, scale);
                        posX[f] = new Keyframe(time, pos.x);
                        posY[f] = new Keyframe(time, pos.y);
                        posZ[f] = new Keyframe(time, pos.z);

                        float rx = bone.Value[3] + frame.Rotation.X * bone.Scale[3];
                        float ry = bone.Value[4] + frame.Rotation.Y * bone.Scale[4];
                        float rz = bone.Value[5] + frame.Rotation.Z * bone.Scale[5];

                        Quaternion quat = GoldSrcCoordinates.RotationToUnity(rx, ry, rz);
                        rotX[f] = new Keyframe(time, quat.x);
                        rotY[f] = new Keyframe(time, quat.y);
                        rotZ[f] = new Keyframe(time, quat.z);
                        rotW[f] = new Keyframe(time, quat.w);
                    }

                    clip.SetCurve(bonePath, typeof(Transform), "localPosition.x", new AnimationCurve(posX));
                    clip.SetCurve(bonePath, typeof(Transform), "localPosition.y", new AnimationCurve(posY));
                    clip.SetCurve(bonePath, typeof(Transform), "localPosition.z", new AnimationCurve(posZ));
                    clip.SetCurve(bonePath, typeof(Transform), "localRotation.x", new AnimationCurve(rotX));
                    clip.SetCurve(bonePath, typeof(Transform), "localRotation.y", new AnimationCurve(rotY));
                    clip.SetCurve(bonePath, typeof(Transform), "localRotation.z", new AnimationCurve(rotZ));
                    clip.SetCurve(bonePath, typeof(Transform), "localRotation.w", new AnimationCurve(rotW));
                }

                clip.EnsureQuaternionContinuity();
                clip.wrapMode = seq.IsLooping ? WrapMode.Loop : WrapMode.Once;

                if (options.importAnimationEvents && seq.Events != null && seq.Events.Count > 0)
                {
                    float maxTime = Math.Max(0f, (seq.NumFrames - 1) * frameDuration);
                    var animEvents = new AnimationEvent[seq.Events.Count];
                    for (int e = 0; e < seq.Events.Count; e++)
                    {
                        var ev = seq.Events[e];
                        animEvents[e] = new AnimationEvent
                        {
                            time = Mathf.Clamp(ev.Frame * frameDuration, 0f, maxTime),
                            intParameter = ev.EventId,
                            stringParameter = ev.Options ?? string.Empty,
                            functionName = $"OnMdlAnimEvent_{ev.EventId}"
                        };
                    }
                    if (setClipEvents != null)
                        setClipEvents(clip, animEvents);
                    else
                        clip.events = animEvents;
                }

                clips.Add(clip);

                if (legacyAnim != null)
                {
                    legacyAnim.AddClip(clip, clip.name);
                    if (preferredDefaultClip == null ||
                        clip.name.Equals("idle", StringComparison.OrdinalIgnoreCase) ||
                        clip.name.Equals("idle1", StringComparison.OrdinalIgnoreCase))
                    {
                        preferredDefaultClip = clip;
                    }
                }
            }

            if (legacyAnim != null && preferredDefaultClip != null)
            {
                legacyAnim.clip = preferredDefaultClip;
            }
            else if (!isLegacy && armature != null)
            {
                genericAvatar = AvatarBuilder.BuildGenericAvatar(root, armature.name);
                if (genericAvatar != null)
                    genericAvatar.name = $"{root.name}Avatar";

                var animator = root.AddComponent<Animator>();
                animator.avatar = genericAvatar;
            }

            return clips;
        }

        private static string GetRelativePath(Transform root, Transform target)
        {
            if (target == root)
                return string.Empty;

            var parts = new List<string>();
            Transform current = target;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string MakeUniqueClipName(string rawName, int index, HashSet<string> usedNames)
        {
            string baseName = string.IsNullOrWhiteSpace(rawName) ? $"sequence_{index}" : rawName.Trim();
            if (usedNames.Add(baseName))
                return baseName;

            int suffix = 1;
            while (!usedNames.Add($"{baseName}_{suffix}"))
                suffix++;

            return $"{baseName}_{suffix}";
        }
    }
}
