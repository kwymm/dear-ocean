// Light falling into a tank from its surface: soft beams (the texture's alpha: bright at the top, soft across), added
// light that shimmers slowly along the beam and over time, so the water reads as moving even when nothing swims.
// Vertex colour tints each beam and its alpha scales it.
Shader "DearOcean/LightShaft"
{
    Properties
    {
        [MainColor] _BaseColor("Light", Color) = (0.9, 1, 1, 1)
        [MainTexture] _BaseMap("Beam", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.color = i.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half beam = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                float t = _Time.y;
                float seed = i.positionWS.x * 1.7 + i.positionWS.z * 1.3;
                half shimmer = (0.7 + 0.3 * sin(t * 0.9 + seed)) * (0.75 + 0.25 * sin(i.uv.y * 9.0 - t * 1.2 + seed * 2.0));
                return half4(_BaseColor.rgb * i.color.rgb, beam * shimmer * i.color.a * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
