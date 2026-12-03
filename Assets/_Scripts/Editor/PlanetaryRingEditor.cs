using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlanetaryRingController))]
public class PlanetaryRingEditor : Editor
{
    private PlanetaryRingController _target;
    private bool _showGeometry = true;
    private bool _showBands = true;
    private bool _showColors = true;
    private bool _showLighting = true;
    private bool _showAsteroids = true;
    private bool _showMobile = true;

    private void OnEnable()
    {
        _target = (PlanetaryRingController)target;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox("Planetary Ring Controller: Sistema di anelli fotorealistici con polvere ed asteroidi 3D. Ottimizzato per mobile e scalabile per PC.", MessageType.Info);
        EditorGUILayout.Space(4);

        // --- SEZIONE 1: PRESET RAPIDI ---
        EditorGUILayout.LabelField("Preset Astronomici Rapidi", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Saturno (Oro)"))
        {
            Undo.RecordObject(_target, "Apply Saturn Preset");
            _target.ApplyPreset(PlanetaryRingPreset.Saturn_GoldenRing);
            EditorUtility.SetDirty(_target);
        }
        if (GUILayout.Button("Urano (Ghiaccio 98°)"))
        {
            Undo.RecordObject(_target, "Apply Uranus Preset");
            _target.ApplyPreset(PlanetaryRingPreset.Uranus_IcyRing);
            EditorUtility.SetDirty(_target);
        }
        if (GUILayout.Button("Asteroidi Rocciosi"))
        {
            Undo.RecordObject(_target, "Apply Rocky Preset");
            _target.ApplyPreset(PlanetaryRingPreset.RockyAsteroid_Belt);
            EditorUtility.SetDirty(_target);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Ghiaccio Puro"))
        {
            Undo.RecordObject(_target, "Apply Ice Preset");
            _target.ApplyPreset(PlanetaryRingPreset.CrystallineIce_Ring);
            EditorUtility.SetDirty(_target);
        }
        if (GUILayout.Button("Detriti Densi"))
        {
            Undo.RecordObject(_target, "Apply Debris Preset");
            _target.ApplyPreset(PlanetaryRingPreset.DenseDebris_Ring);
            EditorUtility.SetDirty(_target);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);

        // Proprieta Preset
        EditorGUILayout.PropertyField(serializedObject.FindProperty("currentPreset"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("planetTarget"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("autoMatchPlanetRadius"));
        if (_target.autoMatchPlanetRadius)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("innerRadiusMultiplier"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("outerRadiusMultiplier"));
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(6);

        // --- SEZIONE 2: GEOMETRIA & DIMENSIONI ---
        _showGeometry = EditorGUILayout.Foldout(_showGeometry, "Dimensioni Disco & Geometria Mesh", true);
        if (_showGeometry)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("innerRadius"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("outerRadius"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("meshSegments"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("edgeFeather"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ringTilt"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("orbitRotationSpeed"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("inheritPlanetRotation"));

            if (GUILayout.Button("Rigenera Geometria Mesh"))
            {
                Undo.RecordObject(_target, "Rebuild Ring Mesh");
                _target.RebuildRingMesh();
                EditorUtility.SetDirty(_target);
            }
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(4);

        // --- SEZIONE 3: BANDE & DIVISIONI ---
        _showBands = EditorGUILayout.Foldout(_showBands, "Bande Concentriche & Divisioni (Cassini / Encke)", true);
        if (_showBands)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("useProceduralBands"));
            if (_target.useProceduralBands)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("bandFrequency"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("bandContrast"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("cassiniPosition"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("cassiniWidth"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("cassiniDepth"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("enckePosition"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("enckeWidth"));
            }
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(4);

        // --- SEZIONE 4: COLORI & TRASPARENZA ---
        _showColors = EditorGUILayout.Foldout(_showColors, "Colori, Polvere & Trasparenza", true);
        if (_showColors)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("mainTint"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("innerTint"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("outerTint"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("shadowSpaceTint"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("forwardScatterGlow"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("overallDensity"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("particulateNoise"));
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(4);

        // --- SEZIONE 5: ILLUMINAZIONE & OMBRA PLANETARIA ---
        _showLighting = EditorGUILayout.Foldout(_showLighting, "Illuminazione Solare & Ombra Planetaria", true);
        if (_showLighting)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("starTarget"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("sunLight"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("enablePlanetShadow"));
            if (_target.enablePlanetShadow)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("planetRadius"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("shadowSoftness"));
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("sunIntensity"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ambientIntensity"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("forwardScatterStrength"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("forwardScatterExponent"));
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(4);

        // --- SEZIONE 6: SCIAME 3D ASTEROIDI ---
        _showAsteroids = EditorGUILayout.Foldout(_showAsteroids, "Sciame 3D Asteroidi (Micro Layer)", true);
        if (_showAsteroids)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("enableAsteroidParticles"));
            if (_target.enableAsteroidParticles)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("asteroidCount"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("minAsteroidSize"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("maxAsteroidSize"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("verticalSpread"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("asteroidOrbitSpeed"));
            }
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(4);

        // --- SEZIONE 7: MOBILE & OTTIMIZZAZIONE ---
        _showMobile = EditorGUILayout.Foldout(_showMobile, "Ottimizzazione Mobile & Qualita", true);
        if (_showMobile)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("qualityTier"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("autoOptimizeForMobile"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ringSortingOrder"));
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(6);

        // Utility: Auto-Allinea e Trova Riferimenti
        if (GUILayout.Button("Trova Riferimenti (Sole e Pianeta)"))
        {
            Undo.RecordObject(_target, "Find References");
            _target.FindReferences();
            _target.SyncPlanetDimensions();
            _target.UpdateShaderProperties();
            EditorUtility.SetDirty(_target);
        }

        serializedObject.ApplyModifiedProperties();

        if (GUI.changed)
        {
            _target.EnsureComponents();
            _target.ApplySortingOrder();
            _target.SyncPlanetDimensions();
            _target.CheckRebuildMesh();
            _target.UpdateShaderProperties();
            _target.ConfigureAsteroidParticleSystem();
        }
    }
}
