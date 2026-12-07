using System;
using UnityEngine;
using EdenFarm.UI;
using SiloSystem;

namespace TruckOrder
{
    /// <summary>
    /// Menangani deteksi jangkauan pemain lokal dan input tombol 'F' untuk
    /// menyetorkan Padi ke truk pesanan yang sedang aktif di loading spot.
    /// </summary>
    public class TruckInteraction : MonoBehaviour
    {
        [Header("Jangkauan & Input")]
        [Tooltip("Jarak maksimal interaksi pemain dengan truk aktif.")]
        [SerializeField] private float interactionRadius = 2.5f;

        [Tooltip("Tombol untuk memasukkan Padi ke truk pesanan.")]
        [SerializeField] private KeyCode interactKey = KeyCode.F;

        [Header("Visual Prompt")]
        [Tooltip("Tampilkan prompt mengambang saat pemain berada dalam jangkauan.")]
        [SerializeField] private bool showPrompt = true;

        [SerializeField] private Vector3 promptOffset = new Vector3(-1.2f, 0f, 0f);

        private bool _isPlayerInRange = false;

        public event Action<bool> OnPlayerProximityChanged;

        private void OnDisable()
        {
            if (_isPlayerInRange)
            {
                SetPromptActive(false);
            }
        }

        private void Update()
        {
            // Hanya aktif saat OrderSystem memiliki pesanan aktif
            if (OrderSystem.Instance == null || !OrderSystem.Instance.HasActiveOrder)
            {
                if (_isPlayerInRange) SetPromptActive(false);
                return;
            }

            PlayerInventory localPlayer = GetLocalPlayerInventory();
            if (localPlayer == null)
            {
                if (_isPlayerInRange) SetPromptActive(false);
                return;
            }

            // Hitung jarak ke truk aktif atau posisi loading spot
            Vector3 targetCenter = OrderSystem.Instance.ActiveTruck != null
                ? OrderSystem.Instance.ActiveTruck.transform.position
                : transform.position;

            float dist = Vector2.Distance(targetCenter, localPlayer.transform.position);
            bool inRange = dist <= interactionRadius;

            if (inRange != _isPlayerInRange)
            {
                _isPlayerInRange = inRange;
                SetPromptActive(_isPlayerInRange);
                OnPlayerProximityChanged?.Invoke(_isPlayerInRange);
            }

            if (_isPlayerInRange)
            {
                UpdatePromptText(localPlayer);

                var pInput = localPlayer.GetComponent<Utility.PlayerInput>();
                if (pInput != null && !pInput.IsInputEnabled) return;

                bool interactPressed = pInput != null ? pInput.IsInteractPressed : Input.GetKeyDown(interactKey);
                if (interactPressed)
                {
                    ExecuteInsert(localPlayer);
                }
            }
        }

        private void UpdatePromptText(PlayerInventory player)
        {
            if (!showPrompt || InteractPromptUI.Instance == null) return;

            HarvestType neededType = (OrderSystem.Instance != null && OrderSystem.Instance.ActiveOrder != null)
                ? OrderSystem.Instance.ActiveOrder.ItemType
                : HarvestType.Padi;

            string msg;
            if (player != null && player.HasItem && player.HeldType == neededType && player.IsHoldingCrop)
            {
                msg = $"<color=#99FF80>[{interactKey}] Masukkan {neededType} ({player.HeldQuantity} di tangan)</color>";
            }
            else
            {
                msg = $"<color=#FFBF4D>Bawa {neededType} ke Truk</color>";
            }

            Transform target = (OrderSystem.Instance != null && OrderSystem.Instance.ActiveTruck != null)
                ? OrderSystem.Instance.ActiveTruck.transform
                : transform;

            InteractPromptUI.Instance.ShowTruckPrompt(msg, target, promptOffset);
        }

        private void ExecuteInsert(PlayerInventory player)
        {
            if (OrderSystem.Instance == null) return;

            bool success = OrderSystem.Instance.TryInsertItem(player, out int addedAmount, out string feedback);
            if (success)
            {
                Debug.Log($"<color=green>[TruckInteraction]</color> {feedback}");
                if (OrderSystem.Instance.ActiveTruck != null)
                {
                    EdenFarm.Effects.GameEffects.PunchScale(OrderSystem.Instance.ActiveTruck.transform, 0.14f, 0.22f);
                    EdenFarm.Effects.GameEffects.SpawnFloatingText(OrderSystem.Instance.ActiveTruck.transform.position, $"+{addedAmount} Setor!", new Color(0.5f, 1f, 0.5f, 1f));
                }
            }
            else
            {
                Debug.LogWarning($"<color=orange>[TruckInteraction]</color> {feedback}");
            }
        }

        private void SetPromptActive(bool active)
        {
            _isPlayerInRange = active;
            if (!showPrompt || InteractPromptUI.Instance == null) return;

            if (active)
            {
                UpdatePromptText(GetLocalPlayerInventory());
            }
            else
            {
                InteractPromptUI.Instance.HideTruckPrompt();
            }
        }

        private PlayerInventory GetLocalPlayerInventory()
        {
            var players = FindObjectsOfType<PlayerInventory>();
            for (int i = 0; i < players.Length; i++)
            {
                // Prioritaskan IsOwner jika dalam multiplayer FishNet
                if (players[i].IsOwner)
                {
                    return players[i];
                }
            }

            // Fallback untuk single-player / testing
            return players.Length > 0 ? players[0] : null;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, interactionRadius);
        }
    }
}
