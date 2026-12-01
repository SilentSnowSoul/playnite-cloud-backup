using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PlayniteCloudBackup.Core
{
    public sealed class BackupSyncOptions
    {
        public string AutoBackupDir { get; set; }
        public int RetentionCount { get; set; } = 5;
    }

    public sealed class SyncResult
    {
        public IList<string> Uploaded { get; } = new List<string>();
        public IList<string> Deleted { get; } = new List<string>();
    }

    /// Syncs the autoBackup output dir to the cloud and rotates out the oldest backups beyond the retention count.
    public sealed class BackupSyncService
    {
        private readonly IBackupStore store;
        private readonly BackupSyncOptions options;

        public BackupSyncService(IBackupStore store, BackupSyncOptions options)
        {
            this.store = store;
            this.options = options;
        }

        public async Task<SyncResult> SyncAsync(CancellationToken ct = default)
        {
            var result = new SyncResult();
            if (string.IsNullOrEmpty(options.AutoBackupDir) || !Directory.Exists(options.AutoBackupDir))
            {
                return result;
            }

            var all = (await store.ListAsync(ct)).ToList();
            var remoteNames = new HashSet<string>(all.Select(e => e.Name), StringComparer.OrdinalIgnoreCase);

            foreach (var file in Directory.GetFiles(options.AutoBackupDir, "*.zip").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(file);
                if (remoteNames.Contains(name))
                {
                    continue;
                }

                await store.UploadAsync(name, file, ct);
                result.Uploaded.Add(name);
                all.Add(new CloudBackupEntry
                {
                    Name = name,
                    Size = new FileInfo(file).Length,
                    LastModifiedUtc = File.GetLastWriteTimeUtc(file)
                });
            }

            var ordered = all.OrderByDescending(e => e.LastModifiedUtc).ThenByDescending(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var old in ordered.Skip(Math.Max(0, options.RetentionCount)))
            {
                await store.DeleteAsync(old.Name, ct);
                result.Deleted.Add(old.Name);
            }

            return result;
        }
    }
}
