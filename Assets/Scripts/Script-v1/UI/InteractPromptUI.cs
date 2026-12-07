using TMPro;
using UnityEngine;

namespace EdenFarm.UI
{
    /// <summary>
    /// Controller UI untuk prompt interaksi world-object (Truck Order, Silo, Seed Source) di Canvas hierarchy.
    /// Dipasang pada root InteractPromptCanvas yang selalu aktif; hanya child panel masing-masing yang di-toggle.
    /// </summary>
    public class InteractPromptUI : MonoBehaviour
    {
        public static InteractPromptUI Instance { get; private set; }

        [Header("Behavior")]
        [Tooltip("Jika true, posisi prompt mengikuti posisi target di world space. Jika false, diam di posisi RectTransform Editor.")]
        [SerializeField] private bool followWorldTarget = true;

        [Header("Truck Order Prompt")]
        [SerializeField] private GameObject truckPromptPanel;
        [SerializeField] private TextMeshProUGUI truckPromptText;

        [Header("Silo Prompt")]
        [SerializeField] private GameObject siloPromptPanel;
        [SerializeField] private TextMeshProUGUI siloPromptText;

        [Header("Seed Source Prompt")]
        [SerializeField] private GameObject seedPromptPanel;
        [SerializeField] private TextMeshProUGUI seedPromptText;

        private Transform _truckTarget;
        private Vector3 _truckOffset;

        private Transform _siloTarget;
        private Vector3 _siloOffset;

        private Transform _seedTarget;
        private Vector3 _seedOffset;

        private Camera _cachedCamera;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            AutoDiscoverReferences();
            HideAll();
        }

        private void LateUpdate()
        {
            if (!followWorldTarget) return;

            if (_cachedCamera == null)
            {
                _cachedCamera = Camera.main;
            }
            if (_cachedCamera == null) return;

            UpdatePromptPosition(truckPromptPanel, _truckTarget, _truckOffset);
            UpdatePromptPosition(siloPromptPanel, _siloTarget, _siloOffset);
            UpdatePromptPosition(seedPromptPanel, _seedTarget, _seedOffset);
        }

        public void ShowTruckPrompt(string message, Transform target = null, Vector3 worldOffset = default)
        {
            _truckTarget = target;
            _truckOffset = worldOffset;
            SetPromptState(truckPromptPanel, truckPromptText, true, message);
            if (followWorldTarget) UpdatePromptPosition(truckPromptPanel, _truckTarget, _truckOffset);
        }

        public void HideTruckPrompt()
        {
            _truckTarget = null;
            SetPromptState(truckPromptPanel, truckPromptText, false, null);
        }

        public void ShowSiloPrompt(string message, Transform target = null, Vector3 worldOffset = default)
        {
            _siloTarget = target;
            _siloOffset = worldOffset;
            SetPromptState(siloPromptPanel, siloPromptText, true, message);
            if (followWorldTarget) UpdatePromptPosition(siloPromptPanel, _siloTarget, _siloOffset);
        }

        public void HideSiloPrompt()
        {
            _siloTarget = null;
            SetPromptState(siloPromptPanel, siloPromptText, false, null);
        }

        public void ShowSeedPrompt(string message, Transform target = null, Vector3 worldOffset = default)
        {
            _seedTarget = target;
            _seedOffset = worldOffset;
            SetPromptState(seedPromptPanel, seedPromptText, true, message);
            if (followWorldTarget) UpdatePromptPosition(seedPromptPanel, _seedTarget, _seedOffset);
        }

        public void HideSeedPrompt(Transform target = null)
        {
            // Hanya sembunyikan jika dipanggil tanpa target atau oleh SeedSource yang sedang aktif
            if (target != null && _seedTarget != null && _seedTarget != target)
            {
                return;
            }

            _seedTarget = null;
            SetPromptState(seedPromptPanel, seedPromptText, false, null);
        }

        public void HideAll()
        {
            HideTruckPrompt();
            HideSiloPrompt();
            HideSeedPrompt();
        }

        private void SetPromptState(GameObject panel, TextMeshProUGUI label, bool visible, string message)
        {
            if (label != null && message != null)
            {
                label.text = message;
            }
            if (panel != null && panel.activeSelf != visible)
            {
                panel.SetActive(visible);
            }
        }

        private void UpdatePromptPosition(GameObject panel, Transform target, Vector3 offset)
        {
            if (panel == null || !panel.activeSelf || target == null || _cachedCamera == null) return;

            Vector3 screenPos = _cachedCamera.WorldToScreenPoint(target.position + offset);
            if (screenPos.z < 0f) return;

            panel.transform.position = screenPos;
        }

        private void AutoDiscoverReferences()
        {
            if (truckPromptPanel == null)
            {
                var t = transform.Find("TruckInteractPrompt");
                if (t != null) truckPromptPanel = t.gameObject;
            }
            if (truckPromptText == null && truckPromptPanel != null)
            {
                truckPromptText = truckPromptPanel.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            if (siloPromptPanel == null)
            {
                var t = transform.Find("SiloInteractPrompt");
                if (t != null) siloPromptPanel = t.gameObject;
            }
            if (siloPromptText == null && siloPromptPanel != null)
            {
                siloPromptText = siloPromptPanel.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            if (seedPromptPanel == null)
            {
                var t = transform.Find("SeedInteractPrompt");
                if (t != null) seedPromptPanel = t.gameObject;
            }
            if (seedPromptText == null && seedPromptPanel != null)
            {
                seedPromptText = seedPromptPanel.GetComponentInChildren<TextMeshProUGUI>(true);
            }
        }
    }
}
