using System.Collections.Generic;

namespace Camitan.Presentation.UI
{
    /// <summary>EN and PT-BR defaults for the main menu, new game, and options screens.</summary>
    public static class MenuStrings
    {
        public static UiStringSet Set { get; } = new UiStringSet("Menus", English(), Portuguese());

        private static Dictionary<string, string> English() => new Dictionary<string, string>
        {
        };

        private static Dictionary<string, string> Portuguese() => new Dictionary<string, string>
        {
        };
    }
}
