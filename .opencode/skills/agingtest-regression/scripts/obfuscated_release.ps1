# ============================================================================
#  obfuscated_release.ps1 - 一键发版流水线（融合 kaleidoscope V2.11.8 宿主混淆加固链）
#
#  前置：AgingTestSystem 引用 kaleidoscope 子模块 V2.11.8+（Tools\obfuscate-host.ps1 /
#        confuse-host.ps1 / harden-release.ps1 / make-integrity.ps1 / build-native.ps1
#        均已入库；integrity 按项目注入：仓库根 Directory.Build.props + tools\IntegrityKey\）。
#
#  流程（缺省 = 混淆加固包；-DebugPackage = 调试包，不混淆不加固）：
#    [0] 前置检查（git 脏检查 / 库工具 / 按项目 header+公钥 / 完整性签名私钥 / 工具定位 /
#        ReleaseLabel 与 AssemblyFileVersion 一致性）
#    [1] Release 构建（混淆包临时翻 BuildWatermark.IsObfuscatedBuild=true，finally 必还原）
#        收集 raw 目录（仅 exe/dll/config，不留 pdb/xml）。
#    [2] 第一层混淆：库统一入口 Tools\obfuscate-host.ps1（Obfuscar 2.2.50，按
#        AgingTestSystem\obfuscar.xml 同批混淆 3 个模块：烧屏测试控制中心.exe +
#        Kaleidoscope.Core.dll + Kaleidoscope.Security.dll；全量改名 + HideStrings 字符串加密 +
#        JSON/反射契约保留；脚本内断言敏感明文消失/契约名保留）
#    [2.5] 第二层加固：库统一入口 Tools\confuse-host.ps1（ConfuserEx 1.6.0：anti tamper
#        方法体加密 + constants + ctrl flow + anti ildasm，不改名，避免二次破坏契约）
#    [3] 构建 ReleaseGuard 版 KxSecurityNative.dll（嵌本项目专属 header/公钥 +
#        RequireIntegrityVersion）→ 校验 native 构建注入头与项目一致 → 组包 →
#        调库加固入口 Tools\harden-release.ps1 签名生成 integrity.dat（VERSION 行 +
#        本项目专属 ECDSA 密钥）+ 复核；断言清单首行 header 与 VERSION 行。
#        顺序硬规矩：Obfuscar -> ConfuserEx -> 复制依赖 -> guard native -> integrity.dat
#        （ConfuserEx 重写 IL，签名与哈希必须放在它之后）。
#    [4] 验收A：发布包副本上编译 ObfuscationAcceptance 并跑
#        - JIT 全量探针（所有混淆模块所有方法 PrepareMethod，BAD_METHODS=0，抓坏 IL）
#        - 行为验收（Models/JSON/字符串反射契约/WorkstationGridView 全名+SetDarkMode/包纪律）
#        - guard 正负向（合法 integrity.dat 自校验=0；篡改 1 字节=-6；还原=0；AGING 设备码/错码）
#    [5] 验收B：真机冒烟（正常包 22s 存活 + AppLog 水印 + 无 Crash）+ Mock 数据包冒烟
#        （UseMockCommunication=true 启动，验证 Mock 设备初始化链路无崩溃）+ 定稿后 integrity
#        复核 + 包纪律
#    [6] 归档（Mapping.log / confuser.log / obfuscar.xml / pdb / MD5.txt / 版本.txt /
#        integrity-pubkey.txt；Mapping 与私钥绝不进包）
#
#  Usage：
#    powershell -ExecutionPolicy Bypass -File <skill>\scripts\obfuscated_release.ps1 `
#        [-ReleaseLabel "2.0.8"] [-KeyFile <integrity-signing.key 路径>] [-AllowDirty] [-DebugPackage]
#        [-ObfuscarExe <Obfuscar.Console.exe>] [-ConfuserExe <Confuser.CLI.exe>]
#    -KeyFile 缺省取环境变量 KX_SIGN_KEY_FILE，其次 tools\IntegrityKey\integrity-signing.key
#    （仓库内该路径已 gitignore；私钥只在厂商电脑，绝不入库/进包）。
#
#  Outputs（都在 release\<Label>-obf|dbg\，gitignore，绝不入库）：
#    包\     发给现场：两层混淆加固后的 exe + Kaleidoscope 分层 dll + 未混淆第三方 dll +
#            ReleaseGuard 版 KxSecurityNative.dll + 签名 integrity.dat + 部署说明.txt
#    归档\   内部留底：Mapping.log（原名↔混淆名）、confuser.log、obfuscar.xml、pdb、
#            MD5.txt、版本.txt、integrity-pubkey.txt
#
#  退出码：0 = released+accepted；1 = build/obfuscate/confuse fail；2 = acceptance fail；
#          3 = setup fail；4 = dirty worktree。
# ============================================================================

param(
    [string]$ReleaseLabel = "",
    [switch]$AllowDirty,
    [switch]$DebugPackage,
    [string]$KeyFile = "",
    [string]$ObfuscarExe = "",
    [string]$ConfuserExe = ""
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..\..")).Path
$SkillDir = $PSScriptRoot

function Fail([string]$msg, [int]$code) {
    Write-Host $msg -ForegroundColor Red
    exit $code
}

function Get-Sha256Hex([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}

function Assert-Text([string]$Path, [string]$Needle, [string]$Label) {
    $text = [IO.File]::ReadAllText($Path, [Text.Encoding]::UTF8)
    if (-not $text.Contains($Needle)) {
        Fail ("[PACKAGE FAIL] " + $Label + " 缺少期望内容：" + $Needle) 1
    }
}

# ---------- 0. 前置检查 ----------
Write-Host "========== [0/6] 前置检查 =========="
Push-Location $RepoRoot
try { $gitStatus = git status --porcelain } catch { Fail "[SETUP-FAIL] git 不可用" 3 }
Pop-Location
if ($gitStatus -and (-not $AllowDirty)) {
    Write-Host "[DIRTY] 工作区有未提交改动，发包会与入库代码对不上：" -ForegroundColor Red
    $gitStatus | Select-Object -First 10 | ForEach-Object { Write-Host ("  " + $_) }
    Write-Host "先提交或 stash，确认要硬发加 -AllowDirty。" -ForegroundColor Red
    exit 4
}

if ($ReleaseLabel -eq "") {
    $wmPath = Join-Path $RepoRoot "AgingTestSystem\Services\BuildWatermark.cs"
    $m = Select-String -LiteralPath $wmPath -Pattern 'ReleaseLabel\s*=\s*"([^"]+)"'
    if (-not $m) { Fail "[SETUP-FAIL] 读不到 BuildWatermark.ReleaseLabel" 3 }
    $ReleaseLabel = $m.Matches[0].Groups[1].Value
}
Write-Host "发版版本: $ReleaseLabel"

# ReleaseLabel 必须与 exe 的 AssemblyFileVersion 前三段一致：
# native 的 KX_INTEGRITY_REQUIRE_VERSION 校验 integrity.dat 的 VERSION 行 == exe FileVersion
# （major.minor.build），发布链会把 ReleaseLabel 写进 VERSION 行，二者不一致就是"发布版
# 启动即判完整性失败"。两处任何一处改版本时都要求同步。
$asmInfoPath = Join-Path $RepoRoot "AgingTestSystem\Properties\AssemblyInfo.cs"
$asmVerMatch = Select-String -LiteralPath $asmInfoPath -Pattern 'AssemblyFileVersion\("([0-9]+(?:\.[0-9]+){2,3})"\)'
if (-not $asmVerMatch) { Fail "[SETUP-FAIL] 读不到 AssemblyInfo.cs 的 AssemblyFileVersion" 3 }
$asmFileVer = $asmVerMatch.Matches[0].Groups[1].Value
$asmTriple = (($asmFileVer -split '\.')[0..2] -join '.')
if ($asmTriple -ne $ReleaseLabel) {
    Fail ("[SETUP-FAIL] ReleaseLabel(" + $ReleaseLabel + ") 与 AssemblyFileVersion 前三段(" + $asmTriple +
          "，源值 " + $asmFileVer + ") 不一致：integrity.dat 的 VERSION 行与 native 比对会失败；" +
          "请同步 AgingTestSystem\Properties\AssemblyInfo.cs 的 AssemblyFileVersion 或 BuildWatermark.ReleaseLabel") 3
}
Write-Host "版本一致性: ReleaseLabel = AssemblyFileVersion 前三段 = $ReleaseLabel"

# 完整性 header（与 Directory.Build.props 注入值同源）
$dirPropsPath = Join-Path $RepoRoot "Directory.Build.props"
if (-not (Test-Path -LiteralPath $dirPropsPath -PathType Leaf)) {
    Fail "[SETUP-FAIL] 缺少仓库根 Directory.Build.props（完整性按项目注入 header/公钥用）" 3
}
try {
    [xml]$dirProps = [IO.File]::ReadAllText($dirPropsPath, [Text.Encoding]::UTF8)
} catch { Fail "[SETUP-FAIL] Directory.Build.props 解析失败：$($_.Exception.Message)" 3 }
$integrityHeader = (@($dirProps.Project.PropertyGroup | ForEach-Object { $_.KxIntegrityHeader } |
    Where-Object { $_ }) | Select-Object -First 1)
if (-not $integrityHeader) { Fail "[SETUP-FAIL] Directory.Build.props 未配置 KxIntegrityHeader" 3 }
$integrityHeader = $integrityHeader.Trim()
Write-Host "完整性 header: $integrityHeader"

# 库工具（kaleidoscope V2.11.8+ 入库；分层引用宿主必须走 obfuscate-host / confuse-host）
$libTools      = Join-Path $RepoRoot "ThirdParty\kaleidoscope\Tools"
$ObfuscateHost = Join-Path $libTools "obfuscate-host.ps1"
$ConfuseHost   = Join-Path $libTools "confuse-host.ps1"
$HardenScript  = Join-Path $libTools "harden-release.ps1"
$MakeIntegrity = Join-Path $libTools "make-integrity.ps1"
$BuildNative   = Join-Path $libTools "build-native.ps1"
$ObfCfg        = Join-Path $RepoRoot "AgingTestSystem\obfuscar.xml"
foreach ($p in @($ObfuscateHost, $ConfuseHost, $HardenScript, $MakeIntegrity, $BuildNative, $ObfCfg)) {
    if (-not (Test-Path -LiteralPath $p)) {
        Fail ("[SETUP-FAIL] 找不到所需文件：" + $p + "（先 git submodule update --init --recursive 并确认子模块在 V2.11.8+）") 3
    }
}

# 发布包路径
$workDir  = Join-Path $env:TEMP "opencode\obf-release"
$rawDir   = Join-Path $workDir "raw"
$obfDir   = Join-Path $workDir "obf"
$confDir  = Join-Path $workDir "conf"
$flavorSuffix = "obf"
$expectObfFlag = "1"
$watermarkWord = "混淆版"
if ($DebugPackage) {
    $flavorSuffix = "dbg"
    $expectObfFlag = "0"
    $watermarkWord = "未混淆"
}

# 混淆模块（三层链路固定名单）
$modules = @("烧屏测试控制中心.exe", "Kaleidoscope.Core.dll", "Kaleidoscope.Security.dll")

# 完整性签名私钥 + 公钥（仅混淆加固包需要；公钥非秘密，入库；私钥绝不入库/进包）
$keyFull = ""
$integrityPubKey = ""
if (-not $DebugPackage) {
    if (-not $KeyFile) {
        $envKey = $env:KX_SIGN_KEY_FILE
        if ($envKey) { $KeyFile = $envKey }
    }
    if (-not $KeyFile) {
        $defaultKey = Join-Path $RepoRoot "tools\IntegrityKey\integrity-signing.key"
        if (Test-Path -LiteralPath $defaultKey -PathType Leaf) { $KeyFile = $defaultKey }
    }
    if (-not $KeyFile -or -not (Test-Path -LiteralPath $KeyFile -PathType Leaf)) {
        Fail ("[SETUP-FAIL] 找不到完整性签名私钥 integrity-signing.key（integrity.dat 签名必需）。" +
              "请用 -KeyFile <私钥路径> 指定，或设置环境变量 KX_SIGN_KEY_FILE，" +
              "或放到已 gitignore 的 tools\IntegrityKey\integrity-signing.key。") 3
    }
    $keyFull = (Resolve-Path -LiteralPath $KeyFile).Path
    Write-Host "完整性签名私钥: 已定位（路径不落日志/不进包）"

    $pubKeyFile = Join-Path $RepoRoot "tools\IntegrityKey\integrity-pubkey.txt"
    if (-not (Test-Path -LiteralPath $pubKeyFile -PathType Leaf)) {
        Fail ("[SETUP-FAIL] 找不到完整性公钥文件：" + $pubKeyFile) 3
    }
    $integrityPubKey = ([IO.File]::ReadAllText($pubKeyFile, [Text.Encoding]::ASCII)).Trim()
    if (-not $integrityPubKey) { Fail "[SETUP-FAIL] 完整性公钥文件为空：$pubKeyFile" 3 }
    Write-Host ("完整性公钥: 长度 " + $integrityPubKey.Length + "（文件 " + $pubKeyFile + "）")

    $confuserCli = if ($ConfuserExe) { $ConfuserExe } else { Join-Path $libTools "ConfuserEx\Confuser.CLI.exe" }
    if (-not (Test-Path -LiteralPath $confuserCli -PathType Leaf)) {
        Fail ("[SETUP-FAIL] 找不到 ConfuserEx CLI：" + $confuserCli +
              "（把 ConfuserEx 1.6.0 放到 ThirdParty\kaleidoscope\Tools\ConfuserEx，或用 -ConfuserExe 指定）") 3
    }
    Write-Host "ConfuserEx: 已定位"
}

$msbuild = @("D:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\MSBuild.exe") `
    + @(Get-ChildItem "C:\Program Files*\Microsoft Visual Studio", "D:\Program Files*\Microsoft Visual Studio" `
        -Recurse -Filter MSBuild.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty FullName) `
    | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $msbuild) { Fail "[SETUP-FAIL] MSBuild.exe not found" 3 }
$csc = @("D:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe") `
    + @(Get-ChildItem "D:\Program Files*\Microsoft Visual Studio" -Recurse -Filter csc.exe -ErrorAction SilentlyContinue `
        | Select-Object -ExpandProperty FullName) `
    | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $csc) { Fail "[SETUP-FAIL] csc.exe not found" 3 }

$relRoot = Join-Path $RepoRoot ("release\" + $ReleaseLabel + "-" + $flavorSuffix)
$pkgDir  = Join-Path $relRoot "包"
$arcDir  = Join-Path $relRoot "归档"
$wmFile  = Join-Path $RepoRoot "AgingTestSystem\Services\BuildWatermark.cs"
$wmBackup = Join-Path $workDir "BuildWatermark.cs.bak"
$flipped = $false
Write-Host ("发版口味: " + $(if ($DebugPackage) { "调试包（不混淆、不加固）" } else {
    "混淆加固包（Obfuscar 2.2.50 + ConfuserEx 1.6.0 + ReleaseGuard + integrity.dat，专属 header=" + $integrityHeader + "）" }))

# ---------- 1. Release 构建 ----------
Write-Host ""
Write-Host "========== [1/6] Release 构建 =========="
if (Test-Path $workDir) { Remove-Item -LiteralPath $workDir -Recurse -Force }
New-Item -ItemType Directory -Path $rawDir -Force | Out-Null
New-Item -ItemType Directory -Path $workDir -Force | Out-Null
Copy-Item -LiteralPath $wmFile -Destination $wmBackup -Force
if (-not $DebugPackage) {
    $wmText = [IO.File]::ReadAllText($wmFile, [Text.Encoding]::UTF8)
    $nFlip = ([regex]::Matches($wmText, "public const bool IsObfuscatedBuild = false")).Count
    if ($nFlip -ne 1) { Fail "[SETUP-FAIL] IsObfuscatedBuild 行定位失败（期望1处，实际$nFlip），不敢动" 3 }
    $wmText = $wmText.Replace("public const bool IsObfuscatedBuild = false", "public const bool IsObfuscatedBuild = true")
    [IO.File]::WriteAllText($wmFile, $wmText, (New-Object Text.UTF8Encoding $false))
    $flipped = $true
    Write-Host "已临时翻 IsObfuscatedBuild=false->true（发完即还原）"
}

try {
    # Rebuild 保证"当前源码→产物"确定性链路（防增量构建残留旧标记）
    & $msbuild (Join-Path $RepoRoot "AgingTestSystem\AgingTestSystem.csproj") `
        /p:Configuration=Release /p:Platform=AnyCPU /t:Rebuild /nologo /v:m
    if ($LASTEXITCODE -ne 0) { Fail "[BUILD FAIL] MSBuild exit=$LASTEXITCODE" 1 }
    $releaseBin = Join-Path $RepoRoot "AgingTestSystem\bin\Release"
    foreach ($need in @("烧屏测试控制中心.exe", "Kaleidoscope.Core.dll", "Kaleidoscope.Security.dll", "KxSecurityNative.dll")) {
        if (-not (Test-Path -LiteralPath (Join-Path $releaseBin $need))) {
            Fail ("[BUILD FAIL] Release 产物缺失：" + $need) 1
        }
    }
    # 构建产物自检：exe 文件版本前三段必须 == ReleaseLabel（VERSION 行比对依据）
    $exePath = Join-Path $releaseBin "烧屏测试控制中心.exe"
    $vi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exePath)
    $builtTriple = "" + $vi.FileMajorPart + "." + $vi.FileMinorPart + "." + $vi.FileBuildPart
    if ($builtTriple -ne $ReleaseLabel) {
        Fail ("[BUILD FAIL] 构建出的 exe FileVersion 前三段=" + $builtTriple + "，与 ReleaseLabel=" + $ReleaseLabel +
              " 不一致（native KX_INTEGRITY_REQUIRE_VERSION 会比对 VERSION 行）") 1
    }
    Write-Host ("[BUILD PASS] FileVersion 前三段=" + $builtTriple) -ForegroundColor Green

    # 拷贝未混淆 Release 的 exe/dll/config 作为混淆输入（pdb/xml 不进 raw，避免 Obfuscar 误当依赖）
    Get-ChildItem -LiteralPath $releaseBin -File |
        Where-Object { $_.Extension -eq ".exe" -or $_.Extension -eq ".dll" -or $_.Extension -eq ".config" } |
        ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $rawDir $_.Name) -Force }

    # ---------- 2. 第一层：Obfuscar ----------
    Write-Host ""
    $shipExeDir = $rawDir
    if ($DebugPackage) {
        Write-Host "========== [2/6] 混淆（调试包跳过） =========="
        Write-Host "[OBFUSCATE SKIP] 调试包不混淆" -ForegroundColor Green
        Write-Host "[CONFUSE SKIP] 调试包不做 ConfuserEx 第二层" -ForegroundColor Green
    }
    else {
        Write-Host "========== [2/6] 第一层混淆（obfuscate-host.ps1 / Obfuscar 2.2.50，3 模块同批） =========="
        New-Item -ItemType Directory -Path $obfDir -Force | Out-Null
        $mappingLog = Join-Path $workDir "Mapping.log"
        # 断言名单（ASCII + UTF-16LE 双偏移扫描）：
        #  - 敏感明文（内部类型名/关键字符串）必须消失（全量改名 + HideStrings 生效的硬证据）；
        #  - 契约名（SkipNamespace 的 Models 命名空间）必须保留；
        #  - 禁止分发的 KX_DEV_LICENSE 必须不存在（Release 编译已剥除 #if DEBUG）。
        # 注意：WorkstationGridView / CommunicationTestForm / PolicyGraph / UserManager /
        #       MesReporter / StationCacheEntry 是 Skip 保留名，不能放进消失清单。
        $verifyPlain = @(
            "KX_DEV_LICENSE", "KxSecurityNative.dll", "KxNative", "LicenseGate", "IsProductionAllowed",
            "SoftwareActivation", "AgingSequencer", "DeviceManager", "RuleEngine", "RuleExpr",
            "MainForm", "SettingsForm", "ProcessPolicyForm", "RecipeStorage", "ProjectPolicyStore",
            "ThemeManager", "AppLogFileWriter", "CrashLogWriter", "PolicyPresets", "StationSettingsCache",
            "LogHelper", "KxBackground", "ConfigSerializer", "DeviceDescriptorRegistry",
            "IntegrityGuard", $integrityHeader
        ) -join ","
        $requireAscii = "AgingTestSystem.Models,Kaleidoscope.Models"
        $obfArgs = @(
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $ObfuscateHost,
            "-ProjectDir", $RepoRoot, "-Config", $ObfCfg, "-InPath", $rawDir, "-OutPath", $obfDir,
            "-LogFile", $mappingLog,
            "-VerifyPlaintextGone", $verifyPlain,
            "-RequireAscii", $requireAscii,
            "-ForbidAscii", "KX_DEV_LICENSE"
        )
        if ($ObfuscarExe) { $obfArgs += @("-ObfuscarExe", $ObfuscarExe) }
        & powershell @obfArgs
        if ($LASTEXITCODE -ne 0) { Fail ("[OBFUSCATE FAIL] 库统一混淆入口失败（退出码 " + $LASTEXITCODE + "）") 1 }
        foreach ($mod in $modules) {
            if (-not (Test-Path -LiteralPath (Join-Path $obfDir $mod))) {
                Fail ("[OBFUSCATE FAIL] 混淆产物缺失：" + $mod) 1
            }
        }
        Write-Host "[OBFUSCATE PASS]" -ForegroundColor Green

        # 把未混淆的第三方依赖/config 补进 Obfuscar 输出目录（ConfuserEx 的 InDir 要能解析依赖），
        # 绝不覆盖已混淆的 3 个模块。
        Get-ChildItem -LiteralPath $rawDir -File | Where-Object { $modules -notcontains $_.Name } |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $obfDir $_.Name) -Force }

        # ---------- 2.5 第二层：ConfuserEx ----------
        Write-Host ""
        Write-Host "========== [2.5/6] 第二层加固（confuse-host.ps1 / ConfuserEx 1.6.0，3 模块） =========="
        New-Item -ItemType Directory -Path $confDir -Force | Out-Null
        $confuserLog = Join-Path $workDir "confuser.log"
        $confArgs = @(
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $ConfuseHost,
            "-InDir", $obfDir, "-OutDir", $confDir,
            "-Modules", ($modules -join ","),
            "-LogFile", $confuserLog
        )
        if ($ConfuserExe) { $confArgs += @("-ConfuserExe", $ConfuserExe) }
        & powershell @confArgs
        if ($LASTEXITCODE -ne 0) { Fail ("[CONFUSE FAIL] ConfuserEx 第二层加固失败（退出码 " + $LASTEXITCODE + "）") 1 }
        foreach ($mod in $modules) {
            if (-not (Test-Path -LiteralPath (Join-Path $confDir $mod))) {
                Fail ("[CONFUSE FAIL] 加固产物缺失：" + $mod) 1
            }
        }
        Write-Host "[CONFUSE PASS] ConfuserEx anti tamper + constants + ctrl flow + anti ildasm" -ForegroundColor Green
        $shipExeDir = $confDir
    }

    # ---------- 3. ReleaseGuard native + 组包 + integrity.dat ----------
    Write-Host ""
    Write-Host "========== [3/6] 组包 + ReleaseGuard 加固 =========="
    if (Test-Path $relRoot) { Remove-Item -LiteralPath $relRoot -Recurse -Force }
    New-Item -ItemType Directory -Path $pkgDir -Force | Out-Null
    New-Item -ItemType Directory -Path $arcDir -Force | Out-Null

    $runtimeExclude = @(
        "*.pdb", "*.xml", "Users.json", "Recipes.json", "RememberedLogin.json", "TestSession.json",
        "StationSettings.json", "MesQueue.json", "MainSetting", "Logs", "Projects", "integrity.dat", "Mapping.log"
    )
    if ($DebugPackage) {
        Get-ChildItem -LiteralPath $rawDir -File | Where-Object {
            ($_.Extension -eq ".exe" -or $_.Extension -eq ".dll" -or $_.Extension -eq ".config") -and
            ($_.Name -ne "KxSecurityNative.dll")
        } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $pkgDir $_.Name) -Force }
        Copy-Item -LiteralPath (Join-Path $shipExeDir "KxSecurityNative.dll") -Destination (Join-Path $pkgDir "KxSecurityNative.dll") -Force
    }
    else {
        # 3.1 构建 ReleaseGuard 版 native 到 ConfuserEx 输出目录（覆盖其中的 plain native）：
        #     嵌入本项目专属 header/公钥；RequireIntegrityVersion 强制清单带 VERSION 行。
        Write-Host "构建 ReleaseGuard 版 KxSecurityNative.dll（嵌入项目专属 header/公钥 + RequireIntegrityVersion）..."
        & powershell -NoProfile -ExecutionPolicy Bypass -File $BuildNative `
            -Configuration Release -ReleaseGuard -OutDir $confDir -Force `
            -IntegrityPubKeyB64 $integrityPubKey -IntegrityHeader $integrityHeader -RequireIntegrityVersion
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $confDir "KxSecurityNative.dll"))) {
            Fail "[HARDEN FAIL] ReleaseGuard native 构建失败" 1
        }
        # 3.2 同源断言：native 实际编译用的 header/公钥必须与 Directory.Build.props / 公钥文件一致
        #     （库 V2.11.7 的踩坑：清单写新 header、native 认旧 header，发布版启动即判完整性失败）
        $nativeBuildHeader = Join-Path $RepoRoot "ThirdParty\kaleidoscope\native\KxSecurityNative\obj\obj-Release-guard\kx_integrity_build.h"
        if (-not (Test-Path -LiteralPath $nativeBuildHeader)) {
            Fail "[HARDEN FAIL] 未找到 native 构建期配置头：$nativeBuildHeader" 1
        }
        $nativeBuildHeaderText = Get-Content -Raw -LiteralPath $nativeBuildHeader -Encoding ASCII
        if ($nativeBuildHeaderText -notmatch ('#define KX_INTEGRITY_HEADER "' + [regex]::Escape($integrityHeader) + '"')) {
            Fail ("[HARDEN FAIL] native 构建的清单 header 与项目配置不一致：" + $nativeBuildHeader) 1
        }
        if ($nativeBuildHeaderText -notmatch ('#define KX_INTEGRITY_PUBKEY_B64 "' + [regex]::Escape($integrityPubKey) + '"')) {
            Fail ("[HARDEN FAIL] native 内嵌的验签公钥与 tools\IntegrityKey\integrity-pubkey.txt 不一致：" + $nativeBuildHeader) 1
        }
        Write-Host ("  native 注入断言 PASS（header=" + $integrityHeader + " pubkey=" + $integrityPubKey.Substring(0, 12) + "...）") -ForegroundColor Green

        # 3.3 组包：先拷 ConfuserEx 后的 3 模块 + guard native，再补拷未混淆的第三方 dll / config
        Get-ChildItem -LiteralPath $confDir -File | Where-Object {
            $_.Extension -eq ".exe" -or $_.Extension -eq ".dll" -or $_.Extension -eq ".config"
        } | Where-Object { $runtimeExclude -notcontains $_.Name } |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $pkgDir $_.Name) -Force }
        foreach ($mod in $modules) {
            if (-not (Test-Path -LiteralPath (Join-Path $pkgDir $mod))) { Fail ("[PACKAGE FAIL] 组包缺模块：" + $mod) 1 }
        }
        if (-not (Test-Path -LiteralPath (Join-Path $pkgDir "KxSecurityNative.dll"))) {
            Fail "[PACKAGE FAIL] 组包缺 ReleaseGuard native" 1
        }
        if (-not (Test-Path -LiteralPath (Join-Path $pkgDir "烧屏测试控制中心.exe.config"))) {
            Fail "[PACKAGE FAIL] 缺 exe.config（App.config 没编进去，跑不起来）" 1
        }

        # 3.4 组装好的最终包再交给 harden-release：native 扫描（guard 产物） + 签名 integrity.dat
        #     （-SkipNative：native 已构建好，不重复重编改哈希；-AllowRenamedPublicApi：Obfuscar
        #      全量改 name，不再要求 Kaleidoscope 公开名可读；header/公钥/版本全部按项目注入）
        $protectedFiles = @(Get-ChildItem -LiteralPath $pkgDir -File |
            Where-Object { $_.Extension -eq ".dll" -or $_.Extension -eq ".exe" } |
            Sort-Object Name | Select-Object -ExpandProperty Name)
        if ($protectedFiles -notcontains "KxSecurityNative.dll") { $protectedFiles += "KxSecurityNative.dll" }
        if ($protectedFiles.Count -lt 1) { Fail "[PACKAGE FAIL] 包内没有可保护的 dll/exe" 1 }
        Write-Host ("受保护文件（" + $protectedFiles.Count + " 个，含 KxSecurityNative.dll）：" + ($protectedFiles -join ", "))
        & powershell -NoProfile -ExecutionPolicy Bypass -File $HardenScript `
            -TargetDir $pkgDir `
            -Files ($protectedFiles -join ",") `
            -KeyFile $keyFull `
            -SkipNative `
            -AllowRenamedPublicApi `
            -Header $integrityHeader `
            -PubKeyB64 $integrityPubKey `
            -Version $ReleaseLabel `
            -IntegrityPubKeyB64 $integrityPubKey `
            -RequireIntegrityVersion
        if ($LASTEXITCODE -ne 0) { Fail ("[HARDEN FAIL] 库 Release 加固入口失败（退出码 " + $LASTEXITCODE + "）") 1 }
        if (-not (Test-Path -LiteralPath (Join-Path $pkgDir "integrity.dat"))) {
            Fail "[HARDEN FAIL] 加固产物缺失：integrity.dat" 1
        }
        # 3.5 清单自检：首行 header + VERSION 行 + 签名/哈希复核
        $manifestPath = Join-Path $pkgDir "integrity.dat"
        $manifestFirstLine = (Get-Content -LiteralPath $manifestPath -TotalCount 1 -Encoding ASCII).Trim()
        if ($manifestFirstLine -ne $integrityHeader) {
            Fail ("[HARDEN FAIL] integrity.dat 首行 header 与项目配置不一致：实际 '" + $manifestFirstLine + "'，期望 '" + $integrityHeader + "'") 1
        }
        Assert-Text $manifestPath ("VERSION " + $ReleaseLabel) "integrity.dat VERSION 行"
        Write-Host "[HARDEN PASS] ReleaseGuard native + 本项目专属签名 integrity.dat（header/VERSION 断言通过）" -ForegroundColor Green
    }

    $flavorName = $(if ($DebugPackage) { "调试版" } else { "混淆加固版" })
    $flavorWarn = $(if ($DebugPackage) {
        "（调试版：未混淆、无完整性清单，仅联调用；堆栈可读）"
    } else {
        "（混淆加固版：Obfuscar 全量改名 + ConfuserEx 第二层加固 + integrity.dat 篡改自校验；堆栈靠归档 Mapping.log 反解）"
    })
    $deployNote = @"
老化测试系统 $ReleaseLabel（$flavorName）部署说明$flavorWarn
================================================
1. 把"包"里全部文件拷到工控机同一个文件夹（不要只拷 exe，dll / config / integrity.dat 都要）。
2. 双击 烧屏测试控制中心.exe 启动。首次启动自动生成用户文件，
   用默认账号登录后第一件事：改掉全部默认密码（admin/technician/operator）。
3. 授权相关文件（勿删勿改勿换，改了会触发完整性自校验失败 → 授权失效）：
   - KxSecurityNative.dll（ReleaseGuard 版授权核：反调试 + 完整性自校验）
   - integrity.dat（受保护文件哈希清单 + ECDSA 签名，按本产品专属密钥签发）
   软件授权：把“设备ID＋设备码（AGING-…）”报给我们拿激活码（Kaleidoscope 授权核）。
   授权记录存程序目录 MainSetting\LicenseState.ini（一机一码），别删别拷到别的机器。
4. 现场可改 烧屏测试控制中心.exe.config 里的设备连接参数（该文件不在完整性清单内）。
5. 出问题时把 Logs 文件夹整个发回（AppLog 首行即版本水印，Crash_*.log 看堆栈），
   外加故障台号与现象截图。
6. 升级时整包覆盖（先备份 Logs、Projects、MainSetting 与现场改过的 exe.config）。
"@
    [IO.File]::WriteAllText((Join-Path $pkgDir "部署说明.txt"), $deployNote, (New-Object Text.UTF8Encoding($false)))

    # ---------- 归档 ----------
    if (-not $DebugPackage) {
        $ml = Join-Path $workDir "Mapping.log"
        if (Test-Path -LiteralPath $ml) { Copy-Item -LiteralPath $ml -Destination (Join-Path $arcDir "Mapping.log") -Force }
        $cl = Join-Path $workDir "confuser.log"
        if (Test-Path -LiteralPath $cl) { Copy-Item -LiteralPath $cl -Destination (Join-Path $arcDir "confuser.log") -Force }
        [IO.File]::WriteAllText((Join-Path $arcDir "integrity-pubkey.txt"), $integrityPubKey,
            (New-Object Text.UTF8Encoding($false)))
    }
    Copy-Item -LiteralPath $ObfCfg -Destination (Join-Path $arcDir "obfuscar.xml") -Force
    $inPdb = Join-Path $releaseBin "烧屏测试控制中心.pdb"
    if (Test-Path -LiteralPath $inPdb) { Copy-Item -LiteralPath $inPdb -Destination $arcDir -Force }
    Push-Location $RepoRoot
    try {
        $head = git rev-parse HEAD
        $dirty = git status --porcelain
        $diffStat = git diff --stat
    }
    catch { $head = "（git不可用）"; $dirty = ""; $diffStat = "" }
    Pop-Location
    $md5Lines = Get-ChildItem -LiteralPath $pkgDir -File | ForEach-Object {
        $h = (Get-FileHash -LiteralPath $_.FullName -Algorithm MD5).Hash
        ("$h  " + $_.Name)
    }
    [IO.File]::WriteAllText((Join-Path $arcDir "MD5.txt"), ($md5Lines -join "`r`n") + "`r`n", (New-Object Text.UTF8Encoding($false)))
    $verLines = @(
        "ReleaseLabel=$ReleaseLabel",
        ("IsObfuscatedBuild=" + $(if ($DebugPackage) { "false（调试包）" } else { "true（混淆加固包）" })),
        ("Hardened=" + $(if ($DebugPackage) { "false" } else { "true（Obfuscar + ConfuserEx + ReleaseGuard native + 项目专属签名 integrity.dat）" })),
        ("IntegrityHeader=" + $(if ($DebugPackage) { "(n/a)" } else { $integrityHeader })),
        ("IntegrityPubKey=" + $(if ($DebugPackage) { "(n/a)" } else { $integrityPubKey })),
        "IntegrityVersion=$ReleaseLabel",
        ("打包时间=" + (Get-Date -Format "yyyy-MM-dd HH:mm:ss")),
        "git=$head",
        "---- 打包时工作区（-AllowDirty 硬发时看这里，非空=包与HEAD有差） ----",
        ($dirty -join "`r`n"),
        $diffStat
    )
    [IO.File]::WriteAllText((Join-Path $arcDir "版本.txt"), ($verLines -join "`r`n") + "`r`n",
        (New-Object Text.UTF8Encoding($false)))
    Write-Host "[PACKAGE PASS] $pkgDir" -ForegroundColor Green

    # ---------- 4/5. 验收 ----------
    Write-Host ""
    Write-Host "========== [4/6] 验收A：产物验收（JIT 探针 / 行为 / guard 正负向） =========="
    $accDir = Join-Path $workDir "accept"
    if (Test-Path $accDir) { Remove-Item -LiteralPath $accDir -Recurse -Force }
    New-Item -ItemType Directory -Path $accDir -Force | Out-Null
    Copy-Item -Path (Join-Path $pkgDir "*") -Destination $accDir -Force -Exclude "部署说明.txt"
    $accCs = (Resolve-Path (Join-Path $SkillDir "..\tests\ObfuscationAcceptance.cs")).Path
    & $csc /nologo /t:exe /out:"$accDir\ObfuscationAcceptance.exe" `
        $accCs /r:"$accDir\烧屏测试控制中心.exe" /r:"$accDir\Newtonsoft.Json.dll" `
        /r:"$accDir\SunnyUI.dll" /r:"$accDir\SunnyUI.Common.dll" `
        /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /codepage:65001
    if ($LASTEXITCODE -ne 0) { Fail "[ACCEPT FAIL] 验收跑器编译不过（ObfuscationAcceptance.cs）" 2 }

    Push-Location $accDir
    try {
        & ".\ObfuscationAcceptance.exe" jit $accDir; $cJit = $LASTEXITCODE
        & ".\ObfuscationAcceptance.exe" behavior $accDir $ReleaseLabel $expectObfFlag; $cBeh = $LASTEXITCODE
        if (-not $DebugPackage) {
            & ".\ObfuscationAcceptance.exe" guard $accDir; $cGuard = $LASTEXITCODE
        } else { $cGuard = 0 }
    }
    finally { Pop-Location }
    if ($cJit -ne 0) { Fail "[ACCEPT FAIL] 混淆产物全量 JIT 探针未通过（存在坏 IL，禁止发布）" 2 }
    if ($cBeh -ne 0) { Fail "[ACCEPT FAIL] 混淆产物行为验收未通过" 2 }
    if (-not $DebugPackage -and $cGuard -ne 0) { Fail "[ACCEPT FAIL] ReleaseGuard 完整性/授权核验收未通过" 2 }
    Write-Host "[ACCEPT-A PASS]" -ForegroundColor Green

    Write-Host ""
    Write-Host "========== [5/6] 验收B：真机冒烟（正常包 + Mock 数据包） =========="
    # B1 正常包冒烟：启动 22s 存活 + AppLog 首行水印正确 + 无 Crash
    $smkDir = Join-Path $workDir "smoke"
    if (Test-Path $smkDir) { Remove-Item -LiteralPath $smkDir -Recurse -Force }
    New-Item -ItemType Directory -Path $smkDir -Force | Out-Null
    Copy-Item -Path (Join-Path $pkgDir "*") -Destination $smkDir -Force -Exclude "部署说明.txt"
    $p = Start-Process -FilePath (Join-Path $smkDir "烧屏测试控制中心.exe") -WorkingDirectory $smkDir -PassThru
    $waited = 0
    while ($waited -lt 22000 -and -not $p.HasExited) { Start-Sleep -Milliseconds 1000; $waited += 1000 }
    if ($p.HasExited) { Fail ("[ACCEPT FAIL] 发版包启动" + [int]($waited / 1000) + "s内退出，码=" + $p.ExitCode) 2 }
    try { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } catch { }
    Start-Sleep -Milliseconds 1500
    $appLog = Get-ChildItem -LiteralPath (Join-Path $smkDir "Logs") -Filter "AppLog_*.log" -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $appLog) { Fail "[ACCEPT FAIL] 正常冒烟后无 AppLog（启动水印都没写，主窗体没起来）" 2 }
    $logText = [IO.File]::ReadAllText($appLog.FullName, [Text.Encoding]::UTF8)
    if (-not ($logText.Contains("[启动]") -and $logText.Contains($ReleaseLabel) -and $logText.Contains($watermarkWord))) {
        Fail ("[ACCEPT FAIL] 正常包 AppLog 首行水印不对（缺[启动]/版本/" + $watermarkWord + "标记）") 2
    }
    $crash = Get-ChildItem -LiteralPath (Join-Path $smkDir "Logs") -Filter "Crash_*.log" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($crash) { Fail ("[ACCEPT FAIL] 正常冒烟产生崩溃日志：" + $crash.Name) 2 }
    # 托管完整性校验必须通过（中文 exe 名曾触发 IntegrityGuard 字符/字节索引混用验签失败；
    # 该失败不拦启动但会让软件永久判未激活，所以必须从日志语义上抓回来）
    foreach ($lf in @(Get-ChildItem -LiteralPath (Join-Path $smkDir "Logs") -File -ErrorAction SilentlyContinue)) {
        $lt = [IO.File]::ReadAllText($lf.FullName, [Text.Encoding]::UTF8)
        if ($lt.Contains("托管完整性校验未通过") -or $lt.Contains("完整性清单签名校验失败")) {
            Fail ("[ACCEPT FAIL] 正常包日志出现托管完整性校验失败：" + $lf.Name) 2
        }
    }
    Write-Host ("[SMOKE-OK] 存活" + [int]($waited / 1000) + "s + 水印正确 + 无崩溃 + 完整性无失败日志") -ForegroundColor Green

    # B2 Mock 数据冒烟：UseMockCommunication=true 启动，验证 Mock 气压表/IO/送风机/功率计初始化链路无崩溃
    $mockDir = Join-Path $workDir "smoke-mock"
    if (Test-Path $mockDir) { Remove-Item -LiteralPath $mockDir -Recurse -Force }
    New-Item -ItemType Directory -Path $mockDir -Force | Out-Null
    Copy-Item -Path (Join-Path $pkgDir "*") -Destination $mockDir -Force -Exclude "部署说明.txt"
    $cfgPath = Join-Path $mockDir "烧屏测试控制中心.exe.config"
    $cfgText = [IO.File]::ReadAllText($cfgPath, [Text.Encoding]::UTF8)
    $cfgNew = $cfgText -replace '(<add key="UseMockCommunication"[^>]*value=")false(")', '${1}true${2}'
    if ($cfgNew -notmatch 'UseMockCommunication"[^>]*value="true"') {
        Fail "[ACCEPT FAIL] 无法把 Mock 冒烟配置的 UseMockCommunication 改为 true" 2
    }
    [IO.File]::WriteAllText($cfgPath, $cfgNew, (New-Object Text.UTF8Encoding($false)))
    $pm = Start-Process -FilePath (Join-Path $mockDir "烧屏测试控制中心.exe") -WorkingDirectory $mockDir -PassThru
    $waitedM = 0
    while ($waitedM -lt 22000 -and -not $pm.HasExited) { Start-Sleep -Milliseconds 1000; $waitedM += 1000 }
    if ($pm.HasExited) { Fail ("[ACCEPT FAIL] Mock 数据冒烟启动" + [int]($waitedM / 1000) + "s内退出，码=" + $pm.ExitCode) 2 }
    try { Stop-Process -Id $pm.Id -Force -ErrorAction SilentlyContinue } catch { }
    Start-Sleep -Milliseconds 1500
    $mockLog = Get-ChildItem -LiteralPath (Join-Path $mockDir "Logs") -Filter "AppLog_*.log" -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $mockLog) { Fail "[ACCEPT FAIL] Mock 冒烟后无 AppLog" 2 }
    $mockLogText = [IO.File]::ReadAllText($mockLog.FullName, [Text.Encoding]::UTF8)
    if (-not ($mockLogText.Contains("[启动]") -and $mockLogText.Contains($ReleaseLabel))) {
        Fail "[ACCEPT FAIL] Mock 包 AppLog 水印不对" 2
    }
    $mockCrash = Get-ChildItem -LiteralPath (Join-Path $mockDir "Logs") -Filter "Crash_*.log" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($mockCrash) { Fail ("[ACCEPT FAIL] Mock 冒烟产生崩溃日志：" + $mockCrash.Name) 2 }
    foreach ($lf in @(Get-ChildItem -LiteralPath (Join-Path $mockDir "Logs") -File -ErrorAction SilentlyContinue)) {
        $lt = [IO.File]::ReadAllText($lf.FullName, [Text.Encoding]::UTF8)
        if ($lt.Contains("托管完整性校验未通过") -or $lt.Contains("完整性清单签名校验失败")) {
            Fail ("[ACCEPT FAIL] Mock 包日志出现托管完整性校验失败：" + $lf.Name) 2
        }
    }
    Write-Host ("[MOCK-SMOKE-OK] UseMockCommunication=true 存活" + [int]($waitedM / 1000) + "s + 无崩溃 + 完整性无失败日志") -ForegroundColor Green

    # B3 定稿复核：受保护文件在验收/冒烟之后一个字节都不能变（只读校验）
    if (-not $DebugPackage) {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $MakeIntegrity -Verify -TargetDir $pkgDir `
            -Header $integrityHeader -PubKeyB64 $integrityPubKey -Version $ReleaseLabel
        if ($LASTEXITCODE -ne 0) { Fail "[ACCEPT FAIL] 定稿 integrity.dat 复核失败（受保护文件被改动）" 2 }
    }
    # B4 发布包纪律：不得夹带 pdb / Mapping / 私钥 / 运行时数据
    $stray = Get-ChildItem -LiteralPath $pkgDir -Recurse -File |
        Where-Object { $_.Extension -eq ".pdb" -or $_.Name -like "Mapping*" -or $_.Name -like "*SignKey*" -or
                      $_.Extension -eq ".key" -or
                      $_.Name -in @("Users.json","Recipes.json","RememberedLogin.json","TestSession.json") }
    if ($stray -and @($stray).Count -gt 0) {
        Fail ("[ACCEPT FAIL] 发布包夹带禁止文件：" + ((@($stray) | ForEach-Object { $_.Name }) -join ", ")) 2
    }
    Write-Host "[ACCEPT-B PASS]" -ForegroundColor Green

    # ---------- 6. 收尾 ----------
    Write-Host ""
    Write-Host "========== [6/6] 发版完成 =========="
    Write-Host ("  包（拷工控机）: " + $pkgDir)
    Write-Host ("  归档（内部留底）: " + $arcDir)
    Write-Host "  混淆模块: 烧屏测试控制中心.exe / Kaleidoscope.Core.dll / Kaleidoscope.Security.dll"
    if (-not $DebugPackage) {
        $nProt = @(Get-Content -LiteralPath (Join-Path $pkgDir "integrity.dat") -ErrorAction SilentlyContinue | Where-Object { $_ -match '^[0-9a-fA-F]{64}  ' }).Count
        $guardSha = (Get-Sha256Hex (Join-Path $pkgDir "KxSecurityNative.dll")).Substring(0, 16)
        Write-Host ("  [加固] Obfuscar + ConfuserEx 两层混淆；ReleaseGuard 版 KxSecurityNative.dll（sha256=" + $guardSha + "）+ integrity.dat（受保护 " + $nProt + " 个文件，header=" + $integrityHeader + "，已签名并复核）")
        Write-Host "  [红线] integrity.dat 生成后受保护文件一个字节都不能再改；现场可改 exe.config（不在清单内）"
    }
}
finally {
    if ($flipped) {
        Copy-Item -LiteralPath $wmBackup -Destination $wmFile -Force
        $after = [IO.File]::ReadAllText($wmFile, [Text.Encoding]::UTF8)
        $before = [IO.File]::ReadAllText($wmBackup, [Text.Encoding]::UTF8)
        if ($after -ceq $before) { Write-Host "混淆标记已还原（IsObfuscatedBuild=false）" }
        else { Write-Host "[WARN] 标记还原校验失败，请手动检查 BuildWatermark.cs！" -ForegroundColor Red }
    }
}

Write-Host ""
Write-Host "==========================================" -ForegroundColor Green
Write-Host " 发版成功 + 验收全过" -ForegroundColor Green
Write-Host "==========================================" -ForegroundColor Green
exit 0
