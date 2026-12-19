#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Suite di test NUnit per l'anello di bagliore ottico periferico (Shader, Material, Prefab, Controller).
/// </summary>
[TestFixture]
public class OpticalGlowRingTests
{
    private const string SHADER_PATH = "Assets/Materials_Shader/Shader_OpticalGlowRing.shader";
    private const string SHADER_NAME = "Aetheris/OpticalGlowRing";
    private const string MATERIAL_PATH = "Assets/Materials_Shader/Mat_OpticalGlowRing.mat";
    private const string PREFAB_PATH = "Assets/Resources/OpticalGlowRing.prefab";

    [Test]
    public void Test01_Shader_ExistsCompilesAndMeetsURPSafetyContracts()
    {
        Assert.IsTrue(File.Exists(SHADER_PATH), "Shader mancante: " + SHADER_PATH);
        string src = File.ReadAllText(SHADER_PATH);

        Assert.IsTrue(src.Contains("\"RenderPipeline\" = \"UniversalPipeline\""), "Tag UniversalPipeline mancante.");
        Assert.IsTrue(src.Contains("CBUFFER_START(UnityPerMaterial)"), "CBUFFER_START(UnityPerMaterial) mancante (SRP Batcher).");
        Assert.IsTrue(src.Contains("Blend One One"), "Blend additivo 'Blend One One' mancante.");
        Assert.IsTrue(src.Contains("ZWrite Off"), "ZWrite Off mancante.");
        Assert.IsTrue(src.Contains("isnan(") && src.Contains("isinf("), "Guardie anti-NaN/anti-Inf mancanti.");
        Assert.IsTrue(src.Contains("angStep * INV_TWO_PI"), "Nyquist AA deve convertire angStep in cicli normalizzati [0,1) con INV_TWO_PI.");
        Assert.IsTrue(src.Contains("smoothstep(occR - edgeSoft, occR, d)"), "Il limbo di occlusione deve raggiungere 1.0 senza salto a d=occR.");
        Assert.IsTrue(src.Contains("tNear < lenPos"), "L'occlusione sferica deve usare l'intersezione anteriore tNear.");
        Assert.IsTrue(src.Contains("saturate(_StriationLengthVar) * 0.5 * saturate(_StriationStrength)"), "maxFeather deve usare il bound conservativo esatto 0.5.");
        Assert.IsFalse(src.Contains("fwidth(angle)"), "fwidth(angle) causa artefatti sulla cucitura +-PI.");
        Assert.IsFalse(src.Contains("#define INV_TWO_PI"), "INV_TWO_PI e' gia' definito da URP Core Macros.hlsl (evita warning di ridefinizione macro).");
        Assert.IsFalse(src.Contains("TransformWorldToHClip(posVS)"), "posVS e' in View Space: in modalita' WorldPlane usare TransformWViewToHClip(posVS).");

        string controllerSrc = File.ReadAllText("Assets/_Scripts/VFX/OpticalGlowRingController.cs");
        Assert.IsFalse(controllerSrc.Contains("_mpb.SetFloat(PropZTest"), "_ZTest non deve essere scritto in MaterialPropertyBlock (ignorato da ShaderLab).");

        Shader shader = Shader.Find(SHADER_NAME);
        Assert.IsNotNull(shader, "Shader.Find non ha trovato: " + SHADER_NAME);
        Assert.IsTrue(shader.isSupported, "Shader non supportato dalla pipeline corrente.");
        Assert.IsFalse(ShaderUtil.ShaderHasError(shader), "Lo shader presenta errori di compilazione.");

        ShaderMessage[] msgs = ShaderUtil.GetShaderMessages(shader);
        if (msgs != null && msgs.Length > 0)
        {
            foreach (var m in msgs)
            {
                Assert.Fail($"Shader message [{m.severity}] at {m.file}:{m.line}: {m.message}");
            }
        }
    }

    [Test]
    public void Test02_Material_UsesShaderAndMatchesReferenceBlueDefaults()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        Assert.IsNotNull(mat, "Materiale mancante: " + MATERIAL_PATH);
        Assert.IsNotNull(mat.shader);
        Assert.AreEqual(SHADER_NAME, mat.shader.name);
        Assert.AreEqual(3020, mat.renderQueue, "Render queue attesa: Transparent+20 (3020).");

        Color inner = mat.GetColor("_InnerColor");
        Color core = mat.GetColor("_CoreColor");
        Color outer = mat.GetColor("_OuterColor");
        Assert.Greater(inner.b, inner.r, "Il riferimento visivo deve avere componente blu dominante (inner).");
        Assert.Greater(core.b, core.r, "Il riferimento visivo deve avere componente blu dominante (core).");
        Assert.Greater(outer.b, outer.r, "Il riferimento visivo deve avere componente blu dominante (outer).");
        Assert.Greater(mat.GetFloat("_StriationDensity"), 100f, "Densita' striature troppo bassa per il look di riferimento.");
    }

    [Test]
    public void Test03_Prefab_LoadsFromResourcesAndHasValidSetup()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
        Assert.IsNotNull(prefab, "Prefab mancante: " + PREFAB_PATH);

        GameObject loaded = Resources.Load<GameObject>("OpticalGlowRing");
        Assert.IsNotNull(loaded, "Resources.Load<GameObject>(\"OpticalGlowRing\") ha restituito null.");

        MeshFilter mf = prefab.GetComponent<MeshFilter>();
        MeshRenderer mr = prefab.GetComponent<MeshRenderer>();
        OpticalGlowRingController ctrl = prefab.GetComponent<OpticalGlowRingController>();

        Assert.IsNotNull(mf, "MeshFilter mancante sul prefab.");
        Assert.IsNotNull(mf.sharedMesh, "Mesh mancante sul prefab.");
        Assert.IsNotNull(mr, "MeshRenderer mancante sul prefab.");
        Assert.IsNotNull(mr.sharedMaterial, "Materiale mancante sul prefab.");
        Assert.AreEqual(SHADER_NAME, mr.sharedMaterial.shader.name);
        Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode, "Shadow casting deve essere Off.");
        Assert.IsFalse(mr.receiveShadows, "Receive shadows deve essere Off.");
        Assert.IsNotNull(ctrl, "OpticalGlowRingController mancante sul prefab.");
    }

    [Test]
    public void Test04_DeriveOpticalPaletteFromLight_HandlesAllEdgeCases()
    {
        // Nero / intensita' zero -> nessun NaN
        OpticalGlowRingController.DeriveOpticalPaletteFromLight(Color.black, out Color bIn, out Color bCore, out Color bOut);
        Assert.AreEqual(Color.black, bIn);
        Assert.AreEqual(Color.black, bCore);
        Assert.AreEqual(Color.black, bOut);

        // Valori negativi -> clamp a zero
        OpticalGlowRingController.DeriveOpticalPaletteFromLight(new Color(-1f, -2f, -3f), out Color nIn, out Color nCore, out Color nOut);
        Assert.AreEqual(Color.black, nIn);
        Assert.AreEqual(Color.black, nCore);
        Assert.AreEqual(Color.black, nOut);

        // Luce HDR sovraesposta -> normalizzazione pulita
        OpticalGlowRingController.DeriveOpticalPaletteFromLight(new Color(8f, 4f, 1f), out Color hIn, out Color hCore, out Color hOut);
        Assert.IsFalse(float.IsNaN(hIn.r) || float.IsInfinity(hIn.r));
        Assert.Greater(hIn.r, hOut.r, "Il bordo interno deve essere piu' luminoso dell'alone esterno.");
        Assert.Greater(hCore.r, hOut.r, "La cresta deve essere piu' luminosa dell'alone esterno.");
        Assert.LessOrEqual(hIn.r, 2.0f, "La normalizzazione HDR deve evitare picchi incontrollati.");

        // Luce bianca pura -> palette valida, acromatica (nessuna tinta rossa/rosa sull'alone esterno) e senza NaN
        OpticalGlowRingController.DeriveOpticalPaletteFromLight(Color.white, out Color wIn, out Color wCore, out Color wOut);
        Assert.Greater(wIn.r, 1.0f);
        Assert.Greater(wCore.r, 1.0f);
        Assert.Greater(wOut.b, 0.5f);
        Assert.AreEqual(wOut.r, wOut.g, 1e-4f, "La luce bianca deve mantenere un alone esterno neutro (R==G).");
        Assert.AreEqual(wOut.g, wOut.b, 1e-4f, "La luce bianca deve mantenere un alone esterno neutro (G==B).");
    }

    [Test]
    public void Test05_Controller_PresetsAndIndependentMPBInstances()
    {
        Material sharedMat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        Assert.IsNotNull(sharedMat);
        Color originalMatCore = sharedMat.GetColor("_CoreColor");

        GameObject goA = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject goB = GameObject.CreatePrimitive(PrimitiveType.Quad);
        try
        {
            goA.GetComponent<MeshRenderer>().sharedMaterial = sharedMat;
            goB.GetComponent<MeshRenderer>().sharedMaterial = sharedMat;

            var ctrlA = goA.AddComponent<OpticalGlowRingController>();
            var ctrlB = goB.AddComponent<OpticalGlowRingController>();

            ctrlA.ApplyPreset(OpticalGlowRingController.ColorPreset.YellowDwarf_G);
            ctrlB.ApplyPreset(OpticalGlowRingController.ColorPreset.RedGiant_M);

            MaterialPropertyBlock mpbA = new MaterialPropertyBlock();
            MaterialPropertyBlock mpbB = new MaterialPropertyBlock();
            goA.GetComponent<MeshRenderer>().GetPropertyBlock(mpbA);
            goB.GetComponent<MeshRenderer>().GetPropertyBlock(mpbB);

            Color coreA = mpbA.GetColor("_CoreColor");
            Color coreB = mpbB.GetColor("_CoreColor");
            Assert.Greater(coreA.g, coreB.g, "Solar G deve avere piu' verde/giallo di Red Giant M.");
            Assert.AreEqual(originalMatCore, sharedMat.GetColor("_CoreColor"), "ApplyPreset non deve mutare il materiale condiviso.");

            // Verifica clamping su input estremi/negativi
            ctrlA.SetVisibility(-2f);
            Assert.AreEqual(0f, ctrlA.Visibility);
            ctrlA.SetVisibility(5f);
            Assert.AreEqual(1f, ctrlA.Visibility);
            ctrlA.SetRingWorldDiameter(-10f);
            Assert.GreaterOrEqual(ctrlA.RingWorldDiameter, 0.1f);
            ctrlA.SetIntensityMultiplier(-5f);
            goA.GetComponent<MeshRenderer>().GetPropertyBlock(mpbA);
            Assert.AreEqual(0f, mpbA.GetFloat("_OverallIntensity"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(goA);
            UnityEngine.Object.DestroyImmediate(goB);
        }
    }

    [Test]
    public void Test06_Controller_AutoFromLightAndOccluder()
    {
        GameObject lightGO = new GameObject("TestLight");
        GameObject ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject occGO = new GameObject("TestOccluder");
        try
        {
            Light l = lightGO.AddComponent<Light>();
            l.color = new Color(0.2f, 1.0f, 0.6f, 1f);
            l.intensity = 3.0f;

            var ctrl = ringGO.AddComponent<OpticalGlowRingController>();
            ctrl.SetLightSource(l, true);

            Assert.AreEqual(OpticalGlowRingController.ColorPreset.AutoFromLight, ctrl.CurrentPreset);
            Assert.Greater(ctrl.CoreColor.g, ctrl.CoreColor.r, "AutoFromLight deve riflettere il colore verde della luce.");

            // Quando la luce si spegne, la visibilita' effettiva nel MPB scende a 0
            l.enabled = false;
            ctrl.ApplyProperties();
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            ringGO.GetComponent<MeshRenderer>().GetPropertyBlock(mpb);
            Assert.AreEqual(0f, mpb.GetFloat("_Visibility"), "Con luce disabilitata e fadeWithLightEnabled, la visibilita' nel MPB deve essere 0.");

            // Test occlusore sferico
            occGO.transform.position = new Vector3(1f, 2f, 3f);
            ctrl.SetOccluder(occGO.transform, 2.5f);
            ringGO.GetComponent<MeshRenderer>().GetPropertyBlock(mpb);
            Assert.AreEqual(1f, mpb.GetFloat("_OccluderEnabled"));
            Assert.AreEqual(2.5f, mpb.GetFloat("_OccluderRadius"), 1e-4f);
            Vector4 c = mpb.GetVector("_OccluderCenterWS");
            Assert.AreEqual(1f, c.x, 1e-4f);
            Assert.AreEqual(2f, c.y, 1e-4f);
            Assert.AreEqual(3f, c.z, 1e-4f);

            ctrl.SetOccluder(null, 2.5f);
            ringGO.GetComponent<MeshRenderer>().GetPropertyBlock(mpb);
            Assert.AreEqual(0f, mpb.GetFloat("_OccluderEnabled"));

            // Regressione MPB stantio: se Light disabilitata o occlusore vengono distrutti, LateUpdate deve ripristinare il MPB
            var lateUpdate = typeof(OpticalGlowRingController).GetMethod(
                "LateUpdate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(lateUpdate, "LateUpdate mancante.");

            GameObject tempLightGO = new GameObject("TempLight");
            GameObject tempOccGO = new GameObject("TempOccluder");
            Light tempLight = tempLightGO.AddComponent<Light>();
            tempLight.enabled = false;
            ctrl.SetLightSource(tempLight, true);
            ctrl.SetOccluder(tempOccGO.transform, 1.5f);
            ringGO.GetComponent<MeshRenderer>().GetPropertyBlock(mpb);
            Assert.AreEqual(0f, mpb.GetFloat("_Visibility"));
            Assert.AreEqual(1f, mpb.GetFloat("_OccluderEnabled"));

            UnityEngine.Object.DestroyImmediate(tempLightGO);
            UnityEngine.Object.DestroyImmediate(tempOccGO);
            lateUpdate.Invoke(ctrl, null);
            ringGO.GetComponent<MeshRenderer>().GetPropertyBlock(mpb);
            Assert.AreEqual(1f, mpb.GetFloat("_Visibility"), "Dopo la distruzione della Light spenta, _Visibility deve tornare a 1.");
            Assert.AreEqual(0f, mpb.GetFloat("_OccluderEnabled"), "Dopo la distruzione dell'occlusore, _OccluderEnabled deve tornare a 0.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(lightGO);
            UnityEngine.Object.DestroyImmediate(ringGO);
            UnityEngine.Object.DestroyImmediate(occGO);
        }
    }

    [Test]
    public void Test07_PeriodicAngleNoise_IsSeamlessAtWrapBoundary()
    {
        // Ottave effettive dello shader per _StriationDensity = 300.0
        float[] buckets = { 36f, 126f, 300f, 555f };
        float[] seeds = { 11.3f, 47.7f, 131.9f, 293.1f };

        for (int i = 0; i < buckets.Length; i++)
        {
            float atZero = PeriodicAngleNoiseMirror(0.0f, buckets[i], seeds[i]);
            float atOne = PeriodicAngleNoiseMirror(1.0f, buckets[i], seeds[i]);
            float justBelow = PeriodicAngleNoiseMirror(1.0f - 1e-5f, buckets[i], seeds[i]);
            float justBelowNeg = PeriodicAngleNoiseMirror(-1e-5f, buckets[i], seeds[i]);
            float justAbove = PeriodicAngleNoiseMirror(1e-5f, buckets[i], seeds[i]);

            Assert.AreEqual(atZero, atOne, 1e-5f, "Cucitura rilevata tra 0 e 1 per bucket=" + buckets[i]);
            Assert.AreEqual(justBelow, justBelowNeg, 1e-4f, "Wrap negativo incoerente per bucket=" + buckets[i]);
            Assert.Less(Mathf.Abs(justBelow - justAbove), 0.05f, "Discontinuita' rilevata attorno a 0/1 per bucket=" + buckets[i]);
        }
    }

    [Test]
    public void Test08_DepthTestMode_UsesCachedMaterialVariantWithoutMutatingSharedAsset()
    {
        Material sourceMat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        Assert.IsNotNull(sourceMat);

        Material tempSharedMat = new Material(sourceMat) { name = "TempShared_ZTestTest" };
        tempSharedMat.SetFloat("_ZTest", (float)CompareFunction.Always);

        GameObject goA = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject goB = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject goC = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject cloneA = null;
        Material variantRef = null;
        int tempSharedMatId = tempSharedMat.GetInstanceID();
        try
        {
            goA.GetComponent<MeshRenderer>().sharedMaterial = tempSharedMat;
            goB.GetComponent<MeshRenderer>().sharedMaterial = tempSharedMat;
            goC.GetComponent<MeshRenderer>().sharedMaterial = tempSharedMat;

            var ctrlA = goA.AddComponent<OpticalGlowRingController>();
            var ctrlB = goB.AddComponent<OpticalGlowRingController>();
            var ctrlC = goC.AddComponent<OpticalGlowRingController>();

            ctrlA.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.LessEqual);
            variantRef = ctrlA.RingRenderer.sharedMaterial;

            Assert.AreNotSame(tempSharedMat, variantRef, "Cambiare ZTest deve usare una variante dedicata senza mutare il materiale condiviso.");
            Assert.AreEqual((float)CompareFunction.LessEqual, variantRef.GetFloat("_ZTest"), 1e-4f);
            Assert.AreEqual((float)CompareFunction.Always, tempSharedMat.GetFloat("_ZTest"), 1e-4f, "Il materiale condiviso non deve essere mutato.");
            Assert.AreSame(tempSharedMat, ctrlA.SharedBaseMaterial, "SharedBaseMaterial deve risalire al materiale base.");

            // Un altro ring con Always continua a usare direttamente il materiale condiviso
            ctrlB.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.Always);
            Assert.AreSame(tempSharedMat, ctrlB.RingRenderer.sharedMaterial);

            // Un terzo ring con LessEqual riusa la stessa variante in cache
            ctrlC.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.LessEqual);
            Assert.AreSame(variantRef, ctrlC.RingRenderer.sharedMaterial, "Piu' istanze con lo stesso ZTest devono condividere la variante in cache.");

            // Un clone dell'istanza con variante risale comunque al materiale base quando torna ad Always
            cloneA = UnityEngine.Object.Instantiate(goA);
            var ctrlClone = cloneA.GetComponent<OpticalGlowRingController>();
            Assert.AreSame(tempSharedMat, ctrlClone.SharedBaseMaterial);
            ctrlClone.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.Always);
            Assert.AreSame(tempSharedMat, ctrlClone.RingRenderer.sharedMaterial);

            // Ripristinando Always su A, ritorna al materiale condiviso
            ctrlA.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.Always);
            Assert.AreSame(tempSharedMat, ctrlA.RingRenderer.sharedMaterial);

            // RestoreBaseSharedMaterialForSave deve ripristinare il base material anche se i campi cache sono null (istanza inattiva/duplicata)
            ctrlC.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.LessEqual);
            var baseField = typeof(OpticalGlowRingController).GetField("_baseSharedMaterial", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var appliedField = typeof(OpticalGlowRingController).GetField("_appliedZTestVariant", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var restoreMethod = typeof(OpticalGlowRingController).GetMethod("RestoreBaseSharedMaterialForSave", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(baseField);
            Assert.IsNotNull(appliedField);
            Assert.IsNotNull(restoreMethod);
            baseField.SetValue(ctrlC, null);
            appliedField.SetValue(ctrlC, null);
            bool restored = (bool)restoreMethod.Invoke(ctrlC, null);
            Assert.IsTrue(restored, "RestoreBaseSharedMaterialForSave deve risolvere la variante da s_VariantToBase.");
            Assert.AreSame(tempSharedMat, ctrlC.RingRenderer.sharedMaterial);
        }
        finally
        {
            if (cloneA != null) UnityEngine.Object.DestroyImmediate(cloneA);
            UnityEngine.Object.DestroyImmediate(goA);
            UnityEngine.Object.DestroyImmediate(goB);
            UnityEngine.Object.DestroyImmediate(goC);
            if (variantRef != null && variantRef != tempSharedMat) UnityEngine.Object.DestroyImmediate(variantRef);
            UnityEngine.Object.DestroyImmediate(tempSharedMat);

            // Regressione VariantKey.GetHashCode: dopo DestroyImmediate, PruneInvalidVariants deve rimuovere effettivamente le entry morte
            var pruneMethod = typeof(OpticalGlowRingController).GetMethod("PruneInvalidVariants", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var variantsField = typeof(OpticalGlowRingController).GetField("s_ZTestVariants", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var reverseField = typeof(OpticalGlowRingController).GetField("s_VariantToBase", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (pruneMethod != null && variantsField != null && reverseField != null)
            {
                pruneMethod.Invoke(null, null);
                var variantsDict = variantsField.GetValue(null) as System.Collections.IDictionary;
                var reverseDict = reverseField.GetValue(null) as System.Collections.IDictionary;
                Assert.IsNotNull(variantsDict);
                Assert.IsNotNull(reverseDict);

                foreach (System.Collections.DictionaryEntry entry in variantsDict)
                {
                    var keyType = entry.Key.GetType();
                    var baseFieldInfo = keyType.GetField("BaseMaterial");
                    Material keyBase = baseFieldInfo != null ? baseFieldInfo.GetValue(entry.Key) as Material : null;
                    Assert.IsFalse(ReferenceEquals(keyBase, tempSharedMat), "s_ZTestVariants non deve trattenere il Material distrutto.");

                    var baseIdFieldInfo = keyType.GetField("BaseMaterialInstanceId");
                    if (baseIdFieldInfo != null)
                    {
                        int keyBaseId = (int)baseIdFieldInfo.GetValue(entry.Key);
                        Assert.AreNotEqual(tempSharedMatId, keyBaseId, "s_ZTestVariants non deve trattenere l'InstanceID del Material distrutto.");
                    }
                }
                if (!ReferenceEquals(variantRef, null))
                {
                    Assert.IsFalse(reverseDict.Contains(variantRef), "s_VariantToBase non deve trattenere la variante distrutta.");
                }
            }
        }
    }

    [Test]
    public void Test09_BakeToSharedMaterial_ResetsOccluderAndBakesToBaseMaterial()
    {
        Material sourceMat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        Assert.IsNotNull(sourceMat);

        Material tempSharedMat = new Material(sourceMat) { name = "TempShared_BakeTest" };
        tempSharedMat.SetFloat("_ZTest", (float)CompareFunction.Always);
        tempSharedMat.SetFloat("_OccluderEnabled", 1.0f);
        tempSharedMat.SetVector("_OccluderCenterWS", new Vector4(9f, 8f, 7f, 0f));

        GameObject ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject occGO = new GameObject("BakeTestOccluder");
        Material variantRef = null;
        try
        {
            ringGO.GetComponent<MeshRenderer>().sharedMaterial = tempSharedMat;
            occGO.transform.position = new Vector3(5f, 6f, 7f);

            var ctrl = ringGO.AddComponent<OpticalGlowRingController>();
            ctrl.SetOccluder(occGO.transform, 2.5f);
            ctrl.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.LessEqual);
            variantRef = ctrl.RingRenderer.sharedMaterial;
            Assert.AreNotSame(tempSharedMat, variantRef);

            ctrl.BakeToSharedMaterial();

            // L'occlusore per-istanza non deve mai essere salvato sul materiale condiviso
            Assert.AreEqual(0.0f, tempSharedMat.GetFloat("_OccluderEnabled"), 1e-4f, "BakeToSharedMaterial deve azzerare _OccluderEnabled.");
            Assert.AreEqual(Vector4.zero, tempSharedMat.GetVector("_OccluderCenterWS"), "BakeToSharedMaterial deve azzerare _OccluderCenterWS.");

            // Il bake deve scrivere sul materiale base (non sulla variante temporanea) e riallineare il renderer
            Assert.AreEqual((float)CompareFunction.LessEqual, tempSharedMat.GetFloat("_ZTest"), 1e-4f);
            Assert.AreSame(tempSharedMat, ctrl.RingRenderer.sharedMaterial, "Dopo il bake lo ZTest del materiale base coincide e il renderer deve tornare al materiale base.");

            // Il MPB dell'istanza conserva comunque la sua occlusione attiva
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            ctrl.RingRenderer.GetPropertyBlock(mpb);
            Assert.AreEqual(1.0f, mpb.GetFloat("_OccluderEnabled"), 1e-4f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(ringGO);
            UnityEngine.Object.DestroyImmediate(occGO);
            if (variantRef != null && variantRef != tempSharedMat) UnityEngine.Object.DestroyImmediate(variantRef);
            UnityEngine.Object.DestroyImmediate(tempSharedMat);
        }
    }

    [Test]
    public void Test10_ColorEditSwitchesPresetToCustom_WithoutClobbering()
    {
        GameObject ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject lightGO = new GameObject("PresetTestLight");
        try
        {
            Light l = lightGO.AddComponent<Light>();
            l.color = Color.green;

            var ctrl = ringGO.AddComponent<OpticalGlowRingController>();
            ctrl.SetLightSource(l, true);
            Assert.AreEqual(OpticalGlowRingController.ColorPreset.AutoFromLight, ctrl.CurrentPreset);

            SerializedObject so = new SerializedObject(ctrl);
            SerializedProperty innerProp = so.FindProperty("innerColor");
            SerializedProperty presetProp = so.FindProperty("colorPreset");

            Color customInner = new Color(1.4f, 0.2f, 0.9f, 1.0f);
            innerProp.colorValue = customInner;

            // Se l'utente modifica un colore senza toccare il preset, il preset deve passare a Custom
            bool switched = OpticalGlowRingControllerEditor.ApplyColorEditPresetTransition(so, true, false);
            Assert.IsTrue(switched);
            so.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreEqual(OpticalGlowRingController.ColorPreset.Custom, ctrl.CurrentPreset);
            Assert.AreEqual(customInner.r, ctrl.InnerColor.r, 1e-4f, "AutoFromLight non deve sovrascrivere il colore modificato manualmente.");
            Assert.AreEqual(customInner.g, ctrl.InnerColor.g, 1e-4f);
            Assert.AreEqual(customInner.b, ctrl.InnerColor.b, 1e-4f);

            // Se cambia il dropdown del preset, non forzare il passaggio a Custom
            ctrl.ApplyPreset(OpticalGlowRingController.ColorPreset.YellowDwarf_G);
            so.Update();
            bool switchedOnPresetChange = OpticalGlowRingControllerEditor.ApplyColorEditPresetTransition(so, true, true);
            Assert.IsFalse(switchedOnPresetChange);
            Assert.AreEqual((int)OpticalGlowRingController.ColorPreset.YellowDwarf_G, presetProp.enumValueIndex);

            // Se e' gia' Custom, restituisce false senza modifiche ridondanti
            so.FindProperty("colorPreset").enumValueIndex = (int)OpticalGlowRingController.ColorPreset.Custom;
            so.ApplyModifiedPropertiesWithoutUndo();
            so.Update();
            Assert.IsFalse(OpticalGlowRingControllerEditor.ApplyColorEditPresetTransition(so, true, false));

            // Verifica il set esatto di proprieta' tracciate (incluso chromaticShift)
            Assert.IsTrue(OpticalGlowRingControllerEditor.IsPresetColorProperty("innerColor"));
            Assert.IsTrue(OpticalGlowRingControllerEditor.IsPresetColorProperty("coreColor"));
            Assert.IsTrue(OpticalGlowRingControllerEditor.IsPresetColorProperty("outerColor"));
            Assert.IsTrue(OpticalGlowRingControllerEditor.IsPresetColorProperty("chromaticShift"));
            Assert.IsFalse(OpticalGlowRingControllerEditor.IsPresetColorProperty("ringRadius"));
            Assert.IsFalse(OpticalGlowRingControllerEditor.IsPresetColorProperty("colorPreset"));

            // Modifica di chromaticShift su preset nominale (ReferenceBlue) -> passa a Custom
            ctrl.ApplyPreset(OpticalGlowRingController.ColorPreset.ReferenceBlue);
            so.Update();
            so.FindProperty("chromaticShift").floatValue = 0.42f;
            Assert.IsTrue(OpticalGlowRingControllerEditor.ApplyColorEditPresetTransition(so, true, false));
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(OpticalGlowRingController.ColorPreset.Custom, ctrl.CurrentPreset);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(ringGO);
            UnityEngine.Object.DestroyImmediate(lightGO);
        }
    }

    [Test]
    public void Test11_ConfigureForStar_MatchesCoronaScalePaletteAndPlanetOccluder()
    {
        GameObject starGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        GameObject lightGO = new GameObject("TestSunLight");
        GameObject coronaGO = new GameObject("Sun_Corona");
        GameObject ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
        GameObject planetGO = new GameObject("TestPlanet");
        Material starMat = null;
        try
        {
            starGO.transform.localScale = new Vector3(3f, 3f, 3f);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            starMat = new Material(urpLit) { name = "TempStarMat_Test11" };
            if (starMat.HasProperty("_EmissionColor"))
            {
                starMat.SetColor("_EmissionColor", new Color(3.5f, 3.8f, 4.2f, 1f));
            }
            starGO.GetComponent<MeshRenderer>().sharedMaterial = starMat;

            Light starLight = lightGO.AddComponent<Light>();
            starLight.type = LightType.Directional;
            starLight.color = Color.white;
            starLight.intensity = 2.0f;
            lightGO.transform.SetParent(starGO.transform, false);

            coronaGO.transform.SetParent(starGO.transform, false);
            coronaGO.transform.localScale = new Vector3(22f, 22f, 22f);

            planetGO.transform.position = Vector3.zero;
            planetGO.transform.localScale = Vector3.one;
            SphereCollider sc = planetGO.AddComponent<SphereCollider>();
            sc.radius = 1.0f;

            ringGO.transform.SetParent(starGO.transform, false);
            var ctrl = ringGO.AddComponent<OpticalGlowRingController>();

            float planetR = OpticalGlowRingControllerEditor.ResolvePlanetWorldRadius(planetGO);
            Assert.AreEqual(1.0f, planetR, 1e-4f);

            OpticalGlowRingControllerEditor.ConfigureForStar(ctrl, starGO, starLight, planetGO.transform, planetR, false);

            Assert.AreEqual(22.0f, ctrl.RingWorldDiameter, 1e-4f, "Il diametro locale deve allinearsi alla Sun_Corona.");
            Assert.AreEqual(new Vector3(22f, 22f, 1f), ringGO.transform.localScale);
            Assert.AreEqual(OpticalGlowRingController.ColorPreset.WhiteDwarf_A, ctrl.CurrentPreset,
                "Una stella bianca/fredda (R < B in emissione) deve selezionare WhiteDwarf_A.");
            Assert.AreSame(starLight, ctrl.TargetLight);
            Assert.AreSame(planetGO.transform, ctrl.OccluderTransform);
            Assert.AreEqual(1.0f, ctrl.OccluderRadius, 1e-4f);
            Assert.AreEqual(0.75f, ctrl.OverallIntensity, 1e-4f);

            SerializedObject so = new SerializedObject(ctrl);
            Assert.IsFalse(so.FindProperty("distanceFadeEnabled").boolValue,
                "distanceFadeEnabled deve essere disattivo per stelle lontane (>400 u).");
            Assert.AreEqual(6.0f, so.FindProperty("maxOutputLuma").floatValue, 1e-4f);
            Assert.AreEqual(2.0f, so.FindProperty("referenceLightIntensity").floatValue, 1e-4f);

            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            ctrl.RingRenderer.GetPropertyBlock(mpb);
            Assert.AreEqual(1.0f, mpb.GetFloat("_OccluderEnabled"), 1e-4f);
            Assert.AreEqual(0.0f, mpb.GetFloat("_DistanceFadeEnabled"), 1e-4f);
            Assert.AreEqual(0.75f, mpb.GetFloat("_OverallIntensity"), 1e-4f);

            // Luce cromatica (ambra/arancione) -> deve scegliere AutoFromLight e riflettere la tinta calda
            starLight.color = new Color(1.0f, 0.55f, 0.15f, 1f);
            OpticalGlowRingControllerEditor.ConfigureForStar(ctrl, starGO, starLight, planetGO.transform, planetR, false);
            Assert.AreEqual(OpticalGlowRingController.ColorPreset.AutoFromLight, ctrl.CurrentPreset);
            Assert.Greater(ctrl.CoreColor.r, ctrl.CoreColor.b);

            // Senza Sun_Corona -> fallback proporzionato senza eccezioni
            UnityEngine.Object.DestroyImmediate(coronaGO);
            coronaGO = null;
            Assert.AreEqual(14.0f, OpticalGlowRingControllerEditor.ResolveStarRingLocalDiameter(starGO), 1e-4f);
        }
        finally
        {
            if (coronaGO != null) UnityEngine.Object.DestroyImmediate(coronaGO);
            UnityEngine.Object.DestroyImmediate(ringGO);
            UnityEngine.Object.DestroyImmediate(lightGO);
            UnityEngine.Object.DestroyImmediate(starGO);
            UnityEngine.Object.DestroyImmediate(planetGO);
            if (starMat != null) UnityEngine.Object.DestroyImmediate(starMat);
        }
    }

    [Test]
    public void Test12_StarAndOccluderResolution_HandlesEdgeCases()
    {
        Scene previousActive = SceneManager.GetActiveScene();
        Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        Material starMat = null;
        PlanetVisualData previewData = null;
        try
        {
            // 1. Sun_Light sotto Lighting_Rig (senza MeshRenderer) -> deve restituire Sun_Light, NON Lighting_Rig
            GameObject rigGO = new GameObject("Lighting_Rig");
            rigGO.transform.position = Vector3.zero;
            SceneManager.MoveGameObjectToScene(rigGO, tempScene);

            GameObject sunLightGO = new GameObject("Sun_Light");
            sunLightGO.transform.position = new Vector3(0f, 0f, 500f);
            Light sunLight = sunLightGO.AddComponent<Light>();
            sunLight.color = Color.white;
            sunLightGO.transform.SetParent(rigGO.transform, false);

            Assert.AreSame(sunLightGO, OpticalGlowRingControllerEditor.FindSceneStarObject(tempScene),
                "Se Sun_Mesh manca, non deve risalire a Lighting_Rig privo di MeshRenderer.");

            // Se invece il parent ha un MeshRenderer, risale al parent (disco stellare rinominato)
            GameObject customStarGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            customStarGO.name = "CustomStar";
            customStarGO.transform.SetParent(rigGO.transform, false);
            sunLightGO.transform.SetParent(customStarGO.transform, false);
            Assert.AreSame(customStarGO, OpticalGlowRingControllerEditor.FindSceneStarObject(tempScene));

            // 2. Occlusore: ignora OrbitalStructure chiamato "Planet" e trova il vero PlanetGenerator
            GameObject fakePlanetGO = new GameObject("Planet");
            fakePlanetGO.AddComponent<OrbitalStructure>();
            SceneManager.MoveGameObjectToScene(fakePlanetGO, tempScene);

            GameObject realPlanetRoot = new GameObject("Exoplanet_Root");
            SceneManager.MoveGameObjectToScene(realPlanetRoot, tempScene);
            GameObject genGO = new GameObject("Planet_Procedural");
            genGO.transform.SetParent(realPlanetRoot.transform, false);
            genGO.transform.localScale = new Vector3(2f, 2f, 2f);
            PlanetGenerator gen = genGO.AddComponent<PlanetGenerator>();
            previewData = ScriptableObject.CreateInstance<PlanetVisualData>();
            previewData.radius = 2.5f;
            gen.editorPreviewData = previewData;

            Assert.AreSame(genGO, OpticalGlowRingControllerEditor.FindPlanetOccluderInScene(tempScene),
                "Deve ignorare OrbitalStructure chiamato 'Planet' e trovare PlanetGenerator.");
            Assert.AreEqual(5.0f, OpticalGlowRingControllerEditor.ResolvePlanetWorldRadius(realPlanetRoot), 1e-4f,
                "Deve usare editorPreviewData.radius e lossyScale del PlanetGenerator quando SurfaceTransform e' null.");

            // 3. ResolveStarPreset: componenti negative di _EmissionColor non devono falsare WhiteDwarf_A
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            starMat = new Material(urpLit) { name = "TempStarMat_Test12" };
            if (starMat.HasProperty("_EmissionColor"))
            {
                starMat.SetColor("_EmissionColor", new Color(-0.5f, 0.0f, 0.0f, 1f));
                customStarGO.GetComponent<MeshRenderer>().sharedMaterial = starMat;
                Assert.AreEqual(OpticalGlowRingController.ColorPreset.AutoFromLight,
                    OpticalGlowRingControllerEditor.ResolveStarPreset(sunLight, customStarGO),
                    "Emissioni negative devono essere clampate a 0 prima dei rapporti cromatici.");

                // Emissione blu intensa -> BlueSupergiant_O
                starMat.SetColor("_EmissionColor", new Color(1.0f, 2.0f, 3.5f, 1f));
                Assert.AreEqual(OpticalGlowRingController.ColorPreset.BlueSupergiant_O,
                    OpticalGlowRingControllerEditor.ResolveStarPreset(sunLight, customStarGO));
            }
        }
        finally
        {
            if (previousActive.IsValid() && previousActive.isLoaded)
            {
                SceneManager.SetActiveScene(previousActive);
            }
            if (tempScene.IsValid() && tempScene.isLoaded)
            {
                EditorSceneManager.CloseScene(tempScene, true);
            }
            if (previewData != null) UnityEngine.Object.DestroyImmediate(previewData);
            if (starMat != null) UnityEngine.Object.DestroyImmediate(starMat);
        }
    }

    [Test]
    public void Test13_SpaceEngineOffAxisOptics_ContractsAndDefaults()
    {
        string shaderSrc = File.ReadAllText(SHADER_PATH);
        Assert.IsTrue(shaderSrc.Contains("_OffAxisParallax"), "Parametro _OffAxisParallax mancante.");
        Assert.IsTrue(shaderSrc.Contains("_EllipseDeformStrength"), "Parametro _EllipseDeformStrength mancante.");
        Assert.IsTrue(shaderSrc.Contains("_ArcSign") && shaderSrc.Contains("_ArcMaxCutoff") && shaderSrc.Contains("_ArcFeather"), "Parametri arc clipping mancanti.");
        Assert.IsTrue(shaderSrc.Contains("_ApertureClipStrength") && shaderSrc.Contains("_ApertureRadius"), "Parametri aperture clip mancanti.");
        Assert.IsTrue(shaderSrc.Contains("minThreshold = -1.0 - arcFeather"), "Soglia minima arc clipping deve azzerare il taglio a t=0.");
        Assert.IsTrue(shaderSrc.Contains("smoothstep(threshold - arcFeather, threshold + arcFeather, align)"), "Maschera d'arco deve scendere rigorosamente a 0.");
        Assert.IsTrue(shaderSrc.Contains("_RadialChromaticAberration"), "Parametro _RadialChromaticAberration mancante.");
        Assert.IsTrue(shaderSrc.Contains("_GhostFactors"), "Parametro _GhostFactors mancante.");
        Assert.IsTrue(shaderSrc.Contains("_EdgeFadeStart") && shaderSrc.Contains("_EdgeFadeEnd"), "Soglie falloff bordi mancanti.");
        Assert.IsTrue(shaderSrc.Contains("cosTheta"), "Calcolo cosTheta mancante.");
        Assert.IsTrue(shaderSrc.Contains("smoothstep(0.0, 0.14, cosTheta)"), "Fade dietro la camera cosTheta <= 0 mancante.");
        Assert.IsTrue(shaderSrc.Contains("EvaluateOpticalGhost"), "Funzione ghost secondari mancante.");
        Assert.IsTrue(shaderSrc.Contains("-offsetAR * _GhostFactors"), "I ghost devono giacere sul lato opposto alla sorgente.");

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
        Assert.IsNotNull(prefab);
        OpticalGlowRingController ctrl = prefab.GetComponent<OpticalGlowRingController>();
        Assert.IsNotNull(ctrl);
        Assert.AreEqual(OpticalGlowRingController.OrientationMode.ScreenSpaceOptics, ctrl.CurrentOrientationMode);
        Assert.Greater(ctrl.OffAxisParallax, 0f);
        Assert.Greater(ctrl.EllipseDeformStrength, 0f);
        Assert.AreEqual(1f, ctrl.ArcSign, 1e-4f);
        Assert.Less(ctrl.ArcStartDist, ctrl.ArcEndDist);
        Assert.Greater(ctrl.ArcFeather, 0f);
        Assert.Greater(ctrl.ApertureClipStrength, 0f);
        Assert.Greater(ctrl.RadialChromaticAberration, 0f);
        Assert.Greater(ctrl.GhostIntensity, 0f);
        Assert.Less(ctrl.EdgeFadeStart, ctrl.EdgeFadeEnd);
    }

    private static float Hash11Mirror(float p)
    {
        p = Mathf.Repeat(p * 0.1031f, 1f);
        p *= p + 33.33f;
        p *= p + p;
        return Mathf.Repeat(p, 1f);
    }

    private static float PeriodicAngleNoiseMirror(float theta01, float bucketCount, float seed)
    {
        float n = Mathf.Max(4.0f, Mathf.Round(bucketCount));
        float u = Mathf.Repeat(theta01, 1f) * n;
        float i0 = Mathf.Floor(u);
        float f = u - i0;
        f = f * f * (3.0f - 2.0f * f);

        float w0 = i0 - n * Mathf.Floor(i0 / n);
        if (w0 >= n) w0 -= n;
        if (w0 < 0.0f) w0 += n;
        float w1 = w0 + 1.0f;
        if (w1 >= n) w1 -= n;

        return Mathf.Lerp(Hash11Mirror(w0 + seed), Hash11Mirror(w1 + seed), f);
    }
}
#endif
