using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DeskPet;

internal enum FeedFlavor
{
    TempJunk,
    MediaFeast,
    ArchiveNut,
    CodeSnack,
    Document,
    Mixed
}

/// <summary>
/// 把文件送入回收站。全程走 FOF_ALLOWUNDO，确保可恢复；
/// 若文件过大导致无法进回收站，FOF_WANTNUKEWARNING 会先弹系统确认框而不是直接抹掉。
/// </summary>
internal static class RecycleBin
{
    private const uint FoDelete = 0x0003;

    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;
    private const ushort FofWantNukeWarning = 0x4000;

    private static readonly HashSet<string> TempExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".tmp", ".log", ".bak", ".cache", ".old", ".dmp", ".crdownload"
    };

    private static readonly HashSet<string> MediaExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".psd",
        ".mp4", ".mov", ".mkv", ".avi", ".wmv", ".mp3", ".wav", ".flac"
    };

    private static readonly HashSet<string> ArchiveExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".iso"
    };

    private static readonly HashSet<string> CodeExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".py", ".js", ".ts", ".jsx", ".tsx", ".cpp", ".c", ".h",
        ".java", ".go", ".rs", ".json", ".xml", ".xaml", ".html", ".css", ".sql", ".sh", ".bat"
    };

    private static readonly HashSet<string> DocExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".doc", ".docx", ".pdf", ".xls", ".xlsx", ".ppt", ".pptx", ".csv"
    };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr Hwnd;
        public uint Func;
        [MarshalAs(UnmanagedType.LPWStr)] public string From;
        [MarshalAs(UnmanagedType.LPWStr)] public string? To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool AnyOperationsAborted;
        public IntPtr NameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOpStruct op);

    internal sealed record FeedResult(bool Success, long Bytes, int Count, string Message);

    /// <summary>
    /// 按拖入文件的后缀与体积判断"食材口味"，用于给予差异化饱食加成和专属吐槽。
    /// </summary>
    public static FeedFlavor Classify(IReadOnlyList<string> paths, long totalBytes)
    {
        if (paths.Count == 0) return FeedFlavor.Mixed;

        var counts = new Dictionary<FeedFlavor, int>();
        foreach (var p in paths)
        {
            var ext = Path.GetExtension(p);
            var flavor =
                TempExts.Contains(ext) ? FeedFlavor.TempJunk :
                MediaExts.Contains(ext) ? FeedFlavor.MediaFeast :
                ArchiveExts.Contains(ext) ? FeedFlavor.ArchiveNut :
                CodeExts.Contains(ext) ? FeedFlavor.CodeSnack :
                DocExts.Contains(ext) ? FeedFlavor.Document :
                FeedFlavor.Mixed;

            counts[flavor] = counts.GetValueOrDefault(flavor) + 1;
        }

        // 大体积文件优先视作豪华大餐
        if (totalBytes >= 15L * 1024 * 1024 && !counts.ContainsKey(FeedFlavor.ArchiveNut))
            return FeedFlavor.MediaFeast;

        var top = counts.OrderByDescending(kv => kv.Value).First();
        if (top.Key != FeedFlavor.Mixed) return top.Key;

        return totalBytes >= 10L * 1024 * 1024 ? FeedFlavor.MediaFeast : FeedFlavor.Mixed;
    }

    public static double GetFlavorMultiplier(FeedFlavor flavor) => flavor switch
    {
        FeedFlavor.MediaFeast => 1.25,
        FeedFlavor.CodeSnack => 1.20,
        FeedFlavor.ArchiveNut => 1.15,
        FeedFlavor.TempJunk => 1.10,
        FeedFlavor.Document => 1.05,
        _ => 1.0
    };

    public static string GetFlavorLabel(FeedFlavor flavor) => flavor switch
    {
        FeedFlavor.TempJunk => "脆脆小零食",
        FeedFlavor.MediaFeast => "豪华大餐",
        FeedFlavor.ArchiveNut => "硬壳坚果",
        FeedFlavor.CodeSnack => "烧脑营养餐",
        FeedFlavor.Document => "纸香小饼干",
        _ => "什锦便当"
    };

    /// <summary>
    /// 在独立的 STA 后台线程执行统计与删除，避免删除大量文件时阻塞界面。
    /// SHFileOperation 要求 STA，因此不能用 Task.Run 直接包裹。
    /// 不向后台线程传窗口句柄——静默模式下不需要 owner，跨线程句柄反而不安全。
    /// </summary>
    public static Task<FeedResult> ProcessAsync(IReadOnlyList<string> paths)
    {
        var tcs = new TaskCompletionSource<FeedResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                var bytes = MeasureSize(paths);
                var ok = TryDelete(paths, IntPtr.Zero, out var message);
                tcs.TrySetResult(new FeedResult(ok, bytes, paths.Count, message));
            }
            catch (Exception ex)
            {
                tcs.TrySetResult(new FeedResult(false, 0, paths.Count, ex.Message));
            }
        })
        {
            IsBackground = true,
            Name = "DeskPet.RecycleBin"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return tcs.Task;
    }

    /// <summary>
    /// 统计待清理路径的总字节数。用于累计"帮你释放了多少空间"，统计失败时按 0 处理。
    /// </summary>
    public static long MeasureSize(IReadOnlyList<string> paths)
    {
        long total = 0;

        foreach (var path in paths)
        {
            try
            {
                if (File.Exists(path))
                {
                    total += new FileInfo(path).Length;
                }
                else if (Directory.Exists(path))
                {
                    foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            total += new FileInfo(file).Length;
                        }
                        catch
                        {
                            // 单个文件不可读时跳过
                        }
                    }
                }
            }
            catch
            {
                // 目录不可枚举时跳过
            }
        }

        return total;
    }

    public static bool TryDelete(IReadOnlyList<string> paths, IntPtr owner, out string message)
    {
        message = string.Empty;

        if (paths.Count == 0)
        {
            message = "没有可处理的项目";
            return false;
        }

        var from = string.Join('\0', paths) + "\0\0";

        var op = new ShFileOpStruct
        {
            Hwnd = owner,
            Func = FoDelete,
            From = from,
            To = null,
            Flags = (ushort)(FofAllowUndo | FofNoConfirmation | FofNoErrorUi | FofSilent | FofWantNukeWarning),
            AnyOperationsAborted = false,
            NameMappings = IntPtr.Zero,
            ProgressTitle = null
        };

        var result = SHFileOperation(ref op);

        if (op.AnyOperationsAborted)
        {
            message = "操作已取消";
            return false;
        }

        if (result != 0)
        {
            message = result switch
            {
                2 => "文件已不存在或已被移动",
                3 => "路径不存在，可能是文件正在被移动",
                5 => "没有权限访问该项目",
                32 => "文件正被其他程序占用",
                0x7C => "路径格式无效",
                _ => $"送入回收站失败（错误码 {result}）"
            };
            return false;
        }

        return true;
    }
}
