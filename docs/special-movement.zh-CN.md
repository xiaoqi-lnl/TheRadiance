# 辐光特殊动作倍率

在游戏关闭时编辑 `D:\SteamLibrary\steamapps\common\Rain World\BepInEx\config\local.theradiance.cfg`，在已有 `[Movement]` 项中追加这些键，再启动游戏生效。新版首次运行会自动生成新键；它们全部默认 `1`，表示保持原生手感，不会自动增强。倍率范围为 `0.5` 至 `3`。原有 `JumpMultiplier` 保留原值，不会删除或重置。

```ini
[Movement]
SlideSpeedMultiplier = 1
SlideDistanceMultiplier = 1
BackflipHorizontalMultiplier = 1
BackflipVerticalMultiplier = 1
LongJumpHorizontalMultiplier = 1
LongJumpVerticalMultiplier = 1
```

- `SlideSpeedMultiplier`：滑行主动水平推进脉冲。它不逐帧乘已有速度。
- `SlideDistanceMultiplier`：只在原生 `ContactPoint.y == 0` 条件成立时调整滑行水平摩擦保留率；较大值通常滑得更远。距离还取决于初速、坡度、接触和碰撞，因此不是精确路程倍率；它也会自然作用于滑行中的水平动量。
- `BackflipHorizontalMultiplier` / `BackflipVerticalMultiplier`：普通后空翻（急转身起跳）及滑行反向后空翻的水平/垂直起跳；垂直项也缩放普通后空翻原生设置的正向持跳助推。
- `LongJumpHorizontalMultiplier` / `LongJumpVerticalMultiplier`：滑行正向跳、蓄力长跳及翻滚发射的水平/垂直速度；垂直项也缩放蓄力长跳原生持跳助推。垂直起跳速度倍率不等于最终跳高倍率；重力、碰撞和动作条件仍会影响高度。

普通站立跳继续使用既有 `JumpMultiplier`。这些新键不改普通站跳、墙跳、杆跳或动画速度。若想要增强效果，需主动把相应倍率调到大于 `1`；`JumpMultiplier`（本机现值 `1.3`）不会被重置或重复叠加到新动作。

剧情模式按辐光实际生效的黑暗档位缩放滑行推进和特殊动作的水平、垂直起跳发力。滑行摩擦、普通跳跃、持跳助推不变。蓄力跳保留原有速度，急转后空翻保留原生继承的半速。竞技场不受影响。
