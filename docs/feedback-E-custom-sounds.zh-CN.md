# 辐光技能自定义音效：放置与接入

## 放 WAV

完整目录是：

`D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\soundeffects\`（其他安装位置请替换 Steam 游戏根目录）

把短的一次性 WAV 放在这个目录，默认文件名如下；改名时只用 `theradiance-` 前缀且不要使用下划线（包括 `_1` 这类数字变体），修改 `modify\soundeffects\sounds.txt` 对应行冒号右侧的基名，并放入同名 `.wav`：

| 成功事件 | 文件名 | 原来没有自定义音时 |
|---|---|---|
| 飞剑齐射 | `theradiance-sword.wav` | 保留现有投掷声 |
| 激光实际发出 | `theradiance-laser.wav` | 静音 |
| 光球实际生成 | `theradiance-orb.wav` | 静音 |
| 光球实际爆炸 | `theradiance-orbburst.wav` | 静音 |
| 地刺实际释放 | `theradiance-spike.wav` | 静音 |
| 剑雨实际释放 | `theradiance-rain.wav` | 静音 |
| 传送有效预瞄（每次独立手势首次变有效） | `theradiance-teleport.wav` | 静音 |
| 传送成功后现身 | `theradiance-appear.wav` | 静音 |
| 激光合法命中（每生物一次） | `theradiance-laserhit.wav` | 静音 |
| 满级真实冥想开始（每玩家上次播放结束后方可重开） | `theradiance-meditationstart.wav` | 静音 |

这两个别名对应用户原件：`radiance_teleport.wav` → `theradiance-teleport.wav`（传送消失前摇），`mage_lord_onscreen_appear.wav` → `theradiance-appear.wav`（传送成功后现身）。安装脚本将原件复制为别名，原件保留原名与原位；包中不包含它们。传送前摇只在同一手势首次出现安全目标、可用冷却且资金充足时请求一次，不等待 WAV 播完，不增加传送时长、费用或输入步骤。目标在同一手势中暂时失效再有效不会重复叠播；取消后重新按下可开始新手势。传送成功声只在实际位移成功后请求一次，失败/取消不补播；开局首次入镜不播放声音。

新制作的音效建议使用 PCM 16-bit、22.05 或 44.1 kHz、单声道/立体声、约 0.1–2 秒的 WAV。现有两个用户原件时长分别约 3.51 秒和 5.78 秒，本次保留原件并原样复制为本地别名；播放请求不会等待声音结束。文件应是完整音效，不需要带淡出循环；不要把占位或空文件放进去。`sounds.txt` 是映射唯一权威，且只能映射到不带下划线的 `theradiance-` 私有基名，以免和原生 `_数字` 变体命名冲突或拦截其他模组音效。启动期过滤会拒绝本模块 `theradiance-` 命名空间内带下划线的基名，其他模组的名称不受影响。首次放入或更换后，重启游戏让 Remix 重合并声音定义并重新加载 SoundLoader。此 mod 的 `checksum_override_version` 为 false，不需要额外切换禁用/启用。

没有 WAV 时技能仍按原有逻辑施放：飞剑回到当前投掷声，原本无声的技能保持无声。映射 WAV 缺失或 PCM16 结构无效时，早期原生文件资格 hook 会仅拒绝本模块 `theradiance-` 文件名，避免无效文件进入原生 SoundImporter；技能检查也会诊断并回退。结构有效不等于 Unity 解码成功；原生加载状态若为 Failed，技能保持原声/静音回退。SoundLoader 在启动合并阶段也会把缺少的文件记录到自己的错误列表（每个定义一次），这是可选文件缺失提示，不改变技能状态。

## 音量与映射

十个原生 SoundID 和文件映射在 `modify\soundeffects\sounds.txt`，每项 `vol=0.25` 是保守的游戏内 SFX 音量；该音量仍乘以游戏的 Sound Effects 全局音量。自定义音效行还固定 `pitch=1`、`dopplerFac=0`、`ignoreEffects=1`：原生 SoundLoader 以固定 1 倍音高解析、关闭 Doppler；`ignoreEffects=1` 会同时绕过 VirtualMicrophone 的游戏 timeSpeed 音高变化和 SoundObject 的低通滤波，因此这十种自定义声在水下也不会变闷。用户选择彻底锁定原音高与原音色，接受这十种自定义声不受水下低通滤波影响；其他游戏声音不变。`[SkillAudio] Volume`（0–1，默认 1）再作为整体乘数。要单独调一个事件，改它对应行的 `vol`；要更换对应文件，改冒号右侧的 WAV 基名，并同步让右侧名字和 `soundeffects` 中实际 WAV 一致。保留 `[ADD]`，它会追加到游戏/其他 MOD 的声音表，不覆盖全局表。本接口当前只接受标准 PCM16 WAV。

定义文件只有 sound ID 和声音基名，没有素材时 SoundLoader 会跳过不可用 trigger；接口先检查严格的 PCM16 WAV 结构，再检查原生 `SoundLoader.loadingDone` 与该 SoundID 的 `workingTriggers` 位，最后只通过一次 `Room.PlaySound` 请求派发；不会先调用会抽取随机音量/音调的 `GetSoundData`，也不会重复调用 `ShouldSoundPlay` 以免消耗额外随机状态。剑齐射调用方只在 `SkillAudio.Play(...)` 返回 false 时播放原来的投掷声，不能无条件同时播。

## 稳定事件 API

```csharp
SkillAudio.Attach(Config, modRoot, message => Logger.LogWarning(message));

if (!SkillAudio.Play(SkillSoundEvent.SwordVolley, room, self.mainBodyChunk.pos))
    room.PlaySound(SoundID.Slugcat_Throw_Spear, self.mainBodyChunk.pos, .6f, 1.4f);
```

`Plugin.OnEnable` 已在其他初始化与 `OnModsInit` 订阅之前调用 `SkillAudio.Attach`。实际插件位于 `...\the-radiance\newest\plugins\TheRadiance.dll`；从 `Info.Location` 推导模组根目录时先取 `Path.GetDirectoryName(Info.Location)`，再向上两级（`plugins` → `newest` → `the-radiance`）。不能等到第一次出招或 `OnModsInit` 后才注册 SoundID。当前原生调用链是 `ProcessManager.CleanSlate -> InitSoundLoader -> new SoundLoader`，随后 RoomCamera 创建 VirtualMicrophone 并读取该 loader；插件启用时注册早于进入游戏创建 SoundLoader。模块注册幂等。

`SkillSoundEvent` 的十项为 `SwordVolley`、`LaserFire`、`OrbLaunch`、`OrbExplosion`、`SpikesRelease`、`SwordRainRelease`、`TeleportWindup`、`PlayerAppear`、`LaserHit`、`MeditationStart`。飞剑齐射在一次成功 volley 后派发，替代当前投掷声；`SkillAudio.Play` 返回 false 时仅回退到原声 `.6f, 1.4f`。激光在实际 Fire 锁存后派发；光球、地刺、剑雨在费用成功且对象加入房间后派发；光球爆炸只在幂等爆炸完成路径派发。传送前摇在首次有效预瞄时派发，现身声只在实际传送成功后派发；开局首次入镜不发声。取消、目标丢失、费用不足、冷却中及死亡/换房销毁不派发。不要从 Draw、相机回调、雨 lane 或每把飞剑重复调用。`Room.PlaySound(id, position, volume, pitch)` 是 Rain World 的原生定位音效入口；它会按游戏的虚拟麦克风/相机混音契约路由，本模块每个事件每个成功边界只请求一次。

本模块只接受位置和事件，不加载常驻 AudioSource、不做循环或热重载。音频测试的合成音及用户 WAV 的临时别名副本只写入忽略的 `artifacts/feedback-E-native-tests`；正式原件保持原名、原位，任何 WAV 都不进入公开包。

B 批：激光仍播放释放音；合法命中按生物去重，在伤害前捕获命中块位置，伤害后请求一次 `LaserHit`。地刺／剑雨在真实命中后请求原版 `SoundID.Spear_Stick_In_Creature`（0.6 音量、1 音高），不经过自定义 WAV 检查；光球、飞剑、瘟疫不增加此声。公开仓库不包含这两项私人 WAV；C 批在真实冥想开始且当前10级时每玩家派发一次 `MeditationStart`；持续冥想、暂停恢复和9→10冥想中升级不补播，缺WAV静音。本轮仅 MeditationStart 增加按玩家隔离的原生播放占用；松手、打断、掉级均不释放正在播放的占用，结束后仅新合法边沿可播。原生句柄不可用时仅该事件静音；适配成员与路由已对本机原生API核对，实际音源播放、暂停、完成及多镜头听感仍待专门实机验收。现有 build.ps1 与 package-friends.ps1 已显式打包声音映射、素材 README 和本说明，无需增加私有 WAV 到清单。
