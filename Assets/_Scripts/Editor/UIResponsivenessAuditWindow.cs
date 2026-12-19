#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Finestra Editor di sola lettura per verificare la responsività e le performance UI
/// della scena aperta (o in Play Mode) e del prefab Core_Systems, senza modificare alcun asset o RectTransform.
/// Menu: Space Game/UI/Audit Responsività & Performance UI
/// </summary>
public class UIResponsivenessAuditWindow : EditorWindow
{
    private struct AuditIssue
    {
        public string message;
        public Object target;
    }

    private const string CoreSystemsDefaultPath = "Assets/Prefabs_UI/Core_System Prefab/Core_Systems.prefab";

    private readonly List<AuditIssue> _warnings = new List<AuditIssue>();
    private readonly List<string> _info = new List<string>();
    private Vector2 _scrollPos;
    private bool _hasScanned;
    private string _scanSourceLabel = "";

    [MenuItem("Space Game/UI/Audit Responsività & Performance UI")]
    public static void ShowWindow()
    {
        var window = GetWindow<UIResponsivenessAuditWindow>("UI Audit");
        window.minSize = new Vector2(560f, 460f);
        window.RunSceneAudit();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Audit Sola Lettura — Responsività & Performance UI", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Analizza CanvasScaler, SafeArea, Image 9-slice/preserveAspect, RaycastTarget e LayoutGroup senza modificare nulla.\n" +
            "Nota: Core_Systems.prefab viene istanziato a runtime da DevPreloader — premi Play oppure usa 'Scansiona Core_Systems.prefab'.",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Scansiona Scena / Play Mode", GUILayout.Height(28)))
        {
            RunSceneAudit();
        }
        if (GUILayout.Button("Scansiona Core_Systems.prefab", GUILayout.Height(28)))
        {
            RunPrefabAudit(CoreSystemsDefaultPath);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);

        if (!_hasScanned)
            return;

        EditorGUILayout.LabelField($"Origine scansione: {_scanSourceLabel}", EditorStyles.miniBoldLabel);
        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

        EditorGUILayout.LabelField($"Riepilogo ({_info.Count})", EditorStyles.boldLabel);
        for (int i = 0; i < _info.Count; i++)
        {
            EditorGUILayout.LabelField("• " + _info[i], EditorStyles.wordWrappedLabel);
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField($"Segnalazioni ({_warnings.Count})", EditorStyles.boldLabel);
        if (_warnings.Count == 0)
        {
            EditorGUILayout.HelpBox("Nessuna criticità rilevata.", MessageType.None);
        }
        else
        {
            for (int i = 0; i < _warnings.Count; i++)
            {
                AuditIssue issue = _warnings[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.HelpBox(issue.message, MessageType.Warning);
                if (issue.target != null && GUILayout.Button("Seleziona", GUILayout.Width(76), GUILayout.Height(36)))
                {
                    Selection.activeObject = issue.target;
                    EditorGUIUtility.PingObject(issue.target);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private void RunSceneAudit()
    {
        _warnings.Clear();
        _info.Clear();
        _hasScanned = true;
        _scanSourceLabel = Application.isPlaying ? "Play Mode (scena attiva + DontDestroyOnLoad)" : "Scena aperta in Edit Mode";

        CanvasScaler[] scalers = FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        SafeAreaHandler[] handlers = FindObjectsByType<SafeAreaHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Image[] images = FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        TextMeshProUGUI[] tmps = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        LayoutGroup[] groups = FindObjectsByType<LayoutGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        ContentSizeFitter[] fitters = FindObjectsByType<ContentSizeFitter>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        AuditComponents(scalers, handlers, images, tmps, groups, fitters, isPrefabAsset: false);
        AuditCameras();
    }

    private void RunPrefabAudit(string assetPath)
    {
        _warnings.Clear();
        _info.Clear();
        _hasScanned = true;
        _scanSourceLabel = assetPath;

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
        {
            _warnings.Add(new AuditIssue { message = $"Prefab non trovato al percorso '{assetPath}'." });
            return;
        }

        CanvasScaler[] scalers = prefab.GetComponentsInChildren<CanvasScaler>(true);
        SafeAreaHandler[] handlers = prefab.GetComponentsInChildren<SafeAreaHandler>(true);
        Image[] images = prefab.GetComponentsInChildren<Image>(true);
        TextMeshProUGUI[] tmps = prefab.GetComponentsInChildren<TextMeshProUGUI>(true);
        LayoutGroup[] groups = prefab.GetComponentsInChildren<LayoutGroup>(true);
        ContentSizeFitter[] fitters = prefab.GetComponentsInChildren<ContentSizeFitter>(true);

        AuditComponents(scalers, handlers, images, tmps, groups, fitters, isPrefabAsset: true);
    }

    private void AuditComponents(
        CanvasScaler[] scalers,
        SafeAreaHandler[] handlers,
        Image[] images,
        TextMeshProUGUI[] tmps,
        LayoutGroup[] groups,
        ContentSizeFitter[] fitters,
        bool isPrefabAsset)
    {
        _info.Add($"CanvasScaler trovati: {scalers.Length}");
        for (int i = 0; i < scalers.Length; i++)
        {
            CanvasScaler cs = scalers[i];
            if (cs.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                _warnings.Add(new AuditIssue
                {
                    message = $"[CanvasScaler] '{GetPath(cs.transform)}' usa ScaleMode={cs.uiScaleMode} invece di ScaleWithScreenSize.",
                    target = isPrefabAsset ? null : cs.gameObject
                });
                continue;
            }

            Vector2 refRes = cs.referenceResolution;
            bool hasResponsive = cs.GetComponent<ResponsiveCanvasScaler>() != null;
            _info.Add($"  - {cs.name}: Ref={refRes.x}x{refRes.y}, Match={cs.matchWidthOrHeight:0.##}, ResponsiveCanvasScaler={(hasResponsive ? "Presente" : "Auto a runtime")}");
        }

        _info.Add($"SafeAreaHandler attivi/inattivi: {handlers.Length}");
        if (handlers.Length == 0)
        {
            bool hasDevPreloader = !isPrefabAsset && FindFirstObjectByType<DevPreloader>() != null;
            string note = hasDevPreloader
                ? "[SafeArea] Nessun SafeAreaHandler nella scena Edit Mode (normale: Core_Systems viene istanziato in Play Mode da DevPreloader; usa 'Scansiona Core_Systems.prefab')."
                : "[SafeArea] Nessun SafeAreaHandler trovato.";
            _warnings.Add(new AuditIssue { message = note });
        }
        else
        {
            for (int i = 0; i < handlers.Length; i++)
            {
                SafeAreaHandler h = handlers[i];
                Canvas parentCanvas = h.GetComponentInParent<Canvas>(true);
                if (parentCanvas == null) continue;

                Transform canvasRoot = parentCanvas.transform;
                for (int c = 0; c < canvasRoot.childCount; c++)
                {
                    Transform child = canvasRoot.GetChild(c);
                    if (child == h.transform) continue;
                    if (child.GetComponentInChildren<Selectable>(true) != null || child.GetComponentInChildren<TextMeshProUGUI>(true) != null)
                    {
                        _warnings.Add(new AuditIssue
                        {
                            message = $"[SafeArea] '{GetPath(child)}' è fuori da '{h.name}' ma contiene testi o controlli interattivi: verifica che non finisca sotto notch/Dynamic Island.",
                            target = isPrefabAsset ? null : child.gameObject
                        });
                    }
                }
            }
        }

        List<Image> extraRaycastImages = new List<Image>();
        List<Image> iconAspectIssues = new List<Image>();
        for (int i = 0; i < images.Length; i++)
        {
            Image img = images[i];
            if (img.raycastTarget && !HasRaycastConsumer(img.gameObject))
            {
                extraRaycastImages.Add(img);
            }

            if (img.type == Image.Type.Simple && !img.preserveAspect && img.sprite != null)
            {
                string lower = img.name.ToLowerInvariant();
                if (lower.Contains("icon") || lower.Contains("logo") || lower.Contains("planet"))
                {
                    iconAspectIssues.Add(img);
                }
            }
        }

        List<TextMeshProUGUI> extraRaycastTmps = new List<TextMeshProUGUI>();
        for (int i = 0; i < tmps.Length; i++)
        {
            TextMeshProUGUI tmp = tmps[i];
            if (tmp.raycastTarget && !HasRaycastConsumer(tmp.gameObject))
            {
                extraRaycastTmps.Add(tmp);
            }
        }

        _info.Add($"Image totali: {images.Length} | TextMeshProUGUI totali: {tmps.Length}");
        _info.Add($"LayoutGroup: {groups.Length} | ContentSizeFitter: {fitters.Length}");

        if (extraRaycastImages.Count > 0)
        {
            _warnings.Add(new AuditIssue
            {
                message = $"[Performance] {extraRaycastImages.Count} Image senza Button/Selectable hanno raycastTarget=true (es. {FormatSampleNames(extraRaycastImages)}).",
                target = isPrefabAsset ? null : extraRaycastImages[0].gameObject
            });
        }

        if (extraRaycastTmps.Count > 0)
        {
            _warnings.Add(new AuditIssue
            {
                message = $"[Performance] {extraRaycastTmps.Count} TextMeshProUGUI senza Selectable parent hanno raycastTarget=true (es. {FormatSampleNames(extraRaycastTmps)}).",
                target = isPrefabAsset ? null : extraRaycastTmps[0].gameObject
            });
        }

        for (int i = 0; i < iconAspectIssues.Count && i < 10; i++)
        {
            Image img = iconAspectIssues[i];
            _warnings.Add(new AuditIssue
            {
                message = $"[Aspect] '{GetPath(img.transform)}' usa Type=Simple senza preserveAspect=true.",
                target = isPrefabAsset ? null : img.gameObject
            });
        }
        if (iconAspectIssues.Count > 10)
        {
            _warnings.Add(new AuditIssue { message = $"[Aspect] ...e altre {iconAspectIssues.Count - 10} Image icon/logo/planet senza preserveAspect=true." });
        }
    }

    private void AuditCameras()
    {
        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            _warnings.Add(new AuditIssue { message = "[Camera] Camera.main non trovata nella scena." });
            return;
        }

        bool hasFitter = mainCam.GetComponent<CameraAspectFitter>() != null;
        _info.Add($"Camera.main '{mainCam.name}': FOV={mainCam.fieldOfView:0.#}°, Orthographic={mainCam.orthographic}, CameraAspectFitter={(hasFitter ? "Presente" : "Auto a runtime")}");
    }

    private static bool HasRaycastConsumer(GameObject go)
    {
        if (go == null) return false;
        if (go.GetComponentInParent<Selectable>(true) != null) return true;
        if (go.GetComponentInParent<EventTrigger>(true) != null) return true;
        return go.GetComponentInParent<IEventSystemHandler>(true) != null;
    }

    private static string FormatSampleNames<T>(List<T> items) where T : Component
    {
        int count = Mathf.Min(items.Count, 5);
        string[] names = new string[count];
        for (int i = 0; i < count; i++)
        {
            names[i] = items[i].name;
        }
        return items.Count > 5 ? string.Join(", ", names) + ", ..." : string.Join(", ", names);
    }

    private static string GetPath(Transform t)
    {
        if (t == null) return string.Empty;
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
#endif
