// --- File: _Scripts/Procedural/TiledCubeSphereBuilder.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Genera una CubeSphere composta da tessere quadrate indipendenti (es. 6x6 per faccia = 216 tessere).
/// Ogni tessera ha:
/// - UV0 [0..1] locale alla singola tessera (per contorni netti anti-aliased)
/// - UV2 (hullUV) mappata su uno dei 9 pannelli 3x3 di SpaceHull_Albedo/Normal/Mask
/// - UV1 (TEXCOORD1): xyz = direzione unitaria del centro tessera sulla sfera, w = layer a scacchiera (0 o 1)
/// </summary>
public static class TiledCubeSphereBuilder
{
    private static readonly Vector3[] FaceNormals =
    {
        Vector3.forward,   // +Z
        Vector3.back,      // -Z
        Vector3.right,     // +X
        Vector3.left,      // -X
        Vector3.up,        // +Y
        Vector3.down       // -Y
    };

    /// <summary>
    /// Crea la mesh CubeSphere a tessere quadrate centrate su <paramref name="centerOS"/> con raggio <paramref name="radius"/>.
    /// <paramref name="subdivisionsPerFace"/> = 6 genera 216 tessere (6x6x6), 8 genera 384 tessere (8x8x6).
    /// </summary>
    public static Mesh CreateTiledSphere(int subdivisionsPerFace = 6, float radius = 0.5f, Vector3 centerOS = default, int tileSubSteps = 2)
    {
        int n = Mathf.Clamp(subdivisionsPerFace, 2, 16);
        int sub = Mathf.Clamp(tileSubSteps, 1, 4);
        int vertsPerSide = sub + 1;
        int tilesTotal = 6 * n * n;
        int totalVerts = tilesTotal * vertsPerSide * vertsPerSide;
        int totalIndices = tilesTotal * sub * sub * 6;

        var vertices = new List<Vector3>(totalVerts);
        var normals = new List<Vector3>(totalVerts);
        var tangents = new List<Vector4>(totalVerts);
        var uv0 = new List<Vector2>(totalVerts);      // UV locale alla singola tessera [0..1]
        var uv1 = new List<Vector4>(totalVerts);      // xyz = tileCenterDir, w = checkerLayer (0 o 1)
        var uv2 = new List<Vector2>(totalVerts);      // UV mappata sul pannello 3x3 SpaceHull
        var indices = new List<int>(totalIndices);

        // Piccolo margine tra tessere (~0.4% della cella) per definire fisicamente i giunti
        const float tileGapFraction = 0.008f;

        for (int faceIdx = 0; faceIdx < 6; faceIdx++)
        {
            Vector3 faceNormal = FaceNormals[faceIdx];
            // Sceglie axisA (destra locale) e axisB (alto locale) così che Cross(axisB, axisA) == faceNormal (front-face uscente in Unity)
            Vector3 axisB = Mathf.Abs(faceNormal.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 axisA = Vector3.Cross(faceNormal, axisB).normalized;
            axisB = Vector3.Cross(axisA, faceNormal).normalized;

            // Verifica orientamento per sicurezza: Cross(axisB, axisA) deve puntare verso faceNormal
            if (Vector3.Dot(Vector3.Cross(axisB, axisA), faceNormal) < 0f)
            {
                axisA = -axisA;
            }

            float cellSize = 2f / n;

            for (int iy = 0; iy < n; iy++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float uMin = -1f + ix * cellSize + cellSize * tileGapFraction;
                    float uMax = -1f + (ix + 1) * cellSize - cellSize * tileGapFraction;
                    float vMin = -1f + iy * cellSize + cellSize * tileGapFraction;
                    float vMax = -1f + (iy + 1) * cellSize - cellSize * tileGapFraction;

                    float uCenter = 0.5f * (uMin + uMax);
                    float vCenter = 0.5f * (vMin + vMax);

                    Vector3 tileCenterCube = faceNormal + axisA * uCenter + axisB * vCenter;
                    Vector3 tileCenterDir = SpherizePoint(tileCenterCube);
                    float checkerLayer = ((ix + iy + faceIdx) & 1) == 0 ? 0f : 1f;

                    // Seleziona uno dei 9 sub-pannelli 3x3 della texture SpaceHull
                    int panelCol = (ix + faceIdx) % 3;
                    int panelRow = (iy + faceIdx * 2) % 3;

                    int baseVertexIndex = vertices.Count;

                    for (int sy = 0; sy < vertsPerSide; sy++)
                    {
                        float ty = (float)sy / sub;
                        float v = Mathf.Lerp(vMin, vMax, ty);

                        for (int sx = 0; sx < vertsPerSide; sx++)
                        {
                            float tx = (float)sx / sub;
                            float u = Mathf.Lerp(uMin, uMax, tx);

                            Vector3 cubePos = faceNormal + axisA * u + axisB * v;
                            Vector3 unitDir = SpherizePoint(cubePos);

                            // Tangente locale lungo axisA proiettata sul piano tangente alla sfera
                            Vector3 tanDir = (axisA - unitDir * Vector3.Dot(axisA, unitDir)).normalized;
                            if (tanDir.sqrMagnitude < 0.001f)
                            {
                                tanDir = Vector3.Cross(axisB, unitDir).normalized;
                            }

                            vertices.Add(centerOS + unitDir * radius);
                            normals.Add(unitDir);
                            tangents.Add(new Vector4(tanDir.x, tanDir.y, tanDir.z, 1f));
                            uv0.Add(new Vector2(tx, ty));
                            uv1.Add(new Vector4(tileCenterDir.x, tileCenterDir.y, tileCenterDir.z, checkerLayer));
                            uv2.Add(new Vector2((panelCol + tx) / 3f, (panelRow + ty) / 3f));
                        }
                    }

                    for (int sy = 0; sy < sub; sy++)
                    {
                        for (int sx = 0; sx < sub; sx++)
                        {
                            int i00 = baseVertexIndex + sy * vertsPerSide + sx;
                            int i10 = i00 + 1;
                            int i01 = i00 + vertsPerSide;
                            int i11 = i01 + 1;

                            // Winding orario visto dall'esterno (Cross(i01-i00, i11-i00) lungo faceNormal)
                            indices.Add(i00);
                            indices.Add(i01);
                            indices.Add(i11);

                            indices.Add(i00);
                            indices.Add(i11);
                            indices.Add(i10);
                        }
                    }
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = $"IridiumVault_CubeSphere_{n}x{n}";
        if (vertices.Count > 65000)
        {
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetUVs(2, uv2);
        mesh.SetTriangles(indices, 0);

        // Espande leggermente i bounds per evitare frustum culling durante il sollevamento delle tessere
        Bounds b = new Bounds(centerOS, Vector3.one * (radius * 3.4f));
        mesh.bounds = b;
        return mesh;
    }

    /// <summary>
    /// Genera una sfera suddivisa in paralleli continui (anelli di latitudine equidistanti) con numero adattivo
    /// di settori per anello in base al coseno della latitudine.
    /// In questo modo tutte le tessere mantengono dimensioni e proporzioni quasi quadrate e uniformi da polo a polo,
    /// scorrendo perfettamente lungo i binari dei rispettivi paralleli.
    /// subdivisionsPerFace = 6 -> 12 paralleli x max 24 settori (~15° per tessera, ~206 tessere totali).
    /// </summary>
    public static Mesh CreateAdaptiveParallelSphere(int subdivisionsPerFace = 6, float radius = 0.5f, Vector3 centerOS = default, int tileSubSteps = 2)
    {
        int latBands = Mathf.Clamp(subdivisionsPerFace * 2, 6, 64);
        int equatorCols = latBands * 2;
        int sub = Mathf.Clamp(tileSubSteps, 1, 4);
        int vertsPerSide = sub + 1;

        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        var uv0 = new List<Vector2>();      // UV locale alla singola tessera [0..1]
        var uv1 = new List<Vector4>();      // xyz = tileCenterDir, w = checkerLayer (0 o 1)
        var uv2 = new List<Vector2>();      // UV mappata sul pannello 3x3 SpaceHull
        var indices = new List<int>();

        float latStep = Mathf.PI / latBands;
        // Piccolo margine fisico tra paralleli per sottolineare i binari orizzontali
        float latGap = latStep * 0.012f;

        for (int b = 0; b < latBands; b++)
        {
            float lat0 = -Mathf.PI * 0.5f + b * latStep;
            float lat1 = lat0 + latStep;
            float midLat = 0.5f * (lat0 + lat1);
            float cosMidLat = Mathf.Cos(midLat);

            // Numero pari di settori proporzionale alla circonferenza del parallelo per mantenere tessere quadrate
            int rawCols = Mathf.RoundToInt(equatorCols * cosMidLat);
            int sectorCount = Mathf.Max(6, (rawCols / 2) * 2);
            if (b == 0 || b == latBands - 1)
            {
                sectorCount = Mathf.Max(6, sectorCount);
            }

            float lonStep = (Mathf.PI * 2f) / sectorCount;
            float lonGap = lonStep * 0.012f;
            // Sfalsa i meridiani di mezzo settore a fasce alterne per un aspetto uniforme da corazza
            float bandLonOffset = (b & 1) == 1 ? (lonStep * 0.5f) : 0f;

            float effLat0 = (b == 0) ? lat0 : (lat0 + latGap);
            float effLat1 = (b == latBands - 1) ? lat1 : (lat1 - latGap);

            for (int s = 0; s < sectorCount; s++)
            {
                float lon0 = bandLonOffset + s * lonStep + lonGap;
                float lon1 = bandLonOffset + (s + 1) * lonStep - lonGap;
                float midLon = 0.5f * (lon0 + lon1);

                Vector3 tileCenterDir = SphericalToUnit(midLon, midLat);
                float checkerLayer = ((b + s) & 1) == 0 ? 0f : 1f;

                int panelCol = (s + b) % 3;
                int panelRow = (b + s * 2) % 3;

                int baseVertexIndex = vertices.Count;

                for (int sy = 0; sy < vertsPerSide; sy++)
                {
                    float ty = (float)sy / sub;
                    float lat = Mathf.Lerp(effLat0, effLat1, ty);
                    float sinLat = Mathf.Sin(lat);
                    float cosLat = Mathf.Cos(lat);

                    for (int sx = 0; sx < vertsPerSide; sx++)
                    {
                        float tx = (float)sx / sub;
                        float lon = Mathf.Lerp(lon0, lon1, tx);
                        float cosLon = Mathf.Cos(lon);
                        float sinLon = Mathf.Sin(lon);

                        Vector3 unitDir = new Vector3(cosLat * cosLon, sinLat, cosLat * sinLon);
                        // Tangente orizzontale lungo +longitudine (sempre valida anche ai poli)
                        Vector3 tanDir = new Vector3(-sinLon, 0f, cosLon);

                        vertices.Add(centerOS + unitDir * radius);
                        normals.Add(unitDir);
                        tangents.Add(new Vector4(tanDir.x, tanDir.y, tanDir.z, 1f));
                        uv0.Add(new Vector2(tx, ty));
                        uv1.Add(new Vector4(tileCenterDir.x, tileCenterDir.y, tileCenterDir.z, checkerLayer));
                        uv2.Add(new Vector2((panelCol + tx) / 3f, (panelRow + ty) / 3f));
                    }
                }

                for (int sy = 0; sy < sub; sy++)
                {
                    for (int sx = 0; sx < sub; sx++)
                    {
                        int i00 = baseVertexIndex + sy * vertsPerSide + sx;
                        int i10 = i00 + 1;
                        int i01 = i00 + vertsPerSide;
                        int i11 = i01 + 1;

                        // Cross(+dLat, +dLon) punta all'esterno della sfera in coordinate Unity left-handed
                        indices.Add(i00);
                        indices.Add(i01);
                        indices.Add(i11);

                        indices.Add(i00);
                        indices.Add(i11);
                        indices.Add(i10);
                    }
                }
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = $"IridiumVault_AdaptiveParallelSphere_{latBands}x{equatorCols}";
        if (vertices.Count > 65000)
        {
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetUVs(2, uv2);
        mesh.SetTriangles(indices, 0);

        Bounds bounds = new Bounds(centerOS, Vector3.one * (radius * 3.4f));
        mesh.bounds = bounds;
        return mesh;
    }

    private static Vector3 SphericalToUnit(float lonRad, float latRad)
    {
        float cosLat = Mathf.Cos(latRad);
        return new Vector3(cosLat * Mathf.Cos(lonRad), Mathf.Sin(latRad), cosLat * Mathf.Sin(lonRad)).normalized;
    }

    /// <summary>
    /// Proietta un punto sul cubo unitario [-1..1]^3 su una sfera unitaria minimizzando la distorsione agli angoli.
    /// </summary>
    private static Vector3 SpherizePoint(Vector3 p)
    {
        float x2 = p.x * p.x;
        float y2 = p.y * p.y;
        float z2 = p.z * p.z;

        float sx = p.x * Mathf.Sqrt(Mathf.Max(0f, 1f - (y2 * 0.5f) - (z2 * 0.5f) + (y2 * z2 / 3f)));
        float sy = p.y * Mathf.Sqrt(Mathf.Max(0f, 1f - (z2 * 0.5f) - (x2 * 0.5f) + (z2 * x2 / 3f)));
        float sz = p.z * Mathf.Sqrt(Mathf.Max(0f, 1f - (x2 * 0.5f) - (y2 * 0.5f) + (x2 * y2 / 3f)));

        return new Vector3(sx, sy, sz).normalized;
    }
}
