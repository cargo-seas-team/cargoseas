Shader "Custom/OceanWave"
{
    Properties
    {
        _Color ("Water Color", Color) = (0.1, 0.45, 0.82, 1)
        _Glossiness ("Smoothness", Range(0,1)) = 0.92
        _Metallic ("Metallic", Range(0,1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        // Physically based Standard lighting model, and enable shadows on all light types
        // vertex:vert is needed for vertex displacement, tells Unity which function to use for vertex modifications
        #pragma surface surf Standard fullforwardshadows vertex:vert

        // Use shader model 3.0 target, to get nicer looking lighting
        #pragma target 3.0

        // Wave parameters set globally by WaveManager every frame
        // Shader.SetGlobalFloat writes to ALL materials using this shader at once,
        // so only need one call per parameter, not one per tile.
        float _WaveTime;
        float _PrimaryAmp, _PrimaryWavelength, _PrimarySpeed, _PrimaryCos, _PrimarySin;
        float _SecondaryAmp, _SecondaryWavelength, _SecondarySpeed, _SecondaryCos, _SecondarySin;
        float _TertiaryAmp, _TertiaryWavelength, _TertiarySpeed, _TertiaryCos, _TertiarySin;
        float _RogueWaveBoost;

        sampler2D _MainTex;

        // Exact same math as WaveManager.GetWaveHeight(), just written in HLSL.
        // This runs in parallel on the GPU for every vertex of every tile simultaneously.
        float WaveHeight(float x, float z)
        {
            float p = (_PrimaryAmp + _RogueWaveBoost) * sin((x*_PrimaryCos + z*_PrimarySin) / _PrimaryWavelength + _WaveTime * _PrimarySpeed);
            float s = _SecondaryAmp * sin((x*_SecondaryCos + z*_SecondarySin) / _SecondaryWavelength + _WaveTime * _SecondarySpeed);
            float t = _TertiaryAmp * sin((x*_TertiaryCos + z*_TertiarySin) / _TertiaryWavelength + _WaveTime * _TertiarySpeed);
            return p + s + t;
        }

        void vert(inout appdata_full v)
        {
            // Convert vertex to world space so wave math uses the same coordinates
            // as WaveManager.GetWaveHeight() on the CPU side (Floater, etc.)
            float4 worldPos = mul(unity_ObjectToWorld, v.vertex);
            worldPos.y = WaveHeight(worldPos.x, worldPos.z);
            v.vertex = mul(unity_WorldToObject, worldPos);

            // Approximate the surface normal using finite differences.
            // This gives correct lighting without RecalculateNormals() on the CPU.
            float eps = 0.5;
            float dX = WaveHeight(worldPos.x + eps, worldPos.z) - WaveHeight(worldPos.x - eps, worldPos.z);
            float dZ = WaveHeight(worldPos.x, worldPos.z + eps) - WaveHeight(worldPos.x, worldPos.z - eps);
            float3 worldNormal = normalize(float3(-dX / (2*eps), 1.0, -dZ / (2*eps)));
            v.normal = normalize(mul((float3x3)unity_WorldToObject, worldNormal));
        }

        struct Input
        {
            float2 uv_MainTex;
        };

        half _Glossiness;
        half _Metallic;
        fixed4 _Color;

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = _Color.rgb;
            // Metallic and smoothness come from slider variables
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
