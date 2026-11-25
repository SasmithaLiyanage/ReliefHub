using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Secure evidence storage service. Validates file header magic bytes,
/// verifies file size limits, computes SHA256 hashes, and stores files outside wwwroot.
/// </summary>
public class FileStorageService : IFileStorageService
{
    private readonly string _storageDirectory;
    private const long MaxSizeBytes = 5 * 1024 * 1024; // 5 MB

    public FileStorageService(IConfiguration config)
    {
        // Store outside wwwroot in dedicated App_Data/Evidence directory
        var configuredPath = config["Storage:EvidencePath"];
        _storageDirectory = !string.IsNullOrWhiteSpace(configuredPath)
            ? configuredPath
            : Path.Combine(AppContext.BaseDirectory, "App_Data", "Evidence");

        if (!Directory.Exists(_storageDirectory))
        {
            Directory.CreateDirectory(_storageDirectory);
        }
    }

    public async Task<SavedFileResult> SaveEvidenceAsync(
        Stream fileStream,
        string originalFileName,
        string contentType,
        long sizeBytes,
        CancellationToken ct = default)
    {
        if (sizeBytes > MaxSizeBytes)
        {
            throw new AppException(400, "File size exceeds the 5 MB limit.");
        }

        string ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".pdf")
        {
            throw new AppException(400, "Invalid file format. Only JPG, PNG, and PDF files are allowed.");
        }

        // Magic bytes check
        byte[] header = new byte[8];
        int bytesRead = await fileStream.ReadAsync(header.AsMemory(0, header.Length), ct);
        if (bytesRead < 4)
        {
            throw new AppException(400, "Invalid or empty file content.");
        }

        if (!ValidateMagicBytes(header, ext))
        {
            throw new AppException(400, "File content does not match allowed magic byte signatures for JPG, PNG, or PDF.");
        }

        // Rewind stream to beginning for saving and hashing
        fileStream.Seek(0, SeekOrigin.Begin);

        string randomName = $"{Guid.NewGuid():N}{ext}";
        string fullPath = Path.Combine(_storageDirectory, randomName);

        string sha256Hex;
        long writtenBytes;

        using (var sha256 = SHA256.Create())
        using (var destinationStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var buffer = new byte[81920];
            int read;
            writtenBytes = 0;
            while ((read = await fileStream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
            {
                sha256.TransformBlock(buffer, 0, read, null, 0);
                await destinationStream.WriteAsync(buffer.AsMemory(0, read), ct);
                writtenBytes += read;
            }
            sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            sha256Hex = Convert.ToHexString(sha256.Hash ?? Array.Empty<byte>()).ToLowerInvariant();
        }

        return new SavedFileResult(randomName, sha256Hex, writtenBytes);
    }

    public Task<(Stream Stream, string ContentType, string OriginalFileName)> GetEvidenceFileAsync(
        string storedFileName,
        string contentType,
        string originalFileName,
        CancellationToken ct = default)
    {
        // Sanitize storedFileName to prevent path traversal
        string safeName = Path.GetFileName(storedFileName);
        string fullPath = Path.Combine(_storageDirectory, safeName);

        if (!File.Exists(fullPath))
        {
            throw new AppException(404, "Evidence file not found on disk.");
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult((stream, contentType, originalFileName));
    }

    public static bool ValidateMagicBytes(byte[] header, string ext)
    {
        // JPEG: FF D8 FF
        if (ext == ".jpg" || ext == ".jpeg")
        {
            return header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (ext == ".png")
        {
            return header.Length >= 8 &&
                   header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                   header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }

        // PDF: 25 50 44 46 (%PDF)
        if (ext == ".pdf")
        {
            return header.Length >= 4 &&
                   header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46;
        }

        return false;
    }
}
