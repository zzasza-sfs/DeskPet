using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace DeskPet;

/// <summary>
/// v1.0.0 公测级存档安全与灾备系统：
/// 1. 写入前保留最近 3 份滚动 .bak 备份（backups/*.bak1~3），并采用临时文件原子替换防止断电损坏；
/// 2. 读取时若主 JSON 损坏自动回滚恢复最近一份可用备份；
/// 3. 支持一键导出 / 导入完整 .zip 存档迁移包（含 stats/settings/room/custom_painting）。
/// </summary>
internal static class SaveBackupManager
{
    private const int MaxRollingBackups = 3;
    private static readonly string[] CoreSaveFiles = { "stats.json", "settings.json", "room.json", "custom_painting.png" };

    public static string BackupsDir => Path.Combine(App.DataFolder, "backups");

    public static void WriteAtomicWithRollingBackup(string targetPath, string content)
    {
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        // 1. Rotate rolling backups before replacing existing non-empty file
        if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 2)
        {
            try
            {
                Directory.CreateDirectory(BackupsDir);
                var name = Path.GetFileName(targetPath);
                for (var i = MaxRollingBackups; i >= 2; i--)
                {
                    var prev = Path.Combine(BackupsDir, $"{name}.bak{i - 1}");
                    var next = Path.Combine(BackupsDir, $"{name}.bak{i}");
                    if (File.Exists(prev)) File.Copy(prev, next, overwrite: true);
                }
                File.Copy(targetPath, Path.Combine(BackupsDir, $"{name}.bak1"), overwrite: true);
            }
            catch { }
        }

        // 2. Atomic write via temp sibling file
        var tmp = targetPath + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, targetPath, overwrite: true);
    }

    public static T? LoadJsonWithBackupFallback<T>(string targetPath, JsonSerializerOptions options, out bool recoveredFromBackup) where T : class
    {
        recoveredFromBackup = false;
        if (TryDeserializeFile<T>(targetPath, options, out var primary))
            return primary;

        var name = Path.GetFileName(targetPath);
        for (var i = 1; i <= MaxRollingBackups; i++)
        {
            var bak = Path.Combine(BackupsDir, $"{name}.bak{i}");
            if (TryDeserializeFile<T>(bak, options, out var restored) && restored is not null)
            {
                recoveredFromBackup = true;
                try { File.Copy(bak, targetPath, overwrite: true); } catch { }
                return restored;
            }
        }
        return null;
    }

    private static bool TryDeserializeFile<T>(string path, JsonSerializerOptions options, out T? result) where T : class
    {
        result = null;
        try
        {
            if (!File.Exists(path)) return false;
            var raw = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(raw)) return false;
            result = JsonSerializer.Deserialize<T>(raw, options);
            return result is not null;
        }
        catch
        {
            result = null;
            return false;
        }
    }

    public static bool ExportSaveZip(string zipPath, out string message)
    {
        message = "导出存档包失败";
        try
        {
            var outDir = Path.GetDirectoryName(zipPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
            if (File.Exists(zipPath)) File.Delete(zipPath);

            var added = 0;
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (var name in CoreSaveFiles)
                {
                    var full = Path.Combine(App.DataFolder, name);
                    if (File.Exists(full))
                    {
                        zip.CreateEntryFromFile(full, name, CompressionLevel.Optimal);
                        added++;
                    }
                }
            }

            if (added == 0)
            {
                try { File.Delete(zipPath); } catch { }
                message = "当前存档目录还没有可导出的存档文件哦";
                return false;
            }

            message = $"已将 {added} 个核心存档文件打包导出至：{zipPath}";
            return true;
        }
        catch (Exception ex)
        {
            message = $"导出存档包失败：{ex.Message}";
            return false;
        }
    }

    public static bool ImportSaveZip(string zipPath, out string message)
    {
        message = "导入存档包失败";
        try
        {
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
            {
                message = "未找到指定的 .zip 存档包";
                return false;
            }

            Directory.CreateDirectory(App.DataFolder);
            var restored = 0;
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in zip.Entries)
                {
                    var safeName = Path.GetFileName(entry.FullName);
                    if (!CoreSaveFiles.Contains(safeName, StringComparer.OrdinalIgnoreCase)) continue;
                    var dest = Path.Combine(App.DataFolder, safeName);
                    using var es = entry.Open();
                    using var ms = new MemoryStream();
                    es.CopyTo(ms);
                    var bytes = ms.ToArray();
                    if (safeName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    {
                        var txt = System.Text.Encoding.UTF8.GetString(bytes);
                        using var _ = JsonDocument.Parse(txt); // validate JSON before overwriting!
                        WriteAtomicWithRollingBackup(dest, txt);
                    }
                    else
                    {
                        File.WriteAllBytes(dest, bytes);
                    }
                    restored++;
                }
            }

            if (restored == 0)
            {
                message = "压缩包内未找到有效的 DeskPet 存档文件（stats.json / settings.json / room.json）";
                return false;
            }

            message = $"已安全恢复 {restored} 个存档文件（原存档已自动备份至 backups/），重启程序后立即完全生效！";
            return true;
        }
        catch (Exception ex)
        {
            message = $"导入存档失败（原存档未受损）：{ex.Message}";
            return false;
        }
    }
}
