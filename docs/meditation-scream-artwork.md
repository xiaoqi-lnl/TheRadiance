# Meditation scream artwork

To replace the built-in expanding ring, place a square transparent PNG at
`illustrations/radiance_meditation_scream.png` in the mod's asset directory.
The image is loaded through the existing ring-art loader at first use; restart
the game after changing it. The `PlagueVisuals / MeditationScreamImage`
setting can point to another mod-relative path or be left empty.

Missing, undecodable, non-square, or fully transparent artwork falls back to
the same expanding program ring. The image is cosmetic: infection is resolved
before the effect is added, so an artwork failure cannot prevent or alter it.
Do not include user-supplied production artwork in the source repository.
