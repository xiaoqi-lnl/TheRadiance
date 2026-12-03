# 辐光技能自定义音效：放置与接入

## 放 WAV

完整目录是：

`D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\soundeffects\`（其他安装位置请替换 Steam 游戏根目录）

把短的一次性 WAV 放在这个目录，默认文件名如下；改名时只用 `theradiance-` 前缀，修改 `modify\soundeffects\sounds.txt` 对应行冒号右侧的基名，并放入同名 `.wav`：

| 成功事件 | 文件名 | 原来没有自定义音时 |
|---|---|---|
| 飞剑齐射 | `theradiance-sword.wav` | 保留现有投掷声 |
| 激光实际发出 | `theradiance-laser.wav` | 静音 |
| 光球实际生成 | `theradiance-orb.wav` | 静音 |
| 光球实际爆炸 | `theradiance-orbburst.wav` | 静音 |
| 地刺实际释放 | `theradiance-spike.wav` | 静音 |
| 剑雨实际释放 | `theradiance-rain.wav` | 静音 |

推荐 PCM 16-bit、22.05 或 44.1 kHz、单声道/立体声、约 0.1–2 秒的 WAV。文件应是完整音效，不需要带淡出循环；不要把占位或空文件放进去。`sounds.txt` 是映射唯一权威，且只能映射到 `theradiance-` 私有前缀，以免拦截其他模组音效。首次放入或更换后，重启游戏让 Remix 重合并声音定义并重新加载 SoundLoader。此 mod 的 `checksum_override_version` 为 false，不需要额外切换禁用/启用。

没有 WAV 时技能仍按原有逻辑施放：飞剑回到当前投掷声，原本无声的技能保持无声。映射 WAV 缺失或 PCM16 结构无效时，早期原生文件资格 hook 会仅拒绝本模块 `theradiance-` 文件名，避免无效文件进入原生 SoundImporter；技能检查也会诊断并回退。结构有效不等于 Unity 解码成功；原生加载状态若为 Failed，技能保持原声/静音回退。SoundLoader 在启动合并阶段也会把缺少的文件记录到自己的错误列表（每个定义一次），这是可选文件缺失提示，不改变技能状态。

## 音量与映射

六个原生 SoundID 和文件映射在 `modify\soundeffects\sounds.txt`，每项 `vol=0.25` 是保守的游戏内 SFX 音量；该音量仍乘以游戏的 Sound Effects 全局音量。`[SkillAudio] Volume`（0–1，默认 1）再作为整体乘数。要单独调一个事件，改它对应行的 `vol`；要更换对应文件，改冒号右侧的 WAV 基名，并同步让右侧名字和 `soundeffects` 中实际 WAV 一致。保留 `[ADD]`，它会追加到游戏/其他 MOD 的声音表，不覆盖全局表。本接口当前只接受标准 PCM16 WAV。

定义文件只有 sound ID 和声音基名，没有素材时 SoundLoader 会跳过不可用 trigger；接口先检查严格的 PCM16 WAV 结构，再检查原生 `SoundLoader.loadingDone` 与该 SoundID 的 `workingTriggers` 位，最后只通过一次 `Room.PlaySound` 请求派发；不会先调用会抽取随机音量/音调的 `GetSoundData`，也不会重复调用 `ShouldSoundPlay` 以免消耗额外随机状态。剑齐射调用方只在 `SkillAudio.Play(...)` 返回 false 时播放原来的投掷声，不能无条件同时播。

## 稳定事件 API

```csharp
SkillAudio.Attach(Config, modRoot, message => Logger.LogWarning(message));

if (!SkillAudio.Play(SkillSoundEvent.SwordVolley, room, self.mainBodyChunk.pos))
    room.PlaySound(SoundID.Slugcat_Throw_Spear, self.mainBodyChunk.pos, .6f, 1.4f);
```

将 `Attach` 放在 BepInEx 插件最早的 `Awake`/`OnEnable` 初始化路径；`modRoot` 指 The Radiance 模组目录。若从插件 DLL 位置推导，可使用 `Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Info.Location), "..", "..", ".."))`。不能等到第一次出招或 `OnModsInit` 后才注册 SoundID。当前独立模块尚未改 `Plugin.cs` 或技能事件调用点；最终整合者需先按此接入 `Attach`，再在成功事件边界接入 `Play`。当前原生调用链是 `ProcessManager.CleanSlate -> InitSoundLoader -> new SoundLoader`，随后 RoomCamera 创建 VirtualMicrophone 并读取该 loader；因此在插件启用期注册早于实际进入游戏/创建摄像机。模块注册幂等。

`SkillSoundEvent` 的六项为 `SwordVolley`、`LaserFire`、`OrbLaunch`、`OrbExplosion`、`SpikesRelease`、`SwordRainRelease`。只在技能真实成功边界调用一次，不在 Draw、相机回调、雨 lane 或每个飞剑重复调用。`Room.PlaySound(id, position, volume, pitch)` 是 Rain World 的原生定位音效入口；它会按游戏的虚拟麦克风/相机混音契约路由，本模块只调用该入口一次。真实成功事件接线留给最终整合者，不属于此独立模块。

本模块只接受位置和事件，不加载常驻 AudioSource、不做循环或热重载。合成测试 WAV 放在忽略的 `artifacts/feedback-E-native-tests`，不是用户素材或定稿。
