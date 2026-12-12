using System.Collections.Generic;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    /// <summary>
    /// Controls ragdoll physics state on an imported Half-Life player model.
    /// Allows toggling between animated playback and active ragdoll physics at runtime.
    /// </summary>
    public sealed class MdlRagdollController : MonoBehaviour
    {
        [Tooltip("If enabled, activates ragdoll physics automatically on Awake.")]
        public bool startRagdollOnAwake;

        [SerializeField]
        private List<Rigidbody> ragdollBodies = new List<Rigidbody>();

        [SerializeField]
        private List<Collider> ragdollColliders = new List<Collider>();

        public bool IsRagdollActive { get; private set; }

        internal void Initialize(List<Rigidbody> bodies, List<Collider> colliders, bool startActive)
        {
            ragdollBodies = bodies ?? new List<Rigidbody>();
            ragdollColliders = colliders ?? new List<Collider>();
            startRagdollOnAwake = startActive;
            SetRagdollActive(startActive);
        }

        private void Awake()
        {
            if (ragdollBodies == null || ragdollBodies.Count == 0)
                CollectRagdollComponents();

            SetRagdollActive(startRagdollOnAwake);
        }

        public void SetRagdollActive(bool active)
        {
            IsRagdollActive = active;

            var legacyAnim = GetComponent<Animation>();
            if (legacyAnim != null)
                legacyAnim.enabled = !active;

            var animator = GetComponent<Animator>();
            if (animator != null)
                animator.enabled = !active;

            if (ragdollBodies != null)
            {
                for (int i = 0; i < ragdollBodies.Count; i++)
                {
                    if (ragdollBodies[i] == null)
                        continue;

                    ragdollBodies[i].isKinematic = !active;
                    ragdollBodies[i].detectCollisions = active;
                }
            }

            if (ragdollColliders != null)
            {
                for (int i = 0; i < ragdollColliders.Count; i++)
                {
                    if (ragdollColliders[i] != null)
                        ragdollColliders[i].enabled = active;
                }
            }
        }

        private void CollectRagdollComponents()
        {
            ragdollBodies = new List<Rigidbody>(GetComponentsInChildren<Rigidbody>(true));
            ragdollColliders = new List<Collider>();
            for (int i = 0; i < ragdollBodies.Count; i++)
            {
                var cols = ragdollBodies[i].GetComponents<Collider>();
                for (int c = 0; c < cols.Length; c++)
                {
                    if (!cols[c].isTrigger)
                        ragdollColliders.Add(cols[c]);
                }
            }
        }
    }
}
