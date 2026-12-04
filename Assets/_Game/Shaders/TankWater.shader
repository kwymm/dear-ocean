// The water inside a tank, drawn on the inside of its far wall (seen through the glass and the open top): deep at the floor,
// bright under the surface, deeper where the eye looks through the most water (straight across the middle) and lighter by
// the sides, with moving caustics, soft light from above and a bright band under the surface. Unlit: the water glows, as
// in the picked picture (art/mockups/2026-12-04/overview_2.png). UV v runs from the floor (0) to the surface (1).
Shader "DearOcean/TankWater"
{
    Properties
    {
        _Shallow("Under the surface", Color) = (0.49, 0.82, 0.96, 1)
        _Mid("Middle", Color) = (0.18, 0.56, 0.88, 1)
        _Deep("At the floor", Color) = (0.1, 0.31, 0.72, 1)
        _Glow("Brightness", Float) = 1
        _Thickness("Deeper across the middle", Range(0, 1)) = 0.45
        _CausticScale("Caustic cells per metre", Float) = 1.5
        _CausticStrength("Caustics", Float) = 0.35
        _RayStrength("Light from above", Float) = 0.15
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "WaterCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Mid, _Deep;
                half _Glow, _Thickness, _CausticScale, _CausticStrength, _RayStrength, _Cull;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float h = saturate(i.uv.y);
                half3 colour = h < 0.5 ? lerp(_Deep.rgb, _Mid.rgb, h * 2) : lerp(_Mid.rgb, _Shallow.rgb, h * 2 - 1);

                // the wall's side facing the water (a cylinder drawn from inside shows its back faces)
                float3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                // the chord through a round tank is longest straight across: more water, deeper colour; little by the sides
                float across = saturate(dot(normalize(n.xz + 1e-4), normalize(v.xz + 1e-4)));
                colour *= lerp(1.0 + 0.1 * _Thickness, 1.0 - 0.3 * _Thickness, across);
                colour = lerp(colour, _Shallow.rgb, (1 - across) * (1 - across) * 0.1 * _Thickness);

                float detail = DoDetail(i.positionWS);
                float t = _Time.y;
                float along = i.positionWS.x + i.positionWS.z; // round the walls, near enough
                float caustic = DoCaustics(float2(along, i.positionWS.y) * _CausticScale, t * 0.9, detail);
                caustic *= smoothstep(0.15, 0.85, h) * (0.45 + 0.55 * across);

                // soft beams from the surface, drifting slowly, fading toward the floor
                float beam = pow(saturate(sin(along * 2.1 + t * 0.25) * 0.5 + 0.5), 6.0)
                           + 0.7 * pow(saturate(sin(along * 3.7 - t * 0.18 + 1.3) * 0.5 + 0.5), 8.0);
                beam *= h * h;

                float band = smoothstep(0.86, 0.98, h); // the bright water right under the surface

                half3 light = colour * _Glow
                            + _Shallow.rgb * (caustic * _CausticStrength)
                            + half3(0.85, 1.0, 1.0) * (beam * _RayStrength)
                            + _Shallow.rgb * (band * 0.3);
                return half4(light, 1);
            }
            ENDHLSL
        }
    }
}
