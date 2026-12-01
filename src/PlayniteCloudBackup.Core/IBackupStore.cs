using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace PlayniteCloudBackup.Core
{
    public sealed class CloudBackupEntry
    {
        public string Name { get; set; }
        public long Size { get; set; }
        public DateTime LastModifiedUtc { get; set; }
    }

    /// Unified cloud backup store interface; the remote is a flat list of zips.
    public interface IBackupStore
    {
        Task<IReadOnlyList<CloudBackupEntry>> ListAsync(CancellationToken ct = default);
        Task UploadAsync(string name, string filePath, CancellationToken ct = default);
        Task DownloadAsync(string name, string destinationPath, CancellationToken ct = default);
        Task DeleteAsync(string name, CancellationToken ct = default);
    }
}
