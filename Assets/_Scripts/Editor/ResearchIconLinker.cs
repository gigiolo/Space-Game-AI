using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;
using System.Linq;

[InitializeOnLoad]
public class ResearchIconLinker : Editor
{
    static ResearchIconLinker()
    {
        EditorApplication.delayCall += LinkAllIcons;
    }

    [MenuItem("Tools/Collega Icone Ricerche")]
    public static void LinkAllIcons()
    {
        string researchFolder = "Assets/Resources/ResearchData";
        string iconFolder = "Assets/Resources/Icons/Research_Icons";

        string[] guids = AssetDatabase.FindAssets("t:ResearchDefinition", new[] { researchFolder });
        int linked = 0;
        var log = new System.Text.StringBuilder();
        log.AppendLine($"[ResearchIconLinker] Avvio linking alle {System.DateTime.Now}");

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ResearchDefinition def = AssetDatabase.LoadAssetAtPath<ResearchDefinition>(path);
            if (def == null) continue;

            string baseName = Path.GetFileNameWithoutExtension(path);
            string id = !string.IsNullOrEmpty(def.id) ? def.id : baseName;
            string pngPath = $"{iconFolder}/{id}.png";
            if (!File.Exists(pngPath)) pngPath = $"{iconFolder}/{baseName}.png";
            if (!File.Exists(pngPath)) pngPath = GetFallbackIconPath(iconFolder, def.target);

            if (File.Exists(pngPath))
            {
                // Force Unity to reimport the asset cleanly, clearing any crash status
                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);

                // Ensure TextureImporter is set to Sprite 2D and UI
                TextureImporter ti = AssetImporter.GetAtPath(pngPath) as TextureImporter;
                if (ti != null && (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single))
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.alphaIsTransparency = true;
                    ti.SaveAndReimport();
                }

                Sprite iconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
                if (iconSprite == null)
                {
                    iconSprite = AssetDatabase.LoadAllAssetsAtPath(pngPath).OfType<Sprite>().FirstOrDefault();
                }

                if (iconSprite != null)
                {
                    def.icon = iconSprite;
                    EditorUtility.SetDirty(def);
                    linked++;
                    log.AppendLine($"OK: {id} -> {iconSprite.name}");
                }
                else
                {
                    log.AppendLine($"WARN: Caricamento Sprite fallito per {pngPath}");
                }
            }
            else
            {
                log.AppendLine($"MISSING FILE: {pngPath}");
            }
        }

        // Sincronizza anche il prefab Core_Systems per assicurare che tutte le ricerche siano registrate
        string coreSystemsPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";
        if (File.Exists(coreSystemsPath))
        {
            GameObject coreGo = PrefabUtility.LoadPrefabContents(coreSystemsPath);
            if (coreGo != null)
            {
                ResearchManager rm = coreGo.GetComponentInChildren<ResearchManager>(true);
                if (rm != null)
                {
                    var allDefs = AssetDatabase.FindAssets("t:ResearchDefinition", new[] { researchFolder })
                        .Select(g => AssetDatabase.LoadAssetAtPath<ResearchDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                        .Where(d => d != null)
                        .OrderBy(d => d.tier)
                        .ThenBy(d => d.name)
                        .ToList();

                    rm.researchDatabase = allDefs;
                    EditorUtility.SetDirty(rm);
                    PrefabUtility.SaveAsPrefabAsset(coreGo, coreSystemsPath);
                    log.AppendLine($"Core_Systems.prefab aggiornato con {allDefs.Count} ricerche!");
                }
                PrefabUtility.UnloadPrefabContents(coreGo);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        log.AppendLine($"Completato: {linked}/{guids.Length} collegate!");
        File.WriteAllText("research_linker_result.txt", log.ToString());
        Debug.Log($"<color=green>[ResearchIconLinker] SUCCESSO!</color> Collegate {linked}/{guids.Length} icone alle ricerche!");
    }

    public static string GetFallbackIconPath(string iconFolder, ResearchTarget target)
    {
        switch (target)
        {
            case ResearchTarget.LogisticsCapacity:
                return $"{iconFolder}/Icona Spin.png";
            case ResearchTarget.ProductionAndLogistics:
                return $"{iconFolder}/Icona Atomo (3).png";
            case ResearchTarget.GlobalProduction:
                return $"{iconFolder}/electric-factory.png";
            case ResearchTarget.CoolingCapacity:
                return $"{iconFolder}/energy-saving.png";
            case ResearchTarget.ClickPower:
                return $"{iconFolder}/robot-hand.png";
            default:
                return $"{iconFolder}/electric.png";
        }
    }
}
