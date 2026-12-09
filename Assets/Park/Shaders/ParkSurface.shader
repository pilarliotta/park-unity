Shader "Honey Locust Park/Metre Mapped Surface"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _RoughMap ("Roughness", 2D) = "white" {}
        _Roughness ("Roughness factor", Range(0,1)) = 0.65
        _Metallic ("Metallic", Range(0,1)) = 0
        _BumpScale ("Bump strength", Range(0,2)) = 1
        _MetreScale ("Texture repeats per metre", Vector) = (1,1,0,0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Face culling", Float) = 2
        _Cutoff ("Alpha threshold", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "UnityStandardUtils.cginc"
        sampler2D _MainTex, _BumpMap, _RoughMap;
        fixed4 _Color;
        half _Roughness, _BumpScale, _Metallic, _Cutoff;
        float4 _MetreScale;
        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float facing : VFACE;
            INTERNAL_DATA
        };
        void vert(inout appdata_full v)
        {
            float3 n = normalize(v.normal);
            float3 axis = abs(n.y) > .85 ? float3(0,0,1) : float3(0,1,0);
            v.tangent = float4(normalize(cross(axis, n)),1);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = normalize(WorldNormalVector(IN,float3(0,0,1)));
            float3 a = abs(n);
            float3 t,b;
            if (a.y >= a.x && a.y >= a.z) { t=float3(1,0,0); b=float3(0,0,1); }
            else if (a.z >= a.x) { t=float3(1,0,0); b=float3(0,1,0); }
            else { t=float3(0,0,1); b=float3(0,1,0); }
            float2 uv = float2(dot(IN.worldPos,t),dot(IN.worldPos,b))*_MetreScale.xy;
            fixed4 albedo=tex2D(_MainTex,uv)*_Color;
            clip(albedo.a-_Cutoff);
            o.Albedo=albedo.rgb;
            o.Alpha=albedo.a;
            o.Metallic=_Metallic;
            o.Smoothness=1.0h-saturate(tex2D(_RoughMap,uv).r*_Roughness);
            half3 map=UnpackScaleNormal(tex2D(_BumpMap,uv),_BumpScale);
            float3 tt=normalize(t-n*dot(n,t));
            float3 bb=normalize(b-n*dot(n,b));
            float3 mapped=normalize(n*map.z+tt*map.x+bb*map.y);
            float3 wt=normalize(WorldNormalVector(IN,float3(1,0,0)));
            float3 wb=normalize(WorldNormalVector(IN,float3(0,1,0)));
            float faceSign=(IN.facing>=0) ? 1.0 : -1.0;
            o.Normal=half3(dot(mapped,wt),dot(mapped,wb),dot(mapped,n))*faceSign;
        }
        ENDCG
    }
    FallBack "Standard"
}
