using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PixelPort.Application;

// Small strict allowlist for demo-rich-text. Only fixed tags (and safe image URLs) survive;
// all user-supplied attributes are discarded. Not a general-purpose HTML parser.
public static partial class HtmlCleaner
{
    private static readonly HashSet<string> Tags = ["p", "h2", "h3", "h4", "strong", "em", "b", "i", "ul", "ol", "li", "blockquote", "br"];
    private static readonly Regex Tokens = new(@"<[^>]*>|[^<]+", RegexOptions.Compiled | RegexOptions.Singleline, TimeSpan.FromMilliseconds(250));
    private static readonly Regex Images = new("""^<img\s+[^>]*src\s*=\s*['"](?<url>[^'"]+)['"][^>]*>$""", RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(250));
    private static readonly Regex ScriptBlocks = new(@"<(script|style|iframe|object|svg)\b[^>]*>[\s\S]*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(250));

    public static string Clean(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        if (input.Length > 100_000) throw new AppException(400, "Rich text exceeds 100 KB.");
        var html = ScriptBlocks.Replace(input, "");
        var output = new StringBuilder(html.Length);
        foreach (Match token in Tokens.Matches(html))
        {
            var part = token.Value;
            if (!part.StartsWith('<')) { output.Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(part))); continue; }
            var img = Images.Match(part);
            if (img.Success)
            {
                var src = WebUtility.HtmlDecode(img.Groups["url"].Value);
                if (SafeImageUrl(src)) output.Append("<img alt=\"Illustration\" src=\"").Append(WebUtility.HtmlEncode(src)).Append("\" loading=\"lazy\" />");
                continue;
            }
            var tag = Regex.Match(part, @"^<\s*(/?)\s*([a-z0-9]+)\b[^>]*>$", RegexOptions.IgnoreCase);
            if (tag.Success && Tags.Contains(tag.Groups[2].Value.ToLowerInvariant()))
            {
                var name = tag.Groups[2].Value.ToLowerInvariant();
                output.Append(tag.Groups[1].Value == "/" ? $"</{name}>" : $"<{name}>");
            }
        }
        return output.ToString();
    }

    public static bool SafeImageUrl(string url) => url.StartsWith("/uploads/", StringComparison.Ordinal)
        || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0;
}
