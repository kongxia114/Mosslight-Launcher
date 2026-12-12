## 下载

见本页底部 **Assets** 里的那个 zip（文件名里的版本号就是这一版的 tag）：

| 下哪个 | 适用 | 大小 | 运行前提 |
|---|---|---|---|
| `Mosslight-2.0-v*-win64.zip` | Windows x64 | 约 2~3 MB | .NET 10 **桌面运行时**（x64） |
| `Mosslight-2.0-v*-win-arm64.zip` | Windows ARM64 | 约 2~3 MB | .NET 10 **桌面运行时**（arm64） |
| `Mosslight-2.0-v*-linux-x64.tar.gz` | Linux x64（命令行版） | 约 0.5 MB | .NET 10 运行时（`dotnet-runtime-10.0`） |
| `Mosslight-2.0-v*-linux-x64-gui.tar.gz` | Linux x64（图形界面，双击打开） | 约 15 MB | .NET 10 运行时 + 图形依赖 |

**为了极致轻量，只提供框架依赖的单文件包。** 解压出来就一个 `Mosslight.exe`，
双击即可 —— 语言数据（5 种）已经编在 exe 里面，不用再带别的文件。

**如果双击提示缺少 .NET 10**：说明这台机器还没装运行时。
请去微软官网下载 **.NET Desktop Runtime 10.0**（x64 / arm64 按机器选）：

<https://dotnet.microsoft.com/download/dotnet/10.0>

注意**不是** SDK，也**不是** ASP.NET Core Runtime。装一次，以后每个版本都只下 2~3 MB。

> **Linux**：暂未提供。界面是 WPF（Windows 专属），Linux 版需要换 UI 框架重写，仍在评估中。

---

## 怎么运行

1. 把 zip **解压**到一个你有写权限的目录（桌面、`D:\Games\` 之类都行）。
   ⚠️ 别在压缩包里直接双击 —— 那样 Windows 会拿临时目录当工作目录，日志和崩溃记录不好找。
2. 双击 `Mosslight.exe`。
3. 第一次启动会去扫本机的 Java，稍等几秒。

> 需要 64 位 Windows 10 1809 及以上。

## 解压之后只有一个文件

```
Mosslight.exe          ← 单文件，双击这个，就它一个
```

它是**框架依赖**的单文件：exe 里没有 .NET 运行时，用你机器上装的那份
（就是上面那个 .NET Desktop Runtime 10.0）。

五种语言的文案**已经编在 exe 里面**了，不需要任何跟着一起走的目录或数据文件。
只把 `Mosslight.exe` 拷到别处（U 盘、别的电脑）照样能用 —— 前提是那台机器也装了运行时。

**想改翻译的话（可选）**：在 `Mosslight.exe` 旁边放一份 `Assets\lang\zh_CN.json`
就能覆盖**那一种**语言 —— 键就是界面上的中文原文，改哪个值就改哪条文案；
没放的语言继续用 exe 里内置的那份。这个目录**不放也完全不影响使用**。

## 配置放在哪

默认在 `<启动器目录>\Mosslight\`（整个文件夹复制走就是完整迁移）。
窗口大小、界面语言这类「跟这台机器绑着」的状态记在注册表
`HKEY_CURRENT_USER\Software\Mosslight` 下。

## 出错了我该看什么

- `Logs\launcher.log` —— 启动器自己的流水（启动游戏时那条命令行也会记在这儿）
- `Logs\crash.log` —— 崩了的话在这里，发 issue 时把它带上
- 设置页里那个开关能打开**日志窗口**，看的是同一份内容

## 这次改了什么

这一版的具体改动记在仓库根的
[`CHANGELOG.md`](https://github.com/kongxia114/Mosslight-Launcher/blob/HEAD/CHANGELOG.md) 里。

自动发版时，本页开头会被替换成 `CHANGELOG.md` 里**对应那一节**
（先找精确匹配 tag 的小节 `## 2.0.0`，找不到就用 `## 未发布`），
末尾再挂一个跟上个版本的 diff 链接。
所以**发版前要做的只有一件事**：把要说的话追加到 `CHANGELOG.md` 的 `## 未发布` 小节里 ——
什么都没有的话，正文只会留下一句"没找到说明"。

---

<sub>这份正文是**兜底版本**：正常情况下 Release 流程会现场生成一份（带上这一次的
zip 名和**真实大小**、`CHANGELOG.md` 里的更新内容、与上个版本的 compare 链接）覆盖掉它。
看到这一份，说明生成那一步没跑成 —— 上面的下载说明依然是对的
（大小那里写的是"约"值，所以不会过期）。</sub>
