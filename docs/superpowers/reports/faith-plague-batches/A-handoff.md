# A 批交接报告：信仰跨回合结转

## 基线与交付

- 仓库：`xiaoqi-lnl/TheRadiance`
- 开发分支：`codex/faith-plague-A-20261205`
- 初始默认分支 base（开始检查时的精确 HEAD）：`34c2c239cbafbe99766132017c6ab8171c85a965`
- 开发期间默认分支前进至：`7a52ec786c06c44bd314974fb14e3f17b6934e50`（相对初始 base 前进 17 个提交）
- 已核对这 17 个提交的文件变更与 A 批文件无重叠；开发分支已基于最新默认分支重新落树，当前不落后于 main。
- 代码提交 SHA：`51145ff217e1d660c384eb04edd1c665ea649f2f`
- 本报告不记录自身提交 SHA；最终分支 HEAD 以网页交付为准。`PR10 f799d03e` 及其旧审查对应的是 1 点基线；本地 10 点修订是后续独立变更，不代表原提交已包含该规则。
- 模型偏好：任务书指定 Luna low；当前网页执行环境不能指定模型档位，因此本批无法设置 Luna low，未声称使用该档位。

## 2026-12-06 本地10点修订

本节是固定现装基线 `b6ca7faa95873898927bf7acfd9b903ac1a84e45` 上的独立本地修订；PR10 `f799d03e` 和旧审查仍对应原1点规则，不能视为已经包含本修订。代码与规则见本节更新内容。定向纯逻辑 carryover 组 5/5、Native Release 构建（含产品 API 编译）0警告/0错误、四个 carryover Native 边界案例 4/4 通过。完整逐条日志：`D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\faith-floor-ten-20261206\faith-floor-ten-checks.log`。

## 实现内容

### 1. 精确信仰规则

新增 `src/FaithCarryoverRules.cs`：

- 正常休眠扣除量固定为 60。
- `nextFaith = max(10, F - 60)`。
- `60/65/70 → 10`、`75.5 → 15.5`、`100 → 40`。
- 仅接受成功结算前的 F 在 60～100 范围内；不合规值不写入。
- 使用 `decimal` 和 `InvariantCulture` 序列化，不从食物槽/HUD 的整数镜像反推。
- 记录版本和键名为 `THERADIANCE_FAITH_CARRYOVER_V1_SLOT_<playerNumber>`；值分隔符沿用原生扩展字符串格式 `<dpB>`。
- 新写入合法结余范围为 10～40。读取仍按 V1 旧下界 1 解析；既有 1～不足 10 的合法余额在活动状态读取时提升为 10，>=10 的小数精确保留。缺失、版本不匹配或格式/数值异常的记录不被采信，读取默认值为 10。

### 2. 正常剧情存档

新增 `src/FaithCarryover.cs`：

- 记录放在 `SaveState.miscWorldSaveData.unrecognizedSaveStrings`，随正常剧情 SaveState 序列化。
- 不写入 `DeathPersistentSaveData.unrecognizedSaveStrings`，不占用永久技能领悟标记。
- 若新存档尚无 `miscWorldSaveData` 容器，按原生 `MiscWorldSaveData(SlugcatStats.Name)` 构造入口初始化；若正常存档扩展列表不可用，会记录一次错误日志，不静默切换到永久存档字段。
- 以 `RainWorldGame` 为会话键、`playerNumber` 为玩家槽键，保存本轮活动的 `FaithState`。同一游戏会话内重复构造/重新实体化会复用同一槽的状态。
- 提交时只处理当前 `game.Players` 中已实体化、存活、属于辐光角色且有有效槽号和活动信仰状态的玩家。
- 缺席玩家不写入、不清零、不合并；每个槽独立更新。重复槽只处理一次，并由会话内 `CommittedSlots` 阻止重复提交。

### 3. 精确快照与提交时序

- `src/FaithState.cs` 新增 `ExactRemaining` 和 `FromExact(decimal, ...)`，直接读取/恢复内部 decimal 余额。
- `src/Plugin.cs` 的 `StateFor`：辐光剧情优先读取槽位结余；无记录旧档和新档从 10 开始。辐光竞技场、其他角色仍走原来的 `InitialFaith` 配置初始化分支。原生食物 HUD 仍只是镜像，没有增加 `AddFood` 或二次扣粮。
- `src/DivineProgression.cs` 的真实提交入口是 `SessionEnded`：
  1. 先经过原有 `ProgressionSessionGuard` 防重复入口。
  2. 根据既有 `pendingHibernation` 标记确认避难所门确实完成关闭，并排除 spinning-top 结局。
  3. 仅当 `survived && shelterClosed && !newMalnourished` 时调用 `FaithCarryover.CommitSuccessfulHibernation`。
  4. 该调用发生在原生 `orig SessionEnded` 之前，因此读取的是原生休眠/结算进一步处理前的 `FaithState.ExactRemaining`。
  5. 原生 `orig` 随后执行既有剧情保存；结余已写入其正常 `MiscWorldSaveData`。
- 死亡、退出（没有成功休眠标记）、失败/营养不良休眠及非正常结局不会提交新结余；死亡重试继续读取上一次成功记录。
- 没有改变被动消耗、冥想回复、黑暗扣除、信仰归零死亡、休眠资格或永久技能规则；没有添加出生免耗保护。

## 定向检查覆盖

### 已加入的纯逻辑案例

`tests/Program.cs` / `tests/FaithTests.csproj`：

- 60、65、70、75.5、100 五个结算值。
- decimal 记录序列化/解析及恢复到 `FaithState` 后的精度。
- 更新一个玩家槽时保留其他槽。
- V1 的 1、7.5、9.9 余额读取提升至 10；>=10 小数及 40 精确保留；写低于 10 拒绝。缺失、非法数值、非法槽记录默认 10。

### 已加入的原生边界案例

`tests/Native/ProgressionBoundaryCases.cs`：

- 辐光剧情无记录时从 10 开始；同一会话同一槽复用同一个活动状态；不同槽状态隔离。
- 成功休眠时两个玩家槽分别结转 75.5→15.5、100→40。
- 使用原生 `MiscWorldSaveData.ToString()/FromString()` 做扩展字符串往返检查。
- 确认结余标记不进入永久 `DeathPersistentSaveData` 字段。
- 重复 `SessionEnded` 不会再次扣除 60。
- 死亡、没有休眠标记的退出、营养不良/失败休眠保留最近一次成功记录。
- 缺席的第二玩家槽不会被第一玩家覆盖。

## 执行结果与环境缺口

本云端执行环境没有 .NET SDK/运行时，也没有可用于本项目的 Rain World/Unity/BepInEx 游戏程序集：

- 已尝试命令：`dotnet --info`。
- 实际结果：`bash: dotnet: command not found`。
- `command -v csc`、`mcs`、`mono`、`pwsh`、`msbuild` 均未找到可执行文件。
- `tests/FaithTests.csproj` 目标为 `net10.0`。
- `src/Radiance.csproj` 目标为 `net48`，需要 `Assembly-CSharp.dll`、UnityEngine、BepInEx 等 Rain World 安装程序集。
- `tests/Native/PlagueNativeTests.csproj` 同样依赖 `Assembly-CSharp.dll`、`HOOKS-Assembly-CSharp.dll`、`BepInEx.dll` 和 `UnityEngine.CoreModule.dll`；原生运行脚本为 `tests/RunPlagueNativeTests.ps1`。
- 因缺少执行环境，以下均未运行：`dotnet run --project tests/FaithTests.csproj -c Release`、`dotnet build src/Radiance.csproj -c Release`、`dotnet build tests/Native/PlagueNativeTests.csproj -c Release` 及原生边界脚本。
- 没有运行全套 `build.ps1`，没有运行无关 Native/Range/Pure/Audio/压测/矩阵，也没有启动游戏。
- 未搜索本机 D 盘或 Steam 目录；未下载商业 DLL、未创建 DLL 桩，也未将未运行项目标记为通过。

因此，本交付包含代码与定向测试用例，但不宣称纯逻辑测试、原生测试或 Release API 编译已通过。实机验收和本地 API 补测留给用户安排。

## B 批接入说明

### Recover 入口

`Plugin.OnEnable` 已将 `RecoverFaith` 方法组传给 `new PlagueSystem(IsRadiance, RecoverFaith, ...)`；`PlagueSystem` 持有的入口类型为 `Func<Player, double, double> recover`。

B 批击杀 Recover 应调用现有委托 `recover(owner, amount)`，不要自行修改食物槽、HUD 或另建一份信仰状态。该委托通过 `StateFor` 获取本批维护的同一玩家槽活动状态，返回实际恢复量；A 批没有实现击杀奖励。

### 拒绝恢复条件

- `RecoverFaith` 对非辐光玩家或 `player.dead` 返回 0。
- `FaithState.Recover` 在 `deathRequested` 已置位或余额已归零时返回 0。
- 该入口不会复活死亡玩家，也不会清除死亡请求。

### A 批模块所有权

B 批应将以下文件视为 A 批负责的结转边界；如需改动，先协调，不要另建并行状态/存档逻辑：

- `src/FaithCarryoverRules.cs`
- `src/FaithCarryover.cs`
- `src/FaithState.cs` 中的精确余额接口
- `src/Plugin.cs` 中的剧情初始化与 `StateFor` 路由
- `src/DivineProgression.cs` 中的剧情会话绑定和成功休眠提交
- 本批对应的纯逻辑及 Native 边界测试

B 批只需通过现有 `recover` 委托发放击杀恢复；不要把击杀收入写进跨回合记录，也不要修改本批的成功休眠提交时序。
