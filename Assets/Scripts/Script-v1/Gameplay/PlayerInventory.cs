using System;
using UnityEngine;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using EdenFarm.Audio;

namespace SiloSystem
{
    /// <summary>
    /// Komponen NetworkBehaviour pada karakter pemain untuk mengelola item yang sedang dibawa di tangan.
    /// Aturan Batch 2: Tiap player hanya bisa membawa 1 jenis item panen dalam satu waktu.
    /// Menggunakan SyncVar FishNet modern agar status item sinkron ke seluruh pemain di room.
    /// </summary>
    public class PlayerInventory : NetworkBehaviour
    {
        /// <summary>
        /// SyncVar menyimpan item panen yang sedang dipegang pemain.
        /// </summary>
        public readonly SyncVar<HarvestSlot> heldItem = new(new HarvestSlot(HarvestType.None, 0));

        [Header("Konfigurasi Stack")]
        [Tooltip("Jumlah maksimal benih yang dapat di-stack di tangan pemain.")]
        [SerializeField] private int maxSeedStack = 999;

        /// <summary>
        /// Event lokal dipicu ketika item di tangan berubah (untuk update HUD / UI).
        /// </summary>
        public event Action<HarvestSlot> OnHeldItemChanged;

        public bool HasItem => heldItem.Value.itemType != HarvestType.None && heldItem.Value.quantity > 0;
        public HarvestType HeldType => heldItem.Value.itemType;
        public int HeldQuantity => heldItem.Value.quantity;
        public ItemCategory HeldCategory => heldItem.Value.category;
        public int MaxSeedStack => maxSeedStack;
        public bool IsHoldingCrop => HasItem && heldItem.Value.category == ItemCategory.Crop;
        public bool IsHoldingSeed => HasItem && heldItem.Value.category == ItemCategory.Seed;

        private Utility.PlayerInput _playerInput;
        private PlayerAnimation _playerAnimation;
        private PlayerController _playerController;
        private PlayerHeldItemVisual _heldItemVisual;

        private void Awake()
        {
            heldItem.OnChange += HandleHeldItemChanged;
            _playerInput = GetComponent<Utility.PlayerInput>();
            _playerAnimation = GetComponent<PlayerAnimation>();
            _playerController = GetComponent<PlayerController>();
            _heldItemVisual = GetComponent<PlayerHeldItemVisual>();
        }

        private void Update()
        {
            if (!IsOwner) return;

            if (_playerInput == null) _playerInput = GetComponent<Utility.PlayerInput>();
            if (_playerAnimation == null) _playerAnimation = GetComponent<PlayerAnimation>();
            if (_playerController == null) _playerController = GetComponent<PlayerController>();

            if (_playerInput != null && _playerInput.IsInputEnabled && _playerInput.IsDropPressed && HasItem)
            {
                Vector2 throwDir = _playerController != null ? _playerController.FacingDirection : Vector2.down;
                ServerRequestDiscardHeldItem(throwDir);
                _playerAnimation?.TriggerThrowAnimation();
            }
        }

        private void OnDestroy()
        {
            heldItem.OnChange -= HandleHeldItemChanged;
        }

        private void HandleHeldItemChanged(HarvestSlot prev, HarvestSlot next, bool asServer)
        {
            OnHeldItemChanged?.Invoke(next);
        }

        /// <summary>
        /// Mengisi tangan pemain dengan item (Server-Authoritative).
        /// Mendukung hasil panen (Crop) maupun benih tanaman (Seed).
        /// </summary>
        public bool ServerSetHeldItem(HarvestType type, int quantity, ItemCategory category = ItemCategory.Crop)
        {
            if (!IsServerStarted)
            {
                Debug.LogError("[PlayerInventory] ServerSetHeldItem hanya boleh dipanggil di Server!");
                return false;
            }

            if (type == HarvestType.None || quantity <= 0)
            {
                heldItem.Value = new HarvestSlot(HarvestType.None, 0, ItemCategory.Crop);
                return true;
            }

            heldItem.Value = new HarvestSlot(type, quantity, category);
            return true;
        }

        /// <summary>
        /// Mengosongkan tangan pemain (Server-Authoritative).
        /// </summary>
        public void ServerClearHeldItem()
        {
            if (!IsServerStarted) return;
            heldItem.Value = new HarvestSlot(HarvestType.None, 0, ItemCategory.Crop);
        }

        /// <summary>
        /// Mengurangi kuantitas item di tangan pemain sejumlah amount (Server-Authoritative).
        /// </summary>
        public bool ServerConsumeHeldItem(int amount)
        {
            if (!IsServerStarted) return false;
            if (!HasItem || amount <= 0) return false;

            int currentQty = heldItem.Value.quantity;
            if (currentQty <= amount)
            {
                ServerClearHeldItem();
            }
            else
            {
                heldItem.Value = new HarvestSlot(heldItem.Value.itemType, currentQty - amount, heldItem.Value.category);
            }
            return true;
        }

        /// <summary>
        /// ServerRpc: Permintaan pemain untuk mengambil benih dari SeedSource terdekat.
        /// Server memvalidasi jarak ke sumber benih dan kondisi tangan pemain (Server-Authoritative).
        /// </summary>
        [ServerRpc]
        public void ServerRequestPickSeed(Vector2 sourcePosition, HarvestType seedType)
        {
            if (!IsServerStarted) return;

            // 1. Validasi jarak pemain ke sumber benih (Anti-Cheat)
            float dist = Vector2.Distance(transform.position, sourcePosition);
            if (dist > 3.5f)
            {
                Debug.LogWarning($"[PlayerInventory] Permintaan benih ditolak: Jarak terlalu jauh ({dist:F2}m > 3.5m).");
                return;
            }

            // 2. Validasi tangan pemain (mendukung stack benih bertipe sama seperti hasil panen)
            if (HasItem)
            {
                if (IsHoldingCrop)
                {
                    Debug.LogWarning($"[PlayerInventory] Pemain {OwnerId} sedang membawa hasil panen '{HeldType}'. Setor ke Silo terlebih dahulu.");
                    return;
                }

                if (IsHoldingSeed)
                {
                    if (HeldType != seedType)
                    {
                        Debug.LogWarning($"[PlayerInventory] Pemain {OwnerId} sudah membawa benih lain '{HeldType}'.");
                        return;
                    }

                    if (HeldQuantity >= maxSeedStack)
                    {
                        Debug.LogWarning($"[PlayerInventory] Stack benih '{HeldType}' sudah penuh ({HeldQuantity}/{maxSeedStack}).");
                        return;
                    }
                }
            }

            // 3. Set atau stack benih ke tangan pemain
            int newQty = IsHoldingSeed ? Mathf.Min(HeldQuantity + 1, maxSeedStack) : 1;
            ServerSetHeldItem(seedType, newQty, ItemCategory.Seed);
            ObserversPlayInventorySfx((byte)SfxType.TakeSeed, sourcePosition);
            Debug.Log($"<color=green>[PlayerInventory]</color> Pemain {OwnerId} berhasil mengambil benih {seedType} (Total: {newQty}).");
        }

        [ObserversRpc]
        private void ObserversPlayInventorySfx(byte sfxTypeByte, Vector2 worldPosition)
        {
            AudioManager.Instance?.PlayWorldSFX((SfxType)sfxTypeByte, worldPosition);
        }

        /// <summary>
        /// ServerRpc: Membuang seluruh item yang sedang dipegang pemain (Server-Authoritative).
        /// Perubahan SyncVar heldItem menyinkronkan tangan kosong, dan ObserversRpc memicu visual lempar + kedip + hancur di semua client.
        /// </summary>
        [ServerRpc]
        public void ServerRequestDiscardHeldItem(Vector2 throwDirection)
        {
            if (!IsServerStarted || !HasItem) return;

            HarvestType discardedType = HeldType;
            ItemCategory discardedCategory = HeldCategory;
            int discardedQty = HeldQuantity;

            ServerClearHeldItem();
            ObserversSpawnThrownItem(discardedType, discardedCategory, discardedQty, (Vector2)transform.position, throwDirection);
            Debug.Log($"<color=orange>[PlayerInventory]</color> Pemain {OwnerId} membuang {discardedQty}x {discardedType}.");
        }

        [ObserversRpc]
        private void ObserversSpawnThrownItem(HarvestType type, ItemCategory category, int quantity, Vector2 origin, Vector2 throwDirection)
        {
            if (_heldItemVisual == null) _heldItemVisual = GetComponent<PlayerHeldItemVisual>();

            Sprite sprite = null;
            Color tint = Color.white;
            if (_heldItemVisual != null)
            {
                _heldItemVisual.GetItemVisual(type, category, out sprite, out tint);
            }

            ThrownItemVisual.Spawn(sprite, tint, origin, throwDirection, quantity);
        }
    }
}
