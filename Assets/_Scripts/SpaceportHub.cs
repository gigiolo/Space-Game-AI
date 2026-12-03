// --- File: _Scripts\SpaceportHub.cs ---
using UnityEngine;
using System.Collections.Generic;

public class SpaceportHub : MonoBehaviour
{
    [Header("Slot di Lancio/Atterraggio")]
    [Tooltip("Inserire qui i GameObject dei pad o dei tubi nell'ordine cronologico di sblocco.")]
    public List<Transform> launchPads = new List<Transform>();

    [Header("Allineamento Asse Dock")]
    [Tooltip("Modalità direzione: Bidirezionale (entrambi i versi Up_Y e Down_Y), Solo Up_Y, o Solo Down_Y.")]
    public DockDirectionMode directionMode = DockDirectionMode.Bidirezionale_Casuale;

    [Tooltip("Specifica quale asse locale dei pad rappresenta la direzione perpendicolare (Freccia Verde = Up_Y).")]
    public DockAxis dockAxis = DockAxis.Up_Y;

    [Tooltip("Inverte la direzione se la freccia punta verso l'interno anziché verso lo spazio.")]
    public bool invertDirection = false;

    // Restituisce la direzione normale effettiva di uscita/ingresso dal dock
    public Vector3 GetPadDirection(Transform pad)
    {
        return SpaceshipLanding.GetAxisDirection(pad, dockAxis, invertDirection);
    }

    // Restituisce un pad valido in base alla progressione del giocatore
    public Transform GetRandomPad()
    {
        if (OrbitalDockManager.Instance != null && OrbitalDockManager.Instance.HasActiveDock)
        {
            Transform dockPad = OrbitalDockManager.Instance.GetRandomPad();
            if (dockPad != null) return dockPad;
        }

        if (launchPads != null && launchPads.Count > 0)
        {
            int unlockedCount = 1;
            
            if (DroneManager.Instance != null)
            {
                unlockedCount = DroneManager.Instance.unlockedSlots;
            }

            int availablePads = Mathf.Min(launchPads.Count, unlockedCount);
            int randomIndex = Random.Range(0, availablePads);
            if (launchPads[randomIndex] != null)
            {
                return launchPads[randomIndex];
            }
        }
        
        // Backup di sicurezza: cerca Pipe_1 o un figlio renderer
        Transform pipe = transform.Find("Pipe_1");
        if (pipe != null) return pipe;

        return this.transform; 
    }

    // Calcola il vettore di inerzia (velocità tangenziale) della stazione
    public Vector3 GetPadDriftVelocity(Transform pad)
    {
        OrbitalStructure orbitStruct = GetComponentInParent<OrbitalStructure>();
        
        if (orbitStruct != null)
        {
            Vector3 planetCenter = orbitStruct.planetTarget != null ? orbitStruct.planetTarget.position : Vector3.zero;
            Vector3 directionFromCenter = (pad.position - planetCenter).normalized;
            
            Vector3 tangentialDir = Vector3.Cross(orbitStruct.orbitAxis, directionFromCenter).normalized;
            
            if (orbitStruct.orbitSpeed < 0) tangentialDir = -tangentialDir;

            float angularVelocityRads = Mathf.Abs(orbitStruct.orbitSpeed) * Mathf.Deg2Rad;
            float linearSpeed = angularVelocityRads * orbitStruct.orbitDistance;
            
            return tangentialDir * linearSpeed;
        }
        
        return Vector3.zero;
    }

    private void OnDrawGizmos()
    {
        List<Transform> targets = (launchPads != null && launchPads.Count > 0) ? launchPads : new List<Transform> { this.transform };

        foreach (var pad in targets)
        {
            if (pad == null) continue;

            Vector3 dir = GetPadDirection(pad);

            // 1. Freccia VERDE: Decollo lungo l'asse selezionato (Up_Y)
            Gizmos.color = Color.green;
            Gizmos.DrawRay(pad.position, dir * 3.5f);
            Gizmos.DrawWireSphere(pad.position + dir * 3.5f, 0.15f);

            // 2. Freccia CIANO: Atterraggio (lungo la stessa retta perpendicolare)
            Gizmos.color = Color.cyan;
            Gizmos.DrawRay(pad.position + dir * 4f, -dir * 4f);
            Gizmos.DrawWireSphere(pad.position, 0.2f);

            // Se la modalità è Bidirezionale, disegniamo le frecce anche sul lato opposto (-Y)
            if (directionMode == DockDirectionMode.Bidirezionale_Casuale)
            {
                Vector3 dirDown = -dir;

                // Freccia VERDE CHIARO: Decollo verso -Y
                Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.7f);
                Gizmos.DrawRay(pad.position, dirDown * 3.5f);
                Gizmos.DrawWireSphere(pad.position + dirDown * 3.5f, 0.15f);

                // Freccia CIANO CHIARO: Atterraggio da -Y verso il pad
                Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.7f);
                Gizmos.DrawRay(pad.position + dirDown * 4f, -dirDown * 4f);
            }

            // 3. Cerchio GIALLO: Mostra il disco del dock
            Gizmos.color = Color.yellow;
            DrawWireCircle(pad.position, dir, 0.6f);
        }
    }

    private void DrawWireCircle(Vector3 center, Vector3 normal, float radius)
    {
        Vector3 from = Vector3.Cross(normal, Vector3.up);
        if (from == Vector3.zero) from = Vector3.Cross(normal, Vector3.right);
        from.Normalize();

        int segments = 24;
        float angleStep = 360f / segments;
        Vector3 prevPoint = center + from * radius;

        for (int i = 1; i <= segments; i++)
        {
            Vector3 nextPoint = center + Quaternion.AngleAxis(i * angleStep, normal) * from * radius;
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }
    }
}
