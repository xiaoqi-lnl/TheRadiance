# TheRadiance 0.5.1：可重复朋友包

## 授权与角色
用户要求整理本地0.5.1并打包发给朋友玩，且明确要同款王冠/光翼皮肤。你是唯一脚本实现者，必须 GPT-6-Luna / low；SOL仅独立审查，主智能体编写安装文案/组织分支。不要再派子智能体。

写入区：`D:\Rain World Mods\TheRadiance-release-0.5.1`，分支 `codex/release-0.5.1`，从17fa996隔离快照得到。当前很多源代码/文档/资产改动属于已经完成的尾羽、柔性动态、瘟疫范围环和穿墙感染；它们是本次整理要保留的候选，不是你可以重构的区域。原工程 `D:\Rain World Mods\TheRadiance` 和游戏安装只读，不能修改、部署、启动、stash/reset或清理。
由于该区在当前sandbox可写根之外，所有写入/构建需通过exec_command适当的require_escalated申请；不能用其他工具绕过拒绝。

## 文件所有权
你只新增 `package-friends.ps1`、`tests/VerifyFriendsPackage.ps1`（必要的脚本回归），可写ignored artifacts报告/输出。不要编辑README、朋友说明、progress或玩法/美术代码；主智能体独占文案。无需提交代码，主智能体统一提交整个发布候选；不得push/PR/merge。

## 已准备素材
- 原项目mod/illustrations/radiance_feather.png（128x32）已复制进候选。
- 用户指定的游戏 `the-radiance/dressmyslugcat/radiance` 已原样复制到本候选的 `mod/dressmyslugcat/radiance`，19个png/txt/json，metadata id=local.theradiance.skin、name=The Radiance、author=ssln，不能编辑/重绘/重命名。
- 主智能体会把朋友说明放 `docs/FRIENDS_INSTALL.zh-CN.txt`，打包前确认它存在；只复制不要自己改文案。
- 现有build.ps1完整构建并产生旧布局artifacts/TheRadiance-0.5.1.zip。保持该入口、旧zip布局及PluginOnly/Deploy契约不变。

## 交付行为
`package-friends.ps1` 默认运行既有build.ps1（不带Deploy），成功后从本候选mod和朋友说明生成独立 `artifacts/TheRadiance-0.5.1-Friends.zip`。
支持 `-SkipBuild` 仅用于同一候选刚已验证构建的复用；它至少检查必须的产物和程序集/metadata版本一致，不能把明显缺失/版本错配的旧DLL默默打包。不改源码默认、游戏配置、皮肤或存档。

ZIP固定布局：
```
安装说明.txt
the-radiance/modinfo.json
the-radiance/newest/plugins/TheRadiance.dll
the-radiance/slugbase/radiance.json
the-radiance/illustrations/radiance_feather.png
the-radiance/dressmyslugcat/radiance/<全部19个源皮肤文件>
```
不含源码、工程、bin/obj、个人cfg、存档、启用列表、日志、游戏/第三方DLL。不要把mod/illustrations/README.txt的开发占位说明带进朋友包。保留SlugBase作为玩法必需依赖、DMS作为同款外观依赖，不强制给原本不需要DMS的核心玩法增加程序集依赖。

所有暂存放本工作区artifacts下，文件操作使用PowerShell端到端。优先不用递归删除（独立新暂存目录即可）；若真必要，严格验证目标绝对路径位于自己的artifacts命名目录、不可删除未知路径。不删除其他人的artifacts、旧备份或任何游戏目录。

## 验证与报告
先为包布局/完整DMS皮肤/唯一自身DLL/不含个人数据添加能暴露旧布局缺陷的校验，实际观察一次RED，再实现脚本并GREEN。现有旧布局zip可作RED输入，不需要搭新框架或故意破坏已验收玩法。
运行现有完整build一次（候选此前未在这个隔离路径构建），随后生成朋友zip并跑包校验；不为安心重复全套。若构建出现真实失败，先告知主智能体具体原因，再修你所有权内的问题；不要擅自改成熟玩法。
报告写 `artifacts/friends-package-report.md`，包含命令、原始RED/GREEN摘要、构建各套实际数量、zip绝对路径、完整条目数及拒绝的敏感/第三方文件规则、未做的朋友实机安装。不要宣称已经push或朋友实机通过。

## 用户最终公开范围
用户明确授权代码可公开，皮肤不得公开。整个DMS radiance目录和尾羽PNG仅保留本地、纳入私下发送的朋友ZIP；从index移除并加入.gitignore。公开分支只含代码、测试、文字说明和不含图像的已有模板说明，不上传ZIP、素材或包含私有图的预览。不要为源码仓库缺素材改写成熟玩法；核心测试本就可不依赖图片，朋友打包入口应明确报缺素材。

