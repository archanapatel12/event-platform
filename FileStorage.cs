namespace EventPlatform.Services;

/// <summary>Saves uploaded images to wwwroot/uploads. Swap this class for Cloudinary/S3 later without touching controllers.</summary>
public class FileStorage
{
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
    private const long MaxBytes = 3 * 1024 * 1024;
    private readonly string _root;

    public FileStorage(IWebHostEnvironment env)
    {
        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        _root = Path.Combine(webRoot, "uploads");
        Directory.CreateDirectory(_root);
    }

    /// <returns>(web path, null) on success, (null, null) when no file was sent, (null, message) on a validation error.</returns>
    public async Task<(string? Path, string? Error)> SaveImageAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0) return (null, null);

        var ext = System.IO.Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext)) return (null, "Images must be JPG, PNG, WEBP or GIF.");
        if (!file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return (null, "That file is not an image.");
        if (file.Length > MaxBytes) return (null, "Images must be 3 MB or smaller.");

        var name = Guid.NewGuid().ToString("N") + ext;
        await using var stream = File.Create(System.IO.Path.Combine(_root, name));
        await file.CopyToAsync(stream);
        return ("/uploads/" + name, null);
    }

    public void Delete(string? webPath)
    {
        if (string.IsNullOrWhiteSpace(webPath) || !webPath.StartsWith("/uploads/")) return;
        var full = System.IO.Path.Combine(_root, System.IO.Path.GetFileName(webPath));
        try { if (File.Exists(full)) File.Delete(full); }
        catch (IOException) { /* best effort */ }
    }
}
