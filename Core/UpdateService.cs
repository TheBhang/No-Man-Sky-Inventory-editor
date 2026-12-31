using System.IO.Compression;
using System.Text.Json;

namespace NMSE.Core;

/// <summary>
/// Provides self-update functionality by checking GitHub Releases for newer
/// versions of the application, downloading the release zip, and installing
/// the new version into its own folder next to the current one.
/// </summary>
public static class UpdateService
{
    // Configurable release source
    public const string GitHubOwner = "TheBhang";
    public const string GitHubRepo  = "No-Man-Sky-Inventory-editor";

    /// <summary>GitHub API URL for the latest published release.</summary>
    public static string ReleasesApiUrl =>
        $"https://api.github.com/repos/{GitHubOwner}/{GitHubRepo}/releases/latest";

    // HttpClient (shared, long-lived)
    private static readonly HttpClient Http = CreateHttpClient();

    /// <summary>
    /// Creates and configures the shared <see cref="HttpClient"/> used for
    /// all GitHub API calls. Sets the User-Agent and Accept headers required
    /// by the GitHub REST API.
    /// </summary>
    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = true };
        var client  = new HttpClient(handler);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NMSE-Updater/1.0");
        // GitHub API requires Accept header
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    // Pure-logic helpers (unit-testable)

    /// <summary>
    /// Parses a semantic version from a tag string such as "v1.2.3",
    /// "1.2.3", or a release title like "NMSE v1.2.3".
    /// Returns <c>null</c> if the string contains no recognisable version.
    /// </summary>
    public static Version? ParseVersion(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        // Walk the string looking for the first digit sequence that
        // can be interpreted as major.minor.patch.
        var span = input.AsSpan();
        for (int i = 0; i < span.Length; i++)
        {
            if (!char.IsDigit(span[i]))
                continue;

            // Found a digit - try to consume major.minor.patch
            int start = i;
            while (i < span.Length && (char.IsDigit(span[i]) || span[i] == '.'))
                i++;

            var candidate = span[start..i].ToString();
            var parts = candidate.Split('.');
            if (parts.Length >= 3
                && int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int major)
                && int.TryParse(parts[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int minor)
                && int.TryParse(parts[2], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int patch))
            {
                return new Version(major, minor, patch);
            }
        }

        return null;
    }

    /// <summary>
    /// Returns <c>true</c> when <paramref name="remote"/> is strictly
    /// newer than <paramref name="current"/>.
    /// </summary>
    public static bool IsNewer(Version current, Version remote)
        => remote.CompareTo(current) > 0;

    /// <summary>
    /// Extracts the first <c>.zip</c> asset download URL from a GitHub
    /// Releases API JSON element parsed with <see cref="System.Text.Json"/>.
    /// </summary>
    public static string? FindAssetDownloadUrl(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out var assets)
            || assets.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var asset in assets.EnumerateArray())
        {
            string? name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
            string? url  = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;

            if (name != null && url != null
                && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }
        }

        return null;
    }

    /// <summary>
    /// Extracts the release title (name) from a GitHub Releases API
    /// JSON element. Falls back to tag_name if name is empty.
    /// </summary>
    public static string? FindReleaseVersion(JsonElement release)
    {
        string? name = release.TryGetProperty("name", out var n) ? n.GetString() : null;
        if (!string.IsNullOrWhiteSpace(name))
            return name;

        return release.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
    }

    /// <summary>
    /// Extracts the release body (notes) from a GitHub Releases API JSON element.
    /// </summary>
    public static string? FindReleaseNotes(JsonElement release)
    {
        return release.TryGetProperty("body", out var b) ? b.GetString() : null;
    }

    // Maximum number of characters for a heading underline produced by MarkdownToPlainText.
    // Caps very long headings to keep the output readable in a fixed-width RichTextBox.
    private const int MaxHeadingUnderlineLength = 60;

    /// <summary>
    /// Converts a Markdown string to readable plain text suitable for display
    /// in a WinForms <see cref="System.Windows.Forms.RichTextBox"/>.
    /// Handles the common patterns present in GitHub release notes without any
    /// third-party dependencies: ATX headings, unordered lists, blockquotes,
    /// inline emphasis, links (with URLs shown inline), inline code, strikethrough,
    /// HTML block comments, <c>&lt;details&gt;</c> blocks, and inline HTML tags.
    /// Also trims the boilerplate "Getting Started" section that appears in every release.
    /// </summary>
    /// <param name="markdown">Markdown text to convert, or <c>null</c>.</param>
    /// <returns>
    /// Readable plain text with Markdown syntax stripped, or an empty string
    /// if <paramref name="markdown"/> is <c>null</c> or whitespace.
    /// </returns>
    public static string MarkdownToPlainText(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return string.Empty;

        string text = markdown;

        // Strip <details>...</details> blocks (contain folded older release notes)
        text = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"<details[\s\S]*?</details>",
            string.Empty,
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Strip HTML block comments <!-- ... --> (including multiline)
        text = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"<!--[\s\S]*?-->",
            string.Empty);

        // Trim the boilerplate "Getting Started" section and everything after it.
        // This heading (at any ATX level) marks the start of per-release boilerplate
        // that is redundant in the in-app dialog.
        var gsMatch = System.Text.RegularExpressions.Regex.Match(
            text,
            @"^#{1,6} Getting Started",
            System.Text.RegularExpressions.RegexOptions.Multiline);
        if (gsMatch.Success)
            text = text[..gsMatch.Index];

        // Convert <br> / <br /> to a blank line
        text = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"<br\s*/?>",
            "\n",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Strip remaining HTML tags (e.g. stray <summary>, <b>, <em>)
        text = System.Text.RegularExpressions.Regex.Replace(text, @"<[^>]+>", string.Empty);

        var lines = text.Split('\n');
        var sb = new System.Text.StringBuilder(text.Length);
        bool prevBlank = false;

        foreach (string rawLine in lines)
        {
            string line = rawLine.TrimEnd('\r', ' ');

            // ATX headings: one or more leading '#' followed by a space
            int hashes = 0;
            while (hashes < line.Length && line[hashes] == '#') hashes++;
            if (hashes > 0 && hashes < line.Length && line[hashes] == ' ')
            {
                string headingText = StripInlineMarkup(line[(hashes + 1)..].Trim());
                if (headingText.Length > 0)
                {
                    sb.AppendLine(headingText);
                    sb.AppendLine(new string(hashes == 1 ? '=' : '-', Math.Min(headingText.Length, MaxHeadingUnderlineLength)));
                }
                prevBlank = false;
                continue;
            }

            // Blockquotes: > text
            if (line.StartsWith("> ", StringComparison.Ordinal) || line == ">")
            {
                string quoteText = line.Length > 2 ? StripInlineMarkup(line[2..]) : string.Empty;
                sb.AppendLine("  " + quoteText);
                prevBlank = false;
                continue;
            }

            // Unordered list items: -, *, or + followed by a space (any indent)
            string trimmed = line.TrimStart();
            if (trimmed.Length >= 2
                && (trimmed[0] == '-' || trimmed[0] == '*' || trimmed[0] == '+')
                && trimmed[1] == ' ')
            {
                int indent = line.Length - trimmed.Length;
                string itemText = StripInlineMarkup(trimmed[2..]);
                sb.AppendLine(new string(' ', indent) + "• " + itemText);
                prevBlank = false;
                continue;
            }

            // Blank lines: collapse consecutive blanks to a single blank
            if (string.IsNullOrWhiteSpace(line))
            {
                if (!prevBlank)
                    sb.AppendLine();
                prevBlank = true;
                continue;
            }

            // Normal text line
            sb.AppendLine(StripInlineMarkup(line));
            prevBlank = false;
        }

        return sb.ToString().Trim('\r', '\n');
    }

    /// <summary>
    /// Strips inline Markdown markup from a single line of text, leaving only
    /// the visible content. Handles bold, italic, bold+italic, inline code,
    /// links (URL shown inline), images, and strikethrough.
    /// </summary>
    private static string StripInlineMarkup(string text)
    {
        // Inline code: `code`
        text = System.Text.RegularExpressions.Regex.Replace(text, @"`([^`]*)`", "$1");
        // Bold+italic: ***text*** or ___text___
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\*{3}(.+?)\*{3}", "$1");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"_{3}(.+?)_{3}", "$1");
        // Bold: **text** or __text__
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\*{2}(.+?)\*{2}", "$1");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"_{2}(.+?)_{2}", "$1");
        // Italic: *text* or _text_ (word-boundary guard on _ to avoid false matches)
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\*(.+?)\*", "$1");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"(?<!\w)_(.+?)_(?!\w)", "$1");
        // Images: ![alt](url) -> alt only (image not displayable in a RichTextBox)
        text = System.Text.RegularExpressions.Regex.Replace(text, @"!\[([^\]]*)\]\([^)]*\)", "$1");
        // Links: [text](url) -> "text url" (space-separated, no parentheses around the URL).
        // Win32 Rich Edit URL detection (DetectUrls) requires a bare URL not preceded by '(' -
        // wrapping in parens prevents it from being recognised as a clickable hyperlink.
        // If the label equals the URL (common for auto-links) or is empty, emit just the URL.
        text = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"\[([^\]]*)\]\(([^)]*)\)",
            m =>
            {
                string label = m.Groups[1].Value;
                string url   = m.Groups[2].Value;
                return string.IsNullOrWhiteSpace(label) || label == url ? url : $"{label} {url}";
            });
        // Strikethrough: ~~text~~
        text = System.Text.RegularExpressions.Regex.Replace(text, @"~~(.+?)~~", "$1");
        return text;
    }

    /// <summary>
    /// Converts plain-text release notes (output of <see cref="MarkdownToPlainText"/>) to an
    /// RTF document string in which <c>#N</c> issue/PR references are rendered as clickable
    /// hyperlinks that <em>display</em> as <c>#N</c> but navigate to the full GitHub issue
    /// URL when clicked.
    /// <para>
    /// GitHub's web UI auto-links bare <c>#N</c> tokens, but the raw API body contains only
    /// the token text.  This method embeds RTF <c>\field</c> hyperlink records so the short
    /// label is preserved in the rendered output while the full URL is stored in the hidden
    /// <c>\fldinst{HYPERLINK ...}</c> instruction.  <see cref="System.Windows.Forms.RichTextBox"/>
    /// fires its <c>LinkClicked</c> event when such a field is clicked; the event argument
    /// carries the <em>displayed</em> text (e.g. <c>#64</c>), so the caller should resolve
    /// <c>#N</c> patterns back to a URL in the handler.
    /// </para>
    /// </summary>
    /// <param name="plainText">
    /// Plain text already converted by <see cref="MarkdownToPlainText"/>.
    /// </param>
    /// <returns>
    /// A complete RTF 1 document string with Segoe UI 9 pt body text and blue-underlined
    /// <c>#N</c> hyperlink fields, or a minimal <c>{\rtf1}</c> stub when
    /// <paramref name="plainText"/> is empty.
    /// </returns>
    public static string BuildRtfWithIssueLinks(string plainText)
    {
        if (string.IsNullOrEmpty(plainText))
            return @"{\rtf1}";

        var sb = new System.Text.StringBuilder(plainText.Length * 2);

        // RTF header: font table (Segoe UI) + color table.
        // Color index 0 = automatic/default; index 1 = Windows accent blue (#0078D4).
        sb.Append(@"{\rtf1\ansi\ansicpg1252\deff0");
        sb.Append(@"{\fonttbl{\f0\fnil\fcharset0 Segoe UI;}}");
        sb.Append(@"{\colortbl ;\red0\green120\blue212;}");
        sb.Append(@"\f0\fs18 "); // Segoe UI, 9 pt (18 half-points)

        int i = 0;
        while (i < plainText.Length)
        {
            char c = plainText[i];

            // Detect standalone #N issue/PR references.
            // Guard: not preceded by a word character, followed by one or more digits,
            // and not followed by a word character.
            if (c == '#'
                && (i == 0 || !char.IsLetterOrDigit(plainText[i - 1]))
                && i + 1 < plainText.Length
                && char.IsDigit(plainText[i + 1]))
            {
                int numStart = i + 1;
                int j = numStart;
                while (j < plainText.Length && char.IsDigit(plainText[j]))
                    j++;

                if (j >= plainText.Length || !char.IsLetterOrDigit(plainText[j]))
                {
                    string issueNum = plainText[numStart..j];
                    string url      = $"https://github.com/{GitHubOwner}/{GitHubRepo}/issues/{issueNum}";
                    string display  = $"#{issueNum}";

                    // RTF hyperlink field: the \fldinst stores the destination URL;
                    // \fldrslt is the visible display text rendered as blue+underline.
                    sb.Append(@"{\field{\*\fldinst{HYPERLINK """);
                    sb.Append(url);   // URL contains only ASCII, no RTF escaping needed
                    sb.Append(@"""}}{\fldrslt{\cf1\ul ");
                    AppendRtfText(sb, display);
                    sb.Append(@"}}}");

                    i = j;
                    continue;
                }
            }

            // Line endings -> RTF paragraph break
            if (c == '\n')
            {
                sb.Append("\\par\n");
                i++;
                continue;
            }
            if (c == '\r')
            {
                i++;
                continue;
            }

            AppendRtfChar(sb, c);
            i++;
        }

        sb.Append('}');
        return sb.ToString();
    }

    /// <summary>Appends a string to an RTF <see cref="System.Text.StringBuilder"/>, escaping special characters.</summary>
    private static void AppendRtfText(System.Text.StringBuilder sb, string text)
    {
        foreach (char c in text)
            AppendRtfChar(sb, c);
    }

    /// <summary>
    /// Appends a single character to an RTF <see cref="System.Text.StringBuilder"/>.
    /// RTF control characters (<c>\</c>, <c>{</c>, <c>}</c>) are escaped; non-ASCII
    /// code points are emitted as signed 16-bit Unicode escapes (<c>\uN?</c>).
    /// </summary>
    private static void AppendRtfChar(System.Text.StringBuilder sb, char c)
    {
        switch (c)
        {
            case '\\': sb.Append(@"\\");  break;
            case '{':  sb.Append(@"\{");  break;
            case '}':  sb.Append(@"\}");  break;
            default:
                if (c < 0x80)
                {
                    sb.Append(c);
                }
                else
                {
                    // RTF \uN escape: N is a signed 16-bit integer.
                    int signed = c < 0x8000 ? c : c - 0x10000;
                    sb.Append("\\u");
                    sb.Append(signed);
                    sb.Append('?'); // ASCII fallback character
                }
                break;
        }
    }

    // Network methods

    /// <summary>
    /// Queries the GitHub Releases API and returns an <see cref="UpdateInfo"/>
    /// if a version newer than <paramref name="currentVersion"/> is available.
    /// Returns null only for a valid release no newer than this installation.
    /// </summary>
    public static async Task<UpdateInfo?> CheckForUpdateAsync(Version currentVersion)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        string json = await Http.GetStringAsync(ReleasesApiUrl, timeout.Token).ConfigureAwait(false);
        return ReadStableRelease(json, currentVersion);
    }

    public const string PackageName = "NMS-Inventory-Editor-win-x64.zip";

    public static UpdateInfo? ReadStableRelease(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var release = doc.RootElement;
        if ((release.TryGetProperty("draft", out var draft) && draft.GetBoolean()) ||
            (release.TryGetProperty("prerelease", out var preview) && preview.GetBoolean()))
            throw new InvalidDataException("Expected a stable GitHub release.");
        string tag = release.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v'), out var remote) || remote.Build < 0 ||
            tag != $"v{remote.ToString(3)}")
            throw new InvalidDataException("Invalid release version.");
        if (!IsNewer(current, remote)) return null;

        string expected = $"https://github.com/{GitHubOwner}/{GitHubRepo}/releases/download/{tag}/{PackageName}";
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != PackageName ||
                asset.GetProperty("browser_download_url").GetString() != expected) continue;
            string digest = asset.GetProperty("digest").GetString() ?? "";
            if (digest.Length != 71 || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
                !digest[7..].All(Uri.IsHexDigit)) break;
            return new UpdateInfo(tag, remote, expected, FindReleaseNotes(release)) { Sha256 = digest[7..] };
        }
        throw new InvalidDataException("Windows x64 package or SHA-256 digest unavailable.");
    }

    // Extract into an isolated folder. Never overwrite the running editor or a previous installation.
    public static async Task<string> InstallAlongsideAsync(string archive, string parent, UpdateInfo update)
    {
        await using var stream = File.OpenRead(archive);
        byte[] hash = await System.Security.Cryptography.SHA256.HashDataAsync(stream).ConfigureAwait(false);
        if (!Convert.ToHexString(hash).Equals(update.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("SHA-256 mismatch.");
        stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        if (zip.GetEntry("NMSE.exe") == null || zip.GetEntry("NMSE.dll") == null ||
            zip.GetEntry("Resources/ui/lang/en-GB.json") == null)
            throw new InvalidDataException("Incomplete editor package.");
        string destination = Path.Combine(parent, $"NMS-Inventory-Editor-{update.RemoteVersion}");
        // Use the same volume for the final atomic directory move.
        string temp = Path.Combine(parent, $".nmse-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            zip.ExtractToDirectory(temp);
            Directory.Move(temp, destination);
            return destination;
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    /// <summary>
    /// Downloads a file from <paramref name="url"/> to <paramref name="destPath"/>,
    /// reporting byte-level progress through <paramref name="progress"/>.
    /// Only allows downloads from GitHub (github.com) for security.
    /// </summary>
    public static async Task DownloadFileAsync(
        string url,
        string destPath,
        IProgress<(long received, long? total)>? progress = null,
        CancellationToken cancel = default)
    {
        // Security: only allow downloads from known GitHub domains to prevent redirect attacks.
        // EndsWith alone is insufficient (e.g. "fakegithub.com" would pass), so use exact matching.
        var uri = new Uri(url);
        if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            && !uri.Host.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Download blocked: URL host '{uri.Host}' is not a known GitHub domain");

        // HttpClient.Timeout covers the wait for headers. The body has no overall limit.
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel)
                                       .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long? totalBytes = response.Content.Headers.ContentLength;
        await using var httpStream = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        await using var fileStream = new FileStream(destPath, FileMode.Create, FileAccess.Write,
                                                     FileShare.None, 81920, useAsync: true);
        await CopyWithIdleTimeoutAsync(httpStream, fileStream, DownloadIdleTimeout, totalBytes, progress, cancel)
            .ConfigureAwait(false);
    }

    /// <summary>Longest wait for the next piece of a download before it counts as stalled.</summary>
    private static readonly TimeSpan DownloadIdleTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Copies a download and gives up only when no data arrives for <paramref name="idleTimeout"/>,
    /// so a slow connection can finish a large package.
    /// </summary>
    internal static async Task CopyWithIdleTimeoutAsync(Stream httpStream, Stream fileStream, TimeSpan idleTimeout,
        long? totalBytes = null, IProgress<(long received, long? total)>? progress = null,
        CancellationToken cancel = default)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var buffer = new byte[81920];
        long received = 0;
        while (true)
        {
            int bytesRead;
            idle.CancelAfter(idleTimeout);
            try
            {
                bytesRead = await httpStream.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException ex) when (!cancel.IsCancellationRequested)
            {
                throw new TimeoutException($"No data received for {idleTimeout.TotalSeconds:0} seconds.", ex);
            }
            // Writing to disk does not count as waiting for the server.
            idle.CancelAfter(Timeout.InfiniteTimeSpan);
            if (bytesRead == 0) break;

            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancel).ConfigureAwait(false);
            received += bytesRead;
            progress?.Report((received, totalBytes));
        }
    }

    // Leftovers of the in-place updates used by earlier versions

    /// <summary>
    /// Deletes the stale <c>.old</c> copy of the executable left behind by a
    /// previous self-update, if one exists, and removes any <c>.old</c>
    /// sentinel files left in the application directory tree by the rename-
    /// before-copy strategy used during update.  Safe to call unconditionally
    /// on every application startup; silently ignores failures.
    /// </summary>
    /// <param name="appDir">
    /// Application directory to inspect.  Defaults to
    /// <c>AppContext.BaseDirectory</c> when <c>null</c>.
    /// </param>
    public static void CleanupOldExeIfPresent(string? appDir = null)
    {
        string oldExePath = GetOldExePath(appDir);

        try
        {
            if (File.Exists(oldExePath))
                File.Delete(oldExePath);
        }
        catch
        {
            // Non-fatal.
        }

        // Also remove .old files left by the rename-then-copy pass
        // (e.g. Resources\UI-GLYPH1.PNG.old).
        appDir ??= AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        CleanupOldFilesRecursive(appDir);
    }

    /// <summary>
    /// Recursively deletes every <c>*.old</c> file under
    /// <paramref name="dir"/>, silently skipping any that cannot be removed.
    /// </summary>
    private static void CleanupOldFilesRecursive(string dir)
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(dir, "*.old",
                         SearchOption.AllDirectories))
            {
                try { File.Delete(file); }
                catch (IOException) { /* File still locked: skip. */ }
            }
        }
        catch (IOException) { /* Directory not accessible: skip. */ }
    }

    /// <summary>
    /// Returns the full path of the <c>.old</c> file that
    /// <see cref="CleanupOldExeIfPresent"/> targets.  Exposed as
    /// <c>internal</c> so unit tests can create a sentinel file at the
    /// exact same path without duplicating the derivation logic.
    /// </summary>
    internal static string GetOldExePath(string? appDir = null)
    {
        appDir ??= AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        string exeName = Path.GetFileName(Environment.ProcessPath ?? "NMSE.exe");
        return Path.Combine(appDir, exeName + ".old");
    }
}

/// <summary>Describes an available update from GitHub Releases.</summary>
public record UpdateInfo(
    string   Title,
    Version  RemoteVersion,
    string   DownloadUrl,
    string?  ReleaseNotes)
{
    public string Sha256 { get; init; } = "";
}
