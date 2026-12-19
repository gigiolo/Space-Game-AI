#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Utility Editor per gestire IntroSequence e BootHandshakeScreen:
/// - Li attiva automaticamente quando avvii il Play Mode (evitando l'avvio senza HUD).
/// - Permette di disattivarli (o nasconderli solo in Scene View) per lavorare comodamente sui pannelli UI.
/// - All'uscita dal Play Mode può ripristinare lo stato precedente, disattivarli sempre o lasciarli invariati.
/// </summary>
[InitializeOnLoad]
public static class IntroBootOverlayController
{
    public enum ExitPlayBehavior
    {
        RestorePrevious = 0,
        AlwaysDisable = 1,
        LeaveAsIs = 2
    }

    private const string PrefPrefix = "SpaceGame_IntroBootTool_";
    private const string PrefAutoActivateOnPlay = PrefPrefix + "AutoActivateOnPlay";
    private const string PrefManageIntro = PrefPrefix + "ManageIntro";
    private const string PrefManageBoot = PrefPrefix + "ManageBoot";
    private const string PrefExitPlayBehavior = PrefPrefix + "ExitPlayBehavior";
    private const string PrefLogActions = PrefPrefix + "LogActions";

    private const string SessionKeySavedStates = PrefPrefix + "SavedStates";
    private const string SessionKeyHasSavedStates = PrefPrefix + "HasSavedStates";

    private const string IntroFallbackName = "IntroSequence";
    private const string BootFallbackName = "BootHandshakeScreen";

    public static bool AutoActivateOnPlay
    {
        get => EditorPrefs.GetBool(PrefAutoActivateOnPlay, true);
        set => EditorPrefs.SetBool(PrefAutoActivateOnPlay, value);
    }

    public static bool ManageIntroSequence
    {
        get => EditorPrefs.GetBool(PrefManageIntro, true);
        set => EditorPrefs.SetBool(PrefManageIntro, value);
    }

    public static bool ManageBootHandshake
    {
        get => EditorPrefs.GetBool(PrefManageBoot, true);
        set => EditorPrefs.SetBool(PrefManageBoot, value);
    }

    public static ExitPlayBehavior OnExitPlay
    {
        get => (ExitPlayBehavior)EditorPrefs.GetInt(PrefExitPlayBehavior, (int)ExitPlayBehavior.RestorePrevious);
        set => EditorPrefs.SetInt(PrefExitPlayBehavior, (int)value);
    }

    public static bool LogActions
    {
        get => EditorPrefs.GetBool(PrefLogActions, true);
        set => EditorPrefs.SetBool(PrefLogActions, value);
    }

    static IntroBootOverlayController()
    {
        EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
        EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    public struct TargetEntry
    {
        public GameObject gameObject;
        public string label;
        public string sceneName;
        public string hierarchyPath;
        public bool isIntro;
    }

    /// <summary>
    /// Trova tutte le istanze di IntroSequence e BootHandshakeScreen nelle scene attualmente aperte.
    /// </summary>
    public static List<TargetEntry> FindTargets(bool includeIntro = true, bool includeBoot = true)
    {
        List<TargetEntry> results = new List<TargetEntry>();
        HashSet<GameObject> seen = new HashSet<GameObject>();

        if (includeIntro)
        {
            IntroSequenceController[] intros = UnityEngine.Object.FindObjectsByType<IntroSequenceController>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (var intro in intros)
            {
                if (intro == null) continue;
                AddIfValidSceneObject(intro.gameObject, IntroFallbackName, true, seen, results);
            }
        }

        if (includeBoot)
        {
            BootHandshakeScreen[] boots = UnityEngine.Object.FindObjectsByType<BootHandshakeScreen>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (var boot in boots)
            {
                if (boot == null) continue;
                AddIfValidSceneObject(boot.gameObject, BootFallbackName, false, seen, results);
            }
        }

        // Fallback per nome nel caso un oggetto non abbia il componente previsto
        int sceneCount = SceneManager.sceneCount;
        for (int i = 0; i < sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.IsValid() || !scene.isLoaded) continue;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] allTransforms = roots[r].GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < allTransforms.Length; t++)
                {
                    GameObject go = allTransforms[t].gameObject;
                    if (seen.Contains(go)) continue;

                    if (includeIntro && string.Equals(go.name, IntroFallbackName, StringComparison.Ordinal))
                    {
                        AddIfValidSceneObject(go, IntroFallbackName, true, seen, results);
                    }
                    else if (includeBoot && string.Equals(go.name, BootFallbackName, StringComparison.Ordinal))
                    {
                        AddIfValidSceneObject(go, BootFallbackName, false, seen, results);
                    }
                }
            }
        }

        results.Sort((a, b) =>
        {
            int typeCmp = b.isIntro.CompareTo(a.isIntro);
            if (typeCmp != 0) return typeCmp;
            int sceneCmp = string.Compare(a.sceneName, b.sceneName, StringComparison.Ordinal);
            if (sceneCmp != 0) return sceneCmp;
            return string.Compare(a.hierarchyPath, b.hierarchyPath, StringComparison.Ordinal);
        });

        return results;
    }

    private static void AddIfValidSceneObject(
        GameObject go,
        string label,
        bool isIntro,
        HashSet<GameObject> seen,
        List<TargetEntry> results)
    {
        if (go == null || seen.Contains(go)) return;
        Scene scene = go.scene;
        if (!scene.IsValid() || !scene.isLoaded) return;

        seen.Add(go);
        results.Add(new TargetEntry
        {
            gameObject = go,
            label = label,
            sceneName = string.IsNullOrEmpty(scene.name) ? "Scena Senza Nome" : scene.name,
            hierarchyPath = GetHierarchyPath(go.transform),
            isIntro = isIntro
        });
    }

    private static string GetTargetKey(GameObject go)
    {
        string scenePath = go.scene.path;
        if (string.IsNullOrEmpty(scenePath))
        {
            scenePath = go.scene.name ?? string.Empty;
        }
        return $"{scenePath}|{GetHierarchyPath(go.transform)}";
    }

    private static string GetHierarchyPath(Transform transform)
    {
        if (transform == null) return string.Empty;
        StringBuilder sb = new StringBuilder(transform.name);
        Transform current = transform.parent;
        while (current != null)
        {
            sb.Insert(0, '/');
            sb.Insert(0, current.name);
            current = current.parent;
        }
        return sb.ToString();
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            OnExitingEditMode();
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            OnEnteredEditMode();
        }
    }

    private static void OnExitingEditMode()
    {
        if (!AutoActivateOnPlay) return;

        List<TargetEntry> targets = FindTargets(ManageIntroSequence, ManageBootHandshake);
        if (targets.Count == 0) return;

        StringBuilder serializedStates = new StringBuilder();
        int activatedCount = 0;

        for (int i = 0; i < targets.Count; i++)
        {
            GameObject go = targets[i].gameObject;
            if (go == null) continue;

            bool wasActive = go.activeSelf;
            if (serializedStates.Length > 0) serializedStates.Append('\n');
            serializedStates.Append(GetTargetKey(go));
            serializedStates.Append('\t');
            serializedStates.Append(wasActive ? '1' : '0');

            if (!wasActive)
            {
                go.SetActive(true);
                activatedCount++;
            }

            if (!go.activeInHierarchy)
            {
                string parentName = go.transform.parent != null ? go.transform.parent.name : "Root";
                Debug.LogWarning(
                    $"<color=yellow>[IntroBootTool]</color> '{targets[i].hierarchyPath}' è stato attivato, " +
                    $"ma ha un genitore disattivato ('{parentName}') quindi potrebbe non eseguirsi in Play Mode.");
            }
        }

        SessionState.SetString(SessionKeySavedStates, serializedStates.ToString());
        SessionState.SetBool(SessionKeyHasSavedStates, true);

        if (LogActions && activatedCount > 0)
        {
            Debug.Log($"<color=cyan>[IntroBootTool]</color> Play Mode avviato: attivati automaticamente <b>{activatedCount}</b> pannelli (Intro/Boot).");
        }
    }

    private static void OnEnteredEditMode()
    {
        ExitPlayBehavior behavior = OnExitPlay;
        if (behavior == ExitPlayBehavior.LeaveAsIs)
        {
            ClearSavedStates();
            return;
        }

        if (behavior == ExitPlayBehavior.AlwaysDisable)
        {
            ClearSavedStates();
            int disabled = SetAllTargetsActive(false, recordUndo: false, markDirty: false);
            if (LogActions && disabled > 0)
            {
                Debug.Log($"<color=cyan>[IntroBootTool]</color> Ritorno in Edit Mode: disattivati <b>{disabled}</b> pannelli (Intro/Boot) per la vista Scene.");
            }
            return;
        }

        // RestorePrevious
        if (!SessionState.GetBool(SessionKeyHasSavedStates, false)) return;

        string raw = SessionState.GetString(SessionKeySavedStates, string.Empty);
        ClearSavedStates();
        if (string.IsNullOrEmpty(raw)) return;

        Dictionary<string, bool> savedMap = new Dictionary<string, bool>(StringComparer.Ordinal);
        string[] lines = raw.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            int sep = lines[i].LastIndexOf('\t');
            if (sep <= 0 || sep >= lines[i].Length - 1) continue;
            string key = lines[i].Substring(0, sep);
            bool wasActive = lines[i][sep + 1] == '1';
            savedMap[key] = wasActive;
        }

        List<TargetEntry> targets = FindTargets(true, true);
        int restoredCount = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            GameObject go = targets[i].gameObject;
            if (go == null) continue;

            string key = GetTargetKey(go);
            if (savedMap.TryGetValue(key, out bool wasActive) && go.activeSelf != wasActive)
            {
                go.SetActive(wasActive);
                restoredCount++;
            }
        }

        if (LogActions && restoredCount > 0)
        {
            Debug.Log($"<color=cyan>[IntroBootTool]</color> Ritorno in Edit Mode: ripristinato lo stato pre-Play di <b>{restoredCount}</b> pannelli (Intro/Boot).");
        }
    }

    private static void ClearSavedStates()
    {
        SessionState.EraseString(SessionKeySavedStates);
        SessionState.EraseBool(SessionKeyHasSavedStates);
    }

    public static int SetAllTargetsActive(bool active, bool recordUndo = true, bool markDirty = true)
    {
        List<TargetEntry> targets = FindTargets(ManageIntroSequence, ManageBootHandshake);
        int changedCount = 0;

        for (int i = 0; i < targets.Count; i++)
        {
            GameObject go = targets[i].gameObject;
            if (go == null) continue;

            if (go.activeSelf != active)
            {
                if (recordUndo)
                {
                    Undo.RecordObject(go, active ? "Attiva Intro/Boot" : "Disattiva Intro/Boot");
                }
                go.SetActive(active);
                if (markDirty && !Application.isPlaying && go.scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(go.scene);
                }
                changedCount++;
            }

            if (active && SceneVisibilityManager.instance.IsHidden(go))
            {
                SceneVisibilityManager.instance.Show(go, true);
            }
        }

        return changedCount;
    }

    public static int SetAllTargetsSceneHidden(bool hidden)
    {
        List<TargetEntry> targets = FindTargets(ManageIntroSequence, ManageBootHandshake);
        int changedCount = 0;

        for (int i = 0; i < targets.Count; i++)
        {
            GameObject go = targets[i].gameObject;
            if (go == null) continue;

            bool isCurrentlyHidden = SceneVisibilityManager.instance.IsHidden(go);
            if (isCurrentlyHidden != hidden)
            {
                if (hidden)
                {
                    SceneVisibilityManager.instance.Hide(go, true);
                }
                else
                {
                    SceneVisibilityManager.instance.Show(go, true);
                }
                changedCount++;
            }
        }

        return changedCount;
    }

    public static void ToggleTargetActive(GameObject go)
    {
        if (go == null) return;
        bool next = !go.activeSelf;
        Undo.RecordObject(go, next ? "Attiva pannello Intro/Boot" : "Disattiva pannello Intro/Boot");
        go.SetActive(next);
        if (!Application.isPlaying && go.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(go.scene);
        }
        if (next && SceneVisibilityManager.instance.IsHidden(go))
        {
            SceneVisibilityManager.instance.Show(go, true);
        }
    }

    public static void ToggleTargetSceneHidden(GameObject go)
    {
        if (go == null) return;
        if (SceneVisibilityManager.instance.IsHidden(go))
        {
            SceneVisibilityManager.instance.Show(go, true);
        }
        else
        {
            SceneVisibilityManager.instance.Hide(go, true);
        }
    }

    [MenuItem("Tools/UI/Intro & Boot Overlay Tool", priority = 110)]
    public static void OpenWindow()
    {
        IntroBootOverlayWindow.ShowWindow();
    }

    [MenuItem("Tools/UI/Disattiva Intro & Boot (Scene View)", priority = 111)]
    public static void DisableForSceneViewMenu()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[IntroBootTool] Esci dal Play Mode per disattivare i pannelli nella vista Scene.");
            return;
        }
        int changed = SetAllTargetsActive(false);
        if (LogActions)
        {
            Debug.Log($"<color=yellow>[IntroBootTool]</color> Disattivati {changed} pannelli (Intro/Boot) per lavorare nella Scene View.");
        }
    }

    [MenuItem("Tools/UI/Attiva Intro & Boot", priority = 112)]
    public static void EnableAllMenu()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[IntroBootTool] Esci dal Play Mode per modificare i pannelli nella vista Scene.");
            return;
        }
        int changed = SetAllTargetsActive(true);
        if (LogActions)
        {
            Debug.Log($"<color=green>[IntroBootTool]</color> Attivati {changed} pannelli (Intro/Boot).");
        }
    }

    [MenuItem("Tools/UI/Toggle Intro & Boot", priority = 113)]
    public static void ToggleAllMenu()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[IntroBootTool] Esci dal Play Mode per modificare i pannelli nella vista Scene.");
            return;
        }
        List<TargetEntry> targets = FindTargets(ManageIntroSequence, ManageBootHandshake);
        if (targets.Count == 0)
        {
            Debug.LogWarning("[IntroBootTool] Nessun IntroSequence o BootHandshakeScreen trovato nelle scene aperte.");
            return;
        }

        bool anyActive = false;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].gameObject != null && targets[i].gameObject.activeSelf)
            {
                anyActive = true;
                break;
            }
        }

        bool nextState = !anyActive;
        int changed = SetAllTargetsActive(nextState);
        if (LogActions)
        {
            string stateLabel = nextState ? "Attivati" : "Disattivati";
            Debug.Log($"<color=cyan>[IntroBootTool]</color> Toggle: {stateLabel} {changed} pannelli (Intro/Boot).");
        }
    }
}

/// <summary>
/// Finestra Editor compatta e dockable per controllare IntroSequence e BootHandshakeScreen.
/// </summary>
public class IntroBootOverlayWindow : EditorWindow
{
    private Vector2 _scrollPos;
    private GUIStyle _badgeStyle;

    public static void ShowWindow()
    {
        var window = GetWindow<IntroBootOverlayWindow>("Intro & Boot Tool");
        window.minSize = new Vector2(360f, 340f);
        window.Show();
    }

    private void OnEnable()
    {
        EditorApplication.hierarchyChanged += Repaint;
        SceneVisibilityManager.visibilityChanged += Repaint;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private void OnDisable()
    {
        EditorApplication.hierarchyChanged -= Repaint;
        SceneVisibilityManager.visibilityChanged -= Repaint;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
    }

    private void OnPlayModeChanged(PlayModeStateChange _)
    {
        Repaint();
    }

    private void EnsureStyles()
    {
        if (_badgeStyle == null)
        {
            _badgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }
    }

    private void OnGUI()
    {
        EnsureStyles();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Intro & Boot Overlay Tool", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Nasconde o disattiva IntroSequence e BootHandshakeScreen mentre lavori sui pannelli in Scene View " +
            "e li riattiva automaticamente quando avvii il Play Mode per mantenere la HUD funzionante.",
            MessageType.Info);

        EditorGUILayout.Space(4);
        DrawQuickActions();

        EditorGUILayout.Space(8);
        DrawSettings();

        EditorGUILayout.Space(8);
        DrawTargetsList();
    }

    private void DrawQuickActions()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Azioni Rapide", EditorStyles.miniBoldLabel);

        EditorGUI.BeginDisabledGroup(Application.isPlaying);
        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(1f, 0.72f, 0.45f);
        if (GUILayout.Button("Disattiva (Scene View)", GUILayout.Height(28)))
        {
            IntroBootOverlayController.DisableForSceneViewMenu();
        }
        GUI.backgroundColor = new Color(0.55f, 0.92f, 0.62f);
        if (GUILayout.Button("Attiva in Scena", GUILayout.Height(28)))
        {
            IntroBootOverlayController.EnableAllMenu();
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Nascondi solo in Scene View (Occhio)", GUILayout.Height(22)))
        {
            IntroBootOverlayController.SetAllTargetsSceneHidden(true);
        }
        if (GUILayout.Button("Mostra in Scene View", GUILayout.Height(22)))
        {
            IntroBootOverlayController.SetAllTargetsSceneHidden(false);
        }
        EditorGUILayout.EndHorizontal();
        EditorGUI.EndDisabledGroup();

        if (Application.isPlaying)
        {
            EditorGUILayout.LabelField("Play Mode attivo: le modifiche in Scena sono sospese.", EditorStyles.centeredGreyMiniLabel);
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawSettings()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Automazione Play Mode", EditorStyles.miniBoldLabel);

        bool autoActivate = EditorGUILayout.ToggleLeft(
            "Attiva automaticamente all'avvio del Play Mode",
            IntroBootOverlayController.AutoActivateOnPlay);
        if (autoActivate != IntroBootOverlayController.AutoActivateOnPlay)
        {
            IntroBootOverlayController.AutoActivateOnPlay = autoActivate;
        }

        EditorGUILayout.BeginHorizontal();
        bool manageIntro = EditorGUILayout.ToggleLeft("Gestisci IntroSequence", IntroBootOverlayController.ManageIntroSequence, GUILayout.Width(170));
        if (manageIntro != IntroBootOverlayController.ManageIntroSequence)
        {
            IntroBootOverlayController.ManageIntroSequence = manageIntro;
        }

        bool manageBoot = EditorGUILayout.ToggleLeft("Gestisci BootHandshakeScreen", IntroBootOverlayController.ManageBootHandshake);
        if (manageBoot != IntroBootOverlayController.ManageBootHandshake)
        {
            IntroBootOverlayController.ManageBootHandshake = manageBoot;
        }
        EditorGUILayout.EndHorizontal();

        var exitBehavior = (IntroBootOverlayController.ExitPlayBehavior)EditorGUILayout.EnumPopup(
            "Uscendo dal Play Mode",
            IntroBootOverlayController.OnExitPlay);
        if (exitBehavior != IntroBootOverlayController.OnExitPlay)
        {
            IntroBootOverlayController.OnExitPlay = exitBehavior;
        }

        bool logActions = EditorGUILayout.ToggleLeft("Mostra log in Console", IntroBootOverlayController.LogActions);
        if (logActions != IntroBootOverlayController.LogActions)
        {
            IntroBootOverlayController.LogActions = logActions;
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawTargetsList()
    {
        List<IntroBootOverlayController.TargetEntry> targets = IntroBootOverlayController.FindTargets(true, true);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Oggetti trovati nelle scene aperte ({targets.Count})", EditorStyles.boldLabel);
        if (GUILayout.Button("Aggiorna", GUILayout.Width(72)))
        {
            Repaint();
        }
        EditorGUILayout.EndHorizontal();

        if (targets.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "Nessun IntroSequence o BootHandshakeScreen trovato nelle scene attualmente aperte.",
                MessageType.Warning);
            return;
        }

        bool anyInactive = false;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].gameObject != null && !targets[i].gameObject.activeSelf)
            {
                anyInactive = true;
                break;
            }
        }

        if (anyInactive && !Application.isPlaying)
        {
            EditorGUILayout.HelpBox(
                "Uno o più pannelli sono disattivi in Edit Mode. " +
                (IntroBootOverlayController.AutoActivateOnPlay
                    ? "Verranno attivati automaticamente al Play. Ricorda di riattivarli se devi fare una Build."
                    : "ATTENZIONE: l'auto-attivazione in Play Mode è disabilitata!"),
                IntroBootOverlayController.AutoActivateOnPlay ? MessageType.Info : MessageType.Warning);
        }

        _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
        for (int i = 0; i < targets.Count; i++)
        {
            var entry = targets[i];
            if (entry.gameObject == null) continue;

            bool isActive = entry.gameObject.activeSelf;
            bool isHidden = SceneVisibilityManager.instance.IsHidden(entry.gameObject);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            Color prevColor = GUI.color;
            GUI.color = isActive ? new Color(0.45f, 0.95f, 0.55f) : new Color(1f, 0.55f, 0.45f);
            GUILayout.Label(isActive ? "ATTIVO" : "OFF", _badgeStyle, GUILayout.Width(48));
            GUI.color = prevColor;

            EditorGUILayout.LabelField(entry.label, EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(Application.isPlaying);
            if (GUILayout.Button(isActive ? "Disattiva" : "Attiva", GUILayout.Width(68)))
            {
                IntroBootOverlayController.ToggleTargetActive(entry.gameObject);
            }

            if (GUILayout.Button(isHidden ? "Mostra" : "Occhio", GUILayout.Width(54)))
            {
                IntroBootOverlayController.ToggleTargetSceneHidden(entry.gameObject);
            }
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Sel.", GUILayout.Width(38)))
            {
                Selection.activeGameObject = entry.gameObject;
                EditorGUIUtility.PingObject(entry.gameObject);
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField(
                $"[{entry.sceneName}] {entry.hierarchyPath}" + (isHidden ? "  (nascosto in Scene View)" : string.Empty),
                EditorStyles.miniLabel);

            if (isActive && !entry.gameObject.activeInHierarchy)
            {
                EditorGUILayout.LabelField("Attenzione: un oggetto genitore è disattivo.", EditorStyles.miniBoldLabel);
            }

            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
    }
}
#endif
