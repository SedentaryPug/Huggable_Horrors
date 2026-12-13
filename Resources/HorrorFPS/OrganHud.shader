// Órgãos da HUD (coração, pulmão, cérebro): um shader só que interpola entre o "desenho" (cores chapadas por região + contorno de tinta)
// e o "realista" (textura de cor e de relevo, subsuperfície vermelha, brilho úmido). A forma também muda: o componente OrganHud liga o
// blend shape "Desenho" da malha em (1 - _Realism). Os modelos são de poucos polígonos e os detalhes vêm de texturas assadas no Blender
// (UV0 única, sem sobreposição):
//   _AlbedoTex = cor realista (sRGB)
//   _NormalTex = relevo em espaço tangente (tipo Normal map)
//   _MaskTex   = máscara, SEM filtro (Point), sem sRGB: R = (id da região + 0,5) / 8, G = cavidade (0,5 plano, > 0,5 reentrância)
// Luz fixa em espaço de câmera (_LightDir), então a HUD não depende das luzes da cena nem do giro do órgão.
Shader "Huggable Horrors/Organ"
{
    Properties
    {
        _Realism ("Realismo (0 desenho, 1 realista)", Range(0, 1)) = 1

        [Header(Desenho  cores por regiao)]
        _C0 ("Regiao 0", Color) = (0.86, 0.14, 0.16, 1)
        _C1 ("Regiao 1", Color) = (0.74, 0.16, 0.28, 1)
        _C2 ("Regiao 2", Color) = (0.95, 0.62, 0.62, 1)
        _C3 ("Regiao 3", Color) = (0.45, 0.35, 0.75, 1)
        _C4 ("Regiao 4", Color) = (0.98, 0.82, 0.35, 1)
        _C5 ("Regiao 5", Color) = (1.00, 0.35, 0.25, 1)
        _C6 ("Regiao 6", Color) = (0.45, 0.35, 0.75, 1)
        _C7 ("Regiao 7", Color) = (1, 1, 1, 1)
        _InkColor ("Tinta (contorno)", Color) = (0.16, 0.03, 0.05, 1)
        _InkWidth ("Espessura do contorno", Range(0, 0.06)) = 0.022

        [Header(Texturas)]
        [NoScaleOffset] _AlbedoTex ("Cor (sRGB)", 2D) = "white" {}
        [NoScaleOffset] [Normal] _NormalTex ("Relevo (normal)", 2D) = "bump" {}
        [NoScaleOffset] _MaskTex ("Mascara regiao/cavidade (Point, sem sRGB)", 2D) = "gray" {}
        _NormalStrength ("Forca do relevo", Range(0, 2)) = 1

        [Header(Realista)]
        _Gloss ("Brilho umido", Range(0, 1)) = 0.55
        _Wrap ("Luz envolvente", Range(0, 1)) = 0.45
        _SssColor ("Subsuperficie", Color) = (0.55, 0.06, 0.04, 1)

        [Header(Estado)]
        _Tint ("Matiz", Color) = (1, 1, 1, 1)
        _Pallor ("Palidez", Range(0, 1)) = 0
        _PallorColor ("Cor da palidez", Color) = (0.62, 0.68, 0.80, 1)
        _Pulse ("Pulso", Range(0, 1)) = 0
        _PulseColor ("Cor do pulso", Color) = (1, 0.15, 0.1, 1)

        [Header(Sangue)]
        _Blood ("Sangue (0 a 1)", Range(0, 1)) = 0
        _BloodColor ("Cor do sangue", Color) = (0.34, 0.0, 0.01, 1)
        _BloodScale ("Escala das manchas", Range(0.5, 8)) = 2.6
        _DripSpeed ("Velocidade do gotejar", Range(0, 0.2)) = 0.02
        _BloodSeed ("Semente", Range(0, 50)) = 3

        [Header(Detalhes que somem no desenho)]
        _HideA ("Regiao escondida A (-1 nenhuma)", Float) = -1
        _HideB ("Regiao escondida B (-1 nenhuma)", Float) = -1

        _LightDir ("Direcao da luz (espaco de camera)", Vector) = (-0.35, 0.6, 0.75, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_AlbedoTex); SAMPLER(sampler_AlbedoTex);
        TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
        TEXTURE2D(_MaskTex);   SAMPLER(sampler_MaskTex);

        CBUFFER_START(UnityPerMaterial)
            float _NormalStrength;
            float _Realism;
            float4 _C0, _C1, _C2, _C3, _C4, _C5, _C6, _C7;
            float4 _InkColor;
            float _InkWidth;
            float _Gloss, _Wrap;
            float4 _SssColor;
            float4 _Tint;
            float _Pallor;
            float4 _PallorColor;
            float _Pulse;
            float4 _PulseColor;
            float _Blood;
            float4 _BloodColor;
            float _BloodScale, _DripSpeed, _BloodSeed;
            float _HideA, _HideB;
            float4 _LightDir;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionOS : TEXCOORD0;
            float3 normalWS   : TEXCOORD1;
            float3 positionVS : TEXCOORD2;
            float2 uv         : TEXCOORD3;
            float4 tangentWS  : TEXCOORD4;
        };

        float Hash13(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return frac((p.x + p.y) * p.z);
        }

        float VNoise(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = Hash13(i);
            float n100 = Hash13(i + float3(1, 0, 0));
            float n010 = Hash13(i + float3(0, 1, 0));
            float n110 = Hash13(i + float3(1, 1, 0));
            float n001 = Hash13(i + float3(0, 0, 1));
            float n101 = Hash13(i + float3(1, 0, 1));
            float n011 = Hash13(i + float3(0, 1, 1));
            float n111 = Hash13(i + float3(1, 1, 1));
            return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                        lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
        }

        float FBM(float3 p)
        {
            float a = 0.5;
            float s = 0.0;
            for (int k = 0; k < 4; k++)
            {
                s += a * VNoise(p);
                p = p * 2.03 + 17.1;
                a *= 0.5;
            }
            return s;
        }

        float4 Palette(int r)
        {
            if (r <= 0) return _C0;
            if (r == 1) return _C1;
            if (r == 2) return _C2;
            if (r == 3) return _C3;
            if (r == 4) return _C4;
            if (r == 5) return _C5;
            if (r == 6) return _C6;
            return _C7;
        }

        // detalhes (vasos, artérias) derretem em pontinhos quando o órgão vai para o desenho
        void ClipHidden(float3 positionOS, float region)
        {
            bool hide = abs(region - _HideA) < 0.5 || abs(region - _HideB) < 0.5;
            if (hide)
            {
                float keep = smoothstep(0.05, 0.75, _Realism);
                clip(keep - Hash13(floor(positionOS * 90.0)) - 0.0001);
            }
        }

        // máscara lida sem filtro: R = região, G = cavidade
        float2 MaskAt(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_MaskTex, sampler_MaskTex, uv, 0).rg; }
        float RegionOf(float2 mask) { return floor(mask.x * 8.0); }

        // mancha de sangue: ruído em 3D (estável no objeto) + veios que escorrem para baixo; mais sangue na parte de baixo
        float BloodMask(float3 pos)
        {
            float g = saturate(0.5 - pos.y * 0.45);
            float3 q = pos * _BloodScale + _BloodSeed;
            float n = FBM(q);
            float3 qd = float3(pos.x * 7.0, pos.y * 1.3 + _Time.y * _DripSpeed, pos.z * 7.0) + _BloodSeed * 1.7;
            float d = FBM(qd);
            float v = n * 0.55 + d * 0.45;
            float thr = lerp(1.05, 0.28, saturate(_Blood * (0.65 + g * 0.7)));
            return smoothstep(thr, thr + 0.05, v);
        }

        Varyings VertForward(Attributes v)
        {
            Varyings o;
            VertexPositionInputs vp = GetVertexPositionInputs(v.positionOS.xyz);
            o.positionCS = vp.positionCS;
            o.positionVS = vp.positionVS;
            o.positionOS = v.positionOS.xyz;
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
            o.uv = v.uv;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "OrganLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex VertForward
            #pragma fragment Frag

            float4 Frag(Varyings i) : SV_Target
            {
                float2 mask = MaskAt(i.uv);
                float region = RegionOf(mask);
                ClipHidden(i.positionOS, region);

                float3 N = normalize(i.normalWS);
                float3 nVg = normalize(mul((float3x3)UNITY_MATRIX_V, N));     // normal da malha (desenho: sem relevo)
                // relevo assado: só aparece no realista
                float3 T = normalize(i.tangentWS.xyz);
                float3 B = cross(N, T) * i.tangentWS.w;
                float3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, i.uv));
                nTS = normalize(lerp(float3(0, 0, 1), nTS, _NormalStrength * smoothstep(0.25, 0.9, _Realism)));
                float3 Nr = normalize(nTS.x * T + nTS.y * B + nTS.z * N);
                float3 nV = normalize(mul((float3x3)UNITY_MATRIX_V, Nr));
                float3 L = normalize(_LightDir.xyz);
                float3 V = unity_OrthoParams.w > 0.5 ? float3(0, 0, 1) : normalize(-i.positionVS);
                float3 H = normalize(L + V);
                float ndl = dot(nV, L);
                float ndv = saturate(dot(nVg, V));
                float fres = pow(1.0 - ndv, 3.0);
                float cav = mask.y;
                float bloodM = _Blood > 0.001 ? BloodMask(i.positionOS) : 0.0;

                // ---------------- realista
                float3 albedo = SAMPLE_TEXTURE2D(_AlbedoTex, sampler_AlbedoTex, i.uv).rgb;
                float luma = dot(albedo, float3(0.3, 0.59, 0.11));
                albedo = lerp(albedo, luma * _PallorColor.rgb * 1.4, _Pallor * 0.75) * _Tint.rgb;
                float3 bloodTone = lerp(_BloodColor.rgb, _BloodColor.rgb * 2.2 + float3(0.12, 0.0, 0.0), VNoise(i.positionOS * 11.0));
                albedo = lerp(albedo, bloodTone, bloodM * 0.92);
                float wrap = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                float3 realCol = albedo * (0.20 + wrap * 0.95);
                realCol += _SssColor.rgb * albedo.r * pow(saturate(1.0 - abs(ndl)), 2.0) * saturate(wrap + 0.1) * 0.8;
                float gloss = saturate(_Gloss + bloodM * 0.5);
                realCol += pow(saturate(dot(nV, H)), lerp(24.0, 130.0, gloss)) * gloss * 1.1;
                realCol += fres * albedo * 0.14;
                realCol += _PulseColor.rgb * _Pulse * (0.18 + 0.5 * wrap) * (1.0 - bloodM * 0.6);

                // ---------------- desenho
                int rid = (int)region;
                float3 pal = Palette(rid).rgb;
                pal = lerp(pal, dot(pal, float3(0.3, 0.59, 0.11)) * _PallorColor.rgb * 1.5, _Pallor * 0.6) * _Tint.rgb;
                float ndlT = dot(nVg, L);
                float band = smoothstep(-0.12, -0.02, ndlT) * 0.22 + smoothstep(0.22, 0.34, ndlT) * 0.25;
                float3 toon = pal * (0.62 + band + 0.12 * ndv);
                toon += step(0.94, dot(nVg, H)) * 0.22;
                float inkAmt = smoothstep(0.70, 0.86, cav) * 0.75 + smoothstep(0.62, 0.8, fres) * 0.35;
                toon = lerp(toon, _InkColor.rgb, saturate(inkAmt));
                float tb = step(0.5, bloodM);
                float3 bloodToon = _BloodColor.rgb * (0.9 + 0.35 * step(0.55, ndlT)) + float3(0.1, 0, 0) * step(0.92, dot(nVg, H));
                toon = lerp(toon, bloodToon, tb);
                toon += _PulseColor.rgb * _Pulse * 0.38;

                float r = smoothstep(0.0, 1.0, _Realism);
                return float4(lerp(toon, realCol, r), 1.0);
            }
            ENDHLSL
        }

        // contorno de tinta (casco invertido): só existe no desenho e some conforme o realismo sobe
        Pass
        {
            Name "OrganInk"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex VertInk
            #pragma fragment FragInk

            Varyings VertInk(Attributes v)
            {
                Varyings o;
                float w = _InkWidth * (1.0 - smoothstep(0.0, 0.9, _Realism));
                float3 pos = v.positionOS.xyz + normalize(v.normalOS) * w;
                o.positionCS = TransformObjectToHClip(pos);
                o.positionOS = v.positionOS.xyz;
                o.positionVS = float3(0, 0, 0);
                o.normalWS = float3(0, 1, 0);
                o.tangentWS = float4(1, 0, 0, 1);
                o.uv = v.uv;
                return o;
            }

            float4 FragInk(Varyings i) : SV_Target
            {
                clip(0.92 - _Realism);
                ClipHidden(i.positionOS, RegionOf(MaskAt(i.uv)));
                return float4(_InkColor.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
