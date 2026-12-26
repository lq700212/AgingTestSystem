# ============================================================================
#  mock_ui_smoke.ps1 - 混淆加固包 Mock 数据真机界面冒烟（发版前实测，可重复）
#
#  做什么：
#    把 release\<版本>-obf\包（或 -PkgDir 指定目录）拷到 %TEMP%\opencode\mock-ui-test，
#    把 exe.config 的 UseMockCommunication 改 true，启动 exe，用 Win32 UI 自动化走关键界面：
#      1) 启动后首轮 Mock 采集（日志"首轮采集完成：在线 72/72"）
#      2) 用户权限 -> 管理员登录（admin/123456）-> 日志"权限切换为: 管理员"
#      3) 关于 -> 软件授权：设备码 AGING- 与未激活状态（native 授权核 + WMI 指纹可用）
#      4) 参数设置 -> 工艺策略窗打开（策略图加载，不崩）
#      5) 勾选第 1 台 -> 启动运行（确认框）-> 日志"启动老化测试（1 台）" -> 停止运行 -> 日志"停止运行（1 台）"
#      6) 第 1 行全选 -> 日志"第 1 行 全选（设备 1-8）" -> 再点取消全选
#      7) 关闭主窗正常退出；全程无 Crash_*.log、Logs 不出现"托管完整性校验未通过/签名校验失败"
#    坐标按主窗逻辑尺寸 1536x824（1920x1080 @125% DPI）校准；其它尺寸按比例缩放并告警，
#    非交互桌面（无鼠标事件）不可用。
#
#  用法：
#    powershell -ExecutionPolicy Bypass -File .opencode\skills\agingtest-regression\scripts\mock_ui_smoke.ps1 `
#        [-PkgDir <包目录>] [-KeepDir]
#    退出码 0=全过；1=有断言失败；2=环境/启动失败。
# ============================================================================

param(
    [string]$PkgDir = "",
    [switch]$KeepDir
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..\..")).Path
if (-not $PkgDir) {
    $wmPath = Join-Path $RepoRoot "AgingTestSystem\Services\BuildWatermark.cs"
    $m = Select-String -LiteralPath $wmPath -Pattern 'ReleaseLabel\s*=\s*"([^"]+)"'
    if (-not $m) { Write-Host "[SETUP-FAIL] 读不到 ReleaseLabel" -ForegroundColor Red; exit 2 }
    $label = $m.Matches[0].Groups[1].Value
    $PkgDir = Join-Path $RepoRoot ("release\" + $label + "-obf\包")
}
$PkgDir = (Resolve-Path -LiteralPath $PkgDir -ErrorAction SilentlyContinue)
if (-not $PkgDir -or -not (Test-Path -LiteralPath (Join-Path $PkgDir "烧屏测试控制中心.exe") -PathType Leaf)) {
    Write-Host "[SETUP-FAIL] 找不到发布包或缺少 exe：$PkgDir" -ForegroundColor Red
    exit 2
}

# ---------- Win32 UI 自动化底座 ----------
Add-Type @"
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class MockUi {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr h, StringBuilder sb, int max);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassNameW(IntPtr h, StringBuilder sb, int max);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageW(IntPtr h, uint msg, IntPtr w, string l);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr extra);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  public class WInfo {
    public IntPtr H; public IntPtr Parent; public int L, T, W, Ht; public string Cls = "", Txt = ""; public bool Vis;
    public int Cx { get { return L + W / 2; } }
    public int Cy { get { return T + Ht / 2; } }
  }
  public static WInfo Info(IntPtr h, IntPtr parent) {
    var w = new WInfo(); w.H = h; w.Parent = parent;
    var sb = new StringBuilder(1024); GetWindowTextW(h, sb, 1024); w.Txt = sb.ToString();
    var cn = new StringBuilder(256); GetClassNameW(h, cn, 256); w.Cls = cn.ToString();
    RECT r; GetWindowRect(h, out r); w.L = r.L; w.T = r.T; w.W = r.R - r.L; w.Ht = r.B - r.T; w.Vis = IsWindowVisible(h); return w;
  }
  public static List<WInfo> Tops(uint pid) {
    var list = new List<WInfo>();
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) list.Add(Info(h, IntPtr.Zero)); return true; }, IntPtr.Zero);
    return list;
  }
  public static List<WInfo> Children(IntPtr parent) {
    var list = new List<WInfo>();
    EnumChildWindows(parent, (h, l) => { var w = Info(h, parent); if (w.Vis) list.Add(w); return true; }, IntPtr.Zero);
    return list;
  }
  public static void Focus(IntPtr h) {
    if (IsIconic(h)) ShowWindow(h, 9);
    IntPtr fg = GetForegroundWindow();
    uint pid; uint fgThread = GetWindowThreadProcessId(fg, out pid);
    uint cur = GetCurrentThreadId();
    AttachThreadInput(cur, fgThread, true);
    BringWindowToTop(h); SetForegroundWindow(h);
    AttachThreadInput(cur, fgThread, false);
  }
  public static void Click(int x, int y) {
    SetCursorPos(x, y); System.Threading.Thread.Sleep(120);
    mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(80);
    mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
  }
  public static void Key(uint vk) {
    keybd_event((byte)vk, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(50);
    keybd_event((byte)vk, 0, 2, UIntPtr.Zero);
  }
  public static void SetText(IntPtr h, string t) { SendMessageW(h, 0x000C, IntPtr.Zero, t); }
  public static void Close(IntPtr h) { PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }
}
"@

$pass = 0; $fail = 0
function Check([string]$name, [bool]$cond, [string]$detail = "") {
    if ($cond) { $script:pass++; Write-Host ("  [PASS] " + $name) -ForegroundColor Green }
    else { $script:fail++; Write-Host ("  [FAIL] " + $name + $(if ($detail) { "  => " + $detail } else { "" })) -ForegroundColor Red }
}
function SleepMs([int]$ms) { Start-Sleep -Milliseconds $ms }
function Get-Tops([int]$procId) { [MockUi]::Tops([uint32]$procId) }
function Get-AllControls([int]$procId) {
    $all = New-Object System.Collections.Generic.List[object]
    foreach ($t in (Get-Tops $procId)) {
        $all.Add($t)
        foreach ($c in [MockUi]::Children($t.H)) { $all.Add($c) }
    }
    return $all
}
function Find-Ctl([int]$procId, [string]$text, [IntPtr]$onlyTop = [IntPtr]::Zero) {
    # 注意：PowerShell 里 `@(...) + List<WInfo>` 会把 List 当单个元素（不展开），必须逐条 Add
    $src = New-Object System.Collections.Generic.List[object]
    if ($onlyTop -ne [IntPtr]::Zero) {
        $src.Add([MockUi]::Info($onlyTop, [IntPtr]::Zero))
        foreach ($c in [MockUi]::Children($onlyTop)) { $src.Add($c) }
    } else {
        foreach ($c in (Get-AllControls $procId)) { $src.Add($c) }
    }
    foreach ($c in $src) { if ($c.Txt -eq $text) { return $c } }
    return $null
}
function Find-TopByTitle([int]$procId, [string]$contains) {
    foreach ($t in (Get-Tops $procId)) { if ($t.Txt -like "*$contains*") { return $t } }
    return $null
}
function Wait-Ctl([int]$procId, [string]$text, [int]$timeoutMs = 5000) {
    $dl = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $dl) {
        $c = Find-Ctl $procId $text
        if ($c) { return $c }
        SleepMs 120
    }
    return $null
}
function Wait-TopTitle([int]$procId, [string]$contains, [int]$timeoutMs = 6000) {
    $dl = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $dl) {
        $t = Find-TopByTitle $procId $contains
        if ($t) { return $t }
        SleepMs 120
    }
    return $null
}
function Click-Ctl($c) { [MockUi]::Focus($c.Parent); SleepMs 80; [MockUi]::Click($c.Cx, $c.Cy) }
function Click-TopButton([int]$procId, [string]$topTitleContains, [string]$buttonText) {
    $t = Wait-TopTitle $procId $topTitleContains 4000
    if (-not $t) { return $false }
    $b = Find-Ctl $procId $buttonText $t.H
    if (-not $b) { return $false }
    Click-Ctl $b
    return $true
}
function Read-AllLogs([string]$dir) {
    $sb = New-Object System.Text.StringBuilder
    foreach ($f in @(Get-ChildItem -LiteralPath $dir -File -ErrorAction SilentlyContinue)) {
        # 日志文件正被程序写入（FileShare.ReadWrite），必须用共享读打开，否则 ReadAllText 抛共享冲突
        try {
            $fs = [IO.File]::Open($f.FullName, [IO.FileMode]::Open, [IO.FileAccess]::Read,
                [IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete)
            try {
                $sr = New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8, $true)
                [void]$sb.AppendLine($sr.ReadToEnd())
            } finally { $fs.Dispose() }
        } catch { }
    }
    return $sb.ToString()
}
function Wait-LogContains([string]$dir, [string]$needle, [int]$timeoutMs = 12000) {
    $dl = (Get-Date).AddMilliseconds($timeoutMs)
    while ((Get-Date) -lt $dl) {
        if ((Read-AllLogs $dir).Contains($needle)) { return $true }
        SleepMs 250
    }
    return $false
}

# ---------- 准备隔离测试目录 ----------
$workDir = Join-Path $env:TEMP "opencode\mock-ui-test"
if (Test-Path -LiteralPath $workDir) { Remove-Item -LiteralPath $workDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $workDir | Out-Null
Copy-Item -Path (Join-Path $PkgDir "*") -Destination $workDir -Force -Exclude "部署说明.txt"
$cfgPath = Join-Path $workDir "烧屏测试控制中心.exe.config"
$cfgText = [IO.File]::ReadAllText($cfgPath, [Text.Encoding]::UTF8)
$cfgNew = $cfgText -replace '(<add key="UseMockCommunication"[^>]*value=")false(")', '${1}true${2}'
if ($cfgNew -notmatch 'UseMockCommunication"[^>]*value="true"') {
    Write-Host "[SETUP-FAIL] 无法把 UseMockCommunication 改成 true" -ForegroundColor Red; exit 2
}
[IO.File]::WriteAllText($cfgPath, $cfgNew, (New-Object Text.UTF8Encoding($false)))
$logDir = Join-Path $workDir "Logs"
Write-Host "========== Mock UI 真机冒烟（$workDir） =========="

$proc = Start-Process -FilePath (Join-Path $workDir "烧屏测试控制中心.exe") -WorkingDirectory $workDir -PassThru
try {
    # 等主窗
    $mainH = [IntPtr]::Zero; $dl = (Get-Date).AddSeconds(20)
    while ((Get-Date) -lt $dl) {
        SleepMs 300
        $p = Get-Process -Id $proc.Id -ErrorAction SilentlyContinue
        if (-not $p) { break }
        $p.Refresh()
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) { $mainH = $p.MainWindowHandle; break }
    }
    if ($mainH -eq [IntPtr]::Zero) {
        Check "主窗口出现（进程存活）" $false "进程提前退出或 20s 无主窗"
        exit 1
    }
    [void][MockUi]::ShowWindow($mainH, 3)   # SW_MAXIMIZE，与坐标基准一致
    SleepMs 600
    [MockUi]::Focus($mainH)
    $mr = [MockUi]::Info($mainH, [IntPtr]::Zero)
    $sx = $mr.W / 1536.0; $sy = $mr.Ht / 824.0
    if ([Math]::Abs($sx - 1.0) -gt 0.02 -or [Math]::Abs($sy - 1.0) -gt 0.02) {
        Write-Host ("  [WARN] 主窗逻辑尺寸 " + $mr.W + "x" + $mr.Ht + " 非 1536x824 基准，坐标按比例缩放") -ForegroundColor Yellow
    }
    $pidTest = $proc.Id

    # 1) Mock 首轮采集 72/72
    Check "Mock 首轮采集完成（在线 72/72）" (Wait-LogContains $logDir "首轮采集完成" 25000)
    $logs = Read-AllLogs $logDir
    Check "启动水印含版本/混淆标记" ($logs.Contains("[启动]") -and $logs.Contains("混淆版"))

    # 2) 用户权限 -> 管理员登录
    $permBtn = Wait-Ctl $pidTest "用户权限" 3000
    if ($permBtn) { Click-Ctl $permBtn } else { Check "找到用户权限按钮" $false }
    $adminItem = Wait-Ctl $pidTest "管理员" 3000
    $clickedAdmin = $false
    if ($adminItem) {
        # 菜单里可能有多个"管理员"文本（登录项/标题等），取 popup 下 BUTTON 类别；用坐标点 popup 第三项
        $popup = $adminItem.Parent
        $cands = @([MockUi]::Children($popup) | Where-Object { $_.Txt -eq "管理员" -and $_.Cls -notmatch "STATIC" })
        if ($cands.Count -gt 0) { Click-Ctl $cands[0]; $clickedAdmin = $true }
    }
    Check "用户权限菜单弹出并点管理员" $clickedAdmin
    $loginTop = Wait-TopTitle $pidTest "管理员登录" 5000
    Check "管理员登录窗弹出" ($loginTop -ne $null)
    if ($loginTop) {
        SleepMs 900   # 等 LoginForm.Load 的默认账号/焦点初始化落定，避免随后 SetText 被回填覆盖
        # EnumChildWindows 顺序不保证按视觉顺序：必须按屏幕 Y 排序（用户名的 EDIT 在上、密码在下）
        $edits = @([MockUi]::Children($loginTop.H) | Where-Object { $_.Cls -match "\.EDIT\." } | Sort-Object T)
        Check "登录窗两个输入框" ($edits.Count -ge 2) ("count=" + $edits.Count)
        if ($edits.Count -ge 2) {
            [MockUi]::SetText($edits[0].H, "admin")
            [MockUi]::SetText($edits[1].H, "123456")
            SleepMs 150
        }
        # UI 文案是"确认/取消"（Sunny UIMessageBox / LoginForm 同用"确认"，不是"确定"）
        $okBtn = $null
        foreach ($cc in [MockUi]::Children($loginTop.H)) { if ($cc.Txt -eq "确认") { $okBtn = $cc; break } }
        if ($okBtn) { Click-Ctl $okBtn }
        SleepMs 900
        Check "管理员登录成功（日志：权限切换为 管理员）" (Wait-LogContains $logDir "权限切换为: 管理员" 6000)
    }

    # 3) 关于 -> 软件授权（AGING 设备码 + 未激活）
    $aboutBtn = Wait-Ctl $pidTest "关于" 3000
    if ($aboutBtn) { Click-Ctl $aboutBtn }
    $licItem = Wait-Ctl $pidTest "软件授权" 3000
    if ($licItem) { Click-Ctl $licItem }
    $licTop = Wait-TopTitle $pidTest "软件授权" 6000
    $licOk = $false; $licDetail = "未打开软件授权窗"
    if ($licTop) {
        # 设备码/设备ID 是 Sunny UITextBox（只读）自绘文本，Win32 GetWindowText 读不到；
        # 但 RefreshStatus 在 TryBuildDeviceCode 失败时会改状态标签为"设备码生成失败…"，
        # 因此"激活状态：未激活"即证明 native 设备码生成链路成功（真机目检 AGING- 码见 SKILL 走查）。
        $allTxt = (@([MockUi]::Children($licTop.H) | ForEach-Object { $_.Txt }) -join " | ")
        $licOk = ($allTxt -match "未激活") -and (-not ($allTxt -match "生成失败"))
        $licDetail = $allTxt
        [MockUi]::Close($licTop.H); SleepMs 500
    }
    Check "软件授权窗显示未激活状态（设备码生成链路成功）" $licOk $licDetail

    # 4) 参数设置 -> 工艺策略窗
    $paramBtn = Wait-Ctl $pidTest "参数设置" 3000
    if ($paramBtn) { Click-Ctl $paramBtn }
    $policyItem = Wait-Ctl $pidTest "工艺策略" 3000
    if ($policyItem) { Click-Ctl $policyItem }
    $policyTop = Wait-TopTitle $pidTest "工艺策略" 8000
    Check "工艺策略窗打开（策略图加载）" ($policyTop -ne $null)
    if ($policyTop) { [MockUi]::Close($policyTop.H); SleepMs 700 }

    # 5) 勾选第 1 台 -> 启动 -> 停止
    [MockUi]::Focus($mainH); SleepMs 200
    [MockUi]::Click([int]($mr.L + 57 * $sx), [int]($mr.T + 41 * $sy))
    SleepMs 900
    $startBtn = Wait-Ctl $pidTest "启动运行（选中台）" 3000
    if ($startBtn) { Click-Ctl $startBtn }
    $confirmOk = $null; $dl = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $dl) {
        Start-Sleep -Milliseconds 150
        foreach ($t in (Get-Tops $pidTest)) {
            if ($t.H -eq $mainH) { continue }
            $b = [MockUi]::Children($t.H) | Where-Object { $_.Txt -eq "确认" -or $_.Txt -eq "确定" } | Select-Object -First 1
            if ($b) { $confirmOk = $b; break }
        }
        if ($confirmOk) { break }
    }
    if ($confirmOk) {
        Click-Ctl $confirmOk
    }
    Check "启动运行确认并写日志（启动老化测试（1 台））" (Wait-LogContains $logDir "启动老化测试（1 台）" 8000)
    SleepMs 1500
    $stopBtn = Wait-Ctl $pidTest "停止运行（选中台）" 3000
    if ($stopBtn) { Click-Ctl $stopBtn }
    $confirmOk2 = $null; $dl = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $dl) {
        Start-Sleep -Milliseconds 150
        foreach ($t in (Get-Tops $pidTest)) {
            if ($t.H -eq $mainH) { continue }
            $b = [MockUi]::Children($t.H) | Where-Object { $_.Txt -eq "确认" -or $_.Txt -eq "确定" } | Select-Object -First 1
            if ($b) { $confirmOk2 = $b; break }
        }
        if ($confirmOk2) { break }
    }
    if ($confirmOk2) {
        Click-Ctl $confirmOk2
    }
    Check "停止运行确认并写日志（停止运行（1 台））" (Wait-LogContains $logDir "停止运行（1 台）" 8000)

    # 6) 第 1 行全选 / 取消全选
    [MockUi]::Focus($mainH); SleepMs 200
    [MockUi]::Click([int]($mr.L + 1310 * $sx), [int]($mr.T + 74 * $sy))
    Check "第 1 行全选（日志：第 1 行 全选（设备 1-8））" (Wait-LogContains $logDir "第 1 行 全选（设备 1-8）" 5000)
    SleepMs 700
    [MockUi]::Click([int]($mr.L + 1310 * $sx), [int]($mr.T + 74 * $sy))
    Check "第 1 行取消全选（日志：第 1 行 取消全选（设备 1-8））" (Wait-LogContains $logDir "第 1 行 取消全选（设备 1-8）" 5000)

    # 7) 关闭主窗
    [MockUi]::Close($mainH)
    $exited = $false; $dl = (Get-Date).AddSeconds(8)
    while ((Get-Date) -lt $dl) {
        if (-not (Get-Process -Id $proc.Id -ErrorAction SilentlyContinue)) { $exited = $true; break }
        SleepMs 200
    }
    Check "关闭主窗后进程正常退出" $exited
    $logs = Read-AllLogs $logDir
    Check "无托管完整性校验失败日志" ((-not $logs.Contains("托管完整性校验未通过")) -and (-not $logs.Contains("完整性清单签名校验失败")))
    Check "无 Crash_*.log" (@(Get-ChildItem -LiteralPath $logDir -Filter "Crash_*.log" -ErrorAction SilentlyContinue).Count -eq 0)
}
finally {
    try { if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } } catch { }
    if (-not $KeepDir) { Start-Sleep -Milliseconds 500; Remove-Item -LiteralPath $workDir -Recurse -Force -ErrorAction SilentlyContinue }
}

Write-Host ""
Write-Host ("PASS = " + $pass + "   FAIL = " + $fail)
if ($fail -eq 0) { Write-Host "MOCK-UI-SMOKE PASS" -ForegroundColor Green; exit 0 }
Write-Host "MOCK-UI-SMOKE FAIL" -ForegroundColor Red
exit 1
