# Playnite Cloud Backup

将 Playnite 原生 autoBackup 产物自动同步到 WebDAV / S3 兼容云端，并支持从云端选点还原（走 Playnite 原生还原机制）。

Spec 见 [.scratch/cloud-backup/spec.md](.scratch/cloud-backup/spec.md)。

## How it works

- 上传：插件在 Playnite 启动与退出时扫描 `%ConfigRoot%/Backup`（autoBackup 默认目录），把云端缺失的 zip 上传，并按保留数量删除最旧远端备份。
- 还原：主菜单 "Playnite Cloud Backup → 从云端还原..." 列出云端备份，下载校验后生成原生 `BackupRestoreOptions` JSON，以 `Playnite.DesktopApp.exe --restorebackup <json>` 触发：运行中的实例会经 IPC 接管并自行重启执行还原，全程不直接写库。

## Layout

- `src/PlayniteCloudBackup.Core` — 存储接口 `IBackupStore`、同步服务、还原协调器、WebDAV/S3 实现（netstandard2.0 + net48）
- `src/PlayniteCloudBackup` — Playnite 插件（net48，WPF 设置界面 + 还原窗口）
- `tests/PlayniteCloudBackup.Core.Tests` — xunit 测试（同步 4 例、还原 5 例、WebDAV PROPFIND 解析 1 例）

## Build & test

```
dotnet test PlayniteCloudBackup.slnx
```

打包：`dotnet build -c Release` 后把 `src/PlayniteCloudBackup/bin/Release/net48/` 下的 dll 与 `extension.yaml` 压成 zip，改后缀为 `.pext`，在 Playnite "Addons → Install from file" 安装。Windows 自带的 `tar.exe -a` 按后缀选格式，直接写 `.pext` 会得到 tar 而非 zip，须先输出 `.zip` 再改名。包内不得含 `Playnite.SDK.dll`，否则 Playnite 会拒绝安装；构建输出已不再复制它。

## Notes

- 还原写 `%ConfigRoot%/restoreBackup.json`（原生动作文件）并通过第二实例 IPC 触发运行中实例自行重启执行原生还原，全程不直接写库；还原项固定为全部六项。
- WebDAV 密码 / S3 SecretKey 使用 Windows DPAPI（CurrentUser）加密后落盘，不保存明文；设置页为 PasswordBox，重新打开不回显，保存时不清空原值。
- 退出时的同步最多阻塞 60 秒等待上传完成；超时任务被终止。
- 已知限制：切换后端后远端历史不共享（各自独立命名空间）；WebDAV/S3 适配层无真实服务集成测试（核心编排逻辑由 fake 驱动的单元测试覆盖）；WebDAV 服务器返回非标准日期时轮转按文件名排序兜底。
- SDK 引用 `PlayniteSDK` NuGet 包 6.15.0，与 Playnite 10.x 自带 `Playnite.SDK.dll` 的程序集版本一致；引用更高的 SDK 版本会在加载时被拒绝，日志报 `Plugin doesn't support current version of Playnite SDK`。
