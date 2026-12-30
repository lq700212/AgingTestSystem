# CHANGELOG

> 精简版改动历史（最新在前）。只保留有维护价值的功能/修复要点；细微 UI 调整不重复记录。
> 详细上下文可查 git 历史。协议/寄存器类改动同时已同步到 [`docs/通讯接入.md`](docs/通讯接入.md).

## 2.4.3 — 发版定版 2.0.8：kaleidoscope V2.11.9 升级接入 + 2.4.1/2.4.2 随版发布（2026-12-30）

> 背景：本轮发版版本号从 2.0.7 升级到 2.0.8（`BuildWatermark.ReleaseLabel` /
> `AssemblyFileVersion`），子模块 kaleidoscope 也把 V2.11.8 之后堆积的 5 条改动定版为
> V2.11.9 一并接入；2.4.1/2.4.2 的功能修复随本版本发布。

### 改动范围

- **主程序版本号 2.0.7 → 2.0.8**：`Services/BuildWatermark.cs` `ReleaseLabel = "2.0.8"`、
  `Properties/AssemblyInfo.cs` `AssemblyFileVersion("2.0.8.0")`（前三段与 ReleaseLabel 一致；
  发布链 `-RequireIntegrityVersion` 强制 `integrity.dat` 带 `VERSION 2.0.8` 并与 exe FileVersion 比对）。
- **kaleidoscope 子模块 V2.11.8 → V2.11.9**（子模块定版提交 `6a7180d`，`ThirdParty/kaleidoscope/CHANGELOG.md`
  顶部新增 V2.11.9 条目）：把 V2.11.8 之后 5 条改动一并定版——IntegrityGuard 托管验签中文文件名修复、
  LicenseIssuer 私钥状态与路径拆两行、KxThemeRevealTransition 主题切换圆形揭示过渡（Kaleidoscope.UI
  2.11.6）、KxCameraDiscovery 三品牌并行枚举提速、confuse-host.ps1 `-RemoveProtections` 去水印。
- **2.4.1/2.4.2 改动随本版本发布**（详见下方两节）：工艺策略导出/导入修复（自定义槽全量同步 +
  导入后清预置暂存）、授权签发工具私钥状态路径拆行。
- 文档同步：`AGENTS.md` 子模块当前版本引用（V2.11.9）、`README.md` 完整性清单 `VERSION 2.0.8` 示例、
  `agingtest-regression/SKILL.md` 与 `obfuscated_release.ps1` 用法示例版本号。

### 验证

- `build_and_test.ps1` 全量：Debug 构建 PASS ＋ 真机冒烟 PASS ＋ 48 模块
  **2704 断言 PASS / FAIL=0**（含 DeployDiagV188_9 水印版本断言按新 `ReleaseLabel` 通过）。
- 发版链 `obfuscated_release.ps1 -KeyFile tools\IntegrityKey\integrity-signing.key` 产
  `release/2.0.8-obf/`（VERSION 2.0.8 / 产物验收 / 真机+Mock 冒烟见发版记录）。

## 2.4.2 — 授权签发工具私钥状态路径被截断修复（2026-12-30）

> 背景：`tools/LicenseIssuer/LicenseIssuer.exe` 底部只剩"私钥状态：可用（DPAPI 保护） ——"，
> 后面本该显示的私钥路径整段消失（视觉上像一条横线）。

### 改动范围

- **`ThirdParty/kaleidoscope/Tools/LicenseIssuer/IssuerForm.cs`**（子模块）：底部状态区由一行的
  "状态 + 路径"拆成两行——`_lblKeyStatus` 只显示状态，新增 `_lblKeyPath` 独占整行显示
  "路径：<完整路径>"；两行都设 `AutoEllipsis = true` 强制单行省略（超宽只省略尾部，不再自动
  换行丢字），路径行挂 `ToolTip` 悬停看全文；窗体 `ClientSize` 640×560 → 640×580，分隔线以下
  按钮行/消息行同步下移 24px，头部 ASCII 布局图同步更新。
- 重新编译子模块 Release 产物并复制 `bin\Release\LicenseIssuer.exe` 回 `tools/LicenseIssuer/`。
- 子模块 `CHANGELOG.md` 顶部补"未发布（2026-12-30）LicenseIssuer 私钥状态与路径拆两行"条目。

### 为什么

- 原文本把状态文案和路径拼成一条放进 592px 宽的 Label，实测整串约 603px 已越界；Label
  （非 AutoSize）超宽会按空格断行，而路径不含空格被整体挤到第二行，Label 只有 20px 高只显示
  第一行 → 路径整段被裁掉。拆行后路径独占 592px（实际约 390px）留足余量，路径再长也有
  省略号 + 悬停全文兜底。

### 验证

- 子模块 `LicenseIssuer.csproj` Release 构建 0 error；实机启动 `tools/LicenseIssuer/LicenseIssuer.exe`
  截图复核：DPAPI 保护态显示"私钥状态：可用（DPAPI 保护）"＋完整路径行；临时无密钥目录启动
  显示"私钥状态：缺失"（橙）＋完整路径行。主程序代码未改动。

## 2.4.1 — 工艺策略导出/导入修复：自定义槽统一全量同步 + 导入后清预置暂存（2026-12-30）

> 背景：现场复查工艺策略导出/导入发现两个真实问题——① 系统设置里改过策略项后导出【自定义】拿到旧值
> （导出读 `CustomPolicy.json` 槽，而 `SettingsForm.PersistChanges` 只写 `Policy.json`，槽停在旧快照）；
> ② 预置 A/B/C/D 视图有临时修改（`_presetTempEdits`）时直接导入，导入后关窗弹"预置修改未生效，
> 是否套用并同步到自定义？"，点【是】会用旧预置覆盖刚导入的配置。

### 改动范围

- **自定义槽同步收进统一保存入口**（`Dialogs/SettingsForm.cs` `PersistChanges`）：策略键有变更时
  `ProjectPolicyStore.Save(policyChanges)` 后立即构造全量快照（`ToPolicyDict(config)`＋本次变更覆盖）
  并 `ProjectPolicyStore.SaveCustom(snapshot)`；只改机器键（`policyChanges.Count == 0`）不动槽。
  槽永远等于"当前生效配置"的全量快照，系统设置 / 策略窗保存节点 / 套用预置 / 导入共用这一条路。
- **删除旧独立存槽方法** `ProcessPolicyForm.SaveCurrentConfigToCustomSlot` 及全部调用点，消除两套
  写槽口；`Views/ProcessPolicyForm.cs` 抽出共用校验 `FindInvalidPolicyValues`
  （`ApplyPresetValues` 与 `ApplyImportedPolicy` 共用）。
- **导入落地核心无弹框化**：新增 `ProcessPolicyForm.ApplyImportedPolicy(values, out error)`——
  校验 → `PersistChanges`（落盘＋全量槽＋热回写）→ `ClearPresetTempEdits()` ＋ `_dirty=false`
  → 回自定义视图重建预览与右栏。**成功后必须清预置临时修改**（否则关窗弹旧预览同步、点【是】
  会用旧预置盖掉刚导入的配置）；失败不动任何东西（保留暂存修改与现有配置）。
  导入不再单独 `SaveCustom(values)`（顺带修掉导入文件缺 key 时槽只存部分项的问题）。
- **导入确认框补充说明**：有暂存修改（`HasPendingPresetEdits()`）时追加一行"当前预置暂存修改（N 项）
  将在导入后丢弃"，让用户知情后再确认。
- 文档与注释同步：`Services/PolicyPresets.cs` 类头注释（槽由 `PersistChanges` 全量同步）、
  `AGENTS.md`、`agingtest-regression/SKILL.md`。

### 优化点

- 自定义槽从"策略窗单独维护的第二份状态"变成"统一保存路的自动快照"，不再存在槽落后于生效配置的窗口。
- 导入落地拆成可单测的无弹框核心（`ApplyImportedPolicy`），失败语义（校验不过不动任何状态）可回归断言。
- 共用校验 `FindInvalidPolicyValues` 消除套用预置与导入两处校验漂移风险。

### 为什么

- 导出读槽、系统设置改配置不写槽 → 两套事实源，导出/导入来回一次就把系统设置里的改动丢掉。
  根因是"自定义槽＝当前生效配置"这条不变量没有收口在统一保存路上。
- 预置暂存修改代表"用户想套用旧预置模板"的意图，但导入是新的显式动作；旧实现导入后仍留着
  暂存，关窗的预置同步提示会把它变成一次静默覆盖。

### 验证

- `build_and_test.ps1 -Affected`（用例变更回落全量）：构建 PASS ＋ 真机冒烟 PASS ＋
  48 模块 **2704 断言 PASS / FAIL=0**（新增 12 条：系统设置保存策略同步全量槽且导出【自定义】是新值 /
  A 整包同步槽含开关+数值 / 只改机器键不动槽 / 旧独立存槽方法已删反向锁 /
  统一保存路保存策略后槽=全量生效配置 / 导入后清预置暂存＋回自定义＋槽=全量生效配置＋旧暂存不覆盖 /
  导入脏值被拦且暂存保留）。

## 2.4.0 — kaleidoscope V2.11.8 升级适配 + 混淆加固链第二层（ConfuserEx）+ 完整性按项目隔离（2026-12-26）

> 背景：库 kaleidoscope 从 V2.11.3 升到最新 V2.11.8（V2.11.4 协议核心下沉/令牌消费/反调试加固、
> V2.11.5 托管 IntegrityGuard 独立验签、V2.11.6 PLC 语义层下沉 + IntegrityProbe、V2.11.7 完整性
> 校验按项目隔离：构建期注入清单 header 与验签公钥、V2.11.8 放行票据主判定令牌化 + 反调试补强），
> 并按库最新接入约定完成宿主适配、混淆加固链升级与发布包实测。

### 改动范围

- **子模块更新**：`ThirdParty/kaleidoscope` `72c2c60`（V2.11.3）→ `cf1bb82`（V2.11.8）。
- **完整性按项目隔离（V2.11.7 注入点）**：
  - 新增仓库根 `Directory.Build.props`：`KxIntegrityInjected=true`、
    `KxIntegrityHeader=AGINGTESTSYSTEM-INTEGRITY-V1`、
    `KxIntegrityPubKeyB64` 读 `tools\IntegrityKey\integrity-pubkey.txt`（公钥非秘密，入库）；
    `Kaleidoscope.Security.csproj` 据此生成 `KxIntegrityConfig.cs` 编进托管 `IntegrityGuard`。
  - 新增本项目专属完整性密钥：`tools\IntegrityKey\integrity-signing.key`（DPAPI 保护，gitignore
    绝不入库/进包）+ `integrity-pubkey.txt` + `README.md`（首次生成/换钥/换机步骤）；
    与激活码签发私钥分离，也与其它项目的完整性密钥隔离。
  - `AgingTestSystem.csproj` 的 `BuildNativeSecurity` 目标把 `-IntegrityHeader` /
    `-IntegrityPubKeyB64` 传给 `Tools\build-native.ps1`，native 与托管同源注入。
  - `AssemblyInfo.cs` `AssemblyFileVersion` 1.0.0.0 → 2.0.7.0（前三段与 `BuildWatermark.ReleaseLabel`
    =2.0.7 一致；发布链 `-RequireIntegrityVersion` 强制 integrity.dat 带 `VERSION 2.0.7` 并与 exe
    FileVersion 比对，不一致发布版启动即完整性失败——发布脚本前置与产物两处强校验）。
- **发布链升级**（`obfuscated_release.ps1`）：Release 构建 → Obfuscar 2.2.50（`obfuscate-host.ps1`，
  3 模块全量改名 + `HideStrings`）→ **ConfuserEx 1.6.0 第二层**（库 `confuse-host.ps1`：anti tamper
  方法体加密 + constants + ctrl flow + anti ildasm，不改名）→ ReleaseGuard native（嵌专属 header/
  公钥 + RequireIntegrityVersion）→ `harden-release.ps1 -SkipNative -Header ... -PubKeyB64 ... -Version ...`
  签 `integrity.dat` → 验收 → 归档。新增断言：native 构建头（`kx_integrity_build.h`）与项目 header/
  公钥一致、`integrity.dat` 首行 header 等于项目 header、含 `VERSION 2.0.7`；Obfuscar 明文消失清单
  增加 `IntegrityGuard` 与专属 header；`make-integrity -Verify` 带项目公钥/header/版本复核；验收 B
  增加日志语义断言（正常包/Mock 包 Logs 出现"托管完整性校验未通过"即 FAIL）；`-KeyFile` 缺省改指
  `tools\IntegrityKey\integrity-signing.key`（环境变量 `KX_SIGN_KEY_FILE` 兼容）。
  归档增添 `confuser.log` 与 `integrity-pubkey.txt`。
- **验收增强**（`tests/ObfuscationAcceptance.cs`）：新增 B9（混淆包内按签名反射定位 `IntegrityGuard`
  的 VerifyFull/VerifyFast，验证清单签名+全文件哈希+VERSION 通过）；guard 探针新增 G12/G13
  （V2.11.8 放行票据导出 31/32 存在；未激活拒绝签发；伪造/未签发票据拒绝核销）。
- **库缺陷修复（子模块工作区，库 `CHANGELOG.md` 已记）**：`Kaleidoscope/Security/IntegrityGuard.cs`
  `VerifyCore` 把字符串索引 `unsignedEnd` 当字节长度做 `Buffer.BlockCopy`——清单含中文文件名
  （`烧屏测试控制中心.exe`）时 UTF-8 字节数 > 字符数，少截内容导致托管验签恒失败
  （日志 `[License] 托管完整性校验未通过：完整性清单签名校验失败`，软件被判未激活）。
  改为 `Encoding.UTF8.GetBytes(content.Substring(0, unsignedEnd))` 与签名端/native 字节口径一致；
  ASCII 文件名宿主行为不变。该项修复属本地必要修复（子模块待提交，主仓库子模块指针见工作区）。
- `AgingTestSystem\obfuscar.xml` 注释同步（ConfuserEx 第二层 + 按项目注入的完整性配置不进 obfuscar）。

### 为什么

- 库最新版补上托管侧独立完整性验签/放行票据/反调试/按项目密钥隔离；本项目原本库停留在 V2.11.3，
  发布包缺少第二层加固与这些防逆向能力；且旧链路无按项目 header/公钥（与其它宿主共用同一完整性
  密钥，风险大）。
- 端到端实测发现托管 `IntegrityGuard` 在中文 exe 名宿主上必验签失败（发布包被误判未激活），
  必须修库并在验收 B 里用日志断言 + B9 锁死，防止再被"启动不崩=通过"的冒烟放过。

### 验证

- Debug 构建 + `build_and_test.ps1` 全绿：2692 断言 PASS（含 SoftActivation 等 48 模块）。
- `obfuscated_release.ps1 -AllowDirty` 全流程退出码 0：Obfuscar 明文断言 PASS、ConfuserEx 3 模块
  产物变化 PASS、native 注入断言 PASS、`integrity.dat` 12 文件签名+复核 PASS、清单 header/VERSION 断言 PASS；
  JIT `BAD_METHODS=0`；behavior 13/13（A1-A4+B1-B9，含 B9 托管完整性验签）；guard 13/13（G1-G13，含
  放行票据 31/32）；正常冒烟 22s + Mock 冒烟 22s 均存活、水印正确、无 Crash、Logs 无完整性失败；
  包纪律 PASS；`make-integrity -Verify`（项目 header/公钥/version）PASS。
- **混淆加固包 + Mock 数据 UI 端到端实测**（`UseMockCommunication=true`，1920×1030 真机走查）：
  启动水印"2.0.7 混淆版 64位进程"、首轮 Mock 采集在线 72/72；用户权限→管理员登录（admin/123456）；
  用户账号管理窗（角色/用户名/添加删除应用按钮）；关于→系统设置（全部分类/配置键名/中文说明加载，
  `UseMockCommunication=true` 等反射正常）、公共参数窗、配方管理窗、工艺策略窗（节点/连线渲染 +
  点选"抽真空"右栏编辑项正常）、项目切换窗（当前项目/列表/按钮）、通讯测试窗（已连接+72 通道灯 +
  页签）、送风机通讯测试窗、版本说明、软件授权（激活状态未激活、设备ID、设备码
  `AGING-8FB153AB-2D9A5FBA-DA1F` 正确生成）；批量设置配方窗→分组批量设置配方窗（表头/按钮）；
  历史记录窗（"共 4 条"表格展示 TestLog 事件）；工位 1 面板设置→工位设置窗口 NO 1（状态/SN/配方/
  延时/烧屏/下电保存按钮）；录入批号→扫码枪未连接提示→录入批号窗口→ID绑定窗口（流程窗正常打开）；
  工位面板点选（选中✓）→启动运行→确认→"测试中 1 台"状态/日志（TestLog 记"启动/上电/真空建立"）→
  停止运行→确认→"停止运行 1 台"日志；第 1 行"全选"→设备 1-8 勾选联动上电/真空开，再点取消全选
  →日志"取消全选"；全程 AppLog/TestLog 写入正常、无 `Crash_*.log`；关闭主窗进程正常退出。
- **可复用 Mock 界面冒烟脚本**：新增 `scripts/mock_ui_smoke.ps1` 沉淀上述自动化走查（首轮 72/72、
  管理员登录、软件授权未激活、工艺策略窗、勾选启动/停止、第 1 行全选/取消、无 Crash/无完整性
  失败日志），对最终发布包实测 **15/15 PASS**（`MOCK-UI-SMOKE PASS`）。

## 2.3.0 — 发版链融合 kaleidoscope 混淆加固工具链（Obfuscar 2.2.50 + ReleaseGuard + integrity.dat，2026-12-25）

> 背景：库 kaleidoscope 已升级到 V2.11.3（V2.11.0 起入库 native 源码与加固工具链、V2.10.12 起库 Release
> 自动混淆安全层、V2.11.3 新增宿主混淆统一入口与接入文档）。宿主旧发版链（只混淆 exe、旧 Obfuscar、
> 无完整性校验）整体替换为库统一工具链，防反编译/防篡改强度与发布包验收覆盖同步升级。

### 改动范围

- **子模块升级**：`ThirdParty/kaleidoscope` `7997bff`（V2.10.11）→ `4c2ee30`（V2.11.3）。
  库侧仅修 1 处缺陷：`Tools/make-integrity.ps1` 的 `Test-Integrity` 把字符索引当字节数切片做验签
  （清单文件名含中文 `烧屏测试控制中心.exe` 时必失败），改为 `$utf8.GetBytes($unsignedText)` 重编码后再算哈希。
- **宿主 native 副本删除**：删除 `native/KxSecurityNative/` 与 `scripts/build-native.ps1`，改由库
  `ThirdParty/kaleidoscope/native/KxSecurityNative/` + `Tools/build-native.ps1` 统一维护
  （源码含固定产品表 `0x4154/AGING/AgingTestSystem`、编译期去明文常量与 `KX_RELEASE_GUARD`）；
  `AgingTestSystem.csproj` 的 `BuildNativeSecurity` 改挂 `BeforeTargets="BeforeBuild"`（原挂 `Build`
  会晚于 `CopyFilesToOutputDirectory`，首次构建 native 未产出即 MSB3030 拷贝失败）并调库脚本，
  Content 指向库 native 输出。
- **发布混淆配置**：删除 `tools/obfuscation/obfuscar.xml`，新增 `AgingTestSystem/obfuscar.xml`
  （4 占位符 `%IN_PATH%`/`%OUT_PATH%`/`%LOG_FILE%`/`%FRAMEWORK_PATH%` 由库脚本替换）：
  `KeepPublicApi=false` 全量改名（含 public，Unicode 混淆名）+ `HideStrings=true` 字符串加密 +
  `SkipEnums=true` + `ReuseNames=false`；宿主 exe + `Kaleidoscope.Core.dll` + `Kaleidoscope.Security.dll`
  3 模块同批混淆；Skip 契约：`AgingTestSystem.Models` / `Kaleidoscope.Models`（JSON 存盘 + DeviceConfig
  全属性字符串反射）、`PolicyGraph+LayoutFile`（PolicyLayout.json）、`UserManager+RememberedLogin`、
  `MesReporter+MesItem`（MES 离线队列）、`StationCacheEntry`（StationSettings.json）用
  `SkipType skipFields/skipProperties=true`；`WorkstationGridView`（`SkipType`+`SkipMethod SetDarkMode`）、
  `CommunicationTestForm`（嵌套 `CircleButton` 全名保留）保 ThemeManager 字符串反射。
- **发版脚本**：`obfuscated_release.ps1` 重写为融合库工具链：调 `Tools/obfuscate-host.ps1`
  （Obfuscar 2.2.50，缺工具自动下载缓存库 `Tools/obfuscar/`；字节视图断言敏感明文消失 /
  Models 契约保留 / 无 `KX_DEV_LICENSE`；Mapping.log 进归档不进包）→ 补拷未混淆第三方依赖 →
  调 `Tools/harden-release.ps1`（编 ReleaseGuard 版 `KxSecurityNative.dll` 覆盖 plain、native 明文扫描、
  对包顶层全部 dll/exe 生成并签名 `integrity.dat` 再复核；`exe.config` 不进清单以便现场改连接参数）→
  验收 → 归档。新增 `-KeyFile`（或环境变量 `KX_SIGN_KEY_FILE` / 已 gitignore 的
  `tools\LicenseIssuer\LicenseSignKey.dat`，私钥绝不入库/进包/进归档）。
- **验收重写**：`ObfuscationAcceptance.cs` 改为三模式：`jit`（3 模块全部方法 `PrepareMethod`，
  锁 `BAD_METHODS=0`）、`behavior`（包纪律 + Models JSON 契约 + DeviceConfig 反射全命中 +
  WorkstationGridView 全名/SetDarkMode + 策略导出/导入往返：按方法签名反射定位被改名类，
  `ToPolicyDict` 27 键→`WriteExportFile` 纯字典 JSON→`ReadImportFile` 读回一致→预置 A/C 值
  正确→脏 key 过滤→`ValidateValue` 导出值全过/非法枚举被拦，B7/B8）、`guard`（按序号调
  native `SelfCheck`：合法 `integrity.dat`=0、篡改受保护文件 1 字节=-6、还原=0；`AGING-`
  设备码/前缀/展示名/错码中文原因）。
  发版脚本另加 **Mock 数据冒烟**（副本 `UseMockCommunication=true` 启动 22s 验证 Mock 设备链路无崩溃）、
  定稿 `make-integrity -Verify` 复核与包纪律检查（无 pdb/Mapping/私钥/运行时 json）。
- **顶栏文本错乱修复**：125% DPI 下顶栏“当前项目/当前操作权限/通讯模块状态”里“烧屏测试”“操作员”
  被挤成两行叠字。根因：`Program.Main` 的 `Sunny.UI.UIStyles.DPIScale=true` 会在显示阶段把顶栏字体
  9pt→7.2pt，`LayoutHeaderColumns()` 按缩小后的字体重算列宽；但 `lblProjectPrefix`/`lblPermissionPrefix`
  的宽度仍在构造期按缩小前的 `PreferredWidth` 写死（82/113px），列内 Fill 文本只剩 48/32px
  （需要 57/44px）→ 换行。修法：删除构造期前缀宽赋值，前缀宽与列宽在 `LayoutHeaderColumns()` 内用
  同一次 `GetPreferredSize` 同口径一起落，并加 `OnShown` 幂等兜底重排；125% DPI 真窗 harness 量
  Bounds（前缀 65/89、项目名区 65≥57 余 8、角色区 56≥44 余 12）＋PrintWindow 截图确认一行完整。
- `.gitignore` 增 `tools/LicenseIssuer/LicenseSignKey.dat`、`*.plainkey` 私钥忽略；
  文档同步 `AGENTS.md`、`README.md`、`SKILL.md`、`docs/内部培训文档.md`、`docs/二次开发指导手册.md`
  及培训文档 PDF。

### 为什么

- 旧链路只混淆主 exe、库分层 dll 可读、Obfuscar 版本旧、无完整性自校验与反调试；新链路
  全量改名 + 字符串加密 + ReleaseGuard native（反调试 + `integrity.dat` 签名自校验）+ 3 模块同批，
  并复用库统一工具链避免每个宿主各写一套。

### 验证

- `build_and_test.ps1` 全量全绿：构建成功 + 真机冒烟 + 48 模块 **2692 断言 PASS**。
- `obfuscated_release.ps1 -AllowDirty -KeyFile ...` 全流程退出码 0：3 模块混淆断言 PASS；
  ReleaseGuard native 明文扫描 PASS；`integrity.dat` 12 个受保护文件签名+复核 PASS；
  JIT `BAD_METHODS=0 TOTAL_METHODS=5092`；behavior 12/12（含策略导出/导入往返 B7/B8）；guard 11/11；
  正常冒烟 22s + Mock 冒烟 22s 存活无 Crash；定稿 integrity 复核 PASS；包内无 pdb/Mapping/私钥。
- **混淆加固包 + Mock 数据 UI 端到端实测**（`UseMockCommunication=true`，1920×1030 真机走查）：
  启动水印"2.0.7 混淆版 64位进程"、首轮 Mock 采集在线 72/72（21ms）；
  操作员权限点参数设置被拦（权限提示中文正常）→ 用户权限切管理员登录正常；
  关于→设置表加载全部分类/键名/中文说明（DeviceConfig 反射正常）；公共参数窗、配方管理窗正常；
  工艺策略窗节点/连线渲染正常，点选"上电老化"展开高级设置（完成表达式/画面维度/画面字典）并保存
  （"已保存并即时生效"，`Projects\烧屏测试\Policy.json` + `CustomPolicy.json` 正确落盘）；
  关于→软件授权显示设备ID与设备码 `AGING-8FB153AB-2D9A5FBA-DA1F`，错码提示"激活码格式不正确…"；
  点选工位勾选联动开真空+上电（Mock IO 绿块+选中✓），启动确认后 16:38:46 启动 → 16:38:47 真空建立 →
  15s 后到点自动完成（TestLog 记"完成 待判定 老化时长到·待取料"）；第二次启动 2s 后点停止
  （TestLog 记"中止 手动停止（未到时中止，不计判定结果）"）；送风机 Mock 随老化自动定值启动/停止、
  温度读数实时变化；全程 AppLog/TestLog 写入正常、无 `Crash_*.log`；关闭设置窗/主窗正常退出。
- **策略导出/导入无混淆副作用实测**（混淆包程序集内反射调用）：导出文件为 27 键纯字典 JSON
  （无类型名/无原名痕迹），`ReadImportFile` 读回逐项一致；带脏 key 文件过滤后合法项保留；
  `ValidateValue` 对导出全量值全过、非法枚举值被拦；预置 A（压力报警=false/超时=0）与
  C（压力报警=true）值正确；`SaveCustom`/`LoadCustom` 槽往返正常。
- 顶栏修复验证：`build_and_test.ps1` 全量全绿（2692 断言 PASS，含真机冒烟）；修复后重新发混淆加固包
  （`obfuscated_release.ps1 -KeyFile ...`：JIT `BAD_METHODS=0 TOTAL_METHODS=5092`、behavior 12/12、
  guard 11/11、正常/Mock 冒烟通过）与调试包（`-DebugPackage`）；125% DPI 真机启动新混淆包实测
  顶栏三段一行完整（`当前项目：烧屏测试` / `当前操作权限: 操作员` / `通讯模块状态: 已连接`，
  控件宽 52/45/42 逻辑像素均 ≥ 文本所需，无换行）、无 Crash。
- 发版链踩坑修复：库 `Tools/make-integrity.ps1` 中文文件名验签切片 bug（见上）；宿主 csproj
  `BuildNativeSecurity` 目标从 `BeforeTargets="Build"` 改挂 `BeforeTargets="BeforeBuild"`（首次构建
  native 未产出时 CopyFilesToOutputDirectory 报 MSB3030 的隐患）。

## 2.2.0 — 软件授权切换 Kaleidoscope 授权核（KxSecurityNative.dll，2026-12-23）

> 本轮起因：公司统一授权体系已升级到 Kaleidoscope（V2.10.10，验签/指纹/挑战/防回拨全部下沉
> x64 原生库 `KxSecurityNative.dll`），旧 HJVision 同源 MD5+RunHash 方案已停用。按"一次改成最终形态"
> 原则整轮替换，不保留新旧兼容分支；优化点是校验逻辑不再暴露在托管代码里、跨产品激活码会被拒并
> 提示所属产品、激活窗错误原因直接可见。

### 一、接入子模块与原生授权核

- **git submodule `ThirdParty/kaleidoscope`**（`3484e6b` 基线 + 库内产品表登记 `AgingTestSystem`，见下五）：
  csproj 以 ProjectReference 引用 `Kaleidoscope.Core` / `Kaleidoscope.Security`；库内除产品表外保持上游原样。
- **原生库 `KxSecurityNative.dll`（x64）**：源码副本放本仓库 `native/KxSecurityNative/`，
  在 `kx_security.cpp` 产品表登记本产品（产品 ID `0x4154` = ASCII `'A''T'`、设备码前缀 `AGING`、
  展示名 `AgingTestSystem`）；新增 `scripts/build-native.ps1`（UTF-8 BOM），csproj 增加
  `BuildNativeSecurity` 目标在构建前自动编译，Content 把 DLL 拷到输出目录。
- **`Prefer32Bit=false`**：原生库是 x64，主程序必须按 64 位进程运行才加载得了（AnyCPU 在 64 位
  Windows 下跑 64 位进程）。

### 二、授权接线层与激活窗

- **`Services/SoftwareActivation.cs` 重写为唯一接线层**：`Setup()` 幂等注入产品 ID 与注册表根
  `Software\AgingTestSystem\License`；状态文件沿用缺省 `exe\MainSetting\LicenseState.ini`
  （激活记录 + 防回拨水位）；判定全走 `LicenseGate`（Refresh/IsProductionAllowed/TryActivate/
  NewChallenge/TryGetFingerprint/ClearActivation），宿主只做文案与边沿事件，不复制校验逻辑。
- **设备码/激活码新口径**：设备码 `AGING-<指纹8hex>-<挑战8hex>-<校验4hex>`（28 字符）；
  激活码 Base32Crockford(payload 16B + ECDSA P-256 签名 64B) 128 字符、5 字符 `-` 分组，
  粘贴自动忽略分隔符/空白/大小写；payload 带产品 ID（跨产品码提示所属产品并拒绝）、
  永久（`0x50`）/试用（`0x54`，带天数）类型。设备码经 `TryBuildDeviceCode` 统一 try/catch 转中文错误。
- **`Dialogs/SoftActivation.cs`**：状态行显示激活状态/剩余天数/到期日/中文原因；错码不再静默，
  直接显示厂商中文原因（格式不对/产品不符/已失效/存储异常）；空码提示"请先粘贴激活码"；
  长文案自动换行（`MaximumSize` 限宽），不压下方组框；激活成功置 `ActivatedSuccessfully`，
  主窗关窗后重查即时解灰。设备ID 显示仍走 `GetCpuSerialNumber`。
- **主窗**：`hashTimer` 改名 `licenseTimer`（Designer/resx 同步），启动调 `Setup()`+`Refresh()`，
  每小时巡检只置灰"用户权限"入口并提示，不阻断启动与生产；付费即恢复纯函数
  `ShouldRestoreUserPermission`（仅永久/试用中为真）。

### 三、旧授权体系连根清理（不保留兼容分支）

- 删除 `tools/auto_activate.bat/.ps1/.py`（旧 HJVision 一键激活脚本，MD5 公开可自算已不符合新体系）；
- `SoftwareActivation` 删除全部旧 API（`Encrypt`/`VerifyActivationCode`/`FindSlot`/`ComputeStatus`/
  `EnsureIniTemplate`/`ReadRunHash*`/`Write*`/`DeviceCode`/`DeviceIdCode`/`StatusText` 与嵌套类型
  `ActivationKind`/`ActivationStatus`），回归加"旧API已删"反向锁防复活；
- `.gitignore` 的 `MainSetting.ini` 改为 `MainSetting/`（新状态文件在目录内）；`Program.cs` 注释同步。

### 四、回归与发布脚本同步

- `TestRunner.cs` 的 `SoftActivation` 模块按新口径整段重写（产品身份常量、Setup 幂等、付费即恢复、
  设备码三段/同档恒定/与 `BuildDeviceCode` 关系式、未激活文案、错码/空码/伪造 128 位码拒绝、
  脏 ini 不放行、ClearActivation 回未激活、状态边沿事件防重入、激活窗构造与限宽换行、旧 API 反向锁）；
  隔离用 `LicenseGate.StateIniPathOverride`/`RegRootOverride` 临时路径 + `KX_DEV_LICENSE=0`
  关 Debug 90 天兜底，finally 还原，不碰真实状态文件与 HKCU。
- `ObfuscationAcceptance.cs` A10 改验"设备码可生成（AGING- 前缀）+ 错码被拒"；`run_unit_tests.ps1`
  的 csc 补引用 `Kaleidoscope.Security.dll`/`Kaleidoscope.Core.dll`；`obfuscated_release.ps1` 打包
  排除 `MainSetting` 目录并更新部署说明；`get_affected_modules.ps1` 登记 `native/`/`scripts/build-native.ps1`。
- 文档同步：`AGENTS.md` 软件授权铁律整节重写，`README.md`、三份培训文档、二次开发手册、SKILL 覆盖表同步。

### 五、签发端支持（子模块产品表登记 AgingTestSystem）

- 子模块 `Kaleidoscope/Security/LicenseCodec.Full.cs` 补产品身份 `ProductAgingTestSystem = 0x4154`
  （ASCII `'A''T'`）、设备码前缀 `AGING-`、展示名 `AgingTestSystem`，`GetDeviceCodePrefix`/
  `GetProductName`/`TryParseDeviceCode` 三处同步；`LicenseCodec.cs`（主库薄封装）补同名常量；
  `LicenseIssuerCore` 设备码格式错误提示补 `RFID-`/`AGING-`，`IssuerForm` 解析失败示例改通用写法；
  子模块 `README.md` 产品登记表与 `CHANGELOG.md`（V2.10.11）同步。
- 宿主 `SoftwareActivation.ProductId`/`DeviceCodePrefix` 改为直接引用库常量（单一事实源，不再手写数字/前缀）。
- 签发工具 `Tools/LicenseIssuer` 构建通过；临时密钥对端到端验证通过：`AGING-` 设备码解析 →
  payload 产品 ID `0x4154` → 永久/试用签发出码（临时公钥验签通过、真实公钥拒绝临时密钥码）。
  签发私钥 `LicenseSignKey.dat` 绝不入库。

### 六、验证

- `build_and_test.ps1` 全量全绿：构建成功 + 真机冒烟 + 48 模块 2692 断言 PASS；
- 子模块 `Kaleidoscope.Security` / `LicenseIssuer` 工程构建通过；
- 激活窗真窗 harness 验证：几何无重叠/无溢出，状态行两行高 32px 不压组框，错码/空码中文提示正常。

## 2.1.3 — IO 写失败契约整改（"假完成"安全事故）＋ 工位设置落盘/回灌

> 本轮起因：一次"按客户 Excel 逐条核对需求"的自查。需求本身都已实现，
> 但深挖代码时发现**写 IO 的失败判定在生产里是死代码**——
> 耦合器掉线时软件会记"PASS 完成"而硬件还带电、阀还开着，现场无任何痕迹。

### 一、IO 写失败契约：`IIoController.WriteOutput/WriteOutputs` 由 `void` 改为返回 `bool`

- **根因**：生产实现（`ModbusTcpIoController`）在未连接/读写异常时**吞掉异常**
  （只"标记断开 + OnError 事件"），而接口返回 `void`、上层只能用 `try/catch` 判失败
  → **catch 永远不触发**，写失败一律被当成写成功。
- **受害路径（全部已修）**：
  | 路径 | 改前的实际行为 |
  | --- | --- |
  | 到期完成下发 | 批量写检测到失败 → 单点重试"写完就当成功" → **记 PASS 完成、清状态机、上报 MES，硬件还带电** |
  | 启动上电 | 写失败不回滚 → **从未通电的台跑满烧屏时长、到时判 PASS**（假合格流出） |
  | 老化中上电 | 同上 |
  | 停止/复位/急停/放弃恢复 | 写失败也清状态 → **"软件以为停了、硬件阀电还开着"** |
  | 报警联动 | 失败分支永不触发 → 无痕 |
  | 勾选联动 | 失败分支永不触发 → **勾选静默无效，界面还显示"已应用"** |
- **改法**：接口改返回 `bool`（旧调用点忽略返回值即可编译，零改动），
  实现如实返回成功/失败；上层统一按返回值判定。
  "先写后清"的判定收敛到唯一出口 `DeviceManager.WriteOffValveAndPower`
  （分组批量写 → 失败点单点重试一次 → 逐台成功标志），完成路径与停止路径共用。
- **勾选联动同时改走分组批量写**（`WriteOutputsGrouped`）：一行 8 台从 32 次串行往返
  降到 2~4 次（原来在 UI 线程同步执行，点一下勾选卡住界面几百毫秒），且失败可逐点判定。

### 二、回归替身与生产语义对齐（原来那条"不假完成"的锁是假绿）

- 回归里的 `FakeIoController` 以前"写失败就抛异常"，而生产实现从不抛
  → "写失败台保持在测（不假完成）"这条断言**只在测试里成立，生产里是红的**。
- 现在 Fake 增加 `SetFailOnWrite`（生产语义：不抛、返回 false）与
  `SetFailOnWriteFor(点号)`（只让某一路失败），所有"写失败"用例改用生产语义注入。

### 三、其它修掉的问题

- **预上电台面板"延时时间"框显示的是配方延时设定值**（如 00:00:30），
  而这台的延时实际一秒都没等 → `ComputeRemainingDelaySeconds` 增加"已进入老化计时"参数，
  此时返回 0（面板显示 00:00:00）。
- **取消勾选冲突弹窗路径漏了勾选回滚**：弹窗期间恰好在测被跳过/断电失败的台，
  勾选留在取消态 → 【停止运行】停不到它们 → 流程断掉。现在与正常路径口径一致。
- **启动失败回滚没恢复"已上电"标记**：预上电台上电写失败后标记被消费成 false，
  而物理上电还通着 → 下次启动会带着电干等延时。现在回滚时恢复标记。
- **已在测的台禁止重复启动**：重复点【启动运行】会把相位与计时起点重置
  （烧屏倒计时从头重算），而屏幕全程没断 → 记录的烧屏时长与实际点亮时长脱节。
  现在拒绝并提示"请先【停止运行】再启动"。
- **启动确认框补充预上电台说明**：否则操作员按"到位+延时到才上电"理解，
  看到台已在计时却没到延时，以为软件错了。

### 四、工位设置落盘 + 启动回灌（客户需求 2.2 的现场可靠性）

- **问题**：分组/批量设置以前只改内存（落盘口只在单工位设置窗里）→ 重启或切项目后
  "1-10 工位 4H、11-20 工位 8H"**静默失效**（面板回到全局默认，无任何报错）；
  单工位设置窗保存的设置同样"只在下次打开该窗时看得到"，面板与启动用的却是全局默认。
- **改法**：① 分组/批量下发即落盘（项目目录 `StationSettings.json`，一次写盘）；
  ② 启动与切项目时把工位设置**回灌**到内存（`LoadStationSettingsFromCache`）；
  ③ 工位设置窗回填改为**内存优先、缓存兜底**（消除两份事实源，
  避免内存里刚绑定/刚下发的值被磁盘旧值盖住）。

### 五、界面与文案小修

- 分组批量设置窗结果区 36px→56px、文案压到两行 + 在测提示独立成行（原来 5 行塞进 36px，关键提示被裁掉）。
- 分组窗"配方烧屏时间为 0"显示"走全局时长"（原先写"不限时长"，与实际执行不符）。
- 台号范围解析支持顿号、`1~10`、以及 `1 - 10`（带空格的减号）。
- 分组校验报错改用**界面行号**（跳空行后组号不再重排），未选配方时明确说"还没选配方"。

### 六、勾选联动已上电的台纳入快照（与在测台口径统一）

- **问题**：勾选联动的台在"上料后产品测试"阶段就通了电、开着真空，但**还没进老化流程**
  → 以前不在快照里 → 软件重启后这台没人管：真空还吸着、电还通着，而界面显示"空闲"
  （软硬分叉；在测台有断电恢复兜底，勾选未启动的台没有）。
- **改法**：`TestSession` 增加 `PrePowered`（只记台号）；勾选/取消时随在测任务一起落盘；
  重启后走**同一段**恢复流程：
  - 恢复 → 重新开真空+上电，并恢复"已上电"标记（之后点【开始运行】仍是直接起算烧屏倒计时，
    与中断前语义一致）；**不进入老化计时**（它本来就没开始烧屏）。
  - 放弃 → 关阀断电并清标记（不能留着带电）。
  恢复提示文案把两类台分开说清（"老化测试未完成" vs "勾选联动通着电尚未开始烧屏"）。

### 七、三条口径澄清（与客户确认后写进文档）

- **"电源关闭后重新开启"＝ 要"烧屏计时起点明确"**：客户原话"点开始作业后，工位真空不要关闭，
  电源关闭后重新开启，并开始烧屏倒计时"，并明确"重新开电是为了便于软件开始计时，
  点击开始可以直接计时也可以" → 当前实现（真空不关、电不重启、计时起点＝点开始那一刻）
  **就是客户认可的等价方案**，且不折腾硬件（不闪一下、不跳计数器、不白等）。
  副作用知悉：勾选联动通电早于"点开始"，所以**物理点亮时长 > 记录的烧屏时长**（偏保守，多烧，安全方向）。
- **"有未复位报警的工位"＝ 这台还在工作**（只是异常待人工确认）→ 温控必须保持，
  否则炉子失冷会把单台故障扩大成过温事故。客户 Excel 那句"所有工位全部烧屏结束就关温控"
  理解为"无异常待确认的前提下"。
- **预上电台不检查"真空建立"前置**（客户要求真空与载台电同时开启，必然如此）：
  客户知情并确认。老化期内失压仍照常报警断电；仅启动宽限窗口（默认 15s）内存在
  "账面在烧、实际未吸附"的短暂状态。

### 验证

- 全量回归 2679 断言 0 失败（新增：联动台进快照/取消即移除/重启恢复重新开阀上电/标记恢复/放弃关阀断电 10 条；
  启动上电失败回滚 3 条、勾选写失败不记已上电标记 2 条、
  预上电台相位断言 1 条、延时倒计时口径 3 条、工位设置落盘/回灌 7 条、
  配置项反向锁加强 2 条；原"写失败"用例全部改为生产语义注入）。
- 终结器审计 HIGH=0。

## 2.1.2 — 纠正"重新开电"的理解：删掉物理断电重启与"重上电间隔"配置项

> 客户口径复核（2026-12）：Excel 里那句"点【开始作业】时工位真空不关闭、**电源关闭后重新开启**，
> 并开始烧屏倒计时"——客户要的是"**软件有一个明确的计时起点**"，
> **不是**要求物理上真的断电再上电。真断电只会让工件闪一下、计数器跳变，还白等一段时间。

### 改动范围

- **预上电台（勾选联动已通电的台）点【启动运行】→ 直接开始烧屏倒计时**：
  真空阀保持开启、电保持通电（不折腾硬件），计时起点＝点开始那一刻。
  未勾选的台照旧走原流程（延时>0 先开阀等真空+延时，到点再上电起算）。
  面板延时框显示 `00:00:00`（实际没等延时，不显示一个不存在的等待）。
- **删掉"重上电间隔"配置项（`PowerCycleIntervalMs`）**：那是把客户那句"重新开电"误解成
  "要物理断电重启"之后**自己派生出来的伪需求参数**——它派生出来的"实际延时 = max(配方延时, 重上电间隔)"
  还让机器配置压过了工艺值。随它一起删掉的还有：物理断电重启逻辑、"启动断电"事件分支、
  等效延时口径。配置项、设备属性、App.config、设置表（说明/数值项/校验分支/分类）全部清干净，
  回归留了一条"该配置项已删除"的反向锁（防以后又被顺手加回来）。
- **IO 批量下发失败退回逐台重试（恢复细粒度失败语义）**：
  2.1.1 的批量写把失败粒度从"逐台"放宽成了"按寄存器"（同一寄存器一台写失败会连累同组其它台）。
  这属于性能优化**偷偷放宽语义**——现场出现过个别气压表掉线的情况，
  同样的场景下"误判一批台没断电"是不可接受的。
  现在改成：批量写是**快路径**，失败的点**逐台单点重试一次**，
  最终判定粒度还原成"一台失败不连累别人"。代价只出现在异常路径（正常路径 0 额外请求）。
- **破空口径澄清**：本项目现场**没有破空阀**（`VentValveEnabled=false`、`VentValveDoPoint=0`、
  完成动作 `PowerOffOnly`）——"破空"就是**关真空**实现的，
  所以到时关对应工位不会牵连其它工位（不存在公共破空阀放气影响同管路其它台的问题）。

### 验证

- 全量回归 2646 断言 0 失败：S22 改写为"预上电台点开始不物理断电、直接进老化计时、
  烧屏倒计时已起算、延时倒计时为 0"；新增"重上电间隔配置项已删除"反向锁 2 条；
  删掉原"重上电间隔"数值校验 6 条。
- IO 批量失败逐台重试：回归仍锁"写失败后台保持在测（不假完成）""输出保持原状"，
  失败粒度回到逐台（一台失败不连累同寄存器其它台）。

## 2.1.1 — 分组批量设时长 ＋ 到期工位批量下发（客户"不要全部一起关"）

> 客户 Excel《Burn in 新设备相关问题汇总》里的第 2 条："程序倒计时设定只控制对应工位，
> 设定到时间后只关闭对应的工位。如：设定 1-10 工位 4H 结束烧屏，11-20 工位 8H 结束烧屏，
> 4H 后关闭 1-10 工位，不能关闭 11-20，不能影响其他工位烧屏。"
> 客户补充说明：现场实际测试会把所有工位一起关，但**程序必须保证"关一部分不牵连另一部分"**。

### 改动范围

- **逐台到时只关对应工位（原本就满足，本次补回归锁死）**：老化时长按**每台自己的配方烧屏时间**
  在启动瞬间定格（`_sessionDurationSecs[idx]`），到时逐台判定、逐台写输出（只写该台的真空阀与载台电），
  **全程没有全局 StopAll**；风机按"任一台仍在测"保持送风。
  新增回归 S27（1号烧屏 3 秒 / 2号烧屏 30 秒 → 1号到点后断言 2号仍在烧屏、仍通电、仍开着真空阀、
  倒计时未归零），把这条客户口径锁死防回退。
- **分组批量设置配方（新增）**：新窗 `Dialogs/GroupBatchRecipeForm`（入口：主界面
  【批量设置配方】窗内的【分组设置…】按钮）——每行一组＝"台号范围（1-10）＋ 配方（从配方库里选）"，
  点【应用】一次性下发多组。解决现场在 72 格触摸屏上手工框选 20 个格子又慢又易漏的问题，
  也让"1-10 用 4H 配方、11-20 用 8H 配方"一次下发完成。**各组按各自的烧屏时长分别到时、
  只关自己那组**（不是一起关）。
  - 范围解析抽纯函数 `StationRangeParser.TryParse`（支持 `1-10`、`1,3,5`、`1-10,20-30`；
    越界/格式错/空值一律拦下并给可展示的原因）。
  - "先全校验再下发"抽纯函数 `GroupRecipePlanner.TryBuild`（三层校验：范围格式与越界、
    配方是否在库里、跨组台号是否重复）；**要么给一份完整可执行的计划，要么一条都不下发**——
    半途失败会留下"一半改了、一半没改"的现场配置，比直接不生效更难查。
  - 配方名一律走下拉选择，不许手输（手输错名会静默回退全局配置＝串配方，V1.88.13 踩过的坑）。
  - 下发走 `DeviceManager.ApplyStationRecipes`（与【批量设置配方】窗同一口径：
    配方名＋负压阈值＋显示模式＋延时＋烧屏时间）。
- **到期工位批量下发 IO（性能）**：原来每台完成时各写 2 个输出点，每个点都是"读一次寄存器 →
  改 1 个 bit → 写一次"＝4 个 Modbus 往返；**72 台同时到点＝288 个串行请求**，
  而采集周期只有 1 秒 → 那一轮采集被拖长、界面刷新滞后。
  现在按物理寄存器分组（每寄存器 16 路）统一下发：**同一寄存器只读一次 → 改完所有目标 bit → 写一次**，
  72 台同时到点降到 10 个寄存器＝**20 个请求**。
  - 安全性不变：仍是读-改-写（不误伤同寄存器的其它通道），整个读-改-写在同一把锁内完成
    （与并发写如停止/急停/报警不会互相丢位）；备用通道映射照旧跟随。
  - 失败粒度按寄存器：某寄存器读写失败 → 该寄存器内的台全部判失败（保持在测、下轮继续尝试）。
    现场写失败基本是耦合器掉线（整片都失败），按寄存器连累是合理的；宁可多留几台下轮重试，
    也不能出现"软件以为关了、硬件还开着"的软硬分叉。
  - "先写后清"口径不变：写成功的台才清状态机、才记完成事件；写失败的台仍在测、面板照旧显示测试中
    （"没完成"看得见，比"假完成"安全）。

### 验证

- 全量回归 2653 断言 0 失败：新增 26 条（范围解析 9 条边界、分组计划校验 6 条、分组窗构造与几何 6 条、
  分组下发端到端 5 条）+ IO 批量下发 4 条（含"完成路径确实走批量口"的防回退断言）。
- 真窗 harness 验证几何：分组窗客户区 660×430（说明行 47 / 表格 75 / 结果行 322 / 按钮行 364），
  内容不溢出、不压自绘标题、按钮互不重叠；批量窗新增【分组设置…】按钮 (10,24,130×30)，
  与【加入队列】(150,10)、【关闭窗口】(150,46) 均不重叠；截图目检正常。

## 2.1.0 — 勾选联动开真空+电源 ＋ 面板改倒计时显示（客户需求）

> ⚠ 本小节里的"开始作业时预上电台的电源重启（断电→等间隔→重新上电）"做法
> **已在 2.1.2 修订并删除**（那是把客户"重新开电是为了有明确计时起点"误解成物理动作），
> 现行为＝已通电的台点【启动运行】直接起算烧屏倒计时。详见 2.1.2。
>
> 客户《Burn in 新设备相关问题汇总-欣隆》两条整改：
> ① 勾选左侧工位后工位自动打开真空+电源（用于产品测试）；点【开始作业】时
> 工位真空不关闭、电源关闭后重新开启，并开始烧屏倒计时；取消勾选就关电关气。
> ② 面板时间由设定值改成倒计时显示（延时时间与烧屏时间都改成倒计时模式）。

### 改动范围

- **勾选联动（新功能）**：主界面工位网格勾上/取消勾选某台工位时，自动下发 IO
  —— 勾选＝开真空电磁阀 ＋ 载台电源（供上料后通电检查产品）；
  取消勾选＝关真空阀 ＋ 断载台电（客户确认口径"取消就关电关气"）。
  单台点选与整行全选两条交互路径都联动（网格是唯一知道"哪几台状态变了"的地方，
  由它抛 `OnSelectionChanged` 事件，主窗体转 `DeviceManager.ApplySelectionPower` 写 IO）。
  判定收在纯函数 `AgingSequencer.ResolveSelectionPowerAction`（回归可断言）。
- **开始作业时预上电台的电源重启**：勾选联动已通上电的工位，点【开始作业】时
  先断电，等"重上电间隔"到点后重新上电并从那一刻起算烧屏倒计时——
  物理烧屏起点与面板倒计时严格对齐；**真空阀全程保持开启**（客户明确"工位真空不关闭"）。
  重上电间隔与配方延时取大（两个条件都满足才上电）。间隔配 0 ＝ 点开始直接开始计时
  （客户确认的等价方案，此时走既有"阀电同开直接计时"路径，行为与改动前一致）。
- **面板改倒计时显示**：工位面板"延时时间""烧屏时间"两个框由显示设定值改为显示
  **剩余时间倒计时**（04:00:00 → 03:49:22 这样逐秒递减）。倒计时由 DeviceManager
  在采集循环里按定格参数算好下发（`BurnInRemainingSeconds` / `DelayRemainingSeconds`，
  -1 ＝ 无倒计时，面板回退显示设定值，空闲工位仍能看到"这台配了多久烧屏"）。
  计算口径收在纯函数 `AgingSequencer.ComputeRemainingBurnInSeconds` /
  `ComputeRemainingDelaySeconds`，与"到时自动完成"用的是同一份定格参数。
- **两个可配置项（跟机器 App.config，系统设置可改，缺省按客户当前要求预置）**：
  `SelectAutoVacuumPower`（勾选联动开关，缺省 true）、
  `PowerCycleIntervalMs`（重上电间隔毫秒，缺省 1000；0 ＝ 直接计时）。
- **勾选联动的现场反馈（防客户误判成 bug）**：联动不生效时（台在烧屏被保护 /
  联动开关被关 / 输出下发失败），界面必须让操作员一眼看出"是哪台、为什么"，
  否则"点了没反应"会被当成软件坏了报回来：
  - **工位面板画高亮描边**：琥珀色＝台在烧屏中（保护性跳过，没断电），
    红色＝输出下发失败（硬件状态未变，要查耦合器）。画在面板内沿 1px 处
    （外沿会与邻格描边连成一片看不出是哪台），3px 固定物理像素不随缩放变小，
    5 秒后自动消失（由采集刷新 1Hz 重绘时擦除，不额外挂定时器）。
  - **状态栏最前显示一句话提示**（6 秒后自动清除）：写清哪几台、为什么、
    **接下来怎么办**。不弹模态框：勾选是高频动作，弹框会挡住整屏工位区。
  - **取消勾选且里面有正在烧屏的台 → 弹决策窗让操作员自己选**
    （`Dialogs/SelectionCancelConflictForm`）：
    - 【跳过烧屏台】：这几台保持原样（继续烧屏、保持勾选、不断电），
      其余被取消的台照常关气断电；
    - 【全部断电关气】：这几台停止烧屏并关气断电（本次不判完成，事件记"中止"）。
    **默认焦点落在"跳过"上**（顺手回车不会中断正在烧的屏），
    **关窗＝跳过**（不替操作员做危险决定）。
    选"跳过"或断电失败时，那几台的勾选框回滚成"仍勾选"——
    既让操作员看得出这台没被取消，也保住【停止运行】（作用于选中台）这条停止路径。
  - **执行侧逐台回报结果**（`DeviceManager.SelectionPowerResult`：已应用 /
    在测跳过 / 开关关闭跳过 / 下发失败；取消勾选另有 `SelectionCancelResult`：
    已停止 / 保持原样 / 断电失败 / 其余台已断电），界面据此分别高亮与提示，
    文案与判定口径收在纯函数 `AgingSequencer.BuildSelectionPowerHint` /
    `BuildSelectionCancelConflictHint`。
  - **【2.1.2 修订】预上电台点【启动运行】＝直接开始烧屏倒计时**：
    客户那句"电源关闭后重新开启，并开始烧屏倒计时"要的是"**软件有明确的计时起点**"，
    **不是**要物理上断电再上电。实现改成：真空阀保持开、电保持通电、计时起点＝点开始那一刻；
    未勾选的台照旧走原流程（延时>0 先开阀等真空+延时，到点再上电起算）。
    **顺带删掉"重上电间隔"配置项**（`PowerCycleIntervalMs`）——那是把需求误解成物理动作后
    自己派生出来的伪参数，还让机器配置压过了工艺值（实际延时=max(配方延时, 间隔)）。
    删干净：配置项/设备属性/App.config/设置表（说明+数值项+校验分支+分类）全清，
    回归留反向锁防复活。
  - **【2.1.2 新增】IO 批量下发失败必须逐台重试（性能优化不得放宽语义）**：
    批量写只是**快路径**，失败点要**单点重试一次**，最终失败粒度还原成"逐台"。
    批量把粒度放宽成"按寄存器"（同寄存器一台失败连累一组）= 偷偷放宽语义，
    现场出现过个别设备掉线，这种连累不可接受。代价只在异常路径（正常路径 0 额外请求）。
  - **【2.1.2 澄清】本项目现场没有破空阀**：`VentValveEnabled=false`、`VentValveDoPoint=0`、
    完成动作 `PowerOffOnly` ——"破空"就是**关真空**实现的，
    所以到时关对应工位不会牵连同管路其它台（不存在公共破空阀放气的问题）。

### 为什么这么改

- **勾选联动做成独立开关而不是写死**：它会真的给载台带电，属会动硬件的行为，
  不同产线习惯不同（有的产线只想用勾选做批量选择），现场需能自行关掉。
- **已在老化计时中的台不受联动影响**：取消勾选若照常断电，等于把正在烧的屏中途断电
  ——那是事故而不是"取消勾选"。但也不能静默跳过（会被当成软件没反应），
  所以这两种后果由操作员在弹窗里自己选：跳过（保护在烧的屏）或全部断电关气。
- **"直接断电关气"必须连老化状态机一起停**：只写 IO 会留下软硬分叉——
  软件还认为这台在烧屏（还在计时、到时还会判完成），硬件却已断电。
  所以走 `DeviceManager.StopTesting`（先写 IO、成功才清状态机，
  写失败则台仍显示在测、操作员看得见"没停掉"）。
- **倒计时在 DeviceManager 侧算而不是面板自己算**：面板拿不到老化状态机的定格参数
  （起点时刻/总时长），自己算必然与"到时自动完成"分叉；由执行侧算好下发，两边永远一致。
- **每工位独立时长、到时只关对应工位**、**温控随在测工位开/关**这两条客户诉求，
  现有实现本就满足（`_sessionDurationSecs` 逐台定格 ＋ 逐台判定完成；
  `UpdateFanLifecycle` 按"任一台在测"保持送风机），本次补回归用例锁住防回退。
- **跳过必须说清"为什么 + 接下来怎么办"**：同一个"没反应"背后有两种完全不同的原因——
  台在烧屏（保护性跳过，安全）与联动开关被关（配置性跳过，人为），
  提示文案必须分别说清；而且提示里要给出正确操作路径，
  否则操作员只会反复点同一个按钮（越点越以为坏了）。
- **跳过与失败要分开报**：跳过＝保护性不动（琥珀），失败＝该动没动成功（红）。
  两类混在一起报，操作员会去重启软件而不是查耦合器。
- **危险决策必须让操作员自己选，且默认落在安全项**：系统 MessageBox 的"是/否"
  分不清后果、默认按钮还落在"是"上（顺手回车就停掉正在烧的屏），
  所以自建决策窗、两个按钮各写后果、默认焦点给"跳过"、关窗也按"跳过"处理。

### 验证

- 全量回归 2615 断言全绿：新增 `DeviceManagerSelectionLink` 模块（S20 勾选开/关、
  S21 在测台取消勾选不断电、S22 预上电台断电→等效延时→重新上电、S23 间隔 0 直接计时、
  S24 倒计时下发与递减、S25 勾选联动逐台回报：已应用/在测跳过/开关关闭/下发失败、
  S26 取消勾选冲突：冲突判定/跳过保持原样/全部断电关气含状态机退出/断电失败仍显示在测/
  开关关闭不报冲突）＋ `AgingSequencer` 模块 42 条纯函数边界断言
  （倒计时格式/剩余秒数/时钟回拨/不限时长/在测台跳过/开关关闭跳过/提示文案/台号口径/
  冲突交集/高亮落位）＋ 决策窗 10 条构造断言（缩放口径/安全默认/控件齐全/台号可见/
  默认按钮=跳过/内容不溢出/不压标题/两按钮不重叠）。
- 设置表配置项同步：`_boolKeys` 21→22 项（含新键）、`PowerCycleIntervalMs` 数值校验
  （0~600000 毫秒，负数/非整数/超上限拦截）、分类与说明同步。
- 真窗 harness 验证面板渲染与交互：老化中工位烧屏框显示 `04:49:22`、延时框显示 `00:00:12`；
  空闲工位回退显示设定值 `08:00:00`；点选工位抛 `ids=1 selected=True`、
  再点 `selected=False`，选中集同步；离屏整幅渲染截图核对无裁剪。
- 真窗 harness 验证高亮反馈（像素扫描非肉眼）：台2 琥珀描边 2064 像素、
  命中起点 (211,2) 正是台2 面板左上角；台3 红色描边 2064 像素、
  命中起点 (420,2) 正是台3 面板左上角；高亮到期后台1 像素数 0（自动消失）；
  模拟主窗体回滚链路：点台2→回滚→选中集仍含 2（【停止运行】仍停得到它）。
- 真窗 harness 验证决策窗：`AutoScaleMode=None`、客户区 520×212、
  默认 Choice=SkipInTest、`AcceptButton=跳过烧屏台`、真窗打开后 `ActiveControl=_btnSkip`
  （焦点在安全项）、点【全部断电关气】→ StopAll、点【跳过】→ SkipInTest、
  直接关窗 → SkipInTest（不替操作员做危险决定）、主题 `ThemeManager.ApplyTo` 不抛；
  截图目检：标题/台号（3号、7号橙色加粗）/两个选项说明/蓝橙两按钮均正常不裁剪。
- 顺手修掉一条偶发红用例（与本次功能无关但已暴露）：
  `[大扫荡][认领] 首判认领` 原先把 ResumeCollect 放在断言之前，
  采集线程会把构造出的 Completed 态刷回 Idle 导致随机失败；改为整段用例都在暂停采集下跑。

## 2.0.9 — 报警蜂鸣器分成两路：超温/真空各接各的（客户需求）

> 客户现场把超温蜂鸣器与真空报警蜂鸣器接成了两个独立蜂鸣器硬件，要求
> "超温只触发超温那个、真空只触发真空那个"；原先两路源合并鸣响单一蜂鸣器
> （合并判定还带着"先解除一路会把另一路压静"的口径）不再满足需求。

### 改动范围

- **真空新增独立蜂鸣器两 key**：点位 `VacuumBuzzerDoPoint`（默认 0=未接，
  本机接线事实跟机器 exe.config，不进 PolicyKeys；系统设置"老化测试业务"下拉
  选空余预留输出点，与破空阀/超温路互剔对方已配点，两行选中即排除）＋
  方式 `VacuumBuzzerMode`（Level 持续响（默认）/Pulse 短鸣/Intermittent 断续，
  跟项目 Policy.json，进 PolicyKeys+EnumOptions+策略窗报警节点高级层）。
  超温沿用 `FanBuzzerDoPoint`/`FanBuzzerMode`（key 名不动，注释收窄为超温路，
  老配置平滑过渡零迁移）。
- **判定拆开（AgingSequencer 唯一口）**：废两路源合并的 `ShouldAlarmBuzzer`，
  新增 `ShouldVacuumBuzzerAlarm(真空报警在, 真空蜂鸣开关, 全关压制)`；
  `ShouldHoldAlarmBuzzer` 去掉真空参数（温度未知保持只为超温路服务）。
  新增纯函数 `ValidateBuzzerPointsCollision`：两路配同一点保存即拦
  （同点两路互踢——先响的一路会被另一路的关断动作压掉）。保存侧
  `CheckPolicyCombination` 两路各自过工位区间碰撞校验（报错点名
  "超温蜂鸣器"/"真空蜂鸣器"）＋互撞校验。
- **执行侧两路同构驱动**：`MainForm` 抽私有嵌套类 `AlarmBuzzerChannel`
  （边沿锁/方式轮转/Pulse 定长/未连接重试/收尾一套承载），`_fanBuzzer`/
  `_vacuumBuzzer` 两份实例，判定与日志全部同构不许各写一份；两路各自启动、
  各自停止——先解除的那一路先停，不再互等互压。点位 0 的路触发时记一次性
  "未接"提示（接线后在系统设置选点位即响）；IO 未连接待触发的路记
  "连接后自动重试"，重连边沿自动补一轮。
- **点池唯一口扩展**：`IoRemapCatalog.BuildSpareDoTargets` 追加
  `params int[] moreExcludedIoIds`，预留输出点可多剔除任意已占点
  （两行蜂鸣器下拉与破空阀共用，不再各写一份剔除逻辑）。

### 为什么这么改

- 超温与真空是两类事故音源：超温＝炉子过热（送风机联动的事故）、
  真空＝治具失效（产品处理的事故），现场分两个蜂鸣器接管后，值班员
  听声即可分辨事故类别；合并判定"先解除一路静音另一路"的老账也一并了结。

### 验证

- 全量回归 2513 断言全绿：新增 `ShouldVacuumBuzzerAlarm` 四条（源在/源无/
  开关关/全关压制）、互撞校验五条（0 未接/一路未接/异点/同点/文案点两路名）、
  真空两 key 的 ValidateValue（0/225/负/超界、三档枚举+小写+脏值）、
  CreateValueCell（同池 16 项、两路互剔 15 项、撞点兜底回显、null 兜底）、
  数字键表退出锁、缺省锁（0/Level）、分层计数 15/11 与"真空蜂鸣方式定位
  报警联动"同步更新；构建+冒烟通过。
- [2026-10-31 追记] README 门户化重写：对齐 CureLine 门户风格整体重构（用户点名
  "图文并茂、只做介绍门户"）——居中头部＋徽章＋界面速览（19 张截图两列表）＋核心能力＋
  快速开始＋账号权限＋设备协议＋架构 mermaid 图＋文档导航＋运维速记，全文 118 行；
  原大而全内容（逐项配置表 / 目录职责表 / 排障坑点清单）由 `docs/二次开发指导手册.md`
  与文件 git 历史承担，README 不再承担速查手册定位。
- [2026-10-31 追记二] 按 readme skill 对外红线回收初始密码：README 账号表不再出现
  预置密码明文，对外口径统一为"初始码由交付方当面提供（PBKDF2 哈希存储，明文不落盘），
  上线必改"；仅改文案不动代码。触发链：本机沉淀的 readme skill 曾因主文件误名
  AGENTS.md 而一直未注册（须 SKILL.md），本次改名后启用并首次参与 README 交付。
- [2026-11-16 追记三] 新增 UI 设计稿工作台 `docs/ui_design_mockups.html`（单文件离线可开）：
  5 套方案（A 深夜中控 / B 极简留白 / C 渐变活力 / D 高密度灰蓝 / E 暗夜霓虹）× 明暗两主题 ×
  10 个页面（主界面/工位设置/配方管理/工艺策略/历史记录/系统设置/通讯测试/用户管理/项目切换/软件授权）×
  11 个弹窗；四视图（舞台/总览/跳转图/规范），规范视图内置 WinForms 与 WPF 两套落地映射。
  页面 DOM 只写一份、方案仅换 CSS Token，可用 URL 参数
  `?page=&dialog=&view=&variant=&scheme=` 直达任意状态评审；交付核验 25 项全 PASS。
  文案按本项目真实口径（授权无试用、负压 0 语义、弹窗一句话）书写，非通用占位样例。
- [2026-11-17 追记四] 设计稿卡片体系重构（用户反馈"卡片设计很差、没有一点美感"）：
  `Docs/ui_design_mockups.html` 回刷全套卡片语言，并同步到本地 skill
  `ui-mockup-studio`（模板/手册/核验脚本）。**改动范围**：①`.card` 升级为三段结构
  （`.card-h` 卡头 / 卡身 / `.card-f` 卡脚，卡头卡脚 `flex:0 0 auto` 不许被压缩，
  卡脚负 margin 通栏贴底、`.card.col > .card-f{margin-top:auto}` 保一排卡底边齐）；
  ②新增卡片质感 Token（`--card-r/-pad/-gap/-line/-hi/-lift/-hover-border/-well`），
  五套方案只覆盖这几个、卡片规则一条不动（A 顶缘高光+轻投影 / B 近乎无投影 /
  C 大圆角大投影 / D 平描边 / E 青色高光+发光），浅色 `--card-line` 单独加深到 `#dbe0ea`；
  ③按职责的 8 种变体（容器 / 指标 `.card.hero`+`.kpi` / 列表 `.pad0+.rows` /
  告警 `.rail.ng` / 顶线焦点 `.card.top` / 内嵌 `.card.inset` / 工位瓦片 `.wcell` /
  折叠 `.card.fold`+玻璃 `.card.glass`），主界面左栏列表卡、右栏四卡（hero/监视/操作/日志）、
  72 工位瓦片全部按变体重写（列表行统一 30px 行高、水平内边距 = `--card-pad`，
  与通栏卡头/卡脚同一左缘）；④规范视图新增「卡片规范」整章（解剖真实 DOM + 参数表 +
  六态矩阵 + 8 格语言库），卡片规则单独成章可评审。**修掉的四个真 bug**：
  `.card-h.bar` 撞上全局 `.bar{height:6px}`（通栏卡头被压成 16px、标题溢出）→ 改名
  `.card-h.band`；hero 30px 大数字 `line-height:1` 裁掉 3px → 1.12；示例卡第二行底边
  参差（网格 `align-items:start`）→ `stretch` + 卡脚贴底；`.sp-grid` 只靠继承 body
  写死的 `#dbe4f0`，切浅色方案整片白字白底（深色下与 `--fg` 几乎同色，肉眼查不出）→
  显式 `color:var(--fg)`。**优化点**：选中态改成"底色轻染主色 + 实边外圈"（只换描边会
  和"老化中"蓝左条打架）；报警卡淡红渐变弱化到 72%、去掉 SN 红字，只留红边红条红点 +
  红压力；卡片规范与核验脚本联动（skill 侧 `check_mockup.py` 扩到 29 项：C19 三段结构 /
  C20 卡片规范章节 / C21 职责变体数 / C22 内容区文字色继承）。**验证**：几何探针实测
  两行示例卡等高（177.8 / 223.8px）、无 CLIP/OVERFLOW；A/B/C/D/E 五方案 × 明暗截图目检；
  Docs 核验 `PASS 29 / FAIL 0`（`--min-pages 10 --min-dialogs 11 --min-variants 5`），
  skill 模板核验 `PASS 29 / FAIL 0`（`--allow-placeholders`）。

## 2.0.8 — 培训文档三件套同步 2.0.5~2.0.7＋截图 harness 后台静默＋激活窗打码

> 文档最后同步于 2.0.6，中间隔着一轮 2.0.7 超温蜂鸣开关；顺带把截图 harness 的
> "抢焦点/遮挡误拍"两处硬伤修掉，并把激活窗配图的涉密打码补成流程。

### 改动范围

- **三份文档补 2.0.7**：内部版 §4.3 补策略窗右栏分层（常用展开/高级折叠一行
  "高级设置（N 项）>>"）＋【默认/已改】徽标＋高风险项标红；§9.1/§9.2 补 2.0.7
  两路蜂鸣与 `ShouldFanBuzzerAlarm` 纯函数签名；客户版 §六/§九 同步两路蜂鸣开关
  与"工艺策略 13 项→10 项（破空阀/身份口径已迁）"、报表导出补 `EventIdentityMode`；
  操作员版 §5.2 补"两路提醒各有开关"一句。
- **客户版 §八补校准窗配图**（`images/19-calibration.png`，上轮已拍未引用）。
- **harness（tools/DocShot）**：`DocShot.cs` 沉淀后台静默三件（焦点借用即还/
  PrintWindow 挪屏外/NOACTIVATE 置顶）＋遮挡检测定向最小化（MinimizeBlockers，
  拍完即还原）；主窗演示 fixture 掰回"压力报警开关＋真空超时"两开关
  （项目策略若是 A 档会压死 7 号故障演示，fault 恒 0 的根因即策略层赢了 App.config）。
- **涉密打码**：`blur_sensitive.py` 新脚本（`--auto` 找框＋手工坐标＋4 倍复核）；
  13-activation.png 设备ID/设备码打码后才配文档（`--auto` 在组框窗把组框边框
  误当输入框的教训连同手工坐标一并沉淀进说明.txt）。

### 为什么这么改

- 文档与软件行为分叉 2.0.5~2.0.7 三个版本，客户按旧文档找"工艺策略 13 项"会数不齐；
  01-main 演示缺"故障"格子，操作员培训三态对不齐；激活窗配图的设备码是可推算
  激活码的原材料，配进对外文档必须打码。

### 验证

- harness 重跑 19 张图全出，01-main 三态齐全（aging 69 / comp 2 / fault 1）；
  check_docs.py 全绿（无截断标记/19 图双向引用/PDF 配对/客户版禁词/编码/git 范围）；
  三份 PDF 重转（打码后重转是 R4 红线），PDF 页渲染人眼复核（校准图、激活窗打码效果）。
- [2026-10-29 追记] 同日用 `git filter-repo` 清洗了历史：`docs/images/13-activation.png`
  两个历史版本与三份 PDF 的全部历史版本（共 23 个 blob，最早自 11c87af 就内嵌明文）
  整体替换为打码版/干净版，旧明文对象已 `gc --prune=now` 物理清除；main 与 tags 2.0.0/2.0.1
  已 force push，**全部 commit hash 从本轮起变更**——按旧 hash（如 9a865ae）追溯历史会失配，
  请以本 CHANGELOG 各版本小节为准。远端（GitHub）侧旧对象缓存会在其 GC 后消失。

## 2.0.7 — 超温蜂鸣也可配置：两路报警各自开关（客户需求）

> 客户要求：蜂鸣器干脆做成两个开关——真空异常本来就可配（`VacuumAlarmBuzzerEnabled`），
> 超温报警却是默认触发、关不掉；现场可能嫌超温一直响吵，要能单独关。

### 改动范围

- **新增 `FanTempAlarmBuzzerEnabled`（布尔，默认 true=历史现状，跟项目走 Policy.json）**：
  送风机温度超上限时是否触发蜂鸣器。false=超温只记日志不响；真空那一路由
  `VacuumAlarmBuzzerEnabled` 独立决定，互不牵制。不影响超温报警判定、界面红字与
  超温联停 `FanTempShutdownEnabled`（要不要停机仍是另一件事）。
- **纯函数签名加开关参数**：`ShouldFanBuzzerAlarm(温度, 上限, 蜂鸣开关, 全关压制)`、
  `ShouldHoldAlarmBuzzer(..., 蜂鸣开关, ...)`——蜂鸣开关关掉后温度未知不再"保持"
  （超温路整体不参与蜂鸣，"看不见温度"与它无关，立即收尾）；真空源照常接管。
  判定唯一口仍在 `AgingSequencer`，`MainForm.UpdateAlarmBuzzer` 只多传一个实参。
- **入口**：系统设置·老化测试业务新增一行（true/false 下拉）；工艺策略窗
  "报警联动 → 报警行为"新增【超温蜂鸣】（高级折叠，与【真空异常蜂鸣】并排）。
  保存即热生效（设置表通用回写），无需重启。
- **预置不管辖**：与真空蜂鸣开关同口径——超温/真空共用同一个蜂鸣器，
  预置无权替现场决定听不听，不进 `GovernedKeys`。

### 为什么这么改

- 两路源共用一个 DO 点的架构不变（任一路在报就响、都解除才停），
  只是把"超温这一路要不要响"从写死改成与真空对等的开关，行为缺省与 2.0.6 完全一致。

### 验证

- 回归 2496 断言全绿：新增"蜂鸣开关关=超温不叫/开=照叫/关后温度未知不保持"等用例；
  `PolicyKeys`、布尔键名单（21 项）、策略图定位、配置分层（常用 13 / 高级 14）同步锁全部更新。

## 2.0.6 — 报警只提醒不联停：真空异常也走蜂鸣器，报警未复位保持送风（客户需求）

> 客户要求：超温、真空异常时蜂鸣器只提醒，**其他工位照常工作，不要关送风机和压缩机**。
> 现状是超温蜂鸣已有（联停可独立关闭），但真空异常没有蜂鸣；且最后一台报警退台后
> `UpdateFanLifecycle` 会按"无在测"停送风机，等于把炉子的冷却一起关掉。

### 改动范围

- **新增 `VacuumAlarmBuzzerEnabled`（布尔，默认 true，跟项目走 Policy.json）**：
  真空类报警（老化中压力越限 / 真空建立超时 / 失压保持运行）触发共用蜂鸣器。
  只看"响不响"，不影响报警判定、测试结果与送风机；与超温联停 `FanTempShutdownEnabled`
  完全独立——"只响不停"不需要打开联停。点位仍复用 `FanBuzzerDoPoint`（0=未接，
  默认不响），方式复用 `FanBuzzerMode`，`MuteAllAlarms` 照旧压制全部。
- **蜂鸣器两路源合并**（`AgingSequencer.ShouldAlarmBuzzer`）：超温与真空异常共用同一个
  DO 点，任一路还在报警就继续响，两路都解除才停；先解除的一路不会把另一路的提醒关掉。
  探头失效/风机离线（温度未知）时保持现状不静默（`ShouldHoldAlarmBuzzer`），
  读数恢复后按真实温度决定；`MuteAllAlarms` 是无条件收尾的最高级静默。
- **送风机生命周期改为"在测 OR 未复位报警"保持**（`ShouldKeepFanRunning`）：
  报警台退出测试（关阀/断电）后，即使它是最后一台，送风机也继续运行，直到人工复位/
  急停才按原逻辑停。避免"报警本身只影响一台，却把整炉冷却关掉"演变成过温事故。
  **急停不受影响**：急停仍按原设计停送风机。
- **报警/解除事件**：`DeviceManager` 新增 `OnVacuumAlarm`（只报真空类，DI/失联/
  自定义规则不走）与 `OnAlarmCleared`（复位/停止/急停/重新启动/完成时按台解除）。
  主界面用 `_vacuumAlarmStations` 登记未解除的台，逐个订阅者隔离，UI 线程合并。
- **断连补写**：IO 重连后先按当前报警重算蜂鸣，再把断连期间漏写的 OFF 补一刀，
  防止"报警已解除、蜂鸣器却一直响到下次报警"。
- **入口与文案**：工艺策略窗"报警联动 → 报警行为"新增【真空异常蜂鸣】（高级折叠）；
  系统设置·老化测试业务同步新增；蜂鸣器日志前缀由 `[送风机]` 统一为 `[报警]`；
  界面/日志/校验文案统一称"报警蜂鸣器"（超温与真空共用同一个 DO 点与响法）。

### 为什么这么改

- 真空异常的本质是"这一台没吸住/漏气"，关这一台的阀和电就够了；联停整线会让
  另外 71 台正常老化中的产品白白中断，客户明确不接受。
- 超温是炉级风险，但"要不要停线"和"要不要响"是两件事：现场可以只响不停
  （`FanTempShutdownEnabled=false` 为默认），也可以两者都开，互不牵制。
- 报警退台不等于风险消失：炉子还在发热，冷却必须继续；真正可以停风的时机是
  "没有在测 且 没有未复位报警"。这条把安全底线放在省电之前。

### 优化点与验证

- 超温报警蜂鸣原有的 Pulse/Intermittent 定时器、IO 未连接重试、关窗收尾全部保留，
  新增的真空源只是并入同一个判定口，没有第二套蜂鸣状态机。
- 回归新增：`ShouldAlarmBuzzer` 五组合/先解除一路、`ShouldHoldAlarmBuzzer` 六边界、
  `ShouldKeepFanRunning` 四组合；`PolicyKeys`/`PolicyGraph` 定位/高级数量锁
  （常用 13 / 高级 13 / 报警 4+9）；布尔键 20 项；
  集成用例 E26c（真空建立超时→只退 1 号、2 号继续、风机保持→复位后仍保持→末台停止才停）；
  E26d（空闲台通讯失联不启动风机、不置报警边沿锁、不报真空蜂鸣，恢复后仍不运行）。
- **顺带修一个被放大的老问题**：`_lastAlarmStates` 既是报警边沿锁又被"未复位报警保持送风"读取，
  原实现让**空闲台**通讯失联也置锁（且恢复后不清）——接入保持送风后会让风机无限期空转，
  还会吞掉该台下一次失联的边沿。现在只有"测试中的台"失联才置锁，空闲台只累计失败计数。
- 全量 `build_and_test.ps1`：**PASS = 2490，FAIL = 0**；冒烟通过。
- **发版**：`BuildWatermark.ReleaseLabel` 由 2.0.5 更新为 **2.0.6**。

## 2.0.5 — 工艺策略窗配置分层：常用 13 项 / 高级 12 项（客户反馈"配置项太多太复杂"）

> 现场反馈：工艺策略窗一打开就是三十多项，不知道哪些该动、哪些一辈子不用碰。
> 本次按"常用/高级"分层 + 把不属于工艺的工程项迁回系统设置，**不改任何执行逻辑与存储**。

### 改动范围

- **右栏分两层显示**：常用项默认展开；高级项折叠成一行"高级设置（N 项）>>"，
  点一下展开/收起（只切可见性 + 重排位置，编辑器控件一次建齐——折叠不会丢没保存的输入）。
  配置总数 32 → 25：常用 13 项、高级 12 项。
- **报警联动节点按 5 组显示**：压力保护（2）/ 温度保护（2）/ 报警行为（3）/ 失压与责任（3）/
  通讯与规则（2）；前两组为常用 4 项，后三组共 8 项收进高级。
- **迁出 7 项到系统设置**（仍在 `PolicyKeys`、仍跟项目进 Policy.json，只换编辑入口）：
  - MES 触发器/字段映射/静态字段 → 系统设置·MES 对接；MES 节点只留"启用上报"总开关；
  - 事件身份口径/报表列 → 系统设置·报表导出；下料判定节点改为只读 + 指引；
  - 破空阀开关/点位 → 系统设置·老化测试业务；完成下电节点保留完成判定/完成动作。
- **默认/已改徽标**：每项标题右侧标"默认"（灰）/ "已改"（蓝）。基准是**项目初始策略**：
  预置 A 管辖项取 A 的值（`PolicyGraph.GetBaselineString`），其余取出厂值
  （`PolicyGraph.GetDefaultString`，不手写默认值表）；预置视图不显示
  （预置值 vs 项目初始值没有"本项目改没改"的语义）。
- **高风险项标红**：报警全关 / 跳过抽真空 / 超温联停改红字提示（不做二次确认，
  保存时的组合校验保留，避免双弹）。
- **迁出项保留定位映射** `PolicyGraph.MovedKeyTargets`：设置表保存后的"该项由哪个策略节点管"
  弹窗仍能点名"【系统设置·分类】事项"，`LocateKey` 不再返回 null。

### 为什么这么改

- 现场真正天天改的只有时长/压力/温度这几项，其余是"工程一次配好"的追溯/通讯/接线事实。
  平铺在同一栏里，客户既找不到该改的，也容易被"套用预置"顺手覆盖不该动的项。
- 迁出项与工艺无关：MES 映射是接口工程、报表列是追溯口径、破空阀点位是接线事实
  （与 2.0.4 蜂鸣器点位同一判断）。它们留在策略窗只会增加"这也要调吗"的错觉。
- 不做"简化/完整"双模式：多一个模式就多一句"我是不是配漏了"；折叠随时可展开，
  状态只有"看见/没看见"，没有第二套配置口径。

### 优化点与验证

- 报警节点首屏从 12 项降到 4 项（压力/温度各 2），展开后仍能看到全部 12 项，值不变。
- 折叠/展开走 `HideAllEditorRows` + `LayoutTier` 单向流程（先统一隐藏，再只打开本层），
  修掉三个实测布局 bug：纯高级组折叠时 8 行未隐藏叠在常用项上（overlaps=236）、
  展开后常用组标题被后一层覆盖/搬到展开开关下面、收起后滚动范围不收敛（vScroll 残留）。
  滚动位置与缓动目标同步钳进新范围，`ApplyRightPanelScroll` 遇钳制即停（不空转）。
- 回归同步：`PolicyGraph` 节点 key 全量核对（迁出锁：7 项不在任何节点）、分层数量锁
  （常用 13 / 高级 12 / 报警 4+8）、默认值锁（每个 key 都能取到出厂值）、高风险锁、
  "策略 key 人人可定位"（可编辑节点挂 key + 只读节点给指引），报警节点 tooltip 改按
  `_editorRows` 行结构精确取标题（排除组标题/徽标）。全量 `build_and_test.ps1`：
  PASS = 2449，FAIL = 0；冒烟通过；终结器审计 HIGH=0。
- harness 真窗（`ProcessPolicyForm`）实测：折叠 visibleRows=4 / 展开 12，overlaps=0、
  横向溢出 0，收起后 `DisplayRectangle` 回到视口高、vScroll=False。
- **修正徽标基准（现场质疑"刚编译启动就很多已改"）**：初版拿 `new DeviceConfig()` 当基准，
  但项目初始策略就是预置 A，A 有意覆盖真空责任/完成判定/断电恢复/老化失压/压力报警/
  真空超时 6 项出厂值 → 未改任何配置也显示 6 项【已改】。改为"A 管辖项取 A、其余取出厂值"，
  图例同步为"初始值"并加悬停说明。真窗实测：未改动 25 项全部【默认】，改两项只亮对应两项；
  回归新增 3 条基准锁（A 管辖项、A 未管辖项、A 全量逐项比对）。
- **发版**：`BuildWatermark.ReleaseLabel` 由 2.0.3 更新为 **2.0.5**（2.0.4/2.0.5 一并发布；
  启动日志与崩溃水印同值，现场发回日志按此对版本）。

## 2.0.4 — 蜂鸣器点位配置迁移：策略窗 → 系统设置（下拉选空余点）

> 现场反馈：超温蜂鸣器的点位要手工填内部编号（如 225），错改成工位阀/电编号就会
> "超温时误开某台"；改为在系统设置里下拉直接选，且**选项只列空余的预留输出点**，
> 从源头杜绝乱填。

### 改动范围

- **工艺策略窗"报警联动"节点移除"蜂鸣点位"行**：只保留"蜂鸣方式"（持续/短鸣/断续，
  工艺参数跟项目走不变）；画布节点与右栏编辑器同时消失该项。
- **系统设置"老化测试业务 → 蜂鸣器点位"改为下拉框（DropDownList 手输关闭）**：
  - 首项"未接(0)"= 0，不写任何通道（缺省行为不变）；
  - 其余选项 = 空余的预留输出点，池子只认新增的
    `IoRemapCatalog.BuildSpareDoTargets` 唯一口：预留输出池（与连线页目标池同口径）
    **剔除已被破空阀占用的点**；选项显示"Y地址 预留输出-N"，存 IoId 内部编号
    （与执行侧 `SetOutput` 同口径，现场按接线对地址）。
  - 当前值是空余点时原样回显；当前值不在空余列表（脏值/工位编号/与破空阀撞点）
    时补一项"当前值·已被占用"回显——先把现状摆出来，引导换掉而不是静默洗掉。
- **存储归属改为跟机器**：点位是"蜂鸣器接在哪个 DO 点上"的本机接线事实，随
  `FanBuzzerDoPoint` 留在 exe.config（App.config 原 key 不变）；从
  `ProjectPolicyStore.PolicyKeys` 名单移除后，保存分流自动走机器配置，
  老项目 Policy.json 里残留的点位旧值按脏 key 忽略、不再盖机器配置
  （现场如此前在策略窗配过点位，需在新下拉里重新选一次）。

### 为什么这么改

- 点位与方式本就不同属：方式是"超温怎么响"的工艺，跟项目；点位是"接在哪"的接线，
  跟机器。原来混在策略窗里，既容易被预置套用链误碰，又只能手填编号。
- 下拉从源头上只给空余点，是"防错-校验"里最前置的一道；原有的范围校验
  （0~65535）与工位编号碰撞校验（`ValidateVentPointCollision`，文案点名超温蜂鸣器）
  全部保留，作为手改 App.config 绕界面时的第二、第三道防线。

### 优化点与验证

- 回归新增 13 条断言并改写 1 条：空余点池纯函数（数量/边界编号/显示文本/剔除占用/无预留区/null 配置）×5、
  下拉结构（反射 CreateValueCell：签名三参、选项成对、首项未接、回显、脏值兜底、null config 不抛）×6、
  点位退出数字键表 ×1；PolicyKeys 名单锁改写为"只含蜂鸣方式"；既有"蜂鸣点位 0/225/负数/超范围"
  校验用例照旧通过。
- `_numericKeys` 移除该 key（改走下拉，不再数字微调框）。

## 2.0.3 — 超温蜂鸣器（新现场需求：冷却送风机超温触发蜂鸣报警）

> 现场新接了一个蜂鸣器，需求：冷却送风机超温时要触发蜂鸣报警。此前超温只有"告警日志 + 可选全线联停"，
> 无任何声光输出；已有的"蜂鸣"是完成动作里的 PC 取料提醒（`Console.Beep`，无硬件依赖），与超温无关。

### 改动范围

- **新增两个策略级配置（跟项目走 Policy.json）**：
  - `FanBuzzerDoPoint`（默认 0 = 未接）：蜂鸣器接的 IO 耦合器 DO 输出点内部编号。
    **输出信号地址现场确认后填这里即上线，无需改代码**；0 时完全不写通道，与破空阀
    `VentValveDoPoint`"地址未知先配 0"同一套口径，`WriteOutput` 自带越界拦截（配错只报错不动通道）。
  - `FanBuzzerMode` 三档（下拉）：`Level`=持续响·回温自动停（默认）/ `Pulse`=短鸣约 3 秒自动停 /
    `Intermittent`=响 2 秒停 2 秒循环直到回温。
- **触发口径（用户拍板）**：阈值共用超温告警上限 `FanTempAlarmLimitC`（现场只配一个数）；
  受"报警全关 `MuteAllAlarms`"最高级压制（与超温联停同口径）；**与联停开关
  `FanTempShutdownEnabled` 互不牵制**（联停关只代表不停机，超温照样叫）。纯函数
  `AgingSequencer.ShouldFanBuzzerAlarm`（NaN 探头失效不当超温不叫，失效另有"传感器无效"日志）。
- **执行链**：`MainForm.UpdateFanBuzzer`（挂 `UpdateFanDisplay` 末尾，每数据周期一次）——
  触发沿启动、回温/全关/退出收尾（停表+写 OFF+清锁）；IO 未连接不置锁、只记一次边沿日志后
  每周期自动重试，连通后开叫；写完复查连接防"锁上没响"；Timer 懒建挂 `components`、
  Tick 入口自查释放（关窗竞态四模式②）。程序退出前也尽量写 OFF（`FormClosing` 在 Dispose
  前收尾，不残留输出）。
- **防呆同步**：蜂鸣器点位并入破空阀同一条工位区间碰撞校验
  （`ValidateVentPointCollision` 泛化出 `instanceName` 参数）——配成工位阀/电编号时
  超温沿会误开某台，保存即拦，文案点名"超温蜂鸣器"。
- **配置链六处同步**：`PolicyEnums` 枚举 + `DeviceConfig` 属性 + `ProjectPolicyStore.PolicyKeys`
  + `EnumOptions` 下拉 + `App.config` key + `MainForm` 读取；设置表（说明/分类/数字微调/校验）
  与工艺策略窗"报警联动"节点（点位 Text、方式 Enum）同源可配，保存走 `PersistChanges` 一条路。

### 为什么这么改

- 蜂鸣器是"报警提醒"不是"安全联停"：所以阈值跟告警上限走、不受联停开关门；全关压制跟
  MuteAllAlarms 走（客户开"报警全关"就是不想被吵）。判定逻辑进 AgingSequencer 纯函数，
  DeviceManager/MainForm 只做执行（V1.67 约定）。
- 地址未定就先上线功能开关：点位 0=未接保证现在零行为变化，现场定址后填数即生效——
  "动态配置"靠既有 `SettingsForm`/策略窗热保存链（改完 `ApplySettingsHotReload` 自动生效），不用重启。

### 优化点与验证

- 新增回归断言 20 条（蜂鸣判定边界×6、点位/方式校验×7、碰撞文案×3、缺省锁×1、
  PolicyKeys 锁×1、组合拦截×2），三处同步锁豁免名单补 `FanBuzzerDoPoint`（数字项无下拉）。
- 预置模板不代填蜂鸣器两项（接不接、接哪个点是本机接线事实，参照"超温上限预置无权碰"）。


## 2.0.2 — 工艺策略窗【套用到自定义】静默失效修复（比较基准取错口径）

> 现场实锤：下拉选中【预置B·标准烧屏】后点【套用到自定义】，永远弹
> "当前已是【预置B·标准烧屏（量产标准）】，无需套用。"，切到"自定义"再看节点**一点没变**
> —— 套用**从来没执行过**（用户根本不知道到底成没成）。对外版本 `2.0.2`
> （`BuildWatermark.ReleaseLabel` 已同步）。

### 改动范围

- **根因（为什么"永远"提示）**：`ApplyPreset()` 的差异预览拿 `GetConfigString(key)` 当"当前值"，
  而 `GetConfigString` 读的是 `EffectiveConfig()`（= 预览 ?? 真实）。
  预置视图下 `_previewConfig` **已经套上了该预置的值**（"下拉即预览"），
  于是"当前值"恒等于"预置值" → 差异恒为 0 → 走 `diffLines.Count == 0` 分支 →
  弹一句"无需套用"就 `return`，**真正的套用（`PersistChanges` 写 Policy.json + 热回写 +
  落自定义槽）一行都没执行**。这不是偶发，是恒等式导致的必现。
- **修复（比较基准改回真实生效值）**：
  - 新增 `GetRealConfigString(key)`（读 `_config`，**不看预览**），
    并把反射读值抽成静态 `ReadConfigString(cfg, key)`（真实/预览两个口径共用一处反射，
    避免两份反射代码分叉）。
  - 差异计算抽成**纯函数** `BuildApplyDiffLines(readRealValue, presetValues, numericValues, tempEdits)`
    （可单测，不碰窗体/文件/弹框）：目标值 = 预置定义值 ← 数值项 ← 临时修改；
    比较集合 = 14 个行为开关 ＋ 数值项 ＋ 用户临时修改项（同一 key 只列一次，
    临时改的标"（您的修改）"）。顺带修掉旧实现"数值项被列两次"的老毛病
    （数值项既在 numerics 段列、又在临时修改段列）。
- **文案**：无差异时的提示改成"当前【自定义】的内容已与【预置X】完全一致，无需套用。"
  —— 旧文案"当前已是【预置X】"会被读成"程序已经切到预置X了"，比不提示更误导。

### 为什么这么改

套用的语义是"把这套预置覆盖到**自定义**上"，所以"现在是什么"只能取**当前真正生效的那一套**；
预览是"下拉即预览"造出来的**只读副本**，表达的是"套用后会变成什么样"的假设——
拿假设去比现状，天然恒等于目标，差异永远是 0。
这类"用未来值比较现状"的坑以后统一按铁律办：**预览只"看"不"存"，凡回答"现在是什么"一律读真实配置**。

### 优化点与验证

- 差异计算纯函数化后可直接回归断言（不再依赖弹框交互）：
  新增 7 条断言（真实口径有差异 / 老口径复现"预览比恒 0"证明修复必要 /
  真实值已等于预置值时无差异 / 临时修改项带"（您的修改）"标注 /
  窗体级"真实口径 ≠ 预览口径" / 预置视图下按真实口径差异非空 / 探针有效性自检）。
- 验证：构建 OK ＋ 真机冒烟 OK ＋ **回归 2410 断言全绿**（2403 + 新增 7）。
- **harness 真窗实操（复刻用户操作路径，模态框由后台线程点掉）**：
  真窗开策略窗 → 下拉切到【预置B·标准烧屏】→ 点【套用到自定义】→ 确认框点"确定"，
  打印真实配置与两个口径：
  - 套用前：0时长策略=**Warn**（缺省）、完成判定=AutoPass；
  - **口径对照**：同一次操作里"显示口径（预览）=Block" vs "真实口径=Warn"
    —— 老代码拿显示口径比，差异恒为 0，这就是"永远提示无需套用"的机制；
  - 套用后：真实配置 0时长策略=**Block**（已被预置B覆盖）、下拉自动回到"自定义"（索引0）
    → **套用真的执行了**，不再是弹一句提示就跳过。

## 2.0.1 — 送风机温度小数点修正＋定点比例配置化＋客户自助校准＋工艺策略窗保存即时生效

> 本版含产品代码改动（三处现场 bug 修复 ＋ 一个客户自助功能），对外版本 `2.0.1`（`BuildWatermark.ReleaseLabel` 已同步）。
> 同批还包含 2.0.1 原定的纯文档新增（[`docs/二次开发指导手册.md`](docs/二次开发指导手册.md)＋`README.md` 瘦身与产品门面化，见下条）。

### 改动范围

- **工艺策略窗：预置可临时改 → 最终同步到自定义（用户口径再改一轮）**：用户明确
  "**预置的A，B，C，D还是需要支持修改的**，修改完后可以保存节点，但是最终是需要同步到
  自定义策略的，即可以临时保存节点"，并要求"**简单点，不用按预置分别存**"。据此改回：
  - **预置视图可改**：选中 A/B/C/D 时节点编辑器可编辑（上一轮做成的"纯只读"作废）；
    【保存本节点】＝**只暂存**（内存，不写生效配置、不落盘、不动自定义槽），
    画面与右栏立刻显示暂存值（所见即所得）。
  - **临时修改只存一份**（`_presetTempEdits` key→值 ＋ `_presetTempBaseId`），
    不按预置分别存——离开当前预置时（切方案/关窗）必问一句，问完就没了。
  - **两处问句，同一句问法同一套动作**（`ConfirmPresetEditsSync`）：
    "【预置X】的修改还没生效（N 项）。是否套用该预置，并把改动同步到自定义？
    【是】套用并同步保存 / 【否】不套用、不保存"
    ①**切走方案时**（下拉切到别的方案就问）；②**关窗时**（X／关闭按钮／任何路径都问，
    用户原话"不管用户通过点击哪里，总之只要ProcessPolicyForm关闭，就要在关闭前弹窗提示"）。
  - **【套用到自定义】时**：若当前节点有改了没保存的，先问"是否一起同步到自定义？"
    （是＝一起同步，否＝只套用已保存的）——用户原话"修改完预置策略的节点后，没有保存节点，
    直接点击了套用到自定义，则提示已修改的节点是否一起同步过去，让用户选择是或否"。
  - **套用的内容**＝预置定义值 ＋ 用户的临时修改，一起写进生效配置与自定义槽
    （生效的永远是"自定义"那一份，自定义槽永远＝当前这套）。
  - 关窗顺序：先问"预置修改是否同步"，再问"自定义视图里节点有未保存的修改要不要存"。
  - 验证：构建 OK ＋ 真机冒烟 OK ＋ **回归 2403 断言全绿**（旧"只读"断言反转成"可改"，
    新增"暂存不改生效配置/待同步判定/预览带暂存值/两句问句文案"）＋ 终结器审计 HIGH=0；
    harness 真窗实操（模态问句由后台线程点掉）：暂存后生效值不变 → 切方案选【是】
    → 生效值=12345（改动同步到自定义）且视图继续停在用户选的预置B → 关窗选【否】
    → 生效值仍 15000、窗体正常关闭（没套用没保存）。
- **工艺策略窗：画布右键菜单（用户"蓝色框选的区域，空白处点击鼠标右键，弹出选项列表…只有'适合图像'…图像整体居中，大小为打开窗口时的默认大小"）**：
  - 画布**空白处**右键弹 `ContextMenuStrip`（**当前只有一项"适合图像"**；节点/连线
    上不弹——那是选中与拖动的地方，右键不打断）。菜单构造期建一次复用、
    `Dispose` 里手放（无容器托管，不进终结器）。
  - **"适合图像"＝把整张流程图还原成"刚打开窗口时"的样子**：缩放回到打开时的默认大小
    （zoom=1）、平移归零，并把整图摆到视野**居中**。
    与底部【复位布局】分工明确：复位布局＝**节点位置**回缺省（存盘），适合图像＝**视图**回默认。
  - **居中要另开一个"视图偏移"**：AutoScrollPosition 被钳在滚动范围内，而内容比视口小的时候
    根本没有滚动范围（内容 615×810 < 视口 836×888），光靠滚动根本摆不到中央 →
    新增 `_viewOffset`（不受滚动范围限制），坐标换算统一走 `Dx/Dy/ToLogicalX/ToLogicalY`；
    **缩放锚点按"合成平移不变"重算**（pan = 滚动偏移 − 视图偏移，差额由视图偏移补），
    否则缩放后内容整体跳位。
  - 验证：构建 OK ＋ 真机冒烟 OK ＋ **回归 2392 断言全绿**（新增菜单项 1 条、适合图像 2 条、
    居中纯函数 3 条）＋ 终结器审计 HIGH=0；harness 真窗实测：空白处右键菜单弹出、
    放大 3 格（zoom 1.73）后点"适合图像" → zoom 回 1、平移归零、
    内容包围盒左/右余量 113/113、上/下 59/60（**居中**）。
- **工艺策略窗：右栏滚动改"跟手 + 缓动"（用户"貌似不是很灵敏、时好时不好"→"我要的是丝滑"）**：
  现场目检 + harness 实操，抓到**三个真 bug**（不是手感问题，是逻辑错）：
  - **① 范围算法错（"时好时不好"的真凶）**：`AutoScroll` 滚动时**子控件会跟着上移**
    （实测 firstChildTop 0→-50、子控件底边 658→608），代码却拿"子控件最大底边"当内容高度
    → 滚完第一格高度就缩到等于客户区高 → 判定"内容没超出、不用滚" → **后面每一格都不动**。
    改用 `DisplayRectangle.Height`（内容总高，不随滚动变），子控件底边只作兜底（且加回当前偏移）。
  - **② 方向反了**：`WM_MOUSEWHEEL` 的 delta&gt;0 = 轮子**往前**滚 = 看**更上面**的内容
    （Windows 原生行为，harness 对照 `SendMessage` 证实）→ 原实现按"正数往下"写反了，
    滚轮往上推列表却往下跑。
  - **③ 一格跳 57px 而可滚范围常常只有几十 px** → 要么跳到底、要么没得动（观感"不灵敏"）。
  - **丝滑怎么来的**：滚轮事件只改**目标位置**，由 **16ms 定时器缓动**过去（每帧走 30%，
    到位即停；用户自己拖了滑块就放弃动画、跟随现状）；滚轮增量按 **1/120 单位**换算成像素、
    **余量累积到整像素才动** → 高精度滚轮/触摸板的小增量也能平滑微移（实测 delta=-8 → 3px）。
    换节点时滚动位置归零、旧缓动一并取消（否则会把新清单拉回旧位置）。
  - 判定与换算都抽成**纯函数**（`ComputeScrollRange`/`ComputeScrollTarget`）供回归直接断言；
    缓动定时器无容器托管，`OnFormClosed` + `Dispose` 双路手停手放（R6 配对）。
  - 验证：构建 OK ＋ 真机冒烟 OK ＋ **回归 2383 断言全绿**（新增范围不变性 2 条、方向 4 条、
    微移余量 2 条）＋ 终结器审计 HIGH=0；harness 逐帧实测缓动曲线
    0→17→29→37→43→47→50→52→54→57（约 160ms 到位），方向正确、到底/到顶不越界。
- **工艺策略窗：滚轮按光标位置分工（用户点名"鼠标在红色区域滑动滚轮就是目前的逻辑…蓝色区域需要改为滑块上下滑动"）**：
  - **红区（左侧画布）**：滚轮＝以鼠标为中心缩放策略可视化图（沿用原逻辑，不动）。
  - **蓝区（右侧编辑器栏）**：滚轮＝**上下滚动右栏自己的滑块**，**不再缩放画布**。
    【为什么右栏要手动驱动滚动】滚轮消息只发给"有焦点的控件"——点过画布节点后焦点就在画布上，
    鼠标停在右栏滚滚轮，右栏**根本收不到消息**（现场观感："右栏滚轮没反应"）。
    所以 `PreFilterMessage` 按光标位置分流，右栏的 `AutoScroll` 由代码主动驱动
    （`AutoScrollPosition` 的老坑：getter 吐负值、setter 收正值，步长 3 行）。
    判定抽成**纯函数** `ResolveWheelAction`（光标位置 → 缩放/滚右栏/不处理），回归直接断言，
    不用在用例里挪鼠标（挪鼠标会打扰现场、无人值守会话也不可靠）。
  - **顺带修根因（V1.82 铁律：本窗漏了 `BringToFront()`）**：WinForms 按 z 序从后往前布局 Dock，
    `Controls.Add` 是**追加沉底**，画布不提到 z 序最前就会**先布局、一把梭占满整个客户区**
    ——harness 实测画布 1156×940，右栏那 320px 底下压着一层画布，**画布的屏幕矩形把右栏整块包进去**，
    于是"光标在右栏"被判成"在画布上"，滚轮就去缩放图了（这才是"红区逻辑、蓝区不滚"的真凶）。
    加 `_canvas.BringToFront()` 后画布 836×914，只占右栏左侧那块；流程图绘制位置不变
    （内容 730×885 仍整窗可见），harness 真窗截图复核无位移。
  - 验证：构建 OK ＋ 真机冒烟 OK ＋ **回归 2375 断言全绿**（新增"滚轮分流纯函数 4 条 +
    画布 z 序在最前 1 条"）＋ 终结器审计 HIGH=0；harness 真窗探针实测：
    光标在右栏 → 右栏滚 57px、画布 zoom 不变；光标在画布 → zoom 1→1.2、右栏滚动位置不变。
- **工艺策略窗：方案区大改（用户"逻辑还是不对，很怪"→ 重做交互）**：目标口径由用户点题 ——
  **预置 A/B/C/D 本身不可修改、只能预览；可以套用，套用后保存到自定义策略，然后在自定义里改节点**。
  旧版三处互相打架，是"怪"的根源：①**说是只读模板却能改能存**（选中预置 A 时右栏照样能改、
  【保存本节点】可点，状态条还写"只读模板预览值，保存即写入自定义"，自相矛盾）；②**同一个
  【套用预置】按钮有两种语义**（停在预置＝"复制预置"、停在"自定义"＝"把槽写回配置"），
  按钮文案与行为对不上，现场猜不到按下去会发生什么；③**套用完画面还停在预置的只读画面**，
  用户不知道生效的已经是自定义、也不知道该去哪改。现在整个方案区只有两个控件，语义各一个：
  - **下拉＝"我现在看的是哪套"**：**自定义排第一、默认选中**（唯一可改、唯一生效的那套），
    后面 A/B/C/D；开窗/保存/套用/导入后统一回显"自定义"，**用户自己切下拉时不回弹**。
  - **选中预置＝纯只读预览**：画布与右栏显示该模板的值（真实配置纹丝不动、不标脏），但
    **右栏编辑器全部禁用**、【保存本节点】禁用、节点标题加"（只读预览）"、编辑器区顶部加
    "预置模板只读，不能改。要用这套：点【套用到自定义】。"提示（**只读必须真只读**）。
  - **一个按钮一个语义**：【套用预置】改名**【套用到自定义】**＝把这套模板的各节点配置
    **复制到自定义**并即时生效（落槽＝套用后的完整生效配置），**套完自动切回"自定义"**
    （可改的那套），用户接着就在自定义里改节点。停在"自定义"时按钮禁用（无事可做，
    悬停写明"当前已是自定义，无需套用"）。
  - **删掉"套用自定义（把槽写回配置）"**：自定义＝生效配置本体，槽在每次保存时就全量落盘，
    两者永远一致，那个动作是**永远无差异的死功能**；按钮语义必须唯一。
  - **关窗不再问"要不要套用"**：只读预览没改任何东西，问了就是替人做主（旧口径还会把槽里
    旧值盖到现配置上）；现在**只有未保存的节点修改才问一句存不存**（`ConfirmCloseAllowed`）。
  - **说明行改成人话**：自定义＝"当前生效的策略，可直接改节点。"；预置＝"只读模板，改不了。
    生效的仍是自定义，要用这套点【套用到自定义】。"**不做对账腔文案**（旧口径"内容与预置B
    一致/都不完全一致"是给程序看的对账结果，现场只会懵）——"像哪套预置"挪进悬停提示。
  - 旧口径三件已删（`IsPreviewPending`/`BuildPreviewClosePrompt`/`ApplyCustomDirect`），
    回归用反射反向锁（方法名还在就红），防"多套并存"复活。
  - 顺带修一个联动坑：**保存动作会把下拉弹回"自定义"**，把用户"带改动切到预置A"的切换吃掉
    （画面停在自定义，用户以为没切过去）——保存后改为 `RefreshPresetRow(false)` 保持当前选择。
  - 验证：构建 OK ＋ 真机冒烟 OK ＋ **回归 2368 断言全绿**（新增"预置下右栏禁用/保存禁用/
    按钮随视图启停/说明行文案"等断言，删掉旧口径断言）＋ 终结器审计 HIGH=0；
    harness 真窗复核（下拉顺序、说明行两行不裁、提示行不裁字——首版提示第 2 行 17 字超出
    270px 被裁半句，已改为 15 字"要用这套：点【套用到自定义】。"）。
- **送风机温湿度小数点错位（`Services/FanControllerClient.cs`）**：控制屏按 **0.1 精度定点**（现场实测：屏显 22.2°C ↔ 寄存器读回 222），解析却按 **÷100** —— 小数点错一位，上位机显示 **2.22°C**（比屏显小 10 倍），现场据此判"温度不对"。改为 **÷10**，温度/湿度/两个设定值四路统一。
- **送风机定点比例改为配置项（`Models/DeviceConfig.cs` ＋ `App.config` ＋ `Dialogs/SettingsForm.cs` ＋ `Views/MainForm.cs`）**：查 git 历史确认 **÷100 是从现场实测通过的通讯 Demo 一比一移植过来的**（`0470264` Demo 完成 → `4462422` 主项目接入，此后七个版本换算一行未改），并非某次改坏；但不同控制器型号/固件的定点格式未必相同（0.1 精度 ↔ 斜率 0.1；0.01 精度 ↔ 斜率 0.01），写死比例等于赌现场设备只有一种。新增配置项 **`FanTempScale`（温度斜率）** 与 **`FanHumidityScale`（湿度斜率）**，设置表"冷却送风机"分类下各一条可手输下拉（档位文字写明对应哪种定点格式：屏显 22.2 ↔ 寄存器 222 / 屏显 22.20 ↔ 寄存器 2220），换型号**改配置不用重编译**。
  - **温度与湿度分成两份（关键修订）**：厂商手册里**温湿度的小数位本来就可能不同**（常见 温度×0.01、湿度×0.1），共用一份比例必然有一路修不了（且没法单独调）。现在温度两路（当前温度/设置温度）用 `FanTempScale`、湿度两路（当前湿度/湿度设定值）用 `FanHumidityScale`，**互不影响**。
  - **配置口径用"斜率"、内部换算用"除数"**：设置表与 App.config 存 **0.1 / 0.01 / 0.001 / 0.0001 / 1**（与厂商手册"×0.01"写法一致，客户看得懂、手改不容易错），内部换算仍走**整数除数**（`raw ÷ divisor`，数值行为与旧实现逐位一致，不会因 0.1 这种二进制不精确小数引入显示误差）；两种口径的换算只在一处发生（`DeviceConfig.ScaleToDivisor` / `FormatFanScale`），不搞两套算法。
- **客户现场自助校准定点小数位（新增 `Dialogs/FanCalibrationForm.cs` ＋ `Services/FanCalibration.cs` ＋ `Views/MainForm.cs`）**：控制器的小数位是**仪表侧参数**（在控制器自己的屏上改），客户协议手册第 6 章整张寄存器表**没有**"当前小数位/当前除数"字段，上位机读不出来 —— 只能靠**屏显对照**反推。做法：主界面右栏"监视"分组里，**长按"设置温度/当前温度"**（含它们的标题文字，共 4 个控件，按住 600ms）就弹出"送风机**温度**定点校准"小窗：窗里**只有一行**（**输入框左侧是标题、右侧回显"当前"读数**），把**送风机控制屏上读到的温度**填进输入框点【确定】，程序按 `新除数 = 当前除数 × 当前读数 ÷ 屏显真值` 自动算出该屏的定点除数（**只接受 10 的整数次幂**，留 5% 容差吸收"两边读数时刻不同"的温差），落盘 + 内存热回写（走设置表同一条 `PersistChanges` 路）并立即重读送风机刷新主界面温度显示。**全程不往设备写任何东西**（温度寄存器本来就在读，直接当探针用；写斜率寄存器会改设备实际升降温速率，是有副作用的操作，不做）。
  - **校准也分项（与配置拆分配套）**：一次只校一项 —— 主界面长按校**温度**；**湿度**校准入口在**系统设置 → 冷却送风机**（底部【校准湿度】按钮，弹同一个窗的湿度模式），因为主界面根本不显示湿度。
  - **送风机未连接时不开校准窗（用户点名）**：没有"上位机当前读数"这个参照物，校准本就无从谈起 —— 原先是弹个窗让客户对着"--"发呆、窗里再挂一行红字"送风机未连接，无法校准"。改为**入口先判定**：未连接直接弹一句提示"送风机未连接，无法校准"，**不打开校准窗**（窗内那句红字一并删掉，红字只留给"开窗之后掉线"这一种情况）。两处入口（主界面长按温度 / 系统设置校准湿度）走**同一个** `FanCalibrationForm.TryShow`，判定不各写一份；在线判定抽成纯函数 `FanCalibration.IsDeviceOnline`（回归可直接断言，不必在用例里弹模态框）。
  - **校准窗改版（用户要求"页面干净整洁、提示言简意赅"）**：原版毛病是提示堆了两大段字、结果区空着 60px、按钮又大又散。改为 —— 顶部**一行短句**提示（"填入送风机控制屏上的温度"）＋右上角挂当前斜率（绿色，一眼看到当前生效值）；中部**浅灰对照卡**把"要填的数"（左，输入框）和"上位机当前读数"（右，14pt 加粗深蓝）并排放，一眼能比大小；结果行缩到 26px（平时整行留白，出错才出红/绿字）；按钮右对齐（确定＝DodgerBlue 白字、取消＝灰）；窗体从 480×300 收到 **440×254**。错误文案也一并压短（"请填写控制屏读数"/"读数不是数字"）。深浅两套主题都过了真窗截图（卡片内标签设 Transparent，否则深色下会浮出方块）。
  - **为什么是长按而不是按钮**：右栏"监视"区宽度只有 290px，放一个独立按钮会挤掉温度读数（用户明确要求"这里的空间本身就有限"）。温度标签本来就是纯显示（单击无业务含义），把"按住不放"这个手势让给校准最省空间。短按（<600ms）什么都不做，避免误触弹出模态窗挡住整个界面；长按判定成立后标签字先变蓝作为手感反馈。
- **策略窗：改动一律落自定义槽（用户口径"只能改自定义"）**：预置 A/B/C/D 是**代码写死的只读模板**，
  本来就改不了；问题在于旧逻辑"**停在预置上保存时不存槽**"——用户在预置 A 画面上改了节点，保存确实
  写进了真实配置（所见即所得），但**不落自定义槽**，下次点【套用自定义】套回的还是老值，
  用户观感就是"预置改了没用/只有自定义能改"。改为**【保存节点】后一律全量同步自定义槽**
  （`ProcessPolicyForm.SaveCurrentConfigToCustomSlot`，与下拉停在哪一项无关）；
  存槽抽成独立方法是为了回归能单独验它（`SaveCurrentNode` 结尾会弹模态框，用例里不能裸调）。
  **下拉显示口径（已改，见下条"策略只认自定义"）**：此版本内先是"仍按 14 个行为开关全等判定，
  凑不上任何预置就显示"自定义""，真窗复核过"默认配置打开显示自定义、套用 B 后回显预置B"——
  按用户新口径改为**永远显示"自定义"**（预置成了只读模板，显示成预置会误导）。
- **套用预置 = 全部覆盖替换（用户口径）**：套用非自定义预置（A/B/C/D）时，**整套配置同步到自定义槽** ——
  语义统一成"自定义槽永远是当前这套"，预置是一键把出厂模板变成当前方案。
  旧口径（套用预置不碰槽）会让"套完点【套用自定义】拿回老值"，与屏幕显示完全是两套，用户必懵。
  落槽内容 = **套用后的完整生效配置**（预置管辖的全量已换新，自由文本保留现状 ——
  预置本来就没定义自由文本的值，覆盖不了）。
  代价是**用户自定义方案被覆盖且不可撤销** → 套用确认框里**显式写明**
  "本次套用会把【预置X】的各节点配置复制到自定义（自定义槽现有内容将被覆盖）"
  （不额外加弹窗，避免弹窗套弹窗）。
- **工艺策略窗：策略只认自定义，预置 A/B/C/D 是只读模板（用户口径）**：下拉**永远回显"自定义"**——
  旧口径按"当前配置凑上哪套预置"回显（套了 B 就显示"预置B"），看着像"当前策略是预置B、我改的是B"，
  可真正生效的永远是自定义那一份（预置是代码写死的只读模板，套用也只是把它复制进自定义）。
  改后：**开窗 / 保存 / 套用 / 导入**后下拉一律显示"自定义"；下拉里选 A/B/C/D 只表示
  "看这套只读模板长什么样"（画布与右栏即时预览该模板的值，真实配置纹丝不动、不标脏），
  点【套用预置】才把该模板的**各节点配置复制到自定义**并即时生效。
  **说明行改跟生效配置走**（`PolicyPresets.BuildCustomScenario(DetectPreset(_config))`）：
  生效配置像哪套预置就写哪套（"当前生效策略：自定义。内容与预置B一致。"），凑不上就写
  "与预置A/B/C/D都不完全一致" —— 旧口径拿"自定义槽"出文案，槽是初始 A 快照时会说"与预置A一致"，
  而画布正显示着预置 B 的现场值，**两边打架**（现场只会懵）。预置场景说明行只放得下两行，
  改取首句（`ShortDesc`），全文留在悬停提示里（旧行为整段贴进去被裁掉半截：harness 实测需 80px，
  标签只有 42px）。预置行标题同步改成"当前策略：自定义（预置A/B/C/D只读）"。
  ⚠️ **本条已被本节开头的"方案区大改"取代**（下拉改为如实显示"当前查看哪套"、说明行改直白话、
  `BuildCustomScenario`/`ShortDesc` 已删）——留此仅作改动轨迹。
- **关窗确认不再拿自定义槽去盖现配置（同一口径的收尾）**：旧判定"自定义＝槽≠现状就算待定"，
  可自定义的预览显示的是**真实配置**（没有另一套可看），关窗时却弹"把自定义槽的内容写入后关闭"，
  用户一点就把槽里的旧值盖到现配置上（槽初始是 A 快照、现配置是 B 时最容易踩），而关窗确认框
  不列差异、不给二次确认。现改为：**只有 A/B/C/D 只读模板的预览才算"看了没套用"**，
  自定义＝看真实＝没有待定；套用自定义槽只能走【套用预置】按钮（那里有逐项差异确认框）。
  判定口随之收敛为两参（`IsPreviewPending`/`BuildPreviewConfig` 的三参口删除，防旧口径复活）。
  ⚠️ **本条已被本节开头的"方案区大改"取代**（关窗只问"未保存的修改"，不再问"要不要套用"，
  `IsPreviewPending` 已删）——留此仅作改动轨迹。
- **工艺策略窗打开默认显示【自定义】（`Services/PolicyPresets.cs`：`DetectPreset`）**：身份判定原先把预置的**数值项**（A 的真空超时 0）也算进去 —— 客户套了 A 之后又调了一下真空超时，下拉从此永远显示"自定义"（数值是各项目的微调，不该参与身份；A 与 C 已靠 `PressureAlarmEnabled` 报警开关区分得开）。改为**只认 14 个行为开关**，数值仍参与"套用"（套 A 时照样写 0）。本次起 `DetectPreset` 不再用于下拉回显，保留两处用途：说明行讲"当前生效配置像哪套预置"、关窗判定"看了没套用"。
- **工艺策略窗保存后界面不更新、关窗重开仍是老配置（`Views/ProcessPolicyForm.cs`）**：三处根因一起修 ——
  ① "自定义"预览原本**叠加自定义槽快照**（槽＝上次存的自定义方案），旧槽把当前真实值盖住 → 改回**看真实**（槽只服务【套用自定义】）；
  ② 开窗/保存/套用/导入后没有"按新真实重造预览"，预览仍按预置套一遍，预置的数值项（超时 0）盖回真实值 → 新增 `RebuildPreviewFromReal()`，五处成功后（开窗/保存节点/套用预置/套用自定义/导入）统一调；
  ③ 保存后右栏不重建、显示旧控件残留值 → 保存后统一 `RebuildEditors()`；自定义槽同步条件从"探测＝自定义"改成"无条件全量同步"（下拉停在哪一项都一样，改的永远是自己那套）。

### 为什么这么改

- 定点比例是协议事实，但**协议事实跟着设备型号走**：写死一个比例，等于赌现场永远只有一种控制屏。改成配置项后，"哪种屏配哪个比例"变成现场可查可改的一条设置，而不是埋在下一次的现场事故里。
- **温度与湿度各一份**（本次修订的核心）：厂商手册里**温湿度的小数位本来就可能不同**（常见 温度×0.01、湿度×0.1），之前"四路共用一个除数"等于赌两路精度一样 —— 碰上就必有一路错 10 倍，而且没法单独修。现在 `FanTempScale` / `FanHumidityScale` 各存一份，校准也一次只校一项。
- **配置口径用斜率、内部换算用除数**：设置表与 App.config 存 0.1 / 0.01 / 0.001 / 0.0001 / 1（与厂商手册"×0.01"写法一致，客户看得懂、手改不易错），内部换算仍走整数除数（与旧实现逐位一致，不会因 0.1 这种二进制不精确小数引入显示误差），两种口径的换算只在一处发生 —— 不搞两套算法、不让两套答案分叉。
- 缺省与非法兜底都收口到 `DeviceConfig.DefaultFanScale` / `ParseFanScale` → `NormalizeFanScale` / `IsValidFanScale` 一处（0/负数/非档位/超范围/非数字一律回缺省 0.1），解析层再兜一道 —— 手改配置文件绕过设置表校验时不会把温度变成无穷大或反号。
- **但"从设备直接读出比例"这条路走不通**（Modbus 不暴露小数位），所以另开一条**客户自助**的路：**屏显对照 = 现场自己就能校准**。开放给客户（不限角色）比"每次都要找开发改代码再发版"快得多。校准探针选**当前温湿度读数**而不是斜率寄存器：这两路本来就在读、零副作用；写斜率会改设备实际升降温速率，客户的工艺参数不该被一个标定动作动到。
- 数值项参与身份判定等于宣称"改一个数就换了一整套工艺"，与现场用法（各项目微调真空超时）相悖；A/C 的真正分界是压力报警开关，数值不必再当身份。
- **策略只有一套，就是"自定义"**（本次的核心）：预置 A/B/C/D 是代码写死的只读模板，用户改不了也改不到它；
  显示成"预置B"只会让人以为"我这套是预置B、改坏了就是改坏了B"，实际生效的永远是自定义那一份。
  把"当前策略"这个词从预置身上拿走，下拉就只剩一个含义：**当前生效的是自定义，预置只是可套用的模板**。
  套用＝把模板的各节点配置复制到自定义，语义也只有这一句，不再来回解释"切预置=换整套行为"。
- **说明行必须跟画布说同一件事**：画布显示的是生效配置，说明行就该讲生效配置（"内容与预置B一致"），
  不能拿"自定义槽"出文案 —— 槽是初始 A 快照时会说"与预置A一致"，而屏幕上正跑着预置 B 的现场值，
  两边打架时现场只会懵，用户不会去查是哪一层写错了。
- 预览层只负责"看"不负责"存"：显示值必须等于真实生效值，否则用户看到的和跑起来的是两套配置，比不显示更危险。自定义槽是"上次存的自定义方案"，一键套用时用，不该天天盖在画面上。
- **方案区大改的三条铁律（本次，用户点题"逻辑还是不对，很怪"）**：
  ① **一个控件一个语义** —— 下拉只回答"我现在看的是哪套"，按钮只做"把模板复制到自定义"。
  旧版一个按钮两种语义（停在预置＝复制、停在自定义＝回滚槽），文案与行为对不上，现场只能猜。
  ② **说是只读就真只读** —— 预置是只读模板，选中它右栏就必须禁用、保存必须禁用；
  旧版"只读模板预览值，保存即写入自定义"这种自相矛盾的提示最伤人：用户真敢改，改的还不是预置。
  ③ **不做对账腔文案** —— "内容与预置B一致/都不完全一致"是给程序看的，现场看不懂；
  说明行只讲"现在是什么状态、接下来怎么走"，"像哪套预置"这种"想知道再查"的信息放悬停提示。
- 回归：**2368 断言全绿**（方案区大改新增/改写：下拉顺序与"第一项=自定义"、预置下右栏编辑器禁用、
  预置下【保存本节点】禁用、套用按钮随视图启停、说明行两种文案、悬停"与预置X一致"、
  旧口径三件已删的反向锁；另把 3 条"说明行对账腔"断言改为"直白话"断言）。
  早前同批的 2364 断言记录见下方"策略只认自定义"条目；校准相关 45 条同前。
  另修一条**回归自身的偶发红**：`[策略P5] CSV记破空泄压` 读到 0 行 —— 别的测试线程正在往同一个
  `TestLog_*.csv` 追加写，`File.ReadAllLines` 默认独占共享，撞上就抛 IOException 被 `catch` 吞成 0
  （重跑又绿，看着像产品回归）。改为 `FileShare.ReadWrite` 共享读 + 读失败重试 5 次
  （`DeviceManagerIntegrationTests.countLines`），假红消除。

### 附：新增二次开发指导手册（纯文档，无产品代码改动）

> 纯文档新增，无产品代码改动，对外版本仍为 `2.0.0`（`BuildWatermark.ReleaseLabel` 未动）。
> 新增 [`docs/二次开发指导手册.md`](docs/二次开发指导手册.md)：架构六军规、通讯接入四设备调用链、主界面自绘画布与锚定微调、业务子系统、二次开发四张清单、构建测试发版、排障速查、文件索引与术语表，供后续基于本项目二次开发的人员（初级可读、0 到 1 可复刻）使用。
> 另做 `README.md` 瘦身：删除第 8 节版本历史大表（唯一出处收敛到本 CHANGELOG）＋全文件去版本流水账后缀（只讲现状不记沿革）＋删除已完成待办行；新增第 8 节构建与验证（MSBuild 命令/成功标准/csproj 登记/BOM 编码/一键回归脚本/运行时文件不入库说明）＋快速定位表新增 `AGENTS.md` 入口。
> 后续又将 `README.md` 改为产品门面：顶部一句话定位＋主界面大图＋"长什么样（图文导览）"四组截图（主界面/生产三步/工艺配置/追溯运维，全部取自 `docs/images/` 与培训三件套同源），技术栈/架构/目录/业务流/配置/构建等原有章节后移保留。
> 再后续：`README.md` 待完善项删"破空按钮待确认"（现场确认本机无破空阀；该引用指向的预研 Plan §3 G2 经查全文无此章节，属坏引用，一并去掉；破空通用开关 `VentValveEnabled` 默认 false 不动，有阀项目照常可用）＋批号条改精确（批号并非完全没落盘：CSV 行＋断电快照有，缺的是独立档案/启动定格/换批防错）；`StationSettingsForm(.cs/.Designer.cs)` 与 `InputLotForm.cs` 过期"功能待确认/TODO"注释同步收掉（只改注释，行为不动）。
> 再后续文档大扫荡（逐条对代码实测，多处过期已改；回归仍 2225 全绿）：B 预置标题"推荐首试"→"量产标准"（V1.106 轮转后 A 首位先试，B 挂"首试"与试用顺序打架；只改显示串，用例仅非空锁）；`AGENTS.md`（2097→2225 断言、规则变量 12→13 个两处、删已删除的预研 Plan 死链、tests 两份→三份用例源码）；SKILL（"明文兼容"→"明文不兼容回null"，与用例名对齐；用例源码改为两文件）；三份培训文档标题产品名改烧屏测试控制中心＋操作员版（批号删"或扫码"/删"或点ID绑定"/三规矩→四条/6.x→5.x/配方四数→五数/恢复加续跑口径/定格去SN）＋客户版（延时0删"保持常开"/超温默认不启用/定格加口径/B量产标准/头名加首字母/"已板" typo→"已被Y000占用"/验证文案对齐去向显示/设置分类对齐13个实际分类/保存节点→保存本节点/恢复加续跑口径）＋内部版（34/35两段版本流水账压成现状，消灭204×170矛盾/流程驾驶舱→工艺策略窗/补缺失的"九"十→九/十一→十/十二→十一及全部引用/ReleaseLabel行号与示例版本）；`docs/通讯接入.md`（设置表连线加草稿说明/风机未知兜底按两窗实际/公共参数只写不读/删"二期"）；二次开发手册（PolicyKeys 23→24/GUI标题B同步/气压表失败也启动/公共参数同步软件阈值/小数位47/72/批号框不接扫码/SN定格按口径/恢复加续跑/`ClassifyAlarm`三分支口径/快照清除条件/7.1对齐5.7步数/用例三份/BOM）；`README.md`（公共参数两边一起写/扫码枪出厂已开/备用映射串对齐出厂值）；`tools/auto_activate.*` 产品名（bat 保持 GBK）；`docs/images/18-ioremap.png` 原文件是错截（终端+微信弹窗），harness 直开连线页重截（含演示连线＋启用勾选）；`MainForm` 头图状态栏补全六段、`DeviceManager` 删"二期"、`SettingsForm` 分类注释 10→13 项。

## 2.0.0 — 首个正式版：产品改名＋任务栏图标同步＋右栏跟随预览＋停止复位即时刷屏＋压力报警两级＋策略最高优先级（2026-09-17）

> 本版为首个对外正式版本号（开发期中间态已压入本版，不单独发版）；
> 对外版本号（主窗标题/启动水印/崩溃日志）统一为 `2.0.0`。

### 改动范围

- **产品改名（`README.md`）**：产品名统一为烧屏测试控制中心，不再叫老化测试系统（"老化测试"仍是业务称谓，只改产品名；命名空间/目录等技术标识不动）。
- **主窗窗口图标绑定（`Views/MainForm.cs`：`LoadTaskbarIcon`＋构造赋值）**：任务栏取的是窗口图标（`Form.Icon`），不是 exe 嵌入图标——之前主窗从没设过 `Icon`，样式不可控。构造里从自身 exe 文件提取关联图标赋值，换 `app.ico` 重编即同步，永不分叉；拿不到（路径无效）回 null 保持缺省，一律不抛异常（构造期图标不能影响启动）。
- **自定义槽（`Services/ProjectProfile.cs`＋`Services/ProjectPolicyStore.cs`＋`Services/PolicyPresets.cs`＋`Views/ProcessPolicyForm.cs`）**：下拉末项去括号只叫"自定义"（`CustomTitle` 单源，说明/悬停/关窗文案/导出源选择同源）；自定义是独立槽（跟项目走，`Projects/<项目>/CustomPolicy.json`，`ProjectScopedFiles` 成员，新建项目自动拷），初始内容=A 快照（开关＋数值照抄 A，自由文本取种子现状），之后存成自定义即全量同步槽、A/B/C/D 动不了；预览/关窗判定同步认槽（选自定义即预览槽快照，槽空看回真实；关窗看了没套用照样问）；自定义说明按槽状态动态切（`IsCustomPristine` 纯函数：没改过回显"与预置A一致"，改过才显示差异文案，悬停同步）。旧槽缺 key 按 A 回填（只补缺的 A 管辖项，已有的不动；项目未上线，不兼容缺 key 的旧槽）。
- **工艺策略导入导出（同上＋`Views/ProcessPolicyForm.Designer.cs`）**：右栏新增"导出策略/导入策略"一行（与套用同色同高，编辑器下移 34px，底部按钮不动）；导出先弹小窗选源（A/B/C/D/自定义，缺省跟当前下拉），文件装全部跟项目策略 key（含 MES 映射/规则/报表自由文本：A/B/C/D＝预置叠加当前自由文本，自定义＝槽快照）；导入一律进自定义槽并即时生效（A/B/C/D 覆盖不了），脏先问存→解析过滤→逐项校验→SunnyUI 确认框明示落点→同一条 `PersistChanges` 路；只读模式可导不可入。
- **右栏跟随预览（`Views/ProcessPolicyForm.cs`：窗体级 `EffectiveConfig` 统一口＋`_previewConfig/_lastPresetId/_previewPending/_previewTitle` 四字段）**：右栏编辑器改读有效配置（预览??真实），与画布同源——下拉切到哪，画布和右栏一起看到哪；预览态状态条明示"当前为【X】预览值，保存即写入"。右栏有未保存修改时切下拉先问存/丢/取消（与切节点同规矩），取消即下拉弹回旧选项。
- **保存/套用/导入成功后先 `RefreshPresetRow` 再 `RebuildEditors`**：保存节点以前只重造画布预览、下拉还停在旧选项，画布按旧选项整幅重画，看起来就像"保存一个节点覆盖了所有节点"。现在成功后一律下拉重探测＋预览同步，再重建右栏（顺序不能反，否则右栏按旧预览建出过期值）。
- **停止/复位/急停即时刷屏（`Services/DeviceManager.cs`：`BroadcastCacheSnapshot`＋`MarkTestingCacheIdle`）**：停止/复位/急停成功后当场按缓存推一次全量广播，面板与右下角汇总立即刷新，不等下一轮 72 台轮询。只翻 Testing→Idle（完成待取料/故障留给报警复位清，点停止清不掉红蓝屏的既定语义不变），输出两位置 OFF 是刚写过 IO 的已知事实、面板阀/电块当场灭；压力值是旧值，下轮采集/快速跟踪自然补新。写失败保持原态可重试，绝不推（推了就是谎报已停）。
- **压力报警两级（`Models/DeviceConfig.cs`＋`Services/AgingSequencer.cs`＋`Services/PolicyPresets.cs`＋`Views/PolicyGraph.cs`＋`Dialogs/SettingsForm.cs`＋`App.config`）**：L1 压力报警开关（默认开）：关=阈值越限与真空建立超时全不报、负压阀保持常开（DI 触点/通讯失联/自定义规则不受影响），预置 A 默认关闭；L2 报警全关（默认关）：开=阈值/超时/DI/失联/规则/超温联停全不报，不断电不标故障（压住 L1），四预置默认全关只走手动/自定义（量产默认必须报警）。方向 true/false 原义不动，开关与方向正交；跟项目走（管辖 14 开关）。报警联动节点前两项即两开关，副标题直说关闭/全关。工艺策略窗布尔下拉显示关闭/开启、存 false/true（显示存储分离）。
- **策略最高优先级＋设置表双向同步（`Dialogs/SettingsForm.cs`＋`Views/PolicyGraph.cs`＋`Services/ProjectPolicyStore.cs`）**：项目层缺省 = A（Policy.json 缺的 A 管辖开关＋数值按 A 回填，新项目开箱即 A 行为；存过的值优先，显式配置永远赢；自由文本缺 key 保持机器缺省；内存缺省仍是现状）。加载 App.config→Policy.json 叠加（策略赢），落盘两边同走 `PersistChanges` 同一条路；设置表显示生效值（文件→A 缺省→机器，打开即当前策略值）；保存时真改了且有节点管的项，成功框点名"已同步到【某某节点】事项（策略优先，两边同值）"（`PolicyGraph.LocateKey` 单一出处，策略 key 人人有节点）。
- **回归用例（2097→2225 全绿）**：图标/自定义槽/导入导出/右栏跟随 60＋即时刷屏/报警开关/防挂起 25＋旧槽回填/生效对齐/全关/优先级点名 39（＋4 个新 Manager 的启动复用断言）；管辖 14 开关、布尔键 19 项；另修被波及的旧断言（枚举同步锁豁免名单、E15b/c 现场复位延时压力）。
- 发版脚本自读 `ReleaseLabel` 兼容无 V 前缀标签；调试包走 `-DebugPackage`（Release 重编＋不混淆＋不带 pdb＋验收 A/B/C 全过）。

### 为什么这么改

- exe/桌面图标是构建期埋进文件的，任务栏图标是运行期窗口的——两边本来就是两个口子，不绑一次就各说各话。绑完之后图标只有一个出处（`Resources/app.ico`），以后再换图标只换文件重编，任务栏自动跟。
- 落盘本身是增量的，从没写坏过其它节点——"保存覆盖所有节点"的误会是预览惹的：画布看预览、右栏看真实，两边数据源不同；保存后下拉不回显，画布按旧选项整幅预览。修显示层同源＋回显，不动落盘语义。
- 状态延迟的根因：停止/复位只改内存状态机，界面平时只靠采集广播刷新；72 台串行轮询一轮远超 1 秒，所以"点了没反应"。本地推的是 IO 已写成功的已知状态，不是预测，安全。
- 总开关独立于方向：true/false 都有含义（高于报/低于报），再塞第三态会撕裂老配置；L1 关不住 DI/失联/规则，只能再加一级 L2，但默认必须全关（fail-safe），预置也不带。
- 兼容不留：缺省（槽/生效）必须真正等于 A，只补缺的不动已有的，存过的值优先——文件里白纸黑字写了的，软件不能当没看见。

### 验证

- `build_and_test.ps1` 全绿（2225 断言）＋构建零 error＋终结器审计 HIGH=0。
- 反向验证：C 开关＋超时 0 但报警开仍是 C；L2 关时 DI 照报；显式 true 的文件不受缺省回填影响；改过其它项的旧槽回填后仍是自定义。
- 目检：工艺策略窗两张截图（B 预置态/自定义态）——导出导入按钮与套用同色同高无重叠，自定义去括号，画布跟随槽快照切换；从新 exe 提取 32px 关联图标与 `app.png` 同源确认。
- 注意：任务栏上若钉着旧英文名 exe 的图钉，exe 改名后它已失效，取消固定后重新固定新的`烧屏测试控制中心.exe`即可（Windows 按路径缓存图标，旧图钉不会自己变）。

## V1.106 — 中文 exe 名＋预置顺序轮转＋下拉即预览＋关窗套用提示（2026-09-16，用户：图标用中文命名烧屏测试控制中心；预置标题改A/B/C/D；下拉切档即预览；D改名常用且按B基准只关超时；常用放首位ABC顺延；关窗问要不要套用）

### 改动范围

- **中文 exe 名（`AgingTestSystem.csproj`＋`Properties/AssemblyInfo.cs`＋`Views/MainForm.cs`）**：`AssemblyName` 改`烧屏测试控制中心`（只改输出文件名，`RootNamespace`/命名空间保持 `AgingTestSystem` 不动，代码零改）；`AssemblyTitle`/`AssemblyProduct`/主窗标题同步中文。`Resources/app.ico` 用户更新版直接重编生效（新 payload 逐字节命中新 exe 即换新）。回归/发版/混淆/激活/截图工具链的 exe 引用同步跟改（含 `obfuscar.xml` 的 `Module` 行与发版包 pdb 名）；全局技能 `winforms-ui-debug` 附录 A 同步。无 BOM 的 `smoke_test.ps1` 加中文后补 BOM（PS5.1 无 BOM 按 ANSI 解析，中文路径变乱码致冒烟"exe not found"实锤；有 BOM 的文件同样改法正常）。
- **预置顺序轮转（`Services/PolicyPresets.cs`）**：A=常用（阀电同开保持常开，先试这个）/B=标准/C=宽松/D=严格。A 以 C 为基准 12 开关整套照抄＋本项目超时写 0（A 与 C 只差超时 0）。探测口径收紧：无数值项的预置只认 12 开关，带数值项的（A）数值也算身份（C 开关＋超时 0 即 A，超时非 0 即 C——不认数值就分不出来，`DetectPreset` 同循环加赛一轮）。项目未上线，改名换序直改，不写迁移分支（预置 Id 只活在下拉内存值与探测返回值，不进存盘）。
- **下拉即预览（`Views/ProcessPolicyForm.cs`＋画布）**：切下拉画布即换该预置画面——克隆真实配置＋套预置值的副本经 `SetPreviewConfig` 给画布（`EffectiveConfig` 统一读口，节点副标题/连线标签同走），真实 `_config` 不动、不标脏；"自定义"即清预览看回真实；保存/套用后按新真实重造预览（下拉选项不动）。
- **关窗套用提示（同上）**：预览了没点套用就关（X 与关闭按钮同路走 `OnFormClosing`＋`_closingConfirmed` 防重弹），弹 SunnyUI 确认框（`UIMessageBox.Show OKCancel`，签名按 SunnyUI 3.9.8 实测探针锁定，返回 bool）：确定=直接套用后关闭（脏先问存，被拦留在窗内看原因），取消=直接关闭；只对真 Show 过的窗弹（`_shownOnce`），构造冒烟/回归不扰民。
- **文案同步**：预置行标题"一键套用A/B/C"→"A/B/C/D"；"与A/B/C不一致"→"与A/B/C/D"；空选套用提示补 D；三份用户文档（操作员/客户/内部培训）预置含义同步新顺序。
- **回归用例（+23 断言，2074→2097 全绿）**：A 与 C 十二项全同、A 超时 0（成员/合流/副本/整包分流改走 A）、BCD 数值空、C 开关＋超时 0 探测为 A、A 回显选中＋场景常开、行标题 A/B/C/D、下拉预览（C/A 内容跟进＋真实不动＋不标脏＋自定义清预览＋`BuildPreviewConfig`）、关窗判定四态（他项问/即现状不问/自定义不问/空不抛）＋文案两路；`SettingsValidate` 的整包分流改走零门槛的 A（D 严格要超温上限＞0，缺省 0 会被组合校验拦）。

### 为什么这么改

- 现场默认工艺就是常开：以前 D 藏在末位且按 A 标准只松失压，开机先被 0 时长/空 SN/风机三道拦；现在 A=常用（宽松整套＋超时 0），不报警不断电，延时 0 即阀电同开（延时是配方项，预置按家规不动配方：无配方默认即 0，有配方按配方来，套用确认框与换挡指引两处写清）。
- 预览与关窗提示是防"套错/忘套"：以前下拉只换说明字，不点套用画布还是旧画面，关了等于白看；现在所见即套用后的样子，看中了忘点套用，关窗会拦下问一嘴。
- 数值算身份是轮转后的必然：A 与 C 开关一字不差，不认超时 0 就分不出来；B/C/D 无数值项，老"只认开关"行为不变。

### 验证

- `build_and_test.ps1` 全绿（2097 断言，0 失败）＋构建零 error＋真机冒烟（中文 exe 存活 18 秒）＋终结器审计 HIGH=0。
- 反向验证：C 开关＋超时 15000 探测为 C（数值不对即不是 A）；改 A 一项即自定义；关窗判定"预览即现状/自定义/空配置"三路皆不问。

## V1.105 — 预置D客户常开一键套用＋软件图标换新（2026-09-16，用户：直接预置一个配置，选一下就行；桌面图标换成图片样式）

### 改动范围

- **预置D·客户常开（`Services/PolicyPresets.cs`）**：12 开关照抄 A 标准，只动"老化失压→只记不停"（保持常开的核心）；另把本项目真空超时写 0（不限时等）。配方延时不归预置管：无配方默认即 0（阀电同开），有配方按配方来。套用 D 后当前配置即回显 D，不再是"自定义"。
- **预置数值扩展（同上＋`Views/ProcessPolicyForm.cs`）**：预置定义新增 `NumericValues`（只收 PolicyKeys 成员的策略数值；套用时与 12 开关同一条 `PersistChanges` 路进 Policy.json，不参与 `DetectPreset` 探测）。套用确认框的差异预览/校验/保存全走合流（`GetAllValues`）；确认文案补"配方延时项不动"。A/B/C 数值项为空，行为与旧版一致。
- **软件图标（`AgingTestSystem.csproj`＋`Resources/`）**：根目录散放的 `app.ico`/`app.png`（用户提供同款）搬进 `Resources/`（该目录此前为空，专收美术资源）；`ApplicationIcon` 指过去，exe/桌面/任务栏图标全换新（主窗体未单独设 Icon，跟 exe 走）。ico 为合法单尺寸 256，经字节级验证编进 exe（payload 全长命中＋提取引导图目检同款）＋构建通过。
- **回归用例（+20 断言，2054→2074 全绿）**：预置 4 个顺序 A/B/C/D、A/B/C/D 套用探测往返、D 与 A 只差失压开关、D 数值超时 0（成员/解析/校验/副本/合流）、ABC 数值空、D 零门槛组合校验、D 整包分流保存（内存＋落盘）、下拉 5 项、自定义索引顺延 4、D 回显选中、无配方默认延时 0 阀电同开进 Aging。

### 为什么这么改

- 现场要"选一下就行"：以前切预置只换 12 开关，超时 0 还得手配一步；D 把开关＋超时 0 打包，一键套用即客户常开（配方延时填 0 即阀电同开，无配方默认即 0）。
- D 与 A 只差一项（失压不停），其余门槛/追溯/完成口径全按 A 量产标准：客户没表态的开关不动，不替现场做主；有异议改 D 的数据行即生效（预置是纯数据）。
- 出厂缺省不动（仍是自定义，回归锁保留）：D 是套用项，不是新缺省；要出厂即 D 另行定。

### 验证

- `build_and_test.ps1 -Affected` 全绿（2074 断言，0 失败）＋构建零 error＋真机冒烟。
- 反向验证：D 探测只认 12 开关，超时改回 15000 仍回显 D（数值不算身份）；缺省配置仍回显自定义。

## V1.104 — 真空建立超时可关闭：0=不限时等，设置下拉+跟项目走（2026-09-16，用户：延时设0就阀电同开保持常开、不要报警断电）

### 改动范围

- **0=关闭语义（`Services/AgingSequencer.cs`）**：`IsVacuumBuildFailed` 宽限 `<=0` 直接回 false（不限时等，永不判建立超时）。宽限本身去不掉：去掉=开阀首轮常压即按越限报警，正常抽真空 3~5 秒也误报；15 秒就是干这个的。关闭后只靠老化阶段失压报警+人工停止兜底；与 `SkipVacuum` 全程豁免不同——建成后失压仍照常报警断电（端到端 S15 锁）。
- **设置表可输入下拉（`Dialogs/SettingsForm.cs`）**：`VacuumConfirmTimeoutMs` 移出数字微调框，改可手输下拉：首项"0（关闭）"存 0，常用档位 5000/10000/15000（默认）/30000/60000，手输任意 0~600000；手输 0 等同选关闭。`ValidateValue` 独立分支锁 0~600000，负数/非整数/超限保存即拦并指明 0=关闭；手改文件绕过的负数由启动钳制。`Grid_DataError` 补 ComboOption 感知（自定义值补同类型项，回显与保存口径一致）。
- **跟项目走（`Services/ProjectPolicyStore.cs`＋`Views/MainForm.cs`）**：`VacuumConfirmTimeoutMs` 进 `PolicyKeys` 名单（数字项，无策略下拉，同步锁按 `VentValveDoPoint` 口径豁免）：设置表与工艺策略窗（抽真空节点文本框）走同一条 `PersistChanges` 分流，保存即写当前项目 `Policy.json`；机器缺省 15000 不动。`MainForm.LoadConfig` 读 App.config 时负数不赋值、叠加后负数钳回 15000（保存拦不住手改文件，启动兜底；项目切换热更同路）。
- **画布副标题（`Views/PolicyGraph.cs`）**：抽真空节点超时 0 显示"超时 0ms（关闭）"，与设置表下拉首项对得上；缺省 15000 文案不变。
- **回归用例（+22 断言，2032→2054 全绿）**：零宽限旧语义翻转（启动/久等/负数/到位皆不失败）、校验矩阵（0 与档位过/负数拦/非整数与超限拦）、名单锁（含跟项目+数字豁免）、可输入下拉分发 4 条、不在数字键表、策略分流保存 3 条、关闭态副标题、端到端 S15 五条（超窗在测+阀电常开+到位关宽限+建成后失压照常断电）。

### 为什么这么改

- 客户工艺要"延时 0 就阀电同开、保持常开、不要报警断电"：这是两个开关的组合——配方延时 0（阀电同开，已有）＋本项超时 0（不判建立超时，本次）。超时 0 只关"建立超时"这一判：建成前不限时等，建成后失压仍停机报警；真要全程不关阀（失压也不停）是另一个开关 `AgingPressureLossPolicy=KeepRunning`（B 预置已有），按项目套，不在本版默认里动。
- 预置 A/B/C 不动：预置只动 12 个行为开关、不碰时长/阈值类数值（设计原则），超时值跟项目各配各的。

### 验证

- `build_and_test.ps1 -Affected` 全绿（2054 断言，0 失败）＋构建零 error＋真机冒烟；终结器审计 HIGH=0。
- 反向验证：超时改回 600ms 即回到"宽限耗尽报警断电"（S14/场景2 原用例不动，仍锁旧行为）。

## V1.103 — 气压表离线加速：24 台离线约 2 分钟才出数 → 首屏秒出＋整轮约 24 秒（2026-09-16，用户：72 个气压表离线多时连接数量显示太慢）

### 改动范围

- **轮询零重试（`Services/ModbusRtuBarometerReader.cs`）**：`Connect` 建主站后
  `_master.Transport.Retries = 0`（NModbus 缺省 3 次）。离线台单次代价从
  超时×4＋重试间隔（≈5 秒）降到≈1 个超时（默认 1000ms）；24 台离线首轮从≈2 分钟
  降到≈24 秒。漏读由下一轮 1 秒采集自然补，比单轮内重试划算。
  写阈值仍保留重试（`SetThreshold` 内临时抬回 3 次、用完恢复，低频人工操作不降可靠性）。
- **逐台即时刷新＋节流进度（`Services/DeviceManager.cs`＋`Interfaces/IBarometerReader.cs`）**：
  接口新增 `SingleReadCallback`（4 个实现类同步跟：真实/Mock/Fake/DocShot），
  `ReadAllData` 每读完一台调一次；采集侧成功台立即刷新在线时间戳（真实读取时刻），
  首轮首个成功立即广播＋之后每 400ms 广播 `OnScanProgress`。以前整轮读完才刷一次，
  健康表的数据明明几十毫秒就读到也要等 2 分钟才显示；现在在线数从 0 开始实时爬。
- **在线窗口自适应（同上）**：`OnlineFreshnessSeconds` 常量 10 改按上轮实测耗时自适应
  （`ComputeOnlineFreshnessSeconds` 纯函数：2D＋2 秒、下限 10、上限 300）。
  以前长轮询（>10 秒）下两轮间隙在线数掉零再弹回；Mock/全在线时恒为 10，老行为不变。
- **状态栏实时显示（`Views/MainForm.cs`）**：订阅 `OnScanProgress`，首轮完成前显示
  "扫描中 M/N"，之后切回"在线 M/N"；0 台红色只在首轮完成后判（扫描中途的 0 不闪红）。
- **回归用例（`DeviceManagerSweep`）**：窗口纯函数 7 条＋慢 Fake（8 台×150ms）集成 9 条
  （进度先于整轮、带总数/首轮标记、最终在线 8 台、耗时与窗口一致），共 16 条。
- **串行说明**：72 台"串行轮询"不是 bug——RS485 是半双工共享总线，必须一问一答，
  并行会帧交叉 CRC 错（`ReadAllData` 注释＋通讯接入.md 已写明）。不断总线物理约束，
  本次只压"每台等待"和"整轮才显示"两头。

### 为什么这么改

- 现场 24 台离线≈2 分钟的账：每台离线代价＝1000ms 超时×（1＋3 次 NModbus 重试）
  ＋重试间隔≈5 秒，24×5≈120 秒；且首轮没扫完在线数恒为 0（`_lastGoodTimes` 整轮后才写、
  广播一次），体感就是"2 分钟才显示数量"。两处各砍一刀：单台 5 秒→1 秒（零重试），
  显示从"等整轮"→"逐台爬"（进度事件）。
- 不降可靠性：读是 1 秒周期的连续轮询，偶发丢帧下一轮即补；写是低频人工动作，
  保留重试。Head-of-line 仍在（离线地址靠前会挡后面健康表），但每台最多挡 1 秒，
  可接受；不做重排序（"地址即工位"的直观性比那几秒重要）。

### 验证

- `build_and_test.ps1 -Affected`（DeviceManager*/MockDevices/ModbusConvert 等影响面）全绿，
  构建零 error＋真机冒烟；全量断言 2016→2032（＋16）。
- 反向验证：`Retries` 改回缺省即回到"每台约 4 超时"（用例只锁窗口函数与进度顺序，
  不锁 Transport 缺省——那是第三方库行为，构建即验存在性）。

## V1.102 — 通讯测试窗 1280x1024 小屏适配：按钮行不再被页签盖住（2026-09-16，用户：工控机上连接测试一整行按钮不显示）

### 改动范围

- **页签改 Dock=Fill（`Dialogs/CommunicationTestForm.Designer.cs`）**：以前页签是绝对定位
  780x713，窗体在小屏上被收高后与底部 Dock 面板重叠，页签 z 序在前盖住整行按钮。
  改 Fill 吃中间剩余区（z 序最前、最后布局，`AddPage` 后补 `BringToFront` 并写清注释），
  布局层面永不重叠；三页开 `AutoScroll` 兜底。
- **窗体收高（同文件）**：`ClientSize` 780x1100→780x950、`MinimumSize` 780x1000→780x800、
  底部面板 312→200（按钮行＋132 高日志）、`ZoomScaleRect` 同步 800，在 1280x1024
  工作区（984 高）内一次装下，不再触发收高。
- **九宫格灯 56→52px（`Dialogs/CommunicationTestForm.cs` 两处）**：九排总高 656→604px，
  收高后的页（一页约 635px）内装下不滚动；4 字灯名在 52px 圈内照常装下。三页同尺寸。
- **回归用例（`UiFinalizerV172_14Tests`）**：页签 Dock=Fill＋设计高≤950/最小高≤800＋
  九宫格 604 高一页装下＋按钮在面板内，共 4 条（只构造不 Show）。

### 为什么这么改

- 1920x1080 上窗体 1100 高只被任务栏裁掉 60px 日志尾，按钮行恰好幸存；1280x1024 上
  窗体被收高 56px，页签底部 56px 正好压住按钮行，harness 像素实锤（按钮行绿像素修前 0、
  修后 107，`GetChildIndex(tabControl)==0` 在前）。
- 只调 z 序（把底面板提前）不够：下次再收高还会叠。Dock Fill 让"重叠"在布局上不可能发生，
  收高只会压缩页签区（不足时页内滚动），按钮行永远可见。

### 验证

- `build_and_test.ps1` 全量 **2016 断言全绿**（基线 2012＋新增 4），构建零 error＋真机冒烟。
- harness 真窗截图（1280x1024）：5 按钮＋九排灯＋日志一次可见；反向验证：改回绝对定位即红
  （Dock 断言 FAIL），确认锁的是本次根因。

## V1.101 — 通讯测试窗三页统一：打开自动同步真值＋手动失败弹框回滚（2026-09-16，用户：首次灯全灭对不上现场＋开关失败无提示）

### 改动范围

- **打开自动同步现场真值（`Dialogs/CommunicationTestForm.cs`）**：首次打开连接成功、以及中途断线重连成功时，
  自动读回 0x2000~0x2009＋预留 DI，三页灯第一次就与设备一致，不用先点"读取状态"。读放后台线程、
  上灯切回 UI 线程，遍历运行时自动让路；失败只记日志不弹框（自动动作不打扰用户）。
- **手动开关失败弹框＋灯回滚（三页统一）**：负压/载台点灯、预留 DO 点灯写入失败或未连接时弹框明示
  （通道名＋想做的动作＋原因＋下一步），灯自动弹回操作前状态；`WriteRegister`/`WriteDoRegisters` 改返回 bool
  供调用方决策。遍历/状态定时器仍只走日志（后台动作不弹框）；全部关闭失败给一条汇总提示，
  并后台自动拉一次真值把灯弹回，不留"灯灭着、设备开着"的误导。
- **`docs/通讯接入.md`**：通讯测试窗行追加自动同步＋失败提示说明。

### 为什么这么改

- 以前打开页面三页灯全是构造缺省的灭态，与现场真实输出对不上，必须手点"读取状态"才准；
  手动点灯写失败（断线/未连接）只在日志里记一行，灯却保持拨动后的状态，现场以为动作已执行。
- 自动同步只在"已连接"后做一次，遍历接管灯时让路；失败提示只给手动动作，批量/后台动作不弹框刷屏。

### 验证

- `build_and_test.ps1` 全量 **2012 断言全绿**（基线 1999＋新增 13：未连接写返回false 1、关后写返回false 1、
  负压灯回滚双向 2、预留DO回滚 1、预留DO/DI存在 2、DI快照点亮 1、提示入口存在＋关后静默 2、
  自动同步入口＋后台收尾 2），构建零 error＋真机冒烟＋终结器审计 HIGH=0。
- 反向验证：回滚 helper 在旧逻辑下不存在（反射即红），确认锁的是新行为。

## V1.100 — 启动卡死与心跳刷屏治理（2026-09-16，用户：扫码枪阻塞状态显示＋72 台只认 48 台）

### 改动范围

- **启动不再等扫码枪（`Services/ScannerService.cs`＋`Views/MainForm.cs`）**：
  `Start()` 建完定时器/热插拔窗口即返回，WMI 搜索＋串口 Open 转线程池（加 `_connLock` 只锁串口对象与状态，
  WMI 不持锁；Tick/插拔消息只做转发，防重入不叠任务）；主窗改为 UI 线程先启动扫码枪、再后台启动设备采集，
  两路并行。`TryReconnectNow` 保留同步口径但有界等待 3 秒（无设备时不等完分钟级全量搜索）。
- **连接先报、首轮后采（`Services/DeviceManager.cs` 的 `Start`）**：定时器启动＋`OnConnectionStatusChanged`
  上报提到首轮 72 台采集之前；首轮采集放后台（与定时器同 `_collectLock` 防重入），完成后记一条
  "在线 X/Y＋离线台号＋耗时"诊断（`GetOfflineIds`＋纯函数 `BuildFirstPollSummary`）。
- **心跳只记边沿**：`ScannerDebugLog` 发货值 `true`→`false`（与代码缺省对齐；误开是每 3 秒一条心跳刷屏的直接原因），
  心跳明细改为端口快照变化才记一行；复查其余三路（IO/气压表/送风机重连、风机节流、电表/单台读失败）本来就是
  边沿＋静默，不动。设置表说明同步加长。
- **`docs/通讯接入.md`**：扫码枪节（后台心跳/必须 UI 线程启动的准确含义/边沿日志）＋气压表排障行（在线少于上电数的分段排查）。

### 为什么这么改

- 现场 LOG：10:16:01 三路连接成功，10:17:58 才打出扫码枪"未找到"，近 2 分钟里气压表/送风机状态刷不出来、
  只有 IO 的 LOG 可见。根因两层：①扫码枪 WMI 搜索跑在 UI 线程，卡住全部 `BeginInvoke` 状态刷新；
  ②`StartDevicesInBackground` 里扫码枪排队等 72 台首轮同步轮询（离线台逐台 1 秒超时），`DeviceManager.Start`
  的连接事件又排在首轮之后。现象上就是"打开软件只有 IO 能显示，其他都要等扫码枪那句话"。
- 72 台上电只认 48 台：全仓无 48 台上限（`TotalBarometers`=72 直通到底），24 台是逐台读超时无回包。
  常见为从站地址拨错/尾段接线断/终端电阻/总线负载超限（单段 485 带 72 台吃力）/供电不足；
  以前 LOG 看不出是哪些台，现在首轮行直接报台号，现场按"尾段集中查接线、散布查负载供电"分流。

### 验证

- `build_and_test.ps1` 全量 **1999 断言全绿**（基线 1987＋新增 12：启动排序 3、离线清单 6、扫码枪非阻塞＋不刷屏 2、
  另 `BuildTestManager` 内带 1），构建零 error＋真机冒烟＋终结器审计 HIGH=0。
- 回归反向验证：启动排序用例在旧顺序下必红（首批先于连接），确认锁的是真行为。

## V1.99 — 工控机一键激活脚本（2026-09-15，用户：每次手动激活太麻烦）

### 改动范围

- **新增 `tools/auto_activate.py`（纯标准库，Python 3.6+ 免装依赖）**：拷到工控机程序目录双击即完成全部四步
  （读 CPU 序列号→算设备码/激活码→备份并写入 `MainSetting.ini [RunHash]` 双键→回读重算状态校验），
  默认永久激活，`--mode trial` 走 30 天试用，`--dry-run` 只算码不写盘。
- **同步新增 PowerShell 版 `tools/auto_activate.ps1` + 双击入口 `tools/auto_activate.bat`**：
  与 Python 版同逻辑（四码逐字一致，已交叉验证），只用 Windows 自带功能
  （PS2.0 语法兼容，WMI 双路：`Get-CimInstance` 不存在时回退 `Get-WmiObject`），
  工控机免装 Python 也能跑；双击 bat 即永久激活（`-Mode trial` 试用、`-DryRun` 试算，
  参数经 `%*` 透传）。ps1 带 UTF-8 BOM（PS5.1 无 BOM 解析中文直接 ParserError）；
  bat 例外用 GBK + CRLF 无 BOM（cmd 母语格式：UTF-8 bat 在 LF 下注释行会被拆散执行、
  带 BOM 则首行 `@echo off` 报"不是内部命令"，GBK 是唯一干净解，改它必须保持该格式）。
- 公式与 `Services/SoftwareActivation.Encrypt` 逐字节一致（MD5 前 15 字节 hex，30 字符），
  写盘走 kernel32 INI API（与产品同一条路，不破坏 ini 其它段）；RunHash1（设备绑定）与 RunHash2 一次写齐，
  新机不再需要出厂手写第一键。脚本随维护人员走，不发客户。

### 为什么这么改

- 原来每次激活要四步手工（授权窗抄设备ID/设备码→回办公室用《获取激活码》工具算码→
  回工控机输入点激活→出厂手写 RunHash1），跑一台折腾一趟。公式是确定性的，
  工控机本机自算自写即可，打印出的四码与《获取激活码》工具一字不差，可存档备查。

### 验证

- 24 项 Python 自检全绿（回归用例同字面 Encrypt 向量 `""`/`"a"`、公式关系式、
  永久/试用/新设备/过期四状态、kernel32 与文本兜底两路 ini 往返且其它段保留）。
- 本机端到端三轮全绿：`--dry-run` 只算不写、`--ini` 临时文件永久激活回读"永久使用"、
  重跑幂等（自动备份 `.bak.时间戳`）、`--mode trial` 回读"试用中，剩余 30 天"。
  PowerShell 版同样三轮全绿（永久/重跑备份/试用），且四码与 Python 版逐字一致；
  bat 经 `cmd /c` 实测零报错零回显（修过两轮：LF 换行拆散注释行、BOM 顶掉 `@echo off`）。
- `build_and_test.ps1 -Affected` 全绿：构建零 error + 真机冒烟存活 18 秒 +
  影响面模块 DeployDiagV188_9（水印版本唯一受改动影响的模块）22 断言全过。

## V1.98 — 公共参数负压值悬停说明（2026-09-15，用户：小白能快速上手）

### 改动范围

- **公共参数窗负压值加 tooltip（`Dialogs/CommonParameterForm.cs`）**：说明与设置表同源
  （`SettingsForm.GetDescription("AlarmPressureThresholdKPa")`，超 40 字走 `WrapTooltip`
  换行；标签+数值框双挂，长说明停留 15 秒），小白悬停即懂"写两边/符号方向/配方回退"。
- **负压阈值说明升级为小白版（`Dialogs/SettingsForm.cs` 的 `_descriptions`）**：
  原来只有"报警压力阈值（kPa，如 -5）"一句话；现讲清全局 72 台共用、保存同时写
  仪表硬件（0x0010）与软件判定、方向举例（-3 报警/-7 到位）、配方回退。设置表说明列同步变长。

### 为什么这么改

- 现场问"负压值设的是什么、-1 报不报警"：方向（大于报警）与"写两边"口径只活在代码注释里，
  界面无处可查。说明进界面，悬停即得，不用翻文档问人。

### 验证

- `build_and_test.ps1` 全量 **1987 断言全绿**（基线 1980 + 新增 7，
  含 tooltip 双挂/写两边/-3 -7 方向/配方回退/换行≤40/停留 15 秒），构建零 error + 真机冒烟存活。
- 踩坑：本窗 Designer 的 `components` 恒为 null（无托管组件），`new ToolTip(components)`
  抛 ArgumentNullException（UiStyle/UiFinalizer 两模块红）→ 改无容器 + `Disposed` 事件释放
  （`Dispose(bool)` 在 Designer 已定义，.cs 不重复 override）。

## V1.97 — 全仓稳定大扫荡（2026-09-15，用户：从头到尾过一遍，要绝对稳定0BUG）

### 改动范围

- **编排先写后清收敛（`Services/DeviceManager.cs`）**：复位改为先写阀电 OFF、成功才清状态，
  写失败的台保持原态可重试（以前先清后写，阀电还开着软件已回空闲）；
  完成路径裸写包 try/catch，变迁收归 `CompleteDeviceInternal`（bool 返回），
  写失败保持在测下轮重试，不"假完成"（以前采集侧预清 testing，硬件没关软件已退出）；
  急停/放弃恢复写失败只关破空阀+记失败事件后重抛，状态不清快照不删（看得见没停掉）；
  启动上电失败回滚补全定格字段；停止补清报警边沿三件；完成/报警补 `ResetStation`。
- **时钟/越界/时长口径**：在线数与风机节流负跨度钳零（拨慢时钟不再误在线/饿死风机）；
  采集主循环按状态数组实长钳 `laneCount`、`ProcessTestingProgress` 入口越界守卫
  （热更窗口总数已变数组未重建不再抛穿整轮）；烧屏时长 `(int)` 截断改 `Ceiling`
  （0.5 秒不再截成 0=不限时长，与延时侧同口径）。
- **规则表达式节点预算（`Services/RuleExpr.cs`，MaxNodeCount=400）**：
  平坦长链（1+1+…）解析零消耗但求值左斜树递归=节点数，同样 StackOverflow 不可捕获；
  建节点处计数，超限保存即拦。正常规则几十节点无感。
- **持久化收敛**：`UserManager` 用户/记住登录改 `BaseDirectory` 绝对路径+`BaseDirOverride` 缝
  （快捷方式起始位置一变不再写散丢账号）；策略视图布局改原子写；
  工位缓存加脏读指纹（路径+长度+写时间，手改即生效）；操作日志写失败记 Debug+计数；
  历史窗读侧按引号闭合拼合多行记录（详情含换行不再整行丢弃）；
  7 个自由文本策略补 App.config 机器缺省读取（以前配了永不生效，直写赋值避混淆反射）。
- **Mock 口径收敛**：风机 `Connect(null)` 拒绝（与三兄弟一致；使能决策归装配层，
  显式注入优先于开关）；电表桩断开返回 null（与接口"null=读失败"一致）；
  IO 模拟实现取反语义+状态数组加锁（极性配错不再 Mock 全绿真机全红）；
  气压 Mock 填充列契约写入类注释（防假绿）；电表 Mock 释放走 Disconnect。
- **设置表校验收紧（`Dialogs/SettingsForm.cs`）**：映射表脏文本保存即拦；
  停止位只认 1/15/2；温度上限 0~200 与输入格同口径；密钥说明同步 DPAPI 现状。
- **UI**：主窗退出时先关"连接中"提示（防退出竞态孤儿窗）；5 个设置小弹窗补高 DPI 三要素；
  目检 5 弹窗+设置窗截图全过（构造/基准 6x12/无越界/文字完整）。
  工位面板左侧标签与右侧同行框上下居中：标签原来 Point 顶对齐直画、值框文本框内
  垂直居中，两边口径不一差 1~2px；改标签与标题同走矩形 VerticalCenter+NoPadding、
  矩形按正文字实测行高（10pt 约 19px＞16 高框）以同行框中心为基准居中
  （纯函数 `CenterRectOn`+`ComputeLabelRect` 可单测），行高随字体/缩放实测缓存，
  字比框高时上下对称溢出到空白处不裁字，基线与值框文本天然重合。

### 为什么这么改

- 四路审计（Mock/编排/持久化/UI释放）共 30+ 项，修的是"静默分叉"类：
  软件显示已停/已完成/已复位、硬件阀电还开着——现场最危险的就是"以为停了"。
  口径统一为：写失败一律保持原态+记事件+可重试，抛不抛只差在调用方能不能当场弹框。
- Mock 与校验的缺口都是"测试全绿、现场翻车"型：取反、null/NaN、停止位 7、映射脏文本，
  全部在保存/连接时拦下，脏值到不了运行时。
- 风机 Mock 的 FanEnabled 守卫回退过一次：注入优先于开关是装配层契约，
  Mock 越俎代庖反而打断扩展用例——契约归位+用例锁定，下次不犯。

### 验证

- `build_and_test.ps1` 全量 **1980 断言全绿**（基线 1918 + 新增 62，
  含复位/完成/急停失败保持、亚秒 Ceiling、节点预算、取反、指纹、多行拼合、用户隔离缝、
  标签中心对齐 10 条），
  构建零 error + 真机冒烟 18 秒存活。
- UI 探针：5 弹窗 AutoScaleDimensions 构造后仍 6x12、控件无越界、PrintWindow 文字完整；
  工位面板原尺寸 PrintWindow 目检（编号/真空压力/SN/配方/延时/烧屏六行标签字形完整、
  与同行框居中，设置按钮文字完整）；
  RuleList 失焦自关在探针里需 Show 后立即取（环境约束，非产品问题）。
- 终结器审计 `audit_finalizer_risk.ps1` HIGH=0。
- 回归 skill 回流：用例与覆盖表已同步，`get_affected_modules.ps1` 无需加文件（未新增产品文件）。

## V1.96 — 工位面板五处目检微调（2026-09-15，用户五点：设置按钮太宽与左框重合/延时烧屏字太小/每行上下居中/上电真空挤/配方框挤，目检定稿）

### 改动范围

- **设置按钮 46→42 宽**（`Models/PanelLayoutConfig.cs`＋头图/回归同步）：
  字 12→11pt（"设置"实测 39px，框内左右各留 1.5px，完整显示是底线），
  左缘 149→153，与延时框右缘 148 拉开 5px（含两边框白缝 4px，探针逐像素验证），不再看着连在一起。
- **延时/烧屏时间值 9→9.5pt、框 72→74 宽**：时间串"00:00:00" 9.5pt 实测 65px，
  框内文本区 74-6=68px 刚好装下（含最宽"88:88:88"），标签仍 10pt 不动。
- **上电/真空块高 18→20、配方框高 16→18**：10pt 字实测 19px 高，原 18/16 框上下各裁 1~3px 看着挤；
  20/18 框带真实数据截图无裁切、无省略号（配方长名仍走省略号是设计）。
- **面板内容 140→144、行高 148→152**：新链 Y=真空 4/压力 30/电流 50/SN 54/配方 79/
  延时 102/烧屏 120/按钮 101，交接缝仍 9、底边距仍 7；
  开电流整链 +16（160 高：SN 70/配方 95/延时 118/136/按钮 117）。
  行全选按钮高 139→143（内容高-1 口径不变）。
- **每行上下居中**：五组标签（压力/SN/配方/延时/烧屏）本就走 VerticalCenterAlignTo＋offset -1，
  探针逐项验算期望 Y 全对，改框高不用手挪标签（机制不变，本次只驗收）。
- **回归期望同步**：缺省 144/行 152、开电流 160/168、电流行 (74,50)、按钮 (153,101,42,36)、
  高度+10（154：按钮 111/配方 89/交接缝 19/延时 112/130）、
  行缝 y∈[146,152) 测 149、底边 143、内容 1720×1368（挂载 600/1368、去标题 845/1368）；
  800×600 宿主窄边仍是纵向，正文字号期望 4.50→4.39pt。
  另修中断遗留的错误期望（按钮 Y/配方 Y/交接缝/延时 Y 按 144 基准重算，旧值是 140 基准的残留）。

### 为什么这么改

- 五处都是"一屏看全"铁律下的缝里挤油：面板 +4（+2.9%），zoomX 不变（宽未动）、
  zoomY 0.450→0.439，窄边仍是纵向，字号 4.50→4.39pt 微降 0.11pt，
  肉眼不可辨——**状态栏不用压，字号不用动**（延续 V1.95 探针结论）。
- 按钮只收 4px：42 已是 11pt"设置"完整显示的底线（40 实测上限），再窄就顶字；
  间隙 3→5px 是"看着分开"的最小值，省出的宽度已在 V1.91 让给标签列。
- 时间字只加半档：10pt 几何上塞不进 74 框（71px＞68px），9.5pt 是框宽允许的上限；
  数字笔画简单，小半档照样清楚（harness A/B 口径）。

### 验证

- 几何探针：GapDelayToButton=5、五标签居中全 OK、"00:00:00"65px≤68px、"设置"39px≤40px。
- 真窗截图（zoom=1，1 号上电绿＋真空开绿＋真实数据、2 号下电＋真空关）：
  按钮白缝清晰、时间串完整无截断、第一行/配方/时间行无交叠无裁切。
- `build_and_test.ps1` 全量 1918 断言全绿（含冒烟）。
- 用户教程配图同步：DocShot 重跑 18 张全换 V1.96 最新界面（01-main 含新按钮/时间字/加高块；
  13-activation 稀疏表单误报 BLANK，人眼确认三框＋激活按钮＋设备码收工），
  操作员版授权节补"演示机示例"注明，三份 PDF 重转，check_docs.py 全绿。

## V1.95 — 工位面板加高 128→140（2026-09-15，用户：每格 height 加大、控件上下太挤；空间不够可压状态栏，目检调）

### 改动范围

- **面板内容 128→140、行高 136→148**（`Models/PanelLayoutConfig.cs`＋头图/回归同步）：
  上链间隙各 +2（压力上隙 4→6、电流/SN 下隙 2→4）、交接缝 SN→配方 3→9；
  新链 Y=真空 4/压力 28/电流 48/SN 52/配方 77/延时 98/烧屏 116/按钮 97，
  底边距仍 7、配方→按钮仍 4，开电流整链 +16（156 高：SN 68/配方 93/延时 114/132/按钮 113）。
  行全选按钮高 127→139（内容高-1 口径不变）。
- **回归期望同步**：缺省 140/行 148、开电流 156/164、电流行 (74,48)、
  行缝 y∈[142,148) 测 144、底边 141、内容 1720×1332（挂载 600/1332、去标题 845/1332）；
  800×600 宿主窄边翻成纵向（600/1332＜800/1720），正文字号期望 4.65→4.50pt。
- 另顺手修两处注释过期值：行全选按钮高"=169"→139、MainForm 电流行注释 128→144 改 140→156。

### 为什么这么改

- 纵向余量探针：1280 窗下 zoomY/zoomX=1.21，内容高可再涨 21% 字号才动；
  本次 +8.8%，zoomY 0.75→0.69 仍高于 zoomX（0.62），字号原地不动——**状态栏不用压**。
  状态栏 30 里是 22px 高的 StatusStrip（6 个文本项），压到 26 在 100% DPI 下能装、
  但高 DPI 下本来就紧，余量够就别动它。
- 单纯加面板高只会撑大交接缝（上链锁定是 V1.77 定死的），所以加高量拆成"上链间隙各 +2＋交接缝 +6"，
  最挤的两处（压力→电流 2px、SN→配方 3px）物理分别约 1.5→2.8px、2.2→6.2px。
- 物理行高不变（918/9=102px，铺满一屏是铁律）：涨的是逻辑间隙占比，值框物理矮约 8%，字号不动。
  这是"一屏看全"和"松快"之间的固定 trade-off，再想松只能动行数/滚动条（另议）。

### 验证

- 真窗探针：CONTENT=1720×1332、ZOOM=0.6198/0.6892、链 Y 全对、交接缝 9；
  整屏截图 9 行无交叠无截断、SN→配方白缝肉眼可见。
- `build_and_test.ps1 -Affected` 影响面子集全绿（详见 SKILL 踩坑：窄边翻转一条期望已同步）。

## V1.94 — 右侧收到 16%＋选中框 18（2026-09-15，用户：右侧能多窄就多窄/站内字糊放大/选中框放大，对勾最好保留，目检调）

### 改动范围

- **右侧 0.19→0.16、上限 280→240、下限 180→200**（`Views/MainForm.cs`）：
  按钮宽=右侧宽-38 是固定关系（分组边距 8＋按钮左右留白 30），最长文字"下料判定（选中台）"
  实测 151px；按钮逐档压窄目检：162 不断字、155 贴边，故右侧 200 即底线（按钮 162）。
  常用屏右侧约 204（按钮 166），回归期望同步（1394→223、1360→218、1274→204、
  1914→240、兜底 1400→224）。
- **选中框 14→18，对勾保留**（`Models/PanelLayoutConfig.cs`＋`Views/WorkstationGridView.cs`）：
  框与真空块同高同顶（TopMargin 6→4，Y=4），✓ 仍用正文字居中画；
  真空块被左推 4px（X=127→123），下电块双端锚定自动收 49→45（"上电"37px 各留 4px）。
  备选"绿底无勾"不用：框大了勾看得清。

### 为什么这么改

- 站内字糊的根因是 zoomX 綁定（1280 窗下 zoomX 0.598＜zoomY 0.75，字号=10pt×窄边）：
  右侧每窄 10px，zoomX 涨 0.006、正文涨 0.06pt；收到 204 后正文 6.0→6.2pt，
  选中框物理 8→11px。纵向已到底（顶栏/状态栏 30），再想大只能动面板高，是另一次手术。
- 下限取 200 不取 195：按钮 162 是目检不断字的底线（155 贴边无余量），留 5px 余量。

### 验证

- 真窗探针：SPLIT=1274 下 P1 1066、P2 204，BTNW 166 vs 文字 151；第一行截图下电/真空/选中框无交叠、✓ 居中。
- `build_and_test.ps1 -Affected` 影响面子集全绿。

## V1.93 — 右侧收窄 23.4%→19%（2026-09-15，用户：右侧按钮区再窄点，同行工作站区太挤，目检调）

### 改动范围

- **右侧比例＋上限**（`Views/MainForm.cs`）：`RightPanelRatio` 0.234→0.19，
  `RightPanelMaxWidth` 340→280，下限 180 不动（按钮 `ResizeOperationButtons` 跟组宽自适应、
  下限 80，缩不坏）。
- 回归期望同步（1394→265、1360→258、1274→242、1914→280、兜底 1400→266）。

### 为什么这么改

- 目检基线（1280 窗）：右侧 298 里操作按钮 260 宽、最长文字"下料判定（选中台）"实测仅 151px，
  空 109px；同行 Panel1 只有 972，每站约 115px 显挤。19% 后右侧 242、按钮 204（仍富余 53px），
  Panel1 1028（+56），截图确认 7 按钮＋运行状态/监视/日志全完整、无截断。

### 验证

- 真窗探针前后对比：SPLIT=1274 下 P1 972→1028、P2 298→242，BTNW 204 vs 文字 151。
- `build_and_test.ps1 -Affected` 影响面子集全绿；`DeviceManagerPolicy` 单跑 33 全绿。
  全量跑时 3 条 P3 边沿日志等待超时（满负载偶发，行为断言全过，单跑已过，与本次改动无关）。

## V1.92 — 第一行对齐＋删主页布局自定义＋分隔条锁死＋登录焦点＋时间值 9pt（2026-09-15，用户五点：上电块左缘对齐值框列/选中框再小点/主页区域调整删干净/登录有账号光标进密码框/时间串截断想办法）

### 改动范围

- **第一行对齐＋选中框 14**（`Models/PanelLayoutConfig.cs`＋`Views/WorkstationGridView.cs`）：
  下电块左缘对齐 SN 框（`LeftAlignTo="SNValue"`，X=74，与下方值框列对齐）＋右缘贴真空关左缘 Gap=4，
  宽由双端推导 49（127-74-4）；"上电"10pt 实测 37px，49 宽两边各留 6px。
  真空块 54 不动（"真空开"实测 51px 已到底）。选中框 16→14（TopMargin 5→6 保持行内居中，
  点框/点空白都能翻选，框小不影响操作）。标题槽 62→74，"NO.72"距下电留 12px。
- **删主页布局自定义**（项目未上线，不兼容老文件，改干净；V1.91 删 PanelLayout.json 的续篇）：
  删 `Models/HomeLayoutConfig.cs`、`Dialogs/HomeLayoutEditorForm.*`（3 文件）＋csproj 登记；
  `MainForm`：about 下拉"主页区域调整"项＋`MenuHelpHomeLayout_Click` 删除，
  `ComputeRightPanelWidth` 去文件分支（单参纯比例），`ApplyHomeLayout` 取固定常量
  （顶栏/状态栏 30＋右侧比例），设置窗构造去右侧宽透传；
  `SettingsForm`："主页区域"分类＋说明＋`HomeLayoutChanged`＋编辑器三方法＋取值/建格/保存三分支全删；
  `ProjectProfile.ProjectScopedFiles` 去掉 `HomeLayout.json`；
  `ThemeManager` 跳过名单去掉已删的预览画布。
- **分隔条锁死**（`Views/MainForm.Designer.cs`＋`MainForm.cs`）：
  `splitContainerMain.IsSplitterFixed=true`，鼠标拖不动工作站/右侧分栏，
  比例永远按窗口走（Resize 照常按 23.4% 重算，代码设 SplitterDistance 不受影响）。
- **登录窗初始焦点**（`Dialogs/LoginForm.cs`，三角色共用同一窗体，一处改三处生效）：
  账号框有默认账号（记住回填/默认选中首个）→ 光标默认进密码框；
  无账号可显（空）→ 停账号框。走 `ActiveControl`（Load 时 Focus 会静默失败）。
- **时间值单独 9pt**（`Models/PanelLayoutConfig.cs` 新增 `TimeValueFontSize`＋
  `Views/WorkstationGridView.cs` 新增 `_timeValueFont`/`BuildTimeValueFont`/绘制重载）：
  72 框是全套最紧的槽，"00:00:00" 10pt 要 71px（文本区 66px）截断成"00:00:.."，
  9pt 只要 56px（含最宽"88:88:88"同宽）；数字笔画简单，小 1pt 照样清楚。
  标签仍是正文 10pt，只动值。设置按钮不动（12pt 已是完整显示底线，缩它腾不出 5px 还伤点击）。

### 为什么这么改

- 下电块以前右缘贴真空推左缘（X=67），与下方值框列（X=74）差 7px，视觉上"头不对缝"；
  改双端锚定后左缘永久跟 SN 框走，真空/选中框再动也不错位。
- 主页布局可调是"现场免编译微调"时代的产物：项目未上线，文件口只会带来
  "代码改了、现场文件覆盖新缺省"的灵异 bug（V1.91 实锤），分隔条能拖则比例名存实亡，
  留着就是负债，一并锁死。
- 时间截断的根因是 8 位定长串撞上 72 宽＋6px 内边距：缩按钮要连带缩"设置"字号
  （12→10）还腾不够 5px，纯亏；时间值小 1pt 零布局改动，数字可读性无损。

### 验证

- harness 实测（生产同口径 `TextRenderer.MeasureText`）：上电 37px 装 49 块、真空开 51px 装 54 块、
  时间串 9pt 56px 装 66 区（88:88:88 同宽）、标题 56px 装 68 槽。
- `build_and_test.ps1` 全量回归全绿；终结器审计 HIGH=0。
- 真窗冒烟：主界面截图 72 格＋右侧区比例正常（见本次截图）。

## V1.91 — 长标签恢复＋按钮收窄＋删布局文件自定义（2026-09-15，用户三点：延时时间/烧屏时间/真空压力保持原名/右边按钮区收窄但字要完整/布局尺寸去掉用户自定义，项目未上线改干净）

### 改动范围

- **长标签恢复**（`Models/PanelLayoutConfig.cs`＋`Views/WorkstationGridView.cs`）：
  "压力"→"真空压力"、"延时"→"延时时间"、"烧屏"→"烧屏时间"；
  标签列 56→65（四字 10pt 实测 65px 零余量装得下）、值列右移 65→74
  （压力/SN/配方/电流宽 130→121，SN 序列号最长仍保持最宽一档）、
  延时/烧屏框左跟进 X=74（右缘 146 距按钮左缘 149 留 3px）。
  收支：标签列多吃的 9px 由值列（130→121）＋按钮（50→46）两边让，不动面板总宽。
- **设置按钮 50→46**（右缘 195 不动，X=149）： "设置"12pt 实测 42px，
  46 宽左右各留 2px——完整显示是底线，再窄就顶边框，不再动。
- **删 `PanelLayout.json` 文件自定义**（项目未上线，不兼容老文件，改干净）：
  `PanelLayoutConfig.LoadOrDefault/SaveDefault/GetConfigPath` 全删，
  唯一入口 `CreateDefault()`（new＋`ResolveAnchors`）；
  `WorkstationGridView.Configure` 首运导出逻辑同步删除；
  `ProjectProfile` 跟机器文件注释同步；`bin/Debug/PanelLayout.json` 删文件。
  改布局以后只改代码缺省值重编译（`AGENTS.md` 约束同步：坐标仍外部化到模型类，
  只是不走文件）。
- **回归**（`tests/TestRunner.cs`，1919→1921 断言）：布局基准换 V1.91 值
  （按钮149,46/值列X74宽121/标签宽65右缘贴值列/延时右缘距按钮3px/电流行74,44,121,16/
  宽度联动159,84/四字标签装65槽/设置装46框）；文件往返改双实例零差异＋
  无文件口存在性锁（`SaveDefault/GetConfigPath/LoadOrDefault` 全 `null`）。

### 为什么这么改

- 短标签省空间但丢用户习惯："延时时间/烧屏时间"是现场叫顺口的名，不值得为 9px 改口；
  空间从"用不满的值框"挤（压力"78 kPa"/配方名/时间串都远不到 121 宽，只有 SN 可能长，
  所以 SN 保持最宽一档不动）。
- 按钮 46 是"完整显示"的数学下限（42 字＋左右各 2px），不是拍脑袋；
  harness 量的是同一套 `TextRenderer.MeasureText`，生产绘制同口径。
- 文件自定义是"现场免编译微调"时代的产物：项目未上线，每次改都走重编译＋回归，
  文件口只会带来"代码改了、现场文件覆盖新缺省"的灵异 bug（V1.89/V1.90 两次删文件实锤），
  留着就是负债。

### 验证

- harness：同窗关/开电流双截图（关 7.03pt／开 6.29pt，都远高于 4~5pt 发虚区；
  开电流只是纵向多一行，字号掉 0.7pt 依然清楚）＋10 项坐标/装框全 PASS。
- `build_and_test.ps1` 全量 1921 断言全绿；终结器审计 HIGH=0。
- 开电流清晰度结论：有效高 128→144、行高 136→152，zoomY 0.703→0.629，
  正文 6.29pt／标题 6.92pt／设置 7.55pt——保证清楚。

## V1.90 — 工作站紧凑布局：标题并入第一行＋正文 9→10pt（2026-09-15，用户点名"工作站文字太糊，布局压紧凑腾字号，编号/选中框与上下电/真空放同一行"）

### 改动范围

- **第一行四件套同行**（`Models/PanelLayoutConfig.cs`＋`Views/WorkstationGridView.cs`）：
  编号(6,6)＋下电(67,4,54,18)＋真空(125,4,54,18)＋选中框(183,5,16,16) 同行 Y=4；
  真空改贴选中框（原来对齐设置按钮会与选中框重叠），下电改贴真空（原来左对齐压力框），
  标题左探到 X=6 给 11pt 留槽。harness 断言三段无交叠＋closeup 截图无压盖。
- **纵向 170→128**：标题独占行省 22px、状态块 20→18、值框 18→16、按钮 42→36、
  压力间隙 8→4、行缝 12→8；行高 182→136，内容总高 1638→1224。
  同窗下 zoomY 0.526→0.703，物理字号正文 4.7→7.0pt／标题 6.3→7.7pt／设置 6.3→8.4pt，
  选中框物理反而 9.5→11.3px 更大更好点。全屏/closeup 双截图目检通过。
- **短标签＋加宽延时框**：10pt 下四字标签实测 65px 溢出 56 槽，
  "真空压力"→"压力"、"延时时间"→"延时"、"烧屏时间"→"烧屏"（两字 37px）；
  "00:00:00"实测 71px，故延时/烧屏框 66→72；电流行加宽 71→130 与压力同界；
  标题 12→11pt（"NO.72"实测 56px 装进 61px 槽，12pt 要 62px 塞不下）。
- **回归**（`tests/TestRunner.cs`，1910→1919 断言）：布局基准全换 V1.90 值
  （按钮85/选中框183,5/下电67,4/真空125,4/SN46/配方65/延时86,104/交接缝3/有效高144行高152/
  宽度联动真空135下电77/压力标签26/电流标签44/标题11pt/正文10pt/行选重建20pt/
  按钮框50×36/标题61px槽/第一行同行无交叠/行列缝 132,207/底边129/挂载 600/1224≈4.65pt/
  去标题窄边横向≈5.67pt）；行缝测试点 176→132、底边 171→129。

### 为什么这么改

- 糊的根因是纵向缩放比太小（内容太高）：9pt×0.526=4.7pt，中文笔画糊成一团；
  V1.89 去标题栏只换 0.2pt 治标，纵向 42px 才是大头（+2.3pt，面积多 129% 像素）。
- 标题逻辑字号从 12 降到 11 是"以退为进"：槽位从 168px 独占行变成 61px 同行，
  12pt 塞不下；但物理字号仍更大（缩放比涨幅盖过逻辑降幅），目检更清。
- 长标签缩两字不丢信息："压力＋78 kPa"比"真空压力"更不易与"真空开"状态块混淆；
  配方/SN/电流保留原名。

### 验证

- `build_and_test.ps1` 全量 1919 断言全绿；终结器审计 HIGH=0。
- harness 三证据：同窗改造前后全屏对比（字号打印＋截图）／zoom1 closeup 逻辑像素
  25 项全 PASS（坐标＋装框＋开电流＋幂等）／closeup 截图无交叠无截断。
- ⚠️ **现场升级必做**：程序目录的 `PanelLayout.json` 删一次再启动（旧 170 口径会覆盖新缺省）。

## V1.89 — 去系统标题栏＋行全选列收窄＋注释精简（2026-09-15，用户三点：标题栏空间还给工作站区/全选列调小留空间/代码里版本流水账注释太多）

### 改动范围

- **去系统标题栏**（`Views/MainForm.cs`＋`MainForm.Designer.cs`）：主窗保留 `UIForm` 基类，
  `ShowTitle=false` 整体藏掉 Sunny 蓝标题（harness 实锤：`Dock=Fill` 内容不再被顶掉 35px、
  Y&lt;35 控件不再被静默搬家；`Padding` 38→0）。省出的 35px 纵向全还给工作站区：
  同宽下可用高 807→845，zoomY 0.4927→0.5159，正文 4.43→4.64pt（+4.7%，真屏 A/B 并排实锤
  清晰度不变——0.2pt 治不了糊，结论同步给用户）。
- **最小化/最大化/关闭进顶栏最右**（顶栏 9→12 列，3×40px 原生 Button，自绘 GDI 字形
  横线/方框/叉，不用 Unicode 符号防老工控机字体回退方块；悬停 min/max 灰底、关闭红底白字；
  换肤 ThemeManager 跳过按钮类，重画手动跟一次）。`WndProc` 改写 `WM_NCHITTEST`：
  Normal 下边缘 6px 回缩放码（拖边缩放）、顶栏非按钮区回 `HTCAPTION`（按住拖窗口，
  按钮经 `IsWindowChromePassthrough` 放行保证点得动）、双击顶栏切最大化/还原。
  坑：`WM_NCLBUTTONDBLCLK` 必须拦在 `base` 之前自己切完返回，否则 DefWindowProc 再切一次
  正好抵消（harness 两次纹丝不动实锤）。最大化仍铺满工作区不盖任务栏；Alt+F4 照常用。
- **行全选列 64→48**（`Models/PanelLayoutConfig.cs` 缺省；竖排单字运行字号实测 20px，
  48 在常用缩放下给约 27px 物理宽，字不贴边、手指可点；再窄夹字）：内容总宽 1736→1720，
  Designer 默认尺寸同步；`bin/Debug/PanelLayout.json` 旧 64 删文件重导（项目未上线，不迁移）。
  字号仍由窄边纵向定，横向省出的只加宽面板（值框更少省略号）。
- **版本号归一**：任务栏标题与版本说明弹窗的版本号过去各写死一处（弹窗里长期停留 V1.58.4），
  现两处都取 `BuildWatermark.ReleaseLabel`（V1.88.29→V1.89），改版只改常量＋CHANGELOG。
- **注释精简**：全仓 112 个 .cs 去掉 1136 处 `【V…】` 版本标签（机械部分走脚本，
  写前先验"零标签在字符串字面量里"＋奇数引号审计，编码 BOM/CRLF 原样保留，净 -354 行）；
  主窗/网格/布局三文件长段落手工收到"做什么＋为什么＋怎么改"（ASCII 布局图保留并同步新版）。
  注释新约已沉淀进 `AGENTS.md`（历史包袱只留 CHANGELOG，代码里不再写版本流水账）。
- **回归**（`tests/TestRunner.cs`，1903→1910 断言）：挂载 zoomX 期望 800/1736→800/1720；
  版本弹窗断言改跟水印常量；新增 7 条（全选列缺省 48／内容宽 1720／三按钮穿透判定／
  明暗两态配色／去标题后 zoomY=845/1638／正文≈4.64pt）。

### 为什么这么改

- 标题栏 35px 是纵向唯一还能挤的大头（顶栏/状态栏已压到 30/25 的底），但实测只换 0.2pt：
  先给用户看真屏 A/B 再动手，结论是"方向对、治不了糊"，用户仍要求改彻底（以后复用）。
- 无边框三按钮不另起基类：留在 `UIForm` 上只藏标题，Sunny 的工作区/任务栏/主题逻辑全保留，
  只补它本来就没有的三件事（拖动/缩放/双击），`Resizable=false` 维持原样，与原来行为一致。
- 全选列 64 经实测字只占 20px，48 是"字不贴边＋手指可点"的下限值，不是拍脑袋。

### 验证

- harness 17/17 全绿（构造不断言 NRE＋三按钮实例/挂接＋`ShowTitle/Padding/Text`＋内容区 Y=0；
  Show 后最大化==工作区＋网格字号＋全窗/顶栏×3 截图＋边缘/顶栏/按钮 NCHITTEST＋双击互切＋
  三按钮点击真实路径＋关闭走 FormClosing）。
- `build_and_test.ps1` 全量 1910 断言全绿；终结器审计 HIGH=0（新增按钮 Designer 静态＋tooltip 进 components，无泄漏）。
- ⚠️ **现场升级必做**：程序目录的 `PanelLayout.json` 删一次再启动（旧 64 会覆盖新缺省）。

## V1.88.29 — 工位文字清晰度优化：标题/设置独立大字＋全仓绿统一深绿（2026-09-15，用户点名"工位文字糊、绿底设置按钮看不清，深绿要全仓统一"）

### 改动范围

- **标题 9→12pt、设置按钮独立 12pt 大字**（`Models/PanelLayoutConfig.cs`：`TitleFontSize` 缺省 12、
  新增 `SetButtonFontSize` 缺省 12；`Views/WorkstationGridView.cs` 新增 `_setButtonFont`
  （构造初建＋`RebuildFonts` 跟 zoom 重建＋`Designer.Dispose`，纯函数 `BuildSetButtonFont`），
  设置绘制改走新字体）。依据：标题槽 168px 宽（x=9 到选中框 181），"NO.72" 12pt 仅约 44px；
  设置框 50×42，"设置" 12pt 实测 43×22（左右各 3px、上下各 10px；14pt 实测 50px 顶满边框，
  回归红过，故取 12）。正文/标签/值框仍是槽位绑定的 4pt（32px 槽装 4 字已满，无放大空间）。
- **全仓绿统一 ForestGreen（34,139,34）**（`PanelLayoutConfig`：`ColorSetButton/ColorPowerOn/`
  `ColorVacuumOn` 缺省亮绿→深绿；`WorkstationGridView` 三处 `Parse` 兜底＋选中✓刷＋注释同步；
  四窗绿按钮 `FillColor/RectColor`（主窗录入批号/批量配方、布局保存、工位保存/加入队列、
  用户管理应用＋原生确定钮）`LimeGreen→ForestGreen`，缺显式白字的三处钉死 `ForeColor=White`）。
  白字对比度 2:1→4.6:1；仍是绿色语义（上电/真空开 ON 态本就是白字，OFF 灰底不受影响），
  深浅主题通用（换肤只动浅色中性底，饱和绿两边不动）。
- **回归**（`tests/TestRunner.cs`）：配置缺省三锁（标题 12/设置 12/三绿深绿值）；
  设置字体四锁（12×1/加粗/装框 43×22/下限 4pt/重建 12pt）＋标题槽位锁。

### 为什么这么改

- A/B 实锤：4pt 字物理只有约 5px 高，加粗糊成团、常规淡到看不见——渲染参数救不了，
  只能给有空间的字放大（标题/设置/行全选三处槽位都有余量，标签/值框没有）。
  第一版设置取 14pt 被回归"装框"用例红掉（50px 顶满 50px 框），证明"看着大"必须配实测锁。
- 绿底白字看不清是对比度问题不是字号问题：亮绿＋白字 2:1，WCAG 最低也要 3:1；
  只改设置一处绿，用户一眼看出两处绿不一样（"要统一"），故全仓 9 处一次收敛到
  `ForestGreen`（Designer 只能写字面值，配置写 "34,139,34"，同一色，AGENTS 立字为据）。

### 验证

- 真窗 harness 目检（972×736 小屏档）：标题/设置/行全选三处大字清晰，
  设置白字压深绿边距分明；深色模式同屏复检通过。
- `build_and_test.ps1` 全量 1903 断言全绿。
- ⚠️ **现场升级必做**：程序目录的 `PanelLayout.json` 存着旧缺省（标题 9/亮绿），
  会覆盖新缺省——升级后删一次该文件再启动（自动按新缺省重导；项目未上线，不写迁移）。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.28→V1.88.29。

## V1.88.28 — 顶栏锁死 30＋下拉选项防裁字＋行全选竖排大字（2026-09-15，用户三点：顶栏高度固定/选项栏文字显示不全/全选按钮竖排大字）

### 改动范围

- **顶栏高度锁死 30，不可自定义**（`Models/HomeLayoutConfig.cs` 新增 `FixedHeaderHeight` 常量；
  `LoadOrDefault`/`ClampToRange`/`Save` 三处统一归位（老文件 34 等旧值直接作废），`HeaderRange` 删除；
  `Views/MainForm.cs` `ApplyHomeLayout` 取常量不读文件；
  `Dialogs/HomeLayoutEditorForm.cs`＋Designer 删顶栏输入行＋顶栏拖动边（`HeaderBottom` 枚举/命中/绘制/取值四处同步删，
  预览顶栏画固定 30 并明示"不可调"，数值面板 3 行→2 行）。
- **下拉选项按文本实测撑开**（`Views/MainForm.cs` 新增 `ComputePopupItemSize` 纯函数＋
  `PopupItemHPad/VPad` 常量；`ShowDropdownPopup` 用主按钮字体逐项 `MeasureText` 取最大，
  格尺寸＝max(主按钮，下限)（文本实测＋余量）：字体仍与主按钮同源（`Font = hostButton.Font`，
  字号一处调、两处跟，用户点名要求）。根因：原生 Button chrome 比 Sunny 厚，
  18px 行装 9pt 字上下顶格（6 倍放大实锤），文本 77px/114px 宽倒不缺。
- **行全选按钮竖排大字**（`Models/PanelLayoutConfig.cs` 新增 `RowSelectFontScale` 缺省 2；
  `Views/WorkstationGridView.cs` 新增 `_rowSelectFont`（`RebuildFonts` 同建同释放＋`Designer.Dispose`）、
  构造拆字的逐字缓存、布局态实测字高/间隙（`RefreshRowSelectMetrics`），`DrawRowSelectButton`
  按"字高＋正常间隙（字高 1/4，下限 2px）"排紧凑一竖块整块居中（`ComputeRowSelectStartY`/
  `RowSelectGapForCharH` 纯函数；等分撑满两字离太远、丑，第一版已推翻）。
- **回归**（`tests/TestRunner.cs`）：顶栏锁死（存 44 读回 30、常量 30、越界归 30、编辑器无 `_nudHeader` 字段、
  右侧钳制改走 `RightPanelRange`）；下拉尺寸四锁（常规 114×22/长文撑宽/大按钮下限/非法不炸）；
  行全选九锁（倍率缺省/9→18 加粗/单字格高/间隙正常/整块居中/块底不超/零字回顶/间隙下限/字号下限/重建 18pt/度量缓存）。

### 为什么这么改

- 顶栏"可调"已无意义：9pt 字＋18px 按钮＋30px 行是互相咬合的一套（28 是按钮 22＋边距的物理下限），
  放开调只会调出"字大行小裁字/行大空荡"两种坏结果；锁死后三处（配置/主窗/编辑器）认同一个常量，
  老文件静默归位（项目未上线，不写迁移分支）。
- 下拉裁字是"等尺寸硬套"的想当然：选项字比主按钮字长是常态（"主页区域调整"6 字 vs "关于"2 字），
  尺寸必须按文本实测来，字体必须与主按钮同源——两个规则各管一头（尺寸管装下，字体管一致），
  用户"要调一起调"即后一条的字面意思。
- 全选横排两字在 169px 高的按钮里显小是事实；竖排后等分两格字距 30px＋太散同样是事实
  （截图目检推翻第一版）。"字高＋1/4 字隙＋整块居中"是常规竖排观感，间隙公式进纯函数可调。

### 验证

- 真窗 harness：老文件 34 加载归 30、主窗第 0 行 30、编辑器只剩 2 个 nud 且构造不炸；
  关于下拉 3 项行高 18→22，6 倍放大字上下见蓝边；行全选"全/选"紧凑竖排居中（8.8pt vs 正文 4.4pt）。
- `build_and_test.ps1` 全量 1894 断言全绿（含新增 16 条；中途 P3 策略集成用例红过 3 条，
  同代码重跑即绿——采集周期定时器满负载饿死抖动，与本次改动无关，见 DeviceManagerIntegrationTests 注释）。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.27→V1.88.28。

## V1.88.27 — 顶栏权限区与项目区同构，六段状态字上下居中对齐（2026-09-15，用户点名"当前项目/操作权限等文本上下居中对齐"）

### 改动范围

- **权限区 Panel 化**（`Views/MainForm.Designer.cs`：`panelPermission` 由 `FlowLayoutPanel` 改为
  `Panel`，`lblPermissionPrefix` 改 `Dock=Left＋MiddleLeft`，`lblPermissionRole` 改
  `Dock=Fill＋MiddleLeft＋AutoEllipsis`，Add 顺序换为"先 Fill 后 Left"，与 `pnlProject` 同构；
  字段注释同步；删 `WrapContents`）。
  之前权限两标签 `AutoSize=true＋Top=9＋TextAlign=TopLeft`，靠 `LayoutHeaderColumns` 按
  RowStyle 高（30）算 `Padding.Top` 硬垫——实际容器只有 22（扣掉表头边距），多垫 2px
  反而偏下（harness 实测标签中心 55.5 vs 表头中心 53.0），且与项目/通讯的 MiddleLeft 混用。
- **删 Padding 硬垫**（`Views/MainForm.cs`：`LayoutHeaderColumns` 删 `Padding.Top` 四行，
  注释改"垂直居中由 Dock 天然保证"；构造加 `lblPermissionPrefix.Width = PreferredWidth`
  与项目前缀同路，跟字号/DPI；两处 Flow 注释改 Panel 口径）。
- **回归**（`tests/TestRunner.cs`）：加"权限区是 Panel"类型锁（只验字段类型，不构造主窗）。

### 为什么这么改

- 三段状态（项目/权限/通讯）必须同一套居中机制：`Dock=Fill 全高＋MiddleLeft` 下标签
  Bounds 中心恒等于容器中心（harness 六段 delta 全 0），行高再改（28/30/36）自动跟；
  Flow＋Padding 是"用一个数（RowStyle 高）猜另一个数（容器客户高）"，行高/边距一动就偏。
- 权限前缀之前 `TopLeft＋AutoSize`，文本贴标签顶（标签内偏上 4px），靠容器偏下 2.5px
  巧合抵消才与别段同基线（46..57）；改 Panel 后六段文本天然同基线，不靠巧合。

### 验证

- 真窗 harness：六标签 `Top=0＋H=24＋MiddleLeft`，Bounds 中心全 53.0＝表头中心；
  六段文本同为 46..57（中心 51.5，Sunny MiddleLeft 固有 1.5px 字体基线偏移，六段一致）；
  按钮中心 53.0，视觉齐整，截图目检通过。
- `build_and_test.ps1 -Affected`：1878 断言全绿（含新增类型锁）。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.26→V1.88.27。

## V1.88.26 — 顶栏状态字 9pt 居中＋列宽代码实测＋顶栏压到 30（2026-09-15，用户要求"左边没居中、字和按钮一样大、顶栏再矮点"）

### 改动范围

- **状态字 9pt＋垂直居中**（`Views/MainForm.cs`，`ApplyHeaderButtonFonts` 改名
  `ApplyHeaderFonts`，10 个控件统一 9pt走代码不进 Designer；回归锁 `SetFontSizePt` 不变）。
  居中靠"控件 Dock=Fill 全高＋标签 MiddleLeft＋权限流式面板按行高算 Padding.Top"，
  不靠 Margin 硬顶（权限两标签 Margin.Top=9 改 0，顶距运行时按行高居中算）。
- **列宽改代码实测**（新增 `ComputeHeaderColumnWidths` 纯函数＋`LayoutHeaderColumns`，
  调用点=Load 末尾＋三个文本 setter）：V1.88.24 的 AutoSize 列翻车回退——Sunny
  Fill 标签关着 AutoSize 只报 0 宽，整列被压成前缀宽 88、项目名直接看不见。
  每列=六段 GetPreferredSize（自带 Sunny 内边距）＋每标签 4px 绘制余量，
  落列时再加各自 Margin.Horizontal（第二坑：列宽忘了加单元格边距，内容又被吃 15px）。
  项目列内容封顶 320（长名省略号，短名紧凑）；窗口 Resize 不跟（行高固定、内容宽与窗宽无关）。
- **顶栏 36→30**（`Models/HomeLayoutConfig.cs` 默认 30、`HeaderRange` 28~100、
  编辑器 `_nudHeader` 下限 28、Designer 第 0 行 30；用户存过的 34 照旧（用户数据优先，
  想用 30 去"主页区域调整"拖一下或删 json）。28=按钮 22＋上下各 3 边距。
- **回归**（`tests/TestRunner.cs`）：HomeLayout 默认/范围/回退/老文件缺省 30、
  量程 28~100、输入钳 -5→28；列宽纯函数三锁（常规/封顶/非法钳 0）。

### 为什么这么改

- 对齐翻车两连坑全是"想当然"：①以为 AutoSize 列能自适应（Sunny 首选尺寸报 0）；
  ②列宽只加了文本宽、忘了单元格 Margin（15px 说没就没）。
  教训：凡"看起来严丝合缝"的列宽，首屏截图数像素才是证据（"烧屏测试"剩"烧…"即红灯）。
- 字号"改了不生效"类问题先查绘制口径：本轮把 TextRenderer/PreferredWidth/
  Sunny 绘制内边距三方对了一遍，确认生产绘制即 9pt（前缀暗部跨度 51px/6 字≈8.5px，
  与 9pt 宋体一致；中间曾怀疑 Sunny 吃样式字，裸窗/UIForm/默认缩三探针全数证伪）。

### 验证

- 真窗 harness 全绿：行高 30、6 状态字 9pt、项目名 62px 可见（之前 0）、
  四列 143/157/105/56＋spacer、短名全显、30 字长名 Panel 精确封顶 320＋省略号、
  两张截图（短名居中齐整/长名截断不断行）。
- 全量回归 1877 断言全绿。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.25→V1.88.26。

## V1.88.25 — 顶栏按钮 9pt＋弹窗对齐＋面板字加粗（2026-09-15，用户要求"按钮字小点居中、弹窗同步、工作站再清楚点"）

### 改动范围

- **顶栏 4 按钮 12→9pt**（`Views/MainForm.cs` 新增 `ApplyHeaderButtonFonts`，
  与 `ApplyHeaderBoldFonts` 同路走代码不进 Designer，4 按钮统一换不分叉）：
  对齐不用动（Sunny 缺省即 MiddleCenter，harness 实测；字小后自然居中）。
  下拉选项按钮自动同步（`ShowDropdownPopup` 里选项 `Font/尺寸 = hostButton`，
  改主按钮一处、弹窗跟着走；回归锁 `SetFontSizePt` 换字号/幂等/空安全）。
- **下拉窗宽度修复**（`ShowDropdownPopup`）：`AutoScaleMode.None`（尺寸全是运行时
  物理像素，不跟缩；之前 12pt 时下拉窗被撑到 136 宽还夹字）＋
  `MinimumSize=(1,1)` 破 Windows 最小跟踪宽度（min-track 136px：边框 None 的窗
  窄于 136 会被系统钳到 136，harness 二分实锤与 TLP/按钮/主题全无关；
  `(0,0)` 不接管照样被钳，必须 `(1,1)`）。修完选项 114×22 与主按钮逐像素一致。
- **面板正文字体加粗**（`Views/WorkstationGridView.cs` `RebuildFonts`＋构造初值，
  标题字体跟配置 `TitleFontBold` 不动）：一屏铺满后字号只剩 4~5pt
  （1280×1024屏实测 4.81pt），常规体发虚。
- **回归**（`tests/TestRunner.cs`）：HomeLayout 加分区字段锁＋`SetFontSizePt`
  三锁；工作站挂载段加"面板正文字体加粗"锁（加粗后标签/时间串装槽由既有用例
  同口径复核：用的是重建后的真实加粗字体）。

### 为什么这么改

- 弹窗 136 之谜查了三层才定案：先怀疑自动缩放（加 None，不见好）→
  探针 dump（AutoScale=None 生效仍 136）→ 二分裸窗（裸 `Form+ClientSize`
  照样 136，与内容全无关）→ 锁定系统 min-track。教训：尺寸对不上先二分到
  空窗，别在业务代码里打转。
- "糊"先证伪再动手：`DoubleBuffered` 开/关 A/B 的像素指标逐字相同
  （coreFrac 0.679/0.680、meanEdge 160.61/160.61），离屏灰度说不成立，
  不碰双缓冲；加粗 A/B 黑像素 +34%（9735→13026）且同屏对比明显更清楚，
  才落改。溢出不担心：格子字本来就走省略号/截断，加粗只加笔画不盖框。

### 验证

- 真窗 harness：弹窗 114×66、选项 114×22＝主按钮、字号 9.0＝主按钮（之前 FAIL 项全绿）；
  顶栏截图 9pt 四按钮居中、左右分区齐整；画布加粗前后同框对比（常规 vs 加粗两张）。
- 全量回归 1874 断言全绿（途中一次 P3 偶发 3 红、零改动重跑即绿，判环境抖动，
  见 skill 踩坑 48，不追改）。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.23→V1.88.25。

## V1.88.24 — 删工作站滚动只留一屏铺满＋顶栏左右分区（2026-09-15，用户要求"一屏看全就行、顶栏间隙太大"）

### 改动范围

- **双模式开关整套删除**（`Views/WorkstationGridView.cs`）：`WorkstationFitMode`
  枚举/`FitMode`/`_fitMode`/单轴 `ComputeFitZoom`/`MinZoom-MaxZoom` 钳制/拖拽滚动
  （字段/定时器/捕获/换算/Tick/滚动同步/`ClampScrollToContent`/`GridView_MouseDown`）
  全部移除；`ComputeFitZoomBoth` 改名回 `ComputeFitZoom`（唯一自适应入口）；
  `UpdateAutoFit` 只剩双向一路（不再预扣 1px：容器 `AutoScroll=false`，
  取整相等也挤不出滚动条）；`UpdateCanvasSize` 只设 `Size`。
  V1.88.15 的滚动同步三件套（MinSize/比例恢复/BeginInvoke 校正）同步作废。
- **主窗跟随**（`Views/MainForm.cs`）：外层容器 `AutoScroll=false`（横向压制行删除）、
  装配不再设模式、"关于"下拉切换项＋`MenuHelpWorkstationFit_Click` 删除；
  `DeviceConfig.PanelColumns` 注释同步。
- **顶栏 8 列→9 列**（`Views/MainForm.Designer.cs`，纯 Designer 属性）：
  状态列全改 AutoSize（项目 Panel 自适应＋`MaximumSize` 宽 320 上限、长名省略号；
  权限流式面板开 AutoSize；通讯双标签本来就是 AutoSize）＋中间 Percent100 空
  spacer 吃掉全部富余（状态左、按钮右）＋4 按钮仍 Absolute120（列号顺延 5~8）。
  状态之间右 Margin=12 留"一点间距"。
- **回归**（`tests/TestRunner.cs`）：`ComputeFitZoom` 改名跟随；删除锁
  （枚举/`FitMode`/单轴版/`MinZoom`/`MaxZoom`/拖拽字段/`MouseDown`/`Tick`/
  `ClampScrollToContent` 存在性即红）；挂载段改为精确铺满
  （zoom 800/1736、600/1638，画布＝宿主±1px，MinSize 保持空，窄边字钳 4pt）；
  HomeLayout 加左右分区字段锁。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.23→V1.88.24（随 V1.88.25 一起落）。

### 为什么这么改

- 用户确认一屏看全够了：FitWidth 大字版才用两天，纵向滚动在触摸屏上本就难用，
  留单路代码少一半（画布尺寸/滚动同步/拖拽三处心智负担全消）。
  钳制必须删：铺满要求 zoom 精确等于可用/内容，钳住即大屏留白/小屏被裁。
- 顶栏大空隙是 Percent34/16 列撑出来的（1920 下项目列 860px、权限列 404px，
  实测列宽 dump）；AutoSize 列＋弹性 spacer 是标准解法，项目名上限 320 防长名顶飞按钮。

### 验证

- 真窗 harness：9 列（AutoSize 103/188/125/61＋spacer 317＋4×120），关于按钮右贴边；
  容器 `AutoScroll=false`、画布＝容器客户区、无滚动条；项目名短名 160 紧凑、
  18 字长名顶 320 上限＋省略号收尾（反射置长文本＋截图双验）。
  注：1280×1024屏上窗体会被屏幕约束到 1280×984，探针改在 Show 后重设尺寸再测。
- 全量回归 1868 断言全绿（改名/删除净增减后）。
- 血泪两则：①主窗布局注释改出一份重复"注意"行（Edit 新旧串边界没对齐），读文件捞回——
  注释块替换后必读一遍相邻行。②Sunny UILabel 缺省 `AutoSize=false`（原生 Label 缺省
  true）：Fill 的项目名只报 0 首选宽，AutoSize 列被压成前缀宽 88、名字看不见；
  dump `GetPreferredSize`（72 vs 前缀 88）才定位， Designer 补 `AutoSize=true` 即好——
  AutoSize 列的填充子必须显式开，排查先 dump `AutoSize` 属性值（已沉淀进 AGENTS）。

## V1.88.23 — 顶栏菜单并单行：省 34px 纵向还给工作站（2026-09-15，用户要求"按钮太占位置"）

### 改动范围

- **主窗顶栏/菜单两行并一行**（`Views/MainForm.Designer.cs`，不动业务逻辑）：
  新 `tableLayoutPanelHeader` 单行 36px，8 列（项目 Percent34 / 权限 Percent16 /
  通讯标签 Absolute100 / 通讯值 Absolute70 / 4 按钮各 Absolute120 Dock=Fill），
  旧 `tableLayoutPanelTop/Menu` 双容器删除；主表 4 行→3 行（顶栏 36/内容/状态 25）。
  按钮 226 宽→120（4 字文本实测 71px，富余）；权限两标签上边距 6→9（36 行内垂直居中）。
- **布局配置双键合一**（`Models/HomeLayoutConfig.cs`）：`TopBarHeight/MenuHeight`
  删除，单 `HeaderHeight`（默认 36，`HeaderRange` 34~100，34=按钮 28＋上下边距），
  `ClampToRange` 同步；老 json 无此键即 36，不写迁移分支。
- **编辑器跟随**（`Dialogs/HomeLayoutEditorForm.*`）：数值框 4→3
  （`_nudTop/_nudMenu` 合成 `_nudHeader`，量程字面值 34/100），预览 4 边缘→3 条
  （标题/菜单两条边合成 `HeaderBottom`，`GetValue/SetValue/HitTest/DrawEdges` 同步）。
- **装配侧**（`Views/MainForm.cs`）：`ApplyHomeLayout` 只设第 0/2 行，
  旧"MenuHeight-12 同步按钮高"整段删除（Dock=Fill 自动填）；`SettingsForm`
  主页布局摘要行同步改"顶栏"口径。
- **回归**（`tests/TestRunner.cs`）：HomeLayout 默认 36/往返 44/范围 34~100/
  越界钳 100/老双键文件读出 36（无迁移锁）/主窗单行字段存在＋旧字段已删；
  编辑器三输入框＋顶栏量程＋输入钳 34。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.22→V1.88.23。

### 为什么这么改

- 顶栏两行共 70px 纵向（顶栏 30＋菜单 40），4 按钮又是通栏行：横向再宽也不影响
  Panel1 宽度（FitWidth 字号只看宽），纯烧纵向。并单行省 34px：
  FitWidth 下纵向少滚约半行，FillScreen 下 zoomY 大约 4~5%。
  按钮 226→120 不影响点按（4 字 71px）；项目名列 1280 下约 428px、
  1150 最小宽下约 340px，超长省略号吸收（本来就有 AutoEllipsis）。
  小屏拥挤是已知代价：通讯两标签定宽 170，按钮定宽 480，挤只挤项目名。

### 验证

- 真窗 harness（new MainForm＋置顶实截）：`RowCount=3、行高 36/880/30`，
  顶栏 8 子控件同行无重叠、按钮文本全装下（71px vs 114px），项目/权限/通讯可见；
  顶条截图：单行齐整，工作站大字正常显示。
- 全量回归 1869 断言全绿（改名净增减相抵；HomeLayoutConfig 模块 13 条单跑全绿）。
- 血泪：Edit 多行块替换糊掉声明区一行（注释与声明粘连致 CS1061），
  靠构建＋删除行全量复查捞回——Designer 改完必跑"声明/实例化配对＋删除行复查＋构建"三件套。

## V1.88.22 — 工作站大字版：默认按宽顶满只上下滑动＋关于下拉可切铺满（2026-09-15，用户要求"字太小看不清"）

### 改动范围

- **新增 `WorkstationFitMode` 开关**（`Views/WorkstationGridView.cs` 顶层枚举，
  `FitMode` 属性默认 `FitWidth`，setter 内即 `UpdateAutoFit` 一条龙）：
  `FitWidth` = 按宽顶满（单 zoom 等比，`_zoomX=_zoomY`，面板不变形），画布宽恒顶满、
  高超出走纵向滚动条（只上下滑动，左右不出条）；`FillScreen` = V1.88.17 双向独立、
  72 站一屏无滚动（字小，面板宽扁拉伸）。`AutoFit` 总闸不动（关=1:1 原尺寸）。
- **`ComputeFitZoom` 从 V1.88.14 原样捞回**（单轴纯函数，非法回 1；`UpdateAutoFit`
  按模式分流，钳制统一走 `MinZoom=0.15/MaxZoom=4`；`RebuildFonts` 不动，
  FitWidth 下窄边即单 zoom，等比天然成立）。
- **主窗两处**（`Views/MainForm.cs`，不动 Designer）：装配显式
  `_gridView.FitMode = FitWidth`（与网格缺省一致、意图落字）；"关于"下拉加一项
  （所有人可见，与"主页区域调整"同级；文字永远表示"下一次去哪"，
  `MenuHelpWorkstationFit_Click` 翻模式＋写 LOG；切换不落盘，重启回大字版）。
- **回归加9条锁**（`tests/TestRunner.cs`，`UiPureHelpers` 模块）：
  `ComputeFitZoom` 宽口径/等宽为1/非法回1、默认 `FitWidth`、
  `FillScreen` 挂载双轴＋铺满±1px（旧断言显式切模式保住）、
  `FitWidth` 等比/宽顶满/高超出/MinSize 一致/字号=配置×单zoom。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.21→V1.88.22。

### 为什么这么改

- 双向铺满下字号取窄边：1080p（zoomY≈0.49）字≈4.4pt、1280×1024（zoomY≈0.45）
  字≈4.0pt——即用户报的"看不清"。按宽顶满只用宽算 zoom：1080p（zoom≈0.81）
  字≈7.3pt、1280×1024（zoom≈0.56）字≈5.0pt，大一号，且单 zoom 等比、
  面板不变形（铺满版面板是宽扁拉伸的），和谐性反而更好。
  代价是纵向要滑一屏看下半（1080p 画布约 1330 高 vs 显示 800），用户已确认可接受；
  非要一屏看全的人去"关于"下拉一切即回，不丢老路。

### 验证

- harness 真屏截图目检（1400×800 / 972×736 两档 × 双模式）：
  FitWidth 字大一圈（6.56pt/4.95pt vs 4.39pt/4.04pt）、面板方正无拉伸、
  标签/值字无重叠（1~2px GDI 非线性擦边肉眼不可见）、横向条无、纵向可滑到底；
  FillScreen 72 站一屏但字小（老样子）。
  （注：探针机屏幕小，窗体被夹到 1267×800 / 955×736，数字是保守值，
  真 1080p Panel1 更宽、字更大。）
- `build_and_test.ps1 -Affected` 1869断言全绿（含新增9条）。

## V1.88.21 — 1280×1024小屏适配：字号下限6→4pt跟随缩小不挤叠（2026-09-15，用户要求）

### 改动范围

- **自适应字号下限 6→4pt**（`Views/WorkstationGridView.cs` 新增 `MinFontSize`=4 常量，
  `RebuildFonts` 两处钳制走它；注释同步三处）：1280×1024下可用区约972×736，
  zoomX≈0.56、zoomY≈0.45，窄边理想 9×0.45=4.04pt；旧6pt把字卡大1.5倍，
  4字标签"真空压力"实测37px vs 标签槽31px（56×0.56）溢出6px盖到右边值框上，
  值框高8px也装不下6pt的11px字高——即用户报的"面板内标签挤叠"。
  降到4pt后字体跟随缩小：标签约25px vs 31px（余6px）、"00:00:00"约27px vs
  延时框37px、字高约7px vs 框高8px，横竖都放得下；1080p等大屏同样跟随缩小
  （原来也被6pt卡住），字略小但保证完整（用户已确认：小屏宁可字小也要显示全）。
  无电流行现场（内容1736×1638）按此验证，有电流行（188高）同理跟随。
- **回归加4条锁**（`tests/TestRunner.cs`）：`MinFontSize`==4；1280真实zoom
  （0.5593/0.4487）下字号≈4.04pt（与窄边误差<0.15，不卡6pt；<6pt即旧病复现）；
  该字号下4字标签装进标签槽、时间串装进延时框（`TextRenderer.MeasureText`
  与生产同口径实测，防"只改数字不保证装得下"）。
- **文档同步**：`README`（网格表行＋72站自适应段）、`docs/内部培训文档.md`
  （自适应段）、`AGENTS.md`（72站一屏条）、`MainForm.MinWorkstationPanelWidth`
  注释里的"6pt可辨认"→"4pt可辨认"。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.18→V1.88.21（与顶部小节同值，
  发版准备节要求两处对上；V1.88.19/20 未动产品故没升，这次含产品改动）。

### 为什么这么改

- 双向铺满下字体取窄边等比是 V1.88.17 定好的路，6pt下限在1080p（zoom≈0.55，
  理想4.9pt）就已卡大字，只是槽宽还有余量没爆；1280×1024（zoom≈0.45，
  理想4.04pt）卡大1.5倍，横（标签槽）竖（框高）双爆。面板已压到204×170
  （再压按钮/值框没法点），只能放开字号下限让字跟格子一起缩。
  残留非线性（等比字仍比槽大1~2px，9pt下56px字 vs 56px槽即零余量）靠4pt的
  6px余量吸收，不另动布局。

### 验证

- harness 实测（窗1280×1024：split 1274×736、Panel1 972×736）：
  改前 panelFont=6pt（理想4.04被卡住），改后 4.04pt；
  文本实测：6pt标签37px vs 槽31px（溢出6px，挤叠复现）、时间39px vs 框37px；
  4pt标签约25px vs 31px、时间约27px vs 37px，全装下。
  真窗 PrintWindow 目检：72格标签/值字无 overlapping，6pt对比裁图标签贴框、
  4pt裁图留出间隙。
- `build_and_test.ps1 -Affected` 1860断言全绿（含新增4条；旧"钳6pt"两条已换"钳4pt"）。

## V1.88.20 — 回归抖动加固：P3 失压＋弹窗已弹出（2026-09-14，用户要求"抖动也修"）

### 改动范围

- **P3 失压用例去 Sleep 赌博**（`DeviceManagerIntegrationTests.cs`，产品零改动）：
  相位门（快照轮询 Aging，掉压前确认结算）＋消费证明（掉压值 0→-1，非空指纹；
  血泪：`缓存==0` 刺激前即成立，等待 0ms 通过后读到首采 Idle，比 Sleep 还脆）＋
  边沿超时 2→15 秒＋状态断言挪到边沿后读稳态＋失败才展开的状态/压力/结果/相位快照。
- **五个编辑弹窗 OpenForms 枚举轮询＋重开**（`TestRunner.cs` 新增 `PollOpenFormByType`，
  轮询 1.5 秒＋找不到重调一次同一生产入口；OnDeactivate 失焦自杀是生产正确行为，
  不动产品，真坏了两次都找不到照样红）。
- **双向反向验证**：P3 改缺省政策跑→4 行为精准红 3 前提绿；弹窗首查改不存在类型→
  重开救回全绿，重开也改不存在类型→5 个"已弹出"精准红；三次 revert 后收工。
- skill 踩坑＋44/45/46/47（空证明/稳态读/自杀窗/反向验证）。

### 为什么这么改

- 全量跑红过 3 次（P3 边沿两条、P3 状态非 Testing、IO 弹窗已弹出），单跑全绿：
  根因一是 30ms 采集在满负载下饿死数秒（固定 Sleep＋短超时全不够），
  根因二是五个弹窗的失焦自杀在 Show/Activate 间隙被焦点切换抢占。
  产品逻辑经逐行排查无辜（边沿锁/相位门/自杀守卫全是正确行为），错的是用例假设。

### 验证

- 全量 `build_and_test.ps1` 连续两遍 1855 断言全绿（构建→冒烟→回归）；
  反向验证定向爆破红绿各一次；`check_docs.py` ALL PASS。

## V1.88.19 — 主界面截图带 Mock 重拍＋调试包 V1.88.18-dbg（2026-09-14，用户要求）

### 改动范围

- **主界面截图换成带 Mock 生产数据版**：以前 `DocShot` 对 `01-main.png`
  直接 `new MainForm()` 空拍，72 格全白（主窗自建真实连接，无生产即空闲），
  现场看了以为功能是坏的；中间试过"只截工作站列表画布"和"反射灌数"两版，
  分别栽在"缺右侧操作区/顶部菜单/底部状态栏"与"格子在测、状态栏测试中 0
  自相矛盾"，双双删掉。最终版：完整 `MainForm` 全走生产构造，反射置
  `UseMockCommunication=true` 后台秒连，删残留快照防恢复弹窗，在主窗自带 dm
  上用公开 API 把 72 台全开满载（69 台阈值 0 长烧屏演"老化中"、3/4 号短烧屏
  12 秒演"已完成"、7 号阈值 -11 恒越限演"故障"；只开 7 台时其余空闲格会显示
  Mock 自造的 SN/配方假数据，故全开；阈值钳死后 Mock 坏读数翻不出花样），
  勾选两台演示正方形选中框，真屏截图。网格＋状态栏＋运行状态全是 dm 真实状态，
  天然一致（`tools/DocShot/DocShot.cs`＋`说明.txt` 已沉淀，含 Mock 自造数据坑）。
- **过期文字跟上 V1.88.17**：操作员版"自适应显示"与 `README`
  仍写 V1.88.14 口径"按宽顶满＋高度上下滑动"，改为"双向精确铺满一屏、
  无滚动条"；内部版发版准备节版本号例子 V1.88.16→V1.88.18。
  客户版文字逐条核过已是最新（延时 0 阀电同开/四色底/真空三色/缝隙不选中/
  铺满一屏/配方下拉/点哪台开哪台），只换图不改字。
- **水印对齐**：`BuildWatermark.ReleaseLabel` V1.88.16→V1.88.18（与顶部小节同值，
  发版准备节要求两处对上）。
- **调试包**：`release/V1.88.18-dbg/`（调试期口径：不混淆、水印"调试版"、
  堆栈可读，保护靠激活绑机器＋不发 pdb；`obfuscated_release.ps1 -DebugPackage`
  一键打出，验收 A12＋B＋C 全过）。

### 为什么这么改

- V1.88.17（面板 204×170＋双向铺满）与 V1.88.18 发版后截图仍停在 V1.88.16 时代，
  文档图与软件对不上；主界面空拍无数据最误导，必须一次换成"所见即所得"的生产态。
- 调试阶段发工控机联调：调试包改得勤也不心疼，稳定一两周无改动后再打混淆包。

### 验证

- `DocShot` 17/18 OK（`13-activation` 稀疏表单校验误杀，人眼确认三框＋按钮正常收工）；
  新 `01-main` 目检：69 黄老化中＋2 蓝已完成＋1 粉故障＋两台绿勾选，
  四区齐全，状态栏测试中 69 与网格一致，无 Mock 假数据。
- `check_docs.py` ALL PASS；三份 PDF 已重转（>50KB）；`build_and_test.ps1 -Affected`
  回归见 V1.88.20（当时 -Affected 跑出 3 个满负载抖动，已根治，连续两遍 1855 全绿）；调试包验收 A/B/C 全过。


## V1.88.18 — 工位设置按钮点哪台开哪台（2026-09-14，用户要求）

### 改动范围

- **面板"设置"按钮不再按选中数量分流**：`MainForm.Panel_OnSetClicked` 直接按被点
  工位号弹该工位的工位设置窗口（`StationSettingsForm`），不读选中集、不调
  `SetSelected` 改勾选；以前"≥2 个选中弹批量窗"的分支已删，批量入口只走右侧
  "批量设置配方"按钮（`ShowBatchRecipeForm` 按当前选中集下发，不动）。
- **注释同步**：主窗订阅处、`ShowBatchRecipeForm` 头注释、`WorkstationGridView.OnSetClicked`
  事件注释里的"按选中数量分流/共用"旧口径已改掉。

### 为什么这么改

- 用户反馈：只想看某台参数，却因之前勾了别的工位而弹成批量窗，属误触；
  看单台参数不该顺手改勾选，勾选只留给批量按钮用。

### 验证

- Debug 构建通过（`AgingTestSystem -> bin\Debug\AgingTestSystem.exe`，无 error）。

## V1.88.17 — 72 站精确铺满一屏＋面板紧凑＋显示区最小保护（2026-09-14，用户要求）

### 改动范围

- **工作站列表双向自适应精确铺满**：`zoomX` 按显示区宽/`zoomY` 按高独立算
  （`ComputeFitZoomBoth` 纯函数），画布精确等于显示区客户区（±1px 取整），
  72 站刚好一屏、纵向横向滚动条都不出，不同工控机屏即换即铺满；
  绘制/命中/画布按 `ScaledX`/`ScaledY` 分流（旧单 `Scaled(int)` 已删），
  字体取窄边等比缩放、下限 6pt（字不变形）；单轴触底（`MinZoom`=0.15，
  显示区被挤到极小）时画布大于显示区、滚动条兜底（站一个不少，只滑不丢）。
- **面板紧凑 222×205→204×170**：状态块 60×23→56×20、值框 148×21→130×18、
  延时框 80→66、设置按钮 60×50→50×42、选中框 23→18、行全选列 80→64、
  行高 225→182；锚定链结构不动、交接缝仍 4px（开电流行 170→188，
  下游下移 18 间距不变）；内容 1896×2025→1736×1638，
  1080p 下 zoom 由 0.77/0.45 升到 0.84/0.55。旧尺寸 `PanelLayout.json`
  属运行产物，删掉重导一份新缺省即可（项目未上线，不做旧文件兼容，
  `LoadOrDefault` 里旧指纹删除/字段自愈分支已清干净）。
- **选中框恒正方形＋跟面板走**：边长取布局矩形缩放后的较小边
  （`SelectBoxSide`，双向拉伸不再压成扁条），右上位置仍走
  RightMargin/TopMargin 锚定，绘制与命中同源（`GetSelectBoxRect`/
  `GetSelectBoxLocalRect`，点选不漂移）。
- **显示区最小宽高限制**（"关于 → 主页区域调整"防呆）：`HomeLayoutConfig`
  加载按 Range 钳制（手改 json 写 5000 高/负宽进不了主窗）；
  编辑器输入写入前再钳一次（手输超限到不了 json）；`MainForm` 新增
  `MinWorkstationPanelWidth`=640，右侧再宽（json 最大 600）也不能吃掉
  Panel1 这 640px（`ClampRightPanelWidthForWorkstation` 纯函数）；
  `SplitterDistance` 设置加 try/catch（极端尺寸瞬间越界不拖崩主窗）。

### 为什么这么改

- 用户要"72 张图一屏看全、不用拖滑块、不同屏自适应"：8×9 内容接近正方形、
  显示区宽扁，旧"按宽顶满＋纵向滑"永远有滑块；双向铺满＋面板压扁
  （内容纵横比 0.94→1.06）是唯一不改列数达标的路。
- 值框 148 宽多是省略号撑的（压力文本短、SN/配方长了也显示不全），
  130 省出的 18px 列宽＋纵向收紧的 35px 行高直接换成缩放比，
  字反而更大。选中框扁条是双向拉伸的必然副产品，边长取小边即正方形。

### 验证

- 回归 1852 断言全绿（布局基线换 204×170 全套坐标＋交接缝/开电流几何；
  新增 Both 双向/非法、MinMax 常量、矩形双向、挂载双轴＋精确铺满、
  选中框正方形＋命中同源、HomeLayout 越界钳、右侧保 640 宽 7 条、
  编辑器输入钳 3 条；旧按宽 `ComputeFitZoom` 及用例已删）。
- harness 真窗验证（1080p 级 1467×907、设计 972×799、开电流三档）：
  画布与显示区 ±1px、无横竖滚动条、72 面板全绘制、SN 有字；
  目检单格：六行＋按钮＋正方形选中框齐全，标签/值字无裁剪
  （像素级复核：标签墨迹止于框边 14px 前，早先"超宽"读数是把值框黑边框当了墨迹）。

## V1.88.16 — 工作状态块删除（2026-09-14，现场确认信息冗余）

## V1.88.16 — 工作状态块删除（2026-09-14，现场确认信息冗余）

### 改动范围

- **工位面板工作状态块整个删除**：空闲/选中/繁忙/故障/已完成 5 态文字块全部不要，
  状态只看面板底色（白/浅黄/浅粉/淡钢蓝）＋上电/下电块＋真空三色块，信息无损。
- **真空块搬去第一行(153,29,60,23)，接替当上链锚定基准**：下电块 Y/H 对齐真空块、
  压力框 Y 吊真空块下方（29+23+15=67 不变）；**压力值框加长到宽 148**
  （右缘改对齐设置按钮，与 SN/配方框左右同界）。其余坐标零变化。
- 删 GridItem Work* 字段（Status 保留，面板底色＋深色切换还用它）、5 个 Work 配色
  （字段＋配置属性）、绘制调用、悬停分支；旧 PanelLayout.json 见含 RcWorkState
  指纹直接删文件回新缺省（项目未上线，不做字段级迁移，改干净）。

### 为什么这么改

- 5 态全能由底色＋上下电/真空块推导，文字块纯冗余；省出位置给压力值框加长，
  长压力值在小缩放下可读性更好。

### 验证

- 回归 1831 断言全绿：布局坐标（真空 29/压力宽 148/右缘同界/下电跟随）＋删除锁
  （布局/网格/GridItem 三处无残留）＋底色四色（面板底色还在，不动）；
  harness 真窗截图确认第一行下电＋真空、第二行压力长框。

## V1.88.15 — 纵向滑块拉不到底＋面板间隙点选（2026-09-14，现场反馈）

### 改动范围

- **拖 Splitter 改宽后纵向滑块拉不到底（harness 实锤根因，非时序慢）**：
  - 现象：手动调大工作站区宽度后，纵向滑块卡在 80% 处拉不到底（或底部大片空白）。
  - 根因：`Resize` 事件里调 `PerformLayout` 正撞上布局挂起、被静默忽略，
    父容器 `DisplayRectangle`/滚动 `Maximum` 卡在旧内容上（vMax 纹丝不动、2 秒不收敛），
    旧滚动值超新范围即卡死；附带横向条误判闪现还挤占客户区高度。
  - 修（只动网格自家容器）：`UpdateCanvasSize` 显式设 `AutoScrollMinSize=Size`
    （值语义驱动滚动范围，不看子控件布局时序）＋同步布局后按比例恢复滚动位置＋
    `BeginInvoke` 在布局彻底完成后跑 `ClampScrollToContent`（再跑一次布局＋压横向条＋钳位置，
    释放检查防 H5 重建串扰）。`Layout` 事件里压横向条试过无效（布局引擎事后覆盖），已删。
  - 验证：harness"滚到底→加宽→减窄→再到底"全 OK（posY==理论最大、横向条无、2 秒稳定）。
- **面板间隙点选误翻选**：行列整除把面板间的缝隙算进上一格，点缝隙勾选上一个面板。
  `TryHitPanel` 加内容 bounds 检查，缝隙一律不命中（悬停同步消失）；回归锁行/列缝不命中＋底边内仍命中。

### 为什么这么改

- WinForms 布局是异步排队的，`Resize` 里指望同步布局必跑是错的；滚动范围必须用值语义（MinSize）锁死，
  不能赌布局时序。事后校正只敢放 `BeginInvoke`（布局真完成后），`Layout` 事件里与布局引擎对抗注定失败。
- 面板缝隙不是面板，点中不该有动作（触摸屏 fat-finger 更易点缝）。

### 验证

- 回归 1826 断言全绿（新增间隙 3 条＋挂载 zoom/MinSize 2 条；纵向滑块是布局时序问题，回归 harness 无句柄跑不了
  AutoScroll，用独立 harness 程序化验证：到底值==理论最大、横向条无、2 秒稳定、截图到底完整无空白）。

## V1.88.14 — 延时0阀电同开＋单击点选＋按宽自适应＋全完成停风机锁（2026-09-14，与客户确认后）

### 改动范围

- **延时=0 启动阀电同开、直接计时（客户新口径，不兼容 V1.88.13 的 Q2"近似同时"结论）**：
  - 延时段的本意就是"电源断电、只让真空吸附"的等待；延时>0 现状已符合（启动只开阀），不动。
  - 延时=0＝不要这段等待：`StartSingleTestCore` 里真空阀与载台电源同时开、直接进 Aging、
    计时起点即启动时刻，老化全程阀电保持常开，只在完成/停止/急停/报警时关闭。
  - 真空保护不丢（客户二选一确认保留报警）：确认宽限照常保留（刚开阀常压不立即报警），
    到位后由 Aging 分支关闭宽限并记"真空建立"；宽限超时未到位报"真空建立超时"断电、
    后续失压按老化正常报警断电（`ClassifyAlarm` 天然覆盖 Aging）。
  - `ShouldPowerOn` 延时≤0 短路 true（覆盖"启动上电写失败回滚 Vacuuming 后下轮重试"，
    重试同样立即上电）；定格 `_sessionDelaySecs` 由 Round 改 Ceiling 存秒
    （Round(0.5s)=0 会把 0.5s 误判成延时0，Ceiling 不足1秒按1秒等，现场整数秒无影响），
    启动侧 `zeroDelay` 同口径 Ceiling 判定，两侧永远一致。
  - 三窗延时 tooltip、启动确认框同步"填0阀电同开"；恢复/续跑重走启动，延时0同样同开。
- **选中框常显后单击点选（长按整套删除）**：
  - 点选中框或点面板空白即切换选中（鼠标与触摸屏同走 MouseUp，无门槛）；
    `IsAnySelected` 门控、`ClearAllSelection`、长按计时器/Tick/常量全部删除，无代码残留。
  - 拖动超 10px 仍走拖拽滚动、抬起不选中（滑动浏览不误选）；取消选中逐台点回或整行"取消"按钮。
- **主界面自适应：按宽顶满、纵向滑动（列数保持 8×9 不动）**：
  - `AutoFit`（默认开）：zoom＝中间区可用宽/内容宽并进 `Scaled`（与 DPI 同路，不碰变换矩阵），
    字体等比缩放、下限 6pt；父容器 Resize/挂载/DPI 变化/行高变化时重算（防抖 0.001）。
  - 过程：首版等比一屏（min 取小边）目检实锤"缩太小、右边空一半"；改 12×6 试过填满但用户明确不要动列数，
    已回退；最终按宽顶满（1080p 下约 0.83，字清晰、无右侧空白），高度超出部分纵向滑动看。
  - 关掉 `AutoFit` 回 zoom=1 原尺寸。
- **全完成后冷却送风机停止（现状即符合，未改逻辑，补回归锁 + 补停失败缺口）**：
  - 完成即退出在测，采集循环末的 `UpdateFanLifecycle` 见无在测即停风机；部分完成、部分在跑则保持。
  - 之前只锁了"末台手动停止"，本次补"两台到时完成→风机停"端到端（E26b）。
  - 【加固】末台退出后停风机下发失败以前直接丢（`_fanRunning` 先置 false，风机一直转费电）：
    现在失败保持运行态、下轮继续补停，事件只记一次不刷屏（S15 锁：边沿一条＋保持运行态）。
- **横向滚动条禁用（只支持上下滑动）**：网格按宽顶满横向永不超宽，横向条出来看着怪，
  主窗直接禁掉；拖拽滚动同步只算纵向分量，左右拖内容不动。

### 为什么这么改

- 客户确认：延时是"电源断电、真空吸附"的等待；延时0就是不要等，直接双开保持常开。
  旧逻辑延时0仍等真空到位才上电（"近似同时"），不符合客户要求。
- 现场触摸屏：长按 0.8s 选中难用，常显后点一下即打勾才顺手。
- 现场反馈 72 站拖动滑来滑去不方便，又不要动列数、嫌等比太小右边空：按宽顶满是三者平衡点。

### 验证

- 回归 1821 断言全绿：ShouldPowerOn 新口径（0/负直接上电、>0 双条件）＋延时0端到端 Sweep
  （双开/Aging/计时起点/宽限保留与关闭/超时断电对照）＋单击翻转/长按删除锁＋
  ComputeFitZoom 按宽/字体下限/zoom 并进 Scaled＋E26b 全完成停风机＋S15 停风机失败补停；
  受影响的旧用例按新口径同步（E4/场景2/S1/R4 改非零延时保原场景，场景4/5/P4/R2/P5/MES 注释与断言跟新语义）。
- harness 真屏截图目检：8×9 按宽顶满站大字清、无右侧空白、纵向滚动条正常。

## V1.88.13 — 配方名改下拉选择＋重复启动确认（2026-09-14，与客户工艺核对后）

### 改动范围

- **配方名输入框 → 下拉单选**（"傻瓜化"，根除手输错名串配方）：
  - 批量设置配方窗 `txtRecipeName`(UITextBox) → `cmbRecipeName`(UIComboBox，
    `DropDownList` 禁手输)；工位设置窗 `txtRecipe` → `cmbRecipe`（首项空串=不绑配方）。
  - 选项 = 配方库全部配方名，构造时填；批量窗默认不选中（保存空名照旧拦截），
    工位窗默认选空项。选中即按名查库回填延时/烧屏/极限温度/负压/显示模式。
  - 新建配方仍走「参数设置 → 配方管理」（下拉只选不改）。
  - 工位窗脏数据（回填名在库中已无，如配方被删）**追加显示 + 保存时拦停**，
    明示"配方不存在，请重选"——以前静默回退全局配置的口子彻底堵死。
  - 两窗 `_recipeAutoComplete`（RecipeAutoCompleteProvider）与 Designer 里的反射
    Dispose 段一并删除，`Services/RecipeAutoCompleteProvider.cs` 整文件删除
    （csproj 登记同步删；功能已被下拉替代，无引用残留）。
  - 回填守卫 `_fillingRecipeCombo`：LoadStationData/FillRecipeCombo 程序设选中时
    不触发回填（防库参数覆盖刚回填的缓存/下发值）；用户亲手选才回填。
- **重复启动（Q1 核对结论，现状即符合要求，未改逻辑）**：已开启的工位再次启动
  不断电、不关阀（电与真空保持），只重置延时/烧屏/报警/规则计时。上电瞬间
  `WriteOutput(载台, true)` 为冗余置位、不掉电，产品吸附不中断、不会掉落；
  关阀只发生在停止/完成/急停/报警路径。
- **抽真空→上电间隔（Q2 核对结论，保持现状）**：间隔 = 真空建立耗时与配方延时
  取较晚者；延时配 0 则真空一到、下一个采集周期（缺省约 1 秒）即上电，近似同时。
- **单工位配方隔离（Q3 核对结论）**：已确认无串台 bug——各工位按 `deviceId`
  下标隔离定格 `_session*` 参数，启动只读本工位配方；下拉化后连"手输错名回退
  全局"的唯一缺口也不复存在。

### 为什么这么改

- 客户工艺担心"重复启动会掉件"：实测逻辑本就是电/真空保持、只重置计时，产品不受扰。
- 手输配方名会打错、打错就静默走全局配置（阈值/时长全不对）；下拉单选所见即所得，
  从交互上根除串配方。

### 验证

- 回归 1783 断言全绿：删除 Provider 的两组旧用例，新增"类型/字段已删"双锁 +
  两窗下拉三态（DropDownList/选项=库名/默认选中态）+ 脏数据追加 + 亲手选回填参数；
  探针真窗截图确认批量窗/工位窗下拉渲染正常（配方名显示为下拉框）。

### 复查补救（同日，查 V1.88.13 提交时捞出 3 产品 bug + 1 用例耦合，全已修，1783 全绿）

- **工位窗开态开窗显示模式回填丢失（V1.75 遗留）**：构造期 `LoadStationData()` 在
  `_displayModeShown` 赋值前执行，`FillDisplayModes` 开头守卫恒 false，
  开显示维度的项目开窗后显示模式必空、点保存还会连带清空（缺省关态恒空，
  所以回归从没红过）。修：开关先定死再 `Load`，尾部补字典改 `if (开 && 空)`；
  补"开态开窗配方 A + 显示红场回填"锁。
- **配方名比较单边 Trim（本次引入 + FindRecipe 同源）**：批量窗 handler 用 Ordinal
  精确比且库名不 Trim，库名若含前后空格（老文件手改可能留）选中永不回填；
  工位窗 `FindRecipe` 同样单边 Trim，还会把空格名当脏项清掉。修：两边都
  Trim + 忽略大小写，与 `FindDuplicateIndex` 同口径；补"空格库名 C 回填 45 秒"锁。
- **工位窗脏项切回正常值不清（本次引入）**：`SelectRecipe` 命中库中值后，
  之前追加的脏项还留在下拉里可点，点了就保存拦停。修：程序选中前先
  `RemoveDirtyRecipeItems()` 清脏（首项空保留，守卫内删不触发回填）；旧断言补 Count 锁。
- **新用例与静态缓存顺序耦合（测试健壮性）**：`new StationSettingsForm(…, 1)` 撞
  `StationCacheTests`/热更残留的 deviceId=1，全绿靠执行顺序运气。修：块内
  `ResetStationCache()` + 工位号改冷僻 991/992。

## V1.88.12 — 时间名称统一＋真空灯三色＋选中框常显（2026-09-14，用户要求）

### 改动范围

- 时间名称全仓统一为"延时时间/烧屏时间"：延时时间=上电前等待（开阀后等多久才上电），
  烧屏时间=上电后老化时长（跑够多久自动完成）。配方管理/批量设置/工位设置三窗标签、
  工位面板两行标签、ID 绑定导出表头、策略窗副文本、启动确认框、事件日志文案同步改；
  内部命名同步改干净（项目未上线，无老文件包袱）：`StartTime`→`BurnInTime`
  （RecipeConfig/BarometerData/StationInfo/工位缓存/ID绑定）、三窗控件
  `nudStart*`→`nudBurnIn*`/`lblStart*`→`lblBurnIn*`、面板缓存与布局锚定
  `DelayStart/DelayArrive`→`DelayTime/BurnIn`（含 PanelLayout.json 键名）；
  唯二保留：`_testStartTimes`（上电时刻DateTime，与时长无关，注释已辨析）、
  规则变量 `delaysecs`/`duration` 与 MES 上报 `duration`（中性英文，语义本来就干净）。
- 真空灯三色：阀没开=灰"真空关"（逻辑不变）；阀开且负压到位=绿"真空开"；
  阀开但负压没到阈值=红"真空开"（开了没吸住，开阀即见红，不用等超时报警）。
  到位标记 `BarometerData.VacuumInRange` 由 DeviceManager 按该工位有效阈值
  （测试中用启动定格、未测试用全局，跳过抽真空恒 true）每轮填入，面板只显示不判定，
  与报警同口径；红色可配 `PanelLayoutConfig.ColorVacuumAlarm`（缺省 255,0,0，
  老 PanelLayout.json 缺字段回退红色）。
- 选中框常显：以前无选中时全场无框，操作员找不到点哪里；现在所有面板右上角永远画框
  （选中绿✓/未选中空心），`DrawPanel` 去 `anySelected` 参数、`InvalidateAfterSelectionChange`
  删除（单台翻转只局部重绘）；`IsAnySelected` 保留给交互门控（无选中时单击不翻选）。

### 为什么这么改

- 三个窗叫"启动时间"、面板叫"延时到达"，操作员对不上号；统一后所见即所得。
- 以前阀开恒绿，管子掉了/漏气要等宽限超时报警才知道；三色后开阀即见红，现场一眼定位。
- 判定口径只放 DeviceManager 一份（面板不算阈值），显示与报警永远一致，不会灯绿报警。

### 验证

- 回归 1773 断言全绿：同步配方窗 tooltip/标签断言，新增面板 ApplyData 三态反射用例
  （阀关灰/到位绿/未到位红＋下电不变）与常显签名锁（DrawPanel 4 参/旧调度已删/门控保留），
  新增采集端到端 `SweepVacuumInRangeFlag`（常压 false→到位 true＋Clone 携带）。

## V1.88.11 — 发版脚本加调试包开关（2026-09-15，用户要求）

### 改动范围

- `obfuscated_release.ps1` 加 `-DebugPackage`（不翻标记、不混淆，其余组包验收同路，
  产物 `release/<版本>-dbg/`，水印标"调试版"）；构建一律改 Rebuild（增量 Build 会残留
  上次翻过的标记，调试包跑出混淆版水印，验收 A3 实锤）。

### 为什么这么改

- 调试期发工控机联调：调试包堆栈可读不用反解，改得勤也不心疼；保护靠激活绑机器＋不发 pdb。

### 验证

- `-DebugPackage` 一次跑通：A 12/12（含 A3 调试版标记）＋B 对账＋C 冒烟全过。

## V1.88.10 — 一键混淆发版流水线＋首个混淆包 V1.88.9-obf（2026-09-15，用户要求）

### 改动范围

- 新增 `scripts/obfuscated_release.ps1` 一键发版（前置检查→Release 构建→Obfuscar 混淆→
  组包→三项验收→还原标记；工作区脏默认拒绝，`-AllowDirty` 硬发记 diff 进归档）。
- 新增 `tests/ObfuscationAcceptance.cs` 验收跑器（behavior 12 项＋dump 模式；对账必须
  分进程各 dump 再 diff，同名同版本程序集同 AppDomain 只能存在一份）。
- `tools/obfuscation/obfuscar.xml` 修正 Skip 写法（`type`/`name` 分开写；Models 改整命名空间跳过）＋
  补 `ExtraFrameworkFolders`（v4.7.2 引用目录，否则报 Unable to resolve System.Windows.Forms）。
- 打出首个混淆包 `release/V1.88.9-obf/`（包：混淆 exe＋依赖＋config＋部署说明，可直接拷工控机；
  归档：Mapping.txt＋全包 MD5＋pdb＋配置＋版本，gitignore 永不入库）。
- 内部培训文档加第十二章"混淆发版操作指南（小白版）"＋自查 14/15 条，同名 PDF 已重转；
  skill 加"一点六、发版流水线"节；`.gitignore` 加 `release/`。

### 为什么这么改

- 代码就是饭碗：C# 不混淆等于送源码，必须有一条小白也能走通的发版路。
- 血泪两则：①Skip 写成 `name="类型.成员"` 会被静默忽略，验收 A12 当场抓到两窗联想字段被改名
  （配方联想崩），改分开写法后 12/12＋Models 342 行对账一字不差；
  ②新增 ps1 无 BOM 会被 PS5.1 解析劈开报 ParserError（与交互式行为不一致的还有 XML 适配器赋值，
  一律走显式 DOM）。

### 验证

- `obfuscated_release.ps1 -AllowDirty` 一次跑通：构建→混淆→组包→验收 A/B/C 全过，
  `IsObfuscatedBuild` 已还原 false（git diff 无残留）。
- 混淆包实测：真启动 22s 存活，AppLog 首行水印含 V1.88.9＋混淆版，业务日志（设备/IO/风机/扫码枪）
  与崩溃落盘均正常，零 Crash 文件。

## V1.88.9 — 调试部署诊断三件套：启动水印＋崩溃落盘＋混淆排除表（2026-09-15，用户要求）

### 改动范围

- 新增 `Services/BuildWatermark.cs`（对外版本号 V1.88.9＋程序集/文件版本＋exe 构建时间＋
  混淆标记＋进程位数＋OS，纯函数可单测，拿不到兜底"未知"绝不抛）；主窗体构造第一行
  `WriteLog(GetStartupLine())` 写水印，客户拷回 Logs 先看这行定版本。
- 新增 `Services/CrashLogWriter.cs`（一崩一文件 `Logs\Crash_yyyyMMdd_HHmmssfff_xx.log`，
  含水印＋线程＋类型＋消息＋全堆栈；null/非 Exception 对象兜底，绝不抛）；
  `Program.cs` 两个全局异常口改成"先落盘→再补 AppLog 摘要行→弹框带文件路径请客户发回"。
- 新增 `tools/obfuscation/obfuscar.xml` 混淆配置样例（调试期不用，只归档备用）：
  Models 全跳过属性/字段重命名（Json 存盘兼容）＋字符串反射点跳过
  （`DeviceConfig` 全属性/`WorkstationGridView.SetDarkMode`/两窗 `_recipeAutoComplete`），
  含稳定后打混淆包五步与发版归档清单。
- 回归加 `DeployDiagV188_9` 模块 22 条（水印纯函数/空兜底/调试期标记锁＋崩溃
  文件名/正文/真实落盘/连写不互盖）；`get_affected_modules.ps1` 登记新文件映射。

### 为什么这么改

- 调试期一天可能发多个包，无水印的日志对不上版本；以后上混淆版堆栈变天书，
  必须靠"水印版本号→mapping 归档"反解。以前崩溃只弹窗，客户点掉即无据可查，
  远程只能靠口述截图。混淆排除表现在定好，免得稳定后现配把字符串反射点炸了
  （策略页/设置表/主题切换全是字符串反射，比日志更怕重命名）。

### 验证

- `build_and_test.ps1` 全绿（构建→真机冒烟→全量回归 PASS=1758 FAIL=0，含新模块 22 条）。
- 产品代码改动：`Program.cs`（两异常口）/`MainForm.cs`（构造首行水印）/csproj 登记 2 新文件。

## V1.88.8 — MES 自助对接成文＋禁词误伤修复（2026-09-14，用户要求）

### 改动范围

- 客户版第七节扩成 MES 自助指南（7.1~7.7：原理/找厂方拿 5 样/Mock 先行两步走/
  配置字典/15 字段表/排障三步/何时找我们）；§六§九"只看不动"改"改值走系统设置"。
- `docs/通讯接入.md` §7 扩成参数字典（真改名/大小写/分隔符/DPAPI 换机重填/队列上限/
  2xx 成功口径/改代码 5 边界），与客户版例子对齐，可直接甩客户。
- 操作员版§九加 1 条（MES 不用管＋批号/SN 保证扫对）；内部版 10.6 加联调四步＋
  代码边界＋甩附件名，§六第 8 条/§七排障行/自查第 11 条同步（规则变量 12→13 与代码一致）。
- `check_docs.py` 禁词 dev 改词边界匹配（本站字段 device 含 dev 子串，老写法误杀字段表）；
  全局 skill 同步（§十一模板＋§四 MES 分层写法＋§五自查＋§六大纲 MES 行）。

### 为什么这么改

- HTTP 对接改配置就够，成文后客户能独立走完 Mock→真发，不用我们跟；禁词不修，
  客户版一写 device 就红灯，自助章没法写。

### 验证

- `check_docs.py` ALL PASS；三份 PDF 已重转（>50KB）；产品代码零改动。

## V1.88.7 — 截图 harness 定版同步＋skill 固定路径铁律（2026-09-14，用户要求）

### 改动范围

- `tools/DocShot/DocShot.cs` 同步最终版（哈希一致；含校准阈值 distinct>=6 &&
  dark>=8、看门狗、定压源、送风机窗 5 秒等待）；说明补固定路径声明。
- 全局 skill：harness 落盘改为固定路径铁律（有沉淀禁重写，只改种子与名单），
  §十四分工线收紧（找 harness 只认 `tools/DocShot/`，无沉淀上报人类不硬造）。

### 为什么这么改

- skill 已抽为全局通用，不同项目截图 harness 不通用，沉淀到项目固定路径，
  后续换弱模型重跑即得同样效果。

### 验证

- 沉淀源与最终版哈希一致；check_docs.py 沿用上轮全绿；产品代码零改动。

## V1.88.6 — 客户版补 admin 实操＋IO 备用映射可视化（2026-09-14，用户要求）

### 改动范围

- 客户版：系统设置展开为分类逐项实操（动什么/别碰什么/要不要重启）＋用户管理
  全流程＋报表列设置＋策略节点改配置；新增"备用通道映射"节（右键开连线页→
  连线→开开关保存，三铁律＋验证＋取消＋文本格式）＋新截图 `18-ioremap.png`；
  自查加 2 条。内部版 10.3 补映射三层技术段，自查加 1 条。
- 去开篇引用块（三份标题后直接进第一节；skill§四加禁写规则）。
- skill 防漏补丁（根因：盘点没扫右键菜单、"需要权限"一句话带过、功能无双向对账）：
  §二盘点三硬动作（右键枚举/权限×功能矩阵/双向对账）＋§五对账两条＋客户大纲更新。
- 文档 html 中间件转完即删（md_to_pdf 成功后自删，--keep-html 调试保留）；
  核验脚本只保留 Python 单脚本（ps1 已删，双份必分叉），加 PDF 配对＋html 残留两项；
  现存 3 个 html 已清；全局 skill 同步（§十三清理铁律＋§七第 8 步＋§五清单行）。

### 为什么这么改

- 客户技术员手握 admin，不能只写"需要管理员权限"；备用映射是独立功能线，
  右键入口在文件列表里看不见，盘点方法论有缺口。

### 验证

- 映射串走 `ParseAll` 生产解析预置 2 条，连线截图人眼确认；
  md_to_pdf＋check_docs.py 全绿；客户版无 dev；产品代码零改动。

## V1.88.5 — 内部版加技术实现篇（2026-09-14，用户要求）

### 改动范围

- `docs/内部培训文档.md` 新增"十、核心模块实现思路"（编排/DeviceManager→判定/
  AgingSequencer→通讯对接→账号密码→授权加解密→MES→规则引擎→存储与项目档案，
  方法名/寄存器/公式与代码一致）；自查加技术 5 条；同名 PDF/HTML 同步重转。
- 附带纠正：规则变量是冻结 **13** 个（V1.74 加 current），老文档写 12 没跟上。
- 全局 skill 内部版大纲模板同步技术篇结构（每节"职责边界/关键机制/改动红线"三段）。

### 为什么这么改

- 内部培训只有使用层面不够，接手维护必须知道逻辑写在哪、为什么写在那、改后缀。

### 验证

- 关键断言全部 grep 代码核对（CollectData/HandleAlarm/UpdateFanLifecycle 签名、
  RuleExpr.Vocabulary 实测 13 个）；md_to_pdf＋check_docs.py 全绿；产品代码零改动。

## V1.88.4 — 三份手册转 PDF＋skill 落 PDF 环节（2026-09-14，用户要求）

### 改动范围

- `docs/` 新增三份同名 PDF（md→样式 HTML→Edge 无头打印；700~780KB；
  `.html` 中间件保留供预览）；`tools/DocShot/md_to_pdf.py` 新脚本沉淀。
- 核验脚本加第 2b 项（手册 md 必须有同名 pdf）；全局 skill 加§十三＋总览第 8 步＋核验清单 PDF 行。
- 修 md_to_pdf 取 Edge stderr 在中文机上炸读线程（按字节收再 replace 解码）。

### 为什么这么改

- 客户现场要直接能打的文档，一步到位 md＋PDF 双交付；以后改文档重跑两脚本即全量更新。

### 验证

- md_to_pdf ALL PASS；HTML 无头截图人眼确认字体/图片/表格正常；check_docs.py 全绿。

## V1.88.3 — 客户版手册 + 三文档补全 + 全局 skill（2026-09-14，用户要求）

### 改动范围

- 新增 `docs/客户技术工艺使用说明.md`（详细度对标内部版；去 dev 账号/发码工具口径；
  加换型清单/配方设计方法/策略选用/报表 MES 联调/何时叫售后；演示机截图注明示例）。
- 三文档分段补全：单次写入超 ~8KB 会被静默截断（文件内留 `...[truncated NNNN chars]` 标记），
  三份初稿各被截一段，已分段续写补全并全仓扫标记清零。
- 图片保留入库（用户确认）：`docs/images/` 17 张共用配图开箱即用；`tools/DocShot/` harness 沉淀
  （`DocShot.cs`＋说明＋核验脚本只保留 Python 单脚本 `check_docs.py`，跨平台，双份必分叉）。

### 为什么这么改

- 客户技术/工艺要自己换型定配方，但不能看到 dev 隐藏账号与内部发码流程；
  原两份（操作员太浅、内部含机密）都不宜直接发客户。

### 验证

- 客户版 grep 无 dev/发码工具字样；三文档逐段复读首尾完整；编码 UTF-8 自查通过；
  产品代码零改动，不跑回归。

## V1.88.2 — 使用说明文档重整：两份图文手册 + Mock 实拍 17 图（2026-09-14，用户要求）

### 改动范围

- 新增 `docs/车间操作员使用说明.md`（给小白操作员：开机登录→主界面四区→
  8 步生产流程→状态文字对照→报警处置→点检→禁忌→排障，通俗语言，17 张真实截图）。
- 新增 `docs/内部培训文档.md`（给内部人员：权限矩阵/dev 隐藏账号→参数设置四项→
  系统设置/测试窗口→软件授权开户续期→8 条工艺知识→排障手册→交付维护清单→考核要点）。
- 新增 `docs/images/` 17 张实拍图 + `tools/DocShot/` 截图 harness（`DocShot.cs` + `说明.txt`）：
  Mock 定压表（恒 -8.0kPa，确定性演出老化中/已完成/故障）+ 公开 API 驱动真实状态机 +
  TestEventLogger 真实落盘（当天 CSV 备份还原，不污染真实日志）+ 按窗体类型二选截图
  （对话框 PrintWindow / 自绘画布置顶真屏）+ 非空双指标校验（distinct>=6 && dark>=8，
  校准表见 harness 说明）+ 防卡住三层（Dispose 关窗/300ms 看门狗自动点模态/单张失败续拍）。
- 删除旧 `docs/现场工程师培训手册.md`、`docs/内部开发人员说明.md`（被上两份替代，无保留意义）；
  `docs/通讯接入.md`（唯一协议文档）保留；README 快速定位表同步新文档链接。

### 为什么这么改

- 旧两份手册是工程师口吻、无截图，小白操作员看不懂、学不会；新手册每步操作都配
  真实软件截图，照着点就能生产。
- 第一版截图是空状态（历史 0 条、下料 0 台、配方英文示例、策略画布空白），现场看了
  以为功能是坏的；重拍全部带 Mock 生产数据（62 条历史、2 台可判、3 条绑定、
  策略图带活台数、送风机带温湿度），所见即所得。

### 验证

- 17 张逐张人眼核验非空且内容对版；DocShot 末轮除 4 个误杀（登录/批号/项目切换/
  公共参数，图本身正确，校验阈值已按实测校准）外全绿；当天 CSV 还原确认
  （hadCsv=True 还原成功）；产品代码零改动，不跑回归（docs/images/tools 纯新增，
  不进编译）。

## V1.88.1 — 授权付费即恢复权限（2026-09-14，用户要求）

### 改动范围

- 激活窗新增 `ActivatedSuccessfully`（输对一次码写文件后置位，错码/只看不买不置位）；
  `SoftwareActivation` 新增 `ShouldRestoreUserPermission` 纯函数（只有永久/试用中才恢复）。
- 主窗 `MenuHelpLicense_Click` 关闭弹窗后若置位过，重读 ini 重算状态、有效即解灰
  用户权限按钮，不用重启；新设备写过 RunHash2 仍是新设备，不误解灰。

### 为什么这么改

- 以前计时器置灰后本轮不再恢复，现场交了钱还要重启才好使，易被投诉“交了钱不好使”；
  计时器本身仍不自动恢复（与 HJVision 一致），恢复只发生在付费成功那一刻。

### 验证

- 构建一次过；`-Affected` 影响面回归全绿（`SoftActivation` +6：永久/试用应恢复、
  新设备/过期不应恢复、新窗未置位、错码不置位）。

## V1.88 — 策略窗标题 tooltip + 参数按钮无权限提示（2026-09-14，用户要求）

### 改动范围

- `ProcessPolicyForm` 右栏每项标题加 tooltip（与 V1.86.5 配方窗同口径）：
  说明与系统设置表同源（`SettingsForm._descriptions` 转 static + 新增
  `GetDescription` 唯一出口，不另写一份文案），超 40 字走
  `SettingsForm.WrapTooltip` 换行（全仓唯一换行口）；标题行必挂，
  文本/多行输入框同挂，下拉框保持"选中项全文"不动（说明在标题行看）；
  复用 `_editorTip` 单例（切节点 `RemoveAll` 清表、关窗释放，不新增字段）。
- `MainForm` 参数设置按钮常亮可点：以前操作员下 `Enabled=false`，
  禁用按钮吞掉 Click，点了零反馈像卡死；现常亮（`UpdateButtonPermissionStates`
  不再置灰），无权限点后弹"权限不够，参数设置需要技术员及以上权限，
  请先在【用户权限】中切换"（`btnParameter_Click` 首行拦截，
  弹窗走 `Sunny.UI.UIMessageBox` Orange 警告档，与通讯测试窗同口径）；
  文案抽成 `GetParameterDeniedMessage` 纯函数可单测；
  下拉内敏感项（项目切换仅管理员）各自二次校验，不因入口放行漏防。
- 录入批号前的"扫码枪未连接"提示同步换 `Sunny.UI.UIMessageBox`（同 Orange 警告档，
  文案不动；全仓扫过，扫码枪相关系统弹窗仅此一处）。
- 操作区 7 按钮全部提示窗转 SunnyUI（`MainForm` 操作 handlers 内 12 处系统弹窗清零）：
  单按钮提示按语义配色（成功 Green/警告 Orange/阻断失败 Red/中性说明 Blue）；
  启动/停止/复位/急停 4 个"是/否"确认框走 `OKCancel`（确定=True 继续，
  取消/X=False 返回，与原来 `!= DialogResult.Yes → return` 同语义）。
  注意不用 `YesNoCancel`：本仓 SunnyUI 3.9.8 的该档只画出单个"确定"
  （Gitee 官方 issue 同款 bug，真屏截图实证），确认框会丢"否"路；
  返回值语义经 IL 实证（确定键置 `DialogResult.OK`，`Show` 以 `== OK` 转 bool）。
- "连接中"提示窗 SunnyUI 化并屏幕居中：`ShowConnecting` 的手写原生 `Form+Label`
  换成 `UIForm+UILabel`（蓝标题，`ControlBox=false` 照旧不可取消）；
  定位 `CenterParent` 改 `CenterScreen`（主窗拖到副屏角落时提示框不再贴边）；
  高度 80→115（UIForm 自绘标题占约 35px 客户区，加高后文字不顶标题，真屏截图验证）。
- 急停/启动确认框文案压短一次看全：`UIMessageBox` 高度内部限死不可调，
  原 8~10 行长文案出滚动条、末行被按钮区裁掉（真屏截图实证）；
  急停压到 5 短行（去空行去"将执行"头，意思全留）、启动压到 6 短行，
  两版截图验证无滚动条；风险提示（0 时长/空 SN，有才拼）超长时仍可能滚动，非常态可接受。
- 修用例挂起：新增的"报警节点标题 tooltip"检查在"改选同步换"（故意改下拉置脏）之后
  切节点，撞上"有未保存修改"模态确认框，无人值守下卡住（现场复现：停在
  "说明缺key回空不抛"之后不动）；切节点前先反射复位 `_dirty`（只读悬停文本，不测脏提示）。
- 历史窗导出按钮 3 提示窗 SunnyUI 化（`btnExport_Click` 内无数据 Blue/成功 Green/
  失败 Red，文案不动；同窗查询/报表列提示不在导出路上，未动）。
- 回归 +8（`UiPureHelpers` 3 条：放行/含权限不够/指明用户权限；
  `PolicyNodeComboV1851` 5 条：key 全有说明/换行每行≤40/缺 key 回空/
  报警节点 UI 层每项标题有提示/反射口径）；`SettingsForm._descriptions`
  转 static 后既有"分类键全有说明"用例改走 Static 反射。

### 为什么这么改

- 策略窗右栏标题全是 5~8 字简称（0时长策略/破空阀点位），现场不知道填什么、
  填错什么后果；设置表里同一 key 的说明已经写清，复用即"所见即所得"，
  且以后改说明只改 `_descriptions` 一处、两边自动同步不分叉。
- 参数按钮禁用零反馈是"沉默失败"：现场操作员点了没反应，第一反应是程序卡死、
  重启甚至断电；有明确"权限不够+去哪提权"的提示，一句话定位，
  与项目切换无权限提示同口径。

### 验证

- 构建一次过（3 警告全是改动前既有）；`-Affected` 影响面回归全绿；
  全量 `build_and_test.ps1` **1730 断言全绿**（V1.87 基线 1722 + 本次 8）。

## V1.87 — 授权改与 HJVision 同源（2026-09-14，用户要求）

### 改动范围

- 删 RSA 一机一证全套（`Services/License/` 三件套 + `Dialogs/LicenseForm`
  + `tools/LicenseKeyGen/` 含私钥 + `Program` 启动闸 + 主窗标题后缀），
  不兼容老证（本项目未上线，无老证包袱，用户确认直接照抄）。
- 新增 `Services/SoftwareActivation.cs`（与 HJVision `MainForm` 软件激活区逐字节同源）：
  `Encrypt`（MD5 取前 15 字节 30 字符）/ `GetCpuSerialNumber`（WMI 第一块 CPU）/
  设备ID码=`Encrypt(ID+"A")` / 设备码=`Encrypt(ID+"1")`（HJVision 的 `currentTime`
  从初始提交就没赋值过，Day 恒 "1"，行为照抄）/ 30天码=`Encrypt(设备码+"30")` /
  永久码=`Encrypt(设备码+"ALL")` / `RunHash2`=0..839 格（<768 有效≈30天）；
  判定全是纯函数（`VerifyActivationCode`/`FindSlot`/`ComputeStatus`），ini 读写走显式 path。
- 新增 `Dialogs/SoftActivation.cs`（布局照抄 HJVision `SoftActivation`，SunnyUI 口径）：
  设备ID/设备码（只读）/激活码 + 激活状态 + 激活按钮；对不上静默无操作（同 HJVision）。
- 主窗加 `hashTimer`（1 小时一格，挂 components 自动释放）：先对 `RunHash1`
  （不对=新设备），再看 `RunHash2`（永久跳过，否则命中有效格写下一格）；
  新设备/过期只弹框 + 置灰用户权限按钮（= HJVision 置灰口令按钮），不阻断启动与生产。
- 存储 `MainSetting.ini [RunHash]`（与 HJVision 同名同结构，kernel32 INI API，
  gitignore 绝不入库，出厂厂商按设备ID手写两键）；同一套《获取激活码》工具零改动通用。
- 缺文件自动建空模板（`EnsureIniTemplate`，只建不覆盖，两键留空+中文注释填法，
  空值照样走"新设备"提醒；用户要求：编译运行后模板自己出来，厂商只填值）。
- 修 `get_affected_modules.ps1` 解析失败（`$Map` 最后一个哈希表尾逗号：
  PS5.1 里 `@(...)` 末元素后跟逗号即整本报 MissingExpression，
  `-Affected` 从 V1.72.4 起就没跑通过；HEAD 版同样红，改动前即坏）。
  另 `-Files` 数组经 `powershell -File` 只认首个（CLI 绑定器静默丢弃），
  多文件点测改传单串分号式（`-Files 'a.cs;b.cs'`），用法已写进脚本头注释。
- 回归 `LicenseV183` 改写为 `SoftActivation`（42 条：RFC1321 标准向量 pin 算法/
  公式关系式/激活比对/绑定/计数格/综合判定/文案/ini 往返/推进一格/窗构造）。

### 为什么这么改

- 公司统一项目管理：同一个《获取激活码》工具能激活 HJVision 和本项目，
  厂商操作口径唯一（设备ID→设备ID码写 ini→设备码→30天/永久码）。
- 代价同步告知用户并确认：无密钥（MD5 公开函数）、无试用、无项目/点数/到期抓手、
  新设备/过期不阻断只提醒——与 HJVision 现象一致。

### 验证

- 构建一次过（3 警告全是改动前既有）；冒烟通过；
  全量 `build_and_test.ps1` **1722 断言全绿**（含新 `SoftActivation` 模块 46 条）。

## V1.86.6 — 内部文档新增授权码签发教程（2026-09-14，用户要求）

### 改动范围

- `docs/内部开发人员说明.md` 新增第十二节"授权码签发教程"：
  分工一句话（私钥不出公司/客户只导机器码）→ 首次准备（csc 编译/genkeys 换钥警告）
  → 每次签发 4 步 → `issue` 参数表 → 常见失败对照表（乱码/机器码/有效期/私钥丢失/
  签名无效/导入被拦/按钮点不了 7 条）。命令与口径逐条对过
  `tools/LicenseKeyGen/Program.cs`（参数名/缺省 `License.lic`/分组串自动去横线/
  cmd 防乱码）与 `Dialogs/LicenseForm.cs`（导出机器码/导入仅管理员）

### 为什么这么改

- 签发流程以前只散在 KeyGen 的 `PrintHelp` 和 AGENTS 铁律里，新人第一次签发
  要翻三处；教程收成"照着敲"的 4 步+对照表，下次签发不用问人

### 验证

- 中文 UTF-8 自查通过；csc 路径与私钥 gitignore 状态已实测确认；
  未改产品代码，不跑全量回归

## V1.86.5 — 配方管理窗 tooltip 全覆盖（2026-09-14，用户："配方每一项都做tooltip，超40字换行"）

### 改动范围

- `RecipeManagerForm` 补齐 6 个配方项悬停说明（配方名称/延时时间/启动时间/
  极限温度/负压阈值/显示模式）：以前只有显示模式有 tooltip，其余 5 项悬停空白。
  标签+输入框两边都挂，超 40 字走 `SettingsForm.WrapTooltip` 换行（全仓唯一入口）；
  实现收成 `SetupTooltips` + `SetTip`，与批量窗/工位窗同口径（含 components 为 null 补建）
- 文案量程按本窗控件写（极限温度 0~300℃/负压 ±9999/时间时0-99分秒0-59），
  不抄批量窗 0~999℃ 文本框口径；回归加 8 条锁（6 项双挂+超长换行每行≤40字）
- 用户反馈"还是没解释明白"后重写三窗文案为大白话（每条=是什么+举例+填错会怎样）：
  延时讲清"先只开阀、等够才上电，00:00:30 举例，0=到位即上电"；
  启动讲清"上电后跑多久自动完成，08:00:00 举例，00:00:00=走全局、全局0才手动停"；
  负压用填-5举例讲透符号（-7=吸住/-3=没吸住）；极限温度/显示模式明说"面板看不见、
  只记档追溯"；工位窗 SN 补"空SN只警告不拦截、中途改SN不影响在测归属"；
  三窗悬停停留加到 15 秒（默认 5 秒看不完长说明）；回归追锁 4 条（先开阀/回退全局/
  符号举例/15秒），查内容先去换行（换行会从例子中间切断，直接 Contains 误杀红过）

### 为什么这么改

- 三个配方录入窗（配方管理/批量/工位设置）中只有配方管理窗缺说明，
  现场配配方时只能靠猜；tooltip 全覆盖是 V1.67 用户原则+V1.73 全仓约定，
  这次把最后一块短板补上，三窗口径统一
- 超 40 字换行走 `WrapTooltip` 是全仓铁律（WinForms ToolTip 不自动换行，
  小屏会横向溢出看不全），新文案直接进同一条路

### 验证

- `build_and_test.ps1 -Affected` 全绿（PASS 1724，含新增 12 条）；
  终结器审计 HIGH=0（ToolTip 进 components 容器随窗体释放）

## V1.86.4 — 删除 AI 开发引导（2026-09-14，用户复核："与AGENTS重复，没意义就删"）

### 改动范围

- 删除 `docs/AI开发引导.md`（cookbook/禁区/验证闭环与 `AGENTS.md` 重复，双源分叉；
  AI 全文读取不缺引导层，看 AGENTS 全文+README 4 节即够）；README 入口行同步清掉
- P2 二期池仍在 V1.86.3 条目备查，不丢；教训：给 AI 的文档只补 AGENTS 没有的信息，
  不嚼第二遍

### 验证

- 全仓 rg `AI开发引导` 确认无残留引用（CHANGELOG 历史条目按惯例不回改）；
  precommit_check OK；未改产品代码，不跑全量回归

## V1.86.3 — 问题确认清单退役 + AI 开发引导（2026-09-14，用户："没必要就删+整理AI熟悉项目的文档"）

### 改动范围

- 删除 `docs/问题确认清单.md`（使命完成：Q 系落定项 V1.84.2 已删，签认表是一次性文件，
  git 历史可回溯；唯一未落地 P2 改造池三项迁移至新文档七节备查，0x2009 冲突预警保留）
- 新增 `docs/AI开发引导.md`（10 分钟接手：设备表/分层必读顺序/业务压缩版/代码地图/
  7 个高频任务 cookbook/验证闭环/禁区/文档分工表；P2 二期池 + 预研 Plan 缺失备忘收进七节）
- `README.md` 快速定位表加 AI 引导入口；现场手册依据行去掉已删文件引用

### 为什么这么改

- 确认稿类的过程文档留着会误导后人"还有东西没确认"，P2 是唯一的真待办，迁到 AI 引导二期池更醒目
- AGENTS 50KB 是红线集合，缺"项目是什么+活怎么干"的引导层，新 AI/新人先读引导再读 AGENTS

### 验证

- 中文 UTF-8 自查通过；precommit_check OK；未改产品代码，不跑全量回归

## V1.86.2 — 文档：新增两篇手册 + 存量核查（2026-09-14，用户："更新文档+整理现场培训与内部开发两份说明"）

### 改动范围

- 新增 `docs/现场工程师培训手册.md`（8 步生产流/报警处置/预置 A-B-C/点检/禁忌 15 节，
  操作入口逐条对过 MainForm 菜单代码；默认账号写明，dev 隐藏入口不写）
- 新增 `docs/内部开发人员说明.md`（索引级：上手路径/常改 12 文件/跟项目-跟机器表/
  三套同步清单/纯函数铁律/UI 红线摘要/授权专节；细则不复述，只指 AGENTS 章节，防双源分叉）
- 存量核查结论：`docs/通讯接入.md` 与 `docs/问题确认清单.md` 均有效，保留不删
  （协议无变更；问题清单 V1.84.2 头与版本序列对得上，P2 改造池仍是待确认项）
- 勘误：`AGENTS.md` 文档同步节引用的 `docs/现场业务预研Plan.md` 全仓无此文件
  （历史遗留引用，待确认是补建还是删引用，本次未动 AGENTS）

### 为什么这么改

- 现场要培训新人、内部要接新人，原来只有 README（偏开发）和协议文档，
  缺"照着做"的操作手册和"地图级"接手文档
- 写手册时按代码逐条核对，捞出记忆偏差已就地按代码修正（如公共参数窗=
  参数设置菜单下 kPa 统一改阈值，非"关于菜单下写设备阈值"）

### 验证

- 两篇中文 UTF-8 自查通过；precommit_check OK；未改产品代码，不跑全量回归

## V1.86.1 — 授权窗眼睛显隐复查修复（2026-09-14，用户："检查下刚改的那笔代码，有bug就直接改"）

### 改动范围

- `LicenseForm`：初始掩码态由代码显式收敛（`PasswordChar='●'`+`Shown=false`，
  不再单信 Designer，防止 VS 重写丢行导致"图标说隐藏、框是明文"分叉）；
  状态行加粗移出 Designer（按当前字号 Bold，家规）；`RefreshView` 的
  `Message` 空指针加固（空即"未知"，不再静默残留旧文案）；空机器码时复制/
  导出明示并拦截（不碰剪贴板、不落空文件）；订阅输入框 `BackColorChanged`
  跟随换肤（白底眼睛不再贴在深色框上穿帮）；`Resize` 改具名订阅，
  `Dispose` 成对退订并补上漏掉的 `_lblMachine`
- `EyeIcon`：`TabStop=false` 收进构造自包含；`OnPaint` 加极小尺寸守卫
  （布局/DPI 抖动压到几像素时不画，避免 `DrawEllipse` 负宽抛到窗体）
- 回归收紧（`TestRunner.cs`）：右缘断言由"框内偏右"收紧到 `PositionEye`
  公式位 ±1px；新增"眼睛浮在最前"断言（被内层编辑框盖住时几何全对但看不见，
  正是 V1.86 血泪本坑）；"显隐不丢值"日志只打长度，不再外泄机器码原文

### 为什么这么改

- V1.86 目检 + 逐行复查捞出的 9 项：单信 Designer 的初始态、空文案 NRE、
  空机器码静默失败、换肤底色脱节、匿名订阅退订不掉、Dispose 漏项、
  Designer 写死字体、用例断言太松（左贴也绿/盖住也绿）
- 眼睛是盖在文本右端的"不透明补丁"，底色/层级/位置三者任一脱节即穿帮，
  故三者全部由代码收敛 + 用例锁死

### 验证

- 构建一次过（仅老 warning）；`-Affected` 回归 **1712 断言全绿**
  （新增"浮在最前"1 条）；终结器审计 HIGH=0

## V1.86 — 授权窗 Designer 化 + 机器码眼睛显隐（2026-09-13，用户原话）

### 改动范围

- `LicenseForm` 纯代码改 Designer 拆分（`LicenseForm.Designer.cs` 装静态边框，
  逻辑留 `.cs`；补无参构造给 VS 预览 + harness 用，执行键只认带参构造）
- 机器码显示框右缘内侧内嵌自绘眼睛图标（新增 `Controls/EyeIcon.cs`，仿 HJVision
  mFormLicenseView）：默认掩码（●●●）防偷窥，点一下看明文 + 图标翻找
  （掩码态=眼睛+斜线，明文态=实心瞳孔）+ 悬停同步换，再点藏回去；
  复制/导出读 Text 真值，与掩码无关

### 为什么这么改

- 用自绘控件不用 emoji/Unicode 字符：老工控机/精简字体下 emoji 字体回退显示方块
  （HJVision V4.4.3 同坑），GDI+ 画线任何字体环境下都有保障
- 眼睛作为显示框的子控件内嵌（非窗体级叠放）：子控件天然浮在父之上，规避了
  "窗体级 Add 被显示框整体盖住、点不到"的坑；位置随输入框 Resize/DPI 伸缩重算
- 目检捞出的另两坑见 AGENTS：①Sunny UITextBox 运行时切 PasswordChar 不重绘
  （文本重推一次逼 WM_SETTEXT）；②PerformClick 在未 Show 窗体上是空操作
  （回归直接调 BtnEye_Click，与点击同路）

### 验证

- harness 像素级验证：掩码态眼睛可见（斜线图案）/ 明文态瞳孔实心、两态图案
  真实重绘且不同（48px 差异）；几何右缘内侧 + 垂直居中；掩码⇄明文交互全链
  （PasswordChar/Shown/tooltip 同步翻转、值不丢）
- 构建 + 冒烟 + **1711 断言全绿**（LicenseV183 眼睛显隐：子控件归属/贴右缘/居中/
  默认掩码+隐藏态+悬停/点开 Shown+明文+悬停/收回三件/值不丢；EyeIcon 映射已登记），
  终结器审计 HIGH=0

## V1.85.1 — 节点选项框按预置下拉口径统一（2026-09-13，用户："每个节点的选项框都按预置下拉改，目检截断就调"）

### 改动范围

- 全部节点 Bool/Enum 下拉（共 16 个）按 `_cboPreset` 口径统一：下拉列表按最长选项
  实测拉宽（`SizeNodeCombo`，不再默认与框同宽 270）+ 悬停看选中项全文（共享
  `_editorTip`，与预置行同手感）
- 切节点清提示表（`DisposeEditorControls` 先 `RemoveAll()`：提示按控件建表强引用，
  不清=已释放下拉被钉住，切一次漏几个）+ 随窗体释放（Dispose 与 `_presetTip` 同处两行）

### 为什么这么改

- 目检确认两处截断：下拉列表里最长 22 字项（事件身份口径"启动定格…"）旧口径下被
  拦腰截断约 90px；闭合框 270 放不下 19 字+中文（完成判定"自动PASS…"尾部被箭头盖住）
- 预置选项文案固定可写死 340，节点是 9 组枚举 + 布尔、长短差 4 倍——实测量一次全都有：
  短的保持框宽不虚胖，长的按需拉宽（最宽 389），480 封顶超了看悬停；以后
  EnumOptions 加新长文案自动跟上，不用手改

### 验证

- harness 全节点实测：16 下拉逐项独立量宽，需要 ≤ 下拉宽全过 + 悬停=选中全文全过；
  最宽项（事件身份口径，389）真实点开展示截图：两选项全文无截断；
  完成下电节点闭合框截图：超长项闭合框截断如预期，悬停兜底
- Sunny 认 `DropDownWidth`（像素扫描下拉白底右缘 397 ≈ 框左+389，差 2px 是边框）；
  `DroppedDown` 只读，程序展不开，目检走真实鼠标点开展示
- 构建 + 冒烟 + **1696 断言全绿**（新增 `PolicyNodeComboV1851` 10 条：全扫到/不比框窄/
  无截断/悬停全文/旧口径反向必截/清表/改选同步/两提示释放），终结器审计 HIGH=0

## V1.85 — 工艺策略预置 A/B/C 一键套用（2026-09-13，用户："做得更傻瓜点，预置几个策略，A不行看B"）

### 改动范围

- 新增 `Services/PolicyPresets.cs`（预置定义 + 套用/探测纯函数：A 标准烧屏 / B 宽松试产 / C 严格出货）
- 工艺策略窗右栏顶部预置行（下拉 + 套用 + 说明，走 PersistChanges 同一条保存路；
  确认框列差异项 + 前置条件 + 换挡指引，并点名配方时长阈值画面极限温度不动）
- 预置行 Designer 化（静态布局进 Designer 可预览，选项填充留代码防 VS 重写吞）
- 下拉看不全双保险（列表拉宽 340 + 悬停全文提示随窗体释放）
- `PolicyPresetV185` 回归模块 36 断言 + 影响面映射登记

### 为什么这么改

- 合肥显耀 MicroLED 微显示烧屏线（炉内单探头 + 冷却风机，72 工位真空吸附 + 载台上电），
  工艺大差不差就三种情况，现场工艺没时间逐项核对
- 提前配好 A（推荐首试）/ B（跑起来优先）/ C（放行标准），下拉 + 套用一次生效，
  切预置 = 换整套 12 个行为开关

### 验证与安全线

- 构建 + 冒烟 + 1686 断言全绿，终结器审计 HIGH=0
- 只动行为开关（全是 PolicyKeys 成员，跟项目走），MES/规则/报表/画面字典/点位/时长阈值一律不动
- 三预置全不碰泄压（本机无阀选了即拦）全不跳真空；
  C 开超温联停但本机上限为 0 时保存即拦（逼人先按炉温填上限，fail-safe）
- 缺省配置探测 = 自定义（预置是刻意偏离现状，不是对现状改名）

## V1.84.2 — 问题确认清单删已落地可配项（2026-09-13，用户："已确定的、客户可自行配置的就删了，没必要确认"）

- 改动范围：`docs/问题确认清单.md`纯文档（156→约110行）。"一、待确认"删除 Q2 回采电流/Q8 报表/Q18 定格语义/Q20 老化画面四组长问答；
  "三、确认稿结论"同步删除对应的 1~4 签认行，只剩"改造清单选行"。P2 改造池（错峰/灯柱/烟感，含 0x2009 冲突预警）、
  附图单台逻辑、真机验证、工艺参数表原样保留。
- 为什么这么改：四项均已落地为客户可配且缺省=本项目现状行为（Q2→V1.74/V1.77、Q8→V1.74/V1.75/V1.76、
  Q18→V1.74、Q20→V1.74/V1.75），再留待确认只会增加签字负担；多项目兼容靠配置项开关，本来就是这套设计的目标。
- 优化点：文件头保留四项"归档一行"（落地版本号+开关名）供追溯；签认表只签改造池+工艺参数。出差带这一份即可。

## V1.84.1 — 大扫荡复查补齐（2026-09-13，用户："看看刚改的东西有没有问题，有问题赶紧修复"）

> 把 V1.84 提交（5a6603d）逐文件复查一遍，揪出 13 处当时漏掉/没改透的，当场修干净；
> DeviceManager 核心行为当时只修了产品代码没有用例锁，本轮补 `DeviceManagerSweep` 模块（44 断言）全部锁死。
> 全量回归 1646 断言全绿，终结器审计 HIGH=0。

### 复查揪出来的真问题

- **策略缓存脏读**（`ProjectPolicyStore`）：大扫荡加了路径键缓存，但只比路径——手改 Policy.json 后重进设置窗读到的还是旧值（改前每次 Load 都读文件，手改即生效）。现按"路径+长度+写时间"三元验证，Save 后刷新指纹。附用例"手改见新值"。
- **原子写非原子**（`AtomicFile`）：大扫荡"先删后搬"中间有读空窗（读方靠 50ms 重试兜，崩溃恰在窗内仍读空）。改 `File.Replace` 原子替换（同目录=同卷无跨卷坑）+ 顺手清上次崩溃残留 tmp。附二次覆盖用例。
- **深度防护只盖一半**（`RuleExpr`）：计数器只在 ParseOr（括号）处 +1，平坦路过也消耗预算；连写 `!!!!…` 走 ParseUnary 递归完全没数。改为只在真递归处计数（括号分支+一元符分支），平坦长表达式零消耗。附"100 连写 ! 被拦 + 浅取反过"用例。
- **SettingsForm 宿主守卫只修一半**：5 个 popup 回写只守了写格，守卫不满足时 `LayoutSections()` 照跑——关窗竞态下照样摸已释放控件。收敛为 `TryWritePopupCell` 唯一入口，不满足直接 return。
- **破空阀碰撞逻辑放错层**：判定位本写在 SettingsForm 里，单测够不着（违反 V1.67"判定类先写纯函数"约定）。搬进 `AgingSequencer.ValidateVentPointCollision` 纯函数 + 5 条用例（阀区/电区拦、预留/输入区放行）。
- **StopAll 风机停失败丢快照清理**：沿用旧顺序，`_fanController.Stop()` 一抛即跳过快照 Clear + 急停事件——下次启动问恢复已急停任务。现风机失败记事件照清快照，仍抛给 UI（"没停掉"看得见）。
- **重建数组漏工位静态信息**：`RebuildStationArrays` 清了状态数组和缓存，`_stationInfo`（SN/配方/延时绑定）没清——缩工位数后旧项目残留串回显。现持 `_stationInfoLock` 同步清（与 `_stateLock` 不嵌套，锁顺序零风险，经全仓 10 处持锁点核查）。
- **MES 响应泄漏 + 缓存非原子**：`HttpResponseMessage` 每次上报漏释放（报警风暴堆句柄）；`SaveBacklog` 漏网没走原子写。两处补齐。
- **UserManager 会话身份缺角色**：改名/改密/删号的"是否当前会话"只比用户名——操作员"x"与管理员"x"并存时串会话（改一边踢另一边）。身份=角色+用户名三处补齐。
- **三处文案/注释与实现不符**：`ReportColumns`/`DisplayModeOptions` 超限提示把"多于"写成"≤"；`TryHitRowButton` 注释称"含 2px 容差"实际严格右界；`PanelLayoutConfig` 自愈缺省手抄属性初始值（改一边忘另一边即分叉，现收敛 `DefaultRcCurrentValue()` 唯一出处）。
- **StationSettingsForm 双问题**：XML 注释 `summary` 写重；`SaveRecipe` 返回值丢弃（盘没写上还以为存好了），现失败弹框。
- **规则原因/订阅隔离补强**：`RuleEngine.HasCompleteExpr` 读 `_completeExpr` 未持锁（顺手加锁）；广播改逐订阅者隔离（多播遇抛即中断，坏订阅拖累好订阅）。

### 复查发现的假绿用例（已改成真锁）

- 网格 GDI 用例用 `GetProperty("Disposed")`——那是事件不是属性，反射拿 null 再 `??true` 恒绿；且 `nativeBrush` 在基类 `Brush` 上（private 不继承），派生类查不到按"降级通过"又绿一次。现走 `IsDisposed` + 沿继承链找句柄 + 6 个全零才算过。
- MES "通讯故障"、`上电失败` 用存在性断言——旧运行残留行即绿。现全改前后差值断言。
- `DisplayModeOptions`/`ReportColumns` 超限截断当时没写用例，现补 200 项截断用例。

### 新增 DeviceManagerSweep 模块（44 断言，Fake 写失败注入 + 短数组 + 反射）

- 上电失败回滚（尝试过+仍在测+没带电+记事件+恢复后自动补上电）、停止先写后清（抛+状态不清+恢复停干净）、
  短数组尾部按失联标 Fault（关阀断电+记通讯故障+头部不受牵连）、短数组下广播仍按总数、
  SkipVacuum 运行中翻开关不改定格、超时/越限/DI 原因文案（反射三判 + 真跑超时行记原因）、
  下料连判第二次进 skipped、热更 6 台↔4 台数组跟上（旧 SN 绑定清）、急停关破空阀、坏订阅不影响好订阅、负延时钳零。

## V1.84 — 全局大扫荡 60+ 项修复（2026-09-13，用户："全局走查+mock模拟，找难发现的顽固bug，改就改干净"）

### 致命/严重（三路走查：编排核心 / 授权·MES·规则·项目 / UI·模型）

- **规则表达式 `||` 分隔冲突**（`RuleEngine.ParseRuleList`）：以前 Split('|') >3 段一律报格式错，
  表达式里用 `||` 的规则全部死亡；改为枚举切分点取首个"表达式+持续秒全合法"组合。附严格变量校验
  （保存即拦未知变量，死规则不再蒙混过关）+ 深嵌套/超长解析防护（防 5000 层括号 StackOverflow 杀进程）。
- **项目名路径穿越全拦截**（`ProjectProfile`）：以前 Delete/Switch 不验名，`DeleteProfile("..\\重要目录")`
  存在即递归删除、Switch 写成指针后续全带出 Projects。统一 `IsValidProfileName`（Create/Delete/Switch/
  ActiveProfile 只认合法名单）；`CreateProfile` 原子化（临时目录组装+Move，无半截空目录）；ListProfiles
  过滤空/野目录（手丢 backup 冒充不了项目）。
- **项目热更改工位数 → 状态数组越界/尾部失控**（`DeviceManager.RebuildStationArrays`）：以前数组只在
  构造定长，CopyFrom 只换血不换数组——调大采集越界整轮被吞、调小尾部在测台硬件保持上电无人关。
  新增重建入口（数组+`RuleEngine.Resize`+采集间隔热更），热更时调。
- **上电写失败即假 PASS 流出**（`ProcessTestingProgress`）：耦合器掉线瞬间写载台电丢失，状态机已进
  Aging 开始计时、压力凑巧在阈值内一路走到 PASS。现写失败回滚 Vacuuming + 记"上电失败"事件下轮重试；
  SkipVacuum 分支写失败清状态再抛。
- **启/停/急停/复位 IO 写失败软硬分叉**（`StartTesting`/`StopTesting`/`StopAll`/`ResetDevices`/`HandleAlarm`）：
  批量启动单台隔离、先写后清（写失败状态不清、台还显示在测，看得见没停掉）、急停写失败弹框明示、
  急停补关破空阀（以前漏了，泄压后急停阀一直开着）。
- **MES 上报器**：队列有界（2000，满丢最旧+记事件）、worker 重试 Sleep 可中断（去 10s 静默钳制防重试风暴）、
  缓存落盘 2s 节流、Dispose 转存内存余量（以前直接丢）、缓存绝对路径（防 cwd 漂移）、字段映射真改名
  （配 `eqId=device` 不再同时发出 device）+ 本站键大小写兼容、HttpClient 进程单例复用。
- **原子写落盘（新建 `Services/AtomicFile.cs`）**：快照/配方/策略/工位缓存/用户/授权/试用/记住密码
  从裸 WriteAllText 改为"临时文件+改名"，断电/杀进程不再截断 JSON 静默清零。
- **快照/缓存绝对路径**（`TestSessionStore`/`MesReporter`）：以前裸文件名跟 CWD 走，
  快捷方式起始位置不同即写散、重启找不到=整批任务静默丢失。改 BaseDirectory + 测试缝。
- **`SkipVacuum` 定格**：以前采集每轮活读配置，运行中翻开关/切项目在跑 Aging 台保护当场加/卸；
  现启动定格 `_sessionSkipVacuum`，进行中任务不受影响。
- **真空建立超时误报"压力越限"**：`ClassifyAlarm` 分出真实原因（超时/越限/DI 各说各的），报警行
  压力/电流记触发当轮值（以前读缓存差一拍）。
- **电表 72 倍冗余读**：`ReadAllCurrents` 提取到逐台循环前读一次。
- **CSV 文化/NaN 断列**（`TestEventLogger`）：数字走不变文化（逗号小数文化下多一列断列）、
  NaN 温度记空、一次 Now 跨午夜不写错文件、写失败留痕。
- **PasswordHasher 迭代次数 DoS**：手改 `PBKDF2$2147483647$…` 登录卡死数分钟，现收 1w~200w 区间。
- **授权**：点数字段缺失/非法单独报"证损坏"（不再误报超配叫用户去升点数）；超期显示实际天数；
  MachineFingerprint Lazy 缓存（启动 8 次 WMI→1 次）。
- **UserManager**：登录大小写统一（以前存 dev 输 DEV 登不进但名又被注册不了）；`CurrentUser`/`GetAccounts`
  改吐副本（拿列表强转改密码绕过哈希落盘）；忘记密码 DPAPI 加密（以前 Base64 可逆）；加载多余管理员点名留痕。
- **RuleEngine 并发锁 + LastError 清零**：UI 线程启停/复位与采集求值并发，小锁保护 TrueSince/引用。

### 一般/优化（UI 与边界）

- SettingsForm popup 关闭回写加宿主存活守卫 + `_copyTip` 释放；MainForm `timerTime` 关窗守卫 + 网格
  OnLog 具名退订 + 版本窗去 ZoomScaleRect(Font 混搭)；WorkstationGridView 销毁释放 6 个 GDI 画笔/
  画刷 + 行全选按钮命中补右界；RecipeAutoCompleteProvider 空名脏项/定位坐标系/构造期挂接修复；
  ProcessPolicyForm 定时器复用安全；DisplayModeOptions/ReportColumns 超限即停（防超大数组吃内存）；
  面板布局旧 json 缺 RcCurrentValue 自愈；下料判定原子认领（防并发双记）+ 破空阀多台待取料保留；
  采集广播按总数组 + 订阅异常隔离；送风机启动失败 30s 节流重试；Mock 设备 Connect(null) 拒绝、电表断连清表；
  公共参数批量写失败/关窗中断口径明示+事件留痕；`_testDurations` 死数组删除。

### 验证

- `build_and_test.ps1` 全量 **1590 断言全绿**（V1.83.1 的 1562 + 本次 28 条新锁：`||`解析/严格变量/深嵌套/
  路径穿越 Delete·Switch/密码 DoS/点数字段非法/原子写/网格GDI释放/清痕等）；
  终结器审计 HIGH=0（INFO=19 均为"动态建控件走容器释放"既有白名单）；csc 构建零 error。

## V1.83.1 — 授权代码审查修复（2026-09-13，用户："仔细检查有没有bug，要绝对稳定0BUG"）

### 改动范围（V1.83 新代码全量审查，6 处）

- **标题后缀堆叠（真 bug，`MainForm.ApplyLicenseStatus`）**：以前 `Contains` 判定追加，
  试用转正/续费换证后老后缀赖着不走（`[试用版剩余29天] [已授权至…]` 越挂越长）。
  改为首次记干净标题、每次重拼（替换语义），拼串抽纯函数 `WithLicenseSuffix` 锁回归；
- **空指纹证放行（fail-closed，`LicenseManager.CheckMachine`）**：证里 `machine` 为空时
  老代码跳过总指纹比对、漂移分支拿刚落盘的本机分量自己跟自己比（全命中→放行+警告）。
  现空指纹直接阻断（签发端强制 64 位，空值只有手造一种来源）；
- **分量段注释纠错**：老注释称"篡改分量占不了便宜"不准确（读源码伪造分量与 patch exe
  同级 effort，防的是顺手拷机）。行为不变（换一块盘仍放行+警告），只把威胁模型写实；
- **授权窗 ToolTip 泄漏（`LicenseForm`）**：只读模式的 `new ToolTip()` 是局部变量、
  无容器托管，按终结器审计家规收进字段 `_tipImport` 并在 `Dispose` 释放；
- **签发工具加固（`tools/LicenseKeyGen`）**：`--machine` 加十六进制字符校验
  （以前只查 64 位长度）；JSON 转义补 `\r\n\t`（项目名含换行以前会拼出断行 JSON，
  产品端整张证解析失败）；
- **影响面映射补洞（`get_affected_modules.ps1`）**：`*Program*` 以前映射空模块，
  只改产品 `Program.cs`（启动授权闸）会算出 NONE 跳过回归，现归入 `LicenseV183`。

### 验证

- `build_and_test.ps1` 全量 **1562 断言全绿**（V1.83 起 1557 + 本次 5 条：
  空指纹阻断 1 + 标题后缀纯函数 4）；签发工具 csc 独立编译通过，
  非法指纹（非 64 位/非十六进制）签发拒绝已手工验证；
  `tools/LicenseKeyGen/*.exe` 进 `.gitignore`（本地编译产物防手滑入库）。

## V1.83 — 工艺策略窗补齐漏项 + 软件授权（机器码 + RSA2048 离线授权）（2026-09-13）

### 改动范围（用户："ProcessPolicyForm 是不是少配置项" + "软件当作通用产品拷到别家机器改配置就能用，商业打击"）

- **工艺策略窗补齐 8 个漏项**（`PolicyGraph.cs` + `ProcessPolicyForm.cs`）：
  - 报警联动节点 +`AlarmPressureThresholdKPa`/`AlarmWhenPressureHigherThanThreshold`
    （报警阈值以前只能去系统设置/公共参数窗改，驾驶舱看得到报警改不了阈值，收进本节点）；
  - 完成下电节点 +`VentValveEnabled`（本机装破空阀总闸；保存后按热回写值即时刷新
    `VentValveDoPoint` 点位行的显隐，不用切节点才看到）；
  - MES 上报节点 +`MesEnabled`（以前节点上显示"开关：开/关"却无处可改，看得到改不了）；
  - 上电老化节点 +`DisplayModeEnabled`/`DisplayModes`（画面维度归属上电阶段）；
  - 下料判定节点由"纯展示"改为有 key：+`EventIdentityMode`+`ReportColumns`，
    指引文案从"无 key 才显示"改成"有 key 也照显（页脚灰字）"；
  - 副标题同步显示新 key 的生效值（阈值/破空阀/画面开关/口径报表列数），改完当场看得见；
  - `ShortEnum` 补 `RecordTime→现值`/`StartSnapshot→定格`；新增 `DisplayModeCountOf`/
    `ReportColumnCountOf` 纯函数。
- **软件授权（自研机器码 + RSA2048 离线，新增 4 个新文件 + 签发工具）**：
  - `Services/License/MachineFingerprint.cs` — 主板/CPU/系统盘/MachineGuid 四取三
    WMI 指纹（同 `ScannerService` 同路），SHA256 总指纹 + 分量指纹，去分组/格式化；
  - `Services/License/LicenseInfo.cs` — 授权载荷（v/machine/project/expiry/maxStations/
    featuresMes/featuresRules/serial/issued）+ 规范串（签发端与产品端逐字节一致的唯一口径）；
  - `Services/License/LicenseManager.cs` — 启动闸：读证→验签→机器/项目/点数/有效期
    四道关→无证试用 30 天分支；机器漂移容忍（总指纹对不上再数分量，只换一块硬件
    放行+警告）；持证过期 7 天宽限不断线；功能超范围只警告不阻断；试用双记
    （DPAPI 文件 + 注册表取最早首跑）+ 时钟回拨对冲（生效 now=max(现在,上次运行)）；
  - `Dialogs/LicenseForm.cs` — 机器码显示/复制/导出 + 授权文件导入（导入仅管理员；
    启动闸阻断时以 canEdit 打开，导对重查，还过不去才退出）；
  - `Program.cs` — 启动闸挂在 `Application.Run` 之前（Blocked 弹授权窗；试用将尽/
    过期宽限/功能超范围每天最多弹一次，防开发/冒烟刷屏）；主窗体标题栏挂
    `[已授权至…]`/`[试用版剩余N天]` 后缀（`MainForm.ApplyLicenseStatus`），【关于】+
    "软件授权"菜单项；
  - `tools/LicenseKeyGen/` — 公司内部签发工具（csc 可直接编）：`genkeys` 生成
    密钥对与公钥贴回 `LicenseManager`；`issue --machine <64位指纹> --expiry
    --stations [--project --mes --rules --serial --out]` 签发证；`verify` 自检。
    私钥 `license_private.xml` 已 gitignore，绝不进产品仓库。
- `.gitignore` +`License.lic`/`License.trial`/`license_private.xml`（运行时数据/机密）。
- 回归 +`LicenseV183` 模块 26 条 + `ProcessPolicyV170` 补齐锁 11 条；
  `get_affected_modules.ps1` 登记 License* 映射。

### 验证
- `build_and_test.ps1` 全量 1557 断言全绿（V1.82 的 1522 + 补齐 35）；`LicenseV183`
  覆盖：规范串稳定/签名互逆（改项目/换钥匙/改文件一字全拦）、持证四道关
  （机器不对/漂移放行/项目限定/点数超配/过期宽限/过期8天拦/功能超范围警告）、
  试用双记（首跑放行/31天拦/时钟回拨不延长，纯走隔离目录+隔离注册表+运行时测试密钥）。
- 授权窗构造（只读模式导入禁用/机器码非空）不断言弹窗。

## V1.82 — 连线页缩放平移 + 首尾遮挡修复（2026-09-13，用户"滚轮缩放/中键拖画布/AutoCAD效果 + 上下滑动后两端被挡"）

### 改动范围
- `Dialogs/IoRemapVisualForm.cs` — ①**首尾遮挡根因修**：`BuildGraph`/`BuildBottom` 里
  的 `BringToFront` 把 `Fill` 画布挤到 z 序后面先布局，它一把梭占满整个客户区
  （685 高，本该 440），上下固定面板只是浮盖在上面——滚到两端内容滑进面板底下，
  列头和首尾行永远看不全。现构造末尾统一 `_graph.BringToFront()`（Fill 在最前、
  最后布局吃剩余区），画布收敛到 405 高；②本窗实现 `IMessageFilter`
  （抄 `ProcessPolicyForm` 口径：`OnShown` 注册、`OnFormClosed` 摘除），光标悬停
  在画布上时滚轮=缩放并吞掉消息（清单/下拉的滚轮不受影响）；③计数条加"缩放 n%"，
  空闲指引加缩放/拖动/复位说明。
- `Controls/IoRemapGraphControl.cs` — ①滚轮缩放 `ZoomAtCursor`（步进 ×1.2，钳制
  0.5~2.5，鼠标锚定：缩前鼠标下的内容点缩后仍在鼠标下）：缩放直接并进布局基准
  （s = DPI × zoom，行列/命中全是 s 的函数），不碰 `Graphics` 变换矩阵，
  字体按 zoom 重建（9/10/8pt × zoom，下限 6pt）；②按住中键拖动画布
  （`AutoScroll` 平移，`FlowCanvas` 同款，松手复位光标；中键不参与选择）；
  双击中键复位（100% + 回顶；Panel 双击风格对中键不可靠，改 `MouseDown` 里按
  系统 `DoubleClickTime/DoubleClickSize` 手动判定）；③放大后虚宽超可视时
  `AutoScrollMinSize` 给完整虚宽（横向条自动出来，右列滚得出来；给"超出量"是错的）；
  线宽/箭头/命中容差随缩放（下限保底，不毛边不糊团）。
- 回归 `IoRemapTests` +10 条（步进/钳制/锚定纯函数，反射私静，无句柄可测）。

### 验证
- Harness 真实窗：修前画布 685（整窗区）→ 修后 405；顶=列头+Y000 完整，
  底=Y237 + 底边距完整（此前 Y000/Y001 藏顶面板下、Y233~Y237 藏底面板下）。
- Harness 交互断言全绿：初值 100% → 上滚 3 步 172.8% → 下滚钳 50% →
  双击复位 100%（`_panning` 复位）→ 中键拖 (50,40) 精准 → 中键不选中；
  放大 172%/缩小 50% 截图目检：字框同比例、锐利，右列可达。
- `build_and_test.ps1` 全量 1522 断言全绿（V1.81.4 的 1512 + 本次 10）；终结器审计 HIGH=0。

## V1.81.4 — 连线断连：裁剪改包围盒判交（2026-09-13，用户现场"连线一滚就断"）

### 改动范围
- `Controls/IoRemapGraphControl.cs` — ①裁剪改包围盒判交（`LinkCrossesClip`）：
  旧条件"两端都不在可见区就整条跳过"，长连线两端滚出屏、中段穿屏时整段消失，
  滚屏后新露出的条带只有白底没有线——就是"平时有线、一滚就断"；
  现按贝塞尔控制点包围盒判交（曲线必在盒内，无漏网），中段穿屏照画，
  箭头仍只在目标可见时画；②连线开抗锯齿（2px 细线不 jaggy，文字/边框保持锐利）。
- 回归 `IoRemapTests` +4 条（`LinkCrossesClip`：两端可见画/中段穿屏画/全屏外不画/水平无交不画）。

### 验证
- Harness 长连线（顶 Y000→底 Y237）中段像素断言：旧条件离屏 0 蓝/真屏 0 蓝（断连实锤，
  反向验证精准 FAIL，符合 38 号坑铁律）；新条件离屏 313 蓝/真屏 111 蓝，全绿。
- 中部截图目检：两端出屏时长连线一整条穿屏而过、不断，字全在框内。
- `build_and_test.ps1` 全量 1512 断言全绿（V1.81.3 的 1508 + 本次 4）；终结器审计 HIGH=0。

## V1.81.3 — 连线页绘制重构：去变换矩阵+预计算+限工作区（2026-09-13，用户现场"还是卡/错位"）

### 改动范围
- `Controls/IoRemapGraphControl.cs` — ①去 `TranslateTransform`：`TextRenderer` 走 GDI，
  对变换矩阵的响应在不同驱动/DC 下不一致（V1.51 在 Scale 上栽过，位移不赌），
  全部手工偏移画设备坐标（`Off`），命中检测继续虚拟坐标；
  ②徽标/列头布局态预计算（`Row.Badge` + `_headSrc/_headTgt`，`Paint` 不扫表不拼串）；
  ③`HitLine` 竖带快拒（列内空白点不做 24 段采样）；④画布底色显式锁白。
- `Dialogs/IoRemapVisualForm.cs` — `OnShown` 限工作区：125%/150% 下放大后可能超出小屏工控机，
  按钮够不着、画布被压扁也像"布局坏了"；画布自带滚动，窗体缩了不丢内容。
- 回归 `IoRemapTests` +3 条（徽标随映射预计算有/无、缺省 176 行截断后全装框、60 字超长名截断、
  间隙点击走 Harness 探针验证快拒未误杀）。

### 验证
- Harness 间隙点击探针 3/3：贝塞尔中点点选命中映射、空白点击清空（快拒前后行为一致）。
- Harness 最坏 16 连线 7/7：徽标 160/160 预计算正确、全量重绘 24ms/帧、跳滚 4ms/档、
  真屏行内字起点框内+10px（无漂移）、不出右界；顶部/中部双截图目检（连线落边、徽标不重叠、中部无残线）。
- `build_and_test.ps1` 全量 1508 断言全绿（V1.81.2 的 1505 + 本次 3）；终结器审计 HIGH=0。

## V1.81.2 — 连线窗屏中 + 去双缓冲治卡顿/错位（2026-09-13，用户现场反馈）

### 改动范围
- `Dialogs/IoRemapVisualForm.cs` — `StartPosition` 改 `CenterScreen`（调用方有主窗也有小弹窗，
  `CenterParent` 会跟着小弹窗跑偏甚至出屏；用户要求不管谁打开都在屏幕正中）。
- `Controls/IoRemapGraphControl.cs` — ①关双缓冲直画屏幕 DC：`DoubleBuffered=true` 逼全部
  `TextRenderer` 走离屏慢路径（GDI 每处约 2.2ms，V1.57.3 血泪），可见区 25 行×2 处≈110ms/帧，
  滚快了"字出不来"还拖影（看着像错位）；现 `UserPaint|AllPaintingInWmPaint` +
  `OnPaintBackground` 留空 + 按裁剪区自填白底，不闪；②文字布局态预截断（`Row.MainText` +
  `Ellipsize` 二分截断，`Paint` 里不再量字，正文+徽标必进框）。
- 回归 `IoRemapTests` +5 条（窗体 `CenterScreen`、画布双缓冲关闭、`Ellipsize` 装得下/截断/零宽）。

### 验证
- harness 6/6：居中双断言、双缓冲关闭、全部节点行正文+徽标实测装框（0 坏行）、
  屏幕重绘 20 次 300ms（平均 15ms）、21 档跳滚 63ms；真屏抓图文字清晰装框。
- 附带结论（已回写全局技能 `winforms-ui-debug` 坑 43）：PrintWindow 在**滚动过、无双缓冲**的
  画布上会丢 GDI 文字（框在字无），真屏 `CopyFromScreen` 深色像素计数双面裁定产品无辜；
  此类窗体视觉证据一律走置顶真屏截图。
- `build_and_test.ps1` 全量 1505 断言全绿（V1.81.1 的 1500 + 本次 5）；终结器审计 HIGH=0。

## V1.81.1 — 连线页两修：设置表进不去 + 浏览卡/错位（2026-09-13，用户现场反馈）

### 改动范围
- `Controls/IoMappingEditorPopup.cs` — `_visualOpen` 守卫：`OpenVisual` 用 `ShowDialog(this)` 开模态页时，
  模态激活瞬间本弹窗失焦，老 `OnDeactivate→Close` 自杀会连带 owned 模态窗一起被销毁（"点了进不去"根因）；
  守卫期内失焦不关，关模态窗后复位（`try/finally`，异常也复位）。
- `Controls/IoRemapGraphControl.cs` — ①错位：布局只在 `Paint` 里按 `e.Graphics.DpiX` 现算
  （`EnsureLayout`，以前构造时无句柄猜 1.0，与 pt 字体真实 DPI 打架致字比框大），`Bounds` 与字体永同基准；
  ②卡顿：`e.ClipRectangle` 转虚拟坐标裁剪，只画可见行/线（176 行全画是"浏览卡"来源），
  另连线画序、滚动 MinSize 去抖等小修。
- `Dialogs/IoRemapVisualForm.cs` — `ShowEnableSwitch`/`SaveButtonText` 由"构造后赋值无效"改为属性
  （草稿模式开关藏不住的潜 bug 同修，占位左移加 once 守卫防重复搬偏）。
- 回归 `IoRemapTests` +2 条（反射直调 `OnDeactivate`：失焦自关旧行为保留 / 连线中豁免）。

### 验证
- harness 端到端 6/6：设置表流程真调 `OpenVisual`→模态页出现（截图）→定时关→表格弹窗存活；
  176 点全称最长 213px < 238px 框宽；单行裁剪绘制量仅全量 1/16；30 次全量离屏平均 23ms。
- `build_and_test.ps1` 全量 1500 断言全绿（V1.81 的 26 + 本次 2）；终结器审计 HIGH=0。

## V1.81 — 端口映射可视化配置：通道右键 + 连线页（2026-09-13，用户点名）

### 改动范围
- `Services/IoRemapValidator.cs`（新增）— 映射校验纯函数：新建拦截（源唯一/目标独占/自环/通道越界）
  + `WithoutSource`/`FindBySource`/`IsTargetUsed`/`Serialize`（与 `ParseAll` 互逆的唯一序列化口）。
- `Services/IoRemapCatalog.cs`（新增）— 点位池纯函数：源池=全部输出、目标池=仅预留/全部空闲两档，
  点位来自 `IoMapBuilder`（改总数自动适应，不手写地址）。
- `Controls/IoRemapGraphControl.cs`（新增）— 可复用连线控件：左源右目标自绘双列 + 贝塞尔连线，
  点选连线/点线选中/右键删除，绘制与命中同一套 DPI 缩放布局。
- `Dialogs/IoRemapVisualForm.cs`（新增）— 可视化配置窗：开关 + 目标池/源分组筛选 + 连线图 +
  映射清单（双向同步选择）+ 保存/取消；自己不落盘，调用方决定提交路径。
- `Dialogs/CommunicationTestForm.cs` — 三页可点灯（负压/载台/预留 DO）共用右键菜单：
  映射到备用通道…（预选源进连线页）/ 取消本通道映射（直接删+落盘）/ 查看映射去向 /
  打开端口映射配置…；保存走 `SettingsForm.PersistChanges`（与设置表同一条路），即时生效。
- `Controls/IoMappingEditorPopup.cs` + `Dialogs/SettingsForm.cs` — 表格编辑器加"可视化连线…"
  按钮（草稿模式复用同一连线页，确定写回表格，等"保存设置"统一落盘；开关归另一行管）。
- `.opencode/skills/agingtest-regression/` — `IoRemapTests` 新增 26 条（校验拦截 7 + 删查序列化 9 +
  点位池 10）；`get_affected_modules.ps1` 登记 4 个新文件 + 通讯窗/UI 映射行补 `IoOutputChannelRemap`。

### 为什么这么改
- 现场坏通道以前只能手写 `0x2000@0x00->0x2009@0x00` 字符串，写错位号静默失效（V1.62 血泪），
  现点两下即连线，目标独占/重复源/自环当场拦截，老配置多源同目标照常加载（只拦新建，不改现场行为）。
- 三个入口（右键/设置表/连线页）共用 `Validator` + `Catalog` + 同一张页：规则改一处三处生效，
  以后加"拖拽连线/按寄存器选池"只动控件与目录层，不动校验与落盘。
- 落盘只有一条路（`PersistChanges`，IoBackup 两 key 非结构型→内存热回写）：测试窗保存即测，
  设置表走单元格→"保存设置"，两边不打架。

### 验证
- 构建一次过（仅两条旧警告）；终结器审计 HIGH=0。
- `build_and_test.ps1 -Affected`（改到 TestRunner 自身→兜底全量）1498 断言全绿（V1.81.1 起 1500，见上）。
- harness 直构双窗 12/12：三页 160 灯全挂菜单、Y000 反查 0x2000/ch0、源池 160/目标池 16/
  预选源命中、合法连线 2→3；`PrintWindow` 双截图目检（徽标/连线/清单/按钮齐全，连线压字已改到节点下层）。
- `README.md` 对话框表 + `docs/通讯接入.md` 备用映射 + 回归 skill 覆盖表同步（1472→1498）。

## V1.80 — 通讯测试预留点位页 + 顶栏改"通讯模块状态"（2026-09-13，用户点名两件）

### 改动范围
- `Dialogs/CommunicationTestForm.Designer.cs` — 新增第三页 `pageSpare`（预留点位），
  内装 DI 区标题 + `panelSpareDi` + DO 区标题 + `panelSpareDo`，`tabControl.AddPage` 挂接。
- `Dialogs/CommunicationTestForm.cs` — 新增 `SpareGrid`（预留 DI 只读灯 + 预留 DO 可点灯）与
  `ISweepableGrid` 遍历接口（`ChannelGrid` 同步实现，原窗体 `WriteSweepRegisters` 下沉为
  `ChannelGrid.ApplySweepRegisters`，行为逐行平移）；`AllOff`/`读取状态`/切页自刷新/`StartSweep`
  第三页分支同步；两处文件头 ASCII 图更新为三页。
- `Views/MainForm.Designer.cs` + `MainForm.cs` + `Services/DeviceManager.cs` +
  `Services/ModbusTcpIoController.cs` — `lblCommStatusLabel` 文案"通讯连接状态:"→"通讯模块状态:"
  （同 6 字 + 冒号，列宽不动），注释/ASCII 图同步更名。

### 为什么这么改
- 预留点位（默认 DI 73~80/X110~X117 8 路 + DO 145~160/Y220~Y237 16 路）以前只能看映射表，
  现场接线验证要进页点灯：DI 只读监视（FC0x04 `GetAllInputs`，与采集同源），DO 手动点动。
- 点位表不手写：`SpareGrid` 构造按 `IoMapBuilder.Build(_config)` 取 `Function=Unknown` 的点，
  改 `TotalInputs/TotalOutputs` 自动适应；无预留时显示空态，窗体照常开。
- 0x2009 双重身份（备用映射目标兼预留 DO，问题确认清单#106 备案）：映射启用时
  `ComputePreserveMask` 自动保位，两边写同一寄存器互不覆盖；关闭时整寄存器直写。
- 状态定时器坚持不发报文：DI 只在"读取状态"/切进预留页刷新；遍历只走 DO（DI 驱动不了），
  无预留时 `StartSweep` 直接提示（防 `SweepChannelCount=0` 除零）。
- 顶栏更名用户点名；旧文案"连接状态"易误读为整机通讯，实为通讯模块（IO 耦合器）状态。

### 验证
- 构建一次过（仅两条旧警告）；Designer 声明/实例化配对扫描干净。
- harness 直构 `CommunicationTestForm`（Mock）探针 31/31：三页挂接（`TabPages` 收齐 +
  选中预留页 `Visible=true`，以负压页同条件取基线）、DI=8 灯 X110~X117 只读、DO=16 灯
  Y220~Y237 可点、遍历负载 `[0x2009, 0x0001]`、保位/RMW 纯函数、预留页截图目检通过；
  `MainForm.lblCommStatusLabel` 文案运行时确认；探针产物已清。
- `build_and_test.ps1 -Affected`（改到 TestRunner 自身→兜底全量）1472 断言全绿（新增 10 条）。
- `README.md` 对话框表 + `docs/通讯接入.md` 验证顺序 + 回归 skill 覆盖表同步（1462→1472）。

## V1.79 — 顶栏项目拆分+前缀常规体（2026-09-13，用户点名）

### 改动范围
- `Views/MainForm.Designer.cs` — 顶栏第 1 列改放 `pnlProject`（背景与顶栏一致），
  内装 `lblProjectPrefix`（固定"当前项目："，常规体）+ `lblProject`（只装项目名，加粗）。
  前缀 `AutoSize=false + Dock=Left`（撑满高度居中），项目名 `Dock=Fill + AutoEllipsis`。
- `Views/MainForm.cs` — `UpdateProjectDisplay` 只写项目名（前缀是固定控件不再拼接）；
  构造加 `lblProjectPrefix.Width = PreferredWidth` 定宽（跟字号/DPI，不写死像素）；
  `ApplyHeaderBoldFonts` 去掉 `lblPermissionPrefix`/`lblCommStatusLabel`——
  "前缀常规、值加粗"，主次分明；头部 ASCII 图顶栏行同步。

### 为什么这么改
- 用户点名：权限前缀、通讯标签取消加粗；项目拆两段后"当前项目："也不加粗。
- 不用 FlowLayoutPanel 装项目：项目名要 `AutoEllipsis`，流式布局给不出约束宽度；
  普通 Panel + Left/Fill 才能既定宽前缀又省略号（见 Designer 注释）。
- 探针实锤坑：`AutoSize + Dock=Left` 高度只取首选（24px），与 Fill 的值（34px）
  上下错位约 10px——必须关 AutoSize 让 Dock 撑满，截图目检确认对齐。

### 调研结论（lblCommStatus 归属：是 IO 耦合器）
- 顶栏"通讯连接状态"（`lblCommStatusLabel` + `lblCommStatus`）语义 = **IO 耦合器**
  （阀/载台电源控制，`IIoController`，真实实现 `ModbusTcpIoController`）是否连接，
  数据源 `DeviceManager.IsIoConnected` + `OnConnectionStatusChanged` 边沿事件。
- 气压表串口、扫码枪、送风机都不在内（V1.16.1 起 decoupling，见 `MainForm` 1168 行注释）。

### 验证
- 构建一次过；harness 直构 MainForm 探针 19/19：前缀文本/常规体、项目名加粗、
  前缀值同字号、紧贴无重叠等高、百字长名省略号收尾且宽度不变；顶栏截图目检通过；
  探针产物已清（`out179/` + 临时 cs 全删）。
- `build_and_test.ps1 -Affected` 子集 308 断言全绿（含 Designer/主题模块）。

## V1.78 — 主窗顶栏/状态区加粗（2026-09-13，用户点名）

### 改动范围
- `Views/MainForm.cs` — 新增 `ApplyHeaderBoldFonts`（构造里 `InitializeComponent` 后调用一次）：
  顶栏 `lblProject`/权限两段/通讯两段、运行状态组（标题 + `lblRunStatus`）、
  监视组（标题 + 当前温度/设置温度/送风机状态三对名/值）共 14 个控件按原字号或上 Bold。
- 加粗放代码不放 Designer：Sunny 控件吃样式字体，Designer 写死字号会与继承字号分叉
  （V1.72.8/1.72.9 血泪）；`SetBold` 按控件当前实际字号只加 Bold，字族/字号不动，
  名/值两边同源，ThemeManager 不碰 Font，深浅切换不影响粗细。

### 为什么这么改
- 用户点名顶栏与右侧状态区更醒目；字号布局不动，只加粗，不挤压顶栏列宽与分组排版。

### 验证
- 构建一次过；冒烟存活 18s；`build_and_test.ps1 -Affected` 子集 308 断言全绿；
- harness 直构 MainForm 探针：14 控件 `Font.Bold` 全 true、字号保持 12pt（无大小眼），
  探针产物已清（bin/临时目录不留 `UiProbeBold.*`）。

## V1.77 — 面板电流直显（2026-09-13，用户点名：悬停改直绘）

### 改动范围
- `UsePowerMeter` 开时每块面板压力框下方加"电流："行（值如 0.42 A，无数据画 `--`）；
  关时与原来逐像素一致（悬停提示同步回退到原来无提示，电流只活在专属行里）。
- 布局走锚定全套（新增 `TopToBottomAlignTo/TopToBottomGap` 自上而下锚定）：
  压力/真空关/SN 改吊顶链（Y=67/67/93 不变），电流行 `RcCurrentValue`(65,90,85,21)
  吊压力框下方，SN 吊电流行下方（关电流按 0 行高回 93）；开时面板 205→226、
  行 225→246，下游整体下移 21 间距不变。行高/画布/命中一律走
  `GetEffectiveInnerHeight()/GetEffectiveRowHeight()`。
- 开关 `WorkstationGridView.ShowCurrentRow`（MainForm 按 UsePowerMeter 装配一次，
  改后重启生效）；`PanelLayoutConfig.ShowCurrent` 是 JsonIgnore 内存开关，不进文件。
- 用例 +16（开态几何 11：有效高226/行高246/电流行坐标/SN114配方139按钮166/
  压力67不动/标签93/往返零漂移 + 高度联动新语义 + 交接缝吸收 + 开关冒烟 4）；
  bin/Debug/PanelLayout.json 同步新锚定（gitignore 本地文件，dev 运行读它）。

### 为什么这么改
- 悬停要操作员逐台去"摸"，72 台巡检不现实；直绘一眼全收，且只在开电表时占行，
  不开零打扰。压力框与 SN 框之间只有 5px，插不进 21px 行——只能面板按需增高 +
  锚链重排（上链锁定顶部，下链跟底，差值由 SN→配方交接缝吸收）。

### 验证
- 构建一次过；终结器审计 HIGH=0；全量回归 ALL GREEN（1462 断言；
  红过 1 次：SN 排在压力框后导致改面板宽时压力框 X 读旧值——缺省尺寸全绿是假安全，
  已沉淀 skill #39；另有 P5 在全量负载下抖动一次，隔离单跑 green，属 2 秒轮询超时非回归）；
  harness 真实截图目检：开（电流行+`--`占位+行选按钮拉长对齐）/关（与原来一致）双版确认。

## V1.76 — SN/配方/结果进 CSV + 身份口径开关（2026-09-13，用户点名方案B全套）

### 改动范围
- CSV 11 列（逻辑列序，不兼容旧 8 列——项目未上线，改干净）：
  时间,批号,SN,配方,设备编号,事件,结果,详情,压力(kPa),温度(°C),电流(A)。
  `TestEventLogger.Write` 追加 `sn/recipe/result` 可选参（老调用零改动编译过）。
- 身份口径开关 `EventIdentityMode`（跟项目，枚举六处同步：PolicyEnums +
  DeviceConfig + PolicyKeys + EnumOptions + App.config + MainForm + SettingsForm）：
  RecordTime=记录现值（现状，事件瞬间绑定值）/ StartSnapshot=启动定格
  （该轮启动值，中途重绑不污染；无快照回退现值）。设置表工艺策略分类下拉中文。
- 启动快照 `_sessionSn/_sessionRecipe`：启动采（含断电恢复覆盖参数），
  停止/复位/急停/完成/报警五清理点同步清（与时长/延时/阈值同家族）。
  口径决策抽纯函数 `DeviceManager.ResolveEventIdentity`（家规：判定类先纯函数），
  锁顺序与 SaveSessionSnapshot 一致（先 _stateLock 后 _stationInfoLock）。
- 20 处调用点逐点传值（身份一律 helper，0 号整机行记空；结果只有完成/
  下料判定/报警三类事件有值，其余记空——中止/复位明确不计，启动填旧结果会误导）；
  启动/下料判定详情里人肉拼的 `SN:xxx 配方:xxx` 字串摘除（专属列已承载，
  详情只留判定要素；显示模式保留，无专属列）；MES 报警/完成/下料判定三处改走
  同一 helper（CSV/MES 同口径，默认现值模式下与原来逐字一致）；MES Mock 行
  从 payload 透传 sn/recipe/result。
- 历史窗：`LogEntry` +3 字段，解析按新列序（脏行<11 列直接跳过，无老文件包袱），
  导出映射 +3；`ReportColumns` 词汇 11 个 + 预设 11 列（列弹窗动态生成，免改）。
- 用例 +31（口径纯函数 6/开关解析同步 4/CSV 结构化列/整机空/互逆 11 列/
  报表格映射/预设 11 列/弹窗 11 行 + 新模块 DeviceManagerIdentity 14 条 E2E：
  现值启动→完成 11 列/启动行结果空+详情无 SN 字串/完成行 PASS/
  定格重绑报警归属启动 SN/现值归属重绑后；修 `CountAlarmLines` 列序硬编码
  cols[2,3]→[4,5]）。

### 为什么这么改
- 只加预设不加数据=空头支票（三列整列全空，客户以为功能坏了），且 20 点工作
  一点省不掉；要么不动，要么全套一次落地（用户拍方案B）。
- 定格/现值分叉真实存在（重绑只复位完成态台，测试中台不断测），所以口径必须
  可配置；默认现值=与 MES 旧口径一致，老行为零变化。

### 验证
- 构建一次过（仅 CS0067/CS0414 无害警告）；终结器审计 HIGH=0；
  全量回归 ALL GREEN（1446 断言，41 模块；红过 1 次：`CountAlarmLines` 按旧列序数
  报警行（已沉淀 skill：CSV 加列必 rg 全仓扫 `cols[` 硬编码索引），已沉淀 skill）。

## V1.75 — 报表列可视化表格 + 显示模式真下拉（2026-09-13，用户点名两件）

### 改动范围
- 报表列弹窗 `Controls/ReportColumnsEditorPopup.cs`（与 IP/IO/规则弹窗同套路）：
  一行一列（显示名文本 + 字段下拉 8 选 1）+ 添加/删除/上移/下移 + 确定逐行校验；
  空配置打开即显示预设 8 行（客户在预设上改）；设置表 `ReportColumns` 行点出弹窗，
  保存走同一条路（`ShowReportColumnsPopup` + FormClosed 回写释放，R2 已登记）。
  附带修：下拉格默认可手输，加 Confirm 字段归一校验（未命中拦）。
- 显示模式三窗改真下拉（`UIComboBox` + `DropDownList`，判定窗先例口径）：
  选项构造时代码填（R8a），老配方遗留值追加末尾（`WithLegacy`，看得见存时拦）；
  保存校验为第二道门；Designer 只换类型（无 R8 报警）。
- 用例 +9（弹窗预设回写/自定义保序/生产路径弹出释放、三窗下拉单选+预设项）。
- 显示模式字典列表弹窗（V1.75 同版追加：下拉配"字典本身"会循环定义，
  正确形态是列表编辑一行一个选项，与 IP 列表弹窗同模式；空配置显示预设行）。
- 历史窗加宽 784→880 + "报表列"按钮加宽（V1.75 同版追加：详情列看得全；
  列弹窗落到按钮正下方；按钮仅管理员可见，操作员隐藏）。
- 历史窗"报表列"按钮（V1.75 同版追加）：导出旁加按钮，仅管理员可见（操作员隐藏，
  与系统设置同口径）；点出列配置表格弹窗（模态，using 包住），确定后经校验写
  当前项目 Policy.json——设置表那行是同一份配置，两个入口同一条保存路。
- 显示模式维度开关 `DisplayModeEnabled`（V1.75 同版追加，用户点名默认隐藏）：
  跟项目走，默认关=三窗隐藏该行+布局收缩（配方 355→317/工位 370→330/批量 360→323），
  配方存空串；开=下拉+字典生效。隐藏态回填守卫保证堵不死保存。
- 历史窗加宽 784→880 + 按钮改名"报表列设置"加宽（详情列看得全，弹窗落按钮正下方）。

### 为什么这么改
- `时间=time;批号=lot` 文本是工程师思维，客户要表格点选；显示模式手打易错，
  下拉单选一次解决。两处都是"约束前移"：错配进不来，不用事后改数据。

### 验证
- 构建一次过；终结器审计 HIGH=0（新弹窗 R4 INFO 与三弹窗同类）；
  全量回归 ALL GREEN（1418 断言；红过 6 次：`DataGridViewComboBoxColumn` 无
  `DropDownStyle`（删行 + Confirm 加字段校验）、历史窗 components 同病 null、
  新类 harness 引用旧产物（先 MSBuild 再跑）、`Font/Color` 与 OpenXml 同名歧义
  （去 using 全名写法）、用例尾括号失衡（diff 逐 hunk 数括号）、未 Show 读 Visible
  恒 false（Fill 守卫改认 bool 字段），已沉淀 skill）。

## V1.74 — 电流骨架 + 报表列可配 + 显示字典 + 定格提示（2026-09-13，问题清单待办落地）

### 改动范围
- P1 电流通用骨架（Q2，本项目关闭零行为）：`IPowerMeter` 接口 + `MockPowerMeter`
  （72 路 0.05~0.60A 漂移）/ `PowerMeterClient` 真实桩（连不上、读全 NaN，不断追溯）；
  开关 `UsePowerMeter`（跟机器，结构型重启生效）+ `BarometerData.LoadCurrentA`
  （NaN=无数据）+ 采集 3.6 回填 + 报警/完成/上电/真空建立/失压 5 处日志带电流 +
  面板压力框悬停显示电流 + CSV 追加电流列（老文件缺列按空兼容）+ 规则变量 `current`
  （13 个，无表恒 false，只追溯不判定）。每工位一路建模。
- P2 报表列可配（Q8）：`ReportColumns`（跟项目，留空=缺省预设 8 列）+
  历史窗导出按钮生成 xlsx（复用 ID 绑定窗 OpenXml 套路，零新依赖）。
  SN/配方/结果三列尚未进 CSV（调用点 20 处，逐点确认口径后加）。
- P3 定格护栏（Q18 接受定格）：批量/工位窗在测下发提示"仅对新启动生效"，
  配方管理窗更新提示同语义（定格本身不动）。
- P4 显示模式字典（Q20 记录层）：`DisplayModes`（跟项目，缺省 8 项）+
  三窗显示模式输入框改真下拉（`UIComboBox` + `DropDownList` 字典单选，手打进不来；
  选项构造时代码填，老配方遗留值追加末尾保证看得见、存时拦整改）+
  保存校验（第二道门）+ tooltip 展示选项。PG 控制不碰（无协议）。
- P5 P2 改造池解释落问题清单（错峰/灯柱 0x2009 冲突预警/烟感 di0 曲线救国），本次不施工。

### 为什么这么改
- 终端工艺约不过来：分歧点收敛为可视化配置后，客户按项目自助改；
  电流/报表/画面是通用性投资，一次做对、后续项目复用。

### 验证
- 构建一次过（1 条新增无害警告：Mock 事件桩 CS0067，与既有 MesReporter 警告同类）；
  终结器审计 HIGH=0（Designer 换控件无 R8 报警）；全量回归 ALL GREEN
  （1379 断言：新模块 PowerReportV174 50 条 + 三窗下拉 6 条 +
  CSV/布尔锁/同步锁/互逆既有用例同步更新；红过 1 次：配方管理窗 components null，
  按批量窗先例补建容器，已沉淀 skill #31）。

## V1.73.2 — 问题清单精简为待办版（2026-09-13，纯文档）

### 改动范围
- `docs/问题确认清单.md` 精简 304→约100行：删已可配 13 点正文与落子长段（入口统一为系统设置+工艺策略窗两句话），
  删不用配点（温控/批号制度/拍照/回空闲逻辑）；一节只剩 Q2电流/Q8报表/Q18定格/Q20画面/P2改造池，
  原Q号保留追溯；签字稿同步精简为 5 项待办 + 参数回填 + 改造清单；真机验证加取料试拿与拍照两条。

### 为什么这么改
- 用户 review 前清场：已定的不再占用注意力，剩下全是"要客户拍板或给东西"的项，下一步只看一节+签字稿。

### 验证
- 纯文档改动，无产品代码；编码 UTF-8 自查通过。

## V1.73.1 — 问题清单可配备注落文档（2026-09-13，纯文档）

### 改动范围
- `docs/问题确认清单.md`：一节 Q1~Q18 + 四节 19~22 逐条补【已可配/半可配/不可配】备注
 （key 名 + 设置表/工艺策略窗节点入口 + 跟项目/跟机器）；Q3 按用户口径收敛为"温控归设备商，上位机只启停+监视"。
- 新增§五覆盖结论与待办：5.1 已覆盖 13 点对照表 + 5.2 待办表（二期硬件/定制/管理制度/阈值分家易错点）。
  签字时只签三样：工艺参数回填 + 改造清单选行 + 阈值分家已知晓。

### 为什么这么改
- 终端工艺约不过来，现场按项目自助配：已可配的要让客户一眼查到入口，不用再问；配不出来的提前划界，
  免得到现场才发现要改代码/加硬件。

### 验证
- 纯文档改动，无产品代码；编码 UTF-8 自查通过，`git diff` 仅两文件（清单 + 本条）。

## V1.73 — 工艺策略窗改名 + 全覆盖 + 破空阀开关（2026-09-13，用户一次提五个）

### 改动范围
- 改名（项目未上线，老名无兼容包袱，干净改掉）：`FlowCockpitForm`→`ProcessPolicyForm`、
  `FlowGraph`→`PolicyGraph`、`FlowLayout.json`→`PolicyLayout.json`，菜单/标题"流程驾驶舱"→"工艺策略"。
  操作员看到"驾驶舱"不知道干什么的；这里改的正是工艺策略/规则流程/MES上报同一批 key，
  名字与设置分类同词，改工艺就来这里。csproj/用例/技能映射表同步改名。
- 窗体加高 700→980（右栏编辑器 480→740，按钮整体下移）：8 节点内容 885px 默认整窗可见，
  MinimumSize 只锁 950×700，小屏走双滚动条。
- 全覆盖补齐（之前工艺策略9项+规则3项全有，漏两处）：报警节点加 `UseDiAlarmContact`（DI触点并入）；
  新增第 8 个纯配置节点「MES上报」（触发器/字段映射/静态字段，无连线——上报正交于流程，
  画连线误导；连接类开关/地址跟机器，仍在系统设置 MES 对接分类里改）。
- 破空阀开关 `VentValveEnabled`（机器 bool，默认 false，本项目无阀）：
  `DeviceConfig` + `App.config` + `MainForm` 读取 + `SettingsForm`（`_boolKeys`/`ValidateValue`/
  说明/工艺策略分类）五处同步；无阀时工位设置窗手动破空按钮隐藏、工艺策略窗藏点位行、
  泄压组合保存即拦（`ValidatePolicyCombination` 加开关分支）、执行侧纵深防御（老文件残留泄压也不写 DO）。
  本机替代方案就是现状：完成只下电关阀，靠管路自然回压+人工取料（问题清单 Q16 取料方式未定，
  先试徒手拿不拿得下；下个有阀项目打开开关+配点位即可）。
- 两录入窗全项 tooltip（`BatchRecipeForm` 6 项 + `StationSettingsForm` 8 设置项 + 破空/下电按钮，
  标签输入框两边都挂，超 40 字走 `SettingsForm.WrapTooltip`）；显示模式=本次烧屏跑的显示画面
  （红绿蓝纯色/灰阶），只追溯不判定，进启动与报警日志。
- 项目切换窗删底部灰字 `_lblNote` 转 tooltip：`_btnSwitch` 悬停文案随可用态变
  （可用="切换即时生效，无需重启"；在测禁用="有工位在测时禁用…"），1s 定时器轮询在测台数；
  账号全局共享说明挂到当前项目标签上。`WrapTooltip` 定为全仓唯一换行入口（见 AGENTS）。

### 为什么这么改
- 五个全是"现场第一眼"问题：窗矮要滚、名不达意、配不全、没阀却留着破空按钮让人误会、
  备注灰字丑。一次改到位，免得现场逐个问。

### 验证
- 构建一次过；终结器审计 HIGH=0；全量回归 ALL GREEN（新增：MES节点变文案/右列最下行距、
  DI开关真属性（通用锁已覆盖）、无阀拦泄压 3 条、布尔键 15 项、破空按钮显隐 2 条、
  两窗 tooltip 3 条、切换窗可用/禁用 4 条）。

## V1.72.18 — 驾驶舱缺省布局换宽松两列（2026-09-13，用户要截图式）

### 改动范围
- `FlowGraph` 7 节点缺省坐标从挤列（宽 190/列距 100/行高 92~124）
  换成截图式宽松两列：左列主链（启动→抽真空→老化→完成，X=60 宽 220），
  右列分支（恢复/报警/下料，X=430 宽 240），列距 150、行距 45+、
  节点高 110~150（三行文本不顶框）；power 与 alarm、done 与 unload
  中心对齐，横向边保持水平，报警底到下料顶留 55px 走竖向虚线。
- `LayoutStore` 版本 1→2：V1 存的全是按旧缺省摆的坐标，沿用会继续挤，
  读到旧版直接回新缺省（拖一次即存 V2，下次接着用）。

### 为什么这么改
- 之前列距 100 + 节点高 92，字多一点就顶框、线和标签糊在一起；
  按用户截图把列拉开、节点加高，默认打开即截图效果，不用手动拖。

### 验证
- 构建一次过；终结器审计 HIGH=0；`FlowCockpitV170` 新增 10 条全绿
  （左右列同 X/列距≥130/行距≥40/7 节点不重叠/两组中心对齐/最小 210×100
  + 旧版文件回缺省），全量 1300 断言 ALL GREEN。

## V1.72.17 — 布局窗预览控件搬出 Designer（2026-09-13，预览幽灵脏跟进）

### 改动范围
- V1.72.16 收敛了量程（`Value` 四行 + 菜单栏去 `Maximum`，两次存盘幂等），
  但重新打开还是 `*`、且存盘零新 diff——纯内存幽灵脏。布局窗 Designer 里
  最后一块"非标准件"是 `_preview`（内部自绘控件，还用 `new` 藏了基类 `Layout`
  事件）：`new` 实例化 + `Layout = null` + `LayoutChanged` 挂接，设计器绑定时
  一边是事件、一边是属性，每次标脏、每次写回同样的东西。删 `Layout = null`
  行也去不掉（VS 接受删除，但 `*` 照旧）。
- 釜底抽薪：`_preview` 创建/Layout 赋值/事件挂接整个搬进构造
  （`HomeLayoutEditorForm.cs`，`readonly` 字段），Designer 里只留空 `Panel`
  占位（`_pnlPreviewHost`，`Dock=Fill` 白底，设计时外观与原来 `Layout=null`
  的空白画布一致）。运行时行为一致（创建→赋值→挂事件→塞占位，与原来顺序同）。
- 教训：以后新增"内部自绘控件"一律走这个姿势——Designer 只放标准控件占位，
  本体代码创建（`_preview` 字段注释已锁）。

### 验证
- 构建一次过；`DesignerStabilityV172_16` + `HomeLayoutConfig` 28 条全绿。
- 设计器 `*` 是否消失需用户在 VS 里亲验（手头无设计器）：若还有，下一步把
  数值区 TableLayoutPanel 改绝对定位（与从不脏的判定窗同写法）。

## V1.72.16 — 快照释放 + 设计器可序列化 + 布局量程（2026-09-13，用户一次报四个）

### 改动范围
- 流程驾驶舱拖业务框终结器跨线程炸（`UIScrollBar←UITextBox←Finalize`，Name 全空）：
  V1.72.12 的 `foreach` 直接枚举 `Controls` 逐个 `Dispose` 是错的——`Dispose`
  会把自己从父集合摘除，枚举器下标错位跳过一个，被跳过的 `Clear` 后变孤儿，
  GC 时终结器线程炸（炸在拖的时候，漏在早先切节点的时候）。新增
  `Services/ControlDisposeHelper.cs`（先 `CopyTo` 快照成数组再逐个释放，最后
  `Clear`），驾驶舱 `DisposeEditorControls` 与主窗 H5（`CreateWorkstationPanels`）
  改走它；回归用"旧写法复现抛异常/漏释放"红证据锁死。
- 批量窗/主页布局窗双击预览即脏：手写 Designer 与 VS 序列化口径不一致
  （`AutoScale.Font`+`ZoomScaleRect` 混搭、AI 估的坐标与真实布局差几像素），
  以用户 VS 重写版为 canonical 基线接受（全限定名/坐标/字体以 VS 为准），不再手改回去；
  主页布局窗的 `.resx`（VS 预览建的空模板）与 csproj 条目一并入库，删了反而重建更脏。
- 主页布局窗拖预览边缘 `ArgumentOutOfRangeException`（"340 对 Value 无效"，
  可视调尺寸全坏）：VS 重写时删掉了元组表达式写的 `Minimum`/`Maximum`
  （`HomeLayoutConfig.TopBarRange.Min` 序列化器认不出），输入框变回 0~100。
  四个 nud 量程改字面值（顶部 15~80/菜单 25~100/右侧 180~600/状态栏 15~60，
  与 `HomeLayoutConfig.Range` 同步，改常量必同步改 Designer）；`Preview_LayoutChanged`/
  `BtnRestore_Click`/构造初值三处赋值前一律 `ClampNud`（旧文件越界值也钳住不炸）。
- 判定窗预览还是坏（上次漏两处）：Designer 里 `Items.AddRange(Dispositions)`
  引用了另一个 partial 的静态字段（CodeDom 在实例上找不到静态成员，加载失败），
  选项改由构造在 `InitializeComponent` 后代码填；`AutoScaleMode.Font`+
  `ZoomScaleRect` 混搭改 `None` 并删 `AutoScaleDimensions`（全仓带 Zoom 且预览正常
  的窗一律此口径，运行时零影响，终值本来就是 `None`）。
- 审计脚本加 R8（Designer 可序列化锁，HIGH 拦提交）：R8a 禁 Designer 里
  `AddRange(裸标识符)`（只许 `new` 数组）、R8b 禁 `= xxx.Range.Min/Max` 成员表达式
  （量程写字面值）、R8c 禁 `ZoomScaleRect`+`AutoScaleMode.Font` 混搭（注释行不扫）；
  R1 收紧为只认 `ControlDisposeHelper`（`$SafeClearFiles` 白名单删除，靠行为检查）。
  反向验证：旧 `foreach` 写法与旧 `Font`+`Zoom` 都会报警。

### 为什么这么改
- 四个问题全是"释放/加载路径看着对、但差一层"：枚举中集合被改、序列化器认不出
  的表达式、setter 偷偷改掉的值（Zoom 掰回 `None`）。修法都是"顺着框架的脾气来"：
  快照后释放、只写设计器认得的字面值、不跟 Zoom 抢模式。
- Designer 文件新军规（已进 AGENTS）：`InitializeComponent` 方法体内禁写注释
  （VS 重写整段再生全删）、量程写字面值、静态引用移出 Designer、Sunny 窗一律
  `None` 无 `Dimensions`、`.resx` 别手删。

### 验证
- 构建一次过；审计 HIGH=0 INFO=14；全量回归 1290 断言全绿（新增
  `DesignerStabilityV172_16` 模块 17 条：helper 全释放/null 安全/旧写法红证据/
  驾驶舱真方法反射释放/四量程字面值/340 拖动同步/越界钳制/构造期越界/三窗 None 锁）；
  增量映射已登记（`ControlDisposeHelper` 新文件 + 四窗新模块）。
- 预览即脏/判定窗预览需用户在 VS 里亲验（手头无 VS 设计器）：若仍脏，把 VS 改的文件
  diff 贴回来，即是新的 canonical 增量。

## V1.72.15 — 全仓关窗竞态排查 + 审计 R5/R6/R7（2026-09-13，用户点名"全局检查+经验固化"）

### 改动范围
- 关窗竞态（V1.72.14 的第三类）在全仓地毯式排查，修了 7 处漏网（释放路径都对，
  炸的都是"关闭前后脚的后台回调/排队委托/在途硬件写"）：
  - `CommonParameterForm`：后台批量写阈值的 `BeginInvoke` 只查 `IsHandleCreated` 且无 try，
    加 `_closed` + 三查 + try，完成入口 `OnBatchWriteCompleted` 同样自拦（排队回调关后丢弃）。
  - `IdBindingForm`：扫码事件经 `_syncContext.Post` 排队，退订拦不住已排队回调，
    handler（`Scanner_OnBarcodeScanned`/`HandleScannedBarcode`）入口加 `_closed` 自拦，
    `OnFormClosed` 先置位再调基类再退订（退订包 try）。
  - `RecipeAutoCompleteProvider`：`TextBox_Leave`/`ListBox_Leave` 建的 200ms/100ms
    一次性延迟 Timer 关后到点即碰已释放列表，集中 `_pendingHideTimers` 登记、
    `Dispose` 统一排空；`PreFilterMessage`/`ShowDropdown`/各事件入口全加释放守卫。
  - `SettingsForm`：字段 `_pressTimer`（不在 components 容器）从不释放，加 `OnFormClosed`
    停表卸事件释放；两处复制气泡 `BeginInvoke` 加关窗双查；`PressTimer_Tick` 入口拦。
  - `MainForm`：加 `_mainClosing`（`FormClosing` 首行置位），`RunOnUi` 加标记+句柄查，
    采集/快跟/风机/诊断/连接/扫码 7 个事件入口与 `Update*`/`WriteLog`/`RefreshScannerStatus`
    全加标记（`WriteLog` 改 UI 丢弃文件照写）；`ShowConnecting` 退出中不再建窗，
    `HideConnecting` 的 `Dispose` 包 try。
  - `CommunicationTestForm`/`FanTestForm`：关后停硬件写（`TryConnectSilent`/
    `SweepStepWorker`/`WriteRegister`/`WriteSweepRegisters`/`ConnectInternal`/
    `RunCommand` 查 `_closed`，在途遍历拍整拍丢弃）；`StopSweep`/`StartSweep`/
    风扇重连 `RefreshTimer.Start()` 执行期再查（定时器已释放则 `Start` 即炸）。
  - `FlowCockpitForm` 秒刷 Tick 加释放守卫（与 `RefreshCounts` 自拦双保险）。
- 审计脚本 `audit_finalizer_risk.ps1` 加三条关窗竞态规则（HIGH 拦提交）：
  R5 禁 UI 文件同步 `Control.Invoke(`（后台一律 `BeginInvoke`+守卫；`?.Invoke`
  事件触发与反射 `MethodInfo.Invoke` 不在列）、R6 锁 Timer 字段同文件 `Dispose()`
  （`(components)` 随容器跳过，`?.Dispose` 算数）、R7 锁 `_deviceManager`/`_scanner`
  的 `On*` 事件 `+=` 必须同文件 `-=`（短命局部弹窗源不在列）。
  反向验证：旧 `SettingsForm._pressTimer` 无释放会被 R6 报警。

### 为什么这么改
- V1.72.14 只堵了测试窗两扇门，用户要的是"全局还有没有"。结论：模态窗大多安全
  （using + 同步流程），风险集中在四种模式——后台 `Task` 投递、有延迟的 UI `Timer`、
  经 `Post` 排队的事件、活得比窗久的服务事件源。本次把四种在全仓扫了一遍，
  共同教训是"退订/停表拦不住已排队的回调"，所以每处都是"停/退 + 入口自拦"双保险。
- 经验不进脚本等于没修：R5/R6/R7 把"关窗竞态三件套"变成机器检查，下次新增
  后台线程/定时器/服务订阅不写守卫，审计直接红。

### 验证
- `build_and_test.ps1`（产品+用例+脚本改动兜底全量）：构建 + 冒烟 + **1273 全绿**
  （1259 + 14：公共参数/ID绑定/设置/主窗标记 4、关后静默丢弃 5、停硬件写 2、补全提供者 4，
  全在 `UiFinalizerV172_14` 模块；零 MessageBox 阻塞，只构造不 Show）。
- `audit_finalizer_risk.ps1`：HIGH=0（R5/R6/R7 全过；INFO 14）。
- `get_affected_modules.ps1`：新覆盖文件全部登记（公共参数/ID绑定/设置/驾驶舱/
  补全提供者→`UiFinalizerV172_14`），`-Affected` 增量可达。

## V1.72.14 — 测试窗关窗竞态跨线程 + 判定窗预览 + 关于SunnyUI（2026-09-12，用户点名三件）

### 改动范围
- 终结器同堆栈又炸（关通讯窗开风扇窗时弹"非 UI 线程"错）：
  `CommunicationTestForm` / `FanTestForm` 加 `_closed` 关窗标记 + 句柄双查，
  `RunOnUi`/`AppendLog`/`SetConnected`/`UpdateStatus` 关后全丢弃不碰句柄；
  日志由同步 `Invoke` 改异步 `BeginInvoke`（关窗瞬间后台拍 Invoke 进已销毁句柄即炸）；
  `RemapNoticeForm` 自带 `FormClosed→Dispose`（用户先×提示窗也不进终结器）；
  主窗两处 `FormClosed→Dispose` 包 try。——审计 R2 白名单只保"主窗在时不进终结"，
  关窗竞态的排队回调是漏网，现场"关 A 开 B 必炸"实则是关 A 的尾巴被开 B 的 GC 赶出来。
- `UnloadJudgeForm` 设计器预览修复：补无参构造（VS 实例化必需，原仅带参构造故预览报
  "没有无参数构造函数"）；静态文本 `var` 局部改具名字段 `_lblCode`/`_lblDisp`
  （设计器序列化认字段）；全控件补 Name/字体/样式（UIForm 蓝标题/EscClose/ZoomScaleRect，
  与 ProjectSwitchForm 同口径）；`BtnExecute_Click` 加 null-manager 守卫（预览点执行不 NRE）。
- 关于弹窗 SunnyUI 化：`MainForm.BuildVersionInfoDialog` 由原生 `Form+TextBox+Button`
  改 `UIForm+UITextBox+UIButton`（蓝标题，内容 y=47 起排、窗高 430→465，确定钮
  DodgerBlue 白字 Custom 与登录确认同色）；顺手由 `private` 改 `internal static`
  （不碰实例状态，回归可直调不断言弹窗）。

### 为什么这么改
- 前两次（V1.72.12 驾驶舱 Clear、V1.72.13 设置窗三 popup）修的是"孤儿进终结器"，
  本次是"活窗关窗竞态"：窗体本身释放路径是对的（FormClosed→Dispose），但后台
  遍历/重连拍在关闭前后脚 `BeginInvoke/Invoke` 进已销毁句柄，或排队回调关后执行
  直碰已释放 label/txt。终结时机仍看 GC，所以"关 A 开 B"只是 GC 被新窗分配赶出来，
  炸的仍是关 A 的尾巴。修法是关即拦（_closed 首行置位）而非改 Sunny 源码。
- 判定窗是 V1.72.12 Designer 化遗留：三窗里只有它用 `var` 局部 + 无无参构造，
  预览当场挂；关于弹窗是 V1.71 全窗换肤漏网的最后一处原生窗（用户目检点名）。

### 验证
- `build_and_test.ps1`（用例+脚本改动兜底全量）：构建 + 冒烟 + **1259 全绿**
  （1239 + 20 新模块 `UiFinalizerV172_14`：Comm/Fan 标记与静默丢弃 7、判定窗预览 5、关于 SunnyUI 8）。
- `audit_finalizer_risk.ps1`：HIGH=0（INFO 14，关于窗 UITextBox 随 using 树释放，安全）。
- 用例写法：Comm/Fan 用 Mock-DM 构造不 Show（无句柄 AppendLog 应丢弃）；判定窗走无参构造；
  关于窗反射调 internal static（不 new 主窗，主窗构造太重）。

## V1.72.13 — 设置窗三弹窗关闭不释放 + 终结器崩溃再犯（2026-09-12，用户报障）

### 改动范围
- `Dialogs/SettingsForm.cs` — IP 列表 / IO 映射 / 规则三个非模态编辑弹窗，
  FormClosed 只回写不 Dispose：`Close()` 不释放非模态窗体，弹窗里的 Sunny 输入框/
  表格成孤儿，GC 时终结器线程 Dispose 即跨线程崩溃（与 V1.72.12 驾驶舱右栏同病根；
  用户在"打开公共参数弹窗时"炸纯属终结时机巧合，案发时干什么都是背锅）。
  三处 FormClosed 加 `finally { popup.Dispose(); }`（先回写再释放）。
- `Views/MainForm.cs` — 下拉菜单 popup 同病（原生 Button 不炸但泄漏），
  FormClosed 顺手加 Dispose。
- 地毯式排查 + 自动审计固化：全仓 14 个动态创建点逐个定罪（Designer 随树/
  模态 using/字段复用/provider 早有释放，全部安全）；新增
  `scripts/audit_finalizer_risk.ps1`（R1 Clear/R2 非模态 Show/R3 Remove/R4 动态创建，
  HIGH 拦提交；R2 是行为检查，反向验证注掉释放必报警），改 UI 代码后必跑。

### 为什么这么改
- V1.72.12 只修了驾驶舱两处 Clear，用户现场又炸（同堆栈
  `ResetAutoComplete←Dispose←Finalize`）。全仓排查：Designer 控件随窗体树释放、
  模态窗有 using、连接提示/测试窗有关闭释放——只剩这三个非模态 popup 漏网。
  用户最近正好频繁进设置改策略/映射，孤儿堆得比平时多，炸得更快。

### 验证
- `build_and_test.ps1 -Affected`（SettingsForm+用例改动，实际跑全量兜底）：
  构建 + 冒烟 + **1239 全绿**（1229 + 10：走生产挂接反射调 ShowXxxPopup→
  OpenForms 找窗→Close→IsDisposed，IP/IO/规则各 3 条 + 表格反射 1 条）。
- 用例写法教训：裸 `new popup → Show → Close` 测的是框架行为（恒绿假绿），
  必须走生产 handler 才锁得住修复（见 skill 踩坑）。

## V1.72.12 — 配方删光切回串数据 + 终结器跨线程崩溃 + 三窗Designer化（2026-09-12，用户点名）

### 改动范围
- 配方热切换 bug：`MainForm.LoadRecipes` 原来 `Count > 0` 才换内存——B 项目删光
  配方（文件 `[]`）后切走切回，空列表被拦、旧项目数据残留（"删掉的配方又回来了"）。
  抽纯函数 `ApplyLoadedRecipes`（内存永远等于文件，null/空都清空，就地换引用不变），
  策略没这毛病（CopyFrom 全量覆盖）。
- 终结器跨线程崩溃（用户堆栈定罪）：`FlowCockpitForm` 点/拖节点→`RebuildEditors`
  的 `Controls.Clear()` 只摘不放，旧 Sunny 编辑器进终结器线程 Dispose，内部原生
  `TextBox.Handle` 跨线程即炸（堆栈 `ResetAutoComplete←Dispose←Finalize`，Name=""
  是动态控件都没设名；炸的时机看 GC，所以"拖的时候"只是巧合）。
  新增 `DisposeEditorControls`（先逐个 Dispose 再 Clear，主窗 H5 同款），两处重建共用。
  主页布局编辑器本身无 Clear，是被连累的（终结时机不定，炸时用户正在拖它）。
- 三窗 Designer 化：`UnloadJudgeForm` / `ProjectSwitchForm` /
  `HomeLayoutEditorForm` 静态边框搬进 Designer.cs（csproj DependentUpon 登记，
  要吃构造参数的初值/回填留代码；HomeLayout 右下按钮坐标按 Panel 默认宽 200 写死，
  Anchor 运行时贴右，与原来公式结果一致）。配对扫描 8/9/15 全齐，三窗改后截图
  与基准像素一致。

### 验证
- harness 复现侧：Mock 跑采集 + 双窗 + 17 轮模拟拖动 15 秒零异常（常规路径干净，
  定罪全靠用户堆栈——跨线程 bug 没有堆栈不硬修）。
- `build_and_test.ps1`（用例改动兜底全量）：构建 + 冒烟 + **1229 全绿**
  （1220 + 9：ApplyLoadedRecipes 空/null/替换/引用/null目标 5、重建释放旧控件 4）。

## V1.72.11 — 项目切换窗加"删除项目"（2026-09-12，用户点名）

### 改动范围
- `Services/ProjectProfile.cs` 新增 `DeleteProfile`（删非当前项目整个目录；
  空名/当前项目/不存在一律 false，当前项目先切走再删，删别的项目在测也可）。
- `Dialogs/ProjectSwitchForm.cs` — 操作行一排三按钮（切换并生效/删除项目/关闭，
  各 120 宽），删除走二次确认（带项目名防手滑），删完只刷新列表（顶栏/数据不动，
  无需热加载）；头部 ASCII 图与规则注释同步。

### 为什么这么改
- 用户要亲手验证热更（A 建配方改策略→切 B→切回看隔离），空项目看不出效果；
  验证完测试项目必须能删掉，否则列表留垃圾。之前只有新建/切换，没有删除口。

### 验证
- `build_and_test.ps1`（用例改动兜底全量）：构建 + 冒烟（存活 18s）+ **1220 全绿**
  （1211 + 9：删不存在/空名被拒、可建、切入、当前禁删、切回、删除、列表干净、指针不变）。

## V1.72.10 — 项目切换热更免重启 + Default 改干净（2026-09-12，用户点名）

### 改动范围
- 项目切换免重启（热更）：`Dialogs/ProjectSwitchForm.cs` — 按钮"切换并重启"→
  "切换并生效"，删 `Application.Restart` 重启确认框，成功带回 `SwitchedProjectName`；
  `Views/MainForm.cs` 新增 `ReloadActiveProject`（在测复查→暂停主采集→
  `LoadConfig` 重读新项目 Policy 叠加→`DeviceConfig.CopyFrom` 就地换血→
  `StationSettingsCache.Reload`→`DeviceManager.ClearProjectScopedState`→
  `LoadRecipes`→`ApplyHomeLayout`+顶栏刷新→恢复采集+立即刷一帧，失败提示重启兜底）。
  硬件连接不断（串口/耦合器/送风机/扫码枪跟机器），在测禁切保留。
- 新增热更支撑：`DeviceConfig.CopyFrom`（反射全量拷，_config 是 readonly 引用，
  就地换血持别名的 DeviceManager/MES 才都生效）、`StationSettingsCache.Reload`、
  `DeviceManager.PauseCollection/ResumeCollection`（只停主采集，送风机不动）+
  `ClearProjectScopedState`（清旧工位指派+规则计时，不清压力缓存、不碰硬件，
  区别于 StopAll 的急停语义）。
- Default 改干净：`ProjectProfile.CleanupLegacyDefault`（启动幂等：正主不在则
  Default 整体改名保数据，正主在则补拷独有文件后删除，重名不覆盖；清不掉记日志
  下次再试）+ 缺省名收拢为 `DefaultProfileName` 常量；`README` 的 ActiveProject
  缺省/菜单行为、App.config 指针注释、两处 Designer/MainForm 注释同步。
  本地 `bin/Debug/Projects/Default` 空目录已删，构建产物 exe.config 已是烧屏测试。

### 为什么这么改
- 用户体验：每次切项目重启（等设备超时 10~15s + 重进登录）太烦；项目未上线，
  无需兼容"重启生效"老习惯，一步到位热更。
- 根因：跟项目走的四份数据启动时一次性进内存，旧逻辑只改指针不换内存，
  不重启必读劈叉——热更就是把启动加载原样重放一遍（暂停采集防半新半旧）。
- Default 阴魂不散：V1.72.9 只改了缺省名，老版本跑过的机器上空 Default 目录还在，
  列表照样能看到；启动自愈保证"列表里永远没有 Default"。

### 验证
- `build_and_test.ps1`（用例改动兜底全量）：构建 + 冒烟（存活 18s）+ **1211 全绿**
  （1188 + 23：热更指针往返 12、Default 自愈 3、CopyFrom 4、清状态+暂停 4）。
- 待现场手工：参数设置→项目切换→新建一个项目切过去，看"即时生效"提示+顶栏
  项目名+配方列表是否当场换（harness 覆盖了逻辑层，窗体跳转靠人眼）。

## V1.72.9 — 缺省项目改"烧屏测试" + 状态字下移（2026-09-12，用户点名）

### 改动范围
- 缺省项目名 `Default`→`烧屏测试`（项目未上线，无老包袱，改干净不做迁移）：
  `Services/ProjectProfile.cs`（缺省返回 + 3 处注释）、`App.config` 的
  `ActiveProject` 初值、`MainForm` 顶栏兜底与 Designer 初值、
  `ProjectSwitchForm` 头部 ASCII 图。回归 +1 条"缺省项目名=烧屏测试"（全量 1187→1188）。
- `Views/MainForm.Designer.cs` — `lblRunStatus` Y 30→44（Sunny 组框标题占顶部
  约 30px，原来贴着标题边；组框高 84，截图确认留白正常）。
- 顶栏行内垂直居中 + 字号回到默认：通讯两标签改 `Dock=Fill` + 左中对齐
  （原来贴顶），权限两标签上边距 6px；五段字体设置全删（中途试过统一 9pt，
  用户纠正要与加 lblProject 之前的默认大小一致），harness 断言五段全 12pt
  默认、中线互差 ≤1px，截图四段同高。
- 项目切换权限：中途按用户要求放开给操作员过一次，随后用户改主意恢复
  "仅管理员"原逻辑（`MenuParamProject_Click` 的 Administrator 检查原样回退，
  无行为变化，不单独记版本）。

### 验证
- harness 直启主窗：顶栏回填"当前项目：烧屏测试"，状态组截图"空闲"离上缘正常。
- 踩坑：bin 里残留旧探针 `UiProbe*.exe.config`（含 ActiveProject=Default）会污染
  `ConfigurationManager` 读数导致假 FAIL——探针跑前先清 `UiProbe*.exe.config`。
- `build_and_test.ps1 -Affected`（用例改动兜底全量）：构建 + 冒烟 + **1188 全绿**。

## V1.72.8 — 顶栏标题删繁就简 + 运行状态字体统一（2026-09-12，用户点名）

### 改动范围
- `Views/MainForm.Designer.cs` — 删 `lblTitle`（"老化测试系统V1.16"与窗口标题栏
  重复多余；new/属性/挂接/列/声明五处同步删，配对扫描通过）：`lblProject`
  移到第 1 列（列宽回到 40/25/20/15），顶栏=项目 + 权限 + 通讯标签 + 通讯状态；
  权限/通讯状态两组保留不动。版本说明发版提醒注释同步（标题只剩窗体标题栏）。
- `Views/MainForm.Designer.cs` — `lblRunStatus` 删单写的微软雅黑 10F，
  与 `lblFanState` 同走默认字体（同源不分叉，V1.72 血泪）；`lblFanState`
  X 100→112，与"送风机状态"标签间隙 2→14px。

### 验证
- harness 直启主窗：`lblTitle` 字段已不存在，顶栏截图"当前项目：Default +
  当前操作权限：操作员 + 通讯连接状态：未连接"三段无挤压、着色正常。
- `build_and_test.ps1 -Affected` 构建 + 冒烟 + 回归子集 206 断言全绿。

## V1.72.7 — 顶栏显示当前项目 + 两弹窗标签输入防叠（2026-09-12，用户点名）

### 改动范围
- `Views/MainForm.Designer.cs` + `Views/MainForm.cs` — 顶栏 `tableLayoutPanelTop`
  4 列→5 列（标题 30% + 项目 22% + 权限 20% + 通讯标签 15% + 通讯状态 13%），
  新增 `lblProject`（Sunny UILabel，Dock=Fill + AutoEllipsis，9pt 加粗与标题同风格）；
  构造里 `EnsureActiveProfile()` 后 `UpdateProjectDisplay` 回填"当前项目：XXX"
  （切换项目必须重启，故只需设一次；切错项目=跑错工艺，首屏可见防呆）。
- `Dialogs/IdBindingForm.Designer.cs` — 标签"工位编号："实宽约 83px 与 X=85
  输入框重叠 13px：输入列三行统一右移 25（X 85→110），窗加宽 30
  （750→780，左侧 40% 列跟着放宽，输入右缘不顶边；标签列 X=15 不动）。
- `Dialogs/InputLotForm.Designer.cs` — "批号："擦边重叠 1px：输入框右移 10
  （X 90→100）+ 宽度缩 10（280→270，右缘 370 不动，右边距不变，窗体不加宽）。

### 验证
- harness 直启三窗：ID 绑定三行间隙 40/7/56、批号窗间隙 5（≥5px 口径），
  主窗顶栏回填"当前项目：Default"；PrintWindow 截图目检顶栏 5 列无挤压、
  两弹窗标签输入分离。
- `MainForm.Designer.cs` 声明/实例化配对扫描通过；`build_and_test.ps1 -Affected`
  构建 + 冒烟 + 回归子集 206 断言全绿。

## V1.72.6 — 输入框加高防压扁 + 批量窗显示模式行复活（2026-09-12，用户点名）

### 改动范围
- 5 个窗体 14 个 Sunny 输入框高度 21→29（Sunny 单行标准高；21 高时上下边框被压扁显示不全）：
  `RecipeManagerForm`（txtRecipeName/txtDisplayMode）、`BatchRecipeForm`
  （txtRecipeName/txtLimitTemp/txtNegativePressure/txtDisplayMode，其中 txtDisplayMode
  用户清单漏列但同病顺手一起改）、`IdBindingForm`（txtLot/txtStationNo/txtSn）、
  `InputLotForm`（txtLot）、`StationSettingsForm`（txtState/txtSN/txtRecipe/txtDisplayMode）。
- 行内上下居中：绝对定位的加高框 Y 上移 5px（框中心与标签文本中心对齐）；
  `BatchRecipeForm` 的 TableLayoutPanel 行自动居中，Temp/Pressure 容器 26→34
  让 24 高框在 40 行里上下各 8px。
- 行隙拉开（用户复检"每行都要上下居中对齐"后追加）：`RecipeManagerForm`
  负压/显示两行下移（最小行隙 4→8px）；`StationSettingsForm` 窗高 350→370
  （MinimumSize 同步），负压行下移 6、显示行下移 17，末两行行隙 6→12/15px。
- `BatchRecipeForm` 批量窗 6 个原生 nud：`Dock=Fill` 实际高度由容器定，
  Delay/Start 子 panel 高 26→30（nud 实高 20→26）。
- `BatchRecipeForm` 窗高 320→360（MinimumSize 同步）：内容区 280 时 5×40 行占满，
  第 6 行（显示模式，Percent）被挤到 0 高、整行消失（harness 截图抓获：改前窗底
  直接是"加入队列"按钮）；加高 40 后显示行回到 40，Percent 行判据见 AGENTS。

### 验证
- harness 直启 5 窗：反射打印全部目标控件实高 + PrintWindow 截图目检边框完整、
  标签输入上下居中、行隙无重叠。
- `build_and_test.ps1 -Affected`：构建 + 冒烟 + 回归子集 483 断言全绿。

## V1.72.5 — 测试窗屏幕居中 + 配方窗标签输入防叠（2026-09-12，用户点名）

### 改动范围
- `Dialogs/FanTestForm.Designer.cs`、`Dialogs/CommunicationTestForm.Designer.cs` —
  `StartPosition` 由 `CenterParent` 改为 `CenterScreen`（两窗均 `Show(this)` 非模态打开，
  原来相对主窗居中，用户要求打开即屏幕居中）。
- `Dialogs/RecipeManagerForm.Designer.cs` — 右侧输入列整体右移 25px
  （首列 X 95→120，冒号/单位/后序列同步平移，内部 2~3px 间距不变）：
  左侧标签 `AutoSize=true` 且未定字体，Sunny UILabel 默认 12pt 宋体下
  "配方名称："类 5 字标签实宽约 80px（右边缘 ~110+内边距），与 X=95 的输入框
  重叠约 15px；右移后间隙约 7px（≥5px 口径，V1.72.3 同款血泪）。
  最宽的显示模式框右边缘 320 ＜ 面板宽 376，无溢出。

### 验证
- 构建一次通过（仅一条既有 MesReporter 警告，与本次无关）。
- `build_and_test.ps1 -Affected`：构建 + 冒烟（存活 18s）+ 回归子集 150 断言全绿。

## V1.72.4 — 分级回归：小改只测影响面（2026-09-12，无产品改动，纯测试基建）

### 改动范围
- `tests/TestRunner.cs` — `Main()` 的 37 个 `Module` 硬编码改为 `allModules`
  查表 + `args[0]` 模块过滤（逗号分隔、大小写不敏感；`list` 打印清单；
  未知模块 exit 2，防拼错导致"零模块全绿"误报）。断言数不变（1187）。
- 新增 `scripts/get_affected_modules.ps1` — 产品文件→测试模块映射表（`$Map`，
  保守登记直接覆盖 + 交互模块），`git diff` 改动自动算子集；
  认不出的文件/骨架改动兜底 FULL，纯文档改动返回 NONE。
- `run_unit_tests.ps1` 加 `-Modules` 透传；`build_and_test.ps1` 加
  `-Modules` / `-Affected`（NONE 时跳过回归，构建+冒烟已过即绿）。

### 为什么这么改
- 用户点名：V1.72.3 一个 UI 间距调整跑了 1187 条全量，浪费资源。
  以后日常小改 `build_and_test.ps1 -Affected`（如公共参数窗只跑
  `UiStyleV172_1`，17 条秒过）；大重构/发布前仍走全量。
- 修了两个实现期抓获的脚本坑：①新 ps1 无 BOM，中文 `、` 的 UTF-8 尾字节
  在 GBK 下吞掉后续英文引号致解析雪崩——三个脚本统一加 UTF-8 BOM 根治；
  ②`$affected` 与开关 `$Affected` 同名（PS 变量大小写不敏感），赋值炸
  SwitchParameter 转换错——改名 `$affectedResult`（二分三次才定位，已进 skill 踩坑 #25）。

### 验证
- 映射单测：公共参数窗 2 文件→`UiStyleV172_1`；纯文档→NONE；
  DeviceManager→7 模块；未知新文件→FULL；未知模块名 exit 2。
- 子集 `UiStyleV172_1` 17/17 绿；`-Affected` 端到端（工作区含用例改动→兜底
  FULL）构建 + 冒烟 + **1187 回归全绿**。

## V1.72.3 — 公共参数标签输入框防叠（2026-09-12）

### 改动范围
- `Dialogs/CommonParameterForm.cs` — `CenterControls` 标签宽度口径修正：
  `Max(实测文本宽, AutoSize 实际宽)`，间距 8→10px。
- `Dialogs/CommonParameterForm.Designer.cs` — 初始 X 按运行真值摆
 （lbl 54→36、nud 167→192），所见即所得。
- 回归 +1 条（全量 1186→1187）：`公共参数标签输入框无重叠`
  （`nud.Left - lbl.Right >= 8`，直接锁视觉间距）。

### 为什么这么改
- 用户报 lblThreshold 与 nudThreshold 距离太近/重叠。
  根因：旧口径只用 `MeasureText` 纯文本宽（143px）估标签宽，
  但标签是 AutoSize 的 Sunny UILabel（默认宋体 12pt + 自带内边距），
  实占 146px——按小了算整组宽度，输入框偏左 3px，只剩 5px 缝。
- 附带坑：Designer 残留 `Size 107` 是旧字体过期值，
  拿它算居中会得出错误的 56/173（运行真值是 36/192），已按探针实测纠正；
  以后算居中一律以运行时实测为准，勿用 Designer 残留 Size。

### 验证
- 探针实测：旧算术视觉间距 5px（新断言下红，锁有效）、
  新算术 10px（绿）；构建 + 冒烟 + **1187 回归全绿**。

## V1.72.2 — 老配方 0 值语义锁（2026-09-12，无产品改动，纯回归）

### 改动范围
- 新增 `LegacyRecipeGuard` 用例 10 条（`TestRunner.cs`，全量 1176→1186）。
- 锁死四条语义：老文件缺字段读出 `NegativePressure=0`/`DisplayMode=null`；
  下发 0 = 定格 0（0≠全局）、null = 保持、清空名回全局；
  批量窗新建框默认=全局阈值；老配方回填框显示"0"待人工复核。

### 为什么这么改（澄清此前排查结论）
- V1.72.1 称"V1.59 三窗无此框、下发 null 走全局"是不准确的：
  实查 V1.59 代码，批量窗与工位窗当年就原样下发 `recipe.NegativePressure`
  （老配方恒 0 → 定格 0），只有配方管理窗不碰下发。
  所以 0 值 bypass 真空保护是 **V1.59 遗留**，不是 V1.66 引入；
  V1.66 只是让它可见（框里显示 0）+ 新建默认全局。
- 现场 `Recipes.json` 里 `NegativePressure: 0` 的配方，上站前必须逐条复核改成实际工艺值；
  改完本用例即是"已复核"的锁：以后谁动下发语义必须先过这里。

## V1.72.1 — 弹窗主按钮统一蓝 + 历史日期防叠 + 公共参数所见即所得 + V1.71 通讯无损验证（2026-09-12）

### 改动范围
- 5 个弹窗主按钮绿改风格蓝（DodgerBlue + Custom + 白字，与 V1.72 登录确认同色）：
  改密窗 btnOK、批号窗 btnOK、批量配方 btnAddToQueue、公共参数 btnSave、ID 绑定 btnSave；
  取消/关闭保持 Sunny 灰不动；登录窗确认按钮注释"语义绿"顺手纠为"主按钮蓝"。
- 历史记录窗顶部查询条重排防叠防裁：日期框宽 130→150，dtpStart X 80→100、
  lblEnd X 225→265、dtpEnd X 290→350、查询 X 440→520、导出 X 530→610；
  根因是 Sunny UILabel 默认宋体 12pt 实测"开始时间:"宽 79px，原 65px 间隙必叠。
- 公共参数窗所见即所得：Designer 里 lbl/nud Y 30/27 改为运行值 65/62
  （含 35px 自绘标题区），CenterControls 改为只居中 X、不动 Y，
  以后改纵向位置只改 Designer，两边永不分叉。
- V1.71 重构通讯影响核查：`git diff V1.70..HEAD --name-only` 确认
  Modbus/Scanner/Fan/DeviceManager/SerialPort/IoMap/Mock 零文件改动；
  有改动的仅 UI 类型替换（Form→UIForm 等）+ ThemeManager Sunny 分支 +
  RecipeAutoComplete 泛化 Control + PersistChanges 提 public + 驾驶舱 Designer 拆分。

### 为什么这么改
- 用户点名：弹窗确认还绿着，与登录蓝不一致；历史窗日期叠在一起且显示不全；
  公共参数设计器看离标题太近、跑起来又正常（CenterControls 运行时搬 Y）。
- V1.71 touches 16 窗，用户担心动到设备通讯，必须拿 diff + 全量 mock 回归自证无损。

### 验证
- 构建 + 冒烟 + **1176 回归全绿**（V1.72 计 1160 + 新增 16：UiStyleV172_1
  主按钮蓝 5 + 公共参数 Y 锁 4 + 历史布局 5 + 深浅蓝保留 2）；
  新用例先红后绿：首版历史 X=85 仍叠（探针实测标签 79px 抓获），改 X=100/350 后绿。
- P5 破空 CSV 曾出现一次偶发红（2s 轮询超时，重跑即绿，属负载抖动非产品 bug）。
- 通讯侧：ModbusConvert/ScannerParse/FanParse 纯函数 + DeviceManagerIntegration/
  Extended/Policy/Mes/Rules 全套 Fake 端到端（MockIo/Mock气压/Mock风机）全绿，
  真串口/真设备按 skill 边界仍靠现场联调。

## V1.72 — 驾驶舱边框 Designer 化 + 操作组/监视区避标题 + 登录确认换蓝（2026-09-12）

### 改动范围
- 主窗体"操作"组内 7 按钮整列下移 16px（首按钮 Y 18→34，避开组框标题区；间距/分组不变）。
- 登录窗确认按钮绿改风格蓝（DodgerBlue，与启动运行等主按钮同色），取消保持 Sunny 灰。
- 流程驾驶舱 Designer 化（只搬边框）：右栏空壳/状态条/窗体属性进
  FlowCockpitForm.Designer.cs（csproj 已登记）；自绘画布（要吃真实参数）+
  动态编辑器 + 定时器仍在代码里；新增无参构造（只装边框，构造永不抛）；
  lambda 处理器落袋为 BtnResetLayout_Click/BtnClose_Click 命名方法。
- 主窗监视区：三行下移（首行 Y 24→34，避开组框标题）+ 删 lblFanState 显式字体
  （根因：名标签继承 Sunny 样式字 12，值标签单写 9Bold 必分叉；删后同源一致）。

### 为什么这么改
- 用户目检：首按钮与区域上边缘重叠；Sunny UIGroupBox 标题约占顶部 30px，
  内容首控件 Y 须≥34（已进 AGENTS.md SunnyUI 约定）。
- 登录确认与"默认灰主按钮走 Sunny 蓝"家规对齐。

### 验证
- 构建 + 冒烟 + 1160 回归全绿（V1.71 计 1158 + 新增 2：驾驶舱无参构造不抛/边框7件）；
  harness 截图目检：主窗操作组间隙、登录蓝按钮、驾驶舱拆分前后像素级一致。

## V1.71 — 全窗 SunnyUI 小清新：UIForm 蓝标题 + 语义色保留（2026-09-11）

### 改动范围
- **16 个窗体 + 主窗体**：Form→UIForm（蓝标题），Label→UILabel，Button→UIButton，
  TextBox→UITextBox，ComboBox→UIComboBox，GroupBox→UIGroupBox，
  DataGridView→UIDataGridView（配方管理/历史记录）；日志框/CheckBox/NumericUpDown/
  ListBox/状态条保持原生（参考 HJVision：日志多行滚动条行为不确定）。
- **语义色一律保留**：绿确认/红急停删除/蓝动作经 Style=Custom+FillColor；
  默认灰主按钮走 Sunny 蓝，取消关闭走 Sunny 灰；停止/复位/下料判定走 Gray 档，
  深色经 ApplyOperationButtonsTheme 照旧 DimGray。
- **标题禁区**：UIForm 自绘标题占 35px 客户区——绝对布局整体下移 35px + 加高，
  Dock 布局加顶 Pad(38)；绝对窗加 MinimumSize=ClientSize 防缩坏；
  Dock 窗 ID 绑定加高 35（否则保存按钮被挤出，harness 实测抓获）。
- **ThemeManager**：Sunny 自绘控件按类型名走分支（UIButton 进按钮不动分支，
  UITextBox/UIComboBox 进输入分支；UILabel 天然命中 Label 分支）；
  新增 ApplyButtonColors（原生走 BackColor，Sunny 走 Custom+FillColor）与
  GetEffectiveButtonColors（下拉菜单继承宿主显示色）。
- **附带清理**：公共参数保存按钮改语义绿，V1.60.4 DimGray 特例与
  GetSaveButtonThemeColors 删除（绿两边都清晰）；配方检索框 provider 泛化为
  Control（原生/Sunny 通吃，光标定位走反射）；保存逻辑抽 PersistChanges
  （驾驶舱共用，落盘语义一份——抽取时行为逐行对过，零回归）。

### 为什么这么改
- 客户更容易接受：全软件同一套蓝标题 + 白底 + 蓝按钮，现场演示不露怯。
  有意不做的：字体统一换雅黑（动 AutoScaleDimensions，DPI 风险大，下次）、
  MessageBox 换肤（系统弹窗管不着，家规）、自绘大画布/圆形灯/预览画布（自己管颜色）。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 + **1158 回归**，0 失败；V1.70 的 1134 + 新增 24：
  ThemeManager Sunny 分支 + PersistChanges 统一路 + 驾驶舱构造/检索框泛化）。
- harness 像素目检 16 窗：主窗深/浅 + 14 弹窗全截帧，布局/颜色/语义逐一过；
  抓到真 bug 2 个：MainForm 27 行块编辑吞掉 3 个 `new` 行（构造即 NRE，
  已补 + 全仓扫声明/实例化配对）；ID 绑定保存按钮被标题区挤出（已加高）。
  教训已沉淀：多行块编辑必须逐行核对（Edit 工具会模糊匹配吞间隔行）。

## V1.70 — 流程驾驶舱：固定拓扑可视化 + 点节点改配置（2026-09-11）

### 改动范围
- **为什么不是通用连线编辑器**：参考过 HJVision 的 mFormFlowEdit（串行站点流水线，
  每次部署拓扑都不同，所以要拖节点+连线+生成代码）。老化是并行时间状态机，
  拓扑被物理锁死（不上真空不能上电），通用编辑器会让客户能删掉安全联锁，
  违反"规则只能加严"家规。所以拓扑画死、节点可拖（纯视图），点谁改谁的真实配置。
- **画布**：7 节点 8 连线，节点副标题显示真实配置值 + 实时台数（每秒刷新）；
  滚轮缩放（25%~400%，鼠标为中心，悬停即缩）+ 中键平移 + 节点拖拽（位置存
  FlowLayout.json）；点击节点切右栏编辑器，连线只读（条件在端点改）；
  深色跟随主题。自绘+DPI 手动换算（家规：禁 ScaleTransform）。
- **右栏编辑**：按节点挂 key（启动 2 / 抽真空 3 / 上电老化 2 / 完成下电 3 /
  报警联动 6 / 断电恢复 1，下料纯展示）；布尔/枚举下拉，数字文本框，
  规则表多行框；切节点脏了先问存不存。
- **同一条保存路**：`SettingsForm.PersistChanges` 从保存按钮抽成静态方法
  （组合校验 + MES 就绪 + 分流写文件 + 热回写），驾驶舱共用——落盘语义只有一份。
  `ValidateValue` private → internal（同程序集复用）。
- **实时台数**：`DeviceManager.GetPhaseCounts`（抽真空/老化/完成/故障/空闲；
  双锁分开取，不持双锁防死锁）。

### 为什么这么改
- 客户更容易接受：流程图上就是他家的数（阈值/时长/策略全在节点上），
  点哪里改哪里，不用在设置表里翻 100 行。有意不做的：节点增删/连线改拓扑
  （物理锁死）、边条件自由表达式（安全联锁只认内置，表达式只进规则表）。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 + **1134 回归**，0 失败；V1.69 的 1095 + 新增 39：
  FlowCockpitV170 拓扑/文本/布局约 35 + R4 台数 4）。
- 重构零回归：PersistChanges 抽取后旧用例全绿（保存按钮行为逐行对过，无改动）。

## V1.69 — 三期规则表达式 + 阶段流：沙盒引擎 + 自定义报警/完成条件/跳过抽真空（2026-09-11）

### 改动范围
- **规则表达式引擎 `RuleExpr`**（手写递归下降，不引脚本引擎）：
  12 个冻结变量（pressure/temp/tempset/hum/device/delaysecs/vacsecs/agesecs/
  duration/threshold/di0/hour）+ 四则比较逻辑括号；`&&` `||` 短路（右分支除零可跳过）；
  除零/模零/未知变量→error；NaN（传感器离线）参与比较一律 false（死传感器不触发，
  fail-safe，非 IEEE，特此说明）。解析失败带字符位置，保存时拦。
- **规则执行器 `RuleEngine`**：编译缓存（配置不变不重编）；持续计时（成立满 N 秒才触发，
  防毛刺）；完成表达式 OR 语义（只能提前完成——烧屏架少点亮更安全，拖不成无限老化）；
  时钟可注入（回归假时钟）。求值错按 false + LastError 边沿日志。
- **执行侧挂接**：自定义报警（与内置走同一边沿，记 FAIL，非真空类 Q19 不改它）；
  跳过抽真空 `SkipVacuum`（启动即上电 + 压力报警同步豁免，机械夹具专用，
  启动日志大写警告）；规则表走弹窗编辑器（多行文本 + 实时校验 + 变量速查）。
- **guardrail**：规则只能加严不能松绑（内置联锁动不了）；三项全空/关=零行为变化；
  规则进 `PolicyKeys` 跟项目走。

### 为什么这么改
- 三期收官"万物可配"：报警条件/完成条件/阶段跳过全部可配，出差改文本不动代码。
  有意不做的：规则改完成口径（PASS/FAIL 判定权仍在 Q22 策略，不进表达式）、
  规则联动外部输出（只报警不断新动作，防配错乱写 DO）、可视化拖拽编排
  （流程三年没变过，文本+校验已够，造引擎不值）。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 + **1095 回归**，0 失败；V1.68 的 1013 + 新增 82：
  RuleExprV169 解析/求值/NaN/规则表/执行器约 65 + DeviceManagerRules 端到端 3 场景约 15 +
  布尔锁 +1）。
- 回归红过两次，都是测试写法问题（短路断言把"值"当"无错"查；同步锁名单漏新 key），
  产品代码零修改——引擎一次写对。

## V1.68 — 二期 MES 映射层可配：HTTP 上报 + 触发器/字段映射/离线缓存（2026-09-11）

### 改动范围
- **传输层（代码）**：`MesReporter` 后台线程串行 POST JSON（单入口 `MesEndpoint`，
  事件类型在 event 字段区分）；鉴权 None/Bearer/Basic；失败按 `MesRetryCount`/
  `MesRetryIntervalMs` 重试，全灭进离线缓存 `MesQueue.json`（上限 5000 丢最旧），
  下次成功顺带补发。Report 组包+入队毫秒返回，失败永不阻断生产（只记日志+进缓存）。
- **映射层（可配）**：触发器 `MesTriggers`（Start/Complete/Alarm/UnloadJudge，
  留空=全开）+ 字段映射 `MesFieldMap`（MES名=本站名，如 eqId=device；留空=直通）+
  静态字段 `MesStaticFields`（如 line=L5，原样并入每次）。本站 vocabulary 15 个
  （time/lot/device/event/sn/recipe/result/detail/pressure/temp/duration/
  displayMode/project/disposition/defectCode），解析纯函数 `MesMapping` 三方共用。
- **跟机器还是跟项目**：开关/URL/超时/鉴权/重试/Mock 跟机器（App.config）；
  触发器/映射/静态跟项目（Policy.json，`PolicyKeys` +3）。系统设置新增"MES 对接"分类，
  脏映射保存即拦（报出哪一组错）；开了开关没配地址同样拦截。
- **执行侧挂接**：启动/完成/报警/下料判定四处 `Report`（完成带时长+判定结果，
  报警带压力值，下料带不良代码+处置）。`MesMockEnabled=true` 时不发 HTTP，
  只写" MES上报(Mock)"事件到 CSV（含完整 JSON）——MES 没好也能端到端验格式。
- **回归测试缝**：`MesReporter.Transport` 静态函数缝，Fake 抓包零外网。
- **三件补齐（V1.68 同版追加，未推送前 fold 进来；项目未上线，不兼容，改干净）**：
  - 密钥 DPAPI 加密：`MesCrypto`（LocalMachine scope + "DPAPI:" 前缀；无前缀的明文
    一律拒收按空处理，不兼容——PasswordHasher 同先例；解密失败同样按空+记日志）。
    SettingsForm 显示解密/保存加密/加密失败明示；MainForm 读取解密进内存。
  - 自定义 HTTP 头 `MesCustomHeaders`（头名=头值；头名纯 ASCII token；
    与鉴权头同名时鉴权优先，顶不掉）。
  - 按事件分地址 `MesEndpointMap`（触发器=URL；没配的回退默认地址；URL 必须 http(s) 开头）。
  - 三者全走"保存时校验 + 上报时跳过"双保险（MesMapping 纯函数）。

### 为什么这么改
- MES 全可视化是伪命题（每家握手/事务不同），映射层可配已覆盖 90% 现场差异；
  出差带 Mock 先验格式，MES 一就绪填地址即上线。
- 有意不做的：~~token/密码加密（明文存，工控机物理隔离；客户要求再做 DPAPI）~~、
  自定义 HTTP 头、按事件分地址（单入口已够，MES 侧按 event 分流）。
  （注：用户一句话推翻——"做了又怎么样，反正都是可配置的"，三件已补，见上。）

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 + **1013 回归**，0 失败；V1.67 的 918 + 新增 95：
  MesV168 映射/组包/上报器 + DeviceManagerMes 端到端 + 三件补齐的加密/头/分地址）。
- 回归红过两次，抓的都是真 bug："布尔键一致"锁（+2 key 后 11→13）；
  中文头名误放行（`char.IsLetter` 认中文，HTTP 头名只认 ASCII，已收紧 + 锁用例）。

## V1.67 — 一期"万物可配"：7 个待确认点全部策略化 + 项目档案切换（2026-09-11）

### 改动范围
- **工艺策略 L2 层（8 枚举 + 2 配套 key，缺省=现状行为）**：`ZeroDurationPolicy`/
  `EmptySnPolicy`（Q13：Warn 只警告现状 / Block 硬拦截，连确认框都不进）；
  `FanDisconnectPolicy`（Q16 前半：LogOnly 照跑现状 / BlockStart 风机未连阻断启动，只管启动那一下）；
  `VacuumFailKind`（Q19：ProductFail 记 FAIL 现状 / FixtureAlarm 记"装夹异常"可重测，只管真空类，
  DI 与失联口径不变）；`CompletionJudgePolicy`（Q22：AutoPass 现状 / PendingReview 到时标"待判定"）；
  `PowerLossPolicy`（Q21①：RestartFull 整台重测现状 / ResumeRemaining 重抽真空+补足剩余时长，
  断电期间不计）；`AgingPressureLossPolicy`（Q11：StopOnLoss 现状 / KeepRunning 只记事件继续老化，
  只管 Aging 阶段，抽真空失败永远报警）；`CompletionAction` + `VentValveDoPoint`
  （Q6/Q15：PowerOffOnly 现状 / 蜂鸣 / 破空泄压 / 都要；点位 0=未接硬件只记日志跳过，绝不写坏通道）。
  超温联停沿用 V1.66 `FanTempShutdownEnabled`（Q16 后半，全机单探头只有全线一种动作）。
- **策略存项目文件**：`Projects/<项目>/Policy.json` 覆盖 App.config 机器缺省；
  系统设置新增"工艺策略"分类（下拉中文显示、存英文名，大小写兼容，脏值兜底现状+保存时拦截）；
  矛盾组合保存即拦（联停开但上限 0 / 泄压选但点位 0，直接告诉用户先填哪个，
  纯函数 `AgingSequencer.ValidatePolicyCombination`）。
- **项目档案切换**：`Projects/<项目>/` 下放配方/工位设置/主页布局/策略；用户/快照/日志跟机器。
  参数设置下拉新增"项目切换"（仅管理员；新建=以当前为模板复制；切换必重启；在测禁切）。
  首跑自动建 Default 并把老文件搬进去，老用户无感迁移。
- **下料判定**：操作区新增"下料判定（选中台）"按钮 + `UnloadJudgeForm`
  （PASS/FAIL + 不良代码 + 处置重测/报废/降级/让步；只收 Completed 台 → 写 CSV 追溯 → 回空闲；
  AutoPass 下点它只提示）。判定结果以 CSV/历史查询为准（LastTestResult 本来就只活到复位）。
- **tooltip 全覆盖**：设置表全部单元格悬停显示说明，超 40 字自动换行（`WrapTooltip`，断点优先标点）。
- **执行侧分支**：报警分类 `ClassifyAlarm`（IsAlarm 转调，口径一份）；上电边沿补快照
  （Phase + 上电时刻，续跑就靠它）；破空阀复位/启动/急停统一关，不残留输出。

### 为什么这么改
- 出差目标：不等客户确认——客户 A 要拦截、B 要放行，改配置 30 秒生效，不动代码。
  7 个确认点全部收敛为策略 key，默认值=现状行为，老项目零变化；新项目建档案即隔离。
- 有意不做的（见问题清单 §四落子）：业务流可视化编排（三期，流程稳定不值得造引擎）、
  MES 全可视化（只做映射层，二期等真需求）、阈值类进档案（二期候选，先稳一期）、
  定格改实时跟随（Q18，不接受=大改，仍等签字）。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 + **918 回归**，0 失败；V1.66 的 828 + 新增 90：
  PolicyV167 模块策略纯函数/名单同步锁/tooltip/档案 + DeviceManagerPolicy 端到端 5 场景）。
- 回归抓到真问题 1 个：上电边沿没落快照 → 续跑快照 Phase 恒为 Vacuuming，
  P4 用例红 → 产品代码补 `SaveSessionSnapshot()`（边沿一次）→ 绿。

## V1.66 — 烧屏锚免确认四项：配方负压必填+显示模式+启动警告+超温联停开关（2026-09-11）

### 改动范围
- **配方负压阈值必填（P0-❶，真 bug）**：配方管理/批量设置/工位设置三窗各加"负压阈值(kPa)"输入
  （±9999/1 位小数）+ 存取 + 回填，新建默认=全局 `AlarmPressureThresholdKPa`，
  存什么启动定格什么。以前三窗没这个框，新建配方恒 0，下发后阈值≈0（负压域里≈永远到位），
  等于悄悄关掉真空保护。项目未上线、无老配方包袱，不做"0=回全局"魔法，所见即所得。
- **配方显示模式全链路（P2-❼记录部分）**：`RecipeConfig.DisplayMode` 自由文本（白场/RGB循环/棋盘格…），
  三窗录入 → `Recipes.json` → `SetStationRecipe` 下发 → `StationInfo` → 采集叠加到
  `BarometerData.DisplayMode` → 启动日志携带。只追溯不判定（画面由治具/PG 产生，老化架发不出）；
  面板显示暂不加（布局改动大，等现场确认画面方案后与 PG 控制一起做）。
- **启动确认框追加风险警告（Q13 非阻断版）**：0 时长（不限时长、永不到时完成）与空 SN
  （完成后无法追溯）的工位号直接拼进现有确认框，点"是"照跑、点"否"取消，无新弹窗、
  不改流程。文案纯函数 `AgingSequencer.BuildStartWarningText`。
- **超温全线联停开关（Q16 软件地基，默认关=零行为变化）**：`FanTempShutdownEnabled`
  （App.config/系统设置"老化测试业务"，默认 false）+ 上限沿用 `FanTempAlarmLimitC`；
  打开后送风机超温自动停全部在测工位（边沿触发一次，回温自动复位；`GetTestingDeviceIds`
  新口）。全机只有一个探头，做不到单台联停——停单台还是全线等 Q16 拍板前保持关闭。
- **SetStationRecipe 签名加显示模式参数**（4 参），两处产品调用 + 10 处集成用例同步；
  清空配方名时负压与显示模式一并清（防残留旧工艺）。

### 为什么这么改
- 客户锚定 JBD MicroLED 微显示烧屏架（见问题清单 §四）：72 小工位真空吸附+上电点亮，
  24h 通电是常态。0 时长=无限点亮、温度只显示不停机，在此场景下是火灾/过老化级风险；
  配方无负压=真空保护形同虚设；烧什么画面不记录=整批数据不可比。
- 四项都不碰工艺口径（警告可继续、开关默认关、记录不判定），无需现场确认先做；
  真空失败责任/自动 PASS/续跑/错峰/三色灯/电流/MES 留问题清单 Q19~Q22 等签字。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 18s + **828 回归**，0 失败；新增 20 条：
  警告文案 5 + 联停判定 4 + 存储往返 2 + 模型克隆 1 + 窗框回填 2 + 下发/叠加/在测 id 6）。
- 回归顺手抓到真遗漏：`SettingsForm.ValidateValue` 布尔分支是硬编码名单，
  新 key 只进了 `_boolKeys` 没进该分支——"布尔键一致"锁报警，已补（11 项）。

## V1.65 — 主窗体右侧改按比例自适应 + 窗体最小宽适配低分辨率屏（2026-09-11）

### 改动范围
- **比例自适应（`Views/MainForm.cs`）**：右侧宽度不再写死 300px，改为分隔容器宽 ×
  `RightPanelRatio = 0.234`（就是现状比例 326÷1394，正常屏上看起来和以前一模一样），
  180~340 钳制（小屏不挤坏按钮文字，大屏不浪费网格空间）；窗口缩放由
  `splitContainerMain.Resize` 自动跟进（只认总宽变化，用户手动拖分隔条不被覆盖）；
  计算抽成纯函数 `ComputeRightPanelWidth`（无 json=比例、有 json=文件绝对值优先）。
  操作按钮宽度本来就是运行时自适应的（`ResizeOperationButtons`），零改动直接受益。
- **低分辨率适配（`Views/MainForm.Designer.cs`）**：窗体级最小尺寸 1400×900 → 1150×800
  （原来 1400 宽在 1366 工控机上一最大化就出横向滚动条，就差 34px），设计宽 1400 → 1280，
  右侧/按钮/日志框设计值同步按比例换算（298/256/280，运行时会被重算覆盖，只保证设计视图不错位）。
- **入口对齐**："关于 → 主页区域调整"与系统设置"主页区域"行在无 json 时显示当前比例生效值
  （以前显示写死的 300/260，进门就和主界面对不上）；`SettingsForm` 构造新增可选参数
  `effectiveRightWidth`（唯一调用方主窗体传入）；编辑器点保存即定格为绝对值，
  想恢复跟随删 `HomeLayout.json` 重启（已写进注释）。
- **`Models/HomeLayoutConfig.cs`**：类默认 260 → 240（只作编辑器"恢复默认"基准）；
  预览控件逻辑坐标系 1400 → 1280（与主窗体设计宽保持一致）。
- **测试**：`TestRunner` 新增 8 条（比例常量/护栏、1394→326 现状锁定、1366 屏→318、
  1274→298、大屏钳 340、小屏钳 180、宽非法兜底 328、自定义优先），旧 2 条默认值断言
  260 → 240 同步；全量 800 → 808 绿。SKILL.md 计数与覆盖表同步。

### 为什么这么改
- 工控机 1366 宽低分辨率屏，主窗体一屏装不下、必须左右拖滚动条才能看全右侧。
  用户明确两点：①右侧按钮区不用那么大；②不要写死像素，要按百分比——换台设备又不行。
- 网格 8 列物理宽 1896px 任何小屏都塞不下（面板内容是业务死的），用户已接受网格内部滚动；
  本次只解决"窗体级一屏"，不动行列配置。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 18s + 808 回归；新 8 条全过）。
- 未做 harness 像素验证：SplitterDistance/按钮宽全是运行时计算值，文本断言即决定性验证
  （同 V1.63.2 约定：逻辑分支全覆盖即可）。

## V1.64.4 — 问题确认清单补问11~18落文档（2026-09-11，纯文档）

- 改动范围：`docs/问题确认清单.md`新增"补问 11~18"小节（老化中失压/超时失联实测/
  时长>0与空SN拦截/复位人/徒手取料/风机断连超温/DI触点/定格语义，每条带现状一句话），
  §三确认稿结论 11 项→19 项同步，参数表已有的超时/次数/不限时长说明保持对应。
- 为什么这么改：用户要求上一轮列的 11~18 条全部落进文档，现场逐条过、回来照单排期。
- 验证：纯文档改动，UTF-8中文自查命中，不跑回归。

## V1.64.3 — 清零构建警告CS0108（2026-09-11）

- 改动范围：`Dialogs/HomeLayoutEditorForm.cs`的`HomeLayoutPreviewControl.Layout`属性加`new`
  显式声明有意隐藏基类`Control.Layout`事件（类内18处`Layout.`全指本属性，基类事件从未使用，
  不改名是为少动调用方）+注释说明。
- 为什么这么改：Debug构建长期带1个CS0108警告，用户要求清掉；隐藏是故意的，缺的只是`new`声明。
- 验证：MSBuild Debug一次通过、零警告零错误；UTF-8中文自查命中；逻辑零改动，不跑全量回归。

## V1.64.2 — 纠正三处过时注释+附图补到100%对应（2026-09-11）

- 改动范围：
  `Models/DeviceConfig.cs`的`MaxTestDurationSeconds`旧注“后续可扩展按配方”删掉，
  改为V1.59现实：配方StartTime优先、全局兜底、都为0=不限时长、启动瞬间定格；
  `Services/DeviceManager.cs`的V1.10历史块加“已被V1.59覆盖”标注（启动只开阀/配方时长/完成标PASS），
  防后人按旧注释改错；`Dialogs/StationSettingsForm.cs`的`GetStateText`补`Completed→已完成`分支
  （以前完成台误显示为空闲）+注释同步；`docs/问题确认清单.md`附图补老化中失压/通讯失联两分支、
  停止vs复位区别、关阀≠泄压、等于阈值算到位、定格语义，参数表加超时/失败次数/不限时长说明。
- 为什么这么改：用户指出“注释不准确不能一直错”；附图上次少画两条报警边+两句简化语
  （手动停止=回空闲/取走=回空闲）会误导操作员培训。
- 验证：MSBuild Debug一次通过（仅HomeLayoutEditorForm CS0108旧警告）；UTF-8中文自查命中；
  纯注释+文档改动，不跑全量回归（逻辑零改动，GetStateText多一支返回不影响编排）。

## V1.64.1 — 现场版行动清单（2026-09-11 下午，纯文档）

- `docs/现场业务预研Plan.md` 按"下午访谈能直接用"重写：删方法论/硬件表/推断长文/
  八步分步表/缺口全表/远程提纲/物料单/风险表（事实已并入必问清单的"不同答案改什么"）；
  只留三节——按对象组织的必问 10 题、真机验证 tick、当场填的《确认稿》模板
  （结论 11 项 + 工艺参数表 + 改造清单 + 签认栏），回来照单排期改造。
- 不碰代码，不跑回归（纯文档改动）。
- 现场版措辞去 AI 化：客户可见文档不出现 AI 字眼（"回来 AI 开工"→"排期施工"）。
- 现场版追加"业务串联逻辑示意图"（单台工位视角 ASCII 图，与 AgingSequencer/DeviceManager 实现逐条对过：双条件上电/15s 超时/边沿报警/风机跟随/完成标蓝/判定口径），先看图再问§一。

## V1.64 — dev 最高权限账号 + 深色入口收进关于（仅 dev）+ 两份现场文档精简（2026-09-11）

### 改动范围
- **dev 账号（`Services/UserManager.cs`）**：新增系统保留名 `dev`（归属 Administrator 角色，
  种子密码 dev123），走"用户权限→管理员"登录框输入即进，界面无提示（隐藏入口）。
  dev 可删改业务管理员（删/改名/重置密码）；普通管理员只能管操作员/技术员；
  dev 名注册/改名（大小写变体同样）一律回"该账号名不可用"；dev 自身不允许改名/删除。
  自愈：新装自动种子；老 Users.json 无 dev 加载时自动补上且不碰已存密码；
  手改文件保留"dev + 第一个业务管理员"。
- **登录框隐藏（`Dialogs/LoginForm.cs`）**：管理员登录下拉框不再列出 dev，记住登录不存/不回填 dev。
- **用户管理窗（`Dialogs/UserManagementForm.cs`）**：dev 登录时角色下拉多出"管理员"，
  可删改业务管理员；普通管理员的管理员组三处拦截保留（UserManager 里还有第二道）。
- **深色入口（`Views/MainForm(.cs/.Designer.cs)`）**：顶部独立"深色模式"按钮删除
  （菜单 5 列→4 列），切换项收进"关于"下拉、仅 dev 登录时可见；dev 登录后顶栏显示
  红色"最高权限(dev)"。
- **文档精简**：`docs/通讯接入.md` 删版本考古注与重复表述（寄存器/换算/坑点/排障原样保留，
  另修正 0x2000~0x2003 阀编号 Y000~Y077）；`docs/现场业务预研Plan.md` 标题去"待 Review"、
  §2/§3 现状列刷新到 V1.59+ 现实、§6 清单重排 P0（已实现项改为确认口径）、删除被头部
  表格取代的 §8。
- **测试**：`TestRunner` UserManager 新增 J 组 34 条（种子/隐藏登录/注册保护/删改矩阵/
  老文件自愈/手改保留规则），全量 766→800 绿。

### 为什么这么改
- 现场要一个能管管理员的最高权限，但不能让普通人从界面上发现入口：
  藏进管理员登录（无提示）+ 藏进关于下拉（按身份显隐），两处都是"知道才有"。
- 深色按钮放顶栏人人可见，与"隐藏"思路冲突，一并收进关于下拉只给 dev。
- 两份现场文档越长越没人看：实现状态分散在 §2/§3/§8 三处且互相打架（§2 现状列还停在
  V1.59 前），砍到"一处事实 + 行动清单"，现场才翻得动。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 + 800 回归；J 组 34 条全过，含老文件自愈与反向保留）。
- `winforms-ui-debug` harness 直启主窗：登录下拉无 dev；关于菜单 admin/未登录无深色项、
  dev 有；用户管理窗 dev 才有"管理员"角色；顶栏 dev 显示"最高权限(dev)"。
- 未给登录下拉/菜单显隐加 TestRunner 用例：纯 UI 接线，harness 反射即决定性验证
  （同 V1.63.2 约定）。

## V1.63.2 — 修通讯测试页空白：UIPage 改回 AddPage 挂接（2026-09-11）

### 改动范围
- **`Dialogs/CommunicationTestForm.Designer.cs`**：删掉手写的 `TabPage` 包裹
  （`tabPage1/tabPage2` 字段与全部相关行），负压/上电两个 `UIPage` 改回
  `tabControl.AddPage(page)` 挂接（SunnyUI 专用，内部建 TabPage + Dock=Fill +
  绑定 + Show()）；删掉 `Visible=false` 与 `TabPage=...` 绑定行；文件头注释补
  AddPage 红线。产品代码（`.cs`）一行未动。

### 为什么这么改
- V1.21 原用 `AddPage` 一直正常；8 月"优化布局"提交（a1cc599）改成手写
  `TabPage` 包裹 + `Controls.Add`，但漏掉了关键的 `Show()`，两页
  `Visible=false` 至今：72 个圆形灯按钮其实全建好了（harness 数出 89 控件/
  页），只是整条显示链不可见。底部按钮在页签之外、连接走共享连接，
  所以现场现象恰好是"页上没图标、但连接测试正常"。
- 寄存器/协议/业务逻辑无任何变化，`README`/`docs/通讯接入.md` 的功能描述
  依然准确，无需同步。

### 验证
- `winforms-ui-debug` harness 直启（Mock 连接）：修前 `pageVacuum.Visible=False`、
  `tabControl.GetPage(guid)=null`、首行像素 `darkBtn=0`；修后 `Visible=True`、
  双页 `GetPage` 均 OK、`darkBtn=52`，PrintWindow 截图 9×8 灯（Y000~Y107）全现，
  切到"载台上电测试"页同样显示。
- `build_and_test.ps1` 全绿（构建 + 冒烟 + 766 回归）。
- 未给 `TestRunner` 加用例：本 bug 是 Designer 接线问题（Visible 状态），
  构造即定、无逻辑分支，harness 反射 + 截图即决定性验证，硬塞文本断言只有
  脆弱没有价值。

## V1.63.1 — 现场前文档同步（2026-09-11）

### 改动范围
- **`docs/通讯接入.md`**：§4.1/§4.2 风机状态中文"程式启动"改"程式运行中"（V1.63 落下的文档尾巴）；
  §2.5/§5 排障补 V1.63 串口钳制说明（气压表+扫码枪 6 项越界回退 + `Debug` 日志明示）。
- **`docs/现场业务预研Plan.md`**：§2 现状列按 V1.59 更新（④双条件上电/⑥自动下电标完成/⑦判定口径/⑧整台重测），
  §8 逐项标注已完成/未做，避免拿旧表去现场问错话。
- **`README.md`**：§10 待完善细化（工位缓存已有 `StationSettingsCache`，差的是批号落盘+生产记录关联；破空挂 G2 确认点）。
- **skill 头**：`SKILL.md` 首行 246+ 改 766+，与正文覆盖表对齐。

### 为什么这么改
- 明天去现场，文档漂移比代码 bug 更误事：通讯接入写错文案会在联调时对不上号，Plan 旧表会把已实现的问成没实现。
  纯文档改动，不碰产品代码。

### 验证
- `rg` 全仓扫"程式启动"确认仅剩 CHANGELOG 历史条目与程序注释（按惯例不回改）；
  `build_and_test.ps1` 全绿（文档改动仍跑一遍兜底）。

## V1.63 — 三个 deferred 项落地（2026-09-10）

### 改动范围
- **工位温度改数字框（1B）**：`StationSettingsForm.txtTemp` 文本框改为 `nudTemp`
  （1 位小数/步进 0.5/范围 0~300，与配方管理窗 `nudLimitTemp` 对齐；位置尺寸不动，
  布局图仍然有效）。`ParseTemperature` 改为直读 `Value`（恒合法）；
  配方/缓存回填加钳制。非法输入从输入端消除，"非法存 0"不再可能。
- **加载钳制串口参数（2B）**：`SerialPortHelper` 新增 `ClampDataBits/ClampBaudRate/
  ClampTimeoutMs` 纯函数；`MainForm.LoadConfig` 对气压表/扫码枪两套
  波特率/数据位/串口超时共 6 项钳制 + `Debug` 警告（与 TotalInputs 纠错同模式）。
  手改配错不再表现为"连不上"误导，启动日志明写回退值。停止位/校验位下游
  自带兜底（default→1/None），无需处理；TCP/风机超时走各自重连语义，保持不动。
- **风机测试窗文案对齐（3A）**：`ProgramRunning` 显示由"程式启动"改"程式运行中"，
  与主窗体（V1.16.1 定版）一致；未知态保持 "--"（主窗的"已连接"偏 misleading，不跟）。
- **测试**：UiPureHelpers 同步（温度框断言/配方回填钳制/钳制矩阵）；风机中文断言更新。

### 为什么这么改
- V1.62 审查时 defer 的三项，用户拍板后落地。温度是"将来超温保护的地基"，
  现在把脏数据入口堵死；串口钳制把"配错→连不上误导"变成"配错→日志明示"。

### 验证
- `build_and_test.ps1` 全绿。

## V1.62 — 全仓测试补齐 + 修 8 个实锤 bug（2026-09-10）

### 改动范围
- **修高危：备用通道号越界静默失效**——文档写通道 0x00~0x1F、示例用 0x10/0x11，
  但执行侧 bit 恒 0~15：0x10+ 配了永远匹配不上（源）或掩码归零读写恒错（目标），
  且全程无报错。`IoOutputChannelRemap` 解析收紧到 0x00~0x0F 并明示 error；
  `ModbusTcpIoController.MapOutputChannel` 加非法目标兜底（保持原通道读写一致）；
  编辑弹窗微调框最大值同步 0x0F；README/通讯接入/App.config/设置窗文案与示例全改。
- **修采集防火墙两处**：读取器返回超长数组会先索引越界（越界检查在后）；
  上报 DeviceId 与轮询位置不一致会导致 IsAlarm 查错台状态、缓存按错键落盘。
  现循环取 `Min(长度,总数)` + id 不一致本轮跳过 + 缓存只收合法编号。
- **修快照恢复 null 台空引用**：`RecoverSession` 的 ConvertAll 未过滤 null（循环体有判空，
  ConvertAll 没有），脏快照直接 NRE。改为只收有效台编号。
- **修 CSV 回车断行**：`CsvEscape` 补 `\r` 包裹（串口/扫码字符串常带 `\r\n`）。
- **修配方 Id 撞号**：新增用 `Count+1`，删中间配方后会重号；改 `Max(Id)+1`。
- **修 Mock 三处与真实现分叉**：`MockFanController` 未连接启停恒 true（现返 false 不改状态）、
  从未 Connect 就重连成功（现 _config null 返 false）；`MockIoController.Connect(null)` 空引用（现拒绝）。
- **修工位时间 24h 截断**：`StationSettingsForm.SetTimeInputs/GetTimeText` 用 `Hours` 分量，
  25 小时回填/显示成 1；改 `TotalHours` 与 `RecipeManagerForm` 对齐。
- **修串口识别大小写**：CH340 描述匹配改为忽略大小写，并抽 `IsCh340Device` 纯函数。
- **判定与换算收拢为纯函数**（家规落地）：`AgingSequencer.IsPressureOutOfRange`（两处私有判定转调）、
  `ModbusRtuBarometerReader.ConvertRawToPressureKPa/ConvertThresholdToRegister`、
  `FanControllerClient.ParseFanRegisters`（三处转调，行为逐字一致）。
- **卫生**：5 个状态清理点同步把阈值定格清回全局；IsAlarm 误导注释修正。
- **测试**：回归 355→759 断言（+12 模块：IoMapBuilder/MockDevices/StationCache/ModelDefaults/
  SettingsValidate/ScannerParse/ModbusConvert/FanParse/StationTime/HistoryCsv/UiPureHelpers/
  DeviceManagerExtended，含集成 E1~E30 扩展场景）；harness 编译加 SunnyUI 引用；
  skill 覆盖表与踩坑清单同步（+3 条）。

### 为什么这么改
- 用户要求全面审查、绝对稳定：四个审计方向过完，纯逻辑能测的全测，不能测的（真串口/
  真设备/UI 弹窗/10s 时间窗过期分支）明确列边界。修的全是"静默错"类别——不抛异常但
  行为错（通道配了不生效、CSV 错位丢行、Id 撞号），单靠现场联调很难发现。

### 验证
- `build_and_test.ps1` 全绿（构建 + 冒烟 18s + 759 断言）；中途 4 个新用例失败定位到
  3 处用例写法问题 + 1 处场景串扰（E30 留下的配方污染 E23），修用例后全绿，
  产品代码零回退。

## V1.61 — 负压阈值默认改 -5kPa（2026-09-10）

### 改动范围
- 项目从未上线，-95kPa 系早期随意填的值，全仓统一改 -5kPa，只留两处不动：
  `app.manifest` 的 Windows 系统 GUID（含 95bb，非阈值、改不得）、`CHANGELOG` 历史条目（记录当时代码真实状态，回改即失真）。
- 功能默认值：公共参数窗 `nudThreshold`（`CommonParameterForm.Designer.cs`）、`App.config` 的
  `AlarmPressureThresholdKPa`、`DeviceConfig` 同名属性、`MockBarometerReader` 模拟两档
  （良好 -6~-10kPa / 较差 0~-4kPa，保持"良好低于阈值、较差高于阈值"）。
- 注释示例同步：`StationInfo` 吸附举例、`ModbusRtuBarometerReader` 三处小数位换算举例
  （-5 写错成寄存器 -5→仪表显示 -0.5，差 10 倍逻辑不变）、各接口参数示例。
- 集成测试夹具等比镜像：全局 -95→-5，配方 R1 -60→-3、压力 -70→-4（仍满足"配方下到位、全局下越限"，
  配方优先断言继续有效），R2 -95→-5、压力 -96→-6；`TestRunner` 夹具配方名同步。
- 文档同步：`README` 三处、`docs/通讯接入.md`（含阈值换算示例更正 -5.0→0xFFCE）、
  预研 Plan 能力现状行 + 1.2 节推断重写（旧"接近极限真空→强吸附"推断系基于随意值，已注明作废，治具/气密用途仍待现场确认）。

### 为什么这么改
- 现场工艺按 -5kPa 判定：新装机/配置丢失回退时软阈值与设备阈值双双偏严，Mock 演示也会因区间错位频繁误报警。
  没上线就没有历史包袱，一次改干净比留两套值让后人猜要省心得多。

### 验证
- 回归补 2 条（`DeviceConfig` 默认阈值 -5kPa + 默认报警方向）；`build_and_test.ps1` 全绿。

## V1.60.3 — 深色下电/真空关改深灰底白字（2026-09-07）

### 改动范围
- 工位面板"下电/真空关"块：深色下底色改 `DimGray`、文字改白色（参考主窗体停止/
  复位按钮，跟各窗"取消"按钮同款）；浅色仍用配置灰底（默认 LightGray）黑字。
- `WorkstationGridView.GetOffBlockThemeColors` 纯函数（深/浅各一套，可回归断言）；
  `GridItem` 新增 `CarrierPower`/`VacuumOpen` 开关记忆，切主题时 `RefreshOffBlockColors`
  当场重算全部块色（不等下一轮 1s 采集），`Configure` 初始化同样按当前主题走。
- 公共参数窗"保存设置"按钮：深色下 `DimGray` 底白字（`CommonParameterForm.ApplyTheme`，
  纯函数 `GetSaveButtonThemeColors` 可断言；浅色保持原生默认样式不动）。
- 主页区域调整窗预览画布：深色下纯黑底（`HomeLayoutEditorForm.ApplyTheme`，
  纯函数 `GetPreviewBackColor` 可断言；各区域色块自带浅底+块内文字，黑底安全）。
- 版本说明：`MessageBox` 换成自定义窗体（`MainForm.BuildVersionInfoDialog`），
  文本框跟主题走深、"确定"按钮深色 `DimGray` 底白字；内容与旧版一致。

### 为什么这么改
- 浅灰底（211）在深面板上太跳，用户指定参考停止按钮改深；开块（绿）/故障（红）等
  饱和语义色深浅两边都清晰，不动。系统 MessageBox 跟不了主题，只能换自定义窗。

### 验证
- 回归补 6 条（关块/保存钮/预览底深浅配色断言）；`build_and_test.ps1` 全绿；
  深色网格离屏渲染下电/真空关=105,105,105，公共参数/布局预览/版本说明三窗截图目检。

## V1.60.1 — 深色下停止/复位两按钮改深灰底白字（2026-09-07）

### 改动范围
- 主窗体"停止运行（选中台）/报警复位（选中台）"两按钮：深色模式下底色改
  `DimGray`、文字改白色（跟登录窗/改密窗"取消"按钮同款）；浅色下保持系统默认灰底黑字不变。
- 配色决策抽成 `MainForm.GetOperationButtonThemeColors(bool, out, out)` 纯函数，
  启动与主题切换后由 `ApplyOperationButtonsTheme()` 应用（切换入口只有主题按钮一处）。

### 为什么这么改
- 它俩浅色是"无语义的默认灰"，深色下黑字在深界面里偏弱；其余绿/蓝/红按钮本身就是
  语义色、深浅两边都清晰，所以只动它俩（用户指定）。

### 验证
- 回归补 2 条（深/浅配色断言）；`build_and_test.ps1` 全绿；深色主窗体截图目检 + 按钮底像素采样。

## V1.60 — 全界面深色/浅色主题切换（2026-09-07）

### 改动范围
- 新增 `Services/ThemeManager.cs`（静态主题服务）：App.config 存 `AppTheme`（Light/Dark，
  大小写兼容、写错兜底浅色）；`Toggle()` 切换 + 保存；`ApplyTo(窗体)` 递归着色；
  `ApplyToAllOpenForms()` 切换时全刷已打开窗体（含非模态通讯测试/送风机测试）。
- 主窗体菜单栏 4 列→5 列，"关于"右侧新增"深色模式"按钮（绿底白字与其余菜单一致；
  文字永远表示下一次点击的目标：浅色下显示"深色模式"，深色下显示"浅色模式"）。
- `Views/WorkstationGridView.cs` 新增 `SetDarkMode(bool)`：面板底/值框/文字/边框/
  行选按钮走深色档，上电绿/故障红/繁忙黄等语义状态色两边不动；切主题重算全部面板底。
- 全部子窗体打开前 `ApplyTo`（主窗体 13 处 + 录入批号→ID绑定/设置→布局编辑器/
  用户管理小窗/设置窗两个编辑弹窗/通讯测试映射提示窗）；下拉弹出窗与"连接中"提示窗同理。
- App.config 新增 `AppTheme=Light`（默认浅色，跟现行界面一致；设置窗保存只动已知 key，
  主题值不会被洗掉，已验证保存路径）。

### 为什么这么改
- 现场暗光车间/夜班长时间盯屏，白色界面刺眼易疲劳；深色模式是通用诉求，一次做全
  （主窗体 + 14 个子窗/弹窗 + 自绘画布），不留"一半深一半浅"的半成品。
- 着色用"双向映射表 + 语义色保留"而不用"快照恢复"：运行时状态色（通讯红/绿、
  权限红/蓝/绿、按钮绿/蓝/红/灰）两边都不在表里，切来切去永远不动；
  按钮一律不动（全是业务语义色）；自绘圆形灯/布局预览画布跳过（自绘，不管硬改坏事）。

### 验证
- 回归新增 `ThemeManager` 模块 30 条（Parse/映射往返/内存切换/整树着色冒烟），全量 345 绿；
- winforms-ui-debug 探针：菜单 5 列 + 按钮列位断言、登录/设置窗深色截图、网格离屏渲染
  像素采样（面板底 45,45,48 / 值框 37,37,38 / 行选 62,62,66），THEME-PROBE ALL PASS；
- 全量 `build_and_test.ps1` 通过（含真机冒烟）。

## V1.59.2 — 项目内 winforms-ui-debug skill 并入全局版本（2026-09-05）

### 改动范围
- 删除 `.opencode/skills/winforms-ui-debug/`（内容已合并进全局技能 `winforms-ui-debug`，
  含本项目方法论底稿与血泪 1〜12）；
  `AGENTS.md` 与 `agingtest-regression/SKILL.md` 中的 skill 引用改指全局版本。
- **为什么这么改**：四项目（AgingTestSystem/CommandCenter/HuaJiVision/Kaleidoscope）
  的 UI 调试 skill 合并为同一个全局版本，防分叉；本项目构建命令与对照窗体已收录进
  全局 skill 附录 A 项目档案。
- 验证：全局 skill 复用，无代码改动。
- 附带机制：AGENTS 加"改构建输出同步改全局 skill 附录 A"一行（连同 skill 内§十二/AGENTS 保鲜约定，三处互为备份，防表漂移）。

## V1.59.1 — 主界面操作区精简：删除 3 个冗余按钮（2026-09-05）

### 改动范围
- 删除右侧"操作"区三个按钮：送风机定值启动（btnTemperatureControl）、
  送风机定值停止（btnFanStop）、开启真空（btnVacuum），含 Designer 声明/布局与
  MainForm.cs 三个 Click 事件处理方法；剩余 6 按钮按业务流程顺序（选配方→录批号→
  启动→停止→复位→急停）自上而下重排。
- `DeviceManager.StartFan/StopFan` 保留（自动生命周期 `UpdateFanLifecycle` 仍在用）。

### 为什么这么改
- 对照 docs/现场业务预研Plan.md 行业通识八步流程 + V1.59 自动化闭环梳理操作入口：
  - **送风机手动启停**：送风机生命周期已全自动（任一在测保持运行、全停才停机），
    手动启动重复；手动停止在测试期间会被采集循环立即重启（按钮实际无效），
    反而误导操作员以为能停风机；
  - **开启真空**：V1.59 三阶段状态机下，启动运行已自动开阀；手动"只开阀不进测试态"
    会造成阀已开但无计时/无监控/不报警的危险游离态。现场单点点动调试用
    "关于→通讯测试(IO)"即可，不需要主界面常驻入口。
- 保留的 6 个按钮完整覆盖八步流程：批量设置配方(③)、录入批号(②)、启动运行(④)、
  停止运行(⑥人工中止)、报警复位(⑧异常处置)、全部停止(⑧急停)。

### 优化点
- 操作区从 9 按钮减至 6 按钮，排列顺序即操作流程顺序，新操作员按顺序点即完成标准作业；
- 消除"手动开阀游离态"与"风机停了又自动开"两类现场困惑点；
- 维护/联调入口不变：IO 点动在"通讯测试(IO)"、风机维护在"送风机测试"窗口。

## V1.59 — 业务串联完善：三阶段老化状态机 + PASS/FAIL 结果判定 + 断电恢复（2026-08-26）

### 改动范围
- **时序安全改造（落实"未吸附固定不通电"）**：`StartTesting` 不再"开阀+载台上电"
  同时下发，改为启动只开真空阀；载台上电由采集循环在「真空压力到位 且 配方延时
  开启到」两者满足时补发。真空建立失败（`VacuumConfirmTimeoutMs` 宽限内压力始终
  不到位）则报警切断——该台全程不会带电。旧实现与 DeviceConfig 注释里的安全意图
  自相矛盾，本次修正。
- **配方参数接入编排（原来只用于显示）**：
  - 老化时长 = 工位配方"启动时间 StartTime"，未绑定/为 0 回退全局
    `MaxTestDurationSeconds`（旧版只用全局值且默认 0=不限时长，"到时完成"实际不生效）；
  - 上电前置等待 = 配方"延时开启 DelayTime"；
  - 真空到位判定/报警阈值 = 配方负压值 `NegativePressure` 优先（经工位设置/
    批量设配方窗口下发），未配置回退全局 -95kPa；
  - 全部参数在启动瞬间**定格**进本次任务，中途改配方不影响进行中的测试。
- **三阶段状态机**：新增 `AgingPhase(None/Vacuuming/Aging)` 子阶段与
  `Services/AgingSequencer.cs` 纯函数决策器（ShouldPowerOn / ShouldComplete /
  IsVacuumBuildFailed），DeviceManager 只负责执行 IO 与日志，逻辑与副作用分离。
- **完成语义与结果判定**：
  - 到时自动下电关阀 → 新状态 `DeviceStatus.Completed`（已完成·待取料，
    面板皇家蓝状态块+淡钢蓝背景，颜色可在 PanelLayout.json 覆盖）→ 日志记
    "完成·待取料(PASS)"；
  - 报警按责任分类：压力越限/真空建立失败/DI 触点=产品相关记 FAIL；
    气压表通讯失联=设备异常（标 Fault 但不判产品不合格，不拉低直通率）；
  - 手动停止=中止（回空闲、不计判定）；人工复位或重新扫码绑定后回空闲
    （扫码重绑自动清完成态，流水作业少一步操作）；
  - PASS/FAIL/设备异常标记随采集周期延续显示（修复"新数据覆盖缓存丢标记"问题），
    直到复位清除。
- **断电恢复（TestSession.json）**：有在测任务期间把定格参数快照持久化（新增
  `Services/TestSessionStore.cs` + `Models/TestSession.cs`，已 gitignore）；
  重启后弹窗询问——恢复=按快照原参数**整台重测**（断电期间产品状态未知，
  续跑无质量意义），放弃=安全关闭涉及工位的阀与电源并删快照。急停直接清快照；
  正常退出保留（耦合器 DO 保持态，物理上测试还在跑）。
- **UI**：主界面启动确认框文案按新时序重写；"报警复位"按钮升级为兼容完成态的
  "复位"（确认取件）；启动完成后自动检查待恢复任务并询问。
- **回归测试**：TestRunner 新增 4 个模块共 69 条断言（315 条全绿）：AgingSequencer
  边界族、TestSessionStore 往返/损坏容错/Clear 幂等、Completed/LastTestResult/
  RecipeNegativePressure 序列化与 Clone、**DeviceManager 端到端集成测试**（新增
  `tests/DeviceManagerIntegrationTests.cs`，Fake 气压表+Fake IO 经依赖注入构造驱动
  真实状态机，30ms 采集秒级跑完"启动→抽真空→上电→完成/报警→恢复"全生命周期）。
- **集成测试抓出并修复 2 个真实缺陷**：
  1. `IsAlarm` 调 `IsVacuumBuildFailed` 时把"是否越限"当"是否到位"传入（语义相反），
     导致真空建立超时**永不报警**——产品会卡在抽真空阶段且载台永不上电、也不提示；
     （单测用正确语义字面量无法暴露，端到端一跑即现。）
  2. "完成/报警轮"的广播数据在状态分支时还是旧状态，本轮末尾批量写缓存会把刚写入
     缓存的 Completed/Fault/PASS/FAIL 冲掉——面板"已完成""故障"闪一帧即逝、结果
     标记丢失（V1.10 以来的既有瑕疵）。修法：动作执行后同步修正本轮广播对象，
     且非测试台延续 Fault 显示直到复位。
- DeviceManager 新增依赖注入构造函数（生产入口行为不变），为编排层可测性开放。

### 为什么这么改
- 出差前按行业通识把老化业务闭环补齐（对应《docs/现场业务预研Plan.md》缺口
  G3/G4/G5/G6/G11），现场只需验证与微调，不再从零确认流程。

### 验证
- `build_and_test.ps1` 全绿：构建通过 → 冒烟存活 → 回归 PASS=315 FAIL=0
  （含 DeviceManager 端到端集成测试 34 条）。

## V1.58.23 — 测试体系落地：新增项目专属测试验证技能 agingtest-regression（冒烟 + 246 条回归用例）（2026-08-25）

### 改动范围
- 新增 `.opencode/skills/agingtest-regression/` 项目专属最终测试验证技能：
  - `scripts/build_and_test.ps1`：一键流水线"构建 → 真机冒烟 → 全量回归"，退出码区分阶段
    （1=构建失败 / 2=冒烟失败 / 3=回归失败）；
  - `scripts/smoke_test.ps1`：真机冒烟——启动 bin\Debug 的 exe，轮询存活 18 秒
    （设备连接超时导致真实启动需 10~15s）判定未崩溃，输出 CPU/内存并正常关闭；
  - `scripts/run_unit_tests.ps1`：把构建产物拷到 `%TEMP%\opencode\agingtest-run` 隔离
    run 目录（清掉运行时 json），csc 编译 harness 后运行，退出码透传；
  - `tests/TestRunner.cs`：自研 Check/CheckThrows/Module 断言框架 + **246 条断言**，
    覆盖 11 个模块：PasswordHasher（PBKDF2 格式/盐随机/损坏串静默）、UserManager
    （登录边界/账号管理保底/改密链/权限矩阵/记住登录/损坏回退重建/缺角色补齐/双管理员防呆）、
    SettingsForm 配置归一化（StopBits/Parity 反射测私有方法，含中文与非法值兜底）、
    IoOutputChannelRemap（脏输入逐项跳过汇总）、ParseFanIpCandidates、RecipeStorage 往返容错、
    TestEventLogger（CsvEscape/表头/字段格式）、AppLogFileWriter（UTF-8/8 线程并发一条不少）、
    PanelLayoutConfig（默认基准坐标/ResolveAnchors 幂等零漂移/宽高锚定联动推导/SaveDefault 重载零差异）、
    HomeLayoutConfig、模型 JSON 往返与 Clone 深拷贝；
  - `SKILL.md`：用法、覆盖范围表、加用例步骤与 10 条踩坑清单。
- 明确覆盖边界（SKILL.md 写明）：真串口/真设备通讯与 UI 弹窗分支不在自动化范围，
  像素级渲染走 winforms-ui-debug 技能。

### 为什么这么改
- 此前项目无任何可重复执行的自动化测试，验证只靠"构建通过 + 手工点界面"，回归成本高、
  无法保证"绝对稳定"的交付要求；
- 把冒烟与用例沉淀成脚本+技能后，每次改动一键验证全绿才交付，且新用例有强制沉淀位置，
  测试资产可持续积累而不是散落在临时目录里。

### 验证过程中发现的"bug"均定性为用例自身设计错误并已修正（产品代码零改动）
- UserManager 用例身份串扰（Login 成功顶掉 CurrentUser 身份 / 实例内存快照不同步需 new 新实例）；
- CsvEscape 期望字符串少写一个翻倍引号；CSV 可选字段全空行尾应为 ",,"；
- AppLog 文件读取须 FileShare.ReadWrite（产品 StreamWriter 常驻句柄是设计行为）；
- 右对齐锚定期望值算错（正确公式 X = 目标右缘 − 自身宽）。以上全部沉淀进 SKILL.md 踩坑清单。

### 配套约定（写入 AGENTS.md）
- 改完代码必须跑 build_and_test.ps1 全绿才能交付；修 bug 必先加复现用例（红→修→绿）；
  新用例/冒烟一律回流 agingtest-regression 技能目录，禁止散落别处。

## V1.58.22 — 用户密码哈希存储：新增 PasswordHasher（PBKDF2），Users.json 不再明文（2026-08-10）

### 改动范围
- 新增 `Services/PasswordHasher.cs`：静态密码哈希工具（PBKDF2-HMAC-SHA256，.NET Framework
  自带 `Rfc2898DeriveBytes`，无第三方依赖）。
  - 存储格式 `PBKDF2$迭代次数$盐(Base64)$哈希(Base64)`，盐（16 字节随机）与迭代次数
    （10 万次）随哈希自描述保存，同一密码每次哈希结果不同；
  - `Verify` 恒定时间比较（`FixedTimeEquals`）；项目未上线、无旧版明文，存储串非哈希格式一律判失败。
- `Services/UserManager.cs`：
  - 登录 `Login`、修改密码 `ChangeOwnPassword`（验证旧密码 + "新旧相同"判断）、管理员改密
    `UpdatePassword`、新增账号 `AddAccount`、默认/兜底账号全部改为走哈希（`Hash` 写入、`Verify` 比对）。
- `Models/UserAccount.cs`：`Password` 字段注释改为"PBKDF2 哈希字符串，非明文"。

### 为什么这么改
- 此前 Users.json 存明文密码，文件一旦泄露所有账号密码直接暴露，且复制给他人即可登录。
- 裸哈希（MD5/SHA1/SHA256）对 `123456` 这类弱密码可被彩虹表/字典秒破；PBKDF2 用随机盐 +
  10 万次迭代把暴力破解成本拉高到不可接受，是 .NET Framework 下的标准做法。

### 优化点
- "记住密码"功能（RememberedLogin.json）必须能回填明文去填充登录框，仍用 Base64 可逆编码，
  与 Users.json 的不可逆哈希是两条独立路径（该文件本就 gitignore、仅存本机）。
- 迭代次数作为哈希字符串的明文段保存，未来想提升强度只需改常量，旧密码仍可验证。
- 未上线、无需新旧兼容：代码不含明文迁移/回退分支，逻辑更简。

### 验证
- 构建通过（仅既存无关 warning CS0108）。
- 独立 harness 单测 ALL PASS：哈希不可逆、盐随机（同密码两次结果不同）、对错密码判定、
  非哈希格式存储串一律判定失败、损坏哈希串静默失败、中文/特殊字符密码。
- 集成单测 ALL PASS：新目录实例化 UserManager 生成哈希版 Users.json（`PBKDF2$`、无明文）；
  登录正确密码成功、错误密码失败；新增账号也存哈希。
- 冒烟测试（真实 exe）：启动约 10~15s（设备连接超时所致）后生成哈希版 Users.json。

## V1.58.21 — 主窗体操作日志持久化：新增 AppLogFileWriter（2026-08-10）

### 改动范围
- 新增 `Services/AppLogFileWriter.cs`：静态类，把主窗体 UI 日志（MainForm.WriteLog 输出的所有消息：
  设备启动失败/连接状态/扫码/温度告警/行全选/设置变更等）追加写入本地文件。
  - 目录：程序运行目录\Logs\；文件名：`AppLog_yyyyMMdd.log`（每天一个文件，跨天自动切换）；
  - 格式：与 UI 文本框逐行一致（`[时间戳] 消息`），UTF-8 编码；
  - 线程安全：`lock` 串行化多线程写；缓存 StreamWriter 复用、每次写入后立即 `Flush` 落盘
    （程序崩溃/断电不丢已写日志）；写失败静默不影响主流程。
- `Views/MainForm.cs` `WriteLog`：追加调用 `AppLogFileWriter.Write(logLine)`，替换原 TODO 预留点位。
- `AgingTestSystem.csproj`：新增 `<Compile Include="Services\AppLogFileWriter.cs" />`。

### 为什么这么改
- 此前 UI 日志只写 `txtLog` 文本框（纯内存），重启即丢失；设备启动失败、连接异常、扫码、告警等
  操作记录无法追溯。
- 测试事件日志（TestEventLogger → Logs\TestLog_*.csv）原本就持久化，操作日志补齐后 Logs 目录
  成为完整的本地日志落点（结构化的测试事件 CSV + 自由文本的操作日志），与"历史记录查询窗体"
  各司其职。

### 验证
- 构建通过（仅既存无关 warning CS0108）。
- 冒烟测试：启动 exe → 生成 `Logs\AppLog_20260810.log`，内容含"气压表连接失败 / IO 连接失败"等
  启动日志，UTF-8 带 BOM、中文读取正常。
- 日志写失败静默（catch），不影响主流程。

## V1.58.20 — 工位面板内容居中 + 选中框与空闲块间距加大（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs`（默认布局，锚定自动联动，只改 3 个边距值）：
  - **内容水平居中**：编号/标签列 `LeftMargin` 3→9（左留白 9）、设置按钮 `RightMargin` 17→9（右留白 222-213=9），
    左右对称 → 面板内内容整体居中。中间元素全走锚定自动联动：空闲/真空关右缘 213、SN/配方右缘 213、
    压力框双端定宽 85（右缘 150 与真空关左缘 153 留 3px）、下电左缘对齐压力框、延时两框左缘对齐 SN、
    "真空压力"标签右缘贴压力框左缘（65-56=9）。
  - **选中框上移**：`TopMargin` 4→2（Y=2），底缘 25 与工作状态块"空闲"上缘 29 的垂直间隔 2px→4px。
  - 各字段注释同步最终坐标（153/65/9 等）。
- `Views/WorkstationGridView.cs`：头部 ASCII 图标注与"标注说明"段更新为 V1.58.20 居中布局坐标。
- `bin/Debug/PanelLayout.json`：由 `SaveDefault()` 重新生成（完整锚定字段 + 居中坐标），覆盖现场旧版
  240 宽无锚定 json。

### 为什么这么改
- 现场界面内容偏左（标签贴左 3px、设置按钮右缘 205、右侧留白 17px），左右留白不一致观感差。
- 选中框右上角与下方"空闲"块仅相距 2px，视觉拥挤。

### 优化点
- 居中不写死坐标：左边界（编号/标签 LeftMargin=9）与右边界（设置按钮 RightMargin=9）对称锚定，
  以后改 `PanelInnerWidth` 左右各留 9px 自动保持居中。
- 现场 json 从落后多个版本的旧格式升级为 V1.58.19 完整锚定格式（垂直链/双端锚定全部生效）。

### 验证
- 构建通过（仅既存无关 warning CS0108）。
- harness 解析校验 PASS：左留白 9 = 右留白 9（设置按钮右缘 213）；选中框 Y=2、底缘 25、空闲块上缘 29、间隔 4px。
- 像素级验证（144DPI 离屏渲染）PASS：设置按钮右缘物理 x=322、右留白物理 14px（=9 逻辑）；选中框与空闲块绿底间隔物理 9px。
- 冒烟测试进程存活。

## V1.58.19 — 垂直锚定（自下而上链，只声明关系、布局零变化）：设置按钮下缘锚定面板 + 下排元素以基准间距叠加 + 延时两行居中（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs`：
  - `ElementRect` 新增 4 个垂直锚定字段（可空，兼容旧配置）：
    - `BottomMargin`：下缘距面板下缘 → Y = 面板高 - BottomMargin - 高（设置按钮设 10，保持原 Y=145）。
    - `BottomToTopAlignTo` + `BottomToTopGap`：下缘位于目标元素上边缘上方 Gap 处 → Y = 目标.Y - 自身高 - Gap（Gap=0 才紧贴；取当前实际空隙即可保持布局不变，构成自下而上垂直链）。
    - `VerticalCenterAlignTo` + `CenterOffsetY`：垂直居中对齐目标，可加偏移（正下负上）用于对称分布。
    - `RightToLeftGap`：右缘与目标左缘的间隙 px（配合双端锚定/单独 RightToLeftAlignTo，默认 0 紧贴）。
  - `ElementPoint`（标签）新增 `VerticalCenterAlignTo` + `VerticalCenterOffset`：文字垂直居中对齐目标框，用新增 `LabelTextHeight`（默认 12，依赖 9pt 微软雅黑字体）算文字高。
  - `ResolveRight` 支持 `BottomMargin`；`AlignSelf` 支持 `BottomToTopAlignTo`（含 Gap）/`VerticalCenterAlignTo`/`RightToLeftGap`；`ResolveLabel` 支持标签垂直居中。
  - `ResolveElementAlign` 重排为"垂直链优先"：设置按钮 → 配方 → SN → 真空关/压力框 → 空闲/下电 → 延时两行。
  - 类头锚定总览改写为"横纵双向链"，并强调**核心原则：锚定只改声明、不改位置**（间距/边距取当前实际空隙，解析结果与 V1.58.18 完全一致）。
- 默认布局：**坐标全部与 V1.58.18 相同，未移动任何元素**，只补锚定声明：
  - 设置按钮 (145,145)：BottomMargin=10（下缘 195 距面板底 10px）。
  - 配方框 (57,118)：下缘以设置按钮上缘为基准、BottomToTopGap=6。
  - SN 框 (57,93)：下缘以配方框上缘为基准、BottomToTopGap=4。
  - 真空关/真空压力框 (145,67)/(57,67)：下缘以 SN 框上缘为基准、BottomToTopGap=5；**真空压力框补
    RightToLeftGap=3 恢复 V1.58.9 的 3px 间隙**（V1.58.15 双端锚定把宽算成 88 紧贴真空关左缘，现改回 85、
    右缘 142 与真空关左 145 留 3px）。
  - 延时开启/到达值框 (57,147)/(57,172)：以设置按钮中心为基准，CenterOffsetY=-12/+13 对称分布（因整数除法截断 0.5px，两偏移相差 1 才与手工坐标完全一致）。
  - 五标签 Y=70/96/121/150/175 不变：以各自框中心为基准、VerticalCenterOffset=-1。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与坐标标注更新为"V1.58.19 加锚定后坐标不变"，V1.58.19 说明段落改写。
- `bin/Debug/PanelLayout.json`：同步全部新字段，坐标保持 V1.58.18 值。

### 为什么这么改
- 之前 Y 方向仍是一堆绝对坐标（V1.58.6~1.58.9 手工对齐），改面板高度要逐行重算。
- 现在用"以某元素为基准 + 间距"声明垂直关系：设置按钮锚定面板下缘（BottomMargin），配方/SN/真空关/压力逐级锚定上一级上缘（Gap 保留原空隙），延时两行锚定按钮中心——**当前界面零变化**，但改 `PanelInnerHeight` 时整条纵链按各自间距自动联动（实测 205→215 全部 +10 下移，间距恒定）。
- 延时两行从"手工 Y=147/172"改为"以设置按钮中心对称分布"，以后调按钮位置两行自动跟随居中。

### 验证
- 构建通过（仅既存无关 warning CS0108）。
- harness 解析校验：全部矩形/标签坐标与 de19706（V1.58.18）基准**逐项相等**（Y=67/93/118/147/172/145、标签 70/96/121/150/175）；联动测试 PanelInnerHeight 205→215 纵链全链 +10 同步、间距不变。
- 冒烟测试通过。

### 现场升级提示
- **现场若已有旧版 PanelLayout.json**：其中没有 BottomMargin/BottomToTopGap 等新字段（反序列化为 null）→ 垂直锚定不生效（但布局照旧，无副作用）。需同步本版本 json 或删除该文件让程序重新导出默认配置（见 V1.51 起 `LoadOrDefault` 回退逻辑）。

## V1.58.18 — 锚定机制文档补全（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs` 类头注释：新增**【锚定机制总览】**大段——锚定字段总表（ElementRect 6 项 + ElementPoint 5 项）、三步解析流程（ResolveRight→ResolveElementAlign→ResolveLabelAnchors）与依赖顺序铁律、当前完整锚定依赖链（View 右缘→设置按钮→右对齐组→压力框→下电→标签列）、调整指南、注意事项/常见坑（标签 Width 依赖字体、字段互斥、json 与代码默认一致、Y 方向底部锚定待补等）。
- `Views/WorkstationGridView.cs` 头部注释：补充锚定机制指引（字段摘要 + 指引到 PanelLayoutConfig 类头总览）。
- `AGENTS.md`：新增"自绘控件坐标一律用锚定，禁止孤岛绝对坐标"约定（含字段清单、三步解析铁律、改坐标前必读指引），供后续 AI 自动遵守。

### 为什么这么改
- 锚定机制经 V1.58.13~1.58.17 连续演进已较复杂（6+5 个锚定字段、三步解析、链式依赖），代码注释分散在各字段/方法里，缺一份"总览级"说明，后续维护（含 AI 改布局）极易顺序错/字段配错导致错位且难查。
- 按项目"注释要详细到小白能看懂 + 新约定沉淀 AGENTS.md"规范，把机制集中成可读文档。

### 验证
- 纯文档改动，构建通过，无逻辑变更。

## V1.58.17 — 边缘锚定补齐：编号左上、选中框右上、延时值框左缘（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs`：
  - `ElementRect` 新增 `TopMargin`（Y=距面板上缘距离，配合 RightMargin 构成右上角锚定）；`ElementPoint` 新增 `LeftMargin`/`TopMargin`（左上角锚定，如编号）。
  - `ResolveRight` 扩展处理 `TopMargin`；`ResolveLabel` 增加 `LeftMargin`/`TopMargin` 解析（先边缘锚定，再被 RightToLeftAlignTo/LeftAlignTo 覆盖），`ResolveLabelAnchors` 纳入编号。
  - 锚定关系：编号 `TitlePosition` 加 `LeftMargin=3`+`TopMargin=4`；选中框加 `TopMargin=4`（配 RightMargin=5）；延时开启/到达值框补 `LeftAlignTo="SNValue"`（此前完全未锚定，值框列移动时不跟随）。
- `bin/Debug/PanelLayout.json`：同步字段。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与说明同步。

### 为什么这么改
- 用户要求编号锚定 View 左/上边缘、选中框锚定 View 右/上边缘，并全面检查是否所有控件都已锚定、能随 View 尺寸自适应。
- 全量盘点：X 方向仅"延时开启/到达值框"未锚定（已补）；Y 方向此前全部元素固定 Y。本次补齐编号/选中框边缘锚定，使左上角与右上角元素在面板尺寸变化时保持相对位置。

### 验证
- harness 自检：编号 X=3/Y=4（左上）✓；选中框右缘=面板宽-5、Y=4（右上）✓；延时框左缘==SN 左缘 ✓；面板宽 260 时设置按钮右=243、选中框右=255、空闲/SN 右=243、编号 X 仍 3、延时框左缘跟随 SN、压力框右缘=真空关左缘 ✓。
- 构建通过，冒烟测试进程存活。

> 遗留：中部/底部元素（设置按钮 Y=145、延时到达 Y=172 等）Y 仍为固定坐标，未做底部锚定；面板高(205)当前固定无需处理。若日后需面板高可调，再补 `BottomMargin`（设置按钮/延时到达锚下缘 + 延时两行保持垂直居中）。

## V1.58.16 — 标签锚定："真空压力"右缘贴压力框、其余标签左缘对齐它（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs`：
  - `ElementPoint` 新增 `Width`（标签文字固定宽，配合右缘锚定）、`RightToLeftAlignTo`（右缘贴合目标左缘）、`LeftAlignTo`（左缘对齐目标）。
  - `ResolveAnchors` 增加第三步 `ResolveLabelAnchors()`；新增 `GetAnchorX`（矩形/标签统一取左缘 X）、`GetLabelByName`（标签名映射）。
  - 锚定关系：`LabelPressurePosition` 设 `Width=56` + `RightToLeftAlignTo="PressureValue"`（右缘贴压力框左缘，X=57-56=1）；`LabelSnPosition`/`LabelRecipePosition`/`LabelDelayStartPosition`/`LabelDelayArrivePosition` 设 `LeftAlignTo="LabelPressure"`（左缘对齐"真空压力"标签）。
- `bin/Debug/PanelLayout.json`：同步标签锚定字段。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与说明同步。

### 为什么这么改
- 用户要求：真空压力名称右边缘锚定真空压力显示框左边缘（名称文字宽固定）；SN/配方/延时开启/延时到达名称左边缘对齐"真空压力"名称左边缘。
- 这样压力框左缘（双端锚定自 SN/真空关）一旦变化，真空压力标签自动右缘贴齐，其余标签左缘自动跟随，标签列与值框列始终对齐。

### 验证
- harness：真空压力标签右缘==压力框左缘、其余四标签左缘==真空压力标签左缘，全 True；压力框左缘变化时标签自动跟随（X=75-56=19）✓。
- 构建通过，冒烟测试进程存活。

> 提示：LabelPressurePosition.Width=56 依赖字体（微软雅黑 9pt），若改字体需同步该值。

## V1.58.15 — 双端锚定：真空压力框两端跟随、下电左缘对齐压力框（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs`：
  - `ElementRect` 新增 `LeftAlignTo`（左缘对齐目标左缘）、`RightToLeftAlignTo`（右缘贴合目标左缘）。
  - `AlignSelf` 扩展：`LeftAlignTo`+`RightToLeftAlignTo` 同时设置时构成**双端锚定**，宽度自动推导（宽 = 右锚定目标左缘 - 左锚定目标左缘）；仅 `RightToLeftAlignTo` 时 X = 目标左缘 - 自身宽。
  - `ResolveElementAlign` 调整依赖顺序：设置按钮 → 右对齐组（空闲/真空关/SN/配方）→ 压力框（依赖 SN+真空关）→ 下电（依赖压力框）。
  - 锚定关系：`RcPressureValue` 改 `LeftAlignTo="SNValue"` + `RightToLeftAlignTo="VacuumOpen"`（左缘=SN 框左缘、右缘=真空关左缘，宽自动 145-57=88）；`RcPower` 新增 `LeftAlignTo="PressureValue"`（左缘对齐压力框）。
- `bin/Debug/PanelLayout.json`：同步锚定字段。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与说明同步。

### 为什么这么改
- 用户要求：真空压力显示框左缘锚定 SN 框左缘、右缘锚定真空关左缘；下电左缘锚定压力框左缘。
- 真空关/SN 均右缘跟随设置按钮，压力框双端锚定后：真空关变宽/位置移动时压力框右缘与宽度自动调整，下电左缘始终与压力框左缘对齐，形成完整联动链，后续调布局无需手改。

### 验证
- harness：压力框左缘==SN 左缘、右缘==真空关左缘（间距 0）、下电左缘==压力框左缘，全 True；真空关 W 60→80 后压力框右缘自动贴合新左缘、宽度 88→68 自动缩短，下电左缘保持跟随，全 True。
- 构建通过，冒烟测试进程存活。

## V1.58.14 — 链式锚定：空闲/真空关/SN/配方右缘跟随设置按钮、下电上下边缘跟随空闲（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs`：
  - `ElementRect` 新增两个可空锚定字段：`RightAlignTo`（右缘对齐到目标矩形）、`VerticalAlignTo`（Y 与 Height 取目标矩形，上下边缘对齐）。
  - `ResolveRightAnchors()` 升级为 `ResolveAnchors()`，两步解析：① `RightMargin` 直接锚定面板右缘；② `ResolveElementAlign()` 按 `RightAlignTo`/`VerticalAlignTo` 元素间对齐（含 `GetRectByName` 名称映射）。
  - 锚定关系调整：设置按钮 `RightMargin=17`（锚定 View 右缘）；空闲/真空关/SN/配方由 `RightMargin` 改 `RightAlignTo="SetButton"`（右缘跟随设置按钮）；下电新增 `VerticalAlignTo="WorkState"`（上下边缘跟随空闲）。
- `bin/Debug/PanelLayout.json`：同步锚定字段。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与说明同步。

### 为什么这么改
- 用户要求更合理的层级锚定：设置按钮直接锚定 View 右缘，其余右对齐元素（空闲/真空关/SN/配方）锚定"设置按钮右缘"而非各自锚定面板——这样改设置按钮尺寸/位置时，它们自动保持右侧对齐；下电与空闲上下对齐。
- 链式锚定让"右侧对齐组"由基准元素（设置按钮）统一驱动，后续调布局只动基准，跟随元素自动联动。

### 验证
- harness：初始四者右缘均 = 设置按钮右缘(205)、下电 Y/H = 空闲(29/23) ✓；模拟面板宽 240 + 设置按钮宽 80 → 设置按钮右缘 223，空闲/真空关/SN/配方右缘自动跟随为 223、下电仍跟随空闲 ✓。
- 构建通过，冒烟测试进程存活。

## V1.58.13 — 坐标右侧锚定（RightMargin）：面板右缘元素随宽度自适应（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs`：
  - `ElementRect` 新增可空字段 `RightMargin`（右侧锚定边距 px）。
  - 新增 `ResolveRightAnchors()`：把配置了 `RightMargin` 的矩形按 `X = PanelInnerWidth - RightMargin - Width` 重算 X；未设置者保持绝对 X（兼容旧配置）。
  - `LoadOrDefault()` 加载后（JSON 与内置默认均）调用 `ResolveRightAnchors()`。
  - 右缘元素改为锚定：`RcSelectBox`=5、`RcWorkState`/`RcVacuumOpen`/`RcSNValue`/`RcRecipeValue`/`RcSetButton`=17。
- `bin/Debug/PanelLayout.json`：同步补 `RightMargin` 字段。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与说明同步。

### 为什么这么改
- 此前面板内坐标全是相对面板左上角的绝对像素：V1.58.11 缩面板（240→222）导致右空隙失控、V1.58.12 选中框溢出面板，每次都要手算一串 X 修正，难维护。
- 引入轻量版 WinForms Anchor：右缘元素声明"离右缘固定距离"（RightMargin），面板宽度变化时由加载期一次性解析自动跟随，绘制与命中检测逻辑零改动、运行期零开销。

### 验证
- harness：面板宽 240 时锚定元素 X 自动变为 选中框 212/SN 75/设置 163（=240-RightMargin-Width）✓；还原 222 后回到 194/57/145 ✓；各对齐（右205/左145/行全选/延时）不受影响 ✓。
- 构建通过，冒烟测试进程存活。

> 后续：如需面板高度变化自适应，可仿照加 `BottomMargin`（当前面板高 205 未变，暂不启用）。

## V1.58.12 — 选中框左移回界（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs` / `bin/Debug/PanelLayout.json`：`RcSelectBox` X 212→**194**（Y=4、W=23 不变）。
- `Views/WorkstationGridView.cs`：头部 ASCII 图坐标标注同步。

### 为什么这么改
- V1.58.11 面板内容宽由 240 缩至 222 后，选中框原 X=212（右缘 235）有 13px 超出面板右侧边缘。
- 左移至 X=194，右缘 = 217，与面板右边距保持 5px（与缩面板前的观感一致），不再出界。

### 验证
- harness：选中框右缘 217 ≤ 面板内容宽 222，不超界 ✓；其余布局与对齐（V1.58.6~11）不受影响。
- 构建通过，冒烟测试进程存活。

## V1.58.11 — 撤销整体居中，改缩面板宽度减小右空隙（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs` 默认值（已同步 `bin/Debug/PanelLayout.json`）：
  - **撤销 V1.58.10 居中**：所有 X 还原为 V1.58.9 布局（标签列 X=3、值框/状态块 X=57、右对齐元素 X=145，编号 X=3、选中框 X=212 不变）。
  - **缩小面板宽度**：`PanelInnerWidth` 240→**222**、`PanelColumnWidth` 245→**227**（差保持 5 = 左右边距各 2 + 边框余量 1）。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与坐标标注同步。

### 为什么这么改
- 用户反馈整体居中方案不好看，指出根因不是"坐标偏左"，而是**面板本身太宽、右侧留白太多**。
- 内容实际占用 X=3~205，原面板内容宽 240 → 右空隙 35px，观感空旷偏左；把面板缩到 222 → 右空隙 **17px**，整体紧凑协调。
- 只动面板整体宽度，元素坐标（V1.58.9 布局）与相对关系零改动，命中检测、绘制逻辑不受影响。

### 验证
- harness 反射读取运行时配置：内容范围 3~205、面板内容宽 222、右空隙 17（原 35）✓；X 已还原(57/145/3) ✓；网格总宽 = 8×227+80 = 1896 ✓；五者右对齐(205)、空闲/真空关/设置左对齐(145) 均 True ✓；行全选按钮含边框 y=2~206 与面板内容对齐 ✓；编号/选中框不动 ✓。
- 构建通过，冒烟测试进程存活。

## V1.58.10 — 工位面板主内容区整体水平居中（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs` 默认值（已同步 `bin/Debug/PanelLayout.json`）：除左上角编号 `TitlePosition(X=3)`、右上角选中框 `RcSelectBox(X=212)` 外，其余全部元素 **X 右移 16px**：
  - 标签列 5 个：X 3→**19**；状态块/值框/设置按钮：X 57→**73**、X 145→**161**。
  - 涉及：RcPower / RcWorkState / RcVacuumOpen / RcPressureValue / RcSNValue / RcRecipeValue / RcDelayStartValue / RcDelayArriveValue / RcSetButton / LabelPressurePosition / LabelSnPosition / LabelRecipePosition / LabelDelayStartPosition / LabelDelayArrivePosition。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与坐标标注同步。

### 为什么这么改
- 用户反馈面板内容整体偏左。实测内容范围为 X=3~205，面板宽 240：左边距仅 3px、右边距 35px，视觉明显偏左。
- 内容宽 202，水平居中应左右各留 (240-202)/2=19px → 整体右移 16px（3+16=19，右缘 205+16=221，右边距 240-221=19）。
- 通过只改 X 坐标实现整体平移，元素间相对布局、绘制与命中检测逻辑零改动，V1.58.6~1.58.9 各项对齐全部保持（右对齐线 205→221、左对齐线 145→161 同步平移）。

### 验证
- harness 反射读取运行时配置：内容范围 19~221、宽 202、左/右边距均 19、居中=True ✓；编号 X=3、选中框 X=212 不动 ✓；五者右对齐(221)、空闲/真空关/设置左对齐(161) 均 True ✓；行全选按钮对齐、延时垂直居中等此前调整不受影响 ✓。
- 构建通过，冒烟测试进程存活。

## V1.58.9 — 空闲/真空关左边缘与设置按钮对齐：三者左右同界 + 下电加宽（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs` 默认值（已同步 `bin/Debug/PanelLayout.json`）：
  - `RcWorkState`（空闲/繁忙/故障）：X 153→**145**、W 52→**60**（左右边缘 145/205 与设置按钮完全重合）；
  - `RcVacuumOpen`（真空开/关）：X 153→**145**、W 52→**60**（同上）；
  - `RcPower`（下电）：W 52→**60**（与空闲/真空关宽度一致，X 保持 57）；
  - `RcPressureValue`（真空压力框）：W 93→**85**（右边缘=142，与真空关左边缘 145 保持 3px 间距，避免真空关左移后重叠）。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与坐标标注同步。

### 为什么这么改
- 用户要求"空闲、真空关的左边缘与设置按钮的左边缘对齐"。三者左边缘对齐且右边缘（V1.58.7 已统一 205）不变，则空闲/真空关宽度必须从 52 加到 **60**，同时 X 从 153 左移到 145，最终空闲/真空关/设置按钮三者左右边界完全一致（145~205）。
- 下电宽度与空闲/真空关保持一致（52→60），用户显式要求。
- 真空关左移 8px 后与真空压力框（原右缘 150）重叠，故压力框缩窄至 85（右缘 142），维持 3px 相邻间距。

### 验证
- harness 反射读取运行时配置：空闲/真空关左=145==设置左 ✓、右=205==设置右 ✓、W 三者均 60 ✓、下电 W=60 一致 ✓、压力框右缘 142 与真空关左缘 145 间距 3 ✓；V1.58.7 五者右对齐、V1.58.8 行全选按钮对齐不受影响 ✓。
- 构建通过，冒烟测试进程存活。

## V1.58.8 — 行全选按钮上下边缘与工作站显示框对齐（2026-08-10）

### 改动范围
- `Views/WorkstationGridView.cs` `OnPaint` 行全选按钮列：
  - 按钮高度由 `PanelRowHeight - 4`(=221) 改为 `PanelInnerHeight - 1`(=204)，Y 仍为 `row*行高+2`。
  - 配合 `DrawRectangle` 黑色边框（画在矩形下边界，底 = Y+高度），含边框后按钮范围 = 2~206，与面板内容（工作站显示框 240×205，y=2~206）上下边缘完全对齐。
  - 头部 ASCII 图与说明同步。

### 为什么这么改
- 用户要求每行"全选"按钮的上下边缘与每行工作站显示框对齐。原按钮高 221 比面板内容高 205 多 16px，底部明显凸出。
- 直接改 205 仍差 1px：`DrawRectangle` 边框线画在矩形下边界（2+205=207），按钮含边框底部会比面板底(206)多 1px。故高度取 204（边框底=2+204=206）才与面板完全重合——这是自绘边框"底边线画在 Y+Height"的像素级修正。

### 验证
- harness 离屏渲染 + 像素扫描：按钮（含黑边框）y=2~206，面板内容 y=2~206，顶部/底部对齐均 True；按钮上/下边框线像素均为黑色(0)且与面板内容边界重合。
- 命中检测 `TryHitRowButton` 按整行判断，不受按钮高度影响；构建通过，冒烟测试进程存活。

## V1.58.7 — 工位面板右上区右对齐：空闲/真空关/SN框/配方框/设置按钮右边缘统一 205（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs` 默认值（已同步 `bin/Debug/PanelLayout.json` 运行时配置）：
  - `RcWorkState`（空闲/繁忙/故障）：X 138→**153**（右移 15px，右边缘=205）；
  - `RcVacuumOpen`（真空开/关）：Width 48→**52**（与空闲一致）、X 138→**153**（右边缘=205）；
  - `RcSNValue` / `RcRecipeValue`：Width 140→**148**（右边缘=205）；
  - `RcPressureValue`（真空压力框）：Width 78→**93**（右边缘=150，与真空关左边缘 153 保持 3px）；
  - `RcSetButton`（设置按钮）不动；`RcPower`（下电）不动。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与坐标标注同步。

### 为什么这么改
- 用户要求"空闲/真空关/SN框/配方框/设置按钮"五者右边缘对齐，并确认对齐基准为设置按钮右边缘 205；
- 真空关原宽 48 与空闲 52 不一致，按用户要求统一为 52；真空关右移后与左侧真空压力框间距变大，按用户授权把压力框加宽至 93 补齐间距（保持 3px）；
- 校验：下电块(52×23)与空闲块(52×23)尺寸本就一致，无需改动。

### 验证
- harness 反射读取运行时配置：五者右边缘全部 = 205 ✓；真空关 W(52)==空闲 W(52) ✓；下电与空闲尺寸一致 ✓；压力框右缘 150 与真空关左缘 153 间距 3 ✓；延时两行与设置按钮垂直居中对齐（V1.58.6）不受影响 ✓。
- 构建通过，冒烟测试进程存活。

## V1.58.6 — 工位面板延时两行下移：与"设置"按钮垂直居中（2026-08-10）

### 改动范围
- `Models/PanelLayoutConfig.cs` 默认值（同时已同步 `bin/Debug/PanelLayout.json` 运行时配置）：
  - `RcDelayStartValue.Y` 143→**147**、`RcDelayArriveValue.Y` 168→**172**（两行各下移 4px）；
  - `LabelDelayStartPosition.Y` 146→**150**、`LabelDelayArrivePosition.Y` 171→**175**（标签与值框同步下移）。
- `Views/WorkstationGridView.cs`：头部 ASCII 图与坐标标注同步更新（含对齐关系说明）。

### 为什么这么改
- 用户反馈工位面板里"延时开启/延时到达"两行与右侧"设置"按钮相比整体偏上、不齐。
- 像素实测：两行整体中心 = (153.5+178.5)/2 = **166**，"设置"按钮中心 = 145+25 = **170**，差 4px —— 两行确实偏高。
- 下移 4px 后两行中心=设置按钮中心=170，视觉居中对齐；延时到达值框底 193 < 面板高 205，不溢出。

### 验证
- harness 离屏渲染 + 像素扫描：下移后两行中心=170.0、设置按钮中心=170.0、差=0.0 ✓；各标签与值框自身偏差仍为 0.5px（与其余行一致）；值框不越界 ✓。
- 构建通过，冒烟测试进程存活。

> 现场提示：若现场程序目录已有旧版 `PanelLayout.json`（会覆盖代码默认值），需同步修改其中 Y 值或删除该文件让程序重新导出默认配置。

## V1.58.5 — 版本说明对话框内容更新（2026-08-10）

### 改动范围
- `Views/MainForm.cs` `MenuHelpVersionInfo_Click`：重写"关于 → 版本说明"对话框文本。
  - 版本号由过时的 **V1.16** 更新为 **V1.58.4**（与 CHANGELOG 对齐）。
  - 内容按商用软件"关于/版本说明"通用规范重组：软件全称 → 版本号(Build 日期) → 用途简介 → 运行环境（精简为一行）→ 功能特性（监控与控制 / 老化测试业务 / 生产与工程 三分类）→ 版权声明。
  - 功能列表补齐最新能力：扫码枪自动扫码、工位↔SN 绑定、配方管理/批量下发、IO 耦合器控制、送风机温湿度监视与 IP 自动识别、通讯/送风机测试工具、配置与布局可视化定制等。
  - 实现方式改为 `string.Join("\n", 字符串数组)`，便于后续维护增删。

### 为什么这么改
- 原版本说明长期停留在 V1.16，与实际版本（V1.58.4）严重脱节，功能列表也缺大量后续新增能力，现场追溯版本/排查时会产生误导。
- 商用软件版本说明通常包含"产品用途 + 运行环境 + 功能概要 + 版权法律信息"四要素，按此规范重组使内容完整且便于阅读。

### 验证
- 构建通过（仅文本改动，无逻辑/控件变更）。

> 备注：主窗体标题 `lblTitle` 与窗体标题 `this.Text`（MainForm.Designer.cs）仍显示"老化测试系统V1.16"，尚未同步，待用户确认后一并处理。

## V1.58.4 — 主页区域编辑器：修复 150% 高分屏下窗体不缩放（2026-08-10）

### 改动范围
- `Dialogs/HomeLayoutEditorForm.cs` 构造函数：
  - 补上 `AutoScaleDimensions = new SizeF(6F, 12F)`（此前只设了 `AutoScaleMode.Font`，WinForms 默认以 96DPI 为基准不缩放，高分屏下整体偏小）。
  - 用 `SuspendLayout()` / `ResumeLayout(false)` 包裹全部控件创建，并在 `ResumeLayout(false)` 前完成 `AutoScaleDimensions` + `AutoScaleMode` 的设置——**这是本次修复的关键**（详见下）。

### 为什么这么改
- **根因（实测定位）**：纯代码窗体若在未挂起布局（`SuspendLayout`）时逐次 `Controls.Add`，每次添加都会触发 `PerformLayout → PerformAutoScale`，而此时 `AutoScaleDimensions` 尚未按实际 DPI 计算生效，WinForms 会把它固化成当前 DPI 值（144 DPI 下变成 9×18 = 6×12×1.5），导致"设计基准 == 运行基准"、缩放因子恒为 1，窗体永远不放大。Designer 窗体（如 SettingsForm）天生带 `SuspendLayout`，所以一直正常；纯代码窗体必须手动补齐。
- 加上 `AutoScaleDimensions(6F,12F)` 后，WinForms 在 `ResumeLayout` 时才以 96DPI 设计基准与运行 DPI 比较，144 DPI 下缩放 1.5 倍，窗体、输入面板、预览区、按钮全部等比放大，与 `app.manifest`/`App.config` 的 PerMonitorV2 配合。

### 验证
- harness（PerMonitorV2 manifest + App.config 开关，系统 144 DPI / 150%）：
  - 修复前：ClientSize=640×520 不缩放（构造后 AutoScaleDimensions 被固化为 9×18，与 Current 相同）。
  - 修复后：ClientSize=960×780（640×1.5）、pnlValues=222（148×1.5）、preview=441，全部正确放大 1.5 倍。
  - 96 DPI 下缩放因子=1，窗体保持 640×520 不缩放（由缩放公式保证，逻辑一致）。
- 构建通过。

## V1.58.3 — 主页区域编辑器：修复底部行被裁剪 + 权限放开为所有用户（2026-08-10）

### 改动范围
- `Dialogs/HomeLayoutEditorForm.cs`：数值输入面板 `pnlValues` 高度 120→**148**，并显式设置 4 行 `RowStyle(Absolute, 34)`——修复第 4 行（"状态栏高"输入框）控件底部被面板裁剪的问题（实测修复前 Y=111+28=139 > 120 面板高，数字输入框只显示上半截）。
- `Views/MainForm.cs` `btnAbout_Click`：移除"主页区域调整"菜单项的管理员判断，所有登录用户可见；`MenuHelpHomeLayout_Click` 同步移除管理员兜底校验。

### 为什么这么改
- **裁剪根因**：pnlValues 是 4 行 TableLayoutPanel，每行需容纳 Label(≈26px)+NumericUpDown(≈28px)+上下 margin，行高至少 34px，4 行共需 148px；原高度 120px（每行 30px）装不下，第 4 行溢出被裁剪。显式行高还避免不同字体/DPI 下 AutoSize 差异导致再次溢出。
- **权限放开**：布局微调（右侧宽度/行高/状态栏）属非关键个性化操作，现场操作员也可能需要按自己习惯调整，故与用户确认后放开为所有用户，与"系统设置"（仍仅管理员）区分开。

### 验证
- harness（PrintWindow 截图 + 控件矩形映射扫描）：修复后第 4 行 NumericUpDown 完整位于面板内（内容行 first=3/last=22 于高度 28 内，未裁剪）；4 个输入框全部在 pnlValues(148) 内。
- 构建通过，冒烟测试进程存活。

## V1.58.2 — 右侧宽度默认值改由 MainForm 写死，HomeLayoutConfig 恢复原样（2026-08-10）

### 改动范围
- `Models/HomeLayoutConfig.cs`：**恢复默认值**（`RightPanelWidth=260`），不再承担右侧宽度的"默认值"职责——默认值改由 MainForm 负责。
- `Views/MainForm.cs`：
  - 新增常量 `public const int DefaultRightPanelWidth = 300`，写死在 MainForm 里（右侧状态按钮区宽度的默认值，现场嫌 260 太小，调大到 300）。
  - `AdjustRightPanelWidth()`：默认用 `DefaultRightPanelWidth`；**仅当现场保存过 HomeLayout.json 时**（`File.Exists(GetConfigPath())`）才读配置文件的 `RightPanelWidth`（用户自定义优先）。
  - `MenuHelpHomeLayout_Click`：打开编辑器前，若未配置过 json，则把 `layout.RightPanelWidth` 补成 `DefaultRightPanelWidth`，避免编辑器显示 260、主界面实际 300 的偏差。
- `Dialogs/SettingsForm.cs`：新增 `GetEffectiveHomeLayout()` 辅助方法——未配置 json 时右侧宽补成 `MainForm.DefaultRightPanelWidth`（300）；"主页区域"行的摘要显示、点击编辑、编辑器初始化三处统一走该方法。
- `Dialogs/HomeLayoutEditorForm.cs`：`BtnRestore_Click` 恢复默认时，右侧宽恢复为 `MainForm.DefaultRightPanelWidth`（300）而非 `HomeLayoutConfig` 类默认（260），与主窗体未配置时的生效值一致。

### 为什么这么改
- 用户明确要求：右侧宽度的默认值不要放 HomeLayoutConfig.cs，直接写死在 MainForm（调整时只需改一个数字）。
- HomeLayoutConfig.cs 恢复为"纯配置文件模型"：类默认 260 只作为反序列化兜底，真正生效默认由 MainForm 常量控制。编辑器/设置里三处入口统一走"配置存在→配置值，否则→MainForm 默认"的逻辑，杜绝显示值与实际值不一致。

### 验证
- 场景1（无 json）：MainForm Panel2.Width=300；编辑器打开右侧输入框经入口修正后 300；恢复默认=300；SettingsForm 摘要入口=300。
- 场景2（有 json RightPanelWidth=250）：MainForm Panel2.Width=250（配置优先）。
- HomeLayoutConfig 类默认保持 260，不干扰。
- 冒烟测试进程存活。

## V1.58.1 — 主页布局默认尺寸调大（标题栏/菜单栏/状态栏增高）（2026-08-10）

### 改动范围
- `Models/HomeLayoutConfig.cs`：顶部标题栏/菜单栏/状态栏默认高度调大——30→**40**、40→**50**、25→**30**（右侧宽度默认 260 维持原值，V1.58.2 起右侧默认改由 MainForm 常量 300 负责，见下）；Range 上限同步放宽（标题栏 80、菜单栏 100、状态栏 60），保证默认值在可拖范围内仍有上调余量。
- `Views/MainForm.cs` `ApplyHomeLayout()`：菜单栏加高后，4 个菜单按钮高度同步填满菜单栏（按钮高 = 菜单栏高 − 12，上下各留 3px 边距），避免按钮仍是固定 28px、底部留空白。

### 为什么这么改
- 现场反馈"标题栏和顶部标题栏太小"——主界面顶部信息行（标题/权限/通讯状态）和菜单栏（用户权限/参数/日志/关于）默认高度偏低，按钮和文字显得挤、不易点按。
- 可视化编辑器（HomeLayoutEditorForm）本身设计不变：四个区域都仍可拖边缘定制；本次只是把"未配置 HomeLayout.json 时"的默认值调大，让现场开箱即用更舒适。

### 验证
- harness：默认配置 TopBar=40/Menu=50/Right=300/Status=30；MainForm 应用后 Row0=40、Row1=50、Row3=30、Panel2.Width=300；菜单按钮高 38（50−12）恰好填满菜单栏（44=50−6 面板边距）。
- 冒烟测试进程存活。

## V1.58 — 主页布局外部化：右侧区域可配置 + 可视化拖拽编辑器（2026-08-10）

### 改动范围
- 新增 `Models/HomeLayoutConfig.cs`：主页布局配置模型（标题栏高/菜单栏高/右侧区宽/状态栏高），默认 `TopBarHeight=30`、`MenuHeight=40`、`RightPanelWidth=260`、`StatusBarHeight=25`；`LoadOrDefault`（缺文件/损坏回退默认）、`Save`（UTF-8 写 `HomeLayout.json`，程序目录）、各项带 Range 约束（标题栏 15~60、菜单栏 25~80、右侧区 180~600、状态栏 15~50），超范围钳制。
- 新增 `Dialogs/HomeLayoutEditorForm.cs`：**"主页区域调整"可视化编辑器**（管理员入口）——
  - `HomeLayoutEditorForm`：预览控件 + 四个 NumericUpDown（值双向同步）、恢复默认/保存/取消按钮；保存写 `HomeLayout.json`，`DialogResult=OK`。
  - `HomeLayoutPreviewControl`：自绘预览控件（固定 1400×900 逻辑坐标系，按视口等比缩放居中），四个区域用不同底色矩形块显示（标题栏灰/菜单栏蓝/主体白/状态栏橙），四条边缘可拖（标题栏下边/菜单栏下边/右侧区左边缘/状态栏上边），命中容差 6 逻辑像素，拖动时实时回写配置并刷新。自绘坐标全部按 `_dpiScale` 缩放，符合 V1.55 高 DPI 约定。
- `Views/MainForm.cs`：
  - `AdjustRightPanelWidth()` 改为配置驱动：`SplitterDistance = splitContainerMain.Width − RightPanelWidth − SplitterWidth`，不再写死；默认 260 使右侧区域（运行状态/监视/操作/日志）整体比原 326 缩窄。
  - 新增 `ApplyHomeLayout()`：按配置设置 `tableLayoutPanelMain` 三个行高（标题栏/菜单栏/状态栏）+ 调 `AdjustRightPanelWidth()`；保存配置后热生效。
  - 新增 `ResizeOperationButtons()`：操作区按钮宽度自适应 `groupBoxOperation` 宽度（−30，下限 80），并订阅 `groupBoxOperation.SizeChanged`（右侧区缩窄后操作按钮不溢出）。
  - "关于"下拉菜单新增"主页区域调整"项（管理员可见，与"系统设置"同级），`MenuHelpHomeLayout_Click` 打开编辑器，保存后 `ApplyHomeLayout()` + 写操作日志。
- `Dialogs/SettingsForm.cs`：新增"主页区域"分类 + key `HomeLayout`（该值存 `HomeLayout.json`，非 App.config），`GetEffectiveValue`/`CreateValueCell`/`Grid_CellClick` 支持该 key 展示摘要（右侧区域 260px | 标题栏 30px | 菜单栏 40px | 状态栏 25px），点击弹"主页区域调整"编辑器；`btnSave_Click` 跳过该 key（不污染 App.config）；新增 `HomeLayoutChanged` 属性，`MenuHelpSettings_Click` 打开设置保存后据此在 MainForm 重新应用布局。

### 为什么这么改
- 现场希望右侧区域（运行状态/监视/操作/日志）整体按比例缩小，多让出空间给工位网格；但各现场对标题栏/菜单栏/状态栏高度的偏好不同，硬编码尺寸每次都要改代码重编译。
- 参考 V1.51 `PanelLayoutConfig`（工位网格布局外部化到 `PanelLayout.json`）的成功套路，把主界面四个区域尺寸也做成"配置文件 + 可视化编辑器"，现场无需重编译即可微调布局。
- 编辑器用"矩形块 + 拖边缘"而非纯数字输入：现场操作员对"拉边界"比"填数字"更直觉，且拖拽同时看到整体比例变化。

### 优化点
- 右侧区默认宽 260（原约 326），工位网格可视面积扩大约 20%。
- 操作按钮自适应宽度，右侧区缩窄后按钮不挤占、不溢出（最小 80px 保证可点）。
- 布局全部数据驱动：`ApplyHomeLayout`/`AdjustRightPanelWidth`/`ResizeOperationButtons` 不再含硬编码像素。

### 验证
- harness 验证：默认 `RightPanelWidth=260`（<326）✓；`HitTest` 命中右边缘=3 ✓；MainForm `ApplyHomeLayout` 后 Panel2.Width≈240、三行高 30/45/28 ✓；操作按钮宽 204 自适应 ✓；右侧分组完整 ✓。
- 编辑器像素验证（PrintWindow 截图 + 像素扫描）：工作区浅绿 `235,250,235` ✓、状态区浅橙 `255,244,230` ✓。
- 编辑器真实交互（SendInput 真实拖拽）：按住右边缘拖 20px → `RightPanelWidth` 260→204（精确 −56 逻辑，映射比正确）✓，右侧宽输入框同步=204 ✓。
- SettingsForm：'主页区域'分类行 + HomeLayout 行摘要显示 ✓；编辑器保存写 `HomeLayout.json`（RightPanelWidth=250、MenuHeight=48 读回一致）✓。
- 冒烟测试进程存活。

## V1.57.3 — 回退画布缓存：修复 V1.57.2 引发的整软件卡死与面板"连成一片"（2026-08-10）

### 改动范围
- `Views/WorkstationGridView.cs`：**废弃 V1.57.2 的"离屏画布缓存"方案**（`_canvas`、`EnsureCanvas`、`RenderToCanvas`、`RenderPanelToCanvas` 全部删除），恢复旧版"OnPaint 只重绘可见区"；`UpdateAll`/`UpdateSingle`/`InvalidateAfterSelectionChange`/`ClearAllSelection`/`ToggleRow` 回到仅 Invalidate 的旧实现。
- **保留 V1.57.2 中仍然有效的两项优化**：① 16ms 拖拽滚动合并定时器 `_dragScrollTimer`（MouseMove 只记目标、定时器统一应用 AutoScrollPosition）；② 画刷/画笔缓存字段（`_penBorder`、`_brushValueBox`、`_brushRowSelect`、`_brushSetButton`、`_brushSelectChecked`、`_brushSelectUnchecked`）。

### 为什么这么改（V1.57.2 的教训）
- V1.57.2 把网格整体预渲染到离屏 Bitmap 想加速滚动，但实测**离屏大图（2040×2025）上 `TextRenderer.DrawText` 每处约 2.2ms**（屏幕 DC 上近 0ms），全量 72 面板渲染一次高达 **2247ms**。
- 而 `UpdateAll`（1Hz 采集刷新）每次都触发全量渲染 → **整个软件每 1 秒卡死一次**；选中/行全选等操作也走全量渲染 → 点击后"卡住不动"。这就是用户反馈的卡死根因。
- 另因 `RenderToCanvas` 里 `g.Clear(_normalColor)` 把整幅画布刷成白色，面板之间 2px 间隙（原本显示浅灰 `Control` 底色、形成"一个一个"的分隔感）被填白 → 面板看起来"连成一片"。回退后间隙恢复浅灰底色。
- 结论：离屏 TextRenderer 慢是 .NET GDI+ 固有行为，画布缓存方案在此场景不可行；屏幕 DC 直接绘制可见区本就流畅，滚动卡顿应靠"节流+少重绘"解决而非"预渲染"。

### 验证
- 性能（真实屏幕 DC + 真实滚动容器）：`UpdateAll` 全量刷新 2247ms→**23ms/次**；选中翻转 23ms；非翻转选中 4ms；真实滚动帧 22ms（45FPS，恢复至 V1.57.1 基线）。
- 正确性（像素验证）：面板间隙 = 浅灰 `Control`（"连成一片"修复）；选中 NO.1=绿✓、NO.2=空心白框、取消后消失 全部通过。
- 端到端回归（SendInput 真实按键+移动）：右拖滚动量减小、反向拖增大、长按 800ms 选中 全部通过。
- 冒烟测试进程存活。

## V1.57.2 — 拖拽滚动性能优化：画布缓存 + 滚动节流 + 画刷复用（2026-08-10）【已回退，见 V1.57.3】

> ⚠️ 本节方案（离屏画布缓存）因离屏 TextRenderer 性能灾难已由 V1.57.3 整体回退，保留记录供日后避免重蹈覆辙。滚动节流与画刷复用两项有效优化已并入 V1.57.3。

### 改动范围
- `Views/WorkstationGridView.cs`，三个优化叠加，拖动帧耗时由 **24.55ms→5.02ms（约 5 倍）**：
  1. **画布缓存（核心）**：新增 `_canvas` 离屏 Bitmap，整幅网格预先渲染进缓存，`OnPaint` 只做 `DrawImage` 可见区位图拷贝（GDI 硬件加速，实测 1000ms→1.86ms）。数据更新 `UpdateAll`/`UpdateSingle`、选中变化 `InvalidateAfterSelectionChange`/`ClearAllSelection`/`ToggleRow` 改为先把面板画进缓存再 Invalidate 对应区域。滚动时不再逐面板重绘十几处 `TextRenderer`。
  2. **滚动节流**：鼠标回报率（常见 125~1000Hz）远高于屏幕刷新率（60Hz），此前每次 MouseMove 都直接 `AutoScrollPosition` setter（含布局+滚动条更新，约 2.9ms）。改为 MouseMove 只记录 `_dragTargetScroll`，由新增 16ms 的 `_dragScrollTimer` 统一应用（60FPS 合并）；MouseUp 时立即应用最终目标，保证松手停位准确。
  3. **画刷/画笔复用**：边框 `_penBorder`、值框底 `_brushValueBox`、行选按钮 `_brushRowSelect`、设置按钮 `_brushSetButton`、选中框绿/白底 `_brushSelectChecked`/`_brushSelectUnchecked` 缓存为字段，替换原每面板 `new SolidBrush/Pen` 的数百次/帧分配，减轻 GC 压力。

### 为什么这么改
- 卡顿根因经测量确认：滚动容器在 `AutoScrollPosition` 变化时会让子控件重绘**整个可见区**（harness 实测 clip=100% 可见区，而非"新暴露条带"），每帧重画 12 个可见面板的十几处文本 → 单帧 24.55ms，远超 60FPS 的 16.7ms 预算。三层优化分别解决"画得太贵""画得太频繁""分配太多"。

### 验证
- 性能 harness（离屏渲染 + 真实滚动 100 帧）：滚动帧 24.55ms→5.02ms；OnPaint 1000ms→1.86ms；setter 2.88ms→0.62ms；完整拖拽帧 37.9ms→5.4ms。
- 正确性 harness：无选中/选中1台/行全选/取消全部 四种状态在画布缓存下渲染像素全部正确（绿✓、空心白框、消失均验证）。
- 端到端回归（SendInput 真实按键+移动）：右拖滚动量减小、反向拖增大、长按 800ms 选中，全部通过。
- 冒烟测试进程存活。

## V1.57 — 主界面工位列表支持鼠标拖拽滚动（2026-08-10）

### 改动范围
- `Views/MainForm.Designer.cs`：`groupBoxLog` 标题由 "LOG" 改为 "日志"
- `Views/WorkstationGridView.cs`：新增**按住鼠标左键拖动滚动**功能——
  - 按下左键时记录拖拽起点与外层滚动容器（`Panel.AutoScroll`）的当前滚动位置，并捕获鼠标（`Capture=true`），保证指针移出网格后拖动仍不中断；
  - 移动超过 `DragScrollThreshold`(10px) 判定为拖拽，进入拖拽后按位移量持续更新外层容器的 `AutoScrollPosition`，实现列表左右/上下跟随鼠标滑动；
  - 拖拽期间停止长按计时并隐藏悬停提示，抬起时若为拖拽结束则不计为点击（不影响原有面板点击/长按选中交互）；
  - 未超过阈值（单击/双击）行为与之前完全一致。
  - **长按选中兼容（V1.57 强化）**：拖拽启动阈值设为 10px，特意**大于**长按取消阈值(8px)——长按时手指轻微抖动（≤8px）不会进入拖拽，800ms 计时照常触发选中；只有明显拖动（&gt;10px）才进入滚动。鼠标捕获（Capture）只保证拖动不中断，不影响长按计时。实测长按选中仍正常。

### 为什么这么改
- 工位网格自绘画布可达 3060×3038 物理像素（V1.55 高 DPI 缩放后），超出主界面可视区域，滚轮滚动在大量工位下操作较繁琐；用户在操作工位列表时有"按住拖动整体滑动"的直觉需求。
- 拖拽方向换算的关键是 `AutoScrollPosition` 的 WinForms 语义：**getter 返回负值**（内容偏移取反）、**setter 接收正值**（滚动量）。因此内容跟随鼠标移动时，新滚动量 = 起点滚动量 − 鼠标位移，即 `AutoScrollPosition = (−起点X − dx, −起点Y − dy)`。
- 阈值设计上让"长按优先、拖动滞后"：长按取消是 8px，拖拽启动是 10px，两个判定互不抢占，是两者兼容的核心。

### 验证
- harness（`DragReal2`，SendInput 真实按键 + 真实鼠标移动，走完整 Windows 消息链）：初始滚到 (800,600) → 右/下拖 200,150 → `AutoScrollPosition` 由 `{-800,-600}` 变为 `{-600,-450}`（滚动量随鼠标位移减小，内容跟随，方向正确）；反向拖动 getter 变小（滚动量增大）；单击位置不变；**长按 800ms 仍触发选中**。四项全过。
- 冒烟测试进程存活；单击/长按选中等原有交互不受影响。

### V1.57.1 — 修复：选中指示框渲染残留（右上角框不消失 / 其他工位未选中框不显示）
- **Bug 现象**：① 长按选中一台工位后，只有它显示绿✓，其他工位的"空心未选中框"不显示；② 多选后再取消全部选中，右上角框停在"空心未选中"状态不消失（期望：一个都没选时框完全消失）。全选按钮无此问题。
- **根因**：`SetSelected`/`ToggleSelect` 只做**局部重绘**（`Invalidate(GetPanelBounds)`），但选中框画不画取决于**全局** `IsAnySelected`——任一选中时所有面板都要画框、一个没选时全部不画。局部重绘导致：第一次选中时其他面板没重绘（残留"无框"旧画面）；取消到最后一个时其他面板没重绘（残留"空心框"旧画面）。全选按钮走 `ToggleRow` 全量 `Invalidate()`，所以一直正常。
- **修复**：新增 `InvalidateAfterSelectionChange(deviceId, anyBefore)`：修改选中后比较全局状态，**有/无选中翻转时全量 `Invalidate()`**（所有面板框一起显示/隐藏）；仍处于有选中状态（只在已选集合内增删）时只需局部重绘当前面板。
- **验证**：离屏渲染整幅画布逐像素扫描选中框区域——无选中时框区=面板底色(255,255,255) ✓；选中 1 台时该面板=绿底+黑✓、其他面板=白底+黑框空心 ✓；取消全部后全部恢复底色、框消失 ✓。冒烟测试进程存活。

## V1.56 — 高 DPI 适配推广到全部页面：SunnyUI 全局 DPIScale 开关（2026-08-10）

### 改动范围
- `Program.cs`：程序启动时（`Application.Run` 之前）设置 `Sunny.UI.UIStyles.DPIScale = true`，等价于 SunnyUI 官方"主窗体放 UIStyleManager 控件并勾选 DPIScale"的推荐做法

### 为什么这么改
- V1.55 已适配主界面（自绘网格手动 DPI 缩放 + 标准控件走 WinForms AutoScaleMode）。排查其余页面后发现还有 3 个**继承 SunnyUI.UIForm 的窗体**（FanTestForm 送风机测试、CommunicationTestForm 通讯测试、其内部 RemapNoticeForm）在 150% 缩放下"文字溢出/偏大"：
  - 它们 Designer 里是 `AutoScaleMode.None`（SunnyUI 设计如此，`UIBaseForm.OnShown` 还会强制把 Font 模式改回 None，所以 V1.55 曾尝试改 `AutoScaleMode.Font` 完全无效，实测 `CurrentAutoScale={0,0}`）
  - SunnyUI 官方的 DPI 方案是：`AutoScaleMode.None + app.manifest dpiAware + UIStyles.DPIScale=true` 三件套。DPIScale 开启后，`UIForm.OnShown` 会遍历窗体所有 SunnyUI 控件调用 `SetDPIScale()`，把字体大小除以缩放系数（DPI/96=1.5），使控件字体在高分屏下保持设计时的物理大小
- 不用逐个改窗体：`UIStyles.DPIScale` 是全局静态开关，只在 **UIForm 子类**的 `OnShown` 路径生效；普通 Form（MainForm/SettingsForm/LoginForm/RecipeManagerForm 等）不走该路径，仍然只靠 WinForms 的 `AutoScaleMode.Font` 缩放，二者互不干扰（实测 SettingsForm 开/关 DPIScale 字体与尺寸完全一致）

### 优化点
- 一行代码覆盖全部 UIForm，零侵入各窗体
- 验证（144 DPI harness 实测）：FanTestForm 控件字体 10.5pt→7.0pt、CommunicationTestForm 同步缩小，物理渲染尺寸恢复设计值；SettingsForm/LoginForm/RecipeManagerForm 的 `ClientSize` 缩放与字体不受影响
- UIForm 窗体尺寸本身不放大（AutoScaleMode.None 行为），CommunicationTestForm 高度 1100 不会超出 1600 物理屏高，无超屏风险

## V1.55 — 高 DPI（150% 缩放）屏幕主界面适配：自绘工位网格按 DPI 放大（2026-08-10）

### 改动范围
- `Views/WorkstationGridView.cs`：**给自绘工位网格增加 DPI 缩放支持**，适配高分辨率屏幕（如 2560×1600 @150% 缩放，实际 DPI 144）：
  - 新增字段 `_dpiScale`（缩放因子 = 实际 DPI / 96，150% 缩放下 = 1.5）
  - 新增 `OnHandleCreated` + `UpdateDpiScale`：句柄创建后计算缩放因子，并按缩放后的尺寸重新设置画布 `Size`
  - 新增 `Scaled(int/Point/Rectangle)` 辅助方法：所有绘制/命中坐标统一从"96DPI 逻辑像素"换算成"物理像素"
  - `OnPaint`、`DrawPanel`、`DrawValueBox`（含值框文字左内边距）、命中检测（`TryHitPanel`/`TryHitRowButton`）、悬停提示（`GetTooltipText`）、局部重绘（`GetPanelBounds`）、行全选按钮列全部改为经 `Scaled()` 放大
- `App.config`：`<runtime>` 增加 `AppContextSwitchOverrides value="Switch.System.Windows.Forms.DpiAwareness=PerMonitorV2"`（与已有 `app.manifest` 的 PerMonitorV2 声明配套，让 WinForms 在 DPI 变化时自动缩放标准控件布局）

### 为什么这么改
- 用户新电脑分辨率高（2560×1600 @150%），主界面"很多 UI 显示不正常"。根因：自绘网格是 `AutoScaleMode.None`，画布尺寸与坐标是 96DPI 逻辑像素**不随 DPI 放大**，而 pt 字体会自动放大 1.5 倍 → 文字溢出格子/重叠，且与周围被 AutoScaleMode.Font 放大的标准控件比例失调
- 不能用 `Graphics.ScaleTransform`（TextRenderer 走 GDI 不认坐标系变换，V1.51 已踩坑），只能手动把每个坐标乘缩放因子；字体保持 pt 单位自动放大，两者同步放大后比例与 96DPI 完全一致
- 踩坑：`Control.DeviceDpi` 在 PerMonitorV2 下返回 96（句柄刚创建时 DPI 上下文未生效），实测 `CreateGraphics().DpiX` 才是真实值 144，故以 CreateGraphics 为准

### 优化点
- 96DPI（100% 缩放）老电脑上 `_dpiScale = 1.0`，坐标与历史完全一致，零回归
- 像素级验证：画布 2040×2025 → 3060×3038（×1.5）；离屏渲染后扫描 7 个关键点（标题文字/状态块浅灰/边框黑线/行全选列位置颜色）全部命中
- 冒烟测试进程存活；本版本先只适配主界面，其余页面待用户确认效果后按同思路推广

## V1.54j — 设置窗口数据行最右边缘恢复竖线（分组标题行仍无）（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs`：
  - 新增私有字段 `_gridScrollBar`（保存表格自带垂直滚动条 UIScrollBar 引用）
  - `CreateGrid`：关掉 `ShowLeftLine` 后把滚动条引用存进 `_gridScrollBar`（为 RowPostPaint 定位竖线 X 坐标用）
  - `Grid_RowPostPaint`：非分组行（普通配置行）改为调用新增的 `DrawDataRowRightBorder`，在滚动条左边缘左侧 1px（逻辑 X=1376）补画一条 `_grid.GridColor`（104,173,255）竖线；分组标题行仍走原"色带填充 + 蓝色下边线"逻辑，不画竖线

### 为什么这么改
- V1.54h 关闭滚动条 `ShowLeftLine` 后，数据行最右侧也失去了表格右边界竖线，观感上"表格右边没有封口"
- 用户要求：**数据行最右边缘要有竖线（表格右边界），但分组标题行（区域标题行）不要**——不能直接恢复 ShowLeftLine（它会把分组标题行也画上线，回到 V1.54g 老 bug），所以改为在 RowPostPaint 里只对非分组行补画

### 优化点
- 竖线颜色与数据行 cell border（GridColor=104,173,255）完全一致，视觉统一
- X 坐标动态取 `_gridScrollBar.Bounds.Left - 1`，不写死像素，表格尺寸变化也能自动跟随
- 像素级验证：所有数据行 X=1376 为 `104,173,255`，所有分组标题行仍为标题浅蓝 `237,243,253`（无竖线）

## V1.54i — 设置窗口去掉"搜索配置项："标题，搜索框与分组标题文字严格左对齐（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` — **删除搜索框左侧的"搜索配置项："文字标题**（多余，输入框自带占位符"输入关键字过滤配置项"已足够示意），并让搜索框左边缘与下面"基础配置"等分组标题文字左边缘**逐像素对齐**：
  - 删除 `SetupSearchBox` 里的 `lblSearch` 控件；`_txtSearch` 左移并保持右边缘 450 不变（X=8, 宽 442），清除按钮 X=454 不动、与文本框间距 4px 不变
  - **对齐推导**（实测 pnlScroll.Padding.Left=18，注释里旧的 12 是错的）：分组标题文字左边缘在 pnlScroll 客户区 = Padding.Left + 8（Grid_CellPainting 给 colKey 文字留 8px 左内边距）；pnlSearch 为 Dock=Top，其左边缘 = Padding.Left；故 `_txtSearch.X = Padding.Left + 8 - Padding.Left = 8`（恒等，与 Padding 无关）
  - 若沿用旧 X=20 会右偏 12px（输入框左边缘在客户区 38 vs 文字 26）

### 为什么这么改
- 用户反馈"搜索配置项"标题多余，直接留输入框即可；且要求输入框左边缘与"基础配置"文本左边缘对齐

### 优化点
- 界面更简洁，少一个标签；搜索框与下方分类标题形成统一左边界线（像素级对齐已验证 diff=0）

## V1.54h — 设置窗口"分组标题行最右侧竖线"根治：关闭滚动条左侧线（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` — **找到 V1.54f/g 一直没生效的根因并真正修掉"标题行最右侧竖线"**：
  - 之前的认知是"cell border 画在 `_grid.Right` 那一像素，RowPostPaint 覆盖宽度差 1px"，于是反复调覆盖右边界（V1.54f 用 `pnlScroll.ClientSize.Width`、V1.54g 用 `_grid.Width + 1`），但用户仍能看到竖线
  - **真凶**：SunnyUI `UIDataGridView` 内置一个 `UIScrollBar` **子控件**，覆盖在表格右边缘（最后一列右边界 ~ 表格右边界，约 X=918~936 逻辑像素）。它默认 `ShowLeftLine = True`，在 X=918 画一条 `80,160,255` 的蓝色竖线，横跨整张表格**每一行**——分组标题行的浅蓝色带最右侧也被切出一条竖线
  - 为什么之前盖不住：`RowPostPaint` 的 Graphics 被裁剪在行显示矩形内（X < 919），`_grid.Width+1` 的填充根本画不到那一像素；且 `UIScrollBar` 是子控件，永远绘制在表格内容**之上**，RowPostPaint/CellPainting 都压不过它
  - **修复**：`CreateGrid` 里找到该 `UIScrollBar` 子控件并 `ShowLeftLine = false`（该子控件随表格创建即存在，无需等 HandleCreated）。竖线彻底消失，标题色带一路延伸到滚动条处
  - 顺手把 `Grid_RowPostPaint` 里 V1.54g 那段"扩 1 像素"的误导性注释改写为真实机制说明

### 为什么这么改
- 用户反馈（V1.54f 时代起一直存在）："基础配置 这行最右侧还有表格的竖线，下面的很多区域标题的右侧都有这个问题"。之前几版都以为是 cell border 覆盖不彻底，实际是滚动条子控件的左侧线，方向就找错了
- 关闭 `ShowLeftLine` 是最小改动：不动列宽/覆盖逻辑，只去掉那条多余的装饰竖线

### 优化点
- 分组标题行最右侧不再有竖线，色带视觉上横跨整表、真正"不在表格内"
- 数据行右侧也更干净（原滚动条左缘的蓝色竖线一并消失，只剩浅蓝轨道），观感统一
- 通过像素级验证：修复前 X=1377（物理像素）为 `80,160,255` 竖线，修复后变为滚动条轨道 `243,249,255`

## V1.54c — 设置窗口分组标题行去掉表格分割线（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` — **分组标题行去掉列间垂直线、保留上下水平线**：
  - **首发版（未生效）**：仅在 `CellPainting` 自绘分组标题行 + `e.Handled = true`，但 SunnyUI `UIDataGridView` 内部在 `CellPainting` 返回后还会自己补画 cell border / gridline，导致列间垂直线仍可见
  - **二次修复（去掉全部线）**：再补 `RowPostPaint` 用浅蓝覆盖整行矩形 + 上下 1px，但用户反馈"上下那条横线还是要的，不然整个表格看起来好丑"
  - **本版（最终）**：在 `RowPostPaint` 阶段用浅蓝覆盖**整行矩形但上下边各内缩 1px**——只抹掉列间垂直线、保留 DataGridView 默认的上下水平线
  - **最终调整（横线改蓝色）**：用户反馈默认的黑色/灰色水平线"很丑"，改为在 `RowPostPaint` 里**自己用蓝色 (`214,229,255`，与表头边框同系) 重画**上下两条水平线，不再依赖 DataGridView 默认 cell border

## V1.54g — 标题行右侧竖线 / 上边叠色深度修复（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` — **V1.54f 修复未生效 + 上边横线叠色修复**：
  - **V1.54f 没生效的根因**：之前用 `pnlScroll.ClientSize.Width` 作覆盖右边界，但 `RowPostPaint` 的 Graphics 坐标系实际是 `_grid` 控件的，`pnlScroll.ClientSize.Width` 值超出 `_grid` 实际可绘范围；且 cell border 画在 X=`_grid.Width` 那一像素（半开区间），之前覆盖矩形 Width=`_grid.Width` 漏掉那一像素
  - **修复**：覆盖右边界改为 `_grid.Width + 1` 像素（Graphics 坐标系下），正好覆盖到 `_grid.Right` 位置那条 cell border
  - **上边叠色修复**：之前同时画上下两条蓝色线，**上边线**与 DataGridView 在标题行顶画的 cell border 叠在同一像素 → 颜色叠加"深很多"。改为**只画下边线**（用户明确要求"标题下面的横线要蓝色"），上边线直接用 DataGridView 默认 cell border（与数据行颜色一致）

### 为什么这么改
- 用户反馈 V1.54f "没生效" + "基础配置这些区域标题上面的表格横线好像多画了一次是不是？颜色明显深很多"

### 优化点
- 标题行最右侧的竖线真正消失（覆盖到 _grid.Right 那一像素）
- 上边横线与数据行 cell border 同色（无叠色），下边横线保持深蓝（色带延伸）
- Graphics 坐标系明确为 _grid 控件，不再误用 pnlScroll 坐标系

## V1.54f — 标题行最右侧残留垂直线修复（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` — **覆盖范围扩展到 pnlScroll.ClientSize.Width**：
  - 之前 `Grid_RowPostPaint` 里 `rowRect.Width = _grid.Width`，只覆盖到 `_grid.Right`
  - DataGridView 在 `_grid` 右边缘外侧还会画一条 cell border（垂直线），导致"基础配置"等每个标题行最右侧仍有一条竖线
  - 改为 `coverRight = pnlScroll.ClientSize.Width`，覆盖矩形和上下水平线都延伸到 pnlScroll 右边缘

### 为什么这么改
- 用户反馈"基础配置 这行最右侧还有表格的竖线，去掉，下面的很多区域标题的右侧都有这个问题"
- RowPostPaint 的 Graphics 是 pnlScroll 级别的（不是 _grid 级别），所以可以画到 pnlScroll 整个宽度

### 优化点
- 标题色带现在横跨整个 pnlScroll 宽度（从 X=0 到 pnlScroll.Right），右侧不再有残留竖线
- 上下蓝色水平线也跟着延长

## V1.54e — 搜索框与分组标题对齐 + 标题横线改为深蓝（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` — **搜索框与表格分组标题对齐 + 字号一致**：
  - `lblSearch` X 14 → 20（pnlScroll.Padding.Left=12 + colKey 文字左内边距 8 = 20），与下面"基础配置"等分组标题完美左对齐
  - `lblSearch` 字体 11F Bold → **10F Bold**（与分组标题行同款），视觉上"搜索配置项："和"基础配置"是同一族标题
  - `_txtSearch` 文本框 X 124 → 130（左移 6px 保持与 label 起点对齐），字体 11F → 10F
  - `_btnClearSearch` 清除按钮 X 448 → 454（左移 6px 保持与文本框的相对间距）
- `Dialogs/SettingsForm.cs` — **标题行上下水平线颜色修正**：
  - 之前用 `214,229,255`（极浅蓝，视觉接近白），用户反馈"颜色不对"
  - 改为 `48,119,238`（与标题文字同色，深蓝），视觉上与"基础配置"等标题字同色，是"标题带"的延伸

### 为什么这么改
- 用户反馈"搜索配置项 和 下面的 基础配置 左侧对齐，字体大小一样" + "标题下面的横线要蓝色"
- 之前搜索 label 在 X=14（pnlScroll 容器内）、表格第一列 colKey 在 pnlScroll.Padding.Left+8=20（容器内 X 坐标），错位 6px；且字号 11F vs 10F 不一致
- 横线 `214,229,255` 太浅，视觉上几乎看不到，不算"蓝色"

### 优化点
- 搜索框与表格标题完美对齐（X 20 + 字号 10F Bold），整张设置窗口视觉一致
- 标题横线改为与标题文字同色（深蓝 `48,119,238`），与标题色带融为一体

## V1.54d — 设置窗口表格与窗口边缘留出左右空隙（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.Designer.cs` — **`pnlScroll.Padding = (12,0,12,0)`**：让内部 `_grid`（仍 `Dock=Fill`）相对 pnlScroll 边缘左右各缩 12px，从而表格与窗口左右各留约 12px 空白带
- 之前 `pnlScroll` 无 padding、`_grid` Dock=Fill 撑满，表格左右边缘几乎贴窗口边缘，缺空隙；现在右侧已有 pnlScroll RectColor 边框做分隔，左侧也补上对称空隙

### 为什么这么改
- 用户反馈"表格的左边缘离整个窗口的左边缘太近了，稍微有点空隙吧，就像右边那样"
- 用 Padding 是最小侵入：不动表格列宽、不动控件结构，仅容器留白

### 优化点
- 表格左右对称，视觉上"居中悬浮"在中部

### 为什么这么改
- 用户反馈 V1.54c 首发版"目前还没有搞好"
- SunnyUI UIDataGridView 走自己的 OnPaint，单纯靠 e.Handled=true 拦不住；用 RowPostPaint 主动覆盖是 SunnyUI 自定义控件的标准做法

### 优化点
- 标题行从视觉上完全脱离表格样式（无列间垂直线、无上下水平线）
- 不改变数据行任何样式（RowPostPaint 跳过非分组行）
- 文字重画在覆盖层之后，保证标题文字仍清晰可见

## V1.54b — IO 备用通道映射弹窗箭头加粗 + 弹窗适度加宽（2026-08-09）

### 改动范围
- `Controls/IoMappingEditorPopup.cs` — **箭头列字符加粗 + 弹窗适度加宽**：
  - **加粗（V1.54 续）**：V1.54 首发版表头与数据行箭头都用"微软雅黑 12F, Regular"，但用户反馈"和下面还是有点差别"。根因是"→"是细线条字符、微软雅黑 Regular 视觉偏纤细，**数据行与表头都改 12F, Bold**，像素级一致；自绘路径（`Dgv_CellPainting`）与数据列 `DefaultCellStyle.Font` 同步更新
  - **加宽**：弹窗 `ClientSize` 560×268 → **640×268**；表格宽 536 → **616**；列宽 148+92+56+148+92=536 → 172+104+60+172+104=612。**根因**：原 5 列总宽 536 等于 `dgv.Width`，最右侧"新通道"列十六进制微调框按钮被裁切；现表格宽 616（多 4px 余量），刚好不裁切
  - 提示 `lblHint` 宽度 536 → 616 同步；取消/确定按钮重新靠右（398/466 → 476/546）

### 为什么这么改
- 用户反馈之前加太多（720 太宽），只需要刚好看到右侧边缘即可

### 优化点
- 弹窗从 720 缩回 640，刚好够用不臃肿
- 箭头表头与数据行像素级一致（加粗、12F、48,48,48、居中）

## V1.54 — IO 备用通道映射弹窗表头箭头样式自绘修复（2026-08-09）

### 改动范围
- `Controls/IoMappingEditorPopup.cs` — **表头箭头与数据行箭头样式彻底一致（自绘）**：
  - V1.53 通过 `_dgv.Columns["colArrow"].HeaderCell.Style.Font/ForeColor/Alignment` 子属性赋值想让表头箭头"→"与数据行一致（微软雅黑 12F、未加粗、黑色 48,48,48、居中），但 SunnyUI `UIDataGridView` 下 `HeaderCell.Style` 仍会被 `ColumnHeadersDefaultCellStyle`（9 号**加粗**、左对齐）覆盖——子属性赋值不能整段替换父样式，且加粗属性必须显式 `FontStyle.Regular` 才会去除。效果上表头"→"还是 9 号加粗，与下方数据行的 12 号未加粗箭头观感割裂
  - 改为 **`CellPainting` 自绘该列表头**：用 `e.Paint(CellBounds, Background|Border|SelectionBackground)` 走默认表头背景/边框，再用 `TextRenderer.DrawText` 以"微软雅黑 12F、`FontStyle.Regular`、黑色 48,48,48、居中"画"→"；表头与数据行像素级一致

### 为什么这么改
- 试过把 `ColumnHeadersDefaultCellStyle.Font` 直接改成 12F 也会同时影响"原寄存器/原通道/新寄存器/新通道"四列表头（这些列要求 9 号加粗，标题文字与数据列对齐明确），不可行
- 试过 `colArrow.HeaderCell.Style.Font = new Font(..., 12F, FontStyle.Regular)` 仍被 `ColumnHeadersDefaultCellStyle`（9F,Bold）继承下来（实测表头依然加粗、9 号）
- 自绘只针对箭头这一列的表头单元格，最小侵入、不污染其他列表头

### 优化点
- 表头箭头与数据行箭头视觉完全一致（字号/字色/居中/未加粗）
- 仍然走 SunnyUI 默认表头背景色（浅蓝 237,243,253）与边框，与其他表头保持风格统一
- 注释里把"V1.53 为什么没生效"也写清楚，后续如果要把同样套路迁到其他列可直接参考

## V1.53 — 系统设置窗口滚动卡顿根治 + 复制气泡 ToolTip 修复（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` + `SettingsForm.Designer.cs` — **设置窗口滚动卡顿根治**：
  - 原实现把 8 个业务分类做成 **8 个独立 UIDataGridView**，放进 `pnlScroll`（SunnyUI UIPanel + AutoScroll）整页滚动。内容总高数千像素，滚动时 WinForms 要逐帧**物理移动 8 个重量级表格窗口并整块重绘**，必然卡顿（与主视图 V1.50 把 72 面板合并为单画布同理）
  - 改为**合并为 1 个 UIDataGridView**：分类标题不再用 UILine 分隔条，改用表格内的"分组标题行"（浅蓝底深蓝粗体，新增 `AddGroupRowStyle`）；表格 `Dock=Fill` 撑满 pnlScroll，滚动由 DataGridView 自身处理（**虚拟化，只重绘可见行**），pnlScroll 关闭 AutoScroll。搜索过滤（整组隐藏）/保存遍历（分组行跳过）/长按复制/IP·IO 映射弹窗全部适配单表格
- `Dialogs/SettingsForm.cs` — **长按复制气泡 ToolTip 不显示修复**：
  - 原用无坐标重载 `Show(text, window, duration)`，会把气泡定位到窗口默认位置（首次可能落到屏幕角落）；且 `CellMouseUp` 里同步 Show 会被 DataGridView 刚释放的鼠标捕获干扰，导致"已复制"气泡看不到
  - 改为**带坐标重载** `Show(text, Point, 1500)`（与主视图悬停提示同一可靠路径，锚点 = 光标右下 12px），`MouseUp` 里用 `BeginInvoke` 延迟到消息链处理完再弹，`OnShown` 预激活也改带坐标版本，并设 `ShowAlways=true`（模态对话框内也可靠显示）
  - **再次修复（宿主窗口改为窗体自身）**：首版气泡挂在 DataGridView 上，其内部窗口结构复杂，Show 的弹窗消息可能被表格窗口干扰导致仍不渲染；改为宿主窗口用 `SettingsForm` 本身（this，与主视图悬停提示一致），锚点取 `this.PointToClient(Cursor.Position)+12px`，Show 前先 `Hide` 清掉 ToolTip 残留显示状态
  - **提示时机（长按即弹，无需等松开）**：气泡由"松开鼠标后弹出"改为"长按到点（700ms，行业常规 500~800ms）复制成功即弹"；松开鼠标时再做一次兜底调用（`_pendingCopyTip` 已消费则空转，不会重复弹），气泡停留时长 1500ms→2500ms，保证按住时也能看清
- `Controls/IoMappingEditorPopup.cs` — **IO 备用通道映射弹窗箭头列样式一致**：表格中间箭头列（→）表头原本走全局表头样式（9 号加粗、左对齐），与数据行箭头（12 号黑色居中）字号/加粗/位置都不一致；单独覆盖该列 `HeaderCell.Style` 为与数据箭头完全一致（微软雅黑 12F、黑 48,48,48、居中），数据行箭头颜色同步统一为黑色（与正文同色）

### 为什么这么改
- 用户反馈设置窗口上下滑动很卡顿、ToolTip 不显示；两者都源于"多重量级控件 + 不可靠的 ToolTip 重载"两个架构层问题
- 单表格虚拟化滚动是 WinForms 大数据量滚动的标准做法，与项目 V1.50 主界面"单画布"优化思路一致

### 优化点
- 滚动只重绘可见行，彻底消除 8 表格整块重绘卡顿；分组标题行固定 30px、数据行按内容换行自动定高，长说明文本仍完整显示
- 搜索过滤、保存校验、IP/IO 映射弹窗、长按复制等行为与 V1.52 完全一致，仅实现层面迁移到单表格
- 复制气泡改为与主视图相同的可靠 ToolTip 路径，模态窗口内也能正常弹出

## V1.52 — 工位网格值框文字内边距 + View 界面注释补齐（2026-08-09）

### 改动范围
- `Models/PanelLayoutConfig.cs` + `bin\Debug\PanelLayout.json` — **值框文字左内边距**：新增 `ValueTextLeftPadding`（默认 6px），值框坐标不变，仅让框内文字与左边框留出间隔（解决"文字贴边/紧贴"观感）；该值可在 PanelLayout.json 中自行微调
- `Views/WorkstationGridView.cs` — `DrawValueBox` 绘制文字时矩形左移内边距（宽度同步缩短，文字不溢出右边框）；类头部注释新增**界面 ASCII 图**（整体网格 + 单面板内容布局 + 坐标标注 + 状态块配色说明），后续改界面可直接把该注释贴给 AI
- `Dialogs/CommunicationTestForm.cs` / `FanTestForm.cs` / `LoginForm.cs` / `ChangePasswordForm.cs` / `UserManagementForm.cs` / `HistoryRecordForm.cs` / `SettingsForm.cs` — 头部注释**补齐界面 ASCII 图**（原来只有文字描述或无布局说明），与 RecipeManagerForm 风格统一

### 为什么这么改
- 用户反馈值框内文字"紧贴左边界"；**首版方案（右移值框 X 57→70）会连带整个框移动，观感是"文本框左边界跟着文本移动"，被用户否决**，改为只加文字内边距、值框本身不动
- 界面图注释让 AI 助手（无法看图）能凭文本理解各窗体布局，便于后续直接按注释改界面

### 优化点
- 文字内边距在配置文件中可调，现场无需重新编译
- 值框坐标与 V1.51 完全一致，无布局错位风险

## V1.51 — 工位网格文字"糊成一坨"修复 + 布局外部化（2026-08-09）

### 改动范围
- `Views/WorkstationGridView.cs` — **重写绘制逻辑**：
  - **修复文字模糊/叠糊**：原实现 `OnPaint` 用 `g.TranslateTransform` 平移坐标系后再调 `TextRenderer.DrawText` 绘制文字，TextRenderer 走 GDI 绘制路径，与 Graphics 坐标变换叠加时位置/尺寸错乱，文字溢出到相邻元素上互相叠加（"糊成一坨"）。现在全部元素（背景/状态块/值框/标签/按钮/文字）一律改为**绝对坐标**绘制（元素坐标 = 面板左上角 + 设计坐标），彻底去掉 Transform 与 GDI 文字混用
  - **字体显式创建**：正文改用独立的 `_panelFont`（取自布局配置，默认微软雅黑 9pt），不再用 `this.Font`（后者继承主窗体 AutoScale 缩放字体，与固定像素矩形不匹配导致文字溢出）
  - **布局外部化**：面板坐标/颜色/字号/按钮与提示文字全部改读 `PanelLayoutConfig`，不再写死常量；`Configure` 首次运行时自动向程序目录导出默认 `PanelLayout.json`，现场改配置文件即可微调界面，无需重新编译
- `Models/PanelLayoutConfig.cs` — **新增布局配置模型**：面板网格尺寸、面板内各元素坐标（RcPower/RcWorkState/RcVacuumOpen/RcPressureValue/RcSNValue/RcRecipeValue/RcDelayStart*/RcSetButton/RcSelectBox/标签位置）、字体（字体名/正文字号/标题字号/标题加粗）、颜色（"R,G,B"字符串，覆盖背景/状态块/按钮/边框等全部配色）、提示文字；提供 `LoadOrDefault`（文件缺失/损坏回退默认值）与 `SaveDefault`（导出配置）；配套 `ElementRect`/`ElementPoint` 可序列化坐标类
- `Views/WorkstationGridView.Designer.cs` — Dispose 补充释放 `_panelFont`
- `AgingTestSystem.csproj` — 注册 `Models/PanelLayoutConfig.cs`

### 为什么这么改
- 用户反馈自绘画布上文字"看不清、糊成一坨"：根因是 TextRenderer（GDI）与 `g.TranslateTransform`（GDI+ 变换）混用导致文字绘制错乱，叠加到相邻元素上
- 同时把用户多次要求的"改坐标/改色/改字号"诉求从改代码升级为改配置文件，降低现场维护门槛

### 优化点
- 默认配置值与历史版本布局完全一致，升级后界面无感变化
- 布局配置只解析一次（构造时），绘制热路径零字符串解析开销

## V1.50 — 主界面工位网格滚动撕裂彻底解决：单窗口自绘大画布（2026-08-09）

### 改动范围
- `Views/WorkstationGridView.cs` + `WorkstationGridView.Designer.cs` — **新增自绘大画布控件**：整个网格（8列×9行面板 + 行全选按钮列）合并为 **1 个 UserControl**，尺寸 = 内容总尺寸（8×245+80 宽、9×225 高），由 `OnPaint` 按坐标绘制全部面板内容与行全选按钮；`UpdateAll`/`UpdateSingle` 只改内存字段 + `Invalidate`，并支持可见区域局部重绘（按 ClipRectangle 计算行列范围）；交互（长按选中/设置按钮/选中框/行全选/悬停提示）全部用坐标命中实现
- `Views/MainForm.cs` — `CreateWorkstationPanels` 重写：删除 TableLayoutPanel + 72 个面板 + 行全选按钮的创建逻辑，改为创建 1 个 `WorkstationGridView` 放入外层 `Panel.AutoScroll` 滚动容器（容器反射开启双缓冲）；`_panelViews`/`_rowSelectButtons` 两个字典字段及 `BtnSelectRow_Click`/`UpdateRowSelectButton`/`UpdateSelectionBoxVisibility`/`Panel_ClearAllSelectionRequested` 等方法整体删除（逻辑已内聚到 GridView 内部）；数据更新改走 `_gridView.UpdateAll`/`UpdateSingle`；`Panel_OnSetClicked` 改用 GridView 的 `SetSelected`/`GetSelectedDeviceIds`；`ShowBatchRecipeForm`/`GetSelectedDeviceIds` 改读 GridView 选中集合；GridView 行全选动作通过 `OnLog` 事件通知主窗体写日志
- `Views/WorkstationPanelView.cs` + `.Designer.cs` + `.resx` — **删除**：功能完全被 WorkstationGridView 替代，项目内已无任何实例化调用（对齐 V1.44/V1.45 移除死代码惯例）；csproj 相应移除三个文件的项目引用
- `AgingTestSystem.csproj` — 注册 `WorkstationGridView.cs` / `WorkstationGridView.Designer.cs`，移除 WorkstationPanelView 三件套
- `README.md` — 目录结构表把 WorkstationPanelView 条目替换为 WorkstationGridView

### 为什么这么改
- V1.49 把每面板内部 13+ 子控件改为自绘，滚动时仍需逐帧移动 72 个面板窗口，拖动滚动条仍有撕裂/卡顿
- V1.50 改为 RecyclerView 同源的"单窗口大画布"：滚动时系统只需移动 **1 个窗口**（内存 BitBlt 移动位图），72 个面板全部由 OnPaint 按坐标绘制且只重绘可见区域 → 无撕裂、无卡顿

### 优化点
- **完全不影响 1Hz 全量实时刷新与监控**：`UpdateAll` 只改内存字段 + Invalidate，1Hz 全量刷新开销极小
- 行全选/选中交互/悬停提示与 V1.49 行为完全一致，只是实现从"多控件事件"迁到"坐标命中"
- 后续若表数量继续增加（数百台），可按相同思路再做"按屏虚拟化"（只保留可见面板），当前 72 台规模不需要

## V1.49 — 主界面工位网格滚动撕裂优化：面板自绘重构（2026-08-09）

### 改动范围
- `Views/WorkstationPanelView.cs` + `WorkstationPanelView.Designer.cs` — **面板自绘重构**：原每面板 13+ 个子控件（Label/TextBox/Button/选中指示）全部删除，改为单个 UserControl 由 `OnPaint` 按坐标自绘全部内容（设备编号/上电灯/工作状态/真空压力/SN/配方/延时/设置按钮/选中框）；"设置按钮、选中框"等交互改用坐标命中（hit-testing），长按选中/单击切换/状态块悬停提示（ToolTip）逻辑全部保留；面板开启双缓冲
- `Views/MainForm.cs` — 主窗体与工位网格 `TableLayoutPanel` 开启双缓冲（TableLayoutPanel 的 `DoubleBuffered` 受保护，通过反射开启）

### 为什么这么改
- 原实现 72 面板 × 13+ 控件 ≈ 936 个控件窗口。WinForms 滚动时 ScrollableControl 要逐帧移动这些子控件窗口（MoveWindow），开销巨大，拖动滚动条必然撕裂/卡顿——双缓冲只能减轻"重绘闪烁"，救不了"移动窗口"本身，因此第一阶段"TextBox 换 Label + 三层双缓冲"现场实测无改善
- 自绘后 72 面板 = 72 个顶层控件，滚动时只需移动 72 个窗口，性能提升一个数量级，撕裂基本消除

### 优化点
- **完全不影响 1Hz 全量实时刷新与监控**：`UpdateData` 只改内存字段 + `Invalidate()`，72 面板全量刷新开销极小；无任何"滚动暂停刷新"逻辑（该方案会滞后数据，已弃用）
- 后续若表数量继续增加（数百台），可按相同思路再做"按屏虚拟化"（只保留可见面板 + 滚动回收复用），当前 72 台规模不需要

## V1.48 — 主界面技术员权限字体颜色加深（2026-08-09）

### 改动范围
- `Views/MainForm.cs` — `UpdatePermissionDisplay` 中技术员角色名颜色由 `Color.SkyBlue`（天蓝，偏浅）改为 `Color.RoyalBlue`（深蓝，更醒目）；相关注释同步更新
- `Views/MainForm.Designer.cs` — 两处"天蓝"注释改为"蓝"

### 为什么这么改
- 天蓝在浅色顶栏上对比度低，不够醒目；深蓝既有辨识度又与管理员红色、操作员绿色区分明显

## V1.47 — 用户管理窗体"用户名"改为可编辑下拉框，默认修改已有账号（2026-08-09）

### 改动范围
- `Dialogs/UserManagementForm.Designer.cs` — 删除独立的"账号"下拉框（cboAccount）与"新用户名"文本框（txtNewUsername），合并为可编辑下拉框 `cboUsername`，标签由"新用户名"改为"用户名"；窗体高度相应收窄，密码输入行上移
- `Dialogs/UserManagementForm.cs` — 账号列表直接填入 `cboUsername`（点击展开列出当前角色全部账号）；`GetSelectedAccount` 改为：下拉选中项优先 → 文本匹配已有账号兜底 → 回退到上次下拉选中的账号（作为改用户名目标）；新增 `_lastSelectedAccount` 记忆字段；"应用修改"默认场景是改已有账号密码，用户名框保持原样即只改密码，输入新名则改名

### 为什么这么改
- 原布局"账号下拉框 + 新用户名文本框"职责重叠且易混淆：此窗体默认用途就是修改已有账号（新增账号有独立"添加账号"按钮），"新用户名"叫法会让管理员误以为在此新增账号
- 改为可编辑下拉框后：下拉即"选要改哪个账号"，保持原样点应用=只改密码，直接输入新名=改名，一个控件承载两种操作，交互更直观

### 优化点
- 切换角色时下拉框尽量保持上次选中的用户名；应用修改成功后保持选中该账号，便于连续操作
- 删除/添加账号后列表自动刷新，新添加账号自动填入下拉框

## V1.46 — 操作员/技术员/管理员均可修改自己的密码（2026-08-09）

### 改动范围
- `Services/UserManager.cs` — 新增 `ChangeOwnPassword(oldPassword, newPassword)`：任意已登录角色修改自己密码，须验证当前密码（防止他人在无人值守时篡改）；新密码至少4字符、不得与当前密码相同；修改成功后自动清除该角色记住的登录信息（避免下次自动填充旧密码导致登录失败）。原 `UpdatePassword`（管理员改他人密码，无需验旧密码，用于忘记密码重置）保持不变
- `Dialogs/ChangePasswordForm.cs` + `ChangePasswordForm.Designer.cs` — 新增修改密码对话框：显示当前登录用户，输入当前密码/新密码/确认密码，逐项校验后调用 `ChangeOwnPassword`；Esc 取消
- `Views/MainForm.cs` — 用户权限下拉菜单在任意角色已登录时追加"修改密码"菜单项（未登录不显示），成功后写日志
- `AgingTestSystem.csproj` — 注册新增的两个窗体文件

### 为什么这么改
- 原设计仅管理员能改密码，操作员/技术员密码遗忘或需要定期更换时只能等管理员重置，流程繁琐
- 符合工业软件通行做法：所有用户可改自己密码（验旧密码）；管理员可重置其他账号密码（不验旧密码），同时管理员也能改自己的密码

### 优化点
- 改自己密码必须验证当前密码，避免机器无人值守时被他人随意改密
- 改密后自动清除记住密码，杜绝旧密码残留导致自动填充登录失败

## V1.45 — 移除未被使用的单台手动控制窗体 DeviceManualForm（2026-08-09）

### 改动范围
- 删除 `Dialogs/DeviceManualForm.cs`、`DeviceManualForm.Designer.cs` 两个文件（项目内从未实例化调用，属死代码）
- `AgingTestSystem.csproj` — 移除上述文件的项目引用
- `Services/IoMapBuilder.cs` — 注释里对 DeviceManualForm 的说明已过时，顺手去掉

## V1.44 — 移除已停用的启动 Splash 页面及其图片资源（2026-08-09）

### 改动范围
- `Program.cs` — 删除 `ShowSplashScreen()` 方法及其相关注释（含类注释里修复 L3 说明、Main 里的调用注释），并移除随之不再使用的 `using System.Threading`
- 删除 `Views/mForm_Progress.cs`、`mForm_Progress.Designer.cs`、`mForm_Progress.resx` 三个文件
- `AgingTestSystem.csproj` — 移除上述文件与 `Resources` 下两张启动图（`华际光电(1)(1).png`、`华际光电(1)(1)(1).png`）的项目引用
- `Properties/Resources.resx` / `Resources.Designer.cs` — 移除两张图片的嵌入资源与对应访问属性

### 为什么这么改
- 启动流程早已改为直接进入主界面（Splash 调用被注释），此功能不再使用，属历史遗留死代码，彻底删除避免维护困惑

## V1.43 — 公共参数窗口负压值输入框改为数值框（支持正负数）（2026-08-09）

### 改动范围
- `Dialogs/CommonParameterForm.Designer.cs` — `txtThreshold`（TextBox）改为 `nudThreshold`（NumericUpDown）：范围 -9999~9999（支持正负数）、保留 1 位小数、步进 1、默认 -95
- `Dialogs/CommonParameterForm.cs` — 保存逻辑去掉"非空/非数字"文本校验（NumericUpDown 天然保证输入为有效数字），直接读取 `Value`；居中定位代码同步改引 `nudThreshold`

### 为什么这么改
- 原 TextBox 需手输数字且无法防止非法字符；改为数值框后可点上下箭头调整、输入更直观，且天然限制范围，杜绝误输非法值

### 优化点
- 支持正负数（负压现场为负值，但需求要求正负数都允许）
- 保留 1 位小数（如 -95.5），与 `SetAllBarometerThresholds` 接收 decimal 的能力一致

## V1.42 — 登录窗体新增"记住密码"功能（2026-08-09）

### 改动范围
- `Dialogs/LoginForm.Designer.cs` — 密码框与按钮之间新增"记住密码"复选框，按钮/窗体高度相应下移
- `Dialogs/LoginForm.cs` — 窗体加载时读取该角色记住的登录信息并自动填充用户名、密码、勾选复选框；登录成功后按勾选状态保存或清除记住信息
- `Services/UserManager.cs` — 新增记住密码的读写：`GetRememberedLogin` / `SaveRememberedLogin` / `ClearRememberedLogin`，按角色分别存储，持久化到程序运行目录的 `RememberedLogin.json`；密码以 Base64 混淆存储（仅演示，非安全加密）
- `.gitignore` — 新增忽略 `RememberedLogin.json`（含密码的运行时用户数据，不入库）

### 为什么这么改
- 现场操作员/技术员反复切换权限登录，每次手动输入账号密码繁琐且易输错；记住密码后登录只需确认或输入密码即可，操作更快

### 优化点
- 记住信息按角色分别保存：切换为操作员/技术员/管理员时各自自动填充，互不干扰
- 未勾选"记住密码"登录成功时会自动清除该角色已记住的信息，避免残留
- 用户名自动匹配到下拉框已有账号则高亮选中，账号已删除时回退为手动输入值

## V1.41 — 用户账号支持多账号：登录下拉选择 + 管理界面增删改（2026-08-09）

### 改动范围
- `Services/UserManager.cs` — 数据模型由"每角色单账号"扩展为"每角色账号列表"（操作员/技术员支持多账号，管理员仍仅一个账号）；登录改为在目标角色的账号列表中匹配用户名+密码；`UpdateUsername`/`UpdatePassword` 改为针对指定账号对象修改；新增 `AddAccount`（添加账号，管理员唯一性校验）、`RemoveAccount`（删除账号，每角色至少保留一个、管理员账号禁止删除）、`GetAccounts`（获取角色下全部账号，供下拉框使用）；加载 `Users.json` 时按角色分组，管理员仅保留第一个账号（防止手改出多个）
- `Dialogs/LoginForm.cs` + `LoginForm.Designer.cs` — 用户名输入框由 TextBox 改为下拉框（ComboBox），加载时自动列出该角色已有账号并默认选中，仍可手动输入；登录校验兼容下拉选择值
- `Dialogs/UserManagementForm.cs` + `UserManagementForm.Designer.cs` — 新增"账号"下拉框列出该角色全部已有账号；新增"添加账号"/"删除账号"按钮（添加时弹出用户名/密码输入窗口）；"应用修改"改为针对当前选中账号执行；切换角色/账号时自动刷新列表并重置输入框

### 为什么这么改
1. **原实现每角色只有一个账号**：用户管理窗体只能改一个账号，多人共用同一角色时只能共用一套用户名密码，不便于区分操作记录。
2. **需求明确要求登录时"读取已有账号、下拉选择"**：把用户名输入改为下拉选择已有账号，减少手输错误；同时管理员账号有且仅有一个。

### 优化点
- 用户名在全部角色账号内保持唯一；删除账号有确认提示且每角色至少保留一个；若删除的是当前登录账号会自动登出
- 登录下拉框默认选中第一个账号（管理员登录即选中 admin），操作路径更短
- `Users.json` 格式不变（仍是 `List<UserAccount>`），旧数据无缝兼容，管理员重复账号在加载时自动去重

## V1.40 — 系统设置保存后热生效，无需重启（结构型配置除外）（2026-08-09）

### 改动范围
- `Dialogs/SettingsForm.cs` — 保存成功后把非结构型配置**就地回写内存中的 DeviceConfig 实例**（主窗体传入的同一引用），并把本次保存的配置项 key 集合暴露给主窗体（`SavedKeys`）；弹窗改为分层提示：只有结构型配置改动时才提示"需重启程序后生效"，其余提示"已即时生效"。新增结构型 / 各连接参数分类集合（`StructuralKeys` / `BarometerConnectionKeys` / `IoConnectionKeys` / `FanConnectionKeys` / `ScannerConnectionKeys`），新增 `ApplyChangesToConfig` / `ConvertConfigValue`（反射按属性类型转换，支持 0x 十六进制地址、IO 映射表、候选 IP 列表）
- `Views/MainForm.cs` — 设置窗口关闭后调用 `ApplySettingsHotReload`：采集间隔更新主定时器；气压表串口 / 耦合器 / 送风机 / 扫码枪连接参数改动时在后台线程触发重连
- `Services/DeviceManager.cs` — 新增 `ReconnectBarometerReader`（Connect 内部先断开旧串口再按新参数连接）、`ReconnectIo` / `ForceReconnectFan`（即使已连接也先断开，用新 IP/端口/候选列表重连）、`UpdateCollectInterval`
- `Dialogs/SettingsForm.Designer.cs` — 顶部提示文案更新为"保存后立即生效（连接参数自动重连），仅结构型配置需重启"

### 为什么这么改
1. **原实现所有配置改动都要重启才生效**：服务在启动时一次性把 AppSettings 读进 DeviceConfig 后就不再更新，设置窗口只写 exe.config 不回写内存，导致现场改个寄存器地址 / IO 映射都要重启软件，体验差。
2. **各服务每次读写都实时访问 `_config.xxx`**（同一 DeviceConfig 实例）：只要保存后就地回写该实例，业务逻辑类配置（寄存器地址 / IO 映射 / 取反 / 小数位 / 缩放 / 报警阈值 / 老化参数等）立即生效；连接参数（串口 / IP / 端口 / 超时）在回写后触发对应设备重连即生效。
3. **结构型配置不能热改**：设备数量 / 面板布局 / Mock 开关 / 送风机启用影响运行期一次性建立的结构（状态数组、UI 面板、Reader/Controller 实现），热改会造成越界或状态不一致，因此不回写内存、照常写入配置文件并弹窗提示重启生效。

### 优化点
- 弹窗按改动内容区分文案，避免误导（不再一律说"重启程序后生效"）
- 重连均在后台线程执行（`Task.Run`），不阻塞 UI；复用各控制器已有的同步锁，避免与采集线程并发冲突
- 保存弹窗仍只弹一次：结构型提醒已并入设置窗口的保存提示，主窗体不再重复弹

## V1.39 — IO 备用通道映射界面/配置全链路十六进制统一（2026-08-09）

### 改动范围
- `Models/IoOutputChannelRemap.cs` — 通道解析统一为十六进制（带 0x 前缀，如 `@0x0A`），去掉旧的十进制位号分支；内部解析成 0~31 十进制位号供位运算
- `Controls/IoMappingEditorPopup.cs` — 通道微调框加 `0x` 前缀（显示 `0x00~0x1F`，与寄存器风格统一）；保存时通道按十六进制输出（`0x2000@0x0A->...`），配置与界面所见即所得；列宽与提示文案同步调整
- `Controls/DataGridViewNumericUpDownCell.cs` — `DataGridViewHexNumericUpDownCell.ShowPrefix` 注释更新（寄存器/通道均显示前缀）
- `Dialogs/SettingsForm.cs` — `IoBackupChannelMappings` 说明文案更新为"寄存器@通道均十六进制"
- `Views/MainForm.cs` — 备用通道映射解析处注释更新为十六进制格式
- `App.config` — 默认 `IoBackupChannelMappings` 及注释改为十六进制通道（如 `0x2000@0x00->0x2009@0x01`）

### 为什么这么改
1. **界面与配置显示不一致易引发误会**：原实现界面用十六进制微调框（`00~1F`），但保存时把通道转回十进制位号（`@10`），用户输入 `0A` 打开配置文件却看到 `@10`，会怀疑自己输错或软件有 bug。
2. **统一为"界面=配置=十六进制，换算只在代码内部"**：寄存器、通道在配置与界面均以十六进制出现（所见即所得），`IoOutputChannelRemap` 解析时内部再转成 0~31 十进制位号做位运算，对外无感。

### 优化点
- 弹窗提示明确"保存后配置与界面显示一致，无需换算"，消除用户困惑
- 通道显示加 `0x` 前缀后与寄存器风格完全统一，不易把十六进制误读成十进制
- 通道解析只认 `0x` 前缀十六进制（0x00~0x1F），其它写法直接报错，杜绝歧义

## V1.38 — IO 备用通道映射可视化编辑 + 修复设置名称长按复制（2026-08-09）

### 改动范围
- `Controls/IoMappingEditorPopup.cs`（新增）— IO 备用通道映射编辑器：一行一条映射，五列"原寄存器 → 原通道 → 新寄存器 → 新通道"，寄存器（0x0000~0xFFFF）与通道（00~1F）均为十六进制微调框，支持修改/添加/删除
- `Controls/DataGridViewNumericUpDownCell.cs` — 新增十六进制数字单元格 `DataGridViewHexNumericUpDownCell`（编辑时弹出 Hexadecimal NumericUpDown 微调框），支持 `HexDigits`（显示位数）与 `ShowPrefix`（0x 前缀）配置，寄存器与通道共用
- `Models/IoOutputChannelRemap.cs` — 通道号合法范围由 0~15 放宽到 0~31
- `Controls/IpListEditorPopup.cs` — 单元格类由 `DataGridViewIpListCell` 更名/泛化为 `DataGridViewPopupEditCell`（点击弹编辑器），供 IP 列表与 IO 映射共用
- `SettingsForm.cs` — IoBackupChannelMappings 改用弹窗编辑器；修复"设置名称长按复制"气泡不显示
- `AgingTestSystem.csproj` — 注册新控件文件

### 为什么这么改
1. **IO 映射手输易错**：原 IoBackupChannelMappings 是自由文本，需手输"寄存器@位->寄存器@位"（如 `0x2000@0->0x2009@10`），格式/寄存器偏移极易写错。改为弹窗可视化编辑：一行一条映射、左右各显示"寄存器 + 通道"两个十六进制微调框，保存时自动换回原配置格式，既直观又杜绝非法项。
2. **界面与配置同构、无需换算**：界面四列（原寄存器/原通道/新寄存器/新通道）与配置格式"寄存器@位"一一对应，只是把配置里的十进制位号（0~31）显示成两位十六进制（00~1F），保存时再转回十进制位号，与 `IoOutputChannelRemap.ParseAll` 解析格式完全一致，不再依赖起始寄存器地址换算。通道号放宽到 0~31（00~1F），兼容 32 点/模块。
3. **长按复制气泡不显示（根因）**：
   - 长按计时到点（鼠标仍按住、被表格捕获）时调用 `ToolTip.Show`，气泡被鼠标捕获盖住不渲染。改为 Timer 到点只负责复制、先暂存提示内容，等松开鼠标（MouseUp）后再弹出气泡。
   - `ToolTip.Show(..., Point, ...)` 的 Point 是**控件客户端坐标**（内部实现 `windowRect.left + point.X`），原实现误用 `RectangleToScreen` 传了屏幕坐标，气泡被移到屏幕外看不到；且点坐标版首次调用时原生窗口尚未建好会**直接不显示**。改为 `OnShown` 里先空转一次预激活气泡，并改用 `Show(text, window, duration)`（光标定位版，走与悬停提示相同的 SemiAbsolute 路径）——松开鼠标时光标就在单元格上，气泡自然落在单元格附近。
   - 松开鼠标时目标单元格行列被 Timer 重置成了 -1，气泡定位失败直接返回。改为在 MouseDown 时把行列记到独立的 `_pressTooltipRow/_pressTooltipCol`，与复制计时用的 `_pressRow/_pressCol` 分开。

### 优化点
- IO 映射弹窗：原/新寄存器用 4 位十六进制（带 0x 前缀）、原/新通道用 2 位十六进制微调框防误输；中间箭头列只读固定显示 "→"；支持 Delete 键删行；添加按钮直接新增一行空白映射
- `DataGridViewNumericUpDownCell` / `DataGridViewHexNumericUpDownCell` 重写 `Clone()` 带出自定义属性（`Maximum`/`HexDigits`/`ShowPrefix` 等），否则 CellTemplate 克隆成实际单元格时会回落默认值——修复寄存器只显示 2 位、无 0x 前缀的问题
- 删除行逻辑沿用"先收集索引再删"，避免 DataGridView 删除当前行时误删全部
- 设置名称长按复制改为 Timer 触发，按住 700ms 即复制，松开鼠标后气泡提示（气泡定位到单元格正下方）

## V1.37 — 候选 IP 弹窗去掉顶部蓝色标题栏（2026-08-09）

### 改动范围
- `Controls/IpListEditorPopup.cs` — 移除弹窗顶部的蓝色标题栏，改为无标题栏 + 浅灰描边，内容区整体上移紧凑排列

### 为什么这么改
- 蓝色标题栏与弹窗整体白底轻量风格不协调，视觉偏重；去掉后更贴合设置窗口的简洁观感

### 优化点
- 弹窗高度由 306 压缩到 268，无边框窗体用浅灰边框勾边，仍保持边界清晰

## V1.36 — 候选 IP 弹窗修复删除全清 bug + 界面改版（2026-08-09）

### 改动范围
- `Controls/IpListEditorPopup.cs` — 修复"删除最后一个 IP 导致全部被删"的 bug；界面改为与系统设置一致的 SunnyUI 蓝主题风格
- 弹窗新增蓝色标题栏、蓝/橙/灰样式按钮、水印输入框、操作提示文字，支持表格内按 Delete 键删除

### 为什么这么改
1. **删除最后一项会清空全部**：原删除逻辑在反向遍历中边删边判断 `Rows[i].Selected`。DataGridView 删除"当前行"时会自动把选区重设为"锚点行 → 新的当前行"之间的区间，若删的是最后一行，新区间覆盖所有剩余行，导致后续遍历把所有行都判为选中并全部删掉。改为先收集选中行索引、再倒序删除，并从根上不受删除过程中的选区变化影响。
2. **弹窗太朴素**：原弹窗是默认 WinForms 控件拼装，与程序整体 SunnyUI 蓝主题风格不搭。改用 UIDataGridView / UIButton / UITextBox，加蓝色标题栏与提示文字，视觉与系统设置窗口统一。

### 优化点
- 删除逻辑不再依赖删除过程中的选区状态，行为稳定可靠
- 表格内按 Delete 键即可删除选中行，操作更顺手

## V1.35 — 系统设置：FanIpCandidates 下拉编辑 + 设置名称长按复制（2026-08-09）

### 改动范围
- `Controls/IpListEditorPopup.cs`（新增）— 候选 IP 列表编辑弹窗：一行一个 IP 的可编辑表格，支持直接修改、输入新增、选中删除；确定前逐行校验 IPv4 格式
- `Controls/IpListEditorPopup.cs` — 新增 `DataGridViewIpListCell` 单元格（只读 + 右侧下拉箭头提示）
- `SettingsForm.cs` — FanIpCandidates 改用 IP 列表单元格，点击弹出编辑；设置名称列支持鼠标左键长按（≥700ms）复制到剪贴板并气泡提示
- `AgingTestSystem.csproj` — 注册新控件文件

### 为什么这么改
1. **FanIpCandidates 手输易错**：原为自由文本，需手输逗号分隔的 IP 列表，格式/非法 IP 易出错。改为点击弹出编辑器：一行一个 IP、可逐个修改/新增/删除，提交前逐行校验 IPv4，既直观又杜绝非法 IP 入库。
2. **设置名称无法复制**：设置名称列是只读的，用户想复制某个配置项的 key（用于向技术人员反馈/查配置）只能手抄。增加左键长按 ≥700ms 复制到剪贴板，附带"已复制"气泡提示。

### 优化点
- 弹窗支持回车快速新增、非法/重复 IP 即时拦截提示、点击弹窗外区域自动取消
- IP 单元格右侧绘制下拉箭头，视觉上提示"这是可点击编辑的下拉列表"
- 弹窗自动定位到单元格正下方，超出屏幕底部时自动改到上方显示

## V1.34 — 系统设置搜索框与表格滑块修复（2026-08-09）

### 改动范围
- `SettingsForm.cs` — 配置表格去掉无意义的垂直滑块；搜索框改用 SunnyUI UITextBox、放大字号与尺寸

### 为什么这么改
1. **表格右侧出现无意义滑块**：每个配置表格的高度是按"可见行行高之和"自动算好、恰好完整显示全部内容的（外层滚动面板负责整页滚动），本不需要表格自带的垂直滚动条。`ScrollBars.Vertical` 在搜索过滤后仍显示滑块，且清除搜索后部分表格滑块残留（DataGridView 滚动条状态刷新不稳定）。改为 `ScrollBars.None` 后从根上消除。
2. **搜索框字体过小**：原输入框字号 9F（旁边标题 11F 加粗），22px 高，视觉不协调。改为 SunnyUI UITextBox（与 FanTestForm/CommunicationTestForm 输入风格一致），字号 11F、加宽加高，并带"输入关键字过滤配置项"水印提示。

### 优化点
- 搜索框类型由 WinForms TextBox 换成 Sunny.UI.UITextBox，风格与主程序统一
- 表格固定不出现垂直滑块，搜索/清除搜索后布局始终干净一致

## V1.33 — 系统设置窗口防错输入（2026-08-09）

### 改动范围
- `SettingsForm.cs` — 设置值列按配置项类型自动切换编辑控件；串口通讯参数改为下拉选择；修复数值框显示问题
- `Controls/DataGridViewNumericUpDownCell.cs` — 数字单元格控件（NumericUpDown 编辑），修复非编辑态不显示数字的 bug
- `Controls/DataGridViewStrictComboBoxCell.cs` / `DataGridViewEditableComboBoxCell.cs` — 新增只读/可手输下拉单元格
- `ModbusRtuBarometerReader.cs` — 停止位 15（=1.5）解析支持

### 为什么这么改
1. **布尔项乱输**：原 true/false 类配置项是可自由输入的文本框，用户手输 "ture"、"TRUE " 等非法值，保存校验虽会拦截但体验割裂。改为下拉框只允许选 true / false，从源头杜绝。
2. **串口名乱输**：PortName 需手动输入，记错/打错端口名导致气压表连不上。改为下拉框列出系统当前检测到的所有串口，直接选择；保留"留空=自动识别"语义（空值不强制选第一个）。
3. **数字项乱输**：波特率、超时、寄存器等数字项自由输入，易输入越界/小数位数错误。改用 NumericUpDown 微调控件，按配置项限制上下限、步进、小数位。
4. **串口通讯参数手输易错**：波特率/数据位/停止位/校验位直接手输，容易填错枚举名（如 Parity 写 "Odd" 与 ScannerService 的 switch 大小写约定不一致导致解析为 None）。统一改为下拉选择，显示中文/标准值、存储内部约定的枚举值。

### 优化点
- 布尔下拉：当前值是 true 时下拉只有 false（反之亦然），即一键切换
- 串口下拉：实时读取系统已装串口；当前值不在列表时也保留，避免已配置但未插的端口被误清（气压表 PortName 与扫码枪 ScannerPort 共用同一套下拉）
- 波特率下拉：列出低速/中速/高速常用档位（110~921600），且**支持手输自定义波特率**（可编辑下拉，输新值自动补入）
- 数据位下拉：5 / 6 / 7 / 8
- 停止位下拉：1 / 1.5 / 2（配置存 1/15/2，15 表示 1.5，与 ScannerService 约定一致，ModbusRtu 同步支持）
- 校验位下拉：无校验(NONE) / 奇校验(ODD) / 偶校验(EVEN) / 1校验(MARK) / 空格校验(SPACE)。界面显示中文，存值经映射归一为标准枚举名 None/Odd/Even/Mark/Space，兼容历史小写/中文/缩写写法，任何非法字符一律归为 None，杜绝配置里出现非法校验位导致解析失败
- 数字微调：每项独立配置范围（如 SerialReadTimeoutMs 10~60000、AlarmPressureThresholdKPa ±200 两位小数），保存前仍做二次校验
- 修复 DataGridViewNumericUpDownCell 非编辑态空白不显示数字的问题（FormattedValueType 改为 string + 重写 GetFormattedValue）
- 单元格统一样式：白底深字 + 主题蓝选中色，下拉框/数字框不再出现系统灰色底

## V1.31 — 配置搜索 + 配方操作优化 + 配方自动检索（2026-08-09）

### 改动范围
- `SettingsForm.cs` — 新增搜索框，支持按关键字快速过滤配置项
- `RecipeManagerForm.cs` — btnUpdate 找不到同名配方时直接添加，btnAdd 提示文案优化
- `BatchRecipeForm.cs` / `StationSettingsForm.cs` — 配方名称输入框新增自动检索，输入时弹出模糊匹配列表，选中后自动填写配方名称、延时时间、启动时间、极限温度
- `RecipeAutoCompleteProvider.cs` — 新增配方自动检索辅助类，支持防抖、键盘导航、鼠标选择
- `BatchRecipeForm.Designer.cs` / `StationSettingsForm.Designer.cs` — Dispose 方法增加自动检索资源释放

### 为什么这么改
1. **配置搜索**：SettingsForm 配置项多达 40+ 个并按 8 个分类分布，每次查找特定配置项需要逐行滚动扫描，效率低。增加搜索框后输入关键字即可快速过滤显示匹配项，无需记忆配置项所在分类。
2. **配方操作优化**：btnUpdate 原来找不到同名配方时仅弹窗提示"列表中不存在"，用户需要再点"添加"才能完成操作，流程割裂。改为找不到时自动添加，减少操作步骤。btnAdd 提示语增加"覆盖"二字，语义更清晰。
3. **配方自动检索**：用户在批量设置/工位设置窗口输入配方名称时，需要手动记忆已存在的配方名称并逐个字符输入，无法快速复用已有配方配置。增加自动检索后，输入时弹出模糊匹配列表，选中即可自动填充所有参数，大幅提升操作效率。

### 优化点
- SettingsForm 搜索支持对"设置名称"和"说明"两列同时匹配，匹配结果实时过滤并重新布局，无匹配的分类自动隐藏
- 配方自动检索使用 300ms 防抖定时器，避免频繁刷新列表导致界面卡顿
- 支持键盘上下键导航、Enter 确认、Escape 关闭，交互与主流 IDE 一致
- 点击下拉框外部区域（含窗体空白处、其他控件）时收起匹配列表，文本框内容保持原样（视为未选择），不再清空
- 用户从匹配列表选中配方回填后不再重复弹出匹配列表，只有产生新的输入时才继续匹配
- 下拉框失焦收起改为消息级过滤（`IMessageFilter` 监听鼠标左键），点击不可获得焦点的区域也能正常收起

## V1.32 — 系统设置窗口排版与换行优化（2026-08-09）

### 改动范围
- `SettingsForm.cs` — 设置列表内容自动换行、行高按内容计算、搜索框样式优化、搜索过滤排版修复

### 为什么这么改
1. **内容显示不全**：设置列表行高固定 24px，"说明""设置值"列的长文本（如 IO 备用通道映射表）换行后被截断显示不全。改为三列均启用换行，行高按内容（TextRenderer 测量换行高度）逐行计算，保证内容全部显示。
2. **搜索过滤排版错乱**：搜索"映射"等关键字时，被过滤隐藏的分类仍占用页面排布空间、网格高度仍按全部行数计算，导致结果与搜索框之间出现大片空白；且窗体尚未显示时控件 `Visible` 恒为 false，若用控件可见性判断分类是否参与排布，会直接导致初始布局全部错乱。
3. **搜索框样式**：原"搜索配置项"标签 9pt 偏小不醒目，加大并加粗、主题蓝着色。

### 优化点
- 设置列表三列（设置名称 / 说明 / 设置值）均启用自动换行，行高按每行内容测量计算（`ComputeRowHeight`），长文本全部显示不被截断，最小行高保持 24
- 搜索过滤排版修复：隐藏分类用独立 `_sectionVisible` 状态数组标记（不依赖控件 `Visible`），不参与排布；网格高度仅统计可见行
- 搜索框标签"搜索配置项："加大加粗（11pt Bold）、主题蓝着色，搜索框与清除按钮位置同步右移

## V1.30 — IO 触发后气压表压力值快速刷新（快速跟踪，2026-08-08）
- **需求**：触发 IO（开/关真空阀、上/断电、启动/停止测试）后，气压表压力值更新有约 1~3 秒延时——72 台气压表逐台串行 Modbus RTU 轮询，一轮全量采集耗时决定了刷新周期，IO 写后必须等下一轮轮询才读到压力变化。
- **实现**：写输出成功后对目标工位启动**独立高频补读定时器（250ms/次）**，只读这几台压力 + IO 状态，立即广播刷新对应面板，**压力变化 ≤0.5 秒可见**；跟踪窗口 12 秒（覆盖真空建立 15s 内从常压抽到目标负压）后自动退出，恢复正常全量轮询。
- **埋点**：`DeviceManager.SetOutput`（统一覆盖主窗体"开启真空"、设备手动窗体开/关阀与上/断电、工位设置"载台下电"）+ `StartTesting`（跟踪真空建立）+ `StopTesting`（跟踪压力回落）；报警联动 / 老化到时 / 人工复位**不触发**（面板已即时标"故障/空闲"状态色，压力回落非紧急）。
- **线程安全**：快速跟踪集合受锁保护、定时器防重入（`Monitor.TryEnter`，对齐 `_collectLock` 模式）；单台串口读复用 `ReadData` 内部 `_syncRoot` 与全量轮询互斥，单台仅 ~10~20ms 开销，不影响 72 台正常采集。

## V1.29 — 移除 JSON 兼容 + 工位面板待机配色调整（2026-08-08）
- **移除 `[JsonProperty]` 兼容**：`RecipeConfig` / `StationCacheEntry` 的时间字段不再用 `[JsonProperty]` 保留旧 JSON 键名（`DelayStartTime`/`DelayArriveTime`），JSON 键名直接用新属性名（`DelayTime`/`StartTime`）；旧 Recipes.json / StationSettings.json 数据已不兼容，需删除重建（用户已清空旧配方，不保留兼容代码）。
- **工位面板配色微调**：`boxPower` 下电（原红底白字）与 `boxVacuumOpen` 真空关（原红底白字）改为浅灰(LightGray)底黑字，与每行最右侧全选按钮同色，降低待机状态的视觉刺激；红色仅保留给工作状态"故障"（`boxWorkState`）。

## V1.28 — 时间输入样式统一：冒号分隔 + NumericUpDown（2026-08-08）
- **配方管理窗口**：延时时间 / 启动时间由"时/分/秒"三个带单位标签的数字框，改为 `时:分:秒` **冒号分隔**显示（单位标签改为 ":"，移除"秒"单位标签）。
- **批量设置配方窗口**：删除"延时时间2"，仅保留"延时时间"与"启动时间"；两者均由三个 TextBox 改为三个 `NumericUpDown`（时0-99/分0-59/秒0-59，冒号分隔），控件命名同步改为 `nudDelayHours/Minutes/Seconds`、`nudStartHours/Minutes/Seconds`。
- **工位设置窗口**：`txtDelay` / `txtStart` 改为与配方管理窗口一致的三框 `NumericUpDown` 冒号分隔样式（`nudDelayHours/Minutes/Seconds`、`nudStartHours/Minutes/Seconds`），相关逻辑同步调整——读取用 `GetTimeSpan` 组合三框，回填用 `SetTimeInputs`（越界钳制到控件范围），成功提示时间文本用 `GetTimeText`。
- 说明：三个窗口的时间输入样式 / 命名自此统一，字段映射对齐——**延时时间 → `DelayTime`（工位面板"延时开启"），启动时间 → `StartTime`（工位面板"延时到达"）**；字段名同步统一（原 `DelayStartTime`/`DelayArriveTime` 改名为 `DelayTime`/`StartTime`）；批量设置窗口原"启动时间"输入被丢弃（校验后不保存）的缺陷一并修复，现在两个时间都写入配方。（注：V1.28 提交时曾用 `[JsonProperty]` 兼容旧 JSON 键名，V1.29 已移除，见下条。）

## V1.27 — 配方管理移除"保存设置"按钮：操作即自动落盘（2026-08-08）
- **配方管理窗口**：移除底部"保存设置"按钮（按钮、底部面板及窗口高度一并调整）。
- **操作即持久化**：添加 / 更新 / 删除 每次操作成功后自动把整个配方列表写入 Recipes.json
  （新增 `PersistRecipes()` 统一落盘，失败弹窗提示），关闭窗口不再需要手动保存，改动重启程序不丢失。
- 说明：原"保存设置"是唯一落盘入口（添加/更新/删除仅改内存），故先让三个操作按钮自动落盘，再移除该按钮。

## V1.26 — 配方应用打通：批量/工位设置保存配方 + 工位下电（2026-08-08）
- **批量设置配方"加入队列"**（重写）：先把当前配置的配方保存到本地配方列表（Recipes.json，有同名弹窗询问是否覆盖更新）；
  再判断是否选中了工位面板——一个都没选中 → 提示"请先选择工位"（配方已保存，可关闭窗口选好工位后重新打开本窗口点击加入队列，
  或在「参数设置 → 配方管理」中选用该配方）；有选中 → 把配方名称 / 延时开启 / 延时到达应用到所有选中的工位面板。
- **工位设置窗口"保存"**：应用配置到本工位面板（写 DeviceManager 工位静态信息 → 采集叠加 → 面板更新）+
  缓存配置（新增 `StationSettingsCache`，`StationSettings.json`，下次点击该工位"设置"按钮自动回填上一次缓存）+
  保存配方到本地配方列表（同名询问覆盖更新）。
- **工位设置窗口"加入对列"**：与"保存"一致——把配置加载到对应工位的 WorkstationPanelView + 保存配方到本地配方列表。
- **工位设置窗口"下电"**（实现）：关闭当前工位载台上电输出
  （内部编号 = `TotalInputs + TotalBarometers + deviceId`，已下电则仅提示）；"破空"业务待确认，保留 TODO。
- **`RecipeStorage.SaveWithDuplicateCheck`**：批量/工位窗体共用的"界面配方 → 共享列表 + 落盘"方法，
  同名配方弹窗询问覆盖更新，新增配方自动分配编号。
- 批量设置配方窗口改构造 `(DeviceManager, 共享配方列表, 选中工位)`，移除旧队列/事件（OnRecipeAdded/GetRecipeQueue）逻辑；
  工位设置窗口改构造 `(DeviceManager, DeviceConfig, 共享配方列表, deviceId)`，主窗体传 `_recipes` 使新配方即时进入配方管理列表。

## V1.25 — 配方管理编辑化 + 持久化 + 批量设置窗口对齐（2026-08-08）
- **配方管理窗口设置区改可编辑**：配方名称改输入框；延时时间 / 启动时间按 **时、分、秒** 三个数字框分拆输入（`NumericUpDown`）；极限温度数字框（℃）。左侧列表选中某配方时，设置区自动同步显示该配方的设置内容。
- **添加防重名**：点击"添加"时若名称已存在，弹窗"已存在XXX配方，是否更新配方"（确定=走与"更新"相同逻辑）；"更新"按当前名称定位列表中配方并覆盖；"删除"按当前名称定位，弹出二次确认（确定/取消）。
- **配方持久化**：新增 `RecipeStorage`（程序目录 `Recipes.json`）；"保存设置"把整个配方列表及每项设置落盘，主窗体启动时 `LoadRecipes()` 自动加载恢复（V1.12 配方管理窗口自此闭环）。
- **配方列表滚动**：左侧列表固定行高并启用垂直滚动条（`ScrollBars.Vertical`），条目过多时区域右侧出现滑块可下滑查看。
- **批量设置配方窗口对齐**：修复左侧标签与右侧输入框垂直错位——标签由"靠单元格顶部"改为 `Dock=Fill + MiddleLeft` 垂直居中，与右侧输入框中心对齐。

## V1.24 — 面板"设置"智能分流 + 长按取消全选 + 离线/配色优化（2026-08-08）
- 面板"设置"按钮点击逻辑优化（`Panel_OnSetClicked`）：点击时若按钮所在工位未被选中，先将其加入选中集合（选中框同步显示）；
  再按选中数量分流——只选中 1 个工位 → 弹出该工位的 `StationSettingsForm`；选中 2 个及以上 → 弹出 `BatchRecipeForm`。
- 批量设置配方窗口打开逻辑抽为公共方法 `ShowBatchRecipeForm()`，供"批量设置配方"菜单与面板多选场景复用（队列处理/日志一致）。
- 长按空白处**取消全部选中**：全表未选中时长按仍为"选中该工位"；已有选中（选中框可见）时长按空白处 → 取消全部选中并隐藏所有选中框
  （`ClearAllSelectionRequested` 事件 → 主窗体 `Panel_ClearAllSelectionRequested` 统一置 `IsSelected=false` + `UpdateSelectionBoxVisibility`）。
- **离线/未加载状态标红**：状态栏"在线"统计全部离线（`在线: 0/N`）时 `toolStripStatusLabelOnline` 文字变红（默认即红，其余情况恢复默认色）；
  默认显示"未连接"的 `lblFanState`/`lblCommStatus` 设计时默认字体改红色，数据未加载时直观告警。
- **工位面板配色**：`boxVacuumOpen` 默认"真空关"改为红底白字（与加载后一致）；`boxWorkState` 测试中=繁忙改红绿灯**黄灯色**（Gold，原绿），空闲改 **LimeGreen**（原浅灰）；`boxPower` 上电状态灯未上电由灰色改 **红色**（上电仍为 LimeGreen）。

## V1.23 — 通讯测试窗体共享主程序连接（2026-08-08）
- 通讯测试/送风机测试窗体**不再自建 TCP 连接**，全部复用 `DeviceManager` 的共享连接，消除"连接数翻倍、IP 改了测试窗体能连主程序连不上"的割裂。
- `ModbusTcpIoController` 新增线程安全 `ReadHoldingRegisters`/`WriteSingleRegister`（与采集线程共用同一条连接 + `_syncRoot` 串行化）。
- `DeviceManager` 新增门面：`Config`、`ReadHoldingRegisters`、`WriteSingleRegister`。
- `CommunicationTestForm`：移除自建 TcpClient/IModbusMaster/心跳/重连定时器，连接状态按 `IsIoConnected` 1s 刷新（不发报文）；构造函数改 `(DeviceManager)`。
- `FanTestForm`：移除自建 FanControllerClient，走 `ReconnectFan`/`GetFanData`（读缓存零报文）/`StartFan`/`StopFan`；IP/端口只读显示主程序配置。
- **修复：扫码枪启动改回 UI 线程**。`MainForm` 启动优化曾把 `_scanner.Start()` 放进 `Task.Run`，而 `ScannerService` 内部依赖 UI 消息泵（`System.Windows.Forms.Timer` 重连/心跳 + `NativeWindow` 监听 `WM_DEVICECHANGE` 热插拔），后台线程下定时重连与热插拔监听全部失效，扫码枪拔插后检测不到。改为 `RunOnUi` 封送回 UI 线程执行。

## V1.22 — 通讯测试窗体补强（2026-08-08）
- 新增**一键遍历**：每 500ms 点亮一路、其余全灭，72 路通断跑马灯检测 DO 接线；单拍后台线程执行（写寄存器+读回真实状态），按钮状态实时反映真实通断。
- 打开即**后台自动连接**（3s 静默重试）+ **心跳**（1s 读 0x2000 探测，断连弹窗提醒）；所有 Modbus 读写共用锁串行化。
- 备用目标寄存器 0x2009 写入改**读-改-写**（`WriteBackupRegister`+`ComputeRemapTargetMask`，各测试只动自己映射位，对齐主项目 RMW）。
- 映射提示窗改**非模态悬浮窗**（WS_EX_NOACTIVATE 不抢焦点，单实例更新文本）。

## V1.21 — 通讯测试窗体 SunnyUI 重构 + 映射点击提示（2026-08-08）
- 原生控件改 SunnyUI（UIForm 标题栏 + UITabControl + UILedBulb 状态灯等）；点击被映射通道弹提示告知实际输出通道。

## V1.20 — 新增通讯测试窗体（2026-08-08）
- IO 耦合器 DO 输出手动测试：负压阀（Y000~Y107 @0x2000~2004）与载台上电（Y110~Y217 @0x2004~2008）两页 9×8 灯按钮，读-改-写不覆盖共享 0x2004；复用 App.config 备用通道映射。

## V1.19.x — 主界面工位交互与显示系列（2026-08-08）
- **V1.19.11** 工位 SN/配方/延时关联打通：新增 `StationInfo` + DeviceManager 每工位静态信息，采集时叠加到工位数据；工位设置窗口"保存"实现；ID 绑定把"工位→SN"写入；菜单"LOG记录"→"日志记录"。
- **V1.19.9** 报警阈值与界面单位统一为 kPa；**V1.19.10** 真空开启显示文字化（开=绿底白字/关=红底白字）+ 压力框加宽。
- **V1.19.5~6** 选中交互改"长按约 0.8s 选中 + 有选中才显示绿✓框"，选中框显示时单击切换；**V1.19.1~4** 行全选按钮文字实时反映行选中、工作状态配色统一信号灯色系、面板布局微调（SN/配方改 Label）。
- **V1.19.7~8** 权限显示角色名着色（管理员红/技术员天蓝/操作员绿）、用户管理窗体优化。
- **V1.19.12** 面板高度减小；主菜单"帮助"→"关于"，"关于"→"版本说明"。

## V1.18.x — 工位设置窗口 + 行全选（2026-08-08）
- 新增 `StationSettingsForm`（面板"设置"按钮打开，SN/配方/延时/启动时间/极限温度 + 破空/下电/保存/加入对列）。
- 行"全选/取消"按钮替代 Set(SEL_N)；状态文字改中文（空闲/选中/繁忙/故障）。

## V1.17 — 系统设置窗口（2026-08-07）
- "关于→设置"（仅管理员）弹出 `SettingsForm`：单页按分类（基础/串口/IO耦合器/气压表寄存器/报警/送风机/老化业务/扫码枪）表格编辑 App.config 全部配置项，保存前按类型校验，写回 exe.config 重启生效。

## V1.16.x — 扫码枪 + 连接自愈（2026-08-07）
- 接入真实扫码枪 `ScannerService`（WMI 识别串口 + 串口读码 + 断线重连）；ID 绑定窗体扫码自动识别"工位号(2位数字)/SN"。
- CH340 串口自动识别（`SerialPortHelper`，VID_1A86/PID_7523）+ 端口缓存 `BarometerPort.cache`（与送风机 FanLastIp.cache 同款工控机记忆）。
- 连接心跳机制（静默自愈）：断连 1~3s 内提示一次 → 后台静默持续重连（只在连上/断开边沿各提示一次），操作时按需重连+弹窗兜底；耦合器/送风机断开不再拖垮气压表采集。
- **V1.16.1** 四项现场修复：①负压阈值 -95 写成 -9.5（0x0002 小数位寄存器 47/72 台不可靠返回 0，压力读取与阈值写入统一固定 `BarometerDefaultDecimalPlaces`=1）；②顶部通讯状态只判断 IO 耦合器；③送风机监视区"上部温度"→"当前温度"；④送风机状态文字+颜色。
- **V1.16.3~6** 扫码枪断连判定演进：监听 USB 插拔消息 → 心跳重跑 WMI 动态搜索（PnP 节点消失即判定断连，注册表/ReadExisting 均不可靠）→ 多消息类型 + 关句柄重搜兜底。
- 工位面板更名重设计（BarometerPanelView → WorkstationPanelView）；移除 TEST 菜单与 ScanSimulationForm；公共参数窗体改为批量写气压表阈值（后台线程 + 失败汇总）。

## V1.15 — 老化测试业务闭环 + 送风机接入（2026-08-06）
- 新增送风机接入（Modbus TCP 50000）：定值启停 + 温湿度监视 + 全局生命周期（首台启动/末台停止）+ **IP 自动识别**（候选列表 + FanLastIp.cache）+ 连接防呆/竞态修复。
- DeviceManager 测试状态机：启动/停止/报警复位/全部停止（急停）、真空建立确认、通讯失联报警、老化计时自动停止。
- 设备阈值写入能力（气压表 0x0010）；IO 输出**备用通道映射**（DQ 通道烧毁时启用）；事件 CSV 落盘（`TestEventLogger`）+ 历史记录读真实日志；新增单台手动控制对话框。

## V1.14 — 真实通讯链路接入（2026-08-03）
- 气压表 Modbus RTU + IO Modbus TCP 真实实现，`UseMockCommunication` 切换；报警边沿→关阀/断载台电联动；新增 CHANGELOG 与通讯接入文档。

## V1.13 — 用户数据持久化（2026-07-24）
- 用户账号持久化 Users.json（启动加载/修改即存/损坏重建）。

## V1.12 — 配方管理窗口（2026-07-24）
- 左右分栏：左侧列表（序号+名称），右侧详情（配方名称/延时/启动时间/极限温度）+ 添加/更新/删除。

## V1.09 — IO 分配表接入（2026-07-22）
- 新增 IoMapBuilder（内部编号↔三菱八进制 X/Y 映射）与 IoPointDefinition；气压表 IO 调整为 1 输入+2 输出（真空负压表/电磁阀/载台上电）。

## V1.08 — 用户权限系统 + 自适应布局（2026-07-21）
- 登录/用户管理/权限按钮控制；主窗体自适应分辨率（rootScrollPanel + Anchor，缩小时出滚动条）。

## ≤V1.07 — 早期（2026-07-21）
- 下拉菜单改无边框弹出窗体（V1.05）；partial class 拆分 + UTF-8 with BOM 修复设计器（V1.01/07）；代码审查 33 项修复（V1.06）；初始 Mock 架构（V1.00~V1.04）。
