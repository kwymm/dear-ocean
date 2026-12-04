// Moving light webs on a tank's sand: added light, so it only brightens what is under it. Computed in world space, so
// every tank shares one material and the pattern keeps its size whatever the mesh. Vertex colour: alpha scales the light,
// red fades it out toward the glass (TankShell.SurfaceMesh gives 0 in the middle, 1 at the edge).
Shader "DearOcean/Caustics"
{
    Properties
    {
        [MainColor] _BaseColor("Light", Color) = (0.85, 1, 1, 0.45)
        _Scale("Cells per metre", Float) = 2.2
        _Speed("Speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-2" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            #include "WaterCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Scale, _Speed;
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

            half4 Frag(Varyings i) : SV_Target
            {
                float detail = DoDetail(i.positionWS);
                float c = DoCaustics(i.positionWS.xz * _Scale, _Time.y * _Speed, detail);
                // from the map the web is too fine to read and only greys the sand: half as strong there
                half fade = i.color.a * (1.0 - smoothstep(0.8, 1.0, i.color.r)) * lerp(0.45, 1.0, detail);
                return half4(_BaseColor.rgb, c * _BaseColor.a * fade);
            }
            ENDHLSL
        }
    }
}
