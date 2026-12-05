Optional custom skill sounds

For the standard Rain World installation, this is:
D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\soundeffects\

Put user-provided WAV files directly in this folder. The default names are:
theradiance-sword.wav
theradiance-laser.wav
theradiance-orb.wav
theradiance-orbburst.wav
theradiance-spike.wav
theradiance-rain.wav
theradiance-teleport.wav
theradiance-appear.wav
theradiance-laserhit.wav
theradiance-meditationstart.wav

The teleport aliases are copied from the user-provided originals by the local install step:
radiance_teleport.wav -> theradiance-teleport.wav (one sound on the first valid preview of a gesture)
mage_lord_onscreen_appear.wav -> theradiance-appear.wav (successful teleport only; no opening appearance sound)
The originals keep their names and remain in place. The aliases are local-only and are not included in public packages.

Edit the corresponding [ADD] row in modify/soundeffects/sounds.txt to change a mapped basename. Keep the unique theradiance- prefix, do not use underscores (including _1 variant suffixes), and use matching WAV names. See docs/feedback-E-custom-sounds.zh-CN.md for installation paths, format limits, volume controls, and behavior.

No WAV files are included in this package; the skills keep their existing sound or silence until users provide audio.

B: LaserHit plays once per eligible creature struck by a fired laser. MeditationStart plays once per player when real meditation begins at current tier 10. A new legal start is suppressed while the same player's previous native playback is active. Releasing F, interruption or rank changes do not interrupt that audio. Holding, pausing/resuming, upgrading or completion during meditation never queues or replays it. Missing WAV or unavailable native playback handles are silent; native handle members and routing were verified against the local game API; actual playback/pause/completion and multi-camera listening remain unaccepted in-game. Both WAVs are user-provided and currently missing from the public repository. Ground spikes and sword rain use the built-in Spear_Stick_In_Creature sound on accepted hits, independent of custom WAVs.
