using System.IO;

namespace QuickExtract.Models;

public sealed class ArchiveInfo
{
    public string FilePath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string DirectoryPath { get; init; } = string.Empty;
    public string Extension { get; init; } = string.Empty;
    public string FormatBadge { get; init; } = "ARC";
    public long FileSizeBytes { get; init; }
    public string BaseFolderName { get; init; } = string.Empty;
    public bool IsMultiVolume { get; init; }

    public bool IsInspected { get; set; }
    public int FileCount { get; set; }
    public int FolderCount { get; set; }
    public long UncompressedSizeBytes { get; set; }
    public bool IsEncrypted { get; set; }
    public string? SingleRootFolderName { get; set; }
    public string? InspectError { get; set; }
    public string EngineUsed { get; set; } = string.Empty;

    public string FormatFileSize => FormatBytes(FileSizeBytes);

    public string SummaryText
    {
        get
        {
            if (!IsInspected)
            {
                return $"{FormatFileSize}  ·  Đang đọc thông tin…";
            }

            var parts = new List<string> { FormatFileSize };
            if (FileCount > 0)
            {
                parts.Add($"{FileCount:N0} file");
            }
            if (UncompressedSizeBytes > 0)
            {
                parts.Add($"giải nén {FormatBytes(UncompressedSizeBytes)}");
            }
            if (IsEncrypted)
            {
                parts.Add("có mật khẩu");
            }
            if (!string.IsNullOrEmpty(SingleRootFolderName))
            {
                parts.Add("1 thư mục gốc");
            }
            else if (FileCount == 0 && FolderCount == 0 && string.IsNullOrEmpty(InspectError))
            {
                parts.Add("trống");
            }

            return string.Join("  ·  ", parts);
        }
    }

    public static ArchiveInfo CreateInitial(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        var fileName = Path.GetFileName(fullPath);
        var dir = Path.GetDirectoryName(fullPath) ?? Environment.CurrentDirectory;
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var (baseName, isMulti) = ComputeBaseFolderName(fileName);

        var badge = ext switch
        {
            ".rar" or ".rev" => "RAR",
            ".zip" or ".zipx" => "ZIP",
            ".7z" => "7Z",
            ".tar" => "TAR",
            ".gz" or ".tgz" => "GZ",
            ".bz2" or ".tbz2" => "BZ2",
            ".xz" or ".txz" => "XZ",
            ".z" => "Z",
            ".lzh" => "LZH",
            ".arj" => "ARJ",
            _ => ext.TrimStart('.').ToUpperInvariant() is { Length: > 0 and <= 4 } b ? b : "ARC"
        };

        long size = 0;
        try
        {
            if (File.Exists(fullPath))
            {
                size = new FileInfo(fullPath).Length;
            }
        }
        catch { }

        return new ArchiveInfo
        {
            FilePath = fullPath,
            FileName = fileName,
            DirectoryPath = dir,
            Extension = ext,
            FormatBadge = badge,
            FileSizeBytes = size,
            BaseFolderName = string.IsNullOrWhiteSpace(baseName) ? "Extracted" : baseName,
            IsMultiVolume = isMulti
        };
    }

    public static (string BaseName, bool IsMultiVolume) ComputeBaseFolderName(string fileName)
    {
        var lower = fileName.ToLowerInvariant();

        // Compound tar extensions
        string[] compoundExts = [".tar.gz", ".tar.bz2", ".tar.xz", ".tar.zst", ".tar.lzma", ".tar.z"];
        foreach (var ce in compoundExts)
        {
            if (lower.EndsWith(ce, StringComparison.Ordinal))
            {
                return (SanitizeFolderName(fileName[..^ce.Length]), false);
            }
        }

        // Multi-part RAR: name.part01.rar / name.part1.rar
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".rar")
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                nameWithoutExt,
                @"^(?<base>.+?)\.part(?<num>\d+)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return (SanitizeFolderName(match.Groups["base"].Value), true);
            }
        }

        return (SanitizeFolderName(nameWithoutExt), false);
    }

    public static string SanitizeFolderName(string raw)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(raw.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(cleaned) ? "Extracted" : cleaned;
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{value:0} {units[unit]}" : value >= 100 ? $"{value:0.0} {units[unit]}" : $"{value:0.##} {units[unit]}";
    }
}
