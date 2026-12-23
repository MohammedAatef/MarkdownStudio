using System.Text;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.IO;

/// <summary>Loaded file content. <see cref="Text"/> is always normalized to CRLF for editing.</summary>
public sealed record MarkdownFileContent(string Text, string LineEnding, Encoding Encoding);

/// <summary>
/// Reads and writes Markdown files while preserving the original encoding (incl. BOM) and line endings.
/// Legacy Arabic files that are not valid UTF-8 are decoded as Windows-1256.
/// </summary>
public static class MarkdownFile
{
    public static readonly string[] Extensions = [".md", ".markdown", ".mdown", ".mkd", ".mdx", ".txt"];

    /// <summary>Files larger than this are refused to keep the editor responsive.</summary>
    public const long MaxFileSizeBytes = 50L * 1024 * 1024;

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static MarkdownFile()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static bool IsMarkdownPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static async Task<MarkdownFileContent> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Path must not be empty.", nameof(path));
        }
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            throw new FileNotFoundException("الملف غير موجود.", path);
        }

        if (info.Length > MaxFileSizeBytes)
        {
            throw new IOException($"حجم الملف ({info.Length / (1024 * 1024)} MB) أكبر من الحد المسموح ({MaxFileSizeBytes / (1024 * 1024)} MB).");
        }

        byte[] bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        (string text, Encoding encoding) = Decode(bytes);
        string lineEnding = LineEndings.Detect(text);
        return new MarkdownFileContent(LineEndings.Normalize(text, LineEndings.CrLf), lineEnding, encoding);
    }

    public static async Task SaveAsync(string path, string text, string lineEnding, Encoding? encoding, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Path must not be empty.", nameof(path));
        }
        encoding ??= new UTF8Encoding(false);
        string normalized = LineEndings.Normalize(text, lineEnding);
        byte[] preamble = encoding.GetPreamble();
        byte[] body = encoding.GetBytes(normalized);

        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // Write to a temporary file first so a crash or full disk never corrupts the original.
        string temp = path + ".mstmp";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await stream.WriteAsync(preamble, cancellationToken).ConfigureAwait(false);
                await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public static (string Text, Encoding Encoding) Decode(byte[] bytes)
    {
        if (bytes is null)
        {
            throw new ArgumentNullException(nameof(bytes));
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return (Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), new UTF8Encoding(true));
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return (Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), new UnicodeEncoding(false, true));
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return (Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2), new UnicodeEncoding(true, true));
        }

        try
        {
            return (Utf8NoBom.GetString(bytes), new UTF8Encoding(false));
        }
        catch (DecoderFallbackException)
        {
            Encoding arabic = Encoding.GetEncoding(1256);
            return (arabic.GetString(bytes), arabic);
        }
    }

    public static string DisplayName(Encoding encoding)
    {
        if (encoding is null)
        {
            throw new ArgumentNullException(nameof(encoding));
        }
        bool bom = encoding.GetPreamble().Length > 0;
        return encoding.CodePage switch
        {
            65001 => bom ? "UTF-8 BOM" : "UTF-8",
            1200 => "UTF-16 LE",
            1201 => "UTF-16 BE",
            1256 => "Windows-1256",
            _ => encoding.WebName.ToUpperInvariant(),
        };
    }

    /// <summary>Recreates an encoding from the values stored in the session file.</summary>
    public static Encoding FromStoredName(int codePage, bool hasBom) => codePage switch
    {
        65001 => new UTF8Encoding(hasBom),
        1200 => new UnicodeEncoding(false, hasBom),
        1201 => new UnicodeEncoding(true, hasBom),
        0 => new UTF8Encoding(false),
        _ => Encoding.GetEncoding(codePage),
    };
}
