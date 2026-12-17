Shader "Mechatronka/Water"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct Vertex { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Interpolated { float4 pos:SV_POSITION; float3 world:TEXCOORD0; UNITY_FOG_COORDS(1) UNITY_VERTEX_OUTPUT_STEREO };
            Interpolated vert(Vertex v)
            {
                Interpolated o;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Interpolated,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            float4 frag(Interpolated i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.world.xz;
                float t = _Time.y;
                float a = sin(p.x*.65 + p.y*.35 - t*1.3);
                float b = cos(p.x*1.57 - p.y*.29 - t*.79);
                float distanceToCoast = abs(length((p-float2(0,-4))*float2(.91,1.17))-53);
                float surf = (1-smoothstep(.3,3.7,distanceToCoast+a*.83))*.24;
                float3 view = normalize(_WorldSpaceCameraPos-i.world);
                float3 n = normalize(float3(a*.08 + b*.04,1,b*.076));
                float glimmer = pow(saturate(dot(reflect(-normalize(float3(-.46,.16,.87)),n),view)),24);
                float fresnel = pow(1-saturate(view.y),3);
                float3 color = lerp(float3(.038,.125,.167),float3(.155,.283,.360),fresnel);
                color += float3(.57,.42,.29)*(glimmer*.23) + float3(.25,.47,.45)*surf;
                color += (a*.038+b*.026)*float3(.39,.58,.64);
                float4 result = float4(color,1);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
}
