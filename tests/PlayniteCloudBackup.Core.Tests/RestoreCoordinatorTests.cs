using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using PlayniteCloudBackup.Core;
using Xunit;

public class RestoreCoordinatorTests : IDisposable
{
    private readonly string dir;

    public RestoreCoordinatorTests()
    {
        dir = Path.Combine(Path.GetTempPath(), "pcb-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
    }

    public void Dispose()
    {
        Directory.Delete(dir, true);
    }

    private static byte[] MakeZip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("backup/playnite.cfg");
            using var s = entry.Open();
            s.Write(Encoding.UTF8.GetBytes("{}"));
        }
        return ms.ToArray();
    }

    private FakeBackupStore StoreWithBackup(string name, byte[] content)
    {
        var store = new FakeBackupStore();
        store.entries.Add(new CloudBackupEntry { Name = name, Size = content.Length, LastModifiedUtc = DateTime.UtcNow });
        store.content[name] = content;
        return store;
    }

    private RestoreTarget Target()
    {
        return new RestoreTarget
        {
            PlayniteExecutablePath = "C:/Playnite/Playnite.DesktopApp.exe",
            ConfigRootPath = Path.Combine(dir, "PlayniteConfig"),
            DatabasePathSetting = "library"
        };
    }

    [Fact]
    public async Task PrepareRestore_downloads_backup_writes_options_json_and_returns_restart_args()
    {
        var store = StoreWithBackup("playnite_20261201.zip", MakeZip());
        var coordinator = new RestoreCoordinator(store);
        var downloadDir = Path.Combine(dir, "downloads");

        var plan = await coordinator.PrepareRestoreAsync(
            store.entries[0], downloadDir, Target());

        var zipPath = Path.Combine(downloadDir, "playnite_20261201.zip");
        Assert.True(File.Exists(zipPath));
        Assert.Equal(zipPath, plan.BackupFile);
        Assert.Equal(Target().PlayniteExecutablePath, plan.ExecutablePath);
        Assert.Equal("--restorebackup \"" + plan.OptionsFile + "\"", plan.Arguments);
        Assert.True(File.Exists(plan.OptionsFile));
    }

    [Fact]
    public async Task OptionsJson_matches_Playnite_BackupRestoreOptions_shape()
    {
        var store = StoreWithBackup("b.zip", MakeZip());
        var coordinator = new RestoreCoordinator(store);
        var target = Target();

        var plan = await coordinator.PrepareRestoreAsync(store.entries[0], Path.Combine(dir, "downloads"), target);

        var json = File.ReadAllText(plan.OptionsFile);
        Assert.Contains("\"BackupFile\": " + Json(plan.BackupFile), json);
        Assert.Contains("\"DataDir\": " + Json(target.ConfigRootPath), json);
        Assert.Contains("\"LibraryDir\": " + Json(Path.Combine(target.ConfigRootPath, "library")), json);
        Assert.Contains("\"RestoreLibrarySettingsPath\": \"library\"", json);
        Assert.Contains("\"RestoreItems\": [0, 1, 2, 3, 4, 5]", json);
    }

    [Fact]
    public async Task OptionsJson_resolves_absolute_database_path_as_is()
    {
        var store = StoreWithBackup("b.zip", MakeZip());
        var coordinator = new RestoreCoordinator(store);
        var target = Target();
        target.DatabasePathSetting = "D:/OtherDb/library";

        var plan = await coordinator.PrepareRestoreAsync(store.entries[0], Path.Combine(dir, "downloads"), target);

        var json = File.ReadAllText(plan.OptionsFile);
        Assert.Contains("\"LibraryDir\": " + Json("D:/OtherDb/library"), json);
    }

    [Fact]
    public async Task PrepareRestore_rejects_non_zip_content()
    {
        var store = StoreWithBackup("corrupt.zip", new byte[] { 1, 2, 3, 4 });
        var coordinator = new RestoreCoordinator(store);

        await Assert.ThrowsAsync<InvalidBackupException>(() =>
            coordinator.PrepareRestoreAsync(store.entries[0], Path.Combine(dir, "downloads"), Target()));
    }

    [Fact]
    public async Task PrepareRestore_rejects_empty_zip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true)) { }
        var store = StoreWithBackup("empty.zip", ms.ToArray());
        var coordinator = new RestoreCoordinator(store);

        await Assert.ThrowsAsync<InvalidBackupException>(() =>
            coordinator.PrepareRestoreAsync(store.entries[0], Path.Combine(dir, "downloads"), Target()));
    }

    [Fact]
    public async Task PrepareRestore_writes_options_json_to_given_action_file_path()
    {
        var store = StoreWithBackup("b.zip", MakeZip());
        var coordinator = new RestoreCoordinator(store);
        var actionFile = Path.Combine(dir, "restoreBackup.json");

        var plan = await coordinator.PrepareRestoreAsync(
            store.entries[0], Path.Combine(dir, "downloads"), Target(), actionFile);

        Assert.Equal(actionFile, plan.OptionsFile);
        Assert.True(File.Exists(actionFile));
        Assert.Contains("--restorebackup \"" + actionFile + "\"", plan.Arguments);
    }

    [Fact]
    public async Task PrepareRestore_rejects_size_mismatch()
    {
        var zip = MakeZip();
        var store = new FakeBackupStore();
        store.entries.Add(new CloudBackupEntry { Name = "short.zip", Size = zip.Length + 100, LastModifiedUtc = DateTime.UtcNow });
        store.content["short.zip"] = zip;
        var coordinator = new RestoreCoordinator(store);

        await Assert.ThrowsAsync<InvalidBackupException>(() =>
            coordinator.PrepareRestoreAsync(store.entries[0], Path.Combine(dir, "downloads"), Target()));
    }

    private static string Json(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
