using System.Globalization;
using QuickPalette.Core.Catalog;
using QuickPalette.Core.Usage;

namespace QuickPalette.Core.Search;

public enum SearchTier
{
    None = 0,
    Subsequence = 1,
    Substring = 2,
    Initials = 3,
    Prefix = 4,
    Exact = 5,
    Recent = 6,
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
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var candidates = new List<SearchResult>(Math.Min(items.Count, 64));

        foreach (var item in items)
        {
            if (item is null || !item.Enabled || string.IsNullOrWhiteSpace(item.Name))
            {
                continue;
            }

            var nameLower = item.Name.ToLowerInvariant();
            var aliasesLower = LowerNonEmpty(item.Aliases);
            var keywordsLower = LowerNonEmpty(item.Keywords);

            var score = 0;
            var overallTier = SearchTier.Exact;
            var matchedAll = true;
            var highlight = new HashSet<int>();

            foreach (var rawToken in tokens)
            {
                var token = rawToken.ToLowerInvariant();
                var best = MatchField(nameLower, token);
                if (best is not null)
                {
                    best = best.Value with { Score = best.Value.Score + NameWeight };
                }

                foreach (var alias in aliasesLower)
                {
                    Consider(MatchField(alias, token), AliasWeight, ref best);
                }

                foreach (var keyword in keywordsLower)
                {
                    Consider(MatchField(keyword, token), KeywordWeight, ref best);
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

                var nameMatch = MatchField(nameLower, token);
                if (nameMatch is not null)
                {
                    foreach (var index in nameMatch.Value.Indices)
                    {
                        highlight.Add(index);
                    }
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

    private static string[] LowerNonEmpty(List<string>? values)
    {
        if (values is null || values.Count == 0)
        {
            return [];
        }

        var result = new List<string>(values.Count);
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                result.Add(value.ToLowerInvariant());
            }
        }

        return result.ToArray();
    }

    private static void Consider(FieldMatch? candidate, int fieldWeight, ref FieldMatch? best)
    {
        if (candidate is null)
        {
            return;
        }

        var weighted = candidate.Value with { Score = candidate.Value.Score + fieldWeight };
        if (best is null
            || weighted.Tier > best.Value.Tier
            || (weighted.Tier == best.Value.Tier && weighted.Score > best.Value.Score))
        {
            best = weighted;
        }
    }

    private static FieldMatch? MatchField(string field, string token)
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

        return MatchSubsequence(field, token);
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
}
