using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum DockAxis
{
    Up_Y,            // +Y (pad.up) - Freccia VERDE in Local
    Down_NegativeY,  // -Y (-pad.up)
    Forward_Z,       // +Z (pad.forward) - Freccia BLU in Local
    Back_NegativeZ,  // -Z (-pad.forward)
    Right_X,         // +X (pad.right) - Freccia ROSSA in Local
    Left_NegativeX   // -X (-pad.right)
}

public enum DockDirectionMode
{
    Bidirezionale_Casuale, // Casuale 50/50 tra Up_Y e Down_Y (entrambi i lati del disco)
    Solo_Up_Y,             // Sempre e solo verso +Y
    Solo_Down_Y            // Sempre e solo verso -Y
}

public class SpaceshipLanding : MonoBehaviour
{
    [Header("Landing Settings")]
    [Tooltip("Durata del volo dall'ingresso nello spazio all'attracco.")]
    public float duration = 4.0f;
    
    [Tooltip("Curva di movimento/accelerazione (consigliato: veloce all'inizio, frena verso la fine).")]
    public AnimationCurve movementCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Dock Alignment Settings")]
    [Tooltip("Modalità direzione: Bidirezionale (entrambi i versi) o unidirezionale.")]
    public DockDirectionMode directionMode = DockDirectionMode.Bidirezionale_Casuale;

    [Tooltip("Specifica quale asse locale del dock rappresenta la direzione perpendicolare (Freccia Verde = Up_Y).")]
    public DockAxis dockAxis = DockAxis.Up_Y;

    [Tooltip("Inverte la direzione (se la freccia punta verso l'interno anziché verso lo spazio).")]
    public bool invertDirection = false;

    [Header("Trajectory & Corridor Settings")]
    [Tooltip("Distanza dal dock lungo il suo asse per l'allineamento perpendicolare.")]
    public float perpendicularDistance = 6.0f;

    [Tooltip("Altezza dell'arco della curva di avvicinamento.")]
    public float curveHeight = 8.0f;

    [Tooltip("Distanza da cui parte la nave nello spazio profondo.")]
    public float spawnDistance = 35f;

    [Header("Model Settings")]
    [Tooltip("Inverte la rotazione se il modello 3D della nave vola 'di coda'.")]
    public bool fixInvertedModel = false;

    [Header("Visuals")]
    public GameObject trailVisuals;
    public ParticleSystem landingVFX;
    public GameObject shipMesh;

    [Header("Arrival & Progressive Fade Out")]
    [Tooltip("Durata in secondi della scomparsa progressiva della scia dopo l'attracco.")]
    public float trailFadeDuration = 3.0f;

    [Tooltip("Durata in secondi dell'assorbimento visivo della sonda nel dock.")]
    public float headFadeDuration = 0.4f;

    private Transform _targetTransform;
    private System.Action<Vector3> _onLandedCallback;

    public static Vector3 GetAxisDirection(Transform target, DockAxis axis, bool invert = false)
    {
        if (target == null) return Vector3.up;

        Vector3 dir;
        switch (axis)
        {
            case DockAxis.Up_Y: dir = target.up; break;
            case DockAxis.Down_NegativeY: dir = -target.up; break;
            case DockAxis.Forward_Z: dir = target.forward; break;
            case DockAxis.Back_NegativeZ: dir = -target.forward; break;
            case DockAxis.Right_X: dir = target.right; break;
            case DockAxis.Left_NegativeX: dir = -target.right; break;
            default: dir = target.up; break;
        }

        return invert ? -dir : dir;
    }

    public static Vector3 GetRotatedUp(Transform target, Vector3 worldNormal)
    {
        if (target == null) return Vector3.up;
        Vector3 up = target.forward;
        if (Mathf.Abs(Vector3.Dot(worldNormal, up)) > 0.85f)
        {
            up = target.up;
        }
        Vector3 orthoUp = Vector3.ProjectOnPlane(up, worldNormal).normalized;
        if (orthoUp == Vector3.zero)
        {
            orthoUp = Vector3.ProjectOnPlane(target.right, worldNormal).normalized;
        }
        return orthoUp;
    }

    public void BeginLanding(Transform targetPad, System.Action<Vector3> onLanded)
    {
        _targetTransform = targetPad;
        _onLandedCallback = onLanded;

        if (directionMode == DockDirectionMode.Bidirezionale_Casuale)
        {
            invertDirection = (Random.value > 0.5f);
        }
        else if (directionMode == DockDirectionMode.Solo_Down_Y)
        {
            invertDirection = true;
        }
        else if (directionMode == DockDirectionMode.Solo_Up_Y)
        {
            invertDirection = false;
        }

        Vector3 padPos = targetPad != null ? targetPad.position : Vector3.zero;
        Vector3 padForward = targetPad != null ? GetAxisDirection(targetPad, dockAxis, invertDirection) : Vector3.up;
        Vector3 padUp = targetPad != null ? GetRotatedUp(targetPad, padForward) : Vector3.forward;

        Vector3 startPos = CalculateSpawnPosition(padPos, padForward, padUp);
        transform.position = startPos;

        StartCoroutine(LandingRoutine(startPos, padPos, padForward));
    }

    public void BeginLanding(Vector3 startPos, Vector3 targetPos, System.Action<Vector3> onLanded)
    {
        _targetTransform = null;
        _onLandedCallback = onLanded;

        if (directionMode == DockDirectionMode.Bidirezionale_Casuale)
        {
            invertDirection = (Random.value > 0.5f);
        }
        else if (directionMode == DockDirectionMode.Solo_Down_Y)
        {
            invertDirection = true;
        }
        else if (directionMode == DockDirectionMode.Solo_Up_Y)
        {
            invertDirection = false;
        }

        Vector3 targetNormal = targetPos.normalized;
        if (invertDirection) targetNormal = -targetNormal;
        Vector3 finalStartPos = startPos;

        if (Vector3.Distance(startPos, targetPos) < 1.0f)
        {
            finalStartPos = CalculateSpawnPosition(targetPos, targetNormal, Vector3.up);
        }

        transform.position = finalStartPos;
        StartCoroutine(LandingRoutine(finalStartPos, targetPos, targetNormal));
    }

    private Vector3 CalculateSpawnPosition(Vector3 targetPos, Vector3 forwardDir, Vector3 upDir)
    {
        Vector3 rightDir = Vector3.Cross(upDir, forwardDir).normalized;
        if (rightDir == Vector3.zero) rightDir = Vector3.right;

        float lateralOffset = Random.Range(-0.35f, 0.35f);
        float verticalOffset = Random.Range(0.15f, 0.45f);
        Vector3 coneDir = (forwardDir + rightDir * lateralOffset + upDir * verticalOffset).normalized;

        if (Camera.main != null)
        {
            Vector3 camDir = Camera.main.transform.position.normalized;
            if (Vector3.Dot(coneDir, camDir) > 0.65f)
            {
                coneDir = (coneDir - camDir * 0.5f).normalized;
            }
        }

        return targetPos + coneDir * spawnDistance;
    }

    private IEnumerator LandingRoutine(Vector3 p0, Vector3 initialTargetPos, Vector3 initialTargetNormal)
    {
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float curveT = movementCurve != null ? movementCurve.Evaluate(t) : Mathf.SmoothStep(0, 1, t);

            // --- 1. LETTURA DINAMICA DELLA POSIZIONE E ASSE DEL DOCK ---
            Vector3 currentPadPos = _targetTransform != null ? _targetTransform.position : initialTargetPos;
            Vector3 currentPadNormal = _targetTransform != null ? GetAxisDirection(_targetTransform, dockAxis, invertDirection) : initialTargetNormal;
            Vector3 currentPadUp = _targetTransform != null ? GetRotatedUp(_targetTransform, currentPadNormal) : currentPadPos.normalized;

            // --- 2. PUNTI DI CONTROLLO BÉZIER CUBICA ---
            Vector3 p3 = currentPadPos;
            Vector3 p2 = currentPadPos + currentPadNormal * perpendicularDistance;
            Vector3 midPoint = Vector3.Lerp(p0, p2, 0.5f);
            Vector3 p1 = midPoint + currentPadNormal * curveHeight;

            // Raggio visualizzato in Play Mode nella vista Scena
            Debug.DrawRay(currentPadPos, currentPadNormal * perpendicularDistance, Color.magenta);
            Debug.DrawLine(p2, p3, Color.cyan);

            Vector3 currentPos = CalculateCubicBezierPoint(curveT, p0, p1, p2, p3);
            transform.position = currentPos;

            // --- 3. ORIENTAMENTO DINAMICO ---
            float lookAheadT = Mathf.Clamp01(curveT + 0.02f);
            Vector3 nextPos = CalculateCubicBezierPoint(lookAheadT, p0, p1, p2, p3);
            Vector3 tangentDir = (nextPos - currentPos).normalized;

            if (tangentDir == Vector3.zero)
            {
                tangentDir = -currentPadNormal;
            }

            Vector3 lookDir = fixInvertedModel ? -tangentDir : tangentDir;
            Vector3 targetUp = Vector3.Slerp(currentPos.normalized, currentPadUp, curveT);

            if (lookDir != Vector3.zero)
            {
                Vector3 safeUp = targetUp;
                if (Mathf.Abs(Vector3.Dot(lookDir.normalized, safeUp.normalized)) > 0.95f)
                {
                    safeUp = Vector3.Cross(lookDir, Vector3.right);
                    if (safeUp.sqrMagnitude < 0.01f)
                    {
                        safeUp = Vector3.Cross(lookDir, Vector3.up);
                    }
                }
                Quaternion targetRot = Quaternion.LookRotation(lookDir, safeUp);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 20f);
            }

            yield return null;
        }

        Vector3 finalPos = _targetTransform != null ? _targetTransform.position : initialTargetPos;
        transform.position = finalPos;
        HandleImpact(finalPos);
    }

    private Vector3 CalculateCubicBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
    {
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;
        float uuu = uu * u;
        float ttt = tt * t;

        Vector3 p = uuu * p0;
        p += 3f * uu * t * p1;
        p += 3f * u * tt * p2;
        p += ttt * p3;

        return p;
    }

    private void HandleImpact(Vector3 pos)
    {
        if (landingVFX)
        {
            landingVFX.transform.position = pos;
            landingVFX.transform.rotation = Quaternion.LookRotation(pos.normalized);
            landingVFX.Play();
        }

        StartCoroutine(ArrivalAndFadeRoutine(pos));
    }

    private IEnumerator ArrivalAndFadeRoutine(Vector3 pos)
    {
        // 1. Fermiamo subito l'emissione di nuove particelle sulla scia
        ParticleSystem[] trailPS = trailVisuals != null ? trailVisuals.GetComponentsInChildren<ParticleSystem>() : null;
        if (trailPS != null)
        {
            foreach (var ps in trailPS)
            {
                if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        TrailRenderer[] trails = trailVisuals != null ? trailVisuals.GetComponentsInChildren<TrailRenderer>() : null;
        if (trails != null)
        {
            foreach (var tr in trails)
            {
                if (tr != null) tr.emitting = false;
            }
        }

        // Cache dei renderer della scia (sia TrailRenderer che ParticleSystemRenderer)
        List<Renderer> psRenderers = new List<Renderer>();
        if (trailVisuals != null)
        {
            trailVisuals.GetComponentsInChildren(true, psRenderers);
        }

        // Cache dei materiali istanziati per modulare la dissolvenza
        List<Material> trailMats = new List<Material>();
        List<float> initialIntensities = new List<float>();
        List<Color> initialColors = new List<Color>();

        foreach (var rend in psRenderers)
        {
            if (rend != null && rend.material != null)
            {
                Material m = rend.material;
                trailMats.Add(m);

                float intensity = m.HasProperty("_Intensity") ? m.GetFloat("_Intensity") : 1.5f;
                initialIntensities.Add(intensity);

                Color baseCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") :
                               (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                initialColors.Add(baseCol);
            }
        }

        // Cache della testa della sonda
        Vector3 initialHeadScale = shipMesh != null ? shipMesh.transform.localScale : Vector3.zero;

        // Notifica completamento atterraggio
        StartCoroutine(TriggerCallbackAfter(0.1f, pos));

        float timer = 0f;
        float totalDuration = Mathf.Max(trailFadeDuration, headFadeDuration);

        while (timer < totalDuration)
        {
            timer += Time.deltaTime;

            // --- A. DISSOLVENZA E ASSORBIMENTO DELLA TESTA NEL DOCK ---
            if (shipMesh != null && shipMesh.activeSelf)
            {
                if (timer < headFadeDuration)
                {
                    float headT = Mathf.Clamp01(timer / headFadeDuration);
                    shipMesh.transform.localScale = Vector3.Lerp(initialHeadScale, Vector3.zero, headT);
                }
                else
                {
                    shipMesh.transform.localScale = Vector3.zero;
                    shipMesh.SetActive(false);
                }
            }

            // --- B. DISSOLVENZA PROGRESSIVA DELLA SCIA DI PARTICELLE ---
            float trailT = Mathf.Clamp01(timer / trailFadeDuration);
            float fadeAlpha = Mathf.SmoothStep(1.0f, 0.0f, trailT);

            for (int i = 0; i < trailMats.Count; i++)
            {
                var mat = trailMats[i];
                if (mat == null) continue;

                if (mat.HasProperty("_Intensity"))
                {
                    mat.SetFloat("_Intensity", initialIntensities[i] * fadeAlpha);
                }

                Color c = initialColors[i];
                c.a *= fadeAlpha;

                if (mat.HasProperty("_BaseColor"))
                {
                    mat.SetColor("_BaseColor", c);
                }
                else if (mat.HasProperty("_Color"))
                {
                    mat.SetColor("_Color", c);
                }
            }

            if (trails != null)
            {
                foreach (var tr in trails)
                {
                    if (tr != null)
                    {
                        Color c = tr.startColor;
                        c.a = fadeAlpha;
                        tr.startColor = c;
                    }
                }
            }

            // Mantiene la sonda agganciata al pad in rotazione
            if (_targetTransform != null)
            {
                transform.position = _targetTransform.position;
            }

            yield return null;
        }

        // Cleanup dei materiali istanziati
        foreach (var mat in trailMats)
        {
            if (mat != null) Destroy(mat);
        }

        Destroy(gameObject);
    }

    private IEnumerator TriggerCallbackAfter(float delay, Vector3 pos)
    {
        yield return new WaitForSeconds(delay);
        _onLandedCallback?.Invoke(pos);
    }

    private void OnDrawGizmosSelected()
    {
        if (_targetTransform != null)
        {
            Gizmos.color = Color.magenta;
            Vector3 dir = GetAxisDirection(_targetTransform, dockAxis, invertDirection);
            Gizmos.DrawRay(_targetTransform.position, dir * 4f);
            Gizmos.DrawWireSphere(_targetTransform.position + dir * 4f, 0.2f);

            if (directionMode == DockDirectionMode.Bidirezionale_Casuale)
            {
                Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
                Gizmos.DrawRay(_targetTransform.position, -dir * 4f);
                Gizmos.DrawWireSphere(_targetTransform.position - dir * 4f, 0.2f);
            }
        }
    }
}
