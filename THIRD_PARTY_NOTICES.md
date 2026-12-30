# 第三方说明

本文件只说明以下第三方组件的来源与许可，不为项目其余代码指定开源许可证。

## Google Material Design Icons

Android 应用图标使用 `schedule` 时钟图形的路径，来自 [Google Material Design Icons](https://github.com/google/material-design-icons)，依照 Apache License 2.0 使用。项目为该图形添加了背景并调整颜色。

- 文件：`android/app/src/main/res/drawable/ic_launcher.xml`
- [上游许可](https://github.com/google/material-design-icons/blob/master/LICENSE)
- 完整许可文本：[LICENSE-Apache-2.0.txt](third_party/LICENSE-Apache-2.0.txt)

## Gradle Wrapper

`android/gradlew`、`android/gradlew.bat` 和 `android/gradle/wrapper/gradle-wrapper.jar` 来自 Gradle，依照 Apache License 2.0 分发。启动脚本中的原版权与许可声明已保留。

- [Gradle 上游](https://github.com/gradle/gradle)
- 完整许可文本：[LICENSE-Apache-2.0.txt](third_party/LICENSE-Apache-2.0.txt)

## Windows 图标

`desktop/source/app.ico` 沿用提供的原 TriTime 程序资源，其权利归原权利人。本项目没有将该图标列入 Google 图标许可范围，也没有为其额外授予开源许可。

## 城市和时区数据

`shared/clock-data/cities.tsv` 的地名、别名和时区映射取自 [Unicode CLDR 48](https://github.com/unicode-org/cldr/tree/release-48/common)，并补充了常用城市和搜索词。完整的 [Unicode License v3](shared/clock-data/LICENSE-UNICODE.txt) 与数据一起打包。

普通构建使用仓库中已有的目录文件。如需重建，下载同一 CLDR 版本的 `common/main/zh.xml`、`common/supplemental/windowsZones.xml`、`common/bcp47/timezone.xml` 和根目录的 `LICENSE` 到一个目录。运行 `uv run --with pypinyin==0.55.0 tools/build-city-catalog.py <目录>`。生成器校验源文件哈希，拼音只在生成搜索索引时使用。

## 离线时区规则

`shared/clock-data/transitions.bin` 保存了从 [IANA 时区数据库 2026f](https://data.iana.org/time-zones/releases/tzdata2026f.tar.gz) 提取的时刻、UTC 偏移和夏令时变化数据。生成器读取 [tzdata 2026.6](https://pypi.org/project/tzdata/2026.6/#files) 中的公共领域时区数据，应用不分发 Python 模块或解释器。规则库的上游说明见 [IANA 数据库许可](https://data.iana.org/time-zones/tzdb/LICENSE)。

使用 CPython 3.12，下载上面版本的 wheel 后运行 `python tools/build-clock-rules.py <wheel 文件>`。脚本校验 SHA-256 和数据版本。常规构建直接嵌入已有文件，运行时不需要下载数据。
