using System.Collections;
using System.Collections.Generic;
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
        private static Material _cachedWhiteFlashMat;
        private static GameEffectsRunner _runner;
        private static Coroutine _hitStopCoroutine;
        private static float _preHitStopTimeScale = 1f;
        private static readonly Dictionary<SpriteRenderer, Coroutine> _activeBlinkCoroutines = new();
        private static readonly Dictionary<SpriteRenderer, Material> _originalMaterials = new();
        private static readonly Dictionary<SpriteRenderer, Color> _originalColors = new();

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
            target.DOPunchScale(Vector3.one * strength, duration, 6, 0.5f).SetLink(target.gameObject);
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
            target.DOScale(originalScale, duration).SetEase(Ease.OutBack).SetLink(target.gameObject);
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

            go.transform.DOMoveY(go.transform.position.y + riseDistance, duration).SetEase(Ease.OutCubic).SetLink(go);
            tmp.DOFade(0f, duration).SetEase(Ease.InQuad).SetLink(go).OnComplete(() =>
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
            target.DOAnchorPos(finalPos, duration).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(target.gameObject);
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
                .SetUpdate(true)
                .SetLink(target.gameObject);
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

        /// <summary>
        /// Memicu efek hit-stop (jeda singkat timeScale) agar momen pukulan terasa lebih berbobot dan memuaskan.
        /// Dinonaktifkan pada sesi multiplayer agar tidak mendesinkronisasi Time.timeScale / NetworkTransform antar peer.
        /// </summary>
        public static void PlayHitStop(float duration = 0.05f, float timeScale = 0.05f)
        {
            if (duration <= 0f) return;

            // Di multiplayer, memodifikasi global Time.timeScale memperlambat simulasi/NetworkTransform lokal
            if (FishNet.InstanceFinder.IsServerStarted || FishNet.InstanceFinder.IsClientStarted)
            {
                return;
            }

            var runner = GetOrCreateRunner();
            if (runner == null) return;

            if (_hitStopCoroutine != null)
            {
                runner.StopCoroutine(_hitStopCoroutine);
            }
            else
            {
                _preHitStopTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
            }

            _hitStopCoroutine = runner.StartCoroutine(HitStopRoutine(duration, Mathf.Clamp(timeScale, 0.01f, 1f)));
        }

        private static IEnumerator HitStopRoutine(float duration, float timeScale)
        {
            Time.timeScale = timeScale;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = _preHitStopTimeScale;
            _hitStopCoroutine = null;
        }

        /// <summary>
        /// Memicu efek berkedip putih solid (blinking white) pada SpriteRenderer saat terkena hit.
        /// Aman dipanggil berulang kali tanpa membuat material/warna tersangkut putih.
        /// </summary>
        public static void PlayBlinkWhite(MonoBehaviour host, SpriteRenderer sr, int blinkCount = 3, float blinkInterval = 0.055f, Color? baseColor = null)
        {
            if (host == null || sr == null || !host.gameObject.activeInHierarchy) return;

            if (!_originalMaterials.ContainsKey(sr))
            {
                _originalMaterials[sr] = sr.sharedMaterial;
            }
            if (!_originalColors.ContainsKey(sr))
            {
                _originalColors[sr] = baseColor ?? sr.color;
            }
            else if (baseColor.HasValue)
            {
                _originalColors[sr] = baseColor.Value;
            }

            if (_activeBlinkCoroutines.TryGetValue(sr, out Coroutine running) && running != null)
            {
                host.StopCoroutine(running);
                RestoreSpriteVisual(sr);
            }

            _activeBlinkCoroutines[sr] = host.StartCoroutine(BlinkWhiteRoutine(sr, Mathf.Max(1, blinkCount), Mathf.Max(0.02f, blinkInterval)));
        }

        private static IEnumerator BlinkWhiteRoutine(SpriteRenderer sr, int blinkCount, float blinkInterval)
        {
            Material whiteMat = GetWhiteFlashMaterial();
            Color origColor = _originalColors.TryGetValue(sr, out Color c) ? c : Color.white;
            Material origMat = _originalMaterials.TryGetValue(sr, out Material m) ? m : null;

            for (int i = 0; i < blinkCount; i++)
            {
                if (sr == null) break;

                if (whiteMat != null)
                {
                    sr.sharedMaterial = whiteMat;
                    sr.color = Color.white;
                }
                else
                {
                    sr.color = new Color(3f, 3f, 3f, 1f);
                }

                yield return new WaitForSecondsRealtime(blinkInterval);

                if (sr == null) break;

                if (origMat != null) sr.sharedMaterial = origMat;
                sr.color = origColor;

                if (i < blinkCount - 1)
                {
                    yield return new WaitForSecondsRealtime(blinkInterval);
                }
            }

            if (sr != null)
            {
                RestoreSpriteVisual(sr);
            }
            _activeBlinkCoroutines.Remove(sr);
            _originalMaterials.Remove(sr);
            _originalColors.Remove(sr);
        }

        private static void RestoreSpriteVisual(SpriteRenderer sr)
        {
            if (sr == null) return;
            if (_originalMaterials.TryGetValue(sr, out Material origMat) && origMat != null)
            {
                sr.sharedMaterial = origMat;
            }
            if (_originalColors.TryGetValue(sr, out Color origColor))
            {
                sr.color = origColor;
            }
        }

        private static Material GetWhiteFlashMaterial()
        {
            if (_cachedWhiteFlashMat == null)
            {
                Shader guiTextShader = Shader.Find("GUI/Text Shader");
                if (guiTextShader != null)
                {
                    _cachedWhiteFlashMat = new Material(guiTextShader);
                }
            }
            return _cachedWhiteFlashMat;
        }

        /// <summary>
        /// Paket efek lengkap saat musuh (misal Curut) terkena serangan:
        /// blinking white + squash &amp; stretch + burst particles + hit-stop &amp; camera shake.
        /// </summary>
        public static void PlayEnemyHitEffect(
            MonoBehaviour host,
            SpriteRenderer sr,
            Transform target,
            bool triggerLocalImpact = true,
            bool isFatal = false,
            Color? baseColor = null)
        {
            if (host != null && sr != null)
            {
                int blinks = isFatal ? 4 : 3;
                float interval = isFatal ? 0.045f : 0.055f;
                PlayBlinkWhite(host, sr, blinks, interval, baseColor);
            }

            if (target != null)
            {
                PunchScale(target, isFatal ? 0.35f : 0.26f, isFatal ? 0.24f : 0.2f);
                Color particleColor = isFatal ? new Color(1f, 0.9f, 0.7f, 1f) : Color.white;
                SpawnBurstParticles(target.position, particleColor, isFatal ? 14 : 8, isFatal ? 3.4f : 2.6f, isFatal ? 0.16f : 0.13f);
            }

            if (triggerLocalImpact)
            {
                PlayCameraShake(isFatal ? 0.32f : 0.22f);
                PlayHitStop(isFatal ? 0.065f : 0.045f, 0.05f);
            }
        }

        /// <summary>
        /// Efek visual saat tanaman digigit oleh curut/hama:
        /// kedip putih solid + getar posisi singkat (aman terhadap rotasi/skala PlantWiggleAnimation) + partikel daun.
        /// </summary>
        public static void PlayCropBiteEffect(MonoBehaviour host, SpriteRenderer sr, Transform target, Color? baseColor = null)
        {
            if (host != null && sr != null)
            {
                PlayBlinkWhite(host, sr, blinkCount: 2, blinkInterval: 0.055f, baseColor: baseColor);
            }

            if (target != null)
            {
                target.DOKill(true);
                target.DOShakePosition(0.16f, new Vector3(0.06f, 0.03f, 0f), vibrato: 22, randomness: 90f, snapping: false, fadeOut: true).SetLink(target.gameObject);
                SpawnBurstParticles(target.position + new Vector3(0f, 0.25f, 0f), new Color(0.75f, 0.9f, 0.3f, 1f), count: 5, speed: 1.8f, size: 0.1f);
            }
        }

        private static GameEffectsRunner GetOrCreateRunner()
        {
            if (_runner == null)
            {
                GameObject go = new GameObject("GameEffectsRunner");
                Object.DontDestroyOnLoad(go);
                _runner = go.AddComponent<GameEffectsRunner>();
            }
            return _runner;
        }

        private class GameEffectsRunner : MonoBehaviour
        {
            private void OnDestroy()
            {
                if (Time.timeScale != 1f)
                {
                    Time.timeScale = 1f;
                }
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
