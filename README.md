# CodexSwitch

[English](README.en.md) · [下载 Windows x64 版](https://github.com/xu-yapeng/CodexSwitch/releases/latest)

在 Codex 桌面端看另一个账号还剩多少额度。点一下圆环，就能比较各账号的 5 小时和每周余额、查看重置时间，或切换到选中的账号。界面支持简体中文和英文。首次启动跟随系统语言，点右上角的语言按钮即可切换，选择会自动保存。

![悬浮栏与切换菜单，使用虚构数据](docs/switch.png)

## 第一次使用

1. 在 Windows 上安装 Microsoft Store 版 Codex 和 .NET 8 桌面运行时（x64）。先登录 Codex 并创建一次本地对话。
2. 解压发布包，运行 `CodexSwitch.exe`。点「保存账号」，再点「添加账号」完成浏览器登录。名称和邮箱来自登录资料，无需填写编号。
3. 回到 Codex。左环显示 5 小时余量，右环显示周余量。「看额度」只更换观察对象。「一键切换」会先请你确认。

![账号和设置，使用虚构数据](docs/accounts.png)

## 切换前要知道的事

请先保存工作，等任务结束。确认后，程序请求 Codex 正常退出，替换本机登录文件，再启动 Codex。桌面端和共用登录的 CLI 都会受到影响。独立运行的 CLI 可能阻止切换。

本地会话目录保持原位。程序核对会话 ID 和记录数，无法保证每个账号都有相同的云端权限。继续旧对话可能将上下文发送到新账号。切换不会自动备份，重要数据可先手动备份。

## 悬浮栏

![场景切换节选](docs/rotation.gif)

点「折叠」只留下角色，再点角色展开。拖空白处移动，滚轮缩放。背景、动画和玻璃效果在「账号管理与设置 → 外观与互动」里调整。

要随 Codex 启动，请把解压后的程序和脚本放到 `%LOCALAPPDATA%\Programs\CodexSwitch`，在该目录的 PowerShell 中运行 `.\FollowCodex.ps1`。运行 `.\FollowCodex.ps1 -Disable` 可关闭自动启动。

## 隐私与兼容性

- 仅支持文件登录。默认使用当前用户的 `.codex` 或 `CODEX_HOME`。需要兼容的本地 SQLite 历史库。
- 登录副本和自选头像使用 Windows 当前用户的 DPAPI 加密。偏好保存在本机。界面显示完整邮箱，分享屏幕时请留意。
- 查询备用账号额度时，官方 CLI 使用临时隔离目录。实时毛玻璃在本机采样后窗，不保存或上传画面。可在外观设置中关闭。
- 手动备份是未加密的本地副本，默认存放于 `%LOCALAPPDATA%\CodexSwitch\Backups`，可通过 `CODEX_SWITCH_BACKUP_DIR` 指定其他目录。

## 从源码构建

Windows x64、.NET 8 SDK 和 x64 MinGW-w64 的 `g++`。在仓库根目录运行 `.\Build.ps1`，脚本会编译渲染组件、发布程序并用模拟账号测试。程序在 `bin\app`。这是独立项目，与 OpenAI 无隶属关系。详见[来源和许可](NOTICE.md)。
