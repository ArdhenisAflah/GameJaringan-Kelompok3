using System.Collections;
using UnityEngine;

namespace SiloSystem
{
    /// <summary>
    /// Efek visual lokal untuk item yang dibuang/dilempar ke tanah:
    /// meluncur dengan lintasan melengkung, berkedip (flicker), lalu hancur otomatis.
    /// Di-spawn serentak di semua client melalui ObserversRpc dari PlayerInventory.
    /// </summary>
    public class ThrownItemVisual : MonoBehaviour
    {
        [SerializeField] private float throwDistance = 1.6f;
        [SerializeField] private float arcHeight = 0.7f;
        [SerializeField] private float travelDuration = 0.42f;
        [SerializeField] private float flickerDuration = 0.85f;
        [SerializeField] private float flickerInterval = 0.07f;

        private SpriteRenderer _spriteRenderer;
        private TMPro.TextMeshPro _quantityText;

        public static void Spawn(Sprite sprite, Color tint, Vector3 playerPosition, Vector2 throwDirection, int quantity = 1)
        {
            GameObject go = new GameObject("ThrownItem_Visual");
            Vector3 startPos = playerPosition + new Vector3(0f, 0.75f, 0f);
            go.transform.position = startPos;
            go.transform.localScale = new Vector3(0.8f, 0.8f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingLayerName = "Karakter";
            sr.sortingOrder = 15;

            var visual = go.AddComponent<ThrownItemVisual>();
            visual._spriteRenderer = sr;

            if (quantity > 1)
            {
                GameObject textObj = new GameObject("QuantityTag");
                textObj.transform.SetParent(go.transform, false);
                textObj.transform.localPosition = new Vector3(0.35f, -0.15f, 0f);

                var tmp = textObj.AddComponent<TMPro.TextMeshPro>();
                tmp.rectTransform.pivot = new Vector2(0f, 0.5f);
                tmp.rectTransform.sizeDelta = new Vector2(2f, 0.8f);
                tmp.text = $"x{quantity}";
                tmp.fontSize = 2.5f;
                tmp.alignment = TMPro.TextAlignmentOptions.Left;
                tmp.color = new Color(1f, 0.95f, 0.4f, 1f);

                var mr = textObj.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sortingLayerName = "Karakter";
                    mr.sortingOrder = 16;
                }
                tmp.sortingOrder = 16;
                visual._quantityText = tmp;
            }

            visual.StartThrow(startPos, throwDirection);
        }

        private void StartThrow(Vector3 startPos, Vector2 direction)
        {
            Vector2 dir = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector2.down;
            Vector3 endPos = startPos + new Vector3(dir.x * throwDistance, (dir.y * throwDistance) - 0.6f, 0f);
            StartCoroutine(ThrowAndFlickerRoutine(startPos, endPos));
        }

        private IEnumerator ThrowAndFlickerRoutine(Vector3 startPos, Vector3 endPos)
        {
            // 1. Fase meluncur dengan busur parabola
            float elapsed = 0f;
            while (elapsed < travelDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / travelDuration);
                Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
                transform.position = pos;
                yield return null;
            }
            transform.position = endPos;

            // 2. Fase berkedip (flicker/blink) sebelum hilang
            float flickerElapsed = 0f;
            bool visible = true;
            while (flickerElapsed < flickerDuration)
            {
                visible = !visible;
                if (_spriteRenderer != null)
                {
                    _spriteRenderer.enabled = visible;
                }
                if (_quantityText != null)
                {
                    _quantityText.enabled = visible;
                }
                yield return new WaitForSeconds(flickerInterval);
                flickerElapsed += flickerInterval;
            }

            Destroy(gameObject);
        }
    }
}
