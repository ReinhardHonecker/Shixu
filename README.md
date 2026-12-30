# 时序 Shixu

在同一张工作台上看三地时间、查课表、安排一天和计时专注。时序原名 TriTime，支持 Windows 和 Android，离线运行，无需账号、云同步或 Rainmeter。

## 下载 3.2 RC2

| 平台 | 安装包 | 使用指南 |
| --- | --- | --- |
| Windows · .NET Framework 4.8 | [通用版 EXE · 免安装](https://github.com/ReinhardHonecker/Shixu/releases/download/v3.2.0-rc.2/Shixu-Shareable-v3.2.0-rc.2.exe) | [Windows 说明](docs/SHAREABLE_WINDOWS.md) |
| Android 8.0 及以上 | [同签名 APK · 可覆盖更新](https://github.com/ReinhardHonecker/Shixu/releases/download/v3.2.0-rc.2/Shixu-Android-v3.2.0-rc.2.apk) | [Android 说明](docs/ANDROID_WORKSPACE.md) |

[查看候选版发布说明](https://github.com/ReinhardHonecker/Shixu/releases/tag/v3.2.0-rc.2) · [下载 SHA-256 校验文件](https://github.com/ReinhardHonecker/Shixu/releases/download/v3.2.0-rc.2/SHA256SUMS.txt) · [所有发布](https://github.com/ReinhardHonecker/Shixu/releases)

**首次安装**　Windows 将 EXE 放在固定文件夹，双击运行。Android 打开 APK，按系统提示安装。两端均从空白日程开始。

**更新旧版**　先备份重要日程。Windows 退出旧通用版，将新文件换到原路径并保留旧文件名，已启用的自启动会继续指向它。Android 在原应用上直接更新，无需先卸载。RC2 是候选版，安装后系统可能阻止直接降级。

## 3.2 的变化

- **电脑和手机间转移日程**　Windows 打开「编辑日程 → 备份与恢复」，Android 打开「日历 → 日程资料」。从一端导出 XML，在另一端预览后再合并。仅新增记录，遇到冲突保留本机内容。Windows 可预览并恢复本机上一版日程。
- **专注到点提醒**　在 Android「专注」页检查通知与精确闹钟。开启精确闹钟权限后，正在运行的计时会自动更新提醒。若撤销权限，请重新打开应用以恢复普通提醒。
- **小窗和日历**　Windows 小窗临时缩小后会记住首选宽度。手机组合组件按横竖屏分配空间。日期切换以北京时间为准，跨午夜后点击日程组件会打开新的一天。

## 换成你关心的三个城市

1. 点击工作台右上角的 **编辑城市**，或直接点要更换的时钟。
2. 选择上方的一个位置，输入城市名、拼音、英文、时区名或当前 UTC 偏移。可以试试「纽约」、`lundun`、`Tokyo`、`Asia/Kathmandu`、`UTC+5:45`。
3. 点选城市并 **保存**。选到已显示的城市时，两个位置会交换。可用「本机时区」快速匹配，也可以恢复默认的北京、赫尔辛基、洛杉矶。

离线目录含 478 个城市、地区及 UTC 条目，旧版 Android 可选范围取决于系统支持的时区标识。北京、上海和新加坡等时间相同的城市也能一起放。保存后，同一设备上的实时时钟、时区换算、常用对照和桌面时钟组件一起更新。两端各自保存选择。

**日程始终按北京时间排列。** 主时钟改成纽约，原来排在北京时间周五 14:00 的课程仍在原来的格子里。

<table>
  <tr>
    <td align="center"><img src="docs/images/windows-cities.png" alt="Windows 编辑三地时钟，预览纽约、赫尔辛基和洛杉矶" width="468"></td>
    <td align="center"><img src="docs/images/android-cities.png" alt="Android 编辑三地时钟，预览上海、伦敦和东京" width="211"></td>
  </tr>
  <tr><td align="center">Windows · 搜索与换位</td><td align="center">Android · 保存前预览</td></tr>
</table>

## Windows 工作台

<img align="right" src="docs/images/windows-cities-widget.png" alt="深色轻半透明桌面组件，包含三地时钟、月历、专注和日程" width="226">

- **安排一天**　月历选日，在 00:00–24:00 时间条上查看课程和活动。没有具体时段的待办与备忘单独列出。
- **专注**　按总时长、专注和休息时长生成分段计划。工作台与组件共享进度。
- **时区换算**　在同一窗口切到单点、区间或常用对照。夏令时回拨时可为起点和终点分别选择第一次或第二次出现。
- **小组件**　首次使用深色轻半透明、**80% 大小**。已调整的大小会保存。日程默认最多显示两条，可展开到五条。拖动空白处移动，右键调整外观、大小、置顶和模块。
- **开机自启动**　主窗口或组件右键菜单可开关。通用版默认关闭。开启后，登录 Windows 时直接显示组件。

| 快捷键 | 操作 |
| --- | --- |
| `Ctrl+Shift+Z` | 编辑三地时钟 |
| `Ctrl+N` | 在工作台为选中日期添加事项 |
| `Ctrl+S` | 在编辑器保存当前页，在备份页导出 XML |
| `Ctrl+M` | 在工作台与组件之间切换 |
| `Ctrl+0` | 在组件中恢复 80% 大小 |
| `Ctrl+E` / `Ctrl+P` | 编辑日程 / 开始或暂停专注 |

<br clear="right">

更多操作见 [Windows 工作台说明](docs/DESKTOP_WIDGET_PREVIEW.md)。Windows 通用版与个人版的日程、偏好和自启动互相独立。给他人使用时请只分享通用版 EXE 和通用说明。

## Android 工作台与桌面组件

「今日」查看实时时钟、当日安排和时间条。「日历」管理课程和事项，支持预览合并、导出日程 XML。「专注」编辑番茄计划，按需开启本地提醒。「换算」提供时刻、区间和常用对照。

在应用右上角选择 **桌面组件** 预览并添加，也可从手机桌面的小组件列表查找「时序」。

| 样式 | 内容 |
| --- | --- |
| 4×1 紧凑横条 | 三地大数字、地点和日期 |
| 4×2 三行详情 | 左侧地点，右侧秒级时间、日期、星期、UTC 偏移和时制 |
| 2×4 纵向 / 4×3 深色 | 三行秒钟 / 突出第一座城市 |
| 4×2 / 4×4 组合 | 三地时间搭配日程或番茄钟，每个组件单独选择 |
| 2×2 番茄钟 / 4×1 番茄横条 | 同一个专注计时器、当前阶段、开始或暂停 |

手机桌面决定实际占格。城市名较长时组件会优先使用简称。专注运行时，应用显示剩余时间，组件显示已用时。厂商省电策略可能延迟后台提醒或时区切换后的刷新。

## 本地数据和构建

首次使用的通用版和 Android 应用不预装任何个人课程或事项。数据保存在本机，日程可通过 XML 手动转移。XML 包含课程、事项和备注，不包含课程文件夹路径、城市选择或计时进度。请妥善保管导出的文件。Android 系统备份受设备设置影响。

Windows 使用随包提供的 IANA 2026f 时区规则，Android 在系统规则较旧时使用同一份数据。支持 1970–2100 年的时区换算。时区政策变化后请及时更新应用与系统。

[构建与验证](docs/BUILDING.md) · [数据来源与第三方许可](THIRD_PARTY_NOTICES.md)
