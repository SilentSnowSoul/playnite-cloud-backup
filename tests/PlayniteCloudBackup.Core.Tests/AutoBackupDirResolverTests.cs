using System;
using PlayniteCloudBackup.Core;
using Xunit;

public class AutoBackupDirResolverTests
{
    [Fact]
    public void Resolves_dir_from_config_and_unescapes_windows_path()
    {
        const string json = "{ \"AutoBackupDir\": \"D:\\\\games\\\\Backup\", \"AutoBackupEnabled\": true }";
        Assert.Equal(@"D:\games\Backup", AutoBackupDirResolver.Resolve(json, @"C:\default\Backup"));
    }

    [Fact]
    public void Resolves_non_ascii_path_from_unicode_escapes()
    {
        const string json = "{ \"AutoBackupDir\": \"D:\\\\games\u6e38\u620f\" }";
        Assert.Equal("D:\\games\u6e38\u620f", AutoBackupDirResolver.Resolve(json, @"C:\default\Backup"));
    }

    [Fact]
    public void Falls_back_when_field_missing()
    {
        const string json = "{ \"AutoBackupEnabled\": true }";
        Assert.Equal(@"C:\default\Backup", AutoBackupDirResolver.Resolve(json, @"C:\default\Backup"));
    }

    [Fact]
    public void Falls_back_when_field_is_null_literal()
    {
        const string json = "{ \"AutoBackupDir\": null }";
        Assert.Equal(@"C:\default\Backup", AutoBackupDirResolver.Resolve(json, @"C:\default\Backup"));
    }

    [Fact]
    public void Falls_back_when_config_invalid_or_empty()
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
