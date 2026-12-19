using System;
using UnityEngine;

/// <summary>
/// Generatore numerico offline/runtime della LUT geodetica 2D secondo il modello
/// Morris–Thorne / James–Thorne ("Visualizing Interstellar's Wormhole", AJP 2015).
///
/// Funzione di forma (metrica ds^2 = -dt^2 + dl^2 + r(l)^2 dOmega^2):
///   r(l) = rho                                          per |l| <= a
///   r(l) = rho + M * (x * atan(x) - 0.5 * ln(1 + x^2))  per |l| > a
///   con M = W / 1.42953, x = 2 * (|l| - a) / (PI * M).
///
/// Canali RGBAHalf della LUT 2D (u = posizione assiale camera normalizzata l_cam, v = psi / PI):
///   R: thetaOut continuo in radianti (direzione asintotica d'uscita rispetto a +wormholeForward)
///   G: universeMask (0.0 = Universo A [l -> -inf], 1.0 = Universo B [l -> +inf])
///   B: causticWeight normalizzato [0..1] da |d(thetaOut)/d(psi)| (dispersione cromatica e glow caustica)
///   A: fattore di luminanza/redshift relativistica lungo la gola
/// </summary>
public static class WormholeGeodesicLutGenerator
{
    public const float DefaultThroatRadiusRatio = 1.0f;
    public const float DefaultNeckHalfLengthRatio = 0.0f;
    public const float DefaultTransitionWidthRatio = 0.65f;
    public const float DefaultMaxCameraL = 24.0f;
    public const float DefaultLinearRegionL = 6.0f;

    public const float MaxEncodedThetaRadians = 201.0619298f; // 64 * PI (preserva anelli annidati multi-giro senza plateau piatto)
    public const float MaxCausticGradient = 48.0f;
    public const string DefaultLutResourcesPath = "Wormhole/WormholeGeodesicLUT";

    private const double JamesThorneWidthConstant = 1.42953;
    private const double TailCutoffRadiusMultiplier = 400.0;

    private static Texture2D _runtimeFallbackLut;
    private static float _cachedFallbackNeckRatio = float.NaN;
    private static float _cachedFallbackTransitionRatio = float.NaN;

    public readonly struct GeodesicSample
    {
        public readonly double ThetaOut;
        public readonly double UniverseMask;
        public readonly double DeltaPhi;
        public readonly double ImpactParameterB;
        public readonly double Redshift;

        public GeodesicSample(double thetaOut, double universeMask, double deltaPhi, double impactParameterB, double redshift)
        {
            ThetaOut = thetaOut;
            UniverseMask = universeMask;
            DeltaPhi = deltaPhi;
            ImpactParameterB = impactParameterB;
            Redshift = redshift;
        }
    }

    public static double ComputeMassParameterM(double transitionWidthRatio)
    {
        return Math.Max(0.005, transitionWidthRatio) / JamesThorneWidthConstant;
    }

    /// <summary>
    /// Raggio circonferenziale r(l) della metrica James–Thorne (l in unità di rho se rho=1).
    /// </summary>
    public static double ComputeRadius(double l, double rho = DefaultThroatRadiusRatio, double a = DefaultNeckHalfLengthRatio, double transitionWidthRatio = DefaultTransitionWidthRatio)
    {
        double absL = Math.Abs(l);
        if (absL <= a)
        {
            return rho;
        }

        double m = ComputeMassParameterM(transitionWidthRatio);
        double u = absL - a;
        double x = (2.0 * u) / (Math.PI * m);
        return rho + m * (x * Math.Atan(x) - 0.5 * Math.Log(1.0 + x * x));
    }

    /// <summary>
    /// Derivata dr/d|l| = (2/PI) * atan(x), che tende esattamente a 1.0 per |l| -> inf (spazio piatto).
    /// </summary>
    public static double ComputeRadiusDerivative(double u, double transitionWidthRatio = DefaultTransitionWidthRatio)
    {
        if (u <= 0.0) return 0.0;
        double m = ComputeMassParameterM(transitionWidthRatio);
        double x = (2.0 * u) / (Math.PI * m);
        return (2.0 / Math.PI) * Math.Atan(x);
    }

    /// <summary>
    /// Converte la coordinata assiale normalizzata l_cam in [ -maxCameraL, +maxCameraL ]
    /// nella coordinata U [0..1] della LUT, concentrando risoluzione attorno alla gola |l| <= a + W.
    /// </summary>
    public static float CameraLToLutU(float lCam, float maxCameraL = DefaultMaxCameraL, float linearRegionL = DefaultLinearRegionL)
    {
        float maxL = Mathf.Max(1.0f, maxCameraL);
        float linL = Mathf.Clamp(linearRegionL, 0.5f, maxL);
        float clamped = Mathf.Clamp(lCam, -maxL, maxL);

        float cubicCoeff = maxL - linL;
        if (cubicCoeff <= 0.0001f)
        {
            return 0.5f + 0.5f * (clamped / maxL);
        }

        // Inversione di l(s) = linL * s + cubicCoeff * s^3 con Newton-Raphson (monotona strettamente crescente)
        double target = clamped;
        double s = Math.Max(-1.0, Math.Min(1.0, target / linL));
        for (int iter = 0; iter < 8; iter++)
        {
            double f = linL * s + cubicCoeff * s * s * s - target;
            double df = linL + 3.0 * cubicCoeff * s * s;
            s -= f / df;
            if (s < -1.0) s = -1.0;
            else if (s > 1.0) s = 1.0;
        }

        return Mathf.Clamp01(0.5f + 0.5f * (float)s);
    }

    /// <summary>
    /// Converte la coordinata U [0..1] della LUT nella coordinata assiale normalizzata l_cam.
    /// </summary>
    public static float LutUToCameraL(float u, float maxCameraL = DefaultMaxCameraL, float linearRegionL = DefaultLinearRegionL)
    {
        float s = Mathf.Clamp(u, 0f, 1f) * 2f - 1f;
        float maxL = Mathf.Max(1.0f, maxCameraL);
        float linL = Mathf.Clamp(linearRegionL, 0.5f, maxL);
        return linL * s + (maxL - linL) * (s * s * s);
    }

    /// <summary>
    /// Risolve l_cam <= 0 dato un raggio circonferenziale r >= rho (utile per allineare l'apertura angolare esterna alla sfera 3D).
    /// </summary>
    public static float RadiusToNegativeCameraL(float targetRadius, float rho = DefaultThroatRadiusRatio, float a = DefaultNeckHalfLengthRatio, float transitionWidthRatio = DefaultTransitionWidthRatio)
    {
        double target = Math.Max(rho, targetRadius);
        if (target <= rho + 1e-6)
        {
            return -a;
        }

        double lo = 0.0;
        double hi = Math.Max(10.0, (target - rho) * 2.0 + 4.0 * transitionWidthRatio);
        while (ComputeRadius(a + hi, rho, a, transitionWidthRatio) < target)
        {
            hi *= 2.0;
        }

        for (int i = 0; i < 48; i++)
        {
            double mid = 0.5 * (lo + hi);
            if (ComputeRadius(a + mid, rho, a, transitionWidthRatio) < target)
                lo = mid;
            else
                hi = mid;
        }

        return -(float)(a + 0.5 * (lo + hi));
    }

    /// <summary>
    /// Angolo critico normalizzato psi_crit / PI dove |b| = rho.
    /// </summary>
    public static float ComputeCriticalPsiNormalized(float lCam, float rho = DefaultThroatRadiusRatio, float a = DefaultNeckHalfLengthRatio, float transitionWidthRatio = DefaultTransitionWidthRatio)
    {
        double rCam = ComputeRadius(lCam, rho, a, transitionWidthRatio);
        double sinCrit = Math.Min(1.0, rho / Math.Max(rho, rCam));
        double psiCrit = Math.Asin(sinCrit);
        if (lCam > 0f)
        {
            psiCrit = Math.PI - psiCrit;
        }
        return (float)(psiCrit / Math.PI);
    }

    /// <summary>
    /// Risolve u_turn >= 0 tale che r(a + u_turn) = b, per b >= rho.
    /// </summary>
    public static double FindTurningOffsetU(double b, double rho, double a, double transitionWidthRatio)
    {
        if (b <= rho + 1e-12) return 0.0;

        double lo = 0.0;
        double hi = Math.Max(1.0, (b - rho) * 2.0 + 4.0 * transitionWidthRatio);
        while (ComputeRadius(a + hi, rho, a, transitionWidthRatio) < b)
        {
            hi *= 2.0;
        }

        for (int i = 0; i < 56; i++)
        {
            double mid = 0.5 * (lo + hi);
            double rMid = ComputeRadius(a + mid, rho, a, transitionWidthRatio);
            if (rMid < b) lo = mid;
            else hi = mid;
        }

        return 0.5 * (lo + hi);
    }

    /// <summary>
    /// Integra F(u0; b) = int_{u0}^{inf} b / (r(a+u) * sqrt(r(a+u)^2 - b^2)) du con RK4
    /// usando sostituzione regolare u = u0 + s^2 vicino alla eventuale singolarità al punto di inversione,
    /// sostituzione logaritmica sul tratto intermedio e coda analitica asin(b/r(U_max)).
    /// </summary>
    public static double IntegrateTail(double u0, double b, double rho, double a, double transitionWidthRatio)
    {
        if (b <= 1e-12) return 0.0;

        double uMax = TailCutoffRadiusMultiplier * rho;
        double rAtUMax = ComputeRadius(a + uMax, rho, a, transitionWidthRatio);
        double analyticTail = Math.Asin(Math.Min(1.0, b / rAtUMax));

        if (u0 >= uMax)
        {
            rAtUMax = ComputeRadius(a + u0, rho, a, transitionWidthRatio);
            return Math.Asin(Math.Min(1.0, b / rAtUMax));
        }

        double uMid = Math.Min(uMax, u0 + 8.0 * rho);
        double integralNear = IntegrateNearSegmentRK4(u0, uMid, b, rho, a, transitionWidthRatio, 32);
        double integralFar = 0.0;
        if (uMid < uMax)
        {
            integralFar = IntegrateLogSegmentRK4(uMid, uMax, b, rho, a, transitionWidthRatio, 32);
        }

        return integralNear + integralFar + analyticTail;
    }

    private static double IntegrateNearSegmentRK4(double u0, double u1, double b, double rho, double a, double transitionWidthRatio, int steps)
    {
        double span = u1 - u0;
        if (span <= 0.0) return 0.0;

        double sMax = Math.Sqrt(span);
        double h = sMax / steps;
        double acc = 0.0;

        // Controllo se u0 è praticamente il punto di inversione (r(a+u0) == b)
        double r0 = ComputeRadius(a + u0, rho, a, transitionWidthRatio);
        double rPrime0 = ComputeRadiusDerivative(u0, transitionWidthRatio);
        double limitAtZero = (Math.Abs(r0 - b) < 1e-8 * rho && rPrime0 > 1e-9)
            ? Math.Sqrt(2.0 / (b * rPrime0))
            : -1.0;

        double EvalS(double s)
        {
            if (s <= 1e-12)
            {
                if (limitAtZero >= 0.0) return limitAtZero;
                double diff0 = Math.Max(1e-12 * rho * rho, r0 * r0 - b * b);
                return 0.0; // s = 0 con r(u0) > b ha integrando esattamente 0 perché du = 2s ds
            }

            double u = u0 + s * s;
            double r = ComputeRadius(a + u, rho, a, transitionWidthRatio);
            double rad = r * r - b * b;
            if (rad <= 1e-14 * rho * rho)
            {
                double rp = ComputeRadiusDerivative(u, transitionWidthRatio);
                return rp > 1e-9 ? Math.Sqrt(2.0 / (b * rp)) : 0.0;
            }
            return (2.0 * s * b) / (r * Math.Sqrt(rad));
        }

        for (int i = 0; i < steps; i++)
        {
            double s = i * h;
            double k1 = EvalS(s);
            double k2 = EvalS(s + 0.5 * h);
            double k3 = EvalS(s + 0.5 * h);
            double k4 = EvalS(s + h);
            acc += (h / 6.0) * (k1 + 2.0 * k2 + 2.0 * k3 + k4);
        }

        return acc;
    }

    private static double IntegrateLogSegmentRK4(double u0, double u1, double b, double rho, double a, double transitionWidthRatio, int steps)
    {
        if (u1 <= u0) return 0.0;

        double t0 = Math.Log(1.0 + u0 / rho);
        double t1 = Math.Log(1.0 + u1 / rho);
        double h = (t1 - t0) / steps;
        double acc = 0.0;

        double EvalTau(double tau)
        {
            double u = rho * (Math.Exp(tau) - 1.0);
            double r = ComputeRadius(a + u, rho, a, transitionWidthRatio);
            double rad = Math.Max(1e-14 * rho * rho, r * r - b * b);
            double duDtau = u + rho;
            return (duDtau * b) / (r * Math.Sqrt(rad));
        }

        for (int i = 0; i < steps; i++)
        {
            double tau = t0 + i * h;
            double k1 = EvalTau(tau);
            double k2 = EvalTau(tau + 0.5 * h);
            double k3 = EvalTau(tau + 0.5 * h);
            double k4 = EvalTau(tau + h);
            acc += (h / 6.0) * (k1 + 2.0 * k2 + 2.0 * k3 + k4);
        }

        return acc;
    }

    /// <summary>
    /// Valuta la geodetica completa per (l_cam, psi) rispettando esattamente la simmetria l <-> -l, psi <-> PI - psi.
    /// </summary>
    public static GeodesicSample EvaluateGeodesic(
        double lCam,
        double psi,
        double rho = DefaultThroatRadiusRatio,
        double a = DefaultNeckHalfLengthRatio,
        double transitionWidthRatio = DefaultTransitionWidthRatio)
    {
        psi = Math.Max(0.0, Math.Min(Math.PI, psi));

        if (lCam > 0.0)
        {
            GeodesicSample mirrored = EvaluateGeodesic(-lCam, Math.PI - psi, rho, a, transitionWidthRatio);
            double thetaSym = Math.PI - mirrored.ThetaOut;
            double maskSym = 1.0 - mirrored.UniverseMask;
            return new GeodesicSample(thetaSym, maskSym, mirrored.DeltaPhi, mirrored.ImpactParameterB, mirrored.Redshift);
        }

        double rCam = ComputeRadius(lCam, rho, a, transitionWidthRatio);
        double b = rCam * Math.Sin(psi);

        if (psi <= 1e-6)
        {
            return new GeodesicSample(0.0, 1.0, 0.0, 0.0, ComputeRedshiftFactor(lCam, 0.0, rho, a, transitionWidthRatio));
        }
        if (psi >= Math.PI - 1e-6)
        {
            return new GeodesicSample(Math.PI, 0.0, 0.0, 0.0, ComputeRedshiftFactor(lCam, 0.0, rho, a, transitionWidthRatio));
        }

        double deltaPhi;
        double universeMask;
        double thetaOut;

        if (lCam >= -a)
        {
            // Camera dentro o sul bordo A del collo cilindrico (r(l) == rho)
            if (Math.Abs(psi - 0.5 * Math.PI) < 1e-5 || b >= rho * (1.0 - 1e-7))
            {
                bool forwardSide = psi <= 0.5 * Math.PI;
                deltaPhi = MaxEncodedThetaRadians;
                universeMask = forwardSide ? 1.0 : 0.0;
                thetaOut = forwardSide ? deltaPhi : (Math.PI - deltaPhi);
                return new GeodesicSample(thetaOut, universeMask, deltaPhi, b, ComputeRedshiftFactor(lCam, b, rho, a, transitionWidthRatio));
            }

            double denom = rho * Math.Sqrt(Math.Max(1e-12 * rho * rho, rho * rho - b * b));
            double tail0 = IntegrateTail(0.0, b, rho, a, transitionWidthRatio);

            if (psi < 0.5 * Math.PI)
            {
                double neckDist = a - lCam;
                deltaPhi = (neckDist * b) / denom + tail0;
                universeMask = 1.0;
                thetaOut = deltaPhi;
            }
            else
            {
                double neckDist = lCam + a;
                deltaPhi = (neckDist * b) / denom + tail0;
                universeMask = 0.0;
                thetaOut = Math.PI - deltaPhi;
            }
        }
        else
        {
            // Camera sul lato Universo A (l_cam < -a)
            double uCam = -lCam - a;
            if (psi >= 0.5 * Math.PI)
            {
                deltaPhi = IntegrateTail(uCam, b, rho, a, transitionWidthRatio);
                universeMask = 0.0;
                thetaOut = Math.PI - deltaPhi;
            }
            else if (b < rho * (1.0 - 1e-7))
            {
                double tail0 = IntegrateTail(0.0, b, rho, a, transitionWidthRatio);
                double tailCam = IntegrateTail(uCam, b, rho, a, transitionWidthRatio);
                double denom = rho * Math.Sqrt(Math.Max(1e-12 * rho * rho, rho * rho - b * b));
                double neck = (2.0 * a * b) / denom;
                deltaPhi = 2.0 * tail0 - tailCam + neck;
                universeMask = 1.0;
                thetaOut = deltaPhi;
            }
            else if (b <= rho * (1.0 + 1e-7))
            {
                deltaPhi = MaxEncodedThetaRadians;
                universeMask = 0.0;
                thetaOut = Math.PI - deltaPhi;
            }
            else
            {
                double uTurn = FindTurningOffsetU(b, rho, a, transitionWidthRatio);
                double tailTurn = IntegrateTail(uTurn, b, rho, a, transitionWidthRatio);
                double tailCam = IntegrateTail(uCam, b, rho, a, transitionWidthRatio);
                deltaPhi = 2.0 * tailTurn - tailCam;
                universeMask = 0.0;
                thetaOut = Math.PI - deltaPhi;
            }
        }

        double clampedTheta = Math.Max(-MaxEncodedThetaRadians, Math.Min(MaxEncodedThetaRadians, thetaOut));
        double redshift = ComputeRedshiftFactor(lCam, b, rho, a, transitionWidthRatio);
        return new GeodesicSample(clampedTheta, universeMask, deltaPhi, b, redshift);
    }

    private static double ComputeRedshiftFactor(double lCam, double b, double rho, double a, double transitionWidthRatio)
    {
        double throatFactor = Math.Exp(- (lCam * lCam) / Math.Max(0.25, (a + transitionWidthRatio) * (a + transitionWidthRatio)));
        double photonProx = Math.Exp(-Math.Pow((b - rho) / Math.Max(0.05, 0.14 * rho), 2.0));
        return 1.0 + 0.12 * throatFactor + 0.28 * photonProx;
    }

    /// <summary>
    /// Calcola i dati grezzi RGBA (width * height) della LUT geodetica 2D sfruttando la simmetria esatta l <-> -l.
    /// Canale R = deltaPhi continuo (>= 0, senza discontinuità tra Universo A/B);
    /// Canale G = universeMask (0 = Universo A, 1 = Universo B);
    /// Canale B = causticWeight normalizzato [0..1];
    /// Canale A = redshift/luminanza relativistica.
    /// </summary>
    public static Color[] GenerateLutPixels(
        int width = 512,
        int height = 512,
        float throatRadiusRatio = DefaultThroatRadiusRatio,
        float neckHalfLengthRatio = DefaultNeckHalfLengthRatio,
        float transitionWidthRatio = DefaultTransitionWidthRatio,
        float maxCameraL = DefaultMaxCameraL,
        float linearRegionL = DefaultLinearRegionL)
    {
        width = Mathf.Clamp(width, 32, 1024);
        height = Mathf.Clamp(height, 32, 1024);

        Color[] pixels = new Color[width * height];
        double[] deltaCol = new double[height];
        double[] maskCol = new double[height];
        double[] redCol = new double[height];
        double dPsi = Math.PI / Math.Max(1, height - 1);

        int halfWidth = (width + 1) / 2;

        for (int ix = 0; ix < halfWidth; ix++)
        {
            float u = width > 1 ? (float)ix / (width - 1) : 0.5f;
            double lCam = LutUToCameraL(u, maxCameraL, linearRegionL);

            for (int iy = 0; iy < height; iy++)
            {
                double psi = iy * dPsi;
                GeodesicSample s = EvaluateGeodesic(lCam, psi, throatRadiusRatio, neckHalfLengthRatio, transitionWidthRatio);
                deltaCol[iy] = Math.Max(0.0, Math.Min(MaxEncodedThetaRadians, s.DeltaPhi));
                maskCol[iy] = s.UniverseMask;
                redCol[iy] = s.Redshift;
            }

            int mirrorIx = (width - 1) - ix;
            for (int iy = 0; iy < height; iy++)
            {
                double grad = ComputeNormalizedCausticGradient(deltaCol, maskCol, iy, height, dPsi);
                pixels[iy * width + ix] = new Color(
                    (float)deltaCol[iy],
                    (float)maskCol[iy],
                    (float)grad,
                    (float)redCol[iy]
                );

                if (mirrorIx != ix)
                {
                    int mirrorIy = (height - 1) - iy;
                    // Simmetria esatta: deltaPhi(+l, psi) == deltaPhi(-l, PI - psi), mask(+l, psi) == 1 - mask(-l, PI - psi)
                    double symDelta = deltaCol[mirrorIy];
                    double symMask = 1.0 - maskCol[mirrorIy];
                    double symGrad = ComputeNormalizedCausticGradient(deltaCol, maskCol, mirrorIy, height, dPsi);
                    pixels[iy * width + mirrorIx] = new Color(
                        (float)symDelta,
                        (float)symMask,
                        (float)symGrad,
                        (float)redCol[mirrorIy]
                    );
                }
            }
        }

        return pixels;
    }

    private static double ComputeNormalizedCausticGradient(double[] deltaCol, double[] maskCol, int iy, int height, double dPsi)
    {
        int prev = Math.Max(0, iy - 1);
        int next = Math.Min(height - 1, iy + 1);
        bool samePrev = Math.Abs(maskCol[prev] - maskCol[iy]) < 0.5;
        bool sameNext = Math.Abs(maskCol[next] - maskCol[iy]) < 0.5;

        double dThetaDPsi;
        if (samePrev && sameNext && next != prev)
        {
            dThetaDPsi = Math.Abs(deltaCol[next] - deltaCol[prev]) / ((next - prev) * dPsi);
        }
        else if (samePrev && prev != iy)
        {
            dThetaDPsi = Math.Abs(deltaCol[iy] - deltaCol[prev]) / dPsi;
        }
        else if (sameNext && next != iy)
        {
            dThetaDPsi = Math.Abs(deltaCol[next] - deltaCol[iy]) / dPsi;
        }
        else
        {
            dThetaDPsi = MaxCausticGradient;
        }

        // Sul bordo caustico tra i due universi manteniamo gradiente elevato per dispersione/glow
        if (!samePrev || !sameNext)
        {
            dThetaDPsi = Math.Max(dThetaDPsi, MaxCausticGradient * 0.85);
        }

        // Sottraiamo la pendenza unitaria di spazio piatto (|d(deltaPhi)/dpsi| = 1) così nello spazio piatto caustic = 0
        double excess = Math.Max(0.0, dThetaDPsi - 1.05);
        return Math.Min(1.0, excess / MaxCausticGradient);
    }

    public static bool IsLutTextureCompatible(Texture2D lut)
    {
        if (lut == null || lut.width < 32 || lut.height < 32)
        {
            return false;
        }

        if (lut.isReadable)
        {
            // A u=0 (l=-maxL) e v=1 (psi=PI): nella codifica continua R=deltaPhi vale ~0.0,
            // mentre nella vecchia codifica discontinua R=thetaOut valeva PI (~3.1416).
            Color corner = lut.GetPixel(0, lut.height - 1);
            if (corner.r > 0.5f)
            {
                return false;
            }

            // Verifica coerenza con la metrica di default corrente (es. porta sferica a=0 vs vecchio collo a=1.8)
            if (lut.width >= 64 && lut.height >= 64)
            {
                int midX = (lut.width - 1) / 2;
                int qY = (lut.height - 1) / 4;
                float u = (float)midX / (lut.width - 1);
                double lCam = LutUToCameraL(u);
                double psi = (double)qY * Math.PI / (lut.height - 1);
                double expectedDelta = EvaluateGeodesic(lCam, psi).DeltaPhi;
                Color sample = lut.GetPixel(midX, qY);
                if (Math.Abs(sample.r - expectedDelta) > 0.35)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Costruisce la Texture2D RGBAHalf pronta per il campionamento su GPU mobile/desktop.
    /// </summary>
    public static Texture2D BakeLutTexture(
        int width = 512,
        int height = 512,
        float throatRadiusRatio = DefaultThroatRadiusRatio,
        float neckHalfLengthRatio = DefaultNeckHalfLengthRatio,
        float transitionWidthRatio = DefaultTransitionWidthRatio,
        float maxCameraL = DefaultMaxCameraL,
        float linearRegionL = DefaultLinearRegionL)
    {
        Color[] pixels = GenerateLutPixels(
            width, height,
            throatRadiusRatio, neckHalfLengthRatio, transitionWidthRatio,
            maxCameraL, linearRegionL);

        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBAHalf, mipChain: false, linear: true);
        tex.name = $"WormholeGeodesicLUT_{width}x{height}";
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 0;
        tex.SetPixels(pixels);
        tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        return tex;
    }

    /// <summary>
    /// Carica la LUT pre-calcolata da Resources oppure ne genera una a runtime se assente/obsoleta.
    /// </summary>
    public static Texture2D LoadOrCreateRuntimeLut(
        float neckHalfLengthRatio = DefaultNeckHalfLengthRatio,
        float transitionWidthRatio = DefaultTransitionWidthRatio)
    {
        if (Mathf.Approximately(neckHalfLengthRatio, DefaultNeckHalfLengthRatio) &&
            Mathf.Approximately(transitionWidthRatio, DefaultTransitionWidthRatio))
        {
            Texture2D prebaked = Resources.Load<Texture2D>(DefaultLutResourcesPath);
            if (IsLutTextureCompatible(prebaked))
            {
                prebaked.filterMode = FilterMode.Bilinear;
                prebaked.wrapMode = TextureWrapMode.Clamp;
                return prebaked;
            }
        }

        if (_runtimeFallbackLut == null ||
            !Mathf.Approximately(_cachedFallbackNeckRatio, neckHalfLengthRatio) ||
            !Mathf.Approximately(_cachedFallbackTransitionRatio, transitionWidthRatio))
        {
            ReleaseRuntimeFallbackLut();
            _runtimeFallbackLut = BakeLutTexture(
                256, 256,
                DefaultThroatRadiusRatio,
                neckHalfLengthRatio,
                transitionWidthRatio);
            _cachedFallbackNeckRatio = neckHalfLengthRatio;
            _cachedFallbackTransitionRatio = transitionWidthRatio;
        }
        return _runtimeFallbackLut;
    }

    public static void ReleaseRuntimeFallbackLut()
    {
        if (_runtimeFallbackLut != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(_runtimeFallbackLut);
            else UnityEngine.Object.DestroyImmediate(_runtimeFallbackLut);
            _runtimeFallbackLut = null;
        }
        _cachedFallbackNeckRatio = float.NaN;
        _cachedFallbackTransitionRatio = float.NaN;
    }
}
