// --- File: _Scripts\AsteroidEvent.cs ---
using UnityEngine;
using BreakInfinity; 

public class AsteroidEvent : MonoBehaviour
{
    [Header("Visuals")]
    [SerializeField] private float rotationSpeed = 100f;
    [SerializeField] private ParticleSystem explosionVFX;
    [SerializeField] private GameObject meshObject; 
    
    [Header("Rewards")]
    [SerializeField] private float rewardMultiplier = 15f;
    [Tooltip("Se vero, questo asteroide darà premi doppi!")]
    [SerializeField] private bool isGolden = false;

    private Vector3 _p0; 
    private Vector3 _p1; 
    private Vector3 _p2; 
    private float _duration;
    private float _timeElapsed;
      
    private bool _isInitialized = false;
    private bool _hasBeenHit = false; 
    private System.Action<AsteroidEvent> _onDespawnCallback;
    private Vector3 _currentVelocityDir = Vector3.forward;
    private Vector3 _tumbleAxis = Vector3.up;
    private AsteroidFresnelShockwave _fresnelShockwave;

    public void Setup(Vector3 start, Vector3 end, Vector3 curveControlPoint, float speed, System.Action<AsteroidEvent> onDespawn)
    {
        _p0 = start;
        _p2 = end;
        _p1 = curveControlPoint;
        _onDespawnCallback = onDespawn;

        float approxDistance = Vector3.Distance(start, end);
        if (speed <= 0) speed = 1f;
        _duration = approxDistance / speed;
        _timeElapsed = 0f;

        transform.position = _p0;
        transform.rotation = Quaternion.identity; 
        _hasBeenHit = false;
        _tumbleAxis = Random.onUnitSphere;

        if (meshObject)
        {
            meshObject.SetActive(true);
            meshObject.transform.rotation = Random.rotation; 
        }

        RealisticAsteroidVisuals visuals = GetComponent<RealisticAsteroidVisuals>();
        if (visuals != null)
        {
            visuals.SetupVisuals(isGolden);
        }

        if (_fresnelShockwave == null)
        {
            _fresnelShockwave = GetComponentInChildren<AsteroidFresnelShockwave>(true);
        }
        if (_fresnelShockwave != null)
        {
            _fresnelShockwave.StopAndHide();
        }
        
        _isInitialized = true;
    }

    private void Update()
    {
        if (!_isInitialized) return;

        _timeElapsed += Time.deltaTime;
        float t = _timeElapsed / _duration;

        if (t >= 1f)
        {
            Despawn();
            return;
        }

        Vector3 newPos = CalculateBezierPoint(t, _p0, _p1, _p2);
        Vector3 direction = (newPos - transform.position).normalized;
        
        if (direction != Vector3.zero)
        {
            _currentVelocityDir = direction;
            transform.rotation = Quaternion.LookRotation(direction);
        }
        
        transform.position = newPos;

        if (!_hasBeenHit && meshObject)
            meshObject.transform.Rotate(_tumbleAxis, rotationSpeed * Time.deltaTime, Space.Self);
    }

    private Vector3 CalculateBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
    {
        float u = 1 - t;
        float tt = t * t;
        float uu = u * u;
        
        Vector3 p = uu * p0; 
        p += 2 * u * t * p1; 
        p += tt * p2;        
        
        return p;
    }

    public void OnHit()
    {
        if (!_isInitialized || _hasBeenHit) return;

        _hasBeenHit = true; 

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RecordAsteroidDestroyed();
        }

        GiveReward(); 
        PlayExplosion();
        
        if (meshObject) meshObject.SetActive(false);

        if (explosionVFX != null)
            Invoke(nameof(Despawn), 1.0f); 
        else
            Despawn();
    }

    private void GiveReward()
    {
        if (GameManager.Instance == null) return;
        
        BigDouble energyReward = GameManager.Instance.EffectiveIncomePerSec * rewardMultiplier;
        if (energyReward <= 0) energyReward = 10;

        if (isGolden)
        {
            energyReward *= 5;
        }

        GameManager.Instance.AddEnergy(energyReward);

        // I frammenti di iridio vengono prodotti solo dopo l'acquisto e il completamento del Magazzino Iridio
        if (!OrbitalStationManager.IsIridiumVaultReady()) return;

        // Iridio Base
        int baseIridium = Random.Range(2, 11);
        
        // --- APPLICAZIONE BONUS TEORIA & STAZIONE: Ricompensa Iridio ---
        float iridiumBonus = DroneManager.Instance != null ? (float)DroneManager.Instance.GetTheoryBonus(TheoryBonusType.AsteroidIridiumReward) : 0f;
        float vaultMult = StationBonuses.Instance != null ? StationBonuses.Instance.GetVaultIridiumMultiplier() : 1.0f;
        float globalIri = (GameManager.Instance != null && GameManager.Instance.globalIridiumYieldMultiplier > 0)
            ? GameManager.Instance.globalIridiumYieldMultiplier
            : 1f;
        int iridiumReward = Mathf.RoundToInt(baseIridium * (1f + iridiumBonus) * vaultMult * globalIri);

        if (isGolden)
        {
            iridiumReward *= 2;
        }

        // Calcolo della direzione di movimento istantanea dell'asteroide
        Vector3 asteroidDirection = _currentVelocityDir != Vector3.zero
            ? _currentVelocityDir
            : (transform.forward != Vector3.zero ? transform.forward : Vector3.forward);

        // Generazione frammenti d'Iridio fisici/visivi che proseguono lungo la traiettoria dell'asteroide
        int shardCount = Mathf.Clamp(iridiumReward, 3, 8);
        int iridiumPerShard = Mathf.Max(1, iridiumReward / shardCount);
        int remainder = iridiumReward % shardCount;

        if (IridiumShardPool.Instance != null)
        {
            IridiumShardPool.Instance.SpawnShards(transform.position, asteroidDirection, shardCount, iridiumPerShard, remainder);
        }
        else
        {
            // Fallback diretto nel caso in cui l'Object Pool non sia presente
            GameManager.Instance.AddPureIridium(iridiumReward);
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowPureIridiumFeedback(iridiumReward);
            }
        }
    }

    private void PlayExplosion()
    {
        if (explosionVFX != null) 
        {
            explosionVFX.Play(true); 
        }

        if (_fresnelShockwave == null)
        {
            _fresnelShockwave = GetComponentInChildren<AsteroidFresnelShockwave>(true);
        }
        if (_fresnelShockwave != null)
        {
            _fresnelShockwave.Play(transform.position);
        }

        // Impatto nel vuoto cosmico: Sub-Thump sordo, Ducking del suono e feedback aptico
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.TriggerAsteroidImpact();
        }
    }

    private void Despawn()
    {
        _isInitialized = false; 
        _onDespawnCallback?.Invoke(this);
    }
}