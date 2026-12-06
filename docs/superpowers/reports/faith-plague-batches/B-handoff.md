# B 批交接报告：击杀对数信仰回馈

## 基线与交付

- 仓库：`xiaoqi-lnl/TheRadiance`
- B 开发分支：`codex/faith-plague-B-20261206`
- B 精确 base：`c1d6d187e5d306602b2bc3e40e06fb1d09891473`（开发期间再次核对，`main` 未前进）
- A 原始检查 base：`34c2c239cbafbe99766132017c6ab8171c85a965`
- A 开发期间 rebase base：`7a52ec786c06c44bd314974fb14e3f17b6934e50`
- A 原代码提交：`51145ff217e1d660c384eb04edd1c665ea649f2f`
- A PR #10 合并提交：`c0ecc8371b413535fe577ca0a6e3836ba09e9e3d`
- 当前 main 中的 A 状态以现存 `A-handoff.md` 为准：除 PR10 原始 1 点版本外，当前代码已包含后续 10 点最低信仰修订；`FaithCarryoverRules.FirstCycleFaith` 与 `MinimumCarryover` 均为 10。B 没有改动这套结转规则。
- B 首个实现提交：`1766b3385ba8f7e7512699704bc8bcabd25bc806`
- B 后续修正提交：`a35bc1b3fe1996956a5e8da3361c81c59be057c7`、`300eae6b6813844c4099ef9153df1a4fbf38573d`、`0f0150694a3afed8a8a06e51ff7b1ef803adb275`
- 本报告提交后，最终分支 HEAD 以 PR 页面显示为准。
- 任务指定 Luna low；网页执行环境不能指定该模型档位，本批未声称使用 Luna low。

## 1. 统一死亡结算与归属优先级

`src/PlagueSystem.cs` 将普通直杀和感染死亡接入同一个死亡快照/队列/处理入口：

- `Die` 在调用原生 `orig(self)` 前冻结目标、领取者、H 和感染严重度；只有原生调用后确认 `self.dead` 才入队。
- 已感染目标优先使用 `Host.Owner`，即首次感染时记录的所有者。后续 Radiance 玩家即使成为最终 `killTag`，也不会抢走感染死亡回馈。
- 未感染目标只使用死亡前捕获的原生 `Creature.killTag`；只有该归属者是 Radiance 才发奖。没有 Radiance killTag 的自然死亡、由其他角色击杀的目标，即使房间内有 Radiance 也不发奖。
- 未感染直杀与感染死亡最终进入同一 `Death` 队列和 `ProcessDeath`；不会并行执行两套死亡奖励。
- 去重键为目标的稳定对象身份 `AbstractCreature`，通过会话内 `ConditionalWeakTable<AbstractCreature, object>` 标记；感染宿主另外保留 `PlagueState.TryHandleDeath()` 防重复门。包括自然死亡和非 Radiance 击杀在内的每次已确认死亡都会先被标记，即使不发奖，后续重复回调也不能重新分配领取者。死亡队列按 `RainWorldGame` 归属处理，退出时只清理对应游戏的待处理项。
- 一个目标只有一个领取者：感染目标由首次感染者领取；未感染目标由死亡时唯一的原生 killTag 领取。重复 `Die`、感染死亡扫描、DOT 后续检查不会再次入队。
- 保留重度感染死亡爆发、传播和宿主模板恢复/清理；重度状态从死亡确认时的快照读取，不在恢复模板后重算。
- 直杀死亡队列在非剧情模式也会处理；感染宿主的常规更新仍只在剧情模式执行。

### 领取者契约

| 目标状态 | 领取者 | 其他情况 |
|---|---|---|
| 已感染 | `Host.Owner`（首次感染者） | 最终击杀者不覆盖原归属 |
| 未感染 | 死亡前的 `Creature.killTag`，且必须是 Radiance | 无 killTag 或非 Radiance killTag 不发奖 |

## 2. 对数奖励与感染倍率

新增 `src/PlagueRewardRules.cs`：

```
baseReward = clamp(
    roundAwayFromZero(coefficient * log2(1 + H / H0)),
    1,
    cap
)
H0 = 1
```

默认配置：

- `Plague/DeathRewardCoefficient`：默认 5，可调范围 0.1～20。
- `Plague/DeathRewardCap`：默认 30，可调范围 1～100 的整数。
- 根目录 `README.md` 的 `[Plague]` 配置说明已同步，明确列出 H0、H 的取值范围、旧 `FaithOnDeath` 键废止及归属规则。
- 原 `Plague/FaithOnDeath` 固定死亡 5 点配置已由对数基准替代，不再叠加旧 5 点。
- 轻度感染和未感染直杀使用 1 倍；重度感染死亡在基准奖励完成取整与上限裁剪后乘 1.5，不再次取整或套用 30 点基准上限。
- 成功 DOT 脉冲以原 `pulseFaith` 为轻度基准；重度脉冲在本次扣血前快照严重度，再将成功脉冲收入乘 1.5。原重度伤害 2 倍保持独立，不用伤害量推导回馈。

默认参数示例：

| H | 基准奖励 | 重度死亡请求回馈 |
|---:|---:|---:|
| 0.25 | 2 | 3 |
| 1 | 5 | 7.5 |
| 2 | 8 | 12 |
| 5 | 13 | 19.5 |
| 10 | 17 | 25.5 |
| 100 | 30 | 45 |

基准公式的取整使用 `MidpointRounding.AwayFromZero`。重度乘数只应用一次；例如基准 30 的重度死亡请求回馈是 45，而不是 30，也不会再取整。

## 3. H 生命承受量策略

新增 `src/PlagueHealthPolicy.cs`，把奖励用 H 与 C 使用的归一化生命比例分开：

- 对运行时状态为 `HealthState` 且 `CreatureTemplate.baseDamageResistance` 为正的目标，固定 H 使用完整归一化生命标尺 1 × `baseDamageResistance`，作为标准伤害下的生命承受量代理。
- 不读取死亡时的 `HealthState.health` 作为 H；`HealthState.health` 只用于 C 的当前生命比例接口。
- H 在首次感染登记时写入 `Host.HealthEndurance`；未感染直杀则在原生 `Die` 调用前读取。死亡队列保存 H 和奖励快照，之后不因模板恢复或当前生命值变化重算。
- 这个 H 是标准伤害承受量代理，不是所有攻击类型下的原始 HP；它不包含伤害类型抗性矩阵、物种专属护甲、身体部位等额外修正。
- API 字段交叉核对：Rain World Bestiary 的 `CreatureCharacteristic` 从 `CreatureTemplate.baseDamageResistance` 读取 `hp` 并显示为 Health：[源码](https://github.com/Falesk/Bestiary/blob/master/Bestiary/BMenu/CreatureCharacteristic.cs)。因此这里把它作为标准伤害承受量代理，而不把抗性字段单独称为原始生命。
- 无法从可靠的 `HealthState` + 有效 `baseDamageResistance` 取得 H 时，采用 H=1 默认档，不通过体重、节数或外观猜测。明确包括运行时状态不是 `HealthState` 的目标；原生 `NoHealthState` 物种如 Fly、Leech、Spider 属于该范围。原生 modding guide 的示例列出了这些状态类型（该页面注明基于 v1.01、未完全更新至 v1.5）：[Adding a Custom Creature](https://rain-world-modding.fandom.com/wiki/Adding_a_Custom_Creature)。其他自定义/特殊状态类型也按运行时状态判定；`baseDamageResistance` 无效时同样回退 H=1。
- C 的生命比例接口对上述非 `HealthState` 目标返回 false；C 不应把 H=1 默认奖励档误当成 60% 当前生命比例。

## 4. 供 C 复用的接口

本批提供最小接口，不搭通用战斗框架，也不实现 C 的 60% 重度或回血/8 秒窗口：

- `PlagueHealthPolicy.CaptureStandardDamageEndurance(Creature creature)`：返回固定 H 代理。
- `PlagueHealthPolicy.TryGetHealthFraction(Creature creature, out double fraction)`：可读取时返回归一化当前生命比例并返回 true；无法提供时返回 false。
- `PlagueSystem.TryGetInfectionRewardSnapshot(AbstractCreature creature, out PlagueRewardSnapshot snapshot)`：取得感染状态的不可变快照。
- `PlagueRewardSnapshot.Severity` 与 `PlagueRewardSnapshot.Multiplier`：快照中的严重度与对应 1/1.5 倍率。
- `PlagueRewardRules.Snapshot(...)` 与 `PlagueRewardRules.Apply(amount, snapshot)`：统一快照和倍率入口。

C 应在事件开始前保存快照，再用快照倍率结算对应事件；不要从 2 倍 DOT 伤害反推 3 倍信仰收入。窗口没有成功伤害则没有脉冲收入；窗口内外部击杀仍由统一死亡入口按感染归属正常结算一次。

## 5. A 资源恢复入口

- 保留 `Plugin.RecoverFaith` 作为唯一恢复入口，`PlagueSystem` 继续通过现有 `Func<Player, double, double> recover` 委托调用。
- 不直接改食物槽/HUD、不另建 FaithState、不把溢出存入银行。
- A 当前 main 结转规则仍以 10 为新档/旧档缺失默认值及最低结余；竞技场仍按原配置初始化。B 不修改这些行为。
- `GiveFaith` 仅向存活的 Radiance 玩家调用恢复委托；死亡玩家不获回馈，也不会复活。实际到账仍由 A 的 FaithState 100 上限裁剪。

## 6. 定向测试覆盖

新增纯逻辑案例 `tests/PlagueRewardCases.cs`，并注册到 `tests/Program.cs`：

- 六个 H 示例值。
- 可调系数、基准上限和最小 1 点。
- Light 1 倍、Heavy 1.5 倍。
- 基准 5→7.5、基准 30→45，验证重度乘数在取整/上限后应用且不二次取整/封顶。
- 满信仰不存溢出，零信仰不恢复。

扩展 `tests/Native/PlagueSeverityBoundaryCases.cs`：

- 使用实际 `SkillEffectMath.Hit` 触发未感染 Radiance 直杀的 killTag 路径（Arena 会话避免剧情感染宿主介入）。
- 已感染目标由首次感染者领取，即使最终 killTag 是第二位 Radiance；重复 `Die` 仍只领取一次。
- 重度感染死亡 5→7.5。
- 自然死亡、非 Radiance killTag 不奖励附近 Radiance。
- 死亡所有者不获回馈且不复活。
- H 不受当前剩余生命和原生 `Die` 内模板变更影响；非 HealthState 默认 H=1。
- C 的生命比例与严重度快照接口可读取，旧快照不会被后续升级修改。

因构造函数参数增加，同步更新 Native/RangeNative 既有夹具中的构造调用；没有改变这些夹具测试的其他行为。未重跑 A 的整组 carryover 测试。

## 7. 执行结果与环境缺口

当前网页执行环境没有 .NET SDK/运行时，也没有 Rain World、Unity、BepInEx 游戏程序集：

- `dotnet --info`：`dotnet: command not found`。
- `csc`、`mcs`、`msbuild`、`pwsh` 均未找到。
- 因此没有运行 `dotnet run --project tests/FaithTests.csproj -c Release`，也没有运行 `dotnet build src/Radiance.csproj -c Release`、`dotnet build tests/Native/PlagueNativeTests.csproj -c Release` 或 Native/RangeNative 脚本。
- 纯逻辑和 Native 测试代码已添加，但不能标记为通过；Release API 编译未运行。
- 未反复重试环境检查；未访问本机 D 盘/Steam 路径，未下载商业 DLL，未创建 DLL 桩，未启动游戏。
- 未运行全套 `build.ps1`、无关测试、全物种矩阵、压测或游戏验收。

## 范围边界

本批没有实现 C 的 60% 重度/回血/8 秒窗口，没有改 A 的信仰结转、存档格式、休眠提交时序，没有改被动伤害、抗暗、技能输入/领悟、视觉、音效或私有素材。
