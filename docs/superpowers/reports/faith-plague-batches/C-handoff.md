# C 批交接：60% 自动重度与一次性 8 秒狂暴窗口

## 基线、提交及范围

- 仓库：`xiaoqi-lnl/TheRadiance`；分支：`codex/faith-plague-C-20261210`。
- A 原始总基线 `34c2c239cbafbe99766132017c6ab8171c85a965`；开发期间落树基线 `7a52ec786c06c44bd314974fb14e3f17b6934e50`；原代码 `51145ff217e1d660c384eb04edd1c665ea649f2f`。
- A PR10 实际合并 `c0ecc8371b413535fe577ca0a6e3836ba09e9e3d`。main 另含后续 10 点最低信仰修订 `cd9e35a`，C 沿用而不退回原 1 点规则。
- B PR11 实际合并 `0ee2b051d6acee9c3bf57de62882ece3893cc346`，含夹具初始化及隔离随机数 runner 修复；B 原 base `c1d6d187e5d306602b2bc3e40e06fb1d09891473`。A/B 报告原样保留。
- PR12/13/14 均经 GitHub API 确认已合并：`db7107df4fdaf0e92a784f62455de6f8872ec07b`、`87baf389d1440293f8f2f5b762214bbb463a8f10`、`2da8dc2fee08a2078812340b278329c8778f37ad`。
- C 精确 base：`2da8dc2fee08a2078812340b278329c8778f37ad`。开始已实际 fetch 最新 main；交接阶段再查远端 main，未前进。
- 初始实现提交 `1c37b64f10bd0db535a28c0aa3866d0b1606472e`；独立审查修复后最终代码 SHA **`926d4d4f72f1044328fceb5030ab7a77622703b2`**。本报告/README 后续提交不改变该代码候选；最终分支 HEAD 在对外交付与草稿 PR 中补，不伪造自引用。
- 本次用户明确要求本地实现，因此任务书历史“网页执行/本对话仅规划”措辞不阻止本次执行。本会话不能切换为 Luna low，未声称使用该档位。没有新增依赖。
- 工作树在已安装 mod 的 `gpt/faith-plague-C-20261210`，未修改主工作树中用户的关卡/素材。只交付源码、测试、文档和草稿 PR；不合并、不发布发行包、不部署、不启动游戏。

## 统一宿主转换与原生伤害顺序

唯一生产转换入口是 `PlagueSystem.UpdateHeavyTransition`。首次感染、显式技能、原生伤后、自身 DOT、有效宿主更新共用它。严重度单向转换仍由 `PlagueState.TryUpgradeToHeavy` 控制并调用原 `ActivateHeavy`，保持眼睛、AI、速度及辐光保护。

- 自动判定消费 B 的 `TryGetHealthFraction`，使用原生 float `0.60f` 边界；B 的固定 H 不作为当前比例。
- `ScopeSkillHit` 保留伤前感染 owner/严重度登记。飞剑沿用旧作用域；激光、共享光球/地刺/剑雨命中接入同一作用域。只有完整物种接收器正常返回且仍存活，才 `max(currentHealth, 0.60f)` 回稳并启动窗口；原生致死不救，不清全部眩晕或加通用无敌。
- 外部普通攻击也包住完整物种 `Violence`。新增 `PlagueDamageHooks` 从已安装原生程序集找出声明覆盖的物种，使用现有 HOOKS 事件生成并保存强类型委托适配器；每个适配器仅在 `ScopeNativeDamage` 内直接调用原委托，不重写物种伤害/AI，也不在每次命中使用反射 DynamicInvoke。Attach 失败撤销已加事件，Detach 成对移除。
- 宿主 `DamageDepth` 与显式技能上下文阻止在基类返回、物种后续致死检查之前回血。覆盖会在 base 后判断死亡的 Scavenger，以及完全绕过 base 的 Lizard。嵌套和异常均恢复深度/外层身份；伤害回调不推进窗口。
- 绕过 `Violence` 的直接生命修改最迟在下一次有效宿主更新补查。
- 自身 DOT 先冻结 B 严重度，伤后先采真实掉血，再允许回血；轻度跨阈值的那笔仍是 1 倍收入，回血不会掩盖成功掉血，之后事件才看到 Heavy。日志记录真实伤后值。

## 一次性窗口和脉冲相位

`PlagueState` 保存一次性标记、decimal 剩余 8 秒和原脉冲余量。它属于稳定 `AbstractCreature` 的 Host，不属于短命眼睛/粒子或 realized Creature。

- 转换完成当步不计入窗口；更新序号标记排除该步。后续 40 Hz 的 **320 个有效更新**才耗尽 8 秒。
- 推进窗口的整个步（包括到期步）无自身 DOT/脉冲收入，清空旧脉冲余量，不补扣历史伤害。到期后再完整 **40 步**才发恢复后的首脉冲，即第 360 个后续有效步。
- `DamagePulse` 本身也拒绝窗口内直接脉冲调用。游戏暂停、未实体化、非活跃房间沿用旧更新门，均冻结剩余时间；换房、眼睛重建、替换实体不重置宿主，不回血/续窗。
- 窗口后伤害恢复原重度 2 倍，收入复用 B 的独立 1.5 倍，不变成 3 倍。死亡或会话结束正常清理。
- 窗口内外部攻击照常杀死目标，立即按 B 正常结算重度死亡及传播，不延到 8 秒。

## A/B 契约与主线保持

- `Die / QueueDeath / ProcessDeath`、稳定对象去重及原 owner 优先不变。窗口内死亡冻结重度后只请求一次 **7.5/45**，不再次取整或把 45 封回基准上限 30。
- `Host.HealthEndurance` 首次登记后固定，不因 C 回血、后续健康或模板恢复重新采样。仍使用原 `recover(owner, amount)`，A 的信仰上限 100、死亡/归零拒收和结转记录保持。
- A 的 10 点出生/结转、存档格式/成功休眠时序未改。PR12 范围/手臂/闭眼，PR13 HUD，PR14 光球及默认值迁移全部从 base 继承。主动伤害曲线、抗暗、输入/永久领悟、私有皮肤、滤镜/羽毛/音频未改。

## 生命覆盖与具体缺口

读写所有运行时 `HealthState` 及其子类，满值为 1。本地实际程序集元数据确认：LizardState、MouseState、Centipede.CentipedeState、DaddyLongLegs.DaddyState、NeedleWormAbstractAI.NeedleWormState、Vulture.VultureState、LoachState、SandGrubState，以及 Watcher 的 BigMoth/DrillCrab/MothGrub/Tardigrade、MSC 的 BigJelly/Inspector/StowawayBug/Yeek 状态都继承 HealthState，自然接入同一策略。

`NoHealthState`（如 Fly/Leech/小 Spider）、GarbageWormState 等非 HealthState，以及未知自定义生命接口，不伪造比例或回血：保留显式技能转重度、一次窗口、原生 AI/伤害及 B 的默认 H。NaN/无穷健康不参与阈值/回血。

物种伤后适配覆盖当前原生游戏程序集的 Violence overrides；其他 MOD 在自身程序集中新增的 override 或自定义健康机制没有通用适配承诺。已知主动技能完整作用域及有效更新仍生效；其外部攻击即时转换/致死时序须由具体 MOD 接口验证。这些是覆盖边界，不把元数据扫描当逐物种实机验收。

## 限定验证命令与结果

在工作树执行，证据位于 `artifacts/faith-plague-C/`。

### C 纯状态/时钟

```powershell
dotnet run --project tests/FaithTests.csproj -c Release -- 'C plague'
```

`pure-red.log` 0/1（缺一次窗口）→ `pure-green.log` **1/1**。覆盖单向/一次、320 有效步、冻结、到期相位重置、无补扣和死亡停止。纯逻辑工程有既存 nullable 警告（包括 FaithCarryoverRules.cs:86）；未为了消警告修改 A。

### C 原生阈值、真实窗口、跨 B 三组

```powershell
dotnet build tests/Native/PlagueNativeTests.csproj -c Release --nologo
& ./tests/RunPlagueNativeTests.ps1 -Filter 'C plague'
```

初始 RED **0/3**，实现后 GREEN **3/3**，终端摘录 `native-terminal-receipt.md`。早期仅 `>` 重定向未捕获 Write-Host，产生的空 native-*.log 不作为证据；后续 `*>` 日志包含实际输出，没有为了补日志重跑有效检查。

- 阈值/生死：0.61f/0.60f、0.30f 首次回稳、高血显式升级不降血、不重复回血、无比例接口保留显式升级/窗口、玩家排除、原生非致死伤即时升级、首次/已有感染致死不救。
- 生命周期：实际生产 GameUpdate 处理器，窗口内无 DOT/回馈、转换当步排除、320+40 步边界；暂停/非活跃/抽象化冻结、真实目标换房、替换 realized 对象保持同一窗口；原抓取保护和会话清理。
- 跨 B：轻度 DOT 越线先掉血再回稳、伤前 1 倍收入不丢；H 固定；窗口无收入、恢复 2 倍伤害/1.5 倍收入；窗口内外部死亡按原 owner 一次 7.5/45，A 实际 FaithState 接口上限/死亡拒收保持。
- 中间 2/3 失败仅为夹具反射调用 FaithState.Tick 未传齐可选参数；补齐后通过，未删断言或改变规则。

### 受影响旧直接脉冲用例

```powershell
dotnet build tests/Native/PlagueNativeTests.csproj -c Release --nologo -p:BuildProjectReferences=false
& ./tests/RunPlagueNativeTests.ps1 -Filter 'Light DOT stays'
```

**1/1**，见终端摘录。只更新 C 窗口前提，保留原 0.5 重度伤害/1.5 收入预期。B 已有 Pure reward 4/4、8 个 Native 及 API 证据复用 `gpt/pr11-fixture-init-20261210/IMPLEMENTATION.md`、`REVIEW.md`，未重跑 A/B 全套，不把网页缺环境报告改写成已跑。

### 独立整批审查与一次修复

GPT-6.1-SOL high 对 base..1c37b64 做一次只读整批审查，发现：P1 外部拾荒者伤害在 base 后致死判断前被回血救活；P2 蜥蜴不走 base，外部伤后无法即时升级。两项均接受并在同一修复提交解决，无待处理代码发现，没有第二审查链。

新增真实 On.Scavenger/On.Lizard 强类型适配器边界，末端物种接收器保留原夹具替身层级，分别检查 base 后致死、无 base 非致死及异常解栈；并核对所有当前原生 override 的适配器可构造。不是逐物种游戏矩阵。

- `review-red.log`：阈值组 **0/1**，缺外层原生伤害作用域。
- `review-fix-native.log`：同一最终产品的窗口/B 组 **2/2**；阈值起初因 Scavenger.VisionPoint 要求三身体块、通用夹具只有一块而失败。补齐真实身体块，不改产品/断言。
- `review-threshold-final.log`：补齐夹具后阈值组 **1/1**。最终产品的 C 三组证据合计 **3/3**，复用未受夹具变化影响的 2 组，不为安心重跑。
- `review-fix-build.log`：最终产品 Release API 构建 **0 警告、0 错误**。Native 项目引用已构建产品，无需另跑相同候选的 API build；后续 fixture-only build 使用 BuildProjectReferences=false。

原生夹具使用真实游戏/Unity/HOOKS 程序集、生产处理器及 SetKillTag/Ripple 校验；沿用既有末端伤害/死亡接收器与隔离随机数，不把 Unity 外边界通过描述为实机通过。没有全套 build.ps1、无关 Range/Audio/Pure、压测、全物种矩阵或游戏启动。

## 下一步

交付草稿 PR，停止本批开发，独立 D 审查可消费上述代码 SHA、生命范围、原生伤序和证据；本次独立整批发现已修复。用户实机重点仍为：首次重度后是否出现可见战斗机会、各物种原生 AI/特殊生命接口、低信仰出生冥想、真实过夜/死亡重试。尚未部署本候选。
