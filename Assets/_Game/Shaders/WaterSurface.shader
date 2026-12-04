// A tank's water surface: a flat mesh shaded as moving water. Rippling normals reflect the hall (reflection probe) more at
// grazing angles, the key light glints on the ripples, light lines drift over it as in the picked picture, and the water
// brightens along the glass. Seen from under the water (inside a tank) it is the bright ceiling of the water instead.
// Vertex colour red is 0 in the middle and 1 at the glass (TankShell.SurfaceMesh).
Shader "DearOcean/WaterSurface"
{
    Properties
    {
        [MainColor] _BaseColor("Water", Color) = (0.55, 0.86, 0.97, 0.72)
        _LineColor("Light lines", Color) = (0.9, 1, 1, 1)
        _EdgeColor("Along the glass", Color) = (0.92, 1, 1, 1)
        _LineScale("Light line cells per metre", Float) = 1.3
        _LineStrength("Light lines", Float) = 0.45
        _WaveStrength("Ripples", Float) = 0.035
        _Reflection("Reflection", Float) = 0.55
        _Specular("Glints", Float) = 1.2
        _EdgeWidth("Edge width", Range(0.01, 0.5)) = 0.08
    }
    SubShader
    {
        // before the glass round it, so the glass's sheen lies over the water
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WaterCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _LineColor, _EdgeColor;
                half _LineScale, _LineStrength, _WaveStrength, _Reflection, _Specular, _EdgeWidth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.color = i.color;
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float t = _Time.y;
                float detail = DoDetail(i.positionWS);
                float3 n = DoWaveNormal(i.positionWS.xz, t, _WaveStrength, detail);
                bool below = !IS_FRONT_VFACE(face, true, false);
                if (below) n.y = -n.y;
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndv = saturate(dot(n, v));
                float fresnel = 0.04 + 0.96 * pow(1.0 - ndv, 5.0);

                half3 reflection = GlossyEnvironmentReflection(reflect(-v, n), 0.1h, 1.0h);
                Light key = GetMainLight();
                float glint = pow(saturate(dot(n, normalize(key.direction + v))), 220.0) * _Specular;
                float lines = DoCaustics(i.positionWS.xz * _LineScale, t * 0.8, detail);
                float edge = smoothstep(1.0 - _EdgeWidth, 1.0, i.color.r);

                half3 colour;
                half alpha;
                if (below)
                {
                    colour = _BaseColor.rgb * 1.15 + _LineColor.rgb * (lines * _LineStrength * 0.6);
                    alpha = saturate(_BaseColor.a + 0.2);
                }
                else
                {
                    colour = lerp(_BaseColor.rgb, reflection, saturate(fresnel * _Reflection));
                    colour += _LineColor.rgb * (lines * _LineStrength) + key.color * glint;
                    colour = lerp(colour, _EdgeColor.rgb, edge * 0.6);
                    alpha = saturate(_BaseColor.a + fresnel * 0.25 + lines * _LineStrength * 0.5 + edge * 0.4 + glint);
                }
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
