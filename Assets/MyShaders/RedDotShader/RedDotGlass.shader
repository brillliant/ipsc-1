// Стекло коллиматора: прозрачное, с яркой маркой.
// Марка сведена в бесконечность: рисуется там, где луч из глаза параллелен оси прицела (forward объекта стекла),
// поэтому стоит на цели при любом положении глаза и видна, только когда пистолет направлен на цель.
Shader "Custom/RedDotGlass"
{
    Properties
    {
        [Header(Dot)]
        _DotColor("Dot color", Color) = (1, 0.06, 0.03, 1)
        _DotCoreColor("Dot core color", Color) = (1, 0.55, 0.45, 1)
        _DotDiameter("Dot diameter, degrees", Range(0.05, 1)) = 0.22
        _GlowDiameter("Glow diameter, degrees", Range(0.1, 3)) = 0.7
        _GlowStrength("Glow strength", Range(0, 1)) = 0.35

        [Header(Glass)]
        _GlassColor("Glass tint, alpha = density", Color) = (0.35, 0.55, 0.75, 0.05)
        _EdgeStrength("Edge tint", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RedDotGlass"
            Tags { "LightMode" = "UniversalForward" }

            // цвет уже умножен на альфу: сквозь стекло видно и виртуальные мишени, и комнату (passthrough)
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #define HARD_OCCLUSION
            #include "Assets/MyShaders/MyEnvironmentDepth/URP/EnvironmentOcclusionURP.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DotColor;
                float4 _DotCoreColor;
                float4 _GlassColor;
                float _DotDiameter;
                float _GlowDiameter;
                float _GlowStrength;
                float _EdgeStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0; // x: 0 в центре стекла, 1 у края
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float edge : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.edge = input.uv.x;
                return output;
            }

            // угол между лучом из глаза и осью прицела, градусы
            float AngleToSightAxis(float3 positionWS)
            {
                float3 eyeWS = UNITY_MATRIX_I_V._m03_m13_m23; // своя для каждого глаза
                float3 viewDir = normalize(positionWS - eyeWS);
                float3 sightAxis = normalize(mul((float3x3)UNITY_MATRIX_M, float3(0, 0, 1)));
                return degrees(atan2(length(cross(viewDir, sightAxis)), dot(viewDir, sightAxis)));
            }

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float angle = AngleToSightAxis(input.positionWS);
                float smoothing = fwidth(angle);
                float radius = _DotDiameter * 0.5;

                float dotMask = 1 - smoothstep(radius - smoothing, radius + smoothing, angle);
                float core = 1 - smoothstep(0, radius, angle);
                float glowFalloff = angle / (_GlowDiameter * 0.5);
                float glow = exp(-glowFalloff * glowFalloff * 2) * _GlowStrength;

                float glassAlpha = saturate(_GlassColor.a + pow(saturate(input.edge), 10) * _EdgeStrength);
                float4 color = float4(_GlassColor.rgb * glassAlpha, glassAlpha);
                color.rgb += _DotColor.rgb * glow;
                color = lerp(color, float4(lerp(_DotColor.rgb, _DotCoreColor.rgb, core), 1), dotMask);

                return color * CalculateEnvironmentDepthOcclusion(input.positionWS, 0.001);
            }
            ENDHLSL
        }
    }
}
