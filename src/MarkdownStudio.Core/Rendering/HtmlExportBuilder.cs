using System.Globalization;
using System.Net;
using System.Text;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.Rendering;

/// <summary>
/// Builds a standalone HTML document for export. Styles are inlined; KaTeX, highlight.js and Mermaid
/// are loaded from a CDN so the exported file renders correctly anywhere.
/// </summary>
public static class HtmlExportBuilder
{
    public const string KatexVersion = "0.16.47";
    public const string HighlightJsVersion = "11.12.0";
    public const string MermaidVersion = "11.17.2";

    public static string Build(string title, string bodyHtml, TextDirection mode, TextDirection resolved, string css, bool darkTheme = false)
    {
        if (bodyHtml is null)
        {
            throw new ArgumentNullException(nameof(bodyHtml));
        }
        if (resolved == TextDirection.Auto)
        {
            resolved = TextDirection.LeftToRight;
        }

        string pageDir = resolved == TextDirection.RightToLeft ? "rtl" : "ltr";
        string lang = resolved == TextDirection.RightToLeft ? "ar" : "en";
        string articleDir = mode switch
        {
            TextDirection.RightToLeft => " dir=\"rtl\"",
            TextDirection.LeftToRight => " dir=\"ltr\"",
            _ => string.Empty,
        };
        string theme = darkTheme ? "dark" : "light";
        string hljsTheme = darkTheme ? "github-dark" : "github";
        string mermaidTheme = darkTheme ? "dark" : "default";

        var sb = new StringBuilder(bodyHtml.Length + (css?.Length ?? 0) + 2048);
        sb.Append("<!DOCTYPE html>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<html lang=\"{lang}\" dir=\"{pageDir}\" data-theme=\"{theme}\">\n<head>\n");
        sb.Append("<meta charset=\"utf-8\">\n");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        sb.Append("<meta name=\"generator\" content=\"Markdown Studio\">\n");
        sb.Append(CultureInfo.InvariantCulture, $"<title>{WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(title) ? "Document" : title)}</title>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<link rel=\"stylesheet\" href=\"https://cdn.jsdelivr.net/npm/katex@{KatexVersion}/dist/katex.min.css\">\n");
        sb.Append(CultureInfo.InvariantCulture, $"<link rel=\"stylesheet\" href=\"https://cdn.jsdelivr.net/npm/@highlightjs/cdn-assets@{HighlightJsVersion}/styles/{hljsTheme}.min.css\">\n");
        sb.Append("<style>\n").Append(css).Append("\n</style>\n");
        sb.Append("</head>\n<body>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<article id=\"content\" class=\"markdown-body\"{articleDir}>\n");
        sb.Append(bodyHtml);
        sb.Append("\n</article>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<script defer src=\"https://cdn.jsdelivr.net/npm/katex@{KatexVersion}/dist/katex.min.js\"></script>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<script defer src=\"https://cdn.jsdelivr.net/npm/katex@{KatexVersion}/dist/contrib/auto-render.min.js\"></script>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<script defer src=\"https://cdn.jsdelivr.net/npm/@highlightjs/cdn-assets@{HighlightJsVersion}/highlight.min.js\"></script>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<script defer src=\"https://cdn.jsdelivr.net/npm/mermaid@{MermaidVersion}/dist/mermaid.min.js\"></script>\n");
        sb.Append("<script>\n");
        sb.Append("document.addEventListener('DOMContentLoaded', function () {\n");
        sb.Append("  var root = document.getElementById('content');\n");
        sb.Append("  if (window.hljs) root.querySelectorAll('pre code[class*=\"language-\"]').forEach(function (el) { hljs.highlightElement(el); });\n");
        sb.Append("  if (window.renderMathInElement) root.querySelectorAll('.math').forEach(function (el) { renderMathInElement(el, { delimiters: [{ left: '\\\\[', right: '\\\\]', display: true }, { left: '\\\\(', right: '\\\\)', display: false }], throwOnError: false }); });\n");
        sb.Append(CultureInfo.InvariantCulture, $"  if (window.mermaid) {{ mermaid.initialize({{ startOnLoad: false, theme: '{mermaidTheme}', securityLevel: 'strict' }}); mermaid.run({{ querySelector: '.mermaid' }}); }}\n");
        sb.Append("});\n</script>\n");
        sb.Append("</body>\n</html>\n");
        return sb.ToString();
    }
}
