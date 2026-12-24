// --- File: _Scripts/Procedural/OrbitalRingMeshBuilder.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Genera le mesh procedurali (leggere, con normali/UV/tangenti pulite):
/// - Anello 1 (Stadi 1-18): archi squadrati puliti da 20° (r = 1.30..1.35, y = ±0.05) con giunti e luci
///   a doppia intensità (Submesh 0 = scafo, 1 = luce interna intensa verso il pianeta, 2 = luce soffusa altre 3 facce).
/// - Anello 2 (Stadi 19-36): 3 strati modulari da 60° a r ≈ 2.18 (indipendente, esterno alle sfere Liv. 5),
///   anch'essi con luce interna intensa e luce soffusa sulle altre 3 facce.
/// - Anello 3 (Stadi 37-40): archi di campo semi-trasparenti da 90° a r ≈ 2.38 (1 submesh).
/// - Cantieri mobili (destro e sinistro speculari): tralicci aerei sfalsati con faretti rossi compatti (2 submesh).
/// </summary>
public static class OrbitalRingMeshBuilder
{
    private sealed class DualSubmeshData
    {
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> norms = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> trisHull = new List<int>();
        public readonly List<int> trisLight = new List<int>();
        public readonly List<int> trisSoftLight = new List<int>();

        public List<int> GetTris(int submesh)
        {
            if (submesh == 0) return trisHull;
            if (submesh == 1) return trisLight;
            return trisSoftLight;
        }

        public void AddQuad(
            Vector3 v00, Vector3 v10, Vector3 v11, Vector3 v01,
            Vector3 n00, Vector3 n10, Vector3 n11, Vector3 n01,
            Vector2 uv00, Vector2 uv10, Vector2 uv11, Vector2 uv01,
            int submesh)
        {
            int b = verts.Count;
            verts.Add(v00);
            verts.Add(v10);
            verts.Add(v11);
            verts.Add(v01);

            norms.Add(n00);
            norms.Add(n10);
            norms.Add(n11);
            norms.Add(n01);

            uvs.Add(uv00);
            uvs.Add(uv10);
            uvs.Add(uv11);
            uvs.Add(uv01);

            List<int> t = GetTris(submesh);
            t.Add(b);
            t.Add(b + 1);
            t.Add(b + 2);
            t.Add(b);
            t.Add(b + 2);
            t.Add(b + 3);
        }

        public void AddFlatQuad(
            Vector3 v00, Vector3 v10, Vector3 v11, Vector3 v01,
            Vector2 uv00, Vector2 uv10, Vector2 uv11, Vector2 uv01,
            int submesh)
        {
            Vector3 n = Vector3.Cross(v10 - v00, v11 - v00);
            if (n.sqrMagnitude < 1e-12f)
            {
                n = Vector3.Cross(v11 - v00, v01 - v00);
            }
            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
            AddQuad(v00, v10, v11, v01, n, n, n, n, uv00, uv10, uv11, uv01, submesh);
        }

        public Mesh ToMesh(string meshName, int submeshCount = 2)
        {
            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);

            if (submeshCount >= 3 && trisSoftLight.Count > 0)
            {
                mesh.subMeshCount = 3;
                mesh.SetTriangles(trisHull, 0);
                mesh.SetTriangles(trisLight, 1);
                mesh.SetTriangles(trisSoftLight, 2);
            }
            else if (submeshCount >= 2 && trisLight.Count > 0)
            {
                mesh.subMeshCount = 2;
                mesh.SetTriangles(trisHull, 0);
                mesh.SetTriangles(trisLight, 1);
            }
            else
            {
                mesh.subMeshCount = 1;
                mesh.SetTriangles(trisHull, 0);
            }

            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    /// <summary>
    /// Convenzione angolare identica a OrbitalSphereRingLayout:
    /// 0° = +Z (Ore 12), avanzamento orario verso +X (90° = Ore 3).
    /// </summary>
    public static Vector3 RadialDir(float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
    }

    /// <summary>
    /// Tangente oraria unitaria nel piano XZ corrispondente a RadialDir.
    /// </summary>
    public static Vector3 TangentDir(float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
    }

    // -------------------------------------------------------------------------
    // ANELLO 1 (Stadi 1-18): segmento squadrato pulito da 20° con giunti e luci
    // -------------------------------------------------------------------------
    public static Mesh CreateRing1SegmentMesh(
        float innerRadius = 1.30f,
        float outerRadius = 1.35f,
        float height = 0.10f,
        float arcDeg = 20f,
        int arcSteps = 8)
    {
        var data = new DualSubmeshData();
        int steps = Mathf.Max(4, arcSteps);
        float halfH = height * 0.5f;
        float midR = (innerRadius + outerRadius) * 0.5f;
        float halfW = (outerRadius - innerRadius) * 0.5f;

        // Profilo principale squadrato con smusso minimo (spigoli aerospaziali nitidi)
        Vector2[] hullProfile = MakeBeveledRectProfile(halfW, halfH, bevelX: 0.004f, bevelY: 0.005f);
        AddArcExtrusion(data, midR, 0f, arcDeg, steps, hullProfile, submesh: 0, capStart: true, capEnd: true, uvScaleU: 1.0f, uvScaleV: 1.0f);

        // Collari di giunto alle estremità (0° e 20°) leggermente più spessi
        Vector2[] jointProfile = MakeBeveledRectProfile(halfW + 0.0055f, halfH + 0.0055f, bevelX: 0.003f, bevelY: 0.004f);
        AddArcExtrusion(data, midR, 0f, 1.35f, 1, jointProfile, submesh: 0, capStart: true, capEnd: true, uvScaleU: 0.25f, uvScaleV: 0.5f);
        AddArcExtrusion(data, midR, arcDeg - 1.35f, arcDeg, 1, jointProfile, submesh: 0, capStart: true, capEnd: true, uvScaleU: 0.25f, uvScaleV: 0.5f);

        // Costola centrale discreta per interrompere la piattezza della silhouette
        Vector2[] ribProfile = MakeBeveledRectProfile(halfW + 0.0028f, halfH * 0.34f, bevelX: 0.002f, bevelY: 0.003f);
        AddArcExtrusion(data, midR, 9.35f, 10.65f, 1, ribProfile, submesh: 0, capStart: true, capEnd: true, uvScaleU: 0.2f, uvScaleV: 0.3f);

        // Submesh 1: luce intensa verso l'interno del pianeta (faccia -d)
        // Submesh 2: luce meno intensa/soffusa sulle altre 3 facce (esterna, superiore, inferiore)
        float pad = 0.0018f;
        AddArcStripPair(data, outerRadius + pad, innerRadius - pad, 1.8f, 6.8f, 2, yCenter: 0f, stripHeight: 0.016f, outerSubmesh: 2, innerSubmesh: 1);
        AddArcStripPair(data, outerRadius + pad, innerRadius - pad, 13.2f, 18.2f, 2, yCenter: 0f, stripHeight: 0.016f, outerSubmesh: 2, innerSubmesh: 1);
        AddArcFlatBand(data, midR - halfW * 0.28f, midR + halfW * 0.28f, halfH + pad, 2.2f, 8.6f, 2, faceUp: true, submesh: 2);
        AddArcFlatBand(data, midR - halfW * 0.28f, midR + halfW * 0.28f, -halfH - pad, 2.2f, 8.6f, 2, faceUp: false, submesh: 2);
        AddArcFlatBand(data, midR - halfW * 0.28f, midR + halfW * 0.28f, halfH + pad, 11.4f, 17.8f, 2, faceUp: true, submesh: 2);
        AddArcFlatBand(data, midR - halfW * 0.28f, midR + halfW * 0.28f, -halfH - pad, 11.4f, 17.8f, 2, faceUp: false, submesh: 2);

        // Micro-indicatori luminosi incastonati sui giunti a 0° e 20°
        AddArcStripPair(data, outerRadius + 0.007f, innerRadius - 0.007f, 0.35f, 1.0f, 1, yCenter: 0f, stripHeight: 0.022f, outerSubmesh: 2, innerSubmesh: 1);
        AddArcStripPair(data, outerRadius + 0.007f, innerRadius - 0.007f, arcDeg - 1.0f, arcDeg - 0.35f, 1, yCenter: 0f, stripHeight: 0.022f, outerSubmesh: 2, innerSubmesh: 1);

        return data.ToMesh("OrbitalRing1_Segment_20deg", submeshCount: 3);
    }

    // -------------------------------------------------------------------------
    // ANELLO 2 - STRATO 1 (Stadi 19-24): scafo principale massiccio da 60°
    // -------------------------------------------------------------------------
    public static Mesh CreateRing2HullSegmentMesh(
        float centerRadius = 2.18f,
        float width = 0.10f,
        float height = 0.14f,
        float arcDeg = 60f,
        int arcSteps = 18)
    {
        var data = new DualSubmeshData();
        int steps = Mathf.Max(6, arcSteps);
        float halfW = width * 0.5f;
        float halfH = height * 0.5f;

        // Profilo squadrato a doppio gradino (corazzatura centrale + bordi svasati)
        Vector2[] profile = new Vector2[]
        {
            new Vector2(-halfW * 0.80f, -halfH),
            new Vector2( halfW * 0.80f, -halfH),
            new Vector2( halfW,         -halfH * 0.62f),
            new Vector2( halfW,         -halfH * 0.18f),
            new Vector2( halfW * 0.90f, -halfH * 0.12f),
            new Vector2( halfW * 0.90f,  halfH * 0.12f),
            new Vector2( halfW,          halfH * 0.18f),
            new Vector2( halfW,          halfH * 0.62f),
            new Vector2( halfW * 0.80f,  halfH),
            new Vector2(-halfW * 0.80f,  halfH),
            new Vector2(-halfW,          halfH * 0.62f),
            new Vector2(-halfW,          halfH * 0.18f),
            new Vector2(-halfW * 0.90f,  halfH * 0.12f),
            new Vector2(-halfW * 0.90f, -halfH * 0.12f),
            new Vector2(-halfW,         -halfH * 0.18f),
            new Vector2(-halfW,         -halfH * 0.62f),
        };

        AddArcExtrusion(data, centerRadius, 0f, arcDeg, steps, profile, submesh: 0, capStart: true, capEnd: true, uvScaleU: 2.5f, uvScaleV: 1.0f);

        // Collari di giunto alle estremità e ogni 20° (armonia visiva con Anello 1)
        Vector2[] jointProfile = MakeBeveledRectProfile(halfW + 0.008f, halfH + 0.008f, bevelX: 0.006f, bevelY: 0.008f);
        float[] jointAngles = { 0f, 20f, 40f, arcDeg - 1.4f };
        for (int i = 0; i < jointAngles.Length; i++)
        {
            float a0 = i == 0 ? 0f : (i == jointAngles.Length - 1 ? arcDeg - 1.4f : jointAngles[i] - 0.7f);
            float a1 = i == 0 ? 1.4f : (i == jointAngles.Length - 1 ? arcDeg : jointAngles[i] + 0.7f);
            AddArcExtrusion(data, centerRadius, a0, a1, 1, jointProfile, submesh: 0, capStart: true, capEnd: true, uvScaleU: 0.35f, uvScaleV: 0.6f);
        }

        // Submesh 1: canale interno intenso rivolto al pianeta
        // Submesh 2: canali soffusi su faccia esterna, superiore ed inferiore
        float grooveR_Out = centerRadius + halfW * 0.90f + 0.002f;
        float grooveR_In = centerRadius - halfW * 0.90f - 0.002f;
        for (int s = 0; s < 3; s++)
        {
            float segStart = s * 20f + 1.8f;
            float segEnd = (s + 1) * 20f - 1.8f;
            AddArcStripPair(data, grooveR_Out, grooveR_In, segStart, segEnd, 5, yCenter: 0f, stripHeight: 0.020f, outerSubmesh: 2, innerSubmesh: 1);
            AddArcFlatBand(data, centerRadius - halfW * 0.20f, centerRadius + halfW * 0.20f, halfH + 0.002f, segStart + 1.2f, segEnd - 1.2f, 4, faceUp: true, submesh: 2);
            AddArcFlatBand(data, centerRadius - halfW * 0.20f, centerRadius + halfW * 0.20f, -halfH - 0.002f, segStart + 1.2f, segEnd - 1.2f, 4, faceUp: false, submesh: 2);
        }

        return data.ToMesh("OrbitalRing2_Hull_60deg", submeshCount: 3);
    }

    // -------------------------------------------------------------------------
    // ANELLO 2 - STRATO 2 (Stadi 25-30): collari/bobine al plasma + canale HDR
    // -------------------------------------------------------------------------
    public static Mesh CreateRing2PlasmaCoilSegmentMesh(
        float centerRadius = 2.18f,
        float hullWidth = 0.10f,
        float hullHeight = 0.14f,
        float arcDeg = 60f)
    {
        var data = new DualSubmeshData();
        float halfW = hullWidth * 0.5f;
        float halfH = hullHeight * 0.5f;

        // 3 bobine/collari pesanti centrati a 10°, 30°, 50°
        float[] coilCenters = { arcDeg / 6f, arcDeg * 0.5f, arcDeg * (5f / 6f) };
        float coilArc = 4.6f;

        Vector2[] collarOuter = MakeBeveledRectProfile(halfW + 0.032f, halfH + 0.034f, bevelX: 0.014f, bevelY: 0.016f);
        Vector2[] plasmaRingProfile = MakeBeveledRectProfile(halfW + 0.024f, halfH + 0.024f, bevelX: 0.010f, bevelY: 0.010f);

        for (int i = 0; i < coilCenters.Length; i++)
        {
            float c = coilCenters[i];
            // Coppia di flange strutturali attorno al nucleo al plasma
            AddArcExtrusion(data, centerRadius, c - coilArc * 0.5f, c - coilArc * 0.16f, 2, collarOuter, submesh: 0, capStart: true, capEnd: true, uvScaleU: 0.4f, uvScaleV: 0.8f);
            AddArcExtrusion(data, centerRadius, c + coilArc * 0.16f, c + coilArc * 0.5f, 2, collarOuter, submesh: 0, capStart: true, capEnd: true, uvScaleU: 0.4f, uvScaleV: 0.8f);

            // Nucleo luminoso HDR al plasma incastonato tra le flange (interno intenso = submesh 1, altre 3 facce = submesh 2)
            AddArcExtrusion(data, centerRadius, c - coilArc * 0.18f, c + coilArc * 0.18f, 1, plasmaRingProfile, submesh: 2, capStart: true, capEnd: true, uvScaleU: 0.25f, uvScaleV: 0.5f, splitLightByRadialFace: true);
        }

        // Twin binari continui di plasma HDR (interno intenso = 1, esterno soffuso = 2)
        float railOutR = centerRadius + halfW + 0.016f;
        float railInR = centerRadius - halfW - 0.016f;
        AddArcStripPair(data, railOutR, railInR, 0.3f, arcDeg - 0.3f, 12, yCenter: 0f, stripHeight: 0.024f, outerSubmesh: 2, innerSubmesh: 1);

        // Sottili condotti strutturali sopra/sotto le guide di plasma
        Vector2[] conduitProfile = MakeBeveledRectProfile(0.010f, 0.008f, bevelX: 0.002f, bevelY: 0.002f);
        AddArcExtrusion(data, centerRadius + halfW + 0.014f, 0f, arcDeg, 12, ShiftProfileY(conduitProfile, 0.028f), submesh: 0, capStart: true, capEnd: true, uvScaleU: 1.5f, uvScaleV: 0.4f);
        AddArcExtrusion(data, centerRadius + halfW + 0.014f, 0f, arcDeg, 12, ShiftProfileY(conduitProfile, -0.028f), submesh: 0, capStart: true, capEnd: true, uvScaleU: 1.5f, uvScaleV: 0.4f);
        AddArcExtrusion(data, centerRadius - halfW - 0.014f, 0f, arcDeg, 12, ShiftProfileY(conduitProfile, 0.028f), submesh: 0, capStart: true, capEnd: true, uvScaleU: 1.5f, uvScaleV: 0.4f);
        AddArcExtrusion(data, centerRadius - halfW - 0.014f, 0f, arcDeg, 12, ShiftProfileY(conduitProfile, -0.028f), submesh: 0, capStart: true, capEnd: true, uvScaleU: 1.5f, uvScaleV: 0.4f);

        return data.ToMesh("OrbitalRing2_PlasmaCoils_60deg", submeshCount: 3);
    }

    // -------------------------------------------------------------------------
    // ANELLO 2 - STRATO 3 (Stadi 31-36): vele/radiatori verticali + accenti viola
    // -------------------------------------------------------------------------
    public static Mesh CreateRing2VanesSegmentMesh(
        float centerRadius = 2.18f,
        float hullHeight = 0.14f,
        float arcDeg = 60f)
    {
        var data = new DualSubmeshData();
        float baseOffsetY = hullHeight * 0.5f + 0.006f;

        // 3 coppie simmetriche di alette verticali (sopra e sotto) ai gradi 10°, 30°, 50°
        float[] vaneCenters = { arcDeg / 6f, arcDeg * 0.5f, arcDeg * (5f / 6f) };
        for (int i = 0; i < vaneCenters.Length; i++)
        {
            float c = vaneCenters[i];
            bool isCentralNode = (i == 1);
            float vaneArc = isCentralNode ? 4.4f : 3.2f;
            float vaneTopY = isCentralNode ? (baseOffsetY + 0.165f) : (baseOffsetY + 0.125f);
            float vaneRadHalf = isCentralNode ? 0.048f : 0.036f;

            // Aletta superiore (+Y) e inferiore (-Y)
            AddVerticalFinPair(data, centerRadius, c, vaneArc, baseOffsetY, vaneTopY, vaneRadHalf, isCentralNode);
        }

        // Strisce viola soffuse longitudinali sul bordo superiore ed inferiore del blocco da 60°
        AddArcFlatBand(data, centerRadius - 0.012f, centerRadius + 0.012f, baseOffsetY + 0.008f, 1.5f, arcDeg - 1.5f, 12, faceUp: true, submesh: 2);
        AddArcFlatBand(data, centerRadius - 0.012f, centerRadius + 0.012f, -baseOffsetY - 0.008f, 1.5f, arcDeg - 1.5f, 12, faceUp: false, submesh: 2);

        return data.ToMesh("OrbitalRing2_Vanes_60deg", submeshCount: 3);
    }

    // -------------------------------------------------------------------------
    // ANELLO 3 (Stadi 37-40): archi di campo semi-trasparenti da 90° (r ≈ 2.38)
    // -------------------------------------------------------------------------
    public static Mesh CreateRing3FieldArcMesh(
        float centerRadius = 2.38f,
        float width = 0.075f,
        float height = 0.055f,
        float arcDeg = 90f,
        int arcSteps = 28)
    {
        var data = new DualSubmeshData();
        int steps = Mathf.Max(12, arcSteps);
        float halfW = width * 0.5f;
        float halfH = height * 0.5f;

        // Profilo a losanga/lente aerodinamica morbida (ottima per Fresnel glass glow!)
        Vector2[] profile = new Vector2[]
        {
            new Vector2(-halfW,          0f),
            new Vector2(-halfW * 0.45f, -halfH * 0.78f),
            new Vector2( 0f,            -halfH),
            new Vector2( halfW * 0.45f, -halfH * 0.78f),
            new Vector2( halfW,          0f),
            new Vector2( halfW * 0.45f,  halfH * 0.78f),
            new Vector2( 0f,             halfH),
            new Vector2(-halfW * 0.45f,  halfH * 0.78f),
        };

        AddArcExtrusion(data, centerRadius, 0.35f, arcDeg - 0.35f, steps, profile, submesh: 0, capStart: true, capEnd: true, uvScaleU: 2.0f, uvScaleV: 1.0f);
        return data.ToMesh("OrbitalRing3_FieldArc_90deg", submeshCount: 1);
    }

    // -------------------------------------------------------------------------
    // CANTIERE MOBILE (tralicci aperti SFALSATI che proseguono lungo l'anello)
    // Si ancora al bordo 0° della sezione costruita e si estende in modo dinamico
    // verso +arcSpanDeg (extendClockwise=true) o -arcSpanDeg (extendClockwise=false).
    // -------------------------------------------------------------------------
    public static Mesh CreateConstructionGantryMesh(
        float innerRadius,
        float outerRadius,
        float hullHeight,
        float arcSpanDeg = 9.8f,
        int bays = 4,
        bool extendClockwise = true)
    {
        var data = new DualSubmeshData();
        int bayCount = Mathf.Max(2, bays);
        float dirSign = extendClockwise ? 1f : -1f;
        float halfH = hullHeight * 0.5f;

        // Traliccio a filo (leggermente incassato) rispetto alla sagoma dell'anello
        float insetR = Mathf.Min(0.002f, (outerRadius - innerRadius) * 0.08f);
        float insetY = Mathf.Min(0.003f, halfH * 0.08f);
        float outerRailR = outerRadius - insetR;
        float innerRailR = innerRadius + insetR;
        float topY = halfH - insetY;
        float botY = -halfH + insetY;
        float midR = (innerRailR + outerRailR) * 0.5f;

        // Spessore snello dei correnti longitudinali e dei puntoni del traliccio
        float chordThick = 0.0055f;
        float strutThick = 0.0040f;
        Vector2[] railProfile = MakeBeveledRectProfile(chordThick * 0.5f, chordThick * 0.5f, bevelX: 0.0008f, bevelY: 0.0008f);

        // Lunghezze sfalsate dei 4 correnti (effetto cantiere in avanzamento dinamico)
        float lenOuterTop = arcSpanDeg * 0.56f;
        float lenInnerBot = arcSpanDeg * 0.72f;
        float lenInnerTop = arcSpanDeg * 0.86f;
        float lenOuterBot = arcSpanDeg * 1.00f;

        AddSignedChord(data, outerRailR, topY, lenOuterTop, dirSign, Mathf.Max(2, Mathf.RoundToInt(bayCount * 1.2f)), railProfile);
        AddSignedChord(data, outerRailR, botY, lenOuterBot, dirSign, Mathf.Max(3, bayCount * 2), railProfile);
        AddSignedChord(data, innerRailR, topY, lenInnerTop, dirSign, Mathf.Max(3, Mathf.RoundToInt(bayCount * 1.7f)), railProfile);
        AddSignedChord(data, innerRailR, botY, lenInnerBot, dirSign, Mathf.Max(3, Mathf.RoundToInt(bayCount * 1.4f)), railProfile);

        // Telai trasversali e diagonali presenti solo fin dove arrivano i correnti collegati
        float bayStepLen = arcSpanDeg / bayCount;
        const float eps = 0.05f;

        for (int i = 0; i <= bayCount; i++)
        {
            float dist = i * bayStepLen;
            float a = dirSign * dist;
            Vector3 d = RadialDir(a);
            Vector3 t = TangentDir(a);

            bool hasOT = lenOuterTop >= dist - eps;
            bool hasOB = lenOuterBot >= dist - eps;
            bool hasIT = lenInnerTop >= dist - eps;
            bool hasIB = lenInnerBot >= dist - eps;

            if (hasOT && hasOB)
                AddOrientedBox(data, d * outerRailR, d, Vector3.up, t, strutThick, topY - botY, strutThick, submesh: 0);
            if (hasIT && hasIB)
                AddOrientedBox(data, d * innerRailR, d, Vector3.up, t, strutThick, topY - botY, strutThick, submesh: 0);
            if (hasOT && hasIT)
                AddOrientedBox(data, d * midR + Vector3.up * topY, d, Vector3.up, t, outerRailR - innerRailR, strutThick, strutThick, submesh: 0);
            if (hasOB && hasIB)
                AddOrientedBox(data, d * midR + Vector3.up * botY, d, Vector3.up, t, outerRailR - innerRailR, strutThick, strutThick, submesh: 0);

            if (i < bayCount)
            {
                float distNext = (i + 1) * bayStepLen;
                bool flip = (i & 1) == 1;

                TryAddFaceDiagonal(data, outerRailR, topY, outerRailR, botY, dist, distNext, lenOuterTop, lenOuterBot, dirSign, flip, strutThick);
                TryAddFaceDiagonal(data, innerRailR, topY, innerRailR, botY, dist, distNext, lenInnerTop, lenInnerBot, dirSign, !flip, strutThick);
                TryAddFaceDiagonal(data, outerRailR, topY, innerRailR, topY, dist, distNext, lenOuterTop, lenInnerTop, dirSign, !flip, strutThick);
                TryAddFaceDiagonal(data, outerRailR, botY, innerRailR, botY, dist, distNext, lenOuterBot, lenInnerBot, dirSign, flip, strutThick);
            }
        }

        // Luci rosse compatte (ridotte del 50%: 0.0065) sulle 4 punte sfalsate attive + 2 sul bordo di attacco 0°
        const float beaconS = 0.0065f;
        AddTipBeacon(data, outerRailR, topY, dirSign * lenOuterTop, beaconS);
        AddTipBeacon(data, outerRailR, botY, dirSign * lenOuterBot, beaconS);
        AddTipBeacon(data, innerRailR, topY, dirSign * lenInnerTop, beaconS);
        AddTipBeacon(data, innerRailR, botY, dirSign * lenInnerBot, beaconS);
        AddTipBeacon(data, outerRailR, topY, 0f, beaconS);
        AddTipBeacon(data, outerRailR, botY, 0f, beaconS);

        string sideLabel = extendClockwise ? "R" : "L";
        return data.ToMesh($"OrbitalRing_Gantry_{sideLabel}_R{midR:F2}", submeshCount: 2);
    }

    private static void AddSignedChord(
        DualSubmeshData data,
        float radius,
        float yOffset,
        float lengthDeg,
        float dirSign,
        int steps,
        Vector2[] railProfile)
    {
        float end = dirSign * lengthDeg;
        float a0 = Mathf.Min(0f, end);
        float a1 = Mathf.Max(0f, end);
        AddArcExtrusion(data, radius, a0, a1, steps, ShiftProfileY(railProfile, yOffset), submesh: 0, capStart: true, capEnd: true, uvScaleU: 0.6f, uvScaleV: 0.2f);
    }

    private static void TryAddFaceDiagonal(
        DualSubmeshData data,
        float rA, float yA,
        float rB, float yB,
        float dist0, float dist1,
        float lenA, float lenB,
        float dirSign,
        bool flip,
        float thickness)
    {
        float minLen = Mathf.Min(lenA, lenB);
        if (minLen <= dist0 + 0.1f) return;

        float usableEnd = Mathf.Min(dist1, minLen);
        if (usableEnd - dist0 < 0.35f) return;

        Vector3 d0 = RadialDir(dirSign * dist0);
        Vector3 d1 = RadialDir(dirSign * usableEnd);
        Vector3 pStart = d0 * (flip ? rB : rA) + Vector3.up * (flip ? yB : yA);
        Vector3 pEnd = d1 * (flip ? rA : rB) + Vector3.up * (flip ? yA : yB);
        AddStrut(data, pStart, pEnd, thickness, submesh: 0);
    }

    private static void AddTipBeacon(DualSubmeshData data, float radius, float yOffset, float angleDeg, float size)
    {
        Vector3 d = RadialDir(angleDeg);
        Vector3 t = TangentDir(angleDeg);
        AddOrientedBox(data, d * radius + Vector3.up * yOffset, d, Vector3.up, t, size, size, size, submesh: 1);
    }

    // -------------------------------------------------------------------------
    // Helpers geometrici
    // -------------------------------------------------------------------------
    private static Vector2[] MakeBeveledRectProfile(float halfW, float halfH, float bevelX, float bevelY)
    {
        float bx = Mathf.Clamp(bevelX, 0f, halfW * 0.45f);
        float by = Mathf.Clamp(bevelY, 0f, halfH * 0.45f);
        if (bx <= 1e-5f || by <= 1e-5f)
        {
            return new Vector2[]
            {
                new Vector2(-halfW, -halfH),
                new Vector2( halfW, -halfH),
                new Vector2( halfW,  halfH),
                new Vector2(-halfW,  halfH),
            };
        }

        return new Vector2[]
        {
            new Vector2(-halfW + bx, -halfH),
            new Vector2( halfW - bx, -halfH),
            new Vector2( halfW,      -halfH + by),
            new Vector2( halfW,       halfH - by),
            new Vector2( halfW - bx,  halfH),
            new Vector2(-halfW + bx,  halfH),
            new Vector2(-halfW,       halfH - by),
            new Vector2(-halfW,      -halfH + by),
        };
    }

    private static Vector2[] ShiftProfileY(Vector2[] src, float offsetY)
    {
        Vector2[] res = new Vector2[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            res[i] = new Vector2(src[i].x, src[i].y + offsetY);
        }
        return res;
    }

    /// <summary>
    /// Estrude un profilo chiuso 2D (x = radialOffset, y = heightOffset) lungo un arco [startDeg..endDeg]
    /// in senso orario da +Z (Ore 12). Il profilo deve essere in ordine antiorario in (x, y) affinché
    /// le normali e il winding risultino sempre rivolti verso l'esterno.
    /// </summary>
    private static void AddArcExtrusion(
        DualSubmeshData data,
        float baseRadius,
        float startDeg,
        float endDeg,
        int steps,
        Vector2[] profile,
        int submesh,
        bool capStart,
        bool capEnd,
        float uvScaleU,
        float uvScaleV,
        bool splitLightByRadialFace = false)
    {
        int pCount = profile.Length;
        Vector2 center = Vector2.zero;
        for (int p = 0; p < pCount; p++) center += profile[p];
        center /= pCount;

        for (int s = 0; s < steps; s++)
        {
            float t0 = (float)s / steps;
            float t1 = (float)(s + 1) / steps;
            float a0 = Mathf.Lerp(startDeg, endDeg, t0);
            float a1 = Mathf.Lerp(startDeg, endDeg, t1);

            Vector3 d0 = RadialDir(a0);
            Vector3 d1 = RadialDir(a1);

            for (int p = 0; p < pCount; p++)
            {
                int pNext = (p + 1) % pCount;
                Vector2 prA = profile[p];
                Vector2 prB = profile[pNext];

                Vector3 v00 = d0 * (baseRadius + prA.x) + Vector3.up * prA.y;
                Vector3 v10 = d1 * (baseRadius + prA.x) + Vector3.up * prA.y;
                Vector3 v11 = d1 * (baseRadius + prB.x) + Vector3.up * prB.y;
                Vector3 v01 = d0 * (baseRadius + prB.x) + Vector3.up * prB.y;

                Vector2 edge = prB - prA;
                Vector2 out2D = new Vector2(edge.y, -edge.x).normalized;
                Vector3 n0 = (d0 * out2D.x + Vector3.up * out2D.y).normalized;
                Vector3 n1 = (d1 * out2D.x + Vector3.up * out2D.y).normalized;

                int faceSubmesh = splitLightByRadialFace
                    ? (out2D.x < -0.55f ? 1 : 2)
                    : submesh;

                float u0 = t0 * uvScaleU;
                float u1 = t1 * uvScaleU;
                float vA = ((float)p / pCount) * uvScaleV;
                float vB = ((float)(p + 1) / pCount) * uvScaleV;

                // Winding orario verificato: (v00, v10, v11) e (v00, v11, v01)
                data.AddQuad(
                    v00, v10, v11, v01,
                    n0, n1, n1, n0,
                    new Vector2(u0, vA), new Vector2(u1, vA), new Vector2(u1, vB), new Vector2(u0, vB),
                    faceSubmesh);
            }
        }

        if (capStart)
        {
            Vector3 d = RadialDir(startDeg);
            Vector3 capNormal = -TangentDir(startDeg); // rivolto indietro rispetto all'avanzamento orario
            Vector3 cPos = d * (baseRadius + center.x) + Vector3.up * center.y;
            for (int p = 0; p < pCount; p++)
            {
                int pNext = (p + 1) % pCount;
                Vector3 p0 = d * (baseRadius + profile[p].x) + Vector3.up * profile[p].y;
                Vector3 p1 = d * (baseRadius + profile[pNext].x) + Vector3.up * profile[pNext].y;
                AddOrientedTriangle(data, cPos, p1, p0, capNormal, submesh);
            }
        }

        if (capEnd)
        {
            Vector3 d = RadialDir(endDeg);
            Vector3 capNormal = TangentDir(endDeg); // rivolto avanti lungo l'avanzamento orario
            Vector3 cPos = d * (baseRadius + center.x) + Vector3.up * center.y;
            for (int p = 0; p < pCount; p++)
            {
                int pNext = (p + 1) % pCount;
                Vector3 p0 = d * (baseRadius + profile[p].x) + Vector3.up * profile[p].y;
                Vector3 p1 = d * (baseRadius + profile[pNext].x) + Vector3.up * profile[pNext].y;
                AddOrientedTriangle(data, cPos, p0, p1, capNormal, submesh);
            }
        }
    }

    private static void AddArcStripPair(
        DualSubmeshData data,
        float outerR,
        float innerR,
        float startDeg,
        float endDeg,
        int steps,
        float yCenter,
        float stripHeight,
        int outerSubmesh,
        int innerSubmesh)
    {
        float hy = stripHeight * 0.5f;
        for (int s = 0; s < steps; s++)
        {
            float t0 = (float)s / steps;
            float t1 = (float)(s + 1) / steps;
            float a0 = Mathf.Lerp(startDeg, endDeg, t0);
            float a1 = Mathf.Lerp(startDeg, endDeg, t1);
            Vector3 d0 = RadialDir(a0);
            Vector3 d1 = RadialDir(a1);

            // Faccia esterna (+d) -> luce soffusa
            data.AddQuad(
                d0 * outerR + Vector3.up * (yCenter - hy),
                d1 * outerR + Vector3.up * (yCenter - hy),
                d1 * outerR + Vector3.up * (yCenter + hy),
                d0 * outerR + Vector3.up * (yCenter + hy),
                d0, d1, d1, d0,
                new Vector2(t0, 0f), new Vector2(t1, 0f), new Vector2(t1, 1f), new Vector2(t0, 1f),
                outerSubmesh);

            // Faccia interna (-d, verso il pianeta) -> luce intensa
            data.AddQuad(
                d0 * innerR + Vector3.up * (yCenter + hy),
                d1 * innerR + Vector3.up * (yCenter + hy),
                d1 * innerR + Vector3.up * (yCenter - hy),
                d0 * innerR + Vector3.up * (yCenter - hy),
                -d0, -d1, -d1, -d0,
                new Vector2(t0, 0f), new Vector2(t1, 0f), new Vector2(t1, 1f), new Vector2(t0, 1f),
                innerSubmesh);
        }
    }

    private static void AddArcFlatBand(
        DualSubmeshData data,
        float rInner,
        float rOuter,
        float yLevel,
        float startDeg,
        float endDeg,
        int steps,
        bool faceUp,
        int submesh)
    {
        Vector3 n = faceUp ? Vector3.up : Vector3.down;
        for (int s = 0; s < steps; s++)
        {
            float t0 = (float)s / steps;
            float t1 = (float)(s + 1) / steps;
            float a0 = Mathf.Lerp(startDeg, endDeg, t0);
            float a1 = Mathf.Lerp(startDeg, endDeg, t1);
            Vector3 d0 = RadialDir(a0);
            Vector3 d1 = RadialDir(a1);

            if (faceUp)
            {
                data.AddQuad(
                    d0 * rOuter + Vector3.up * yLevel,
                    d1 * rOuter + Vector3.up * yLevel,
                    d1 * rInner + Vector3.up * yLevel,
                    d0 * rInner + Vector3.up * yLevel,
                    n, n, n, n,
                    new Vector2(t0, 0f), new Vector2(t1, 0f), new Vector2(t1, 1f), new Vector2(t0, 1f),
                    submesh);
            }
            else
            {
                data.AddQuad(
                    d0 * rInner + Vector3.up * yLevel,
                    d1 * rInner + Vector3.up * yLevel,
                    d1 * rOuter + Vector3.up * yLevel,
                    d0 * rOuter + Vector3.up * yLevel,
                    n, n, n, n,
                    new Vector2(t0, 0f), new Vector2(t1, 0f), new Vector2(t1, 1f), new Vector2(t0, 1f),
                    submesh);
            }
        }
    }

    private static void AddVerticalFinPair(
        DualSubmeshData data,
        float centerRadius,
        float angleDeg,
        float arcWidthDeg,
        float baseY,
        float tipY,
        float radialHalfWidth,
        bool includeNodeAccent)
    {
        Vector3 d = RadialDir(angleDeg);
        Vector3 t = TangentDir(angleDeg);

        float thickTangential = Mathf.Max(0.018f, centerRadius * (arcWidthDeg * Mathf.Deg2Rad));
        float midY = (baseY + tipY) * 0.5f;
        float finHeight = tipY - baseY;

        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 finCenter = d * centerRadius + Vector3.up * (midY * sign);
            Vector3 upDir = Vector3.up * sign;

            // Basamento di aggancio leggermente più largo
            Vector3 basePos = d * centerRadius + Vector3.up * ((baseY + 0.012f) * sign);
            AddOrientedBox(data, basePos, d, upDir, t, radialHalfWidth * 2.4f, 0.024f, thickTangential * 1.15f, submesh: 0);

            // Aletta verticale principale
            AddOrientedBox(data, finCenter, d, upDir, t, radialHalfWidth * 2.0f, finHeight, thickTangential * 0.58f, submesh: 0);

            // Striscia viola: interna intensa (submesh 1), esterna e corone verticali soffuse (submesh 2)
            float accentH = finHeight * 0.78f;
            float accentT = thickTangential * 0.24f;
            AddOrientedBox(data, d * (centerRadius + radialHalfWidth + 0.002f) + Vector3.up * ((baseY + finHeight * 0.52f) * sign),
                d, upDir, t, 0.004f, accentH, accentT, submesh: 2);
            AddOrientedBox(data, d * (centerRadius - radialHalfWidth - 0.002f) + Vector3.up * ((baseY + finHeight * 0.52f) * sign),
                d, upDir, t, 0.004f, accentH, accentT, submesh: 1);

            if (includeNodeAccent)
            {
                // Corona viola soffusa in cima alle alette cardinali del settore da 60°
                AddOrientedBox(data, d * centerRadius + Vector3.up * ((tipY + 0.008f) * sign),
                    d, upDir, t, radialHalfWidth * 1.7f, 0.016f, thickTangential * 0.72f, submesh: 2);
            }
        }
    }

    private static void AddStrut(
        DualSubmeshData data,
        Vector3 start,
        Vector3 end,
        float thickness,
        int submesh)
    {
        Vector3 delta = end - start;
        float length = delta.magnitude;
        if (length < 1e-5f) return;

        Vector3 dirZ = delta / length;
        Vector3 refUp = Mathf.Abs(Vector3.Dot(dirZ, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
        Vector3 dirX = Vector3.Cross(refUp, dirZ).normalized;
        Vector3 dirY = Vector3.Cross(dirZ, dirX).normalized;

        AddOrientedBox(data, (start + end) * 0.5f, dirX, dirY, dirZ, thickness, thickness, length, submesh);
    }

    private static void AddOrientedBox(
        DualSubmeshData data,
        Vector3 center,
        Vector3 axisX,
        Vector3 axisY,
        Vector3 axisZ,
        float sizeX,
        float sizeY,
        float sizeZ,
        int submesh)
    {
        Vector3 hx = axisX * (sizeX * 0.5f);
        Vector3 hy = axisY * (sizeY * 0.5f);
        Vector3 hz = axisZ * (sizeZ * 0.5f);

        Vector3 p000 = center - hx - hy - hz;
        Vector3 p100 = center + hx - hy - hz;
        Vector3 p110 = center + hx + hy - hz;
        Vector3 p010 = center - hx + hy - hz;
        Vector3 p001 = center - hx - hy + hz;
        Vector3 p101 = center + hx - hy + hz;
        Vector3 p111 = center + hx + hy + hz;
        Vector3 p011 = center - hx + hy + hz;

        Vector2 u00 = new Vector2(0f, 0f);
        Vector2 u10 = new Vector2(1f, 0f);
        Vector2 u11 = new Vector2(1f, 1f);
        Vector2 u01 = new Vector2(0f, 1f);

        AddOrientedQuad(data, p100, p101, p111, p110, axisX, u00, u10, u11, u01, submesh);
        AddOrientedQuad(data, p001, p000, p010, p011, -axisX, u00, u10, u11, u01, submesh);
        AddOrientedQuad(data, p010, p110, p111, p011, axisY, u00, u10, u11, u01, submesh);
        AddOrientedQuad(data, p001, p101, p100, p000, -axisY, u00, u10, u11, u01, submesh);
        AddOrientedQuad(data, p001, p101, p111, p011, axisZ, u00, u10, u11, u01, submesh);
        AddOrientedQuad(data, p100, p000, p010, p110, -axisZ, u00, u10, u11, u01, submesh);
    }

    private static void AddOrientedQuad(
        DualSubmeshData data,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        Vector3 desiredNormal,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud,
        int submesh)
    {
        Vector3 computed = Vector3.Cross(b - a, c - a);
        Vector3 n = desiredNormal.normalized;
        if (Vector3.Dot(computed, n) >= 0f)
        {
            data.AddQuad(a, b, c, d, n, n, n, n, ua, ub, uc, ud, submesh);
        }
        else
        {
            data.AddQuad(a, d, c, b, n, n, n, n, ua, ud, uc, ub, submesh);
        }
    }

    private static void AddOrientedTriangle(
        DualSubmeshData data,
        Vector3 a, Vector3 b, Vector3 c,
        Vector3 desiredNormal,
        int submesh)
    {
        Vector3 computed = Vector3.Cross(b - a, c - a);
        Vector3 n = desiredNormal.normalized;
        int idx = data.verts.Count;
        data.verts.Add(a);
        data.norms.Add(n);
        data.uvs.Add(new Vector2(0.5f, 0.5f));

        if (Vector3.Dot(computed, n) >= 0f)
        {
            data.verts.Add(b);
            data.verts.Add(c);
        }
        else
        {
            data.verts.Add(c);
            data.verts.Add(b);
        }
        data.norms.Add(n);
        data.norms.Add(n);
        data.uvs.Add(new Vector2(1f, 0f));
        data.uvs.Add(new Vector2(0f, 1f));

        List<int> t = data.GetTris(submesh);
        t.Add(idx);
        t.Add(idx + 1);
        t.Add(idx + 2);
    }
}
