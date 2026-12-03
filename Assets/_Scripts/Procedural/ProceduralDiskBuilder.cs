using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Generatore procedurale di mesh disco anulare e archi curvati per il buco nero (Gargantua).
/// Crea geometrie ad alta densità con coordinate polari UV continue per lo scorrimento del plasma.
/// </summary>
public static class ProceduralDiskBuilder
{
    /// <summary>
    /// Genera un anello piatto (disco di accrescimento equatoriale) nel piano XZ.
    /// </summary>
    public static Mesh CreateAnnularDisk(float innerRadius = 1.6f, float outerRadius = 5.2f, int radialSegments = 128, int ringSegments = 16, string meshName = "BlackHole_AccretionDisk_Mesh")
    {
        Mesh mesh = new Mesh();
        mesh.name = meshName;
        mesh.indexFormat = (radialSegments * ringSegments > 65000) ? IndexFormat.UInt32 : IndexFormat.UInt16;

        int vertCount = (radialSegments + 1) * (ringSegments + 1);
        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];

        int triCount = radialSegments * ringSegments * 6;
        int[] triangles = new int[triCount];

        int vertIndex = 0;
        for (int r = 0; r <= ringSegments; r++)
        {
            float tRing = (float)r / ringSegments;
            float currentRadius = Mathf.Lerp(innerRadius, outerRadius, tRing);

            for (int s = 0; s <= radialSegments; s++)
            {
                float tSeg = (float)s / radialSegments;
                float angle = tSeg * Mathf.PI * 2.0f;

                float x = Mathf.Cos(angle) * currentRadius;
                float z = Mathf.Sin(angle) * currentRadius;

                vertices[vertIndex] = new Vector3(x, 0f, z);
                normals[vertIndex] = Vector3.up;
                // U: angolo radiale normalizzato [0, 1], V: raggio normalizzato da interno a esterno [0, 1]
                uvs[vertIndex] = new Vector2(tSeg, tRing);

                vertIndex++;
            }
        }

        int triIndex = 0;
        for (int r = 0; r < ringSegments; r++)
        {
            for (int s = 0; s < radialSegments; s++)
            {
                int current = r * (radialSegments + 1) + s;
                int next = current + radialSegments + 1;

                // Primo triangolo
                triangles[triIndex++] = current;
                triangles[triIndex++] = next;
                triangles[triIndex++] = current + 1;

                // Secondo triangolo
                triangles[triIndex++] = current + 1;
                triangles[triIndex++] = next;
                triangles[triIndex++] = next + 1;
            }
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        return mesh;
    }

    /// <summary>
    /// Genera un arco lensed curvo (per l'alone superiore/inferiore gravitazionale di Gargantua).
    /// </summary>
    public static Mesh CreateCurvedLensedHalo(float innerRadius = 1.3f, float outerRadius = 4.8f, int segments = 96, int rings = 12, bool isUpper = true, string meshName = "BlackHole_LensedHalo_Mesh")
    {
        Mesh mesh = new Mesh();
        mesh.name = meshName;

        int vertCount = (segments + 1) * (rings + 1);
        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Vector2[] uvs = new Vector2[vertCount];

        int triCount = segments * rings * 6;
        int[] triangles = new int[triCount];

        float signY = isUpper ? 1f : -1f;

        int vertIndex = 0;
        for (int r = 0; r <= rings; r++)
        {
            float tRing = (float)r / rings;
            float currentRadius = Mathf.Lerp(innerRadius, outerRadius, tRing);

            for (int s = 0; s <= segments; s++)
            {
                float tSeg = (float)s / segments;
                // Angolo da -PI/2 a +PI/2 (semicerchio superiore o inferiore)
                float angle = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, tSeg);

                float x = Mathf.Sin(angle) * currentRadius;
                float y = Mathf.Cos(angle) * currentRadius * signY;
                // Leggera curvatura sferica verso la camera per simulare la lente gravitazionale sferica
                float z = -Mathf.Sqrt(Mathf.Max(0f, outerRadius * outerRadius - currentRadius * currentRadius)) * 0.15f;

                vertices[vertIndex] = new Vector3(x, y, z);
                normals[vertIndex] = isUpper ? Vector3.back : Vector3.back;
                uvs[vertIndex] = new Vector2(tSeg, tRing);

                vertIndex++;
            }
        }

        int triIndex = 0;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int current = r * (segments + 1) + s;
                int next = current + segments + 1;

                if (isUpper)
                {
                    triangles[triIndex++] = current;
                    triangles[triIndex++] = next;
                    triangles[triIndex++] = current + 1;

                    triangles[triIndex++] = current + 1;
                    triangles[triIndex++] = next;
                    triangles[triIndex++] = next + 1;
                }
                else
                {
                    triangles[triIndex++] = current;
                    triangles[triIndex++] = current + 1;
                    triangles[triIndex++] = next;

                    triangles[triIndex++] = current + 1;
                    triangles[triIndex++] = next + 1;
                    triangles[triIndex++] = next;
                }
            }
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        return mesh;
    }
}
