using Playnite.SDK;
using Playnite.SDK.Data;
using System;
using System.Collections.Generic;

namespace PlayniteCloudBackup
{
    public class CloudBackupSettings : ObservableObject
    {
        private string backend = "WebDav";
        private string webDavUrl = string.Empty;
        private string webDavDir = "playnite-backup";
        private string webDavUser = string.Empty;
        private string webDavPass = string.Empty;
        private string s3Endpoint = string.Empty;
        private string s3Region = "us-east-1";
        private string s3AccessKey = string.Empty;
        private string s3SecretKey = string.Empty;
        private string webDavPassEnc = string.Empty;
        private string s3SecretKeyEnc = string.Empty;
        private string s3Bucket = string.Empty;
        private string s3Prefix = "playnite-backup";
        private int retentionCount = 5;
        private bool enableAutoSync = true;

        public string Backend { get => backend; set => SetValue(ref backend, value); }
        public string WebDavUrl { get => webDavUrl; set => SetValue(ref webDavUrl, value); }
        public string WebDavDir { get => webDavDir; set => SetValue(ref webDavDir, value); }
        public string WebDavUser { get => webDavUser; set => SetValue(ref webDavUser, value); }
        [DontSerialize]
        public string WebDavPass { get => webDavPass; set => SetValue(ref webDavPass, value); }
        public string WebDavPassEnc { get => webDavPassEnc; set => SetValue(ref webDavPassEnc, value); }
        public string S3Endpoint { get => s3Endpoint; set => SetValue(ref s3Endpoint, value); }
        public string S3Region { get => s3Region; set => SetValue(ref s3Region, value); }
        public string S3AccessKey { get => s3AccessKey; set => SetValue(ref s3AccessKey, value); }
        [DontSerialize]
        public string S3SecretKey { get => s3SecretKey; set => SetValue(ref s3SecretKey, value); }
        public string S3SecretKeyEnc { get => s3SecretKeyEnc; set => SetValue(ref s3SecretKeyEnc, value); }
        public string S3Bucket { get => s3Bucket; set => SetValue(ref s3Bucket, value); }
        public string S3Prefix { get => s3Prefix; set => SetValue(ref s3Prefix, value); }
        public int RetentionCount { get => retentionCount; set => SetValue(ref retentionCount, value); }
        public bool EnableAutoSync { get => enableAutoSync; set => SetValue(ref enableAutoSync, value); }
    }

    public class CloudBackupSettingsViewModel : ObservableObject, ISettings
    {
        private readonly PlayniteCloudBackupPlugin plugin;
        private CloudBackupSettings editingClone { get; set; }

        private CloudBackupSettings settings;
        public CloudBackupSettings Settings
        {
            get => settings;
            set
            {
                settings = value;
                OnPropertyChanged();
            }
        }

        public CloudBackupSettingsViewModel(PlayniteCloudBackupPlugin plugin)
        {
            this.plugin = plugin;
            var savedSettings = plugin.LoadPluginSettings<CloudBackupSettings>();
            Settings = savedSettings ?? new CloudBackupSettings();
            Settings.WebDavPass = PlayniteCloudBackupPlugin.UnprotectSecret(Settings.WebDavPassEnc);
            Settings.S3SecretKey = PlayniteCloudBackupPlugin.UnprotectSecret(Settings.S3SecretKeyEnc);
        }

        public void BeginEdit()
        {
            editingClone = Serialization.GetClone(Settings);
        }

        public void CancelEdit()
        {
            Settings = editingClone;
        }

        public void EndEdit()
        {
            Settings.WebDavPassEnc = PlayniteCloudBackupPlugin.ProtectSecret(Settings.WebDavPass);
            Settings.S3SecretKeyEnc = PlayniteCloudBackupPlugin.ProtectSecret(Settings.S3SecretKey);
            plugin.SavePluginSettings(Settings);
        }

        public void TestConnection()
        {
            var store = plugin.CreateStore();
            if (store == null)
            {
                plugin.Api.Dialogs.ShowErrorMessage("Fill in the complete backend configuration first.", "Playnite Cloud Backup");
                return;
            }

            try
            {
                var count = store.ListAsync().GetAwaiter().GetResult().Count;
                plugin.Api.Dialogs.ShowMessage($"Connection OK. {count} backups in the cloud.", "Playnite Cloud Backup");
            }
            catch (Exception e)
            {
                plugin.Api.Dialogs.ShowErrorMessage("Connection failed: " + e.Message, "Playnite Cloud Backup");
            }
        }

        public bool VerifySettings(out List<string> errors)
        {
            errors = new List<string>();
            if (Settings.RetentionCount < 1)
            {
                errors.Add("Cloud retention count must be at least 1.");
            }

            return errors.Count == 0;
        }
    }
}
