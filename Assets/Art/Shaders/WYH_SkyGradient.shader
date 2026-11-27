// Painted gradient skybox for Wash Your Hands (art bible: painted, never a photo HDRI).
// Zenith -> horizon -> ground gradient, a horizon glow band (sodium light pollution at night),
// optional low-frequency cloud banding. Unlit, no textures, one pass: cheap on WebGL/Mobile.
// The horizon can follow the runtime fog colour (_FogMatch = 1) so distant fog melts into the sky.
// Technical-artist polish pass, 26 Nov 2026. Assign through RenderSettings.skybox (WorldGrade swaps it).
Shader "WYH/Sky Gradient"
{
    Properties
    {
        [Header(Gradient)]
        _ZenithColor ("Zenith Colour", Color) = (0.04, 0.07, 0.13, 1)
        _HorizonColor ("Horizon Colour", Color) = (0.24, 0.34, 0.45, 1)
        _GroundColor ("Ground Colour (below horizon)", Color) = (0.05, 0.06, 0.08, 1)
        _FogMatch ("Horizon Follows Fog Colour (0..1)", Range(0, 1)) = 0
        _HorizonHeight ("Horizon Height", Range(-0.3, 0.3)) = 0
        _SkyCurve ("Sky Curve (low = zenith colour sooner)", Range(0.1, 4)) = 0.6
        _GroundBlend ("Horizon Sharpness Below", Range(1, 60)) = 12

        [Header(Horizon Glow)]
        [HDR] _GlowColor ("Glow Colour", Color) = (0.93, 0.69, 0.36, 1)
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0
        _GlowHeight ("Glow Height (above horizon)", Range(-0.1, 0.4)) = 0.02
        _GlowWidth ("Glow Width", Range(0.01, 0.4)) = 0.07
        _GlowAzimuth ("Glow Direction (deg, 0 = +Z)", Range(0, 360)) = 0
        _GlowSpread ("Glow Spread (1 = all round)", Range(0, 1)) = 0.6

        [Header(Cloud Banding)]
        _CloudColor ("Cloud Colour", Color) = (0.2, 0.26, 0.34, 1)
        _CloudStrength ("Cloud Strength", Range(0, 1)) = 0
        _CloudScale ("Cloud Scale", Range(0.25, 4)) = 1.5
        _CloudStretch ("Band Stretch (flatter bands)", Range(1, 8)) = 4
        _CloudSpeed ("Drift Speed (turns per second)", Range(0, 0.01)) = 0.0005

        [Header(Output)]
        _Exposure ("Exposure (linear multiplier)", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "SkyGradient"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _GlowColor;
                half4 _CloudColor;
                float _FogMatch;
                float _HorizonHeight;
                float _SkyCurve;
                float _GroundBlend;
                float _GlowStrength;
                float _GlowHeight;
                float _GlowWidth;
                float _GlowAzimuth;
                float _GlowSpread;
                float _CloudStrength;
                float _CloudScale;
                float _CloudStretch;
                float _CloudSpeed;
                float _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;   // skybox mesh is centred on the camera
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Value noise that wraps every `period` cells along x, so it has no seam all round the sky.
            float WrappedNoise(float2 p, float period)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - period * floor(i.x / period);
                float x1 = (x0 + 1.0) - period * floor((x0 + 1.0) / period);
                float a = Hash21(float2(x0, i.y));
                float b = Hash21(float2(x1, i.y));
                float c = Hash21(float2(x0, i.y + 1.0));
                float d = Hash21(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float y = dir.y - _HorizonHeight;

                // Gradient: horizon (optionally the live fog colour) up to zenith, down to ground.
                float3 horizon = lerp(_HorizonColor.rgb, unity_FogColor.rgb, _FogMatch);
                float3 col = lerp(horizon, _ZenithColor.rgb, pow(saturate(y), _SkyCurve));
                col = lerp(col, _GroundColor.rgb, saturate(-y * _GroundBlend));

                // Low-frequency cloud banding: wide in azimuth, thin in elevation, strongest just above the horizon.
                float azimuth01 = atan2(dir.x, dir.z) * (0.5 / PI) + 0.5;
                float period = max(1.0, round(8.0 * _CloudScale));
                float2 cloudUV = float2((azimuth01 + _Time.y * _CloudSpeed) * period, y * _CloudScale * _CloudStretch * 2.0);
                float n = 0.65 * WrappedNoise(cloudUV, period) + 0.35 * WrappedNoise(cloudUV * float2(2.0, 2.1) + float2(0.0, 3.7), period * 2.0);
                float band = smoothstep(0.45, 0.8, n) * saturate(y * 6.0) * (1.0 - saturate(y * 1.6));
                col = lerp(col, _CloudColor.rgb, band * _CloudStrength);

                // Horizon glow band (sodium light pollution), optionally weighted toward one direction.
                float g = (y - _GlowHeight) / _GlowWidth;
                float glow = exp(-g * g);
                float s, c;
                sincos(radians(_GlowAzimuth), s, c);
                float2 flatDir = normalize(dir.xz + 1e-5);
                float facing = dot(flatDir, float2(s, c)) * 0.5 + 0.5;
                col += _GlowColor.rgb * (glow * lerp(facing * facing, 1.0, _GlowSpread) * _GlowStrength);

                return half4(max(col * _Exposure, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
