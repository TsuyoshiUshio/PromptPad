namespace PromptPad;

static class Links
{
    public static Uri? At(string text, int index)
    {
        if (index < 0 || index >= text.Length || !IsUrlChar(text[index])) return null;
        var start = index;
        while (start > 0 && IsUrlChar(text[start - 1])) start--;
        var end = index + 1;
        while (end < text.Length && IsUrlChar(text[end])) end++;

        var token = text[start..end];
        var offset = index - start;
        var scheme = -1;
        for (var i = token.IndexOf("http", StringComparison.OrdinalIgnoreCase); i >= 0 && i <= offset; i = token.IndexOf("http", i + 1, StringComparison.OrdinalIgnoreCase))
        {
            if (token.AsSpan(i).StartsWith("http://", StringComparison.OrdinalIgnoreCase) || token.AsSpan(i).StartsWith("https://", StringComparison.OrdinalIgnoreCase)) scheme = i;
        }
        if (scheme < 0) return null;
        var candidate = token[scheme..].TrimEnd('.', ',', ';', ':', '!', '?', '\'', '"');
        if (candidate.EndsWith(')') && !candidate.Contains('(')) candidate = candidate[..^1];
        if (offset >= scheme + candidate.Length) return null;

        return Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.Host.Length > 0 ? uri : null;
    }

    static bool IsUrlChar(char c) => c is > ' ' and < '\x7F' and not ('<' or '>' or '"' or '`' or '{' or '}' or '|' or '\\' or '^');
}
