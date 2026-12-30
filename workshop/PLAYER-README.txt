垃圾场拓展 / Scrapyard Expansion
作者 / Author: Cycbloom
版本 / Version: 1.0.36
新增两个模组的兼容支持，修复部分物品难以拾取的问题。
Added compatibility with two mods, fixing an issue where some items were difficult to find while scavenging.
设置页分为六区，新增 11 项可调选项，默认玩法不变。可调整每档声望收益、大奖增长天数、搬运和同行服务，也可单独关闭区域事件、额外来客或灯牌声望加成。
Six settings sections and 11 new options, with the same defaults. Tune reputation bonuses, jackpot growth, hauling and outings. Weekly events, extra visitors and the sign bonus have separate switches.
清单目标游戏版本 / Game versions in the manifest: 1.0.* / 0.46D

订阅安装：等待Steam下载，在游戏模组菜单启用并重启。
手动安装：将本文件所在的content目录重命名为DumpingGroundMap，放进游戏Mods目录。
manifest.xml应直接位于Mods/DumpingGroundMap内，不要多套一层content。
Localization 目录中的全部 11 种语言 CSV 与 LootTables/regions.json 必须随 DLL 一起安装；不要只复制 DLL。支持语言：简体中文、English、Español、Deutsch、Français、Italiano、日本語、한국어、Polski、Português (Brasil)、Русский。跟随游戏语言显示，切换后重新打开界面；编辑词条或掉落表后重启游戏。
选区、声望解锁区域和中大奖会播放原版音效，音量沿用游戏设置。
核废料委托附赠企业交接纸条。留在垃圾场地面、离场时清走的核废料会降低垃圾场声望；装进容器通过店内垃圾桶清运不扣。已解锁区域与已领取奖励保留，持续福利按当前声望判断，重新达标后恢复；已付费预约的次日同行照常生效。纸条使用清晰正文字体，已有纸条重新打开也适用。
地面扩展默认关闭，包括旧版本升级；需要时在「拾荒地面」中开启，应用并重启游戏。关闭时由原版或其他模组管理地面，地图、掉落和声望照常使用；已有宽高偏好会保留。
与「储物窗口拖动缩放 / Container Window Scale」联用时，对方启用地面缩放则由它管理拖动位置与缩放，本模组暂停对齐及焚化炉避让；格子数量仍可由本模组扩展。
工坊版与手动版不要同时保留；本地同ID版本会优先加载。

夜间外出选择垃圾场，再选择区域。新档可选「垃圾场拾荒客」，配标准储藏区，可放容器和机器。已有存档可继续使用选区与声望系统，保留原有开局物品。
开放节点：0入口/生活，20拆解/泵站，40车场/医疗，60电子/武器，80贵重品，100补给箱/钥匙卡及同行服务。
达到 80 声望并解锁废旧机器后，拆解堆、电子垃圾坡、报废车场会用已解锁尺寸的机器替换贵重品。出率随贵重品设置调整，告示板会显示各尺寸的概率。
设置中的单件收益按声望档显示；地点告示牌显示当天实际概率与收益。滚动到底部可查看大奖各组候选、抽取件数、额外贵重品和小奖候选。小奖随机抽一种物品，件数按设定的小奖目标价值和物品单价折算。
每满 20 声望，原版废旧机器灯牌的来客概率增加 3 个百分点，最高加到 75%。原版未到访补偿照常生效，已有概率超过 75% 时保留原值。可关闭声望加成。
「拾荒者声望与服务」里的「启用拾荒声望曲线」默认关闭。关闭时每点使用固定成本，默认 100 信用点。开启后，默认成本随声望档位从 80 增至 200 信用点。「拾荒声望基础成本」在两种模式下均生效，游戏难度倍率照常适用。调整只影响之后获得的声望。
拾荒声望上限为 200 点。旧档超过 200 点时，读档后按 200 点计算，已解锁区域和已领取奖励保留。

无强制前置；使用原生加载器，无需MelonLoader。「更好的拾荒」为可选联动。
兼容「店铺便捷升级：背包挂钩/桌面工具箱/NPC鉴别」：https://steamcommunity.com/sharedfiles/filedetails/?id=3832013611
兼容「拾荒拓展 / Scavenging Expansion」：https://steamcommunity.com/sharedfiles/filedetails/?id=3832768562
兼容「匠作工坊：打包机」（可选）：https://steamcommunity.com/sharedfiles/filedetails/?id=3844812991
兼容「从肯塔基捡回来的各种变卖物」（可选）：https://steamcommunity.com/sharedfiles/filedetails/?id=3855512258
兼容「狐狸的食物拓展」（可选）：https://steamcommunity.com/sharedfiles/filedetails/?id=3832962032
技能加抽沿用当前区域；慧眼识珠在对应物资类别扩展候选，经验与追加物品结算接入原生流程。背包、焚化炉和暂存区沿用对方界面；仅在开启地面扩展且由本模组扩展地面时预留焚化炉空间。告示板不单列第三方技能效果。
修改拾荒掉落、经济与声望，进度写入当前存档。卸载不会回滚已获得物品或金钱。
本地构建和规则检查覆盖 1.0.1.2 贝塔版。0.46D 为保留的历史标记。模组组合及最新工坊下载内容需另行验证。
新增场景美术及封面使用AI辅助生成。

Native mod loader; enable in the Mods menu and restart. No required mods.
Nuclear waste contracts include a corporate handover note. Only waste cleared from the scrapyard ground costs reputation, including waste inside containers left there. Container disposal through the shop trashcan is free of reputation penalties. Unlocked areas and received rewards remain; ongoing benefits require current reputation, while paid next-day outings stay valid. Existing disposal notes use the clearer body font when reopened.
Install all 11 language CSVs in Localization and LootTables alongside the DLL. Follows the game language.
Languages: 简体中文, English, Español, Deutsch, Français, Italiano, 日本語, 한국어, Polski, Português (Brasil), Русский.
Ground expansion is off by default, including upgrades. Enable it in the Ground settings if wanted, then apply and restart. Disabling leaves Ground size and position to the game or other mods; regional scavenging and reputation remain available.
With Container Window Scale's Ground scaling enabled, that mod controls position and scale; this mod only optionally adds cells and does not realign the window.
Compatible with Scavenging Expansion: regional skill draws, native XP accounting and category-specific Insight candidates. Third-party skill effects are not separately itemized on the notice board.
Compatible with Artisan Workshop: Packing Machine (optional): https://steamcommunity.com/sharedfiles/filedetails/?id=3844812991
Compatible with Loot from Kentucky (从肯塔基捡回来的各种变卖物) (optional): https://steamcommunity.com/sharedfiles/filedetails/?id=3855512258
Compatible with Fox's Food Expansion (狐狸的食物拓展) (optional): https://steamcommunity.com/sharedfiles/filedetails/?id=3832962032
Choose the dump at night, then select a scavenging area. Dumping Ground Scavenger is an optional new-game start.
Areas unlock at 0/20/40/60 reputation; valuables at 80; supply crates/keycards and outing at 100.
At 80 reputation, the Scrap Pile, E-Waste Slope and Vehicle Graveyard roll for unlocked ruined machine sizes in place of valuables. The valuable chance setting adjusts these odds. Check each area’s loot board for the odds by size.
At the bottom of each area's loot notice, you can see the candidates and draw counts for each jackpot group, the extra valuable pool, and the possible minor rewards. A minor reward selects one item type at random, then uses the configured target value and the item's unit price to determine the quantity.
Every 20 reputation adds 3 percentage points to the Junker Neon Sign’s chance of attracting a ruined machine seller, up to 75%. Higher vanilla odds after missed visits are preserved. You can disable the bonus.
“Enable scavenger reputation curve” in Scavenger reputation and services is off by default. When off, each point costs a fixed amount, 100 credits by default. When enabled, the default cost rises from 80 to 200 credits across reputation tiers. The base cost setting and difficulty multiplier apply in both modes. Changes affect only future gains.
Scavenger reputation is capped at 200. Existing saves above 200 are adjusted on load. Unlocked areas and claimed rewards are kept.
Changes scavenging balance and stores progression in saves. Disabling does not undo existing gains.
Build and rule checks covered the 1.0.1.2 beta. The manifest retains the historical 0.46D marker. Other mod combinations and the final Workshop download require separate verification.
Added scene art and cover are AI-assisted.

致谢 / Acknowledgements / Agradecimientos
西班牙语翻译 / Spanish translation / Traducción al español — Senpai
https://steamcommunity.com/id/FastWey
感谢 Senpai 为《垃圾场拓展》提供西班牙语翻译。
