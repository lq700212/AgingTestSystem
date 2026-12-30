# LicenseIssuer — 激活码签发工具（厂商内部）

> ⚠ 仅厂商内部使用：**严禁**放进 `release/` 发布包、**严禁**拷到现场/客户机器分发。
> 本目录下的 `LicenseSignKey.dat` 是所有激活码的信任根，丢失 = 以后无法续签（已发出的码仍有效），
> 务必离线多点备份。

## 怎么用

1. **图形界面**（推荐）：双击 `LicenseIssuer.exe`，粘贴主程序激活窗复制的设备码（`AGING-XXXXXXXX-XXXXXXXX-XXXX`），
   选「永久 / 试用天数」，点生成，复制激活码回主程序粘贴激活。
2. **命令行**（需要把输出接到文件/管道时用，WinExe 直接双击不会显示黑窗）：

   ```powershell
   # 签发永久码
   .\LicenseIssuer.exe --issue AGING-XXXXXXXX-XXXXXXXX-XXXX P | Out-String
   # 签发试用码（例：30 天）
   .\LicenseIssuer.exe --issue AGING-XXXXXXXX-XXXXXXXX-XXXX T 30 | Out-String
   .\LicenseIssuer.exe --status | Out-String
   ```

   输出字段：`PRODUCT=` / `FINGERPRINT=` / `CHALLENGE=` / `CODE=`。

## 私钥文件

- `LicenseSignKey.dat` 与 exe 同目录，默认是 **DPAPI(CurrentUser) 保护的 `KXLSK2:` 格式**，只能在本机当前
  Windows 用户下使用（本机为 `Administrator`）。
- 换机器/换用户运行工具时：在本机执行 `LicenseIssuer.exe --export-key key.txt` 导出明文（务必离线保管），
  在目标机执行 `LicenseIssuer.exe --import-key key.txt protect` 导入并保护；导入时已有私钥会拒绝覆盖。
- 该私钥对应 `Kaleidoscope.Security.LicenseCodec.PubKeyB64`（AgingTestSystem 产品 ID `0x4154`、设备码前缀 `AGING`）。
- 本目录的 `LicenseSignKey.dat` 是日常使用的稳定副本（桌面「激活码签发工具」快捷方式即指向本目录 exe）；
  `ThirdParty\kaleidoscope\Tools\LicenseIssuer\bin\{Debug,Release}\LicenseSignKey.dat` 是开发构建用的同源副本。
  所有副本均被 `.gitignore` 忽略，绝不入库；仅在本机当前用户下可用，防丢失请另做离线明文备份。
- **不要点工具里的「生成新密钥对」**：会覆盖现有私钥，导致与主程序内置公钥不匹配、签出的激活码全部验签失败。

## 源码

`ThirdParty\kaleidoscope\Tools\LicenseIssuer`（submodule），改动后重新编译：

```powershell
MSBuild ThirdParty\kaleidoscope\Tools\LicenseIssuer\LicenseIssuer.csproj /p:Configuration=Release
```

再把 `bin\Release\LicenseIssuer.exe` 复制回本目录。
