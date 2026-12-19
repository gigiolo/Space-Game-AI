using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

/// <summary>
/// Costruisce a runtime un TMP_SpriteAsset dalle icone dei pulsanti HUD in Resources/Icons
/// e converte i token {icon:nome} nei testi hint in tag TMP &lt;sprite ...&gt;.
/// </summary>
public static class HUDInlineIconLibrary
{
    private struct IconDef
    {
        public string resourcePath;
        public string[] names;
    }

    private static readonly IconDef[] Definitions =
    {
        new IconDef { resourcePath = "Icons/atomic", names = new[] { "research", "ricerche", "ricerca" } },
        new IconDef { resourcePath = "Icons/astronomy", names = new[] { "hangar", "sonde", "sonda" } },
        new IconDef { resourcePath = "Icons/Artifacts_Icons/blackboard", names = new[] { "artifacts", "teorie", "teoria", "artefatti" } },
        new IconDef { resourcePath = "Icons/cyclone", names = new[] { "planet", "pianeta", "varco" } },
        new IconDef { resourcePath = "Icons/gravity", names = new[] { "energy", "energia", "nucleo" } },
        new IconDef { resourcePath = "Icons/orbital_ring", names = new[] { "station", "stazione" } },
        new IconDef { resourcePath = "Icons/shop", names = new[] { "shop", "negozio" } },
        new IconDef { resourcePath = "Icons/menu", names = new[] { "menu", "opzioni", "options" } },
        new IconDef { resourcePath = "Icons/iridium", names = new[] { "iridium", "iridio" } },
        new IconDef { resourcePath = "Icons/question", names = new[] { "info", "question" } }
    };

    private static readonly Regex TokenRegex = new Regex(@"\{icon:([a-zA-Z0-9_\-]+)\}", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Dictionary<string, string> AliasToCanonical = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    private static TMP_SpriteAsset _cachedSpriteAsset;
    private static Texture2D _cachedAtlas;
    private static Material _cachedMaterial;

    static HUDInlineIconLibrary()
    {
        for (int i = 0; i < Definitions.Length; i++)
        {
            string canonical = Definitions[i].names[0];
            for (int j = 0; j < Definitions[i].names.Length; j++)
            {
                AliasToCanonical[Definitions[i].names[j]] = canonical;
            }
        }
    }

    public static TMP_SpriteAsset GetOrBuildSpriteAsset()
    {
        if (_cachedSpriteAsset != null && _cachedAtlas != null && _cachedMaterial != null)
        {
            return _cachedSpriteAsset;
        }

        const int cellSize = 128;
        const int padding = 8;
        const int drawSize = cellSize - padding * 2;
        const int cols = 4;
        int rows = Mathf.CeilToInt(Definitions.Length / (float)cols);
        int atlasWidth = cols * cellSize;
        int atlasHeight = Mathf.NextPowerOfTwo(rows * cellSize);

        _cachedAtlas = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false)
        {
            name = "HUDInlineIconsAtlas",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32[] clearPixels = new Color32[atlasWidth * atlasHeight];
        _cachedAtlas.SetPixels32(clearPixels);

        _cachedSpriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        _cachedSpriteAsset.name = "HUDInlineIconsSpriteAsset";
        JsonUtility.FromJsonOverwrite("{\"m_Version\":\"1.1.0\"}", _cachedSpriteAsset);

        uint glyphIndex = 0;
        for (int i = 0; i < Definitions.Length; i++)
        {
            Texture2D srcTex = LoadIconTexture(Definitions[i].resourcePath);
            if (srcTex == null) continue;

            int col = i % cols;
            int rowFromTop = i / cols;
            int destX = col * cellSize + padding;
            int destY = atlasHeight - (rowFromTop + 1) * cellSize + padding;

            BlitTextureIntoAtlas(srcTex, _cachedAtlas, destX, destY, drawSize);

            TMP_SpriteGlyph glyph = new TMP_SpriteGlyph(
                glyphIndex,
                new GlyphMetrics(drawSize, drawSize, 0f, drawSize * 0.80f, drawSize * 1.15f),
                new GlyphRect(destX, destY, drawSize, drawSize),
                1.15f,
                0);
            _cachedSpriteAsset.spriteGlyphTable.Add(glyph);

            for (int n = 0; n < Definitions[i].names.Length; n++)
            {
                string alias = Definitions[i].names[n];
                uint unicode = 0xE100u + glyphIndex * 16u + (uint)n;
                TMP_SpriteCharacter ch = new TMP_SpriteCharacter(unicode, _cachedSpriteAsset, glyph)
                {
                    name = alias,
                    scale = 1f
                };
                _cachedSpriteAsset.spriteCharacterTable.Add(ch);
            }

            glyphIndex++;
        }

        _cachedAtlas.Apply(false, false);
        _cachedSpriteAsset.spriteSheet = _cachedAtlas;

        Shader spriteShader = Shader.Find("TextMeshPro/Sprite");
        if (spriteShader == null && TMP_Settings.defaultSpriteAsset != null && TMP_Settings.defaultSpriteAsset.material != null)
        {
            spriteShader = TMP_Settings.defaultSpriteAsset.material.shader;
        }
        if (spriteShader != null)
        {
            _cachedMaterial = new Material(spriteShader)
            {
                name = "HUDInlineIconsMaterial"
            };
            _cachedMaterial.SetTexture(ShaderUtilities.ID_MainTex, _cachedAtlas);
            _cachedSpriteAsset.material = _cachedMaterial;
        }

        _cachedSpriteAsset.UpdateLookupTables();
        return _cachedSpriteAsset;
    }

    public static string FormatInlineIcons(string rawText, Color iconTint)
    {
        if (string.IsNullOrEmpty(rawText) || rawText.IndexOf("{icon:", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return rawText;
        }

        string colorAttr = iconTint == Color.white
            ? "tint=1"
            : $"color=#{ColorUtility.ToHtmlStringRGBA(iconTint)}";

        return TokenRegex.Replace(rawText, match =>
        {
            string requested = match.Groups[1].Value;
            if (AliasToCanonical.TryGetValue(requested, out string canonical))
            {
                return $"<sprite name=\"{canonical}\" {colorAttr}>";
            }
            return $"<sprite name=\"{requested.ToLowerInvariant()}\" {colorAttr}>";
        });
    }

    private static Texture2D LoadIconTexture(string resourcePath)
    {
        Sprite sp = Resources.Load<Sprite>(resourcePath);
        if (sp != null && sp.texture != null) return sp.texture;
        return Resources.Load<Texture2D>(resourcePath);
    }

    private static void BlitTextureIntoAtlas(Texture2D source, Texture2D atlas, int destX, int destY, int size)
    {
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.clear);
            Graphics.Blit(source, rt);
            atlas.ReadPixels(new Rect(0, 0, size, size), destX, destY, false);
        }
        finally
        {
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
