using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using PlayniteCloudBackup.Core;
using Xunit;

public class SyncServiceTests : IDisposable
{
    private readonly string dir;

    public SyncServiceTests()
    {
        dir = Path.Combine(Path.GetTempPath(), "pcb-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
    }

    public void Dispose()
    {
        Directory.Delete(dir, true);
    }

    private string WriteZip(string name)
    {
        var p = Path.Combine(dir, name);
        File.WriteAllBytes(p, new byte[] { 0x50, 0x4b, 0x03, 0x04, 1, 2, 3 });
        File.SetLastWriteTimeUtc(p, DateTime.UtcNow);
        return p;
    }

    [Fact]
    public async Task Sync_uploads_backups_missing_from_store()
    {
        var store = new FakeBackupStore();
        var svc = new BackupSyncService(store, new BackupSyncOptions { AutoBackupDir = dir, RetentionCount = 5 });
        WriteZip("playnite_20261201.zip");
        WriteZip("playnite_20261202.zip");

        var result = await svc.SyncAsync();

        Assert.Equal(new[] { "playnite_20261201.zip", "playnite_20261202.zip" }, result.Uploaded);
        Assert.Empty(result.Deleted);
        Assert.Equal(2, (await store.ListAsync()).Count);
    }

    [Fact]
    public async Task Sync_skips_backups_already_uploaded()
    {
        var store = new FakeBackupStore();
        WriteZip("playnite_20261201.zip");
        var svc = new BackupSyncService(store, new BackupSyncOptions { AutoBackupDir = dir, RetentionCount = 5 });
        await svc.SyncAsync();
        store.Uploads.Clear();

        var result = await svc.SyncAsync();

        Assert.Empty(result.Uploaded);
        Assert.Empty(result.Deleted);
    }

    [Fact]
    public async Task Sync_rotates_oldest_backups_beyond_retention()
    {
        var store = new FakeBackupStore();
        var svc = new BackupSyncService(store, new BackupSyncOptions { AutoBackupDir = dir, RetentionCount = 2 });
        WriteZip("a_oldest.zip");
        await Task.Delay(20);
        WriteZip("b_middle.zip");
        await Task.Delay(20);
        WriteZip("c_newest.zip");

        var result = await svc.SyncAsync();

        Assert.Contains("a_oldest.zip", result.Deleted);
        Assert.Equal(2, (await store.ListAsync()).Count);
        Assert.DoesNotContain(await store.ListAsync(), e => e.Name == "a_oldest.zip");
    }

    [Fact]
    public async Task Sync_ignores_non_zip_files_and_missing_dir()
    {
        var store = new FakeBackupStore();
        File.WriteAllText(Path.Combine(dir, "notes.txt"), "x");
        var svc = new BackupSyncService(store, new BackupSyncOptions { AutoBackupDir = dir, RetentionCount = 5 });

        var result = await svc.SyncAsync();

        Assert.Empty(result.Uploaded);

        var missing = new BackupSyncService(store, new BackupSyncOptions { AutoBackupDir = Path.Combine(dir, "nope"), RetentionCount = 5 });
        var r2 = await missing.SyncAsync();
        Assert.Empty(r2.Uploaded);
        Assert.Empty(r2.Deleted);
    }
}

public class FakeBackupStore : IBackupStore
{
    public List<CloudBackupEntry> entries = new List<CloudBackupEntry>();
    public Dictionary<string, byte[]> content = new Dictionary<string, byte[]>();
    public List<string> Uploads = new List<string>();

    public Task DeleteAsync(string name, CancellationToken ct = default)
    {
        entries.RemoveAll(e => e.Name == name);
        return Task.CompletedTask;
    }

    public Task DownloadAsync(string name, string destinationPath, CancellationToken ct = default)
    {
        var e = entries.Find(x => x.Name == name) ?? throw new InvalidOperationException("no entry " + name);
        File.WriteAllBytes(destinationPath, content[name]);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CloudBackupEntry>> ListAsync(CancellationToken ct = default)
    {
        return Task.FromResult((IReadOnlyList<CloudBackupEntry>)entries.AsReadOnly());
    }

    public Task UploadAsync(string name, string filePath, CancellationToken ct = default)
    {
        Uploads.Add(name);
        entries.RemoveAll(e => e.Name == name);
        entries.Add(new CloudBackupEntry
        {
            Name = name,
            Size = new FileInfo(filePath).Length,
            LastModifiedUtc = File.GetLastWriteTimeUtc(filePath),
        });
        content[name] = File.ReadAllBytes(filePath);
        return Task.CompletedTask;
    }
}
