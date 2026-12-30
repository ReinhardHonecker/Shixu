# 构建与验证

## Windows 桌面版

需要 Windows、.NET Framework 4.8 和 PowerShell。脚本使用系统 Framework C# 编译器，不需要另外安装 .NET SDK。

在仓库根目录运行以下命令。

```powershell
.\desktop\build.ps1
```

主产物为 `desktop/dist/Shixu.exe`，同时保留旧脚本兼容副本。个人版为 `3.2.0-rc.2-personal`，默认进入时序每日工作台。添加以下参数可直接打开组件。

```powershell
.\desktop\dist\Shixu.exe --widget
```

面向分发的通用版使用独立构建开关，版本为 `3.2.0-rc.2-shareable`，首次启动为空课表、空事项和标准专注计划。

```powershell
.\desktop\build-shareable.ps1
.\desktop\dist\shareable\Shixu-Shareable.exe
.\desktop\check-shareable.ps1
.\desktop\check-startup.ps1
```

只分发通用版 EXE 与通用说明，不打包本机配置或日程。详见[通用版使用说明](SHAREABLE_WINDOWS.md)。

两个版本均独立运行，不需要 Rainmeter 进程、DLL 或皮肤目录。两版都只在显式导入旧资料时由用户选择目录。

不带参数打开北京时间月历、一日时间条、日期事项和专注控制。时区换算从主界面进入。初始小组件为80%大小、深色背景不透明度 220/255，文字不透明。日程默认最多2条，可展开到5条，按实际条数收紧。详细操作见[桌面工作台说明](DESKTOP_WIDGET_PREVIEW.md)。

以下脚本检查核心逻辑、模型、编辑器与桌面集成。

```powershell
.\tests\run-desktop.ps1
.\desktop\check-cities.ps1
.\desktop\check-layout.ps1
.\desktop\check-calendar.ps1
.\desktop\check-focus.ps1
.\desktop\check-planner.ps1
.\desktop\check-editor.ps1
.\desktop\check-mini.ps1
.\desktop\check-widget-displays.ps1
.\desktop\check-workspace.ps1
.\desktop\check-dashboard.ps1
.\desktop\check-timeline.ps1
.\desktop\migrate-workspace.ps1 -SelfTest
```

交互检查会创建测试窗口。请在有桌面会话的 Windows 环境运行。编辑器检查创建原生表格但不显示窗口。工作台集成使用合成事项、内存日程和可控单调时钟，不需要等待真实分钟，也不读取真实工作台数据。

检查覆盖时区与夏令时、月历边界、分段专注与检查点、数据持久化及旧格式读取、编辑器字段、逐像素透明、2/5条日程、完整工作台共享状态和时间条布局。时间条使用固定及随机区间的独立重叠／峰占用校验。验证不代表不存在缺陷。实际交付记录包含本机检查与人工复核结果。

3.2 的检查包含 65 项城市选择、重启恢复、同偏移换位、夏令时和北京时间日历检查。另有 110 项独立启动项检查和 53 项个人版与通用版隔离检查。设置环境变量 `SHIXU_TEST_PREVIEWS` 指向本地测试目录时，城市检查可保存使用合成数据渲染的窗口与组件截图。两版的城市顺序分别保存在各自目录里的 `clock-cities.txt`。测试不会写入真实偏好。

### 本地数据与迁移

Windows 的 `--preview` 参数使用临时日程和偏好，配合 `--widget` 可隔离预览组件。关闭后不保留测试数据，手动导出的文件会保留。

通用版偏好保存在 `%LOCALAPPDATA%\Shixu\widget-preview.settings`。事项、课程与专注状态位于 `%LOCALAPPDATA%\Shixu\workspace\`。个人版沿用 `%LOCALAPPDATA%\TriTime`，通用版不会自动读取该目录。数据不属于源码或发布包。运行中的专注在隐藏／最小化后继续计时，隐藏窗口不提交绘制帧。进行中的专注在休眠时暂停，重启时也按暂停恢复。正常运行约每15秒保存检查点，异常退出通常最多回退约15秒进度，但界面阻塞或写入失败时不保证此范围，应检查本地警告。

日程跟随月历选中日期，卡片默认最多两条，可展开至五条。每条分行显示标题、时段和地点。今天没有安排时可显示带日期的近期事项。主工作台把有时段安排铺在00–24时的北京时间条上，没有时段的事项单列。编辑器保留距今列。

旧 Rainmeter 数据可通过应用内原生编辑器显式选择文件夹、预览并合并。旧课表推断的学期年份、第一周周一、起止周及单双周必须核对。原皮肤和旧计划只读，不执行其中的动作。

命令行迁移工具面向原个人版数据目录，用于空工作台的初次初始化。通用版请使用应用内导入。使用迁移工具前先关闭个人版，再预览并显式写入，随后重新打开应用。

```powershell
.\desktop\migrate-workspace.ps1 -Preview
.\desktop\migrate-workspace.ps1 -Apply
```

默认等同 `-Preview`，不写工作台数据。`-Apply` 遇到已有日程或专注存档会跳过，不覆盖进度。需要合并到已有记录时使用应用内导入预览。迁移日志只显示数量和状态，不打印私人标题、计划名称或课程路径。`-SelfTest` 仅使用合成临时数据。

本机工作目录的 `planner.xml` 保存当前日程。发生替换后，`planner.previous.xml` 保留上一版。损坏原件在确认恢复时另存。发布文件应排除这三个类别以及任何导出的个人 XML。

### 性能采样

功能检查结束后再独立采样，以免构建或测试窗口影响结果。

```powershell
.\desktop\measure-widget.ps1 -ProcessId <preview-process-id> -DurationSeconds 300 -OutputPath .\local-records\workspace-performance.json
.\desktop\tests\PerformanceSamplerChecks.ps1
```

采样器读取指定进程、Rainmeter和DWM，按实际 `Stopwatch` 时长及逻辑处理器数量计算整机CPU百分比，内存以MiB报告。不可读计数为空值。可选 `-IncludeGpu` 仅提供低频引擎快照，不能相加作为整块显卡占用，也不能替代电池功耗或续航测试。此处不预设预览版性能数值，应比较同一机器、面积和显示状态下的实测结果。

## Android

当前 Android 候选版为 `3.2.0-rc.2`（versionCode 8），包名仍为 `com.tritime.app`。四种时钟和两种组合组件共享当前三地选择，独立番茄钟继续使用原计时会话。操作见[Android 使用说明](ANDROID_WORKSPACE.md)。

### 构建配置

| 工具 | 版本 |
| --- | --- |
| JDK | 17 及以上，本项目使用 21 验证 |
| Android SDK Platform | 37.0 |
| Android SDK Build Tools | 36.0.0 |
| Android Gradle Plugin | 9.2.1 |
| Gradle Wrapper | 9.4.1 |
| 最低 Android 版本 | 8.0 / API 26 |
| 目标 Android 版本 | 16 / API 36 |

安装相应 SDK，并设置 `JAVA_HOME` 与 `ANDROID_HOME`，或使用 Android Studio 配置 SDK 路径。不要将本机的 `local.properties` 提交到仓库。

### 调试版

```powershell
cd android
.\scripts\test-core.ps1
.\scripts\test-workspace.ps1
.\gradlew.bat :app:assembleDebug :app:lintDebug
```

首次构建需要联网下载 Gradle 和构建依赖，不要加 `--offline`。缓存齐备后，可在 Gradle 命令中加入 `--offline`。

产物为 `android/app/build/outputs/apk/debug/app-debug.apk`。

`test-core.ps1` 包括时间换算检查，以及 4×2 元信息格式和下一次时区切换检查。这些检查通过普通 JVM 执行。

`test-workspace.ps1` 使用合成数据、可控单调时间和独立重叠校验，覆盖日期、周次、XML、安全边界、计时恢复和时间条布局。3.2 RC2 包含 241,242 项工作台断言，其中 20 项覆盖专注闹钟调度，另有 65 项时间换算、25 项组件元信息、8 项特殊时区边界和 997 项目录与换城断言。

### 签名发布版

Windows 上可使用 PowerShell 7 执行以下命令。

```powershell
cd android
.\scripts\build-release.ps1
```

发布脚本默认允许联网下载构建依赖，会检查核心逻辑、构建 APK 并运行发布版 lint，再逐个校验 APK 内三份时钟资源的名称与 SHA-256，最终产物位于 `android/dist/TriTime-Android.apk`。缓存齐备后可运行 `scripts/build-release.ps1 -Offline` 离线构建。

首次运行发布脚本时，会在本地 `.signing/` 生成独立签名密钥和配置。该目录不随仓库分发，也不应提交到 Git。后续为同一应用提供覆盖更新时，需要保留并使用同一签名密钥。

新生成的密钥与本项目已发布 APK 的签名不同，不能直接覆盖安装发布版。请在独立测试设备或模拟器上使用自建 APK。

### 原生小组件检查

测试源码位于 `android/app/src/androidTest/`，使用 Android 自带 Instrumentation，无额外 JUnit 依赖。

```powershell
cd android
.\gradlew.bat :app:assembleDebugAndroidTest
```

测试 APK 和被测应用需要匹配的签名。安装相应测试构建后，用明确的设备序列号执行下列检查。

```powershell
adb -s <device-serial> shell am instrument -w com.tritime.app.test/com.tritime.app.WidgetInstrumentation
```

检查内容包括 RemoteViews 的真实加载、三地时区、数字边界、三行结构和实际宿主报告的尺寸。安装成功不能替代桌面验证：还应在目标桌面添加组件、检查占格，并观察离开应用后时钟是否继续刷新。

新工作台仪器 runner 通过 Gradle 参数选择。每次测试 APK 只注册选定的 runner。重新安装对应测试 APK 后再运行工作台检查。

```powershell
.\gradlew.bat '-PworkspaceTestRunner=com.tritime.app.WorkspaceInstrumentation' :app:assembleDebugAndroidTest
adb -s <emulator-serial> shell am instrument -w -e ui true -e controller true com.tritime.app.test/com.tritime.app.WorkspaceInstrumentation
```

`controller=true` 只允许在模拟器运行，用隔离偏好测试阶段恢复和通知去重，不应在个人手机上运行。3.2 RC2 在 Android 14 模拟器通过 1,136 项工作台检查。签名包另行验证 RC1 升级、设置页授权后自动更新闹钟、撤销后重新打开、熄屏连续两段提醒和 4×2 组件重新配置。不同厂商的后台策略、通知声音和省电限制仍需在目标设备上验证。

## 城市数据与跨平台核对

常规构建直接读取 `shared/clock-data`。Windows 由 `desktop/clock-resources.ps1` 把目录、许可和规则嵌入程序。Android 将同一目录作为 assets。`transitions.bin` 是带版本头的 gzip 数据，使用 `.bin` 后缀避免 Android 打包工具自动展开和重命名。原始数据、许可与重建命令见[第三方说明](../THIRD_PARTY_NOTICES.md)。

当前目录含 478 项，覆盖 418 个时区标识。默认城市沿用 `china`、`finland`、`western` 键，实际标识为 `Asia/Shanghai`、`Europe/Helsinki` 和 `America/Los_Angeles`。城市标识与时区标识分开，同一时区可有多个不同城市。换城不改变日程的北京时间。

Windows 在换算范围内使用内置 IANA 2026f 数据。Android 优先使用同版本或更新的系统规则，旧版用内置规则纠正。如果系统缺少城市所需的时区标识，会先尝试兼容别名。两种标识都不可用时跳过该城市。

桌面组件的时钟和日期由原生 `TextClock` 刷新。当手机规则滞后导致当前偏移不符时，组件临时使用校正后的 GMT 偏移。应用在系统或内置规则的下一个切换点安排非精确、非唤醒更新。休眠和批处理可能推迟文字后缀或偏移校正。

### 可选的完整时区检查

准备 CPython 3.12、JDK 21、Windows .NET Framework 和 [tzdata 2026.6 wheel](https://pypi.org/project/tzdata/2026.6/#files)。从仓库根目录运行以下脚本，`-Python` 可指向解释器路径。

```powershell
.\tests\check-city-rules.ps1 -Wheel .\tzdata-2026.6-py2.py3-none-any.whl -Python python
```

脚本用 Python ZoneInfo 读取独立的上游 TZif 文件，生成固定日期、可复现的随机时刻及规则切换前后的样本。随后 C# 和 Java 分别核对 UTC 偏移、夏令时标记与反向换算。时区数据版本不变时，当前脚本每端各核对 155,108 个样本。输出保存在忽略的 `tests/bin/city-rules` 下，测试不需要连接手机。
