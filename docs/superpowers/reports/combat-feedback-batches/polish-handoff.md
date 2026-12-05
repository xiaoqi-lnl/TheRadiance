# 实机反馈修正交接：柔边流纹、开场飘羽、冥想音频与激光粒子

## 基线、代码及发布范围

- PR #8：`codex/meditation-presentation-polish-20261205`，base `8ccf10dc46852ca5eae5894948346e8046461a3a`。
- 原PR代码候选 `cfd3e47c28c1a00e5bbe74a2c9dd4df37fb33d19` 保留。本次追加已独立审查的3个本地视觉提交：
  - `13150aa5888dab33e03a6763a6bedb188c99b2dd`：亡怒风格柔边流纹、GG_Radiance参数适配飘羽。
  - `1466ef19b25cbc9771d69916fc13b50134fe4fd6`：修复原生TriangleMesh.alpha覆盖逐顶点透明度，保留软边。
  - `e17e16a537c66eae7e01661d1d6da0bad2d63558`：32条外缘短纹。
- 最终产品源码对应 `e17e16a`；后续本报告/README等提交仅更新文档，最终HEAD以PR为准，报告不伪造自身SHA。
- 不包含独立的业力图标放大/去框提交，不修改输入、伤害、神力/领悟、信仰、感染及私有皮肤。不复制私人PNG/WAV或商业原版纹理到公开仓库。

## 四项状态

| 项目 | 目前状态 |
| --- | --- |
| 亡怒风格橙色滤镜 | 已实现并完成本地视觉验收。63条柔边长流纹保留中央空白；另加32条短纹，全部几何留在对应屏幕最外10%边带。 |
| GG_Radiance开场飘羽 | 已按原始粒子参数适配双层预热、向下速度/重力、旋转、寿命透明度，保留24片预算及用户PNG比例/透明边；本地视觉验收通过。 |
| MeditationStart防重叠 | 代码及定向边沿/占用检查通过；本机原生句柄API/路由已核对；真实音频播放/暂停/完成与多人多镜头听感未专门验收。 |
| 激光32→64 | 数量常量与受影响定向案例通过；形状、颜色、大小、寿命、运动及命中规则不变。本报告不把视觉冥想验收扩展成激光密度验收。 |

## 实现与参考

- 滤镜使用原创程序化几何，参考用户空洞骑士实机截图及 `resources.assets/_GameCameras/HudCamera/fury_effects_v2` 的21片布局。初期UnityPy紧密图集导出存在UV失真，不以硬边三角PNG作为视觉真值，也未公开该位图。
- 橙色为#F4A04A、单纹峰值alpha不超过.18，.6秒淡入/.8秒淡出；每镜头独立、同镜头多人OR不叠加、HUD下方，暂停与换房/退出生命周期保持。
- 原生TriangleMesh在customColor模式下的alpha setter会覆盖全体顶点alpha。因此每帧生成软边alpha后逐顶点乘淡入权重，不通过mesh.alpha抹平，也不逐帧累计衰减。
- 32条短纹为上下各10、左右各6；法向长度为视口对应维度4%～9%，完整几何含宽度/弯曲均在外10%内。原63条长纹的位置、颜色、alpha及三角索引保持。
- 羽毛参考 `level459 GG_Radiance/Boss Control/feather_particles` 前后景系统2491/2490及其羽毛材质，而不是Roar爆发粒子。保留原寿命/旋转/向下初速度/重力/透明度曲线；原37+37上限适配为12+12。跨引擎单位换算和默认Unity重力假设见 `docs/meditation-visual-reference.md`。
- 私人羽毛文件仍为 `illustrations/radiance-meditation-feather.png`，本地用户图81×43 RGBA原样使用；缺图/损坏只取消羽毛，滤镜仍可用。素材不是云端构建前置，不随本PR发布。
- MeditationAudioOccupancy独立于冥想状态，按玩家身份占用；仅当前10级真实开始边沿尝试播放。松手、打断、降阶不清仍活动音频；结束不补播；会话退出只停止自己捕获的声音。其他事件/公开Play契约不改。
- StartMeditation选择一个有效监听者派发一次原生请求，捕获SoundObject/AudioSource句柄，按实际播放活动/游标跟踪，不猜时长。音量0、缺素材、未加载或成员不可用时安全静音；不将静音降级当作已成功播放。

## 有效验证证据（按候选区分，未重复无谓测试）

1. 原候选 `cfd3e47c`：本机真实游戏API Release编译0警告/0错误；C meditation presentation两案例2/2；B actual laser/spikes/rain hit audio指定案例1/1，含精确64粒子断言。GPT-6.1-SOL high只读独立审查无确认源码阻塞。
2. 软边修复候选 `1466ef1`：Release Native构建0警告/0错误；指定 `C meditation presentation: real edge, pause, rank, independent views and room reset` 1/1通过；断言半淡入峰值.09且软边中间值仍存在。独立SOL6.1 high确认P1原生alpha接线问题已关闭。
3. 外缘短纹候选 `e17e16a`：Release Native构建0警告/0错误、同一冥想指定案例1/1；两视口×两时刻检查全部新增几何边带/数量/覆盖；实际几何导出7980顶点、11400三角形，旧63路径与原快照一致；diff --check通过。独立SOL6.1 high无可行动问题，源码界限推导对任意动画相位成立。
4. 根代理实际查看由产品顶点/alpha/索引生成的离线WebGL滤镜预览及产品状态生成的羽毛样本预览；这些不是游戏截图。此前静态原生反编译已核对VirtualMicrophone、SoundObject、AudioSource成员与创建/移除生命周期，但不等于实际音频运行。

上述构建使用现有 `tests/Native/PlagueNativeTests.csproj -c Release`，定向检查使用现有 `tests/RunPlagueNativeTests.ps1 -Filter ...`。同候选既有有效结果复用；没有跑全套build.ps1、全部Native/Range/Pure/Audio或新建替代平台。日志保留于本地对应审查/实现记录，不提交游戏依赖或构建产物。

## 实机验收与待测边界

- 用户要求部署后，实际部署的是保留独立业力图标改动的集成提交 `4e6cb29cc27f2d0bc9b883163e81d0021b9aa9e0`。其视觉源码与本PR的 `e17e16a` 相同，差异仅为独立业力图标相关代码/测试。
- 用户随后明确回复“没问题”，覆盖本轮柔边滤镜、开场羽毛、32条外缘短纹。这里记录该视觉功能已验收，不冒称另一个不含业力图标的独立DLL做过同一次实机运行。
- 原生音频真实开始/暂停/完成、池化复用及多人多镜头听感仍待一次专门验收。已有C用例以可控播放活动替代最终发声委托，不能证明真实音频适配运行成功。激光密度的独立视觉验收也不在上述用户确认范围内。
- 本次仅将已有视觉源码及更新文档补到PR；不再部署或启动游戏、不改真实配置/存档/皮肤。未来本地部署仍须保留现装 `checksum_override_version=true` 启动修复，由单一部署者在游戏退出后备份操作。
