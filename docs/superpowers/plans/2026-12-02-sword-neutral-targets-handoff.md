# 飞剑允许攻击中立生物：跨对话交接

## 目标与授权
用户反馈飞剑不能攻击面条蝇，希望允许攻击中立生物。本对话只编写交接文档，不实现、不部署此项；由另一个对话接手。

推荐规则：自动锁定范围内最近的可攻击活物，不再要求它对玩家敌对；玩家（包括幼崽）、已认主或达到原版亲密阈值的友宠仍受保护。中立不等于友宠，不按物种硬编码面条蝇白名单。保持现有射程、遮挡、ripple层、伤害、消耗、冷却和感染行为。

## 工作区与协作边界
- 仓库：https://github.com/xiaoqi-lnl/TheRadiance
- 当前发布候选：`D:\Rain World Mods\TheRadiance-release-0.5.1`，分支 `codex/release-0.5.1`；公开提交基线 `881c99f512d3299ba7d8c53ff1fc8def827f0527`，Draft PR #3。
- 本文写入时，同一发布工作区有尚未提交的DMS默认皮肤绑定代码与文案，由原对话拥有。开始前读取最新git状态与提交；不要覆盖、清理、提交或部署另一对话未完成的变更。优先从已提交的最新候选另开 `codex/` 分支和独立worktree，明确整合来源。
- `D:\Rain World Mods\TheRadiance` 原开发工程有其他工作，只读参考，不原地修改。
- 默认cwd `E:\Hollow Knight Mods\重明` 是无关工程；命令显式设置正确workdir。D盘写入按当前沙箱要求请求工具提权。
- 用户规定：产品实现用 **GPT-6-Luna / low**；代码审查用 **GPT-6.1-Sol / high**。
- **代码可以公开，皮肤不能公开。** DMS皮肤、尾羽PNG、预览、带素材ZIP只能本地/私下朋友分享，不提交GitHub。
- 此交接不包含合并、推送、部署或启动游戏授权；执行对话根据其收到的授权决定后续操作。

## 已查明的现状
以下均为2026-12-02读取上述发布候选的结果，开始时核对最新代码：
- `src/FlyingSword.cs`：`IsTarget(Creature, Player)` 先排除跨房间、死亡、玩家、无身体块、不可被武器击中、异ripple层等，再调用 `TargetOverride`，否则调用 `IsHostileTo`。
- `IsHostileTo` 先通过friendTracker认主与SocialMemory双阈值保护友宠，再仅接受正强度 Eats/Attacks/Antagonizes/AgressiveRival，因而中立被拒绝。
- `FindTarget`、投射物碰撞、起点重叠和最终Hit共用 `IsTarget`。只改首次锁定而不改这些路径会出现“锁到了但打不中”。
- `src/PlagueSystem.cs` 感染时保存 `Host.OriginallyHostile = FlyingSword.IsHostileTo(...)`；`SwordTarget` 对本玩家拥有的感染返回该快照。只放宽未感染目标会导致中立第一次中剑感染后不再可被后续飞剑攻击。
- `src/SwordMath.cs`：`CanTarget(bool isPlayer, bool dead, bool hostile)`；`IsCompanion(bool recognized, double like, double tempLike)` 使用 `recognized || (like > 0.5 && tempLike > 0.5)`。
- `tests/Program.cs` 目前将 `hostile=false` 与“friendly”混为一谈；修改时须分别覆盖中立与友宠，而非直接删除保护断言。
- `src/Plugin.cs` 发射流程读取游戏投掷动作，`SwordAttackState` 默认伤害10、费用2、冷却0.4秒，射程800像素。无需改此流程或触碰DMS生命周期。

## 最小实现路线
- [ ] 读取完整 `FlyingSword.cs`、`SwordMath.cs`、`SwordAttackState.cs`、`PlagueSystem.cs` 的感染/剑目标回调及现有测试、README对应段落。
- [ ] 先加入会在现状失败的中立锁定/命中与感染后连续攻击回归；同时保留敌对与友宠保护控制组，记录RED。
- [ ] 将“是否友宠”与“是否敌对”语义分开：目标资格放宽为非受保护活物；不要把 `IsHostileTo` 的名称留着却改成“所有可攻击对象”。如感染快照改为原始可攻击资格，同步重命名字段/回调使用并验证语义。
- [ ] 在感染前记录正确资格，感染改变AI关系后仍可继续攻击原本可攻击的中立/敌对对象；感染前已是友宠的对象仍受保护。检查当前友宠判定是否需在快照回调前执行，避免旧快照绕过保护。
- [ ] 保持玩家/幼崽、死亡、不可武器命中、不同房间/层、遮挡等现有过滤；不改变瘟疫本身对友好/中立生物的感染规则。
- [ ] 更新测试名称和README飞剑段落，从“仅敌对、不打中立”改为当前真实规则。不要把已接受的飞行、瘟疫保护、尾羽或DMS默认绑定回退。
- [ ] 运行GREEN和实际游戏API编译，经SOL独立审查后再交付；部署/发布单独依据执行对话授权。

## 决定验收的场景
1. 面条蝇或等价中立目标在800像素内、同房同层无遮挡：可锁定、扣费并实际命中。
2. 原敌对目标仍可正常攻击；中立与敌对同时存在时沿用最近距离规则，不新增敌对优先级。
3. 中立目标第一次命中感染后，后续飞剑仍可锁定并命中；原敌对感染者也不回退。
4. 玩家、幼崽、friendTracker已认主友宠、SocialMemory like与tempLike都大于0.5的友宠，均不锁定/不误伤；仅一项高于阈值仍沿用原判定。
5. 友宠被冥想感染后仍不成为飞剑目标；不要因为感染内讧而失去友宠保护。
6. 墙后、超范围、死体、异房间、异ripple层及canBeHitByWeapons=false仍拒绝；发射与碰撞路径规则一致。
7. 无目标不扣费、暂停不推进、发射者死亡/换房清理等现有回归保持通过。

纯逻辑测试不能代替生产 `IsTarget`/瘟疫回调的组合回归；使用现有Native夹具验证真实代码路径。最终面条蝇的物种行为与画面仍须实机确认，报告清楚区分离线证据与游戏内观察。

## 复用现有验证入口
在执行工作区运行 `.\build.ps1`：已有纯逻辑、Native、Range及集成契约与游戏程序集编译。先用针对性测试定位，最后稳定候选完整构建一次即可。游戏引用默认来自 `D:\SteamLibrary\steamapps\common\Rain World`，本地NuGet源已配置，不必另建测试框架或安装全局依赖。

## 发给接手对话的提示
“请按本文件实现飞剑攻击中立生物，先核对最新代码与另一对话DMS绑定改动的归属。Luna low写代码，SOL6.1 high审查。保留友宠/玩家/幼崽保护，补齐感染前后连续攻击、锁定与碰撞同规则回归；皮肤不公开。先交付已验证代码及结果，合并/部署按本对话授权执行。”
