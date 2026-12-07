using System;
using UnityEngine;
using FishNet.Object;
using TMPro;
using EdenFarm.UI;
using EdenFarm.Audio;

namespace SiloSystem
{
    /// <summary>
    /// Komponen untuk mendeteksi kehadiran pemain di dekat Silo menggunakan Collider2D (Trigger),
    /// serta mengikat input tombol 'O' untuk membuka/menutup interaksi Silo pada pemain lokal (IsOwner).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class SiloInteractionTrigger : MonoBehaviour
    {
        [Header("Pengaturan Input")]
        [Tooltip("Tombol untuk membuka/menutup Silo.")]
        [SerializeField] private KeyCode interactKey = KeyCode.O;

        [Header("Jangkauan & Deteksi")]
        [Tooltip("Jarak maksimal interaksi sebagai safety fallback selain collider trigger.")]
        [SerializeField] private float maxInteractionDistance = 2.5f;

        [Header("Indikator Visual (Opsional Override / Default ke InteractPromptCanvas)")]
        [Tooltip("Opsional: override objek prompt manual jika tidak memakai InteractPromptCanvas.")]
        [SerializeField] private GameObject interactionPromptObj;
        [SerializeField] private TextMeshPro promptText;
        [SerializeField] private Vector3 promptOffset = new Vector3(0f, 1.8f, 0f);

        [Header("Referensi Storage")]
        [SerializeField] private SiloStorage siloStorage;

        private bool _isLocalPlayerInRange = false;
        private Transform _localPlayerTransform;
        private bool _isOpen = false;

        public bool IsOpen => _isOpen;
        public bool IsLocalPlayerInRange => _isLocalPlayerInRange;

        public event Action OnSiloOpened;
        public event Action OnSiloClosed;
        public event Action<bool> OnPlayerInRangeChanged;

        private void Awake()
        {
            if (siloStorage == null)
            {
                siloStorage = GetComponent<SiloStorage>();
            }

            SetupInteractionPrompt();
        }

        private void OnDisable()
        {
            if (_isLocalPlayerInRange)
            {
                _isLocalPlayerInRange = false;
                _localPlayerTransform = null;
                if (interactionPromptObj != null) interactionPromptObj.SetActive(false);
                InteractPromptUI.Instance?.HideSiloPrompt();
            }
        }

        private void SetupInteractionPrompt()
        {
            if (interactionPromptObj == null) return;

            if (promptText == null)
            {
                promptText = interactionPromptObj.GetComponentInChildren<TextMeshPro>();
            }
            interactionPromptObj.SetActive(false);
        }

        private void Update()
        {
            // 1. Jika transform pemain lokal belum terikat (misal collider belum trigger), cari pemain lokal
            if (_localPlayerTransform == null)
            {
                TryFindLocalPlayer();
            }

            // 2. Evaluasi jarak pemain lokal ke Silo
            if (_localPlayerTransform != null)
            {
                float dist = Vector2.Distance(transform.position, _localPlayerTransform.position);
                if (dist <= maxInteractionDistance && !_isLocalPlayerInRange)
                {
                    SetPlayerInRange(true, _localPlayerTransform);
                }
                else if (dist > maxInteractionDistance && _isLocalPlayerInRange)
                {
                    SetPlayerInRange(false, null);
                }
            }

            // 3. Input 'O' hanya dideteksi jika pemain lokal berada di jangkauan Silo
            if (_isLocalPlayerInRange)
            {
                if (Input.GetKeyDown(interactKey))
                {
                    ToggleSilo();
                }
            }
        }

        private void TryFindLocalPlayer()
        {
            // Cari player yang dimiliki oleh client lokal (IsOwner)
            var players = FindObjectsOfType<PlayerMovement>();
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i].IsOwner)
                {
                    _localPlayerTransform = players[i].transform;
                    break;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // Periksa apakah objek yang memasuki area adalah Player lokal (IsOwner)
            NetworkObject netObj = other.GetComponentInParent<NetworkObject>();
            if (netObj != null && netObj.IsOwner)
            {
                SetPlayerInRange(true, netObj.transform);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            NetworkObject netObj = other.GetComponentInParent<NetworkObject>();
            if (netObj != null && netObj.IsOwner)
            {
                SetPlayerInRange(false, null);
            }
        }

        private void SetPlayerInRange(bool inRange, Transform playerTransform)
        {
            if (_isLocalPlayerInRange == inRange) return;

            _isLocalPlayerInRange = inRange;
            _localPlayerTransform = inRange ? playerTransform : null;

            if (interactionPromptObj != null)
            {
                interactionPromptObj.SetActive(inRange);
                UpdatePromptText();
            }
            else if (InteractPromptUI.Instance != null)
            {
                if (inRange)
                {
                    InteractPromptUI.Instance.ShowSiloPrompt(GetPromptLabel(), transform, promptOffset);
                }
                else
                {
                    InteractPromptUI.Instance.HideSiloPrompt();
                }
            }

            // Jika pemain menjauh saat Silo terbuka, otomatis tutup Silo
            if (!inRange && _isOpen)
            {
                CloseSilo();
            }

            OnPlayerInRangeChanged?.Invoke(inRange);
            Debug.Log($"[SiloInteraction] Pemain lokal {(inRange ? "memasuki" : "meninggalkan")} area Silo.");
        }

        public void ToggleSilo()
        {
            if (_isOpen)
            {
                CloseSilo();
            }
            else
            {
                OpenSilo();
            }
        }

        public void OpenSilo()
        {
            _isOpen = true;
            UpdatePromptText();
            OnSiloOpened?.Invoke();

            AudioManager.Instance?.PlayOpenSilo(transform.position);
            if (siloStorage != null && siloStorage.IsClientInitialized)
            {
                NetworkObject localPlayerNob = _localPlayerTransform != null ? _localPlayerTransform.GetComponent<NetworkObject>() : null;
                siloStorage.ServerBroadcastSiloSfx((byte)SfxType.OpenSilo, (Vector2)transform.position, localPlayerNob);
            }

            // Panggil UI Silo secara eksplisit dan fail-safe
            UI.SiloUI ui = UI.SiloUI.Instance;
            if (ui == null)
            {
                ui = FindObjectOfType<UI.SiloUI>(true);
            }
            if (ui == null)
            {
                ui = UI.SiloUI.CreateRuntimeCanvasUI();
            }

            if (ui != null)
            {
                ui.OpenUI(siloStorage, this);
            }
            else
            {
                Debug.LogError("[SiloInteraction] SiloUI tidak dapat ditemukan atau dibuat!");
            }

            int totalStok = siloStorage != null ? siloStorage.GetTotalItemCount() : 0;
            Debug.Log($"<color=yellow>[Silo]</color> Silo Terbuka! Total hasil panen tersimpan: {totalStok} unit. Tekan '{interactKey}' untuk menutup.");
        }

        public void CloseSilo()
        {
            _isOpen = false;
            UpdatePromptText();
            OnSiloClosed?.Invoke();

            if (UI.SiloUI.Instance != null && UI.SiloUI.Instance.IsOpen)
            {
                UI.SiloUI.Instance.CloseUI();
            }

            Debug.Log($"<color=yellow>[Silo]</color> Silo Ditutup.");
        }

        private string GetPromptLabel()
        {
            return _isOpen ? $"[{interactKey}] Tutup Silo" : $"[{interactKey}] Buka Silo";
        }

        private void UpdatePromptText()
        {
            string label = GetPromptLabel();
            if (promptText != null)
            {
                promptText.text = label;
            }
            else if (_isLocalPlayerInRange && InteractPromptUI.Instance != null)
            {
                InteractPromptUI.Instance.ShowSiloPrompt(label, transform, promptOffset);
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Visualisasi jangkauan trigger interaksi di Scene Editor
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, maxInteractionDistance);
        }
    }
}
