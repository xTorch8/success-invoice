using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Exceptions;

namespace SuccessInvoice.Infrastructure.Storage;

public sealed record StoredBlobResult(
    string Container,
    string BlobPath,
    string ContentType,
    long SizeBytes);

public sealed record DownloadedBlobResult(
    Stream Content,
    string ContentType,
    string FileName);

public interface IBlobStorageService
{
    string ProviderName { get; }

    Task<StoredBlobResult> UploadAsync(
        string containerName,
        string blobPath,
        Stream content,
        string contentType,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default);

    Task<DownloadedBlobResult?> DownloadAsync(
        string containerName,
        string blobPath,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string containerName,
        string blobPath,
        CancellationToken cancellationToken = default);

    Task<(bool Healthy, string Description)> CheckHealthAsync(CancellationToken cancellationToken = default);
}

public sealed class LocalBlobStorageService : IBlobStorageService
{
    private readonly string _rootDirectory;
    private readonly ILogger<LocalBlobStorageService> _logger;

    public string ProviderName => "Local";

    public LocalBlobStorageService(
        IOptions<StorageSettings> options,
        IHostEnvironment environment,
        ILogger<LocalBlobStorageService> logger)
    {
        _logger = logger;
        var configured = options.Value.LocalRootPath;
        _rootDirectory = Path.IsPathRooted(configured)
            ? configured
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", configured));
        Directory.CreateDirectory(_rootDirectory);
    }

    public async Task<StoredBlobResult> UploadAsync(
        string containerName,
        string blobPath,
        Stream content,
        string contentType,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePath(containerName, blobPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fileStream, cancellationToken);
        var size = fileStream.Length;

        var metaPath = fullPath + ".meta";
        await File.WriteAllTextAsync(metaPath, contentType, cancellationToken);

        _logger.LogDebug("Stored local blob mirror at {Container}/{BlobPath} ({Size} bytes)", containerName, blobPath, size);
        return new StoredBlobResult(containerName, blobPath, contentType, size);
    }

    public async Task<DownloadedBlobResult?> DownloadAsync(
        string containerName,
        string blobPath,
        CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePath(containerName, blobPath);
        if (!File.Exists(fullPath)) return null;

        var metaPath = fullPath + ".meta";
        var contentType = File.Exists(metaPath)
            ? (await File.ReadAllTextAsync(metaPath, cancellationToken)).Trim()
            : "application/octet-stream";

        var memory = new MemoryStream();
        await using (var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await fs.CopyToAsync(memory, cancellationToken);
        }
        memory.Position = 0;

        return new DownloadedBlobResult(memory, contentType, Path.GetFileName(fullPath));
    }

    public Task DeleteAsync(string containerName, string blobPath, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePath(containerName, blobPath);
        if (File.Exists(fullPath)) File.Delete(fullPath);
        var metaPath = fullPath + ".meta";
        if (File.Exists(metaPath)) File.Delete(metaPath);
        return Task.CompletedTask;
    }

    public Task<(bool Healthy, string Description)> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        var exists = Directory.Exists(_rootDirectory);
        return Task.FromResult((exists, exists ? $"Local mirror ready at {_rootDirectory}" : "Local storage directory unavailable"));
    }

    private string ResolveSafePath(string containerName, string blobPath)
    {
        var normalizedRelative = blobPath.Replace('\\', '/').TrimStart('/');
        if (normalizedRelative.Contains("..", StringComparison.Ordinal))
        {
            throw new BadRequestException("Invalid blob path.", "INVALID_BLOB_PATH");
        }

        var containerDir = Path.GetFullPath(Path.Combine(_rootDirectory, containerName));
        var containerPrefix = containerDir.EndsWith(Path.DirectorySeparatorChar)
            ? containerDir
            : containerDir + Path.DirectorySeparatorChar;
        var combined = Path.GetFullPath(Path.Combine(containerDir, normalizedRelative));
        if (!combined.StartsWith(containerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("Path traversal detected.", "INVALID_BLOB_PATH");
        }

        return combined;
    }
}

public sealed class AzureBlobStorageService : IBlobStorageService
{
    private readonly BlobServiceClient _serviceClient;
    private readonly ILogger<AzureBlobStorageService> _logger;

    public string ProviderName => "AzureBlob";

    public AzureBlobStorageService(
        IOptions<StorageSettings> options,
        ILogger<AzureBlobStorageService> logger)
    {
        _logger = logger;
        var settings = options.Value;

        if (settings.UseManagedIdentity && !string.IsNullOrWhiteSpace(settings.AccountUri))
        {
            _serviceClient = new BlobServiceClient(new Uri(settings.AccountUri), new DefaultAzureCredential());
        }
        else if (!string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            _serviceClient = new BlobServiceClient(settings.ConnectionString);
        }
        else
        {
            throw new InvalidOperationException(
                "StorageSettings:Provider is set to 'AzureBlob', but neither ConnectionString nor AccountUri (with UseManagedIdentity) is configured.");
        }
    }

    public async Task<StoredBlobResult> UploadAsync(
        string containerName,
        string blobPath,
        Stream content,
        string contentType,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        var containerClient = _serviceClient.GetBlobContainerClient(containerName);
        await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);

        var blobClient = containerClient.GetBlobClient(blobPath.TrimStart('/'));
        var uploadOptions = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
            Metadata = metadata
        };

        var startPos = content.CanSeek ? content.Position : 0;
        await blobClient.UploadAsync(content, uploadOptions, cancellationToken);
        var size = content.CanSeek ? content.Length - startPos : 0;

        _logger.LogInformation("Uploaded blob to Azure Storage: {Container}/{BlobPath}", containerName, blobPath);
        return new StoredBlobResult(containerName, blobPath, contentType, size);
    }

    public async Task<DownloadedBlobResult?> DownloadAsync(
        string containerName,
        string blobPath,
        CancellationToken cancellationToken = default)
    {
        var containerClient = _serviceClient.GetBlobContainerClient(containerName);
        var blobClient = containerClient.GetBlobClient(blobPath.TrimStart('/'));

        if (!await blobClient.ExistsAsync(cancellationToken))
            return null;

        var download = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken);
        var memory = new MemoryStream();
        await download.Value.Content.CopyToAsync(memory, cancellationToken);
        memory.Position = 0;

        var contentType = download.Value.Details.ContentType ?? "application/octet-stream";
        return new DownloadedBlobResult(memory, contentType, Path.GetFileName(blobPath));
    }

    public async Task DeleteAsync(string containerName, string blobPath, CancellationToken cancellationToken = default)
    {
        var containerClient = _serviceClient.GetBlobContainerClient(containerName);
        var blobClient = containerClient.GetBlobClient(blobPath.TrimStart('/'));
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    public async Task<(bool Healthy, string Description)> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _serviceClient.GetAccountInfoAsync(cancellationToken);
            return (true, "Azure Blob Storage account reachable.");
        }
        catch (Exception ex)
        {
            return (false, $"Azure Blob Storage check failed: {ex.Message}");
        }
    }
}

