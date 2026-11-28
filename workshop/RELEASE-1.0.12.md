# 1.0.12 创意工坊上传准备

本文件是内部准备记录，不作为工坊介绍。对外介绍、公告及随包说明均不披露乔治奥或相关剧情，也不把本轮开发中引入又修掉的问题写成发布修复。语言列表使用各自语言名称。本次只完成上传准备，不执行 Steam 提交或 GitHub 推送。继续更新原条目，不新建条目；可见性沿用现有设置。

- 版本：1.0.12；本次准备稿标签：v1.0.12-prepared.2；上一稿 v1.0.12 保留，不覆盖。
- 作者：Cycbloom；App ID：4348910；Workshop ID：3840982832。
- 游戏声明：0.46D 历史标记、1.0.0（覆盖 1.0.0.x）；未重新测试旧分支。
- 语言：de/en/es/fr/it/ja/ko/pl/ptBR/ru/zh，共 11 种，各 405 条。
- 西语贡献：保留 [Senpai](https://steamcommunity.com/id/FastWey) 的翻译致谢，不把其它语言归为他的贡献。

## 本次对外更新内容

新增多语言支持，现支持 11 种语言；优化长文本按钮，改善不同语言的界面显示；保留 Senpai 的西班牙语翻译致谢。工坊介绍及公告不提乔治奥、来访档位、带路加成、剧情礼物，也不列开发过程中修正的保存与落款问题。游戏功能不变，详细实现和测试记录仍保留在 docs。

完整发布说明见 [CHANGELOG](../CHANGELOG.md)，工坊中英文介绍分别见 [中文](description.zh-CN.txt)、[English](description.en.txt)，更新公告在 [workshop.json](workshop.json)。合并文案仅作归档，超过 Steam 单字段上限，实际上传使用独立语言栏。

## 检查与打包

完整构建通过 1,218,050 项断言；原生 CSV 覆盖全部语言，ModScanner 检查 940 个方法，无拒绝项、能力项或受保护调用。中英文介绍已校验 BBCode 标签及 Steam 字段长度：中文 5,687、英文 6,099 UTF-8 字节，均低于本机 SDK 的 8,000 上限。Prepare 脚本在打包前重新检查标题、介绍与更新公告长度。

从最终提交重建，DLL ProductVersion 必须为 1.0.12+该提交短哈希。先创建本次准备稿的 v1.0.12-prepared.2 标签，再构建、按默认约定部署，并用 Prepare-Workshop.ps1 -SkipBuild 创建新的独立发布目录。

内容目录预计 29 个文件：本模组 DLL、manifest、LICENSE、11 份 CSV、1 份 JSON、12 张贴图、preview.png 和 README.txt。附手动安装 ZIP、上传封面、VDF 和逐文件 SHA-256 记录；不包含源码、游戏 DLL、玩家存档、个人配置或 dev.txt。workshop/latest-release.txt 指向本次包，release-record.json 记录准确内容列表及版本。

作者已反馈本地试玩基本完成；日志可观察到 80/100 点来访结束、100 点礼物交付及营业中保存请求被阻止。自动检查不等于所有边界已实机验证：满柜台、部分记录异常等由替身测试覆盖，最终工坊下载的加载尚未验证，发布记录的 runtimeVerified 保持 false。

## 后续正式上传入口

收到上传指令后，使用已准备的 release，不重新生成不同的 DLL。运行 workshop/Update-WorkshopMetadata.ps1 -Mode Publish 上传内容并分别更新 english/schinese 标题与说明；脚本会核对作者账号及包内哈希。确认 Steam 返回成功并读回元数据后，再报告发布完成。标签及提交当前只在本地；GitHub 推送按后续指令执行。
