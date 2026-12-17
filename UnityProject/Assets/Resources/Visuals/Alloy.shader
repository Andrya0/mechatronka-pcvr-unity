Shader "Mechatronka/Alloy"
{
    Properties
    {
        _Color ("Tint", Color) = (0.5,0.5,0.5,1)
        _Metallic ("Metallic", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.45
        _Grit ("Aggregate", Range(0,1)) = 0
        _EmissionColor ("Emissive", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 230
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        fixed4 _Color, _EmissionColor;
        half _Metallic, _Glossiness, _Grit;
        struct Input { float3 worldPos; };
        float FilteredSine(float phase)
        {
            return sin(phase) * (1 - smoothstep(.3, 2.5, fwidth(phase)));
        }

        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float3 w = i.worldPos;
            half grain = FilteredSine(w.x*17.2 + w.y*35 + w.z*21.1) * FilteredSine(w.x*37.3 - w.z*32.2);
            half salt = FilteredSine(w.x*2.73 + w.z*3.17) * FilteredSine(w.y*2.76 - w.z*4.56 + 1.57) * .12;
            half veins = .08 * FilteredSine(w.x*.67 + w.z*.47 - w.y*.59) + .08 * FilteredSine(w.z*1.91 - w.x*.57 + 1.57);
            o.Albedo = _Color.rgb * (1 + _Grit * (grain*.064 + salt + veins));
            o.Metallic = _Metallic;
            o.Smoothness = saturate(_Glossiness + _Grit * salt);
            o.Emission = _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}