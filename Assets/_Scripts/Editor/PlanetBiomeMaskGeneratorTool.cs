using UnityEngine;
using UnityEditor;
using System.IO;

public class PlanetBiomeMaskGeneratorTool : EditorWindow
{
    [MenuItem("Tools/Aetheris/Planet Biome Mask Generator")]
    public static void ShowWindow()
    {
        var window = GetWindow<PlanetBiomeMaskGeneratorTool>("Biome Mask Generator");
        window.minSize = new Vector2(460, 680);
    }

    [Header("Input Textures & Targets")]
    public Texture2D sourceAlbedo;
    public PlanetVisualData targetVisualData;

    [Header("Water / Ocean Detection Parameters")]
    [Range(0f, 360f)] public float minWaterHue = 168f;
    [Range(0f, 360f)] public float maxWaterHue = 245f;
    [Range(0f, 1f)] public float minWaterSaturation = 0.20f;
    public bool enableBlueDominance = true;

    [Header("Mask Output Settings")]
    public int outputWidth = 512;
    public int outputHeight = 256;
    [Range(0, 4), Tooltip("Pixel di arretramento/cuscinetto della terraferma rispetto alla costa per evitare sporgenze delle decal urbane in mare.")]
    public int coastlinePaddingPixels = 1;
    [Range(0f, 1f)] public float landValue = 1.0f;   // White
    [Range(0f, 1f)] public float oceanValue = 0.5f;  // Gray
    [Range(0f, 1f)] public float forbiddenValue = 0.0f; // Black

    private Texture2D _previewTexture;
    private Vector2 _scrollPos;

    private void OnGUI()
    {
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Generatore Maschere Biomi per Pianeti", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Questo strumento analizza la texture Albedo di un pianeta e genera una mappa in scala di grigi ottimizzata per il popolamento degli emitter.\n" +
            "• Bianco (1.0) = Terraferma (Città + Emitter + Connessioni)\n" +
            "• Grigio (0.5) = Oceano (Luce/Boa + Connessioni, NESSUNA decal al suolo)\n" +
            "• Nero (0.0) = Zona inibita / Lava (Nessun emitter)",
            MessageType.Info
        );

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("1. Sorgente & Destinazione", EditorStyles.boldLabel);
        sourceAlbedo = (Texture2D)EditorGUILayout.ObjectField("Albedo Pianeta", sourceAlbedo, typeof(Texture2D), false);
        targetVisualData = (PlanetVisualData)EditorGUILayout.ObjectField("Target PlanetVisualData", targetVisualData, typeof(PlanetVisualData), false);

        if (sourceAlbedo == null && targetVisualData != null && targetVisualData.albedoMap != null)
        {
            sourceAlbedo = targetVisualData.albedoMap;
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("2. Riconoscimento Acqua / Oceani", EditorStyles.boldLabel);
        minWaterHue = EditorGUILayout.Slider("Hue Acqua Min (Gradi)", minWaterHue, 0f, 360f);
        maxWaterHue = EditorGUILayout.Slider("Hue Acqua Max (Gradi)", maxWaterHue, 0f, 360f);
        minWaterSaturation = EditorGUILayout.Slider("Saturazione Minima Acqua", minWaterSaturation, 0f, 1f);
        enableBlueDominance = EditorGUILayout.Toggle("Rilevamento Canale Blu Dominante", enableBlueDominance);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("3. Valori Grayscale & Cuscinetto Costiero", EditorStyles.boldLabel);
        landValue = EditorGUILayout.Slider("Valore Terraferma", landValue, 0f, 1f);
        oceanValue = EditorGUILayout.Slider("Valore Oceano", oceanValue, 0f, 1f);
        coastlinePaddingPixels = EditorGUILayout.IntSlider("Pixel Cuscinetto Costa (Erosione)", coastlinePaddingPixels, 0, 4);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("4. Risoluzione Output Maschera", EditorStyles.boldLabel);
        outputWidth = EditorGUILayout.IntPopup("Larghezza", outputWidth, new string[] { "256", "512", "1024" }, new int[] { 256, 512, 1024 });
        outputHeight = outputWidth / 2;
        EditorGUILayout.LabelField("Altezza (Proiezione 2:1)", outputHeight.ToString());

        EditorGUILayout.Space(12);
        if (GUILayout.Button("Aggiorna Anteprima Live", GUILayout.Height(30)))
        {
            GeneratePreview();
        }

        if (_previewTexture != null)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Anteprima Maschera:", EditorStyles.boldLabel);
            Rect rect = GUILayoutUtility.GetRect(position.width - 40, (position.width - 40) * 0.5f);
            EditorGUI.DrawPreviewTexture(rect, _previewTexture);
        }

        EditorGUILayout.Space(16);
        GUI.backgroundColor = new Color(0.3f, 0.9f, 0.4f);
        if (GUILayout.Button("Genera & Salva File Maschera PNG", GUILayout.Height(38)))
        {
            SaveMaskFile();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space(20);
        EditorGUILayout.EndScrollView();
    }

    private void GeneratePreview()
    {
        if (sourceAlbedo == null)
        {
            EditorUtility.DisplayDialog("Attenzione", "Assegna prima la texture Albedo del pianeta.", "OK");
            return;
        }

        Color[] srcPixels = ExtractPixels(sourceAlbedo, out int srcW, out int srcH);
        if (srcPixels == null) return;

        if (_previewTexture != null) DestroyImmediate(_previewTexture);
        _previewTexture = new Texture2D(outputWidth, outputHeight, TextureFormat.RGB24, false);

        bool[,] rawWater = new bool[outputWidth, outputHeight];

        for (int y = 0; y < outputHeight; y++)
        {
            int sy = Mathf.Clamp(Mathf.FloorToInt((float)y / outputHeight * srcH), 0, srcH - 1);
            for (int x = 0; x < outputWidth; x++)
            {
                int sx = Mathf.Clamp(Mathf.FloorToInt((float)x / outputWidth * srcW), 0, srcW - 1);
                Color c = srcPixels[sy * srcW + sx];
                
                Color.RGBToHSV(c, out float h, out float s, out float v);
                float hueDegrees = h * 360f;

                bool isWater = (hueDegrees >= minWaterHue && hueDegrees <= maxWaterHue && s >= minWaterSaturation);
                if (enableBlueDominance && !isWater)
                {
                    if (c.b > c.r + 0.08f && c.b > c.g) isWater = true;
                }

                rawWater[x, y] = isWater;
            }
        }

        // Applica eventuale cuscinetto / erosione costiera
        for (int y = 0; y < outputHeight; y++)
        {
            for (int x = 0; x < outputWidth; x++)
            {
                bool isWater = rawWater[x, y];
                if (!isWater && coastlinePaddingPixels > 0)
                {
                    // Controlla l'intorno (con wrap orizzontale a 360°)
                    for (int dy = -coastlinePaddingPixels; dy <= coastlinePaddingPixels && !isWater; dy++)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= outputHeight) continue;
                        for (int dx = -coastlinePaddingPixels; dx <= coastlinePaddingPixels; dx++)
                        {
                            int nx = (x + dx + outputWidth) % outputWidth;
                            if (rawWater[nx, ny])
                            {
                                isWater = true;
                                break;
                            }
                        }
                    }
                }

                float gray = isWater ? oceanValue : landValue;
                _previewTexture.SetPixel(x, y, new Color(gray, gray, gray));
            }
        }
        _previewTexture.Apply();
    }

    private void SaveMaskFile()
    {
        if (sourceAlbedo == null)
        {
            EditorUtility.DisplayDialog("Errore", "Seleziona prima una texture Albedo valida.", "OK");
            return;
        }

        GeneratePreview();
        if (_previewTexture == null) return;

        string dirPath = "Assets/Resources/Textures/Planet_Textures/BiomeMasks";
        if (!Directory.Exists(dirPath))
        {
            Directory.CreateDirectory(dirPath);
        }

        string fileName = $"{sourceAlbedo.name}_BiomeMask.png";
        string fullPath = Path.Combine(dirPath, fileName);

        byte[] pngBytes = _previewTexture.EncodeToPNG();
        File.WriteAllBytes(fullPath, pngBytes);

        AssetDatabase.Refresh();

        // Configura automaticamente TextureImporter come Maschera lineare leggibile
        TextureImporter importer = AssetImporter.GetAtPath(fullPath) as TextureImporter;
        if (importer != null)
        {
            importer.isReadable = true;
            importer.sRGBTexture = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        Texture2D savedMask = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPath);

        // Assegna automaticamente a PlanetVisualData se presente
        if (targetVisualData != null && savedMask != null)
        {
            targetVisualData.biomeMask = savedMask;
            targetVisualData.landThreshold = 0.55f;
            targetVisualData.oceanThreshold = 0.20f;
            EditorUtility.SetDirty(targetVisualData);
            AssetDatabase.SaveAssets();
            Debug.Log($"<color=cyan>[BiomeMaskGenerator]</color> Maschera assegnata con successo a {targetVisualData.name}!");
        }

        EditorUtility.DisplayDialog(
            "Maschera Creata con Successo",
            $"La maschera è stata salvata in:\n{fullPath}\n\nParametri TextureImporter (isReadable=true, sRGB=false) impostati automaticamente.",
            "Perfetto"
        );
    }

    private Color[] ExtractPixels(Texture2D source, out int w, out int h)
    {
        w = source.width;
        h = source.height;

        if (source.isReadable)
        {
            return source.GetPixels();
        }

        // Render texture readback sicuro se isReadable è false
        RenderTexture tmp = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(source, tmp);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = tmp;
        Texture2D copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(tmp);

        Color[] pixels = copy.GetPixels();
        DestroyImmediate(copy);
        return pixels;
    }
}
