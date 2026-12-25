using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using QuickExtract.Models;

namespace QuickExtract.Services;

public sealed record ExtractProgress(int Percent, bool IsIndeterminate, string StatusText);

public sealed record ExtractResult(
    bool Success,
    bool NeedsPassword,
    bool WasCancelled,
    string FinalOutputPath,
    string? ErrorMessage);

public static class ArchiveService
{
    private static readonly Regex PercentRegex = new(@"(?<pct>\d{1,3})%", RegexOptions.Compiled);

    public static string? FindNanaZipC()
    {
        var alias = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "NanaZipC.exe");
        if (File.Exists(alias)) return alias;
        return null;
    }

    public static string? FindNanaZipG()
    {
        var alias = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "NanaZipG.exe");
        if (File.Exists(alias)) return alias;
        return null;
    }

    public static string? FindUnRar()
    {
        string[] candidates =
        [
            @"C:\Program Files\WinRAR\UnRAR.exe",
            @"C:\Program Files (x86)\WinRAR\UnRAR.exe"
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string? FindWinRar()
    {
        string[] candidates =
        [
            @"C:\Program Files\WinRAR\WinRAR.exe",
            @"C:\Program Files (x86)\WinRAR\WinRAR.exe"
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string? Find7Zip()
    {
        string[] candidates =
        [
            @"C:\Program Files\7-Zip\7z.exe",
            @"C:\Windows\System32\7z.exe",
            @"C:\Program Files (x86)\7-Zip\7z.exe"
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    public static bool CanOpenExternalViewer() =>
        FindWinRar() is not null || FindNanaZipG() is not null;

    public static string ExternalViewerLabel =>
        FindWinRar() is not null ? "Mở bằng WinRAR" : FindNanaZipG() is not null ? "Mở bằng NanaZip" : "Xem nội dung";

    public static void OpenInExternalViewer(string archivePath)
    {
        var winrar = FindWinRar();
        if (winrar is not null)
        {
            var psi = new ProcessStartInfo(winrar) { UseShellExecute = false };
            psi.ArgumentList.Add(archivePath);
            Process.Start(psi);
            return;
        }

        var nanaG = FindNanaZipG();
        if (nanaG is not null)
        {
            var psi = new ProcessStartInfo(nanaG) { UseShellExecute = false };
            psi.ArgumentList.Add(archivePath);
            Process.Start(psi);
        }
    }

    /// <summary>
    /// Fast background inspection to detect item count, uncompressed size, password protection,
    /// and whether the archive has a single top-level folder (so we avoid double nesting).
    /// </summary>
    public static async Task InspectAsync(ArchiveInfo info, CancellationToken ct)
    {
        if (!File.Exists(info.FilePath))
        {
            info.IsInspected = true;
            info.InspectError = "Không tìm thấy file nén.";
            return;
        }

        // For .rar prefer UnRAR 7.23 (fast & supports latest RAR5 features cleanly);
        // fallback to NanaZipC 7.0 / 7z.exe.
        bool isRar = info.Extension is ".rar";
        if (isRar && FindUnRar() is string unrarPath)
        {
            bool ok = await InspectWithUnRarAsync(unrarPath, info, ct);
            if (ok) return;
        }

        string? sevenEngine = FindNanaZipC() ?? Find7Zip();
        if (sevenEngine is not null)
        {
            await InspectWith7ZipAsync(sevenEngine, info, ct);
            return;
        }

        info.IsInspected = true;
    }

    private static async Task<bool> InspectWithUnRarAsync(string unrarPath, ArchiveInfo info, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo(unrarPath)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Unicode,
                StandardErrorEncoding = Encoding.Unicode,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("vt");
            psi.ArgumentList.Add("-p-");
            psi.ArgumentList.Add("-scu");
            psi.ArgumentList.Add(info.FilePath);

            using var proc = Process.Start(psi);
            if (proc is null) return false;

            using var reg = ct.Register(() => TryKill(proc));
            var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);
            string stdout = await stdoutTask;
            string stderr = await stderrTask;
            string combined = stdout + "\n" + stderr;

            if (combined.Contains("encrypted", StringComparison.OrdinalIgnoreCase)
                || combined.Contains("password", StringComparison.OrdinalIgnoreCase))
            {
                info.IsEncrypted = true;
            }

            if (proc.ExitCode == 11) // Wrong password / encrypted headers
            {
                info.IsEncrypted = true;
                info.IsInspected = true;
                info.EngineUsed = "UnRAR";
                return true;
            }

            int files = 0, folders = 0;
            long totalSize = 0;
            var rootEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool rootHasFile = false;

            string? curName = null;
            string? curType = null;
            long curSize = 0;
            bool curEncrypted = false;

            void CommitEntry()
            {
                if (string.IsNullOrEmpty(curName)) return;
                var normalized = curName.Replace('/', '\\').Trim('\\');
                if (string.IsNullOrEmpty(normalized)) return;

                bool isDir = string.Equals(curType, "Directory", StringComparison.OrdinalIgnoreCase);
                if (isDir) folders++;
                else
                {
                    files++;
                    totalSize += curSize;
                }
                if (curEncrypted) info.IsEncrypted = true;

                int slash = normalized.IndexOf('\\');
                if (slash >= 0)
                {
                    rootEntries.Add(normalized[..slash]);
                }
                else
                {
                    rootEntries.Add(normalized);
                    if (!isDir) rootHasFile = true;
                }

                curName = null;
                curType = null;
                curSize = 0;
                curEncrypted = false;
            }

            foreach (var rawLine in stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("Name:", StringComparison.OrdinalIgnoreCase))
                {
                    CommitEntry();
                    curName = line[5..].Trim();
                }
                else if (line.StartsWith("Type:", StringComparison.OrdinalIgnoreCase))
                {
                    curType = line[5..].Trim();
                }
                else if (line.StartsWith("Size:", StringComparison.OrdinalIgnoreCase))
                {
                    if (long.TryParse(line[5..].Trim(), out long sz)) curSize = sz;
                }
                else if (line.StartsWith("Flags:", StringComparison.OrdinalIgnoreCase))
                {
                    if (line.Contains("encrypted", StringComparison.OrdinalIgnoreCase))
                        curEncrypted = true;
                }
            }
            CommitEntry();

            if (proc.ExitCode == 0 || files > 0 || folders > 0)
            {
                info.FileCount = files;
                info.FolderCount = folders;
                info.UncompressedSizeBytes = totalSize;
                info.SingleRootFolderName = (!rootHasFile && rootEntries.Count == 1)
                    ? rootEntries.First()
                    : null;
                info.IsInspected = true;
                info.EngineUsed = "UnRAR";
                return true;
            }

            return false;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    private static async Task InspectWith7ZipAsync(string enginePath, ArchiveInfo info, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo(enginePath)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("l");
            psi.ArgumentList.Add("-slt");
            psi.ArgumentList.Add("-sccUTF-8");
            psi.ArgumentList.Add("-p");
            psi.ArgumentList.Add(info.FilePath);

            using var proc = Process.Start(psi);
            if (proc is null)
            {
                info.IsInspected = true;
                return;
            }

            using var reg = ct.Register(() => TryKill(proc));
            var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);
            string stdout = await stdoutTask;
            string stderr = await stderrTask;

            if (stderr.Contains("password", StringComparison.OrdinalIgnoreCase)
                || stderr.Contains("encrypted", StringComparison.OrdinalIgnoreCase))
            {
                info.IsEncrypted = true;
            }

            int files = 0, folders = 0;
            long totalSize = 0;
            var rootEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool rootHasFile = false;

            bool inListing = false;
            string? curPath = null;
            bool curIsDir = false;
            long curSize = 0;
            bool curEncrypted = false;

            void CommitEntry()
            {
                if (string.IsNullOrEmpty(curPath)) return;
                var normalized = curPath.Replace('/', '\\').Trim('\\');
                if (string.IsNullOrEmpty(normalized)) return;

                if (curIsDir) folders++;
                else
                {
                    files++;
                    totalSize += curSize;
                }
                if (curEncrypted) info.IsEncrypted = true;

                int slash = normalized.IndexOf('\\');
                if (slash >= 0)
                {
                    rootEntries.Add(normalized[..slash]);
                }
                else
                {
                    rootEntries.Add(normalized);
                    if (!curIsDir) rootHasFile = true;
                }

                curPath = null;
                curIsDir = false;
                curSize = 0;
                curEncrypted = false;
            }

            foreach (var rawLine in stdout.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var line = rawLine.Trim();
                if (!inListing)
                {
                    if (line == "----------") inListing = true;
                    continue;
                }

                if (line.Length == 0)
                {
                    CommitEntry();
                    continue;
                }

                if (line.StartsWith("Path = ", StringComparison.Ordinal))
                {
                    curPath = line[7..];
                }
                else if (line.StartsWith("Folder = ", StringComparison.Ordinal))
                {
                    curIsDir = line[9..].Trim() == "+";
                }
                else if (line.StartsWith("Attributes = ", StringComparison.Ordinal))
                {
                    if (line[13..].Contains('D')) curIsDir = true;
                }
                else if (line.StartsWith("Size = ", StringComparison.Ordinal))
                {
                    if (long.TryParse(line[7..].Trim(), out long sz)) curSize = sz;
                }
                else if (line.StartsWith("Encrypted = ", StringComparison.Ordinal))
                {
                    if (line[12..].Trim() == "+") curEncrypted = true;
                }
            }
            CommitEntry();

            // Double-compressed tar.gz / tar.bz2 / tar.xz: 7z only sees the single inner .tar file;
            // don't claim "single root folder" for that!
            if (!string.IsNullOrEmpty(info.SingleRootFolderName)) { }
            info.FileCount = files;
            info.FolderCount = folders;
            info.UncompressedSizeBytes = totalSize;
            info.SingleRootFolderName = (!rootHasFile && rootEntries.Count == 1)
                ? rootEntries.First()
                : null;
            info.EngineUsed = Path.GetFileNameWithoutExtension(enginePath);
            info.IsInspected = true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            info.InspectError = ex.Message;
            info.IsInspected = true;
        }
    }

    public static string ComputeSmartDefaultDestination(ArchiveInfo info, AppSettings settings, bool createSubfolder)
    {
        if (!createSubfolder)
        {
            return info.DirectoryPath;
        }

        string candidateName = info.BaseFolderName;
        if (settings.SmartFlattenSingleRootFolder && !string.IsNullOrWhiteSpace(info.SingleRootFolderName))
        {
            candidateName = ArchiveInfo.SanitizeFolderName(info.SingleRootFolderName);
        }

        string dest = Path.Combine(info.DirectoryPath, candidateName);
        if (settings.AutoAvoidExistingFolderCollision && DirectoryHasContent(dest))
        {
            dest = GetUniqueFolderPath(info.DirectoryPath, candidateName);
        }

        return dest;
    }

    public static bool DirectoryHasContent(string path)
    {
        try
        {
            return Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any();
        }
        catch
        {
            return false;
        }
    }

    public static string GetUniqueFolderPath(string parentDir, string baseName)
    {
        for (int i = 2; i <= 999; i++)
        {
            var candidate = Path.Combine(parentDir, $"{baseName} ({i})");
            if (!Directory.Exists(candidate) && !File.Exists(candidate))
            {
                return candidate;
            }
        }
        return Path.Combine(parentDir, $"{baseName} ({DateTime.Now:HHmmss})");
    }

    public static async Task<ExtractResult> ExtractAsync(
        ArchiveInfo info,
        string destinationDir,
        bool flattenSingleRootFolder,
        string? password,
        IProgress<ExtractProgress> progress,
        CancellationToken ct)
    {
        string targetDir = Path.GetFullPath(destinationDir.Trim().Trim('"'));
        bool isTarCompound = IsCompoundTar(info.FileName);

        // If archive has a single root folder and user requested a subfolder (not parent dir),
        // extract into a temporary sibling directory and move that single folder's target cleanly
        // so we NEVER get Foo\Foo\... double nesting!
        bool shouldFlatten = flattenSingleRootFolder
            && !string.IsNullOrWhiteSpace(info.SingleRootFolderName)
            && !string.Equals(targetDir.TrimEnd('\\'), info.DirectoryPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        string? tempStageDir = null;
        string actualExtractDir = targetDir;

        try
        {
            if (shouldFlatten || isTarCompound)
            {
                string parent = Path.GetDirectoryName(targetDir) ?? info.DirectoryPath;
                Directory.CreateDirectory(parent);
                tempStageDir = Path.Combine(parent, $".qe_tmp_{Guid.NewGuid():N}");
                Directory.CreateDirectory(tempStageDir);
                actualExtractDir = tempStageDir;
            }
            else
            {
                Directory.CreateDirectory(targetDir);
            }

            // Pick best engine: UnRAR for .rar (full RAR5 + recovery + multi-volume), NanaZipC for everything else.
            ExtractResult rawResult;
            if (info.Extension == ".rar" && FindUnRar() is string unrar)
            {
                rawResult = await ExtractWithUnRarAsync(unrar, info.FilePath, actualExtractDir, password, progress, ct);
                // If UnRAR failed for a non-password, non-cancel reason, fall back to NanaZipC
                if (!rawResult.Success && !rawResult.NeedsPassword && !rawResult.WasCancelled)
                {
                    if (FindNanaZipC() is string nz)
                    {
                        rawResult = await ExtractWith7ZipAsync(nz, info.FilePath, actualExtractDir, password, progress, ct);
                    }
                }
            }
            else if (FindNanaZipC() is string nanaZipC)
            {
                rawResult = await ExtractWith7ZipAsync(nanaZipC, info.FilePath, actualExtractDir, password, progress, ct);
            }
            else if (Find7Zip() is string sevenZip)
            {
                rawResult = await ExtractWith7ZipAsync(sevenZip, info.FilePath, actualExtractDir, password, progress, ct);
            }
            else if (FindUnRar() is string unrarFallback && info.Extension == ".rar")
            {
                rawResult = await ExtractWithUnRarAsync(unrarFallback, info.FilePath, actualExtractDir, password, progress, ct);
            }
            else
            {
                return new ExtractResult(false, false, false, targetDir,
                    "Không tìm thấy công cụ giải nén (NanaZipC / 7z / UnRAR).");
            }

            if (!rawResult.Success)
            {
                CleanupTempDir(tempStageDir);
                return rawResult;
            }

            // For .tar.gz / .tar.bz2 / .tar.xz: if stage produced a single .tar file, extract that .tar too!
            if (isTarCompound && tempStageDir is not null)
            {
                var innerItems = Directory.GetFileSystemEntries(tempStageDir);
                if (innerItems.Length == 1 && innerItems[0].EndsWith(".tar", StringComparison.OrdinalIgnoreCase))
                {
                    string innerTar = innerItems[0];
                    string stage2 = tempStageDir + "_2";
                    Directory.CreateDirectory(stage2);
                    var engine = FindNanaZipC() ?? Find7Zip();
                    if (engine is not null)
                    {
                        progress.Report(new ExtractProgress(90, true, "Đang giải nén lớp TAR bên trong…"));
                        var tarRes = await ExtractWith7ZipAsync(engine, innerTar, stage2, password, progress, ct);
                        if (tarRes.Success)
                        {
                            CleanupTempDir(tempStageDir);
                            tempStageDir = stage2;
                        }
                        else
                        {
                            CleanupTempDir(stage2);
                        }
                    }
                }
            }

            if (tempStageDir is not null)
            {
                progress.Report(new ExtractProgress(98, false, "Đang sắp xếp thư mục…"));
                FinalizeStagedExtraction(tempStageDir, targetDir, shouldFlatten);
                tempStageDir = null;
            }

            progress.Report(new ExtractProgress(100, false, "Hoàn tất!"));
            return new ExtractResult(true, false, false, targetDir, null);
        }
        catch (OperationCanceledException)
        {
            CleanupTempDir(tempStageDir);
            return new ExtractResult(false, false, true, targetDir, "Đã hủy giải nén.");
        }
        catch (Exception ex)
        {
            CleanupTempDir(tempStageDir);
            return new ExtractResult(false, false, false, targetDir, ex.Message);
        }
    }

    private static void FinalizeStagedExtraction(string tempStageDir, string targetDir, bool allowFlattenSingleFolder)
    {
        try
        {
            string sourceDir = tempStageDir;
            if (allowFlattenSingleFolder)
            {
                var entries = Directory.GetFileSystemEntries(tempStageDir);
                if (entries.Length == 1 && Directory.Exists(entries[0]))
                {
                    sourceDir = entries[0];
                }
            }

            if (!Directory.Exists(targetDir))
            {
                Directory.Move(sourceDir, targetDir);
                if (sourceDir != tempStageDir)
                {
                    CleanupTempDir(tempStageDir);
                }
                return;
            }

            // Target exists — merge contents cleanly without breaking on existing folders.
            MoveDirectoryContents(sourceDir, targetDir);
            CleanupTempDir(tempStageDir);
        }
        catch
        {
            if (Directory.Exists(tempStageDir))
            {
                MoveDirectoryContents(tempStageDir, targetDir);
                CleanupTempDir(tempStageDir);
            }
        }
    }

    private static void MoveDirectoryContents(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            string destSub = Path.Combine(targetDir, Path.GetFileName(dir));
            if (!Directory.Exists(destSub))
            {
                Directory.Move(dir, destSub);
            }
            else
            {
                MoveDirectoryContents(dir, destSub);
            }
        }

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            string destFile = Path.Combine(targetDir, Path.GetFileName(file));
            File.Move(file, destFile, overwrite: true);
        }
    }

    private static async Task<ExtractResult> ExtractWithUnRarAsync(
        string unrarPath,
        string archivePath,
        string destDir,
        string? password,
        IProgress<ExtractProgress> progress,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo(unrarPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.Unicode,
            StandardErrorEncoding = Encoding.Unicode,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("x");
        psi.ArgumentList.Add("-o+");
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-scu");
        psi.ArgumentList.Add(string.IsNullOrEmpty(password) ? "-p-" : $"-p{password}");
        psi.ArgumentList.Add(archivePath);
        psi.ArgumentList.Add(destDir.TrimEnd('\\') + @"\");

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Không khởi chạy được UnRAR.");
        using var reg = ct.Register(() => TryKill(proc));

        progress.Report(new ExtractProgress(0, false, "Đang giải nén bằng UnRAR…"));
        var errBuilder = new StringBuilder();
        var errTask = ReadStreamWithProgressAsync(proc.StandardError, line =>
        {
            if (!string.IsNullOrWhiteSpace(line)) errBuilder.AppendLine(line);
        }, ct);

        int lastPct = -1;
        await ReadStreamWithProgressAsync(proc.StandardOutput, line =>
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            var m = PercentRegex.Match(line);
            if (m.Success && int.TryParse(m.Groups["pct"].Value, out int pct) && pct is >= 0 and <= 100)
            {
                if (pct != lastPct)
                {
                    lastPct = pct;
                    string label = line.Trim();
                    if (label.Length > 72) label = label[..72] + "…";
                    progress.Report(new ExtractProgress(pct, false, $"{pct}%  ·  {label}"));
                }
            }
            else if (line.StartsWith("Extracting", StringComparison.OrdinalIgnoreCase))
            {
                var name = line.Length > 11 ? Path.GetFileName(line[11..].Trim()) : line.Trim();
                progress.Report(new ExtractProgress(Math.Max(0, lastPct), lastPct < 0, $"Đang giải nén {name}…"));
            }
        }, ct);

        await errTask;
        await proc.WaitForExitAsync(ct);

        string err = errBuilder.ToString();
        if (proc.ExitCode == 0)
        {
            return new ExtractResult(true, false, false, destDir, null);
        }

        if (proc.ExitCode == 11
            || err.Contains("wrong password", StringComparison.OrdinalIgnoreCase)
            || err.Contains("password", StringComparison.OrdinalIgnoreCase)
            || err.Contains("encrypted", StringComparison.OrdinalIgnoreCase))
        {
            return new ExtractResult(false, true, false, destDir,
                string.IsNullOrEmpty(password) ? "File này cần mật khẩu để giải nén." : "Mật khẩu chưa đúng. Vui lòng thử lại.");
        }

        string msg = string.IsNullOrWhiteSpace(err) ? $"UnRAR trả về lỗi ({proc.ExitCode})." : err.Trim();
        return new ExtractResult(false, false, false, destDir, msg);
    }

    private static async Task<ExtractResult> ExtractWith7ZipAsync(
        string enginePath,
        string archivePath,
        string destDir,
        string? password,
        IProgress<ExtractProgress> progress,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo(enginePath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("x");
        psi.ArgumentList.Add("-y");
        psi.ArgumentList.Add("-aoa");
        psi.ArgumentList.Add("-bsp1");
        psi.ArgumentList.Add("-sccUTF-8");
        psi.ArgumentList.Add(string.IsNullOrEmpty(password) ? "-p" : $"-p{password}");
        psi.ArgumentList.Add($"-o{destDir}");
        psi.ArgumentList.Add(archivePath);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Không khởi chạy được trình giải nén.");
        using var reg = ct.Register(() => TryKill(proc));

        progress.Report(new ExtractProgress(0, true, "Đang giải nén…"));
        var errBuilder = new StringBuilder();
        var errTask = ReadStreamWithProgressAsync(proc.StandardError, line =>
        {
            if (!string.IsNullOrWhiteSpace(line)) errBuilder.AppendLine(line);
        }, ct);

        int lastPct = -1;
        await ReadStreamWithProgressAsync(proc.StandardOutput, line =>
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            var m = PercentRegex.Match(line);
            if (m.Success && int.TryParse(m.Groups["pct"].Value, out int pct) && pct is >= 0 and <= 100)
            {
                if (pct != lastPct)
                {
                    lastPct = pct;
                    string afterPct = line[(m.Index + m.Length)..].Trim().TrimStart('-').Trim();
                    string detail = string.IsNullOrWhiteSpace(afterPct) ? "Đang giải nén…" : afterPct;
                    if (detail.Length > 72) detail = "…" + detail[^70..];
                    progress.Report(new ExtractProgress(pct, false, $"{pct}%  ·  {detail}"));
                }
            }
        }, ct);

        await errTask;
        await proc.WaitForExitAsync(ct);

        string err = errBuilder.ToString();
        if (proc.ExitCode == 0)
        {
            return new ExtractResult(true, false, false, destDir, null);
        }

        if (err.Contains("Wrong password", StringComparison.OrdinalIgnoreCase)
            || err.Contains("encrypted", StringComparison.OrdinalIgnoreCase)
            || err.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            return new ExtractResult(false, true, false, destDir,
                string.IsNullOrEmpty(password) ? "File này cần mật khẩu để giải nén." : "Mật khẩu chưa đúng. Vui lòng thử lại.");
        }

        string msg = string.IsNullOrWhiteSpace(err) ? $"Trình giải nén trả về lỗi ({proc.ExitCode})." : err.Trim();
        return new ExtractResult(false, false, false, destDir, msg);
    }

    private static async Task ReadStreamWithProgressAsync(StreamReader reader, Action<string> onLine, CancellationToken ct)
    {
        var buffer = new char[1024];
        var sb = new StringBuilder();
        while (!ct.IsCancellationRequested)
        {
            int read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
            if (read <= 0) break;

            for (int i = 0; i < read; i++)
            {
                char ch = buffer[i];
                if (ch is '\r' or '\n' or '\b')
                {
                    if (sb.Length > 0)
                    {
                        onLine(sb.ToString());
                        sb.Clear();
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
        }

        if (sb.Length > 0)
        {
            onLine(sb.ToString());
        }
    }

    private static bool IsCompoundTar(string fileName)
    {
        var lower = fileName.ToLowerInvariant();
        return lower.EndsWith(".tar.gz", StringComparison.Ordinal)
            || lower.EndsWith(".tar.bz2", StringComparison.Ordinal)
            || lower.EndsWith(".tar.xz", StringComparison.Ordinal)
            || lower.EndsWith(".tar.z", StringComparison.Ordinal)
            || lower.EndsWith(".tgz", StringComparison.Ordinal)
            || lower.EndsWith(".tbz2", StringComparison.Ordinal)
            || lower.EndsWith(".txz", StringComparison.Ordinal);
    }

    private static void TryKill(Process proc)
    {
        try
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
            }
        }
        catch { }
    }

    private static void CleanupTempDir(string? dir)
    {
        if (string.IsNullOrEmpty(dir)) return;
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch { }
    }
}
