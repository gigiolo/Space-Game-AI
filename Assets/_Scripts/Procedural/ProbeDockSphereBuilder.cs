// --- File: _Scripts/Procedural/ProbeDockSphereBuilder.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Genera la mesh statica di una Sfera-Toroide con foro cilindrico centrale costante e ampio (asse Y).
/// Profilo di rivoluzione con continuità tangenziale C1 tra:
///   1. Guscio sferico esterno (raggio R)
///   2. Spalla / fillet polare superiore e inferiore (transizione sfera -> cilindro, raggio r_f)
///   3. Tunnel cilindrico interno passante (default raggio = 60% del raggio esterno -> diametro foro = 60% del diametro)
///
/// Canali UV:
///   - UV0: (u_angle, v_worldArc) per tiling pulito delle texture PBR dello scafo (SpaceHull_*).
///   - UV1: (zoneId, localParam)
///          zoneId = 0.0 -> Scafo sferico esterno (tacche equatoriali + secondo anello concentrico)
///          zoneId = 1.0 -> Fillet / spalla di transizione sfera -> cilindro (anello di apertura)
///          zoneId = 2.0 -> Faccia interna cilindrica del toroide (strisce longitudinali ambra pulsanti)
/// </summary>
public static class ProbeDockSphereBuilder
{
    public const float DefaultBoreRadiusRatio = 0.60f;   // Foro centrale = 60% del diametro della sfera
    public const float DefaultFilletRadiusRatio = 0.14f; // Spalla di raccordo morbida sfera -> cilindro
    public const int DefaultAnchorClampCount = 3;        // 3 pinze/agganci radiali per polo (+Y e -Y)
    public const string StaticMeshNamePrefix = "ProbeDock_Torus_Static";

    private struct ProfilePoint
    {
        public float r;
        public float y;
        public float nr;
        public float ny;
        public float arcV;
        public float zoneId;
        public float localParam;
    }

    /// <summary>
    /// Calcola in modo sicuro i raggi e l'altezza semi-cilindrica effettiva (yLip) evitando auto-intersezioni.
    /// </summary>
    public static void ComputeSafeDimensions(
        float outerRadius,
        float boreRadiusRatio,
        float filletRadiusRatio,
        out float rOuter,
        out float rBore,
        out float rFillet,
        out float rLipCenter,
        out float yLip,
        out float thetaMax)
    {
        rOuter = Mathf.Max(0.05f, outerRadius);
        float safeBoreRatio = Mathf.Clamp(boreRadiusRatio, 0.20f, 0.80f);
        rBore = rOuter * safeBoreRatio;

        // Vincolo geometrico: 2 * rFillet < rOuter - rBore per mantenere yLip > 0
        float maxSafeFillet = (rOuter - rBore) * 0.44f;
        rFillet = Mathf.Clamp(rOuter * filletRadiusRatio, 0.004f * rOuter, maxSafeFillet);

        rLipCenter = rBore + rFillet;
        float hyp = rOuter - rFillet;
        float ySq = Mathf.Max(0.00001f * rOuter * rOuter, (hyp * hyp) - (rLipCenter * rLipCenter));
        yLip = Mathf.Sqrt(ySq);
        thetaMax = Mathf.Atan2(yLip, rLipCenter);
    }

    /// <summary>
    /// Crea la mesh statica Sfera-Toroide con foro centrale costante centrata nell'origine.
    /// </summary>
    public static Mesh CreateTorusBoreSphere(
        float outerRadius = 0.14f,
        float boreRadiusRatio = DefaultBoreRadiusRatio,
        float filletRadiusRatio = DefaultFilletRadiusRatio,
        int radialSegments = 64,
        int sphereArcSegments = 20,
        int filletArcSegments = 10,
        int boreSegments = 12,
        int anchorClampCount = DefaultAnchorClampCount)
    {
        ComputeSafeDimensions(
            outerRadius,
            boreRadiusRatio,
            filletRadiusRatio,
            out float rOuter,
            out float rBore,
            out float rFillet,
            out float rLipCenter,
            out float yLip,
            out float thetaMax);

        int radSegs = Mathf.Clamp(radialSegments, 16, 128);
        int sphSegs = Mathf.Clamp(sphereArcSegments, 6, 48);
        int filSegs = Mathf.Clamp(filletArcSegments, 4, 24);
        int brSegs = Mathf.Clamp(boreSegments, 2, 32);

        var outerStrip = new List<ProfilePoint>(sphSegs + 1);
        var upperFilletStrip = new List<ProfilePoint>(filSegs + 1);
        var boreStrip = new List<ProfilePoint>(brSegs + 1);
        var lowerFilletStrip = new List<ProfilePoint>(filSegs + 1);

        float sphereArcLen = 2f * thetaMax * rOuter;
        float filletArcLen = (Mathf.PI - thetaMax) * rFillet;
        float boreLen = 2f * yLip;
        float uvScale = 1f / Mathf.Max(0.05f, rOuter * 2f * Mathf.PI);

        // 1. Guscio sferico esterno: -thetaMax -> +thetaMax
        for (int i = 0; i <= sphSegs; i++)
        {
            float t = (float)i / sphSegs;
            float theta = Mathf.Lerp(-thetaMax, thetaMax, t);
            float ct = Mathf.Cos(theta);
            float st = Mathf.Sin(theta);

            outerStrip.Add(new ProfilePoint
            {
                r = ct * rOuter,
                y = st * rOuter,
                nr = ct,
                ny = st,
                arcV = t * sphereArcLen * uvScale * 2f,
                zoneId = 0f,
                localParam = st / Mathf.Max(0.001f, Mathf.Sin(thetaMax))
            });
        }

        // 2. Fillet superiore: thetaMax -> PI (da tangenza sfera a imbocco superiore cilindro)
        for (int i = 0; i <= filSegs; i++)
        {
            float t = (float)i / filSegs;
            float phi = Mathf.Lerp(thetaMax, Mathf.PI, t);
            float cp = Mathf.Cos(phi);
            float sp = Mathf.Sin(phi);

            upperFilletStrip.Add(new ProfilePoint
            {
                r = rLipCenter + cp * rFillet,
                y = yLip + sp * rFillet,
                nr = cp,
                ny = sp,
                arcV = t * filletArcLen * uvScale * 2f,
                zoneId = 1f,
                localParam = t // 0 = lato sfera, 1 = imbocco cilindro
            });
        }

        // 3. Parete cilindrica interna passante: +yLip -> -yLip (normale verso l'interno)
        for (int i = 0; i <= brSegs; i++)
        {
            float t = (float)i / brSegs;
            float y = Mathf.Lerp(yLip, -yLip, t);

            boreStrip.Add(new ProfilePoint
            {
                r = rBore,
                y = y,
                nr = -1f,
                ny = 0f,
                arcV = t * boreLen * uvScale * 2f,
                zoneId = 2f,
                localParam = y / Mathf.Max(0.0001f, yLip) // +1 in alto, 0 al centro pad, -1 in basso
            });
        }

        // 4. Fillet inferiore: PI -> 2*PI - thetaMax (da imbocco inferiore cilindro a tangenza sfera)
        for (int i = 0; i <= filSegs; i++)
        {
            float t = (float)i / filSegs;
            float phi = Mathf.Lerp(Mathf.PI, (Mathf.PI * 2f) - thetaMax, t);
            float cp = Mathf.Cos(phi);
            float sp = Mathf.Sin(phi);

            lowerFilletStrip.Add(new ProfilePoint
            {
                r = rLipCenter + cp * rFillet,
                y = -yLip + sp * rFillet,
                nr = cp,
                ny = sp,
                arcV = t * filletArcLen * uvScale * 2f,
                zoneId = 1f,
                localParam = 1f - t // 1 = imbocco cilindro, 0 = lato sfera
            });
        }

        int totalVerts = (outerStrip.Count + upperFilletStrip.Count + boreStrip.Count + lowerFilletStrip.Count) * (radSegs + 1);
        int totalTris = (sphSegs + filSegs + brSegs + filSegs) * radSegs * 6;

        var vertices = new List<Vector3>(totalVerts);
        var normals = new List<Vector3>(totalVerts);
        var tangents = new List<Vector4>(totalVerts);
        var uv0 = new List<Vector2>(totalVerts);
        var uv1 = new List<Vector2>(totalVerts);
        var triangles = new List<int>(totalTris);

        AppendRevolutionStrip(outerStrip, radSegs, vertices, normals, tangents, uv0, uv1, triangles);
        AppendRevolutionStrip(upperFilletStrip, radSegs, vertices, normals, tangents, uv0, uv1, triangles);
        AppendRevolutionStrip(boreStrip, radSegs, vertices, normals, tangents, uv0, uv1, triangles);
        AppendRevolutionStrip(lowerFilletStrip, radSegs, vertices, normals, tangents, uv0, uv1, triangles);

        int safeClamps = Mathf.Clamp(anchorClampCount, 0, 12);
        if (safeClamps > 0)
        {
            AppendAnchorClamps(safeClamps, rOuter, rBore, rFillet, rLipCenter, yLip, vertices, normals, tangents, uv0, uv1, triangles);
        }

        Mesh mesh = new Mesh
        {
            name = $"{StaticMeshNamePrefix}_R{rOuter:F3}_B{boreRadiusRatio:F2}_C{safeClamps}"
        };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AppendRevolutionStrip(
        List<ProfilePoint> profile,
        int radialSegments,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector4> tangents,
        List<Vector2> uv0,
        List<Vector2> uv1,
        List<int> triangles)
    {
        int pCount = profile.Count;
        int stride = radialSegments + 1;
        int baseVertex = vertices.Count;

        for (int p = 0; p < pCount; p++)
        {
            ProfilePoint pp = profile[p];
            for (int s = 0; s <= radialSegments; s++)
            {
                float uNorm = (float)s / radialSegments;
                float angle = uNorm * Mathf.PI * 2f;
                float ca = Mathf.Cos(angle);
                float sa = Mathf.Sin(angle);

                vertices.Add(new Vector3(ca * pp.r, pp.y, sa * pp.r));
                normals.Add(new Vector3(ca * pp.nr, pp.ny, sa * pp.nr).normalized);

                Vector3 t = new Vector3(-sa, 0f, ca);
                tangents.Add(new Vector4(t.x, t.y, t.z, 1f));

                uv0.Add(new Vector2(uNorm * 2f, pp.arcV));
                uv1.Add(new Vector2(pp.zoneId, pp.localParam));
            }
        }

        // Winding verificato in coordinate left-handed Unity (front-face oraria vista dalla normale uscente)
        for (int p = 0; p < pCount - 1; p++)
        {
            int rowA = baseVertex + p * stride;
            int rowB = baseVertex + (p + 1) * stride;
            for (int s = 0; s < radialSegments; s++)
            {
                int i00 = rowA + s;
                int i10 = rowA + s + 1;
                int i01 = rowB + s;
                int i11 = rowB + s + 1;

                triangles.Add(i00);
                triangles.Add(i01);
                triangles.Add(i11);

                triangles.Add(i00);
                triangles.Add(i11);
                triangles.Add(i10);
            }
        }
    }

    /// <summary>
    /// Aggiunge N pinze/agganci di ancoraggio radiali scuri (smussati, zero emissione) sui labbri +Y e -Y.
    /// Usa zoneId = 1.0 e localParam = 0.45 (lontano dall'anello emissivo a 0.07) per ereditare il solo metallo satinato scuro.
    /// </summary>
    private static void AppendAnchorClamps(
        int clampCount,
        float rOuter,
        float rBore,
        float rFillet,
        float rLipCenter,
        float yLip,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector4> tangents,
        List<Vector2> uv0,
        List<Vector2> uv1,
        List<int> triangles)
    {
        // Profilo laterale (r, y) di una pinza/ganascia smussata incastonata nel colletto superiore (senso orario guardando dal lato +tangent)
        float innerJawR = rBore * 0.92f; // Sporgenza sobria (~8% del raggio del foro)
        Vector2[] profile = new Vector2[]
        {
            new Vector2(rBore * 1.01f, yLip * 0.80f),                       // 0: piede interno affondato nella parete
            new Vector2(innerJawR, yLip + rFillet * 0.88f),                 // 1: punta ganascia interna
            new Vector2(rBore * 0.985f, yLip + rFillet * 1.48f),            // 2: spigolo smussato alto interno
            new Vector2(rLipCenter + rFillet * 0.28f, yLip + rFillet * 1.36f), // 3: spigolo alto esterno
            new Vector2(rLipCenter + rFillet * 0.78f, yLip + rFillet * 0.34f)  // 4: tallone esterno affondato nel fillet
        };

        // Larghezza angolare alla base e rastrematura leggera verso la sommità/punta
        float halfAngleOuter = 6.2f * Mathf.Deg2Rad;
        float halfAngleInner = 4.6f * Mathf.Deg2Rad;
        float[] halfAnglePerPt = { halfAngleOuter, halfAngleInner, halfAngleInner, halfAngleOuter * 0.90f, halfAngleOuter };

        Vector2 clampUV1 = new Vector2(1f, 0.45f); // zoneId=1 (collar satinato scuro), localParam=0.45 (emissione = 0)
        int n = profile.Length;

        for (int pole = 0; pole < 2; pole++)
        {
            float ySign = (pole == 0) ? 1f : -1f;
            for (int c = 0; c < clampCount; c++)
            {
                float baseAngle = (c / (float)clampCount) * Mathf.PI * 2f;

                Vector3[] sideA = new Vector3[n];
                Vector3[] sideB = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float aA = baseAngle - halfAnglePerPt[i];
                    float aB = baseAngle + halfAnglePerPt[i];
                    float rr = profile[i].x;
                    float yy = profile[i].y * ySign;
                    sideA[i] = new Vector3(Mathf.Cos(aA) * rr, yy, Mathf.Sin(aA) * rr);
                    sideB[i] = new Vector3(Mathf.Cos(aB) * rr, yy, Mathf.Sin(aB) * rr);
                }

                // Centro geometrico della pinza per orientare sempre ogni faccia verso l'esterno in modo sicuro
                Vector3 center = Vector3.zero;
                for (int i = 0; i < n; i++) center += sideA[i] + sideB[i];
                center /= (n * 2f);

                // Facce perimetrali (ponte tra sideA e sideB)
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    AddOutwardQuad(vertices, normals, tangents, uv0, uv1, triangles,
                        sideA[i], sideA[next], sideB[next], sideB[i], center, clampUV1);
                }

                // Tappi laterali (triangolazione a ventaglio dal vertice 0)
                for (int i = 1; i < n - 1; i++)
                {
                    AddOutwardTri(vertices, normals, tangents, uv0, uv1, triangles,
                        sideA[0], sideA[i], sideA[i + 1], center, clampUV1);
                    AddOutwardTri(vertices, normals, tangents, uv0, uv1, triangles,
                        sideB[0], sideB[i + 1], sideB[i], center, clampUV1);
                }
            }
        }
    }

    private static void AddOutwardQuad(
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector4> tangents,
        List<Vector2> uv0,
        List<Vector2> uv1,
        List<int> triangles,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
        Vector3 shapeCenter,
        Vector2 zoneUv1)
    {
        Vector3 faceCenter = (v0 + v1 + v2 + v3) * 0.25f;
        Vector3 outwardRef = (faceCenter - shapeCenter).normalized;
        Vector3 triN = Vector3.Cross(v1 - v0, v2 - v0);

        if (Vector3.Dot(triN, outwardRef) < 0f)
        {
            Vector3 tmp = v1; v1 = v3; v3 = tmp;
            triN = Vector3.Cross(v1 - v0, v2 - v0);
        }

        Vector3 n = triN.sqrMagnitude > 1e-10f ? triN.normalized : outwardRef;
        Vector3 tDir = (v1 - v0).sqrMagnitude > 1e-10f ? (v1 - v0).normalized : Vector3.right;
        Vector4 tang = new Vector4(tDir.x, tDir.y, tDir.z, 1f);

        int b = vertices.Count;
        vertices.Add(v0); vertices.Add(v1); vertices.Add(v2); vertices.Add(v3);
        normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
        tangents.Add(tang); tangents.Add(tang); tangents.Add(tang); tangents.Add(tang);
        uv0.Add(new Vector2(0.1f, 0.1f)); uv0.Add(new Vector2(0.2f, 0.1f));
        uv0.Add(new Vector2(0.2f, 0.2f)); uv0.Add(new Vector2(0.1f, 0.2f));
        uv1.Add(zoneUv1); uv1.Add(zoneUv1); uv1.Add(zoneUv1); uv1.Add(zoneUv1);

        triangles.Add(b); triangles.Add(b + 1); triangles.Add(b + 2);
        triangles.Add(b); triangles.Add(b + 2); triangles.Add(b + 3);
    }

    private static void AddOutwardTri(
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector4> tangents,
        List<Vector2> uv0,
        List<Vector2> uv1,
        List<int> triangles,
        Vector3 v0, Vector3 v1, Vector3 v2,
        Vector3 shapeCenter,
        Vector2 zoneUv1)
    {
        Vector3 faceCenter = (v0 + v1 + v2) / 3f;
        Vector3 outwardRef = (faceCenter - shapeCenter).normalized;
        Vector3 triN = Vector3.Cross(v1 - v0, v2 - v0);

        if (Vector3.Dot(triN, outwardRef) < 0f)
        {
            Vector3 tmp = v1; v1 = v2; v2 = tmp;
            triN = Vector3.Cross(v1 - v0, v2 - v0);
        }

        Vector3 n = triN.sqrMagnitude > 1e-10f ? triN.normalized : outwardRef;
        Vector3 tDir = (v1 - v0).sqrMagnitude > 1e-10f ? (v1 - v0).normalized : Vector3.right;
        Vector4 tang = new Vector4(tDir.x, tDir.y, tDir.z, 1f);

        int b = vertices.Count;
        vertices.Add(v0); vertices.Add(v1); vertices.Add(v2);
        normals.Add(n); normals.Add(n); normals.Add(n);
        tangents.Add(tang); tangents.Add(tang); tangents.Add(tang);
        uv0.Add(new Vector2(0.1f, 0.1f)); uv0.Add(new Vector2(0.2f, 0.1f)); uv0.Add(new Vector2(0.15f, 0.2f));
        uv1.Add(zoneUv1); uv1.Add(zoneUv1); uv1.Add(zoneUv1);

        triangles.Add(b); triangles.Add(b + 1); triangles.Add(b + 2);
    }
}
