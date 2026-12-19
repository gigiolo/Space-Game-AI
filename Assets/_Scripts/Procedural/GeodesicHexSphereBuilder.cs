// --- File: _Scripts/Procedural/GeodesicHexSphereBuilder.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Genera una sfera geodetica (poliedro di Goldberg G(n,0)) composta da una rete continua
/// di 12 pentagoni e 10*(n^2 - 1) esagoni con spigoli condivisi tra celle adiacenti.
/// Ogni triangolo della fan interna di ciascuna cella codifica:
/// - UV0.x: progressione radiale dal centro della cella (0) al bordo condiviso (1)
/// - UV0.y: apotema unitario h_i per il calcolo della distanza perpendicolare esatta dal bordo
/// - UV1: xyz = direzione unitaria del centro cella, w = hash deterministico [0..1)
/// - UV2: x = 1 se pentagono (0 se esagono), y = hash deterministico [0..1)
/// </summary>
public static class GeodesicHexSphereBuilder
{
    private struct EdgeKey : System.IEquatable<EdgeKey>
    {
        public readonly int a;
        public readonly int b;
        public readonly int step;

        public EdgeKey(int u, int v, int step)
        {
            a = u;
            b = v;
            this.step = step;
        }

        public bool Equals(EdgeKey other) => a == other.a && b == other.b && step == other.step;
        public override bool Equals(object obj) => obj is EdgeKey other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                int h = a * 73856093;
                h ^= b * 19349663;
                h ^= step * 83492791;
                return h;
            }
        }
    }

    private struct PrimalTri
    {
        public int a;
        public int b;
        public int c;
        public Vector3 circumcenterDir;
    }

    /// <summary>
    /// Crea la mesh sferica a esagoni e pentagoni centrata su <paramref name="centerOS"/> con raggio <paramref name="radius"/>.
    /// <paramref name="frequency"/> = 4 -> 162 celle (12 pentagoni + 150 esagoni).
    /// <paramref name="frequency"/> = 5 -> 252 celle (12 pentagoni + 240 esagoni).
    /// Supporta frequenze [2..24] per mantenere costante la dimensione delle celle su sfere più grandi.
    /// </summary>
    public static Mesh CreateHexPentSphere(int frequency = 5, float radius = 0.5f, Vector3 centerOS = default)
    {
        int n = Mathf.Clamp(frequency, 2, 24);
        float r = Mathf.Max(0.01f, radius);

        // 1. Icosaedro regolare orientato con vertice 0 al Polo Nord (0, 1, 0)
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] rawIcoVerts =
        {
            new Vector3(-1f,  t,  0f).normalized,
            new Vector3( 1f,  t,  0f).normalized,
            new Vector3(-1f, -t,  0f).normalized,
            new Vector3( 1f, -t,  0f).normalized,
            new Vector3( 0f, -1f,  t).normalized,
            new Vector3( 0f,  1f,  t).normalized,
            new Vector3( 0f, -1f, -t).normalized,
            new Vector3( 0f,  1f, -t).normalized,
            new Vector3( t,  0f, -1f).normalized,
            new Vector3( t,  0f,  1f).normalized,
            new Vector3(-t,  0f, -1f).normalized,
            new Vector3(-t,  0f,  1f).normalized
        };

        Quaternion poleAlign = Quaternion.FromToRotation(rawIcoVerts[0], Vector3.up);
        var primalVerts = new List<Vector3>(10 * n * n + 2);
        for (int i = 0; i < rawIcoVerts.Length; i++)
        {
            primalVerts.Add((poleAlign * rawIcoVerts[i]).normalized);
        }

        int[,] icoFaces =
        {
            { 0, 11, 5 }, { 0, 5, 1 }, { 0, 1, 7 }, { 0, 7, 10 }, { 0, 10, 11 },
            { 1, 5, 9 },  { 5, 11, 4 }, { 11, 10, 2 }, { 10, 7, 6 }, { 7, 1, 8 },
            { 3, 9, 4 },  { 3, 4, 2 }, { 3, 2, 6 }, { 3, 6, 8 }, { 3, 8, 9 },
            { 4, 9, 5 },  { 2, 4, 11 }, { 6, 2, 10 }, { 8, 6, 7 }, { 9, 8, 1 }
        };

        // 2. Suddivisione di frequenza n con condivisione esatta dei vertici sui bordi
        var edgeCache = new Dictionary<EdgeKey, int>(30 * n);
        int GetOrCreateEdgeVertex(int u, int v, int stepFromU)
        {
            if (u < v)
            {
                var key = new EdgeKey(u, v, stepFromU);
                if (!edgeCache.TryGetValue(key, out int idx))
                {
                    idx = primalVerts.Count;
                    primalVerts.Add(Vector3.Lerp(primalVerts[u], primalVerts[v], (float)stepFromU / n).normalized);
                    edgeCache.Add(key, idx);
                }
                return idx;
            }
            else
            {
                int stepFromMin = n - stepFromU;
                var key = new EdgeKey(v, u, stepFromMin);
                if (!edgeCache.TryGetValue(key, out int idx))
                {
                    idx = primalVerts.Count;
                    primalVerts.Add(Vector3.Lerp(primalVerts[v], primalVerts[u], (float)stepFromMin / n).normalized);
                    edgeCache.Add(key, idx);
                }
                return idx;
            }
        }

        var primalTris = new List<PrimalTri>(20 * n * n);
        int[,] grid = new int[n + 1, n + 1];

        for (int f = 0; f < 20; f++)
        {
            int ia = icoFaces[f, 0];
            int ib = icoFaces[f, 1];
            int ic = icoFaces[f, 2];

            Vector3 va = primalVerts[ia];
            Vector3 vb = primalVerts[ib];
            Vector3 vc = primalVerts[ic];

            for (int i = 0; i <= n; i++)
            {
                for (int j = 0; j <= n - i; j++)
                {
                    int k = n - i - j;
                    if (i == 0 && j == 0)
                    {
                        grid[i, j] = ia;
                    }
                    else if (i == n && j == 0)
                    {
                        grid[i, j] = ib;
                    }
                    else if (i == 0 && j == n)
                    {
                        grid[i, j] = ic;
                    }
                    else if (j == 0)
                    {
                        grid[i, j] = GetOrCreateEdgeVertex(ia, ib, i);
                    }
                    else if (i == 0)
                    {
                        grid[i, j] = GetOrCreateEdgeVertex(ia, ic, j);
                    }
                    else if (i + j == n)
                    {
                        grid[i, j] = GetOrCreateEdgeVertex(ib, ic, j);
                    }
                    else
                    {
                        Vector3 p = (k * va + i * vb + j * vc) / n;
                        grid[i, j] = primalVerts.Count;
                        primalVerts.Add(p.normalized);
                    }
                }
            }

            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n - i; j++)
                {
                    AddPrimalTriangle(primalTris, primalVerts, grid[i, j], grid[i + 1, j], grid[i, j + 1]);
                    if (i + j < n - 1)
                    {
                        AddPrimalTriangle(primalTris, primalVerts, grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]);
                    }
                }
            }
        }

        // 3. Costruzione adiacenza triangoli per ciascun vertice primale -> duale (Voronoi sferico)
        var incidentTris = new List<int>[primalVerts.Count];
        for (int v = 0; v < primalVerts.Count; v++)
        {
            incidentTris[v] = new List<int>(6);
        }
        for (int tIdx = 0; tIdx < primalTris.Count; tIdx++)
        {
            PrimalTri tri = primalTris[tIdx];
            incidentTris[tri.a].Add(tIdx);
            incidentTris[tri.b].Add(tIdx);
            incidentTris[tri.c].Add(tIdx);
        }

        // Stima conservativa dei vertici totali (~18 vertici per esagono)
        int approxVerts = primalVerts.Count * 18;
        var vertices = new List<Vector3>(approxVerts);
        var normals = new List<Vector3>(approxVerts);
        var uv0 = new List<Vector2>(approxVerts);
        var uv1 = new List<Vector4>(approxVerts);
        var uv2 = new List<Vector2>(approxVerts);
        var indices = new List<int>(approxVerts);

        var sortedRing = new List<(int triIdx, float angle)>(8);

        for (int vIdx = 0; vIdx < primalVerts.Count; vIdx++)
        {
            Vector3 cellCenterDir = primalVerts[vIdx];
            List<int> cellTris = incidentTris[vIdx];
            int kSides = cellTris.Count;
            if (kSides < 3) continue;

            // Sistema tangente locale per ordinare ciclicamente i circumcentri attorno a cellCenterDir
            Vector3 refAxis = Mathf.Abs(cellCenterDir.y) < 0.9f ? Vector3.up : Vector3.forward;
            Vector3 tU = Vector3.Cross(refAxis, cellCenterDir).normalized;
            Vector3 tV = Vector3.Cross(cellCenterDir, tU).normalized;

            sortedRing.Clear();
            for (int i = 0; i < kSides; i++)
            {
                int triIdx = cellTris[i];
                Vector3 cc = primalTris[triIdx].circumcenterDir;
                Vector3 delta = cc - cellCenterDir;
                float ang = Mathf.Atan2(Vector3.Dot(delta, tV), Vector3.Dot(delta, tU));
                sortedRing.Add((triIdx, ang));
            }
            sortedRing.Sort((x, y) => x.angle.CompareTo(y.angle));

            float isPentagon = (kSides == 5) ? 1f : 0f;
            float cellHash = HashCellDir(cellCenterDir);
            Vector3 centerPos = centerOS + cellCenterDir * r;
            Vector4 cellInfo = new Vector4(cellCenterDir.x, cellCenterDir.y, cellCenterDir.z, cellHash);
            Vector2 cellMeta = new Vector2(isPentagon, cellHash);

            for (int i = 0; i < kSides; i++)
            {
                int next = (i + 1) % kSides;
                Vector3 dirA = primalTris[sortedRing[i].triIdx].circumcenterDir;
                Vector3 dirB = primalTris[sortedRing[next].triIdx].circumcenterDir;

                // Garantisce avvolgimento uscente (front-face in coordinate Unity left-handed)
                if (Vector3.Dot(Vector3.Cross(dirA - cellCenterDir, dirB - cellCenterDir), cellCenterDir) < 0f)
                {
                    (dirA, dirB) = (dirB, dirA);
                }

                Vector3 edgeDir = (dirB - dirA).normalized;
                Vector3 toC = cellCenterDir - dirA;
                Vector3 perp = toC - edgeDir * Vector3.Dot(toC, edgeDir);
                float hUnit = Mathf.Max(0.01f, perp.magnitude);

                int baseVert = vertices.Count;

                vertices.Add(centerPos);
                vertices.Add(centerOS + dirA * r);
                vertices.Add(centerOS + dirB * r);

                normals.Add(cellCenterDir);
                normals.Add(dirA);
                normals.Add(dirB);

                uv0.Add(new Vector2(0f, hUnit));
                uv0.Add(new Vector2(1f, hUnit));
                uv0.Add(new Vector2(1f, hUnit));

                uv1.Add(cellInfo);
                uv1.Add(cellInfo);
                uv1.Add(cellInfo);

                uv2.Add(cellMeta);
                uv2.Add(cellMeta);
                uv2.Add(cellMeta);

                indices.Add(baseVert);
                indices.Add(baseVert + 1);
                indices.Add(baseVert + 2);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = $"SuperCondenser_GeodesicHexSphere_F{n}";
        if (vertices.Count > 65000)
        {
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetUVs(2, uv2);
        mesh.SetTriangles(indices, 0);
        mesh.bounds = new Bounds(centerOS, Vector3.one * (r * 2.3f));
        return mesh;
    }

    private static void AddPrimalTriangle(List<PrimalTri> tris, List<Vector3> verts, int ia, int ib, int ic)
    {
        Vector3 pa = verts[ia];
        Vector3 pb = verts[ib];
        Vector3 pc = verts[ic];
        Vector3 centroid = pa + pb + pc;

        Vector3 cc = Vector3.Cross(pb - pa, pc - pa);
        if (Vector3.Dot(cc, centroid) < 0f)
        {
            (ib, ic) = (ic, ib);
            cc = -cc;
        }

        Vector3 circumDir = cc.sqrMagnitude > 1e-10f ? cc.normalized : centroid.normalized;
        tris.Add(new PrimalTri
        {
            a = ia,
            b = ib,
            c = ic,
            circumcenterDir = circumDir
        });
    }

    private static float HashCellDir(Vector3 dir)
    {
        float d = Vector3.Dot(dir, new Vector3(12.9898f, 78.233f, 37.719f));
        float s = Mathf.Sin(d) * 43758.5453f;
        return s - Mathf.Floor(s);
    }
}
