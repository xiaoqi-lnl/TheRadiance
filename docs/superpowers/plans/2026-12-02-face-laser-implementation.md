# Face laser implementation record (2026-12-02)

基线 `856f2d4`，独立 worktree `codex/face-laser-20261202`，候选 0.6.0。范围仅本地代码、测试、说明与完整构建；未部署、未启动游戏、未推送或合并。实现者未自行提交；主智能体验收后将候选提交到当前本地独立分支。

## 决策与实现

- `Plugin.PlayerUpdate` 是唯一攻击仲裁入口。方向＋L 新按下沿起手；无方向不抢投掷。预警、出光及该帧有效意图优先于投掷；施法期间新按住投掷会重新锁住，必须观察到原生 controls.GetActive()/GetButton(4) 真实释放才解锁。Unity L 与当前冥想键或 controls.KeyboardThrow 冲突时告警并禁用激光，保留旧操作；动态重绑逐帧重新判断，冲突期间继续观察 L。
- `FaceLaserState` 管理按键边沿、投掷释放锁、预警/闪光/冷却；实际模拟 tick 推进时间，真实 `RainWorldGame.Update` 暂停入口只观察物理 L，绝不推进状态。资格失效（含避难所门运动）在暂停检查前取消预警。游戏会话关闭时按所属游戏清理效果和状态；停用插件同样解绑与清理。
- 预警位置跟随 `PlayerGraphics.head.pos`，缺失时回退身体块；出光时锁定头部/眉心原点及八向世界射线。生产 `FaceLaser` 用同一 Futile 对象绘制金边、白芯和四个确定性火星；所有 sprite 共用模拟计时、清理拥有者。Futile 的矩阵将 `rotation` 反号，代码使用负 `atan2` 以保证渲染端点与命中方向一致。
- 固定全房线段，穿过地形，宽度配置为 8px。目标过滤复用 `FlyingSword.IsTarget`，每个身体块中心须落在房间矩形内，再做有限宽射线命中与生物去重。命中调用 `SkillHit`、`SetKillTag` 和原生 `Creature.Violence`。
- 费用出光前通过 `TrySpend`；4 信仰可打出最后一次攻击并立即走 `Player.Die`，零信仰时感染回款为0。原型伤害使用 Blunt、Damage=10、额外 momentum=null/stun=0；基础原生伤害仍有由伤害值产生的原生硬直。
- 版本同步到 0.6.0；无新增框架、图片或私有素材。

## RED/GREEN 与验证

- 前一候选的实际状态测试 RED 为 108/111，暴露三条按下沿/释放锁/节拍回归。独立审查另复现六项接入/生命周期/几何缺陷；针对每项补回归后修复。
- 修正 Futile 符号前，新增斜向矩阵端点测试 RED：RangeNative 25/26（右上 beam sprite 与命中方向相反）；改用负 `atan2` 后 GREEN 26/26。软件预览基于生产 sprites 与原生 Futile 旋转符号，见 `artifacts/face-laser-native-preview.png`。
- FaithTests：114/114。Native regression：28/28，实际调用 `Plugin.PlayerUpdate` 覆盖新施法期间投掷重按/真实释放、低费拒绝、暂停期间真实 `RainWorldGame.Update` 观察、昏迷、门运动、换房、投掷冲突/解除、Shutdown 的预警/Flash/暂停清理，以及4费归零真实 `Player.Die` 虚调用与零余额 `RecoverFaith`。
- RangeNative：28/28。调用生产 `Fire` 测全实心墙后的多目标、射线后方/旁侧、方向角落外 chunk、合法边界、去重与先感染后原生伤害；还调用真实 `Creature.Violence`。抗性夹具用非 `HealthState` 的原生 `CreatureState` 避免真实游戏随机数需求：`10 / baseResistance(2) / BluntResistance(5)=1` 低于死亡阈值2，未死；同条件 Blunt resistance=1 时归一化伤害5，实际调用 Die。此项证明安装版基础与Blunt抗性算术；不是完整绿蜥健康状态/游戏战斗模拟。
- 为避开测试宿主对 Unity 原生 `Random.get_value` 内部调用的 .NET JIT ECall 限制，`RunPlagueRangeTests.ps1` 只在隔离 `tests/RangeNative/bin/Release/net48/UnityEngine.CoreModule.dll` 副本中临时用 Mono.Cecil 将 getter 改成固定0.5，在 finally 按保存的原始字节恢复。安装程序集、`Assembly-CSharp.dll` 与原生 `Creature.Violence` 未修改。
- Native Plugin fixture 捕获并校验限定在 `UpdateMeditationLight` 的宿主 SecurityException（Unity-only LightSource边界）；激光仲裁/计费/Death路径在异常前实际运行。该异常之后的 `plague.PlayerTick` 不在 fixture 覆盖范围。
- 完整既有 `build.ps1` 最终日志与包路径记于 `artifacts/face-laser-build.log`；PNG 在 `artifacts/face-laser-native-preview.png`。未启动游戏、未部署，因此 Unity 实机手感与完整物种/HealthState抗性仍待后续实机验证。

## Integrated four-skill candidate

The original laser-only notes above describe the standalone producer candidate. In the current `codex/five-skills-20261202` integration, `SkillInputState` is the sole owner of physical L/I/Throw edges, I > L priority, gesture consumption, and true throw-release locks. `FaceLaserState` now owns only the laser telegraph/flash/cooldown timeline; its former input `Step`, throw-lock, and physical-key methods were removed. The accepted `FaceLaser` beam/hit/render implementation remains reused. L is shared: directional L selects Laser, while directionless L selects Orb immediately and blocks new sword input from gesture start. See the five-skill section in `docs/progress.md` and `README.md` for integrated controls, configs, and current verification.

