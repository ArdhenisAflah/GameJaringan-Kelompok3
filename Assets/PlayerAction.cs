using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FishNet.Object;
using EnemySystem;
using EdenFarm.Audio;

public class PlayerAction : NetworkBehaviour
{
    public enum TipeAlat { TanganKosong, Cangkul, AlatSiram, Scythe }
    
    [Header("Status Tangan")]
    public TipeAlat alatDiTangan = TipeAlat.TanganKosong;

    [Header("Jangkauan Aksi")]
    [Tooltip("Jarak petak di depan pemain yang ditargetkan.")]
    [SerializeField] private float reachDistance = 0.6f;

    [Header("Visual Grid Highlight")]
    [Tooltip("Menampilkan kotak highlight target di Game View.")]
    [SerializeField] private bool showGridHighlight = true;
    [Tooltip("Sorting layer untuk visualisasi kotak grid (harus di atas layer Tanah dan Tanaman).")]
    [SerializeField] private string gridSortingLayerName = "Tanaman";
    [Tooltip("Order in layer untuk visualisasi kotak grid (misal: 50 agar selalu di atas tanaman yang ber-order 5).")]
    [SerializeField] private int gridSortingOrder = 50;
    [SerializeField] private Color highlightColorCangkul = new Color(1f, 0.85f, 0.2f, 0.85f);
    [SerializeField] private Color highlightColorSiram = new Color(0.2f, 0.75f, 1f, 0.85f);
    [SerializeField] private Color highlightColorScythe = new Color(1f, 0.35f, 0.35f, 0.85f);
    [SerializeField] private Color highlightColorDefault = new Color(1f, 1f, 1f, 0.5f);

    [Header("Animasi & Durasi Aksi")]
    [Tooltip("Durasi animasi menyiram tanaman sebelum pemain dapat bergerak kembali (detik).")]
    [SerializeField] private float wateringDuration = 0.52f;
    [Tooltip("Durasi animasi mencangkul tanah sebelum pemain dapat bergerak kembali (detik).")]
    [SerializeField] private float diggingDuration = 0.35f;
    [Tooltip("Durasi animasi menyerang dengan Scythe sebelum pemain dapat bergerak kembali (detik).")]
    [SerializeField] private float attackDuration = 0.35f;

    [Header("Aksi Menyerang (Scythe)")]
    [Tooltip("Jumlah damage yang diberikan saat menyerang menggunakan Scythe.")]
    [SerializeField] private int attackDamage = 1;
    [Tooltip("Radius area serang di sekitar titik target depan pemain.")]
    [SerializeField] private float attackRadius = 0.75f;
    [Tooltip("Jeda minimal antar serangan Scythe setelah aksi selesai (detik).")]
    [SerializeField] private float attackCooldown = 0.15f;

    private PlayerMovement _playerMovement;
    private PlayerAnimation _playerAnimation;
    private SiloSystem.PlayerInventory _playerInventory;
    private Utility.PlayerInput _playerInput;
    private GameObject _gridHighlightObj;
    private LineRenderer _gridLineRenderer;
    private bool _isActionLocked;
    private float _nextAttackTime;
    private TipeAlat _serverActiveTool = TipeAlat.TanganKosong;
    private TipeAlat _lastSyncedTool = TipeAlat.TanganKosong;
    private Coroutine _wateringCoroutine;
    private Coroutine _diggingCoroutine;
    private Coroutine _attackCoroutine;

    private void Awake()
    {
        _playerMovement = GetComponent<PlayerMovement>();
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerInventory = GetComponent<SiloSystem.PlayerInventory>();
        _playerInput = GetComponent<Utility.PlayerInput>() ?? GetComponentInParent<Utility.PlayerInput>();
    }

    private void OnDisable()
    {
        if (_wateringCoroutine != null)
        {
            StopCoroutine(_wateringCoroutine);
            _wateringCoroutine = null;
        }

        if (_diggingCoroutine != null)
        {
            StopCoroutine(_diggingCoroutine);
            _diggingCoroutine = null;
        }

        if (_attackCoroutine != null)
        {
            StopCoroutine(_attackCoroutine);
            _attackCoroutine = null;
        }

        if (_isActionLocked)
        {
            _isActionLocked = false;
            if (_playerMovement != null)
            {
                _playerMovement.SetMovementLocked(false);
            }
        }
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        // Hanya buat in-game highlight pada client pemilik karakter
        if (IsOwner)
        {
            _lastSyncedTool = alatDiTangan;
            ServerSetActiveTool(alatDiTangan);

            if (showGridHighlight)
            {
                SetupGridHighlighter();
            }
        }
    }

    private void OnDestroy()
    {
        if (_gridHighlightObj != null)
        {
            Destroy(_gridHighlightObj);
        }
    }

    private void SetupGridHighlighter()
    {
        if (_gridHighlightObj != null) return;

        _gridHighlightObj = new GameObject("GridTargetHighlighter");
        _gridLineRenderer = _gridHighlightObj.AddComponent<LineRenderer>();
        _gridLineRenderer.useWorldSpace = true;
        _gridLineRenderer.loop = true;
        _gridLineRenderer.positionCount = 4;
        _gridLineRenderer.startWidth = 0.04f;
        _gridLineRenderer.endWidth = 0.04f;

        // Gunakan default sprite material agar tidak pink/missing
        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
        {
            _gridLineRenderer.material = new Material(spriteShader);
        }

        // Atur sorting layer dan order agar selalu berada di atas tanah dan tanaman
        if (!string.IsNullOrEmpty(gridSortingLayerName))
        {
            _gridLineRenderer.sortingLayerName = gridSortingLayerName;
        }
        _gridLineRenderer.sortingOrder = gridSortingOrder;

        _gridLineRenderer.startColor = highlightColorDefault;
        _gridLineRenderer.endColor = highlightColorDefault;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        if (_gridLineRenderer != null)
        {
            if (!string.IsNullOrEmpty(gridSortingLayerName))
            {
                _gridLineRenderer.sortingLayerName = gridSortingLayerName;
            }
            _gridLineRenderer.sortingOrder = gridSortingOrder;
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        // Update target posisi & in-game grid highlight
        Vector3 targetPos = GetTargetWorldPosition();
        Vector3 cellCenter = GetTargetCellCenter(targetPos);
        UpdateGridHighlighter(cellCenter);

        // Jika input dikunci secara terpusat (misal membuka UI Silo atau pause), abaikan seluruh aksi
        if (_playerInput != null && !_playerInput.IsInputEnabled) return;

        // Jika pemain sedang dalam proses aksi (misal sedang menyiram), abaikan input baru
        if (_isActionLocked) return;

        // ==========================================
        // ATURAN BATCH 3 & SEED SYSTEM: LOCK AKSI SAAT MEMBAWA BARANG
        // ==========================================
        bool isCarryingItem = _playerInventory != null && _playerInventory.HasItem;
        if (isCarryingItem)
        {
            // Pastikan alat tidak aktif saat membawa barang
            alatDiTangan = TipeAlat.TanganKosong;
            SyncActiveToolIfChanged();

            // Jika pemain mencoba menggunakan alat, berikan peringatan dan batalkan aksi
            bool attemptToolAction = _playerInput != null
                ? (_playerInput.IsActionPressed || _playerInput.IsBypassDigPressed || _playerInput.IsBypassWaterPressed || _playerInput.IsBypassGrassPressed ||
                   _playerInput.IsToolEmptyPressed || _playerInput.IsToolHoePressed || _playerInput.IsToolWaterPressed || _playerInput.IsToolScythePressed)
                : (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Backslash) || Input.GetKeyDown(KeyCode.RightBracket) || Input.GetKeyDown(KeyCode.LeftBracket) ||
                   Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Alpha4));

            if (attemptToolAction)
            {
                string itemTag = _playerInventory.IsHoldingSeed ? $"{_playerInventory.HeldType} [Benih]" : $"{_playerInventory.HeldType}";
                string actionHint = _playerInventory.IsHoldingSeed ? "Tanam dengan [E] pada lahan garapan terlebih dahulu." : "Setor ke Silo terlebih dahulu.";
                Debug.Log($"<color=orange>[PlayerAction]</color> Tangan sedang membawa '{itemTag}'! Tidak dapat mencangkul, menyiram, menyerang, atau mengganti alat. {actionHint}");
            }
            return;
        }

        // ==========================================
        // 1. BYPASS SHORTCUT (Testing Cepat)
        // ==========================================
        // Tekan '\' (Backslash) untuk MENCANGKUL paksa petak target
        bool bypassDig = _playerInput != null ? _playerInput.IsBypassDigPressed : Input.GetKeyDown(KeyCode.Backslash);
        if (bypassDig)
        {
            if (LahanManagerTilemap.Instance != null)
            {
                Debug.Log($"[Bypass] Mencangkul tanah di {cellCenter}!");
                ExecuteDiggingAction(targetPos);
            }
        }

        // Tekan ']' (Right Bracket) untuk MENYIRAM paksa petak target
        bool bypassWater = _playerInput != null ? _playerInput.IsBypassWaterPressed : Input.GetKeyDown(KeyCode.RightBracket);
        if (bypassWater)
        {
            if (LahanManagerTilemap.Instance != null)
            {
                Debug.Log($"[Bypass] Menyiram tanah di {cellCenter}!");
                ExecuteWateringAction(targetPos);
            }
        }

        // Tekan '[' (Left Bracket) untuk MENGEMBALIKAN petak tanah ke Rumput secara dinamis
        bool bypassGrass = _playerInput != null ? _playerInput.IsBypassGrassPressed : Input.GetKeyDown(KeyCode.LeftBracket);
        if (bypassGrass)
        {
            if (LahanManagerTilemap.Instance != null)
            {
                ExecuteRestoreGrassAction(targetPos);
            }
        }

        // ==========================================
        // 2. GANTI ALAT CEPAT (Angka 1, 2, 3, 4)
        // ==========================================
        bool toolEmpty = _playerInput != null ? _playerInput.IsToolEmptyPressed : Input.GetKeyDown(KeyCode.Alpha1);
        bool toolHoe = _playerInput != null ? _playerInput.IsToolHoePressed : Input.GetKeyDown(KeyCode.Alpha2);
        bool toolWater = _playerInput != null ? _playerInput.IsToolWaterPressed : Input.GetKeyDown(KeyCode.Alpha3);
        bool toolScythe = _playerInput != null ? _playerInput.IsToolScythePressed : Input.GetKeyDown(KeyCode.Alpha4);

        if (toolEmpty)
        {
            alatDiTangan = TipeAlat.TanganKosong;
            Debug.Log("[PlayerAction] Alat aktif: Tangan Kosong");
        }
        else if (toolHoe)
        {
            bool wasAlreadyCangkul = (alatDiTangan == TipeAlat.Cangkul);
            alatDiTangan = TipeAlat.Cangkul;
            Debug.Log("[PlayerAction] Alat aktif: Cangkul");
            if (wasAlreadyCangkul)
            {
                ExecuteDiggingAction(targetPos);
            }
        }
        else if (toolWater)
        {
            alatDiTangan = TipeAlat.AlatSiram;
            Debug.Log("[PlayerAction] Alat aktif: Alat Siram");
        }
        else if (toolScythe)
        {
            alatDiTangan = TipeAlat.Scythe;
            Debug.Log("[PlayerAction] Alat aktif: Scythe");
        }

        SyncActiveToolIfChanged();

        // ==========================================
        // 3. GUNAKAN ALAT (Tombol Space)
        // ==========================================
        bool actionPressed = _playerInput != null ? _playerInput.IsActionPressed : Input.GetKeyDown(KeyCode.Space);
        if (actionPressed)
        {
            switch (alatDiTangan)
            {
                case TipeAlat.Cangkul:
                    if (LahanManagerTilemap.Instance == null)
                    {
                        Debug.LogWarning("[PlayerAction] LahanManagerTilemap belum ditemukan di scene!");
                        return;
                    }
                    ExecuteDiggingAction(targetPos);
                    break;
                case TipeAlat.AlatSiram:
                    if (LahanManagerTilemap.Instance == null)
                    {
                        Debug.LogWarning("[PlayerAction] LahanManagerTilemap belum ditemukan di scene!");
                        return;
                    }
                    ExecuteWateringAction(targetPos);
                    break;
                case TipeAlat.Scythe:
                    ExecuteAttackAction(targetPos);
                    break;
                case TipeAlat.TanganKosong:
                    // Coba memanen tanaman jika ada tanaman matang di petak depan pemain
                    if (TryHarvestPlantAt(targetPos))
                    {
                        break;
                    }
                    Debug.Log("[PlayerAction] Tangan kosong! Tekan '2' untuk Cangkul, '3' untuk Alat Siram, '4' untuk Scythe, atau dekati tanaman matang untuk memanen.");
                    break;
            }
        }
    }

    /// <summary>
    /// Memeriksa apakah petak target dapat dicangkul (berada di rumput, bukan pohon, belum dicangkul, dan tidak ada tanaman).
    /// </summary>
    public bool CanDigAt(Vector3 targetPos)
    {
        if (LahanManagerTilemap.Instance == null) return false;

        if (LahanManagerTilemap.Instance.HasTileTree(targetPos))
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat mencangkul: Terdapat pohon di petak target.");
            return false;
        }

        if (LahanManagerTilemap.Instance.tilemapGrass != null && !LahanManagerTilemap.Instance.HasTileRumput(targetPos))
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat mencangkul: Petak tanah bukan area rumput.");
            return false;
        }

        // Validasi: Petak tanah belum dicangkul (belum berupa TileKering)
        if (LahanManagerTilemap.Instance.HasTileKering(targetPos))
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat mencangkul: Petak tanah sudah dicangkul (sudah berupa TileKering).");
            return false;
        }

        // Validasi: Petak tanah tidak terdapat tanaman
        if (LahanManagerTilemap.Instance.IsPetakDitanam(targetPos))
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat mencangkul: Petak tanah terdapat tanaman.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Memeriksa apakah petak target dapat dikembalikan ke rumput (harus berupa tanah dan tidak ada tanaman).
    /// </summary>
    public bool CanRestoreGrassAt(Vector3 targetPos)
    {
        if (LahanManagerTilemap.Instance == null) return false;
        return LahanManagerTilemap.Instance.CanRestoreRumputAt(targetPos);
    }

    /// <summary>
    /// Mengembalikan petak tanah kosong (tanpa tanaman) kembali menjadi rumput secara dinamis.
    /// </summary>
    private void ExecuteRestoreGrassAction(Vector3 targetPos)
    {
        if (_isActionLocked) return;

        if (!CanRestoreGrassAt(targetPos))
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat mengembalikan ke rumput: Petak bukan tanah garapan atau masih terdapat tanaman.");
            return;
        }

        LahanManagerTilemap.Instance.MintaKembalikanRumput(targetPos);
    }

    /// <summary>
    /// Menjalankan aksi mencangkul tanah disertai animasi digging_animation dan penguncian pergerakan karakter.
    /// </summary>
    private void ExecuteDiggingAction(Vector3 targetPos)
    {
        if (_isActionLocked) return;

        // Validasi: Hanya picu animasi dan aksi jika tanah belum dicangkul
        if (!CanDigAt(targetPos)) return;

        if (_diggingCoroutine != null)
        {
            StopCoroutine(_diggingCoroutine);
        }
        _diggingCoroutine = StartCoroutine(DiggingRoutine(targetPos));
    }

    private IEnumerator DiggingRoutine(Vector3 targetPos)
    {
        _isActionLocked = true;

        // Kunci input dan pergerakan fisik karakter agar tidak bergeser saat mencangkul
        if (_playerMovement != null)
        {
            _playerMovement.SetMovementLocked(true);
        }

        // Picu animasi mencangkul (digging_animation) ke Animator lokal dan jaringan
        if (_playerAnimation != null)
        {
            _playerAnimation.TriggerDiggingAnimation();
        }
        else
        {
            BroadcastActionSfx(SfxType.Hoe, transform.position);
        }

        // Efek camera shake & percikan tanah saat mencangkul
        EdenFarm.Effects.GameEffects.PlayDigCameraShake();
        EdenFarm.Effects.GameEffects.SpawnBurstParticles(targetPos, new Color(0.55f, 0.35f, 0.18f, 1f), 10, 2.8f, 0.16f);

        // Minta sistem tilemap lahan untuk mencangkul petak tanah
        if (LahanManagerTilemap.Instance != null)
        {
            LahanManagerTilemap.Instance.MintaCangkul(targetPos);
        }

        // Tunggu durasi animasi mencangkul selesai
        yield return new WaitForSeconds(diggingDuration);

        // Buka kembali kunci pergerakan karakter
        if (_playerMovement != null)
        {
            _playerMovement.SetMovementLocked(false);
        }

        _isActionLocked = false;
        _diggingCoroutine = null;
    }

    /// <summary>
    /// Memeriksa apakah petak target dapat disiram (harus memiliki TileKering dan belum disiram).
    /// </summary>
    public bool CanWaterAt(Vector3 targetPos)
    {
        if (LahanManagerTilemap.Instance == null) return false;

        // Validasi: Petak tanah harus sudah dicangkul / memiliki TileKering
        if (!LahanManagerTilemap.Instance.HasTileKering(targetPos))
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat menyiram: Petak tanah belum memiliki TileKering (belum dicangkul). Cangkul tanah terlebih dahulu.");
            return false;
        }

        // Validasi: Petak tanah belum disiram (belum basah)
        if (LahanManagerTilemap.Instance.IsPetakDisiram(targetPos))
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat menyiram: Petak tanah sudah basah (sudah disiram).");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Menjalankan aksi menyiram tanaman disertai animasi watering_plant dan penguncian pergerakan karakter.
    /// </summary>
    private void ExecuteWateringAction(Vector3 targetPos)
    {
        if (_isActionLocked) return;

        // Validasi: Hanya picu animasi dan aksi jika tanah sudah berupa TileKering
        if (!CanWaterAt(targetPos)) return;

        if (_wateringCoroutine != null)
        {
            StopCoroutine(_wateringCoroutine);
        }
        _wateringCoroutine = StartCoroutine(WateringRoutine(targetPos));
    }

    private IEnumerator WateringRoutine(Vector3 targetPos)
    {
        _isActionLocked = true;

        // Kunci input dan pergerakan fisik karakter agar tidak meluncur saat menyiram
        if (_playerMovement != null)
        {
            _playerMovement.SetMovementLocked(true);
        }

        // Picu animasi menyiram (watering_plant) ke Animator lokal dan jaringan
        if (_playerAnimation != null)
        {
            _playerAnimation.TriggerWateringAnimation();
        }
        else
        {
            BroadcastActionSfx(SfxType.Water, transform.position);
        }

        // Minta sistem tilemap lahan untuk membasahi petak
        if (LahanManagerTilemap.Instance != null)
        {
            LahanManagerTilemap.Instance.MintaSiram(targetPos);
        }

        // Tunggu durasi animasi menyiram selesai
        yield return new WaitForSeconds(wateringDuration);

        // Buka kembali kunci pergerakan karakter
        if (_playerMovement != null)
        {
            _playerMovement.SetMovementLocked(false);
        }

        _isActionLocked = false;
        _wateringCoroutine = null;
    }

    private void SyncActiveToolIfChanged()
    {
        if (IsClientInitialized && alatDiTangan != _lastSyncedTool)
        {
            _lastSyncedTool = alatDiTangan;
            ServerSetActiveTool(alatDiTangan);
        }
    }

    [ServerRpc]
    private void ServerSetActiveTool(TipeAlat activeTool)
    {
        _serverActiveTool = activeTool;
    }

    /// <summary>
    /// Validasi apakah aksi menyerang dapat dieksekusi (hanya valid ketika alat aktif adalah Scythe dan tangan tidak membawa barang).
    /// </summary>
    public bool CanAttack()
    {
        if (alatDiTangan != TipeAlat.Scythe)
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat menyerang: Aksi menyerang hanya dapat dieksekusi ketika alat aktif adalah Scythe.");
            return false;
        }

        if (_playerInventory != null && _playerInventory.HasItem)
        {
            Debug.Log("<color=orange>[PlayerAction]</color> Tidak dapat menyerang: Tangan sedang membawa barang.");
            return false;
        }

        if (Time.time < _nextAttackTime)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Menjalankan aksi menyerang (attack) menggunakan Scythe terhadap target IDamageable di depan pemain.
    /// </summary>
    public void ExecuteAttackAction(Vector3 targetPos)
    {
        if (_isActionLocked) return;

        // Validasi: Aksi menyerang hanya bisa dieksekusi ketika alat yang sedang aktif adalah Scythe
        if (!CanAttack()) return;

        if (_attackCoroutine != null)
        {
            StopCoroutine(_attackCoroutine);
        }
        _attackCoroutine = StartCoroutine(AttackRoutine(targetPos));
    }

    private IEnumerator AttackRoutine(Vector3 targetPos)
    {
        _isActionLocked = true;

        // Kunci pergerakan sesaat selama ayunan Scythe berlangsung
        if (_playerMovement != null)
        {
            _playerMovement.SetMovementLocked(true);
        }

        // Picu animasi menyerang ke Animator lokal dan jaringan
        if (_playerAnimation != null)
        {
            _playerAnimation.TriggerAttackAnimation();
        }
        else
        {
            BroadcastActionSfx(SfxType.Scythe, transform.position);
        }

        // Deteksi target yang dapat diserang pada area ayunan Scythe
        PerformAttackHitDetection(targetPos);

        yield return new WaitForSeconds(attackDuration);

        if (_playerMovement != null)
        {
            _playerMovement.SetMovementLocked(false);
        }

        _nextAttackTime = Time.time + attackCooldown;
        _isActionLocked = false;
        _attackCoroutine = null;
    }

    private void PerformAttackHitDetection(Vector3 targetPos)
    {
        if (alatDiTangan != TipeAlat.Scythe) return;

        Collider2D[] hits = Physics2D.OverlapCircleAll(targetPos, attackRadius);
        HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
        int hitCount = 0;

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;

            IDamageable damageable = hits[i].GetComponent<IDamageable>() ?? hits[i].GetComponentInParent<IDamageable>();
            if (damageable == null || damageable.IsDead) continue;

            Component targetComponent = damageable as Component;
            if (targetComponent != null && targetComponent.gameObject == gameObject) continue;
            if (!damagedTargets.Add(damageable)) continue;

            hitCount++;
            NetworkObject targetNob = targetComponent != null ? targetComponent.GetComponentInParent<NetworkObject>() : null;

            if (IsClientInitialized && targetNob != null)
            {
                ServerRequestAttack(targetNob);
            }
            else if (IsServerStarted || !IsClientStarted)
            {
                damageable.TakeDamage(attackDamage, GetComponent<NetworkObject>());
                EdenFarm.Effects.GameEffects.PlayCameraShake(0.25f);
            }
        }

        if (hitCount > 0)
        {
            Debug.Log($"<color=red>[PlayerAction]</color> Serangan Scythe mengenai {hitCount} target!");
        }
        else
        {
            Debug.Log("[PlayerAction] Mengayunkan Scythe, tidak ada target di jangkauan.");
        }
    }

    [ServerRpc]
    private void ServerRequestAttack(NetworkObject targetNob)
    {
        TipeAlat activeTool = IsOwner ? alatDiTangan : _serverActiveTool;
        if (activeTool != TipeAlat.Scythe)
        {
            Debug.LogWarning("[PlayerAction] Permintaan serang ditolak server: Alat aktif bukan Scythe.");
            return;
        }

        if (_playerInventory != null && _playerInventory.HasItem)
        {
            Debug.LogWarning("[PlayerAction] Permintaan serang ditolak server: Pemain sedang membawa barang.");
            return;
        }

        if (targetNob == null) return;

        IDamageable damageable = targetNob.GetComponent<IDamageable>() ?? targetNob.GetComponentInChildren<IDamageable>();
        if (damageable != null && !damageable.IsDead)
        {
            float dist = Vector2.Distance(transform.position, targetNob.transform.position);
            if (dist <= reachDistance + attackRadius + 1.2f)
            {
                damageable.TakeDamage(attackDamage, GetComponent<NetworkObject>());
                EdenFarm.Effects.GameEffects.PlayCameraShake(0.25f);
            }
            else
            {
                Debug.LogWarning($"[PlayerAction] Permintaan serang ditolak: Jarak terlalu jauh ({dist:F2} unit).");
            }
        }
    }

    private bool TryHarvestPlantAt(Vector3 targetPos)
    {
        // 1. Cek via Physics2D Overlap di area petak depan
        Collider2D[] hits = Physics2D.OverlapCircleAll(targetPos, 0.45f);
        for (int i = 0; i < hits.Length; i++)
        {
            Farming.Plant plant = hits[i].GetComponentInParent<Farming.Plant>();
            if (plant != null && plant.IsMature)
            {
                Debug.Log($"[PlayerAction] Memanen tanaman matang '{plant.PlantName}'...");
                ServerRequestHarvest(plant.GetComponent<NetworkObject>());
                return true;
            }
        }

        // 2. Fallback cek via LahanManagerTilemap jika collider tanaman belum aktif
        if (LahanManagerTilemap.Instance != null)
        {
            GameObject plantObj = LahanManagerTilemap.Instance.GetTanaman(targetPos);
            if (plantObj != null)
            {
                Farming.Plant plant = plantObj.GetComponent<Farming.Plant>();
                if (plant != null && plant.IsMature)
                {
                    Debug.Log($"[PlayerAction] Memanen tanaman matang '{plant.PlantName}' via LahanManager...");
                    ServerRequestHarvest(plant.GetComponent<NetworkObject>());
                    return true;
                }
            }
        }

        return false;
    }

    [ServerRpc]
    private void ServerRequestHarvest(NetworkObject plantNob)
    {
        if (plantNob == null) return;
        Farming.Plant plant = plantNob.GetComponent<Farming.Plant>();
        if (plant != null && plant.IsMature)
        {
            float dist = Vector2.Distance(transform.position, plant.transform.position);
            if (dist <= reachDistance + 1.2f)
            {
                plant.ServerHarvest(GetComponent<NetworkObject>());
                ObserversPlayActionSfx((byte)SfxType.Interact, (Vector2)plant.transform.position);
            }
            else
            {
                Debug.LogWarning($"[PlayerAction] Permintaan panen ditolak: Jarak terlalu jauh ({dist:F2} unit).");
            }
        }
    }

    private void BroadcastActionSfx(SfxType sfxType, Vector3 worldPos)
    {
        AudioManager.Instance?.PlayWorldSFX(sfxType, worldPos);
        if (IsClientInitialized)
        {
            ServerBroadcastActionSfx((byte)sfxType, (Vector2)worldPos);
        }
    }

    [ServerRpc]
    private void ServerBroadcastActionSfx(byte sfxTypeByte, Vector2 worldPosition)
    {
        ObserversPlayActionSfxExcludeOwner(sfxTypeByte, worldPosition);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayActionSfxExcludeOwner(byte sfxTypeByte, Vector2 worldPosition)
    {
        AudioManager.Instance?.PlayWorldSFX((SfxType)sfxTypeByte, worldPosition);
    }

    [ObserversRpc]
    private void ObserversPlayActionSfx(byte sfxTypeByte, Vector2 worldPosition)
    {
        AudioManager.Instance?.PlayWorldSFX((SfxType)sfxTypeByte, worldPosition);
    }

    public Vector3 GetTargetWorldPosition()
    {
        Vector2 facing = (_playerMovement != null) ? _playerMovement.FacingDirection : Vector2.down;
        if (facing == Vector2.zero) facing = Vector2.down;
        return transform.position + (Vector3)(facing.normalized * reachDistance);
    }

    public Vector3 GetTargetCellCenter(Vector3 targetPos)
    {
        if (LahanManagerTilemap.Instance != null)
        {
            Vector3Int cellPos = LahanManagerTilemap.Instance.WorldToCell(targetPos);
            return LahanManagerTilemap.Instance.GetCellCenterWorld(cellPos);
        }

        // Fallback jika manager belum ada
        float snapX = Mathf.Floor(targetPos.x) + 0.5f;
        float snapY = Mathf.Floor(targetPos.y) + 0.5f;
        return new Vector3(snapX, snapY, 0f);
    }

    private Color GetToolHighlightColor()
    {
        switch (alatDiTangan)
        {
            case TipeAlat.Cangkul:
                return highlightColorCangkul;
            case TipeAlat.AlatSiram:
                return highlightColorSiram;
            case TipeAlat.Scythe:
                return highlightColorScythe;
            default:
                return highlightColorDefault;
        }
    }

    private void UpdateGridHighlighter(Vector3 center)
    {
        if (_gridLineRenderer == null || !_gridLineRenderer.enabled) return;

        // Pilih warna berdasarkan alat yang dipegang
        Color activeColor = GetToolHighlightColor();

        _gridLineRenderer.startColor = activeColor;
        _gridLineRenderer.endColor = activeColor;

        // Gambar 4 sudut kotak grid (ukuran 1x1 cell) dengan sedikit Z-offset ke depan kamera
        float halfSize = 0.48f;
        float z = -0.05f;
        _gridLineRenderer.SetPosition(0, new Vector3(center.x - halfSize, center.y - halfSize, z));
        _gridLineRenderer.SetPosition(1, new Vector3(center.x + halfSize, center.y - halfSize, z));
        _gridLineRenderer.SetPosition(2, new Vector3(center.x + halfSize, center.y + halfSize, z));
        _gridLineRenderer.SetPosition(3, new Vector3(center.x - halfSize, center.y + halfSize, z));
    }

    private void OnDrawGizmos()
    {
        // Visualisasi kotak grid yang ditargetkan di Scene View editor
        Vector3 targetPos = GetTargetWorldPosition();
        Vector3 cellCenter = GetTargetCellCenter(targetPos);

        Color gizmoColor = GetToolHighlightColor();

        Gizmos.color = gizmoColor;
        Gizmos.DrawWireCube(cellCenter, new Vector3(0.96f, 0.96f, 0f));
        Gizmos.DrawLine(transform.position, cellCenter);

        if (alatDiTangan == TipeAlat.Scythe)
        {
            Gizmos.DrawWireSphere(targetPos, attackRadius);
        }
    }
}