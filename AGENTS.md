# PSS Auto Login — Codex 开发交接

## 项目状态

- 目标：在 Windows 上管理多个 Pixel Starships 账号，并自动完成游戏内切换账号与登录。
- 仓库：https://github.com/wbw0880-GH/PSSAutoLogin
- 默认分支：`master`。
- 当前发布版：`v2.1.1`。
- 当前版本提交：`4e09516`；模板修正提交：`dc945e5`。
- Git 仓库使用 **SHA-256**，不是默认的 SHA-1。克隆、迁移或重写历史时不得改变对象格式。
- 工作区在交接时应保持 `git status` 干净，并已跟踪 `origin/master`。

## 技术栈与运行环境

- C#、.NET Framework、WinForms、Win32 P/Invoke。
- 使用 Windows 自带的 `Microsoft.NET\Framework64\v4.0.30319\csc.exe` 编译，不依赖 dotnet SDK。
- 保持旧编译器可接受的 C# 语法，不要直接使用 records、元组、using declarations 等现代语法。
- `app.manifest` 使用 `requireAdministrator`：PSS 以管理员权限运行，普通权限进程会被 UIPI 拦截。不要降低此权限要求。
- `src/Program.cs` 设置 DPI awareness，不要移除，否则坐标和截图可能偏移。
- OpenCvSharp 固定为 **4.13.0.20261107**，使用 Windows x64 Slim 运行时。
- 当前项目选择 OpenCvSharp4 是为了兼容 .NET Framework。OpenCvSharp5 需要 .NET 8+，不能只升级包而不迁移运行时。
- `app.config` 中的程序集版本重定向是运行所必需的，尤其是 `System.Memory` 和相关依赖。

## 源码结构

- `src/Program.cs`：进程入口、DPI、WinForms 启动。
- `src/Models.cs`：账号、加密账号记录、配置和坐标模型。
- `src/Storage.cs`：账号 DPAPI 加密存储与配置 JSON 序列化。
- `src/MainForm.cs`：紧凑双页界面、账号编辑、坐标捕获和后台任务状态。
- `src/Automation/GameAutomation.cs`：窗口查找、登录状态流程、识别等待和超时保护。
- `src/Automation/InputDriver.cs`：`IInputDriver` 与 Win32 点击、按键、`WM_CHAR` 文本输入。
- `src/Automation/NativeMethods.cs`：Win32 API 声明和输入结构。
- `src/Vision/GameVision.cs`：窗口截图、模板匹配、多尺度识别、脱敏故障截图。
- `src/Properties/AssemblyInfo.cs`：程序版本号；发布前必须更新三个版本字段。
- `assets/templates/`：中文界面的 `hammer.png`、`login_as.png`、`account.png` 模板。
- `tools/restore-packages.ps1`：固定版本的 NuGet 包下载和还原。
- `tools/package-release.ps1`：生成本地版本目录与 ZIP。
- `THIRD-PARTY-NOTICES.txt`、`licenses/`：第三方许可，分发时必须保留。

## 当前登录行为

默认从 PSS 主界面开始：

1. 优先匹配 `Pixel Starships.exe` 主窗口，再使用窗口标题匹配。
2. 激活窗口，等待 400ms。
3. 识别锤子图标；识别失败时可使用手动捕获的锤子坐标。
4. 点击后等待并识别设置页的“登录为”，超时则停止，不得继续盲点。
5. 点击“登录为”，等待并识别账号输入框。
6. 点击账号框，使用 `PostMessage(WM_CHAR)` 逐字符输入账号。
7. 等待 200ms，按 Tab，再等待 300ms。
8. 使用 `WM_CHAR` 输入密码，最后一个字符后无额外固定延时，立即按 Enter。
9. 只报告操作已发送，不要在没有界面证据时宣称登录成功。

界面选项：

- “已在登录框（跳过前两步）”：不点击锤子和“登录为”，直接等待账号框。
- “图像识别”：关闭后使用手动坐标及原来的固定等待流程。
- 操作期间按 Esc 中止。
- **不要自动清空账号或密码框**。两个清空环节是用户明确要求移除的；若框内已有旧内容，当前行为是直接输入。
- 不要把文本输入改成单纯 `SendInput` Unicode 或第三方 `TextEntry()`；PSS 当前依赖已验证的 `WM_CHAR` 路径。

## 图像识别与模板

- 默认阈值：`0.88`；默认步骤超时：`5000ms`。
- 模板基于约 1920 像素宽的中文游戏客户区，按窗口宽度及 0.85、0.925、1.0、1.075、1.15 因子进行缩放匹配。
- 当前 `hammer.png` 为用户手动裁剪的 **62×59** PNG，替代了旧 75×80 模板。
- 新锤子模板离线正样本约 0.996，实时识别为 **0.9953**；无图标负样本为 0.4538。
- `login_as` 和 `account` 已在原始截图中离线验证为 1.0000，但不要把这描述成所有页面的最新版实时全流程验证。
- 截图使用前台客户区 `CopyFromScreen`。游戏被遮挡、最小化或切换显卡渲染方式时可能失败。
- 游戏更新、语言、动画、DPI 和窗口比例变化可能使模板失效。必须保留手动坐标回退。
- 修改模板时同时测试正样本和真正不含目标的负样本。注意设置页和登录框截图的右上角仍可能显示锤子，不能把它们误标为锤子负样本。
- 故障截图保存到 `%LOCALAPPDATA%\PSSAutoLogin\logs`，保存前遮挡中央账号密码区域。不要记录凭据。

## 凭据与本地数据

- 账号密码使用 Windows DPAPI `DataProtectionScope.CurrentUser` 加密。
- 本地数据位于 `%LOCALAPPDATA%\PSSAutoLogin`：
  - `accounts.dat`：加密账号数据。
  - `settings.json`：窗口、坐标和识别设置。
  - `logs/`：脱敏故障截图。
- 不得将账号、密码、令牌、实际 `accounts.dat` 或用户设置提交到 Git。
- 不要把凭据上传到云端或写入日志、截图、测试代码、发布说明。
- 如果增加备份/导出功能，默认仍须本地加密，不得明文导出。

## 构建与运行

在项目根目录：

```bat
build.bat
run.bat
```

`build.bat` 会：

1. 调用 `tools/restore-packages.ps1` 还原固定版本依赖。
2. 编译 WinForms exe。
3. 将 `OpenCvSharp.dll`、`OpenCvSharpExtern.dll`、相关 System DLL 和 `PSSAutoLogin.exe.config` 复制到 exe 同目录。

注意事项：

- 构建前正常关闭正在运行的 `PSSAutoLogin.exe`，否则 Windows 可能锁定输出文件。
- 程序不再能脱离依赖单独复制一个 exe。发布或移动时保留 DLL、配置、`assets/` 和 `licenses/`。
- `packages/`、生成的 exe/DLL、`releases/` 均被 `.gitignore` 排除。

## 验证要求

项目目前没有正式测试项目。不要自行引入大型测试框架或脚手架；可使用临时检查器，完成后删除。

每次修改后至少：

1. 执行 `git diff --check`。
2. 执行 `build.bat`，确保实际编译通过。
3. 启动 exe，检查版本号和两个页面布局。
4. 涉及输入流程时，用模拟窗口或测试账号验证，不使用用户真实密码。
5. 涉及模板时，验证正样本、负样本和实时窗口匹配分数。
6. 实机测试输入时使用虚构邮箱和密码，不要按 Enter 提交；真实登录结果由用户确认。
7. 测试进程操作管理员权限的 PSS 时也需要相同权限。
8. 完成后删除临时 exe、脚本、截图和下载文件，并检查 `git status`。

已知验证结果：

- `v2.1.1` 构建、启动和模板实时锤子识别通过。
- GitHub `v2.1.1` ZIP 已重新分块下载并验证与本地文件哈希一致。
- 不要据此宣称所有未来改动都已实机验证；每项改动仍需单独验证。

## 版本管理与发布

当前标签：

- `v1.0.0`：原始可用坐标版。
- `v2.0.0`：模块化和 OpenCV 识别。
- `v2.1.0`：紧凑双页界面。
- `v2.1.1`：新锤子模板。

仓库从 SHA-1 迁移到了 SHA-256，标签名称和提交内容保留，但哈希发生变化。旧哈希和新哈希对照保存在交接机器的 `releases/git-sha256-migration.txt`；旧 Git 对象备份也在该机器的 `releases/git-sha1-backup-*.git`。这些文件不推送到仓库。

正常发布顺序：

1. 完成代码修改和验证。
2. 更新 `src/Properties/AssemblyInfo.cs` 的版本号。
3. 关闭正在运行的登录器并执行 `build.bat`。
4. 用独立 Git 提交记录版本号，例如 `chore: release vX.Y.Z`。
5. 获取提交哈希并生成本地发布包：

```powershell
$commit = git rev-parse HEAD
powershell -ExecutionPolicy Bypass -File tools/package-release.ps1 -Version vX.Y.Z -Commit $commit
```

6. 创建同名的 annotated tag。
7. 推送分支和标签。当前网络环境下使用 HTTP/1.1：

```bash
git -c http.version=HTTP/1.1 push origin master
git -c http.version=HTTP/1.1 push origin vX.Y.Z
```

8. 在 GitHub 创建同名 Release，上传 `releases/PSSAutoLogin-vX.Y.Z.zip`，说明中写入 ZIP 的 SHA-256。
9. 检查 Release 为公开非草稿、资源状态为 uploaded、远程大小与本地一致，并重新下载验证 SHA-256。

版本档案规则：

- `releases/vX.Y.Z/` 和对应 ZIP 一旦发布就视为不可变；修正应使用新版本号。
- `tools/package-release.ps1` 默认拒绝覆盖已有版本，不要绕过这一保护。
- 文档或测试修改可以只提交 `master`，不必为了非功能变化创建新 Release。
- 未经用户明确要求，不要自行推送远程、创建 Release 或改写公共历史。

## 已知限制与后续方向

- 当前模板针对中文界面，其他语言需要独立模板或多语言匹配。
- 登录结果没有自动判定，只确认输入和回车操作已发送。
- 仍有账号后 200ms、Tab 后 300ms 等固定等待，可在有可靠状态识别后再优化。
- 截图依赖游戏可见，不支持可靠的最小化/后台识别。
- 不要通过内存读写、DLL 注入、封包或绕过验证码/反作弊来解决问题。
- H.InputSimulator 只能整理输入代码，不能消除 UIPI 或替代当前 `WM_CHAR` 兼容性。
- TcNo Account Switcher 使用 Go/Web 技术栈和 GPL-3.0，只参考账号管理设计，不直接复制代码。

## Codex 开始工作前

先执行并理解当前状态：

```bash
git status --short --branch
git log --oneline --decorate -5
git rev-parse --show-object-format
```

优先做小而可回退的提交。保持现有可用行为、账号安全和本地发布档案，不要把“能编译”写成“实机登录已验证”。
