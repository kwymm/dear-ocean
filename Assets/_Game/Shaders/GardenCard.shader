// The garden's painted plants and rocks (HallLook.GardenCards): each card stands on its foot and turns about the
// vertical to face the camera, so the painting reads the same from the map and from every tank. One mesh holds every
// card of a kind: the vertex is the card's foot, uv2 its corner in metres (x across, y up), the vertex colour its tint.
// Unlit (the pictures are painted with their own soft light), a little darker at the foot where it meets the lawn.
Shader "DearOcean/GardenCard"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            AlphaToMask On // soft edges with the MSAA every profile has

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

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 corner : TEXCOORD2; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 foot = TransformObjectToWorld(i.positionOS.xyz);
                float3 toEye = _WorldSpaceCameraPos - foot;
                toEye.y = 0;
                float3 across = normalize(float3(-toEye.z, 0, toEye.x) + float3(1e-5, 0, 0)); // the camera's right
                float3 p = foot + across * i.corner.x + float3(0, i.corner.y, 0);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.color = i.color * half4(lerp(0.72, 1.0, saturate(i.uv.y * 4.0)).xxx, 1); // the foot: a little shade
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(c.a - 0.1);
                return half4(c.rgb * i.color.rgb * _BaseColor.rgb, c.a);
            }
            ENDHLSL
        }
    }
}
