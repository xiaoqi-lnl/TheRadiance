# DMS默认皮肤绑定 — 0.5.1候选增量

用户已选择“通过DMS注册角色默认外观”，目标是朋友安装后选Radiance即可看到提供的王冠/光翼，不再逐部位手工配置。代码可公开，皮肤/尾羽/带素材ZIP不得公开。使用现有发布工作区和PR3，不修改原开发工作区或已安装游戏。

## 设计
- 对角色ID `Radiance` 的默认DMS外观引用皮肤ID `local.theradiance.skin`。名称/作者继续由本地私有metadata提供，不复制个人DMS存档或预设。
- 仅填充默认外观；已存的自定义部位、颜色与尾巴形状设置优先，不每帧强制改写。不影响White等其他猫，不清空任何全局默认表或用户配置。
- 没有启用DMS时核心玩法照常；DMS存在但皮肤未加载时不注册无效默认，给出有限诊断，不让角色变成空白。
- 复用DMS公开的 `SpriteDefinitions.AddSlugcatDefault(Customization)` / `GetSlugcatDefault(string,int)` / `Customization.For` 路线。用可选运行时桥接避免把DMS程序集变成核心插件的强依赖。禁止修改DMS自身源码或用户皮肤metadata来伪装已绑定。
- 注册时机必须在DMS图集可用之后，兼容初始化/重复初始化；关闭本MOD时只移除本实例创建的默认记录。不要依靠某个碰巧成立的hook顺序。
- 仍是未正式发布的0.5.1候选，不为此随意改版号、费用、图片、羽毛调参或打包布局。原朋友包可保留一个ignored本地备份，再生成同名新包。

## 拥有者与边界
- 产品实现：GPT-6-Luna/low；独立审查：GPT-6.1-Sol/high；主智能体拥有计划/文案、整合与公开代码PR。
- 唯一产品写入区：`D:\Rain World Mods\TheRadiance-release-0.5.1`，`codex/release-0.5.1`，base `881c99f512d3299ba7d8c53ff1fc8def827f0527`，原本干净。
- 原工程 `D:\Rain World Mods\TheRadiance` 和游戏/Workshop/DMS个人存档只读。皮肤与尾羽仍被.gitignore忽略，不能git add -f，不能公开图片/ZIP/预览。
- 主智能体独占README、docs/FRIENDS_INSTALL.zh-CN.txt、docs/progress.md；实现者只交相关代码/项目接入/测试及ignored报告。没有部署或游戏启动授权，不推送、不合并；由主智能体在审查后更新现有PR3的公开代码。

## 当前真实环境
安装目录metadata标记2.1.7；实际DLL的BepInPlugin属性为2.1.5、程序集版本1.0.0.0（实现阶段复核），不可将目录元数据当作DLL版本。实际DLL：`D:\SteamLibrary\steamapps\workshop\content\312520\2948971756\newest\plugins\DressMySlugcat.dll`。
实际公开API已核实：SpriteDefinitions.SlugcatDefaults列表，AddSlugcatDefault、GetSlugcatDefault；Customization含Slugcat/PlayerNumber/CustomTail/CustomSprites，CustomSprite含Sprite/SpriteSheetID/Enforce/ColorHex/ForceWhiteColor。GitHub main只显示插件2.1.5，具体行为须以本机实际2.1.7 owning source/API为准。
DMS GetSlugcatDefault按角色和playerNumber匹配（超过3的玩家映射0）；Customization.For合并时已选部位优先，只补未选部位。皮肤九组图集对应HEAD/FACE/BODY/ARMS/HIPS/LEGS/TAIL/PIXEL及DLC extras，Radiance是White基础，不要发明名为EXTRAS的部位，也不要给当前角色硬塞DLC专属部件。

## 实施任务
- [x] 阅读完整Plugin、图形/测试相邻调用和实际DMS公开类型及初始化顺序；决定最小桥接与注册/清理时机，先记录可复现失败测试。
- [x] 新增一个聚焦的DMS默认绑定模块，接入Plugin成对生命周期/soft dependency。可以使用BepInEx已加载插件实例Assembly做反射桥接；避免未装DMS时触发类型加载或编译依赖。不要重复写渲染器或Skin loader。
- [x] 原生边界回归使用真实DMS公共表/合并逻辑，测试期间只在内存构造与恢复自己的fixture，不读写用户预设文件。覆盖新Radiance默认各部位、其他猫不变、已有部位/颜色/尾巴形状优先、重复注册不重复、移除仅清本实例、DMS缺失与皮肤缺失安全、初始化时机。
- [x] 保持已有测试/构建入口可用；若增加DMS专用测试，缺该可选依赖的机器应仍能构建/测试核心功能，不能让新条件封死旧用法。无需给每个测试建立新工程/测试框架。
- [x] 运行新增测试RED→GREEN、实际游戏API编译和受影响既有测试，保存有效输出到ignored artifacts。DMS自带CustomTail默认可能影响For合并后的尾巴值，务必用测试证实没有改变已验收形状或当前选择。只对具体风险检查，不重审成熟玩法。
- [x] 报告`artifacts/dms-default-binding-report.md`：实际注册时机/接口、所有修改文件、各RED/GREEN与编译、明确的没有DMS/没有素材行为、未实机的部分及恢复路线；不把内存fixture当作实际开局画面。

## 交付顺序
主智能体更新说明为“新安装自动绑定，已选其他皮肤保持原选择；必要时在Get Fancy恢复该角色默认或手工选择，不全局Wipe”。代码经SOL审查后，由现有package-friends.ps1完整构建/打包最新DLL及冻结说明，检查ZIP24个文件/19皮肤及公开Git无素材。最后更新PR3（代码/文字/测试），不合并或部署；交给用户重新发新朋友包。

## 执行记录
- Luna low已实现可选反射桥接与成对生命周期；安装版DMS的真实For/Copy合并回归在内存夹具通过，核心和无DMS构建通过。
- SOL high核对实际BepInEx/MonoMod顺序，确认首次注册发生在DMS图集加载后。发现图集消失后错误复用旧默认的P2；Luna已以RED→GREEN修复，并覆盖部分记录丢失、恢复注册与其他角色默认保留。修复局部复审通过，未发现新增问题。
- 实现与审查报告保存在ignored `artifacts/dms-default-binding-report.md`、`artifacts/dms-binding-review.md`，不包含用户存档。
- [x] 局部复审及完整构建/朋友包验证通过：107纯逻辑/17原生/12范围/16契约、24文件朋友包。
- [ ] 公开代码PR3更新（不含私有素材/ZIP）。
- 实机新角色外观与菜单重载仍由用户启动游戏验收；本任务没有部署/启动游戏。
- 独立新需求“飞剑攻击中立生物”仅写交接文档 `2026-12-02-sword-neutral-targets-handoff.md`，本对话不实现该项。