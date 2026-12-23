using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Seramik.Application.Common.Security;

public static partial class MarkdownSanitizer
{
    private static readonly Regex BoldRegex = MyBoldRegex();
    private static readonly Regex ItalicRegex = MyItalicRegex();
    private static readonly Regex LinkRegex = MyLinkRegex();

    public static string SanitizePlainText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        return input.Trim()
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }

    public static string RenderSafeHtml(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return string.Empty;

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var sb = new StringBuilder();
        var inList = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line))
            {
                if (inList)
                {
                    sb.AppendLine("</ul>");
                    inList = false;
                }
                continue;
            }

            if (line.StartsWith("- ") || line.StartsWith("* "))
            {
                if (!inList)
                {
                    sb.AppendLine("<ul>");
                    inList = true;
                }
                sb.Append("<li>").Append(FormatInline(line[2..])).AppendLine("</li>");
                continue;
            }

            if (inList)
            {
                sb.AppendLine("</ul>");
                inList = false;
            }

            if (line.StartsWith("### "))
                sb.Append("<h3>").Append(FormatInline(line[4..])).AppendLine("</h3>");
            else if (line.StartsWith("## "))
                sb.Append("<h2>").Append(FormatInline(line[3..])).AppendLine("</h2>");
            else if (line.StartsWith("# "))
                sb.Append("<h1>").Append(FormatInline(line[2..])).AppendLine("</h1>");
            else
                sb.Append("<p>").Append(FormatInline(line)).AppendLine("</p>");
        }

        if (inList) sb.AppendLine("</ul>");
        return sb.ToString();
    }

    private static string FormatInline(string text)
    {
        var encoded = WebUtility.HtmlEncode(text);
        encoded = LinkRegex.Replace(encoded, m =>
        {
            var label = m.Groups[1].Value;
            var url = WebUtility.HtmlDecode(m.Groups[2].Value).Trim();
            if (!IsSafeUrl(url)) return label;
            var safeUrl = WebUtility.HtmlEncode(url);
            return $"<a href=\"{safeUrl}\" rel=\"noopener noreferrer nofollow\">{label}</a>";
        });
        encoded = BoldRegex.Replace(encoded, "<strong>$1</strong>");
        encoded = ItalicRegex.Replace(encoded, "<em>$1</em>");
        return encoded;
    }

    private static bool IsSafeUrl(string url) =>
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        (url.StartsWith('/') && !url.StartsWith("//"));

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex MyBoldRegex();

    [GeneratedRegex(@"\*(.+?)\*")]
    private static partial Regex MyItalicRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)]+)\)")]
    private static partial Regex MyLinkRegex();
}
