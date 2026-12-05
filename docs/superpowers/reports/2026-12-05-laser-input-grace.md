# L-first 激光输入容差：实现与关键证据

## 交付内容

基线：`60b7c90c75d0d5c396dbb3ca1c92df915784fe74`；分支：`codex/laser-input-grace-20261205`。

- 方向先按：L 仍立即开始激光预警。L 先按：仍按住 L 时，前 0.1 个有效模拟秒内可补方向，选定后只触发一次并锁定八向方向。
- 40Hz 边界：第一次 L 样本为起点，第五次样本相隔 0.100 秒，仍可选激光；再晚一个 tick 固定为 Orb。Orb 原始计时不重置，第 14 次有效更新达到原有 0.35 秒，不变成 0.45 秒。
- 在现有 Orb 手势中增加短暂待选标志，保留原房间取消、初始蓄力独占、Throw 真实松键、暂停观察和流式 Orb 生命周期。没有第二套输入队列。
- 各分支同时要求起手时可用、选定时仍可用。实际 PlayerUpdate 在待选期间重新检查领悟、费用和技能冷却；忙碌、锁控、冲突也取消本次待选。拒绝后不退回另一技能、不等待条件恢复自动补发。
- Orb 自身冷却或费用拒绝不会提前否决可用的晚补方向 Laser；Orb 连发检查只处理已完成首次蓄力的手势。条件在窗口内恢复但起手时不可用，提示 `SKILL: RELEASE L`。
- README 已更新当前输入说明。历史计划正文未改写。

## 关键纯状态检查

```powershell
dotnet run --project tests/FaithTests.csproj -c Release --no-restore -- 'L grace:'
```

最终 **15/15**：方向先按、L 先按、0.100 秒含边界、0.125 秒后固定 Orb/0.350 秒首次出球、早松键、选定拒绝不排队、两种技能各自冷却的可用替代、初始不可用不缓冲恢复、I 优先/初始独占、Throw 真实松键、冻结/冻结中实际松键、锁控/冲突、忙碌、取消。

最初 RED 为 8/14；加入忙碌反例后该单例 RED 为 0/1；修复后上述 15/15。日志：`artifacts/laser-input-grace/pure-red.log`、`busy-red.log`、`pure-final-green.log`。

## 两个直接修改的旧契约用例

旧用例原先在恰好 0.100 秒加入方向，现已把“已经锁定 Orb”的前提移至 0.125 秒，仍保留总计 0.350 秒。

```powershell
dotnet run --project tests/FaithTests.csproj -c Release --no-build -- 'Direction added after grace'
dotnet run --project tests/FaithTests.csproj -c Release --no-build -- 'I pressed during initial Orb charge'
```

各 **1/1**。日志：`orb-lock-contract-green.log`、`initial-orb-i-contract-green.log`。

## 实际 PlayerUpdate 入口检查

```powershell
& ./tests/RunPlagueNativeTests.ps1 -Filter 'L grace PlayerUpdate'
```

最终 **1/1**，只运行新增的这个过滤用例。它调用真实 Plugin.PlayerUpdate 与真实权限/信仰状态：晚补方向进入 Telegraph，实际出光只扣 6（20→14），方向不改、长按不重复；Orb 冷却/昂贵 Orb 不提前拒绝有效 Laser；待选时失去领悟或资金会拒绝；真实 Laser 冷却拒绝不排队；Orb 冷却在窗口内恢复也不缓冲；运行时冲突和换房取消。

使用原有官方 Unity 隔离脚本；物理按键由现有夹具边界输入，权限没有用假布尔值代替。最终输出记录在 `artifacts/laser-input-grace/native-final-isolated-green.log`。原脚本使用 Write-Host，其信息流绕过了最初的 Tee 管道；该日志注明来自工具输出的转录，不是额外重跑。

## 受影响 API 与测试编译

```powershell
dotnet build tests/Native/PlagueNativeTests.csproj -c Release --no-restore --nologo
```

最终成功，**0 警告、0 错误**；项目引用同时编译 `src/Radiance.csproj`。日志：`artifacts/laser-input-grace/native-final-isolated-api-build.log`。

候选 DLL：`src/bin/Release/net48/TheRadiance.dll`；同一次项目自带 StagePlugin 将它放入本工作树的 `mod/newest/plugins/TheRadiance.dll`。未复制到游戏已安装插件入口。

## 过程中修正的失败与范围

- Native 首次编译有夹具私有成员访问拼写错误，修正为测试夹具只读属性后，RED 如预期失败于晚补方向未进入预警。原始/修正编译日志分别为 `native-red-build.log`、`native-red-build-fixed.log`。
- 直接复查发现待选时忙碌会错误选 Laser、未蓄满时连发反馈会误报 Orb LOW FAITH；均先记录反例，再修复相应分支。
- 后一次 Native 失败“late Laser cooldown refusal lost feedback”来自测试配置污染：昂贵 Orb 子场景自动保存了共用测试配置，后续夹具继承费用。新用例改用任务内配置目录并禁用自动保存；旧调用默认路径/行为保留。早先生成的测试 cfg 已移入本任务 artifacts，未触及游戏配置。
- 按用户要求未运行 full suite、build.ps1、物种/房间/美术/音频矩阵，也未启动游戏或部署。历史 `FaceLaserInput.ThrowConflictReader` NRE 是另一缺陷，本次不修改、不宣称已解决全部漏施法。

下一步由父代理做一次只读代码审查；如有直接问题由本实现 owner 修复。部署须另行确认并重新检查实际安装基线。
