# 垃圾场拓展 · Steam创意工坊发布

作者为 Cycbloom。当前模组版本为 1.0.36，清单列出 1.0.* 和 0.46D。存档沿用模组 ID `local.dumping_ground_map`。

## 已准备的资料

1.0.36 更新原条目 3840982832。新增两个模组的兼容支持，修复部分物品难以拾取的问题。

1.0.30 更新原条目 3840982832。新增「取消拾荒者声望门槛」选项，位于「拾荒者声望与服务」，默认关闭。修复与 Better Cashier 同时使用时额外拾荒客姓名可能闪烁的问题。

1.0.28 更新原条目 3840982832。兼容「改造权：容器UI—滚动与缩放UI」。开启该模组的「允许拖动商店地面面板」后，拾荒和商店的地面面板可自由拖动，扩容格数保持不变。

1.0.27 更新原条目 3840982832。势力日志中，拾荒客声望现在紧跟原版势力列表，减少与其他模组新增声望栏的排序冲突。

1.0.26 更新原条目 3840982832，设置页分为六区，新增 11 项玩法设置和声望成本预览。11 种语言各 433 条。

1.0.25 更新原条目 3840982832，加入大奖次日降价开关。11 种语言各 415 条。

1.0.24 更新原条目 3840982832，在各区掉落告示牌末尾列出大奖和小奖候选，并说明小奖数量如何折算。11 种语言各 413 条。

1.0.23 更新原条目 3840982832，拾荒声望提高原版废旧机器灯牌的招客率，并新增默认关闭的拾荒声望曲线设置。11 种语言各 410 条。

1.0.20 更新原条目 3840982832，将三个区域的 80 声望贵重品与废旧机器进度接入同一掉落槽。11 种语言各 409 条。

1.0.16 更新原条目 3840982832，适配拾荒客更新。11 种语言各 408 条。

1.0.15 更新原条目 3840982832，加入拾荒声望获取速度设置。11 种语言各 407 条。

1.0.14 更新原条目 3840982832，拾荒声望封顶 200 点，读取旧档时修正超额点数。

1.0.13 更新原条目 3840982832，兼容 [匠作工坊：打包机](https://steamcommunity.com/sharedfiles/filedetails/?id=3844812991)。匠作工坊为可选安装。

1.0.12 包含 11 种语言，每种 405 条。保留 Senpai 的西班牙语贡献及主页致谢。发布准备记录见 [RELEASE-1.0.12.md](RELEASE-1.0.12.md)。

1.0.11 增加核废料委托交接纸条，仅垃圾场地面清运扣声望，店内装箱清运不扣。已解锁区域和已领取奖励保留，持续福利随当前声望变化，已付费同行保留。纸条改用原生正文字体，中文玩家文案统一称「垃圾场地面」。2026-11-22 作者确认文案与规则并授权发布；日志及实际核对边界见 `docs/TESTING.md`。

1.0.10 将地面扩展设为默认关闭的独立选项，旧版本升级保留尺寸偏好但不自动开启；接入 Container Window Scale 1.4.4 的地面布局协商。作者在 2026-11-21 确认本地试玩效果良好，验证依据及未逐项记录的操作见 `docs/TESTING.md`。

1.0.8 起内容包必须包含 `Localization/zh.csv`、`Localization/en.csv`。准备脚本会检查它们与源码中的词条一致，再复制进发布目录；只替换 DLL 不足以更新此版本。

1.0.9 起还必须包含 `LootTables/regions.json`；准备脚本校验、复制掉落表并核对构建副本。此版本新增原版音效反馈、空大奖修复、资源就绪诊断和 F9 开发工具。2026-11-18 作者已确认音效听感，日志核对到选区/大奖成功播放；完整验证范围见 `docs/TESTING.md`。

- `description.zh-CN.txt`和`description.en.txt`：扩展后的中文版、英文版介绍，可分别粘贴到工坊对应语言栏。
- `description.bilingual.txt`和`description.bbcode.txt`：中英合并归档，超过 Steam 单字段长度限制，不直接上传；发布时使用独立语言文件，均使用真实换行。`description-short.txt`保留为旧版简短备选。
- `title.zh-CN.txt`和`title.en.txt`：对应的中英文标题。
- `assets/preview.png`：以电子垃圾坡场景为底图，加入「垃圾场拓展」「分区拾荒 · 声望成长」和Cycbloom署名的封面，同时放进模组内容作为离线预览。
- `assets/preview.jpg`：小于1MB的上传封面，与PNG内容相同，仅做格式压缩。
- `assets/COVER-PROMPT-DRAFT.txt`：带标题封面的预留提示词。内置imagegen本次长时间未返回，按作者选择改用现有场景原画；此提示词不代表已生成成品。
- `assets/ART-SOURCES.md`：当前封面来源和导出记录。
- `assets/preview-titled.png`及`assets/COVER-PROMPT-TITLED.txt`：带标题封面的原图和内置imagegen编辑提示词。
- `PLAYER-README.txt`：随包的安装、版本、玩法和存档说明。
- `gallery/`：四张以作者实机截图制作的功能展示图，以及三张区域场景原画。上传文件与推荐顺序见`gallery/README.md`；可在工坊网页另行添加。
- `workshop.json`：已发布条目ID3840982832及标题、署名和更新说明，随源码提交。
- `upload.vdf`：生成的本机上传配置，不入库；优先沿用已保存ID，首次新建才使用ID0和隐藏可见性。
- `Upload-Workshop.cmd`：本机上传启动器，自动寻找PowerShell 7，仅为本次进程设置执行策略，解决未签名脚本无法启动的问题。
- `releases/`：按时间生成的独立发布目录，包含内容文件夹、手动安装ZIP和校验记录。
- `latest-release.txt`：最近准备的发布目录路径。

构建/规则检查和ModScanner通过不代表实机验证通过。本地实机已核对原生掉落表、资源/F9 回调及部分音效，范围与边界见 `docs/TESTING.md`。工坊订阅下载及使用工坊副本的表现需按对应安装路径核对。

## 重新准备发布包

在PowerShell 7中运行：

```powershell
Set-Location 'D:\Steam\steamapps\common\Probably Stolen\_moddev\DumpingGroundMap\workshop'
.\Prepare-Workshop.ps1
```

脚本构建并运行规则检查和扫描，按明确文件列表打包：本模组DLL、manifest、LICENSE、全部 11 种语言 CSV、掉落JSON、12张贴图、封面及玩家说明。不会把src、obj、.git、备份、个人配置、游戏DLL或旧根目录Paper带入上传目录。每次生成新目录，不清空旧发布包。记录每个内容文件的SHA-256。

## 已有条目的推荐发布方式

Steam客户端登录作者账号后，使用游戏自带Steamworks.NET接口上传，无需再次输入账号密码：

```powershell
.\Prepare-Workshop.ps1
.\Update-WorkshopMetadata.ps1 -Mode Publish
```

Publish先校验干净发布包的文件列表及SHA-256，再上传模组内容、封面、分类标签，以及分别设置为english和schinese的标题与介绍。两次提交都确认EResultOK后，从Steam禁用缓存读回两种语言，逐字核对文案与标签，并核对可见性未改变。每次发布前后的快照和回执保存在release的steam-client-receipt目录。不会启动游戏或修改本地安装。上传前检查当前账号确为该工坊条目的作者。

只查询，不写入：`.\Update-WorkshopMetadata.ps1 -Mode Query`。
只更新两种语言的标题、介绍和分类标签，不上传文件：`.\Update-WorkshopMetadata.ps1 -Mode Metadata`。

## 首次隐藏上传

SteamCMD官方工具的说明：[Valve SteamCMD](https://developer.valvesoftware.com/wiki/SteamCMD)。使用拥有游戏的Steam账号。在普通交互式终端执行，不把密码写进脚本或聊天：

在当前workshop文件夹中运行：

```powershell
.\Upload-Workshop.cmd -Account '你的Steam登录名'
```

也可以双击`Upload-Workshop.cmd`，随后输入Account（Steam登录名）。启动器优先使用PATH或标准安装位置中的PowerShell 7；本机未独立安装时使用Codex附带的PowerShell 7。`-ExecutionPolicy Bypass`只传给新启动的进程，不修改CurrentUser或LocalMachine设置，不需要管理员权限。如果Codex更新后内置路径变动，安装标准PowerShell 7或更新启动器路径即可。

仅检查启动与发布包、不登录和上传：

```powershell
.\Upload-Workshop.cmd -CheckOnly -Account '你的Steam登录名'
```

SteamCMD自行提示密码或Steam Guard验证。脚本会在上传前核对内容文件列表及哈希；不会自动启动游戏。上传后打开脚本打印的工坊链接，按Steam提示接受工坊协议，并查看上传日志确认内容提交成功。`upload.vdf`中有条目ID不等于这次内容一定上传成功。

新建条目默认隐藏；已有条目的更新不提交visibility字段，保留工坊网页当前的可见性。你确认内容后可在工坊网页设置公开。展示图片需在工坊网页单独添加，SteamCMD上传配置只指定封面。

自己订阅核对时，先将游戏Mods目录内的本地DumpingGroundMap文件夹移到Mods以外的备份位置，再启动游戏启用工坊副本。本地同ID副本会优先于工坊版；不移开就可能一直在核对本地版。不要直接删除备份。

## 后续更新

描述使用实际换行，不要把换行替换成字面字符`\n`。保留原条目ID，上传时按独立语言文件写入。仅修改本地文件不会立即修改网页。

只修改介绍时，在原工坊条目进入「编辑标题与描述」即可，无需重传DLL或增加ModVersion。语言选择简体中文，复制description.zh-CN.txt并保存；再选择英语，复制description.en.txt并保存，标题也有对应文件。也可只用description.bilingual.txt作为单栏的中英对照介绍。现有条目ID为3840982832，继续沿用，不要改成0或创建新条目。

现有条目的SteamCMD配置不再包含title/description字段，以免覆盖已维护的语言栏。新建条目使用英文初始文案；后续通过Update-WorkshopMetadata.ps1分别更新english和schinese。标签在workshop.json的tags中维护。

也可以通过命令只更新描述。在workshop目录运行：

```powershell
.\Upload-Workshop.cmd -DescriptionOnly -Account '你的Steam登录名'
```

DescriptionOnly模式转交Update-WorkshopMetadata.ps1 -Mode Metadata，读取独立中英文标题及介绍，分别上传并读回核验，同时同步tags；不重传模组文件、封面，也不设置可见性。需Steam客户端已登录作者账号。此模式不再写入中英混排介绍。

只检查这个命令，不登录或上传：

```powershell
.\Upload-Workshop.cmd -CheckOnly -DescriptionOnly -Account '你的Steam登录名'
```

修改代码后递增manifest的版本，并更新`workshop.json`的更新说明、玩家说明及介绍中的版本文字；运行Prepare脚本，再使用同一上传脚本。Prepare会读取并保留现有`upload.vdf`的`publishedfileid`，沿用原条目。不要将已发布的ID改回0，否则会创建新条目。

upload.vdf不存在时，Prepare从已提交的workshop.json读取publishedFileId；两者不一致会停止，避免更新错条目。生成的VDF、ZIP、latest路径指针和releases目录不入库；封面、截图原件与最终展示图、脚本和文案均入库。

SteamCMD回填后的VDF还会备份到对应release目录。丢失主VDF时，先从`upload-after-steamcmd.vdf`恢复，再准备下一版。

## 资料来源

- [开发者审核的游戏发布说明](https://github.com/dragonpan2/probably-stolen-modding/blob/main/ModdingGuide.zh-CN.md#steam-创意工坊)
- [Valve的SteamCMD工坊接口说明](https://partner.steamgames.com/doc/features/workshop/implementation#SteamCmd_Integration)
- [游戏模组社区规范](https://github.com/dragonpan2/probably-stolen-modding/blob/main/CodeOfConduct.md)

代码与自制素材以 MIT 许可公开，见仓库根目录`LICENSE`；本包不代作者指定第三方模组或游戏本体的许可，也不把其他模组或游戏的DLL一起分发。
