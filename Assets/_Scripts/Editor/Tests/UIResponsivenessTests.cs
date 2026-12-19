#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

[TestFixture]
public class UIResponsivenessTests
{
    [Test]
    public void ResponsiveCanvasScaler_GuaranteesReferenceBoundsAcrossAllFormFactors()
    {
        const float refW = 1080f;
        const float refH = 1920f;
        const float refAspect = refW / refH;

        (string name, int w, int h)[] devices =
        {
            ("Smartphone 16:9", 1080, 1920),
            ("Tall 19.5:9 (Dynamic Island)", 1179, 2556),
            ("Ultra-Tall 21:9", 1080, 2520),
            ("Tablet 4:3 (3:4 portrait)", 1536, 2048),
            ("Foldable 1:1", 1800, 1800),
            ("Foldable wide portrait", 2208, 1768)
        };

        foreach (var d in devices)
        {
            float aspect = (float)d.w / d.h;
            float match = ResponsiveCanvasScaler.ComputeAdaptiveMatch(aspect, refAspect);

            float logWidth = Mathf.Log(d.w / refW, 2f);
            float logHeight = Mathf.Log(d.h / refH, 2f);
            float scale = Mathf.Pow(2f, Mathf.Lerp(logWidth, logHeight, match));

            float logicalW = d.w / scale;
            float logicalH = d.h / scale;

            Assert.GreaterOrEqual(logicalW, refW - 0.5f, $"{d.name}: logical width under reference");
            Assert.GreaterOrEqual(logicalH, refH - 0.5f, $"{d.name}: logical height under reference");
        }
    }

    [Test]
    public void CameraAspectFitter_PreservesHorizontalFovOnTallScreensAndVerticalFovOnWideScreens()
    {
        const float refAspect = 9f / 16f;
        const float refVFov = 60f;
        const float maxVFov = 82f;

        // 16:9 baseline unchanged
        float fov16x9 = CameraAspectFitter.ComputeAdaptiveVerticalFov(9f / 16f, refAspect, refVFov, maxVFov);
        Assert.AreEqual(refVFov, fov16x9, 0.01f);

        // 19.5:9 and 21:9 expand vertical FOV to preserve horizontal FOV
        float fov19x9 = CameraAspectFitter.ComputeAdaptiveVerticalFov(1179f / 2556f, refAspect, refVFov, maxVFov);
        float fov21x9 = CameraAspectFitter.ComputeAdaptiveVerticalFov(9f / 21f, refAspect, refVFov, maxVFov);
        Assert.Greater(fov19x9, refVFov);
        Assert.Greater(fov21x9, fov19x9);
        Assert.LessOrEqual(fov21x9, maxVFov);

        // Check horizontal FOV matches reference on 21:9
        float refTanH = Mathf.Tan(refVFov * 0.5f * Mathf.Deg2Rad) * refAspect;
        float actualTanH = Mathf.Tan(fov21x9 * 0.5f * Mathf.Deg2Rad) * (9f / 21f);
        Assert.AreEqual(refTanH, actualTanH, 0.001f);

        // 4:3 tablet and 1:1 foldable preserve vertical FOV
        Assert.AreEqual(refVFov, CameraAspectFitter.ComputeAdaptiveVerticalFov(3f / 4f, refAspect, refVFov, maxVFov), 0.01f);
        Assert.AreEqual(refVFov, CameraAspectFitter.ComputeAdaptiveVerticalFov(1f, refAspect, refVFov, maxVFov), 0.01f);
    }

    [Test]
    public void SafeAreaHandler_ComputesNormalizedAnchorsAndRespectsEdgeToggles()
    {
        Rect dynamicIslandSafeArea = new Rect(0f, 102f, 1179f, 2277f);
        SafeAreaHandler.ComputeNormalizedSafeAnchors(
            dynamicIslandSafeArea, 1179, 2556,
            clampLeft: true, clampRight: true, clampBottom: true, clampTop: true,
            out Vector2 minAll, out Vector2 maxAll);

        Assert.AreEqual(0f, minAll.x, 0.0001f);
        Assert.AreEqual(102f / 2556f, minAll.y, 0.0001f);
        Assert.AreEqual(1f, maxAll.x, 0.0001f);
        Assert.AreEqual((102f + 2277f) / 2556f, maxAll.y, 0.0001f);

        // Disabling bottom clamp keeps bottom at 0 while clamping top notch
        SafeAreaHandler.ComputeNormalizedSafeAnchors(
            dynamicIslandSafeArea, 1179, 2556,
            clampLeft: true, clampRight: true, clampBottom: false, clampTop: true,
            out Vector2 minNoBottom, out Vector2 maxNoBottom);

        Assert.AreEqual(0f, minNoBottom.y, 0.0001f);
        Assert.AreEqual(maxAll.y, maxNoBottom.y, 0.0001f);
    }
}
#endif
