using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[CustomEditor(typeof(OpticalGlowRingController))]
public class OpticalGlowRingControllerEditor : Editor
{
    private const string MATERIAL_PATH = "Assets/Materials_Shader/Mat_OpticalGlowRing.mat";
    private const string PREFAB_PATH = "Assets/Resources/OpticalGlowRing.prefab";
    private const string SHADER_NAME = "Aetheris/OpticalGlowRing";
    public const string STAR_RING_OBJECT_NAME = "Sun_OpticalGlowRing";

    public override void OnInspectorGUI()
    {
        OpticalGlowRingController controller = (OpticalGlowRingController)target;

        EditorGUILayout.Space(4);
        EditorGUILayout.HelpBox(
            "ANELLO DI BAGLIORE OTTICO (DINAMICA SPACEENGINE)\n" +
            "Modalita' ScreenSpaceOptics: parallasse off-axis, deformazione ellittica, arco cat's-eye, " +
            "ghost opposti sull'asse e aberrazione cromatica radiale. Usa MaterialPropertyBlock per istanza.",
            MessageType.Info);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Preset Rapidi", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Ref Blue")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.ReferenceBlue);
        if (GUILayout.Button("Auto Light")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.AutoFromLight);
        if (GUILayout.Button("Solar G")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.YellowDwarf_G);
        if (GUILayout.Button("Blue O")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.BlueSupergiant_O);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Red M")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.RedGiant_M);
        if (GUILayout.Button("White A")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.WhiteDwarf_A);
        if (GUILayout.Button("Pulsar")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.NeutronPulsar);
        if (GUILayout.Button("Emerald")) ApplyPresetWithUndo(controller, OpticalGlowRingController.ColorPreset.EmeraldAnomaly);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        DrawTrackedInspector();

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Aggiorna Istanza"))
        {
            controller.ApplyProperties();
            SceneView.RepaintAll();
        }

        if (GUILayout.Button("Salva su Materiale"))
        {
            controller.EnsureReferences();
            Material baseMat = controller.SharedBaseMaterial;
            if (baseMat != null)
            {
                Undo.RecordObject(baseMat, "Bake Optical Glow Ring to Material");
                controller.BakeToSharedMaterial();
                AssetDatabase.SaveAssets();
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawTrackedInspector()
    {
        serializedObject.Update();

        bool colorPropChanged = false;
        bool presetPropChanged = false;

        SerializedProperty iterator = serializedObject.GetIterator();
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (iterator.name == "m_Script")
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.PropertyField(iterator, true);
                }
                continue;
            }

            bool isColorField = IsPresetColorProperty(iterator.name);
            bool isPresetField = iterator.name == "colorPreset";

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(iterator, true);
            if (EditorGUI.EndChangeCheck())
            {
                if (isColorField) colorPropChanged = true;
                if (isPresetField) presetPropChanged = true;
            }
        }

        ApplyColorEditPresetTransition(serializedObject, colorPropChanged, presetPropChanged);
        serializedObject.ApplyModifiedProperties();
    }

    internal static bool IsPresetColorProperty(string propertyName)
    {
        return propertyName == "innerColor" ||
               propertyName == "coreColor" ||
               propertyName == "outerColor" ||
               propertyName == "chromaticShift";
    }

    internal static bool ApplyColorEditPresetTransition(SerializedObject so, bool colorPropChanged, bool presetPropChanged)
    {
        if (so == null || !colorPropChanged || presetPropChanged)
        {
            return false;
        }

        SerializedProperty presetProp = so.FindProperty("colorPreset");
        if (presetProp != null && presetProp.enumValueIndex != (int)OpticalGlowRingController.ColorPreset.Custom)
        {
            presetProp.enumValueIndex = (int)OpticalGlowRingController.ColorPreset.Custom;
            return true;
        }

        return false;
    }

    private static void ApplyPresetWithUndo(OpticalGlowRingController controller, OpticalGlowRingController.ColorPreset preset)
    {
        Undo.RecordObject(controller, "Change Optical Glow Ring Preset");
        controller.ApplyPreset(preset);
        EditorUtility.SetDirty(controller);
        SceneView.RepaintAll();
    }

    [MenuItem("Space Game/VFX/Crea Anello di Bagliore Ottico")]
    [MenuItem("GameObject/Aetheris/Anello di Bagliore Ottico", false, 15)]
    public static void CreateOpticalGlowRingObject(MenuCommand command)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "OpticalGlowRing";

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            Object.DestroyImmediate(col);
        }

        GameObject parent = command != null ? command.context as GameObject : null;
        if (parent != null)
        {
            GameObjectUtility.SetParentAndAlign(go, parent);
        }

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (mat == null)
        {
            Shader shader = Shader.Find(SHADER_NAME);
            if (shader != null)
            {
                mat = new Material(shader);
            }
        }
        if (mat != null)
        {
            mr.sharedMaterial = mat;
        }

        OpticalGlowRingController ctrl = go.AddComponent<OpticalGlowRingController>();
        if (parent != null)
        {
            Light parentLight = parent.GetComponent<Light>();
            if (parentLight == null)
            {
                parentLight = parent.GetComponentInChildren<Light>(true);
            }
            if (parentLight != null)
            {
                ctrl.SetLightSource(parentLight, true);
            }
        }
        else
        {
            ctrl.ApplyPreset(OpticalGlowRingController.ColorPreset.ReferenceBlue);
        }

        Undo.RegisterCreatedObjectUndo(go, "Create Optical Glow Ring");
        Selection.activeObject = go;
    }

    [MenuItem("Space Game/VFX/Applica Anello Ottico alla Stella (Scena Attiva)")]
    public static OpticalGlowRingController ApplyOpticalGlowRingToActiveSceneStar()
    {
        Scene activeScene = EditorSceneManager.GetActiveScene();
        GameObject starGO = FindSceneStarObject(activeScene);
        if (starGO == null)
        {
            Debug.LogWarning("[OpticalGlowRingControllerEditor] Nessuna stella trovata nella scena attiva (cercati 'Sun_Mesh' e 'Sun_Light').");
            return null;
        }

        Light starLight = starGO.GetComponentInChildren<Light>(true);
        if (starLight == null)
        {
            GameObject sunLightGO = FindInSceneByName(starGO.scene, "Sun_Light", false);
            if (sunLightGO != null)
            {
                starLight = sunLightGO.GetComponent<Light>();
            }
        }

        Transform occluder = null;
        float occluderRadius = 1.0f;
        GameObject planetGO = FindPlanetOccluderInScene(activeScene);
        if (planetGO != null)
        {
            occluder = planetGO.transform;
            occluderRadius = ResolvePlanetWorldRadius(planetGO);
        }

        Transform existing = starGO.transform.Find(STAR_RING_OBJECT_NAME);
        GameObject ringGO;
        bool created = false;
        if (existing != null)
        {
            ringGO = existing.gameObject;
            Undo.RegisterFullObjectHierarchyUndo(ringGO, "Update Star Optical Glow Ring");
        }
        else
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);
            if (prefab != null)
            {
                ringGO = (GameObject)PrefabUtility.InstantiatePrefab(prefab, starGO.transform);
                ringGO.name = STAR_RING_OBJECT_NAME;
                created = true;
            }
            else
            {
                ringGO = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ringGO.name = STAR_RING_OBJECT_NAME;
                Collider col = ringGO.GetComponent<Collider>();
                if (col != null)
                {
                    Object.DestroyImmediate(col);
                }
                ringGO.transform.SetParent(starGO.transform, false);
                MeshRenderer mr = ringGO.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
                if (mat != null)
                {
                    mr.sharedMaterial = mat;
                }
                created = true;
            }
            Undo.RegisterCreatedObjectUndo(ringGO, "Apply Optical Glow Ring to Star");
        }

        ringGO.layer = starGO.layer;
        ringGO.transform.localPosition = Vector3.zero;
        ringGO.transform.localRotation = Quaternion.identity;

        OpticalGlowRingController ctrl = ringGO.GetComponent<OpticalGlowRingController>();
        if (ctrl == null)
        {
            ctrl = Undo.AddComponent<OpticalGlowRingController>(ringGO);
        }

        ConfigureForStar(ctrl, starGO, starLight, occluder, occluderRadius, true);

        EditorUtility.SetDirty(ctrl);
        EditorUtility.SetDirty(ringGO);
        if (starGO.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(starGO.scene);
        }
        Selection.activeGameObject = ringGO;
        SceneView.RepaintAll();

        Debug.Log(
            $"<color=cyan>[OpticalGlowRing]</color> {(created ? "Applicato" : "Aggiornato")} '{STAR_RING_OBJECT_NAME}' su '{starGO.name}' " +
            $"(preset={ctrl.CurrentPreset}, localDiameter={ctrl.RingWorldDiameter:F1}, occluder={(occluder != null ? occluder.name : "none")}, r={occluderRadius:F2}).");
        return ctrl;
    }

    internal static void ConfigureForStar(
        OpticalGlowRingController ctrl,
        GameObject starGO,
        Light starLight,
        Transform occluder,
        float occluderRadius,
        bool recordUndo = false)
    {
        if (ctrl == null || starGO == null) return;

        if (recordUndo)
        {
            Undo.RecordObject(ctrl, "Configure Optical Glow Ring for Star");
            Undo.RecordObject(ctrl.transform, "Configure Optical Glow Ring Transform");
        }

        ctrl.transform.localPosition = Vector3.zero;
        ctrl.transform.localRotation = Quaternion.identity;
        ctrl.EnsureReferences();

        float localDiameter = ResolveStarRingLocalDiameter(starGO);
        ctrl.SetRingWorldDiameter(localDiameter);
        ctrl.SetOrientationMode(OpticalGlowRingController.OrientationMode.ScreenSpaceOptics);
        ctrl.SetDepthTestMode(OpticalGlowRingController.DepthTestMode.Always);
        ctrl.SetOccluder(occluder, Mathf.Max(0.01f, occluderRadius));

        // Disabilita distanceFadeEnabled: nelle scene planetarie Sun_Mesh e' a ~505 u (> farFadeEnd default 400).
        SerializedObject so = new SerializedObject(ctrl);
        so.Update();
        SerializedProperty distanceFadeProp = so.FindProperty("distanceFadeEnabled");
        if (distanceFadeProp != null) distanceFadeProp.boolValue = false;

        SerializedProperty intensityProp = so.FindProperty("overallIntensity");
        if (intensityProp != null) intensityProp.floatValue = 0.75f;

        SerializedProperty maxLumaProp = so.FindProperty("maxOutputLuma");
        if (maxLumaProp != null) maxLumaProp.floatValue = 6.0f;

        SerializedProperty refLightProp = so.FindProperty("referenceLightIntensity");
        if (refLightProp != null && starLight != null)
        {
            refLightProp.floatValue = Mathf.Max(0.05f, starLight.intensity);
        }

        if (recordUndo)
        {
            so.ApplyModifiedProperties();
        }
        else
        {
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        OpticalGlowRingController.ColorPreset chosenPreset = ResolveStarPreset(starLight, starGO);
        bool useAuto = chosenPreset == OpticalGlowRingController.ColorPreset.AutoFromLight && starLight != null;
        ctrl.SetLightSource(starLight, useAuto);
        if (!useAuto)
        {
            ctrl.ApplyPreset(chosenPreset);
        }
    }

    internal static GameObject FindSceneStarObject()
    {
        return FindSceneStarObject(EditorSceneManager.GetActiveScene());
    }

    internal static GameObject FindSceneStarObject(Scene scene)
    {
        GameObject sunMesh = FindInSceneByName(scene, "Sun_Mesh", false);
        if (sunMesh != null) return sunMesh;

        GameObject sunLight = FindInSceneByName(scene, "Sun_Light", false);
        if (sunLight != null)
        {
            // Risali al parent solo se rappresenta effettivamente il disco/mesh della stella (evita Lighting_Rig all'origine).
            Transform parent = sunLight.transform.parent;
            if (parent != null && parent.GetComponent<MeshRenderer>() != null)
            {
                return parent.gameObject;
            }
            return sunLight;
        }

        return null;
    }

    internal static GameObject FindPlanetOccluderInScene(Scene scene)
    {
        GameObject namedPlanet = FindInSceneByName(scene, "Planet", false);
        if (namedPlanet != null && namedPlanet.GetComponent<OrbitalStructure>() == null)
        {
            return namedPlanet;
        }

        if (!scene.IsValid() || !scene.isLoaded) return null;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            PlanetGenerator gen = roots[i].GetComponentInChildren<PlanetGenerator>(false);
            if (gen == null) continue;

            Transform candidate = gen.transform;
            if (candidate.parent != null &&
                candidate.parent.name.Contains("Planet") &&
                candidate.parent.GetComponent<OrbitalStructure>() == null)
            {
                candidate = candidate.parent;
            }

            if (candidate.GetComponent<OrbitalStructure>() == null)
            {
                return candidate.gameObject;
            }
        }

        return null;
    }

    private static GameObject FindInSceneByName(Scene scene, string targetName, bool includeInactive)
    {
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(targetName)) return null;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject found = FindInHierarchyByName(roots[i].transform, targetName, includeInactive);
            if (found != null) return found;
        }

        return null;
    }

    private static GameObject FindInHierarchyByName(Transform node, string targetName, bool includeInactive)
    {
        if (node == null) return null;
        if (!includeInactive && !node.gameObject.activeSelf) return null;
        if (node.name == targetName) return node.gameObject;

        for (int i = 0; i < node.childCount; i++)
        {
            GameObject found = FindInHierarchyByName(node.GetChild(i), targetName, includeInactive);
            if (found != null) return found;
        }

        return null;
    }

    internal static float ResolveStarRingLocalDiameter(GameObject starGO)
    {
        if (starGO == null) return 14.0f;

        Transform corona = starGO.transform.Find("Sun_Corona");
        if (corona != null)
        {
            SunHaloController halo = corona.GetComponent<SunHaloController>();
            if (halo != null && halo.haloSize > 0.1f)
            {
                return Mathf.Clamp(halo.haloSize, 0.5f, 150.0f);
            }
            if (corona.localScale.x > 0.1f)
            {
                return Mathf.Clamp(corona.localScale.x, 0.5f, 150.0f);
            }
        }

        return 14.0f;
    }

    internal static OpticalGlowRingController.ColorPreset ResolveStarPreset(Light starLight, GameObject starGO)
    {
        if (starLight != null)
        {
            Color c = starLight.color;
            float maxC = Mathf.Max(Mathf.Max(0f, c.r), Mathf.Max(Mathf.Max(0f, c.g), Mathf.Max(0f, c.b)));
            if (maxC > 0.0001f)
            {
                Color normalized = new Color(Mathf.Max(0f, c.r) / maxC, Mathf.Max(0f, c.g) / maxC, Mathf.Max(0f, c.b) / maxC, 1f);
                Color.RGBToHSV(normalized, out _, out float s, out _);
                if (s >= 0.08f)
                {
                    return OpticalGlowRingController.ColorPreset.AutoFromLight;
                }
            }
        }

        if (starGO != null)
        {
            MeshRenderer mr = starGO.GetComponent<MeshRenderer>();
            Material mat = mr != null ? mr.sharedMaterial : null;
            if (mat != null && mat.HasProperty("_EmissionColor"))
            {
                Color em = mat.GetColor("_EmissionColor");
                float emR = Mathf.Max(0f, em.r);
                float emG = Mathf.Max(0f, em.g);
                float emB = Mathf.Max(0f, em.b);
                float emMax = Mathf.Max(emR, Mathf.Max(emG, emB));
                if (emMax > 0.001f)
                {
                    if (emB > emR * 1.08f)
                    {
                        return (emB > emR * 1.6f && emG > emR * 1.2f)
                            ? OpticalGlowRingController.ColorPreset.BlueSupergiant_O
                            : OpticalGlowRingController.ColorPreset.WhiteDwarf_A;
                    }
                    if (emR > emB * 1.15f)
                    {
                        return (emG < emR * 0.55f)
                            ? OpticalGlowRingController.ColorPreset.RedGiant_M
                            : OpticalGlowRingController.ColorPreset.YellowDwarf_G;
                    }
                }
            }
        }

        return starLight != null
            ? OpticalGlowRingController.ColorPreset.AutoFromLight
            : OpticalGlowRingController.ColorPreset.WhiteDwarf_A;
    }

    internal static float ResolvePlanetWorldRadius(GameObject planetGO)
    {
        if (planetGO == null) return 1.0f;

        Vector3 pScale = planetGO.transform.lossyScale;
        float maxScale = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(pScale.x), Mathf.Max(Mathf.Abs(pScale.y), Mathf.Abs(pScale.z))));

        PlanetGenerator generator = planetGO.GetComponentInChildren<PlanetGenerator>(true);
        if (generator != null)
        {
            Transform surf = generator.SurfaceTransform;
            if (surf != null)
            {
                Vector3 s = surf.lossyScale;
                float surfRadius = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
                if (surfRadius > 0.05f) return surfRadius;
            }
            Vector3 gScale = generator.transform.lossyScale;
            float genScale = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(gScale.x), Mathf.Max(Mathf.Abs(gScale.y), Mathf.Abs(gScale.z))));
            float rawRadius = generator.CurrentRadius;
            if (Mathf.Approximately(rawRadius, 1.0f) && generator.editorPreviewData != null && generator.editorPreviewData.radius > 0.05f)
            {
                rawRadius = generator.editorPreviewData.radius;
            }
            return Mathf.Max(0.05f, rawRadius) * genScale;
        }

        SphereCollider sc = planetGO.GetComponent<SphereCollider>();
        if (sc != null)
        {
            return Mathf.Max(0.05f, sc.radius) * maxScale;
        }

        return Mathf.Max(0.05f, maxScale);
    }
}
