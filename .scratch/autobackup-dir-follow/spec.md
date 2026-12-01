# 跟随 Playnite 的 AutoBackupDir 设置

Status: ready-for-agent

## Problem Statement

用户可以在 Playnite 设置里修改自动备份的文件夹位置。插件当前把备份源目录硬编码为 Playnite 配置目录下的固定子目录。用户改了 Playnite 的备份位置后，新备份 zip 会写进新目录，插件仍在扫旧目录，云端永远收不到任何备份——整个过程静默失败，用户不知道哪里出了问题。

## Solution

插件在每次同步前解析 Playnite 的 `AutoBackupDir` 设置，作为本次同步的备份源目录；解析失败时回退到当前的固定路径。用户在 Playnite 里改备份位置后，插件自动跟随，无需任何插件侧配置。

## User Stories

1. As a Playnite 用户, I want 插件自动使用我在 Playnite 设置里配置的备份文件夹, so that 我改备份位置后插件不需要重新配置就能继续上传。
2. As a Playnite 用户, I want 备份源目录在每次同步时重新解析, so that 我中途修改设置后无需重启 Playnite 也能生效。
3. As a 便携版 Playnite 用户, I want 插件在读取不到备份路径设置时回退到默认产物目录, so that 老版本 Playnite 或配置异常时同步仍然可用。
4. As a Playnite 用户, I want 备份源目录不存在时同步静默跳过而不是报错, so that 全新安装尚未产生任何备份时不弹无意义的错误。
5. As a Playnite 用户, I want 同步日志记录实际使用的备份源目录, so that 我上传异常时能一眼看出插件扫的是哪个目录。
6. As a Playnite 用户, I want 插件在找不到任何备份 zip 时给出提示性日志, so that 我能把"没东西可传"与"配置坏了"区分开。
7. As a 开发者, I want 目录解析逻辑与同步编排逻辑分离, so that 两者可以独立测试而不依赖真实的 Playnite 配置。

## Implementation Decisions

- 新增一个目录解析器，输入为 Playnite 配置文件路径（或其内容流），输出为备份源目录；插件在每次触发同步时调用它。
- 解析器读取 Playnite 主配置中的 `AutoBackupDir` 字段；字段缺失、文件缺失或内容不可解析时，回退到 Playnite 配置目录下的默认产物目录。
- 解析器只做路径解析，不做存在性检查；目录是否存在仍由同步编排逻辑处理（现状保留）。
- 同步编排逻辑（BackupSyncService）接口不变，仍通过 BackupSyncOptions 接收目录；解析发生在插件层，service 保持纯函数性。
- 同步开始时把解析出的目录写入日志一次。

## Testing Decisions

- 只测外部行为：给定一份 Playnite 配置内容（文件或字符串），断言解析出的目录；给定缺失/损坏的配置，断言回退值。
- 新增的解析器作为唯一新 seam；同步编排逻辑沿用现有单元测试的内存 fake 后端，不需要新 seam。
- 先例：SyncServiceTests 已用 fake store 驱动编排逻辑；解析器测试同风格，纯输入输出，无文件系统依赖（配置以字符串注入）。

## Out of Scope

- 插件设置页不新增备份源目录输入项——跟随 Playnite 是唯一行为，插件侧不提供覆盖入口。
- 不检测 Playnite 自动备份开关（AutoBackupEnabled）状态，也不提示用户开启。
- 不监听 Playnite 配置文件变化做实时响应，只在同步触发点解析。

## Further Notes

- 既有 spec（.scratch/cloud-backup/spec.md 第 39 行"设置项 AutoBackupDir"）与本 spec 的关系：本 spec 是该行的具体化与修正——目录不是插件自己的设置项，而是从 Playnite 主配置解析得到。
- 现状硬编码的默认路径作为回退值保留，这是本变更之外唯一允许出现该路径的位置。
