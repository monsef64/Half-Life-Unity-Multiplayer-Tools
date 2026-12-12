using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Unity
{
    [Serializable]
    public struct BspEntityProperty
    {
        public string key;
        public string value;
    }

    /// <summary>
    /// Stores all original GoldSrc entity key-value pairs on every imported BSP entity GameObject.
    /// </summary>
    public sealed class BspEntity : MonoBehaviour
    {
        public string className;
        public string targetName;
        public string target;
        public string model;
        public int spawnFlags;
        public Vector3 goldSrcOrigin;
        public Vector3 goldSrcAngles;

        public List<BspEntityProperty> properties = new List<BspEntityProperty>();

        public string GetProperty(string key, string fallback = "")
        {
            if (properties == null || string.IsNullOrEmpty(key))
                return fallback;

            for (int i = 0; i < properties.Count; i++)
            {
                if (string.Equals(properties[i].key, key, StringComparison.OrdinalIgnoreCase))
                    return properties[i].value;
            }
            return fallback;
        }

        public float GetFloat(string key, float fallback = 0f)
        {
            string val = GetProperty(key, null);
            if (!string.IsNullOrEmpty(val) &&
                float.TryParse(val, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float parsed))
                return parsed;
            return fallback;
        }

        public int GetInt(string key, int fallback = 0)
        {
            string val = GetProperty(key, null);
            if (!string.IsNullOrEmpty(val) &&
                int.TryParse(val, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int parsed))
                return parsed;
            return fallback;
        }

        private void OnDrawGizmos()
        {
            if (string.IsNullOrEmpty(className))
                return;

            // Only draw point-entity markers for non-mesh entities
            if (!string.IsNullOrEmpty(model) && model.StartsWith("*"))
                return;

            if (className.StartsWith("info_player", StringComparison.OrdinalIgnoreCase))
                Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.85f);
            else if (className.StartsWith("light", StringComparison.OrdinalIgnoreCase))
                Gizmos.color = new Color(1.0f, 0.9f, 0.3f, 0.7f);
            else if (className.StartsWith("weapon_", StringComparison.OrdinalIgnoreCase) ||
                     className.StartsWith("item_", StringComparison.OrdinalIgnoreCase) ||
                     className.StartsWith("ammo_", StringComparison.OrdinalIgnoreCase))
                Gizmos.color = new Color(0.3f, 0.7f, 1.0f, 0.8f);
            else
                return;

            Gizmos.DrawWireCube(transform.position, Vector3.one * 0.25f);
            Gizmos.DrawRay(transform.position, transform.forward * 0.5f);
        }
    }
}
