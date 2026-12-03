using System.Collections.Generic;
using UnityEngine;

namespace SpaceGame.Procedural
{
    public enum AsteroidMorphology
    {
        RoundChunky,    // Vaga sagoma sferoidale con depressioni organiche e crateri
        RoundCratered,  // Sferoidale butterato da impatti multipli con orli rialzati
        RoundFaceted,   // Masso tondeggiante sfaccettato con piani di frattura rocciosi
        RoundDiamond,   // Sferoidale a trottola (stile Ryugu / Bennu) con leggera cresta equatoriale
        RoundLumpy,     // Sferoidale agglomerato con rilievi asimmetrici e dorsi rocciosi

        // Alias di compatibilità per codice esistente ed editor tool
        Oblong = RoundChunky,
        Cratered = RoundCratered,
        Fragmented = RoundFaceted,
        DiamondTop = RoundDiamond,
        ContactBinary = RoundLumpy
    }

    /// <summary>
    /// Generatore procedurale di geometrie 3D per asteroidi:
    /// Forma vagamente tondeggiante ma con ricche irregolarità, crateri e sfaccettature rocciose.
    /// Nessuna forma a nocciolina / clessidra: corpi celesti coerenti e fotorealistici.
    /// </summary>
    public static class RealisticAsteroidMeshGenerator
    {
        private struct ImpactCrater
        {
            public Vector3 center;
            public float radius;
            public float depth;
            public float rimHeight;

            public ImpactCrater(Vector3 c, float r, float d, float h)
            {
                center = c.normalized;
                radius = r;
                depth = d;
                rimHeight = h;
            }
        }

        private struct CleavagePlane
        {
            public Vector3 normal;
            public float offset;
            public float flattenStrength;

            public CleavagePlane(Vector3 n, float o, float s)
            {
                normal = n.normalized;
                offset = o;
                flattenStrength = s;
            }
        }

        /// <summary>
        /// Genera una mesh di asteroide tondeggiante e irregolare.
        /// </summary>
        public static Mesh GenerateAsteroidMesh(AsteroidMorphology morphology, int seed = 42, int resolution = 18, float baseRadius = 1.0f)
        {
            Random.State prevState = Random.state;
            Random.InitState(seed);

            Mesh mesh = new Mesh();
            mesh.name = $"Mesh_Asteroid_{morphology}_{seed}";

            List<Vector3> baseVertices;
            List<int> triangles;
            List<Vector2> uvs;

            BuildSpherifiedCube(resolution, out baseVertices, out triangles, out uvs);

            List<ImpactCrater> craters = GenerateCratersForMorphology(morphology);
            List<CleavagePlane> planes = GenerateCleavagePlanesForMorphology(morphology);

            int vertexCount = baseVertices.Count;
            Vector3[] deformedVertices = new Vector3[vertexCount];
            Color[] vertexColors = new Color[vertexCount];

            Vector3 axisScale = GetAxisScale(morphology);

            for (int i = 0; i < vertexCount; i++)
            {
                Vector3 spherePos = baseVertices[i];
                Vector3 pos = Vector3.Scale(spherePos, axisScale);

                // Modulazione delicata a diamante per RoundDiamond
                if (morphology == AsteroidMorphology.RoundDiamond)
                {
                    float eqDist = Mathf.Abs(pos.y);
                    float ridgeBulge = 1.0f + 0.12f * Mathf.Exp(-eqDist * eqDist * 8f);
                    pos.x *= ridgeBulge;
                    pos.z *= ridgeBulge;
                }

                // Rumore frattale 3D per dossi e rugosità naturali (senza deformare in nocciolina)
                float macroNoise = Evaluate3DNoise(pos * 2.2f + Vector3.one * (seed * 0.13f));
                float medNoise   = Evaluate3DNoise(pos * 4.8f + Vector3.one * (seed * 0.37f));
                float microNoise = Mathf.Abs(Evaluate3DNoise(pos * 8.2f + Vector3.one * (seed * 0.71f)) - 0.5f) * 2f;

                float displacement = (macroNoise - 0.5f) * 0.18f + (medNoise - 0.5f) * 0.08f + (microNoise - 0.5f) * 0.04f;
                pos += spherePos * displacement;

                float craterOcclusion = 1.0f;
                float ridgeMask = 0.5f;

                // Crateri concavi con bordo rialzato
                foreach (var crater in craters)
                {
                    float dist = Vector3.Distance(spherePos, crater.center);
                    if (dist < crater.radius)
                    {
                        float t = dist / crater.radius;
                        float bowl = -crater.depth * Mathf.Pow(1.0f - t * t, 1.8f);
                        float rim = crater.rimHeight * Mathf.Sin(t * Mathf.PI) * (1.0f - t * 0.5f);

                        pos += spherePos * (bowl + rim);

                        if (bowl < 0)
                        {
                            craterOcclusion = Mathf.Min(craterOcclusion, Mathf.Clamp01(0.4f + 0.6f * t));
                        }
                        if (rim > 0)
                        {
                            ridgeMask = Mathf.Max(ridgeMask, 0.5f + rim * 3f);
                        }
                    }
                }

                // Piani di sfaldamento roccioso (creano sfaccettature naturali)
                foreach (var plane in planes)
                {
                    float dot = Vector3.Dot(pos, plane.normal);
                    if (dot > plane.offset)
                    {
                        float excess = dot - plane.offset;
                        pos -= plane.normal * (excess * plane.flattenStrength);
                        if (Mathf.Abs(excess) < 0.12f)
                        {
                            ridgeMask = Mathf.Max(ridgeMask, 0.8f);
                        }
                    }
                }

                deformedVertices[i] = pos * baseRadius;

                float rough = Mathf.Clamp01(microNoise * 0.7f + medNoise * 0.3f);
                vertexColors[i] = new Color(Mathf.Clamp01(craterOcclusion), Mathf.Clamp01(ridgeMask), rough, 1.0f);
            }

            mesh.SetVertices(deformedVertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(vertexColors);

            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            Random.state = prevState;
            return mesh;
        }

        private static void BuildSpherifiedCube(int resolution, out List<Vector3> vertices, out List<int> triangles, out List<Vector2> uvs)
        {
            vertices = new List<Vector3>();
            triangles = new List<int>();
            uvs = new List<Vector2>();

            Vector3[] faceNormals = {
                Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back
            };

            for (int f = 0; f < 6; f++)
            {
                Vector3 localUp = faceNormals[f];
                Vector3 axisA = new Vector3(localUp.y, localUp.z, localUp.x);
                Vector3 axisB = Vector3.Cross(localUp, axisA);

                int offset = vertices.Count;

                for (int y = 0; y < resolution; y++)
                {
                    for (int x = 0; x < resolution; x++)
                    {
                        Vector2 percent = new Vector2(x, y) / (resolution - 1);
                        Vector3 pointOnUnitCube = localUp + (percent.x - 0.5f) * 2.0f * axisA + (percent.y - 0.5f) * 2.0f * axisB;
                        Vector3 pointOnUnitSphere = pointOnUnitCube.normalized;

                        vertices.Add(pointOnUnitSphere);

                        float u = 0.5f + Mathf.Atan2(pointOnUnitSphere.z, pointOnUnitSphere.x) / (2.0f * Mathf.PI);
                        float v = 0.5f - Mathf.Asin(Mathf.Clamp(pointOnUnitSphere.y, -1f, 1f)) / Mathf.PI;
                        uvs.Add(new Vector2(u, v));

                        if (x < resolution - 1 && y < resolution - 1)
                        {
                            int i = offset + x + y * resolution;
                            triangles.Add(i);
                            triangles.Add(i + resolution + 1);
                            triangles.Add(i + resolution);

                            triangles.Add(i);
                            triangles.Add(i + 1);
                            triangles.Add(i + resolution + 1);
                        }
                    }
                }
            }
        }

        private static Vector3 GetAxisScale(AsteroidMorphology morphology)
        {
            // Variazioni proporzionali lievi: sempre sagoma vagamente sferoidale
            switch (morphology)
            {
                case AsteroidMorphology.RoundChunky:
                    return new Vector3(1.10f, 0.96f, 1.04f);
                case AsteroidMorphology.RoundCratered:
                    return new Vector3(1.05f, 0.98f, 1.06f);
                case AsteroidMorphology.RoundFaceted:
                    return new Vector3(1.06f, 0.94f, 1.05f);
                case AsteroidMorphology.RoundDiamond:
                    return new Vector3(1.08f, 0.92f, 1.08f);
                case AsteroidMorphology.RoundLumpy:
                    return new Vector3(1.06f, 1.04f, 0.98f);
                default:
                    return Vector3.one;
            }
        }

        private static List<ImpactCrater> GenerateCratersForMorphology(AsteroidMorphology morphology)
        {
            List<ImpactCrater> craters = new List<ImpactCrater>();

            switch (morphology)
            {
                case AsteroidMorphology.RoundCratered:
                    craters.Add(new ImpactCrater(new Vector3(0.6f, 0.3f, 0.5f), 0.46f, 0.17f, 0.05f));
                    craters.Add(new ImpactCrater(new Vector3(-0.5f, -0.4f, 0.5f), 0.35f, 0.13f, 0.04f));
                    craters.Add(new ImpactCrater(new Vector3(0.1f, 0.8f, -0.4f), 0.30f, 0.11f, 0.03f));
                    craters.Add(new ImpactCrater(new Vector3(-0.6f, 0.2f, -0.6f), 0.26f, 0.09f, 0.02f));
                    break;

                case AsteroidMorphology.RoundChunky:
                    craters.Add(new ImpactCrater(new Vector3(0.5f, 0.4f, 0.6f), 0.38f, 0.14f, 0.04f));
                    craters.Add(new ImpactCrater(new Vector3(-0.6f, -0.3f, 0.4f), 0.32f, 0.12f, 0.03f));
                    craters.Add(new ImpactCrater(new Vector3(-0.2f, 0.7f, -0.5f), 0.28f, 0.10f, 0.03f));
                    break;

                case AsteroidMorphology.RoundDiamond:
                    craters.Add(new ImpactCrater(new Vector3(0.3f, 0.7f, 0.3f), 0.32f, 0.12f, 0.03f));
                    craters.Add(new ImpactCrater(new Vector3(-0.4f, -0.6f, 0.4f), 0.28f, 0.10f, 0.03f));
                    break;

                case AsteroidMorphology.RoundFaceted:
                    craters.Add(new ImpactCrater(new Vector3(0.2f, 0.6f, 0.6f), 0.28f, 0.10f, 0.03f));
                    break;

                case AsteroidMorphology.RoundLumpy:
                default:
                    craters.Add(new ImpactCrater(new Vector3(-0.5f, 0.5f, 0.4f), 0.34f, 0.13f, 0.04f));
                    craters.Add(new ImpactCrater(new Vector3(0.6f, -0.3f, 0.4f), 0.30f, 0.11f, 0.03f));
                    break;
            }

            return craters;
        }

        private static List<CleavagePlane> GenerateCleavagePlanesForMorphology(AsteroidMorphology morphology)
        {
            List<CleavagePlane> planes = new List<CleavagePlane>();

            switch (morphology)
            {
                case AsteroidMorphology.RoundFaceted:
                    planes.Add(new CleavagePlane(new Vector3(0.7f, 0.5f, 0.3f), 0.85f, 0.60f));
                    planes.Add(new CleavagePlane(new Vector3(-0.6f, 0.6f, -0.4f), 0.86f, 0.55f));
                    planes.Add(new CleavagePlane(new Vector3(-0.4f, -0.7f, 0.5f), 0.84f, 0.55f));
                    planes.Add(new CleavagePlane(new Vector3(0.5f, -0.6f, -0.5f), 0.87f, 0.50f));
                    break;

                case AsteroidMorphology.RoundDiamond:
                    planes.Add(new CleavagePlane(new Vector3(0.7f, 0.7f, 0.0f), 0.92f, 0.45f));
                    planes.Add(new CleavagePlane(new Vector3(-0.7f, 0.7f, 0.0f), 0.92f, 0.45f));
                    planes.Add(new CleavagePlane(new Vector3(0.0f, -0.7f, 0.7f), 0.92f, 0.45f));
                    break;

                case AsteroidMorphology.RoundChunky:
                    planes.Add(new CleavagePlane(new Vector3(0.7f, 0.7f, 0.0f), 0.90f, 0.40f));
                    break;

                case AsteroidMorphology.RoundLumpy:
                    planes.Add(new CleavagePlane(new Vector3(0.5f, 0.8f, -0.3f), 0.88f, 0.40f));
                    break;

                default:
                    break;
            }

            return planes;
        }

        private static float Evaluate3DNoise(Vector3 p)
        {
            float xy = Mathf.PerlinNoise(p.x, p.y);
            float yz = Mathf.PerlinNoise(p.y, p.z);
            float zx = Mathf.PerlinNoise(p.z, p.x);
            return (xy + yz + zx) / 3.0f;
        }
    }
}
