// --- File: _Scripts\SpaceshipFlight.cs ---
using UnityEngine;
using System.Collections;

public class SpaceshipFlight : MonoBehaviour
{
    [Header("Traiettoria (Timing)")]
    [Tooltip("Secondi di volo perpendicolare prima di iniziare a curvare.")]
    public float verticalDuration = 0.5f; 

    [Tooltip("Quanto tempo impiega per completare la virata verso lo spazio profondo.")]
    public float curveDuration = 5.0f;
    
    [Tooltip("Definisce la morbidezza della virata.")]
    public AnimationCurve turnCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Controllo Velocità")]
    public float startSpeed = 2.0f;
    public float endSpeed = 25.0f;
    public AnimationCurve accelerationCurve = AnimationCurve.Linear(0, 0, 1, 1);

    [Header("Visuals")]
    public float lifeTime = 20f;
    public float fadeDuration = 3f;
    public MeshRenderer[] shipRenderers;

    private Vector3 _inheritedDrift = Vector3.zero;

    public void Launch(Vector3 startPos, Vector3 surfaceNormal, Vector3 driftVelocity = default)
    {
        transform.position = startPos;
        Vector3 safeUp = Vector3.up;
        if (Mathf.Abs(Vector3.Dot(surfaceNormal.normalized, safeUp)) > 0.95f)
        {
            safeUp = Vector3.forward;
        }
        transform.rotation = Quaternion.LookRotation(surfaceNormal, safeUp);
        
        _inheritedDrift = driftVelocity;
        
        StartCoroutine(FlightRoutine(surfaceNormal));
    }

    private IEnumerator FlightRoutine(Vector3 upDir)
    {
        float timer = 0f;
        
        // --- 1. CALCOLO VETTORE RADIALE (Fuga dal pianeta) ---
        // Vogliamo allontanarci sempre dal centro del mondo (0,0,0) sul piano orizzontale
        Vector3 outwardDir = transform.position;
        outwardDir.y = 0f; 
        if (outwardDir == Vector3.zero) outwardDir = Vector3.forward;
        outwardDir.Normalize();

        // --- 2. TRAIETTORIA A VENTAGLIO ---
        // Invece di una direzione totalmente casuale a 360°, partiamo da quella radiale
        // e aggiungiamo una variazione laterale per farle aprire a ventaglio.
        Vector3 randomOffset = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
        
        // Il fattore 0.8f determina quanto è ampio il ventaglio (0 = dritto, 1 = largo)
        Vector3 targetSpaceDir = (outwardDir + randomOffset * 0.8f).normalized;

        // Failsafe: Se la sonda sta puntando troppo di lato, forziamo l'uscita
        if (Vector3.Dot(targetSpaceDir, outwardDir) < 0.3f)
        {
            targetSpaceDir = outwardDir;
        }

        // --- 3. ANTI-CLIPPING CAMERA CORRETTO ---
        if (Camera.main != null)
        {
            Vector3 camForward = Camera.main.transform.forward;
            camForward.y = 0f; 
            camForward.Normalize();
            
            // Se la sonda sta venendo dritta in faccia alla telecamera...
            if (Vector3.Dot(targetSpaceDir, camForward) < -0.4f)
            {
                // ...la deviamo LATERALMENTE (destra o sinistra) e MAI in avanti!
                Vector3 camRight = Camera.main.transform.right;
                camRight.y = 0f;
                camRight.Normalize();
                
                float randomSign = (Random.value > 0.5f) ? 1f : -1f;
                targetSpaceDir = (targetSpaceDir + camRight * randomSign * 1.5f).normalized;
            }
        }

        // Anti-degenerazione Slerp: Se targetSpaceDir è quasi opposto a upDir, deviamo leggermente
        if (Vector3.Dot(upDir.normalized, targetSpaceDir.normalized) < -0.95f)
        {
            Vector3 cross = Vector3.Cross(upDir, Vector3.up).normalized;
            if (cross == Vector3.zero) cross = Vector3.Cross(upDir, Vector3.forward).normalized;
            targetSpaceDir = (targetSpaceDir + cross * 0.5f).normalized;
        }

        // --- 4. ESECUZIONE VOLO ---
        while (timer < lifeTime)
        {
            timer += Time.deltaTime;
            
            float normalizedTime = Mathf.Clamp01(timer / lifeTime);
            float speedMultiplier = accelerationCurve.Evaluate(normalizedTime);
            float currentSpeed = Mathf.Lerp(startSpeed, endSpeed, speedMultiplier);

            Vector3 currentDirection;

            if (timer < verticalDuration)
            {
                currentDirection = upDir;
            }
            else if (timer < verticalDuration + curveDuration)
            {
                float timeInCurve = timer - verticalDuration;
                float t = Mathf.Clamp01(timeInCurve / curveDuration);
                float curveT = turnCurve.Evaluate(t);
                currentDirection = Vector3.Slerp(upDir, targetSpaceDir, curveT);
            }
            else
            {
                currentDirection = targetSpaceDir;
            }

            if (currentDirection != Vector3.zero)
            {
                Vector3 safeLookUp = Vector3.up;
                if (Mathf.Abs(Vector3.Dot(currentDirection.normalized, safeLookUp)) > 0.95f)
                {
                    safeLookUp = Vector3.forward;
                }
                Quaternion targetRot = Quaternion.LookRotation(currentDirection, safeLookUp);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
            }

            // Cancellazione graduale della deriva per stabilizzare il volo
            float driftCancelProgress = Mathf.Clamp01(timer / (verticalDuration + curveDuration));
            Vector3 currentDrift = Vector3.Lerp(_inheritedDrift, Vector3.zero, driftCancelProgress);

            Vector3 forwardMovement = transform.forward * currentSpeed;
            transform.position += (forwardMovement + currentDrift) * Time.deltaTime;

            if (timer >= lifeTime - fadeDuration)
            {
                StartFadeOut((lifeTime - timer) / fadeDuration);
            }

            yield return null;
        }

        Destroy(gameObject);
    }

    private void StartFadeOut(float alpha)
    {
        transform.localScale = Vector3.one * alpha;

        TrailRenderer[] trails = GetComponentsInChildren<TrailRenderer>();
        foreach (var tr in trails)
        {
            if (tr == null) continue;
            tr.emitting = false;
            foreach (var mat in tr.materials)
            {
                if (mat.HasProperty("_BaseColor"))
                {
                    Color c = mat.GetColor("_BaseColor"); c.a = alpha; mat.SetColor("_BaseColor", c);
                }
                if (mat.HasProperty("_Intensity"))
                {
                    mat.SetFloat("_Intensity", mat.GetFloat("_Intensity") * alpha);
                }
            }
        }

        foreach (var rend in shipRenderers)
        {
            if (rend == null) continue;
            foreach (var mat in rend.materials)
            {
                if (mat.HasProperty("_BaseColor")) 
                {
                    Color c = mat.GetColor("_BaseColor"); c.a = alpha; mat.SetColor("_BaseColor", c);
                }
                else if (mat.HasProperty("_Color"))
                {
                    Color c = mat.color; c.a = alpha; mat.color = c;
                }
            }
        }
    }
}