// Tank glass for phones: clear where it faces you, brighter and reflecting the hall toward its edges (Fresnel), with
// the reflection probe the renderer already has, and the bright highlight streaks of polished glass: a band where a
// curved pane turns away (view-space normal) and soft diagonal sheens across flat panes. One pass, no grab of the screen
// (refraction would cost a copy of the frame; it stays an optional high-quality step). The material's colour is the tint;
// its alpha how much the glass shows face-on.
Shader "DearOcean/TankGlass"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (0.9, 0.97, 1, 0.06)
        _RimColor("Edge colour", Color) = (0.85, 0.95, 1, 1)
        _RimPower("Edge falloff", Float) = 3
        _RimStrength("Edge strength", Float) = 0.45
        _Reflection("Reflection", Float) = 0.6
        _StreakColor("Highlight streaks", Color) = (1, 1, 1, 1)
        _Streak("Streak strength", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half _Reflection;
                half4 _StreakColor;
                half _Streak;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half edge = pow(1 - saturate(abs(dot(n, v))), _RimPower);
                half3 reflection = GlossyEnvironmentReflection(reflect(-v, n), 0.05h, 1.0h);
                // highlight streaks: on a curved pane where it turns about 40 degrees from the eye, a broad band on one side
                // and a thin one on the other; on flat panes soft diagonal bands across the world
                float sx = TransformWorldToViewDir(n, true).x;
                half band = smoothstep(0.52, 0.6, sx) * (1 - smoothstep(0.66, 0.74, sx))
                          + 0.6 * smoothstep(-0.86, -0.81, sx) * (1 - smoothstep(-0.77, -0.72, sx));
                float diagonal = frac(dot(i.positionWS, float3(0.28, 0.17, 0.28)));
                half sheen = 0.15 * smoothstep(0.0, 0.06, diagonal) * (1 - smoothstep(0.1, 0.2, diagonal));
                half streak = saturate(band + sheen) * _Streak;
                // the edges in the glass's own tint (half way): a cyan tank keeps its colour where the wall turns away
                half3 rim = lerp(_RimColor.rgb, _BaseColor.rgb, 0.5h);
                half3 colour = _BaseColor.rgb + (reflection * _Reflection + rim * _RimStrength) * edge + _StreakColor.rgb * streak;
                half alpha = saturate(_BaseColor.a + edge * (_RimStrength + _Reflection * 0.4h) + streak * 0.6h);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
