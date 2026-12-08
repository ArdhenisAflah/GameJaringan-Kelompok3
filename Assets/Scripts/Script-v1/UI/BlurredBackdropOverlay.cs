using UnityEngine;
using UnityEngine.UI;

namespace EdenFarm.UI
{
    /// <summary>
    /// Merender environment background scene ke RenderTexture beresolusi rendah lalu menampilkannya
    /// dengan efek Gaussian Blur pada Canvas di belakang seluruh UI utama (Screen Space - Overlay).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class BlurredBackdropOverlay : MonoBehaviour
    {
        [Header("Referensi")]
        [SerializeField] private Camera sourceCamera;
        [SerializeField] private Shader blurShader;

        [Header("Pengaturan Blur")]
        [SerializeField, Range(1, 8)] private int downsampleFactor = 4;
        [SerializeField, Range(0f, 12f)] private float blurSize = 4.5f;
        [SerializeField] private Color backdropTint = new Color(0.92f, 0.94f, 0.98f, 1f);
        [SerializeField] private int canvasSortingOrder = -100;

        private Camera _backdropCamera;
        private Canvas _backdropCanvas;
        private RawImage _backdropImage;
        private RenderTexture _renderTexture;
        private Material _blurMaterial;

        private static readonly int BlurSizeId = Shader.PropertyToID("_BlurSize");

        private void OnEnable()
        {
            if (sourceCamera == null)
            {
                sourceCamera = GetComponent<Camera>();
                if (sourceCamera == null) sourceCamera = Camera.main;
            }

            EnsureResources();
            SyncResources();
        }

        private void OnDisable()
        {
            CleanupResources();
        }

        private void LateUpdate()
        {
            if (sourceCamera == null) return;
            EnsureResources();
            SyncResources();
        }

        private void EnsureResources()
        {
            if (sourceCamera == null) return;

            if (blurShader == null)
            {
                blurShader = Shader.Find("EdenFarm/UI/BackdropGaussianBlur");
            }

            if (_blurMaterial == null && blurShader != null)
            {
                _blurMaterial = new Material(blurShader)
                {
                    hideFlags = HideFlags.DontSave
                };
            }

            if (_backdropCamera == null)
            {
                GameObject camGo = new GameObject("BlurredBackdropCamera")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                camGo.transform.SetParent(transform, false);
                _backdropCamera = camGo.AddComponent<Camera>();
                _backdropCamera.enabled = true;
            }

            if (_backdropCanvas == null)
            {
                GameObject canvasGo = new GameObject("BlurredBackdropCanvas")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                canvasGo.transform.SetParent(transform, false);

                _backdropCanvas = canvasGo.AddComponent<Canvas>();
                _backdropCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _backdropCanvas.sortingOrder = canvasSortingOrder;

                GameObject imgGo = new GameObject("BlurredBackdropImage")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                imgGo.transform.SetParent(canvasGo.transform, false);

                _backdropImage = imgGo.AddComponent<RawImage>();
                _backdropImage.raycastTarget = false;

                RectTransform rect = _backdropImage.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
        }

        private void SyncResources()
        {
            int factor = Mathf.Clamp(downsampleFactor, 1, 8);
            int targetW = Mathf.Max(64, Screen.width / factor);
            int targetH = Mathf.Max(64, Screen.height / factor);

            if (_renderTexture == null || _renderTexture.width != targetW || _renderTexture.height != targetH)
            {
                if (_renderTexture != null)
                {
                    _backdropCamera.targetTexture = null;
                    DestroyImmediateCompat(_renderTexture);
                }

                _renderTexture = new RenderTexture(targetW, targetH, 0, RenderTextureFormat.Default)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave
                };
            }

            _backdropCamera.transform.SetPositionAndRotation(
                sourceCamera.transform.position,
                sourceCamera.transform.rotation
            );
            _backdropCamera.orthographic = sourceCamera.orthographic;
            _backdropCamera.orthographicSize = sourceCamera.orthographicSize;
            _backdropCamera.clearFlags = sourceCamera.clearFlags;
            _backdropCamera.backgroundColor = sourceCamera.backgroundColor;
            _backdropCamera.cullingMask = sourceCamera.cullingMask;
            _backdropCamera.nearClipPlane = sourceCamera.nearClipPlane;
            _backdropCamera.farClipPlane = sourceCamera.farClipPlane;
            _backdropCamera.depth = sourceCamera.depth - 1f;
            _backdropCamera.targetTexture = _renderTexture;

            if (_backdropCanvas != null)
            {
                _backdropCanvas.sortingOrder = canvasSortingOrder;
            }

            if (_backdropImage != null)
            {
                _backdropImage.texture = _renderTexture;
                _backdropImage.color = backdropTint;
                if (_blurMaterial != null)
                {
                    _blurMaterial.SetFloat(BlurSizeId, blurSize);
                    _backdropImage.material = _blurMaterial;
                }
            }
        }

        private void CleanupResources()
        {
            if (_backdropCamera != null)
            {
                _backdropCamera.targetTexture = null;
                DestroyImmediateCompat(_backdropCamera.gameObject);
                _backdropCamera = null;
            }

            if (_backdropCanvas != null)
            {
                DestroyImmediateCompat(_backdropCanvas.gameObject);
                _backdropCanvas = null;
                _backdropImage = null;
            }

            if (_renderTexture != null)
            {
                DestroyImmediateCompat(_renderTexture);
                _renderTexture = null;
            }

            if (_blurMaterial != null)
            {
                DestroyImmediateCompat(_blurMaterial);
                _blurMaterial = null;
            }
        }

        private static void DestroyImmediateCompat(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
