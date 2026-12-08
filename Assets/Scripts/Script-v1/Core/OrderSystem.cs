using System;
using UnityEngine;
using FishNet;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using SiloSystem;
using EdenFarm.Audio;

namespace TruckOrder
{
    /// <summary>
    /// Snapshot atomik status pesanan truk agar seluruh field order
    /// (ID, tipe item, jumlah target, progres, status, durasi) tersinkronisasi bersamaan ke client.
    /// </summary>
    [Serializable]
    public struct OrderSnapshot : IEquatable<OrderSnapshot>
    {
        public int OrderId;
        public HarvestType ItemType;
        public int RequiredAmount;
        public int CurrentAmount;
        public OrderStatus Status;
        public float TotalPatience;
        public int RewardPerUnit;

        public bool Equals(OrderSnapshot other)
        {
            return OrderId == other.OrderId
                && ItemType == other.ItemType
                && RequiredAmount == other.RequiredAmount
                && CurrentAmount == other.CurrentAmount
                && Status == other.Status
                && Mathf.Approximately(TotalPatience, other.TotalPatience)
                && RewardPerUnit == other.RewardPerUnit;
        }
    }

    /// <summary>
    /// Sistem sentral pengelolaan pesanan truk (Order System).
    /// Server-authoritative: Mengatur siklus hidup pesanan, kuantitas kebutuhan,
    /// progres penyetoran Padi dari pemain, dan timer sabar truk yang tersinkronisasi via FishNet.
    /// </summary>
    public class OrderSystem : NetworkBehaviour
    {
        public static OrderSystem Instance { get; private set; }

        [Header("Referensi Sistem")]
        [Tooltip("Komponen pengelola uang/reward. Jika null, akan otomatis mencari di scene.")]
        [SerializeField] private MonoBehaviour moneyManagerComponent;

        [Header("Konfigurasi Reward")]
        [SerializeField] private int defaultRewardPerUnit = 10;

        // FishNet Synchronized Variables (Server Authority)
        public readonly SyncVar<OrderSnapshot> SyncedOrderSnapshot = new();
        public readonly SyncVar<float> SyncedRemainingPatience = new(0f);
        public readonly SyncVar<NetworkObject> SyncedActiveTruckNob = new();

        // Events untuk UI, Audio, dan GameStateManager
        public event Action<Order> OnOrderActivated;
        public event Action<Order, int> OnOrderProgressChanged;
        public event Action<Order> OnOrderCompleted;
        public event Action<Order> OnOrderFailed;
        public static event Action<int> OnMoneyEarned;

        public Order ActiveOrder { get; private set; }
        
        private TruckController _activeTruck;
        public TruckController ActiveTruck
        {
            get
            {
                if (_activeTruck != null) return _activeTruck;
                if (SyncedActiveTruckNob.Value != null)
                {
                    _activeTruck = SyncedActiveTruckNob.Value.GetComponent<TruckController>();
                    if (_activeTruck != null) return _activeTruck;
                }
                if (TruckQueueManager.Instance != null) return TruckQueueManager.Instance.ActiveTruck;
                return null;
            }
            private set => _activeTruck = value;
        }

        public bool HasActiveOrder => SyncedOrderSnapshot.Value.Status == OrderStatus.Active;
        public float RemainingPatienceTime => _localRemainingPatience;
        public float TotalPatienceTime => SyncedOrderSnapshot.Value.TotalPatience;

        private IMoneyManager _moneyManager;
        private float _localRemainingPatience = 0f;
        private float _patienceSyncTimer = 0f;
        private int _rewardPerUnit = 10;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            ResolveMoneyManager();
            _rewardPerUnit = defaultRewardPerUnit;

            SyncedOrderSnapshot.OnChange += HandleOrderSnapshotChanged;
            SyncedRemainingPatience.OnChange += HandlePatienceChanged;
            SyncedActiveTruckNob.OnChange += HandleActiveTruckChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            if (SyncedActiveTruckNob.Value != null)
            {
                _activeTruck = SyncedActiveTruckNob.Value.GetComponent<TruckController>();
            }

            // Late-join support: Terapkan snapshot order saat ini secara utuh
            OrderSnapshot snapshot = SyncedOrderSnapshot.Value;
            if (snapshot.Status == OrderStatus.Active)
            {
                ApplyOrderSnapshot(default, snapshot, isLateJoin: true);
                Debug.Log($"<color=cyan>[OrderSystem]</color> Late-join sync: Menerima order aktif #{snapshot.OrderId} ({snapshot.CurrentAmount}/{snapshot.RequiredAmount} {snapshot.ItemType}). Sisa waktu: {_localRemainingPatience:F1}s.");
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            SyncedOrderSnapshot.OnChange -= HandleOrderSnapshotChanged;
            SyncedRemainingPatience.OnChange -= HandlePatienceChanged;
            SyncedActiveTruckNob.OnChange -= HandleActiveTruckChanged;
        }

        private void ResolveMoneyManager()
        {
            if (moneyManagerComponent is IMoneyManager mgr)
            {
                _moneyManager = mgr;
            }
            else
            {
                _moneyManager = FindObjectOfType<SimpleMoneyManager>();
                if (_moneyManager == null)
                {
                    GameObject moneyObj = new GameObject("MoneyManager");
                    _moneyManager = moneyObj.AddComponent<SimpleMoneyManager>();
                }
            }
        }

        private void Update()
        {
            if (!HasActiveOrder) return;

            bool isServer = IsServerStarted || (!InstanceFinder.IsServerStarted && !InstanceFinder.IsClientStarted);
            if (isServer)
            {
                // Server authoritative timer countdown (throttle SyncVar ke setiap 1 detik untuk hemat bandwidth)
                _localRemainingPatience -= Time.deltaTime;
                _patienceSyncTimer += Time.deltaTime;

                if (_localRemainingPatience <= 0f)
                {
                    _localRemainingPatience = 0f;
                    SyncedRemainingPatience.Value = 0f;
                    _patienceSyncTimer = 0f;
                    FailActiveOrder();
                }
                else if (_patienceSyncTimer >= 1.0f)
                {
                    _patienceSyncTimer = 0f;
                    SyncedRemainingPatience.Value = _localRemainingPatience;
                }
            }
            else
            {
                // Client smooth countdown interpolation
                if (_localRemainingPatience > 0f)
                {
                    _localRemainingPatience -= Time.deltaTime;
                    if (_localRemainingPatience < 0f) _localRemainingPatience = 0f;
                }
            }
        }

        // ==========================================
        // SYNCVAR CHANGE HANDLERS (ALL CLIENTS & SERVER)
        // ==========================================
        private void HandleOrderSnapshotChanged(OrderSnapshot prev, OrderSnapshot next, bool asServer)
        {
            ApplyOrderSnapshot(prev, next, isLateJoin: false);
        }

        private void ApplyOrderSnapshot(OrderSnapshot prev, OrderSnapshot next, bool isLateJoin)
        {
            _rewardPerUnit = next.RewardPerUnit > 0 ? next.RewardPerUnit : defaultRewardPerUnit;

            if (next.Status == OrderStatus.Pending)
            {
                ActiveOrder = null;
                return;
            }

            if (ActiveOrder == null
                || ActiveOrder.ItemType != next.ItemType
                || ActiveOrder.RequiredAmount != next.RequiredAmount
                || prev.OrderId != next.OrderId)
            {
                ActiveOrder = new Order(next.ItemType, next.RequiredAmount, _rewardPerUnit);
            }

            ActiveOrder.SetCurrentAmount(next.CurrentAmount);
            ActiveOrder.SetStatus(next.Status);

            if (next.Status == OrderStatus.Active)
            {
                bool isNewActivation = isLateJoin || prev.Status != OrderStatus.Active || prev.OrderId != next.OrderId;
                if (isNewActivation)
                {
                    float syncedRemaining = SyncedRemainingPatience.Value;
                    _localRemainingPatience = (isLateJoin && syncedRemaining > 0f && syncedRemaining <= next.TotalPatience)
                        ? syncedRemaining
                        : (syncedRemaining > 0f && syncedRemaining < next.TotalPatience ? syncedRemaining : next.TotalPatience);

                    Debug.Log($"<color=cyan>[OrderSystem]</color> Order #{next.OrderId} aktif: Butuh {ActiveOrder.CurrentAmount}/{ActiveOrder.RequiredAmount} {ActiveOrder.ItemType}. Reward: {ActiveOrder.TotalReward} Gold.");
                    OnOrderActivated?.Invoke(ActiveOrder);
                }
                else if (prev.CurrentAmount != next.CurrentAmount
                    || prev.RequiredAmount != next.RequiredAmount
                    || prev.ItemType != next.ItemType)
                {
                    int added = next.CurrentAmount - prev.CurrentAmount;
                    OnOrderProgressChanged?.Invoke(ActiveOrder, added);
                }
            }
            else if (next.Status == OrderStatus.Completed && prev.Status != OrderStatus.Completed)
            {
                Debug.Log("<color=green>[OrderSystem]</color> Order COMPLETED!");
                OnOrderCompleted?.Invoke(ActiveOrder);

                var truck = ActiveTruck;
                if (truck != null)
                {
                    truck.NotifyOrderCompleted();
                }
            }
            else if (next.Status == OrderStatus.Failed && prev.Status != OrderStatus.Failed)
            {
                Debug.LogWarning("<color=orange>[OrderSystem]</color> Order FAILED! Waktu habis.");
                OnOrderFailed?.Invoke(ActiveOrder);

                var truck = ActiveTruck;
                if (truck != null)
                {
                    truck.NotifyOrderFailed();
                }
            }
        }

        private void HandlePatienceChanged(float prev, float next, bool asServer)
        {
            _localRemainingPatience = next;
        }

        private void HandleActiveTruckChanged(NetworkObject prev, NetworkObject next, bool asServer)
        {
            _activeTruck = next != null ? next.GetComponent<TruckController>() : null;
        }

        // ==========================================
        // SERVER-AUTHORITATIVE ORDER MANAGEMENT
        // ==========================================
        /// <summary>
        /// Mengaktifkan pesanan baru dari Server saat truk tiba di loading spot.
        /// </summary>
        public void ServerActivateNewOrder(HarvestType itemType, int requiredAmount, float patienceTime, int rewardPerUnit, TruckController truck = null)
        {
            bool isServer = IsServerStarted || (!InstanceFinder.IsServerStarted && !InstanceFinder.IsClientStarted);
            if (!isServer) return;

            _activeTruck = truck;
            if (IsServerStarted)
            {
                SyncedActiveTruckNob.Value = truck != null ? truck.NetworkObject : null;
            }
            _rewardPerUnit = rewardPerUnit;
            _patienceSyncTimer = 0f;
            _localRemainingPatience = patienceTime;

            OrderSnapshot prevSnapshot = SyncedOrderSnapshot.Value;
            OrderSnapshot newSnapshot = new OrderSnapshot
            {
                OrderId = prevSnapshot.OrderId + 1,
                ItemType = itemType,
                RequiredAmount = Mathf.Max(1, requiredAmount),
                CurrentAmount = 0,
                Status = OrderStatus.Active,
                TotalPatience = patienceTime,
                RewardPerUnit = rewardPerUnit
            };

            SyncedRemainingPatience.Value = patienceTime;
            SyncedOrderSnapshot.Value = newSnapshot;

            ActiveOrder = new Order(newSnapshot.ItemType, newSnapshot.RequiredAmount, _rewardPerUnit);
            ActiveOrder.SetStatus(OrderStatus.Active);

            Debug.Log($"<color=cyan>[OrderSystem]</color> Server mengaktifkan order #{newSnapshot.OrderId}: {newSnapshot.RequiredAmount}x {newSnapshot.ItemType}, patience {patienceTime:F1}s.");

            // Fallback jika mode offline murni
            if (!IsServerStarted)
            {
                OnOrderActivated?.Invoke(ActiveOrder);
            }
        }

        /// <summary>
        /// Kompatibilitas mundur: Mengaktifkan pesanan lewat objek Order lokal.
        /// </summary>
        public void ActivateOrder(Order order, TruckController truck)
        {
            if (order == null) return;
            float patience = (truck != null && truck.TotalPatienceTime > 0f) ? truck.TotalPatienceTime : 120f;
            ServerActivateNewOrder(order.ItemType, order.RequiredAmount, patience, order.RewardPerUnit, truck);
        }

        // ==========================================
        // ITEM DEPOSIT LOGIC (CLIENT RPC & SERVER EXEC)
        // ==========================================
        /// <summary>
        /// Meminta penyetoran item dari inventory pemain ke pesanan aktif.
        /// </summary>
        public void RequestDepositItem(PlayerInventory player)
        {
            if (player == null) return;

            if (IsServerStarted || (!InstanceFinder.IsServerStarted && !InstanceFinder.IsClientStarted))
            {
                ProcessDepositItem(player);
            }
            else if (IsClientStarted)
            {
                ServerRequestDepositItem(player.NetworkObject);
            }
        }

        [ObserversRpc]
        private void ObserversPlayOrderSfx(byte sfxTypeByte, Vector2 worldPosition)
        {
            AudioManager.Instance?.PlayWorldSFX((SfxType)sfxTypeByte, worldPosition);
        }

        [ServerRpc(RequireOwnership = false)]
        public void ServerRequestDepositItem(NetworkObject playerNetObj)
        {
            if (playerNetObj == null) return;
            PlayerInventory player = playerNetObj.GetComponent<PlayerInventory>();
            if (player == null) return;

            ProcessDepositItem(player);
        }

        private void ProcessDepositItem(PlayerInventory player)
        {
            if (!HasActiveOrder)
            {
                Debug.LogWarning("[OrderSystem] Tidak ada order aktif saat ini.");
                return;
            }

            if (player == null || !player.HasItem)
            {
                Debug.LogWarning("[OrderSystem] Pemain tidak memegang item.");
                return;
            }

            if (player.IsHoldingSeed)
            {
                Debug.LogWarning("[OrderSystem] Pemain membawa benih, hanya menerima hasil panen.");
                return;
            }

            OrderSnapshot snapshot = SyncedOrderSnapshot.Value;
            if (player.HeldType != snapshot.ItemType)
            {
                Debug.LogWarning($"[OrderSystem] Item mismatch: Truk butuh {snapshot.ItemType}, pemain membawa {player.HeldType}.");
                return;
            }

            // Validasi jarak anti-cheat
            Vector3 targetCenter = ActiveTruck != null ? ActiveTruck.transform.position : transform.position;
            if (Vector2.Distance(player.transform.position, targetCenter) > 4.5f)
            {
                Debug.LogWarning($"[OrderSystem] Pemain terlalu jauh ({Vector2.Distance(player.transform.position, targetCenter):F2}m > 4.5m).");
                return;
            }

            int needed = snapshot.RequiredAmount - snapshot.CurrentAmount;
            if (needed <= 0) return;

            int addedAmount = Mathf.Min(player.HeldQuantity, needed);

            // Konsumsi item dari inventory pemain
            if (IsServerStarted)
            {
                player.ServerConsumeHeldItem(addedAmount);
            }
            else
            {
                player.ServerSetHeldItem(player.HeldType, player.HeldQuantity - addedAmount, player.HeldCategory);
            }

            snapshot.CurrentAmount += addedAmount;
            SyncedOrderSnapshot.Value = snapshot;
            if (ActiveOrder != null)
            {
                ActiveOrder.SetCurrentAmount(snapshot.CurrentAmount);
            }

            Debug.Log($"<color=green>[OrderSystem]</color> +{addedAmount} {snapshot.ItemType} disetor oleh player. Progress: {snapshot.CurrentAmount}/{snapshot.RequiredAmount}");

            if (IsServerStarted)
            {
                ObserversPlayOrderSfx((byte)SfxType.Interact, (Vector2)targetCenter);
            }
            else
            {
                AudioManager.Instance?.PlayWorldSFX(SfxType.Interact, targetCenter);
            }

            if (!IsServerStarted)
            {
                OnOrderProgressChanged?.Invoke(ActiveOrder, addedAmount);
            }

            if (snapshot.CurrentAmount >= snapshot.RequiredAmount)
            {
                CompleteActiveOrder();
            }
        }

        /// <summary>
        /// Kompatibilitas mundur untuk interaksi lokal.
        /// </summary>
        public bool TryInsertItem(PlayerInventory player, out int addedAmount, out string feedback)
        {
            addedAmount = 0;

            if (!HasActiveOrder)
            {
                feedback = "Tidak ada truk pesanan yang aktif saat ini.";
                return false;
            }

            if (player == null || !player.HasItem)
            {
                feedback = "Tangan kosong! Bawa Padi ke dekat truk untuk mengisi pesanan.";
                return false;
            }

            if (player.IsHoldingSeed)
            {
                feedback = "Tangan membawa Benih! Truk pesanan hanya menerima hasil panen Padi.";
                return false;
            }

            OrderSnapshot snapshot = SyncedOrderSnapshot.Value;
            if (player.HeldType != snapshot.ItemType)
            {
                feedback = $"Truk hanya membutuhkan {snapshot.ItemType}, bukan {player.HeldType}!";
                return false;
            }

            int needed = snapshot.RequiredAmount - snapshot.CurrentAmount;
            if (needed <= 0)
            {
                feedback = "Pesanan sudah terpenuhi!";
                return false;
            }

            addedAmount = Mathf.Min(player.HeldQuantity, needed);
            RequestDepositItem(player);
            feedback = $"Menyetor {addedAmount} {snapshot.ItemType} ke truk.";
            return true;
        }

        /// <summary>
        /// Menyelesaikan pesanan aktif, memberikan reward, dan memberitahu truk.
        /// </summary>
        public void CompleteActiveOrder()
        {
            if (!HasActiveOrder) return;

            OrderSnapshot snapshot = SyncedOrderSnapshot.Value;
            snapshot.Status = OrderStatus.Completed;
            SyncedOrderSnapshot.Value = snapshot;
            if (ActiveOrder != null)
            {
                ActiveOrder.SetStatus(OrderStatus.Completed);
            }

            int reward = snapshot.RequiredAmount * _rewardPerUnit;
            if (_moneyManager != null)
            {
                _moneyManager.AddMoney(reward);
            }
            OnMoneyEarned?.Invoke(reward);

            Debug.Log($"<color=green>[OrderSystem]</color> Order COMPLETED! Reward: {reward} Gold.");

            if (!IsServerStarted)
            {
                OnOrderCompleted?.Invoke(ActiveOrder);
                var truck = ActiveTruck;
                if (truck != null)
                {
                    truck.NotifyOrderCompleted();
                }
            }
        }

        /// <summary>
        /// Menandai pesanan gagal saat waktu tunggu habis.
        /// </summary>
        public void FailActiveOrder()
        {
            if (!HasActiveOrder) return;

            OrderSnapshot snapshot = SyncedOrderSnapshot.Value;
            snapshot.Status = OrderStatus.Failed;
            SyncedOrderSnapshot.Value = snapshot;
            if (ActiveOrder != null)
            {
                ActiveOrder.SetStatus(OrderStatus.Failed);
            }

            Debug.LogWarning("<color=orange>[OrderSystem]</color> Order FAILED! Waktu habis.");

            if (!IsServerStarted)
            {
                OnOrderFailed?.Invoke(ActiveOrder);
                var truck = ActiveTruck;
                if (truck != null)
                {
                    truck.NotifyOrderFailed();
                }
            }
        }

        /// <summary>
        /// Mengosongkan referensi order aktif setelah truk pergi.
        /// </summary>
        public void ClearActiveOrder()
        {
            bool isServer = IsServerStarted || (!InstanceFinder.IsServerStarted && !InstanceFinder.IsClientStarted);
            if (isServer)
            {
                OrderSnapshot snapshot = SyncedOrderSnapshot.Value;
                snapshot.Status = OrderStatus.Pending;
                SyncedOrderSnapshot.Value = snapshot;
            }
            ActiveOrder = null;
            _activeTruck = null;
        }
    }
}
