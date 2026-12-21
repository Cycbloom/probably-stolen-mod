# 构建与发布

Windows 环境需要游戏 Managed DLL、.NET Framework 4.7.2 引用程序集及系统 csc。运行游戏扫描器推荐 PowerShell 7。绘制底图时另需 Python/Pillow；普通构建直接复制已提交的 PNG。

```powershell
./build.ps1 -Check
./build.ps1 -GameRoot 'D:/Steam/steamapps/common/Probably Stolen' -Check -Install
```

源码自动收集自 src/**/*.cs，测试不会编进 Mod。编译先写 obj/release，规则检查成功后才更新 dist；部署前检查游戏已关闭。发布内容为 DLL、清单、LICENSE、Localization 中全部 CSV 与 Textures/Paper（源码素材目录为 Paper）。构建、安装和工坊准备均从源码语言目录发现文件，防止新增语言漏装；当前为 de/en/es/fr/it/ja/ko/pl/ptBR/ru/zh，每种 407 条。ModLoader.LoadTextures 先检查 Textures 目录，再从其中的 Paper 子目录载入，不能把 Paper 直接放在模组根目录。构建输出版本、Git 提交和 DLL SHA-256；程序集 FileVersion/InformationalVersion 来自清单与提交，程序集绑定版本继续保持原来的 0.0.0.0。

语言 CSV 使用 UTF-8、无表头，每条词条一个物理行、值加双引号，换行写为字面 `\n`；原生加载器不支持标准 CSV 的真实多行字段。所有附带语言与英语键名及占位符一致，西语还检查拼接片段的前后空白。语言接入与署名记录见 [西班牙语本地化记录](SPANISH-LOCALIZATION.md)。

`-Check` 用目标游戏的 ModScanner 扫描打包后的 DLL。也可用 `./tools/verify.ps1 -Scan` 单独扫描已有的 `dist`。检查工具从目标游戏的 Managed 目录初始化扫描器的程序集引用列表。拒绝项和能力请求必须为零，待生效的扫描结果会以警告列出。

## 提交与版本

- 用户要求：每次完成 MOD 修改并通过适用检查后，自动完成本地 Git 提交，并在汇报中提供提交号。只暂存当前任务的改动；原有无关改动和构建产物保留在提交之外。
- 用户要求：提交后默认自动部署到本地游戏目录，除非本次明确不要部署或游戏仍在运行等实际阻碍；不自动关闭游戏，不反复询问部署许可。远端推送和工坊上传仍按相应指令执行。
- 首行格式 `<版本> <类型>: <主题>`，类型 feat/fix/tune/docs/build；正文写原因、影响范围和验证。
- 每次发布递增 manifest.xml 的 ModVersion；同版的整理与修复可分多次提交。
- 先运行构建和检查，再提交，在最后一个发布提交打 vX.Y.Z 标签。以该提交重新构建，保证 DLL 的提交标识对应发布提交。
- 关闭游戏后部署。首次重启后到 Mod 管理确认版本；若加载器提示本地文件更新，按它的正常流程处理。
- 当前玩法写 README，变更写 CHANGELOG，调查与旧记录放 docs。历史快照不当作当前规则来源。

## 可选地面扩展

原生配置 `ground_enabled` 默认 `false`，归入 `dgm_settings_section_ground`，使用原生布尔控件并标记 `RequiresRestart`。旧配置没有新键时保持关闭，不从已有宽高推断开启；`ground_width` / `ground_height` / `ground_align` 的既有值和尺寸预设均保留，预设不会自动打开扩展开关。此布尔控件由原生设置界面处理，不接入自定义滑条预览。

`GroundExpand.Apply` 与 `Relayout` 是统一入口，先判断模组启用及显式地面开关，再进入操作 Unity 对象的函数。`Relayout` 还要求当前 `EmporiumEntry` 是本模组实际完成扩展时记录的对象，焚化炉联动不再绕过归属判断。`SetupAfterhourInv` 仍清理本模组内存状态；拾荒作用域和溢出通知不依赖地面开关，保持独立。

关闭或改小尺寸时不在运行中的地面上强制缩形、重建或移动物品。设置界面明确要求应用后重启，由原生重新创建地面；第一次升级也需要重启以加载新 DLL。本修复不改 `localScale` 或鼠标到网格的坐标换算，不将默认关闭等同于修复任意第三方缩放。目标是关闭后不再干预对方的地面布局。

## 地面窗口布局兼容

已核对本机工坊条目 3835141019 的 1.4.4 程序集：模组/Harmony ID 均为 `local.container.window.scale`，地面配置键为 `scale_scavenging_ground`，由原生 ModConfig 注册。其 `WindowScale.PositionGround` 维护地面锚点和缩放偏移，`Patches.GroundLayoutUpdated` 在 EmporiumEntry.Validate 后恢复位置，`Mod.Attach` 在窗口显示时接入组件并重施缩放。它也提供物品拖动预览中心、真实物品布局及跨窗口缩放修正；本模组不复制或叠加这些坐标补丁。

工坊 3842791640「改造权：容器 UI」1.0.0（`eotn_container_window_resize`）通过 `view.shop_panel_drag`（默认开启）控制嵌入式窗口的标题栏拖动。其 `EmbeddedWindowMove.Tick` 在拖动时写入位置，原版每帧调用 `Validate(false)`，即使画布未变也会执行本模组的后置补丁。因此显示及刷新时均需让位，避免松手后位置被重置。

`GroundLayoutBridge.ControlsGround` 先检查官方 `IsModRunning`，仅运行时通过 `GetConfig(...).Get(...)` 读取对方当前布尔项，只使用原生配置对象，不自行读写配置文件、不改变对方设置，也不直接调用对方私有类型。没有运行时不查配置；所有运行中的控制器都关闭相应选项时返回本模组布局；缺键、类型变化和查询异常时保守让位并限次警告，每次重查以兼容晚注册和设置变化。Setup/停用时清理诊断状态。

仅在本模组接管过的地面、且地面开关开启时进行上述协商；交给对方后跳过整个 Relayout，包括对齐和炉体避让，避免覆盖拖动位置或再次套用基于未缩放尺寸的坐标。Apply 仍可用原生 SetShape 增加格子，重复 Show 对同一已接管对象不再次扩展。Show/Validate postfix 使用 HarmonyAfter 声明 Container Window Scale 的 ID；对方未安装时该声明不形成依赖。

## 核废料委托与清运

原版核废料客人对话不安装补丁；NuclearWasteAcceptedPatch 比较 TakeNuclearWaste 前后的柜台核废料，实际有新增才记录 nuclear_waste_note_pending 并调用原生 CreateHandnote 投递。纸条正文直接从本地化读取，以企业废料处理负责人的口吻说明毒性和搬运事项，末尾提醒垃圾场好感后果，不读取或显示难度与扣点数。使用 MilestoneDelivery 的放置/回滚流程；失败保留记录，ModLifecycle 随启停订阅/取消 OnShutterOpenedLate 重试，收款和桶数完全由原版决定。

HandnoteUIManager.OpenPanel 的原生实现不读取 HANDNOTE_FONT，不能靠 CreateHandnote 的末参修正阅读字体。NuclearWasteNoteFont 仅在读取本模组清运须知时，将共享阅读窗口三段文字改为 FontLoader 自带的 simplifiedChineseFont / notoSans_Normal，不修改字体资源；匹配当前本地化标题和旧纸条已序列化的中英文标题。打开前、关闭后及停用时恢复保存的原字体与材质，不重写旧纸条内容，也不影响其它原生纸条。语言切换后重新打开纸条会重新选择正文语言对应的字体。

只拦截 Ground 的 TransferAfterhourToInv(true)，其它地点传 false 不结算；不为 PlayerStore.ClearTrash 安装补丁，店内装箱清运不扣声望。Disposed 入口也仅接受 ground 来源，非垃圾场来源不会扣分或发出扣分通知。正常完成后的 postfix 比较 Ground 核废料库存图快照，引用去重、按单位数做差，包含留在地面上的容器后代，不为普通移动或全局 GameItem.Destroy 安装补丁。异常只记警告，不打断原版委托或清运；未清走的物品不扣。未追溯历史清运，新版在垃圾场实际清运已有桶时也适用。

Reputation.Remove 使用原生 reputationLossMultiplier，基础每桶 100 累计价值（1 点），倍率只乘一次，按现有整数累计价值精度取整，最低为零。先记录 rep_region_peak，再写 rep_total_value，原生写失败不更新缓存或报告成功。Region.Unlocked 使用当前值与已保护门槛的较高者，仅保护区域开放；其它奖励读当前 Points。加载、换档和停用同步处理缓存，不改变原版派系列表或 nuclearWasteDumped 剧情计数。随正常存档保存，不单独强制保存可能与物品状态不一致的快照。

## 日志

统一通过 `ModLogger.Info`、`Warning`、`Error` 调用官方 `ModLog`，新代码不要直接调用 `Debug.Log*` 或自行添加 `[DumpingGroundMap]` 前缀。正式前缀来自清单的 `<Name>`；地面 `[DGM-GROUND]`、场景 `[DGM-ART]`、设置 `[DGM-SLIDER]` 等现有分类标记保留，方便沿用筛选方式。

加载器先执行 Harmony.PatchAll，再执行 Core.Init，因此 TargetMethod 中的早期日志使用持久 ID `local.dumping_ground_map`；Core.Init 首先传入真实清单，之后使用正式显示名。无需等待贴图或本地化加载，日志也不通过玩家语言 CSV 翻译。

性能日志继续使用设置里的 `perf_log` 开关，默认关闭；调用点应先检查 `PerfLog.Enabled`，再构造消息或计时，避免关闭时仍产生性能开销。开启后输出到同一个 ModLog，并带 `[perf]` 分类。

## 资源加载完成检查

静态掉落数据另见 [JSON 掉落表维护与加载](LOOT-TABLES.md)：修改 `LootTables/regions.json`，构建时生成后备数据；原生 `OnLootTablesLoaded` 后读取最终注册表快照。该事件与贴图/本地化的资源通知分开处理。

`ModLifecycle` 随启停订阅/取消 `ModHook.OnModAssetsLoaded`，回调交给 `AssetDiagnostics.OnLoaded`。此通知晚于 `Init/OnEnable`，加载器已经完成贴图、声音与本地化加载；回调过滤当前模组 ID 和启用状态，不访问存档、场景或游戏 UI。

检查使用 `LoadedMod.PaperSprites` 与 `Localization` 的内存快照，覆盖四张地图素材及八区背景、中英文语言表缺失/为空、空文本，以及双向键名差异。空的精灵图引用不算成功加载。附加语言不要求与中英文一致，当前也没有必需音频。此运行时检查不替代构建时的词条/占位符和文件哈希校验；它不枚举所有编译代码引用的词条。

结果统一输出为 `[assets]` 日志：按问题种类汇总数量、排序并最多列 5 个示例，最后列出成功载入的贴图数、中英西词条数、完整已载入语言列表及各自条数和警告条数。发现缺失仅警告，不中断启动、不改写已加载资源；现有地图和语言回退逻辑继续负责显示。

## 原版音效反馈

`SoundFeedback` 只复用游戏已有标识，不需要新增 `Sounds/` 文件或注册自定义音频。选区使用 `click_vintage`，区域解锁使用 `module_insert`，大奖使用 `scanner_activate`；这些标识均已在本机游戏程序集的原生调用中核对。通过 `AudioManager.Play` / `Play3` 播放，沿用游戏的音源、音量和暂停控制，不创建自己的 `AudioSource`。

选区只在有效选择变化后播音，打开地图、悬停、锁区和重复点击保持静默。解锁只从 `Reputation.Add` 取得当前存档加载后的增长前后点数，跨越一个或多个区域门槛时播一次；`Reload`、`SetPoints`、新档和调试队列不调用它。没有额外音效收据或存档迁移：读回旧档后再次真实解锁时可以重新提示。

大奖只在 `TryAwardJackpot` 实际生成至少一件物品、记录中奖后播音；生成失败不消耗本趟机会、不排新闻、不提示中奖，原生新闻入队失败仍保留次日兜底。大奖走音源 3，避免被外层拾荒的音源 2 碎屑音覆盖；同次发奖带来的区域解锁走主音源。确认进入/拾荒的现有按钮不额外叠加音效。

播放前检查 `Core.Enabled` 和 `AudioManager.Exists`，没有音频管理器时不创建它。播放失败只输出 `[sound]` 警告，不中断选区、声望和发奖；正常播放输出 `event=selection` / `region-unlocked` / `jackpot` 及声音标识。沿用游戏音量，无额外 MOD 音量设置。

## F9 只读调试按钮

按官方指南的开发工具约定，在游戏可执行文件旁创建空的 `dev.txt` 并重启；进入一局游戏后按 F9，在 Special 列查找：

- `DGM Check Assets`：重新检查最近一次本模组 `OnModAssetsLoaded` 通知中的对象，并输出 `[assets]` 日志。它检查当前内存字典，不重新扫描磁盘或热加载文件；改了贴图或 CSV 后仍需重启游戏。未收到通知时仅提示 `not ready`。
- `DGM Dump State`：输出 `[debug] cached mod state`，包含资源通知是否已收到、整数声望、累计价值、当前区域 ID 和已解锁区域 ID。`assets_notified=True` 只表示收到过完成通知，资源有无缺失看 `[assets]` 警告。输出只反映本模组当前缓存，不重新读档、不保存、不发奖励，也不改变选区。

按 F8 查看日志，或查阅游戏 `Player.log`。按钮标签使用稳定的英文开发名称：注册发生在本地化资产载入之前，不依赖玩家语言。`DebugTools.Register` 防止重复注册，`Unregister` 只以本模组 ID 移除按钮；禁用同时释放资源引用，保留的回调在停用状态下直接返回。无开发工具的玩家不需要 `dev.txt`；此文件不随模组发布。

官方参考：[添加你自己的调试按钮](https://github.com/dragonpan2/probably-stolen-modding/blob/main/ModdingGuide.zh-CN.md#添加你自己的调试按钮)。本机游戏已核对 `AddDebugFunction` / `RemoveDebugFunctions` 的接口签名；实际 F9 显示仍需游戏内验证。

## 清单版本声明

`<GameVersions>` 按 `<Version>` 子元素逐条读取，每个版本单独一条。2026-11-28 对照官方指南和本机 `ModGameVersion.Check` / `NeedsWarning`、`ModUIManager.GameVersionColor`：支持点分版本前缀、末尾通配及闭区间；匹配为绿色，不匹配或无效条目为红色，1.0 之前的历史条目为灰色。不支持 `1.0+` 或 `1.0 - *` 等开放区间。没有任何匹配条目且存在不匹配/无效条目时显示警告；空列表及只有历史条目的列表不警告。版本提示不阻止模组加载，也不证明运行时兼容。

按作者要求，源码清单并列保留 `<Version>0.46D</Version>` 和 `<Version>1.0.0</Version>`：前者对应历史显示标记，后者覆盖 `1.0.0.x` 的全部修订，例如 `1.0.0.14`，便于玩家识别两个时期的版本标记。此次只补充清单声明，不修改运行时代码，也不将新增声明当作旧分支实测记录。该声明已用于本地测试，1.0.12 发布包继续保留；本次准备阶段不上传。

官方说明：[游戏版本](https://github.com/dragonpan2/probably-stolen-modding/blob/main/ModdingGuide.zh-CN.md#游戏版本)。若玩家仍报告版本警告，应结合其完整游戏版本、实际模组版本、警告原文和加载日志判断，不能仅归因于缺少 `0.46D`。

## 存档兼容

Core.Id 和 ScenarioId 是持久标识，移动文件时不改。声望仍使用 rep_total_value；大奖仍使用原有六个键。0.3.82 只给全局调试待办索引增加 dgm_debug_pending_run 和 dgm_debug_pending_slot，用来限定保存失败的重试归属。

主菜单明确设置的调试值仍表示「下一次加载/新开一局应用一次」。游戏内保存失败的待办只匹配原 runID 与槽位；加载其它档时保留该待办而不应用。禁用或换档会取消内存里的延迟保存对象。


0.3.83 新增当前存档键 scav_outing_day（受益日期），以及 scav_note_20_given / scav_note_40_given / scav_note_100_given（三张便签的独立收据）。原 scav_medal_given 保留作信物收据；已有信物不回收、不补发。原生服务行 ID 为 local.dumping_ground_map.scavenger_outing，只包含游戏自带 StoreService 字段，保存选择用原生存档机制。


## 声望来访代替便签（2026-11-28）

20/40/60 点分别使用 georgio_guide_20/40/60 收据，保持原 20 点编码格式与进度。每档仅在两个新地点中选一次，三档互不覆盖；地图、预览与搜索根据当前区域读取对应收据，取消搜索回滚同一档，离场仅结束已开始的帮助。80/100 不创建帮助收据。40/60/80/100 以独立工厂和 georgio_visit_<门槛>_done 记录完成；40/60 的完成判定还要求帮助已选择，让看过旧版剧情但未领帮助的档逐日补齐。统一调度每次开店至多一档，取客前置保持队首。旧开店便签钩子已移除，20/40 不再生成。100 点便签随信物在来访时交付，沿用 scav_note_100_given 及 scav_medal_given 独立判定缺失部分。

100 点信物与便签在 StoreClientMono.OnArrived 的当前蓝图确认为专属来访后才交付，沿用旧领取标记防重复，已领信物只补便签；满柜台整组回滚，不记完成，留待到访重试。实际放置仍走原生库存 API 和事务回滚，独立 CLR 测试隔离此 Unity 边界。完整台词与验收见 GEORGIO-STORY.md，新八语审阅及原始哈希见 LOCALIZATION-AUDIT-2026-11-28.md。

原生 PlayerStore 的存档不序列化当天 clientStack 或 currentClientInstance。营业中调用 SaveGame 会留下 storeState=OPEN、队列空的可重现坏状态。DeferredSave 入队和 Reputation.SaveNow 执行时通过 SaveTiming 仅允许 MORNING/CLOSED；OPEN 下只保留内存中的 modData，等游戏正常保存。不能用延后一帧代替阶段检查，也不能为掩盖此问题在读档时重新 GenerateClient，否则可能重复剧情和奖励。已有营业中存档需要选择可用的开店前或正常日终存档恢复。
