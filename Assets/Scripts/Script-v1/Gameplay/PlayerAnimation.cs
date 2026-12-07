using UnityEngine;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using EdenFarm.Audio;

/// <summary>
/// Komponen murni listener/receiver animasi karakter (Single Responsibility).
/// Bertanggung jawab atas visual SpriteRenderer (FlipX) dan Animator parameters.
/// Menerima sinyal event dari PlayerController (movement/facing) dan PlayerAction/PlayerPlanter
/// tanpa membaca Input langsung secara hardcoded.
/// </summary>
public class PlayerAnimation : NetworkBehaviour
{
    [Header("Pengaturan Audio Footstep")]
    [Tooltip("Jeda waktu antar suara langkah kaki saat berjalan (detik).")]
    [SerializeField] private float footstepInterval = 0.34f;

    private Animator _animator;
    private SpriteRenderer _spriteRenderer;
    private PlayerController _controller;
    private SiloSystem.PlayerInventory _inventory;
    private float _footstepTimer;

    private static readonly int IsWalkingHash = Animator.StringToHash("isWalking");
    private static readonly int IsTanamHash = Animator.StringToHash("isTanam");
    private static readonly int IsWateringHash = Animator.StringToHash("isWatering");
    private static readonly int IsDiggingHash = Animator.StringToHash("isDigging");
    private static readonly int ThrowHash = Animator.StringToHash("throw");
    private static readonly int IsAttackingHash = Animator.StringToHash("isAttacking");

    // Sinkronisasi arah hadap kiri/kanan saat diam (Idle)
    private readonly SyncVar<bool> _isFacingLeft = new SyncVar<bool>();
    // Sinkronisasi status berjalan (Walk) antar semua pemain di jaringan
    private readonly SyncVar<bool> _isWalking = new SyncVar<bool>();

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _spriteRenderer = GetComponent<SpriteRenderer>();
        _controller = GetComponent<PlayerController>();
        _inventory = GetComponent<SiloSystem.PlayerInventory>();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        // 1. Sinkronisasi Remote Players (Non-Owner) via SyncVar
        _isFacingLeft.OnChange += (prev, next, asServer) => _spriteRenderer.flipX = next;
        _isWalking.OnChange += (prev, next, asServer) =>
        {
            if (!IsOwner && _animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetBool(IsWalkingHash, next);
            }
        };

        // Inisialisasi awal saat client join ke room yang sedang berjalan
        _spriteRenderer.flipX = _isFacingLeft.Value;
        if (!IsOwner && _animator != null && _animator.runtimeAnimatorController != null)
        {
            _animator.SetBool(IsWalkingHash, _isWalking.Value);
        }

        // 2. Berlangganan Event dari PlayerController (Owner)
        if (IsOwner && _controller != null)
        {
            _controller.OnMoveStateChanged += HandleMoveStateChanged;
            _controller.OnFacingChanged += HandleFacingChanged;
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();

        // Unsubscribe untuk mencegah memory leak
        if (_controller != null)
        {
            _controller.OnMoveStateChanged -= HandleMoveStateChanged;
            _controller.OnFacingChanged -= HandleFacingChanged;
        }
    }

    #region Event Handlers dari PlayerController

    private void HandleMoveStateChanged(bool isMoving)
    {
        if (_animator != null && _animator.runtimeAnimatorController != null)
        {
            if (!_animator.GetBool(IsWalkingHash) && isMoving)
            {
                EdenFarm.Effects.GameEffects.SpawnBurstParticles(transform.position + new Vector3(0f, -0.3f, 0f), new Color(0.85f, 0.8f, 0.65f, 0.65f), 4, 1.2f, 0.1f);
            }
            _animator.SetBool(IsWalkingHash, isMoving);
        }

        if (_isWalking.Value != isMoving)
        {
            ServerSetWalking(isMoving);
        }
    }

    private void HandleFacingChanged(bool facingLeft)
    {
        if (_spriteRenderer != null)
        {
            _spriteRenderer.flipX = facingLeft;
        }

        if (_isFacingLeft.Value != facingLeft)
        {
            ServerSetFacing(facingLeft);
        }
    }

    #endregion

    private void Update()
    {
        // Hanya untuk validasi input tanam jika ada input utility
        if (IsOwner && _controller != null && _controller.InputSource != null)
        {
            if (_controller.InputSource.IsPlantPressed)
            {
                // Jangan picu animasi tanam jika tangan sedang membawa hasil panen (bukan benih)
                if (_inventory == null || !_inventory.IsHoldingCrop)
                {
                    TriggerTanamAnimation();
                }
            }
        }

        UpdateFootstepAudio();
    }

    private void UpdateFootstepAudio()
    {
        bool isWalkingNow = IsOwner
            ? (_controller != null && _controller.IsMoving && !_controller.IsMovementLocked)
            : _isWalking.Value;

        if (!isWalkingNow)
        {
            _footstepTimer = footstepInterval * 0.7f;
            return;
        }

        _footstepTimer += Time.deltaTime;
        if (_footstepTimer >= footstepInterval)
        {
            _footstepTimer = 0f;
            AudioManager.Instance?.PlayWorldSFX(SfxType.Step, transform.position);
        }
    }

    #region Network Server RPCs

    [ServerRpc]
    private void ServerSetFacing(bool facingLeft)
    {
        _isFacingLeft.Value = facingLeft;
    }

    [ServerRpc]
    private void ServerSetWalking(bool isWalking)
    {
        _isWalking.Value = isWalking;
    }

    #endregion

    #region Trigger Aksi Animasi (Tanam, Siram, Cangkul)

    public void TriggerTanamAnimation()
    {
        PlayTanam();
        if (IsClientInitialized)
        {
            ServerPlayTanam();
        }
    }

    private void PlayTanam()
    {
        if (_animator != null && _animator.runtimeAnimatorController != null)
        {
            _animator.SetTrigger(IsTanamHash);
        }
    }

    [ServerRpc]
    private void ServerPlayTanam()
    {
        ObserversPlayTanam();
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayTanam()
    {
        PlayTanam();
    }

    /// <summary>
    /// Memutar animasi menyiram tanaman secara lokal dan menyinkronkannya ke seluruh client.
    /// </summary>
    public void TriggerWateringAnimation()
    {
        PlayWatering();
        if (IsClientInitialized)
        {
            ServerPlayWatering();
        }
    }

    private void PlayWatering()
    {
        AudioManager.Instance?.PlayWorldSFX(SfxType.Water, transform.position);
        if (_animator != null && _animator.runtimeAnimatorController != null)
        {
            _animator.SetTrigger(IsWateringHash);
        }
    }

    [ServerRpc]
    private void ServerPlayWatering()
    {
        ObserversPlayWatering();
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayWatering()
    {
        PlayWatering();
    }

    /// <summary>
    /// Memutar animasi mencangkul tanah secara lokal dan menyinkronkannya ke seluruh client.
    /// </summary>
    public void TriggerDiggingAnimation()
    {
        PlayDigging();
        if (IsClientInitialized)
        {
            ServerPlayDigging();
        }
    }

    private void PlayDigging()
    {
        AudioManager.Instance?.PlayWorldSFX(SfxType.Hoe, transform.position);
        if (_animator != null && _animator.runtimeAnimatorController != null)
        {
            _animator.SetTrigger(IsDiggingHash);
        }
    }

    [ServerRpc]
    private void ServerPlayDigging()
    {
        ObserversPlayDigging();
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayDigging()
    {
        PlayDigging();
    }

    /// <summary>

    /// Memutar animasi membuang/melempar item (Throw) secara lokal dan menyinkronkannya ke seluruh client.
    /// </summary>
    public void TriggerThrowAnimation()
    {
        PlayThrow();
        if (IsClientInitialized)
        {
            ServerPlayThrow();
        }
    }

    private void PlayThrow()
    {
        AudioManager.Instance?.PlayWorldSFX(SfxType.Interact, transform.position);
        if (_animator != null && _animator.runtimeAnimatorController != null)
        {
            _animator.ResetTrigger(ThrowHash);
            _animator.SetTrigger(ThrowHash);
        }
    }

    [ServerRpc]
    private void ServerPlayThrow()
    {
        ObserversPlayThrow();
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayThrow()
    {
        PlayThrow();
    }
    /// Memutar animasi menyerang dengan Scythe secara lokal dan menyinkronkannya ke seluruh client.
    /// </summary>
    public void TriggerAttackAnimation()
    {
        PlayAttack();
        if (IsClientInitialized)
        {
            ServerPlayAttack();
        }
    }

    private void PlayAttack()
    {
        AudioManager.Instance?.PlayWorldSFX(SfxType.Scythe, transform.position);
        if (_animator != null && _animator.runtimeAnimatorController != null && HasAnimatorParameter(IsAttackingHash))
        {
            _animator.SetTrigger(IsAttackingHash);
        }
    }

    private bool HasAnimatorParameter(int paramHash)
    {
        if (_animator == null) return false;
        AnimatorControllerParameter[] parameters = _animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].nameHash == paramHash)
            {
                return true;
            }
        }
        return false;
    }

    [ServerRpc]
    private void ServerPlayAttack()
    {
        ObserversPlayAttack();
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayAttack()
    {
        PlayAttack();

    }

    #endregion
}