// --- File: _Scripts/Procedural/AstrolabeSphereBuilder.cs ---
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Genera le mesh procedurali per la Sfera Astrolabio delle Teorie Fisiche:
/// 1. Anelli orbitali tecnologici a sezione esagonale smussata (con raggio fisso per indice slot).
/// 2. Gemme/nodi ottaedrici incastonati lungo ciascun anello per indicare il livello della teoria (1..3).
/// </summary>
public static class AstrolabeSphereBuilder
{
    /// <summary>
    /// Crea una mesh ad anello (banda smussata a 6 lati di sezione) centrata nell'origine sul piano XZ.
    /// UV0.x = coordinata angolare [0..1] lungo la circonferenza.
    /// UV0.y = coordinata lungo il profilo della sezione [0..1].
    /// </summary>
    public static Mesh CreateRingMesh(
        float radius,
        float radialThickness = 0.018f,
        float axialHeight = 0.026f,
        int segments = 72)
    {
        int segs = Mathf.Clamp(segments, 24, 160);
        float r = Mathf.Max(0.05f, radius);
        float halfW = Mathf.Max(0.002f, radialThickness * 0.5f);
        float halfH = Mathf.Max(0.002f, axialHeight * 0.5f);
        float bevelW = halfW * 0.65f;
        float bevelH = halfH * 0.55f;

        // Profilo esagonale smussato nel piano (radialOffset, yOffset)
        Vector2[] profile = new Vector2[]
        {
            new Vector2(-halfW, 0f),
            new Vector2(-bevelW, halfH),
            new Vector2( bevelW, halfH),
            new Vector2( halfW, 0f),
            new Vector2( bevelW, -halfH),
            new Vector2(-bevelW, -halfH)
        };

        int pCount = profile.Length;
        // Duplichiamo i vertici per avere spigoli netti e tecnologici sulle facce della sezione
        var vertices = new List<Vector3>(segs * pCount * 4);
        var normals = new List<Vector3>(segs * pCount * 4);
        var uvs = new List<Vector2>(segs * pCount * 4);
        var triangles = new List<int>(segs * pCount * 6);

        for (int s = 0; s < segs; s++)
        {
            float t0 = (float)s / segs;
            float t1 = (float)(s + 1) / segs;
            float a0 = t0 * Mathf.PI * 2f;
            float a1 = t1 * Mathf.PI * 2f;

            Vector3 dir0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            Vector3 dir1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

            for (int p = 0; p < pCount; p++)
            {
                int pNext = (p + 1) % pCount;
                Vector2 prA = profile[p];
                Vector2 prB = profile[pNext];

                Vector3 v00 = dir0 * (r + prA.x) + Vector3.up * prA.y;
                Vector3 v10 = dir1 * (r + prA.x) + Vector3.up * prA.y;
                Vector3 v11 = dir1 * (r + prB.x) + Vector3.up * prB.y;
                Vector3 v01 = dir0 * (r + prB.x) + Vector3.up * prB.y;

                // Normale media della faccia del profilo
                Vector2 edge2D = prB - prA;
                Vector2 out2D = new Vector2(edge2D.y, -edge2D.x).normalized;
                Vector3 n0 = (dir0 * out2D.x + Vector3.up * out2D.y).normalized;
                Vector3 n1 = (dir1 * out2D.x + Vector3.up * out2D.y).normalized;

                int baseIdx = vertices.Count;
                vertices.Add(v00);
                vertices.Add(v10);
                vertices.Add(v11);
                vertices.Add(v01);

                normals.Add(n0);
                normals.Add(n1);
                normals.Add(n1);
                normals.Add(n0);

                float vA = (float)p / pCount;
                float vB = (float)(p + 1) / pCount;
                uvs.Add(new Vector2(t0, vA));
                uvs.Add(new Vector2(t1, vA));
                uvs.Add(new Vector2(t1, vB));
                uvs.Add(new Vector2(t0, vB));

                triangles.Add(baseIdx);
                triangles.Add(baseIdx + 2);
                triangles.Add(baseIdx + 1);

                triangles.Add(baseIdx);
                triangles.Add(baseIdx + 3);
                triangles.Add(baseIdx + 2);
            }
        }

        Mesh mesh = new Mesh
        {
            name = $"AstrolabeRing_R{r:F2}"
        };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Crea un prisma ottaedrico allungato (gemma/nodo di livello) a facce nette (flat-shaded).
    /// </summary>
    public static Mesh CreateLevelNodeMesh(float radius = 0.032f, float height = 0.055f)
    {
        float r = Mathf.Max(0.005f, radius);
        float h = Mathf.Max(0.005f, height * 0.5f);

        Vector3 top = new Vector3(0f, h, 0f);
        Vector3 bottom = new Vector3(0f, -h, 0f);
        Vector3[] eq = new Vector3[]
        {
            new Vector3( r, 0f,  0f),
            new Vector3( 0f, 0f,  r),
            new Vector3(-r, 0f,  0f),
            new Vector3( 0f, 0f, -r)
        };

        var vertices = new List<Vector3>(24);
        var normals = new List<Vector3>(24);
        var uvs = new List<Vector2>(24);
        var triangles = new List<int>(24);

        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            AddFlatTri(vertices, normals, uvs, triangles, top, eq[next], eq[i]);
            AddFlatTri(vertices, normals, uvs, triangles, bottom, eq[i], eq[next]);
        }

        Mesh mesh = new Mesh
        {
            name = "AstrolabeLevelNode"
        };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddFlatTri(
        List<Vector3> verts,
        List<Vector3> norms,
        List<Vector2> uvs,
        List<int> tris,
        Vector3 a,
        Vector3 b,
        Vector3 c)
    {
        int idx = verts.Count;
        Vector3 n = Vector3.Cross(b - a, c - a).normalized;

        verts.Add(a);
        verts.Add(b);
        verts.Add(c);

        norms.Add(n);
        norms.Add(n);
        norms.Add(n);

        uvs.Add(new Vector2(0.5f, 1f));
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(1f, 0f));

        tris.Add(idx);
        tris.Add(idx + 1);
        tris.Add(idx + 2);
    }
}
