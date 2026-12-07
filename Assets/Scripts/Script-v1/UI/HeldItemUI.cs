using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdenFarm.UI
{
    /// <summary>
    /// Controller UI Canvas untuk menampilkan item yang sedang dipegang pemain lokal (HeldItemPanel).
    /// Dipasang pada root HeldItemCanvas yang selalu aktif di scene Gameplay; hanya child HeldItemPanel yang di-toggle.
    /// </summary>
    public class HeldItemUI : MonoBehaviour
    {
        public static HeldItemUI Instance { get; private set; }

        [Header("Behavior")]
        [Tooltip("Jika true, posisi panel mengikuti posisi di atas kepala pemain lokal. Jika false, diam di posisi RectTransform Editor.")]
        [SerializeField] private bool followWorldTarget = true;
        [SerializeField] private bool enableHover = true;
        [SerializeField] private float hoverAmplitude = 0.05f;
        [SerializeField] private float hoverFrequency = 4f;

        [Header("UI References (Editable in Hierarchy)")]
        [SerializeField] private GameObject heldItemPanel;
        [SerializeField] private Image itemIconImage;
        [SerializeField] private TextMeshProUGUI quantityText;

        private Transform _target;
        private Vector3 _worldOffset;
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
            HideItem();
        }

        private void LateUpdate()
        {
            if (!followWorldTarget || heldItemPanel == null || !heldItemPanel.activeSelf || _target == null)
            {
                return;
            }

            if (_cachedCamera == null)
            {
                _cachedCamera = Camera.main;
            }
            if (_cachedCamera == null) return;

            float hoverY = enableHover ? Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude : 0f;
            Vector3 worldPos = _target.position + _worldOffset + new Vector3(0f, hoverY, 0f);
            Vector3 screenPos = _cachedCamera.WorldToScreenPoint(worldPos);
            if (screenPos.z < 0f) return;

            heldItemPanel.transform.position = screenPos;
        }

        public void ShowItem(Sprite sprite, Color tint, string label, Color labelColor, Transform target = null, Vector3 worldOffset = default)
        {
            _target = target;
            _worldOffset = worldOffset;

            if (itemIconImage != null)
            {
                itemIconImage.sprite = sprite;
                itemIconImage.color = tint;
                itemIconImage.enabled = sprite != null;
            }

            if (quantityText != null)
            {
                quantityText.text = label ?? string.Empty;
                quantityText.color = labelColor;
                quantityText.gameObject.SetActive(!string.IsNullOrEmpty(label));
            }

            if (heldItemPanel != null && !heldItemPanel.activeSelf)
            {
                heldItemPanel.SetActive(true);
            }

            LateUpdate();
        }

        public void HideItem()
        {
            _target = null;
            if (heldItemPanel != null && heldItemPanel.activeSelf)
            {
                heldItemPanel.SetActive(false);
            }
        }

        private void AutoDiscoverReferences()
        {
            if (heldItemPanel == null)
            {
                var t = transform.Find("HeldItemPanel");
                if (t != null) heldItemPanel = t.gameObject;
            }
            if (itemIconImage == null && heldItemPanel != null)
            {
                var t = heldItemPanel.transform.Find("ItemIcon");
                if (t != null) itemIconImage = t.GetComponent<Image>();
            }
            if (quantityText == null && heldItemPanel != null)
            {
                var t = heldItemPanel.transform.Find("QuantityTag");
                if (t != null) quantityText = t.GetComponent<TextMeshProUGUI>();
            }
        }
    }
}
