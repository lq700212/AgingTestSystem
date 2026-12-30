---
name: agingtest-regression
description: AgingTestSystem 项目专属的最终测试验证技能：一键完成"构建 → 真机冒烟测试 → 全量回归测试用例"。回归 harness 覆盖 PasswordHasher/UserManager 登录权限/配置归一化/IO 映射解析/配方存储/双日志器/面板布局锚定联动/工艺策略/项目档案热更删除/终结器释放/关窗竞态/MES映射上报/规则表达式/工艺策略窗/电流报表画面/软件激活(Kaleidoscope授权核)等全部核心逻辑类（2692 断言）。当用户要求"跑测试、冒烟测试、回归验证、测一遍、发布前验证、改完代码验证一下"或修完 bug/加完功能需要验证时使用；新增测试用例也必须沉淀到本 skill 的 tests/TestRunner.cs 中。
---

# AgingTestSystem 回归测试套件（冒烟 + 用例一体）

本项目（WinForms/.NET Framework 4.x）**没有单元测试框架**，本 skill 用
"csc 编译独立 harness + 自研 Check 断言"的方式实现可离线自动化的全量回归，
是项目的**最终测试验证手段**。UI 像素级问题另见全局技能 `winforms-ui-debug`（两者分工：
本管逻辑正确性，那管视觉正确性）。

> 开工前先读 `AGENTS.md`（UTF-8 编码、改后必构建、文档同步等红线全部适用）。

## 一、快速用法

```powershell
# 一键全跑：构建 → 冒烟(真机 exe 存活) → 全量回归用例（发布/大重构用，默认）
powershell -ExecutionPolicy Bypass -File ".opencode\skills\agingtest-regression\scripts\build_and_test.ps1"

# 按影响面跑：构建 → 冒烟 → 只跑 git 改动命中的模块（日常小改用，最常用）
powershell -ExecutionPolicy Bypass -File ".opencode\skills\agingtest-regression\scripts\build_and_test.ps1" -Affected

# 只冒烟（已构建好的 exe 启动存活 18s 判定；设备连接超时导致真实启动要 10~15s）
powershell -ExecutionPolicy Bypass -File ".opencode\skills\agingtest-regression\scripts\smoke_test.ps1"

# 只跑回归用例（不重新构建，引用 bin\Debug 现有产物；-Modules 可指定子集）
powershell -ExecutionPolicy Bypass -File ".opencode\skills\agingtest-regression\scripts\run_unit_tests.ps1" -Modules "UiStyleV172_1,ThemeManager"

# 查有哪些模块 / 看某次改动会命中哪些模块（不执行，只分析）
powershell -ExecutionPolicy Bypass -File ".opencode\skills\agingtest-regression\scripts\run_unit_tests.ps1" -Modules "list"
powershell -ExecutionPolicy Bypass -Command "& '.opencode\skills\agingtest-regression\scripts\get_affected_modules.ps1' -Files @('AgingTestSystem\Dialogs\CommonParameterForm.cs')"
```

## 一点五、分级回归策略（V1.72.4：小改不跑全量）

- **日常小改**（单个窗体/单个服务/单个模型）：`build_and_test.ps1 -Affected`，
  按 `git diff` 自动算模块子集（如公共参数窗间距只跑 `UiStyleV172_1`，17 条秒过）。
- **必须全量**：大重构、发布前、改了骨架（csproj/Interfaces/用例自身/scripts）。
  映射不到的新文件/接口改动会自动兜底全量（fail-safe，宁多跑不漏测）。
- **纯用例改动走 TESTONLY**：只碰 `tests/TestRunner.cs` /
  `tests/DeviceManagerIntegrationTests.cs` 时，按 diff 行号反查 `XxxTests()`
  方法→`allModules` 字典，只跑命中模块（≤3 个；产品 exe 未变，冒烟跳过；
  纯注释改动直接跳过回归）。helper 改动沿调用链往上归属（如 `SweepXxx`→
  `DeviceManagerSweep`）；碰 `Main`/`allModules`/`Check`/`BuildTestManager`/
  Fake 类等公共脚手架、跨 3 个以上模块一律兜底全量。
- **映射表**在 `scripts/get_affected_modules.ps1` 的 `$Map`：
  **新增产品 .cs 文件必须在此登记**（否则每次改它都付全量代价）；
  登记时连带"断言交互"的模块一起写（如 TestEventLogger 改格式→全部 DeviceManager* 都读 CSV）。
- 判定标准：退出码 0 = 全绿；输出末尾 `PASS = n FAIL = 0 / ALL PASS`。
  失败时会打印每条失败断言的名称与实际值明细。

## 一点六、发版（混淆加固包）流水线（kaleidoscope V2.11.9 加固链融合 + ConfuserEx 第二层）

- **一键发版**（版本缺省读 `BuildWatermark.ReleaseLabel`，工作区脏默认拒绝；**必须提供完整性签名私钥**）：
  `powershell -ExecutionPolicy Bypass -File ".opencode\skills\agingtest-regression\scripts\obfuscated_release.ps1" -KeyFile <integrity-signing.key 路径>`
  （私钥缺省读环境变量 `KX_SIGN_KEY_FILE`，其次 `tools\IntegrityKey\integrity-signing.key`（DPAPI、
  gitignore）；公钥 `tools\IntegrityKey\integrity-pubkey.txt` 入库；与激活码私钥分离；私钥只在
  厂商电脑，绝不入库、绝不进包/归档）。前置强校验：`ReleaseLabel` 与 `AssemblyFileVersion` 前三段
  一致（native `-RequireIntegrityVersion` 会拿清单 `VERSION` 与 exe FileVersion 比对）、
  `Directory.Build.props` 的 `KxIntegrityHeader` 与公钥文件在位、ConfuserEx CLI 在位。
  全流程：前置检查 → Release Rebuild（临时翻 `IsObfuscatedBuild=true`，finally 还原）→
  **库统一混淆入口** `ThirdParty\kaleidoscope\Tools\obfuscate-host.ps1`（Obfuscar 2.2.50，缺失自动从
  nuget 下载并缓存库 `Tools\obfuscar\`）按 `AgingTestSystem\obfuscar.xml` 同批混淆 3 模块：
  `烧屏测试控制中心.exe` + `Kaleidoscope.Core.dll` + `Kaleidoscope.Security.dll`
  （全量改名含 public + Unicode 混淆名 + `HideStrings=true` 字符串加密；脚本内字节视图断言
  敏感明文消失（含 `IntegrityGuard` 与专属 header `AGINGTESTSYSTEM-INTEGRITY-V1`）/
  `AgingTestSystem.Models`+`Kaleidoscope.Models` 契约保留 / 无 `KX_DEV_LICENSE`）→
  **ConfuserEx 1.6.0 第二层** `Tools\confuse-host.ps1`（`-InDir` 混淆输出、`-OutDir` 干净目录、
  3 模块同批；anti tamper 方法体加密 + constants + ctrl flow + anti ildasm，**不改名**；工具在
  `ThirdParty\kaleidoscope\Tools\ConfuserEx\Confuser.CLI.exe`，库 gitignore，可用 `-ConfuserExe`）→
  构建 ReleaseGuard 版 native（`-Configuration Release -ReleaseGuard -OutDir <conf目录> -Force
  -IntegrityPubKeyB64 <公钥> -IntegrityHeader <header> -RequireIntegrityVersion`；断言
  `native\KxSecurityNative\obj\obj-Release-guard\kx_integrity_build.h` 的 header/公钥与项目一致）→
  组包 → **库加固入口** `ThirdParty\kaleidoscope\Tools\harden-release.ps1`（`-SkipNative
  -AllowRenamedPublicApi -Header <header> -PubKeyB64 <公钥> -Version <ReleaseLabel>`：native 明文
  扫描；对包顶层全部 dll/exe 签 `integrity.dat`（首行 header、`VERSION <ReleaseLabel>`、12 个
  受保护文件含 `KxSecurityNative.dll`；**`exe.config` 不在清单内，现场可改设备参数**）并复核；
  脚本自检清单首行 header 与 VERSION 行）→ 三项验收 → 归档 → 还原校验。
  看到 `发版成功 + 验收全过` 才算成；退出码 1=构建/混淆/加固挂、2=验收挂、3=环境缺（私钥/库工具）、
  4=工作区脏。-DebugPackage 打调试包（不翻标记不混淆不加固、免私钥，产物 `release/<版本>-dbg/`）。
- **产物**（`release/<版本>-obf/`，gitignore 永不入库）：`包/`（混淆 + ConfuserEx 加固后 exe +
  Kaleidoscope 两个分层 dll + 未混淆第三方 dll + ReleaseGuard 版 `KxSecurityNative.dll` + 签名
  `integrity.dat` + exe.config + 部署说明.txt，无 pdb/源码/旧数据/映射表，整包拷工控机）＋`归档/`
  （`Mapping.log` 原名↔混淆名对照＋`confuser.log`＋`integrity-pubkey.txt`＋`obfuscar.xml`＋pdb＋
  MD5.txt＋版本.txt 含 header/公钥/git 号与当时工作区 diff；**映射表只留归档，绝不进包**）。
- **三项验收**（挂任何一项都不许发，`tests/ObfuscationAcceptance.cs` 在发布包副本上跑）：
  - A 产物验收：`jit` 对 3 个混淆模块全部方法 `RuntimeHelpers.PrepareMethod` 要求
    `BAD_METHODS=0`（防旧版 HideStrings / ConfuserEx 坏 IL 事故）；`behavior` 验包纪律（无 pdb/Mapping）＋
    Models JSON 契约（DeviceConfig/RecipeConfig/TestSession/UserAccount）＋
    `DeviceConfig` 属性名反射全命中＋`WorkstationGridView` 全名/`SetDarkMode` 保留＋
    **策略导出/导入往返**（按方法签名反射定位被改名类：`ToPolicyDict` 27 键全量→
    `WriteExportFile` 写纯字典 JSON→`ReadImportFile` 逐项读回一致→预置 A/C 值正确→
    导入脏 key 过滤→`ValidateValue` 导出值全过/非法枚举被拦，B7/B8）＋
    **B9 托管 IntegrityGuard 验签**（按签名反射定位 `VerifyCore(bool,out string)` 锁定类型→调
    `VerifyFull`/`VerifyFast` 返回 true 且 error 为 null，≥2 个成功；锁死中文文件名宿主字符/字节
    索引混用致验签失败那类 bug）；
    `guard` 按序号调 native `SelfCheck`：合法 `integrity.dat`=0、篡改受保护文件 1 字节=-6、
    还原=0，并验 `AGING-` 设备码/前缀/展示名/错码中文原因，以及 V2.11.8 放行票据导出 31/32 存在、
    未激活拒绝签发（G12）、伪造/未签发票据拒绝核销（G13）；
  - B 真机冒烟：正常包 22s 存活＋AppLog 首行水印（含版本与"混淆版"）＋零 Crash＋**Logs 全文不得
    出现"托管完整性校验未通过/完整性清单签名校验失败"**；
    **Mock 数据冒烟**（副本把 `UseMockCommunication` 改 true 再启动 22s，验证 Mock 气压表/
    IO/送风机/功率计初始化链路无崩溃，同样查完整性失败日志）；
  - C 定稿复核：`make-integrity.ps1 -Verify -Header <header> -PubKeyB64 <公钥> -Version <ReleaseLabel>`
    （受保护文件一个字节都不能变）＋发布包纪律（无 pdb/Mapping/私钥/`*.key`/运行时 json）。
- **混淆配置** `AgingTestSystem\obfuscar.xml`（保留 4 个占位符 `%IN_PATH%`/`%OUT_PATH%`/
  `%LOG_FILE%`/`%FRAMEWORK_PATH%`，不写死路径）：
  - `SkipNamespace AgingTestSystem.Models` / `Kaleidoscope.Models`（JSON 属性名 + DeviceConfig
    字符串反射）；非 Models 的 JSON DTO 用 `SkipType ... skipFields/skipProperties="true"`：
    `PolicyGraph+LayoutFile`（PolicyLayout.json）、`UserManager+RememberedLogin`、
    `MesReporter+MesItem`（MES 离线队列）、`StationCacheEntry`（StationSettings.json）；
  - 字符串反射点：`WorkstationGridView`（`SkipType` 保留全名 + `SkipMethod SetDarkMode`，
    ThemeManager 按 FullName 判断并反射调用）、`CommunicationTestForm`（保留嵌套
    `CircleButton` 全名，ThemeManager 按 `typeName.EndsWith("CircleButton")` 跳过通用换肤）；
  - 新增模型类/JSON DTO/字符串反射点（`GetProperty/GetMethod/GetField` 传字面量）必须同步补
    `obfuscar.xml` 的 Skip 行；新增按 FullName 判断的宿主类型必须 SkipType；
  - **策略导入导出为什么不受混淆影响（已由 behavior B7/B8 锁死）**：导出文件是
    `Dictionary<string,string>` 的缩进 JSON（无类型信息），键名来自 `PolicyKeys` 编译期字符串常量
    （`HideStrings` 只是加密存储、运行时还原同一文本），值由 `DeviceConfig`（Models 已 Skip）反射取值；
    `ProjectPolicyStore`/`PolicyPresets`/`SettingsForm` 虽被全量改名，但调用全在编译期直接引用，
    JSON 读写与 `ValidateValue` 都不依赖任何被改名的类型名/成员名；
  - 第三方 dll（Newtonsoft.Json / NModbus / SunnyUI / OpenXml / System.CodeDom）与
    `KxSecurityNative.dll` 不进 Module（断言通过后原样补拷）。
- **改了发版链要知道**：`obfuscated_release.ps1`、`ObfuscationAcceptance.cs`、`obfuscar.xml`、
  `Directory.Build.props`、`tools/IntegrityKey/` 改动涉及发布契约/全量回归；ps1 必须 UTF-8 with BOM
  （PS5.1 无 BOM 解析中文直接 ParserError，实测）；XML 属性读写走 SelectSingleNode＋SetAttribute
  （`$_.value=` 适配器写法在 `-File` 下抛 XmlNodeSetShouldBeAString，显式 DOM 最稳）。
- **前置依赖**：kaleidoscope 子模块 V2.11.8+（`Tools\obfuscate-host.ps1` / `confuse-host.ps1` /
  `harden-release.ps1` / `make-integrity.ps1` / `build-native.ps1` / `IntegritySigner`）、
  `Directory.Build.props`（`KxIntegrityInjected/KxIntegrityHeader/KxIntegrityPubKeyB64`）+ 
  `tools\IntegrityKey\integrity-pubkey.txt`（入库）+ 私钥 `integrity-signing.key`（本机 DPAPI，
  gitignore）、VS「使用 C++ 的桌面开发」（编 guard native）、dotnet（构建 IntegritySigner）、
  Obfuscar 2.2.50（库脚本自动下载缓存到 `Tools\obfuscar\`，离线机器需预放缓存或传 `-ObfuscarExe`）、
  ConfuserEx 1.6.0（`ThirdParty\kaleidoscope\Tools\ConfuserEx\Confuser.CLI.exe`，库 gitignore，
  离线机器需预放或传 `-ConfuserExe`）。
- **库侧踩坑修复**：`ThirdParty/kaleidoscope/Tools/make-integrity.ps1` 的 `Test-Integrity`
  原先拿字符索引 `$unsignedEnd` 当字节数切片做 SHA256 验签，清单文件名含中文
  （`烧屏测试控制中心.exe` 占 3 字节/字）时验签必失败；已改为
  `$utf8.GetBytes($unsignedText)` 重编码后再算哈希（文件本身有效，native 按字节验签正常）。
  **V2.11.8 同病第二处**：`Kaleidoscope/Security/IntegrityGuard.cs` 的 `VerifyCore` 把字符索引
  `unsignedEnd` 当字节长度做 `Buffer.BlockCopy(bytes, 0, unsignedBytes, 0, unsignedEnd)`，中文
  exe 名宿主托管验签恒失败（日志 `[License] 托管完整性校验未通过：完整性清单签名校验失败` →
  LicenseGate 判未激活）；已改为 `Encoding.UTF8.GetBytes(content.Substring(0, unsignedEnd))`，
  库 `CHANGELOG.md` 记"未发布修复"。回归锁：behavior B9（混淆包内按签名反射调 VerifyFull/
  VerifyFast 必须 success）+ 发布脚本冒烟日志语义断言（出现"托管完整性校验未通过"即 FAIL）。
- **发版前混淆包实机走查（Mock，不可省）**：把 `release/<版本>-obf/包` 拷到临时目录、
  把 `exe.config` 的 `UseMockCommunication` 改 `true`，按序点一遍并看 `Logs` 无 `Crash_*.log`：
  ①启动（AppLog 首行水印含版本+"混淆版"+64位；首轮 Mock 采集在线 72/72；**顶栏
  “当前项目/当前操作权限/通讯模块状态”三段一行完整不换行**——125% DPI 下字体被 Sunny DPIScale 缩为 7.2pt，须真窗截图核）；
  ②操作员点参数设置被权限提示拦住 → 用户权限切管理员登录 → 用户账号管理窗（角色/用户名/按钮）→
  关于→设置表（分类/配置键名/中文说明加载，验证 DeviceConfig 反射）；公共参数窗、配方管理窗；
  ③参数设置→工艺策略：节点/连线渲染 → 点节点看右栏编辑器（含高级折叠）→ 改一项保存本节点
  （应弹"已保存并即时生效"并落盘 `Projects/<项目>/Policy.json` + `CustomPolicy.json`）→
  点【导出策略】选预置/自定义存一个 json 文件 → 点【导入策略】选该文件并确认
  （应弹"已导入到【自定义】并即时生效（共 N 项）"，N=27，`Policy.json`/`CustomPolicy.json` 刷新正常）→ 关窗；
  项目切换窗（当前项目/列表/新建/切换/删除/关闭）；历史记录窗（标题"共 N 条"读取 TestLog CSV）+
  报表列设置/导出 xlsx；关于→通讯测试（已连接 + 72 通道灯 + 三页签 + 读状态/遍历/关闭）；
  送风机通讯测试窗（已连接 + 定值启停/读状态）；版本说明弹窗；
  ④关于→软件授权：设备码 `AGING-…` 正确（设备ID + 状态"未激活"）、错码报中文原因；
  ⑤点选工位（勾选联动开真空+上电：Mock IO 绿块+选中✓）→ 启动运行→确认→真空建立→按全局/配方时长到点
  自动完成（TestLog 记"完成"）；再启动后点停止（确认窗→TestLog 记"中止"）；
  第 1 行"全选"→设备 1-8 全勾选 + 上电/真空开（日志"全选：设备 1-8"）→ 再点取消（日志"取消全选"）；
  ⑥批量设置配方窗→分组设置窗（表头/按钮）；工位面板"设置"按钮→工位设置窗口 NO n（状态/SN/配方/
  延时/烧屏/下电保存/关闭）；录入批号→（扫码枪未连提示）→录入批号窗口→ID绑定窗口；取消/关闭；
  ⑦关窗退出正常、无 Crash、`Users.json`/`Recipes.json`/策略 json 读写正常、Logs 无"托管完整性校验未通过"。
- **可复用一键 Mock 界面真机冒烟**：`scripts\mock_ui_smoke.ps1 [-PkgDir <包目录>]`——把发布包
  复制到 `%TEMP%\opencode\mock-ui-test`、改 `UseMockCommunication=true` 启动，Win32 UI 自动化走：
  Mock 首轮 72/72 → 用户权限管理员登录（admin/123456，注意登录窗/确认框按钮文案是"确认"不是
  "确定"、INPUT 要按屏幕 Y 排序否则用户名密码对调）→ 关于→软件授权（激活状态未激活即证明
  native 设备码生成链路成功；只读 UITextBox 的设备码 Win32 读不到，目检靠真机截图）→
  参数设置→工艺策略窗打开 → 勾选第 1 台启动/停止（确认框）→ 第 1 行全选/取消全选 → 关窗退出；
  断言日志关键字 + 无 `Crash_*.log` + 无托管完整性失败。按主窗逻辑尺寸 1536x824（1920x1080@125%）
  校准，其它尺寸按比例缩放告警；非交互桌面（无鼠标事件）不可用；冒烟日志须用共享读
  （`FileShare.ReadWrite`）打开，否则程序持锁 `ReadAllText` 会共享冲突。

## 二、目录结构与职责

```
agingtest-regression/
├── SKILL.md                  ← 本文件（套路与踩坑沉淀，改完必读必更新）
├── scripts/
│   ├── build_and_test.ps1    ← 一键流水线（构建→冒烟→回归），退出码 1/2/3 区分阶段
│   ├── smoke_test.ps1        ← 冒烟：启动真 exe → 轮询存活 → Stop-Process
│   ├── run_unit_tests.ps1    ← 拷贝产物到 %TEMP% 隔离 run 目录 → csc 编译 harness → 运行
│   ├── obfuscated_release.ps1 ← 一键混淆加固发版（构建→库混淆→加固→三项验收→还原标记），见一点六
│   └── mock_ui_smoke.ps1      ← 混淆加固包 Mock 数据真机界面冒烟（Win32 UI 自动化走关键界面，见一点六）
└── tests/
    ├── TestRunner.cs         ← 主用例源码（加用例先看这里；DeviceManager 端到端用例在 DeviceManagerIntegrationTests.cs，两个文件都会被回归编译）
    └── ObfuscationAcceptance.cs ← 发布包验收跑器（jit/guard/behavior 三模式，见一点六）
```

## 三、测试覆盖范围（48 个模块，2692 断言）

| 模块 | 覆盖点 |
| --- | --- |
| PasswordHasher | PBKDF2 格式自描述、盐随机性、正反例、损坏串静默失败、中文/超长密码 |
| UserManager | 默认账号、登录边界（空值/Trim/大小写/角色错配）、AddAccount 唯一性与保底、RemoveAccount 保护、改密链路、HasPermission 权限矩阵、记住登录往返、Users.json 损坏回退重建、缺角色自动补齐、手改双管理员防呆；V1.64 起 dev 最高权限 J 组 34 条（种子+隐藏登录+注册保护不可用+删改矩阵+老文件自愈+手改保留 dev+第一业务管理员）；登录窗初始焦点 6 条（三角色账号非空＋光标进密码框，反射调 Load 不 Show）；V1.97 用户文件绝对路径化 3 条（隔离缝落盘+CWD干净+默认账号可用，EnterCleanDir 自动跟随缝） |
| SettingsForm.Normalize | StopBits(1/15/2) 与 Parity(None/Odd/Even/Mark/Space) 归一映射（反射调私有静态方法），含中文/缩写/非法值兜底 |
| IoOutputChannelRemap | 多组解析、中英文分号/箭头、0X 大小写、脏项跳过汇总 error、源=目标、通道 0x00~0x0F（V1.62 起 0x10+ 直接拒绝）、缺前缀；V1.81 可视化连线 26 条（Validator 新建拦截：源唯一/目标独占/自环/越界、老配置多源同目标照常加载、删查序列化往返；Catalog 缺省池源160/备用16/全空闲160、首点/载台落址/分组、非法配置空池不抛）；V1.81.1 失焦守卫 2 条（表格弹窗失焦自关保留/连线中豁免）；V1.81.2 结构 5 条（窗体屏中/双缓冲关闭/Ellipsize 装得下截断零宽）；V1.81.3 预计算 3 条（徽标有无/176行装框/超长名截断，间隙点击 harness 探针）；V1.81.4 包围盒裁剪 4 条（两端可见/中段穿屏画、全屏外/水平无交不画，长连线反向验证精准 FAIL）；V1.82 缩放 10 条（步进×1.2/上下钳/锚定跟随·零点·不负，Dock 遮挡与交互走真窗 harness 截图+断言） |
| DeviceConfig.ParseFanIpCandidates | 中英文分隔符、非法过滤、去重保序、IPv6、空输入族 |
| RecipeStorage | Load/Save 往返全字段、损坏 json 返 null、空数组、"null"字面量、SaveWithDuplicateCheck 新增分支、删中间配方后 Max+1 不撞号(V1.62)、DisplayMode 往返(V1.66) |
| TestEventLogger | CsvEscape 转义（逗号/引号翻倍/换行/回车 V1.62）、表头（V1.76 共 11 列：时间/批号/SN/配方/设备/事件/结果/详情/压力/温度/电流）、落盘字段格式、null 字段 11 列、温度一位小数、电流有数两位小数/NaN 记空不写字样、结构化列序（SN001/R-A/PASS）、整机行身份结果记空、20×5 并发零丢失、删目录自重建 |
| AppLogFileWriter | UTF-8 追加、空串忽略、8 线程×5 行并发一条不少（lock 生效） |
| PanelLayoutConfig | 默认布局基准坐标（V1.91 紧凑 204×128、V1.95 加高 204×140、V1.96 目检微调 204×144：按钮153,101,42,36/第一行四件套同行/上电74,4,45,20/真空123,4,54,20/标签列65/SN宽121/压力宽121右缘同界/延时74宽右缘距按钮5px/时间字9.5pt/设置字11pt；V1.92：下电74,4,49宽左缘对齐SN＋右缘贴真空4px/真空127,4,54/选中框185,6,14；V1.94：选中框181,4,18/真空123,4,54/下电74,4,45宽；V1.95：压力28隙6/电流48隙4/SN52隙4/配方77/延时98/烧屏116/交接缝9/行选按钮高139；V1.96：压力30/电流50/SN54/配方79,高18/延时102/烧屏120/交接缝仍9/行选按钮高143/内容1720×1368）、ResolveAnchors 幂等零漂移、高度+10 下链跟随+上链锁定+交接缝吸收（V1.77：SN/压力定高位现54/30）、宽度+10 右锚定组随动（下电左缘跟SN宽45）、颜色解析钳位/回退、双实例解析零差异＋无文件口存在性锁（V1.91 删 PanelLayout.json 存取）、电流行几何（V1.77：缺省关/有效高160行高168/电流行74,50,121,16/SN70配方95按钮117/压力30不动/标签50/SN标签70/开关往返零漂移）、工作状态块删除（V1.88.16：真空块上第一行4当基准/下电跟随/删除三处无残留锁）、标签居中绘制（V1.97：CenterRectOn+ComputeLabelRect 六行按行高以同行框中心为基准——压力/SN/配方/延时/烧屏/标题，开电流标签随电流框；行高实测下限+空参不炸）、公共参数负压tooltip（V1.98：与设置表同源双挂——写两边/-3 -7方向/配方回退/换行≤40/停留15秒；血泪：无托管组件窗禁new ToolTip(components)，走无容器+Disposed释放） |
| HomeLayoutConfig | 主页固定布局（V1.92 删 HomeLayout.json＋编辑器＋菜单入口＋设置表行：顶栏/状态栏30常量/右侧单参比例/类型与入口删除锁/设置窗单参构造；分隔条 IsSplitterFixed 锁死） |
| ModelRoundtrip | RecipeConfig/UserAccount JSON 往返（含特殊字符）、StationInfo/FanData Clone 深拷贝互不影响 |
| AgingSequencer | ShouldPowerOn(压力×延时双条件)、ShouldComplete(0=不限时长)、IsVacuumBuildFailed(到位即不失败) 边界族、IsPressureOutOfRange 双方向+恰等不越限(V1.62)、负时间语义锁、BuildStartWarningText 0时长/空SN 警告文案(V1.66)、IsFanOverTempShutdown 开关+上限+边界(V1.66)、IsVacuumBuildFailed零宽限=关闭4条(V1.104：启动/久等/负数/到位皆不失败，老立即失败语义作废)、ShouldFanBuzzerAlarm 超温族(上限0/NaN/恰等/开关关/全关压制)、ShouldVacuumBuzzerAlarm 真空独立判定4条(源在/源无/开关关/全关——2.0.9 合并判定 ShouldAlarmBuzzer 已废)、ValidateBuzzerPointsCollision 互撞5条(0未接/一路未接/异点/同点/文案点两路名——2.0.9 两路蜂鸣器分开新增)、ShouldHoldAlarmBuzzer 温度未知保持六边界、ShouldKeepFanRunning 在测或报警未复位保持(2.0.6)＋ComputeRemainingDelaySeconds(agingStarted：延时0且已进老化计时→0，面板显示00:00:00不回退配方设定值) |
| TestSessionStore | 快照往返全字段、损坏 json 静默 null、Clear 幂等、空清单视为无任务、Stations:null 与"null"字面量、Save(null)=false |
| AgingBusinessModel | DeviceStatus.Completed 枚举与 BarometerData 往返、LastTestResult 默认值/Clone、AgingPhase 三值、StationInfo.RecipeNegativePressure |
| ThemeManager | Parse 大小写/空格兼容与乱写兜底浅色、双向映射表往返精确（容器底/文字/单元格/输入底，V1.62 补齐剩余分支）、语义色保留（红/绿不动）、SetMode 内存切换、Panel+Label+TextBox+Button+DataGridView 整树着色冒烟（STA harness 直接 new 控件不断言弹窗；注意 Label/Button 的 Fore/Back 地 getter 在 Empty 时返回父容器值，断言要写"跟父一致"而非具体值，见 TestRunner 注释）、Sunny 分支(V1.71：UIButton 不动/FillColor 保留、UITextBox/UIComboBox 输入映射、ApplyButtonColors 原生/Sunny 双写、GetEffectiveButtonColors 读 FillColor) |
| **DeviceManagerIntegration** | **端到端状态机**（Fake 气压表+Fake IO 经注入构造驱动真实 DeviceManager，30ms 采集秒级跑完生命周期）：正常全流程(启动只开阀→到位+延时上电→配方时长完成→Completed·PASS→阀电全关)、真空建立失败(超时报警+全程不带电+FAIL)、通讯失联(设备异常≠FAIL)、手动中止(回空闲不计结果)、断电恢复(快照落盘→重启询问→整台重测/放弃关阀)、扫码重绑清完成态、配方阈值优先于全局｜**V2.1.3**：IO 写失败语义（生产语义注入 SetFailOnWrite / SetFailOnWriteFor 单路失败）＋ 启动即上电写失败回滚（不进老化计时）＋ 勾选写失败不记已上电标记 ＋ 工位设置落盘与启动回灌（S30）＋勾选联动已上电的台进快照（TestSession.PrePowered：勾选即落盘/取消即移除/重启恢复重新开阀上电+标记恢复/放弃关阀断电，S31） |
| IoMapBuilder(V1.62) | 八进制编址(X000/X007/X010/Y110/Y217)、预留点、非法四抛、编号公式、兼容重载；V1.80 预留页同源锁（80/160 配置预留 DI=8 路 X110 起/DO=16 路 Y220 起、无预留两区为空）+ SpareGrid 保位掩码/RMW 合并纯函数 |
| MockDevices(V1.62) | 三 Mock 未连接约定/越界/副本隔离、气压两档区间千次采样、风机启停守卫与漂移界；V1.97 口径收敛 8 条（风机Connect(null)拒+注入优先于开关+启停读写正常、IO取反存物理读业务+批量+输入反值、电表释放走Disconnect） |
| StationCache(V1.62) | 往返全字段、覆盖语义、副本双向隔离、脏文件三态、非法编号过滤（反射重置静态缓存+隔离目录）；V1.97 脏读指纹 2 条（基线可读+手改文件即生效） |
| ModelDefaults(V1.62) | DeviceConfig 全构造默认值、风机枚举寄存器值、FanData/BarometerData Clone 全字段与数组深拷贝、LoginResult 工厂、角色值、快照与配方构造默认 |
| SettingsValidate(V1.62) | ValidateValue 全类型矩阵、TryParseUShort、范围表抽查+默认值落界、布尔键一致（V1.74：16 项含 UsePowerMeter）、连接键契约、CreateValueCell 全分发、分类/说明键对齐（构造真窗体不断言弹窗）、PersistChanges 统一路（V1.71：矛盾/MES 拦截、策略落盘+热回写、机器键落盘、空改动、null 不抛，运行目录隔离+备份还原）、三非模态弹窗关闭即释放（V1.72.13：走生产挂接反射调 ShowXxxPopup→OpenForms 找窗→Close→IsDisposed）、报表列/显示字典校验分支（V1.74）；V1.97 校验收紧 8 条（映射表空/ canonical 过+脏文本拦、停止位三档过+7拦、温度0~200过+越界拦）；V1.104真空超时(0关闭+档位过/负数拦/非整数与超限拦、不在数字键表、可输入下拉分发4条、策略分流保存3条)；2.0.9真空蜂鸣两key(点位0/225过/-1/65536拦、方式三档枚举+小写过+脏值拦、空余点下拉16项/两路互剔15项/撞点兜底回显16项/null兜底、两路点位退出数字键表) |
| ScannerParse(V1.62) | JoinPorts、ParseParity/ParseStopBits、与设置窗 NormalizeStopBits 跨文件 15 口径；V1.100 非阻塞+不刷屏 2 条（Start毫秒级返回+坏端口多Tick失败只一行） |
| ModbusConvert(V1.62) | 气压/阈值换算纯函数、IsPortLevelFailure 中英文关键字、未连接约定、串口参数解析 |
| FanParse(V1.62) | 寄存器解析(2.0.1 改为**温度/湿度两份斜率**：温度两路用 `FanTempScale`、湿度两路用 `FanHumidityScale`，缺省 0.1=0.1精度定点(屏显 22.2 ↔ 寄存器 222)，0.01=0.01精度定点(屏显 22.20 ↔ 2220)；旧"四路共用一个除数"与旧 `FanScaleDivisor` 口径均已废)、**温度湿度各用各的除数**（100/10 混用断言）、除数 10/100/1 三档各一条+同寄存器换除数结果随之变、除数 0/负数兜底回缺省（不是无穷大/不翻符号）、缺省常量=10、缺省重载与显式除数等价、不足 6 个、非法枚举透传、未连接约定、Connect(null)；2.0.1 配置项同步锁 25 条（缺省斜率 0.1×2、斜率↔除数换算 6 条、档位合法性 IsValidFanScale 5 条、归一 3 条、ParseFanScale 脏值 0/负数/非档位/非数字/超范围/空/null 回缺省+空格容忍、ValidateValue 温度/湿度各 8 条过与不过、说明字典含两项、分类含两键、配置文件含两个 key）；2.0.1 定点校准 45 条（校准纯函数 17 条：显示222.0+屏显22.20→除数100 / 显示22.2+屏显22.20→除数10 / 幂等不越乘 / 差0.3仍落10的幂(5%容差) / 屏显填错判失败 / 屏显0失败 / 屏显负数失败 / 读数NaN失败 / 读数0失败 / 当前除数非法按缺省算 / 结果越界失败 + 归一 99.5→100 / 9.95→10 / 0.995→1 / 110超容差失败 / 负数失败 / 0失败；**斜率口径** 3 条：读222.0+屏显22.20→新斜率0.01 / 读22.2+屏显22.20→仍0.1 / 屏显填错判失败；**分项映射** 4 条：key映射(温度→FanTempScale/湿度→FanHumidityScale) / 显示名与单位 / 取斜率各取各的 / 取读数各取各的；校准窗 17 条：AutoScale=None / 客户区=440×254 / 内容不溢出 / 内容避标题禁区(Y≥47) / 关键控件齐全 / 标题在输入框左侧 / **单行分项(旧温度湿度两行控件已清除)** / 温度窗标题 / 湿度窗标题；**视觉口径 5 条**：提示是一行短句(≤16字无换行) / 结果行不占大片(高≤30) / 对照卡同框(输入框与当前值同卡片) / 卡片内控件不溢出不重叠 / 窗体控件不重叠；**未连接不开窗 3 条**：窗内不写未连接提示(结果行为空) / 在线判定为纯函数(无设备管理器=未连接) / 统一入口 TryShow 存在(两处入口同源)；无参构造不抛；长按入口 9 条：鼠标按下/松开/移出/Tick/开窗方法存在 + 计时器字段是Timer + 阈值常量=600 + 长按判定纯函数(599ms不触发/600ms触发/1500ms触发/刚按下不触发/负跨度钳零) + **4 个长按控件齐全(两值+两标题文字)**；旧"斜率窗/校准按钮"名不得残留） |
| StationTime(V1.62) | 时分秒组合、25 小时不截断(V1.62 修复锁)、超 99 钳制、文本格式、Clamp |
| HistoryCsv(V1.62) | CSV 解析边角、与 TestEventLogger 互逆 11 列（V1.76：SN/配方/结果结构化+报表格映射锁）、报表列设置按钮权限门与布局锁（V1.75：默认无权限/按钮五字/无重叠/不出右界/宽容五字/管理员有权限）；V1.97 多行拼合 7 条（IsQuoteUnbalanced平衡/未闭合/转义+详情换行拼合11列内容还原编号事件对） |
| UiPureHelpers(V1.62) | 批号去空格、配方查找(ignoreCase)+25h 不截断、工位温度读取(V1.63 数字框恒合法+回填钳制)、IP 合法、数字格钳制、网格命中/边界/四色、位值→通道、风机中文(V1.63 对齐主窗)、CH340 谓词/串口参数钳制(V1.63)、右侧宽度比例 ComputeRightPanelWidth(V1.65 比例＋V1.92 固定＋V1.93 收窄＋V1.94 到底：0.16 常量/护栏200~240/兜底 7 条，单参无文件；按钮=右侧-38/162不断字底线）、配方窗负压/显示模式框回填(V1.66)、反射 as-cast 跟随控件换型（V1.71：TextBox→UITextBox 两处）、两窗tooltip+破空显隐纯函数（V1.73）、配方管理窗6项tooltip全覆盖+换行锁（V1.86.5）、参数入口无权限提示3条（V1.88：有权限放行/无权限含权限不够/指明去用户权限）、时间名统一（V1.88.12：两窗tooltip锁"对应工位面板延时时间/烧屏时间"+配方窗标签"延时时间：/烧屏时间："）、真空块三色（V1.88.12：ApplyData反射阀关灰/阀开到位绿/阀开未到位红+红绿异色+下电逻辑不变）、选中框常显签名锁（V1.88.12：DrawPanel去anySelected+旧调度已删+IsAnySelected门控保留）、单击点选（V1.88.14：长按整套删除IsAnySelected/ClearAllSelection/_longPressTimer/Tick+ToggleSelect无门槛翻转反射+按宽自适应ComputeFitZoom宽口径/zoom并进Scaled/字体下限6pt/AutoFit默认开）、延时0填0阀电同开tooltip锁（V1.88.14：三窗"同时开"）、双向精确铺满（V1.88.17：ComputeFitZoomBoth独立/非法回1,1/MinMax0.15/4/ScaledX/ScaledY/矩形双向/挂载双轴+铺满±1px/选中框正方形+命中同源/保Panel1宽640七条）、小屏字号（V1.88.21：MinFontSize6→4/1280真实zoom跟随缩小+标签时间装槽两条）、双模式大字（V1.88.22：ComputeFitZoom单轴捞回/默认FitWidth/双模式挂载+字号等比9条）、删滚动单路（V1.88.24：枚举/FitMode/单轴/MinMax/拖拽Tick/校正删除锁+挂载精确铺满/窄边4pt/面板加粗+顶栏分区字段/SetFontSizePt三锁）、顶栏列宽高度（V1.88.26：默认30/范围28/回退老文件30/量程28/钳-5→28/纯函数常规封顶非法三锁；V1.88.27：权限区Panel类型锁，与项目区同构Dock居中；V1.88.28：行全选竖排九锁——倍率缺省2/9→18加粗/单字格/间隙/整块居中/块底/零字/下限/重建18pt/度量缓存；V1.88.29：标题12/设置12缺省/三绿深绿值/设置字体四锁/标题槽位/重建12pt；V1.89：全选列缺省48/内容宽1720/挂载zoomX期望同步/去标题收益锁（976×845→zoomY=845/1638/正文≈4.64pt)/窗口三按钮穿透判定与明暗配色/版本弹窗跟水印常量；V1.90：工作站紧凑（内容1224/挂载zoomY=600/1224/正文≈4.65pt/去标题收益窄边横向≈5.67pt/第一行同行无交叠/短标签两字装槽/时间串装72框/标题11pt装61槽/行选重建20pt/按钮框50×36）；V1.91：长标签恢复（四字装65槽/值列X74宽121/延时右缘距按钮3px/按钮46×36设置完整显示/删PanelLayout.json存取改纯代码缺省）；V1.92：下电左缘对齐SN＋右缘贴真空4px/标题68槽/上电装49块/真空装54块/时间值9pt（00:00:00与88:88:88装66区/9pt加粗/下限4pt/重建9pt）；V1.94：选中框18对勾保留（Y4与真空同顶/真空X123/上电45各留4px/同行选中Y4/扁拉伸196,201）；V1.95：面板加高（内容1720×1332/挂载zoomY=600/1332/去标题845/1332/800×600窄边翻纵向正文≈4.50pt/行缝[142,148)测144/底边141/行选按钮高139/状态栏不动）；V1.96：目检微调（按钮42×36设置11pt完整显示/时间9.5pt装74框68区/上电45×20真空54×20/配方121×18/延时右缘距按钮5px/内容1720×1368/挂载600/1368去标题845/1368/窄边≈4.39pt/行缝[146,152)测149底边143行选高143/高度+10按144基准：按钮111配方89缝19延时112/130）；V1.101 通讯窗三页统一 13 条（未连接/关后写返回false+负压灯回滚双向+预留DO回滚+DO/DI存在+DI快照点亮+提示入口存在与关后静默+自动同步入口与后台收尾） |
| **DeviceManagerExtended(V1.62)** | 状态口/在线数/启动错误、批量 SN、配方名负压联动、副本隔离、非法电池、连接与间隔热生效、批量阈值+定时器恢复、反方向报警端到端、全局时长回退、定格隔离、清理回全局、不限时、2s 延时门、空闲容错、自愈计数、报警驻留、边沿单次(CSV 计数，V1.76 列序4/5)、快照全字段+双台+批号、急停、停止再启动、风机生命周期(MockFan，V1.88.14 追加 E26b：两台到时完成→风机停，省电回归锁；2.0.6 追加 E26c：真空建立超时只退 1 号+2 号继续+真空报警事件+报警未复位风机保持+复位后仍保持+末台停止才停；E26d：空闲台通讯失联不置报警边沿锁/不启风机/不报真空事件，恢复后仍不运行)、超长数组与错 id 防火墙、脏快照恢复、显示模式下发/保持/清空+叠加采集可见+GetTestingDeviceIds(V1.66) |
| PolicyV167(V1.67) | BuildStartBlockText 阻断文案、MapAlarmResult 责任映射、ComputeResumeDuration 剩余/跑超/回拨、ValidatePolicyCombination 矛盾锁、ParseValue 大小写/非法、PolicyKeys↔DeviceConfig↔下拉选项三处同步锁、DeviceConfig 缺省=现状锁（含身份口径RecordTime）、身份口径解析+ResolveEventIdentity五态（现值/定格/无快照回退/半快照/null转空，V1.76）、快照新字段缺省锁、ValidateValue 策略分支+点位、NormalizePolicyValue 脏值兜底、WrapTooltip 40字换行、ProjectProfile 非法名/重复/切换拒绝/路径分流、Policy.json 存取往返、热更往返12条(V1.72.10：切A/切B/切回指针路径缓存跟人走+finally恢复)、Default自愈3条(正主在删+补拷+重名不覆盖/正主不在整体改名)、DeviceConfig.CopyFrom引用不变全量拷脱钩、ClearProjectScopedState清指派+Pause/Resume不擅自启动、DeleteProfile删不存在空名被拒切入当前禁删切回删除列表干净指针不变(V1.72.11)、ApplyLoadedRecipes空null清空替换引用不变(V1.72.12)、ValidatePolicyCombination无阀分支+布尔键15项(V1.73)；V1.84 补齐：Delete/Switch 路径穿越拒绝+野目录不算项目（空backup过滤）、IsValidProfileName名单、原子写（临时文件无残留+内容完整）、密码迭代 DoS 防护（巨量超界判失败）；V1.84.1：策略缓存手改即生效（三元指纹）+破空阀碰撞纯函数5判（阀区/电区拦/预留/输入区放行/0不拦）+原子二次覆盖走Replace；V1.104真空超时跟项目(PolicyKeys名单锁+数字无下拉豁免+缺省15000不动) |
| **DeviceManagerPolicy(V1.67)** | 治具责任端到端(装夹异常+CSV)、待判定完成+下料录入(收/跳过/null)+CSV明细、失压保持(不停机+边沿单条不刷屏)、续跑(快照阶段/上电时刻+剩余60s+重抽真空)、泄压(破空阀开+CSV+复位关阀不残留) |
| MesV168(V1.68) | 触发器解析(空全开/中英文分隔/未知进错/去重/命中)、字段映射(合法/未知本站/坏组/坏MES名/重复覆盖/大小写)、静态字段(坏组/空值)、组包(直通/改名/静态合并覆盖)、ParseValue字符串直通、PolicyKeys含MES三key、MES缺省锁(零行为)、ValidateValue鉴权/触发/映射/静态/布尔/整数分支、NormalizeMesAuthType兜底None、上报器Fake传输(发出/映射/静态/地址/开关零发送/触发器零发送/Mock只写CSV/全灭落盘/恢复补发清盘)、DPAPI往返/前缀/明文不兼容回null/篡改回null、自定义头解析与鉴权优先、分地址解析与命中回退 |
| **DeviceManagerMes(V1.68)** | Fake抓包端到端：启动/完成(PASS+映射+静态+SN)/下料判定(不良代码)/报警(FAIL)四触发器各一条+发往配置地址 |
| RuleExprV169(V1.69) | 四则优先级/括号/负号/取模/字面量、比较逻辑与或非、变量大小写、短路跳过除零、除零模零未知变量错、语法错位置、NaN恒false、规则表行格式/行号/上限20、执行器持续计时(假时钟/中断复位/同配置不清/换配置清/非在测复位/立即/求值错)、完成表达式(空禁用/到点/求值错)、缺省锁、ValidateValue规则分支；V1.84 补齐：表达式含`||`分隔识别/多`||`/严格变量保存即拦/非严格运行时容错/深嵌套300层被拦+浅嵌套过（防栈溢出）；V1.84.1：深度只计真递归（括号+一元符分支，ParseOr本体不计）+100连写!被拦+浅取反过；V1.97 节点预算 2 条（500节点平坦链被拦+50节点短链过，防求值左斜树栈溢出） |
| **DeviceManagerRules(V1.69)** | 自定义报警端到端(首轮触发FAIL+CSV规则名)、完成表达式提前完成(CSV原因)、跳过抽真空(直接上电+常压不误报+快照Aging+CSV)、各阶段台数R4(抽真空1/老化1/空闲2) |
| **DeviceManagerIdentity(V1.76)** | 身份口径端到端：现值模式启动→完成11列E2E（启动行SN/配方有值+结果空+详情无SN字串/完成行结果PASS）、定格模式中途重绑不断测+报警归属启动SN+结果FAIL、现值模式报警归属重绑后SN（读真实落盘CSV，与HistoryCsv互逆成写读闭环） |
| **DeviceManagerSweep(V1.84 复查补齐)** | Fake写失败注入+短数组+反射锁编排核心修复：上电失败回滚（尝试过+仍在测+没带电+记事件+恢复自动补上电）、停止先写后清（抛+状态不清+恢复停干净）、短数组尾部按失联标Fault（关阀断电+记通讯故障+头部不受牵连）+广播仍按总数、SkipVacuum运行中翻开关不改定格、超时/越限/DI原因文案（反射三判+真跑超时行记原因）、下料连判第二次进skipped、热更6↔4台数组跟上（旧SN绑定清）、急停关破空阀+风机失败记账照做仍抛、坏订阅不影响好订阅、负延时钳零、真空到位标记（V1.88.12：常压false→到位true+Clone携带，面板三色数据源）、延时0阀电同开（V1.88.14：启动双开+进Aging+计时起点+宽限保留与关闭+超时断电+启动带过电对照；Ceiling秒口径防0.5s误判；E4/场景2/S1/R4改非零延时保原场景）、停风机失败补停（V1.88.14 S15：边沿一条+保持运行态）、面板间隙不命中（V1.88.15：行/列缝不命中+底边内仍命中）；V1.97 先写后清收敛 17 条（S16复位保持原态6/S17完成保持4/S18急停保持6/S19亚秒Ceiling完成2：写失败保持在测可重试+记失败事件，变迁归CompleteDeviceInternal，急停失败快照不删）；V1.100 启动治理 10 条（S2b启动排序3：连接先于首批、旧序反向必红；S2c离线清单7：全在线空清单+全/半离线文案+BuildTestManager自带Start成功1）；V1.103 离线加速 16 条（S2d窗口纯函数7：快轮询恒10/慢轮询2D+2/上下限；慢Fake集成9：进度先于整轮+总数/首轮标记+最终在线+耗时窗口一致，Fake加延迟注入与逐台回调）；V1.104真空超时0关闭S15五条(超窗在测+阀电常开+到位关宽限+建成后失压照常断电) |
| ProcessPolicyV170(V1.70 建图，V1.73 随窗改名) | 拓扑锁(8节点8边+端点全已知+节点挂key+key全真属性，MES上报是无连线纯配置节点)、缺省文本锁、策略切换文本变、台数进文本、布局存取往返/钳制/损坏回空、工艺策略窗构造不断言弹窗(V1.71)、检索框 SetCaretToEnd 原生/Sunny 双过(V1.71)、工艺策略窗无参构造不抛+边框7件(V1.72 Designer 拆分)、右栏重建释放走 ControlDisposeHelper 快照(V1.72.16，旧 foreach 跳过实锤)、宽松缺省布局锁(V1.72.18：左右列同X/列距≥130/行距≥40/节点不重叠/power-alarm与done-unload中心对齐/最小210×100，旧版文件回缺省)、MES节点变文案+右列最下行距(V1.73)、报警节点DI开关+无阀藏点位行(V1.73)、抽真空关闭态副标题(V1.104：超时0ms关闭)、**自定义槽统一同步 + 导入落地 15 条**(2.4.1：旧独立存槽方法 SaveCurrentConfigToCustomSlot 已删反向锁 / 统一保存路 PersistChanges 保存策略后槽=全量生效配置 / 系统设置改策略保存同步全量槽且导出【自定义】是新值 / A 整包同步槽含开关+数值 / 只改机器键不动槽 / 套用预置方法可直调不弹框 / 套用预置后全量落自定义槽 —— 套用非自定义预置=全部覆盖替换 / 导入落地反射口径有效 / 导入前预置暂存挂起 / 导入成功且无错 / 导入后清预置暂存(临时表空+base null+不脏+无挂起) / 导入生效=文件值且旧暂存不覆盖 / 导入后下拉回自定义 / 导入后槽=全量生效配置 / 导入脏值被拦且暂存与配置不变)、**方案区大改 12 条**(2.0.1：下拉=看哪套，自定义排第一且默认选中 / 预置选中时右栏编辑器禁用+保存本节点禁用+标题标只读预览 / 切回自定义恢复可改 / 套用按钮随视图启停(预置可点·自定义禁用) / 套用后下拉回自定义 / 说明行两种直白文案(不写对账腔) / 悬停说清"与预置X一致" / 旧口径三件(IsPreviewPending·BuildPreviewClosePrompt·ApplyCustomDirect)已删的反向锁 / 关窗只问未保存的修改 ConfirmCloseAllowed 在位)、**预置可临时改 10 条**(2.0.1 改口径：预置视图编辑器可用/保存按钮可用/状态条说明暂存 / 暂存 ApplyPresetTempEdits 不改生效配置+进临时修改表 / 暂存后 HasPendingPresetEdits 为真 / CollectPendingPresetEdits 收齐暂存项 / 预览叠加临时修改(所见即所得) / 同步问句 BuildPresetSyncPrompt 两路选择明确 / 套用问句 BuildApplySyncPrompt 说清是否一起同步 / 预览构造只有三参口)、**滚轮分流 6 条**(2.0.1：纯函数 ResolveWheelAction——光标在右栏=滚右栏/在画布=缩放/两区外=不处理/两区叠上按右栏 / 画布 BringToFront 在 z 序最前，Fill 最后布局不压右栏)、**右栏丝滑滚动 8 条**(2.0.1：纯函数 ComputeScrollRange 范围不随滚动缩水(子控件跟着上移的坑) / ComputeScrollTarget 方向(delta>0=往上看)、钳零、钳上限、微移几px、余量累积)、**画布右键菜单 6 条**(2.0.1：空白处右键弹 ContextMenuStrip，只有一项"适合图像" / FitToView 后 zoom 回 1、平移归零 / 居中纯函数 ComputeCenterOffset：左上角内容→右下偏、内容带偏移→按视口中心、内容比视口大→负偏移) |
| UiStyleV172_1(V1.72.1) | 弹窗主按钮蓝5窗(DodgerBlue+Custom+白字)、公共参数设计Y锁(lbl65/nud62/btn110)+CenterControls不动Y、公共参数标签输入框无重叠(V1.72.3：锁视觉间距≥8px；MeasureText比AutoSize实占小3px是根因，Designer残留Size 107过期勿用)、历史日期宽150+实测文本宽防叠、深浅下蓝保留 |
| UiFinalizerV172_14(V1.72.14) | 关窗竞态静默丢弃（Comm/Fan _closed+句柄双查+BeginInvoke；无句柄/关后日志不炸；RemapNoticeForm自释反射存在）、判定窗预览（无参构造+_lblCode/_lblDisp具名+处置选项数+空快照文案+两按钮）、关于SunnyUI（反射调internal static：UIForm+只读多行+Y≥35+版本版权文案+确认蓝+Accept）；V1.72.15 追加全仓锁 14 条（公共参数/ID绑定/设置/主窗 _closed/_mainClosing 标记、关后完成/扫码/写寄存器/控制命令/补全释放过滤静默丢弃）、切换窗tooltip+在测禁用轮询（V1.73）；V1.88.13 配方下拉 20 条（Provider 类型/两窗字段已删双锁 + 两窗 DropDownList/选项=库名/默认选中态 + 批量空格库名回填 + 工位窗脏数据追加显示/选回正常值清脏项 + 亲手换选回填参数 + 开态开窗显示模式回填；V1.88.13 复查补救：用例块内 ResetStationCache + 冷僻工位号 991/992，与静态缓存去耦）；V1.102 通讯窗小屏布局 4 条（页签 Dock=Fill＋设计高不超 950/最小高不超 800＋九宫格 604 高一页装下＋按钮在面板内，1280x1024 盖按钮行回归锁） |
| LegacyRecipeGuard(V1.72.2) | V1.59老配方0值语义锁：缺字段读出0/null、下发0=定格0(0≠全局)/null=保持/清空回全局、批量窗新建默认全局、老配方回填显示0待人工复核（只构造不启采集） |
| DesignerStabilityV172_16(V1.72.16) | 快照释放（helper全释放/null安全/旧foreach红证据/驾驶舱真方法反射释放）、两窗AutoScale=None锁（判定/批量，防Font+Zoom混搭回潮；布局窗随编辑器删除） |
| PowerReportV174(V1.74) | 缺省锁（不用电表/报表空/字典空/电流NaN/Clone带电流）、Mock电表（连接/72路0.05~0.60A/断开/释放）、真实桩（连不上/读null口径/deviceCount<=0空数组/重连失败）、编排接线（开关管创建/未Start不连，反射验_powerMeter）、规则 current 变量（解析/求值/NaN恒false）、报表列（预设11列/身份事件列序/自定义保序/未知丢弃/空合法/脏拦截/全错兜底预设）、显示字典（预设8项/重复提醒/空清空过/规范写法/字典外拦报选项/无配置走预设/配置优先/遗留追加/ValidateValue三态）、三窗显示下拉（配方窗预设8项+工位/批量窗单选非空，DropDownList锁）、报表列弹窗（预设11行回写/自定义保序/生产路径弹出释放+弹窗格分发）、显示字典弹窗（预设8行回写/自定义保序/生产路径弹出释放+弹窗格分发）、维度开关（缺省关/真值显示/三窗收缩317/330/323与开态不变+隐藏恒空+布尔键19项）、电流行直显开关冒烟（V1.77：缺省关/置位关回） |
| SoftActivation(2.2.0 Kaleidoscope授权核) | 产品身份常量（0x4154/AgingTestSystem/AGING/注册表根）+库产品表登记（常量/前缀/展示名与 native 查询一致）+Setup注入产品ID与注册表根/幂等不冲覆盖点+付费即恢复纯函数（永久/试用中为真，未激活/过期/指纹不符为假）+设备码（AGING-前缀/28字符三段/同档恒定/与LicenseCodec.BuildDeviceCode关系式）+未激活态（关KX_DEV_LICENSE兜底→NotActivated/不放行/状态文案/短文案/详情非空）+错码空码伪造128位码（中文原因/不落盘/状态不变）+脏ini不放行+ClearActivation回未激活+状态边沿事件（同值不触发/变化触发且回调重入Refresh不递归）+激活窗构造（三框齐全/未置成功位/状态行MaximumSize限宽/长文案换行不压组框/RefreshStatus回填AGING设备码与状态/错码handler显示中文原因不置成功位/空码提示先粘贴）+旧HJVision API反向锁（Encrypt/VerifyActivationCode/FindSlot/ComputeStatus/EnsureIniTemplate等已删，嵌套类型已删）；隔离StateIniPathOverride/RegRootOverride临时路径+KX_DEV_LICENSE=0 |
| PolicyPresetV185(V1.85) | 预置4个试用顺序A/B/C/D、管辖14开关全是PolicyKeys成员+中文名齐、每预置完整14项、标题场景换挡文案非空、值全可解析+枚举值全在下拉选项、套用探测往返、缺省=自定义/改一项即自定义、未知与空参四不抛、取值副本隔离、四预置不泄压（无阀）不跳真空、B/C联停关D开+上限0拦60过+B零门槛过、存盘口径三态、UI预置行4件+下拉5项+无参回显自定义禁用/B配置回显选中B/管理员可用/场景说明（反射读Items/SelectedIndex，禁as原生类型见坑41）、下拉列表拉宽+悬停全文+关窗释放；V1.105 预置D客户常开20条（4个顺序A/B/C/D＋往返探测＋D与A只差失压＋数值超时0成员解析校验副本合流＋ABC数值空＋D零门槛＋D整包分流＋下拉5项＋自定义顺延4＋D回显选中＋无配方延时0集成2条；NumericValues只收PolicyKeys数值）；V1.106 顺序轮转A=常用/B=标准/C=宽松/D=严格23条（A标题场景常用常开＋A回显＋行标题A/B/C/D＋A与C十四项全同＋A超时0成员合流＋BCD数值空＋A零门槛＋A整包分流＋C超时0探测为A＋下拉即预览隔离不脏D预览＋BuildPreviewConfig＋关窗IsPreviewPending四态＋文案两路；带数值项的预置数值算身份）；2.0.1 数值不参与身份3条（套A后改数值项仍探测为A＋A/C各探测1条；旧口径"数值算身份"已废，A/C 分界改回压力报警开关）＋预览看真实5条（自定义预览=null不再叠旧槽＋三参口=null＋RebuildPreviewFromReal清预览＋切A仍套预置＋不动真实）；2.0.0 自定义槽与导入导出37条（标题说明悬停无括号＋槽是跟项目文件＋初始=A快照自由文本跟种子＋二次Ensure不覆盖＋改槽A不动＋脏key过滤＋导出装包口径＋导入往返三路拦停＋导入导出按钮末项文案使能＋只读可导不可入＋三参预览判定＋槽隔离备份恢复）＋动态说明7条（默认文案悬停无括号＋初始空null改后四态pristine＋未改动回显默认改后切差异）＋2.0.0右栏跟随预览10条（选中节点右栏=真实/切A画布右栏同步0左右同源/真实不动/不标脏/预览标识＋状态条明示/切回B恢复清除）；2.0.0 压力报警总开关13条（四参纯函数6：两方向开关/常压/旧口一致＋A关BCD开＋A/C除开关外全同＋C超时0报警开仍C/加报警关才A＋整包分流走A＋设置表布尔19项（含全关）＋报警开关挂节点首项＋端到端报警关3条＋布尔中文显示2条）＋停止复位即时刷屏6条（停止/复位当场广播＋回空闲清结果＋输出OFF，E15b/c现场复位延时压力）＋防挂起收口4条（helper存在性＋置脏照切行为＋显示关闭开启＋存盘仍true-false，5处裸调全迁入）＋2.0.0旧槽回填5条（缺新key按A补报警关＋落盘＋回填后与A一致＋不动已改项＋改过仍自定义）＋生效缺省7条（A管辖回A/自由文本null＋叠加缺key/数值/显式优先/自由文本不管/文件压内存策略优先）＋L2全关19条（纯函数2＋四预置全关＋节点副标题2＋classify越限超时DI空数据对照5＋live失联3规则2越限3）＋定位点名8条（人人有节点＋3处点名＋null＋比对提示3）＋2.0.2 套用差异基准7条（真实口径差异非空＋老口径"预览比恒0"复现证明修复必要＋真实值相同无差异＋临时修改项带"（您的修改）"＋窗体级真实口径≠预览口径＋预置视图下按真实口径差异非空＋探针自检；纯函数 BuildApplyDiffLines 可单测，不必弹框） |
| PolicyNodeComboV1851(V1.85.1) | 节点选项框按预置下拉口径统一：全节点16下拉数=全部Bool/Enum key、下拉不比框窄、逐项独立实测无截断、悬停恒=选中全文、旧口径必截断反向验证（最长需389>270）、切节点旧提示清表、改选同步、关窗两提示皆释放；标题tooltip 5条（V1.88：key全有说明同源/换行每行≤40/缺key回空/UI层报警节点每项标题有换行提示/反射口径）；harness第二证据：最宽项真实点开展示截图无截断 |
| DeployDiagV188_9(V1.88.9 调试部署诊断) | 启动水印纯函数（版本/程序集/构建时间/调试版文案/位数关键字、混淆版mapping提示、MinValue与空输入兜底未知、GetStartupLine/GetBuildTime不抛、调试期IsObfuscatedBuild恒false锁）＋崩溃日志（文件名确定性/自动尾格式、正文水印线程类型消息堆栈关键字、空堆栈占位、null与非Exception对象兜底落盘、真实Write路径在Logs下内容全、连写两次不互盖） |
| MainFormIconV107(V1.107) | 任务栏窗口图标恒等于exe文件图标6条（反射调MainForm.LoadTaskbarIcon静态helper，不构造主窗：helper存在＋产品exe返回非空＋与文件关联图标同尺寸＋不存在路径回null不抛＋空串与缺省同路回退自身＋缺省与显式传自身一致） |

**不在覆盖范围**（明确边界）：真串口/真设备通讯（ModbusRtuBarometerReader /
ScannerService / FanControllerClient / ModbusTcpIoController，靠现场联调）、
UI 弹窗分支（如配方同名覆盖确认框，靠界面手工测试）、像素级渲染（走全局技能 winforms-ui-debug）。

## 三点五、终结器跨线程排查标准流程（V1.72.13 固化，下次不犯）

报错长这样（堆栈终点 `ResetAutoComplete←Dispose←Finalize`，控件 Name 全空，
案发时机看 GC、"报错时正在干什么"全是巧合），按本节走：

1. **先定罪再动手**：harness（Mock 采集+可疑窗+模拟操作）常规路径大概率干净，
   没有用户堆栈不硬修。拿到堆栈看终点帧——`UITextBox.Dispose` 系=孤儿输入控件；
   若释放路径全对仍炸，看是不是"关窗竞态"（后台回调在关闭前后脚碰已销毁句柄，
   "关 A 开 B 必炸"是关 A 尾巴被开 B 的 GC 赶出来）。
2. **跑自动审计**（改 UI 代码后必跑，HIGH>0 拦提交）：
   `powershell -ExecutionPolicy Bypass -File scripts\audit_finalizer_risk.ps1`
   - R1 `Controls.Clear()` 前 15 行无 `ControlDisposeHelper` → HIGH
     （V1.72.16 收紧：`foreach` 直释会跳过，一律快照 helper，白名单已删）；
   - R2 非模态 `.Show(`（排除 ShowDialog）→ 方法体/配对方法无 Dispose → HIGH；
   - R3 `Controls.Remove(` 后 10 行无 Dispose → HIGH；
   - R4 非 Designer 里 new 输入/表格控件 → INFO（逐条人工定罪，随树/释放才安全）；
   - R5 UI 文件同步 `Control.Invoke(` → HIGH（一律 `BeginInvoke`+关窗守卫；
     `?.Invoke` 事件触发与反射 `MethodInfo.Invoke` 不在列）；
   - R6 非 Designer 里 Timer 字段无同文件 `Dispose()` → HIGH
     （`(components)` 随容器跳过；`?.Dispose` 算数）；
   - R7 `_deviceManager`/`_scanner` 的 `On*` 事件 `+=` 无同文件 `-=` → HIGH
     （退订拦不住已排队 Post，handler 入口另需 `_closed` 自拦）；
   - R8 Designer 可序列化锁 → HIGH（R8a `AddRange(裸标识符)` 只许 `new` 数组；
     R8b `= xxx.Range.Min/Max` 改字面值；R8c `ZoomScaleRect`+`Font` 混搭改 `None`；
     注释行不扫）。
3. **修法**：动态重建走 `ControlDisposeHelper.DisposeAllAndClear`
   （V1.72.16：`foreach` 直释枚举中集合被改会跳过，快照后释放才对）；
   非模态弹窗 `FormClosed` 里 `finally { popup.Dispose(); }`（先回写再释放）；
   关窗竞态三件套——`_closed` 首行置位 + `IsDisposed/Disposing/IsHandleCreated`
   三查 + 日志 `BeginInvoke`（禁同步 `Invoke`），排队回调入口自拦，
   关后硬件写停手（在途遍历/启停整拍丢弃）；长事件源退订 + handler 自拦双保险。
4. **白名单登记**：修完在脚本 `$SafeShowKeys/$SafeRemoveFiles`
   登记（方法|文件[|配对方法|reuse:字段]），R2 是行为检查（验方法体真含 Dispose），
   登记了但释放被删照样报警——反向验证（注掉一处重跑必须 HIGH）是脚本改动后的
   必做项（`$SafeClearFiles` V1.72.16 已删，R1 只认 helper 行为，不认名单）。
5. **用例双锁**：动态重建锁"旧控件 IsDisposed"（V1.72.16 起锁 helper 快照释放，
   另附"旧 foreach 复现抛异常/漏释放"红证据）；弹窗锁"走生产挂接
   （反射 ShowXxxPopup→OpenForms 找窗→Close→IsDisposed）"，裸 Show/Close 恒绿假绿。

## 四、怎么加测试用例（铁律：改代码必同步补用例）

1. 打开 `tests/TestRunner.cs`，找到对应模块的 `XxxTests()` 方法；
2. 加一行 `Check("用例名(说清预期)", 条件, "可选失败详情");`
   - 异常也是预期行为时用 `CheckThrows<TEx>("名字", () => ...)`；
   - 新模块就写 `private static void XxxTests()` 并在 `Main()` 的 `allModules`
     字典里加一行（选中逻辑与 SKILL 覆盖表自动跟随，无需改别处）；
   - 过滤参数：`TestRunner.exe [模块A,模块B]` 跑子集（大小写不敏感），
     `list` 打印清单，未知模块名 exit 2（防拼错导致"零模块全绿"误报）。
3. 重跑 `run_unit_tests.ps1` 必须全绿；若新用例暴露了产品 bug → 先修产品代码再回来；
4. 若踩了新坑，把结论追加到本文件第六节。

## 五、harness 工作原理（理解了才能扩展）

- **隔离运行**：脚本把 bin\Debug 全部产物拷到 `%TEMP%\opencode\agingtest-run` 并清掉
  Users.json 等运行时文件再编译运行。因为 UserManager/RecipeStorage 用相对路径读写 json、
  日志类写到 `AppDomain.CurrentDomain.BaseDirectory\Logs`——在 run 目录里跑，
  测试产生的数据全部落在临时目录，绝不污染仓库和真实 bin。
- **编译命令要点**：csc 引用 `$runDir\烧屏测试控制中心.exe` + Newtonsoft.Json.dll 等；
  **必须 `/codepage:65001`**（源文件含中文且无 BOM，csc 默认按 GBK 读会乱码）。
  V1.62 起加 `/r:SunnyUI.dll`（UiPureHelpers 等用例直接 new SunnyUI 派生窗体，
  编译期须解析 UIForm 基类；dll 随 bin\Debug 产物一起拷到 run 目录）。
- **私有方法测试**：NormalizeStopBits/NormalizeParity/CsvEscape 都是 private static，
  反射 `GetMethod(..., NonPublic | Static)` 后 Invoke。
- 断言框架就三个方法：Check（计数+打印）/ CheckThrows（异常断言）/ Module（模块包裹，
  单模块抛异常不会中断整个套件）。Main 返回失败数作退出码。

## 六、踩坑清单（每次新坑必沉淀到这里）

1. **csc 无 BOM 中文源文件必须 `/codepage:65001`**：否则按系统 GBK 解析，中文字符串
   乱码甚至编译错。（csproj 由 MSBuild 处理不受影响，仅裸 csc 有此坑。）
2. **.NET Framework 没有 `Convert.TryFromBase64String`**（那是 .NET Core 2.1+ API），
   用 try-catch 包 `Convert.FromBase64String` 等价实现。
3. **读 AppLog 文件必须共享读**：AppLogFileWriter 的 StreamWriter 常驻不关（设计如此：
   句柄复用+每次 Flush），句柄 share=Read；`File.ReadAllLines` 以 FileShare.Read 打开
   （不含 Write 共享）会被 Windows 拒绝抛 IOException。要用
   `new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)`。
   外部工具（记事本等）都用 ReadWrite 共享打开，现场无碍。
4. **UserManager/RecipeStorage 用相对路径** → 测试必须先 `Environment.CurrentDirectory`
   切进一次性临时目录（EnterCleanDir），用例组之间互不依赖默认密码/账号时各自开新目录。
5. **Login 成功会顶掉实例身份**：同一 UserManager 实例先用 admin 登录、再用 operator
   登录成功后 CurrentUser 就变成 operator 了，后续管理员操作全部"权限不足"。
   验证性登录一律开独立实例。
6. **实例间内存快照不同步**：A 实例改数据并落盘后，B 实例（之前 new 的）内存里还是旧
   数据；要验证"重启后生效"必须 `new UserManager()` 一个全新实例，不能复用旧的。
7. **右对齐锚定公式是 X = 目标右缘 − 自身宽**，不是目标 X − 自身宽。推期望值先算目标
   右缘（如设置按钮 X=163、W=60 → 右缘 223 → SN.X = 223−148 = 75）。双端锚定元素两端
   都随动时宽度保持不变、间距恒定——这是锚定机制的设计意图，不是 bug。
8. **CSV 可选字段全空时行尾必然 `,,`**：TestEventLogger 每个字段后面都跟逗号，
   pressure/temperature 缺省时两个空列连着，别把 EndsWith(",") 和 !EndsWith(",,")
   组合当成"留空"判据。
9. **PowerShell 5.1 对无 BOM 的 ps1 按 ANSI 解析**，中文字符串/注释会乱码甚至语法错：
    最阴的是中文标点（如 `、` U+3001）的 UTF-8 尾字节在 GBK 下是悬空前导字节，
    会吞掉后面的英文引号，引发连锁解析错。**根治：本 skill 的 ps1 一律带 UTF-8 BOM**
    （V1.72.4 起三个脚本已加；edit 工具改 BOM 文件会保留 BOM，改完用字节头复查）。
    输出中文仍由被调用的 C# 程序打印（脚本里设 `[Console]::OutputEncoding = UTF8`）。
10. **管道捕获中文显示残缺不影响判定**：通过 bash/管道转发时控制台编码仍可能花屏，
    但 PASS/FAIL/ALL PASS/退出码始终可靠，以它们为准。
11. **集成测试必须给 Fake 气压表设初始读数**：DeviceManager 有"连续 N 次读失败→失联报警"
    防呆（30ms 采集间隔下 ~90ms 即触发），Fake 台返回 null 会抢先报警关阀，
    盖过要测的场景。BuildTestManager 里先给全部台 SetPressure(0)（常压）。
12. **状态机"完成/报警轮"的广播数据会被旧分支覆盖**（V1.59 实测抓出的产品 bug 类别）：
    CollectData 里 data.Status 在状态分支时赋值，而完成/报警动作发生在其后的
    ProcessTestingProgress/HandleAlarm——本轮末尾批量写缓存会用旧值冲掉刚写入的
    Completed/Fault 标记，面板"闪一帧即逝"。修法是动作执行后同步修正本轮 data。
    **教训：同一轮内"先定状态、后改状态"的流水线，动作后必须回写广播对象。**
13. **布尔传参语义反转只有集成测试能抓到**：IsVacuumBuildFailed(是否到位) 被传入
     PressureOutOfRange(是否越限)——两者互为反义，单测用正确语义的字面量全绿，
     端到端一跑"真空建立超时永不报警"。**教训：谓词函数做参数传递时在调用点写
     `!pressureAlarm` 并加注释说明取反原因；新状态机必须有端到端用例兜底。**
     V1.62 已把两处私有判定收拢为 `AgingSequencer.IsPressureOutOfRange` 唯一口径，
     此类"改一处漏一处"从机制上消灭。
14. **测试场景顺序不能让"Dispose 了的对象"继续被后续场景使用**：断电恢复场景会
     Dispose 主 DeviceManager，必须放在所有依赖它的场景之后，否则后面"启动不上电"
     这类灵异失败其实是采集定时器已被停掉。
15. **Fake 与真实现的口径差要在用例注释里写明**：FakeIoController 输出数组按全局
     编号 sizing（81~240 共 240），而真实现返回 TotalOutputs（160）——GetAllOutputs
     长度断言按 Fake 口径写，别跟真实现搞混。以后 Fake 与真实现行为分叉时，
     优先修 Fake 对齐真实现（如 MockFan 未连接启停），修不了的在用例里注明。
16. **在线数 10s 窗口只测 happy-path**：GetOnlineCount 的过期分支要等 10s，
     整窗等待太慢不做；用"启动前在线 0 / 启动后在线全满"覆盖计数两边，
     过期语义靠 _lastGoodTimes 写入逻辑（每次成功读数刷新，CollectData 内一行）
     的代码审查保证。
17. **新用例引用新程序集要同步改编译脚本**：UiPureHelpers 直接 new SunnyUI 派生窗体
    后，harness 编译报 CS0012（UIForm 基类未引用）——在 run_unit_tests.ps1 的
    csc 参数里加 `/r:$runDir\SunnyUI.dll` 解决（dll 随产物拷贝，不用装 SDK）。
    以后用例用到 NModbus 等类型同理。
18. **运行时文件改道后老用例的字面路径全失效**（V1.67：Recipes/StationSettings/
    HomeLayout 改走 `ProjectProfile.ResolveDataPath` 进 `Projects/<项目>/`）：
     symptom 是"保存后文件存在/损坏回退"类用例批量红。修法是把用例里的字面量
    同步改成 ResolveDataPath 调用（BaseDirectory 即 run 隔离目录，隔离性不变）。
    **教训：改存储路径必须 rg 全仓扫字面文件名**（docs/CHANGELOG 历史条目除外）。
19. **快照字段与写入时机要一起加**（V1.67：TestSessionStation 加 Phase/PowerOnTime
    后，P4 用例仍红——SaveSessionSnapshot 只在启动/完成/报警时落盘，上电边沿
    没写，快照 Phase 恒为 Vacuuming）。修法是在上电边沿补一次快照。
    **教训：给快照加字段时，把"哪些状态变迁会写快照"列一遍，变迁与落盘要对齐。**
20. **老式 csproj 新文件必须手工登记**（V1.67：PolicyEnums/ProjectProfile/
    ProjectPolicyStore/UnloadJudgeForm/ProjectSwitchForm 加完编译报 CS0246 找不到类型）。
    修法是在 csproj 的 Compile Include 里补 5 行（纯代码窗体用 SubType Form 即可，
    无需 Designer/resx）。**教训：write 新 .cs 后先查 csproj 有没有通配，
    没有就地登记再编译。**
21. **静态传输缝的测试必须 finally 复位**（V1.68：MesReporter.Transport 是进程级静态，
    Fake 赋值后若不断言 finally 置 null，后续模块/下次运行会继续走 Fake 抓包，
    表现为"生产代码不发包"的灵异失败）。**教训：进程级测试缝一律 try/finally 复位，
    离线缓存文件同理删干净。**
22. **后台线程的用例必须轮询等待**（V1.68：MesReporter 入队后后台线程 5s 内发送，
    直接断言会抢跑）。修法是 WaitFor 轮询（50ms 步进）+ 宽超时；入队→signal 实时唤醒，
    实际几百毫秒即到，宽超时只防 CI 抖动。**教训：凡涉后台线程/定时器的断言一律轮询，
    不写 Sleep 硬等（硬等要么 flaky 要么慢）。**
23. **char.IsLetter 认中文，HTTP 头名校验必须手写 ASCII 范围**（V1.68：自定义头名
    "中文头"误放行，用例红）。修法是 IsAsciiLetter（A-Z/a-z/0-9/-/_/.）。
    **教训：凡"协议层字符集"（HTTP 头、URL、串口关键词）一律按 ASCII 白名单写，
    别用 .NET 的 Unicode 字符分类。**
24. **表达式引擎一次写对的关键：短路语义先定再写测试**（V1.69：`&&` 短路用例把
    "值false"当"出错"断言，红；引擎本身是对的——`||` 对照组绿即证明）。
    **教训：短路/惰性语义的用例必须把"值断言"和"无错断言"分开写（evalErr==null
    且 eval==期望值），混在一起红了都不知道哪边错。**
25. **PowerShell 变量大小写不敏感，局部变量别撞参数名**（V1.72.4：
    build_and_test 里 `$affected = & ...` 给 `[switch]$Affected` 赋值，
    炸"无法将 String 转 SwitchParameter"，定位花了三次二分）。
    **教训：开关叫 `-Affected`，局部变量就叫 `$affectedResult`；
    凡 param 块有名，函数体内禁用其大小写变体。**
26. **ps1 的 param 块必须是第一条语句**（V1.72.4：`$ErrorActionPreference` 写在
    param 前面，报"无法将 param 识别为 cmdlet"）。注释可以放前面，代码不行。
27. **harness 里调 SwitchTo 会写运行目录的 TestRunner.exe.config**
    （V1.72.10：SwitchTo 成功即改指针+刷 appSettings 缓存，进程级副作用）。
    用例必须 try/finally 切回原项目、删掉 tmp 目录、再 `StationSettingsCache.Reload()`
    指回原项目，否则后模块读到脏指针+脏缓存，红得莫名其妙。
    **教训：凡改进程级状态（config 指针/静态缓存/静态传输缝）的用例，
    一律 finally 三件套：指针恢复 + 文件清理 + 缓存重载。**
28. **动态 Sunny 控件重建必须先 Dispose 再 Clear，否则终结器线程跨线程崩溃**
    （V1.72.12：驾驶舱右栏 `Controls.Clear()` 只摘不放，旧 UITextBox 进终结器
    Dispose，Sunny 内部读原生 TextBox.Handle 即炸，堆栈终点
    `TextBox.ResetAutoComplete←Dispose←Finalize`，控件 Name 全空是特征）。
    **教训有三**：①凡 `Controls.Clear()` 摘动态控件处一律先逐个 Dispose
    （主窗 H5 早有先例，漏网必炸）；②跨线程错 Name="" + 时机随机（看 GC）
    + "报错时正在干别的事"三特征齐了先查 Clear；③没有用户堆栈不硬修跨线程
    bug——harness（Mock 采集+双窗+17 轮模拟拖动）常规路径零异常，
    定罪全靠堆栈。    用例锁"重建后旧控件 IsDisposed"（反射调两次 RebuildEditors）。
29. **非模态 Form.Close() 不释放窗体，三编辑弹窗是第二案发现场**
    （V1.72.13：修完驾驶舱用户现场又炸，同堆栈——全仓排查 Designer/modal/
    using/测试窗全有释放，只剩设置窗 IP/IO/规则三 popup 的 FormClosed 只回写
    不 Dispose）。修法是 handler 里 `finally { popup.Dispose(); }`（先回写再释放）。
    **用例必须是真回归**：裸 `new popup→Show→Close` 测的是框架行为（恒绿假绿），
    必须反射调生产 `ShowXxxPopup` → `Application.OpenForms` 按类型找窗 →
    Close → IsDisposed（修前 false、修后 true）。
30. **窗体没 Show 时 Control.Visible 读恒 false，显隐断言改测纯函数**
    （V1.73：工位窗"有阀破空按钮显示"用例红——按钮 Visible=true 已赋值，
    但父窗体从没 Show，getter 照样 false）。修法是显隐条件抽
    `internal static ShouldShowXxx(config)` 纯函数，构造只调它，用例测它
    （无阀/false/空三态 + 有阀 true）。**教训：harness 里凡断言"看不看得见"，
    先问窗体 Show 了没——没 Show 就别读 Visible。**
31. **Designer 里没放过 ToolTip 类控件的窗，components 容器是 null**
    （V1.73：BatchRecipeForm 挂 tooltip 用 `new ToolTip(this.components)`，
    构造即炸 ArgumentNullException，连带三个模块级异常）。
    修法是 SetupTooltips 开头 `if (components == null) components = new Container()`，
    后续 Dispose 照走容器。**教训：用 `this.components` 前先看 Designer 有没有
    `new Container()` 那行，没有就自己补（StationSettingsForm 有，Batch 没有）。**
    （V1.74 追认：RecipeManagerForm 同病，构造 tooltip 前同样补建容器。）
32. **用例文件尾部追加新模块，大括号失衡先看插入点上下文**
    （V1.74：新模块插到文件尾，编译报一串 CS1519/CS1022——尾部多了个孤儿
    `finally+}`，原因是多行 edit 的 oldString 在尾部误匹配/复写）。
    修法是插完先读尾部 30 行数括号，编译不过先看尾。**教训：文件尾是 edit
    工具最容易吞行的地方（与 V1.71 的 Designer 27 行块吞 3 个 new 同类），
    大块追加后必做"尾部复读 + 立即编译"。**
33. **OpenXml 的 `Elements<T>().Count()` 要 `using System.Linq`**
    （V1.74：照抄 ID 绑定窗样式表代码到历史窗，CS1061——源文件有 Linq，
    目标文件没有）。**教训：跨文件抄套路时把 using 一起抄，编译第一个错
    先看缺 using。**
34. **CSV 加一列，表头/行尾/互逆三处断言必改**
    （V1.74：TestLog 加电流列，TestEventLoggerTests 的表头断言、
    两处 EndsWith 行尾断言、HistoryCsvTests 的互逆列数 7→8 全红）。
    修法是改前 rg 全仓扫旧表头字面量（测试+注释里的列格式说明一起改）。
    **教训：CSV 列是"写入器+解析器+断言"三方契约，加列=三方同步。**
    （V1.76 升级：测试 helper 里手写 `cols[2]/cols[3]` 数列的（如
    `CountAlarmLines` 按旧列序数报警行）同样是契约——红的不是产品代码，
    是数错列的 helper。以后 CSV 加列，rg 必带 `cols[` 一起扫。）
35. **DataGridViewComboBoxColumn 没有 DropDownStyle 属性**
    （V1.75：照 WinForms 直觉写上限死，CS0117——那是 ComboBox 控件的属性，
    列没有）。修法是删行 + Confirm 里按 vocabulary 归一校验（下拉选的天然合法，
    手输的拦）。    **教训：列级控件与窗体控件 API 不通用，抄之前先看成员列表。**
36. **harness 编译报新类找不到，先看主程序产物新不新**
    （V1.75：新弹窗文件建于上次构建之后，run_unit_tests 直接 csc harness，
    引的是旧产物）。修法是先 MSBuild 再跑（build_and_test 自带构建则无此坑）。
    **教训：单独跑 run_unit_tests 前先确认产物包含新文件。**
37. **历史窗 Designer 声明了 components 但从未赋值，同样是 null**
    （V1.75：历史窗 Designer 有 `IContainer components` 声明，InitializeComponent
    里却没 `new Container()`——从没放过组件类控件，VS 就不生成那行）。
    现象与 Batch/RecipeManagerForm 一字不差（`new ToolTip(null)` 构造即炸）。
    **教训升级：判据不是"有没有声明"，是"InitializeComponent 里有没有
    `new Container()` 那行"——以后挂 ToolTip 前 rg 那行，没有就补。**
38. **未 Show 窗体的 Visible 读恒 false，Fill 守卫改认 bool 字段**
    （V1.75：显示模式隐藏态 Fill 读 `cmb.Visible` 做守卫，结果开关开也填不进项，
    三窗下拉全空——Visible=true 刚赋上，父窗没 Show，读回还是 false，
    与 #30 同根）。修法是构造时把开关结论存 `readonly bool` 字段，
    Fill/回填只认字段。**教训：#30 的"别读 Visible"不仅是用例，将生产代码
    也算上——运行时未 Show 前读 Visible 同样撒谎。**
39. **锚定解析顺序错只在"改面板尺寸"时现形，缺省尺寸全绿是假安全**
    （V1.77：SN 排在压力框后，压力框双端 X 读到 SN 旧 X——缺省宽 222 下
    缺省值恰好正确，全部旧断言照绿，只有"宽度+10"红）。
    修法是被依赖者先解（SN→压力框），手改间隙的场景再终解一次 SN 兜底。
    **教训：改 ResolveElementAlign 顺序后，必须跑宽/高双向联动用例
    （只看缺省坐标等于没测）；新链路形式的断言（如交接缝间距）要同步加，
    否则下次调序又靠运气。**
40. **弹窗失焦/布局预计算语义不用真 Show 也能进回归**
    （V1.81.1~3：`OnDeactivate` 失焦守卫反射直调（设旗/不设旗各一次）；
    自绘布局 `SetData→ComputeLayout→FitRows` 全是纯数学+内存 DC 量字，
    无句柄无弹窗，runner 里安全；`Invalidate` 无句柄是空操作不建句柄）。
    **教训：只有"真 Show 真点真截图"（模态 Timer 关窗、真屏深色像素计数）
    才留临时 harness；凡反射+内存 DC 够得着的语义，一律沉淀进 TestRunner，
    别以"UI 测不了"为由只留 harness。**
41. **Sunny 下拉/按钮不是原生 ComboBox/Button 子类，as-cast 静默 null**
    （V1.85：预置行 UI 断言 `as ComboBox` 全红 6 条——UIComboBox/UIButton
    不是原生子类，只有 UILabel 是 Label 子类无碍；产品 bug 是零，纯用例写法错）。
    修法是一律 `as Control` + 反射读 `Items`（转 IList 数 Count）/
    `SelectedIndex`。**教训：AGENTS"is Button 认不出 Sunny"的铁律，用例里
    同样要守——WinForms 直觉的亲缘判断在 Sunny 自绘控件上失效，断言前先看
    继承链；且这类"构造成功但断言全红"先查 cast 再查产品。**
42. **PS5.1 里 @() 最后一个哈希表后禁尾逗号**
    （V1.87.1：get_affected_modules.ps1 的 $Map 末条带尾逗号，整本报
    MissingExpression，-Affected 从 V1.72.4 起就没跑通过，HEAD 版同样红——
    改动前即坏，最小复现 @(@{...}, ) 红、去逗号绿）。**教训：ps1 数组末条
    永远不加尾逗号；改完跑一遍解析器（parsecheck 探针）再收工。）
43. **powershell -File 传数组只认首个、其余静默丢弃**
    （V1.87.1：-Files @('a','b') 在 -File 下 Count=1（showparam 探针实测），
    脚本侧无从察觉=静默漏测）。修法是多文件点测改传单串分号式
    （-Files 'a.cs;b.cs'，脚本内拆分）；& 调用传真数组不受影响。
    **教训：凡"只测了第一个文件"的子集绿，先查参数是怎么传进来的。）
44. **后台定时器用例禁固定 Sleep＋短超时，违者满负载必飘红**
    （V1.88.20：P3 失压策略全量跑红“边沿两条”/单跑绿——30ms 采集在满负载下
    饿死数秒，Sleep(600)+2 秒超时全不够；修法三件套：①刺激-等待-断言按
    可观测前提排队（等上电→等相位落定→等消费→等边沿，WaitUntil 轮询）；
    ②超时按饿死量级给（15 秒），不按快乐路径给；③状态断言放边沿之后读稳态
    （恒定输入下保持运行恒 Testing、报警锁存 Fault，瞬态读是赌博）。
    **教训：#22“后台断言一律轮询”再加半句——轮询的前提本身也要可观测。**
45. **等待谓词必须用“刺激后才出现”的值，否则等待瞬间通过（空证明）**
    （V1.88.20 血泪：消费证明写“缓存==0”，而初始全 0——等待 0ms 通过，
    紧接着读到启动首采的初始缓存 Idle 即红，比 Sleep 版还脆。
    改掉压值 0→-1（同样越限，刺激前不可能出现），等待才非空。
    **教训：写 WaitUntil 前先问“这个条件在刺激前成不成立”——成立即空证明，
    换刺激后唯一的指纹值；读状态前先问“机器收敛了吗”，没收敛的读数是瞬态。**
46. **弹窗 OpenForms 枚举必须轮询＋重开，失焦自杀守卫会吃窗体**
    （V1.88.20：IO 映射弹窗全量跑红“已弹出”/单跑绿——五个编辑弹窗全带
    OnDeactivate 失焦自杀（生产正确行为，不动产品），Show/Activate 间隙被
    焦点切换抢占即自杀，单次 DoEvents 后枚举正撞枪口。修法：
    PollOpenFormByType 轮询 1.5 秒＋找不到重调一次同一生产入口；
    真坏了（抛异常/静默无窗）两次都找不到照样红，不掩盖故障）。
    **教训：凡“单跑绿全量红”的 UI 用例，先查被测对象有没有自杀/自隐逻辑，
    再怀疑环境。**
47. **新加固的用例必须做双向反向验证，否则加固本身可能是假绿**
    （V1.88.20：P3 改缺省政策跑→4 行为红 3 前提绿（定向爆破，证明测的是政策）；
    弹窗首查改不存在类型→重开分支救回全绿（证明分支活着），重开也改不存在
    类型→5 个“已弹出”精准红（证明不掩盖真故障）。三次 revert 后才收工。
48. **P3 抖动再现（2026-09-15）：全量偶发红 3 条 P3 边沿/刷屏，零改动立即重跑即绿**
    （判据：两次运行之间无任何代码改动＋第二次 1874 全绿=环境抖动，不是回归；
    不要追着改产品/用例，重跑确认即可。若连续两次红才按真故障查）。
    **教训：#38 反向验证铁律同样管用例加固——一次绿可能是等出来的，
    定向爆破红一次才算数。**
49. **改布局缺省必须删 run 隔离外的旧 json，否则新缺省被覆盖假绿/假红**
    （V1.89：全选列 64→48 后 bin\Debug\PanelLayout.json 仍是 64，主程序与 harness
    全读旧值；run_unit_tests 隔离目录会删六个运行时 json 所以用例走新缺省——同一改动
    两边行为分叉极易误判）。修法：验证前删 bin 旧文件让程序重导（项目未上线不迁移）；
    现场升级同样删一次程序目录旧文件。**教训：缺省值一改，先问"谁会覆盖它"。**
50. **版本号只许一个出处**（V1.89：版本说明弹窗写死 V1.58.4 长期没人改，任务栏标题
    另写死 V1.16——两处各说各话）。修法：两处都取 `BuildWatermark.ReleaseLabel`，
    用例断言 `Contains(ReleaseLabel)` 而非字面量，改版只改常量＋CHANGELOG。
    **教训：字面版本号出现第二次时就收敛到常量。**
51. **前后差值断言的 marker 必须互斥，失败行文案含成功子串即双计假红**
    （V1.97：S18 成功 marker 用"全部停止"，失败行"全部停止下发失败"同样命中，
    差值恒 +1 精准红。修法：成功 marker 改"关闭所有阀与载台电"（失败行没有）。
    **教训：定 marker 先拿失败行全文做子串检查；事件名/详情各取互斥词，
    别用"大词套小词"。**）
52. **完成变迁必须收归一处，判定侧只举旗不动状态**
    （V1.97：采集侧 ShouldComplete 即置 testing=false，完成写失败已无法回头="假完成"。
    修法：举旗与变迁分离，`CompleteDeviceInternal` 返回 bool、内部先写后清，
    失败调用方直接 return 不碰广播。**教训：凡"先改状态、后做 IO"的两段式，
    失败路径永远有一段回不去——状态变迁只许落在 IO 成功之后。**）
53. **Mock 不替装配层做使能决策，显式注入优先于开关**
    （V1.97：MockFan 加 FanEnabled 拒绝后，注入 Mock＋禁用配置的扩展用例全红——
    生产装配禁用本就传 null 控制器，开关只在装配层生效。修法回退守卫，
    Mock 只拦 null 配置。**教训：测试替身保持 dumb，策略判断归接线层；
    加限制前先问"生产里这个组合到得了这里吗"。**）
54. **运行时文件绝对路径化后，测试隔离必须跟缝走，CWD 切换即失效**
    （V1.97：UserManager 改 BaseDirectory 后旧用例全读 run 目录文件。
    修法：`EnterCleanDir` 内反射跟随 `UserManager.BaseDirOverride`
    （与旧"CWD 即目录"语义一致，零用例改动）。**教训：改存储路径必须同步改
    测试隔离手段，rg 全仓扫的不仅是字面文件名，还有 `EnterCleanDir` 的假设。**）
55. **无 BOM 的 ps1 加中文必须补 BOM，否则中文路径变乱码**
    （V1.106：smoke_test.ps1 原来纯英文无 BOM，加中文 exe 名后 PS5.1 按 ANSI
    解析，`Test-Path 中文路径` 恒假、冒烟报"exe not found"；run_unit_tests 等
    有 BOM 的文件同样改法却正常，一度误导为路径问题）。
    修法：改完查三字节头（EF BB BF），缺则补（读 UTF-8 文本→带 BOM 写回）。
    **教训：凡 ps1 出现第一个中文字符，先问"这文件有 BOM 吗"；
    edit 工具改 BOM 文件会保留 BOM，但无 BOM 文件加中文不会自动补。**
56. **用例里禁裸调一切会弹模态框的方法，违者无人值守必卡死**
    （2.0.0：工艺策略窗布尔中文显示用例新增切节点块，撞上前一步"改选同步换"
    留下的脏态，`SelectNode` 弹"是/否/取消"把测试线程永远卡住，现场等人点鼠标；
    前两次全绿是人手点的，不是真绿）。
    修法：测试侧收 `SelectNodeNoHang` 唯一入口（先清脏再调，只读导航；
    脏提示本身是生产行为，走真窗手工测，不许为测试阉割），5 处裸调全迁入，
    另加自锁断言（helper 存在性＋置脏照切行为：删 helper 即编译错，行为锁防绕过）。
    **教训：等人的用例就是坏用例——新增切节点/切边/套预置/关窗类用例，
    先问"窗体脏了会弹什么"；helper 收口后，review 只看有没有新增裸调。**
57. **Get-Content 缺省按 ANSI 解码，无 BOM 的 UTF-8 中文源文件会被吞换行**
    （TESTONLY 落地时实测：`DeviceManagerIntegrationTests.cs` 缺省读 2571 行，
    `-Encoding UTF8` 读 2725 行，154 个换行凭空消失；拿 PS 行号对 git hunk
    行号时，marker 全错位，轻则误判 FULL，重则归属错模块）。
    修法：凡拿 PS 读到的行号去对外部行号（git diff/编译器报错行），一律
    `Get-Content -Encoding UTF8`（本仓源码铁律 UTF-8），再加"hunk 行号越界即
    FULL"护栏。**教训：Select-String/行号运算只保证自洽，不保证与外部同口径；
    跨工具对行号先问一句"两边数出来一样多吗"，三行命令就能验。**
58. **界面几何不能信 Designer 里的数字，真窗 harness 量一遍才算数**（V2.0.1 斜率窗，4 个真问题全靠它抓出）：
    ①`UILabel` 设 `AutoSize=true` 时**实测高 24px**（宋体 12F），Designer 写的是 16px ——
    按 Designer 坐标排下一行控件就**重叠**（监视组里的"当前温度"标签压到斜率按钮上）；
    ②纯代码 Sunny 窗按"三要素"设 `AutoScaleDimensions(6,12)` + `AutoScaleMode.Font` 时，
    字体换成微软雅黑 9F 基准对不上，实测 `AutoScaleDimensions` 被固化成 **7×17**、
    客户区从 720×470 缩成 **455×425**，内容全溢出（**正解：`AutoScaleMode=None` + `ZoomScaleRect`**，
    照抄 `UnloadJudgeForm` 这个预览正常的 canonical）；
    ③同一 y 上放两个控件会**互相盖住**（关闭按钮放结果标签同行 → 按钮被盖看不见）；
    ④标签宽度给不够会**自动换行**（"写入模式"被拆成两行）。
    量法：harness 里遍历 `Controls` 打印 `Bounds` → 两两 `IntersectsWith` 查重叠 →
    比 `Right/Bottom` 与 `ClientSize` 查溢出 → 再 PrintWindow 截一帧目检。
    **别用 `as GroupBox` 取 Sunny 组的实例**（`UIGroupBox` 的基类是 `UIPanel` 不是 `GroupBox`，
    转换恒 null → 探针全空 → 误判"没这个控件"），按 `Control` 取再打 `GetType()`。
59. **AutoSize 标签的"宽度"会随内容变，按最坏情况留位**（V2.0.1 校准按钮血泪，harness 实测）：
    `UILabel` 设 `AutoSize=true` 时宽随文本走：宋体 12F 下 `"---"` 实测 **31px**、
    `"22.20 °C"` **80px**、`"222.00 °C"` **88px**、`"-125.00 °C"` **97px**
    （高度恒 **21px**，Designer 里写的 16 是过期的）。放在它右侧的控件若按 `"---"` 的宽度留位，
    温度显示成三位小数时**标签会把按钮整块盖住**（按钮还在、点不到、看不见）。
    **量法**：harness 里 `new UILabel{AutoSize=true, Font=同款}; lbl.Text=候选文本; lbl.CreateControl();`
    读 `PreferredSize`（AutoSize 下才是真值），或 `TextRenderer.MeasureText(同字体)`。
    本项目曾把校准按钮放在温度值右侧（x=200，温度值最坏右缘 188 留 12px 间距、垂直居中于温度两行
    中心 83.5 vs 按钮 83 偏差 0.5px）—— 后因右栏宽度只有 290px 改成**长按温度值**入口，按钮已删。
60. **长按入口的三个坑**（V2.0.1 校准改长按，harness 真窗实测）：
    ①**绑定只能有一处** —— Designer 里挂 MouseDown 又在构造里挂一次会**双触发**、弹两次模态窗；
    本项目统一放构造里（`MainForm` 构造集中给两个温度标签挂），Designer 不挂；
    ②**长按判定写纯函数**（`IsLongPress(downAt, now, thresholdMs)`，599ms 不触发/600ms 触发/负跨度钳零），
    不要埋在 Timer.Tick 里 —— 纯函数回归可直接断言，窗体实例进不了回归；
    ③**模态弹窗会让 harness 统计失真**：`ShowDialog` 在 UI 线程阻塞，若 harness 在 `DoEvents()`
    **之后**再数 `Application.OpenForms`，弹窗已被"关窗线程"关掉了，数到 0 会误判"长按没生效"——
    要在**弹窗存活期间**打点（另起线程延时关闭 + 线程内先记 flag 再 Close）。
    另：`Control.EventMouseDown` 是**静态**字段，反射查订阅数要带 `BindingFlags.Static`（只带 Instance 恒 null → NRE）；
    `const` 与 `static` 方法同理，只带 `Instance` 找不到（回归里栽过，红两条）。
61. **Sunny `UIButton` 不是 WinForms `Button` 的子类**（V2.0.1 校准湿度按钮，harness 踩过）：
    `field.GetValue(form) as Button` 对 Sunny 控件**恒为 null**（`UIButton` 继承 `UIBaseControl`→`Control`，
    与 `System.Windows.Forms.Button` 无关）—— harness 反射取控件一律用 `as Control` 再看 `GetType().Name`，
    否则会误判"控件不存在"。同理 `is Button` 的类型判断在本项目对 Sunny 控件全不成立。
62. **harness 用的产品 exe 可能是旧的**（V2.0.1 踩过）：`run_unit_tests.ps1` 在 `%TEMP%` 里另建一份，
    **不会刷新 `bin\Debug` 的产品 exe**；harness 若引用 `bin\Debug\烧屏测试控制中心.exe`，
    就必须先手动 `MSBuild` 一次产品，否则反射会找不到"刚加的字段"（表现为控件不存在），
    白排查半天。**加完界面字段先 MSBuild 再跑 harness**。
63. **读正在被追加写的 CSV：`File.ReadAllLines` 会抛共享冲突被吞成假红**
    （2026-10 踩过：`[策略P5] CSV记破空泄压` 偶发红、重跑又绿，像是产品回归）：
    别的测试线程正在往同一个 `Logs\TestLog_*.csv` 追加写，`ReadAllLines` 默认**独占共享**，
    撞上就抛 `IOException`，被 `catch { return 0; }` 吞掉 → 断言读成 0 行 → 假红。
    修法：`new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)`
    + `StreamReader` 逐行读，读失败**重试几次**（文件还没建出来时也重试，别直接返回 0）。
    **教训：断言"日志/文件里出现了某行"时，读取必须用共享读 + 重试，
    否则偶发红会被误判成产品 bug，白排查半天。**
64. **"刷新"动作会把用户刚做的选择弹回去（2.0.1 方案区大改踩过）**
    （症状：用户带着未保存修改切到预置 A，选"保存后切换"，保存动作里的
    `RefreshPresetRow()` 顺手把下拉**重置回"自定义"** → 用户点了预置 A 却还停在自定义，
    以为"没切过去"）：**凡是"刷新"都带"重置选择"副作用时，必须区分两种时点** ——
    ①开窗/套用/导入后（生效的确实是自定义）→ 重置回自定义；
    ②保存后（用户可能正在别的视图里）→ **保持当前选择**（`RefreshPresetRow(false)`）。
    通用铁律：**回显类刷新要分"该重置的时点"与"不该重置的时点"，别一把梭**。
    同源教训：**说明行/提示这类"文案随状态变"的控件，每行都要量宽度**——
    编辑器区宽 270、宋体 12pt 实测约 16.7px/字 ⇒ 每行最多 16 字，
    提示行第 2 行写成 17 字（"要点上方【套用到自定义】。"）就被裁掉半句（harness 截图才发现，
    几何探针当时只报了"控件无重叠"）；**改文案后必须截图复核行数与裁切**，
    纯代码算宽度容易漏（半个字宽差几像素就换行）。
65. **"光标在哪"类判定要先量对区域：Dock 的 `Fill` 没 `BringToFront` 会盖住整块客户区**
    （V1.82 铁律 + V1.86 订正：`Controls.Add` 是**追加沉底**，后加的层级更靠后；
    2.0.1 工艺策略窗实测：画布 `Dock=Fill` 没提到 z 序最前 → 先布局 →
    **一把梭占满客户区**（1156×940），右栏那 320px 底下压着一层画布 →
    **画布的屏幕矩形把右栏整块包进去** → "滚轮光标在右栏"被判成"在画布上"，
    滚轮去缩放图了（用户报"右栏滚轮不滚、图还在缩"）。
    两个通用铁律：①**凡是用"光标在不在某控件矩形内"做分支，先打印两个矩形的屏幕坐标**
    （`RectangleToScreen(ClientRectangle)`），重叠就是布局出问题，不是判定写错；
    ②**`Fill` 必须 `BringToFront()`**（加完统一提一次），否则它先布局、吃掉整块客户区。
    附带教训：**滚轮消息只发给"有焦点的控件"**——焦点在画布上时，鼠标停在右栏滚，
    右栏根本收不到消息；要"鼠标在哪就滚哪"，得自己按光标位置驱动目标控件的 `AutoScroll`
    （`AutoScrollPosition`：getter 吐负值、setter 收正值，步长取 3 行）。
    **用例里别挪真鼠标**（打扰现场、无人值守会话不可靠）——把判定抽成纯函数
    （光标位置→动作）再断言。
66. **`AutoScroll` 手动驱动的三个坑（右侧栏滚动实测踩全，2026-10）**：
    ① **子控件会跟着上移**：`AutoScroll` 滚动时面板的子控件位置真的变了
    （实测 firstChildTop 0→-50、子控件最大底边 658→608）——拿"子控件底边"当内容高度，
    **滚完第一格就判"内容没超出、不用滚"，后面全哑**（现场观感："滚一下就不动了、时好时不好"）。
    可滚范围要用 `DisplayRectangle.Height`（内容总高，**不随滚动变**），
    子控件底边只作兜底且要**加回当前偏移**。
    ② **WM_MOUSEWHEEL 的 delta 符号**：delta&gt;0 = 轮子**往前**滚 = 看**更上面**的内容
    （Windows 原生行为；用 `SendMessage` 对照面板自己的处理即可证实）——
    写反了就是"滚轮往上推、列表往下跑"。
    ③ **一格跳 3 行（≈57px）常常超过可滚范围**（几十 px）→ 要么跳到底、要么没得动；
    要"丝滑"就：滚轮只改**目标位置**＋16ms 定时器**缓动**过去（每帧 30%，到位即停），
    增量按 **1/120 单位**换算成像素、**余量累积到整像素才动**（触摸板 delta=-8 → 微移 3px）。
    **断言这三点的纯函数**（范围/目标位置），别去断言动画帧。
67. **"当前 vs 目标"的比较基准不能拿"预览/目标值"（2.0.2 套用失效血泪）**：
    工艺策略窗的【套用到自定义】曾用 `GetConfigString`（读 `EffectiveConfig`＝预览??真实）
    当"当前值"，而预置视图下预览**已经套上了该预置的值** → 差异恒为 0 →
    误判"当前已是该预置，无需套用"并 `return`，**套用从没执行过**
    （现场：点按钮永远弹"无需套用"，切回自定义看节点一点没变，用户根本不知道成没成）。
    通用铁律：**预览是"目标会变成什么样"的假设，不是现状**；凡回答"现在是什么"
    一律读真实生效值（另开一个 `GetRealConfigString` 口径，别复用显示用的那个）。
    回归怎么锁：把差异计算抽成**纯函数**（入参＝读值委托＋预置值＋数值项＋临时修改），
    就能不弹框断言：①真实口径差异非空 ②**老口径复现"预览比恒 0"**（证明修复必要，
    也防后人改回旧口径）③真实值已等于预置值时无差异 ④临时修改项要出现在差异里。
    另：提示文案别写"当前已是【预置X】"（会被读成"程序已经切到预置X了"），
    写"【自定义】的内容已与【预置X】完全一致"才不含糊。
    **harness 真窗怎么验"点确定后真生效"**（模态框不等人）：
    后台线程循环 `EnumWindows` 找**本进程** class=`#32770` 的可见窗 →
    `GetDlgItem(h, 1)`（IDOK）→ `SendMessage(BM_CLICK)`；
    主线程反射调那个会弹框的私有方法，框被点掉后方法才返回，
    出来直接读**真实配置**有没有变（变了=真套用了）。
    附 SunnUI 坑：`UIComboBox` 不是原生 `ComboBox` 子类，`as ComboBox` 恒 null，
    下拉选中项要按基类反射 `GetProperty("SelectedIndex")` 读写。
68. **Fake 的失败语义必须与生产一致，否则"安全属性"是假绿**（V2.1.3 血泪：安全级"假完成"）：
    生产 ModbusTcpIoController.WriteOutput/WriteOutputs 在未连接/读写异常时
    **吞掉异常**（只标记断开 + OnError 事件，不 rethrow），接口曾返回 oid；
    而回归的 FakeIoController 写失败是**抛异常** →
    上层"写失败就回滚/记失败"的 catch 只在测试里成立，**生产里永远进不去**：
    耦合器掉线时到期工位照样记 PASS 完成、清状态机，而硬件还带电、阀还开着，
    连"完成下发失败"日志都没有 —— 而回归全绿。
    **教训（通用）**：替身与被测对象的**失败语义**必须对齐，
    凡是"catch 异常 = 失败判定"的代码，先看生产实现到底会不会抛；
    不会抛就必须改用返回值判定，并让 Fake 按生产语义返回失败。
    现在：IIoController.WriteOutput/WriteOutputs 返回 ool，
    Fake 用 SetFailOnWrite（全失败）/ SetFailOnWriteFor(点号)（单路失败）注入，
    SetThrowOnWrite（抛）只留给"实现意外抛异常"的防御路径。
    另：批量写的失败粒度、逐台重试后的最终判定，都在
    DeviceManager.WriteOffValveAndPower 这一个出口（完成路径与停止路径共用）。69. **"软件记住、硬件保持"的状态必须有恢复/放弃出口**（V2.1.3：勾选联动已上电的台）：
    只把"在测老化任务"写进快照 → 勾选联动通着电的台重启后没人管
    （真空还吸着、电还通着，界面显示"空闲"，软硬分叉；在测台有断电恢复兜底，联动台没有）。
    口径：TestSession.PrePowered 记台号（联动台没进老化流程，没有定格参数，只记台号）；
    恢复＝重新开真空+上电 ＋ 恢复"已上电"标记（**不进老化计时**）；
    放弃＝关阀断电 ＋ 清标记。
    **推论**：新增任何"软件侧记住、硬件侧保持"的状态时，先问"重启后谁来收拾"；
    快照的"空"判据也要跟着改（TestSessionStore.Load 原来只看 Stations，
    现在 Stations 与 PrePowered 都空才算无任务，否则联动台快照会被当成"没有待恢复"丢弃）。
70. **Kaleidoscope 授权核用例必须隔离覆盖点并关 Debug 兜底**（2.2.0 血泪）：
    授权判定全在 x64 原生 `KxSecurityNative.dll`，Debug 构建有 90 天开发自动授权兜底 →
    不关兜底时未激活用例拿到的是 Trial 不是 NotActivated（断言全红）；
    必须 `Environment.SetEnvironmentVariable("KX_DEV_LICENSE","0")` 并在 finally 还原。
    隔离现场：`LicenseGate.StateIniPathOverride` 指临时目录、`RegRootOverride` 指临时注册表根
    （finally 还原 + 删临时键），`Setup()` 幂等不覆盖已设覆盖点；
    用例直接引用 `Kaleidoscope.Security` 类型时 `run_unit_tests.ps1` 的 csc 必须补
    `/r:Kaleidoscope.Security.dll` `/r:Kaleidoscope.Core.dll`（运行目录 `bin\Debug` 已带原生 DLL）；
    宿主 csproj 必须 `Prefer32Bit=false`（x64 native 库在 32 位进程加载失败，Release 下从严按未激活）。