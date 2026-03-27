using System.Collections.Concurrent;
using System.Net.Http;
using System.Windows.Media.Imaging;

namespace deskOTP.Services;

public static class FaviconService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly ConcurrentDictionary<string, BitmapImage?> MemCache = [];
    private static readonly ConcurrentQueue<string> InsertionOrder = [];
    private static readonly SemaphoreSlim Throttle = new(4, 4);
    private const int MaxCacheEntries = 500;

    private static readonly string CacheDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "deskOTP", "favicons");

    public static async Task<BitmapImage?> FetchAsync(string issuer)
    {
        if (string.IsNullOrWhiteSpace(issuer))
            return null;

        var key = NormalizeIssuer(issuer);
        if (key.Length == 0 || key.Length > 63)
            return null;

        // 1. Check memory cache
        if (MemCache.TryGetValue(key, out var cached))
            return cached;

        // 2. Check disk cache
        var diskImage = LoadFromDisk(key);
        if (diskImage != null)
        {
            CacheWithLimit(key, diskImage);
            return diskImage;
        }

        // 3. Fetch from web (throttled to avoid startup network storm)
        await Throttle.WaitAsync();
        try
        {
            // Re-check after acquiring throttle
            if (MemCache.TryGetValue(key, out var cached2))
                return cached2;

            Directory.CreateDirectory(CacheDir);

            // Use favicon proxy services only (no direct requests to arbitrary domains)
            string domain = $"{key}.com";
            var urls = new[]
            {
                $"https://www.google.com/s2/favicons?domain={domain}&sz=64",
                $"https://icons.duckduckgo.com/ip3/{domain}.ico",
            };

            foreach (var url in urls)
            {
                try
                {
                    var bytes = await Http.GetByteArrayAsync(url);
                    if (bytes.Length < 50) continue;

                    var image = BytesToImage(bytes);
                    if (image == null) continue;

                    SaveToDisk(key, bytes);
                    CacheWithLimit(key, image);
                    return image;
                }
                catch
                {
                    continue;
                }
            }

            CacheWithLimit(key, null);
            return null;
        }
        finally
        {
            Throttle.Release();
        }
    }

    private static void CacheWithLimit(string key, BitmapImage? image)
    {
        if (MemCache.TryAdd(key, image))
        {
            InsertionOrder.Enqueue(key);

            // Evict oldest entries when over limit
            while (MemCache.Count > MaxCacheEntries && InsertionOrder.TryDequeue(out var oldest))
                MemCache.TryRemove(oldest, out _);
        }
        else
        {
            MemCache[key] = image;
        }
    }

    private static BitmapImage? LoadFromDisk(string key)
    {
        var path = Path.Combine(CacheDir, $"{key}.png");
        if (!File.Exists(path)) return null;

        try
        {
            var bytes = File.ReadAllBytes(path);
            return BytesToImage(bytes);
        }
        catch
        {
            return null;
        }
    }

    private static void SaveToDisk(string key, byte[] bytes)
    {
        try
        {
            var path = Path.Combine(CacheDir, $"{key}.png");
            File.WriteAllBytes(path, bytes);
        }
        catch { }
    }

    private static BitmapImage? BytesToImage(byte[] bytes)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            using var ms = new MemoryStream(bytes);
            image.StreamSource = ms;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 64;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private static string NormalizeIssuer(string issuer)
    {
        var chars = issuer.Where(char.IsLetterOrDigit).ToArray();
        return new string(chars).ToLowerInvariant();
    }
}
