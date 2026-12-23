#nullable enable
using UnityEngine;

namespace Camitan.Presentation.UI
{
    /// <summary>What the running platform offers, for controls that would do nothing there.</summary>
    internal static class PlatformFeatures
    {
        /// <summary>A web page may only go fullscreen after a click, so there it starts as a page.</summary>
        public static bool StartsFullscreen => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>A browser tab is closed by the player, never by the game.</summary>
        public static bool CanQuit => Application.platform != RuntimePlatform.WebGLPlayer;
    }
}
