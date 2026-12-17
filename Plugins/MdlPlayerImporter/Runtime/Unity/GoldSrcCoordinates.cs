using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    /// <summary>
    /// Converts GoldSrc (Right-Handed, X-forward, Y-left, Z-up, inches)
    /// to Unity (Left-Handed, X-right, Y-up, Z-forward, meters).
    /// </summary>
    public static class GoldSrcCoordinates
    {
        /// <summary>Default GoldSrc scale: 1 inch = 0.0254 meters.</summary>
        public const float DefaultScale = 0.0254f;

        /// <summary>GoldSrc standing eye height above player origin (VEC_VIEW = 28 inches).</summary>
        public const float PlayerStandingViewOffsetUnits = 28f;

        /// <summary>GoldSrc viewmodel vertical offset from eye origin (view.cpp: view->origin[2] -= 1).</summary>
        public const float PlayerViewModelVerticalOffsetUnits = -1f;

        public static Vector3 GetPlayerEyeLocalPosition(float scale = DefaultScale)
        {
            float s = scale > 0f ? scale : DefaultScale;
            return new Vector3(0f, PlayerStandingViewOffsetUnits * s, 0f);
        }

        public static Vector3 GetViewModelLocalPosition(float scale = DefaultScale)
        {
            float s = scale > 0f ? scale : DefaultScale;
            return new Vector3(0f, (PlayerStandingViewOffsetUnits + PlayerViewModelVerticalOffsetUnits) * s, 0f);
        }

        public static Vector3 PositionToUnity(float gx, float gy, float gz, float scale = DefaultScale)
        {
            return new Vector3(-gy * scale, gz * scale, gx * scale);
        }

        public static Vector3 DirectionToUnity(float gx, float gy, float gz)
        {
            return new Vector3(-gy, gz, gx);
        }

        /// <summary>
        /// Converts GoldSrc bone Euler angles (in radians, ZYX intrinsic / XYZ extrinsic)
        /// matching Valve's AngleQuaternion, mapped into Unity's left-handed coordinate frame.
        /// </summary>
        public static Quaternion RotationToUnity(float rx, float ry, float rz)
        {
            float hp = rx * 0.5f;
            float hy = ry * 0.5f;
            float hr = rz * 0.5f;

            float sp = Mathf.Sin(hp);
            float cp = Mathf.Cos(hp);
            float sy = Mathf.Sin(hy);
            float cy = Mathf.Cos(hy);
            float sr = Mathf.Sin(hr);
            float cr = Mathf.Cos(hr);

            float gx = sp * cy * cr - cp * sy * sr;
            float gy = cp * sy * cr + sp * cy * sr;
            float gz = cp * cy * sr - sp * sy * cr;
            float gw = cp * cy * cr + sp * sy * sr;

            return new Quaternion(gy, -gz, -gx, gw);
        }
    }
}
