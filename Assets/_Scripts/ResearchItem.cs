// --- File: _Scripts\ResearchItem.cs ---
using UnityEngine;
using BreakInfinity;
using System.Linq;
#if UNITY_EDITOR
using UnityEditor;
#endif

[System.Serializable]
public class ResearchItem
{
    public ResearchDefinition info;
    public int currentLevel;

    public string id => info != null ? info.id : "null";
    public string title => info != null ? info.title : "Errore";
    public string description => info != null ? info.description : "";
    private static System.Collections.Generic.Dictionary<string, Sprite> _iconCache = new System.Collections.Generic.Dictionary<string, Sprite>();

    public Sprite icon
    {
        get
        {
            if (info == null) return null;
            if (info.icon != null) return info.icon;

            string id = !string.IsNullOrEmpty(info.id) ? info.id : info.name;

            if (_iconCache.TryGetValue(id, out Sprite cached) && cached != null)
                return cached;

            // 1. Try Resources.Load
            Sprite loaded = Resources.Load<Sprite>($"Icons/Research_Icons/{id}");
            if (loaded != null)
            {
                _iconCache[id] = loaded;
                info.icon = loaded;
                return loaded;
            }

            Sprite[] all = Resources.LoadAll<Sprite>($"Icons/Research_Icons/{id}");
            if (all != null && all.Length > 0 && all[0] != null)
            {
                _iconCache[id] = all[0];
                info.icon = all[0];
                return all[0];
            }

#if UNITY_EDITOR
            // 2. Try AssetDatabase
            string pngPath = $"Assets/Resources/Icons/Research_Icons/{id}.png";
            var loadedPng = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
            if (loadedPng == null)
            {
                loadedPng = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(pngPath).OfType<Sprite>().FirstOrDefault();
            }
            if (loadedPng != null)
            {
                _iconCache[id] = loadedPng;
                info.icon = loadedPng;
                return loadedPng;
            }

            // 3. Direct File Fallback via Texture2D.LoadImage (immune to AssetDatabase import states)
            string diskPath = System.IO.Path.Combine(Application.dataPath, "Resources", "Icons", "Research_Icons", $"{id}.png");
            if (System.IO.File.Exists(diskPath))
            {
                try
                {
                    byte[] bytes = System.IO.File.ReadAllBytes(diskPath);
                    Texture2D tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(bytes))
                    {
                        Sprite spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                        spr.name = id;
                        _iconCache[id] = spr;
                        info.icon = spr;
                        return spr;
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[ResearchItem] Errore caricamento texture diretta {id}: {ex.Message}");
                }
            }
#endif

            return null;
        }
    }
    public int tier => info != null ? info.tier : 1;
    public ResearchType type => info != null ? info.type : ResearchType.Additive;
    public ResearchTarget target => info != null ? info.target : ResearchTarget.GlobalProduction;
    public double bonusValue => info != null ? info.bonusValue : 0;
    public int maxLevel => info != null ? info.maxLevel : 0;

    public ResearchItem(ResearchDefinition def)
    {
        info = def;
        currentLevel = 0;
    }

    public BigDouble GetCost()
    {
        if (info == null) return 0;

        BigDouble finalCost;

        if (info.manualCosts != null && currentLevel < info.manualCosts.Count)
        {
            finalCost = info.manualCosts[currentLevel];
        }
        else
        {
            BigDouble startValue;
            int levelsBeyondManual;

            if (info.manualCosts != null && info.manualCosts.Count > 0)
            {
                startValue = info.manualCosts[info.manualCosts.Count - 1];
                levelsBeyondManual = currentLevel - (info.manualCosts.Count - 1);
            }
            else
            {
                startValue = info.baseCost;
                levelsBeyondManual = currentLevel;
            }

            if (info.costCurve == CostCurve.Exponential)
            {
                double effectiveFactor = info.costFactor;
                if (GameManager.Instance != null && GameManager.Instance.globalResearchGrowthRateMultiplier > 0)
                {
                    double netGrowth = System.Math.Max(0.001, (double)info.costFactor - 1.0);
                    effectiveFactor = 1.0 + (netGrowth * GameManager.Instance.globalResearchGrowthRateMultiplier);
                }
                finalCost = startValue * BigDouble.Pow(effectiveFactor, levelsBeyondManual);
            }
            else 
            {
                double effectiveFactor = info.costFactor;
                if (GameManager.Instance != null && GameManager.Instance.globalResearchGrowthRateMultiplier > 0)
                {
                    effectiveFactor *= GameManager.Instance.globalResearchGrowthRateMultiplier;
                }
                finalCost = startValue + (effectiveFactor * levelsBeyondManual);
            }
        }

        // --- APPLICAZIONE BONUS TEORIA: Sconto Ricerche (Modello Asintotico senza Clamp) ---
        double discountBonus = DroneManager.Instance != null ? DroneManager.Instance.GetTheoryBonus(TheoryBonusType.ResearchCostDiscount) : 0;
        if (discountBonus > 0)
        {
            finalCost = finalCost / (1.0 + discountBonus);
        }
        
        // --- MASTER BALANCING SCALAR ---
        if (GameManager.Instance != null && GameManager.Instance.globalResearchCostMultiplier > 0)
        {
            finalCost *= GameManager.Instance.globalResearchCostMultiplier;
        }

        return finalCost;
    }

    public bool IsMaxed() => maxLevel > 0 && currentLevel >= maxLevel;
}