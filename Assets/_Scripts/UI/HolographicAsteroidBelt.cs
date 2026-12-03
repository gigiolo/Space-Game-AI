// --- File: _Scripts\UI\HolographicAsteroidBelt.cs ---
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Genera e renderizza il campo di particelle dei corpi celesti non raggiungibili
/// (asteroidi di sfondo, stelle lontane, micro-pianeti e polvere cosmica in stile Space Engine).
/// Utilizza particelle Billboard procedurali ad alte prestazioni sempre orientate verso la telecamera (360°),
/// con visibilità garantita da qualsiasi angolazione di rotazione e parametri modificabili in tempo reale.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class HolographicAsteroidBelt : MonoBehaviour
{
    [Header("Rendering Billboard 360°")]
    [Tooltip("Se true, le micro-particelle ruotano automaticamente per guardare sempre la telecamera (Billboard), rimanendo visibili a 360° senza mai scomparire.")]
    public bool enableBillboard = true;

    [Header("Doppio Strato Cosmico (Stelle 3D + Polvere Equatoriale)")]
    [Tooltip("Percentuale di particelle destinate al volume stellare 3D di fondo (il resto è polvere equatoriale).")]
    [Range(0.2f, 0.9f)] public float starfieldRatio = 0.65f;
    [Tooltip("Raggio massimo di estensione della volta stellare 3D profonda.")]
    public float starfieldMaxRadiusMultiplier = 3.2f;

    [Header("Parametri Particelle")]
    [Range(200, 4000)] public int particleCount = 2800;
    public float innerRadius = 8.0f;
    public float outerRadius = 85f;
    public float verticalSpread = 35f;
    [Range(0.01f, 1.0f)] public float particleSize = 0.032f;

    [Header("Luminosità & Colori Tattici (Tonalità Grigie Astronomiche)")]
    [Tooltip("Tinta colore globale moltiplicata su tutte le particelle.")]
    public Color particleTintColor = Color.white;
    [Range(0.05f, 1f)] public float overallAlpha = 0.80f;
    [Tooltip("Colore stelle primarie (Grigio perla chiaro / argento).")]
    public Color starColorWhite = new Color(0.85f, 0.88f, 0.92f, 0.90f);
    [Tooltip("Colore stelle secondarie (Grigio minerale medio).")]
    public Color starColorGrey = new Color(0.60f, 0.64f, 0.68f, 0.75f);
    [Tooltip("Colore micro-polvere cosmica volumetrica (Grigio opaco morbido).")]
    public Color dustColor = new Color(0.45f, 0.48f, 0.52f, 0.45f);

    // Proprietà di retrocompatibilità
    public Color starColorCyan { get => starColorGrey; set => starColorGrey = value; }
    public Color dimColorA { get => starColorWhite; set => starColorWhite = value; }
    public Color dimColorB { get => starColorGrey; set => starColorGrey = value; }
    public Color dimColorC { get => dustColor; set => dustColor = value; }

    private MeshFilter _meshFilter;
    private MeshRenderer _meshRenderer;
    private Mesh _particleMesh;
    [SerializeField] private Material _activeMaterial;

    private Vector3[] _particleCenters;
    private float[] _particleSizes;
    private Vector3[] _vertices;
    private Camera _targetCamera;
    private Quaternion _lastCamRot = Quaternion.identity;
    private Vector3 _lastBeltPos = Vector3.negativeInfinity;
    private Quaternion _lastBeltRot = Quaternion.identity;

    private void Awake()
    {
        EnsureComponents();
    }

    private void EnsureComponents()
    {
        if (_meshFilter == null) _meshFilter = GetComponent<MeshFilter>();
        if (_meshRenderer == null) _meshRenderer = GetComponent<MeshRenderer>();
    }

    public void Setup(Material mat)
    {
        Setup(null, mat);
    }

    public void Setup(Camera cam, Material mat)
    {
        EnsureComponents();
        _targetCamera = cam;
        _activeMaterial = mat;

        if (_meshRenderer != null && _activeMaterial != null)
        {
            _meshRenderer.sharedMaterial = _activeMaterial;
        }

        RebuildMesh();
    }

    public void SetCamera(Camera cam)
    {
        _targetCamera = cam;
        UpdateBillboard(force: true);
    }

    /// <summary>
    /// Rigenera la mesh procedurale delle micro-particelle.
    /// Viene invocata all'avvio e ad ogni modifica manuale dei parametri nell'Inspector.
    /// </summary>
    public void RebuildMesh()
    {
        EnsureComponents();

        if (_activeMaterial == null)
        {
            Shader s = Shader.Find("Aetheris/HologramAdditive");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            if (s != null)
            {
                _activeMaterial = new Material(s);
                _activeMaterial.color = Color.white;
            }
        }

        if (_activeMaterial != null)
        {
            _activeMaterial.SetColor("_TintColor", Color.white);
            _activeMaterial.color = Color.white;
            if (_activeMaterial.HasProperty("_BaseColor")) _activeMaterial.SetColor("_BaseColor", Color.white);
            if (_activeMaterial.mainTexture == null || _activeMaterial.mainTexture == Texture2D.whiteTexture)
            {
                Texture2D dotTex = HolographicMap3DController.GetOrCreateSoftDotTexture();
                _activeMaterial.mainTexture = dotTex;
                if (_activeMaterial.HasProperty("_BaseMap")) _activeMaterial.SetTexture("_BaseMap", dotTex);
            }
            if (_activeMaterial.shader != null && _activeMaterial.shader.name.StartsWith("Universal Render Pipeline/"))
            {
                _activeMaterial.SetFloat("_Surface", 1.0f); // 1 = Transparent
                _activeMaterial.SetFloat("_Blend", 1.0f);   // 1 = Additive
                _activeMaterial.SetOverrideTag("RenderType", "Transparent");
                _activeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _activeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                _activeMaterial.SetInt("_ZWrite", 0);
                _activeMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
                _activeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
        }

        if (_meshRenderer != null && _activeMaterial != null)
        {
            _meshRenderer.sharedMaterial = _activeMaterial;
        }

        if (_particleMesh == null)
        {
            _particleMesh = new Mesh();
            _particleMesh.name = "HolographicCosmicDust_Mesh";
            _particleMesh.MarkDynamic();
        }
        else
        {
            _particleMesh.Clear();
        }

        int count = Mathf.Clamp(particleCount, 100, 4000);
        _particleCenters = new Vector3[count];
        _particleSizes = new float[count];

        int verticesPerParticle = enableBillboard ? 4 : 8;
        int indicesPerParticle = 12; // 6 triangoli fronte + 6 triangoli retro (immunità assoluta al backface culling)

        _vertices = new Vector3[count * verticesPerParticle];
        Color[] colors = new Color[count * verticesPerParticle];
        Vector2[] uvs = new Vector2[count * verticesPerParticle];
        int[] triangles = new int[count * indicesPerParticle];

        var rng = new System.Random(4242);
        float halfSize = particleSize * 0.5f;

        int starCount = Mathf.RoundToInt(count * Mathf.Clamp01(starfieldRatio));

        for (int i = 0; i < count; i++)
        {
            bool isStar = i < starCount;
            Vector3 centerPos;
            float s;
            Color pColor;

            if (isStar)
            {
                // STRATO 1: Stelle di Fondo nel Volume 3D Profondo (Sfera astronomica a 360°, orientamento polare Y corretto)
                float u = (float)rng.NextDouble();
                float v = (float)rng.NextDouble();
                float theta = u * 2f * Mathf.PI;
                float phi = Mathf.Acos(2f * v - 1f);

                // Distribuzione da raggio medio fino all'orizzonte profondo (non clip mai la telecamera)
                float tR = Mathf.Pow((float)rng.NextDouble(), 0.5f);
                float r = Mathf.Lerp(outerRadius * 0.90f, outerRadius * starfieldMaxRadiusMultiplier, tR);

                float x = r * Mathf.Sin(phi) * Mathf.Cos(theta);
                float y = r * Mathf.Cos(phi);
                float z = r * Mathf.Sin(phi) * Mathf.Sin(theta);
                centerPos = new Vector3(x, y, z);

                // Variazione di magnitudine stellare astrofisica (Tonalità Grigie Naturali)
                double magRoll = rng.NextDouble();
                Color starCol;
                float starAlpha;

                if (magRoll < 0.72)
                {
                    // 72% Micro-stelle lontane (faint, grigio tenue minerale)
                    s = halfSize * Mathf.Lerp(0.35f, 0.65f, (float)rng.NextDouble());
                    starAlpha = Mathf.Lerp(0.30f, 0.55f, (float)rng.NextDouble());
                    starCol = rng.NextDouble() > 0.4 ? starColorGrey : dustColor;
                }
                else if (magRoll < 0.95)
                {
                    // 23% Stelle medie nitide (grigio perla / argento)
                    s = halfSize * Mathf.Lerp(0.75f, 1.15f, (float)rng.NextDouble());
                    starAlpha = Mathf.Lerp(0.60f, 0.85f, (float)rng.NextDouble());
                    starCol = rng.NextDouble() > 0.5 ? starColorWhite : starColorGrey;
                }
                else
                {
                    // 5% Stelle brillanti (grigio chiaro puro)
                    s = halfSize * Mathf.Lerp(1.20f, 1.55f, (float)rng.NextDouble());
                    starAlpha = 0.95f;
                    starCol = starColorWhite;
                }

                pColor = new Color(
                    starCol.r * particleTintColor.r,
                    starCol.g * particleTintColor.g,
                    starCol.b * particleTintColor.b,
                    starAlpha * overallAlpha * particleTintColor.a
                );
            }
            else
            {
                // STRATO 2: Micro-Polvere Cosmica Volumetrica 3D (distribuita nello spazio 3D, non appiattita)
                float u = (float)rng.NextDouble();
                float v = (float)rng.NextDouble();
                float theta = u * 2f * Mathf.PI;
                float phi = Mathf.Acos(2f * v - 1f);

                float t = (float)rng.NextDouble();
                float r = Mathf.Lerp(innerRadius, outerRadius, Mathf.Pow(t, 0.70f));

                float x = r * Mathf.Sin(phi) * Mathf.Cos(theta);
                float y = r * Mathf.Cos(phi) * 0.75f; // Ampia dispersione 3D sopra e sotto il piano
                float z = r * Mathf.Sin(phi) * Mathf.Sin(theta);

                centerPos = new Vector3(x, y, z);
                s = halfSize * Mathf.Lerp(0.25f, 0.60f, (float)rng.NextDouble());

                float dustAlpha = Mathf.Lerp(0.15f, 0.38f, (float)rng.NextDouble());
                pColor = new Color(
                    dustColor.r * particleTintColor.r,
                    dustColor.g * particleTintColor.g,
                    dustColor.b * particleTintColor.b,
                    dustAlpha * overallAlpha * particleTintColor.a
                );
            }

            _particleCenters[i] = centerPos;
            _particleSizes[i] = s;

            int vOffset = i * verticesPerParticle;
            int tOffset = i * indicesPerParticle;

            if (enableBillboard)
            {
                // Quad Billboard (sarà allineato con precisione nel piano della camera in UpdateBillboard)
                _vertices[vOffset + 0] = centerPos + new Vector3(-s, -s, 0f);
                _vertices[vOffset + 1] = centerPos + new Vector3(s, -s, 0f);
                _vertices[vOffset + 2] = centerPos + new Vector3(s, s, 0f);
                _vertices[vOffset + 3] = centerPos + new Vector3(-s, s, 0f);

                for (int v = 0; v < 4; v++) colors[vOffset + v] = pColor;

                uvs[vOffset + 0] = new Vector2(0f, 0f);
                uvs[vOffset + 1] = new Vector2(1f, 0f);
                uvs[vOffset + 2] = new Vector2(1f, 1f);
                uvs[vOffset + 3] = new Vector2(0f, 1f);

                // Triangoli Fronte
                triangles[tOffset + 0] = vOffset + 0;
                triangles[tOffset + 1] = vOffset + 2;
                triangles[tOffset + 2] = vOffset + 1;
                triangles[tOffset + 3] = vOffset + 0;
                triangles[tOffset + 4] = vOffset + 3;
                triangles[tOffset + 5] = vOffset + 2;

                // Triangoli Retro (Doppia faccia garantita contro qualsiasi culling)
                triangles[tOffset + 6] = vOffset + 0;
                triangles[tOffset + 7] = vOffset + 1;
                triangles[tOffset + 8] = vOffset + 2;
                triangles[tOffset + 9] = vOffset + 0;
                triangles[tOffset + 10] = vOffset + 2;
                triangles[tOffset + 11] = vOffset + 3;
            }
            else
            {
                // Fallback statico a doppio quad a croce (XY e ZY)
                _vertices[vOffset + 0] = centerPos + new Vector3(-s, -s, 0f);
                _vertices[vOffset + 1] = centerPos + new Vector3(s, -s, 0f);
                _vertices[vOffset + 2] = centerPos + new Vector3(s, s, 0f);
                _vertices[vOffset + 3] = centerPos + new Vector3(-s, s, 0f);

                _vertices[vOffset + 4] = centerPos + new Vector3(0f, -s, -s);
                _vertices[vOffset + 5] = centerPos + new Vector3(0f, -s, s);
                _vertices[vOffset + 6] = centerPos + new Vector3(0f, s, s);
                _vertices[vOffset + 7] = centerPos + new Vector3(0f, s, -s);

                for (int v = 0; v < 8; v++) colors[vOffset + v] = pColor;

                uvs[vOffset + 0] = new Vector2(0f, 0f);
                uvs[vOffset + 1] = new Vector2(1f, 0f);
                uvs[vOffset + 2] = new Vector2(1f, 1f);
                uvs[vOffset + 3] = new Vector2(0f, 1f);

                uvs[vOffset + 4] = new Vector2(0f, 0f);
                uvs[vOffset + 5] = new Vector2(1f, 0f);
                uvs[vOffset + 6] = new Vector2(1f, 1f);
                uvs[vOffset + 7] = new Vector2(0f, 1f);

                triangles[tOffset + 0] = vOffset + 0;
                triangles[tOffset + 1] = vOffset + 2;
                triangles[tOffset + 2] = vOffset + 1;
                triangles[tOffset + 3] = vOffset + 0;
                triangles[tOffset + 4] = vOffset + 3;
                triangles[tOffset + 5] = vOffset + 2;

                triangles[tOffset + 6] = vOffset + 4;
                triangles[tOffset + 7] = vOffset + 6;
                triangles[tOffset + 8] = vOffset + 5;
                triangles[tOffset + 9] = vOffset + 4;
                triangles[tOffset + 10] = vOffset + 7;
                triangles[tOffset + 11] = vOffset + 6;
            }
        }

        _particleMesh.vertices = _vertices;
        _particleMesh.colors = colors;
        _particleMesh.uv = uvs;
        _particleMesh.triangles = triangles;
        _particleMesh.bounds = new Bounds(Vector3.zero, Vector3.one * (outerRadius * 8f));

        if (_meshFilter != null)
        {
            _meshFilter.sharedMesh = _particleMesh;
        }

        if (enableBillboard)
        {
            UpdateBillboard(force: true);
        }
    }

    private void LateUpdate()
    {
        if (enableBillboard)
        {
            UpdateBillboard(force: false);
        }
    }

    /// <summary>
    /// Orienta istantaneamente tutti i quad delle particelle verso la telecamera corrente.
    /// Eseguito con calcoli vettoriali ad alta efficienza (0.05ms) solo quando la telecamera ruota.
    /// </summary>
    public void UpdateBillboard(bool force = false)
    {
        if (_particleMesh == null || _particleCenters == null || _particleCenters.Length == 0 || _vertices == null) return;

        if (_targetCamera == null)
        {
            if (HolographicMap3DController.Instance != null)
                _targetCamera = HolographicMap3DController.Instance.HoloCamera;
            if (_targetCamera == null) _targetCamera = Camera.main;
            if (_targetCamera == null) return;
        }

        // Se la telecamera e' disattivata (es. siamo sulla visuale del pianeta), azzera ogni calcolo
        if (!_targetCamera.enabled || !_targetCamera.gameObject.activeInHierarchy) return;

        Quaternion camRot = _targetCamera.transform.rotation;
        Vector3 beltPos = transform.position;
        Quaternion beltRot = transform.rotation;

        // Esegue il riallineamento solo se la rotazione e' cambiata sensibilmente (> 0.25 gradi)
        if (!force && Quaternion.Angle(camRot, _lastCamRot) < 0.25f 
            && Vector3.SqrMagnitude(beltPos - _lastBeltPos) < 0.001f 
            && Quaternion.Angle(beltRot, _lastBeltRot) < 0.25f)
        {
            return;
        }

        _lastCamRot = camRot;
        _lastBeltPos = beltPos;
        _lastBeltRot = beltRot;

        // Vettori camera espressi nello spazio locale della mesh
        Vector3 worldRight = _targetCamera.transform.right;
        Vector3 worldUp = _targetCamera.transform.up;

        Vector3 localRight = transform.InverseTransformDirection(worldRight);
        Vector3 localUp = transform.InverseTransformDirection(worldUp);

        // Compensazione della dimensione locale rispetto al moltiplicatore di scala della fascia (Tier 1..4):
        // Mantiene le particelle sempre come raffinati e finissimi puntini luminosi senza mai ingigantirle a blocchi
        Vector3 camPos = _targetCamera.transform.position;
        float beltScale = Mathf.Max(0.001f, transform.lossyScale.x);
        float sizeMultiplier = Mathf.Pow(beltScale, 0.35f);

        int count = _particleCenters.Length;
        for (int i = 0; i < count; i++)
        {
            Vector3 center = _particleCenters[i];
            Vector3 worldCenter = transform.TransformPoint(center);
            float distToCam = Vector3.Distance(worldCenter, camPos);

            float s = (_particleSizes[i] * sizeMultiplier) / beltScale;
            // Limita la dimensione apparente: nessuna particella può mai superare le proporzioni di un puntino fine a schermo
            float maxApparentSize = distToCam * 0.0055f;
            if (s > maxApparentSize) s = maxApparentSize;

            Vector3 r = localRight * s;
            Vector3 u = localUp * s;

            int vOffset = i * 4;
            _vertices[vOffset + 0] = center - r - u;
            _vertices[vOffset + 1] = center + r - u;
            _vertices[vOffset + 2] = center + r + u;
            _vertices[vOffset + 3] = center - r + u;
        }

        _particleMesh.vertices = _vertices;
    }

    private void OnValidate()
    {
        if (_meshFilter != null)
        {
            RebuildMesh();
        }
    }
}
