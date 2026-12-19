using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Generatore procedurale di geometrie 3D ad alta risoluzione per stelle di neutroni / pulsar:
/// - Coni parabolici relativistici per i getti bipolari (core interno stretto + guaina esterna svasata)
/// - Linee di campo magnetico dipolare reali r(theta) = R_max * sin^2(theta) con lag di corotazione azimutale
/// - Archi sottili di accrescimento / lente gravitazionale sferica attorno all'equatore
/// Tutte le mesh generano coordinate UV continue, normali analitiche e bounds esatti.
/// </summary>
public static class ProceduralPulsarBuilder
{
    /// <summary>
    /// Genera una mesh conica/parabolica cava aperta alle estremità per un getto relativistico di pulsar.
    /// L'asse del getto è +Y locale (da y = baseOffset fino a y = baseOffset + length).
    /// UV.x = angolo azimutale continuo [0, 1], UV.y = avanzamento assiale dalla base alla punta [0, 1].
    /// </summary>
    public static Mesh CreateJetConeMesh(
        float baseRadius = 0.09f,
        float tipRadius = 1.65f,
        float length = 14.0f,
        float baseOffset = 0.44f,
        float flareExponent = 1.18f,
        int radialSegments = 48,
        int heightSegments = 28,
        string meshName = "NeutronStar_JetCone")
    {
        radialSegments = Mathf.Max(8, radialSegments);
        heightSegments = Mathf.Max(4, heightSegments);
        length = Mathf.Max(0.1f, length);
        baseRadius = Mathf.Max(0.005f, baseRadius);
        tipRadius = Mathf.Max(baseRadius, tipRadius);
        flareExponent = Mathf.Clamp(flareExponent, 0.4f, 3.0f);

        int vertCount = (heightSegments + 1) * (radialSegments + 1);
        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[heightSegments * radialSegments * 6];

        int vIdx = 0;
        for (int h = 0; h <= heightSegments; h++)
        {
            float v = (float)h / heightSegments;
            float y = baseOffset + v * length;
            float radius = Mathf.Lerp(baseRadius, tipRadius, Mathf.Pow(v, flareExponent));

            // Derivata radiale rispetto ad y per normali analitiche lisce
            float drdv = (tipRadius - baseRadius) * flareExponent * Mathf.Pow(Mathf.Max(0.0001f, v), flareExponent - 1.0f);
            float drdy = drdv / length;

            for (int r = 0; r <= radialSegments; r++)
            {
                float u = (float)r / radialSegments;
                float angle = u * Mathf.PI * 2.0f;
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);

                vertices[vIdx] = new Vector3(cosA * radius, y, sinA * radius);
                normals[vIdx] = new Vector3(cosA, -drdy, sinA).normalized;
                uvs[vIdx] = new Vector2(u, v);
                vIdx++;
            }
        }

        int tIdx = 0;
        int stride = radialSegments + 1;
        for (int h = 0; h < heightSegments; h++)
        {
            for (int r = 0; r < radialSegments; r++)
            {
                int i0 = h * stride + r;
                int i1 = i0 + 1;
                int i2 = i0 + stride;
                int i3 = i2 + 1;

                // Winding outward-facing
                triangles[tIdx++] = i0;
                triangles[tIdx++] = i2;
                triangles[tIdx++] = i1;

                triangles[tIdx++] = i1;
                triangles[tIdx++] = i2;
                triangles[tIdx++] = i3;
            }
        }

        Mesh mesh = new Mesh
        {
            name = meshName,
            indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Genera una mesh singola combinata di tubi lisci che seguono l'equazione reale di un dipolo magnetico:
    /// r(theta) = R_max * sin^2(theta), con polo magnetico allineato lungo l'asse +Y / -Y locale.
    /// Include un leggero lag/twist azimutale per simulare l'avvolgimento magnetosferico in rotazione rapida.
    /// UV.x = parametro lungo l'arco [0, 1] da polo nord a polo sud, UV.y = circonferenza del tubo [0, 1].
    /// </summary>
    public static Mesh CreateDipoleFieldLinesMesh(
        int lineCount = 12,
        float maxRadius = 2.6f,
        float starSurfaceRadius = 0.48f,
        float tubeRadiusBase = 0.018f,
        float azimuthalTwist = 0.42f,
        int arcSegments = 48,
        int tubeSides = 6,
        float radiusJitter = 0.14f,
        int randomSeed = 42,
        string meshName = "NeutronStar_DipoleFieldLines")
    {
        lineCount = Mathf.Max(2, lineCount);
        arcSegments = Mathf.Max(12, arcSegments);
        tubeSides = Mathf.Max(4, tubeSides);
        maxRadius = Mathf.Max(starSurfaceRadius + 0.15f, maxRadius);
        starSurfaceRadius = Mathf.Max(0.05f, starSurfaceRadius);
        tubeRadiusBase = Mathf.Max(0.002f, tubeRadiusBase);

        List<Vector3> vertices = new List<Vector3>(lineCount * (arcSegments + 1) * (tubeSides + 1));
        List<Vector3> normals = new List<Vector3>(lineCount * (arcSegments + 1) * (tubeSides + 1));
        List<Vector2> uvs = new List<Vector2>(lineCount * (arcSegments + 1) * (tubeSides + 1));
        List<Color> colors = new List<Color>(lineCount * (arcSegments + 1) * (tubeSides + 1));
        List<int> triangles = new List<int>(lineCount * arcSegments * tubeSides * 6);

        System.Random rng = new System.Random(randomSeed);

        for (int l = 0; l < lineCount; l++)
        {
            float lineFraction = (float)l / lineCount;
            float basePhi = lineFraction * Mathf.PI * 2.0f;
            float jitterScale = 1.0f + ((float)rng.NextDouble() * 2.0f - 1.0f) * radiusJitter;
            float rMaxLine = Mathf.Max(starSurfaceRadius + 0.2f, maxRadius * jitterScale);
            float lineIntensity = Mathf.Lerp(0.65f, 1.0f, (float)rng.NextDouble());
            float linePhase = (float)rng.NextDouble();

            // Angolo polare minimo thetaMin dove la linea di dipolo interseca la superficie della stella:
            // sin^2(thetaMin) = starSurfaceRadius / rMaxLine
            float sinSqMin = Mathf.Clamp(starSurfaceRadius / rMaxLine, 0.02f, 0.90f);
            float thetaMin = Mathf.Asin(Mathf.Sqrt(sinSqMin));
            float thetaMax = Mathf.PI - thetaMin;

            // Calcolo preventivo della curva centrale del dipolo
            Vector3[] centers = new Vector3[arcSegments + 1];
            for (int s = 0; s <= arcSegments; s++)
            {
                float t = (float)s / arcSegments;
                float theta = Mathf.Lerp(thetaMin, thetaMax, t);
                float sinT = Mathf.Sin(theta);
                float cosT = Mathf.Cos(theta);
                float r = rMaxLine * sinT * sinT;

                // Twist azimutale progressivo e simmetrico verso l'equatore (lag magnetosferico)
                float twist = azimuthalTwist * sinT * sinT;
                float phi = basePhi + twist;

                centers[s] = new Vector3(
                    r * sinT * Mathf.Cos(phi),
                    r * cosT,
                    r * sinT * Mathf.Sin(phi)
                );
            }

            int baseVertIndex = vertices.Count;
            Vector3 prevTangent = Vector3.up;
            Vector3 prevNormal = Vector3.right;

            for (int s = 0; s <= arcSegments; s++)
            {
                float u = (float)s / arcSegments;
                Vector3 pos = centers[s];

                Vector3 tangent;
                if (s == 0) tangent = (centers[1] - centers[0]).normalized;
                else if (s == arcSegments) tangent = (centers[arcSegments] - centers[arcSegments - 1]).normalized;
                else tangent = (centers[s + 1] - centers[s - 1]).normalized;

                if (tangent.sqrMagnitude < 1e-6f) tangent = prevTangent;

                // Vero frame di trasporto parallelo (rotation-minimizing / Bishop frame):
                // evita il twist discontinuo di 90-150° causato dal cambio brusco di refVec lungo l'arco.
                Vector3 normal;
                if (s == 0)
                {
                    Vector3 refVec = Mathf.Abs(Vector3.Dot(tangent, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                    normal = Vector3.Cross(tangent, refVec).normalized;
                }
                else
                {
                    float dotT = Vector3.Dot(prevTangent, tangent);
                    if (dotT < -0.9999f)
                    {
                        Vector3 ortho = Mathf.Abs(Vector3.Dot(tangent, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                        normal = Vector3.Cross(tangent, ortho).normalized;
                    }
                    else
                    {
                        normal = Quaternion.FromToRotation(prevTangent, tangent) * prevNormal;
                        normal -= tangent * Vector3.Dot(normal, tangent);
                        if (normal.sqrMagnitude < 1e-8f)
                        {
                            Vector3 ortho = Mathf.Abs(Vector3.Dot(tangent, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                            normal = Vector3.Cross(tangent, ortho);
                        }
                        normal.Normalize();
                    }
                }
                Vector3 binormal = Vector3.Cross(tangent, normal).normalized;
                prevTangent = tangent;
                prevNormal = normal;

                // Spessore modulato: piu sottile ai poli magnetici dove converge, leggermente piu ampio all'equatore
                float eqBulge = Mathf.Sin(u * Mathf.PI);
                float tubeRadius = tubeRadiusBase * Mathf.Lerp(0.65f, 1.35f, eqBulge);

                for (int side = 0; side <= tubeSides; side++)
                {
                    float v = (float)side / tubeSides;
                    float a = v * Mathf.PI * 2.0f;
                    Vector3 offsetDir = (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)).normalized;

                    vertices.Add(pos + offsetDir * tubeRadius);
                    normals.Add(offsetDir);
                    uvs.Add(new Vector2(u, v));
                    // R = intensita linea, G = fase casuale per impulsi asincroni, B = distanza equatoriale
                    colors.Add(new Color(lineIntensity, linePhase, eqBulge, 1.0f));
                }
            }

            int stride = tubeSides + 1;
            for (int s = 0; s < arcSegments; s++)
            {
                for (int side = 0; side < tubeSides; side++)
                {
                    int i0 = baseVertIndex + s * stride + side;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;

                    // Winding outward-facing per sistema left-handed di Unity (CW vista dall'esterno)
                    triangles.Add(i0);
                    triangles.Add(i1);
                    triangles.Add(i2);

                    triangles.Add(i1);
                    triangles.Add(i3);
                    triangles.Add(i2);
                }
            }
        }

        Mesh mesh = new Mesh
        {
            name = meshName,
            indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Genera un arco semicircolare piatto nel piano XY (per gli aloni lensed superiore e inferiore
    /// orientati cilindricamente rispetto alla telecamera attorno all'asse Y di spin della stella).
    /// UV.x = angolo normalizzato [-PI/2, +PI/2] -> [0, 1], UV.y = avanzamento radiale [0, 1].
    /// </summary>
    public static Mesh CreateLensedArchMesh(
        float innerRadius = 0.72f,
        float outerRadius = 4.6f,
        int angleSegments = 80,
        int radialRings = 14,
        bool isUpper = true,
        string meshName = "NeutronStar_LensedArch")
    {
        angleSegments = Mathf.Max(16, angleSegments);
        radialRings = Mathf.Max(2, radialRings);
        innerRadius = Mathf.Max(0.1f, innerRadius);
        outerRadius = Mathf.Max(innerRadius + 0.1f, outerRadius);

        int vertCount = (radialRings + 1) * (angleSegments + 1);
        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        int[] triangles = new int[radialRings * angleSegments * 6];

        float signY = isUpper ? 1f : -1f;
        int vIdx = 0;

        for (int r = 0; r <= radialRings; r++)
        {
            float tR = (float)r / radialRings;
            float radius = Mathf.Lerp(innerRadius, outerRadius, tR);

            for (int a = 0; a <= angleSegments; a++)
            {
                float tA = (float)a / angleSegments;
                float angle = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, tA);

                float x = Mathf.Sin(angle) * radius;
                float y = Mathf.Cos(angle) * radius * signY;
                // Leggera curvatura posteriore verso il lato lontano per una silhouette sferica naturale
                float z = -0.10f * Mathf.Cos(angle) * (radius - innerRadius);

                vertices[vIdx] = new Vector3(x, y, z);
                normals[vIdx] = Vector3.back;
                uvs[vIdx] = new Vector2(tA, tR);
                vIdx++;
            }
        }

        int tIdx = 0;
        int stride = angleSegments + 1;
        for (int r = 0; r < radialRings; r++)
        {
            for (int a = 0; a < angleSegments; a++)
            {
                int i0 = r * stride + a;
                int i1 = i0 + 1;
                int i2 = i0 + stride;
                int i3 = i2 + 1;

                if (isUpper)
                {
                    triangles[tIdx++] = i0;
                    triangles[tIdx++] = i2;
                    triangles[tIdx++] = i1;

                    triangles[tIdx++] = i1;
                    triangles[tIdx++] = i2;
                    triangles[tIdx++] = i3;
                }
                else
                {
                    triangles[tIdx++] = i0;
                    triangles[tIdx++] = i1;
                    triangles[tIdx++] = i2;

                    triangles[tIdx++] = i1;
                    triangles[tIdx++] = i3;
                    triangles[tIdx++] = i2;
                }
            }
        }

        Mesh mesh = new Mesh
        {
            name = meshName,
            indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
        };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
