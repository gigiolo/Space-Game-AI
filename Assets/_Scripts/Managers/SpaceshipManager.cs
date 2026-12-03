using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;
using BreakInfinity;

public class SpaceshipManager : MonoBehaviour
{
    public static SpaceshipManager Instance { get; private set; }

    [Header("UI References")]
    public GameObject menuPanel;
    public Transform listContent;
    public SpaceshipSlotUI slotPrefab;

    [Header("Database")]
    public List<SpaceshipDefinition> spaceshipDatabase;

    [Header("Runtime State")]
    public List<SpaceshipItem> fleet = new List<SpaceshipItem>();
    
    private List<SpaceshipSlotUI> _activeSlots = new List<SpaceshipSlotUI>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (menuPanel) 
        {
            menuPanel.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance)
            GameManager.Instance.OnEconomyUpdated -= RefreshAllSlots;
    }

    public BigDouble GetTotalSpaceshipSpeed()
    {
        return 0;
    }

    public void ToggleMenu()
    {
        if (menuPanel)
        {
            menuPanel.SetActive(false);
        }
    }

    private void InitializeDatabase()
    {
        if (fleet == null) fleet = new List<SpaceshipItem>();
        
        foreach (var def in spaceshipDatabase)
        {
            if (!fleet.Exists(x => x.info.id == def.id))
            {
                fleet.Add(new SpaceshipItem(def));
            }
        }
    }

    public void LoadFleetLevels(List<ResearchSaveData> savedData)
    {
        InitializeDatabase(); 
        if (fleet != null)
        {
            foreach (var ship in fleet) if (ship != null) ship.currentLevel = 0;
        }

        if (savedData != null && savedData.Count > 0)
        {
            int loadedCount = 0;
            foreach (var saved in savedData)
            {
                if (saved == null || string.IsNullOrEmpty(saved.id)) continue;
                var item = fleet.Find(x => x != null && x.info != null && string.Equals(x.info.id?.Trim(), saved.id.Trim(), System.StringComparison.OrdinalIgnoreCase));
                if (item != null)
                {
                    item.currentLevel = saved.level;
                    loadedCount++;
                }
                else
                {
                    Debug.LogWarning($"<color=yellow>[SpaceshipManager]</color> Nave salvata con ID '{saved.id}' (Liv. {saved.level}) non trovata nella flotta.");
                }
            }
            Debug.Log($"<color=green>[SpaceshipManager]</color> Caricate {loadedCount}/{savedData.Count} navi della flotta.");
        }
        else
        {
            Debug.Log("<color=grey>[SpaceshipManager]</color> Nessuna nave presente nei dati di salvataggio (livello 0).");
        }
        RefreshAllSlots();
    }

    private void InitializeUI()
    {
        if (!listContent || !slotPrefab) return;

        foreach (Transform child in listContent) Destroy(child.gameObject);
        _activeSlots.Clear();

        foreach (var ship in fleet)
        {
            var newSlot = Instantiate(slotPrefab, listContent);
            newSlot.transform.localScale = Vector3.one; 
            newSlot.Setup(ship, OnBuyShip);
            _activeSlots.Add(newSlot);
        }
    }

    private void OnBuyShip(SpaceshipItem ship)
    {
        if (ship.IsMaxed()) return;

        BigDouble cost = ship.GetCost();
        bool purchaseSuccess = false;

        if (ship.info.currencyType == SpaceshipCurrency.Energy)
        {
            if (GameManager.Instance.TrySpend(cost)) purchaseSuccess = true;
        }
        else
        {
            if (GameManager.Instance.TrySpendPureIridium(cost)) purchaseSuccess = true;
        }

        if (purchaseSuccess)
        {
            ship.currentLevel++;
            RefreshAllSlots();
            GameManager.Instance.ForceUIUpdate();
            GameManager.Instance.SaveGame();
        }
    }

    private void RefreshAllSlots()
    {
        if (!menuPanel || !menuPanel.activeSelf) return;

        _activeSlots.RemoveAll(s => s == null);

        for(int i = 0; i < _activeSlots.Count; i++)
        {
            _activeSlots[i].RefreshUI();
        }
    }
}