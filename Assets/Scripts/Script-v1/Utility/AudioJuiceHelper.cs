using UnityEngine;

namespace GameJuice
{
    /// <summary>
    /// Pitch-randomized SFX helper so repetitive actions (planting, harvesting, UI clicks)
    /// sound organic and responsive.
    /// </summary>
    public static class AudioJuiceHelper
    {
        public static void PlayRandomized(AudioSource source, AudioClip clip, float pitchMin = 0.92f, float pitchMax = 1.08f, float volume = 1f)
        {
            if (source == null || clip == null) return;
            source.pitch = Random.Range(pitchMin, pitchMax);
            source.PlayOneShot(clip, volume);
        }

        public static void PlayAtPointRandomized(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip == null) return;
            AudioSource.PlayClipAtPoint(clip, position, volume);
        }
    }
}
