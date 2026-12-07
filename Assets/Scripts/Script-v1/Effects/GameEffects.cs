using CameraSystem;

namespace EdenFarm.Effects
{
    /// <summary>
    /// Kumpulan fungsi efek visual & game juice terpusat (camera shake, dll).
    /// </summary>
    public static class GameEffects
    {
        public const float DefaultDigTrauma = 0.35f;

        /// <summary>
        /// Memicu efek camera shake saat pemain mencangkul tanah.
        /// </summary>
        public static void PlayDigCameraShake(float _trauma = DefaultDigTrauma)
        {
            PlayerCameraFollow.AddTrauma(_trauma);
        }
    }
}
