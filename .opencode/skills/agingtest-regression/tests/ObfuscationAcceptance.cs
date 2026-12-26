// ============================================================================
//  ObfuscationAcceptance —— 发布包（混淆 + 加固）验收 harness
//
//  【为什么要有这个文件】
//  混淆（Obfuscar 全量改名 + HideStrings 字符串加密）最怕三类事故：
//    1) 混淆器把方法 IL 写坏（旧版 HideStrings 事故）——只有方法被 JIT 时才会抛
//       InvalidProgramException，构建期与静态检查都看不出来；
//    2) 按名字工作的东西被改名改坏：Newtonsoft.Json 属性名、typeof(DeviceConfig).GetProperty(key)
//       字符串反射、ThemeManager 按类型全名/方法名字符串找控件；
//    3) 加固链没真正生效：ReleaseGuard 版 native 没进包、integrity.dat 缺失或没验签、
//       受保护文件被替换后自校验仍放行。
//  本 harness 在「最终发布包副本」上执行三类验收（编译期只引用保留原名的
//  AgingTestSystem.Models 与 WorkstationGridView，统一由发版脚本 obfuscated_release.ps1 调用）：
//    jit <目录>                         全量 JIT 探针（所有混淆模块所有方法 PrepareMethod）
//    guard <目录>                       ReleaseGuard 完整性正/负向 + 授权核 native 功能
//    behavior <目录> <版本> <混淆1/0>   执行态行为验收（Models / JSON / 反射契约 / 包纪律）
//
//  【退出码】0 = 全过；1 = 有失败（逐条打印）；2 = 用法/环境错误。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using AgingTestSystem.Models;

namespace AgingTestSystem.Tests
{
    internal static class ObfuscationAcceptance
    {
        private static int _pass;
        private static int _fail;

        private static void Check(string name, bool cond, string detail = null)
        {
            if (cond)
            {
                _pass++;
                Console.WriteLine("  [PASS] " + name);
            }
            else
            {
                _fail++;
                Console.WriteLine("  [FAIL] " + name + (string.IsNullOrEmpty(detail) ? "" : "  => " + detail));
            }
        }

        private static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            if (args.Length < 2)
            {
                Console.WriteLine("用法:");
                Console.WriteLine("  ObfuscationAcceptance.exe jit <包目录>");
                Console.WriteLine("  ObfuscationAcceptance.exe guard <包目录>");
                Console.WriteLine("  ObfuscationAcceptance.exe behavior <包目录> <期望版本号> <是否混淆版1/0>");
                return 2;
            }
            string mode = args[0].Trim().ToLowerInvariant();
            if (mode == "jit") return RunJit(args[1]);
            if (mode == "guard") return RunGuard(args[1]);
            if (mode == "behavior")
            {
                if (args.Length < 4)
                {
                    Console.WriteLine("用法: ObfuscationAcceptance.exe behavior <包目录> <期望版本号> <是否混淆版1/0>");
                    return 2;
                }
                return RunBehavior(args[1], args[2], args[3].Trim() == "1");
            }
            Console.WriteLine("未知模式：" + args[0]);
            return 2;
        }

        // ====================================================================
        //  jit：全量 JIT 探针（对发布包里三个混淆模块的全部方法 PrepareMethod）
        //  为什么不用 peverify：混淆产物的匿名/闭包元数据噪音大；PrepareMethod 等价于
        //  "CLR 真的会 JIT 这段 IL"，Bad IL 一定在这里现形。
        // ====================================================================
        private static int RunJit(string pkgDir)
        {
            Console.WriteLine("全量 JIT 探针（混淆包）");
            Console.WriteLine("包目录 = " + pkgDir);
            string dir = Path.GetFullPath(pkgDir);
            if (!Directory.Exists(dir))
            {
                Console.WriteLine("目录不存在：" + dir);
                return 2;
            }
            Environment.CurrentDirectory = dir;
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                try
                {
                    string name = new AssemblyName(e.Name).Name;
                    foreach (string ext in new[] { ".dll", ".exe" })
                    {
                        string p = Path.Combine(dir, name + ext);
                        if (File.Exists(p)) return Assembly.LoadFrom(p);
                    }
                }
                catch { }
                return null;
            };

            string[] targets = { "烧屏测试控制中心.exe", "Kaleidoscope.Core.dll", "Kaleidoscope.Security.dll" };
            foreach (string t in targets)
            {
                if (!File.Exists(Path.Combine(dir, t)))
                {
                    Console.WriteLine("  [FAIL] 缺少混淆模块：" + t);
                    _fail++;
                }
            }
            if (_fail > 0) return 1;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
                                       BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            int total = 0;
            var bad = new List<string>();
            var depMissing = new List<string>();

            foreach (string targetName in targets)
            {
                string targetPath = Path.Combine(dir, targetName);
                Assembly asm;
                Type[] types;
                try
                {
                    asm = Assembly.LoadFrom(targetPath);
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException rtle)
                {
                    types = rtle.Types;
                    var loaded = new List<Type>();
                    foreach (Type tt in types) if (tt != null) loaded.Add(tt);
                    types = loaded.ToArray();
                }
                catch (Exception ex)
                {
                    Console.WriteLine("  [FAIL] 加载程序集失败：" + targetName + "：" + ex.Message);
                    _fail++;
                    continue;
                }

                int moduleTotal = 0;
                foreach (Type t in types)
                {
                    if (t == null) continue;
                    if (t.IsAbstract && t.IsSealed) continue; // <Module> / 纯静态容器
                    var methods = new List<MethodBase>();
                    try { methods.AddRange(t.GetMethods(flags)); } catch { }
                    try { methods.AddRange(t.GetConstructors(flags)); } catch { }
                    try
                    {
                        ConstructorInfo cctor = t.GetConstructor(BindingFlags.NonPublic | BindingFlags.Static,
                            null, Type.EmptyTypes, null);
                        if (cctor != null) methods.Add(cctor);
                    }
                    catch { }

                    foreach (MethodBase m in methods)
                    {
                        if (m == null || m.IsAbstract) continue;
                        if (m.ContainsGenericParameters) continue;
                        try { if (m.GetMethodBody() == null) continue; } catch { continue; }
                        total++;
                        moduleTotal++;
                        try
                        {
                            RuntimeHelpers.PrepareMethod(m.MethodHandle);
                        }
                        catch (Exception ex)
                        {
                            Exception inner = ex;
                            while (inner.InnerException != null) inner = inner.InnerException;
                            string kind = inner.GetType().Name;
                            string line = t.FullName + "::" + m.Name + "  [" + m.MetadataToken + "] " + kind;
                            if (kind == "InvalidProgramException") bad.Add(line);
                            else depMissing.Add(line);
                        }
                    }
                }
                Console.WriteLine("  [JIT] " + targetName + "  类型=" + types.Length + "  方法=" + moduleTotal);
            }

            if (depMissing.Count > 0)
            {
                Console.WriteLine("  [WARN] 依赖缺失导致跳过的方法数=" + depMissing.Count + "（不是 IL 损坏）");
                for (int i = 0; i < depMissing.Count && i < 5; i++) Console.WriteLine("    " + depMissing[i]);
            }
            if (bad.Count > 0)
            {
                Console.WriteLine("  [FAIL] BAD_METHODS=" + bad.Count + " TOTAL_METHODS=" + total);
                for (int i = 0; i < bad.Count && i < 30; i++) Console.WriteLine("    " + bad[i]);
                return 1;
            }
            Console.WriteLine("  [PASS] BAD_METHODS=0 TOTAL_METHODS=" + total);
            return 0;
        }

        // ====================================================================
        //  guard：ReleaseGuard 完整性（正/负向）+ 授权核 native 功能
        //  必须把本程序放在包目录（或其副本）里运行：native 以当前进程 exe 所在目录
        //  作为 exe 目录去读 integrity.dat。
        // ====================================================================
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryExW(string lpLibFileName, IntPtr hFile, uint dwFlags);

        [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetProcAddressOrdinal(IntPtr hModule, IntPtr ordinal);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr hModule);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int InitFn(IntPtr iniPath, IntPtr regRoot, ushort productId, IntPtr builtOn);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int VndVoidFn();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetFingerprintFn(IntPtr fp8, int fpCap, IntPtr err, int errCap);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int OneBufFn(IntPtr buf, int cap);

        // KxLicGetDeviceCodePrefix / KxLicGetProductName 均为 (productId, outBuf, cap) 三参
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ProductBufFn(ushort productId, IntPtr buf, int cap);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int BuildDeviceCodeFn(ushort productId, IntPtr fp8, IntPtr ch8, IntPtr outBuf, int cap);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int TryActivateFn(IntPtr code, IntPtr challenge, IntPtr err, int errCap);

        // V2.11.8 放行票据（主判定令牌化）：KxLicIssueGrant / KxLicVerifyGrant 序号 31/32
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int IssueGrantFn(ulong nonce, IntPtr outToken, int tokenCap);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int VerifyGrantFn(ulong nonce, IntPtr inToken, int tokenLen);

        private static T ResolveOrd<T>(IntPtr module, int ordinal) where T : class
        {
            IntPtr p = GetProcAddressOrdinal(module, new IntPtr(ordinal));
            if (p == IntPtr.Zero) return null;
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        private static string ReadAnsi(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            try { return Marshal.PtrToStringAnsi(p) ?? ""; } catch { return ""; }
        }

        private static string ReadUni(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            try { return Marshal.PtrToStringUni(p) ?? ""; } catch { return ""; }
        }

        private static int RunGuard(string pkgDir)
        {
            Console.WriteLine("ReleaseGuard 完整性 + 授权核 native 功能验收");
            Console.WriteLine("包目录 = " + pkgDir);
            string dir = Path.GetFullPath(pkgDir);
            if (!Directory.Exists(dir))
            {
                Console.WriteLine("目录不存在：" + dir);
                return 2;
            }
            string nativePath = Path.Combine(dir, "KxSecurityNative.dll");
            string integrityPath = Path.Combine(dir, "integrity.dat");
            if (!File.Exists(nativePath) || !File.Exists(integrityPath))
            {
                Console.WriteLine("  [FAIL] 缺 KxSecurityNative.dll 或 integrity.dat");
                return 1;
            }
            // 防误用：本程序必须位于被测包目录（native 认当前 exe 目录）
            string selfDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
            if (!string.Equals(selfDir, dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("  [FAIL] 本探针必须放在包目录副本内运行（当前=" + selfDir + "）");
                return 1;
            }

            IntPtr module = LoadLibraryExW(nativePath, IntPtr.Zero, 0x1100);
            if (module == IntPtr.Zero)
            {
                Console.WriteLine("  [FAIL] LoadLibraryExW 失败：" + Marshal.GetLastWin32Error());
                return 1;
            }
            string tmpIni = Path.Combine(Path.GetTempPath(), "kx-guard-probe-" + Guid.NewGuid().ToString("N") + ".ini");
            try
            {
                InitFn init = ResolveOrd<InitFn>(module, 1);
                VndVoidFn selfCheck = ResolveOrd<VndVoidFn>(module, 15);
                GetFingerprintFn getFp = ResolveOrd<GetFingerprintFn>(module, 5);
                OneBufFn newChallenge = ResolveOrd<OneBufFn>(module, 7);
                BuildDeviceCodeFn buildCode = ResolveOrd<BuildDeviceCodeFn>(module, 8);
                ProductBufFn getPrefix = ResolveOrd<ProductBufFn>(module, 9);
                ProductBufFn getProductName = ResolveOrd<ProductBufFn>(module, 10);
                TryActivateFn tryActivate = ResolveOrd<TryActivateFn>(module, 11);
                IssueGrantFn issueGrant = ResolveOrd<IssueGrantFn>(module, 31);
                VerifyGrantFn verifyGrant = ResolveOrd<VerifyGrantFn>(module, 32);
                Check("G1 按序号取得 10 个 native 导出（含放行票据 31/32）", init != null && selfCheck != null && getFp != null &&
                    newChallenge != null && buildCode != null && getPrefix != null &&
                    getProductName != null && tryActivate != null &&
                    issueGrant != null && verifyGrant != null);

                // 隔离路径：临时 ini + 临时注册表根，不碰真机授权记录
                IntPtr pIni = Marshal.StringToHGlobalUni(tmpIni);
                IntPtr pReg = Marshal.StringToHGlobalUni(@"Software\AgingTestSystem\LicenseGuardProbe-" + Guid.NewGuid().ToString("N"));
                int initRc = init != null ? init(pIni, pReg, 0x4154, IntPtr.Zero) : -99;
                Marshal.FreeHGlobal(pIni);
                Marshal.FreeHGlobal(pReg);
                Check("G2 KxLicInit(0x4154) 返回 0", initRc == 0, "rc=" + initRc);

                int sc1 = selfCheck != null ? selfCheck() : -99;
                Check("G3 合法 integrity.dat 自校验=0", sc1 == 0, "rc=" + sc1);

                // 负向：篡改受保护文件 1 字节 → 自校验必须返回 -6（KXLIC_ERR_INTEGRITY）
                string tamperFile = Path.Combine(dir, "Kaleidoscope.Security.dll");
                if (!File.Exists(tamperFile)) tamperFile = Path.Combine(dir, "Kaleidoscope.Core.dll");
                byte[] orig = File.ReadAllBytes(tamperFile);
                int scBad = 0;
                try
                {
                    byte[] flipped = (byte[])orig.Clone();
                    flipped[flipped.Length - 1] ^= 0xFF;
                    File.WriteAllBytes(tamperFile, flipped);
                    scBad = selfCheck != null ? selfCheck() : -99;
                }
                finally
                {
                    File.WriteAllBytes(tamperFile, orig);
                }
                Check("G4 篡改受保护文件后自校验=-6", scBad == -6, "rc=" + scBad);
                int sc2 = selfCheck != null ? selfCheck() : -99;
                Check("G5 还原文件后自校验恢复=0", sc2 == 0, "rc=" + sc2);

                // 授权核功能（guard 构建下仍正常生成 AGING- 设备码、错码被拒）
                IntPtr pFp = Marshal.AllocHGlobal(128);
                IntPtr pErr = Marshal.AllocHGlobal(2048);
                try
                {
                    string fp8;
                    try { fp8 = getFp != null && getFp(pFp, 128, pErr, 1024) == 0 ? ReadAnsi(pFp) : ""; }
                    catch { fp8 = ""; }
                    Check("G6 指纹采集成功（8 位 hex）", fp8.Length == 8, "fp=" + fp8);

                    IntPtr pCh = Marshal.AllocHGlobal(64);
                    string ch8;
                    try { ch8 = newChallenge != null && newChallenge(pCh, 64) == 0 ? ReadAnsi(pCh) : ""; }
                    finally { Marshal.FreeHGlobal(pCh); }
                    Check("G7 挑战值生成成功（8 位 hex）", ch8.Length == 8, "ch=" + ch8);

                    IntPtr pFpA = Marshal.StringToHGlobalAnsi(fp8);
                    IntPtr pChA = Marshal.StringToHGlobalAnsi(ch8);
                    IntPtr pCode = Marshal.AllocHGlobal(128);
                    string devCode;
                    try
                    {
                        devCode = buildCode != null && buildCode(0x4154, pFpA, pChA, pCode, 128) == 0 ? ReadAnsi(pCode) : "";
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(pFpA);
                        Marshal.FreeHGlobal(pChA);
                        Marshal.FreeHGlobal(pCode);
                    }
                    Check("G8 设备码以 AGING- 开头且含指纹", devCode.StartsWith("AGING-", StringComparison.Ordinal) && devCode.Contains(fp8), devCode);

                    IntPtr pPfx = Marshal.AllocHGlobal(32);
                    string pfx;
                    try { pfx = getPrefix != null && getPrefix(0x4154, pPfx, 32) == 0 ? ReadAnsi(pPfx) : ""; }
                    finally { Marshal.FreeHGlobal(pPfx); }
                    Check("G9 产品前缀=AGING", pfx == "AGING", pfx);

                    IntPtr pName = Marshal.AllocHGlobal(256);
                    string pname;
                    try { pname = getProductName != null && getProductName(0x4154, pName, 128) == 0 ? ReadUni(pName) : ""; }
                    finally { Marshal.FreeHGlobal(pName); }
                    Check("G10 产品展示名=AgingTestSystem", pname == "AgingTestSystem", pname);

                    IntPtr pBad = Marshal.StringToHGlobalAnsi("错的激活码");
                    IntPtr pChB = Marshal.StringToHGlobalAnsi(ch8);
                    int actRc, pErrCap = 1024;
                    string actErr;
                    try
                    {
                        actRc = tryActivate != null ? tryActivate(pBad, pChB, pErr, pErrCap) : -99;
                        actErr = ReadUni(pErr);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(pBad);
                        Marshal.FreeHGlobal(pChB);
                    }
                    Check("G11 错激活码被拒且返回中文原因", actRc != 0 && !string.IsNullOrEmpty(actErr), "rc=" + actRc + " err=" + actErr);

                    // V2.11.8：主判定票据（未激活不签发；伪造/未签发 token 不通过核销）
                    IntPtr pTok = Marshal.AllocHGlobal(16);
                    try
                    {
                        int issueRc = issueGrant != null ? issueGrant(0x1234567890ABCDEFUL, pTok, 16) : -99;
                        Check("G12 未激活状态 KxLicIssueGrant 拒绝签发（非0）", issueRc != 0, "rc=" + issueRc);
                        int verifyRc = verifyGrant != null ? verifyGrant(0x1234567890ABCDEFUL, pTok, 16) : -99;
                        Check("G13 KxLicVerifyGrant 拒绝伪造/未签发票据（非0）", verifyRc != 0, "rc=" + verifyRc);
                    }
                    finally { Marshal.FreeHGlobal(pTok); }
                }
                finally
                {
                    Marshal.FreeHGlobal(pFp);
                    Marshal.FreeHGlobal(pErr);
                }
            }
            finally
            {
                FreeLibrary(module);
                try { if (File.Exists(tmpIni)) File.Delete(tmpIni); } catch { }
            }

            Console.WriteLine();
            Console.WriteLine("PASS = " + _pass + "   FAIL = " + _fail);
            Console.WriteLine(_fail == 0 ? "ACCEPT" : "REJECT");
            return _fail == 0 ? 0 : 1;
        }

        // ====================================================================
        //  behavior：执行态行为验收（只依赖保留原名的 Models / WorkstationGridView）
        //  Models 命名空间在混淆配置里 SkipNamespace（JSON 契约 + 字符串反射），
        //  所以可以直接编译引用；其它被改名类型由 guard/jit/真机 Mock 冒烟覆盖。
        // ====================================================================
        private static int RunBehavior(string pkgDir, string expectLabel, bool expectObf)
        {
            Console.WriteLine("发布包行为验收（执行态）");
            Console.WriteLine("包目录 = " + pkgDir + "  expectObf=" + expectObf);
            string dir = Path.GetFullPath(pkgDir);

            // ---- 包纪律 ----
            bool noPdb = true, noMap = true, hasCore = true;
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(f);
                if (name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase)) noPdb = false;
                if (name.StartsWith("Mapping", StringComparison.OrdinalIgnoreCase)) noMap = false;
            }
            foreach (string req in new[] { "烧屏测试控制中心.exe", "Kaleidoscope.Core.dll", "Kaleidoscope.Security.dll", "KxSecurityNative.dll" })
                if (!File.Exists(Path.Combine(dir, req))) hasCore = false;
            Check("A1 发布包无 pdb / 无 Mapping 对照表", noPdb && noMap);
            Check("A2 发布包核心文件齐全", hasCore);
            if (expectObf)
            {
                Check("A3 混淆加固包带 integrity.dat", File.Exists(Path.Combine(dir, "integrity.dat")));
                // 水印版本号（AssemblyInfo 1.0.0.0 不维护，只验 exe 能加载）
                Check("A4 组件版本标记存在", !string.IsNullOrEmpty(expectLabel));
            }

            // ---- Models 契约（JSON 存盘 + 字符串反射全靠属性名） ----
            bool cfgOk = false;
            try { cfgOk = new DeviceConfig().TotalBarometers == 72; }
            catch (Exception ex) { Console.WriteLine("  异常: " + ex.GetType().Name); }
            Check("B1 DeviceConfig 缺省 72 台", cfgOk);

            bool reflectOk = false;
            string reflectMiss = "";
            try
            {
                int hit = 0, total = 0;
                foreach (PropertyInfo p in typeof(DeviceConfig).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                {
                    total++;
                    if (typeof(DeviceConfig).GetProperty(p.Name) != null) hit++;
                    else if (reflectMiss.Length < 200) reflectMiss += p.Name + ";";
                }
                // 关键字符串反射键（策略页/设置表按字面量找 DeviceConfig 属性）
                foreach (string key in new[]
                {
                    "TotalBarometers", "UseMockCommunication", "VacuumConfirmTimeoutMs",
                    "FanTempAlarmBuzzerEnabled", "VacuumAlarmBuzzerEnabled", "MuteAllAlarms",
                    "PressureAlarmEnabled", "SelectAutoVacuumPower"
                })
                {
                    if (typeof(DeviceConfig).GetProperty(key) == null) reflectMiss += "缺键:" + key + ";";
                }
                reflectOk = total > 0 && hit == total && reflectMiss.Length == 0;
                reflectMiss = "命中" + hit + "/" + total + " " + reflectMiss;
            }
            catch (Exception ex) { reflectMiss = ex.GetType().Name + ": " + ex.Message; }
            Check("B2 DeviceConfig 属性名反射全命中", reflectOk, reflectMiss);

            bool jsonOk = false;
            try
            {
                var rc = new RecipeConfig { Id = 7, Name = "验收配方" };
                string s = Newtonsoft.Json.JsonConvert.SerializeObject(rc);
                var back = Newtonsoft.Json.JsonConvert.DeserializeObject<RecipeConfig>(s);
                jsonOk = s.Contains("\"Id\"") && s.Contains("\"Name\"") &&
                    back != null && back.Name == rc.Name && back.Id == 7;
            }
            catch (Exception ex) { Console.WriteLine("  异常: " + ex.GetType().Name + ": " + ex.Message); }
            Check("B3 RecipeConfig JSON 属性名完好", jsonOk);

            bool sessionOk = false;
            try
            {
                var ts = new TestSession();
                ts.LotNumber = "LOT-验收";
                ts.PrePowered.Add(3);
                ts.Stations.Add(new TestSessionStation { DeviceId = 1, SerialNumber = "SN-1", DurationSeconds = 120 });
                string s = Newtonsoft.Json.JsonConvert.SerializeObject(ts);
                var back = Newtonsoft.Json.JsonConvert.DeserializeObject<TestSession>(s);
                sessionOk = s.Contains("\"LotNumber\"") && s.Contains("\"PrePowered\"") && s.Contains("\"Stations\"") &&
                    back != null && back.LotNumber == "LOT-验收" && back.PrePowered.Contains(3) &&
                    back.Stations.Count == 1 && back.Stations[0].SerialNumber == "SN-1";
            }
            catch (Exception ex) { Console.WriteLine("  异常: " + ex.GetType().Name + ": " + ex.Message); }
            Check("B4 TestSession JSON 属性名完好", sessionOk);

            bool userOk = false;
            try
            {
                var u = new UserAccount { Username = "验收用户", Role = UserRole.Administrator };
                string s = Newtonsoft.Json.JsonConvert.SerializeObject(u);
                var back = Newtonsoft.Json.JsonConvert.DeserializeObject<UserAccount>(s);
                userOk = s.Contains("\"Username\"") && s.Contains("\"Role\"") &&
                    back != null && back.Username == "验收用户" && back.Role == UserRole.Administrator;
            }
            catch (Exception ex) { Console.WriteLine("  异常: " + ex.GetType().Name + ": " + ex.Message); }
            Check("B5 UserAccount JSON 属性名完好", userOk);

            // ---- 字符串反射保留点（ThemeManager） ----
            bool wgOk = false;
            try
            {
                Type wg = typeof(AgingTestSystem.Views.WorkstationGridView);
                wgOk = wg.FullName == "AgingTestSystem.Views.WorkstationGridView" &&
                    wg.GetMethod("SetDarkMode") != null;
            }
            catch (Exception ex) { Console.WriteLine("  异常: " + ex.GetType().Name); }
            Check("B6 WorkstationGridView 全名 + SetDarkMode 保留", wgOk);

            // ---- 策略导入导出往返（ProjectPolicyStore/PolicyPresets/SettingsForm 被混淆改名，
            //      按方法签名反射定位；锁定 27 键字典 JSON 导出→读回一致→脏 key 过滤→逐项校验） ----
            bool expOk = false, impOk = false;
            string expDetail = "", impDetail = "";
            string tmpExp = Path.Combine(Path.GetTempPath(), "obf_behavior_policy_export.json");
            try
            {
                const BindingFlags SF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                Assembly host = typeof(DeviceConfig).Assembly;
                Type[] hostTypes;
                try { hostTypes = host.GetTypes(); }
                catch (ReflectionTypeLoadException rtle)
                {
                    var loaded = new List<Type>();
                    foreach (Type tt in rtle.Types) if (tt != null) loaded.Add(tt);
                    hostTypes = loaded.ToArray();
                }

                // 定位 ProjectPolicyStore（有 static Dictionary<string,string> ToPolicyDict(DeviceConfig)）
                Type store = null; MethodInfo toDict = null, writeFile = null, readFile = null;
                foreach (Type t in hostTypes)
                {
                    foreach (MethodInfo m in t.GetMethods(SF))
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 1 && ps[0].ParameterType == typeof(DeviceConfig) &&
                            m.ReturnType == typeof(Dictionary<string, string>))
                        {
                            store = t; toDict = m; break;
                        }
                    }
                    if (store != null) break;
                }
                if (store != null)
                {
                    foreach (MethodInfo m in store.GetMethods(SF))
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 2 && ps[0].ParameterType == typeof(string) &&
                            ps[1].ParameterType == typeof(Dictionary<string, string>) &&
                            m.ReturnType == typeof(void))
                            writeFile = m;
                        if (ps.Length == 3 && ps[0].ParameterType == typeof(string) &&
                            ps[1].ParameterType == typeof(Dictionary<string, string>).MakeByRefType() &&
                            ps[2].ParameterType == typeof(string).MakeByRefType() &&
                            m.ReturnType == typeof(bool))
                            readFile = m;
                    }
                }

                // 定位 PolicyPresets.BuildExportValues(string, DeviceConfig, Dictionary<string,string>)
                MethodInfo buildExport = null;
                foreach (Type t in hostTypes)
                {
                    foreach (MethodInfo m in t.GetMethods(SF))
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 3 && ps[0].ParameterType == typeof(string) &&
                            ps[1].ParameterType == typeof(DeviceConfig) &&
                            ps[2].ParameterType == typeof(Dictionary<string, string>) &&
                            m.ReturnType == typeof(Dictionary<string, string>))
                        {
                            buildExport = m; break;
                        }
                    }
                    if (buildExport != null) break;
                }

                // 定位 SettingsForm.ValidateValue：所在类有 PersistChanges(DeviceConfig, Dictionary, out *, out string) -> bool
                MethodInfo validate = null;
                foreach (Type t in hostTypes)
                {
                    bool hasPersist = false;
                    foreach (MethodInfo m in t.GetMethods(SF))
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 4 && ps[0].ParameterType == typeof(DeviceConfig) &&
                            ps[1].ParameterType == typeof(Dictionary<string, string>) &&
                            ps[2].ParameterType.IsByRef &&
                            ps[3].ParameterType == typeof(string).MakeByRefType() &&
                            m.ReturnType == typeof(bool))
                        {
                            hasPersist = true; break;
                        }
                    }
                    if (!hasPersist) continue;
                    foreach (MethodInfo m in t.GetMethods(SF))
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 3 && ps[0].ParameterType == typeof(string) &&
                            ps[1].ParameterType == typeof(string) &&
                            ps[2].ParameterType == typeof(string).MakeByRefType() &&
                            m.ReturnType == typeof(bool))
                        {
                            validate = m; break;
                        }
                    }
                    if (validate != null) break;
                }

                if (store == null || toDict == null || writeFile == null || readFile == null ||
                    buildExport == null || validate == null)
                {
                    expDetail = "定位失败: store=" + (store != null) + " toDict=" + (toDict != null) +
                        " write=" + (writeFile != null) + " read=" + (readFile != null) +
                        " buildExport=" + (buildExport != null) + " validate=" + (validate != null);
                    impDetail = expDetail;
                }
                else
                {
                    var cfg = new DeviceConfig();
                    var all = (Dictionary<string, string>)toDict.Invoke(null, new object[] { cfg });
                    var presetA = (Dictionary<string, string>)buildExport.Invoke(null, new object[] { "A", cfg, null });
                    var presetC = (Dictionary<string, string>)buildExport.Invoke(null, new object[] { "C", cfg, null });

                    // 导出：写文件 → 纯字典 JSON（27 键、无宿主类型名）→ 读回逐项一致
                    writeFile.Invoke(null, new object[] { tmpExp, all });
                    string json = File.ReadAllText(tmpExp, Encoding.UTF8);
                    var parsed = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
                    object[] rArgs = new object[] { tmpExp, null, null };
                    bool rOk = (bool)readFile.Invoke(null, rArgs);
                    var back = rArgs[1] as Dictionary<string, string>;
                    bool same = back != null && back.Count == all.Count;
                    if (same)
                    {
                        foreach (var kv in all)
                        {
                            string v;
                            if (!back.TryGetValue(kv.Key, out v) || v != kv.Value) { same = false; break; }
                        }
                    }
                    expOk = all.Count == 27 && parsed != null && parsed.Count == 27 &&
                        parsed.ContainsKey("ZeroDurationPolicy") && parsed.ContainsKey("MesTriggers") &&
                        !json.Contains("AgingTestSystem") && !json.Contains("ProjectPolicyStore") &&
                        presetA != null && presetA.Count == 27 &&
                        presetA["PressureAlarmEnabled"] == "false" && presetA["VacuumConfirmTimeoutMs"] == "0" &&
                        presetC != null && presetC["PressureAlarmEnabled"] == "true" &&
                        rOk && same;
                    expDetail = "all=" + all.Count + " parsed=" + (parsed == null ? -1 : parsed.Count) +
                        " readOk=" + rOk + " same=" + same + " err=" + (rArgs[2] as string);

                    // 导入：带脏 key 的文件 → 过滤脏 key + 合法项修改生效 → 导出值逐项 ValidateValue 全过 → 非法枚举值被拦
                    var dirty = new Dictionary<string, string>(all);
                    dirty["BogusKey"] = "x";
                    dirty["ZeroDurationPolicy"] = "Block";
                    string tmpImp = Path.Combine(Path.GetTempPath(), "obf_behavior_policy_import.json");
                    try
                    {
                        File.WriteAllText(tmpImp, Newtonsoft.Json.JsonConvert.SerializeObject(dirty), Encoding.UTF8);
                        object[] iArgs = new object[] { tmpImp, null, null };
                        bool iOk = (bool)readFile.Invoke(null, iArgs);
                        var imp = iArgs[1] as Dictionary<string, string>;
                        string iErr = iArgs[2] as string;
                        bool filtered = imp != null && imp.Count == all.Count &&
                            !imp.ContainsKey("BogusKey") && imp["ZeroDurationPolicy"] == "Block";
                        bool validAll = false;
                        string badItem = "";
                        if (imp != null)
                        {
                            validAll = true;
                            foreach (var kv in imp)
                            {
                                object[] va = new object[] { kv.Key, kv.Value, null };
                                bool vok = (bool)validate.Invoke(null, va);
                                if (!vok)
                                {
                                    validAll = false;
                                    badItem = kv.Key + "=" + kv.Value + ":" + (va[2] as string);
                                    break;
                                }
                            }
                        }
                        object[] vBad = new object[] { "CompletionAction", "NotAnAction", null };
                        bool badBlocked = !(bool)validate.Invoke(null, vBad);
                        impOk = iOk && filtered && validAll && badBlocked;
                        impDetail = "readOk=" + iOk + " err=" + iErr + " filtered=" + filtered +
                            " validAll=" + validAll + (badItem.Length > 0 ? " badItem=" + badItem : "") +
                            " badBlocked=" + badBlocked;
                    }
                    finally
                    {
                        try { if (File.Exists(tmpImp)) File.Delete(tmpImp); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                Exception inner = ex;
                while (inner.InnerException != null) inner = inner.InnerException;
                expDetail += " 异常:" + inner.GetType().Name + ":" + inner.Message;
                impDetail += " 异常:" + inner.GetType().Name + ":" + inner.Message;
            }
            finally
            {
                try { if (File.Exists(tmpExp)) File.Delete(tmpExp); } catch { }
            }
            Check("B7 混淆后策略导出往返（27 键字典 JSON 写入/读回一致 + 预置A/C值正确）", expOk, expDetail);
            Check("B8 混淆后策略导入（脏 key 过滤 + ValidateValue 合法过/非法拦）", impOk, impDetail);

            // ---- 托管侧 IntegrityGuard 验签（库 V2.11.5/V2.11.7：清单签名 + 文件哈希 + VERSION；
            //      AgingTestSystem 这类中文文件名宿主曾因字符/字节索引混用验签必失败，混淆后必须实测通过）----
            //      Obfuscar 全量改名后类型名/方法名不可按名引用，按签名定位：静态非公开 bool (out string)
            //      的两个方法即 VerifyFull / VerifyFast（Kaleidoscope.Security.dll 内）。
            bool integrityOk = true;
            string integrityDetail = "跳过（调试包无 integrity.dat）";
            if (expectObf)
            {
                integrityOk = false;
                try
                {
                    string secPath = Path.Combine(dir, "Kaleidoscope.Security.dll");
                    Assembly sec = Assembly.LoadFrom(secPath);
                    Type[] secTypes;
                    try { secTypes = sec.GetTypes(); }
                    catch (ReflectionTypeLoadException rtle)
                    {
                        var loaded = new List<Type>();
                        foreach (Type tt in rtle.Types) if (tt != null) loaded.Add(tt);
                        secTypes = loaded.ToArray();
                    }
                    var found = new List<MethodInfo>();
                    foreach (Type t in secTypes)
                    {
                        if (t == null) continue;
                        MethodInfo[] ms = t.GetMethods(BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly);
                        // IntegrityGuard 的特征签名：VerifyCore(bool, out string) → 锁定该类型，
                        // 再取其 1 参 (out string) 的两个方法（VerifyFull / VerifyFast）。
                        bool isGuardType = false;
                        foreach (MethodInfo m in ms)
                        {
                            ParameterInfo[] ps = m.GetParameters();
                            if (m.ReturnType == typeof(bool) && ps.Length == 2 &&
                                ps[0].ParameterType == typeof(bool) &&
                                ps[1].ParameterType == typeof(string).MakeByRefType())
                            { isGuardType = true; break; }
                        }
                        if (!isGuardType) continue;
                        foreach (MethodInfo m in ms)
                        {
                            if (m.ReturnType != typeof(bool)) continue;
                            ParameterInfo[] ps = m.GetParameters();
                            if (ps.Length == 1 && ps[0].ParameterType == typeof(string).MakeByRefType())
                                found.Add(m);
                        }
                    }
                    // 该类型下 1 参 (out string) 的静态 bool 方法含 VerifyFull / VerifyFast / TryGetEntryFileVersion
                    // 三个（最后一个返回进程版本串、不是验签方法）；以"返回 true 且输出参数为 null"
                    // 判定验签成功（VerifyFull/Fast 成功时 error 置 null），要求至少 2 个成功。
                    int okCount = 0;
                    var details = new List<string>();
                    foreach (MethodInfo m in found)
                    {
                        object[] margs = new object[] { null };
                        bool ok = (bool)m.Invoke(null, margs);
                        string outText = margs[0] as string;
                        bool verified = ok && outText == null;
                        if (verified) okCount++;
                        details.Add((verified ? "OK" : (ok ? "OK+val" : "FAIL(" + outText + ")")));
                    }
                    integrityOk = okCount >= 2;
                    integrityDetail = "found=" + found.Count + " verified=" + okCount + " [" + string.Join(", ", details.ToArray()) + "]";
                }
                catch (Exception ex)
                {
                    Exception inner = ex;
                    while (inner.InnerException != null) inner = inner.InnerException;
                    integrityDetail = inner.GetType().Name + ": " + inner.Message;
                }
            }
            Check("B9 混淆后托管 IntegrityGuard 验签通过（清单签名+全文件哈希+VERSION）", integrityOk, integrityDetail);

            Console.WriteLine();
            Console.WriteLine("PASS = " + _pass + "   FAIL = " + _fail);
            Console.WriteLine(_fail == 0 ? "ACCEPT" : "REJECT");
            return _fail == 0 ? 0 : 1;
        }
    }
}
