#nullable enable
using UnityEngine;

namespace Camitan.Presentation.UI
{
    /// <summary>What the running platform offers, for controls that would do nothing there.</summary>
    internal static class PlatformFeatures
    {
        public static bool IsBrowser => Application.platform == RuntimePlatform.WebGLPlayer;

        /// <summary>A web page may only go fullscreen after a click, so there it starts as a page.</summary>
        public static bool StartsFullscreen => !IsBrowser;

        /// <summary>
        /// Unity has one default quality for all browsers, the mobile one. Computers get the full picture instead; the
        /// mobile tier renders below the screen's resolution and looks blurred and jagged there.
        /// </summary>
        public static bool PrefersFullQuality => IsBrowser && !Application.isMobilePlatform;

        /// <summary>A browser tab is closed by the player, never by the game.</summary>
        public static bool CanQuit => !IsBrowser;
    }
}
