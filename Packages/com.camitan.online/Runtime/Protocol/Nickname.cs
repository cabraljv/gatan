using System.Text;

namespace Camitan.Online
{
    /// <summary>
    /// Nickname rules shared by the entry screen and the server. Only plain Latin text is allowed: the game font covers
    /// it, and names are drawn by labels that would interpret markup.
    /// </summary>
    public static class Nickname
    {
        public const int MinLength = 2;
        public const int MaxLength = 16;
        private const char LastLatinLetter = '\u024F';

        /// <summary>Trims and collapses spaces, then checks length and characters.</summary>
        public static bool TryNormalize(string? input, out string nickname)
        {
            nickname = string.Empty;
            if (input == null) return false;
            var text = new StringBuilder();
            foreach (var character in input.Trim())
            {
                if (character == ' ')
                {
                    if (text[text.Length - 1] != ' ') text.Append(' ');
                    continue;
                }
                var allowed = character <= LastLatinLetter && char.IsLetterOrDigit(character) || character == '_' || character == '-' || character == '.';
                if (!allowed) return false;
                text.Append(character);
            }
            if (text.Length < MinLength || text.Length > MaxLength) return false;
            nickname = text.ToString();
            return true;
        }
    }
}
