// Ombre provisoire de BlobShadow : tache ronde en degrade, noire, transparente, sans eclairage.
// A remplacer par le Shader Graph de l'utilisateur (garder la reference _Opacity).
Shader "Project/BlobShadow_Provisoire"
{
    Properties
    {
        _Color ("Couleur", Color) = (0, 0, 0, 1)
        _Opacity ("Opacite", Range(0, 1)) = 0.6
        _Softness ("Douceur du bord", Range(0.01, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Opacity;
            half _Softness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2.0; // 0 au centre, 1 au bord
                half a = 1.0 - smoothstep(1.0 - _Softness, 1.0, r);
                return half4(_Color.rgb, a * _Opacity * _Color.a);
            }
            ENDHLSL
        }
    }
}
