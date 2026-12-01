# Playnite Cloud Backup

Status: ready-for-agent

## Problem Statement

Playnite 自带的备份功能（手动全量备份与 autoBackup 自动轮转备份）只落在本机磁盘。一旦磁盘损坏、系统重装或换新机器，这些备份与数据一起丢失。用户需要把备份放到异地（WebDAV / S3），并在需要时拉回来还原整个 Playnite 库与设置。

## Solution

一个 Playnite GenericPlugin 插件 playnite-cloud-backup：

- 备份侧：自动检测 Playnite 自带 autoBackup 产物目录中的新备份 zip 并上传到远端（WebDAV 或 S3），在远端维持轮转清理，无需用户手动操作。
- 还原侧：主菜单提供"从云端还原"入口，列出云端备份 → 选择 → 下载到本地 → 借助 Playnite 原生 restoreBackup 动作文件机制触发重启并由主程序完成还原。覆盖两个场景：新机器一次性完整恢复；运行中的 Playnite 回滚到某个历史备份点。

## User Stories

1. As a Playnite 用户, I want autoBackup 产生的新备份自动上传到 WebDAV, so that 我的备份在异地有一份副本而不需要手动搬运。
2. As a Playnite 用户, I want autoBackup 产生的新备份自动上传到 S3, so that 我可以用对象存储保存备份并享受其持久性。
3. As a Playnite 用户, I want 在插件设置页配置 WebDAV 地址与凭据, so that 我能接入自托管或 NAS 提供的 WebDAV 服务。
4. As a Playnite 用户, I want 在插件设置页配置 S3 endpoint、bucket、access key 与 secret, so that 我能接入 AWS、MinIO 或任何 S3 兼容存储。
5. As a Playnite 用户, I want 插件在设置页提供"测试连接", so that 我能在保存配置前确认后端可用。
6. As a Playnite 用户, I want 在两个后端之间切换而备份历史保持可见, so that 我迁移存储后端时不会丢失旧备份的索引。
7. As a Playnite 用户, I want 上传失败时收到 Playnite 通知, so that 我能知道备份没有成功离开本机。
8. As a Playnite 用户, I want 上传在后台进行且不打断退出流程, so that 关闭 Playnite 不会因为上传而卡住。
9. As a Playnite 用户, I want 云端备份按数量轮转（保留最近 N 份）, so that 存储成本可控。
10. As a Playnite 用户, I want 在主菜单看到"从云端还原"入口, so that 还原是一个显式的、我主动发起的动作。
11. As a Playnite 用户, I want 还原对话框列出云端所有备份及其时间, so that 我能挑选要回滚到的历史点。
12. As a Playnite 用户, I want 下载完成后插件引导重启 Playnite 并自动进入原生还原流程, so that 还原由主程序在数据库未占用的状态下完成，我不会破坏运行中的数据。
13. As a 新机器上的 Playnite 用户, I want 装好插件、填好后端配置后一键完成整个库的恢复, so that 换机器的迁移成本接近于零。
14. As a Playnite 用户, I want 下载的备份 zip 先落到本地临时目录并校验完整性, so that 半截文件不会被送进还原流程。
15. As a Playnite 用户, I want 插件日志记录每次上传与还原的关键步骤, so that 出问题时我能定位。
16. As a Playnite 用户, I want 凭据保存在 Playnite 的扩展数据目录而非明文配置, so that 备份后端凭证不会被随手泄露。

## Implementation Decisions

- 插件形态为 Playnite GenericPlugin，目标框架与依赖跟随当前 Playnite SDK。
- 存储后端抽象为统一接口（Upload / Download / List / Delete），WebDAV 与 S3 各一个实现；WebDAV 用 HttpClient 直接实现 PUT/GET/MKCOL/PROPFIND，不引第三方依赖；S3 引入一个 S3 兼容客户端 SDK。
- 备份源直接复用 Playnite 原生 autoBackup 的产物目录（设置项 AutoBackupDir），插件不自己打包 zip。
- 自动上传触发点为应用退出生命周期钩子，同时容忍因超时被跳过的上传（下次启动补传）。
- 还原走 Playnite 原生机制：下载 zip → 写配置目录下的 restoreBackup 动作文件 → 请求应用重启，由主程序等待实例退出后执行原生 RestoreBackup。插件绝不在应用运行中直接写数据库或数据目录。
- 还原项选择（Settings / Library / 媒体 / 扩展 / 主题）沿用 Playnite 原生还原对话框，插件不做自己的选择性恢复 UI。
- 云端布局为单一前缀目录 + 时间戳命名 zip；轮转策略为按保留数量删除最旧对象。
- 下载先落临时文件，校验（大小/可解压头）通过后再进入还原流程。

## Testing Decisions

- 只测外部行为：给定一个存储后端与一组 autoBackup 产物，断言云端对象集合与本地动作文件的产生，不断言内部调用序列。
- 主测试 seam 是存储后端统一接口：单元测试用内存 fake 后端驱动同步与还原编排逻辑；这同时也是给编排代码注入后端的 seam。
- 集成测试针对每个真实后端实现跑同一套契约测试：WebDAV 起本地内存 WebDAV 服务，S3 走 S3 兼容的本地测试服务或 MinIO testcontainer。
- 还原流程测试验证动作文件内容与重启请求，不真正重启 Playnite。

## Out of Scope

- 多设备双向同步与冲突合并。
- 自定义选择性恢复 UI（沿用原生恢复项选择）。
- 游戏存档（game saves）备份。
- 加密备份内容本身（依赖远端存储的加密能力）。
- 备份内容打包逻辑（完全复用 autoBackup 产物）。

## Further Notes

- 来源调研：Playnite 备份核心在应用内部（Backup.cs / BackupRestoreOptions / restoreBackup 动作文件与命令行还原路径），均未通过 SDK 暴露，但动作文件机制对插件可用（写文件 + 请求重启）。
- 决策背景：还原必须借助原生重启接管，因为运行中的 Playnite 持有数据库；插件侧直接覆盖数据目录是被明确排除的路径。
