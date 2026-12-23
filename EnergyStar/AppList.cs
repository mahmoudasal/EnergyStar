using System.IO.Enumeration;

namespace EnergyStar
{
    // A user's list of app file names, which can contain the wildcards * and ?
    internal sealed class AppList(string setting)
    {
        private readonly HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        private string[] patterns = [];

        public bool IsEmpty => names.Count == 0;

        public string[] Names => names.Order(StringComparer.OrdinalIgnoreCase).ToArray();

        public bool Matches(string name)
        {
            if (names.Contains(name)) return true;

            foreach (var pattern in patterns)
            {
                if (FileSystemName.MatchesSimpleExpression(pattern, name)) return true;
            }
            return false;
        }

        public void Load(object? value)
        {
            names.Clear();
            if (value is string[] saved) names.UnionWith(saved.Select(Normalize).OfType<string>());
            FindPatterns();
        }

        public bool Set(string name, bool listed)
        {
            if (!(listed ? names.Add(name) : names.Remove(name))) return false;

            FindPatterns();
            Settings.Save(setting, names.ToArray());
            return true;
        }

        // Turns what the user typed into a file name or pattern, or null if it cannot be one
        public static string? Normalize(string text)
        {
            text = text.Trim();
            if (text.AsSpan().ContainsAny("\\/:\"<>|")) return null;

            var name = text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? text[..^4] : text;
            // Something like "*" would match everything
            if (name.Count(char.IsLetterOrDigit) < 2) return null;

            return name.Length == text.Length && !HasWildcard(text) ? text + ".exe" : text;
        }

        private void FindPatterns() => patterns = names.Where(HasWildcard).ToArray();

        private static bool HasWildcard(string name) => name.AsSpan().ContainsAny('*', '?');
    }
}
