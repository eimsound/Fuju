using Fuju.Platform;

namespace Fuju.Android;

public sealed partial class AndroidPlatform : IPlatformStorageAccess
{
    /// <inheritdoc/>
    /// <remarks>A token is a document's URI, whose permission <see cref="StorageItem.Remember"/> persisted: see <see cref="AndroidStorage"/>.</remarks>
    public Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (!token.StartsWith(AndroidStorage.TokenPrefix, StringComparison.Ordinal))
            return Task.FromResult<StorageItem?>(null);
        // Restoring asks the document's provider whether it still exists.
        return Task.Run(() => AndroidStorage.Restore(token), cancellationToken);
    }
}
