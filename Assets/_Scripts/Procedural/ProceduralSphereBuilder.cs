using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Generatore procedurale di sfere ad altissima risoluzione poligonale.
/// Risolve il problema visivo degli spigoli e delle sfaccettature visibili sulla silhouette
/// generando geometrie perfettamente continue (Icosphere o UV Sphere ad alta densità).
/// </summary>
public static class ProceduralSphereBuilder
{
    public enum SphereTopology
    {
        Icosphere,  // Distribuzione geodetica uniforme (nessuna convergenza polare)
        UVSphere    // Maglia a meridiani e paralleli (latitudine/longitudine classica)
    }

    private struct TriangleIndices
    {
        public int v1, v2, v3;
        public TriangleIndices(int v1, int v2, int v3)
        {
            this.v1 = v1;
            this.v2 = v2;
            this.v3 = v3;
        }
    }

    /// <summary>
    /// Crea una sfera procedurale ad altissima densità poligonale in base alla topologia scelta.
    /// </summary>
    public static Mesh CreateSmoothSphere(SphereTopology topology = SphereTopology.Icosphere, int resolution = 5, float radius = 0.5f)
    {
        if (topology == SphereTopology.UVSphere)
        {
            int rings = Mathf.Clamp(resolution * 16, 32, 160);
            int segments = Mathf.Clamp(resolution * 32, 64, 320);
            return CreateUVSphere(rings, segments, radius);
        }
        else
        {
            int subdivisions = Mathf.Clamp(resolution, 2, 6);
            return CreateIcosphere(subdivisions, radius);
        }
    }

    /// <summary>
    /// Genera una Icosphere geodetica con suddivisione triangolare uniforme.
    /// Subdivisions = 5 genera 20.480 triangoli e 10.242 vertici con curvatura perfetta da ogni angolazione.
    /// </summary>
    public static Mesh CreateIcosphere(int subdivisions = 5, float radius = 0.5f, string meshName = "Procedural_Icosphere_HighPoly")
    {
        Mesh mesh = new Mesh();
        mesh.name = $"{meshName}_Subdiv{subdivisions}";
        mesh.indexFormat = IndexFormat.UInt32;

        Dictionary<long, int> middlePointIndexCache = new Dictionary<long, int>();
        List<Vector3> geometry = new List<Vector3>();

        float t = (1f + Mathf.Sqrt(5f)) / 2f;

        // 12 vertici base dell'icosaedro normalizzati
        geometry.Add(new Vector3(-1f, t, 0f).normalized);
        geometry.Add(new Vector3(1f, t, 0f).normalized);
        geometry.Add(new Vector3(-1f, -t, 0f).normalized);
        geometry.Add(new Vector3(1f, -t, 0f).normalized);
        geometry.Add(new Vector3(0f, -1f, t).normalized);
        geometry.Add(new Vector3(0f, 1f, t).normalized);
        geometry.Add(new Vector3(0f, -1f, -t).normalized);
        geometry.Add(new Vector3(0f, 1f, -t).normalized);
        geometry.Add(new Vector3(t, 0f, -1f).normalized);
        geometry.Add(new Vector3(t, 0f, 1f).normalized);
        geometry.Add(new Vector3(-t, 0f, -1f).normalized);
        geometry.Add(new Vector3(-t, 0f, 1f).normalized);

        // 20 facce triangolari iniziali
        List<TriangleIndices> faces = new List<TriangleIndices>
        {
            new(0, 11, 5), new(0, 5, 1), new(0, 1, 7), new(0, 7, 10), new(0, 10, 11),
            new(1, 5, 9), new(5, 11, 4), new(11, 10, 2), new(10, 7, 6), new(7, 1, 8),
            new(3, 9, 4), new(3, 4, 2), new(3, 2, 6), new(3, 6, 8), new(3, 8, 9),
            new(4, 9, 5), new(2, 4, 11), new(6, 2, 10), new(8, 6, 7), new(9, 8, 1)
        };

        // Suddivisione iterativa
        for (int i = 0; i < subdivisions; i++)
        {
            List<TriangleIndices> faces2 = new List<TriangleIndices>(faces.Count * 4);
            foreach (var tri in faces)
            {
                int a = GetMiddlePoint(tri.v1, tri.v2, ref geometry, middlePointIndexCache);
                int b = GetMiddlePoint(tri.v2, tri.v3, ref geometry, middlePointIndexCache);
                int c = GetMiddlePoint(tri.v3, tri.v1, ref geometry, middlePointIndexCache);

                faces2.Add(new TriangleIndices(tri.v1, a, c));
                faces2.Add(new TriangleIndices(tri.v2, b, a));
                faces2.Add(new TriangleIndices(tri.v3, c, b));
                faces2.Add(new TriangleIndices(a, b, c));
            }
            faces = faces2;
        }

        // Calcolo UV di base sferiche per ogni vertice
        Vector2[] baseUvs = new Vector2[geometry.Count];
        for (int i = 0; i < geometry.Count; i++)
        {
            Vector3 v = geometry[i];
            float u = (Mathf.Atan2(v.x, v.z) / Mathf.PI + 1f) * 0.5f;
            float vCoord = Mathf.Asin(Mathf.Clamp(v.y, -1f, 1f)) / Mathf.PI + 0.5f;
            baseUvs[i] = new Vector2(u, vCoord);
        }

        // Risoluzione continuità UV sull'antimeridiano e duplicazione vertici di bordo
        List<Vector3> finalVertices = new List<Vector3>(geometry.Count);
        for (int i = 0; i < geometry.Count; i++)
        {
            finalVertices.Add(geometry[i] * radius);
        }

        List<Vector2> finalUvs = new List<Vector2>(baseUvs);
        List<int> finalTriangles = new List<int>(faces.Count * 3);
        Dictionary<long, int> duplicatedVertexCache = new Dictionary<long, int>();

        foreach (var tri in faces)
        {
            int i1 = tri.v1;
            int i2 = tri.v2;
            int i3 = tri.v3;

            Vector3 v1 = geometry[i1];
            Vector3 v2 = geometry[i2];
            Vector3 v3 = geometry[i3];

            float u1 = baseUvs[i1].x;
            float u2 = baseUvs[i2].x;
            float u3 = baseUvs[i3].x;

            bool isPole1 = (v1.x * v1.x + v1.z * v1.z) < 1e-6f;
            bool isPole2 = (v2.x * v2.x + v2.z * v2.z) < 1e-6f;
            bool isPole3 = (v3.x * v3.x + v3.z * v3.z) < 1e-6f;

            bool crossesSeam = false;
            int nonPoleCount = (isPole1 ? 0 : 1) + (isPole2 ? 0 : 1) + (isPole3 ? 0 : 1);

            if (nonPoleCount == 2)
            {
                float uA = !isPole1 ? u1 : (!isPole2 ? u2 : u3);
                float uB = !isPole3 ? u3 : (!isPole2 ? u2 : u1);
                if (Mathf.Abs(uA - uB) > 0.5f) crossesSeam = true;
            }
            else if (nonPoleCount == 3)
            {
                if (Mathf.Abs(u1 - u2) > 0.5f || Mathf.Abs(u2 - u3) > 0.5f || Mathf.Abs(u3 - u1) > 0.5f)
                    crossesSeam = true;
            }

            if (crossesSeam)
            {
                if (!isPole1 && u1 < 0.5f) u1 += 1.0f;
                if (!isPole2 && u2 < 0.5f) u2 += 1.0f;
                if (!isPole3 && u3 < 0.5f) u3 += 1.0f;
            }

            if (isPole1) u1 = (u2 + u3) * 0.5f;
            else if (isPole2) u2 = (u1 + u3) * 0.5f;
            else if (isPole3) u3 = (u1 + u2) * 0.5f;

            finalTriangles.Add(GetOrCreateVertex(i1, u1, baseUvs[i1].y, v1 * radius, baseUvs, finalVertices, finalUvs, duplicatedVertexCache));
            finalTriangles.Add(GetOrCreateVertex(i2, u2, baseUvs[i2].y, v2 * radius, baseUvs, finalVertices, finalUvs, duplicatedVertexCache));
            finalTriangles.Add(GetOrCreateVertex(i3, u3, baseUvs[i3].y, v3 * radius, baseUvs, finalVertices, finalUvs, duplicatedVertexCache));
        }

        mesh.vertices = finalVertices.ToArray();
        mesh.triangles = finalTriangles.ToArray();
        mesh.uv = finalUvs.ToArray();

        // Normali analitiche perfette orientate radialmente
        Vector3[] normals = new Vector3[finalVertices.Count];
        for (int i = 0; i < finalVertices.Count; i++)
        {
            normals[i] = finalVertices[i].normalized;
        }
        mesh.normals = normals;

        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        return mesh;
    }

    /// <summary>
    /// Genera una UV Sphere (meridiani e paralleli) ad altissima densità poligonale.
    /// Esempio: 96 anelli x 192 segmenti = 36.480 triangoli e 18.721 vertici, con cerchi perfetti in pianta e prospetto.
    /// </summary>
    public static Mesh CreateUVSphere(int rings = 96, int segments = 192, float radius = 0.5f, string meshName = "Procedural_UVSphere_HighPoly")
    {
        Mesh mesh = new Mesh();
        mesh.name = $"{meshName}_{rings}x{segments}";
        mesh.indexFormat = IndexFormat.UInt32;

        int vertCount = (rings + 1) * (segments + 1);
        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];
        Vector4[] tangents = new Vector4[vertCount];

        int vertIndex = 0;
        for (int i = 0; i <= rings; i++)
        {
            float v = (float)i / rings;
            float theta = v * Mathf.PI;
            float sinTheta = Mathf.Sin(theta);
            float cosTheta = Mathf.Cos(theta);

            for (int j = 0; j <= segments; j++)
            {
                float u = (float)j / segments;
                float phi = u * Mathf.PI * 2.0f;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                float x = sinTheta * cosPhi;
                float y = cosTheta;
                float z = sinTheta * sinPhi;

                Vector3 normal = new Vector3(x, y, z);
                vertices[vertIndex] = normal * radius;
                normals[vertIndex] = normal;
                uvs[vertIndex] = new Vector2(u, 1.0f - v);

                // Tangente orizzontale continua
                Vector3 tangentDir = new Vector3(-sinPhi, 0f, cosPhi).normalized;
                tangents[vertIndex] = new Vector4(tangentDir.x, tangentDir.y, tangentDir.z, -1.0f);

                vertIndex++;
            }
        }

        List<int> triangles = new List<int>(rings * segments * 6);
        for (int i = 0; i < rings; i++)
        {
            int row1 = i * (segments + 1);
            int row2 = (i + 1) * (segments + 1);

            for (int j = 0; j < segments; j++)
            {
                int p1 = row1 + j;
                int p2 = row1 + j + 1;
                int p3 = row2 + j;
                int p4 = row2 + j + 1;

                if (i != 0)
                {
                    triangles.Add(p1);
                    triangles.Add(p2);
                    triangles.Add(p3);
                }

                if (i != (rings - 1))
                {
                    triangles.Add(p2);
                    triangles.Add(p4);
                    triangles.Add(p3);
                }
            }
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.tangents = tangents;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();

        return mesh;
    }

    private static int GetOrCreateVertex(
        int origIdx,
        float targetU,
        float targetV,
        Vector3 pos,
        Vector2[] baseUvs,
        List<Vector3> vertices,
        List<Vector2> uvs,
        Dictionary<long, int> cache)
    {
        if (Mathf.Abs(targetU - baseUvs[origIdx].x) < 1e-5f)
            return origIdx;

        int quantizedU = Mathf.RoundToInt(targetU * 10000f);
        long key = ((long)origIdx << 32) ^ (long)(uint)quantizedU;

        if (cache.TryGetValue(key, out int existingIndex))
            return existingIndex;

        int newIndex = vertices.Count;
        vertices.Add(pos);
        uvs.Add(new Vector2(targetU, targetV));
        cache[key] = newIndex;
        return newIndex;
    }

    private static int GetMiddlePoint(int p1, int p2, ref List<Vector3> vertices, Dictionary<long, int> cache)
    {
        long smallerIndex = p1 < p2 ? p1 : p2;
        long greaterIndex = p1 < p2 ? p2 : p1;
        long key = (smallerIndex << 32) + greaterIndex;

        if (cache.TryGetValue(key, out int ret)) return ret;

        Vector3 point1 = vertices[p1];
        Vector3 point2 = vertices[p2];
        Vector3 middle = new Vector3((point1.x + point2.x) / 2f, (point1.y + point2.y) / 2f, (point1.z + point2.z) / 2f).normalized;

        int i = vertices.Count;
        vertices.Add(middle);
        cache.Add(key, i);
        return i;
    }
}
