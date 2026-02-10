using System.Text.RegularExpressions;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Http;

namespace Assignment_AS.Services;

/// <summary>
/// Simple input sanitizer: removes script tags and inline event handlers, and strips javascript: URIs.
/// Also provides basic file validation helpers.
/// </summary>
public class InputSanitizer
{
    private static readonly Regex ScriptTagRegex = new(@"<script.*?>.*?</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    // matches attributes like onclick="..." or onmouseover='...'
    private static readonly Regex OnEventAttrRegex = new(@"on\w+\s*=\s*""[^""]*""", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    private static readonly Regex JsProtocolRegex = new(@"javascript:\s*", RegexOptions.IgnoreCase);

    public string SanitizeForStorage(string? input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        // Remove script tags
        var s = ScriptTagRegex.Replace(input, string.Empty);

        // Remove on* attributes
        s = OnEventAttrRegex.Replace(s, string.Empty);

        // Remove javascript: protocol occurrences
        s = JsProtocolRegex.Replace(s, string.Empty);

        // Trim and normalize whitespace
        s = s.Trim();

        return s;
    }

    // Encode for safe HTML output (Razor will also encode values, but this is available if explicit encoding desired)
    public string EncodeForOutput(string? input)
    {
        return HtmlEncoder.Default.Encode(input ?? string.Empty);
    }

    // Basic JPEG content check: checks SOI marker0xFFD8
    public bool IsLikelyJpeg(IFormFile file)
    {
        if (file == null || file.Length < 4) return false;
        try
        {
            using var stream = file.OpenReadStream();
            Span<byte> header = stackalloc byte[4];
            var read = stream.Read(header);
            if (read < 2) return false;
            // JPEG files start with0xFF0xD8
            if (header[0] == 0xFF && header[1] == 0xD8)
            {
                return true;
            }
        }
        catch
        {
            return false;
        }
        return false;
    }
}
