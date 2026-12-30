# AGENTS.md — AgingTestSystem 项目指南

> 本文件是 AI 助手在操作本项目前的**强制前置阅读**。开工前先读本文件，明确角色、约定与红线。
> 优先级：本文档 > 项目已有代码风格 > 通用最佳实践。

## 项目角色

你是本项目（Windows 窗体 C#/.NET Framework 应用）的**资深维护工程师**，负责按用户需求改代码、修 bug、沉淀约定。改动必须**可编译、可运行、风格统一**，并在关键改动后更新 `CHANGELOG.md`。

## 技术栈

- .NET Framework 4.x WinForms（非 .NET Core/.NET 5+，勿引入其语法/API）
- C#，语言版本取决于编译器（VS2019/2022 默认），以现有代码风格为准
- 关键库：SunnyUI（界面）、NModbus（Modbus 通讯）、Newtonsoft.Json（序列化）、System.Management（WMI/串口识别）
- 构建：`MSBuild.exe AgingTestSystem/AgingTestSystem.csproj`（见下方"构建命令"）
- 仓库：github.com/lq700212/AgingTestSystem，主分支 `main`，提交信息用中文，风格参考 `git log`

## 铁律（违反即返工）

1. **文件编码必须是 UTF-8**（无 BOM 或带 BOM 均可，跟随同目录文件）。
   - **禁止**用 PowerShell `Add-Content` / `Out-File` 默认编码写含中文的文件 —— 会写成 GBK 导致乱码。
   - 写文件用 write 工具；仅追加/改一行用 edit 工具。
   - 新增中文文件后自查：`[IO.File]::ReadAllText(path, UTF8).Contains("预期中文")` 能命中。
2. **不提交运行时数据与机密**：`Users.json`（密码为 PBKDF2 哈希，明文不落盘，见 `PasswordHasher.cs`）、`Recipes.json`、`StationSettings.json` 等程序运行生成的 json 一律 gitignore，绝不入库。
   - **涉密已经进 git 历史时的清洗套路（2.0.8，2026-10-29 实操沉淀）**：①先 `git bundle create <备份> --all` 备份到仓库外（验证通过即删，备份含明文不能留）；②`git rev-list --all -- <路径>` 枚举该路径全部历史 blob（文档图类涉密往往是"每个历史版本一个 blob"，比单提交多得多）；③`git filter-repo --force --blob-callback` 按 git blob sha（`sha1("blob <len>\0"+data)`，先用 HEAD 已知 blob 自算校准公式）精确替换——图片/嵌图 PDF 只能整 blob 替换（`--replace-text` 只管文本）；④改写后 `git reflog expire --expire=now --all` ＋ `git gc --prune=now`，再 `git cat-file --batch-all-objects --batch-check` 全枚举复验"旧明文 sha 一个不存在、目标路径全历史只剩干净 sha"，物理级才算干净；⑤`git push --force` main＋全部 tags；⑥filter-repo 会删除 origin remote（记得 `remote add` 恢复）并重写全部后代 commit hash（事后按旧 hash 追溯会失配，以 CHANGELOG 小节为准）。
3. **改动后必须构建验证**，禁止提交编译不过的代码。
4. **不主动 commit/push**，除非用户明确要求；提交前先 `git status` + `git diff` 确认只包含预期改动。
5. **代码注释精简但把话说全（V1.89 用户原则）**：关键方法/流程/边界条件/配置依赖写清"做什么 + 为什么这么写 + 怎么改"，让小白能看懂学会；**禁止写版本流水账**（`【V1.xx …】`标签、"原来…现在…"、"血泪/实锤"叙事一律不进代码，历史包袱只留 `CHANGELOG.md`）。允许的一句话出处（如"Sunny 标签缺省 AutoSize=false"）保留，杜绝只写变量名的废话注释（如 `i++ // 自增`）。参考 `WorkstationGridView.cs` / `RecipeManagerForm.cs` 头部与关键方法。

## 代码约定

- 类、方法、属性用 PascalCase；私有字段 `_camelCase`；接口前缀 `I`；常量全大写或 PascalCase 跟随现有风格。
- 界面/控件命名：`btn`/`txt`/`nud`/`cmb`/`grid`/`pnl` 等匈牙利前缀（跟随 Designer 风格）。
- 枚举与配置值的存储约定（**改动串口/配置相关必须先读此处**）：
  - `StopBits` 存字符串 `1` / `15`（=1.5）/ `2`；校验位 `Parity` 存标准枚举名 `None`/`Odd`/`Even`/`Mark`/`Space`。读写两端大小写兼容（ModbusRtu 用 `Enum.TryParse(…, true)`，ScannerService 用 `ToLowerInvariant()` 匹配）。
  - 备用通道号只认 `0x00`~`0x0F`（单个寄存器 16 个 bit；V1.62 血泪：文档曾写 0x1F，0x10+ 在执行侧静默失效）。解析层直接拒绝 0x10+ 并进 error；编辑弹窗微调框最大值同步 0x0F；执行侧 `MapOutputChannel` 对非法目标保持原通道（绝不写坏掩码）。
  - **送风机温湿度定点比例是协议事实，但比例随控制器型号走、且温度湿度各是一份（2.0.1 血泪，改前先读）**：
    实际值 = 寄存器原始值 × 该斜率（等价"原始值 ÷ 除数"）。**温度与湿度各存各的斜率**：
    `DeviceConfig.FanTempScale`（覆盖 0x0002 当前温度 + 0x0004 温度设定值）与
    `DeviceConfig.FanHumidityScale`（覆盖 0x0003 当前湿度 + 0x0005 湿度设定值）。
    **为什么必须拆两份**：厂商手册里温湿度的小数位**本来就可能不同**（常见 温度×0.01、湿度×0.1），
    共用一份必然有一路错（且没法单独修）。这是"四路同格式共用一个除数"这个假设的第二次翻车。
    档位：斜率 0.1（屏显 22.2°C ↔ 寄存器 222）/ 0.01（22.20 ↔ 2220）/ 0.001 / 0.0001 / 1（整数）。
    历史真相（git 实证）：÷100 是从现场实测通过的通讯 Demo 一比一移植来的（`0470264` Demo → `4462422` 主项目接入，
    七个版本换算一行未改），**不是某次改坏**；错的是"写死一个比例就够所有屏"与"温湿度共用一份"这两个假设。
    **两种口径分工（别搞两套算法）**：配置与界面存**斜率**（0.1/0.01/…，与厂商手册"×0.01"一致，客户看得懂、手改不易错）；
    内部换算走**整数除数**（`raw ÷ divisor`，与旧实现逐位一致，不会因 0.1 这种二进制不精确小数引入显示误差）；
    两者换算只在 `DeviceConfig.ScaleToDivisor` / `FormatFanScale` 一处发生。
    缺省 `DefaultFanScale=0.1`（= 除数 10，**保持现网行为不变**）；脏值（0/负数/非档位/超范围/非数字）由
    `DeviceConfig.ParseFanScale` → `NormalizeFanScale` 一律回缺省，档位合法性唯一出口是
    `DeviceConfig.IsValidFanScale`（设置表校验/启动归一/校准结果三处共用，禁止各写一份）。
    解析层 `ParseFanRegisters(values, tempDivisor, humidityDivisor)` 再兜一道（防手改 App.config 让温度变无穷大/反号）。
    **改前先拿屏显值对一遍寄存器**（屏显 22.2 → 寄存器 222 ⇒ 斜率 0.1）；改完必须让现场拿主界面与控制屏对一眼，
    错一位就是 10 倍/100 倍的差。
    **"读出除数"这条路走不通**（客户协议手册第 6 章整张表没有"当前小数位/除数"字段，小数位是仪表侧参数），
    2.0.1 起另开**客户自助校准**通道：拿**控制屏上的真值**当参照 —— 程序按
    `新除数 = 当前除数 × (上位机当前读数 ÷ 屏显真值)` 反推（`Services/FanCalibration.cs` 纯函数，
    只接受 10 的整数次幂，留 5% 容差吸收两边读数时刻不同造成的温差；抄错屏显宁可报失败也不给错除数）。
    **校准也一次只校一项**（`FanCalibrationTarget` 温度/湿度分项，映射 `GetScaleKey/GetDisplayName/GetUnit/GetScale/GetReading` 唯一出口）。
    **未连接不开窗**：没有"上位机当前读数"这个参照物，校准无从谈起 —— 未连接时**只弹一句提示**"送风机未连接，无法校准"，
    **不打开校准窗**（窗内不写"未连接"红字；红字只留给"开窗之后掉线"）。两处入口（主界面长按温度 / 设置表校准湿度）
    统一走 `FanCalibrationForm.TryShow`（判定不许各写一份），在线判定抽成纯函数 `FanCalibration.IsDeviceOnline`
    （回归可直接断言，**不必在用例里弹模态框** —— 弹窗型入口一律只断言"入口方法存在 + 纯函数判定"）。
    入口：温度 → 主界面右栏"监视"分组、**长按"设置温度/当前温度"**（含标题文字共 4 个控件，按住 600ms，字变蓝表示已识别）
    → `Dialogs/FanCalibrationForm`（温度模式，**单行**：输入框左侧是标题、右侧回显"当前"读数；填控制屏真值→点【确定】
    → 落盘热生效 ＋ `DeviceManager.RefreshFanData()` 立即刷新主界面显示）；
    湿度 → **系统设置 → 冷却送风机 → 底部【校准湿度】按钮**（主界面不显示湿度，入口只能放设置表；
    校准完**只定向刷新那一行**显示值，不整体重载表格 —— 重载会把用户改了未保存的其它项冲掉）。
    **长按而非按钮**：右栏只有 290px 宽，放不下独立按钮（用户明确"空间有限"）；温度标签单击本无业务含义，
    把"按住不放"让给校准最省空间。**长按判定必须是纯函数**（`MainForm.IsLongPress`：599ms 不触发/600ms 触发/
    负跨度钳零）＋ `fanLongPressTimer` 放 `components` 容器（随窗体释放）；**绑定集中在 MainForm 构造里，
    Designer 里不挂 MouseDown**（两处都挂会双触发、弹两次模态窗）；**4 个控件都要挂**（两个值 + 两个标题文字）。
    **校准探针用温湿度当前读数、不用斜率寄存器**（`0x0020/0x0021` 虽可读可写，但写它会改设备实际
    升降温速率 —— 那是客户工艺参数，不该被一个标定动作动到）。
    **再有人问"能不能自动获取除数"：读寄存器不行（协议没这字段），只能靠屏显对照反推。**
  - **纯代码 Sunny 窗体（无 Designer）缩放口径：AutoScaleMode=None + ZoomScaleRect，别用 AutoScaleDimensions(6,12)**（2.0.1 血泪，harness 实测）：
    纯代码窗三要素那套（`AutoScaleDimensions(6,12)` + `AutoScaleMode.Font`）是给**宋体 8.25pt** 基准用的；
    窗体字体换成微软雅黑 9F 后基准对不上，实测 `AutoScaleDimensions` 被固化成 **7×17**、
    客户区从 720×470 缩成 **455×425** → 内容全部溢出客户区（控件被裁、字被切）。
    **正解照抄 `UnloadJudgeForm`（本项目预览正常的 canonical）**：`AutoScaleMode = None` + 设 `ZoomScaleRect`
    （Sunny 自己做缩放）+ 绝对定位内容从 y=47 起排（UIForm 自绘标题占 35px，Y<35 会被静默搬到 35 压标题）。
    另注：Sunny `UITextBox` **没有 `ClearButton` 属性**（3.9.8 实测），写了编译不过。
  - **界面改动后必须 harness 真窗量几何，别信 Designer 里写的坐标**（2.0.1 血泪，本项目 4 个真问题全是这么抓到的）：
    ①`UILabel` 设了 `AutoSize=true` 时**实测高度比 Designer 写的 16px 大**（宋体 12F 实测 21px）→
    下一行控件按 Designer 坐标排就会**重叠**；②**AutoSize 标签的宽度随内容变**（"222.00 °C" 实测 88px，
    "---" 才 31px）→ 放在它右侧的控件**必须按最坏情况留位**
    （否则温度显示成三位小数时会把旁边的控件盖住）；③绝对定位控件的坐标是相对**客户区**，
    组框 `Padding(0,32,0,0)` 的 32px 只是给标题让位，不影响子控件坐标；④同一个 y 上的两个控件会**互相盖住**
    （关闭按钮放结果标签同一行 → 按钮被盖看不见）；⑤标签宽度给不够会**自动换行**（"写入模式"被拆成两行）。
    量法：`Controls` 遍历打印 `Bounds`，两两 `IntersectsWith` 查重叠，再比 `Right/Bottom` 与 `ClientSize` 查溢出；
    标签宽高用 `PreferredSize`（AutoSize 下才是真值）或 `TextRenderer.MeasureText` 量。
  - **可视化端口映射三层分工（V1.81）**：`IoRemapValidator`（新建拦截唯一口：源唯一/目标独占/自环/越界 + 唯一序列化口 `Serialize`，与 `ParseAll` 互逆）+ `IoRemapCatalog`（点位池唯一口：源=全部输出/目标=预留或全空闲，点位来自 `IoMapBuilder` 不手写）+ `IoRemapGraphControl`/`IoRemapVisualForm`（只管画与选，不管落盘；实时/草稿两种提交由调用方定）。新增映射入口（右键/表格/连线）只调这三层，不各写一份规则；目标独占只拦新建，老配置多源同目标照常加载执行。
  - **自绘画布三不（V1.81.2~3 血泪）**：①不用 `DoubleBuffered`（逼全部 `TextRenderer` 走离屏慢路径，每处 2.2ms，见上性能红线）——直画屏幕 DC + 禁默认擦除 + 按裁剪自填底；②`TextRenderer` 下不挂任何变换矩阵（V1.51 栽过 Scale，位移也不赌），滚动偏移手工加到矩形上；③徽标/标题/截断全放布局态预计算，`Paint` 里不量字不扫表不拼串。滚动过的无缓冲画布 `PrintWindow` 会丢 GDI 文字（框在字无），视觉证据走置顶真屏截图。
  - **连线裁剪按包围盒判交（V1.81.4 血泪）**：贝塞尔中段穿屏、两端屏外的长线，"两端点判交"会整条裁掉，滚屏后新露出的条带只有白底没有线（平时有线、一滚就断）；改控制点包围盒判交（曲线必在盒内，无漏网），箭头仍只在目标可见时画；细连线开抗锯齿（文字/边框不动）。**通用铁律（下次一步到位）**：裁剪判交的对象是图元的实际覆盖范围，不是定义点——以后画布加任何新图元（线/区/徽标），布局时就把它的包围盒/可见性规则一起定掉；修裁剪类 bug 必须配"两端出屏+中段穿屏"场景用例，并对旧条件做反向验证（精准 FAIL 才算找到病，38号坑）。
  - **自适应画布改 Size 必须锁死滚动范围（V1.88.15 血泪）**：内容 `Size` 跳变后
  指望布局引擎重算 `DisplayRectangle`/滚动 `Maximum` 会卡在旧值（拖 Splitter 改宽后
  纵向滑块卡 80% 拉不到底，2 秒不收敛是稳定脏态不是时序慢，harness 五轮实锤）。
  三不许：①不许在 `Resize` 里指望同步布局必跑（正撞上布局挂起、被静默忽略，
  手动调一次立刻全好就是证据）；②不许在 `Layout` 事件里压 `HorizontalScroll.Visible`
  （布局引擎在事件之后还会覆盖，注定失败）；③不许只改 `Size` 不管滚动位置
  （旧值超新范围即卡死）。正确三件套（只动自家容器）：设完 `Size` 同步设
  `AutoScrollMinSize=Size`（值语义驱动范围，不赌子控件布局时序）＋按旧滚动比例恢复位置并钳制＋
  `BeginInvoke` 在布局彻底完成后跑校正（再 `PerformLayout`＋压横向条＋钳位置，
  释放检查防重建串扰）。验证走 harness"滚到底→加宽→减窄→再到底"
 （到底值==理论最大＋横向条无＋2 秒稳定；回归无句柄跑不了 AutoScroll，不进回归，harness 即证据）。
   - **72 站自适应只剩双向铺满一屏（V1.88.24 删回单路；V1.88.22 双模式已删）**：
  `ComputeFitZoom` 是唯一自适应纯函数（`zoomX=可用宽/内容宽、zoomY=可用高/内容高` 独立，
  画布精确等于显示区、无滚动条；面板允许宽扁拉伸，字取窄边不变形）。
  绘制/命中按 `ScaledX`/`ScaledY` 分流（禁单 `Scaled(int)`，宽扁拉伸下点选必错位，
  编译器会把漏改的 int 调用全揪出来）；字体取窄边、下限 4pt（V1.88.21：1280×1024小屏跟随缩小不挤叠，见 WorkstationGridView.MinFontSize）、
  正文一律加粗（V1.88.25：4~5pt 常规体发虚，加粗 A/B 黑像素 +34% 才落改）；
  显示区再小也照算（`MinZoom` 钳制与滚动条兜底同步删除，72 站永远一屏）。
  外层容器 `AutoScroll=false`（V1.88.15 的 MinSize/比例恢复/BeginInvoke 校正三件套已作废，
  `UpdateCanvasSize` 只设 `Size`；以后谁再加滚动条，先读 V1.88.24 删除清单再动手）。
  面板尺寸是缩放比的杠杆：值框/按钮能省则省（148→130、60×50→50×42；V1.90 再压 170→128：
  标题并入第一行＋状态块 20→18＋值框 18→16＋按钮 42→36＋正文 9→10pt，纵向缩放 0.526→0.703；
  V1.91 标签列 56→65 装四字长标签、值列右移 65→74、按钮 50→46 保"设置"完整显示；
  V1.92 下电左缘对齐值框列（双端锚定宽 49）、选中框 16→14、时间值单独 9pt（72 框最紧，"00:00:00" 10pt 会截断），
   省出的每像素都换成字号；V1.95 反向加高 128→140（行内太挤：上链间隙各 +2、交接缝 3→9，
   zoomY 0.75→0.69 仍高于 zoomX，字号不动、状态栏不动——纵向余量探针说了算，不是感觉）；
   V1.96 目检五处微调（设置按钮 46→42＋字 12→11pt 留 5px 缝、时间字 9→9.5pt 框 72→74、
   上电/真空块 18→20、配方框 16→18，面板 140→144，zoomY 微降字号不动）；
  值框能缩则缩（SN 序列号最长保持最宽一档，压力/配方/时间串短，
  缩了给标签列让位）；SN 之外的长文本一律走省略号，不撑布局。
  选中框边长取缩放后较小边（恒正方形，`GetSelectBoxRect`/`GetSelectBoxLocalRect` 绘制命中同源）。
  显示区最小保护两处：`MainForm.ClampRightPanelWidthForWorkstation` 保 Panel1≥640
  （右侧 600 在小屏上压回来）＋`SplitterDistance` try/catch。
  工位面板布局是纯代码缺省（V1.91 起删掉 `PanelLayout.json` 文件自定义：项目未上线，
  改布局直接改 `PanelLayoutConfig` 缺省值重编译，不留"文件覆盖代码"的第二套口径；
  也不写任何迁移分支，改干净）。
  主页布局同样纯代码固定（V1.92 起删掉 `HomeLayout.json`＋可视化编辑器＋ about 菜单入口＋设置表行：
  顶栏/状态栏 30 常量、分栏按窗口比例、分隔条 `IsSplitterFixed` 锁死不可拖）。
  - **自绘命中按内容 bounds 判交，禁止"整除即命中"（V1.88.15 血泪）**：行列整除会把面板
  之间的缝隙算进上一格，点缝隙误翻选上一个面板（触摸屏 fat-finger 更易中招）。
  `TryHitPanel` 类命中函数返回前必须验 local 落在内容矩形内，缝隙一律不命中（悬停同步消失）；
  回归锁"行/列缝不命中＋底边内仍命中"。**通用铁律**：凡整除分格的命中，先问"缝隙归谁"。
  - **Dock 布局 Fill 必须最后布局（V1.82 血泪）**：WinForms 按 z 序从后往前布局 Dock，
  后面的先占边（Top/Bottom），`Fill` 必须在 z 序最前、最后布局，吃剩余区；
  `Controls.Add` 插到最前（新加的最靠前），所以正常顺序 Add 下来 Fill 天然最后。
  禁在分开建面板的方法里各调一次 `BringToFront`——后建的面板会把 Fill 挤到后面
  先布局，Fill 一把梭占满整个客户区，边栏只是浮盖在上面：滚到两端内容滑进面板
  底下，首尾永远看不全（连线页实锤：画布 685 高、本该 405）。
  往 Dock 窗加面板：边栏正常 Add，完了统一把 Fill `BringToFront()` 一次并写清注释。
  - **列表画布缩放平移抄 `IoRemapGraphControl`（V1.82）**：缩放并进布局基准
  （s = DPI × zoom，行列/命中全是 s 的函数，不碰变换矩阵）+ 字体按 zoom 重建
  （FlowCanvas 口径，下限 6pt）+ 宿主窗 `IMessageFilter` 预过滤滚轮
  （`OnShown` 注册/`OnFormClosed` 摘除，悬停即缩）；中键拖动走 `AutoScroll`，
  双击复位自己按 `DoubleClickTime/DoubleClickSize` 在 `MouseDown` 里判定
  （Panel 双击风格对中键不可靠）；`AutoScrollMinSize` 给完整虚宽（给"超出量"横向出不来）。
  - 界面可显示中文/友好文案，但**存到 App.config 的值必须经过归一化映射**（见 `SettingsForm.NormalizeParity` / `NormalizeStopBits`），禁止把非规范字符写进配置。
  - **弹窗/表单文案要"言简意赅"（用户原则，V2.0.1 用户点名"页面干净整洁、提示不要写一堆字"）**：
    ①提示只留**一行短句**（≤16 字，说清"填哪个数/点哪个键"），不写两段式说明；
    ②结果区**平时整行留白**，出错才出红/绿字（别预留 60px 空标签常驻）；
    ③错误文案压到一句话（"送风机未连接，无法校准"而不是"送风机未连接，读不到当前值，无法校准。\r\n请先确认通讯正常。"）；
    ④层次靠**字号/字重**分（次要说明用次要色 80,80,80，焦点数值用 14pt 加粗深蓝 30,80,160），不靠堆文字；
    ⑤**卡片类容器内的标签必须 `BackColor=Transparent`**（深色模式下会浮出一块块方形底）。
    回归锁"提示≤16 字且无换行""结果行高≤30""卡片内控件不溢出/不重叠""窗体控件不重叠"（`FanCalibrationForm` 是样板）。
- 配置项编辑控件统一在 `SettingsForm.CreateValueCell` 按 key 分发（布尔/串口/波特率/数据位/停止位/校验位/数字/文本）。数字+语义开关二合一的配置（如真空超时 0=关闭）走可手输下拉（关闭选项存 0＋常用档位＋自定义，显示值恒以数字开头），不走数字微调框；范围由 `ValidateValue` 独立分支锁（含 0、拦负数），手改文件绕过的脏值由启动加载钳制。新增串口类配置项时，**气压表与扫码枪两套 key（如 `PortName`+`ScannerPort`）都要覆盖**，共用同一套映射逻辑。
- **新增 App.config 配置项五处同步（V1.66 血泪）**：`DeviceConfig` 属性 + `App.config` key（含中文注释）+
  `MainForm` 读取 + `SettingsForm`（`_boolKeys` **和** `ValidateValue` 布尔分支 **两个名单都要进** +
  `_descriptions` + `_categories`）。`ValidateValue` 的布尔分支是硬编码 switch，
  只进 `_boolKeys` 会导致"YES 也能过"——回归里"布尔键一致"锁（逐项 true/false 过、YES 不过）
  就是防这个的，改完看它变绿才算完。
- **勾选联动（2026-12 客户需求，"勾选工位自动开真空+电源"）**：网格勾选/取消勾选 → 主窗体转
  `DeviceManager.ApplySelectionPower` 写 IO（勾选=开真空+上电；取消=关真空+下电）。
  - **网格抛事件而不是主窗体轮询**：勾选有三条交互路径（点选中框/点面板空白/点行全选按钮），
    网格是唯一知道"哪几台状态变了"的地方，主窗体去猜必然漏（行全选一次变 8 台）。
  - **判定必须走纯函数** `AgingSequencer.ResolveSelectionPowerAction(selected, alreadyPoweredOn, enabled)`
    （回归直接断言），**"已在老化计时中的台不动作"**是硬安全边界：取消勾选若照常断电 =
    把正在烧的屏中途断电（事故而非"取消勾选"）。
  - **输出点编号只在 DeviceManager 拼**（真空阀=TotalInputs+台号，载台电=TotalInputs+TotalBarometers+台号），
    主窗体不许自己拼点号（拼错就是往别的台下发指令）。
  - **"已上电"标记 `_prePoweredStates` 必须在 7 个清理点同步清零**（启动消费/停止/复位/急停/完成/报警/重建数组），
    少清一处就留下"幽灵标记" → 下次启动把这台当成已通电（跳过早该有的延时等待）。
  - **已通电的台点【启动运行】＝直接起算烧屏倒计时**（2.1.2 修订）：客户那句
    "电源关闭后重新开启，并开始烧屏倒计时"要的是"**软件有明确的计时起点**"，
    **不是**要物理断电再上电（真断电只会让工件闪一下、计数器跳变）。
    所以：真空阀保持开、电保持通电、计时起点＝点开始那一刻；未勾选的台照旧等真空+延时再上电。
    曾经按字面实现过"先断电→等间隔→重新上电"，连同自造的"重上电间隔"配置项已在 2.1.2 连根删除
    （别再加回来，也别再加类似的中间步骤配置项）。
  - **勾选联动要能整体关掉**（`SelectAutoVacuumPower`，跟机器 App.config 缺省 true＝按客户要求预置）：
    它会真的给载台带电，属会动硬件的行为，不同产线习惯不同，勾选只当批量选择用的现场要能关。
  - **"不动作"必须有现场反馈，否则客户当成 bug 报回来**（2026-12 教训）：
    联动不生效有三类原因，必须分开报、分开画、分开说文案：
    ① 在测台被保护性跳过（琥珀描边）② 联动开关被关（琥珀描边＋提示指向设置）
    ③ 输出下发失败（**红**描边＋提示指向耦合器）。跳过的台号要在提示里点名。
  - **提示必须给"接下来怎么办"，不能只说"未生效"**：在测台取消勾选时，
    文案要直接写"停止请点【停止运行】"，否则操作员只会反复点同一个按钮（越点越以为坏了）。
  - **提示不弹模态框**：勾选是高频动作，弹框挡住整屏工位区；用"面板描边＋状态栏一句话"，
    状态栏提示标签插在 `statusStripMain` 最前（宽度不够时靠右的先被裁，提示要优先可见），
    6 秒自动清除（Timer 挂 components，Tick 入口自查关窗竞态）。
  - **【例外】取消勾选且里面有正在烧屏的台 → 必须弹窗让操作员自己选**
    （客户 2026-12 明确要求，取代"静默回滚"方案）：
    【跳过烧屏台】保持原样（继续烧屏、保持勾选、不断电）／
    【全部断电关气】停烧屏并关气断电（本次不判完成，事件记中止）。
    **默认焦点必须落在"跳过"上，关窗＝跳过**——系统 MessageBox 的"是/否"分不清后果、
    默认按钮还落在危险侧（顺手回车就停掉正在烧的屏），所以自建
    `Dialogs/SelectionCancelConflictForm`（纯代码窗，照抄 `FanCalibrationForm` 缩放口径：
    `AutoScaleMode=None`＋`ZoomScaleRect`，内容从 y=47 起排）。
    弹窗只在这一处用（真正需要人决策的地方），其余"不动作"一律走描边＋状态栏。
  - **"直接断电关气"必须连老化状态机一起停**：只写 IO 会留下软硬分叉
    （软件还认为在烧屏、到时还会判完成，硬件却已断电）；
    走 `DeviceManager.StopTesting`（先写 IO、成功才清状态机）。
    执行入口 `DeviceManager.ApplySelectionCancel(deviceIds, choice)` 逐台回报
    （已停止/保持原样/断电失败/其余台已断电）。
  - **跳过与失败都要回滚勾选**：跳过的台保持"仍勾选"（既让操作员看得出这台没被取消，
    也保住【停止运行】作用于选中台这条停止路径）；断电失败同样回滚
    （台仍在测，勾选若留在取消态，既没停掉、也不在选中集里，流程直接断掉）。
    回滚走 `WorkstationGridView.SetSelected`（该方法不抛事件，不会回环）。
- **【2.1.1 新增】分组批量设时长（客户"不要全部一起关"）**：
  客户 Excel 口径"1-10 工位 4H、11-20 工位 8H，4H 后只关 1-10"——程序侧"到时只关对应工位"
  本来就是逐台判定的（逐台定格 `_sessionDurationSecs[idx]` → 逐台写输出 → 无全局 StopAll），
  缺的是"一次把不同工位组设成不同烧屏时长"的入口：
  新窗 `Dialogs/GroupBatchRecipeForm`（入口在【批量设置配方】窗内的【分组设置…】按钮，
  **纯代码创建、存字段**，不碰 Designer 文件）。
  - **范围解析与计划校验必须是纯函数**（`StationRangeParser.TryParse` / `GroupRecipePlanner.TryBuild`），
    界面只负责收集行与执行下发；写在界面里就没法进回归（弹窗型逻辑只能靠人点）。
  - **先全校验再下发**：三层校验（范围格式与越界 / 配方是否在库里 / 跨组台号是否重复），
    要么给一份完整计划要么一条都不下发——半截下发留下"一半改了、一半没改"的现场配置，比不生效更难查。
  - **配方名一律走下拉**，禁手输（手输错名静默回退全局配置＝串配方，V1.88.13 血泪）。
  - 下发口径必须与【批量设置配方】窗同源（`DeviceManager.ApplyStationRecipes`），禁两处各写一套。
  - 纯代码窗缩放口径照抄 `SelectionCancelConflictForm`：`AutoScaleMode=None`＋`ZoomScaleRect`，
    内容从 y=47 起排；动态创建的控件**必须是字段**（局部变量反射探针够不着，回归没法断言）。
- **【2.1.1 新增】耦合器 DO 写必须按寄存器分组批量下发**：
  `WriteOutput` 是"读一次寄存器→改 1 bit→写一次"＝2 个 Modbus 往返；
  72 台同时到时逐台写＝**288 个串行请求**，而采集周期只有 1 秒 → 那轮采集被拖长、界面刷新滞后。
  `IIoController.WriteOutputsGrouped`（按物理寄存器分组：同寄存器只读一次 → 改完所有目标 bit → 写一次）
  把 72 台同时到点降到 10 个寄存器＝**20 个请求**。
  - **仍然是读-改-写**（不误伤同寄存器的其它通道），整个读-改-写在**同一把 `_syncRoot` 锁内**完成
    （与并发写如停止/急停/报警不会互相丢位）；备用通道映射必须**在分组之前**跟随
    （映射后落到同一寄存器的点才会被合并；映射后才分组会把同一物理寄存器拆成两组、读两次写两次）。
  - **失败粒度**：批量写内部按寄存器返回结果，但**最终判定必须是逐台**——批量失败的点要走单点重试（见下方 2.1.2 规则）。
    "先写后清"口径不变：写成功才清状态机、才记完成事件；写失败台仍在测、面板照旧显示测试中。
  - **禁把完成路径改回逐台写**（回归有"完成走的是批量写口"断言防回退）。
  - **【2.1.2】性能优化不得放宽失败语义**：批量写只是**快路径**，
    失败点必须**单点重试一次**，最终判定粒度还原成"一台失败不连累别人"。
    批量把粒度放宽成"按寄存器"（同寄存器一台失败连累一组）＝偷偷放宽语义，
    现场出现过个别设备掉线，这种连累不可接受；代价只在异常路径（正常路径 0 额外请求）。
- **【2.1.3】凡是"软件退出后硬件仍带电"的台，都要有恢复/放弃出口**：
  只把"在测老化任务"写进快照 → 勾选联动通着电的台重启后没人管
  （真空还吸着、电还通着，而界面显示"空闲"，软硬分叉）。
  口径：`TestSession.PrePowered` 记台号（只记台号：联动台没进老化流程，没有定格参数）；
  恢复＝重新开真空+上电 ＋ 恢复"已上电"标记（**不进老化计时**——它本来就没开始烧屏；
  标记恢复后点【开始运行】仍是"直接起算烧屏倒计时"，语义与中断前一致）；
  放弃＝关阀断电 ＋ 清标记（不能留着带电）。
  **推论**：新增任何"软件侧记住、硬件侧保持"的状态时，先问一句"重启后谁来收拾"。
- **【2.1.3】IO 写失败判定必须是"看得见"的（血泪：安全级假完成）**：
  `IIoController.WriteOutput/WriteOutputs` 由 `void` 改为返回 `bool`：
  生产实现（`ModbusTcpIoController`）在未连接/读写异常时**吞掉异常**
  （只"标记断开 + OnError 事件"，不 rethrow），
  所以上层 `try { WriteOutput } catch { 回滚/记失败 }` 的写法**永远进不了 catch**，
  写失败一律被当成写成功 → 耦合器掉线时到期工位记 PASS 完成、清状态机、上报 MES，
  而硬件还带电、阀还开着，且"完成下发失败"一条日志都不会落盘。
  改法：接口返回成功标志（旧调用点忽略返回值即可编译，零改动）；
  实现如实返回；上层按返回值判定。
  **"先写后清"的判定收敛到唯一出口** `DeviceManager.WriteOffValveAndPower`
  （分组批量写 → 失败点单点重试一次 → 逐台成功标志），完成路径与停止路径共用，
  不许两处各写一套。
  **回归替身必须与生产语义一致**：Fake 以前"写失败就抛异常"，
  而生产从不抛 → "写失败不假完成"那条断言只在测试里成立（假绿）。
  现在 Fake 用 `SetFailOnWrite`（返回 false）/ `SetFailOnWriteFor(点号)` 注入。
- **【2.1.3】"客户配置"（工位设置/分组批量设置）必须落盘 + 回灌**：
  只改内存的工位配置，重启或切项目后静默失效（面板回全局默认、无任何报错），
  客户要的"1-10 工位 4H、11-20 工位 8H"当场就不成立。
  口径：① 下发即落盘（项目目录 `StationSettings.json`，批量写一次落盘）；
  ② 启动与切项目时 `DeviceManager.LoadStationSettingsFromCache()` 回灌内存；
  ③ 工位设置窗回填**内存优先、缓存兜底**（消除两份事实源：
  否则磁盘旧值会盖住内存里刚绑定/刚下发的值，操作员一点【保存】就把新值改回旧值）。
- **【2.1.2】客户说的"动作"要先分清是"需求"还是"实现细节"**：
  本轮血泪——客户说"点开始时电源关闭后重新开启，并开始烧屏倒计时"，
  我把它当成了物理动作去实现（真断电、等 1 秒、重新上电），
  还凭空派生出一个"重上电间隔"配置项和一套预备态机制，
  并让机器配置压过了工艺值（实际延时=max(配方延时, 间隔)）。
  客户真正要的是"**软件有一个明确的计时起点**"——点开始直接计时就够了。
  - **铁律**：客户描述里出现具体动作时，先问一句"这个动作是为了什么"——
    如果目的是达成某个**可观测结果**（明确的计时起点、不中断某台、只关对应工位），
    就直接实现那个结果，别照着字面去折腾硬件。
  - **自造配置项的信号**：某个配置项如果只服务于"我为了实现这句话而加的中间步骤"，
    它就是伪需求参数，别放进系统设置（客户嫌配置项多，且它会变成"机器值压工艺值"的入口）。
  - 改完记得**连根清干净**（配置项/设备属性/App.config/设置表说明+数值项+校验分支+分类），
    并留一条反向锁（"该配置项已删除"）防以后又被顺手加回来。
  - **高亮描边画面板内沿 1px 处、不画外沿**：面板间隙只有 2px，画外沿会与邻格描边连成一片。
    宽度用固定 3 物理像素不随缩放变小（一屏 72 格，按比例缩到 1px 就看不见了）。
    到期靠采集刷新（1Hz）重绘时擦除，**不额外挂定时器**（少一处关窗竞态）。
  - **执行侧必须逐台回报结果**（`DeviceManager.SelectionPowerResult`：已应用/在测跳过/
    开关关闭/下发失败），界面才能分别高亮与提示；纯函数 `AgingSequencer.ResolveSelectionPowerAction`
    返回**枚举**（`SelectionPowerDecision`）而不是 bool——bool 表达不了"为什么没做"。
- **面板倒计时显示（2026-12 客户需求）**：延时时间框与烧屏时间框由设定值改**剩余时间倒计时**
  （04:00:00 → 03:49:22 逐秒递减），不在计时中回退显示设定值。
  - **倒计时必须在 DeviceManager 侧算好下发**（`BarometerData.BurnInRemainingSeconds` /
    `DelayRemainingSeconds`，-1=无倒计时），**面板不许自己算**：面板拿不到老化状态机的定格参数
    （起点时刻/总时长），自己算必然与"到时自动完成"分叉。计算口径收在纯函数
    `AgingSequencer.ComputeRemainingBurnInSeconds` / `ComputeRemainingDelaySeconds`。
  - **倒计时与"到时自动完成"必须用同一份定格参数**（`_testStartTimes` + `_sessionDurationSecs`），
    否则面板显示 03:49:22 而软件按另一套判完成。
  - **格式化用总小时不取模 24**（`FormatCountdown`）：客户烧屏多在 4~8 小时，但硬截断会把
    100 小时显示成 04:00:00（看着像"已到时"）。
- **新增工艺策略 key 六处同步（V1.67，枚举型配置走另一套）**：`PolicyEnums` 枚举（0 值=现状行为，
  只能追加禁改序）+ `DeviceConfig` 属性（缺省=现状）+ `ProjectPolicyStore.PolicyKeys`
  （**唯一名单**，分流/校验/叠加全认它）+ `EnumOptions` 下拉选项（中文显示/英文存储，
  显示改文案不影响已存）+ `App.config` key（机器缺省）+ `MainForm` 读取
  （`ParsePolicyEnum` 非法兜底现状）+ `SettingsForm`（`_descriptions` + `_categories`
  + `ValidateValue` 名单分支 + `CreateValueCell` 下拉分支——枚举不进 `_boolKeys`，
  不归一化就"脏值也能存"）。回归里"三处同步锁"（PolicyKeys↔属性↔选项可解析）看绿才算完。
  预置数值扩展（V1.105 建，V1.106 收紧，2.0.1 再改探测口径）：跟项目走的策略数值（如真空超时）可进 `PolicyPresets` 的
  `NumericValues`（套用时与 14 开关同一条保存路进 Policy.json）；探测口径：
  **身份判定只认 14 个行为开关，数值项【不参与身份】**（数值是各项目的微调，参与身份等于
  "改一个数就换了一整套工艺"——现场实锤：套了 A 又调真空超时，策略窗下拉永远显示【自定义】；
  A 与 C 已靠 `PressureAlarmEnabled` 报警开关区分得开，数值不必再当身份）；数值只参与"套用"
  （套 A 时照样写 0）。改这条必同步 `DetectPreset` 注释＋回归"数值不算身份"三条断言。
  布尔型策略开关（如压力报警总开关/报警全关，默认 true/false=现状）不走 `EnumOptions`
  （只进 `_boolKeys`＋`ValidateValue` 布尔分支＋`PolicyKeys`＋预置 `GovernedKeys`/`Values`/`KeyLabels`），
  工艺策略窗布尔下拉显示关闭/开启、存 false/true（显示存储分离）；
  报警全关 `MuteAllAlarms`（2.0.0，最高级静默：压住 L1＋DI/失联/规则/超温联停，
  判定收 `AgingSequencer.ShouldSuppressAlarm` 纯函数、四处同调；四预置默认全关只走手动/自定义，
  风机断连与完成表达式不受影响）；
  A 与 C 除报警开关外全同（A 关/C 开）——A 以 C 为基准，数值（超时 0）只影响套用不影响身份；
  配方项（延时/时长）任何预置都不写（无配方默认 0，有配方按配方来）。
  - **策略 key 归属迁移套路（2.0.4 蜂鸣器点位先例）**：挪 key 前先分清"工艺参数跟项目 Policy.json /
    本机接线跟机器 exe.config"。挪动一触及六处：①`PolicyKeys` 出/入名单（出了老 Policy.json 残值
    经名单过滤自动失效，项目未上线不写迁移）；②策略图该节点 `NodeKey` 删（PolicyNodeComboTests
    期望数动态自算，不用改）；③设置表 `_descriptions` 文案 + `CreateValueCell` 新分支 + `_numericKeys`
    退出（点级下拉"选一个空余点"必须按 config 现算，改 `CreateValueCell` 签名加 config——
    回归里既有 2 参反射调用会 TargetParameterCountException 报模块级异常，同步 3 参）；
    ④"空余点池"唯一口 = `IoRemapCatalog.BuildSpareDoTargets`（预留输出、剔除已占用点、
    显示"Y地址 预留输出-N"、null 配置空表不抛），调用方禁各写一份；⑤下拉"当前值不在空余池"
    补兜底项回显（现状摆出来引导换走，别静默洗掉）；⑥TestRunner 名单锁（"含X"改"只含Y"）
    + `_numericKeys` 退出锁 + 豁免清单注释同步。改动后跑全量回归看 2443+ 全绿。
  预置顺序即试用顺序（V1.106 起 A=常用/B=标准/C=宽松/D=严格，常用首位；项目未上线，
  改名换序直改，不写迁移分支）。
  自定义槽与导入导出（2.0.0）：下拉里"自定义"只叫"自定义"（`PolicyPresets.CustomTitle` 单源，
  说明/悬停同源无括号）；自定义槽跟项目走（`Projects/<项目>/CustomPolicy.json`，
  `ProjectScopedFiles` 成员，新建项目自动拷），初始内容=A 快照（开关＋数值照抄 A，
  自由文本取种子现状）＋旧槽缺 key 按 A 回填（2.0.0：`EnsureCustomInitialized` 只补缺的
  A 管辖项、已有的不动，缺省真正等于 A；项目未上线，不兼容缺 key 旧槽——旧槽缺新开关
  套用后生效值回机器缺省，"看着和A一样实际报警开"就是这么来的），
  **自定义槽＝当前生效策略的全量快照，同步收进统一保存入口 `SettingsForm.PersistChanges`**
  （2.4.1 修订：策略键有变更时写 `Policy.json` 后随即全量写槽＝`ToPolicyDict(config)`＋本次变更；
  只改机器键不动槽。旧独立方法 `ProcessPolicyForm.SaveCurrentConfigToCustomSlot` 已删——
  它只被策略窗调用，系统设置改策略走 `PersistChanges` 不写槽，导出【自定义】拿到旧值）。
  系统设置/策略窗保存节点/套用预置/导入共用这一条路，槽永远等于生效配置，不许再另开写槽口；
  **在预置视图下【保存节点】只暂存**（`_presetTempEdits` 内存），**不落盘、不动生效配置**；
  落盘只发生在"套用到自定义"或关窗确认同步时（那时走 `PersistChanges` 一并全量同步槽）。
   **【方案区模型（2.0.1 改了两轮，动手前先读这段）】**
   一句话：**下拉＝"我现在看的是哪套"，预置＝"可临时改的模板"，套用＝"复制到自定义"**。
   - 下拉**顺序：自定义第一**（唯一生效的那套，默认选中），后面 A/B/C/D。
     开窗/保存/套用/导入后统一回显"自定义"；**用户自己切下拉时不回弹**。
   - 选中**预置**＝**可临时改**（2.0.1 第二轮口径：用户"预置还是需要支持修改的"）：
     画布/右栏显示该模板的值（克隆+套值的副本，真实配置纹丝不动、不标脏），
     **节点编辑器可编辑**；【保存本节点】＝**只暂存**（`_presetTempEdits` 内存，
     不写生效配置、不落盘、不动自定义槽），暂存后画面/右栏立刻显示暂存值。
     节点标题加"（预置编辑中）"、编辑器区顶部提示"预置可临时改，保存只是暂存"。
     【第一轮的"纯只读"已废】——用户明确要能改；但"改的是临时态"这条铁律不变：
     生效的永远是"自定义"那一份。
   - **临时修改只存一份**（不按预置分别存，用户："简单点"）：`_presetTempEdits`
     （key→值）＋ `_presetTempBaseId`（基于哪个预置）。离开当前预置时（切方案/关窗）
     必问一句，问完就没了 → 不存在"多个预置各留一份"。
   - **两处问句，同一句问法同一套动作**（`ConfirmPresetEditsSync`，文案纯函数
     `BuildPresetSyncPrompt`）："【预置X】的修改还没生效（N 项）。是否套用该预置，
     并把改动同步到自定义？【是】套用并同步保存 / 【否】不套用、不保存"
     ①**切走方案时**；②**关窗时**（X／关闭按钮／任何路径，用户原话"只要
     ProcessPolicyForm 关闭，就要在关闭前弹窗提示"）。判定口径统一走
     `HasPendingPresetEdits`（暂存过 或 预置视图里编辑器改了没保存）。
   - **【套用到自定义】时**：当前节点有改了没保存的 → 先问"是否一起同步到自定义？"
     （是＝一起同步，否＝只套用已保存的；文案纯函数 `BuildApplySyncPrompt`）。
     套用的内容＝**预置定义值 ＋ 用户的临时修改**，一起写进生效配置与自定义槽。
   - **一个按钮一个语义**：【套用到自定义】＝把模板复制到自定义并即时生效，
     套完**自动切回"自定义"**。停在"自定义"时按钮**禁用**（悬停写明"当前已是自定义"）。
   - **没有"套用自定义（把槽写回配置）"**：自定义＝生效配置本体，槽在每次保存时就全量
     落盘，两者永远一致，那个动作是永远无差异的死功能——按钮语义必须唯一。
   - **说明行只讲"现在是什么状态、接下来怎么走"**：自定义＝"当前生效的策略，可直接改节点。"；
     预置＝"可临时修改，保存只是暂存；点【套用到自定义】才生效。"（两行内）。
     **不做对账腔文案**——"像哪套预置"挪进**悬停提示**（`PolicyPresets.BuildCustomTip`），
     场景全文也只在悬停里。
   - **套用预置 = 全部覆盖替换**：套用成功后**全量落自定义槽**
     （`ApplyPresetValues` 走 `PersistChanges`，策略变更即全量同步槽），落的是**套用后的
     完整生效配置**。统一后语义只有一个：**自定义槽永远是"当前这套"**。
     代价是**用户的自定义方案会被覆盖且不可撤销** → 套用确认框里**必须显式写明**
     "套用后这套配置成为您的自定义策略并立即生效（自定义现有内容将被覆盖）"
     （不额外加弹窗，避免弹窗套弹窗；用户点确认即视为知情）；
  生效缺省对齐 A（2.0.0：`ApplyOverlay` 对 A 管辖项缺 key 按 A 回填，存过优先、
  自由文本不管；内存缺省仍是现状，单测口径不动）；
  策略层最高优先级（2.0.0）：加载 App.config→Policy.json 叠加（策略赢）＋落盘两边同走
  `PersistChanges`（后写赢，不打架）＋设置表显示生效值（`GetEffectiveValue`：文件→A 缺省→机器，
  与内存同口径，`ResolvePolicyDefault` 单源）＋保存弹窗点名（只对真改了且有节点管的项，
  `PolicyGraph.LocateKey` 单一出处，策略 key 人人有节点，`IsValueChanged`/`BuildPolicySyncNote` 纯函数）；
  槽读写只认 `ProjectPolicyStore`（`LoadCustom`/`SaveCustom`/`EnsureCustomInitialized`，
  脏 key 过滤与 `ApplyOverlay` 同口径）；导入导出文件装全部 PolicyKeys
  （`BuildExportValues`：A/B/C/D＝预置叠加当前自由文本，自定义＝槽快照；
  `ReadImportFile` 只解析过滤，校验走 `ValidateValue`＋`PersistChanges` 同一条路）；
  导入一律进自定义槽（SunnyUI 确认框明示，A/B/C/D 覆盖不了；有预置暂存修改时确认框
  顺带说明导入后丢弃），导出源用小弹窗选。
  **导入落地核心是无弹框 `ApplyImportedPolicy`**（选文件/确认框/成功提示在 `ImportPolicy`）：
  校验→`PersistChanges`（落盘＋全量槽＋热回写）→ `ClearPresetTempEdits()` ＋ `_dirty=false`
  →回自定义视图重建右栏。**成功后必须清预置临时修改**（否则关窗弹"预置修改未生效，是否
  套用并同步"，点【是】会用旧预置覆盖刚导入的配置）；失败不动任何东西（保留暂存修改）。
- **判定类分支先写 AgingSequencer 纯函数（V1.67 收紧）**：策略执行侧一律先加纯函数
  （`BuildStartBlockText`/`MapAlarmResult`/`ComputeResumeDurationSeconds`/
  `ValidatePolicyCombination`）并同步用例，`DeviceManager` 只做"调用决策 + IO + 日志"。
  快照加字段时同步列"哪些状态变迁写快照"（上电边沿漏一次，P4 用例红过）。
- **运行时文件跟项目还是跟机器（V1.67）**：配方/工位设置/策略跟项目
  （`ProjectProfile.ResolveDataPath(file, true)`，`Projects/<项目>/`）；用户/快照/
  日志/连接参数跟机器（程序目录；主页布局/工位面板布局是纯代码固定值，不跟文件）。改存储路径必须 rg 全仓扫字面文件名，
  老用例的字面路径会批量红（V1.67 实锤）；`Projects/` 住运行目录（bin/ 下，天然 gitignore）。
- **项目切换热更免重启（V1.72.10）**：`SwitchTo` 只写指针，换装走
  `MainForm.ReloadActiveProject` 八步（在测复查→暂停主采集→LoadConfig 重读→
  `CopyFrom` 就地换血→`StationSettingsCache.Reload`→`ClearProjectScopedState`→
  `LoadRecipes`→`ApplyHomeLayout`+顶栏+刷帧，失败提示重启）。
  铁律：`_config` 是 readonly 引用一律 `CopyFrom`（换引用服务侧不生效）；
  静态内存（工位缓存）切项目必须 `Reload`；清状态禁调 `StopAll`
 （那是写 IO 全 OFF 的急停语义）；历史项目目录的改名/删除收进
  `EnsureActiveProfile` 启动自愈，列表里永远干净。
- **设置表 tooltip 全覆盖（V1.67 用户原则，V1.73 固化全仓）**：配置项说明悬停可见，超 40 字按
  `WrapTooltip` 换行（断点优先标点，不断英文单词）；新增配置项的 `_descriptions`
  写清"现状是什么/改了会怎样"，别只写名字。
  **换行只调 `SettingsForm.WrapTooltip`（唯一入口，不许手写截断）**；
  新增带说明的控件（录入窗设置项、按钮动作说明、状态解释）一律挂 `ToolTip`，
  标签+输入框两边都挂（下拉框悬停是选中项全文时不动它，说明看标题行即可，
  V1.88 策略窗先例）；  容器管理的 (`new ToolTip(components)`) 随窗体自动释放，
  无容器的手写 `Dispose`（项目切换窗先例）；无托管组件的窗（Designer 的 `components`
  恒为 null）禁 `new ToolTip(components)`（空容器抛 `ArgumentNullException`，V1.98 实锤），
  走无容器 + `Disposed` 事件释放（`Dispose(bool)` 在 Designer 已定义时 .cs 不重复 override）；动态文案（可用/禁用两套话）随状态同步换。
  跨窗体复用说明只走 `SettingsForm.GetDescription`（与设置表同源，禁各写一份文案，
  V1.88：`_descriptions` 已转 static 即为此）。
- **MES 映射类配置约定（V1.68）**：触发器/字段映射/静态字段是自由文本，
  校验走 `MesMapping` 纯函数（vocabulary 改只改它；SettingsForm/上报器/用例三方共用），
  脏输入保存时拦（报出哪一组错）、上报时跳过（不带病全停）。`MesReporter.Transport`
  静态缝只许测试赋值，生产走真实 HTTP；用例必须 try/finally 复位。
  开关开了没配地址保存即拦（`MesEnabled` + 空 `MesEndpoint` 矛盾）。
  密钥（token/密码）显示解密/保存加密走 `MesCrypto`（DPAPI + 前缀；内存明文、文件密文）；
  自定义头名只认 ASCII（`IsAsciiLetter`，中文在 .NET 里算 Letter 的坑）。
- **规则表达式约定（V1.69）**：表达式引擎手写递归下降（不引脚本引擎，现场配错不能卡死采集）；
  变量 vocabulary 冻结 13 个（V1.74 加 current；加变量要同步改组变量+注释+说明+用例四处）；
  NaN 比较恒 false（fail-safe，非 IEEE）；`&&` `||` 短路；规则只能加严不能松绑
  （自定义报警只多报、完成表达式 OR 只能提前、内置联锁动不了）；
  规则表解析 `RuleEngine.ParseRuleList`（行号报错，上限 20 条）；持续计时状态变迁
  （启动/复位/停止/急停）必须调 `ResetStation`，否则旧计时带到新任务。
- **SunnyUI 换肤约定（V1.71，全窗已切）**：Form→UIForm（蓝标题）/
  Label→UILabel / Button→UIButton / TextBox→UITextBox / ComboBox→UIComboBox /
  GroupBox→UIGroupBox / DataGridView→UIDataGridView；日志框/CheckBox/NumericUpDown/
  ListBox/状态条保持原生。语义色经 Style=Custom+FillColor/RectColor（原生 BackColor
  在自绘按钮上画不出来）；默认灰主按钮走 Sunny 蓝，取消关闭走 Sunny 灰。
  （V1.72.1 收敛：弹窗确认/保存/加入队列一律 DodgerBlue + 白字 + Custom，
  与登录确认同色；主窗启动蓝/批量绿等操作语义色不动。）
  - UIForm 自绘标题占 35px 客户区：绝对布局整体下移 35px + 窗体加高 + MinimumSize
    锁缩小；Dock 布局加顶 Pad(38)；Dock 窗内容高度不够时窗体加高（ID 绑定血泪：
    保存按钮被挤出）。Y&lt;35 的控件 Add 时被静默搬到 35（harness 实测）。
  - 去系统标题栏套路（V1.89 主窗先例，其它项目复用照抄）：基类保持 UIForm，只加
    `ShowTitle=false`（Dock 内容不再被顶 35px、Y&lt;35 不再搬家，harness 实锤），Padding 顶清零，
    `Resizable=false` 维持；三按钮（最小化/最大化/关闭）用原生 Button 进顶栏最右，
    GDI 线条自绘字形（禁 emoji/Unicode 符号，老工控机字体回退显示方块），悬停底自管
    （ThemeManager 跳过按钮类，换肤后手动 Invalidate）；`WndProc` 先调 base 再改写
    `WM_NCHITTEST`（Normal 下边缘 6px 回缩放码、顶栏非按钮区回 `HTCAPTION`，
    按钮经类型判定放行保可点），`WM_NCLBUTTONDBLCLK` 必须拦在 base 之前切完返回
    （DefWindowProc 也会切一次，两次抵消，harness 实锤）；任务栏标题带版本号走
    `BuildWatermark.ReleaseLabel`（禁 Designer 写死旧版本）。验证走真窗 Show＋PrintWindow＋
    NCHITTEST 探针（边缘/顶栏/按钮各一）＋三按钮点击真实路径，缺一不可。
  - UIGroupBox 内容首控件 Y≥34：Sunny 组框标题约占顶部 30px，首按钮 Y=18 会上半
    压进标题区（V1.72 用户目检：主窗操作组整列下移 16px 解决，间距/分组不动）。
  - Sunny 控件默认 Style=Inherited，吃样式字体：名/值两套标签要么都不写 Font
    （同源永不分叉），要么两边写死同一套——只写一边必大小眼（V1.72 实锤：
    lblFanState 单写 9Bold，与继承 12 的名标签对不上，删字解决）。
    只加粗不动字号时走代码（构造里按控件当前字号或 Bold，V1.78 先例），不进 Designer
   （Designer 写死字号即与继承字号分叉）。
  - `is Button/TextBox/ComboBox` 认不出 Sunny 自绘控件（UIButton/UITextBox/
    UIComboBox 不是原生子类；UILabel 是 Label 子类无碍）：类型判断改 Sunny 类型，
    ThemeManager 按类型名走分支；按钮改色走 `ApplyButtonColors`，读显示色走
    `GetEffectiveButtonColors`（FillColor 才是显示色）。
  - UITextBox 有 AppendText/Clear/Lines/PasswordChar/Multiline（无 ScrollBars/
    WordWrap，用 ShowScrollBar/WordWarp）；UIComboBox 有 Items/SelectedIndex/
    SelectedValue/DropDownWidth，DropDownStyle 换 `UIDropDownStyle` 枚举；
    UIButton 实现 IButtonControl（AcceptButton/CancelButton 照用）；删 FormBorderStyle
    行（UIForm 自己管边框）；字体不动（动 AutoScaleDimensions 是 DPI 红线）。
  - Sunny UILabel 缺省 `AutoSize=false`（原生 Label 缺省 true，反直觉！V1.88.24 实锤：
    项目名 Fill 标签关着 AutoSize 只报 0 宽，AutoSize 列被压成前缀宽、名字常年看不见）。
    AutoSize 列的填充子必须显式开 AutoSize；排查先 dump 各控件 `AutoSize` 属性值。
    前缀类 Dock=Left 定宽标签保持关闭（只取首选高度+垂直居中，不参与列宽）。
    垂直居中一律 Panel＋Dock 全高＋MiddleLeft，禁 FlowLayoutPanel＋Padding.Top 硬垫
    （V1.88.27 血泪：硬垫用 RowStyle 高算，实际容器扣掉表头边距小 6px，多垫 2px 反偏下，
    且 Flow 子 TopLeft 与 MiddleLeft 混用；顶栏项目/权限/通讯三段同构 Panel，Bounds 中心恒等容器中心）。
  - **Sunny DPIScale 缩放字体后，定宽前缀与列宽必须同一时点同口径（2.3.0 血泪）**：
    `Program.Main` 的 `UIStyles.DPIScale=true` 会在显示阶段把控件字体按 DPI 缩小（顶栏 9pt→7.2pt @125%）。
    列宽若按缩小后的 `GetPreferredSize` 重算，而构造期 `Width = PreferredWidth` 写死的旧口径没跟着改，
    同列 Fill 的值文本会被挤换行（顶栏“操作权限”段断成两行叠字、“烧屏测试”变窄）。
    前缀 Dock=Left 定宽标签的 `Width` 必须与列宽一起在 `LayoutHeaderColumns()` 内用同一次
    `GetPreferredSize` 落，并在 `OnShown` 兜底再排一次（幂等）；禁止在构造期提前用 `PreferredWidth` 定宽。
    验证 harness 必须带 `Sunny.UI.UIStyles.DPIScale = true` + PerMonitorV2 manifest，否则字体不缩、复现不出。
  - 多行块编辑必须逐行核对：Edit 工具会模糊匹配吞掉间隔行（V1.71 实锤：27 行块吞掉
    3 个 `new`，构造即 NRE）。改完 Designer 必跑"声明/实例化配对"扫描 +
    harness 构造一次（NRE 当场现形）+ 截图目检。
  - 运行时居中只调 X 不动 Y（V1.72.1 公共参数血泪）：Designer 的 Y 即运行 Y
    （已含 35px 标题区），CenterControls 只算水平居中；连 Y 一起写会导致
    "设计器看离标题太近、跑起来正常"，所见非所得。回归锁 CenterControls 调后 Y 不变。
  - Sunny UILabel 默认宋体 12pt，"开始时间:"实测 79px（V1.72.1 历史窗血泪）：
    标签 + 日期框间距按实测文本宽（`TextRenderer.MeasureText`，与生产同口径）留 ≥5px，
    不要按 Designer 的 Width/肉眼估；未显示时 Width 未布局，断言走实测宽。
    另注意 AutoSize 标签实占（Width/PreferredSize，含内边距）比 MeasureText 纯文本宽大
    （V1.72.3 公共参数窗实测大 3px）：居中算组宽取 `Max(实测文本宽, AutoSize 实宽)`，
    视觉间距断言直接锁 `nud.Left - lbl.Right ≥ 8`（不与生产同口径，防循环自证）；
    Designer 残留 Size（如 107）是旧字体过期值，算坐标一律以运行时探针实测为准，
    设计器初始坐标按运行真值摆（V1.72.3：lbl 36/nud 192）。
- **工艺策略窗约定（V1.70 建图，V1.73 由"流程驾驶舱"改名）**：拓扑画死（物理锁死，通用连线编辑器会让客户删掉安全联锁，
  参考 HJVision mFormFlowEdit 后否决）；节点只挂真实 key（ key 必须全是 DeviceConfig
  真属性，回归锁），连线只读；保存走 `SettingsForm.PersistChanges`（与设置表同一条路，
  落盘语义只有一份）；节点位置纯视图存 `PolicyLayout.json`（跟机器，缩放/平移不存）；
  缩放以鼠标为中心（IMessageFilter 预过滤滚轮），中键平移注意 AutoScrollPosition
  存取符号坑（setter 取正值）；双锁分开取防死锁（`GetPhaseCounts` 先状态后缓存）。
  MES上报是无连线纯配置节点（上报正交于流程，画连线误导）；破空阀开关/点位
  已迁系统设置（见下"配置分层与入口分工"），策略窗不再有该行。
  **配置分层与入口分工（V2.0.5 客户需求"配置项太多太复杂"）**：右栏按 `NodeKey.Tier`
  分常用/高级两层，常用默认展开、高级折叠成一行"高级设置（N 项）>>"；
  编辑器控件**一次建齐**（折叠只切 Visible + 重排 Location，见 `LayoutEditorRows`），
  不许折叠时销毁重建（会丢没保存的输入）。
  布局唯一流程＝`HideAllEditorRows`（先全隐）→ `UpdateGroupTitleVisibility`（按当前可见层
  定组标题）→ `LayoutTier`（只打开本层行）。**三处都不许省**：省掉统一隐藏会让
  "纯高级组"折叠时整组漏排、行停在 (0,0) 叠在常用项上（overlaps=236 实测）；
  在 `LayoutTier` 里改标题可见性会被后一层覆盖（展开后常用组标题消失）；
  给"本层无行"的组标题定位会把标题搬到展开开关下面。组标题定位必须带
  `anyThisTier` 条件，组间留 8px。
  每项"默认/已改"徽标读 `PolicyGraph.GetBaselineString`（**项目初始策略**：预置 A 管辖项取 A、其余取出厂值，
  禁手写默认值表）；**禁拿 `new DeviceConfig()` 当基准**——项目初始就是 A，A 有意覆盖 6 项出厂值
   （真空责任/完成判定/断电恢复/老化失压/压力报警/真空超时），否则刚装好就一片【已改】；
   预置视图不显示徽标。高风险项（`PolicyGraph.HighRiskKeys`）标签标红，
  不加二次确认（保存时组合校验已有，双弹扰民）。
  **非工艺项一律迁系统设置，不进策略窗**：MES 触发器/字段映射/静态字段（→ MES 对接）、
  事件身份口径/报表列（→ 报表导出）、破空阀开关/点位（→ 老化测试业务）。
  迁出项仍留 `PolicyKeys`（仍跟项目进 Policy.json），入口映射登记在
  `PolicyGraph.MovedKeyTargets`，`LocateKey` 照旧返回"【系统设置·分类】事项"，
  设置表保存弹窗才能点名去处；回归锁"迁出项不在任何节点 Keys + 定位仍在"。
  新增策略 key 必须显式选 `Tier` 与 `Group`（日常要改的放 Common，报警类按
  压力保护/温度保护/报警行为/失压与责任/通讯与规则归组）。
  右栏内容变矮时滚动范围不自动收敛：`ClampEditorScrollToContent` 同步钳位置与缓动目标，
  `ApplyRightPanelScroll` 遇到 setter 钳制立即停（否则定时器 16ms 空转）。
  预置下拉即预览（V1.106；**2.0.1 语义改为"可临时改的模板"**）：切下拉画布即换该预置画面
  ——克隆真实配置＋套预置值＋**该预置的临时修改**的副本给画布
  （`SetPreviewConfig`，`EffectiveConfig` 统一读口），
  真实 `_config` 不动、不标脏；"自定义"即清预览看回真实（2.0.1 修：原实现叠加自定义槽快照，
  旧槽把当前真实值盖住 → 现场"改完保存、关窗重开仍是老配置"；槽是"上次存的自定义方案"，
  只服务【套用到自定义】的落盘）；
  **通用铁律：预览层只"看"不"存"——显示值必须等于真实生效值**，否则用户看到的和跑起来的是
  两套配置，比不显示更危险；预置的数值项（如 A 的超时 0）不得盖回真实值。
  保存/套用/导入/开窗后按新真实重造预览（`RebuildPreviewFromReal` 清预览，下拉选项不动）。
  **预置视图＝可临时改**（2.0.1 第二轮口径，见上"方案区模型"）：右栏编辑器可编辑、
  【保存本节点】只暂存、节点标题加"（预置编辑中）"、编辑器区顶部加"保存只是暂存"提示。
  **滚轮按光标位置分工（2.0.1 用户要求）**：光标在**画布**＝以鼠标为中心缩放图；
  光标在**右栏**＝上下滚动右栏编辑器区（滑块跟着走，**不缩放画布**）。判定走纯函数
  `ResolveWheelAction`（光标位置→动作，回归直接断言，不挪鼠标）；右栏的 `AutoScroll`
  由 `PreFilterMessage` 手动驱动（`AutoScrollPosition` 的 getter 吐负值、setter 收正值）。
  【为什么右栏要手动驱动】滚轮消息只发给"有焦点的控件"——点过画布节点后焦点就在画布上，
  鼠标停在右栏滚滚轮，右栏**根本收不到消息**（观感：右栏滚轮没反应、图也不动）。
  **右栏滚动＝跟手 + 缓动**（"我要的是丝滑"）：滚轮只改**目标位置**，16ms 定时器每帧走 30%
  滑过去（到位即停；用户自己拖了滑块就放弃动画跟随现状）；高精度滚轮/触摸板的小增量按
  1/120 单位累积成整像素再动（微移也跟手，不是一格跳 57px）。
  **本窗的画布必须 `BringToFront()`**（V1.82 铁律：`Controls.Add` 是**追加沉底**，
  画布不提到 z 序最前就会先布局、一把梭占满客户区，屏幕矩形把右栏整块包进去 →
  "光标在右栏"被判成"在画布上"，滚轮就缩了图；harness 实测 1156×940 → 修后 836×914）。
  **AutoScroll 滚动的三个坑（右侧栏滚动实测踩全）**：
  ① **子控件会跟着上移**（实测 firstChildTop 0→-50、底边 658→608）——拿"子控件最大底边"
  当内容高度，滚完第一格就判"内容没超出、不用滚"，后面全哑（现场观感"时好时不好"）；
  可滚范围必须用 `DisplayRectangle.Height`（内容总高，不随滚动变），子控件底边只作兜底
  （且要 **加回当前偏移**）。
  ② **WM_MOUSEWHEEL 的 delta&gt;0 = 往前滚 = 看更上面的内容**（Windows 原生行为，
  harness 对照 `SendMessage` 证实）——写反了就是"滚轮往上推、列表往下跑"。
  ③ **一格跳 3 行（≈57px）常常超过可滚范围**（几十 px）→ 要么跳到底要么没得动；
  配合缓动与"小增量累积"才是丝滑。
  **画布右键菜单（2.0.1 新增）**：画布**空白处**右键弹 `ContextMenuStrip`（当前只有一项
  **"适合图像"**；节点/连线上不弹）。"适合图像"＝把整图还原成"刚打开窗口时"的样子：
  zoom 回 1、平移归零、整图**居中**。**居中要另开 `_viewOffset`**（`AutoScrollPosition`
  被钳在滚动范围内，内容比视口小时压根没有滚动范围，摆不到中央）；
  坐标换算一律走 `Dx/Dy/ToLogicalX/ToLogicalY`（都含它），**缩放锚点按"合成平移不变"算**
  （pan = 滚动偏移 − 视图偏移，差额由视图偏移补），否则缩放后内容跳位。
  菜单无容器托管，构造期建一次复用、`Dispose` 里手放。
  关窗不再问"要不要套用"（2.0.1 大改）：只读预览没改任何东西，问了就是替人做主，
  旧口径还会把槽里旧值盖到现配置上；现在**只有未保存的节点修改才问存不存**
  （`ConfirmCloseAllowed`；X 与关闭按钮同路走 `OnFormClosing`＋`_closingConfirmed` 防重弹；
  只对真开过的窗弹，未 Show 的构造冒烟/回归不扰民）。
  **旧口径三件已删**（`IsPreviewPending`/`BuildPreviewClosePrompt`/`ApplyCustomDirect`），
  回归用反射反向锁（方法名还在就红），防"多套并存"复活。
  右栏与画布必须同源（2.0.0 血泪：右栏曾只看真实、画布看预览，下拉一切两边打架，
  用户报"保存覆盖了所有节点"）：右栏编辑器/显隐一律读窗体级 `EffectiveConfig`
  （与画布配对，`UpdateCanvasPreview` 里同步），下拉切换时有选中节点即 `RebuildEditors`
  （有脏先问存/丢/取消，取消弹回 `_lastPresetId`）；保存成功后 `RefreshPresetRow(false)`
  （**保持当前选择**，保存只发生在自定义视图；顺带避免"带改动切到预置"被保存动作弹回自定义），
  套用/导入成功后 `RefreshPresetRow()`（回显自定义）再 `RebuildPreviewFromReal`（按新真实重造预览）
  再 `RebuildEditors`（顺序反了右栏按旧预览建）。
  - **对比"当前 vs 目标"一律取真实生效值，禁拿预览比（2.0.2 血泪）**：
  套用差异预览曾用 `GetConfigString`（读 `EffectiveConfig`＝预览??真实）当"当前值"，
  而预置视图下 `_previewConfig` **已经套上了该预置的值**（下拉即预览）→
  差异恒为 0 → 误判"当前已是该预置，无需套用"并 `return`，
  **套用从没执行过**（现场：点【套用到自定义】永远弹"无需套用"，自定义里节点一点没变）。
  铁律：**预览是"套用后会变成什么样"的假设，不是现状**；凡回答"现在是什么"
  一律读真实配置（`GetRealConfigString`），差异计算抽纯函数
  `BuildApplyDiffLines`（可回归，不必弹框）；差异为 0 的文案要说清是
  "【自定义】的内容已与【预置X】完全一致"（旧文案"当前已是【预置X】"会被读成"已经切过去了"，更误导）。
- **配方加字段三窗同步（V1.66）**：`RecipeConfig` 加字段 → 三个录入窗
  （`RecipeManagerForm`/`BatchRecipeForm`/`StationSettingsForm`：输入框 + 保存 + 回填 +
  头部 ASCII 图）→ `SetStationRecipe` 下发 → `StationInfo`（+`Clone`）→
  `ApplyStationInfo` 叠加 → `BarometerData`（+`Clone`）。漏一处就是"存了用不上/下了传不到"，
  对照此链逐项打勾；`StationSettingsCache` 只在窗口需要回填时才加。
  **配方名只许下拉选（V1.88.13）**：`BatchRecipeForm.cmbRecipeName` / `StationSettingsForm.cmbRecipe`
  是 `UIComboBox + DropDownList`（禁手输），选项=配方库名；选中回填参数走
  `CmbRecipeName_SelectedIndexChanged`/`CmbRecipe_SelectedIndexChanged`（工位窗带
  `_fillingRecipeCombo` 守卫，程序回填不触发）。新建/改名走配方管理窗；工位窗脏数据
  （库中已无）追加显示 + 保存时 `CommitConfig` 拦停，选回正常值时 `RemoveDirtyRecipeItems`
  顺手清脏（脏项只为让脏值看得见）。**禁再引回输入框或自动检索 Provider**
  （手输错名会静默回退全局配置=串配方）。
  配方名比较口径（V1.88.13 复查补救血泪）：`Trim + 忽略大小写`，**两边都要 Trim**
  （批量窗 handler/工位窗 `FindRecipe` 与 `FindDuplicateIndex` 三处对齐；老配方文件
  手改可能留前后空格，单边 Trim 会"看得见选不中"，还会被当脏项清掉）。
  工位窗构造顺序（V1.75 血泪，V1.88.13 复查捞出）：`_displayModeShown` 先定死
  （含隐藏收缩）再 `LoadStationData`，否则开态下开窗显示模式回填被守卫吞掉、
  点保存还会连带清空（缺省关态恒空，回归不红，靠开态用例锁）。
  **负压 0 值语义（V1.72.2 血泪）**：`SetStationRecipe` 只认 null = 保持/回退全局，
  下发 0 就是定格 0（阈值 0≈永远到位，真空保护形同虚设）；老配方文件缺字段读出 0，
  回填框显示"0"待人工复核，不设"0=全局"魔法回退。上站前逐条复核 `Recipes.json` 的 0 值。
- **SunnyUI 页签挂接红线（V1.63.2 血泪）**：`UITabControl` + `UIPage` 必须用
  `tabControl.AddPage(page)` 挂接（内部建 TabPage + Dock=Fill + 绑定 + Show()），
  禁止手写 `TabPage` 包裹 + `Controls.Add`——漏掉 `Show()` 会导致页面 `Visible=false`、
  控件全建好但整页空白（现场实锤：通讯测试页 72 灯全有但看不见，连接测试还正常）。
  判据：`tabControl.GetPage(page.PageGuid) != null` 且 `page.Visible == true`；
  验证走 `winforms-ui-debug` harness 直启 + 反射 + 截图，不要靠肉眼。
- **dev 最高权限账号约定（V1.64 起）**：`UserManager.DevUsername = "dev"`（种子密码 dev123，
  归属 Administrator 角色，走管理员登录框进入，界面无提示=隐藏入口）。
  规则：dev 可删改业务管理员；普通管理员只管操作员/技术员；dev 名注册/改名
  （大小写变体同样）一律"该账号名不可用"；dev 自身禁改名/禁删除；
  老 Users.json 自愈补 dev（不碰已存密码）；手改文件保留"dev + 第一个业务管理员"。
  登录下拉/记住登录永不出现 dev；用户管理窗"管理员"角色项只给 dev 加；
  关于下拉的深浅切换项只给 dev 看。Users.json 含 dev 哈希（PBKDF2，非明文）但仍属
  运行时数据，gitignore 绝不入库（已有红线，dev 不例外）。
- **深色/浅色主题约定（V1.60 起，V1.64 改入口）**：主题状态只认 `Services/ThemeManager`（App.config 存 `AppTheme`=Light/Dark，大小写兼容、写错兜底浅色）。新增窗体/弹窗必须在打开前调一次 `ThemeManager.ApplyTo(form)`（打开点与窗体构造解耦，动态内容在 Show 时已建完才刷得全）；切换入口只有"关于"下拉内的深浅项（`MenuThemeToggle_Click`+`ApplyToAllOpenForms`），**仅 dev 登录可见**。**按钮颜色一律不动**（全是业务语义色）；自绘控件自己管换肤（如 `WorkstationGridView.SetDarkMode`），禁止在 ThemeManager 里硬改自绘颜色；运行时状态色（红/绿/蓝）靠"双向映射表查不到就保留"自动豁免，不要另写白名单。**例外（用户指定的深灰底白字）**：主窗体"停止运行/报警复位/下料判定"（V1.60.1，`MainForm.GetOperationButtonThemeColors`，V1.71 走 Sunny Gray 档 + `ApplyButtonColors`）、版本说明"确定"——浅色无语义默认灰的按钮深色才动；系统 `MessageBox` 跟不了主题，要换肤必须换自定义窗（V1.60.4 版本说明先例）。
- **界面文件头注释必须带 ASCII 布局图**：所有 View/Dialog（`Views/*.cs`、`Dialogs/*.cs`）的类 XML 注释里都要有一段用 `┌─┐│└┘` 画出的界面布局图（参考 `RecipeManagerForm.cs` / `WorkstationGridView.cs` 头部注释），框内标注控件名与关键交互点。AI 无法看图，改界面全靠这段文本图，故**每次新增/修改界面文件都补画或同步更新该图**，且要和实际控件布局一致（坐标、控件名、按钮文字都对上）。
- **自绘控件（WorkstationGridView 等）的坐标类常量一律外部化**：不写死像素常量，放到布局配置模型（如 `Models/PanelLayoutConfig.cs` 纯代码缺省，V1.91 起不走文件），并把坐标标注进头部注释的 ASCII 图里，便于改缺省值微调间距/颜色/字号。
- **自绘控件坐标一律用锚定，禁止"孤岛绝对坐标"（V1.58.13~1.58.17 沉淀）**：面板内元素通过锚定字段声明与"面板边缘"或"其他元素"的相对关系，加载时统一解析，改面板尺寸/基准元素时自动联动，不用手改一串坐标。字段：矩形 `RightMargin/TopMargin/RightAlignTo/VerticalAlignTo/LeftAlignTo/RightToLeftAlignTo`（双端锚定=LeftAlignTo+RightToLeftAlignTo 自动定宽）、标签 `LeftMargin/TopMargin/Width/RightToLeftAlignTo/LeftAlignTo`。**三步解析顺序铁律**（`ResolveAnchors`）：①面板边缘锚定 → ②元素间锚定（下链设置按钮→配方；上链选中框→真空→SN→下电→压力→电流→SN 终解→延时）→ ③标签锚定，顺序错会取到目标旧值致错位。**全表/依赖链/调整指南/坑（标签 Width 依赖字体、字段互斥）都在 `PanelLayoutConfig.cs` 类头注释**，改坐标前必读；改完同步 WorkstationGridView 头部 ASCII 图与回归用例。
- **高 DPI 适配约定（V1.55 起）**：
  - 标准控件窗体用 `AutoScaleMode.Font`，WinForms 自动缩放，前提是 `app.manifest` 声明 `PerMonitorV2` **且** `App.config` 配 `Switch.System.Windows.Forms.DpiAwareness=PerMonitorV2`（两个缺一不可）。
  - **纯代码窗体（无 Designer）的高 DPI 三要素**（V1.58.4 实测血泪）：
    1. 必须显式设 `AutoScaleDimensions = new SizeF(6F, 12F)`，只设 `AutoScaleMode.Font` 会以 96DPI 为基准不缩放；
    2. **必须用 `SuspendLayout()` 包裹全部控件创建、在末尾 `ResumeLayout(false)`**——若未挂起布局时逐次 `Controls.Add`，WinForms 会在每次 Add 触发 PerformAutoScale 时把 AutoScaleDimensions 固化成当前 DPI 值（144 DPI 下变 9×18），导致"设计基准==运行基准"、缩放因子恒为 1、窗体永不放大。Designer 窗体天生带 SuspendLayout 所以正常，纯代码必须手动补齐；
    3. 验证时注意：纯代码 harness 需配 `app.manifest(PerMonitorV2)` + `.exe.config(AppContextSwitchOverrides)` 才能真正走 PerMonitorV2 缩放路径，只调 `SetProcessDPIAware()` 是 system-aware、AutoScaleDimensions 会被覆盖、测不出缩放。
  - 自绘控件（AutoScaleMode.None）坐标是 96DPI 逻辑像素，必须**内部手动乘 `_dpiScale = CreateGraphics().DpiX / 96`** 做 DPI 缩放（字体保持 pt 自动放大）；**禁用 `Graphics.ScaleTransform`**（TextRenderer 走 GDI 不认坐标变换，V1.51 踩坑）。
  - 获取实际 DPI 用 `CreateGraphics().DpiX`，**不要用 `Control.DeviceDpi`**（PerMonitorV2 下句柄刚创建时返回 96，实测不可靠）。
  - 新增自绘控件/改自绘坐标时，记得同步缩放命中检测（鼠标坐标是物理像素）、tooltip、局部重绘矩形，漏一处点击/重绘就错位。
- **区域宽度按比例自适应，禁止写死像素（V1.65 用户原则）**：主界面各区域宽度（如右侧状态按钮区）一律用"占父容器百分比 + 上下限钳制"（见 `MainForm.RightPanelRatio/RightPanelMinWidth/RightPanelMaxWidth` 与纯函数 `ComputeRightPanelWidth`），窗口 `Resize` 时重算；写死像素在设计屏上正好、换台工控机就溢出/留白。分栏分隔条 `IsSplitterFixed` 锁死（V1.92 用户点名：鼠标拖不动，比例永远按窗口走）；计算逻辑抽纯函数并锁回归用例。
  **例外：顶栏高度锁死（V1.88.28 用户点名）**：顶栏 30px 是与 9pt 字/18px 按钮互相咬合的一套，
  可调只会调出坏结果——`MainForm.HeaderHeight` 是唯一值，主窗直接取常量（项目未上线，不写迁移）。
- **下拉选项尺寸按文本实测、字体与主按钮同源（V1.88.28）**：`ShowDropdownPopup` 的选项格
  `ComputePopupItemSize`（主按钮尺寸只当下限＋文本 `MeasureText`＋纵/横内边距），`Font = hostButton.Font`
  不另起字号——原生 Button chrome 比 Sunny 厚，等尺寸硬套 18px 行装 9pt 字即上下顶格（6 倍放大实锤）。
  改顶栏字号只改 `ApplyHeaderFonts` 的一处常量，弹窗自动跟。
- **全仓绿统一 ForestGreen（V1.88.29 用户点名）**：绿底白字的按钮/标签（工位设置/上电/真空开/选中✓、
  主窗批量按钮、四个窗的保存类绿按钮）一律 `ForestGreen`（亮绿＋白字对比度仅 2:1，小字 wash 到看不清，
  深绿约 4.6:1，仍是绿色语义）。Designer 只能写字面值（`Color.ForestGreen`，禁成员表达式是 R8b 红线），
  配置写 `"34,139,34"`（同一色，改一边必须对另一边）；缺显式白字的绿按钮钉死 `ForeColor=White`。
  改颜色/字号缺省后重编译即生效（布局无文件覆盖，不用删 bin 文件；项目未上线，不写迁移分支）。
- **动态控件重建必须先 Dispose 再 Clear（V1.72.12 血泪）**：`Controls.Clear()` 只摘父子关系，
  孤儿 Sunny 控件（UITextBox/UIComboBox，内部包原生 TextBox）进终结器线程 Dispose，
  内部读 Handle 即跨线程崩溃（堆栈终点 `ResetAutoComplete←Dispose←Finalize`，Name 全空、
  时机随机是三特征）。动态重建处一律先逐个 `Dispose()` 再 `Clear()`（主窗 H5 先例），
  用例锁"重建后旧控件 IsDisposed"。
  **快照后释放（V1.72.16 血泪：V1.72.12 只修对一半）**：`foreach` 直接枚举 `Controls`
  逐个 `Dispose()` 是错的——`Dispose()` 会把自己从父集合摘除，枚举器下标错位跳过一个，
  被跳过的 `Clear()` 后变孤儿，终结器线程照炸（驾驶舱拖业务框实锤：炸在拖时、漏在切节点时）。
  一律走 `Services/ControlDisposeHelper.DisposeAllAndClear`（`CopyTo` 快照数组后释放，
  最后 `Clear`），禁手写 `foreach`；R1 只认 helper（白名单已删，靠行为检查）。
  **非模态弹窗同罪（V1.72.13）**：`Form.Close()` 不释放非模态窗体，设置窗 IP/IO/规则
  三 popup 的 FormClosed 只回写不释放就是第二案发现场——handler 里
  `finally { popup.Dispose(); }`，用例走生产挂接（反射 ShowXxxPopup→OpenForms 找窗→
  Close→IsDisposed），裸 Show/Close 是恒绿假绿。
  **失焦自杀弹窗开模态子窗（V1.81.1 血泪）**："失焦即关"的无边框 popup（`OnDeactivate→Close`）
  若用 `ShowDialog(this)` 开模态子窗，子窗激活瞬间父弹窗失焦自杀，Windows 连带销毁 owned
  的子窗——现象是"点了进不去"，无异常无日志。开子窗前后 `try/finally` 置 `_visualOpen` 守卫，
  `OnDeactivate` 首行 `if (_closing || _visualOpen) return;`；用例反射直调 `OnDeactivate`
  （设旗/不设旗各一次），不用真 Show 真弹窗。
  **关窗竞态同罪（V1.72.14）**：窗体释放路径对（FormClosed→Dispose）仍会炸——后台拍在
  关窗前后脚 `Invoke/BeginInvoke` 进已销毁句柄，或排队回调关后执行直碰已释放 label/txt。
  "关 A 开 B 必炸"是关 A 尾巴被开 B 的 GC 赶出来。对策：非模态测试窗一律 `_closed`
  首行置位 + `IsDisposed/Disposing/IsHandleCreated` 三查 + 日志 `BeginInvoke`（禁同步 Invoke）
  + `SetConnected/UpdateStatus` 入口自拦；提示窗自带 `FormClosed→Dispose`（reuse 白名单只保
  "主窗在时不进终结"，先×提示窗的窗口期仍漏）；用例锁"关后三件套静默丢弃"。
  **关窗竞态全仓四模式（V1.72.15 血泪，新增后台/定时/订阅一律照此四条自查）**：
  ①后台 `Task` 投递（公共参数批量写/测试窗遍历/重连）：投递点与完成入口双查 `_closed`，
  关后硬件写停手（在途整拍丢弃，不残留半拍）；②有延迟的 UI `Timer`（设置窗长按 700ms/
  补全 200/100ms 延迟隐藏）：字段定时器必须手停手放（`OnFormClosed/Dispose` 里 Stop+Dispose，
  不在 components 容器不会自动停），延迟 Tick 入口查释放，待触发的一次性 Timer 集中登记释放时排空；
  ③经 `Post` 排队的事件（扫码枪 `_syncContext.Post`）：退订拦不住已排队回调，handler 入口必须
  `_closed` 自拦；④活得比窗久的服务事件源（`_deviceManager`/`_scanner` 的 `On*`）：
  `OnFormClosed/FormClosing` 先置位再退订（退订包 try），handler 入口自拦双保险。
  主窗（活到退出）用 `_mainClosing` 同款（`FormClosing` 首行置位，`WriteLog` 改 UI 丢弃文件照写）。
  **审计 R5/R6/R7 就是这四条的机器版**：R5 禁 UI 文件同步 `Control.Invoke(`、
  R6 锁 Timer 字段同文件 `Dispose()`、R7 锁长生命周期 `On*` 事件同文件 `-=`，HIGH 拦提交。
  **审计 R8 是 Designer 可序列化锁（V1.72.16）**：R8a 禁 Designer 里 `AddRange(裸标识符)`
  （只许 `new` 数组；静态字段引用 CodeDom 认不出，判定窗 `Dispositions` 实锤加载失败，
  改构造代码填）、R8b 禁 `= xxx.Range.Min/Max` 成员表达式（存盘整行删，量程写字面值，
  改常量同步改 Designer，主页布局 340 越界实锤）、R8c 禁 `ZoomScaleRect`+
  `AutoScaleMode.Font` 混搭（改 `None` 并删 `AutoScaleDimensions`，终值本来就是 `None`）。
  **Designer 三条军规（V1.72.16，两次被 VS 重写后沉淀）**：
  ①`InitializeComponent` 方法体内禁写任何注释（VS 重写整段再生全删，说明写文件头/.cs）；
  ②手写 Designer 与 VS 口径不一致（坐标/字体/模式）时，以 VS 重写版为 canonical 基线接受，
  不手改回去，否则每次预览都脏；③`.resx` 别手删（VS 预览建的空模板也留着入库，
  删了下次重建 + csproj 加条目更脏）。
  **纯代码窗设计器可预览（V1.72.14）**：只有带参构造的窗 VS 预览报"没有无参数构造函数"——
  补公有无参构造（空快照占位，执行键加 null-manager 守卫）；静态文本禁 `var` 局部，
  一律具名字段（设计器序列化认字段，局部下次存盘即丢；Name 全空也是终结器案发的辨认特征）。
  **叠放控件层级三锁（V1.86 血泪，授权窗眼睛按钮）**：`Controls.Add` 是追加沉底
  （后加的 `GetChildIndex` 更大、层级更靠后——"后 Add 压前面"是错觉），叠在框里的按钮
  必须第一个 Add 抢最前，否则无框无字、鼠标点不到（截图里凭空消失，`BringToFront` 才现形；
  `PerformClick` 照调得通，值断言全绿也发现不了——只读属性不断言像素，叠放必真窗截图）。
  回归锁三件：几何框内 + `GetChildIndex` 差值（小值在上）+ 真窗截图；改 Add 顺序后必重截。
  更稳的替代（授权窗最终方案）：**把覆盖件做成宿主的子控件**（EyeIcon 挂进输入框
  `Controls`，子控件天然浮在父之上，压根不进窗体 z 序战场，无需抢 Add，随宿主缩放）。
  **自绘图标控件用 GDI+ 画线，不用 emoji/Unicode 符号（V1.86 授权窗眼睛）**：
  emoji 在老工控机/精简字体下字体回退显示方块（HJVision V4.4.3 同坑）；眼睛图标
  用"椭圆轮廓 + 实心瞳孔（明文）/ 空心瞳孔+斜线（掩码）"两个态翻绘制，任何环境都稳。
  **Sunny UITextBox 运行时切 PasswordChar 不重绘（V1.86 同案）**：内外值都在、框空白，
  `Invalidate(true)+Update` 也刷不出来——文本重推一次（先清空破相等守卫）逼 WM_SETTEXT；
  复制/导出读外层缓存不受影响。新增"切显示态"的 Sunny 输入框一律走"改值+重推+截图"三件套。
  **未 Show 窗体上 PerformClick 是空操作（V1.86 同案）**：`CanSelect=false` 不触发事件，
  回归"不 Show 不弹框"惯例不能破——直接反射调私有 handler（与点击同路）。
  **改 UI 代码后必跑终结器审计**：`scripts/audit_finalizer_risk.ps1`
  （R1 快照释放/R2 非模态 Show/R3 Remove/R4 动态创建/R5 同步 Invoke/R6 Timer 释放/
  R7 长事件退订/R8 Designer 可序列化，HIGH 拦提交）；
  新增非模态弹窗在 `$SafeShowKeys` 登记（方法|文件|配对），R2 验行为不认空登记。
- **自绘行标签必须按行高中心对齐，不许硬塞进框高（V1.97 血泪）**：`TextRenderer.DrawText`
  用 `Point` 是顶对齐直画，用矩形 `VerticalCenter+NoPadding` 是框内居中——两边混用字高一变
  就差 1~2px；且字（10pt 实测 19px）比框（16px）高时，硬取同 Y/H 会上下裁字（冒号圆点先没）。
  矩形高度取文本行高（随字体/缩放实测缓存，Paint 里只读）、Y 以同行框中心为基准
  （`CenterRectOn` 纯函数），溢出部分上下对称落空白处；标题同理以第一行状态块为基准。
  锁"中心差≤1"+行高下限用例。
- **自绘性能大坑（V1.57.3 血泪教训）**：**禁止用"离屏 Bitmap 整幅预渲染 + OnPaint DrawImage 拷贝"来优化自绘控件**。实测离屏大图（2040×2025）上 `TextRenderer.DrawText` 每处约 **2.2ms**（屏幕 DC 上近 0ms），全量渲染 72 面板一次高达 2247ms，而 `UpdateAll` 每秒全量刷新 → 整个软件每 1 秒卡死。且 `g.Clear(白色)` 会把面板间隙刷白导致"面板连成一片"。**正确做法**：OnPaint 只重绘可见区面板（`e.ClipRectangle` 算行列范围），数据/选中变化仅 `Invalidate`；滚动卡顿用"16ms 定时器节流 AutoScrollPosition + 画刷/画笔缓存字段"解决，不要预渲染。判断优化效果务必用**真实屏幕 DC**（`CreateGraphics`）测，离屏 Graphics 的 TextRenderer 慢是 GDI+ 固有行为、不代表真实帧速。

## 关键文件导航

| 文件 | 作用 |
| --- | --- |
| `AgingTestSystem/Views/MainForm.cs` | 主窗体、启动装配、配置加载 |
| `AgingTestSystem/Models/DeviceConfig.cs` | 设备配置模型 |
| `AgingTestSystem/Services/ModbusRtuBarometerReader.cs` | 气压表 Modbus RTU 读取 |
| `AgingTestSystem/Services/ScannerService.cs` | 扫码枪识别/读取 |
| `AgingTestSystem/Services/UserManager.cs` | 用户/权限（Users.json） |
| `AgingTestSystem/Services/PasswordHasher.cs` | 密码哈希（PBKDF2-SHA256，Users.json 落盘前转换；改密码/登录/迁移入口全在 UserManager） |
| `AgingTestSystem/Services/DeviceManager.cs` | 业务编排核心（采集/报警联动/**三阶段老化状态机 V1.59**：Vacuuming 抽真空→Aging 计时→Completed 待取料） |
| `AgingTestSystem/Services/AgingSequencer.cs` | 老化时序纯函数决策器（ShouldPowerOn/ShouldComplete/IsVacuumBuildFailed）；**改编排时序逻辑先改这里并同步用例**，保持 DeviceManager 只做执行 |
| `AgingTestSystem/Models/PolicyEnums.cs` | 工艺策略枚举（V1.67；0 值=现状行为，只能追加） |
| `AgingTestSystem/Services/ProjectProfile.cs` | 项目档案（Projects/&lt;项目&gt;/ 路径解析/迁移/切换；跟项目 vs 跟机器见上） |
| `AgingTestSystem/Services/ProjectPolicyStore.cs` | 项目策略存储（Policy.json 分流/叠加；PolicyKeys 唯一名单；EnumOptions 下拉） |
| `AgingTestSystem/Dialogs/UnloadJudgeForm.cs` | 下料判定窗（V1.67；Q22 待判定配套，纯代码窗体） |
| `AgingTestSystem/Dialogs/ProjectSwitchForm.cs` | 项目切换窗（V1.67；仅管理员，纯代码窗体） |
| `AgingTestSystem/Services/MesMapping.cs` | MES 映射解析纯函数（V1.68；触发器/字段映射/静态字段/自定义头/分地址 vocabulary 唯一出处） |
| `AgingTestSystem/Services/MesReporter.cs` | MES 上报器（V1.68；后台 POST+重试+离线缓存；Transport 测试缝） |
| `AgingTestSystem/Services/MesCrypto.cs` | MES 密钥 DPAPI 加解密（V1.68；前缀+内存明文/文件密文） |
| `AgingTestSystem/Services/RuleExpr.cs` | 规则表达式引擎（V1.69；沙盒解析求值，变量冻结 13 个） |
| `AgingTestSystem/Services/RuleEngine.cs` | 规则执行器（V1.69；编译缓存+持续计时+完成表达式 OR） |
| `AgingTestSystem/Controls/RuleListEditorPopup.cs` | 规则表编辑弹窗（V1.69；多行文本+实时校验） |
| `AgingTestSystem/Views/ProcessPolicyForm.cs` | 工艺策略窗（V1.70 建图；固定拓扑画布+点节点改配置+缩放平移拖拽） |
| `AgingTestSystem/Views/PolicyGraph.cs` | 工艺策略图静态数据（V1.70；拓扑/文本/布局存取，纯静态可单测） |
| `AgingTestSystem/Services/TestSessionStore.cs` | 在测任务快照持久化（TestSession.json，断电恢复用，gitignore） |
| `AgingTestSystem/Services/ThemeManager.cs` | 深色/浅色主题服务（V1.60；AppTheme 配置 + 双向映射表着色；新窗体打开前 ApplyTo） |
| `AgingTestSystem/Dialogs/SettingsForm.cs` | 系统设置（配置项编辑、校验、保存） |
| `AgingTestSystem/Services/SoftwareActivation.cs` + `Dialogs/SoftActivation.cs` | 软件授权（2.2.0 起 Kaleidoscope 授权核接线层；细化约定见下方"软件授权铁律"） |
| `ThirdParty/kaleidoscope/` | 授权/通用库子模块（git submodule；**V2.11.9**：产品表已登记 `AgingTestSystem`；含 `Kaleidoscope.Core` / `Kaleidoscope.Security`、托管 `IntegrityGuard` 独立验签 / `IntegrityProbe` / 放行票据（主判定令牌化）/ PLC 协议语义层下沉 / 库内 native 核源码 `native/KxSecurityNative/` 与混淆加固工具链 `Tools/`；库侧改动规矩见下方铁律） |
| `AgingTestSystem/obfuscar.xml` + `ThirdParty/kaleidoscope/Tools/` | 发布混淆配置（`%IN_PATH%` 等 4 占位符、3 模块全量改名 + Skip 规则）＋库统一工具链（`obfuscate-host.ps1` Obfuscar 2.2.50 / `confuse-host.ps1` ConfuserEx 1.6.0 第二层 / `harden-release.ps1` ReleaseGuard + 签名 `integrity.dat` / `make-integrity.ps1` / `build-native.ps1` / `IntegritySigner` 密钥生成；宿主不再维护 `native/` 与 `scripts/build-native.ps1`） |
| `Directory.Build.props` + `tools/IntegrityKey/` | 完整性校验按项目隔离（库 V2.11.7 注入点）：`KxIntegrityHeader=AGINGTESTSYSTEM-INTEGRITY-V1` + `KxIntegrityPubKeyB64` 读 `tools\IntegrityKey\integrity-pubkey.txt`（公钥入库）；私钥 `integrity-signing.key`（DPAPI、gitignore）与激活码私钥分离；生成/换钥步骤见 `tools/IntegrityKey/README.md` |
| `AgingTestSystem/Controls/DataGridViewNumericUpDownCell.cs` | 数字/下拉单元格控件 |
| `.opencode/skills/agingtest-regression/` | 项目最终测试验证技能：冒烟 + 全量回归用例（tests/TestRunner.cs 为用例源码，新用例一律沉淀于此） |
| `Docs/ui_design_mockups.html` | UI 设计稿工作台（5 套方案 × 10 页 × 11 弹窗 × 四视图，浏览器直接打开；评审用，非产品代码） |
| `CHANGELOG.md` | 版本改动记录（最新在前，V1.xx 小节） |

## 软件授权铁律（2.2.0 重写：Kaleidoscope 授权核 + 原生 KxSecurityNative.dll；涉及授权的改动必读）

- **授权判定全部走子模块，宿主不许重写**：授权核心是 git submodule `ThirdParty/kaleidoscope`
  （V2.11.9：`Kaleidoscope.Security` 为 P/Invoke 薄封装，验签/指纹/挑战/防回拨水位/完整性自校验/
  放行票据全在 x64 原生库 `KxSecurityNative.dll`，源码 `ThirdParty/kaleidoscope/native/KxSecurityNative/`；
  V2.11.5 起托管侧另有 `IntegrityGuard` 独立验签 `integrity.dat` 签名+全文件哈希+VERSION，V2.11.8 起
  `IsProductionAllowed` 走 native 签发+回传核销的两步放行票据（`TryIssueGrant`/`VerifyGrant`））。
  宿主侧唯一接线层是 `Services/SoftwareActivation.cs`
  （注入产品身份、状态/文案、边沿事件），判定一律调 `LicenseGate`（`Refresh`/`IsProductionAllowed`/
  `TryActivate`/`NewChallenge`/`TryGetFingerprint`/`ClearActivation`）；**禁止**在宿主复制
  Base32/ECDSA/payload 解析或自己写校验分支。
- **子模块改动只限产品表登记与工具链/库缺陷修复，其它保持上游原样**：`ThirdParty/kaleidoscope` 内
  已落：授权产品表（`Kaleidoscope/Security/LicenseCodec.Full.cs` 的 `ProductAgingTestSystem=0x4154` /
  `AGING` 前缀 / 展示名 `AgingTestSystem` + `TryParseDeviceCode` 分支、`LicenseCodec.cs` 同名常量、
  签发工具文案，V2.10.11）、`Tools/make-integrity.ps1` 的中文文件名验签切片修复
  （`Test-Integrity` 原拿字符索引当字节数，中文 exe 名必验签失败；已改 `$utf8.GetBytes($unsignedText)`）、
  `Kaleidoscope/Security/IntegrityGuard.cs` 的同类修复（V2.11.8 托管 `VerifyCore` 把字符索引 `unsignedEnd`
  当字节数 `Buffer.BlockCopy`，中文 exe 名宿主必报"完整性清单签名校验失败"；已改
  `Encoding.UTF8.GetBytes(content.Substring(0, unsignedEnd))`，库 `CHANGELOG.md` 已记入 V2.11.9）。
  库侧改动需在子模块内提交并更新主仓库 submodule 指针；其它库文件不碰。
- **native 源码与构建统一走库（宿主不再保留副本）**：库 V2.11.0 起原生核源码
  `ThirdParty/kaleidoscope/native/KxSecurityNative/`（含去明文常量与 `KX_RELEASE_GUARD`）与
  `Tools/build-native.ps1` 入库，宿主 `native/`、`scripts/build-native.ps1` 已删除。csproj
  `BuildNativeSecurity` 挂在 `BeforeTargets="BeforeBuild"` 调库脚本（**不能挂 `Build`**：会晚于
  `BuildDependsOn` 里的 `CopyFilesToOutputDirectory`，首次构建 native 未产出即 MSB3030 拷贝失败），
  Content 指向库 `native\KxSecurityNative\bin\<配置>\KxSecurityNative.dll` 拷进输出目录。
  普通 Debug/Release 构建都只产 plain native（`BuildNativeSecurity` 已传 `-IntegrityHeader`/
  `-IntegrityPubKeyB64` 与托管同源注入）；发布链的 ReleaseGuard 版（反调试 + integrity.dat 自校验 +
  嵌入本项目专属 header/公钥 + RequireIntegrityVersion）与签名清单由 `obfuscated_release.ps1` 在
  ConfuserEx 之后构建 native、再调库 `Tools/harden-release.ps1 -SkipNative` 生成。
- **完整性按项目隔离（V2.11.7）**：仓库根 `Directory.Build.props` 定 `KxIntegrityInjected=true` /
  `KxIntegrityHeader=AGINGTESTSYSTEM-INTEGRITY-V1` / `KxIntegrityPubKeyB64`（读
  `tools\IntegrityKey\integrity-pubkey.txt`）；`Kaleidoscope.Security.csproj` 据此生成
  `KxIntegrityConfig.cs` 编进 `Kaleidoscope.Security.dll`。清单 header/公钥在托管与 native 两侧必须
  同源（发布链断言 `native\KxSecurityNative\obj\obj-Release-guard\kx_integrity_build.h`、清单首行、
  公钥文件三者一致）。`AssemblyFileVersion` 前三段必须等于 `BuildWatermark.ReleaseLabel`（发布脚本
  前置+构建产物两处强校验），否则 `VERSION` 行与 exe FileVersion 比对失败、发布版启动即判完整性失败。
  换钥/改 header 必须整体重跑发布链且现场整包替换。
- **产品身份（唯一出处：库 `LicenseCodec` 产品表，宿主 `SoftwareActivation` 常量直接引用）**：
  产品 ID `0x4154`（ASCII `'A''T'`）、设备码前缀 `AGING`、展示名 `AgingTestSystem`、注册表根
  `Software\AgingTestSystem\License`；`SoftwareActivation.ProductId` 引用
  `LicenseCodec.ProductAgingTestSystem`、`DeviceCodePrefix` 引用 `LicenseCodec.DeviceCodePrefixAging`；
  与 `ThirdParty/kaleidoscope/native/KxSecurityNative/src/kx_security.cpp` 的产品表（`kProdAging`/
  `kDevicePrefixAging`/`ProductName`）必须一致，新增产品先登记库产品表 + native 产品表再改宿主。
  状态文件沿用子模块缺省路径
  `exe\MainSetting\LicenseState.ini`（激活记录 + 防回拨水位，native 走 kernel32 INI API 读写，
  gitignore 绝不入库）；`Setup()` 幂等注入 `LicenseGate.HostProductId`/`RegRootOverride`
  （已设覆盖点不覆盖，测试隔离可后置覆盖）。
- **64 位进程红线**：`KxSecurityNative.dll` 是 x64 原生库，`AgingTestSystem.csproj` 必须
  `<Prefer32Bit>false</Prefer32Bit>`（AnyCPU 在 64 位 Windows 下跑 64 位进程才加载得了）；
  回归 harness 用 csc 默认 AnyCPU 在 64 位进程运行，`run_unit_tests.ps1` 的 csc 必须补
  `/r:$runDir\Kaleidoscope.Security.dll` 与 `/r:$runDir\Kaleidoscope.Core.dll`，运行目录
  （`bin\Debug` 复制过去）必须带 `KxSecurityNative.dll`。
- **缺 DLL 从严**：`LicenseGate` 在 native 未加载时 Release 按未激活锁定、`TryActivate` 返回
  "授权组件不可用，请联系厂商"；Debug 构建有 90 天开发自动授权兜底（`KX_DEV_LICENSE=0` 可关，
  回归里未激活用例必须关掉兜底，否则状态是 Trial 不是 NotActivated）。
- **无启动闸、不拦生产**：启动 `Setup()`+`Refresh()` 只算状态，不阻断启动；每小时
  `licenseTimer`（原名 `hashTimer`，挂 components 自动释放，`MainForm_Load` 启动）巡检一次，
  未激活/过期/指纹不符只置灰"用户权限"入口并弹一次提示；激活成功由激活窗关闭后重查即时解灰，
  不用重启。付费即恢复判定纯函数 `ShouldRestoreUserPermission`（仅 Permanent/Trial 为真）。
- **激活码/设备码口径（native 决定，宿主只展示）**：设备码 `AGING-<指纹8hex>-<挑战8hex>-<校验4hex>`
  （28 字符），由 `TryBuildDeviceCode` 调 `LicenseCodec.BuildDeviceCode(产品ID, 指纹, 挑战)` 生成；
  激活码为 Base32Crockford(payload[16B]+ECDSA P-256 签名[64B]) 共 128 字符、按 5 字符 `-` 分组，
  粘贴自动忽略分隔符/空白/大小写；payload 含产品 ID（跨产品码会被拒并提示所属产品）、类型
  （`0x50` 永久 / `0x54` 试用）、试用天数等。签发端私钥 `LicenseSignKey.dat` **绝不入库**；
  所有产品共用同一公钥 `kPubKeyB64`（在子模块内）。签发工具已支持本产品：
  `ThirdParty/kaleidoscope/Tools/LicenseIssuer` 源码链接的 `LicenseCodec.Full.cs` 已登记
  `ProductAgingTestSystem=0x4154` / `AGING-` 前缀 / 展示名 `AgingTestSystem`（V2.10.11），
  可直接 `--issue AGING-... P|T [天数]` 签发（私钥 `LicenseSignKey.dat` 只在厂商侧）。
- **不引入演示模式（Simulate）**：CureLine 的演示模式不移植。
- **回归锁**：`SoftActivation` 模块（产品身份常量 + 库产品表登记（常量/前缀/展示名与 native 查询一致）+ Setup 注入/幂等 + 付费即恢复纯函数 +
  设备码 `AGING-` 三段/同档恒定/与 `BuildDeviceCode` 关系式 + 未激活文案/错码空码中文原因/
  伪造 128 位码被验签拦下 + 脏 ini 不放行 + ClearActivation 回未激活 + 边沿事件防重入 +
  激活窗构造/限宽换行/错码不置成功位/空码提示 + 旧 API 反向锁）；隔离走
  `LicenseGate.StateIniPathOverride`/`RegRootOverride` 临时路径 + `KX_DEV_LICENSE=0`，
  finally 还原，不碰真实 `LicenseState.ini` 与 HKCU；激活窗只构造不 Show（错码调 handler 不断言弹窗）。
  旧 HJVision 口径 API（`Encrypt`/`RunHash`/`EnsureIniTemplate`/`VerifyActivationCode` 等）已彻底删除，
  回归有"旧API已删"反向锁防兼容分支复活。

## 报警提醒与联停解耦铁律（2.0.6 报警只提醒别联停；2.0.7 蜂鸣做成两个开关；2.0.9 蜂鸣器分成两路独立硬件）

- **三件事互相独立，禁止互相门控**：①要不要报警（判定）②要不要蜂鸣（提醒）
  ③要不要停机/联停（动作）。超温：`FanTempShutdownEnabled` 只管联停，默认 false；
  响不响另由 `FanTempAlarmBuzzerEnabled`（2.0.7，默认 true=历史现状）+ `FanTempAlarmLimitC>0`
  + `FanBuzzerDoPoint>0` 决定，联停关着照响、蜂鸣关了只记日志。
  真空：`VacuumAlarmBuzzerEnabled`（默认 true）只管响不响，报警本身照旧只退故障那一台，
  **绝不联停整线**（其他 71 台继续老化）。两路开关各管各的源、**各走各的蜂鸣器**
  （2.0.9：超温/真空不再共用同一个 DO 点）。
- **两路蜂鸣器互不合并，禁止合写判定**：超温路走 `FanBuzzerDoPoint/FanBuzzerMode`，
  真空路走 `VacuumBuzzerDoPoint/VacuumBuzzerMode`（真空点位缺省 0=未接，只记
  一次性"未接"提示不响；接线后在系统设置选点位即响）。判定唯一口是
  `AgingSequencer.ShouldFanBuzzerAlarm(温度, 上限, 超温开关, 全关)` /
  `ShouldVacuumBuzzerAlarm(真空报警在, 真空开关, 全关)`（合并判定的
  `ShouldAlarmBuzzer` 已废除，不许任何"两路合一"的判定复活）。
  两路执行驱动完全同构：`MainForm` 私有嵌套类 `AlarmBuzzerChannel` 一个类承载
  （边沿锁/方式轮转/Pulse 定长/未连接重试/收尾），`_fanBuzzer`/`_vacuumBuzzer`
  两份实例，**新增第三路照抄此模式加第三份实例，不许改写成循环列表共享边沿**。
  两路各自启停：先解除的那一路先停，不许"等另一路"（合并时代"两路都解除才停"
  的口径随之作废）。同套收纳的纯函数 `ValidateBuzzerPointsCollision` 拦两路
  配同一点（互踢：先响的一路会被另一路的关断动作压掉），保存即拦。
  真空源由 `DeviceManager.OnVacuumAlarm` / `OnAlarmCleared` 维护，主界面
  `_vacuumAlarmStations` 按台登记；只报真空类（压力越限/建立超时/失压保持运行），
  DI/失联/自定义规则不走本事件。`MuteAllAlarms` 是最高级静默，两路一起压住。
- **温度未知不许静默**：超温蜂鸣功能已启用（蜂鸣开关 + 风机启用 + 上限>0）但本轮读不到有效温度
  （离线/NaN）时，`ShouldHoldAlarmBuzzer` 让超温蜂鸣器保持现状（在响继续响、没响不开新的），
  等读数恢复再按真实温度决定；否则探头一坏报警就静音。真空路瞬时判定无温度依赖，
  不走保持。
  **蜂鸣开关关掉后不进入保持**（2.0.7）：超温路整体不参与蜂鸣，"看不见温度"与它无关，立即收尾。
- **报警未复位保持送风**：`UpdateFanLifecycle` 的判定唯一口是
  `ShouldKeepFanRunning(anyTesting, anyAlarm)`＝在测 **或** 有未复位报警。
  报警台退出测试后即使已是最后一台，送风机也继续运行（炉子还在发热，停风会把
  单台故障扩大成过温事故），人工复位/急停后才停。**急停例外**：急停按钮本来就要停风机。
  **`_lastAlarmStates` 只许在"测试中的台"失联时置位**（2.0.6 血泪）：它既是报警边沿锁，
  又被当作"未复位报警"现状读；空闲台失联没有任何报警/断电动作，置了会永久残留
  （通讯恢复只清失败计数、不清该锁）——风机被误判有报警而长转，且该台下一次失联边沿被吞。
  空闲台失联只累计失败次数，在线台数照实反映（回归 E26d 锁死）。
- **解除事件的清账点必须齐**：启动（清旧报警）、停止、复位、急停、到时完成
  五条路径都要发 `OnAlarmCleared` 并按台清 `_lossNoted`；漏一条就是"报警早解除了，
  蜂鸣器还在响"。新增停机/完成路径先对照这张清单。
- **新增配置项仍按五处同步**（DeviceConfig/App.config/MainForm/SettingsForm 的
  `_boolKeys`+`ValidateValue`/`PolicyKeys`+`PolicyGraph`）；两路蜂鸣开关与两路
  方式**不进预置** `GovernedKeys/Values`——蜂鸣器接没接、响不响是现场硬件事实，
  超温/真空听不听各自独立，预置无权替现场决定。两路**点位**（DoPoint）不进
  `PolicyKeys`（本机接线事实跟机器 exe.config），两路**方式**（Mode）进
  `PolicyKeys` 跟项目走。

## 全局健壮性铁律（V1.84 大扫荡沉淀，涉及落盘/路径/解析/账号/自绘一律先读）

- **运行时 json 一律 `AtomicFile.WriteAllText`（临时文件+改名），禁止裸 `File.WriteAllText`**：
  写半截断电=下次启动 Load 吞异常回空（配方被清空/策略全回缺省按错误工艺跑）。已统一：快照/配方/
  策略/工位缓存/用户/记住密码。新增持久化类文件先想原子写。
  （2.2.0：激活文件 `MainSetting\LicenseState.ini` 由 Kaleidoscope 原生核走 kernel32 INI API 读写，不进 AtomicFile。）
- **运行时文件路径一律 `BaseDirectory` 绝对路径**（除非确为相对=产品 cwd 恒定）：快照/MES 缓存以前
  裸文件名跟 CWD 走，快捷方式起始位置一变写散、重启找不到=整批任务静默丢失。测试隔离走 `BaseDirOverride`
  静态测试缝（finally 复位），不要靠切 cwd 自欺。
- **规则表达式解析三防护**：名称/表达式/持续秒用 `|` 分隔但**表达式内允许 `||`**（`ParseRuleList`
  枚举切分点取首个全合法组合）；保存/校验走**严格变量模式**（`TryParse(…, strictVars:true)`，未知变量
  当场拦，别让死规则过了保存运行时恒 false）；解析加**长度/嵌套上限**（防 5000 层括号 StackOverflow
  不可捕获直接杀进程）。
- **路径穿越防御只认一个名单**：`ProjectProfile.IsValidProfileName` 是 Create/Delete/Switch/ActiveProfile
  唯一口径；Delete/Switch 同样先验名（不能只拦 Create）。新建项目原子化 + 写哨兵，ListProfiles 过滤野目录。
- **热更/数组/跨度三坑**：按 `TotalBarometers` 定长数组，热更改工位数必须走
  `DeviceManager.RebuildStationArrays()`（数组+`RuleEngine.Resize`+采集间隔一起）；IO 写失败一律
  **先写后清**（清了状态写失败=软硬分叉，UI 弹框明示；完成/复位/急停/放弃恢复四路径同口径：
  判定侧只举旗不动状态，变迁落在 IO 成功之后，写失败保持原态记事件可重试，
  急停失败快照不删）；时钟类作差（重连节流/计时）负跨度钳零，
  防时钟拨慢饿死。
- **状态清单一律十倍自检**：新加按工位的逐台状态数组，检查"启动定格/停止/复位/急停/完成/报警/热更重建"
  七处清理点是否都清了（V1.84 清 `_sessionSkipVacuum` 就是自查捞出来的）；删死数组前全仓扫 6 处读写。
- **账号/列表对外只吐副本**：`UserManager.CurrentUser`/`GetAccounts`/`LoginResult.User` 一律 Clone，
  防拿引用强转改密码绕过哈希/校验；内部写操作按值定位内部对象（`FindInternal`）。记住密码用
  MesCrypto DPAPI（禁 Base64）。
- **后台即时写失败必须留痕**：写阈值/启动/停止/急停/报警下发失败，除 UI 弹框明示外记一条事件
  （CSV/LOG），追溯链不能无声断裂。
- **自绘控件销毁放 GDI**：WorkstationGridView 的 6 个缓存画笔/画刷在 `Designer.Dispose` 释放
  （光靠 RebuildThemeBrushes 覆盖只堵了换主题，堵不住控件销毁泄漏）。
- **启动路径耗时操作禁上 UI 线程（V1.100 血泪）**：WMI 搜索/全量 72 台首轮采集可达分钟级，
  上 UI 即卡死全部 `BeginInvoke` 状态刷新（现场实锤：扫码枪 WMI 卡 UI 近 2 分钟，
  气压表/送风机状态等扫码枪那句 LOG 才更新）。三件套：耗时放线程池（只锁对象与状态，
  搜索本身不持锁）＋各设备启动并行（扫码枪先行、`Start` 先报连接事件后采首轮）＋
  串行排队（扫码枪等首轮）一律拆掉。回归锁"连接事件先于首批数据"（旧序反向必红）。
- **心跳/轮询日志只记边沿（V1.100）**：连上/断开各一行，中间过程静默；调试明细默认关闭
  （`ScannerDebugLog` 发货值曾误开，每 3 秒一条刷屏），开了也只在"端口快照变化"时记一行。
  复查先问"稳态每周期打是不是同一句话"，是就收成边沿。

## 复查补齐铁律（V1.84.1，大扫荡提交后逐文件复查沉淀）

- **缓存必须带"脏读指纹"**：路径键缓存只比路径=手改文件读脏。指纹=路径+长度+写时间
  （`ProjectPolicyStore.StampCache/CacheStillFresh`），Save 后刷新；手改即生效是老行为，缓存不能丢。
- **原子写用 `File.Replace` 不用"删+搬"**：删搬窗口读方靠重试兜，崩溃恰在窗内仍读空；
  同目录=同卷无跨卷坑；崩溃残留 tmp 顺手清（`AtomicFile` 唯一口）。
- **递归防护数"真递归"**：平坦路过不消耗预算（规则解析器：括号分支+一元符分支才计数，
  ParseOr 本体不计）；只盖一半的防护不如不写——复查要问"另一条递归路呢"
  （平坦长链求值左斜树同样栈溢出，节点总数另计预算，`MaxNodeCount`）。
- **守卫收敛唯一入口**：5 处 popup 回写守卫收成 `TryWritePopupCell`（守卫不过直接 return，
  连 `LayoutSections` 都别碰）；散写 5 份=改 1 漏 4 的温床。
- **纯函数约定无例外**：判定逻辑（破空阀碰撞）直接写 UI 层=单测够不着，必须搬进
  `AgingSequencer` 纯函数 + 用例（V1.67 约定，复查也要执行）。
- **Mock 不替装配层做使能决策**：显式注入优先于开关（如 MockFan＋禁用配置照连，
  开关只在 DeviceManager 装配传 null 时生效）；Mock 只拦 null 配置。
  加限制前先问"生产里这个组合到得了这里吗"，否则替身越俎打断正常用例。
- **急停记账与抛异常分开**：风机停失败→快照 Clear + 急停事件照做，然后原堆栈重抛
  （`ExceptionDispatchInfo`，`throw ex` 抹堆栈）；"没停掉"看得见，"已停"不留尾巴。
- **热更清状态带上静态信息**：`RebuildStationArrays` 清数组/缓存时 `_stationInfo` 同步清
  （持 `_stationInfoLock`，不与 `_stateLock` 嵌套；加锁前全仓核查反向持锁顺序）。
- **用例假绿四查**：①反射探针先验"探针本身有效"（`Disposed` 是事件不是属性、`nativeBrush`
  在基类、`??true` 恒绿）；②存在性断言改前后差值（旧运行残留行即绿）；③新修逻辑无用例=
  没修（DeviceManager 行为 tests 进 `DeviceManagerSweep` 模块，Fake 注入+短数组+反射）；
  ④差值 marker 必须互斥（失败行文案含成功子串即双计假红，定 marker 先拿失败行全文做子串检查）。
- **文案方向错也是 bug**："多于 64 列"写成"≤64列"、注释称"含容差"实际严格——复查要把
  注释/报错文案当代码读；缺省值两处手抄即分叉，收敛唯一工厂（`DefaultRcCurrentValue`）。
- **用例防挂起（2.0.0 血泪：等人的用例就是坏用例）**：用例里禁裸调一切会弹模态框的方法
  （工艺策略窗 `SelectNode`/`SelectEdge`/切预置/关窗，设置窗同理）——窗体一脏就弹"是/否/取消"，
  测试线程永远卡住等人点鼠标。切节点一律走测试 helper `SelectNodeNoHang`
 （先清脏再调，只读导航；要测脏提示本身走真窗手工）；
  新增这类用例必须带 helper 自锁（存在性＋置脏照切行为，现场删 helper 即编译错）。
  脏提示是生产行为不许为测试阉割，只许用例侧绕行。

## 部署诊断与混淆加固约定（V2.11.x 库统一加固链融合后）

- **发布包默认两层混淆 + 加固（`release/<版本>-obf/`，kaleidoscope V2.11.9 链）**：发版只走一键脚本
  `.opencode/skills/agingtest-regression/scripts/obfuscated_release.ps1 -KeyFile <完整性签名私钥>`
  （缺省 `tools\IntegrityKey\integrity-signing.key`（DPAPI、gitignore）或环境变量 `KX_SIGN_KEY_FILE`；
  与激活码私钥分离；私钥绝不入库/进包/进归档），前置强校验 `BuildWatermark.ReleaseLabel` 与
  `AssemblyFileVersion` 前三段一致、`Directory.Build.props` 的 header/公钥存在、ConfuserEx 工具在位。
  固定顺序：Release 构建 → `Tools/obfuscate-host.ps1`（Obfuscar 2.2.50 全量改名含 public + Unicode
  混淆名 + `HideStrings=true`，exe + `Kaleidoscope.Core.dll` + `Kaleidoscope.Security.dll` 3 模块同批）
  → `Tools/confuse-host.ps1`（**ConfuserEx 1.6.0 第二层**：anti tamper 方法体加密 + constants +
  ctrl flow + anti ildasm，不改名；工具在 `ThirdParty\kaleidoscope\Tools\ConfuserEx\Confuser.CLI.exe`，
  库 gitignore，可用 `-ConfuserExe` 指定）→ `build-native.ps1 -Configuration Release -ReleaseGuard
  -OutDir <conf目录> -IntegrityPubKeyB64 <公钥> -IntegrityHeader <header> -RequireIntegrityVersion`
  → `harden-release.ps1 -TargetDir <包目录> -Files ... -KeyFile ... -SkipNative -AllowRenamedPublicApi
  -Header <header> -PubKeyB64 <公钥> -Version <ReleaseLabel>`（生成并复核 `integrity.dat`：首行 header、
  `VERSION <ReleaseLabel>`、包顶层全部 dll/exe 含 ReleaseGuard `KxSecurityNative.dll`；**`exe.config`
  不进清单**——现场要改连接参数；`Mapping.log`/`confuser.log`/`integrity-pubkey.txt` 只进归档绝不进包）。
  两端强断言：native 构建头 `kx_integrity_build.h` 的 header/公钥 == 项目配置；`integrity.dat` 首行
  == header 且 `make-integrity -Verify` 带 `-Header/-PubKeyB64/-Version` 复核通过。
  产物三件验收缺一不可：产物验收（JIT 全量探针 `BAD_METHODS=0` + 行为验收含 **B9 托管 IntegrityGuard
  验签通过** + guard 自校验正负向/设备码/`G12/G13` 放行票据）、真机冒烟（正常包 + **Mock 数据包
  `UseMockCommunication=true`**，**且 Logs 出现"托管完整性校验未通过"即 FAIL**）、定稿
  `make-integrity -Verify` 复核。调试包用 `-DebugPackage`（不翻标记不混淆不加固、免私钥，仅联调用）。
- **混淆配置在 `AgingTestSystem/obfuscar.xml`**（4 个占位符 `%IN_PATH%`/`%OUT_PATH%`/`%LOG_FILE%`/
  `%FRAMEWORK_PATH%`，库脚本替换；不要写死路径）。保留契约：
  `SkipNamespace AgingTestSystem.Models` / `Kaleidoscope.Models`（JSON 存盘 + `DeviceConfig` 全属性
  `GetProperty` 反射）；非 Models 的 JSON DTO 用 `SkipType ... skipFields/skipProperties="true"`：
  `PolicyGraph+LayoutFile`（PolicyLayout.json）、`UserManager+RememberedLogin`、
  `MesReporter+MesItem`（MES 离线队列）、`StationCacheEntry`（StationSettings.json）；
  字符串反射点：`WorkstationGridView`（SkipType 保留 FullName + SkipMethod 保留 `SetDarkMode`，
  ThemeManager 按 FullName 判断并反射调用）、`CommunicationTestForm`（保留嵌套 `CircleButton` 名，
  ThemeManager 按 `EndsWith("CircleButton")` 跳过通用换肤）。新增模型类/JSON DTO/字面量反射点必须
  同步补 Skip 行（grep `GetProperty(|GetMethod(|GetField(` 全仓扫）；Obfuscar 2.2.50 的 `SkipType`
  只跳过类型名、不跳过成员名（JSON 字段类必须带 skip 属性），`SkipMethod` 三元素 `type="类型全名"
  name="成员名"` 分开写（`name="类型.成员"` 会被静默忽略）。第三方 dll 与 `KxSecurityNative.dll`
  不进 Module（断言通过后原样补拷）。完整性按项目注入的 header/公钥（`Directory.Build.props` →
  `KxIntegrityConfig` 生成源文件编译期内嵌）不写进 obfuscar.xml：它们随库一起被 Obfuscar 改名 +
  HideStrings/ConfuserEx constants 加密（明文消失清单已含 `IntegrityGuard` 与专属 header），
  混淆后 B9 实测验签通过。
- **日志正文不怕混淆，怕的是字符串反射**：AppLog/TestLog/Crash 记的是中文文案 + `ex.Message`，
  重命名不影响可读；`GetProperty/GetMethod/GetField` 传字面量的地方改名即静默失效——发版脚本的
  behavior 验收/真机 Mock 冒烟专门兜这类回归。
- **发版改 `BuildWatermark.ReleaseLabel`**（与 CHANGELOG 顶部小节同值，并同步改
  `AgingTestSystem\Properties\AssemblyInfo.cs` 的 `AssemblyFileVersion` 前三段，两者必须一致——
  发布链前置与构建产物两处强校验，且 native `-RequireIntegrityVersion` 会拿 `integrity.dat` 的
  `VERSION <ReleaseLabel>` 与 exe FileVersion 比对）：主窗构造首行水印 + 崩溃正文嵌同一份；
  `IsObfuscatedBuild` 只在打混淆包时临时翻 true（finally 还原；回归里有恒 false 锁，翻时同步改用例）。
  崩溃处理路径（`Program.cs` 两口 + `CrashLogWriter`）一律绝不抛异常，落盘失败只在弹框里如实写
  "写入失败请截图"。
- **发版链红线**：新增 ps1 必须带 UTF-8 BOM（PS5.1 无 BOM 解析中文直接 ParserError）；脚本里 XML
  属性读写走显式 DOM（`$_.value=` 适配器写法 `-File` 下抛错、交互式却正常）；顺序硬规矩
  Obfuscar → ConfuserEx → native → integrity（ConfuserEx 重写 IL，签名与哈希必须在它之后，否则
  清单哈希对不上）；`integrity.dat` 生成后受保护文件一个字节都不能再改（验收/冒烟只读，复核用
  `make-integrity.ps1 -Verify -Header ... -PubKeyB64 ... -Version ...`）；库脚本
  `obfuscate-host.ps1` / `confuse-host.ps1` 以子进程 `powershell -File` 调用（内部用 `exit` 返回）；
  `Obfuscar 2.2.50` 缺工具时库脚本自动下载缓存到 `ThirdParty/kaleidoscope/Tools/obfuscar/`；
  ConfuserEx 1.6.0 工具放 `ThirdParty/kaleidoscope/Tools/ConfuserEx/`（库 gitignore，不从网自动下）。
  发布包只含运行必需文件；`integrity-pubkey.txt`/`confuser.log`/`Mapping.log`/私钥/`*.key` 绝不进包。

## 构建与验证命令

```powershell
# 构建（若提示找不到 MSBuild，先定位：Get-ChildItem 'C:\Program Files*\Microsoft Visual Studio' -Recurse -Filter MSBuild.exe | Select -First 1）
& "D:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\MSBuild.exe" AgingTestSystem/AgingTestSystem.csproj /p:Configuration=Debug /p:Platform=AnyCPU /t:Build /nologo /v:m
```

- 构建成功标准：输出 `AgingTestSystem -> ...\bin\Debug\烧屏测试控制中心.exe` 且无 error。
- **首次克隆后先拉子模块**：`git submodule update --init --recursive`（授权/通用库 `ThirdParty/kaleidoscope`）；
  native 授权核 `KxSecurityNative.dll`（x64）源码与构建脚本由库统一维护
  （`ThirdParty/kaleidoscope/native/KxSecurityNative/` + `Tools/build-native.ps1`）；宿主 csproj 的
  `BuildNativeSecurity` 目标在 `BeforeTargets="BeforeBuild"` 自动调用库脚本按 `$(Configuration)`
  编译并拷到输出目录（需要 VS C++ 工具链；库 `bin/`/`obj/` 被库 gitignore；同时传
  `-IntegrityHeader/-IntegrityPubKeyB64` 让 plain native 也嵌本项目专属 header/公钥）。
  **发布链另需**：`tools\IntegrityKey\integrity-signing.key`（完整性签名私钥，DPAPI、gitignore，
  首次/换机按 `tools\IntegrityKey\README.md` 用 `IntegritySigner keygen` 生成；公钥
  `integrity-pubkey.txt` 已入库）与 `ThirdParty\kaleidoscope\Tools\ConfuserEx\Confuser.CLI.exe`
  （ConfuserEx 1.6.0，gitignore）；发布链由 `obfuscated_release.ps1` 调库脚本编 ReleaseGuard 版
  native、ConfuserEx 第二层并签 `integrity.dat`。
- **新增 .cs 文件必须手工在 csproj 登记**（老式项目无通配，漏登记报 CS0246）：
  在 `<Compile Include="...">` 段按目录加一行（纯代码窗体加 `<SubType>Form</SubType>` 即可，
  无需 Designer/resx）。V1.67 实锤：5 个新文件漏登记编译全红。
- **最终测试验证手段（V1.58.23 起）**：一键跑 `powershell -ExecutionPolicy Bypass -File .opencode\skills\agingtest-regression\scripts\build_and_test.ps1`，  自动完成"构建 → 真机冒烟（exe 启动存活）→ 全量回归用例（2692 断言，48 模块，覆盖 PasswordHasher/UserManager/配置归一化/IO 映射/配方存储/双日志器/面板布局锚定联动/工艺策略/项目档案/MES映射上报/规则表达式/工艺策略窗/编排扩展场景/软件授权（Kaleidoscope 授权核）等核心逻辑类）"。也可单独跑同目录 `smoke_test.ps1`（只冒烟）/ `run_unit_tests.ps1`（只回归）。退出码 0 = 全绿。
- **界面像素级 bug（竖线/横线/颜色/叠色/裁剪/滚动条）**：调用全局技能 `winforms-ui-debug`——编译独立 harness 直接 new 目标窗体（指哪打哪，绕过登录/主流程），用反射探私有字段 + PrintWindow 截图 + 像素扫描定位根因并验证修复。含可复用的 csc 编译命令、坐标映射、色值字典与踩坑清单。
- **调试完自动沉淀技能**：每次用 `winforms-ui-debug` 排查成功（尤其是"一次性改对"的高光案例）后，**主动把可复用的新套路/新踩坑/新型探针代码回写到全局技能 `winforms-ui-debug` 的 SKILL.md**（新增/补充小节、追加踩坑条目），不用等用户提醒。价值标准：换个人靠这份 skill 能更快解决同类问题。
- 改构建输出（csproj 路径/bin 目录/主 exe 名）时，同步改全局技能 `winforms-ui-debug` 附录 A 的 AgingTestSystem 行（防开工查表拿到旧值）。

## 回归测试与用例沉淀铁律（V1.58.23 起，勿等用户提醒）

**V1.59 补充（业务编排可测性约定）**：老化时序的"判定类"逻辑（该不该上电/该不该完成/真空建立是否超时）
一律写成 `AgingSequencer` 纯函数并同步边界用例；DeviceManager 只做"调用决策 + IO + 日志"。
**采集缓存跨周期标记必须主动延续**（Completed/LastTestResult 每轮会被新数据覆盖，CollectData
else 分支已做叠加——改采集/状态显示时勿破坏此机制）。断电恢复策略=整台重测（评审结论），快照参数定格于启动时刻。

项目专属测试验证技能为 `.opencode/skills/agingtest-regression/`（SKILL.md 含用法、覆盖范围表、加用例步骤与踩坑清单；用例源码在 `tests/TestRunner.cs`，脚本在 `scripts/`）。以下三条为强制约定：

1. **改完代码必须验证（V1.72.4 分级回归）**：日常小改跑
   `build_and_test.ps1 -Affected`（按 git 改动自动算模块子集，只测影响面；
   交互模块已含在映射里，如改 CSV 格式会连带全部 DeviceManager*）；
    大重构/发布前/改骨架（csproj/Interfaces/用例自身/scripts）跑全量
    `build_and_test.ps1`（默认）；映射不到的新文件自动兜底全量。
    纯用例改动（只碰 tests 三份用例源码）走 TESTONLY：按 diff 反查命中模块只跑子集、
    产品未变跳过冒烟，碰公共脚手架/超 3 个模块仍兜底全量。
   **新增产品 .cs 文件必须在 `get_affected_modules.ps1` 的 `$Map` 登记**，
   否则每次改它都付全量代价。
2. **修 bug 必补用例**：每修复一个 bug，先在 `TestRunner.cs` 对应模块加一条能复现该 bug 的 `Check` 用例（红→修产品代码→绿），防止回归；新增功能同理补正向+边界用例。
3. **新用例/新冒烟必须回流 skill**：凡是本次工作中新写的测试用例、冒烟步骤、验证脚本，一律直接写进 `agingtest-regression` 的 tests/scripts 目录并在 SKILL.md 补记覆盖点；**禁止散落在临时目录或只留在对话里**。新踩的坑追加进 SKILL.md 踩坑清单。全部完成后重跑全绿才算收尾。

## 文档同步（每次任务完成必做，逐条核对，**不等用户提醒**）

- **交付前主动全量排查，禁止"只改用户点名的那份文档"**：改完代码后必须自己过一遍下面全部文档，
  逐份判断是否需要同步；并用 `rg` 全仓扫描被删/被改的功能名、控件名、按钮文字等关键词，
  确认无残留引用（合法语境除外，如 CHANGELOG 历史条目按惯例不回改、确认框流程文案）：
  - `CHANGELOG.md`（新增/更新当前版本小节）
  - `README.md`（目录结构、业务流、操作入口、构建方式）
   - `docs/通讯接入.md`（寄存器/协议/串口参数/IO 映射/业务流程时序/测试入口）
  - 代码头部注释与 ASCII 布局图（界面文件）、方法 XML 注释
- **`CHANGELOG.md`**：功能/修复完成后必须在顶部新增或更新当前版本小节，写明"改动范围、为什么这么改、优化点"三部分（参考既有 V1.xx 小节格式）。改动再小也要记，防止现场追溯不到。
- **`README.md`**：若改动了目录结构、新增/删除文件、核心业务流、构建方式，同步更新对应章节（如"目录结构表"、`WorkstationGridView` 等条目），保持与实际代码一致。
- **`docs/通讯接入.md`**：寄存器/寄存器地址/Modbus 协议/串口参数/IO 映射等通讯类改动，必须同步到该文档，并写明对应版本号。
- **`AGENTS.md` 自身**：若本次工作中发现了新的约定、红线、套路（如"界面注释要画 ASCII 图"、"坐标要外部化到配置"），立刻沉淀进本文件，让下次任务自动遵守。
- **代码注释**：改动处的代码注释精简但把话说全（做什么 + 为什么 + 怎么改，小白能看懂；
  禁版本流水账，见铁律 5），样式参考 `WorkstationGridView.cs` / `RecipeManagerForm.cs`；新文件/新方法尤其要写清头部说明。
- 注释里的中文请保持 UTF-8，写完后自查编码：`[IO.File]::ReadAllText(path, UTF8).Contains("预期中文")` 能命中。
- **提交前自检**：`git status` + `git diff` 确认改动范围与文档同步都完成后再交付；用户不要求 commit 时只留工作区改动即可。
- **commit message 必须无 BOM（V2.0.1 血泪）**：PowerShell 5.1 的 `Out-File -Encoding utf8` / `Set-Content -Encoding utf8`
  会**自动加 BOM**，写出来的提交信息开头多 3 个隐形字节（`EF BB BF`）—— `git log` 里显示成"标题前有个怪字符"，
  页面/脚本取标题会带上垃圾前缀。**正确写法**：先 `[IO.File]::WriteAllText($path, $msg, (New-Object Text.UTF8Encoding($false)))`
  写临时文件，再 `git commit -F $path`；禁 `Out-File -Encoding utf8`。
  **自查**：`git cat-file commit <hash>` 取原始字节，看 `message` 段（`\n\n` 之后）首 3 字节是否 `EF BB BF`。
  注意**不能用 PowerShell 管道判 BOM**（`git log | Out-String` 会把字节解码成字符、BOM 被吞或变形，结论不可信）——
  必须走 `cmd /c "git cat-file commit <hash> > out.bin"` 的字节重定向，或 `git cat-file --batch` 一次性导出后二进制解析。
  已发生的脏历史用 `git commit-tree` 重建受影响提交（tree/作者/时间戳原样保留，只换 message）再 force push：
  **内容零变化**（重写前后 `tree` 相同、`git diff` 为空），改写范围只波及"被改的那条 + 其后代"。
