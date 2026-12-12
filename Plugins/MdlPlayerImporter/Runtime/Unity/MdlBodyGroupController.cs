using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    /// <summary>
    /// Optional runtime helper for toggling GoldSrc bodypart variants (e.g. helmets, backpacks, heads)
    /// and playing imported legacy animations on multiplayer player models.
    /// </summary>
    public sealed class MdlBodyGroupController : MonoBehaviour
    {
        public void SetBodyGroupVariant(int bodyPartIndex, int activeModelIndex)
        {
            Transform bodyPart = FindBodyPartTransform(bodyPartIndex);
            if (bodyPart == null)
                return;

            for (int i = 0; i < bodyPart.childCount; i++)
                bodyPart.GetChild(i).gameObject.SetActive(i == activeModelIndex);
        }

        public void SetBodyGroupVariant(string bodyPartName, int activeModelIndex)
        {
            Transform bodyPart = transform.Find(bodyPartName);
            if (bodyPart == null)
                return;

            for (int i = 0; i < bodyPart.childCount; i++)
                bodyPart.GetChild(i).gameObject.SetActive(i == activeModelIndex);
        }

        public bool PlayLegacyAnimation(string sequenceName, float fadeLength = 0.15f)
        {
            var anim = GetComponent<Animation>();
            if (anim == null || anim.GetClip(sequenceName) == null)
                return false;

            if (fadeLength > 0f)
                anim.CrossFade(sequenceName, fadeLength);
            else
                anim.Play(sequenceName);

            return true;
        }

        private Transform FindBodyPartTransform(int bodyPartIndex)
        {
            int current = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.name == "Armature")
                    continue;

                if (current == bodyPartIndex)
                    return child;
                current++;
            }

            return null;
        }
    }
}
