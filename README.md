![哆啦 A 梦推开积雪，堆起雪人](docs/scenes/snow.gif)

# CodexSwitch

**[下载 Windows x64 版](https://github.com/xu-yapeng/CodexSwitch/releases/latest)**　·　[X 帖子](https://x.com/jolekatho/status/2133261936523632661)　·　[English](README.en.md)　·　[互动图鉴](#互动图鉴)

在 Codex 对话窗口里，点一下圆环就能看其他账号还剩多少额度。左边是 5 小时，右边是本周。只想盯着另一个账号的余量，点「看额度」就行，当前登录保持不变。

![Codex 窗口顶部的海岸悬浮栏，右侧展开账号列表](docs/codex.png)

<sub>位置示意图。悬浮栏与菜单由程序渲染，Codex 窗口、对话和账号数据为演示内容。</sub>

## 第一次使用

1. 安装 Microsoft Store 版 Codex 和 [.NET 8 桌面运行时](https://dotnet.microsoft.com/download/dotnet/8.0)（Windows x64）。登录 Codex，创建一次本地对话。
2. 解压发布包，运行 `CodexSwitch.exe`。点「保存账号」，再点「添加账号」，在浏览器中完成登录。
3. 回到 Codex，点任意圆环。在目标账号右侧点「一键切换」，核对名称和邮箱后再确认。

> **切换会重启 Codex。** 请先保存工作，等任务结束。与桌面端共用登录的 CLI 也会受影响。程序会核对本地会话 ID 和记录数，切换时不会自动备份。继续旧对话可能把上下文发送到新账号，云端权限也可能不同。

<details>
<summary>查看账号管理和切换菜单截图</summary>

![账号管理](docs/accounts.png)

<img src="docs/switch.png" width="410" alt="账号切换菜单">

</details>

## 悬浮栏

拖动空白处移动，滚轮缩放。点「折叠」只留下哆啦 A 梦，再点角色就能展开。打开「账号管理与设置 → 外观与互动」可以换场景、调速度和玻璃效果。主界面右上角可以切换中英文。

要随 Codex 启动，请把解压后的程序和脚本放到 `%LOCALAPPDATA%\Programs\CodexSwitch`，在该目录的 PowerShell 中运行 `.\FollowCodex.ps1`。运行 `.\FollowCodex.ps1 -Disable` 可关闭自动启动。

## 隐私与兼容性

- 仅支持文件登录。默认使用当前用户的 `.codex` 或 `CODEX_HOME`。需要兼容的本地 SQLite 历史库。
- 登录副本和自选头像使用 Windows 当前用户的 DPAPI 加密。偏好保存在本机。界面显示完整邮箱，分享屏幕时请留意。
- 查询备用账号额度时，官方 CLI 使用临时隔离目录。实时毛玻璃在本机采样后窗，不保存或上传画面。可在外观设置中关闭。
- 手动备份是未加密的本地副本，默认存放于 `%LOCALAPPDATA%\CodexSwitch\Backups`，可通过 `CODEX_SWITCH_BACKUP_DIR` 指定其他目录。

## 从源码构建

Windows x64、.NET 8 SDK 和 x64 MinGW-w64 的 `g++`。在仓库根目录运行 `.\Build.ps1`，脚本会编译渲染组件、发布程序并用模拟账号测试。程序在 `bin\app`。这是独立项目，与 OpenAI 无隶属关系。详见[来源和许可](NOTICE.md)。

## 互动图鉴

在「外观与互动」里选「随机轮换」，也能单独选一幕。除了第一行的雨池和足球，下面十二幕都可以双击哆啦 A 梦重演。动图做了加速。

<table>
<tr>
<td width="50%"><strong>雨池</strong><br><sub>水涨起来，哆啦 A 梦游个来回</sub><br><br><img src="docs/scenes/swim.gif" width="590" alt="水涨起来，哆啦 A 梦游个来回"></td>
<td width="50%"><strong>足球</strong><br><sub>点一下球，哆啦 A 梦追上去补一脚</sub><br><br><img src="docs/scenes/football.gif" width="590" alt="点一下球，哆啦 A 梦追上去补一脚"></td>
</tr>
<tr>
<td width="50%"><strong>烟花</strong><br><sub>屈膝、起跳，烟花从棒尖飞出去</sub><br><br><img src="docs/scenes/fireworks.gif" width="590" alt="屈膝、起跳，烟花从棒尖飞出去"></td>
<td width="50%"><strong>音乐会</strong><br><sub>一挥指挥棒，音符从节拍里跳出来</sub><br><br><img src="docs/scenes/orchestra.gif" width="590" alt="一挥指挥棒，音符从节拍里跳出来"></td>
</tr>
<tr>
<td width="50%"><strong>花园</strong><br><sub>水壶一斜，花从脚边开到远处</sub><br><br><img src="docs/scenes/garden.gif" width="590" alt="水壶一斜，花从脚边开到远处"></td>
<td width="50%"><strong>彩虹</strong><br><sub>挥笔画一道跨过整条栏的彩虹</sub><br><br><img src="docs/scenes/rainbow.gif" width="590" alt="挥笔画一道跨过整条栏的彩虹"></td>
</tr>
<tr>
<td width="50%"><strong>锦鲤</strong><br><sub>坐在池边撒鱼食，等鱼群游过来</sub><br><br><img src="docs/scenes/pond.gif" width="590" alt="坐在池边撒鱼食，等鱼群游过来"></td>
<td width="50%"><strong>水母</strong><br><sub>手电照向海底，水母慢慢浮上来</sub><br><br><img src="docs/scenes/reef.gif" width="590" alt="手电照向海底，水母慢慢浮上来"></td>
</tr>
<tr>
<td width="50%"><strong>纸飞机</strong><br><sub>看纸飞机在云间绕出弧线</sub><br><br><img src="docs/scenes/plane.gif" width="590" alt="看纸飞机在云间绕出弧线"></td>
<td width="50%"><strong>小火车</strong><br><sub>红旗一挥，列车从山后驶来</sub><br><br><img src="docs/scenes/train.gif" width="590" alt="红旗一挥，列车从山后驶来"></td>
</tr>
<tr>
<td width="50%"><strong>风车</strong><br><sub>扇子一摇，风车从近到远转起来</sub><br><br><img src="docs/scenes/mills.gif" width="590" alt="扇子一摇，风车从近到远转起来"></td>
<td width="50%"><strong>红叶</strong><br><sub>拿起小耙子，等枫叶落下</sub><br><br><img src="docs/scenes/maple.gif" width="590" alt="拿起小耙子，等枫叶落下"></td>
</tr>
<tr>
<td width="50%"><strong>星座</strong><br><sub>举起望远镜，星点连成线</sub><br><br><img src="docs/scenes/stars.gif" width="590" alt="举起望远镜，星点连成线"></td>
<td width="50%"><strong>夜城</strong><br><sub>按下遥控器，整条街亮起灯</sub><br><br><img src="docs/scenes/city.gif" width="590" alt="按下遥控器，整条街亮起灯"></td>
</tr>
</table>
