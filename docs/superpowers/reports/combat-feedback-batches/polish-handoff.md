# 实机反馈修正交接：冥想与激光粒子（部分完成候选）

## 基线及边界

- 默认分支 main，实际起始 HEAD：`8ccf10dc46852ca5eae5894948346e8046461a3a`，与任务书参考快照一致。
- 工作分支：`codex/meditation-presentation-polish-20261205`。报告自身提交号以 PR HEAD 为准；报告前 HEAD 为 `9add2e570271c58edd39819b57065ca92e4efcb4`。
- 已核对入库 A/B/C-handoff 和当前实现；根及 src 的 AGENTS.md 返回 404。
- 当前会话为 GPT-6.2，无法切换为任务书指定的 Luna low 或调用独立 SOL6.1 high 审查；以下静态核对为同一实现者自查，不是独立审查。

## 四项状态

| 项目 | 候选状态 |
| --- | --- |
| 亡怒滤镜橙色空间遮罩 | 待参考：未取得清晰参考画面或原始遮罩，未修改 C 批均匀滤镜。 |
| GG_Radiance 开场羽毛 | 待参考：未取得足以核对运动及分布的片段／场景参数，未修改 C 批羽毛演出与24片上限。 |
| MeditationStart 防重叠 | 已写代码及定向测试，未编译／试听，原生句柄适配尚待核验。 |
| 激光32→64 | 已修改唯一数量常量和旧32/48断言，静态差分确认其他参数未变；未执行原生测试。 |

## 实现和接口

- `LaserGoldParticles.ParticleCount` 从32改为64；同一粒子数组、精灵分配及沿可见射线分层取样复用该常量。颜色、Futile_White、大小、寿命、透明度、旋转、运动和图层代码逐字保持。FaceLaser 本身未修改。
- `MeditationAudioOccupancy` 使用独立的每玩家占用，优先采用 AbstractCreature 身份；仅原有满级真实开始边沿调用，退出／换房／掉阶不清空仍活动的占用；不补播、排队或重新触发已拒绝的边沿。实际完成时释放；会话清理调用自有播放的释放动作。原有冥想边沿、淡入淡出、HUD、滤镜、羽毛代码不变。
- `SkillAudio.StartMeditation` 为窄接口，复用现有 DispatchIfReady、PCM16 和原生 clip plan；返回播放活动及停止动作，而不是将公开 Play 的 bool 解释为播放成功。音量0、缺素材、未加载、没有有效监听者均不创建占用。其他事件、公开枚举与 Play 保持原代码。
- 原生适配策略：在同一房间选择一个监听者；单监听者沿用 Room.PlaySound，多监听者尝试原生位置播放重载，只派发一次。调用前后捕获原生 SoundObject 活动列表新增句柄，优先匹配实际加载 clip，单一不可读 clip 的新增原生句柄作为候选回退；异常后在 finally 捕获，不再派发。以活动句柄／AudioSource 播放游标判定结束，不以固定秒数或模拟 tick 计时；保留暂停时非零游标和原生句柄。仅在会话清理时停止自己捕获的声音。
- **原生适配风险：** 当前未有合法游戏程序集核实 VirtualMicrophone 活动集合、音源成员、位置播放重载、同步创建及释放行为。若句柄／必要成员不可用，当前候选会对该事件降级静音并诊断，而不是猜测时长；这可能使有正确 WAV 的冥想起手声也静音。原生列表的生命周期、池化、多镜头单监听者路径、异常后新句柄归属、音源实际暂停以及退出清理必须在真实依赖环境验证，不能将本候选标记为完成或可部署。多摄像机路径选定监听者的决定是实现者作出的；尚未实机验证。
- 更新 README、音频文档及素材说明；未提交 PNG/WAV 或商业原版资源。

## 实际证据与必要检查

- GitHub compare（报告前候选）：ahead 11 / behind 0，9个文本文件；不涉及 Plugin、技能命中／输入／伤害／解锁或 A 抗暗文件。
- 已执行静态源码核对：激光源码只替换数量常量；Overlay 完全一致；MeditationEdge/MeditationViewport 完全一致；SkillAudio 原有公共及其他事件代码保持；生产边沿接入占用、会话清理、64断言、无补播测试、多玩家隔离测试存在。全部静态检查通过；不等同编译或测试运行。
- 环境探测：无 dotnet、mono、csc；项目引用 Rain World／Unity／BepInEx 游戏程序集（当前无合法本机依赖）。未执行 Release 编译、Native runner 或实机验证；没有下载商业 DLL 或搭替代桩环境。
- 已扩展既有 Native 的 C meditation presentation 组：实际 PlayerUpdate 的可控播放活动、停止重开拒绝、结束不补播、新边沿、降升阶、缺音、会话清理；独立的生产占用对象检查多玩家隔离及完成状态。现有 B combat feedback 精确64断言保留原有命中、暂停、创建及生命周期检查。可控播放状态只验证生产占用及接线，不验证真实音频适配。
- 本地具备合法依赖时对同一候选执行一次 `dotnet build tests/Native/PlagueNativeTests.csproj -c Release`，使用现有 `tests/RunPlagueNativeTests.ps1 -Filter "C meditation presentation"` 与受影响的 B combat feedback 定向案例；按任务书不运行完整 build.ps1 或全套测试。在素材与用户授权齐备后，再进行短场景视听对照（尤其 native handle 获取、暂停与音频播放进度）。独立 SOL6.1 high 审查未执行。
- 视觉项需要提供亡怒实际覆盖区／轮廓／过渡参考、无上辐光开场羽毛片段或原始粒子设置；只记录可证据化参数，保留羽毛 PNG 路径及24片预算。不宣称已复现原版，也不公开原版纹理。

## 停止点

提交一个草稿 PR 供继续核验与补参考，不自动合并或部署。未启动游戏、写真实存档、修改 live 配置、改私有皮肤／素材、复制 DLL 或改 modinfo。本机后续部署仍应保留已有 checksum_override_version=true 修正。未验证或待参考事项独立记录，不继续无目的加测。
