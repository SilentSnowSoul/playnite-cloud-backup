using System;
using PlayniteCloudBackup.Core;
using Xunit;

public class AutoBackupDirResolverTests
{
    [Fact]
    public void Resolves_dir_from_config_and_unescapes_windows_path()
    {
        const string json = "{ \"AutoBackupDir\": \"D:\\\\games\\\\Backup\", \"AutoBackupEnabled\": true }";
        var resolved = AutoBackupDirResolver.Resolve(json, @"C:\default\Backup");
        Assert.Equal(@"D:\games\Backup", resolved);
    }

    [Fact]
    public void Falls_back_when_field_missing()
    {
        const string json = "{ \"AutoBackupEnabled\": true }";
        Assert.Equal(@"C:\default\Backup", AutoBackupDirResolver.Resolve(json, @"C:\default\Backup"));
    }

    [Fact]
    public void Falls_back_when_config_is_invalid()
    {
        Assert.Equal(@"C:\default\Backup", AutoBackupDirResolver.Resolve("not json", @"C:\default\Backup"));
        Assert.Equal(@"C:\default\Backup", AutoBackupDirResolver.Resolve("", @"C:\default\Backup"));
    }

    [Fact]
    public void Falls_back_when_value_is_null_or_empty()
    {
        const string json = "{ \"AutoBackupDir\": \"\" }";
        Assert.Equal(@"C:\default\Backup", AutoBackupDirResolver.Resolve(json, @"C:\default\Backup"));
    }
}
