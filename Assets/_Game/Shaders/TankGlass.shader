// Tank glass for phones: clear where it faces you, brighter and reflecting the hall toward its edges (Fresnel), with
// the reflection probe the renderer already has. One pass, no grab of the screen (no refraction: it would cost a copy
// of the frame on phones). The material's colour is the tint; its alpha how much the glass shows face-on.
Shader "DearOcean/TankGlass"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (0.9, 0.97, 1, 0.06)
        _RimColor("Edge colour", Color) = (0.85, 0.95, 1, 1)
        _RimPower("Edge falloff", Float) = 3
        _RimStrength("Edge strength", Float) = 0.45
        _Reflection("Reflection", Float) = 0.6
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
                half3 colour = _BaseColor.rgb + (reflection * _Reflection + _RimColor.rgb * _RimStrength) * edge;
                half alpha = saturate(_BaseColor.a + edge * (_RimStrength + _Reflection * 0.4h));
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
