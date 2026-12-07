using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GameJuice
{
    /// <summary>
    /// Lightweight, self-initializing pooled world-space floating text manager
    /// for "+1", "+$50", "Order Complete!", etc.
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        private static FloatingTextManager _instance;
        private readonly Queue<TextMeshPro> _pool = new Queue<TextMeshPro>();

        public static FloatingTextManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[FloatingTextManager]");
                    _instance = go.AddComponent<FloatingTextManager>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        /// <summary>
        /// Spawns a floating world-space text popup at worldPosition.
        /// </summary>
        public static void Show(string text, Vector3 worldPosition, Color color, float duration = 0.85f, float riseDistance = 0.9f)
        {
            Instance.SpawnInternal(text, worldPosition, color, duration, riseDistance);
        }

        private void SpawnInternal(string text, Vector3 worldPosition, Color color, float duration, float riseDistance)
        {
            TextMeshPro tmp = _pool.Count > 0 ? _pool.Dequeue() : CreatePopup();
            tmp.gameObject.SetActive(true);
            tmp.transform.position = worldPosition + new Vector3(Random.Range(-0.15f, 0.15f), 0.25f, 0f);
            tmp.text = text;
            tmp.color = color;
            tmp.alpha = 1f;
            tmp.transform.localScale = Vector3.one * 0.7f;

            StartCoroutine(AnimatePopup(tmp, duration, riseDistance));
        }

        private TextMeshPro CreatePopup()
        {
            var go = new GameObject("FloatingText");
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 4.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.sortingOrder = 100;
            return tmp;
        }

        private IEnumerator AnimatePopup(TextMeshPro tmp, float duration, float riseDistance)
        {
            Vector3 startPos = tmp.transform.position;
            Vector3 endPos = startPos + Vector3.up * riseDistance;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (tmp == null) yield break;
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Ease out rise
                float riseT = 1f - Mathf.Pow(1f - t, 2f);
                tmp.transform.position = Vector3.Lerp(startPos, endPos, riseT);

                // Quick pop-in then settle
                float scaleT = t < 0.2f ? Mathf.Lerp(0.7f, 1.15f, t / 0.2f) : Mathf.Lerp(1.15f, 1f, (t - 0.2f) / 0.8f);
                tmp.transform.localScale = Vector3.one * scaleT;

                // Fade out in the last 40%
                if (t > 0.6f)
                {
                    tmp.alpha = Mathf.Lerp(1f, 0f, (t - 0.6f) / 0.4f);
                }

                yield return null;
            }

            if (tmp != null)
            {
                tmp.gameObject.SetActive(false);
                _pool.Enqueue(tmp);
            }
        }
    }
}
