using System.Text;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Usage;

namespace QuickPalette.Core.Search;

public enum SearchTier
{
    None = 0,
    Typo = 1,
    Subsequence = 2,
    Substring = 3,
    Initials = 4,
    Prefix = 5,
    Exact = 6,
    Recent = 7,
}

public sealed record SearchResult(
    CatalogItem Item,
    SearchTier Tier,
    int Score,
    IReadOnlyList<int> MatchedIndices);

/// <summary>In-memory fuzzy matcher. Tier dominates usage boost; boost only orders equal tiers.</summary>
public sealed class SearchEngine
{
    private const int NameWeight = 30;
    private const int AliasWeight = 20;
    private const int KeywordWeight = 10;
    private const int ParentFolderWeight = 5;

    private const string LatinLayoutKeys = "qwertyuiop[]asdfghjkl;'zxcvbnm,./`";
    private const string UkrainianLayoutKeys = "йцукенгшщзхїфівапролджєячсмитьбю.ґ";

    private static readonly Dictionary<char, char> LatinToUkrainian = BuildKeyMap(LatinLayoutKeys, UkrainianLayoutKeys);
    private static readonly Dictionary<char, char> UkrainianToLatin = BuildKeyMap(UkrainianLayoutKeys, LatinLayoutKeys);

    public IReadOnlyList<SearchResult> Search(
        IReadOnlyList<CatalogItem> items,
        string? query,
        UsageData usage,
        int limit = 9,
        DateTimeOffset? now = null)
    {
        if (items is null || items.Count == 0 || limit <= 0)
        {
            return [];
        }

        var text = (query ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return SearchEmpty(items, usage, limit);
        }

        var moment = now ?? DateTimeOffset.UtcNow;

        var direct = SearchCore(items, text, usage, limit, moment, transliterateFields: false, allowTypos: false);
        if (IsStrong(direct))
        {
            return direct;
        }

        var best = direct;

        if (TryMapLayout(text, out var layoutText))
        {
            Consider(ref best, SearchCore(
                items, layoutText, usage, limit, moment, transliterateFields: false, allowTypos: false));
        }

        var latinOnly = IsLatinOnly(text);
        if (latinOnly)
        {
            Consider(ref best, SearchCore(
                items, text, usage, limit, moment, transliterateFields: true, allowTypos: false));
        }

        if (best.Count == 0)
        {
            Consider(ref best, SearchCore(
                items, text, usage, limit, moment, transliterateFields: latinOnly, allowTypos: true));
        }

        return best;
    }

    private static bool IsStrong(IReadOnlyList<SearchResult> results) =>
        results.Count > 0 && results[0].Tier >= SearchTier.Substring;

    private static void Consider(ref List<SearchResult> best, List<SearchResult> candidate)
    {
        if (candidate.Count > 0 && (best.Count == 0 || candidate[0].Tier > best[0].Tier))
        {
            best = candidate;
        }
    }

    private static List<SearchResult> SearchCore(
        IReadOnlyList<CatalogItem> items,
        string text,
        UsageData usage,
        int limit,
        DateTimeOffset moment,
        bool transliterateFields,
        bool allowTypos)
    {
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var lowerTokens = new string[tokens.Length];
        for (var i = 0; i < tokens.Length; i++)
        {
            lowerTokens[i] = tokens[i].ToLowerInvariant();
        }

        var candidates = new List<SearchResult>(Math.Min(items.Count, 64));

        foreach (var item in items)
        {
            if (item is null || !item.Enabled || string.IsNullOrWhiteSpace(item.Name))
            {
                continue;
            }

            var fields = BuildFields(item, transliterateFields);
            var score = 0;
            var overallTier = SearchTier.Exact;
            var matchedAll = true;
            var highlight = new HashSet<int>();

            foreach (var token in lowerTokens)
            {
                FieldMatch? best = null;

                foreach (var field in fields)
                {
                    var match = MatchField(field.Text, token, allowTypos);
                    if (match is null)
                    {
                        continue;
                    }

                    var weighted = match.Value with { Score = match.Value.Score + field.Weight };
                    if (best is null
                        || weighted.Tier > best.Value.Tier
                        || (weighted.Tier == best.Value.Tier && weighted.Score > best.Value.Score))
                    {
                        best = weighted;
                    }

                    if (field.Highlight)
                    {
                        foreach (var index in match.Value.Indices)
                        {
                            highlight.Add(index);
                        }
                    }
                }

                if (best is null)
                {
                    matchedAll = false;
                    break;
                }

                score += best.Value.Score;
                if (best.Value.Tier < overallTier)
                {
                    overallTier = best.Value.Tier;
                }
            }

            if (!matchedAll)
            {
                continue;
            }

            score += UsageBoost(item.Id, usage, moment);
            candidates.Add(new SearchResult(item, overallTier, score, highlight.OrderBy(i => i).ToArray()));
        }

        return candidates
            .OrderByDescending(r => r.Tier)
            .ThenByDescending(r => r.Score)
            .ThenBy(r => r.Item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(limit)
            .ToList();
    }

    private static List<SearchField> BuildFields(CatalogItem item, bool transliterateFields)
    {
        var fields = new List<SearchField>(8);
        AddField(fields, item.Name, NameWeight, highlight: !transliterateFields, transliterateFields);
        AddValues(fields, item.Aliases, AliasWeight, transliterateFields);
        AddValues(fields, item.Keywords, KeywordWeight, transliterateFields);

        if (item.Kind == ItemKind.File)
        {
            AddField(
                fields,
                GetParentFolderName(item.Target),
                ParentFolderWeight,
                highlight: false,
                transliterateFields);
        }

        return fields;
    }

    private static void AddValues(
        List<SearchField> fields,
        List<string>? values,
        int weight,
        bool transliterateFields)
    {
        if (values is null || values.Count == 0)
        {
            return;
        }

        foreach (var value in values)
        {
            AddField(fields, value, weight, highlight: false, transliterateFields);
        }
    }

    private static void AddField(
        List<SearchField> fields,
        string? value,
        int weight,
        bool highlight,
        bool transliterateFields)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var lower = value.ToLowerInvariant();
        fields.Add(new SearchField(lower, weight, highlight));

        if (!transliterateFields || !ContainsCyrillic(lower))
        {
            return;
        }

        foreach (var variant in TransliterateVariants(lower))
        {
            fields.Add(new SearchField(variant, weight, Highlight: false));
        }
    }

    private static string? GetParentFolderName(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return null;
        }

        var trimmed = target.TrimEnd('\\', '/');
        var lastSeparator = trimmed.LastIndexOfAny(['\\', '/']);
        if (lastSeparator <= 0)
        {
            return null;
        }

        var start = trimmed.LastIndexOfAny(['\\', '/'], lastSeparator - 1) + 1;
        var name = trimmed[start..lastSeparator];
        return name.Length == 0 ? null : name;
    }

    private static IReadOnlyList<SearchResult> SearchEmpty(IReadOnlyList<CatalogItem> items, UsageData usage, int limit)
    {
        return items
            .Where(item => item is not null && item.Enabled && !string.IsNullOrWhiteSpace(item.Name))
            .Select(item => new { Item = item, Entry = usage.Get(item.Id) })
            .OrderByDescending(x => x.Entry?.Count ?? 0)
            .ThenByDescending(x => x.Entry?.LastUsedUtc ?? DateTimeOffset.MinValue)
            .ThenBy(x => x.Item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(limit)
            .Select(x => new SearchResult(x.Item, SearchTier.Recent, x.Entry?.Count ?? 0, []))
            .ToList();
    }

    private static FieldMatch? MatchField(string field, string token, bool allowTypos)
    {
        if (field.Length == 0 || token.Length == 0)
        {
            return null;
        }

        if (field.Length == token.Length && string.Equals(field, token, StringComparison.Ordinal))
        {
            return new FieldMatch(SearchTier.Exact, 900, AllIndices(token.Length));
        }

        if (field.StartsWith(token, StringComparison.Ordinal))
        {
            return new FieldMatch(SearchTier.Prefix, 700, AllIndices(token.Length));
        }

        if (TryMatchWordStart(field, token, out var wordIndices))
        {
            return new FieldMatch(SearchTier.Initials, 600, wordIndices);
        }

        var substringAt = field.IndexOf(token, StringComparison.Ordinal);
        if (substringAt >= 0)
        {
            return new FieldMatch(SearchTier.Substring, 400, RangeIndices(substringAt, token.Length));
        }

        var subsequence = MatchSubsequence(field, token);
        if (subsequence is not null || !allowTypos)
        {
            return subsequence;
        }

        return MatchTypo(field, token);
    }

    private static bool TryMatchWordStart(string field, string token, out int[] indices)
    {
        var starts = new List<int>(6);
        for (var i = 0; i < field.Length; i++)
        {
            if (IsWordChar(field[i]) && (i == 0 || !IsWordChar(field[i - 1])))
            {
                starts.Add(i);
            }
        }

        foreach (var start in starts)
        {
            var end = start;
            while (end < field.Length && IsWordChar(field[end]))
            {
                end++;
            }

            if (end - start >= token.Length
                && field.AsSpan(start, token.Length).SequenceEqual(token.AsSpan()))
            {
                indices = RangeIndices(start, token.Length);
                return true;
            }
        }

        if (starts.Count >= token.Length)
        {
            var matched = true;
            for (var i = 0; i < token.Length; i++)
            {
                if (char.ToLowerInvariant(field[starts[i]]) != token[i])
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                indices = starts.Take(token.Length).ToArray();
                return true;
            }
        }

        indices = [];
        return false;
    }

    private static FieldMatch? MatchSubsequence(string field, string token)
    {
        var indices = new int[token.Length];
        var tokenIndex = 0;
        var first = -1;
        var last = -1;

        for (var fieldIndex = 0; fieldIndex < field.Length && tokenIndex < token.Length; fieldIndex++)
        {
            if (field[fieldIndex] == token[tokenIndex])
            {
                if (first < 0)
                {
                    first = fieldIndex;
                }

                last = fieldIndex;
                indices[tokenIndex++] = fieldIndex;
            }
        }

        if (tokenIndex < token.Length)
        {
            return null;
        }

        var span = last - first + 1;
        var gaps = Math.Max(0, span - token.Length);
        var quality = 200 + Math.Max(0, 50 - gaps * 5);
        return new FieldMatch(SearchTier.Subsequence, quality, indices);
    }

    private static FieldMatch? MatchTypo(string field, string token)
    {
        var maxDistance = token.Length switch
        {
            >= 8 => 2,
            >= 4 => 1,
            _ => 0,
        };

        if (maxDistance == 0)
        {
            return null;
        }

        var bestDistance = int.MaxValue;
        var bestStart = -1;
        var bestLength = 0;

        var index = 0;
        while (index < field.Length)
        {
            while (index < field.Length && !IsWordChar(field[index]))
            {
                index++;
            }

            var start = index;
            while (index < field.Length && IsWordChar(field[index]))
            {
                index++;
            }

            var length = index - start;
            if (length == 0 || Math.Abs(length - token.Length) > maxDistance)
            {
                continue;
            }

            var distance = DamerauLevenshtein(field.AsSpan(start, length), token);
            if (distance <= maxDistance && distance < bestDistance)
            {
                bestDistance = distance;
                bestStart = start;
                bestLength = length;
                if (distance == 0)
                {
                    break;
                }
            }
        }

        if (bestStart < 0)
        {
            return null;
        }

        var score = 150 - (bestDistance * 30);
        return new FieldMatch(SearchTier.Typo, score, RangeIndices(bestStart, bestLength));
    }

    private static int DamerauLevenshtein(ReadOnlySpan<char> left, string right)
    {
        var m = right.Length;
        var row0 = new int[m + 1];
        var row1 = new int[m + 1];
        var row2 = new int[m + 1];

        for (var j = 0; j <= m; j++)
        {
            row1[j] = j;
        }

        for (var i = 1; i <= left.Length; i++)
        {
            row2[0] = i;
            for (var j = 1; j <= m; j++)
            {
                var cost = left[i - 1] == right[j - 1] ? 0 : 1;
                var value = Math.Min(Math.Min(row1[j] + 1, row2[j - 1] + 1), row1[j - 1] + cost);

                if (i > 1 && j > 1 && left[i - 1] == right[j - 2] && left[i - 2] == right[j - 1])
                {
                    value = Math.Min(value, row0[j - 2] + cost);
                }

                row2[j] = value;
            }

            (row0, row1, row2) = (row1, row2, row0);
        }

        return row1[m];
    }

    private static bool TryMapLayout(string text, out string mapped)
    {
        var hasLatin = false;
        var hasCyrillic = false;
        foreach (var c in text)
        {
            if (IsLatinLetter(c))
            {
                hasLatin = true;
            }
            else if (IsCyrillicLetter(c))
            {
                hasCyrillic = true;
            }
        }

        if (hasLatin == hasCyrillic)
        {
            mapped = string.Empty;
            return false;
        }

        var source = hasLatin ? LatinToUkrainian : UkrainianToLatin;
        var builder = new StringBuilder(text.Length);
        foreach (var original in text)
        {
            var c = char.ToLowerInvariant(original);
            builder.Append(source.TryGetValue(c, out var replacement) ? replacement : c);
        }

        mapped = builder.ToString();
        return !string.Equals(mapped, text, StringComparison.Ordinal);
    }

    private static bool IsLatinOnly(string text)
    {
        var hasLatin = false;
        foreach (var c in text)
        {
            if (IsCyrillicLetter(c))
            {
                return false;
            }

            if (IsLatinLetter(c))
            {
                hasLatin = true;
            }
        }

        return hasLatin;
    }

    private static bool IsLatinLetter(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private static bool IsCyrillicLetter(char c)
    {
        var lower = char.ToLowerInvariant(c);
        return lower is >= 'а' and <= 'я' or 'і' or 'ї' or 'є' or 'ґ';
    }

    private static bool ContainsCyrillic(string text)
    {
        foreach (var c in text)
        {
            if (IsCyrillicLetter(c))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<string> TransliterateVariants(string value)
    {
        var simple = Transliterate(value, useDigraphs: false);
        var digraph = Transliterate(value, useDigraphs: true);
        return string.Equals(simple, digraph, StringComparison.Ordinal)
            ? [simple]
            : [simple, digraph];
    }

    private static string Transliterate(string value, bool useDigraphs)
    {
        var builder = new StringBuilder(value.Length + 8);
        foreach (var c in value)
        {
            switch (c)
            {
                case 'а': builder.Append('a'); break;
                case 'б': builder.Append('b'); break;
                case 'в': builder.Append('v'); break;
                case 'г': builder.Append('h'); break;
                case 'ґ': builder.Append('g'); break;
                case 'д': builder.Append('d'); break;
                case 'е': builder.Append('e'); break;
                case 'є': builder.Append(useDigraphs ? "ye" : "e"); break;
                case 'ж': builder.Append("zh"); break;
                case 'з': builder.Append('z'); break;
                case 'и': builder.Append('y'); break;
                case 'і': builder.Append('i'); break;
                case 'ї': builder.Append(useDigraphs ? "yi" : "i"); break;
                case 'й': builder.Append(useDigraphs ? "y" : "i"); break;
                case 'к': builder.Append('k'); break;
                case 'л': builder.Append('l'); break;
                case 'м': builder.Append('m'); break;
                case 'н': builder.Append('n'); break;
                case 'о': builder.Append('o'); break;
                case 'п': builder.Append('p'); break;
                case 'р': builder.Append('r'); break;
                case 'с': builder.Append('s'); break;
                case 'т': builder.Append('t'); break;
                case 'у': builder.Append('u'); break;
                case 'ф': builder.Append('f'); break;
                case 'х': builder.Append(useDigraphs ? "kh" : "h"); break;
                case 'ц': builder.Append(useDigraphs ? "ts" : "c"); break;
                case 'ч': builder.Append("ch"); break;
                case 'ш': builder.Append("sh"); break;
                case 'щ': builder.Append("shch"); break;
                case 'ь': break;
                case 'ю': builder.Append(useDigraphs ? "yu" : "u"); break;
                case 'я': builder.Append(useDigraphs ? "ya" : "a"); break;
                case '\'':
                case '’':
                case 'ʼ':
                    break;
                default: builder.Append(c); break;
            }
        }

        return builder.ToString();
    }

    private static Dictionary<char, char> BuildKeyMap(string from, string to)
    {
        if (from.Length != to.Length)
        {
            throw new InvalidOperationException("Keyboard layout maps must have equal length.");
        }

        var map = new Dictionary<char, char>(from.Length);
        for (var i = 0; i < from.Length; i++)
        {
            map[from[i]] = to[i];
        }

        return map;
    }

    private static int UsageBoost(string id, UsageData usage, DateTimeOffset now)
    {
        var entry = usage.Get(id);
        if (entry is null)
        {
            return 0;
        }

        var countPart = Math.Min(4, (int)Math.Round(Math.Log(1 + entry.Count) * 1.5, MidpointRounding.AwayFromZero));
        var ageDays = (now - entry.LastUsedUtc).TotalDays;
        var recencyPart = ageDays <= 1 ? 4 : ageDays <= 7 ? 3 : ageDays <= 30 ? 2 : 0;
        return countPart + recencyPart;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c);

    private static int[] AllIndices(int length) => RangeIndices(0, length);

    private static int[] RangeIndices(int start, int length)
    {
        var result = new int[length];
        for (var i = 0; i < length; i++)
        {
            result[i] = start + i;
        }

        return result;
    }

    private readonly record struct FieldMatch(SearchTier Tier, int Score, int[] Indices);

    private readonly record struct SearchField(string Text, int Weight, bool Highlight);
}
