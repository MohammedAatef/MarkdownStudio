using System.Text.RegularExpressions;

namespace MarkdownStudio.Core.IO;

/// <summary>Normalization and validation for URLs imported from the web or clicked in the preview.</summary>
public static class MarkdownUrl
{
    private static readonly Regex GitHubBlobRegex = new(
        @"^https?://github\.com/(?<owner>[^/]+)/(?<repo>[^/]+)/blob/(?<rest>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Converts standard GitHub blob links to raw links so importing a GitHub README URL works directly.</summary>
    public static string Normalize(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        string trimmed = url.Trim();
        Match match = GitHubBlobRegex.Match(trimmed);
        if (match.Success)
        {
            return $"https://raw.githubusercontent.com/{match.Groups["owner"].Value}/{match.Groups["repo"].Value}/{match.Groups["rest"].Value}";
        }

        return trimmed;
    }

    /// <summary>True when the URL can be fetched for import (http or https).</summary>
    public static bool IsImportable(string? url)
    {
        string normalized = Normalize(url ?? string.Empty);
        return Uri.TryCreate(normalized, UriKind.Absolute, out Uri? uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    /// <summary>True when the link should open in the user's browser or mail client.</summary>
    public static bool IsExternalLink(string? href) =>
        Uri.TryCreate(href, UriKind.Absolute, out Uri? uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);
}
