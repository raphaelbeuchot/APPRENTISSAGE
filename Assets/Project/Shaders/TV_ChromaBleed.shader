// Couleur qui bave facon tele des annees 70 (Full Screen Pass de PC_Renderer).
// Principe du signal TV : la luminance (noir et blanc) reste nette, la chrominance (couleur) passe
// en basse definition -> floue a l'horizontale, trainee vers la droite (filtre causal) et un peu en retard.
// SECAM : la couleur n'est transmise qu'une ligne sur deux -> bave aussi verticalement.
// Accentuation des cameras / postes : liseres autour des contours + echo leger.
// Calcul en YIQ (espace couleur de la tele) : on floute I et Q, pas Y.
Shader "Custom/TV_ChromaBleed"
{
    Properties
    {
        [Header(Global)]
        _Intensity ("Intensite (0 = image d'origine)", Range(0, 1)) = 0.3
        _PreviewStrong ("Apercu du tir (pousse l'Intensite a 1)", Range(0, 1)) = 0
        _ShotBoost ("Renfort au tir (multiplie bave, retard, liseres, echo)", Range(1, 5)) = 2.5

        [Header(Couleur qui bave)]
        _BleedWidth ("Largeur de la bave (fraction de l'ecran)", Range(0, 0.05)) = 0.012
        _BleedFalloff ("Trainee : 1 = longue, 6 = courte", Range(0.5, 6)) = 2.5
        _ChromaShift ("Retard de la couleur vers la droite", Range(0, 0.01)) = 0.002
        _VerticalBleed ("Bave verticale SECAM (melange)", Range(0, 1)) = 0.5
        _LineHeight ("Hauteur d'une ligne TV (fraction de l'ecran)", Range(0.001, 0.01)) = 0.0035
        _Saturation ("Saturation", Range(0, 2)) = 1.1

        [Header(Contours accentues)]
        _Sharpen ("Liseres autour des contours", Range(0, 2)) = 0.4
        _SharpenDist ("Distance des liseres", Range(0.0005, 0.006)) = 0.0015
        _Echo ("Echo (contour fantome)", Range(-0.5, 0.5)) = 0.12
        _EchoDist ("Distance de l'echo", Range(0.001, 0.02)) = 0.005
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "TVChromaBleed"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // Lectures par ligne pour la bave (etait 16 jusqu'au 2026-12-03 : ~4 ms GPU en 2880x1800 sur Iris Xe).
            // Si des copies de la couleur se voient au tir (bave elargie par _ShotBoost) : monter a 10 ou 12.
            #define BLEED_TAPS 8

            // Intensite poussee vers 1 par _TVStrongBlend (globale de TVBleedPulse, tir de sentinelle) ou _PreviewStrong (a la main)
            float _TVStrongBlend;
            float _PreviewStrong;
            float _ShotBoost;
            float _Intensity;
            float _BleedWidth;
            float _BleedFalloff;
            float _ChromaShift;
            float _VerticalBleed;
            float _LineHeight;
            float _Saturation;
            float _Sharpen;
            float _SharpenDist;
            float _Echo;
            float _EchoDist;

            float3 RgbToYiq(float3 c)
            {
                return float3(
                    dot(c, float3(0.299, 0.587, 0.114)),
                    dot(c, float3(0.596, -0.274, -0.322)),
                    dot(c, float3(0.211, -0.523, 0.312)));
            }

            float3 YiqToRgb(float3 c)
            {
                return float3(
                    dot(c, float3(1.0, 0.956, 0.621)),
                    dot(c, float3(1.0, -0.272, -0.647)),
                    dot(c, float3(1.0, -1.106, 1.703)));
            }

            float3 SampleRgb(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(uv), 0).rgb;
            }

            float SampleY(float2 uv)
            {
                return RgbToYiq(SampleRgb(uv)).x;
            }

            // Chrominance de la ligne et de celle du dessus : moyenne ponderee des pixels a gauche
            // (la couleur traine vers la droite). Une seule boucle pour les deux lignes : poids calcules une fois.
            // YIQ est lineaire : on moyenne le RGB puis on convertit une seule fois.
            // Ligne du dessus decalee d'un demi-pas : les deux lignes melangees couvrent 2 x BLEED_TAPS positions.
            float2 BledChroma(float2 uv, float boost, out float2 iqUp)
            {
                float3 sum = 0;
                float3 sumUp = 0;
                float total = 0;
                float stepT = 1.0 / (BLEED_TAPS - 1);
                float halfStep = 0.5 * stepT * _BleedWidth * boost;
                float yUp = uv.y + _LineHeight;
                [unroll]
                for (int k = 0; k < BLEED_TAPS; k++)
                {
                    float t = k * stepT;
                    float w = exp(-t * _BleedFalloff);
                    float x = uv.x - (_ChromaShift + t * _BleedWidth) * boost;
                    sum += SampleRgb(float2(x, uv.y)) * w;
                    sumUp += SampleRgb(float2(x - halfStep, yUp)) * w;
                    total += w;
                }
                iqUp = RgbToYiq(sumUp / total).yz;
                return RgbToYiq(sum / total).yz;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                // Tir : Intensite vers 1 et renfort (bave, retard, liseres, echo multiplies par _ShotBoost)
                float shot = saturate(_TVStrongBlend + _PreviewStrong);
                float boost = lerp(1.0, _ShotBoost, shot);

                float3 src = SampleRgb(uv);
                float y = RgbToYiq(src).x;

                // Luminance : liseres (accentuation) + echo decale vers la droite
                float yL = SampleY(uv - float2(_SharpenDist, 0));
                float yR = SampleY(uv + float2(_SharpenDist, 0));
                y += _Sharpen * boost * (y - 0.5 * (yL + yR));
                float yEcho = SampleY(uv - float2(_EchoDist * boost, 0));
                y -= _Echo * boost * (yEcho - y);

                // Chrominance : bave horizontale, puis melange avec la ligne du dessus (SECAM)
                float2 iqUp;
                float2 iq = BledChroma(uv, boost, iqUp);
                iq = lerp(iq, 0.5 * (iq + iqUp), _VerticalBleed);
                iq *= _Saturation;

                float3 tv = YiqToRgb(float3(y, iq));
                tv = max(tv, 0);

                return half4(lerp(src, tv, lerp(_Intensity, 1.0, shot)), 1);
            }
            ENDHLSL
        }
    }
}
