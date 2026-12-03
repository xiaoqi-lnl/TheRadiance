# 辐光练习房：首版

## 在游戏里看房间

启动《雨世界》，保持辐光 MOD 已启用。进入 **竞技场**，在场地列表找到 `radiance_practice`（菜单会调整首字母大小写），加入轮换；想只看这间房，就从轮换中移除其他场地。建议先将野生生物设为无。

这是独立竞技场，不接故事地图。房间不额外开启技能，移动和飞行沿用所选角色与已安装 MOD 的现有行为。

## 房间布局

- 单屏 1400×800，游戏几何为 70×40 格。
- 中央空旷飞行区；两侧四组错层平台、两根竖杆、两根横杆。
- 连续地板、四个连通的竞技场入口，无水、无死亡坑、无随机武器。
- 原版 Concrete 材质和 palette0 冷灰配色，背景结构不参与碰撞。
- `preview.png` 是依据实际渲染图和原版调色板生成的静态预览；游戏会再应用动态光照等效果。

## 工程与重建

编辑器工程（不要与游戏导出 TXT 混用）：
`D:\Rain World Mods\TheRadiance\rooms\radiance_practice\radiance_practice.txt`
同目录的 `radiance_practice.png` 是光照图。两角黑点用于保留画布尺寸，不在可玩画面内。

生成源为同目录 `build-room.lua`。修改该脚本后运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "D:\Rain World Mods\TheRadiance\rooms\radiance_practice\Build-Room.ps1"
```

依赖已安装的 Rained v2.5.1、Drizzle.Data 素材库及 Python/Pillow（本机为 12.3.0）。脚本创建源工程、检查重新读取、渲染、验证入口拓扑，并更新：
`D:\Rain World Mods\TheRadiance\mod\levels`

脚本会重新生成工程和光照图；在编辑器手工改图后，直接使用编辑器渲染，不要运行生成脚本覆盖手改。

工具在：
`D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\tools`

重建脚本不自动部署。退出游戏后，将上述 `mod\levels` 中五个 `radiance_practice` 文件复制至：
`D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\levels`

## 验证记录

已完成：Rained 原生渲染、工程重新读取、单镜头、四条入口各自连通端点、中央无碰撞阻挡、底部无缺口、渲染/光照/缩略图 PNG 格式与尺寸、实际静态预览检查。

已核对本机游戏的 `Menu.MultiplayerMenu.FindAllLevels`：会扫描启用 MOD 的 Levels 资源；本房间无需修改原版列表或解锁存档。

游戏内出生、抓杆、平台碰撞和角色技能仍待实机试玩确认。

## 素材来源

- Rained v2.5.1：https://github.com/pkhead/rained/releases/tag/v2.5.1
- Drizzle.Data community，固定提交 `07437c47a15e7565cd9885d3f5b9669f2aaec2df`：https://github.com/SlimeCubed/Drizzle.Data
- 游戏调色板来自本机合法安装，不作为独立素材包分发。
