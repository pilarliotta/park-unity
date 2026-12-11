// Paints a figure by height: hair, skin (face/neck), top, pants, shoes. Heights are world-space metres set per figure.
Shader "Pilar/Outfit" {
    Properties {
        _Hair ("Hair", Color) = (0.2,0.15,0.1,1)
        _Skin ("Skin", Color) = (0.9,0.75,0.6,1)
        _Top ("Top", Color) = (0.4,0.5,0.7,1)
        _Bottom ("Pants", Color) = (0.2,0.2,0.25,1)
        _Shoes ("Shoes", Color) = (0.1,0.1,0.1,1)
        _HairY ("Hair starts (y)", Float) = 1.62
        _NeckY ("Top starts (y)", Float) = 1.45
        _WaistY ("Pants start (y)", Float) = 0.95
        _ShoeY ("Shoes end (y)", Float) = 0.08
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        struct Input { float3 worldPos; };
        fixed4 _Hair, _Skin, _Top, _Bottom, _Shoes;
        float _HairY, _NeckY, _WaistY, _ShoeY;
        void surf (Input IN, inout SurfaceOutputStandard o) {
            float y = IN.worldPos.y; float e = 0.015;
            fixed4 c = _Shoes;
            c = lerp(c, _Bottom, smoothstep(_ShoeY - e, _ShoeY + e, y));
            c = lerp(c, _Top,    smoothstep(_WaistY - e, _WaistY + e, y));
            c = lerp(c, _Skin,   smoothstep(_NeckY - e, _NeckY + e, y));
            c = lerp(c, _Hair,   smoothstep(_HairY - e, _HairY + e, y));
            o.Albedo = c.rgb; o.Smoothness = 0.2; o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
