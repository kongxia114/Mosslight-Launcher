Linux 版（Avalonia）本次更新，Windows 版无改动。

### 修复

- **Java 识别不到 / 游戏起不来**：现在会扫描 `/usr/lib/jvm`、`/usr/lib64/jvm`、`/opt/java` 等目录，设置页也能手动指定并重新扫描。
- **启动报 `ClassNotFoundException: KnotClient`**：启动前自动补齐缺失的库（Fabric / Forge 等都覆盖）。
- **进游戏后窗口闪退**：启动前自动补齐缺失的资源文件（`assets/objects`），不再因为资源不全崩在渲染线程。
- **Modrinth 搜索永远 0 结果**：类型参数映射错误（`mods` → `mod`），已修。
- **下载页「安装选中项」按钮错位、版本详情按钮悬空、帮助页图标缺失** 等界面问题。

### 新增

- 下载页左侧分类栏（版本 / 社区资源 / 安装包），Modrinth 完整流程：搜索 → 详情 → 选游戏版本 → 装到哪儿。
- 加载器安装（Fabric / Forge / NeoForge / Quilt / OptiFine / Cleanroom 等）。
- 整合包安装（本地 `.mrpack` 与 Modrinth 在线）。
- 数据包导入、世界页（存档列表 + zip 备份）。
- 账户第三方登录（LittleSkin / 标准 Yggdrasil 密码登录）。
- 设置页标签：启动 / 个性化 / 其他；版本详情标签：概览 / 设置 / Mod 管理。
- 主题色切换、启动页背景图、日志窗口、收藏夹。
- 版本「高级管理」：补全缺失文件 / 导出启动脚本 / 删除版本。

### 打包

- Linux 包新增 `Mosslight.sh` 启动脚本：自动在 `~/.dotnet` 等位置找 .NET 运行时，双击即可运行。
- `install.sh` 可把程序装进应用菜单（`~/.local/bin/mosslight` + 图标）。

> 使用前请确认：Java 21（`sudo apt install openjdk-21-jre`）+ 图形依赖（`libgl1 libopenal1 libx11-6 …`）。
