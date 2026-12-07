using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GameJuice
{
    /// <summary>
    /// Lightweight, zero-dependency coroutine helpers for squash-and-stretch,
    /// elastic pop-in, and scale punch animations.
    /// </summary>
    public static class JuiceTween
    {
        private static readonly Dictionary<Transform, Coroutine> ActiveCoroutines = new Dictionary<Transform, Coroutine>();

        /// <summary>
        /// Elastic pop-in from zero to target's original (or Vector3.one) scale with overshoot.
        /// </summary>
        public static void PopIn(MonoBehaviour host, Transform target, float duration = 0.25f, float overshoot = 1.18f)
        {
            if (host == null || target == null || !host.gameObject.activeInHierarchy) return;
            Vector3 baseScale = target.localScale == Vector3.zero ? Vector3.one : target.localScale;
            StartExclusive(host, target, PopInRoutine(target, baseScale, duration, overshoot));
        }

        /// <summary>
        /// Quick scale punch (e.g., 1.0 -> 1.2 -> 1.0) for HUD elements, buttons, or pickups.
        /// </summary>
        public static void PunchScale(MonoBehaviour host, Transform target, float punchMultiplier = 1.2f, float duration = 0.18f)
        {
            if (host == null || target == null || !host.gameObject.activeInHierarchy) return;
            Vector3 baseScale = target.localScale == Vector3.zero ? Vector3.one : target.localScale;
            StartExclusive(host, target, SquashStretchRoutine(target, baseScale, baseScale * punchMultiplier, duration));
        }

        /// <summary>
        /// Squash & stretch effect (e.g. wider & shorter, then snapping back to baseScale).
        /// </summary>
        public static void SquashAndStretch(MonoBehaviour host, Transform target, Vector2 squashFactor, float duration = 0.2f)
        {
            if (host == null || target == null || !host.gameObject.activeInHierarchy) return;
            Vector3 baseScale = target.localScale == Vector3.zero ? Vector3.one : target.localScale;
            Vector3 peakScale = new Vector3(baseScale.x * squashFactor.x, baseScale.y * squashFactor.y, baseScale.z);
            StartExclusive(host, target, SquashStretchRoutine(target, baseScale, peakScale, duration));
        }

        private static void StartExclusive(MonoBehaviour host, Transform target, IEnumerator routine)
        {
            if (ActiveCoroutines.TryGetValue(target, out Coroutine existing) && existing != null)
            {
                host.StopCoroutine(existing);
            }
            ActiveCoroutines[target] = host.StartCoroutine(routine);
        }

        private static IEnumerator PopInRoutine(Transform target, Vector3 baseScale, float duration, float overshoot)
        {
            float half = duration * 0.6f;
            float rest = duration - half;
            float elapsed = 0f;

            Vector3 peak = baseScale * overshoot;
            target.localScale = Vector3.zero;

            while (elapsed < half)
            {
                if (target == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / half);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                target.localScale = Vector3.LerpUnclamped(Vector3.zero, peak, eased);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < rest)
            {
                if (target == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / rest);
                target.localScale = Vector3.LerpUnclamped(peak, baseScale, t);
                yield return null;
            }

            if (target != null)
            {
                target.localScale = baseScale;
                ActiveCoroutines.Remove(target);
            }
        }

        private static IEnumerator SquashStretchRoutine(Transform target, Vector3 baseScale, Vector3 peakScale, float duration)
        {
            float half = duration * 0.35f;
            float rest = duration - half;
            float elapsed = 0f;

            while (elapsed < half)
            {
                if (target == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / half);
                target.localScale = Vector3.LerpUnclamped(baseScale, peakScale, t);
                yield return null;
            }

            elapsed = 0f;
            while (elapsed < rest)
            {
                if (target == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / rest);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                target.localScale = Vector3.LerpUnclamped(peakScale, baseScale, eased);
                yield return null;
            }

            if (target != null)
            {
                target.localScale = baseScale;
                ActiveCoroutines.Remove(target);
            }
        }
    }
}
