#nullable enable
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using UnityEngine;
#endif

namespace Camitan.Presentation.UI
{
    /// <summary>
    /// Fullscreen on every platform. In a browser the page itself goes fullscreen, only in answer to a click, and the
    /// player can leave with Esc at any time, so the current state is always read from the browser.
    /// </summary>
    public static class FullscreenControl
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>False where the browser has no fullscreen for pages, such as on iPhones.</summary>
        public static bool IsAvailable => GatanFullscreenAvailable() != 0;
        public static bool IsFullscreen => GatanFullscreenActive() != 0;
        public static void Set(bool fullscreen) => GatanFullscreenSet(fullscreen ? 1 : 0);

        [DllImport("__Internal")] private static extern int GatanFullscreenAvailable();
        [DllImport("__Internal")] private static extern int GatanFullscreenActive();
        [DllImport("__Internal")] private static extern void GatanFullscreenSet(int fullscreen);
#else
        public static bool IsAvailable => true;
        public static bool IsFullscreen => Screen.fullScreen;
        public static void Set(bool fullscreen) => Screen.fullScreen = fullscreen;
#endif
    }
}
