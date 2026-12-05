// A tank's water surface: a flat mesh shaded as calm water (visual polish 2026-12-05: it read as a glowing blue tile).
// - ripples: one tiling normal map (tools/water_normal.py) scrolled twice, at two sizes, speeds and directions, over a
//   slow swell; every tank starts its swell at its own phase (its position)
// - what the ripples show: the hall reflected (reflection probe) by Fresnel, the key light's glints, a little sky light
//   on the slopes that face it. No light web here: caustics are drawn under the water (sand, the far wall)
// - the water's own colour: clear enough face-on to see the tank's life from above, deeper where the eye looks through
//   more of it (grazing), lighter along the glass; lit by the room (ambient), not glowing
// Seen from under the water (inside a tank) it is the bright ceiling of the water instead.
// Vertex colour red is 0 in the middle and 1 at the glass (TankShell.SurfaceMesh).
Shader "DearOcean/WaterSurface"
{
    Properties
    {
        [MainColor] _BaseColor("Water (alpha: face-on)", Color) = (0.42, 0.8, 0.95, 0.6)
        _DeepColor("Through more water (grazing)", Color) = (0.26, 0.64, 0.88, 0.85)
        _EdgeColor("Along the glass", Color) = (0.85, 0.97, 1, 1)
        [Normal][NoScaleOffset] _RippleMap("Ripples", 2D) = "bump" {}
        _RippleScale("Ripple tiles per metre (big, small)", Vector) = (0.1, 0.26, 0, 0)
        _RippleSpeed("Ripple drift (m/s, big, small)", Vector) = (0.05, 0.09, 0, 0)
        _RippleStrength("Ripples", Float) = 0.55
        _Crest("Light on ripple crests (start, strength)", Vector) = (0.09, 0.8, 0, 0)
        _Inner("Light from the lit tank below", Range(0, 1)) = 0.55
        _WaveStrength("Swell", Float) = 0.02
        _Reflection("Reflection", Float) = 0.75
        _Specular("Glints", Float) = 1.4
        _EdgeWidth("Edge width", Range(0.01, 0.5)) = 0.06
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

            TEXTURE2D(_RippleMap);
            SAMPLER(sampler_RippleMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _DeepColor, _EdgeColor;
                float4 _RippleScale, _RippleSpeed, _Crest;
                half _RippleStrength, _WaveStrength, _Reflection, _Specular, _EdgeWidth, _Inner;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 color : COLOR; float phase : TEXCOORD1; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.color = i.color;
                float3 origin = GetObjectToWorldMatrix()._m03_m13_m23;
                o.phase = DoHash2(origin.xz).x * 40.0; // each tank's swell at its own phase
                return o;
            }

            half3 Ripple(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_RippleMap, sampler_RippleMap, uv));
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float t = _Time.y + i.phase;
                float detail = DoDetail(i.positionWS);
                float2 xz = i.positionWS.xz;
                // two layers drifting across each other (different sizes, speeds and directions) and a slow swell
                half3 a = Ripple(xz * _RippleScale.x + float2(0.83, 0.56) * (t * _RippleSpeed.x * _RippleScale.x));
                half3 b = Ripple(xz * _RippleScale.y + float2(-0.42, 0.91) * (t * _RippleSpeed.y * _RippleScale.y) + 0.37);
                float3 swell = DoWaveNormal(xz, t, _WaveStrength, detail);
                float2 slope = (a.xy + b.xy * lerp(0.35, 0.7, detail)) * _RippleStrength + swell.xz;
                float3 n = normalize(float3(slope.x, 1.0, slope.y));
                bool below = !IS_FRONT_VFACE(face, true, false);
                if (below) n.y = -n.y;
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndv = saturate(dot(n, v));
                float fresnel = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);
                float edge = smoothstep(1.0 - _EdgeWidth, 1.0, i.color.r);

                Light key = GetMainLight();
                half3 ambient = SampleSH(half3(0, 1, 0));
                if (below)
                {
                    // the bright ceiling: the sky through the surface, wavering
                    half3 ceiling = _EdgeColor.rgb * (0.75 + 0.35 * saturate(slope.x * 3.0 + 0.5));
                    return half4(ceiling, saturate(_BaseColor.a + 0.35));
                }
                half3 reflection = GlossyEnvironmentReflection(reflect(-v, n), 0.12h, 1.0h);
                float3 hv = normalize(key.direction + v);
                float glint = pow(saturate(dot(n, hv)), 280.0) * _Specular + pow(saturate(dot(n, hv)), 36.0) * 0.06;
                // the water lit by the room and by the lit tank below it, deeper through more water (grazing); the steep
                // flanks of the ripples catch the sky as a loose light net (polish4: lit by the room alone it went navy)
                float through = saturate(1.0 - ndv);
                half3 room = ambient + key.color * saturate(key.direction.y) * 0.45;
                half3 water = lerp(_BaseColor.rgb, _DeepColor.rgb, through * through) * (_Inner + (1.0 - _Inner) * room);
                float crest = saturate((length(slope) - _Crest.x) * 10.0); // ~60% of the surface a little, ~10% fully (water_normal.png)
                water = lerp(water, _EdgeColor.rgb * (_Inner + (1.0 - _Inner) * room), crest * _Crest.y);
                half3 colour = lerp(water, reflection, saturate(fresnel * _Reflection));
                colour += key.color * glint;
                colour = lerp(colour, _EdgeColor.rgb * (ambient + key.color * 0.3), edge * 0.5);
                half alpha = lerp(_BaseColor.a, _DeepColor.a, through * through);
                alpha = saturate(alpha + fresnel * _Reflection * 0.6 + edge * 0.3 + glint);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
