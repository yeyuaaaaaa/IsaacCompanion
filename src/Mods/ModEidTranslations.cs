using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed class ModEidTranslations
{
    internal sealed class Text
    {
        public string Name, Effect;
    }
    sealed class Translation
    {
        public Text Text;
        public string Folder;
    }
    sealed class Token
    {
        public string Value;
        public bool Literal;
    }
    static readonly Regex LuaTokens = new Regex(
        @"(?<comment>--\[(?<commentEq>=*)\[.*?\]\k<commentEq>\]|--[^\r\n]*)|(?<long>\[(?<stringEq>=*)\[(?<body>.*?)\]\k<stringEq>\])|(?<quoted>""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*')|(?<code>[a-zA-Z_][a-zA-Z_0-9]*|[0-9]+|[^\s])",
        RegexOptions.Singleline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    readonly Dictionary<string, List<Translation>> named = new Dictionary<string, List<Translation>>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Translation>> numbered = new Dictionary<string, List<Translation>>(StringComparer.OrdinalIgnoreCase);

    public void Scan(IEnumerable<string> enabled)
    {
        const long limit = 48 * 1024 * 1024;
        long budget = limit;
        foreach (string mod in enabled)
        {
            int files = 0;
            foreach (string file in Scripts(mod, 0).Take(1800))
            {
                if (++files > 1800 || budget <= 0) break;
                try
                {
                    long size = new FileInfo(file).Length;
                    if (size <= 0 || size > 1024 * 1024 || size > budget) continue;
                    budget -= size;
                    string lua = File.ReadAllText(file);
                    bool chineseFolder = Path.GetFileNameWithoutExtension(file).Equals("zh_cn", StringComparison.OrdinalIgnoreCase) ||
                        file.Split(Path.DirectorySeparatorChar).Any(part => part.Equals("zh_cn", StringComparison.OrdinalIgnoreCase));
                    if (!ModFileIndex.Chinese(lua) || (!chineseFolder && lua.IndexOf("addCollectible", StringComparison.Ordinal) < 0 && lua.IndexOf("addTrinket", StringComparison.Ordinal) < 0)) continue;
                    Parse(lua, Path.GetFileName(mod), chineseFolder);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (RegexMatchTimeoutException) { }
            }
            if (budget <= 0) break;
        }
    }

    static IEnumerable<string> Scripts(string folder, int depth)
    {
        if (depth > 9) yield break;
        string[] files;
        try { files = Directory.EnumerateFiles(folder, "*.lua").Take(512).Where(ModFileIndex.SafePath).ToArray(); }
        catch (IOException) { yield break; }
        catch (UnauthorizedAccessException) { yield break; }
        foreach (string file in files) yield return file;
        foreach (string child in ModFileIndex.Directories(folder, 256).OrderByDescending(path => Path.GetFileName(path).Equals("zh_cn", StringComparison.OrdinalIgnoreCase)))
            foreach (string file in Scripts(child, depth + 1)) yield return file;
    }

    void Parse(string lua, string folder, bool chineseFolder)
    {
        var tokens = LuaTokens.Matches(lua).Cast<Match>().Where(match => !match.Groups["comment"].Success).Select(match => {
            if (match.Groups["long"].Success) return new Token { Literal = true, Value = match.Groups["body"].Value.TrimStart('\r', '\n') };
            if (match.Groups["quoted"].Success) return new Token { Literal = true, Value = Unquote(match.Value) };
            return new Token { Value = match.Value };
        }).ToList();
        if (chineseFolder) ReadDescriptionTables(tokens, folder);
        var bindings = new Dictionary<string, Tuple<int, string>>(StringComparer.Ordinal);
        for (int i = 0; i < tokens.Count; i++)
        {
            if (Code(tokens, i, "=") && i > 0)
            {
                int lookupKind = 0;
                string target = Lookup(tokens, i + 1, lookupKind);
                if (target == null) target = Lookup(tokens, i + 1, lookupKind = 1);
                if (target != null)
                {
                    int start = i - 1;
                    while (start > 1 && Code(tokens, start - 1, ".") && !tokens[start - 2].Literal) start -= 2;
                    string alias = Identifier(tokens.GetRange(start, i - start));
                    if (alias != null) bindings[alias] = Tuple.Create(lookupKind, target);
                }
            }
            if (!Code(tokens, i, "EID") || !(Code(tokens, i + 1, ":") || Code(tokens, i + 1, ".")) || !Code(tokens, i + 3, "(")) continue;
            int kind = Code(tokens, i + 2, "addCollectible") ? 0 : Code(tokens, i + 2, "addTrinket") ? 1 : -1;
            if (kind < 0) continue;
            var args = Arguments(tokens, i + 4);
            if (args.Count < 2) continue;
            string description = Literal(args[1]);
            string title = args.Count > 2 ? Literal(args[2]) : null;
            string language = args.Count > 3 ? Literal(args[3]) : null;
            bool chineseLanguage = language != null && (language.Equals("zh_cn", StringComparison.OrdinalIgnoreCase) || language.Equals("zh_tw", StringComparison.OrdinalIgnoreCase));
            if (!chineseLanguage && !chineseFolder && !ModFileIndex.Chinese(description) && !ModFileIndex.Chinese(title)) continue;
            var text = new Text { Name = ModFileIndex.Chinese(title) ? Bound(title, 256) : null, Effect = ModFileIndex.Chinese(description) ? Bound(description, 2048) : null };
            if (text.Name == null && text.Effect == null) continue;
            var translation = new Translation { Text = text, Folder = folder };
            var item = args[0];
            string name = Lookup(item, 0, kind) ?? Literal(item);
            string reference = Identifier(item);
            Tuple<int, string> targetBinding;
            if (name == null && reference != null && bindings.TryGetValue(reference, out targetBinding) && targetBinding.Item1 == kind) name = targetBinding.Item2;
            int id;
            if (!String.IsNullOrWhiteSpace(name)) Add(named, kind + ":" + name.Trim(), translation);
            else if (item.Count == 1 && !item[0].Literal && Int32.TryParse(item[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out id))
                Add(numbered, kind + ":" + id, translation);
        }
    }

    void ReadDescriptionTables(List<Token> tokens, string folder)
    {
        // EID's zh_cn data files use collectibles/trinkets dictionaries with {id, name, description} rows.
        for (int i = 0; i + 3 < tokens.Count; i++)
        {
            int kind = Code(tokens, i, "collectibles") ? 0 : Code(tokens, i, "trinkets") ? 1 : -1;
            if (kind < 0 || !Code(tokens, i + 1, "=") || !Code(tokens, i + 2, "{")) continue;
            int depth = 1;
            for (int row = i + 3; row < tokens.Count && depth > 0; row++)
            {
                if (depth == 1 && Code(tokens, row, "[") && Code(tokens, row + 2, "]") && Code(tokens, row + 3, "=") && Code(tokens, row + 4, "{"))
                {
                    var fields = Arguments(tokens, row + 5, "}");
                    if (fields.Count >= 3)
                    {
                        string name = Literal(fields[1]), effect = Literal(fields[2]);
                        if (ModFileIndex.Chinese(name) || ModFileIndex.Chinese(effect))
                        {
                            var translation = new Translation { Folder = folder, Text = new Text {
                                Name = ModFileIndex.Chinese(name) ? Bound(name, 256) : null,
                                Effect = ModFileIndex.Chinese(effect) ? Bound(effect, 2048) : null } };
                            var key = tokens[row + 1];
                            int id;
                            if (Int32.TryParse(key.Value, NumberStyles.None, CultureInfo.InvariantCulture, out id))
                                Add(numbered, kind + ":" + id, translation);
                            else if (key.Literal) Add(named, kind + ":" + key.Value, translation);
                        }
                    }
                }
                if (Code(tokens, row, "{")) depth++;
                if (Code(tokens, row, "}")) depth--;
            }
        }
    }

    static string Bound(string text, int length) { return text.Length > length ? text.Substring(0, length) : text; }
    static bool Code(IList<Token> tokens, int i, string value) { return i < tokens.Count && !tokens[i].Literal && tokens[i].Value == value; }
    static string Lookup(IList<Token> tokens, int start, int kind)
    {
        if (start + 5 >= tokens.Count || !Code(tokens, start, "Isaac") || !Code(tokens, start + 1, ".") ||
            !(Code(tokens, start + 2, kind == 0 ? "GetItemIdByName" : "GetTrinketIdByName")) || !Code(tokens, start + 3, "(") ||
            !tokens[start + 4].Literal || !Code(tokens, start + 5, ")")) return null;
        return tokens[start + 4].Value;
    }

    static string Unquote(string literal)
    {
        return Regex.Replace(literal.Substring(1, literal.Length - 2), @"\\(\d{1,3}|x[0-9a-fA-F]{2}|.)", match => {
            string escape = match.Groups[1].Value;
            if (escape == "n") return "\n";
            if (escape == "r") return "\r";
            if (escape == "t") return "\t";
            return escape;
        });
    }

    static string Literal(List<Token> tokens)
    {
        if (tokens.Count == 0) return null;
        int i = 0;
        var text = new System.Text.StringBuilder();
        while (i < tokens.Count)
        {
            if (!tokens[i].Literal) return null;
            text.Append(tokens[i++].Value);
            if (i == tokens.Count) return text.ToString();
            if (!Code(tokens, i, ".") || !Code(tokens, i + 1, ".")) return null;
            i += 2;
        }
        return null;
    }

    static string Identifier(List<Token> tokens)
    {
        if (tokens.Count == 0 || tokens.Count % 2 == 0) return null;
        for (int i = 0; i < tokens.Count; i++)
            if (i % 2 == 0 ? tokens[i].Literal || !(tokens[i].Value[0] == '_' || Char.IsLetter(tokens[i].Value[0])) : !Code(tokens, i, ".")) return null;
        return String.Concat(tokens.Select(token => token.Value));
    }

    static List<List<Token>> Arguments(IList<Token> tokens, int start, string closing = ")")
    {
        var parts = new List<List<Token>>();
        var part = new List<Token>();
        int depth = 0;
        for (int i = start; i < tokens.Count && i - start < 200 && parts.Count < 8; i++)
        {
            if (depth == 0 && Code(tokens, i, closing)) { parts.Add(part); return parts; }
            if (depth == 0 && Code(tokens, i, ",")) { parts.Add(part); part = new List<Token>(); continue; }
            if (Code(tokens, i, "(") || Code(tokens, i, "{") || Code(tokens, i, "[")) depth++;
            if (Code(tokens, i, ")") || Code(tokens, i, "}") || Code(tokens, i, "]")) depth--;
            part.Add(tokens[i]);
        }
        return new List<List<Token>>();
    }

    static void Add(Dictionary<string, List<Translation>> index, string key, Translation translation)
    {
        List<Translation> candidates;
        if (!index.TryGetValue(key, out candidates)) index[key] = candidates = new List<Translation>();
        if (candidates.Count < 64) candidates.Add(translation);
    }

    public Text Find(int kind, int id, string name, string owner, bool uniqueName)
    {
        List<Translation> candidates;
        string ownerKey = owner ?? "";
        if (named.TryGetValue(kind + ":" + name, out candidates))
        {
            var local = candidates.Where(item => item.Folder.Equals(ownerKey, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (local.Length > 0) return Merge(local);
            if (uniqueName) return Merge(candidates);
        }
        // Numeric IDs in a separate translation pack can shift when other mods are enabled.
        if (owner != null && numbered.TryGetValue(kind + ":" + id, out candidates))
            return Merge(candidates.Where(item => item.Folder.Equals(owner, StringComparison.OrdinalIgnoreCase)));
        return null;
    }

    static Text Merge(IEnumerable<Translation> candidates)
    {
        var values = candidates.Select(candidate => candidate.Text).ToArray();
        var names = values.Select(text => text.Name).Where(value => value != null).Distinct().Take(2).ToArray();
        var effects = values.Select(text => text.Effect).Where(value => value != null).Distinct().Take(2).ToArray();
        if (names.Length != 1 && effects.Length != 1) return null;
        return new Text { Name = names.Length == 1 ? names[0] : null, Effect = effects.Length == 1 ? effects[0] : null };
    }
}
