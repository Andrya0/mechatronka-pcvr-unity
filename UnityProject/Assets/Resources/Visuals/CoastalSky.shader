Shader "Mechatronka/CoastalSky"
{
    Properties { _SunDirection ("Direction", Vector) = (-.46,.16,.87,0) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _SunDirection;
            struct Vertex { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Interpolated { float4 clip : SV_POSITION; float3 direction : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Interpolated vert(Vertex v)
            {
                Interpolated o;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Interpolated,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.clip = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }
            float hash2(float2 p) { return frac(sin(dot(p,float2(311.7,127.3)))*43758.5453); }
            float noise2(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash2(cell),hash2(cell+float2(1,0)),f.x),
                    lerp(hash2(cell+float2(0,1)),hash2(cell+1),f.x),f.y);
            }
            float4 frag(Interpolated v) : SV_Target
            {
                float3 r = normalize(v.direction);
                float altitude = max(0,r.y);
                float sun = saturate(dot(r,normalize(_SunDirection.xyz)));
                float glow = pow(sun, 12) * exp(-altitude*1.6);
                float3 horizon = lerp(float3(.29,.46,.57),float3(.99,.53,.25),glow);
                float3 upper = float3(.066,.195,.33);
                float3 c = lerp(horizon,upper,saturate(pow(altitude*1.05,.62)));
                float2 p = r.xz/(altitude+.12);
                p *= float2(2.1,4.4);
                p.x += _Time.y*.006;
                float cloudBase = noise2(p)*.60 + noise2(p*2.04+71)*.28 + noise2(p*4.08)*.12;
                float cloud = smoothstep(.50,.71,cloudBase) * smoothstep(.008,.12,altitude) * (1-smoothstep(.69,.98,altitude));
                float3 underside = lerp(float3(.32,.43,.57),float3(.94,.63,.48),glow*.83);
                c = lerp(c,underside + cloud*.074, cloud*.64);
                c += float3(1,.52,.24)*pow(sun,84)*.22;
                c += float3(1,.81,.62)*smoothstep(.99944,.99965,sun)*1.19;
                return float4(c,1);
            }
            ENDCG
        }
    }
}