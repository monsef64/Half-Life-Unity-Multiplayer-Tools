Shader "HalfLifeTools/GoldSrc Lightmapped Cutout"
{
    Properties
    {
        _Color ("Main Color", Color) = (1, 1, 1, 1)
        _MainTex ("Base (RGB) Trans (A)", 2D) = "white" {}
        _LightMap ("Lightmap (RGB)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _LightmapScale ("Lightmap Overbright", Range(0.5, 4.0)) = 2.0
        _DynamicLightWeight ("Dynamic Light Weight", Range(0.0, 1.0)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "Queue" = "AlphaTest"
            "IgnoreProjector" = "True"
            "RenderType" = "TransparentCutout"
        }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert alphatest:_Cutoff

        sampler2D _MainTex;
        sampler2D _LightMap;
        fixed4 _Color;
        half _LightmapScale;
        half _DynamicLightWeight;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv2_LightMap;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed3 lm = tex2D(_LightMap, IN.uv2_LightMap).rgb * _LightmapScale;
            o.Albedo = tex.rgb * _DynamicLightWeight;
            o.Emission = tex.rgb * lm;
            o.Alpha = tex.a;
        }
        ENDCG
    }

    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
