using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using PixelPort.Application.Common.Errors;

namespace PixelPort.Application.Common.Security;

public static partial class HtmlCleaner
{
    private static readonly HashSet<string> Tags = ["p", "h2", "h3", "h4", "strong", "em", "b", "i", "ul", "ol", "li", "blockquote", "br"];
    private static readonly Regex Tokens = new(@"<[^>]*>|[^<]+", RegexOptions.Compiled | RegexOptions.Singleline, TimeSpan.FromMilliseconds(250));
    private static readonly Regex ScriptBlocks = new(@"<(script|style|iframe|object|svg)\b[^>]*>[\s\S]*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(250));

    public static string Clean(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "{}";
        if (input.Length > 100_000) throw new AppException(400, "Content exceeds 100 KB.");
        var html = ScriptBlocks.Replace(input, "");
        var output = new StringBuilder(html.Length);
        foreach (Match token in Tokens.Matches(html))
        {
            var part = token.Value;
            if (!part.StartsWith('<')) { output.Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(part))); continue; }
            var tag = Regex.Match(part, @"^<\s*(/?)\s*([a-z0-9]+)\b[^>]*>$", RegexOptions.IgnoreCase);
            if (tag.Success && Tags.Contains(tag.Groups[2].Value.ToLowerInvariant()))
            {
                var name = tag.Groups[2].Value.ToLowerInvariant();
                output.Append(tag.Groups[1].Value == "/" ? $"</{name}>" : $"<{name}>");
            }
        }
        return output.ToString();
    }
}