# Playnite Cloud Backup

A Playnite plugin that uploads Playnite's automatic backups to WebDAV / S3-compatible cloud storage and restores them from the cloud.

## Purpose

Playnite's built-in auto backup stays on one machine. If the disk dies, the backup dies with it. This plugin uploads every new backup zip to your own cloud storage, keeps the latest N files, and restores any of them when you switch machines or roll back.

## Install

1. Download the `.pext` file from [Releases](https://github.com/SilentSnowSoul/playnite-cloud-backup/releases).
2. In Playnite, open Add-ons → Install from a file, and pick the file.
3. Open the plugin settings and fill in your WebDAV or S3 address and credentials. Click "Test connection" to verify.
4. Make sure Playnite's own auto backup is enabled in Playnite settings. The plugin only uploads backups that Playnite generates; it does not create backups itself.

Requires Playnite 10.x.

## How it works

- Playnite generates backup zips on its own schedule. The plugin only ships them; it never packs a backup itself.
- The plugin syncs once on Playnite startup and once on exit: it uploads zips that are missing from the cloud, then deletes the oldest cloud backups beyond the retention count.
- Restore uses Playnite's native mechanism: the plugin downloads the zip from the cloud and restarts Playnite, which performs the restore itself. The plugin never touches the database.
- WebDAV password / S3 secret key are encrypted with Windows DPAPI before they are stored. No plaintext on disk.

## Usage

- **Auto sync** is on by default. After setup, it just works: one sync on startup, one on exit. The exit sync waits at most 60 seconds.
- **Restore from cloud**: main menu → Playnite Cloud Backup → Restore from cloud... Pick a backup, download it, and follow the restart prompt.
- **Retention count**: change it in the plugin settings. Default is 5.
- **Auto sync** can be turned off in the plugin settings.
