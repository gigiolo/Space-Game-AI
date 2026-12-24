// --- File: _Scripts/Editor/Tests/OrbitalRingProceduralTests.cs ---
using NUnit.Framework;
using UnityEngine;

public class OrbitalRingProceduralTests
{
    [Test]
    public void Ring1SegmentMesh_HasValidGeometryAndThreeSubmeshes()
    {
        Mesh m = OrbitalRingMeshBuilder.CreateRing1SegmentMesh();
        AssertValidMesh(m, expectedSubmeshes: 3);
        AssertArcRadialBounds(m, expectedMinR: 1.28f, expectedMaxR: 1.37f);
        Object.DestroyImmediate(m);
    }

    [Test]
    public void Ring2HullMesh_ClearsMaxLevelSpheres()
    {
        // Al livello 5 le sfere hanno raggio ~0.40 centrate su ringRadius = 1.65 => bordo esterno = 2.05
        Mesh m = OrbitalRingMeshBuilder.CreateRing2HullSegmentMesh();
        AssertValidMesh(m, expectedSubmeshes: 3);
        AssertArcRadialBounds(m, expectedMinR: 2.08f, expectedMaxR: 2.28f);
        Object.DestroyImmediate(m);
    }

    [Test]
    public void Ring2PlasmaCoilsAndVanes_HaveValidGeometryAndClearSpheres()
    {
        Mesh coils = OrbitalRingMeshBuilder.CreateRing2PlasmaCoilSegmentMesh();
        AssertValidMesh(coils, expectedSubmeshes: 3);
        AssertArcRadialBounds(coils, expectedMinR: 2.08f, expectedMaxR: 2.29f);
        Object.DestroyImmediate(coils);

        Mesh vanes = OrbitalRingMeshBuilder.CreateRing2VanesSegmentMesh();
        AssertValidMesh(vanes, expectedSubmeshes: 3);
        AssertArcRadialBounds(vanes, expectedMinR: 2.10f, expectedMaxR: 2.26f);
        Assert.Greater(vanes.bounds.size.y, 0.45f, "Le alette verticali devono estendersi sopra e sotto il piano dell'anello.");
        Object.DestroyImmediate(vanes);
    }

    [Test]
    public void Ring3FieldArcMesh_HasValidSingleSubmeshOutsideRing2()
    {
        Mesh field = OrbitalRingMeshBuilder.CreateRing3FieldArcMesh();
        AssertValidMesh(field, expectedSubmeshes: 1);
        AssertArcRadialBounds(field, expectedMinR: 2.32f, expectedMaxR: 2.44f);
        Object.DestroyImmediate(field);
    }

    [Test]
    public void ConstructionGantries_HaveValidDualSubmeshesAndStayFlushWithRings()
    {
        Mesh g1R = OrbitalRingMeshBuilder.CreateConstructionGantryMesh(1.30f, 1.35f, 0.10f, 9.8f, 4, extendClockwise: true);
        AssertValidMesh(g1R, expectedSubmeshes: 2);
        AssertArcRadialBounds(g1R, expectedMinR: 1.29f, expectedMaxR: 1.36f);
        Assert.LessOrEqual(g1R.bounds.size.y, 0.11f, "Il traliccio destro dell'Anello 1 non deve sporgere verticalmente oltre lo scafo.");
        Object.DestroyImmediate(g1R);

        Mesh g1L = OrbitalRingMeshBuilder.CreateConstructionGantryMesh(1.30f, 1.35f, 0.10f, 9.8f, 4, extendClockwise: false);
        AssertValidMesh(g1L, expectedSubmeshes: 2);
        AssertArcRadialBounds(g1L, expectedMinR: 1.29f, expectedMaxR: 1.36f);
        Assert.LessOrEqual(g1L.bounds.size.y, 0.11f, "Il traliccio sinistro dell'Anello 1 non deve sporgere verticalmente oltre lo scafo.");
        Object.DestroyImmediate(g1L);

        Mesh g2R = OrbitalRingMeshBuilder.CreateConstructionGantryMesh(2.13f, 2.23f, 0.14f, 10f, 6, extendClockwise: true);
        AssertValidMesh(g2R, expectedSubmeshes: 2);
        AssertArcRadialBounds(g2R, expectedMinR: 2.12f, expectedMaxR: 2.24f);
        Assert.LessOrEqual(g2R.bounds.size.y, 0.15f, "Il traliccio destro dell'Anello 2 non deve sporgere verticalmente oltre lo scafo.");
        Object.DestroyImmediate(g2R);

        Mesh g2L = OrbitalRingMeshBuilder.CreateConstructionGantryMesh(2.13f, 2.23f, 0.14f, 10f, 6, extendClockwise: false);
        AssertValidMesh(g2L, expectedSubmeshes: 2);
        AssertArcRadialBounds(g2L, expectedMinR: 2.12f, expectedMaxR: 2.24f);
        Assert.LessOrEqual(g2L.bounds.size.y, 0.15f, "Il traliccio sinistro dell'Anello 2 non deve sporgere verticalmente oltre lo scafo.");
        Object.DestroyImmediate(g2L);
    }

    [TestCase(18, 60f)]
    [TestCase(6, 60f)]
    [TestCase(4, 60f)]
    public void PincerGrowth_CoversFullCircleWithoutGapsOrOverlaps(int totalSteps, float anchorDeg)
    {
        float arc = 360f / totalSteps;
        bool[] covered = new bool[totalSteps];

        for (int i = 0; i < totalSteps; i++)
        {
            float startDeg = OrbitalRingController.GetPincerStartAngle(i, totalSteps, anchorDeg);
            // Primo segmento deve essere centrato su anchorDeg (Ore 2 = 60°)
            if (i == 0)
            {
                Assert.AreEqual(anchorDeg, startDeg + arc * 0.5f, 0.001f);
            }

            float relative = Mathf.Repeat(startDeg - (anchorDeg - arc * 0.5f), 360f);
            int bucket = Mathf.RoundToInt(relative / arc) % totalSteps;
            Assert.IsFalse(covered[bucket], $"Sovrapposizione allo step {i} (bucket {bucket}, start={startDeg})");
            covered[bucket] = true;
        }

        for (int b = 0; b < totalSteps; b++)
        {
            Assert.IsTrue(covered[b], $"Buco di copertura al bucket {b}");
        }

        // L'ultimo fronte prima della chiusura deve centrarsi sul lato opposto (anchor + 180° = Ore 8 / 240°)
        OrbitalRingController.GetPincerFrontAngles(totalSteps - 1, totalSteps, anchorDeg, out float rEdge, out float lEdge);
        float gap = Mathf.Repeat(lEdge - rEdge, 360f);
        Assert.AreEqual(arc, gap, 0.01f, "L'ultimo gap prima della chiusura deve essere esattamente un segmento.");
        float gapMid = Mathf.Repeat(rEdge + gap * 0.5f, 360f);
        Assert.AreEqual(Mathf.Repeat(anchorDeg + 180f, 360f), gapMid, 0.01f, "Il punto di chiusura deve trovarsi alle Ore 8 (opposto a Ore 2).");
    }

    [Test]
    public void MegastructureDefaultStageTitles_Match40StageDesign()
    {
        Assert.AreEqual(40, OrbitalMegastructureManager.DefaultTotalRingStages);
        StringAssert.Contains("Anello I", OrbitalMegastructureManager.GetDefaultStageTitle(0));
        StringAssert.Contains("Anello I", OrbitalMegastructureManager.GetDefaultStageTitle(17));
        StringAssert.Contains("Anello II • Scafo", OrbitalMegastructureManager.GetDefaultStageTitle(18));
        StringAssert.Contains("Anello II • Bobine", OrbitalMegastructureManager.GetDefaultStageTitle(24));
        StringAssert.Contains("Anello II • Vele", OrbitalMegastructureManager.GetDefaultStageTitle(30));
        StringAssert.Contains("Anello III • Campo", OrbitalMegastructureManager.GetDefaultStageTitle(36));
        StringAssert.Contains("Anello III • Campo", OrbitalMegastructureManager.GetDefaultStageTitle(39));
    }

    private static void AssertValidMesh(Mesh m, int expectedSubmeshes)
    {
        Assert.IsNotNull(m);
        Assert.Greater(m.vertexCount, 0);
        Assert.AreEqual(expectedSubmeshes, m.subMeshCount, $"Submesh errate per {m.name}");
        Vector3[] verts = m.vertices;
        Vector3[] norms = m.normals;
        Vector4[] tans = m.tangents;
        Assert.AreEqual(verts.Length, norms.Length);
        Assert.AreEqual(verts.Length, tans.Length);

        for (int i = 0; i < verts.Length; i++)
        {
            Assert.IsFalse(float.IsNaN(verts[i].x) || float.IsNaN(verts[i].y) || float.IsNaN(verts[i].z), $"NaN in vertice {i} di {m.name}");
            Assert.Greater(norms[i].sqrMagnitude, 0.5f, $"Normale nulla al vertice {i} di {m.name}");
        }
    }

    private static void AssertArcRadialBounds(Mesh m, float expectedMinR, float expectedMaxR)
    {
        Vector3[] verts = m.vertices;
        float minR = float.MaxValue;
        float maxR = float.MinValue;
        for (int i = 0; i < verts.Length; i++)
        {
            float r = Mathf.Sqrt(verts[i].x * verts[i].x + verts[i].z * verts[i].z);
            if (r < minR) minR = r;
            if (r > maxR) maxR = r;
        }
        Assert.GreaterOrEqual(minR, expectedMinR, $"{m.name} rMin={minR:F3} < {expectedMinR:F3}");
        Assert.LessOrEqual(maxR, expectedMaxR, $"{m.name} rMax={maxR:F3} > {expectedMaxR:F3}");
    }
}
