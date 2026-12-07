using CameraSystem;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EdenFarm.Effects
{
    /// <summary>
    /// Kumpulan fungsi efek visual & game juice terpusat (camera shake, punch scale, floating text, particle burst).
    /// </summary>
    public static class GameEffects
    {
        public const float DefaultDigTrauma = 0.35f;
        public const float DefaultPlantTrauma = 0.2f;

        private static Material _cachedParticleMat;

        /// <summary>
        /// Memicu efek camera shake saat pemain mencangkul tanah.
        /// </summary>
        public static void PlayDigCameraShake(float _trauma = DefaultDigTrauma)
        {
            PlayerCameraFollow.AddTrauma(_trauma);
        }

        /// <summary>
        /// Memicu efek camera shake ringan saat pemain menanam benih.
        /// </summary>
        public static void PlayPlantCameraShake(float trauma = DefaultPlantTrauma)
        {
            PlayerCameraFollow.AddTrauma(trauma);
        }

        /// <summary>
        /// Memicu efek camera shake ringan generik.
        /// </summary>
        public static void PlayCameraShake(float trauma)
        {
            PlayerCameraFollow.AddTrauma(trauma);
        }

        /// <summary>
        /// Efek squash & stretch / punch scale aman (reset scale dulu agar tidak melar permanen).
        /// </summary>
        public static void PunchScale(Transform target, float strength = 0.2f, float duration = 0.22f)
        {
            if (target == null) return;
            target.DOKill(true);
            target.DOPunchScale(Vector3.one * strength, duration, 6, 0.5f);
        }

        /// <summary>
        /// Efek pop-in elastis saat tanaman ditanam atau tumbuh.
        /// </summary>
        public static void PlayPopIn(Transform target, float duration = 0.28f)
        {
            if (target == null) return;
            target.DOKill(true);
            Vector3 originalScale = target.localScale;
            target.localScale = originalScale * 0.4f;
            target.DOScale(originalScale, duration).SetEase(Ease.OutBack);
        }

        /// <summary>
        /// Memunculkan teks melayang singkat di world space (misal "+1 Padi", "+10 Gold").
        /// </summary>
        public static void SpawnFloatingText(Vector3 worldPos, string message, Color color, float riseDistance = 0.85f, float duration = 0.75f)
        {
            GameObject go = new GameObject("FloatingJuiceText");
            go.transform.position = worldPos + new Vector3(0f, 0.5f, 0f);

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = message;
            tmp.fontSize = 3.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.rectTransform.sizeDelta = new Vector2(4f, 1f);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = "Pohon";
                mr.sortingOrder = 120;
            }

            go.transform.DOMoveY(go.transform.position.y + riseDistance, duration).SetEase(Ease.OutCubic);
            tmp.DOFade(0f, duration).SetEase(Ease.InQuad).OnComplete(() =>
            {
                if (go != null) Object.Destroy(go);
            });
        }

        /// <summary>
        /// Memunculkan ledakan partikel kecil (tanah, percikan air, debu langkah) yang otomatis hancur.
        /// </summary>
        public static void SpawnBurstParticles(Vector3 worldPos, Color color, int count = 8, float speed = 2.4f, float size = 0.14f)
        {
            GameObject go = new GameObject("JuiceBurstParticles");
            go.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.gravityModifier = 0.6f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.15f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sortingLayerName = "Karakter";
                renderer.sortingOrder = 20;
                if (_cachedParticleMat == null)
                {
                    Shader spriteShader = Shader.Find("Sprites/Default");
                    if (spriteShader != null) _cachedParticleMat = new Material(spriteShader);
                }
                if (_cachedParticleMat != null) renderer.sharedMaterial = _cachedParticleMat;
            }

            ps.Play();
        }

        /// <summary>
        /// Animasi masuk (slide-in) dari offset Y tertentu (misal -650 dari bawah, +650 dari atas).
        /// </summary>
        public static void PlaySlideIn(RectTransform target, float offsetY, float duration = 0.45f)
        {
            if (target == null) return;
            target.DOKill(true);
            Vector2 finalPos = target.anchoredPosition;
            target.anchoredPosition = finalPos + new Vector2(0f, offsetY);
            target.DOAnchorPos(finalPos, duration).SetEase(Ease.OutCubic).SetUpdate(true);
        }

        /// <summary>
        /// Memberikan animasi mengambang (floating wave) halus pada elemen UI RectTransform.
        /// </summary>
        public static void StartUIFloatWave(RectTransform target, float amplitude = 5f, float duration = 2.4f)
        {
            if (target == null) return;
            target.DOKill();
            float targetY = target.anchoredPosition.y + amplitude;
            target.DOAnchorPosY(targetY, duration)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        /// <summary>
        /// Menambahkan efek hover scale dan click punch pada UI Button secara otomatis.
        /// </summary>
        public static void AttachButtonJuice(Button button)
        {
            if (button == null) return;
            if (button.GetComponent<UIButtonJuice>() == null)
            {
                button.gameObject.AddComponent<UIButtonJuice>();
            }
        }
    }

    /// <summary>
    /// Komponen ringan untuk efek hover dan klik yang juicy pada UI Button.
    /// </summary>
    public class UIButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private float hoverScale = 1.06f;
        [SerializeField] private float hoverDuration = 0.14f;
        [SerializeField] private float clickPunch = 0.12f;

        private Vector3 _baseScale;
        private bool _initialized;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _initialized = true;
        }

        private void OnDisable()
        {
            if (_initialized)
            {
                transform.DOKill();
                transform.localScale = _baseScale;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!_initialized) return;
            transform.DOKill();
            transform.DOScale(_baseScale * hoverScale, hoverDuration).SetEase(Ease.OutBack).SetUpdate(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_initialized) return;
            transform.DOKill();
            transform.DOScale(_baseScale, hoverDuration).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_initialized) return;
            transform.DOKill();
            transform.localScale = _baseScale;
            transform.DOPunchScale(Vector3.one * clickPunch, 0.2f, 6, 0.5f).SetUpdate(true);
        }
    }
}
