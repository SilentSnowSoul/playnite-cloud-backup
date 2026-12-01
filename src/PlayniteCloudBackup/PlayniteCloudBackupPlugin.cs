using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using PlayniteCloudBackup.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace PlayniteCloudBackup
{
    public class PlayniteCloudBackupPlugin : GenericPlugin
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private static readonly TimeSpan exitSyncTimeout = TimeSpan.FromSeconds(60);

        private CloudBackupSettingsViewModel settings { get; set; }
        private readonly IPlayniteAPI api;

        internal IPlayniteAPI Api => api;

        public override Guid Id { get; } = Guid.Parse("6f2f6da3-4a5b-4db1-9c02-3f6d7a9e1b44");

        public PlayniteCloudBackupPlugin(IPlayniteAPI api) : base(api)
        {
            this.api = api;
            settings = new CloudBackupSettingsViewModel(this);
            Properties = new GenericPluginProperties
            {
                HasSettings = true
            };

        }

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            if (settings.Settings.EnableAutoSync)
            {
                Task.Run(() => SyncSafe("startup"));
            }
        }

        public override void OnApplicationStopped(OnApplicationStoppedEventArgs args)
        {
            if (settings.Settings.EnableAutoSync)
            {
                try
                {
                    Task.Run(() => SyncSafe("shutdown")).Wait(exitSyncTimeout);
                }
                catch (Exception e)
                {
                    logger.Error(e, "Cloud backup shutdown sync failed.");
                }
            }
        }


        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
        {
            yield return new MainMenuItem
            {
                MenuSection = "@Playnite Cloud Backup",
                Description = "Restore from cloud...",
                Action = (actionArgs) => RestoreFromCloud()
            };
        }

        public override ISettings GetSettings(bool firstRunSettings)
        {
            return settings;
        }

        public override UserControl GetSettingsView(bool firstRunSettings)
        {
            return new CloudBackupSettingsView();
        }

        internal static string ProtectSecret(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
        }

        internal static string UnprotectSecret(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            try
            {
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser));
            }
            catch
            {
                return string.Empty;
            }
        }

        internal IBackupStore CreateStore()
        {
            var s = settings.Settings;
            if (string.Equals(s.Backend, "S3", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(s.S3Bucket) || string.IsNullOrEmpty(s.S3AccessKey))
                {
                    return null;
                }

                return new S3BackupStore(s.S3Endpoint, s.S3Region, s.S3AccessKey, s.S3SecretKey, s.S3Bucket, s.S3Prefix);
            }

            if (string.IsNullOrEmpty(s.WebDavUrl))
            {
                return null;
            }

            return new WebDavBackupStore(s.WebDavUrl, s.WebDavDir, s.WebDavUser, s.WebDavPass);
        }

        internal string ResolveAutoBackupDir()
        {
            var fallback = Path.Combine(api.Paths.ConfigurationPath, "Backup");
            var candidates = new[]
            {
                Path.Combine(api.Paths.ApplicationPath, "config.json"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Playnite", "config.json")
            };
            foreach (var cfg in candidates)
            {
                if (!File.Exists(cfg))
                {
                    continue;
                }

                try
                {
                    return AutoBackupDirResolver.Resolve(File.ReadAllText(cfg), fallback);
                }
                catch
                {
                    // fall through to the next candidate path
                }
            }

            return fallback;
        }

        private void SyncSafe(string trigger)
        {
            try
            {
                var store = CreateStore();
                if (store == null)
                {
                    return;
                }

                var backupDir = ResolveAutoBackupDir();
                logger.Info($"Cloud backup ({trigger}) source dir: {backupDir}");
                if (!Directory.Exists(backupDir) || Directory.GetFiles(backupDir, "*.zip").Length == 0)
                {
                    logger.Warn($"Cloud backup ({trigger}) no backup zips found in {backupDir}; check Playnite auto backup settings.");
                }
                var service = new BackupSyncService(store, new BackupSyncOptions
                {
                    AutoBackupDir = backupDir,
                    RetentionCount = settings.Settings.RetentionCount
                });
                var result = service.SyncAsync().GetAwaiter().GetResult();
                if (result.Uploaded.Count > 0)
                {
                    logger.Info($"Cloud backup ({trigger}) uploaded: {string.Join(", ", result.Uploaded)}");
                }

                if (result.Deleted.Count > 0)
                {
                    logger.Info($"Cloud backup ({trigger}) rotated out: {string.Join(", ", result.Deleted)}");
                }
            }
            catch (Exception e)
            {
                logger.Error(e, $"Cloud backup sync ({trigger}) failed.");
                api.Notifications.Add(new NotificationMessage(
                    "playnite_cloud_backup_sync_error",
                    "Cloud backup sync failed. See playnite.log for details.",
                    NotificationType.Error));
            }
        }

        private async void RestoreFromCloud()
        {
            try
            {
                var store = CreateStore();
                if (store == null)
                {
                    api.Dialogs.ShowErrorMessage("Configure WebDAV or S3 storage in the plugin settings first.", "Playnite Cloud Backup");
                    return;
                }

                var entries = (await store.ListAsync()).OrderByDescending(e => e.LastModifiedUtc).ToList();
                if (entries.Count == 0)
                {
                    api.Dialogs.ShowMessage("No backups available in the cloud.", "Playnite Cloud Backup");
                    return;
                }

                var window = new RestoreWindow(entries) { Owner = System.Windows.Application.Current.MainWindow };
                if (window.ShowDialog() != true || window.Selected == null)
                {
                    return;
                }

                if (api.Dialogs.ShowMessage(
                        $"Download {window.Selected.Name} and restart Playnite to restore (all items). Continue?",
                        "Playnite Cloud Backup",
                        System.Windows.MessageBoxButton.YesNo) != System.Windows.MessageBoxResult.Yes)
                {
                    return;
                }

                var target = new RestoreTarget
                {
                    PlayniteExecutablePath = Path.Combine(api.Paths.ApplicationPath, "Playnite.DesktopApp.exe"),
                    ConfigRootPath = api.Paths.ConfigurationPath,
                    DatabasePathSetting = ReadDatabasePathSetting()
                };
                var coordinator = new RestoreCoordinator(store);
                var plan = await coordinator.PrepareRestoreAsync(
                    window.Selected,
                    Path.Combine(Path.GetTempPath(), "PlayniteCloudBackup"),
                    target,
                    Path.Combine(api.Paths.ConfigurationPath, "restoreBackup.json"));

                Process.Start(plan.ExecutablePath, plan.Arguments);
            }
            catch (Exception e)
            {
                logger.Error(e, "Cloud restore failed.");
                api.Dialogs.ShowErrorMessage("Cloud restore failed. See playnite.log for details.", "Playnite Cloud Backup");
            }
        }

        private string ReadDatabasePathSetting()
        {
            var configFile = Path.Combine(api.Paths.ConfigurationPath, "config.json");
            if (!File.Exists(configFile))
            {
                return "library";
            }

            var match = Regex.Match(File.ReadAllText(configFile), "\"DatabasePath\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return match.Success ? UnescapeJson(match.Groups[1].Value) : "library";
        }

        private static string UnescapeJson(string value)
        {
            return value.Replace("\\\\", "\\").Replace("\\\"", "\"").Replace("\\/", "/");
        }
    }
}
