// --- File: _Scripts\Managers\IAPManager.cs ---
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

public class IAPManager : MonoBehaviour
{
    public static IAPManager Instance { get; private set; }

    [Header("Configurazione")]
    [Tooltip("Mostra log dettagliati nella console per il debug.")]
    [SerializeField] private bool debugMode = true;

    // --- ID DEI PRODOTTI ---
    // Questi dovranno essere IDENTICI a quelli che creeremo su Google Play / App Store in futuro.
    private const string PRODUCT_IRIDIUM_50 = "com.tuonome.spaceinc.iridium50";
    private const string PRODUCT_IRIDIUM_200 = "com.tuonome.spaceinc.iridium200";
    private const string PRODUCT_IRIDIUM_500 = "com.tuonome.spaceinc.iridium500";

    // Controller di Unity IAP v5
    private StoreController _storeController;
    private bool _isInitialized;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject); // Sopravvive ai cambi di scena come gli altri Manager
    }

    private void Start()
    {
        // Inizializza il sistema di acquisti all'avvio del gioco
        if (_storeController == null)
        {
            InitializePurchasing();
        }
    }

    private void OnDestroy()
    {
        if (_storeController == null) return;

        _storeController.OnStoreDisconnected -= OnStoreDisconnected;
        _storeController.OnProductsFetched -= OnProductsFetched;
        _storeController.OnProductsFetchFailed -= OnProductsFetchFailed;
        _storeController.OnPurchasePending -= OnPurchasePending;
        _storeController.OnPurchaseConfirmed -= OnPurchaseConfirmed;
        _storeController.OnPurchaseFailed -= OnPurchaseFailed;
    }

    private async void InitializePurchasing()
    {
        if (_storeController != null) return;

        _storeController = UnityIAPServices.StoreController();

        _storeController.OnStoreDisconnected += OnStoreDisconnected;
        _storeController.OnProductsFetched += OnProductsFetched;
        _storeController.OnProductsFetchFailed += OnProductsFetchFailed;
        _storeController.OnPurchasePending += OnPurchasePending;
        _storeController.OnPurchaseConfirmed += OnPurchaseConfirmed;
        _storeController.OnPurchaseFailed += OnPurchaseFailed;

        try
        {
            await _storeController.Connect();
            FetchProducts();
        }
        catch (Exception ex)
        {
            _isInitialized = false;
            if (debugMode) Debug.LogError($"[IAPManager] Errore durante la connessione allo store: {ex.Message}");
        }
    }

    private void FetchProducts()
    {
        // Registriamo i nostri 3 pacchetti come beni "Consumabili" (puoi comprarli infinite volte)
        var initialProductsToFetch = new List<ProductDefinition>
        {
            new(PRODUCT_IRIDIUM_50, ProductType.Consumable),
            new(PRODUCT_IRIDIUM_200, ProductType.Consumable),
            new(PRODUCT_IRIDIUM_500, ProductType.Consumable)
        };

        _storeController.FetchProducts(initialProductsToFetch);
    }

    private bool IsInitialized()
    {
        return _storeController != null && _isInitialized;
    }

    // --- METODI PUBBLICI PER I BOTTONI DELLA UI ---

    public void BuyIridium50() => BuyProduct(PRODUCT_IRIDIUM_50);
    public void BuyIridium200() => BuyProduct(PRODUCT_IRIDIUM_200);
    public void BuyIridium500() => BuyProduct(PRODUCT_IRIDIUM_500);

    private void BuyProduct(string productId)
    {
        if (!IsInitialized())
        {
            if (debugMode) Debug.LogWarning("[IAPManager] Acquisti non inizializzati.");
            return;
        }

        Product product = _storeController.GetProductById(productId);

        if (product != null && product.availableToPurchase)
        {
            if (debugMode) Debug.Log($"[IAPManager] Avvio acquisto per: {product.definition.id}");
            _storeController.PurchaseProduct(product);
        }
        else
        {
            if (debugMode) Debug.LogWarning("[IAPManager] Prodotto non trovato o non disponibile.");
        }
    }

    // --- CALLBACK DA UNITY IAP v5 (StoreController) ---

    private void OnStoreDisconnected(StoreConnectionFailureDescription description)
    {
        _isInitialized = false;
        if (debugMode) Debug.LogError($"[IAPManager] Connessione allo store persa o fallita: {description.message}");
    }

    private void OnProductsFetched(List<Product> products)
    {
        _isInitialized = true;
        if (debugMode) Debug.Log($"[IAPManager] Unity IAP inizializzato con successo. Prodotti caricati: {products.Count}.");
    }

    private void OnProductsFetchFailed(ProductFetchFailed failure)
    {
        _isInitialized = false;
        if (debugMode) Debug.LogError($"[IAPManager] Recupero prodotti fallito ({failure.FailedFetchProducts.Count} prodotti). Motivo: {failure.FailureReason}");
    }

    // QUESTO È IL PUNTO CRITICO: Cosa succede quando l'acquisto va a buon fine
    private void OnPurchasePending(PendingOrder order)
    {
        Product product = GetFirstProductInOrder(order);
        if (product == null)
        {
            if (debugMode) Debug.LogWarning("[IAPManager] Prodotto non trovato nell'ordine pendente.");
            return;
        }

        int rewardAmount = GetRewardAmount(product.definition.id);
        if (rewardAmount > 0)
        {
            GiveReward(rewardAmount);
        }
        else if (debugMode)
        {
            Debug.LogWarning($"[IAPManager] Prodotto sconosciuto acquistato: {product.definition.id}");
        }

        // Conferma l'acquisto per dire allo store (Google/Apple) che abbiamo consegnato la merce
        _storeController.ConfirmPurchase(order);
    }

    private void OnPurchaseConfirmed(Order order)
    {
        Product product = GetFirstProductInOrder(order);
        string productId = product != null ? product.definition.id : "sconosciuto";

        switch (order)
        {
            case ConfirmedOrder:
                if (debugMode) Debug.Log($"[IAPManager] Acquisto confermato per: {productId}");
                break;
            case FailedOrder failedOrder:
                if (debugMode) Debug.LogError($"[IAPManager] Conferma acquisto fallita per {productId}. Motivo: {failedOrder.FailureReason} - Dettagli: {failedOrder.Details}");
                break;
        }
    }

    private void OnPurchaseFailed(FailedOrder order)
    {
        Product product = GetFirstProductInOrder(order);
        string productId = product != null ? product.definition.id : "sconosciuto";
        if (debugMode) Debug.LogError($"[IAPManager] Acquisto fallito per {productId}. Motivo: {order.FailureReason} - Dettagli: {order.Details}");
    }

    private static Product GetFirstProductInOrder(Order order)
    {
        return order?.CartOrdered?.Items()?.FirstOrDefault()?.Product;
    }

    private static int GetRewardAmount(string productId) => productId switch
    {
        PRODUCT_IRIDIUM_50 => 50,
        PRODUCT_IRIDIUM_200 => 200,
        PRODUCT_IRIDIUM_500 => 500,
        _ => 0
    };

    private void GiveReward(int amount)
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddPureIridium(amount);
            if (debugMode) Debug.Log($"[IAPManager] Transazione completata! Aggiunti {amount} Iridio Puro.");

            // Opzionale: Mostra un messaggio nel terminale se esiste
            if (ShipTerminalController.Instance != null)
            {
                ShipTerminalController.Instance.ShowSystemMessage($"ACQUISTO COMPLETATO. +{amount} IRIDIO PURO ESTRATTO.");
            }
        }
    }
}