using Car.Application.Abstractions;

namespace Car.Infrastructure.Attachments;

public sealed class LocalAttachmentStore(string rootPath) : IAttachmentStore
{
    public async Task SaveAsync(string storedName, Stream content, CancellationToken cancellationToken)
    {
        var path = SafePath(storedName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        await content.CopyToAsync(file, cancellationToken);
    }

    public Task<Stream?> OpenReadAsync(string storedName, CancellationToken cancellationToken)
    {
        var path = SafePath(storedName);
        if (!File.Exists(path))
            return Task.FromResult<Stream?>(null);
        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        return Task.FromResult<Stream?>(stream);
    }

    private string SafePath(string storedName)
    {
        if (storedName.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(storedName))
            throw new InvalidOperationException("Stored name is not a relative storage key.");
        var path = Path.GetFullPath(Path.Combine(rootPath, storedName.Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(rootPath);
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Stored name escapes the attachment folder.");
        return path;
    }
}
