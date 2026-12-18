using System;
using System.Runtime.Serialization;
using UnityEngine;

internal static partial class Program
{
    private static void SpecialMovementProductionHooksNative()
    {
        object plugin = CreateSwimPlugin();
        SetConfig(plugin, "jumpMultiplier", 1f);
        SetConfig(plugin, "slideSpeedMultiplier", 1f);
        SetConfig(plugin, "slideDistanceMultiplier", 1f);
        SetConfig(plugin, "backflipHorizontalMultiplier", 2f);
        SetConfig(plugin, "backflipVerticalMultiplier", 1.5f);
        SetConfig(plugin, "longJumpHorizontalMultiplier", 2f);
        SetConfig(plugin, "longJumpVerticalMultiplier", 1.5f);
        SetConfig(plugin, "specialMovementPreset", "Rivulet");

        // Short slide-counter backflip uses the production Jump hook and scales launch/boost.
        var flip = CreateSwimmer(Player.AnimationIndex.None, 1f).Player;
        flip.standing = true; flip.slideCounter = 5; flip.bodyMode = Player.BodyModeIndex.Default;
        var flipHook = typeof(TheRadiance.Plugin).GetMethod("PlayerJump", Hidden);
        var presetFlip = CreateSwimmer(Player.AnimationIndex.None, 1f).Player;
        presetFlip.standing = true; presetFlip.slideCounter = 5; presetFlip.bodyMode = Player.BodyModeIndex.Default;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.animation = Player.AnimationIndex.Flip; p.slideCounter = 0;
            p.bodyChunks[0].vel = new Vector2(3f, 9f); p.bodyChunks[1].vel = new Vector2(2f, 7f); p.jumpBoost = 5f;
        }), presetFlip });
        Near(6f, presetFlip.bodyChunks[0].vel.x); Near(18f, presetFlip.bodyChunks[0].vel.y);
        Near(4f, presetFlip.bodyChunks[1].vel.x); Near(15f, presetFlip.bodyChunks[1].vel.y); Near(13.5f, presetFlip.jumpBoost);
        SetConfig(plugin, "backflipHorizontalMultiplier", 1f); SetConfig(plugin, "backflipVerticalMultiplier", 1f);
        SetConfig(plugin, "specialMovementPreset", "Current");
        var currentFlip = CreateSwimmer(Player.AnimationIndex.None, 1f).Player;
        currentFlip.standing = true; currentFlip.slideCounter = 5; currentFlip.bodyMode = Player.BodyModeIndex.Default;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.animation = Player.AnimationIndex.Flip; p.slideCounter = 0;
            p.bodyChunks[0].vel = new Vector2(3f, 9f); p.bodyChunks[1].vel = new Vector2(2f, 7f); p.jumpBoost = 5f;
        }), currentFlip });
        Near(3f, currentFlip.bodyChunks[0].vel.x); Near(9f, currentFlip.bodyChunks[0].vel.y);
        Near(2f, currentFlip.bodyChunks[1].vel.x); Near(7f, currentFlip.bodyChunks[1].vel.y); Near(5f, currentFlip.jumpBoost);
        SetConfig(plugin, "backflipHorizontalMultiplier", 2f); SetConfig(plugin, "backflipVerticalMultiplier", 1.5f);
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.animation = Player.AnimationIndex.Flip; p.slideCounter = 0;
            p.bodyChunks[0].vel = new Vector2(3f, 4f); p.bodyChunks[1].vel = new Vector2(2f, 3f); p.jumpBoost = 4f;
        }), flip });
        Near(6f, flip.bodyChunks[0].vel.x); Near(6f, flip.bodyChunks[0].vel.y);
        Near(4f, flip.bodyChunks[1].vel.x); Near(4.5f, flip.bodyChunks[1].vel.y); Near(6f, flip.jumpBoost);

        // StandUp is still a valid generic-entry state when Jump is pressed before native UpdateAnimation finishes.
        var standUpFlip = CreateSwimmer(Player.AnimationIndex.StandUp, 1f).Player;
        standUpFlip.standing = true; standUpFlip.slideCounter = 5; standUpFlip.bodyMode = Player.BodyModeIndex.Stand;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.animation = Player.AnimationIndex.None; p.slideCounter = 0; p.animation = Player.AnimationIndex.Flip;
            p.bodyChunks[0].vel = new Vector2(3f, 4f); p.bodyChunks[1].vel = new Vector2(2f, 3f); p.jumpBoost = 5f;
        }), standUpFlip });
        Near(6f, standUpFlip.bodyChunks[0].vel.x); Near(6f, standUpFlip.bodyChunks[0].vel.y);
        Near(4f, standUpFlip.bodyChunks[1].vel.x); Near(4.5f, standUpFlip.bodyChunks[1].vel.y); Near(7.5f, standUpFlip.jumpBoost);

        // Belly-slide whiplash is a backflip too; native zero boost stays zero.
        var whip = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        whip.rollDirection = 1; whip.whiplashJump = true;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.flipFromSlide = true; p.bodyChunks[0].vel = new Vector2(-7f, 10f); p.bodyChunks[1].vel = new Vector2(-7f, 11f); p.jumpBoost = 0f;
        }), whip });
        Near(-14f, whip.bodyChunks[0].vel.x); Near(15f, whip.bodyChunks[0].vel.y);
        Near(16.5f, whip.bodyChunks[1].vel.y); Near(0f, whip.jumpBoost);

        // Default-one configuration keeps a real production action hook exactly vanilla.
        SetConfig(plugin, "backflipHorizontalMultiplier", 1f); SetConfig(plugin, "backflipVerticalMultiplier", 1f);
        var defaultWhip = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        defaultWhip.rollDirection = 1; defaultWhip.whiplashJump = true;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.flipFromSlide = true; p.bodyChunks[0].vel = new Vector2(-7f, 10f); p.bodyChunks[1].vel = new Vector2(-7f, 11f);
        }), defaultWhip });
        Near(-7f, defaultWhip.bodyChunks[0].vel.x); Near(10f, defaultWhip.bodyChunks[0].vel.y);
        Near(-7f, defaultWhip.bodyChunks[1].vel.x); Near(11f, defaultWhip.bodyChunks[1].vel.y);
        SetConfig(plugin, "backflipHorizontalMultiplier", 2f); SetConfig(plugin, "backflipVerticalMultiplier", 1.5f);

        // Forward slide jump and charged long jump take their own horizontal/vertical controls.
        var slide = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        slide.rollDirection = 1;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.animation = Player.AnimationIndex.RocketJump; p.rocketJumpFromBellySlide = true;
            p.bodyChunks[0].vel = new Vector2(6f, 8f); p.bodyChunks[1].vel = new Vector2(5f, 7f);
        }), slide });
        Near(12f, slide.bodyChunks[0].vel.x); Near(12f, slide.bodyChunks[0].vel.y);
        Near(10f, slide.bodyChunks[1].vel.x); Near(10.5f, slide.bodyChunks[1].vel.y);

        var charged = CreateSwimmer(Player.AnimationIndex.None, 1f).Player;
        charged.standing = false; charged.superLaunchJump = 20; charged.jumpBoost = 3f;
        charged.bodyChunks[0].vel = new Vector2(2f, 3f); charged.bodyChunks[1].vel = new Vector2(1f, 2f);
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.bodyChunks[0].vel += new Vector2(4f, 2f); p.bodyChunks[1].vel += new Vector2(4f, 4f);
            p.superLaunchJump = 0; p.animation = Player.AnimationIndex.None; p.jumpBoost = 6f;
        }), charged });
        Near(10f, charged.bodyChunks[0].vel.x); Near(6f, charged.bodyChunks[0].vel.y);
        Near(9f, charged.bodyChunks[1].vel.x); Near(8f, charged.bodyChunks[1].vel.y); Near(9f, charged.jumpBoost);

        // Rivulet horizontal charge bonus is based on the native second-chunk +4 y impulse,
        // then existing 2x user tuning scales both native +9 x and the +3 baseline bonus.
        SetConfig(plugin, "specialMovementPreset", "Rivulet");
        SetConfig(plugin, "longJumpHorizontalMultiplier", 2f);
        var rivuletCharged = CreateSwimmer(Player.AnimationIndex.None, 1f).Player;
        rivuletCharged.standing = false; rivuletCharged.superLaunchJump = 20; rivuletCharged.jumpBoost = 3f;
        rivuletCharged.bodyChunks[0].vel = new Vector2(0f, 3f); rivuletCharged.bodyChunks[1].vel = new Vector2(0f, 2f);
        rivuletCharged.bodyChunks[0].pos.x = 10f; rivuletCharged.bodyChunks[1].pos.x = 0f;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.bodyChunks[0].vel.y += 2f; p.bodyChunks[1].vel.y += 4f;
            p.bodyChunks[0].vel.x += 9f; p.bodyChunks[1].vel.x += 9f;
            p.superLaunchJump = 0; p.animation = Player.AnimationIndex.None; p.jumpBoost = 6f;
        }), rivuletCharged });
        Near(24f, rivuletCharged.bodyChunks[0].vel.x); Near(24f, rivuletCharged.bodyChunks[1].vel.x);
        SetConfig(plugin, "specialMovementPreset", "Current");

        // Non-neutral animation can use the same native generic long-jump success branch.
        var crouchedLong = CreateSwimmer(Player.AnimationIndex.DownOnFours, 1f).Player;
        crouchedLong.standing = false; crouchedLong.superLaunchJump = 20; crouchedLong.jumpBoost = 3f;
        crouchedLong.flipDirection = -1;
        crouchedLong.input[0].downDiagonal = 1; // Not the native DownOnFours -> BellySlide transition.
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => {
            p.bodyChunks[0].vel += new Vector2(4f, 2f); p.bodyChunks[1].vel += new Vector2(4f, 4f);
            p.superLaunchJump = 0; p.animation = Player.AnimationIndex.None; p.jumpBoost = 6f;
        }), crouchedLong });
        Near(9f, crouchedLong.jumpBoost);

        // Non-action and other-character calls remain untouched even with tuned special multipliers.
        var ordinary = CreateSwimmer(Player.AnimationIndex.None, 1f).Player;
        ordinary.standing = true; ordinary.bodyMode = Player.BodyModeIndex.Default;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => p.bodyChunks[0].vel.y = 4f), ordinary });
        Near(4f, ordinary.bodyChunks[0].vel.y);
        ordinary.SlugCatClass = new SlugcatStats.Name("White", false); ordinary.animation = Player.AnimationIndex.BellySlide;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => p.bodyChunks[0].vel = new Vector2(2f, 3f)), ordinary });
        Near(2f, ordinary.bodyChunks[0].vel.x); Near(3f, ordinary.bodyChunks[0].vel.y);
        ordinary.SlugCatClass = new SlugcatStats.Name("Radiance", false); ordinary.bodyMode = Player.BodyModeIndex.WallClimb;
        flipHook.Invoke(plugin, new object[] { (On.Player.orig_Jump)(p => p.bodyChunks[0].vel = new Vector2(2f, 3f)), ordinary });
        Near(2f, ordinary.bodyChunks[0].vel.x); Near(3f, ordinary.bodyChunks[0].vel.y);

        // Default-one values leave the production slide hook unchanged.
        var defaultBelly = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        defaultBelly.surfaceFriction = .5f; defaultBelly.rollDirection = 1; defaultBelly.rollCounter = 2;
        defaultBelly.bodyChunks[0].vel = new Vector2(3f, 5f);
        float seenFriction = 0f;
        var updateHook = typeof(TheRadiance.Plugin).GetMethod("PlayerUpdateAnimation", Hidden);
        updateHook.Invoke(plugin, new object[] { (On.Player.orig_UpdateAnimation)(p => seenFriction = p.surfaceFriction), defaultBelly });
        Near(.5f, seenFriction); Near(.5f, defaultBelly.surfaceFriction); Near(3f, defaultBelly.bodyChunks[0].vel.x);

        // Compare actual post-native horizontal velocity from the production hook at identical input/contact.
        SetConfig(plugin, "slideSpeedMultiplier", 1f); SetConfig(plugin, "slideDistanceMultiplier", 1f);
        var baselineSlide = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        baselineSlide.surfaceFriction = .5f; baselineSlide.rollDirection = 1; baselineSlide.rollCounter = 2;
        Set(baselineSlide.bodyChunks[0], "contactPoint", new RWCustom.IntVector2(0, 0));
        baselineSlide.bodyChunks[0].vel = new Vector2(10f, 5f);
        float beforeY = baselineSlide.bodyChunks[0].vel.y; int beforeCounter = baselineSlide.rollCounter;
        On.Player.orig_UpdateAnimation nativeSlideStep = p => {
            float nativeImpulse = 18.1f * p.rollDirection * (float)Math.Sin(p.rollCounter / 15f * Math.PI);
            p.bodyChunks[0].vel.x += nativeImpulse;
            if (p.bodyChunks[0].ContactPoint.y == 0) p.bodyChunks[0].vel.x *= p.surfaceFriction;
        };
        updateHook.Invoke(plugin, new object[] { nativeSlideStep, baselineSlide });
        float baselineSlideX = baselineSlide.bodyChunks[0].vel.x;

        SetConfig(plugin, "slideDistanceMultiplier", 2f);
        var fartherSlide = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        fartherSlide.surfaceFriction = .5f; fartherSlide.rollDirection = 1; fartherSlide.rollCounter = 2;
        Set(fartherSlide.bodyChunks[0], "contactPoint", new RWCustom.IntVector2(0, 0));
        fartherSlide.bodyChunks[0].vel = new Vector2(10f, 5f);
        updateHook.Invoke(plugin, new object[] { nativeSlideStep, fartherSlide });
        True(fartherSlide.bodyChunks[0].vel.x > baselineSlideX, "distance multiplier above one must retain more same-frame horizontal speed");
        Near(beforeY, fartherSlide.bodyChunks[0].vel.y); Equal(beforeCounter, fartherSlide.rollCounter);

        SetConfig(plugin, "slideDistanceMultiplier", .5f);
        var shorterSlide = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        shorterSlide.surfaceFriction = .5f; shorterSlide.rollDirection = 1; shorterSlide.rollCounter = 2;
        Set(shorterSlide.bodyChunks[0], "contactPoint", new RWCustom.IntVector2(0, 0));
        shorterSlide.bodyChunks[0].vel = new Vector2(10f, 5f);
        updateHook.Invoke(plugin, new object[] { nativeSlideStep, shorterSlide });
        True(shorterSlide.bodyChunks[0].vel.x < baselineSlideX, "distance multiplier below one must retain less same-frame horizontal speed");
        Near(beforeY, shorterSlide.bodyChunks[0].vel.y); Equal(beforeCounter, shorterSlide.rollCounter);

        // Tuned BellySlide retention applies to the speed delta through the same native friction.
        SetConfig(plugin, "slideSpeedMultiplier", 2f); SetConfig(plugin, "slideDistanceMultiplier", 2f);
        var belly = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        belly.surfaceFriction = .5f; belly.rollDirection = 1; belly.rollCounter = 2;
        belly.bodyChunks[0].vel = new Vector2(3f, 5f);
        updateHook.Invoke(plugin, new object[] { (On.Player.orig_UpdateAnimation)(p => seenFriction = p.surfaceFriction), belly });
        float retainedFriction = (float)Math.Sqrt(.5);
        Near(retainedFriction, seenFriction); Near(.5f, belly.surfaceFriction);
        float nativeImpulse = 18.1f * (float)Math.Sin(2f / 15f * Math.PI);
        Near(3f + nativeImpulse * retainedFriction, belly.bodyChunks[0].vel.x);

        // If native slide handling exits to a newly launched state, no delayed slide impulse contaminates it.
        var exiting = CreateSwimmer(Player.AnimationIndex.BellySlide, 1f).Player;
        exiting.surfaceFriction = .5f; exiting.rollDirection = 1; exiting.rollCounter = 2;
        exiting.bodyChunks[0].vel = new Vector2(7f, 5f);
        updateHook.Invoke(plugin, new object[] { (On.Player.orig_UpdateAnimation)(p => {
            seenFriction = p.surfaceFriction; p.animation = Player.AnimationIndex.RocketJump;
            p.bodyChunks[0].vel = new Vector2(-7f, 10f); // New launch written by the native path.
        }), exiting });
        Near(retainedFriction, seenFriction); Near(.5f, exiting.surfaceFriction);
        Near(-7f, exiting.bodyChunks[0].vel.x); Near(10f, exiting.bodyChunks[0].vel.y);
    }
}
