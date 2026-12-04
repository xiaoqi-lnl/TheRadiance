# 三级喘气反馈（2026-12-04）
用户已确认：三级持续显示低氧上岸喘气动作，跑动也保留；每8个有效模拟秒打断主动操作0.5秒，不强制松杆/退出飞行，不改真实氧气/溺水。一二级轻抖与不打断、移速、耗信仰续飞、自然0.8/秒及所有现有功能保持。
方案：复用安装版PlayerGraphics.Update肺疲劳分支的身体参数（sin相位，head.vel.y增加1倍、上身y增加2.5倍、闭眼和停止注视），相位每秒4圈；原生graphics Update之后应用，不伪造真实lungsExhausted，不碰airInLungs/drown/slowMovementStun/物理身体/材质/图层。真实肺/体力疲劳已有原生动作时不叠加。暂停不推进或添加动作，三级退出停止。
三级独立Tier3InterruptInterval=8、Tier3InterruptSeconds=.5；进入稳定三级从零计时，沿用已修复Jump/Throw释放锁。一二级TremorInterval=4.5、TremorSeconds=.125不变。三级禁用旧横向发抖。候选基于39e4482，尚不部署或启动游戏，不改个人cfg/素材/存档。
