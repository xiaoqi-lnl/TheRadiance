# A 批交接报告：4／7／10 级抗黑暗

## 仓库与交付

- 仓库：`xiaoqi-lnl/TheRadiance`
- 起始默认分支：`main`
- 起始基线：`30b1c022a1019ebe7e3b416e3d80c20dcf1ad9c6`
- 工作分支：`codex/combat-feedback-A-20261205`
- PR：[#5 feat: map darkness effects to current divine tier](https://github.com/xiaoqi-lnl/TheRadiance/pull/5)
- PR 状态：Open，目标分支 `main`；未合并、未部署。
- 模型限制：当前会话实际模型为 GPT-6.2；此网页环境不能切换到任务书指定的 GPT-6-Luna／low，因此按当前可用模型执行，不声称使用了指定模型。
- 代码与测试提交链：`9ba077875e854ff44ecf50d98cc18665f87cbe71`、`2fefa8793f935463a121f4a75e1219fd2d698da2`、`8f3630d3b1aa6926d61d2ff84c079c4dc20e3126`、`a21889249d800f19ec8a6a9307e154a0fe05288b`、`e54a3ab8d046fc70fd4a3eedd96b2789d8dc2f8f`。本报告不写入自身提交号；PR 页面显示包含本报告更新后的最终 HEAD。

## 实现内容

- 新增 `DarknessRules.EffectiveTier(environmentTier, divineTier)`，按任务书实现 1～3／4～6／7～9／10 级映射；当前等级通过 `DivineProgression.TryGetTier` 读取，无法读取时回退环境等级，不赠送免疫。
- `DarknessSystem.Profile` 统一向技能费用／伤害／额外前摇、移动、飞行预算、颤抖、喘息与输入打断提供有效等级。有效等级 0 直接返回 `DarknessProfile.Normal`，移动也绕过可配置 Tier0 乘数。
- 环境采样 Band、阈值与滞回未修改；HUD 保留环境等级，并显示 `DARK 3→2` 或 `DARK 3 IMMUNE`。
- Tier3 退出时清除活动中断锁。若按键仍按住，保留独立的真实松开保护；物理松开后下一次新按下正常生效。
- 技能、激光、飞剑与传送准备过程按当前有效 Profile 更新黑暗快照，只调整剩余黑暗增加前摇；保留基础前摇及已用时间，费用在最终提交时按最新 Profile 计算。已发射物不回写伤害。
- README 增加等级映射说明。
- 测试更新复用既有 `DarknessPure`、`Native`、`RangeNative` runner；没有新建测试工程。

## 定向检查覆盖（已加入，尚未执行）

- 纯规则：1／4／7／10 级 × 环境 0～3 的 16 个映射断言；7→6 与 10→9；准备快照调整；Tier3 输入锁清理与真实松开保护。
- Native：有效 Profile、Tier2 全套参数、Tier0 Normal、HUD、移动、飞行预算、Tier3 中断退出、激光准备快照更新。
- RangeNative：当前神力等级夹具校准；飞剑准备中切换 Profile；排队 Orb 使用最终 Profile；传送准备中及预览到释放之间切换 Profile。

## 实际验证结果与环境限制

- 已执行环境探测：`dotnet --info`。结果：`bash: dotnet: command not found`；当前执行环境没有 .NET SDK。
- 因 SDK 不存在，未执行 `dotnet run --project tests/DarknessPure/DarknessPure.csproj -c Release`。
- 因 SDK 及 Rain World／Unity／BepInEx 游戏程序集不可用，未执行 Native／RangeNative runner，也未执行 `dotnet build src/Radiance.csproj -c Release --no-restore`。仓库项目需要外部游戏依赖目录；没有下载商业游戏 DLL、添加桩程序集或将未运行的检查标记为通过。
- 仓库未配置可复用的 `.github/workflows` CI 工作流。
- 因此：本批代码与定向测试已提交 PR；纯规则测试、原生 API 编译和实机视听验收均未确认通过。需要在具备游戏依赖的本地环境对 PR #5 的同一最终 HEAD 执行对应检查后再合并。

## 素材与操作边界

- 本批没有新增、修改或提交 PNG／WAV、私有皮肤、凭据、游戏 DLL 或构建产物。
- 未启动游戏、未修改真实存档、未部署、未自动合并。
- A 批到此停止；B 批须在用户合并 A 后从最新默认分支开始。
