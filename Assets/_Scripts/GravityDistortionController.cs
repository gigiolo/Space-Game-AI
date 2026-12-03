using UnityEngine;
using BreakInfinity;

/*
 * ISTRUZIONI:
 * 1. Crea un Quad nella scena figlio del pianeta o del wormhole.
 * 2. Crea un Materiale usando lo Shader Graph "GravitationalLensShader" o "Shader_GravitationalLensInward".
 * 3. Assegna il materiale al Quad.
 * 4. Aggiungi questo script al Quad.
 */

[ExecuteAlways]
[DisallowMultipleComponent]
public class GravityDistortionController : MonoBehaviour
{
    [Header("Configurazione")]
    [Tooltip("Il MeshRenderer dell'anello (il Quad). Se vuoto, cerca su se stesso.")]
    public MeshRenderer ringRenderer;

    [Header("Intensità Effetto Dinamico (Pianeta)")]
    [Tooltip("Valore minimo della distorsione (quando il tasto non è premuto).")]
    public float minDistortion = 0.0f;

    [Tooltip("Valore massimo della distorsione (quando il tasto è al massimo).")]
    public float maxDistortion = 2.0f;

    [Header("Distorsione Fissa (Wormhole / Statico)")]
    [Tooltip("Se true, la distorsione rimane fissa al valore specificato e non varia con l'energia del GameManager.")]
    public bool useFixedDistortion = false;

    [Tooltip("Valore costante della distorsione applicata quando useFixedDistortion è attivo.")]
    public float fixedDistortion = 2.5f;

    [Header("Animazione")]
    [Tooltip("Quanto velocemente l'effetto reagisce ai cambiamenti nel modo dinamico.")]
    public float smoothingSpeed = 5.0f;

    [Tooltip("Se vero, l'anello guarderà sempre verso la camera.")]
    public bool billboardEffect = true;

    private int _distortionID = Shader.PropertyToID("_DistortionStrength");
    private Material _materialInstance;
    private MaterialPropertyBlock _propBlock;
    private float _currentStrength = 0f;
    private Camera _mainCamera;

    private void Awake()
    {
        InitializeRenderer();
    }

    private void Start()
    {
        InitializeRenderer();
    }

    private void OnEnable()
    {
        InitializeRenderer();
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.update += EditorUpdate;
            UnityEditor.SceneView.duringSceneGui += OnSceneGUI;
        }
#endif
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.update -= EditorUpdate;
            UnityEditor.SceneView.duringSceneGui -= OnSceneGUI;
        }
#endif
    }

#if UNITY_EDITOR
    private void EditorUpdate()
    {
        if (!Application.isPlaying && this != null && isActiveAndEnabled)
        {
            UpdateBillboardAndDistortion();
        }
    }

    private void OnSceneGUI(UnityEditor.SceneView sceneView)
    {
        if (!Application.isPlaying && this != null && isActiveAndEnabled)
        {
            UpdateBillboardAndDistortion(sceneView != null ? sceneView.camera : null);
        }
    }
#endif

    private void InitializeRenderer()
    {
        if (ringRenderer == null) ringRenderer = GetComponent<MeshRenderer>();

        if (useFixedDistortion)
        {
            _currentStrength = fixedDistortion;
        }

        if (Application.isPlaying && ringRenderer != null)
        {
            if (_materialInstance == null)
            {
                _materialInstance = ringRenderer.material;
            }

            if (useFixedDistortion)
            {
                _materialInstance.SetFloat(_distortionID, fixedDistortion);
            }
        }
    }

    private Camera GetCurrentCamera()
    {
#if UNITY_EDITOR
        if (UnityEditor.SceneView.lastActiveSceneView != null && UnityEditor.SceneView.lastActiveSceneView.camera != null)
        {
            if (!Application.isPlaying || UnityEditor.EditorWindow.focusedWindow == UnityEditor.SceneView.lastActiveSceneView)
            {
                return UnityEditor.SceneView.lastActiveSceneView.camera;
            }
        }
#endif
        if (Application.isPlaying)
        {
            if (_mainCamera == null || !_mainCamera.isActiveAndEnabled)
            {
                _mainCamera = Camera.main;
            }
            return _mainCamera;
        }
        else
        {
#if UNITY_EDITOR
            if (UnityEditor.SceneView.lastActiveSceneView != null && UnityEditor.SceneView.lastActiveSceneView.camera != null)
            {
                return UnityEditor.SceneView.lastActiveSceneView.camera;
            }
#endif
            return Camera.main;
        }
    }

    private void LateUpdate()
    {
        UpdateBillboardAndDistortion();
    }

    public void UpdateBillboardAndDistortion(Camera overrideCam = null)
    {
        Camera cam = overrideCam != null ? overrideCam : GetCurrentCamera();

        // 1. Spherical Billboard Effect: il piano del disco guarda DIRETTAMENTE l'occhio della camera
        if (billboardEffect && cam != null)
        {
            if (cam.orthographic)
            {
                transform.rotation = cam.transform.rotation;
            }
            else
            {
                Vector3 lookDir = transform.position - cam.transform.position;
                if (lookDir.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(lookDir.normalized, cam.transform.up);
                }
                else
                {
                    transform.rotation = cam.transform.rotation;
                }
            }
        }

        // 2. Calcolo e applicazione della distorsione costante o dinamica
        if (useFixedDistortion)
        {
            _currentStrength = fixedDistortion;
        }
        else
        {
            if (GameManager.Instance == null) return;

            float currentMult = GameManager.Instance.CurrentEnergyMultiplier;
            float maxMult = GameManager.Instance.EffectiveMaxMultiplier;

            float normalizedPower = Mathf.InverseLerp(1.0f, maxMult, currentMult);
            float targetStrength = Mathf.Lerp(minDistortion, maxDistortion, normalizedPower);
            _currentStrength = Mathf.Lerp(_currentStrength, targetStrength, Time.deltaTime * smoothingSpeed);
        }

        // 3. Applicazione del valore nello shader
        if (Application.isPlaying)
        {
            if (_materialInstance == null && ringRenderer != null)
            {
                _materialInstance = ringRenderer.material;
            }

            if (_materialInstance != null)
            {
                _materialInstance.SetFloat(_distortionID, _currentStrength);
            }
        }
        else
        {
            // In Edit Mode (Scene View) applica direttamente tramite MaterialPropertyBlock
            if (ringRenderer != null)
            {
                if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                ringRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetFloat(_distortionID, _currentStrength);
                ringRenderer.SetPropertyBlock(_propBlock);
            }
        }
    }

    private void OnDestroy()
    {
        if (_materialInstance != null)
        {
            Destroy(_materialInstance);
        }
    }
}
