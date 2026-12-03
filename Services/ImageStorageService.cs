using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;

namespace Ordella_deliverable2.Services;

public sealed record ImageUploadResult(bool Success, string? Url, string? Error)
{
    public static ImageUploadResult Fail(string error) => new(false, null, error);
}

public interface IImageStorageService
{
    long MaxBytes { get; }
    Task<ImageUploadResult> SaveAsync(IFormFile file, string folder);
    /// <summary>Deletes an uploaded file if no shop or product references it any more.</summary>
    Task DeleteIfUnusedAsync(string? url);
}

/// <summary>
/// Validated image uploads stored on the local file system under /uploads/{shops|products}.
/// * Only .jpg/.jpeg/.png/.webp, max size from config, and the file signature (magic bytes) must match.
/// * The client filename is ignored: files get a random server-side name.
/// * Paths are resolved and checked to stay inside the uploads root (no path traversal).
/// Storage root: config "Uploads:PhysicalPath" or wwwroot/uploads (see DEPLOYMENT_AZURE.md).
/// </summary>
public sealed class ImageStorageService : IImageStorageService
{
    public static readonly string[] Folders = { "shops", "products" };
    private static readonly Regex StoredName = new("^[a-f0-9]{32}\\.(jpg|png|webp)$", RegexOptions.Compiled);
    private readonly string _root;
    private readonly IRepository<Shop> _shops;
    private readonly IRepository<Product> _products;
    private readonly ILogger<ImageStorageService> _logger;

    public ImageStorageService(IUploadPaths paths, IRepository<Shop> shops, IRepository<Product> products, IConfiguration config, ILogger<ImageStorageService> logger)
    {
        _root = paths.Root;
        _shops = shops; _products = products; _logger = logger;
        MaxBytes = config.GetValue<long?>("Uploads:MaxBytes") ?? 5 * 1024 * 1024;
    }

    public long MaxBytes { get; }

    public async Task<ImageUploadResult> SaveAsync(IFormFile file, string folder)
    {
        if (!Folders.Contains(folder)) throw new ArgumentException("Unknown upload folder.", nameof(folder));
        if (file is null || file.Length == 0) return ImageUploadResult.Fail("Please choose an image file.");
        if (file.Length > MaxBytes) return ImageUploadResult.Fail($"Images must be {MaxBytes / (1024 * 1024)} MB or smaller.");

        var ext = Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
        var expected = ext switch { ".jpg" or ".jpeg" => "jpg", ".png" => "png", ".webp" => "webp", _ => null };
        if (expected is null) return ImageUploadResult.Fail("Only JPG, JPEG, PNG and WebP images are allowed.");

        var header = new byte[12];
        await using (var peek = file.OpenReadStream())
        {
            var read = await peek.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
            if (read < header.Length || DetectFormat(header) != expected)
                return ImageUploadResult.Fail("The file content is not a valid JPG, PNG or WebP image.");
        }

        var dir = Path.Combine(_root, folder);
        Directory.CreateDirectory(dir);
        var name = $"{Guid.NewGuid():N}.{expected}";
        var fullPath = Path.GetFullPath(Path.Combine(dir, name));
        if (!fullPath.StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return ImageUploadResult.Fail("Invalid upload path.");

        await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write))
            await file.CopyToAsync(target);
        return new ImageUploadResult(true, $"/uploads/{folder}/{name}", null);
    }

    public async Task DeleteIfUnusedAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/uploads/", StringComparison.Ordinal)) return; // external/legacy URLs are never touched
        var parts = url.Split('/', StringSplitOptions.RemoveEmptyEntries); // uploads, folder, file
        if (parts.Length != 3 || !Folders.Contains(parts[1]) || !StoredName.IsMatch(parts[2])) return;

        var referenced = await _shops.AnyAsync(s => s.BannerUrl == url || s.LogoUrl == url)
                         || await _products.AnyAsync(p => p.ImageUrl == url);
        if (referenced) return;

        var dir = Path.GetFullPath(Path.Combine(_root, parts[1]));
        var fullPath = Path.GetFullPath(Path.Combine(dir, parts[2]));
        if (!fullPath.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return;
        try { if (File.Exists(fullPath)) File.Delete(fullPath); }
        catch (IOException ex) { _logger.LogWarning(ex, "Could not delete obsolete upload {File}", parts[2]); }
    }

    internal static string? DetectFormat(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return "jpg";
        if (h.Length >= 8 && h[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "png";
        if (h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h[8..12].SequenceEqual("WEBP"u8)) return "webp";
        return null;
    }
}

public interface IUploadPaths { string Root { get; } }

public sealed class UploadPaths : IUploadPaths
{
    public UploadPaths(IConfiguration config, IWebHostEnvironment env)
    {
        var configured = config["Uploads:PhysicalPath"];
        Root = Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ? Path.Combine(env.WebRootPath, "uploads") : configured);
        foreach (var f in ImageStorageService.Folders) Directory.CreateDirectory(Path.Combine(Root, f));
    }
    public string Root { get; }
}
