using System.Globalization;
using System.Resources;
using System.Windows.Markup;

namespace PromptPad;

public static class Loc
{
    static readonly ResourceManager Resources = new("PromptPad.Strings", typeof(Loc).Assembly);

    public static string Get(string key, CultureInfo? culture = null) =>
        Resources.GetString(key, culture ?? CultureInfo.CurrentUICulture) ?? key;

    public static string Format(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);

    /// <summary>"" follows the Windows display language; unsupported languages fall back to English via the neutral resources.</summary>
    public static void Apply(string language)
    {
        if (language.Length == 0) return;
        var culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }
}

[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.Get(key);
}
