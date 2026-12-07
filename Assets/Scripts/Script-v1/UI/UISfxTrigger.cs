using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using EdenFarm.Audio;

namespace EdenFarm.UI
{
    /// <summary>
    /// Komponen opsional pada elemen UI untuk memicu SFX hover dan click secara eksplisit
    /// (mendukung override klip khusus per tombol jika diperlukan).
    /// </summary>
    public class UISfxTrigger : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, ISelectHandler, ISubmitHandler
    {
        [Header("Override Klip (Opsional)")]
        [SerializeField] private AudioClip customHoverClip;
        [SerializeField] private AudioClip customClickClip;
        [SerializeField] private bool playHover = true;
        [SerializeField] private bool playClick = true;

        private Selectable _selectable;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        private bool IsElementInteractable()
        {
            return _selectable == null || _selectable.IsInteractable();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!playHover || Input.GetMouseButton(0) || !IsElementInteractable()) return;
            TriggerHover();
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!playHover || Input.GetMouseButton(0) || !IsElementInteractable()) return;
            TriggerHover();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!playClick || eventData.button != PointerEventData.InputButton.Left || !IsElementInteractable()) return;
            TriggerClick();
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (!playClick || !IsElementInteractable()) return;
            TriggerClick();
        }

        private void TriggerHover()
        {
            if (AudioManager.Instance == null) return;
            if (customHoverClip != null) AudioManager.Instance.PlaySFX(customHoverClip);
            else AudioManager.Instance.PlayUIHover();
        }

        private void TriggerClick()
        {
            if (AudioManager.Instance == null) return;
            if (customClickClip != null) AudioManager.Instance.PlaySFX(customClickClip);
            else AudioManager.Instance.PlayUIClick();
        }
    }
}
