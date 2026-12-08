using UnityEngine;

namespace EdenFarm.Core
{
    /// <summary>
    /// Centralized development fallback configuration.
    /// Set any flag to false when re-enabling online authentication, leaderboard, or backend database sync.
    /// </summary>
    public static class DevFallbackConfig
    {
        /// <summary>
        /// When true, bypasses the Auth scene / backend login flow and goes directly to Lobby using a local guest session.
        /// </summary>
        public const bool DisableAuthentication = false;

        /// <summary>
        /// When true, hides the Leaderboard UI & button in Lobby and skips leaderboard API requests.
        /// </summary>
        public const bool DisableLeaderboard = false;

        /// <summary>
        /// When true, skips all backend database HTTP requests (AuthNetworkClient, ScoreNetworkClient, MatchScoreTracker)
        /// and falls back to local/in-memory handling.
        /// </summary>
        public const bool DisableDatabase = false;

        public static void LogFallback(string system, string detail)
        {
            Debug.Log($"<color=#FFA726>[DevFallback:{system}]</color> {detail}");
        }
    }
}
