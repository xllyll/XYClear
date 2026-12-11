<p align="center">
  <img src="assets/XYClear.png" width="128" alt="XYClear Logo"/>
</p>

<h1 align="center">XYClear</h1>

<p align="center">
  轻量、安全的 Windows 磁盘清理工具<br/>
  扫描 C / D / E… 各固定盘上的临时文件、缓存、日志，确认后永久删除并释放空间
</p>

<p align="center">
  WPF 深色界面 · 零依赖（只用系统自带的 .NET Framework 4.8）· 双击 <code>XYClear.exe</code> 就能跑
</p>

## 界面预览

| 主界面 | 文件夹树 |
| --- | --- |
| ![主界面](assets/screenshots/main.png) | ![文件夹树](assets/screenshots/tree.png) |
| 磁盘占用环形比例（低于 10% 变红）· 清理项卡片 · 扫描明细 | 点击磁盘卡片选中该盘，懒加载展开目录并显示占用，可加入清理项 |

| 扫描动画 | 清理确认 |
| --- | --- |
| ![扫描动画](assets/screenshots/scanning.png) | ![清理确认](assets/screenshots/confirm.png) |
| 旋转弧 + 呼吸点 + 实时文件数/体积 + 进度条，可随时取消 | 永久删除前列出每项明细与合计，二次确认才动手 |

## 特性

- **看得见的占用**：每个固定盘一张卡片，环形进度按真实已用比例绘制；占用低于 10% 时环与百分比变红提示。
- **按盘清理**：点击磁盘卡片选中该盘，扫描自动限定在该盘；「文件夹树」懒加载展开目录结构、后台统计每个文件夹的占用大小（可停止计算、无权限如实标注），选中文件夹一键「加入清理项」。
- **先扫后删**：扫描只读统计 → 勾选 → 确认框列明细 → 才永久删除；删除不进回收站，但每个文件都写审计日志。
- **时间过滤**：只删修改时间早于截止时间的文件，默认 7 天，刚产生的临时文件不会误删。
- **深色一体化 UI**：自定义标题栏、深色确认弹窗、扫描/清理动画层，风格统一。
- **零依赖构建**：`build.bat` 调用系统自带 csc.exe 编译，不需要 SDK 或 Visual Studio。

## 运行

- 直接双击 `XYClear.exe`（普通权限即可，扫描和清理当前账户的垃圾）。
- 想清理 `C:\Windows\Temp`、其他账户的临时目录等系统位置，点右上角「以管理员身份运行」重新提权。
- 改过代码后运行 `build.bat` 重新编译（调用 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，不需要装 SDK 或 Visual Studio）。

## 使用流程

1. 左侧勾选要清理的项目（默认勾选安全项，回收站、预读取、各盘根目录 Temp 默认不勾）。
2. 选「只删除修改时间早于」的天数，默认 7 天——刚产生的临时文件不会被误删。
3. 点「开始扫描」，右侧出现扫描动画（旋转弧 + 已发现文件数/体积 + 进度条），结束后列出每个目录的文件数和体积，可随时「取消」。
4. 点「开始清理」，弹窗列出将删除的明细，确认后才会动手；删除是**永久性**的，不进回收站。
5. 清理结束后会提示释放了多少空间，并给出日志文件位置。

「添加自定义文件夹…」可以把你自己确认没用的目录加进清单（盘根目录、系统目录、文档/桌面等位置会被拒绝）；
也可以在「文件夹树」里浏览某个盘、选中文件夹后「加入清理项」，走同一套守卫校验。

## 内置清理项

| 分类 | 项目 | 默认 | 备注 |
| --- | --- | --- | --- |
| 临时文件 | 用户临时文件 | ✅ | `%TEMP%`、`%LOCALAPPDATA%\Temp` |
| 临时文件 | 所有用户临时文件 | ✅ | 需要管理员 |
| 临时文件 | Windows 临时文件 | ✅ | 各盘 `Windows\Temp`，需要管理员 |
| 临时文件 | 各盘根目录 Temp | ❌ | `D:\Temp`、`E:\tmp` 之类，自己确认后再勾 |
| 浏览器缓存 | 浏览器缓存 | ✅ | Chrome / Edge / Firefox 的 Cache、Code Cache、GPUCache、Service Worker 缓存 |
| 浏览器缓存 | 旧版 IE 缓存 | ✅ | `INetCache` |
| 系统缓存 | Windows 更新下载缓存 | ✅ | 删后更新会重新下载；更新安装中别清 |
| 系统缓存 | 缩略图与图标缓存 | ✅ | `*cache_*.db`，会自动重建 |
| 系统缓存 | 显卡着色器缓存 | ✅ | 首次跑游戏会重新编译 |
| 系统缓存 | 预读取文件 | ❌ | 删后下次开机略慢 |
| 开发者缓存 | 开发者工具缓存 | ✅ | npm / pip / NuGet / Yarn / VS Code |
| 日志 | 系统日志 | ✅ | CBS、DISM、MoSetup、WindowsUpdate |
| 崩溃报告 | 崩溃报告与内存转储 | ✅ | CrashDumps、WER、Minidump |
| 回收站 | 回收站 | ❌ | 清空后里面的文件找不回来 |

## 不会碰的东西

只清理「删掉会自动重建」的位置。**不碰**用户文档、桌面、图片音乐视频、已安装的程序目录、
`Windows.old`、页面文件/休眠文件、注册表，也不做注册表清理和「系统瘦身」之类的改动。

## 安全设计

- **白名单**：每个文件删除前都要通过 `PathGuard.IsUnder(file, root)` 校验，必须位于该清理项的根目录之内（`C:\ab` 不会被当成 `C:\a` 的子目录）。
- **不跟随链接**：遇到目录联接 / 符号链接（重解析点）一律跳过，不会顺着链接删到别的盘。
- **不删根**：`PathGuard.IsDriveRoot` 拒绝盘根目录；自定义文件夹不允许选盘根、系统目录和用户文档目录。
- **时间过滤**：只删早于截止时间的文件，默认 7 天。
- **先扫后删**：必须扫描 → 勾选 → 二次确认才会删除，确认框里列出每一项的文件数与体积。
- **失败不炸**：被占用、无权限的文件只计数并跳过，不会中断整次清理。
- **留痕**：每个被删/被跳过的文件都写进 `%LOCALAPPDATA%\XYClear\logs\clean-日期-时间.log`，界面「打开日志」可直接定位。

## 自检

`SelfTest.exe` 是控制台自检程序，**只在临时目录里建沙箱**验证逻辑，不会碰真实的系统垃圾：

```
build.bat
SelfTest.exe
```

覆盖：路径守卫（前缀陷阱、`..` 规范化、受保护目录）、路径展开（环境变量、`{ROOT}`、通配、拒绝相对/网络路径）、
扫描与删除（只删旧文件、保留新文件、占用文件跳过、目录联接不穿透、规则外文件不动、规则根目录保留、空子目录清理、释放体积精确）、
文件夹树占用统计、磁盘环形比例换算与低占用红色阈值、日志写入、界面 XAML 解析与布局。

`SelfTest.exe --shot <目录>` 会把界面直接渲染成 `idle.png` / `busy.png` / `tree.png` / `confirm.png`（不依赖屏幕是否点亮），
改界面时用它比对效果；本 README 的界面预览图即由此生成。

## 目录结构

```
src/Models      CleanRule / ScanItem / DriveUsage / CleanReport / FolderMeasure
src/Core        PathGuard 路径守卫 · PathPattern 路径展开 · RuleRegistry 规则清单
                Scanner 扫描 · Cleaner 删除 · CleanLogger 日志 · DriveScanner 磁盘信息
                FolderExplorer 文件夹树懒加载与占用统计
src/UI          MainWindow.xaml 界面 · MainWindowController 交互逻辑 · MessageDialog 弹窗 · ViewModels
src/Program.cs  程序入口
tests           SelfTestProgram 自检
build.bat       编译脚本（生成 XYClear.exe 与 SelfTest.exe）
assets          XYClear.svg 矢量 Logo · XYClear.png 高清预览 · XYClear.ico 多尺寸窗口图标
assets/screenshots  界面预览图（main / tree / scanning / confirm）
```

要加新的清理项，在 `src/Core/RuleRegistry.cs` 里加一条 `Make(...)` 即可，路径支持 `%环境变量%`、
`{ROOT}`（每个固定盘根目录）和整段目录通配 `*`。