using System.IO;
using UnityEngine;
using UnityEditor;

namespace SpaceGame.EditorTools
{
    public static class RealisticAsteroidTextureGenerator
    {
        private const int TEX_SIZE = 1024;
        public const string DIR_TEXTURES = "Assets/Materials_Shader/Textures";

        public const string PATH_ALBEDO = DIR_TEXTURES + "/Asteroid_Albedo.png";
        public const string PATH_NORMAL = DIR_TEXTURES + "/Asteroid_Normal.png";
        public const string PATH_OCCLUSION = DIR_TEXTURES + "/Asteroid_Occlusion.png";

        public static void GenerateAsteroidTextures()
        {
            if (!Directory.Exists(DIR_TEXTURES))
            {
                Directory.CreateDirectory(DIR_TEXTURES);
            }

            Debug.Log("[RealisticAsteroidTextureGenerator] Generazione texture procedurali fotorealistiche per asteroidi (1024x1024)...");

            float[,] heightMap = new float[TEX_SIZE, TEX_SIZE];
            float[,] cavityMap = new float[TEX_SIZE, TEX_SIZE];
            float[,] veinMap = new float[TEX_SIZE, TEX_SIZE];

            // 1. Calcolo Mappa di Elevazione e Cavità
            for (int y = 0; y < TEX_SIZE; y++)
            {
                float ny = (float)y / TEX_SIZE;
                for (int x = 0; x < TEX_SIZE; x++)
                {
                    float nx = (float)x / TEX_SIZE;

                    // Rumore a piu' frequenze (Base rocciosa)
                    float nMacro = Mathf.PerlinNoise(nx * 4f, ny * 4f);
                    float nMed   = Mathf.PerlinNoise(nx * 14f, ny * 14f);
                    float nMicro = Mathf.PerlinNoise(nx * 38f, ny * 38f);
                    float nGrit  = Mathf.PerlinNoise(nx * 92f, ny * 92f);

                    // Creste rocciose taglienti (|Perlin - 0.5| * 2)
                    float ridge = 1.0f - Mathf.Abs(nMed - 0.5f) * 2.0f;

                    // Micro-crateri sparsi
                    float craterNoise = Mathf.PerlinNoise(nx * 7f + 11.3f, ny * 7f + 17.5f);
                    float crater = (craterNoise > 0.72f) ? Mathf.Pow((craterNoise - 0.72f) / 0.28f, 2f) : 0f;

                    // Venature per metallo/oro
                    float vein = Mathf.Clamp01(1.0f - Mathf.Abs(Mathf.PerlinNoise(nx * 9f + 5.2f, ny * 9f + 3.1f) - 0.5f) * 6.5f);

                    float h = nMacro * 0.45f + nMed * 0.25f + ridge * 0.18f + nMicro * 0.08f + nGrit * 0.04f - crater * 0.35f;

                    heightMap[x, y] = h;
                    cavityMap[x, y] = Mathf.Clamp01(h * 0.8f + (1.0f - crater) * 0.2f);
                    veinMap[x, y] = vein;
                }
            }

            // 2. Texture Albedo
            Texture2D texAlbedo = new Texture2D(TEX_SIZE, TEX_SIZE, TextureFormat.RGBA32, true);
            Color baseRockDark  = new Color(0.18f, 0.18f, 0.19f, 1.0f); // Basalto scuro profondo
            Color baseRockLight = new Color(0.48f, 0.46f, 0.44f, 1.0f); // Polvere di regolite chiara
            Color dustHighlight = new Color(0.68f, 0.65f, 0.62f, 1.0f); // Ejecta / bordi crateri

            Color[] albedoPixels = new Color[TEX_SIZE * TEX_SIZE];
            for (int y = 0; y < TEX_SIZE; y++)
            {
                for (int x = 0; x < TEX_SIZE; x++)
                {
                    float h = heightMap[x, y];
                    float c = cavityMap[x, y];

                    Color rock = Color.Lerp(baseRockDark, baseRockLight, Mathf.Clamp01(h));
                    if (h > 0.75f)
                    {
                        rock = Color.Lerp(rock, dustHighlight, (h - 0.75f) / 0.25f);
                    }

                    // Variazione sottile di tonalità minerale
                    float tint = Mathf.PerlinNoise((float)x / TEX_SIZE * 3f, (float)y / TEX_SIZE * 3f);
                    rock.r *= 0.95f + 0.1f * tint;
                    rock.b *= 1.05f - 0.1f * tint;

                    albedoPixels[y * TEX_SIZE + x] = rock;
                }
            }
            texAlbedo.SetPixels(albedoPixels);
            texAlbedo.Apply();
            File.WriteAllBytes(PATH_ALBEDO, texAlbedo.EncodeToPNG());

            // 3. Normal Map Tangent-Space (Filtro Sobel)
            Texture2D texNormal = new Texture2D(TEX_SIZE, TEX_SIZE, TextureFormat.RGBA32, true);
            Color[] normalPixels = new Color[TEX_SIZE * TEX_SIZE];
            float normalStrength = 2.4f;

            for (int y = 0; y < TEX_SIZE; y++)
            {
                int y0 = (y - 1 + TEX_SIZE) % TEX_SIZE;
                int y1 = (y + 1) % TEX_SIZE;

                for (int x = 0; x < TEX_SIZE; x++)
                {
                    int x0 = (x - 1 + TEX_SIZE) % TEX_SIZE;
                    int x1 = (x + 1) % TEX_SIZE;

                    // Sobel orizzontale e verticale
                    float dX = (heightMap[x1, y0] + 2f * heightMap[x1, y] + heightMap[x1, y1]) -
                               (heightMap[x0, y0] + 2f * heightMap[x0, y] + heightMap[x0, y1]);

                    float dY = (heightMap[x0, y1] + 2f * heightMap[x, y1] + heightMap[x1, y1]) -
                               (heightMap[x0, y0] + 2f * heightMap[x, y0] + heightMap[x1, y0]);

                    Vector3 n = new Vector3(-dX * normalStrength, -dY * normalStrength, 1.0f).normalized;

                    // Conversione in formato colore Normal Map [0..1]
                    normalPixels[y * TEX_SIZE + x] = new Color(
                        n.x * 0.5f + 0.5f,
                        n.y * 0.5f + 0.5f,
                        n.z * 0.5f + 0.5f,
                        1.0f
                    );
                }
            }
            texNormal.SetPixels(normalPixels);
            texNormal.Apply();
            File.WriteAllBytes(PATH_NORMAL, texNormal.EncodeToPNG());

            // 4. Texture Occlusione & Mappe Maschera (R: Cavità/AO, G: Venature Oro, B: Micro-rugosità, A: Smoothness)
            Texture2D texOcclusion = new Texture2D(TEX_SIZE, TEX_SIZE, TextureFormat.RGBA32, true);
            Color[] occPixels = new Color[TEX_SIZE * TEX_SIZE];
            for (int y = 0; y < TEX_SIZE; y++)
            {
                for (int x = 0; x < TEX_SIZE; x++)
                {
                    float ao = Mathf.Clamp01(cavityMap[x, y] * 1.1f);
                    float vein = veinMap[x, y];
                    float rough = Mathf.Clamp01(heightMap[x, y]);
                    float smoothness = 0.12f; // Roccia minerale molto ruvida/opaca

                    occPixels[y * TEX_SIZE + x] = new Color(ao, vein, rough, smoothness);
                }
            }
            texOcclusion.SetPixels(occPixels);
            texOcclusion.Apply();
            File.WriteAllBytes(PATH_OCCLUSION, texOcclusion.EncodeToPNG());

            AssetDatabase.Refresh();

            // Configurazione corretta degli importer in Unity
            ConfigureTextureImporter(PATH_ALBEDO, false, false);
            ConfigureTextureImporter(PATH_NORMAL, true, false);
            ConfigureTextureImporter(PATH_OCCLUSION, false, true);

            Debug.Log("[RealisticAsteroidTextureGenerator] Texture generate e importate con successo!");
        }

        private static void ConfigureTextureImporter(string path, bool isNormal, bool isLinear)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                if (isNormal)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                }
                else
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = !isLinear;
                }

                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
        }
    }
}
