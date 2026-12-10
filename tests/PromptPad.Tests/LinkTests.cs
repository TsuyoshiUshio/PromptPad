namespace PromptPad.Tests;

public class LinkTests
{
    [Theory]
    [InlineData("見て https://example.com/a?b=1 です", "https://example.com/a?b=1")]
    [InlineData("詳細はhttps://example.com/x。次へ", "https://example.com/x")]
    [InlineData("(see http://example.com/p).", "http://example.com/p")]
    [InlineData("https://en.wikipedia.org/wiki/Foo_(bar), ok", "https://en.wikipedia.org/wiki/Foo_(bar)")]
    [InlineData("HTTPS://EXAMPLE.COM", "https://example.com/")]
    public void Finds_the_url_under_every_character(string text, string expected)
    {
        var start = text.IndexOf("http", StringComparison.OrdinalIgnoreCase);
        var length = expected.TrimEnd('/').Length;
        for (var i = start; i < start + length; i++)
            Assert.Equal(expected, Links.At(text, i)?.AbsoluteUri);
    }

    [Theory]
    [InlineData("詳細はhttps://example.com/x。次へ", 0)]
    [InlineData("go https://example.com. next", 22)]
    [InlineData("go https://example.com. next", 2)]
    [InlineData("file:///C:/Windows/notepad.exe", 3)]
    [InlineData("javascript:alert(1)", 3)]
    [InlineData("\\\\server\\share\\x", 3)]
    [InlineData("https://", 3)]
    [InlineData("xhttp://a.com", 0)]
    [InlineData("", 0)]
    [InlineData("abc", 3)]
    public void Ignores_non_http_text(string text, int index) => Assert.Null(Links.At(text, index));
}
