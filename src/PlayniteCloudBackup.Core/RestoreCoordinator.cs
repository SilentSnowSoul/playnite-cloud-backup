using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PlayniteCloudBackup.Core
{
    public sealed class RestoreTarget
    {
        public string PlayniteExecutablePath { get; set; }
        public string ConfigRootPath { get; set; }
        public string DatabasePathSetting { get; set; }
    }

    public sealed class RestorePlan
    {
        public string BackupFile { get; set; }
        public string OptionsFile { get; set; }
        public string ExecutablePath { get; set; }
        public string Arguments { get; set; }
    }

    public sealed class InvalidBackupException : Exception
    {
        public InvalidBackupException(string message) : base(message) { }
        public InvalidBackupException(string message, Exception inner) : base(message, inner) { }
    }

    /// Downloads and verifies a cloud backup, then builds the native Playnite restore options JSON and launch args.
    public sealed class RestoreCoordinator
    {
        private readonly IBackupStore store;

        public RestoreCoordinator(IBackupStore store)
        {
            this.store = store;
        }

        public async Task<RestorePlan> PrepareRestoreAsync(CloudBackupEntry entry, string downloadDir, RestoreTarget target, string optionsFilePath = null, CancellationToken ct = default)
        {
            Directory.CreateDirectory(downloadDir);
            var zipPath = Path.Combine(downloadDir, entry.Name);
            await store.DownloadAsync(entry.Name, zipPath, ct);
            if (entry.Size > 0 && new FileInfo(zipPath).Length != entry.Size)
            {
                throw new InvalidBackupException("Downloaded backup size does not match remote: " + entry.Name);
            }

            ValidateBackupZip(zipPath);

            var optionsFile = optionsFilePath ?? zipPath + ".restore.json";
            var optionsDir = Path.GetDirectoryName(optionsFile);
            if (!string.IsNullOrEmpty(optionsDir))
            {
                Directory.CreateDirectory(optionsDir);
            }
            File.WriteAllText(optionsFile, BuildOptionsJson(zipPath, target), new UTF8Encoding(false));

            return new RestorePlan
            {
                BackupFile = zipPath,
                OptionsFile = optionsFile,
                ExecutablePath = target.PlayniteExecutablePath,
                Arguments = "--restorebackup \"" + optionsFile + "\""
            };
        }

        private static void ValidateBackupZip(string zipPath)
        {
            try
            {
                using var archive = ZipFile.OpenRead(zipPath);
                if (archive.Entries.Count == 0)
                {
                    throw new InvalidBackupException("Backup zip is empty: " + zipPath);
                }
            }
            catch (InvalidDataException e)
            {
                throw new InvalidBackupException("Backup zip is unreadable: " + zipPath, e);
            }
        }

        private static string BuildOptionsJson(string zipPath, RestoreTarget target)
        {
            var libraryDir = Path.IsPathRooted(target.DatabasePathSetting)
                ? target.DatabasePathSetting
                : Path.Combine(target.ConfigRootPath, target.DatabasePathSetting ?? "library");

            var sb = new StringBuilder();
            sb.Append("{").AppendLine();
            sb.Append("  \"BackupFile\": ").Append(JsonString(zipPath)).Append(",").AppendLine();
            sb.Append("  \"DataDir\": ").Append(JsonString(target.ConfigRootPath)).Append(",").AppendLine();
            sb.Append("  \"LibraryDir\": ").Append(JsonString(libraryDir)).Append(",").AppendLine();
            sb.Append("  \"RestoreItems\": [0, 1, 2, 3, 4, 5],").AppendLine();
            sb.Append("  \"ClosedWhenDone\": false,").AppendLine();
            sb.Append("  \"CancelIfGameRunning\": false,").AppendLine();
            sb.Append("  \"RestoreLibrarySettingsPath\": ").Append(JsonString(target.DatabasePathSetting ?? "library")).AppendLine();
            sb.Append("}");
            return sb.ToString();

        }

        private static string JsonString(string value)
        {
            var sb = new StringBuilder();
            sb.Append('"');
            foreach (var c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    default: sb.Append(c); break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
