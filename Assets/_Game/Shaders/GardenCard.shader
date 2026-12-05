// The garden's painted plants and rocks (HallLook.GardenCards): each card stands on its foot and turns about the
// vertical to face the camera, so the painting reads the same from the map and from every tank. One mesh holds every
// card of a kind: the vertex is the card's foot, uv2 its corner in metres (x across, y up), the vertex colour its tint.
// Unlit (the pictures are painted with their own soft light), a little darker at the foot where it meets the lawn.
// Graded to sit behind the terrace (visual polish 2026-12-05: the painted lime greens and yellows were louder than the
// aquarium): the lime leaves greener, all a little less saturated and cooler, and farther from the terrace toward the
// garden's far grey-green.
Shader "DearOcean/GardenCard"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        _Saturation("Saturation", Range(0, 1)) = 0.85
        _LeafRed("Red left in yellow-green leaves", Range(0, 1)) = 0.55
        _Grade("Colour grade (multiply)", Color) = (0.9, 0.95, 0.95, 1)
        _Haze("Far haze (alpha: how much at the far edge)", Color) = (0.333, 0.439, 0.412, 0.45) // #557069, the far colour (AquariumWorld)
        _HazeFrom("Haze from (m from the middle)", Float) = 13
        _HazeTo("Full haze at (m)", Float) = 32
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
                half4 _BaseColor, _Grade, _Haze;
                float4 _BaseMap_ST;
                half _Saturation, _LeafRed;
                float _HazeFrom, _HazeTo;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 corner : TEXCOORD2; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half haze : TEXCOORD1; };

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
                o.haze = saturate((length(foot.xz) - _HazeFrom) / (_HazeTo - _HazeFrom)) * _Haze.a;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(c.a - 0.1);
                half3 rgb = c.rgb * i.color.rgb * _BaseColor.rgb;
                // the painted lime: where green leads red and blue (leaves, not trunks or flowers), less red, so greener
                half g = max(rgb.g, 1e-3h);
                half leaf = saturate((rgb.g - 0.7h * rgb.r) / g * 5.0h) * saturate((rgb.g - rgb.b) / g * 2.0h);
                rgb.r *= lerp(1.0h, _LeafRed, leaf);
                rgb = lerp(dot(rgb, half3(0.2126, 0.7152, 0.0722)).xxx, rgb, _Saturation) * _Grade.rgb;
                rgb = lerp(rgb, _Haze.rgb, i.haze);
                return half4(rgb, c.a);
            }
            ENDHLSL
        }
    }
}
