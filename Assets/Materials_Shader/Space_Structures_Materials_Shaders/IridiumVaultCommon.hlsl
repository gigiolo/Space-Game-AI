#ifndef IRIDIUM_VAULT_COMMON_INCLUDED
#define IRIDIUM_VAULT_COMMON_INCLUDED

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BaseColor;
    float _BumpScale;
    float _Metallic;
    float _Smoothness;
    float _OcclusionStrength;
    float _DeepSpaceAmbient;
    float4 _PlanetDirection;
    float4 _PlanetBounceColor;
    float _PlanetBounceIntensity;
    float4 _RimColor;
    float _RimPower;
    float _RimIntensity;
    float4 _NightRimColor;
    float _NightRimPower;
    float _NightRimIntensity;
    float _NightRimFloor;
    float4 _EmissionMap_ST;
    float4 _EmissionColor;

    float4 _SphereCenterOS;
    float4 _Aperture1_DirRadius;
    float4 _Aperture2_DirRadius;
    float4 _Aperture3_DirRadius;
    float4 _Aperture4_DirRadius;
    float4 _ApertureFlashWeights;

    float _TileBorderWidth;
    float _TilePileMargin;
    float _TileLiftAmount;
    float _TileEdgeEmissionBoost;
    float _TileFloatAmplitude;
    float _TileFloatSpeed;
    float4 _PlasmaBorderColor;
    float _PlasmaBorderIntensity;
    float _ApertureOuterHaloIntensity;
    float4 _InteriorTint;

    float _FadeAlpha;
    float _FadeGlowIntensity;
    float4 _FadeGlowColor;
    float _HologramBlend;
    float4 _HologramColor;
CBUFFER_END

static const float dither8x8[64] = {
     0.0/64.0, 32.0/64.0,  8.0/64.0, 40.0/64.0,  2.0/64.0, 34.0/64.0, 10.0/64.0, 42.0/64.0,
    48.0/64.0, 16.0/64.0, 56.0/64.0, 24.0/64.0, 50.0/64.0, 18.0/64.0, 58.0/64.0, 26.0/64.0,
    12.0/64.0, 44.0/64.0,  4.0/64.0, 36.0/64.0, 14.0/64.0, 46.0/64.0,  6.0/64.0, 38.0/64.0,
    60.0/64.0, 28.0/64.0, 52.0/64.0, 20.0/64.0, 62.0/64.0, 30.0/64.0, 54.0/64.0, 22.0/64.0,
     3.0/64.0, 35.0/64.0, 11.0/64.0, 43.0/64.0,  1.0/64.0, 33.0/64.0,  9.0/64.0, 41.0/64.0,
    51.0/64.0, 19.0/64.0, 59.0/64.0, 27.0/64.0, 49.0/64.0, 17.0/64.0, 57.0/64.0, 25.0/64.0,
    15.0/64.0, 47.0/64.0,  7.0/64.0, 39.0/64.0, 13.0/64.0, 45.0/64.0,  5.0/64.0, 37.0/64.0,
    63.0/64.0, 31.0/64.0, 55.0/64.0, 23.0/64.0, 61.0/64.0, 29.0/64.0, 53.0/64.0, 21.0/64.0
};

void ApplyDitherFade(float4 positionCS)
{
    if (_FadeAlpha >= 0.999) return;
    if (_FadeAlpha <= 0.001) clip(-1.0);

    uint2 pixelPos = uint2(positionCS.xy) % 8;
    float threshold = dither8x8[pixelPos.y * 8 + pixelPos.x];
    clip(_FadeAlpha - threshold);
}

// Calcola lo scorrimento orizzontale (lungo i paralleli, asse Y locale) per una singola apertura circolare.
// Tutte le tessere dentro la corda dell'apertura scorrono verso sinistra/destra e si accavallano subito fuori dal bordo.
void EvaluateSingleApertureSlide(
    float3 tileDir,
    float checkerLayer,
    float4 apDirRadius,
    float flashWeight,
    out float deltaLon,
    out float liftRatio,
    out float rimGlow,
    out float rimFlash)
{
    deltaLon = 0.0;
    liftRatio = 0.0;
    rimGlow = 0.0;
    rimFlash = 0.0;

    float r = apDirRadius.w;
    if (r <= 0.001) return;

    float3 apDir = SafeNormalize(apDirRadius.xyz);
    // Guardia polare: se un varco fosse esattamente sui poli, limita la latitudine effettiva di apertura
    // così i paralleli mantengono raggio sufficiente per aprire il passaggio orizzontalmente
    if (abs(apDir.y) > 0.88)
    {
        float2 fallbackXZ = (dot(apDir.xz, apDir.xz) > 1e-5) ? normalize(apDir.xz) : float2(0.0, 1.0);
        apDir = normalize(float3(fallbackXZ.x * 0.475, sign(apDir.y) * 0.88, fallbackXZ.y * 0.475));
    }

    float openFade = saturate(r / 0.06);
    float effR = r + _TilePileMargin * openFade;

    float tileLat = asin(clamp(tileDir.y, -0.995, 0.995));
    float apLat = asin(clamp(apDir.y, -0.995, 0.995));
    float dLat = tileLat - apLat;

    // Esclusione rapida verticale
    if (abs(dLat) >= effR + 0.16) return;

    float2 apXZ = apDir.xz;
    if (dot(apXZ, apXZ) < 1e-5) apXZ = float2(0.0, 1.0);
    float2 tileXZ = tileDir.xz;
    float cosTileLat = max(0.22, length(tileXZ));
    if (dot(tileXZ, tileXZ) < 1e-5) tileXZ = apXZ;

    float apLon = atan2(apXZ.y, apXZ.x);
    float tileLon = atan2(tileXZ.y, tileXZ.x);
    float dLon = atan2(sin(tileLon - apLon), cos(tileLon - apLon));
    float horizArc = dLon * cosTileLat;

    if (abs(dLat) < effR)
    {
        float chordArc = sqrt(max(0.0, effR * effR - dLat * dLat));
        float absHoriz = abs(horizArc);

        if (absHoriz < chordArc)
        {
            float slideSign = (absHoriz > 1e-4) ? ((horizArc >= 0.0) ? 1.0 : -1.0) : ((checkerLayer > 0.5) ? 1.0 : -1.0);
            float fracIn = absHoriz / max(0.001, chordArc);

            // Le tessere espulse restano accavallate appena fuori dal bordo della corda
            float targetHorizArc = slideSign * (chordArc + 0.018 + 0.048 * fracIn);
            float deltaHorizArc = targetHorizArc - horizArc;
            deltaLon = deltaHorizArc / cosTileLat;

            // Sollevamento radiale differenziato a scacchiera e per profondità per evitare Z-fighting in sovrapposizione
            float slideWeight = saturate(abs(deltaHorizArc) / 0.14) * openFade;
            liftRatio = _TileLiftAmount * slideWeight * (0.55 + 0.45 * checkerLayer + 0.22 * (1.0 - fracIn));

            rimGlow = openFade * (0.65 + 0.35 * slideWeight);
            rimFlash = flashWeight * openFade;
        }
        else if (absHoriz < chordArc + 0.17)
        {
            // Tessere fisse immediatamente attorno al bordo destro/sinistro del varco
            float borderProx = 1.0 - saturate((absHoriz - chordArc) / 0.17);
            rimGlow = borderProx * openFade * 0.75;
            rimFlash = flashWeight * borderProx * openFade;
        }
    }
    else
    {
        // Tessere fisse subito sopra o sotto il varco
        float distTopBot = abs(dLat) - effR;
        if (abs(horizArc) < effR + 0.12)
        {
            float borderProx = 1.0 - saturate(distTopBot / 0.16);
            rimGlow = borderProx * openFade * 0.6;
            rimFlash = flashWeight * borderProx * openFade;
        }
    }
}

float TileRandomHash(float3 p)
{
    p = frac(p * float3(127.1, 311.7, 74.7));
    p += dot(p, p.yzx + 19.19);
    return frac((p.x + p.y) * p.z);
}

// Sposta rigidamente ogni tessera lungo i paralleli (rotazione Y attorno a _SphereCenterOS)
// e applica una leggera oscillazione radiale asincrona e casuale per ogni singola tessera.
void DisplaceTileVertexOS(
    float4 tileInfo,
    inout float3 posOS,
    inout float3 normalOS,
    inout float3 tangentOS,
    out float rimHighlight,
    out float rimFlash)
{
    float3 tileDir = SafeNormalize(tileInfo.xyz);
    float checkerLayer = tileInfo.w;

    float dLon1, lift1, g1, f1;
    EvaluateSingleApertureSlide(tileDir, checkerLayer, _Aperture1_DirRadius, _ApertureFlashWeights.x, dLon1, lift1, g1, f1);

    float dLon2, lift2, g2, f2;
    EvaluateSingleApertureSlide(tileDir, checkerLayer, _Aperture2_DirRadius, _ApertureFlashWeights.y, dLon2, lift2, g2, f2);

    float dLon3, lift3, g3, f3;
    EvaluateSingleApertureSlide(tileDir, checkerLayer, _Aperture3_DirRadius, _ApertureFlashWeights.z, dLon3, lift3, g3, f3);

    float dLon4, lift4, g4, f4;
    EvaluateSingleApertureSlide(tileDir, checkerLayer, _Aperture4_DirRadius, _ApertureFlashWeights.w, dLon4, lift4, g4, f4);

    float totalDeltaLon = dLon1 + dLon2 + dLon3 + dLon4;
    float maxLift = max(max(lift1, lift2), max(lift3, lift4));
    rimHighlight = max(max(g1, g2), max(g3, g4));
    rimFlash = max(max(f1, f2), max(f3, f4));

    // Oscillazione radiale asincrona e casuale determinata dal centro di ciascuna tessera
    float rndPhase = TileRandomHash(tileDir * 17.31) * 6.2831853;
    float rndSpeed = TileRandomHash(tileDir * 43.17);
    float oscSpeed = _TileFloatSpeed * lerp(0.65, 1.45, rndSpeed);
    float slideDamp = lerp(1.0, 0.30, saturate(maxLift / max(0.001, _TileLiftAmount * 0.5)));
    float holoMask = 1.0 - saturate(_HologramBlend);
    float radialOscRatio = sin(_Time.y * oscSpeed + rndPhase) * _TileFloatAmplitude * slideDamp * holoMask;

    float totalRadialRatio = maxLift + radialOscRatio;

    if (abs(totalDeltaLon) > 0.0001 || abs(totalRadialRatio) > 0.00005)
    {
        float s, c;
        sincos(totalDeltaLon, s, c);

        float3 rel = posOS - _SphereCenterOS.xyz;
        float3 rotRel = float3(rel.x * c - rel.z * s, rel.y, rel.x * s + rel.z * c);
        float relLen = length(rotRel);

        // Trasla rigidamente lungo la normale del centro tessera (rotTileDir) anziché lungo radialDir per vertice:
        // in questo modo i quadrati mantengono sempre la loro dimensione reale senza rimpicciolirsi verso il centro.
        float3 rotTileDir = SafeNormalize(float3(tileDir.x * c - tileDir.z * s, tileDir.y, tileDir.x * s + tileDir.z * c));
        posOS = _SphereCenterOS.xyz + rotRel + rotTileDir * (relLen * totalRadialRatio);

        if (abs(totalDeltaLon) > 0.0001)
        {
            normalOS = SafeNormalize(float3(normalOS.x * c - normalOS.z * s, normalOS.y, normalOS.x * s + normalOS.z * c));
            tangentOS = SafeNormalize(float3(tangentOS.x * c - tangentOS.z * s, tangentOS.y, tangentOS.x * s + tangentOS.z * c));
        }
    }
}

#endif
