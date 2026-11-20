using System.IO;

namespace QuaziNote.Services;

public sealed record LoadedFile(string Path, string Text, string EncodingLabel, LineEnding LineEnding)
{
    public string Name => System.IO.Path.GetFileName(Path);
}

public enum OpenOutcome
{
    Success,
    NotFound,
    Unauthorized,
    TooLarge,
    Unreadable,
}

public sealed record OpenResult(OpenOutcome Outcome, LoadedFile? File, string? Message);

/// <summary>Disk I/O for documents: encoding detection, line-ending detection and atomic saves.</summary>
public static class FileService
{
    /// <summary>Files above this size open read-only to keep the UI responsive.</summary>
    public const long SoftLimitBytes = 32L * 1024 * 1024;

    public const string TextFilter =
        "Text documents (*.txt)|*.txt|Markdown documents (*.md)|*.md|All files (*.*)|*.*";

    public static OpenResult Open(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return new OpenResult(OpenOutcome.NotFound, null, $"Cannot find {path}.");
            }

            byte[] bytes = File.ReadAllBytes(path);
            DecodedText decoded = TextEncodingService.Detect(bytes);
            string buffer = LineEndings.ToBuffer(decoded.Text);

            var file = new LoadedFile(
                path,
                buffer,
                decoded.EncodingLabel,
                LineEndings.Detect(decoded.Text));

            return new OpenResult(OpenOutcome.Success, file, info.Length > SoftLimitBytes ? "large-file" : null);
        }
        catch (UnauthorizedAccessException)
        {
            return new OpenResult(OpenOutcome.Unauthorized, null, $"You do not have permission to open {path}.");
        }
        catch (IOException ex)
        {
            return new OpenResult(OpenOutcome.Unreadable, null, ex.Message);
        }
        catch (Exception ex)
        {
            return new OpenResult(OpenOutcome.Unreadable, null, $"{path}: {ex.Message}");
        }
    }

    /// <summary>
    /// Write the document. The in-memory buffer always uses LF, so the requested line ending is
    /// applied here; the BOM for the selected encoding is written explicitly.
    /// </summary>
    public static void Save(string path, string text, string encodingLabel, LineEnding ending)
    {
        string converted = LineEndings.Convert(text, ending);
        byte[] bytes = TextEncodingService.Encode(converted, EncodingLabels.Parse(encodingLabel));

        string? directory = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // Write to a sibling temp file first so a failed write cannot destroy the previous version.
        string temp = path + ".tmp-quazinote";
        File.WriteAllBytes(temp, bytes);
        try
        {
            File.Move(temp, path, overwrite: true);
        }
        catch (IOException)
        {
            File.Delete(temp);
            File.WriteAllBytes(path, bytes);
        }
    }

    public static bool Exists(string path) => File.Exists(path);

    public static bool IsWritable(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                string? dir = System.IO.Path.GetDirectoryName(path);
                return string.IsNullOrEmpty(dir) || Directory.Exists(dir);
            }

            return !(new FileInfo(path).IsReadOnly);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string DefaultExtension => ".txt";

    /// <summary>Extension the Save As dialog preselects for a tab: markdown tabs save as .md.</summary>
    public static string ExtensionFor(EditorMode mode) => mode == EditorMode.Notepad ? ".txt" : ".md";

    public static string ResolvePath(string typedPath, string? currentDirectory = null)
    {
        string trimmed = typedPath.Trim().Trim('"');
        if (!System.IO.Path.IsPathRooted(trimmed))
        {
            string baseDir = currentDirectory ?? Environment.CurrentDirectory;
            trimmed = System.IO.Path.Combine(baseDir, trimmed);
        }

        return System.IO.Path.GetFullPath(trimmed);
    }
}
