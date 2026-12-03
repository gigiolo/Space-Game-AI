using System.Collections.Generic;
using UnityEngine;

public static class IcosphereCreator
{
    private struct TriangleIndices 
    { 
        public int v1, v2, v3; 
        public TriangleIndices(int v1, int v2, int v3) { this.v1 = v1; this.v2 = v2; this.v3 = v3; } 
    }

    private static Dictionary<long, int> middlePointIndexCache;
    private static Dictionary<int, Mesh> _meshCache = new Dictionary<int, Mesh>();

    public static void ClearCache()
    {
        _meshCache.Clear();
    }

    public static Mesh Create(int recursionLevel)
    {
        if (_meshCache.ContainsKey(recursionLevel) && _meshCache[recursionLevel] != null)
            return _meshCache[recursionLevel];

        middlePointIndexCache = new Dictionary<long, int>();
        Mesh mesh = new Mesh();
        mesh.name = $"Icosphere_Res{recursionLevel}";

        List<Vector3> geometry = new List<Vector3>();

        float t = (1f + Mathf.Sqrt(5f)) / 2f;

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

        List<TriangleIndices> faces = new List<TriangleIndices>
        {
            new(0, 11, 5), new(0, 5, 1), new(0, 1, 7), new(0, 7, 10), new(0, 10, 11),
            new(1, 5, 9), new(5, 11, 4), new(11, 10, 2), new(10, 7, 6), new(7, 1, 8),
            new(3, 9, 4), new(3, 4, 2), new(3, 2, 6), new(3, 6, 8), new(3, 8, 9),
            new(4, 9, 5), new(2, 4, 11), new(6, 2, 10), new(8, 6, 7), new(9, 8, 1)
        };

        for (int i = 0; i < recursionLevel; i++)
        {
            List<TriangleIndices> faces2 = new List<TriangleIndices>();
            foreach (var tri in faces)
            {
                int a = GetMiddlePoint(tri.v1, tri.v2, ref geometry);
                int b = GetMiddlePoint(tri.v2, tri.v3, ref geometry);
                int c = GetMiddlePoint(tri.v3, tri.v1, ref geometry);
                faces2.Add(new TriangleIndices(tri.v1, a, c));
                faces2.Add(new TriangleIndices(tri.v2, b, a));
                faces2.Add(new TriangleIndices(tri.v3, c, b));
                faces2.Add(new TriangleIndices(a, b, c));
            }
            faces = faces2;
        }

        // Calcolo UV di base per ogni vertice
        Vector2[] baseUvs = new Vector2[geometry.Count];
        for (int i = 0; i < geometry.Count; i++)
        {
            Vector3 v = geometry[i];
            float u = (Mathf.Atan2(v.x, v.z) / Mathf.PI + 1f) * 0.5f;
            float vCoord = Mathf.Asin(Mathf.Clamp(v.y, -1f, 1f)) / Mathf.PI + 0.5f;
            baseUvs[i] = new Vector2(u, vCoord);
        }

        // Risoluzione seam (cucitura texture a 360°) e poli (singolarità polari)
        List<Vector3> finalVertices = new List<Vector3>(geometry);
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

            // Rileva se il triangolo attraversa il seam (antimeridiano) tra i vertici non polari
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

            // Se attraversa il seam, i vertici con U < 0.5 continuano in avanti (u += 1.0)
            if (crossesSeam)
            {
                if (!isPole1 && u1 < 0.5f) u1 += 1.0f;
                if (!isPole2 && u2 < 0.5f) u2 += 1.0f;
                if (!isPole3 && u3 < 0.5f) u3 += 1.0f;
            }

            // Se un vertice è esattamente sul polo, la sua coordinata U deve corrispondere alla media degli altri due vertici
            if (isPole1) u1 = (u2 + u3) * 0.5f;
            else if (isPole2) u2 = (u1 + u3) * 0.5f;
            else if (isPole3) u3 = (u1 + u2) * 0.5f;

            finalTriangles.Add(GetOrCreateVertex(i1, u1, baseUvs[i1].y, v1, baseUvs, finalVertices, finalUvs, duplicatedVertexCache));
            finalTriangles.Add(GetOrCreateVertex(i2, u2, baseUvs[i2].y, v2, baseUvs, finalVertices, finalUvs, duplicatedVertexCache));
            finalTriangles.Add(GetOrCreateVertex(i3, u3, baseUvs[i3].y, v3, baseUvs, finalVertices, finalUvs, duplicatedVertexCache));
        }

        mesh.indexFormat = finalVertices.Count > 65000
            ? UnityEngine.Rendering.IndexFormat.UInt32
            : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = finalVertices.ToArray();
        mesh.triangles = finalTriangles.ToArray();
        mesh.uv = finalUvs.ToArray();

        // Normali analitiche perfette per una sfera (v.normalized)
        Vector3[] normals = new Vector3[finalVertices.Count];
        for (int i = 0; i < finalVertices.Count; i++)
        {
            normals[i] = finalVertices[i].normalized;
        }
        mesh.normals = normals;

        // Tangenti corrette calcolate sulle UV continue
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        _meshCache[recursionLevel] = mesh;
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

    private static int GetMiddlePoint(int p1, int p2, ref List<Vector3> vertices)
    {
        long smallerIndex = p1 < p2 ? p1 : p2;
        long greaterIndex = p1 < p2 ? p2 : p1;
        long key = (smallerIndex << 32) + greaterIndex;

        if (middlePointIndexCache.TryGetValue(key, out int ret)) return ret;

        Vector3 point1 = vertices[p1];
        Vector3 point2 = vertices[p2];
        Vector3 middle = new Vector3((point1.x + point2.x) / 2f, (point1.y + point2.y) / 2f, (point1.z + point2.z) / 2f).normalized;

        int i = vertices.Count;
        vertices.Add(middle);
        middlePointIndexCache.Add(key, i);
        return i;
    }
}
