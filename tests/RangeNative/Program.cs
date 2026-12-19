using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;
using Color = UnityEngine.Color;

// Runs actual production range/lifecycle handlers and Futile mesh drawing, outside Unity.
// An in-memory white atlas entry replaces texture loading; sprites/containers/meshes are native.
internal static partial class Program
{
    private static readonly Assembly Plugin = typeof(TheRadiance.Plugin).Assembly;
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int Main(string[] args)
    {
        InitAtlas();
        var cases = new (string, Action)[] {
            ("Leviathan tail infection reaches last physical body chunk without head-range repulsion", MeditationEelBodyRangeNative),
            ("Leviathan tail infection reaches real graphical tail and preserves range guards", MeditationEelVisualTailNative),
            ("Leviathan tail infection shares corrected geometry with death spores", EelTailDeathSpreadNative),
            ("Infection particles are denser and larger for Heavy without color changes", InfectionParticleDensityNative),
            ("Heavy native attack damage scales once by source and only for attributed Heavy attackers", PlagueDamageScalingNative),
            ("Heavy UnderwaterShock uses its actual owner, never stale killTag", PlagueElectricOwnerNative),
            ("Heavy lizard and BigSpider active movement are 1.3x without cumulative speed", PlagueHeavyMovementNative),
            ("Infection particles actual production sprite preview", InfectionParticlePreviewNative),
            ("Darkness tier3 default eight second period and half second interruption freeze on pause", DarknessEightSecondGaspNative),
            ("Darkness gasp matches native body amplitudes without oxygen or physics mutations", DarknessGaspKinematicsNative),
            ("Darkness running graphics gasp applies after native pose but not paused bright or already exhausted", DarknessRunningGaspUpdateNative),
            ("Darkness real release latches guard native Jump cache and native Throw beyond the interruption", DarknessJumpAndThrowLatchNative),
            ("Darkness actual flight hook scales target speed not gravity and tremor preserves flight", DarknessActualFlightControlNative),
            ("Darkness actual native stats getter hook scales only inside player locomotion and detaches", DarknessNativeStatsHook),
            ("Darkness disabled returns original movement even with customized tier zero", DarknessDisabledMovementNative),
            ("Darkness input interruption preserves pole pickup and flying state until real jump release", DarknessInputNoDropNative),
            ("Darkness paid flight preserves control bills once and cancels only on insufficient faith", DarknessPaidFlightNative),
            ("Darkness only tier three interrupts and movement slows tier two and three", DarknessTierControlNative),
            ("Darkness scoped native locomotion leaves shared stats intact and restores on exception", DarknessMovementScopeNative),
            ("B2 compares actual native deep swim strokes and BodyChunk displacement", SwimSpeedDeepStrokeNative),
            ("B2 compares actual surface swim speed cap and vertical motion", SwimSpeedSurfaceNative),
            ("B2 surface speed resets natively across 120 frames without compounding", SwimSpeedSurfaceRepeatedNative),
            ("B2 surface water jumps and ready deep boosts preserve native motion", SwimSpeedJumpNative),
            ("B2 missing room or game delegates once without applying boost", SwimSpeedUnreadyNative),
            ("B2 leaves other characters death pause flight and land untouched", SwimSpeedIsolationNative),
            ("B2 surface boost composes with unchanged darkness movement factors", SwimSpeedDarknessCompositionNative),
            ("B2 active EnergyCell preserves native cap without amplifying braking", SwimSpeedEnergyCellNative),
            ("Special movement production jump and animation hooks scale only classified Radiance actions", SpecialMovementProductionHooksNative),
            ("Inspector active skill damage", InspectorActiveSkillNativeDamageRoute),
            ("Darkness local body pose restores even when native drawing throws", DarknessBodyPoseNative),

            ("Darkness actual paid Orb uses its captured cost and damage", DarknessPaidOrbNative),
            ("Darkness queued Orb updates its pending profile before release", DarknessQueuedOrbNative),
            ("Darkness paid spikes and 256 lane rain each scale one cost and damage", DarknessAreaSkillsNative),
            ("Darkness teleport preparation follows the current darkness profile", DarknessTeleportNative),
            ("Darkness teleport accepts the next press immediately after preparation", DarknessTeleportNextPressNative),
            ("Darkness runtime flight drains pauses and only rests on stable support", DarknessFlightRuntimeNative),
            ("Darkness teleport cancels preparation when physical controls become inactive", DarknessTeleportInactiveControlsNative),
            ("Darkness teleport retains a held second press during preparation", DarknessTeleportHeldDuringPreparationNative),
            ("Darkness infection scales actual damage and zero scale does no hit", DarknessPlagueNative),
            ("Darkness actual sword respects preparation and one multiplied payment", DarknessSwordNative),
            ("Darkness native sensor excludes self light and preserves base faith drain", DarknessSensorNative),
            ("D1 HUD environment sampling ignores gameplay immunity and honors lights and camera availability", FaithHudEnvironmentSamplingNative),
            ("Darkness body pose does not accumulate across repeated views and missing graphics", DarknessShiverNative),
            ("SkillAudio derives the active mod root from the actual plugin DLL layout", SkillAudioModRootNative),
            ("Actual FaceLaser Fire emits one success sound and a rejected fire emits none", LaserAudioEventNative),
            ("Actual ResolveSkill emits only paid Orb, spike and 256-lane rain success events", SkillResolveAudioEventNative),
            ("Skill learning reaches every real skill precheck at the four unlock stages", SkillLearningProductionGatesNative),
            ("Skill learning updates meditation and teleport using current-tier ranges", SkillLearningCurrentTierRangeNative),
            ("Skill damage uses configured tiers 1–9, the tier-10 override, and one darkness correction", SkillLearningDamageEntriesNative),
            ("Actual HomingOrb explosion is one-shot; death and room-change teardown stay silent", OrbExplosionAudioEventNative),
            ("One multi-projectile volley makes one sound and preserves the fallback exactly once", SwordVolleyAudioEventNative),
            ("Teleport first valid preview emits one windup across frames and camera draws", TeleportWindupAudioNative),
            ("Teleport success emits one appear sound after movement; failed release stays silent", TeleportSuccessAudioNative),
            ("Opening appearance remains silent across first visibility, cameras, rooms, re-realization and games", PlayerAppearAudioNative),
            ("TeleportSystem preserves the four-argument constructor", TeleportConstructorCompatibilityNative),
            ("Native laser effect pierces terrain, locks beam extent to room, infects before fatal native hit and deduplicates body chunks", SkillLaserNative),
            ("Native spike anchors include solid floors and one-way floor tiles with room-wide cap and spacing", SkillSpikeAnchorsNative),
            ("Native homing orb retarget/explosion hits each eligible creature once with plague first", OrbNative),
            ("Production HomingOrb body impact reaches BigEel native damage at a distant tail chunk", BigEelOrbBodyHitNative),
            ("Actual Plugin Orb launch captures current tier window and retains old learned access after downgrade", OrbLaunchTierSnapshotNative),
            ("HomingOrb wall window snapshots 80, 160, and 240 active ticks and restores terrain collision", OrbWallWindowNative),
            ("Default eight-second tier-ten Orb retains its wall window, pause-safe time, and expiry", OrbDefaultLifetimeNative),
            ("Native orb explosion cannot pass through terrain, while sword rain pierces terrain once per creature", OrbAndRainTerrainNative),
            ("Sword rain uses configured active travel ticks for collision and interpolated draw without advancing while paused", SwordRainTimingNative),
            ("Actual Plugin laser dispatch holds faith during warning, spends once at spawn, and preserves zero-faith death", PluginSkillDispatchNative),
            ("Actual Plugin Orb precheck rejects unavailable starts and a held stream repeats paid spawns on cooldown", PluginSkillPrecheckNative),
            ("Native orb impact is a golden particle cloud with damped spread, pause-safe draw and cleanup", OrbBurstVisualNative),
            ("Custom skill atlas art preserves world geometry, tip UVs, white color, and procedural fallback", SkillArtworkNative),
            ("Provided rain art keeps its full aspect ratio and rotates down without changing procedural geometry", RainArtworkAspectNative),
            ("Production Karma HUD artwork owns post-native drawing and HUD lifecycle hooks", KarmaArtworkNative),
            ("Karma void exact count table for all tiers and darkness levels", KarmaVoidCountTableNative),
            ("Karma void live tier boundaries darkness exit and base preservation", KarmaVoidBoundariesNative),
            ("Karma void missing corrupt and invalid exact-count images retain base only", KarmaVoidMissingAndCorruptNative),
            ("Karma void truncated PNG decode failure retains original icon", KarmaVoidCorruptFileNative),
            ("Karma void production Draw runs after existing artwork and native clear", KarmaVoidProductionDrawOrderNative),
            ("Karma void clears on owner transition HUD clear and disposal", KarmaVoidLifecycleNative),
            ("Karma void reuses raw stable environment without changing penalties", KarmaVoidReusesEnvironmentNative),
            ("Production settlement KarmaLadder glyph uses the Radiance save identity and native geometry", KarmaLadderArtworkNative),
            ("Native HomingOrb leaser displays installed PNG, fits geometry, rotates, and holds the paused pose", HomingOrbArtworkDrawNative),
            ("Native skill warning and active visuals render as a single contact sheet", SkillVisualContactSheetNative),
            ("Native draw hook observes a true frozen key release and cancels orb charge", FrozenReleaseNative),
            ("Production Blunt beam runs native Creature.Violence with base and type resistance before fatal infection", NativeLaserViolence),
            ("Teleport casts last actually drawn marker despite unseen catch-up updates", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(20);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                var marker=TeleportMarker(f.Room); DrawMarker(marker,f.Room);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(0,1));
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(0,1));
                Near(220,f.Owner.mainBodyChunk.pos.x); Near(100,f.Owner.mainBodyChunk.pos.y); Near(15,FaithLeft(faith));
            }),
            ("A drawn invalid X cancels the previously drawn valid destination", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(20);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                var marker=TeleportMarker(f.Room); DrawMarker(marker,f.Room);
                for(int x=0;x<f.Room.TileWidth;x++)for(int y=0;y<f.Room.TileHeight;y++)f.Room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Solid;
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(0,1)); DrawMarker(marker,f.Room);
                OpenRoom(f.Room); TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(0,1));
                Near(100,f.Owner.mainBodyChunk.pos.x); Near(100,f.Owner.mainBodyChunk.pos.y); Near(20,FaithLeft(faith));
            }),
            ("An offscreen camera cannot acknowledge an unseen replacement candidate", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(20);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                var marker=TeleportMarker(f.Room); DrawMarker(marker,f.Room);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(0,1));
                DrawMarker(marker,f.Room,new Vector2(2000,2000));
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(0,1));
                Near(220,f.Owner.mainBodyChunk.pos.x); Near(100,f.Owner.mainBodyChunk.pos.y);
            }),
            ("Teleport cannot cast a preview that no camera has drawn", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(20);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));
                Near(100,f.Owner.mainBodyChunk.pos.x); Near(20,FaithLeft(faith));
            }),
            ("Teleport held direction updates visible destination and release uses last shown point", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(20);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0)); var mark=TeleportMarker(f.Room);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(0,1));
                Near(100,mark.pos.x); Near(220,mark.pos.y); DrawMarker(mark,f.Room);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));
                Near(100,f.Owner.mainBodyChunk.pos.x); Near(220,f.Owner.mainBodyChunk.pos.y); Near(15,FaithLeft(faith));
            }),
            ("Teleport near wall picks nearest valid grid point and enforces two radii and room limits", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                f.Room.Tiles[11,5].Terrain=Room.Tile.TerrainType.Solid;
                Vector2 dest=ResolveTeleport(f.Room,f.Owner,new Vector2(1,0),120).Value;
                Near(215,dest.x); Near(95,dest.y);
                False(ValidTeleport(f.Room,f.Owner,new Vector2(150,100),120));
                f.Room.Tiles[11,5].Terrain=Room.Tile.TerrainType.Air;
                f.Room.Tiles[11,4].Terrain=Room.Tile.TerrainType.ShortcutEntrance;
                False(ValidTeleport(f.Room,f.Owner,new Vector2(220,100),120));
                f.Room.Tiles[11,4].Terrain=Room.Tile.TerrainType.Air;
                f.Owner.bodyChunks[0].pos=new Vector2(100,100); f.Owner.bodyChunks[1].pos=new Vector2(100,90);
                False(ValidTeleport(f.Room,f.Owner,new Vector2(100,5),120));
            }),
            ("Teleport does not arm a stationary Grab after direction starts", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(10);
                TeleportTick(system,f.Owner,faith,true,true,true,Vector2.zero);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                True(TeleportMarker(f.Room)==null);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));
                Near(100,f.Owner.mainBodyChunk.pos.x); Near(10,FaithLeft(faith));
            }),
            ("Teleport cancels paused, ineligible and changed-room previews", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(20);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0)); var mark=TeleportMarker(f.Room);
                system.GetType().GetMethod("CancelGame",Hidden).Invoke(system,new object[]{f.Room.game});
                True(mark.slatedForDeletetion);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0)); Near(20,FaithLeft(faith));
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0)); mark=TeleportMarker(f.Room);
                TeleportTick(system,f.Owner,faith,false,true,false,new Vector2(1,0)); True(mark.slatedForDeletetion);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0)); Near(20,FaithLeft(faith));
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0)); mark=TeleportMarker(f.Room);
                f.Owner.room=NewRoom(); OpenRoom(f.Owner.room);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));
                True(mark.slatedForDeletetion); Near(20,FaithLeft(faith)); Near(100,f.Owner.mainBodyChunk.pos.x);
            }),
            ("Teleport invalid preview has no charge and cleanup destroys the marker", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(4);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0)); var mark=TeleportMarker(f.Room);
                False((bool)mark.GetType().GetField("valid",Hidden).GetValue(mark));
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));
                True(mark.slatedForDeletetion); Near(4,FaithLeft(faith));
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0)); mark=TeleportMarker(f.Room);
                system.GetType().GetMethod("Clear",Hidden).Invoke(system,new object[]{null}); True(mark.slatedForDeletetion);
            }),
            ("Teleport cooldown ticks during preview without a premature second cast", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object system=NewTeleportSystem(), faith=NewFaith(20);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                DrawMarker(TeleportMarker(f.Room),f.Room);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0)); Near(15,FaithLeft(faith));
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                var mark=TeleportMarker(f.Room); False((bool)mark.GetType().GetField("valid",Hidden).GetValue(mark));
                for(int i=0;i<40;i++)TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                True((bool)mark.GetType().GetField("valid",Hidden).GetValue(mark)); DrawMarker(mark,f.Room);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0)); Near(10,FaithLeft(faith));
            }),
            ("Successful teleport disconnects native deer attachment before its next update", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                var deer=Bare<Deer>(); var link=Bare<Deer.PlayerInAntlers>();
                deer.playersInAntlers=new List<Deer.PlayerInAntlers>{link}; link.player=f.Owner; link.deer=deer;
                f.Owner.playerInAntlers=link; f.Owner.animation=Player.AnimationIndex.AntlerClimb; f.Owner.wantToGrab=1;
                f.Owner.mainBodyChunk.vel=new Vector2(2,3); object state=NewTeleportState(), faith=NewFaith(10);
                True(CastTeleport(f.Owner,faith,state,new Vector2(220,100),120,5,1));
                True(link.playerDisconnected); True(f.Owner.playerInAntlers==null);
                True(f.Owner.animation==Player.AnimationIndex.None); Equal(0,f.Owner.wantToGrab);
                // The native Deer.Update loop removes a disconnected entry rather than invoking link.Update.
                if (!deer.playersInAntlers[0].playerDisconnected) throw new Exception("native deer would reapply attachment movement");
                deer.playersInAntlers.RemoveAt(0);
                Near(220,f.Owner.mainBodyChunk.pos.x); Near(0,f.Owner.mainBodyChunk.vel.x); Near(0,f.Owner.mainBodyChunk.vel.y);
            }),
            ("Successful teleport releases only native player-bound restraints", TeleportNativeRestraints),
            ("Successful teleports clear both body velocities; failed teleports preserve them", TeleportVelocityNative),
            ("Teleport gravity recovers over twenty effective frames with native physics and lifecycle boundaries", TeleportGravityNative),
            ("Flying sword and HomingOrb prioritize live infection severity across selectors", TargetPriorityNative),
            ("Failed teleport leaves native deer attachment intact", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                var deer=Bare<Deer>(); var link=Bare<Deer.PlayerInAntlers>();
                deer.playersInAntlers=new List<Deer.PlayerInAntlers>{link}; link.player=f.Owner; link.deer=deer;
                f.Owner.playerInAntlers=link; f.Owner.animation=Player.AnimationIndex.AntlerClimb; f.Owner.wantToGrab=1;
                object state=NewTeleportState(), faith=NewFaith(10); f.Room.Tiles[11,5].Terrain=Room.Tile.TerrainType.Solid;
                False(CastTeleport(f.Owner,faith,state,new Vector2(220,100),120,5,1));
                False(link.playerDisconnected); True(ReferenceEquals(link,f.Owner.playerInAntlers));
                True(f.Owner.animation==Player.AnimationIndex.AntlerClimb); Equal(1,f.Owner.wantToGrab); Near(10,FaithLeft(faith));
            }),
            ("Teleport moves native graphics parts and resets feather interpolation", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                var graphics=Bare<PlayerGraphics>(); var part=Bare<GenericBodyPart>();
                part.pos=new Vector2(90,95); part.lastPos=new Vector2(89,94); part.vel=new Vector2(3,4);
                graphics.bodyParts=new BodyPart[]{part};
                graphics.drawPositions=new Vector2[2,2];
                graphics.drawPositions[0,0]=new Vector2(101,99); graphics.drawPositions[0,1]=new Vector2(99,98);
                graphics.drawPositions[1,0]=new Vector2(100,91); graphics.drawPositions[1,1]=new Vector2(98,90);
                Set(f.Owner,"graphicsModule",graphics);
                int resets=0; Action<PlayerGraphics> reset=p=>{True(ReferenceEquals(graphics,p));resets++;};
                object state=NewTeleportState(), faith=NewFaith(10);
                True(CastTeleport(f.Owner,faith,state,new Vector2(220,100),120,5,1,reset));
                Near(210,part.pos.x); Near(95,part.pos.y); Near(210,part.lastPos.x);
                Near(95,part.lastPos.y); Near(3,part.vel.x); Near(4,part.vel.y); Equal(1,resets);
                Near(221,graphics.drawPositions[0,0].x); Near(221,graphics.drawPositions[0,1].x);
                Near(99,graphics.drawPositions[0,1].y); Near(220,graphics.drawPositions[1,1].x);
            }),
            ("Production teleport previews and casts exactly the shown destination after movement", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                object system=NewTeleportSystem(), faith=NewFaith(10);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                var marker=TeleportMarker(f.Room); True(marker!=null); Near(220,marker.pos.x); DrawMarker(marker,f.Room);
                f.Owner.bodyChunks[0].pos+=new Vector2(10,0); f.Owner.bodyChunks[1].pos+=new Vector2(10,0);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));
                Near(220,f.Owner.bodyChunks[0].pos.x); Near(90,f.Owner.bodyChunks[1].pos.y); Near(220,f.Owner.bodyChunks[1].pos.x);
                Near(5,FaithLeft(faith)); True(marker.slatedForDeletetion);
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0)); Near(5,FaithLeft(faith));
            }),
            ("Production teleport cancels a newly blocked shown destination and masked release", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                object system=NewTeleportSystem(), faith=NewFaith(10);
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                var marker=TeleportMarker(f.Room); DrawMarker(marker,f.Room); f.Room.Tiles[11,5].Terrain=Room.Tile.TerrainType.Solid;
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0));
                Near(100,f.Owner.mainBodyChunk.pos.x); Near(10,FaithLeft(faith)); True(marker.slatedForDeletetion);
                f.Room.Tiles[11,5].Terrain=Room.Tile.TerrainType.Air;
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0)); marker=TeleportMarker(f.Room);
                TeleportTick(system,f.Owner,faith,true,false,false,new Vector2(1,0));
                True(marker.slatedForDeletetion); Near(10,FaithLeft(faith));
                TeleportTick(system,f.Owner,faith,true,true,true,new Vector2(1,0));
                TeleportTick(system,f.Owner,faith,true,true,false,new Vector2(1,0)); Near(10,FaithLeft(faith));
            }),
            ("Teleport marker drawing never advances state and handles pause and room removal", () => {
                var f=new Fixture(); Pair(f.Owner); var marker=NewTeleportPreview(f.Owner);
                var first=View(marker,f.Room); var second=View(marker,f.Room);
                SetTeleportPreview(marker,new Vector2(220,100),new Vector2(1,0),true);
                for(int i=0;i<4;i++) {
                    marker.DrawSprites(first.Item1,first.Item2,0.1f,Vector2.zero);
                    marker.DrawSprites(second.Item1,second.Item2,0.9f,Vector2.zero);
                }
                Near(220,marker.pos.x); Near(220,marker.lastPos.x);
                f.Room.game.pauseUpdate=true; marker.DrawSprites(first.Item1,first.Item2,1,Vector2.zero);
                foreach(var sprite in first.Item1.sprites) False(sprite.isVisible);
                f.Owner.room=NewRoom(); marker.Update(false); True(marker.slatedForDeletetion);
            }),
            ("Teleport preview shows actual destination as a thin ring and invalid destination as an X", () => {
                var f=new Fixture(); Pair(f.Owner);
                var marker=NewTeleportPreview(f.Owner); var view=View(marker,f.Room);
                SetTeleportPreview(marker,new Vector2(220,100),new Vector2(1,0),true);
                marker.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                var sprites=view.Item1.sprites;
                True(sprites[0] is TriangleMesh && sprites[0].isVisible); True(sprites[1].isVisible);
                False(sprites[2].isVisible); False(sprites[3].isVisible);
                var mesh=(TriangleMesh)sprites[0];
                foreach(var v in mesh.vertices) { double r=(v-new Vector2(220,100)).magnitude; True(r>=8 && r<=10.01,"preview ring not centered on displayed destination"); }
                float validR=mesh.color.r; float validG=mesh.color.g;
                PreviewTeleport(sprites,"teleport-valid.png",new Vector2(220,100));
                SetTeleportPreview(marker,new Vector2(210,100),new Vector2(1,0),false);
                marker.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                False(sprites[0].isVisible); False(sprites[1].isVisible);
                True(sprites[2].isVisible); True(sprites[3].isVisible);
                True(sprites[2].color.r<validR && sprites[2].color.g<validG);
                PreviewTeleport(sprites,"teleport-invalid.png",new Vector2(210,100));
            }),
            ("Teleport cast moves both native chunks once and preserves velocity and faith contract", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                f.Owner.bodyChunks[0].vel=new Vector2(2,3); f.Owner.bodyChunks[1].vel=new Vector2(-1,4);
                f.Owner.bodyChunks[0].setPos=new Vector2(80,80);
                object state=NewTeleportState(); object faith=NewFaith(5);
                True(CastTeleport(f.Owner,faith,state,new Vector2(220,100),120,5,1));
                Near(220,f.Owner.bodyChunks[0].pos.x); Near(220,f.Owner.bodyChunks[1].pos.x);
                Near(90,f.Owner.bodyChunks[1].pos.y); Near(220,f.Owner.bodyChunks[0].lastPos.x);
                Near(220,f.Owner.bodyChunks[0].lastLastPos.x); Near(220,f.Owner.bodyChunks[0].setPos.Value.x);
                Near(2,f.Owner.bodyChunks[0].vel.x);
                Near(4,f.Owner.bodyChunks[1].vel.y); Near(0,FaithLeft(faith));
                False(CastTeleport(f.Owner,faith,state,new Vector2(300,100),120,5,1));
                True((bool)faith.GetType().GetMethod("Tick",Hidden).Invoke(faith,new object[]{0.025d,true,false,0d}));
                False((bool)faith.GetType().GetMethod("Tick",Hidden).Invoke(faith,new object[]{0.025d,true,false,0d}));
            }),
            ("Teleport refuses a displayed candidate that becomes blocked without charge or cooldown", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner); object state=NewTeleportState(); object faith=NewFaith(10);
                Vector2 dest=ResolveTeleport(f.Room,f.Owner,new Vector2(1,0),120).Value;
                f.Room.Tiles[11,5].Terrain=Room.Tile.TerrainType.Solid;
                False(CastTeleport(f.Owner,faith,state,dest,120,5,1));
                Near(100,f.Owner.mainBodyChunk.pos.x); Near(10,FaithLeft(faith));
                True((bool)state.GetType().GetProperty("Ready",Hidden).GetValue(state));
            }),
            ("Teleport resolves two-body destination through walls and rechecks the displayed point", () => {
                var f=new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
                Vector2? found=ResolveTeleport(f.Room,f.Owner,new Vector2(1,0),120);
                True(found.HasValue); Near(220,found.Value.x); Near(100,found.Value.y);
                True(ValidTeleport(f.Room,f.Owner,found.Value,120));
                f.Room.Tiles[11,5].Terrain=Room.Tile.TerrainType.Solid;
                False(ValidTeleport(f.Room,f.Owner,found.Value,120));
                Vector2? adjusted=ResolveTeleport(f.Room,f.Owner,new Vector2(1,0),120);
                True(adjusted.HasValue); True(ValidTeleport(f.Room,f.Owner,adjusted.Value,120));
                True((adjusted.Value-f.Owner.mainBodyChunk.pos).magnitude<=120.001f);
                True((adjusted.Value-f.Owner.mainBodyChunk.pos).magnitude>=60f);
                True((adjusted.Value-new Vector2(220,100)).magnitude<=40.001f);
            }),
            ("Teleport rejects blocked two-body terrain and shortcut transitions", () => {
                var f=new Fixture(); Pair(f.Owner);
                False(ResolveTeleport(f.Room,f.Owner,new Vector2(1,0),120).HasValue);
                OpenRoom(f.Room); f.Room.Tiles[11,4].Terrain=Room.Tile.TerrainType.ShortcutEntrance;
                False(ValidTeleport(f.Room,f.Owner,new Vector2(220,100),120));
                False(ValidTeleport(f.Room,f.Owner,new Vector2(605,100),120));
                False(ValidTeleport(f.Room,f.Owner,new Vector2(100,100),120));
            }),
            ("Infection range includes the boundary even in an all-solid room", () => {
                var f = new Fixture(); var target = Creature(f.Room, 185, 100);
                True(InRange(target, f.Room, f.Owner.abstractCreature, new Vector2(100,100), 85));
                False(InRange(Creature(f.Room,185.01f,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
            }),
            ("Death range uses its configured radius and does not require a clear path", () => {
                var f = new Fixture();
                True(InRange(Creature(f.Room,220,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),120));
                False(InRange(Creature(f.Room,220.01f,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),120));
                False(InRange(Creature(f.Room,200,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),90));
            }),
            ("Meditation infects through a solid wall without knockback or stun", () => {
                var f=new Fixture(); var target=Creature(f.Room,160,100);
                f.Room.abstractRoom.creatures.Add(target.abstractCreature);
                f.Tick(true);
                True(f.Hosts.Contains(target.abstractCreature),"Wall blocked meditation infection");
                Near(0,target.mainBodyChunk.vel.sqrMagnitude); Equal(0,target.stun);
            }),
            ("Actual meditation infection snapshots neutral eligibility for repeated sword hits", () => {
                var f = new Fixture(); ClearTiles(f.Room);
                var target=Creature(f.Room,160,100); f.Room.abstractRoom.creatures.Add(target.abstractCreature);
                f.Tick(true);
                True(f.Hosts.Contains(target.abstractCreature));
                object host=f.Hosts[target.abstractCreature];
                True((bool)host.GetType().GetField("OriginallyAttackable",Hidden).GetValue(host));
                f.InstallSwordCallbacks();
                True(SwordTarget(target,f.Owner));
                True(SwordTarget(target,f.Owner));
                Equal(1,HitTarget(f.Owner,target));
                True(SwordTarget(target,f.Owner));
                Equal(2,HitTarget(f.Owner,target));
            }),
            ("Actual infection snapshots hostile targets while retaining friendTracker and SocialMemory protection", () => {
                var f = new Fixture(); ClearTiles(f.Room);
                var hostile=Creature(f.Room,140,100); SetHostile(hostile,f.Owner); f.Room.abstractRoom.creatures.Add(hostile.abstractCreature);
                var pet=Creature(f.Room,150,100); SetRecognizedFriend(pet,f.Owner); f.Room.abstractRoom.creatures.Add(pet.abstractCreature);
                var memoryPet=Creature(f.Room,170,100); SetSocialFriend(memoryPet,f.Owner,0.8f,0.8f); f.Room.abstractRoom.creatures.Add(memoryPet.abstractCreature);
                f.Tick(true);
                True(f.Hosts.Contains(hostile.abstractCreature)); True(f.Hosts.Contains(pet.abstractCreature)); True(f.Hosts.Contains(memoryPet.abstractCreature));
                True(OriginallyAttackable(f.Hosts[hostile.abstractCreature]));
                False(OriginallyAttackable(f.Hosts[pet.abstractCreature]));
                False(OriginallyAttackable(f.Hosts[memoryPet.abstractCreature]));
                f.InstallSwordCallbacks();
                True(SwordTarget(hostile,f.Owner));
                False(SwordTarget(pet,f.Owner));
                False(SwordTarget(memoryPet,f.Owner));
                SetRecognizedFriend(hostile,f.Owner);
                False(SwordTarget(hostile,f.Owner)); // Current protection cannot be overridden by stale true snapshot.
            }),
            ("FindTarget chooses nearest neutral and rejects wall, range, ripple and weapon-ineligible targets", () => {
                var f=new Fixture(); ClearTiles(f.Room);
                var farHostile=Creature(f.Room,300,100); SetHostile(farHostile,f.Owner);
                var nearestNeutral=Creature(f.Room,180,100);
                f.Room.abstractRoom.creatures.Add(farHostile.abstractCreature); f.Room.abstractRoom.creatures.Add(nearestNeutral.abstractCreature);
                True(ReferenceEquals(nearestNeutral,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
                SetRipple(farHostile,1); SetCanBeHit(nearestNeutral,false);
                False(ReferenceEquals(farHostile,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
                var tooFar=Creature(f.Room,901,100); f.Room.abstractRoom.creatures.Add(tooFar.abstractCreature);
                False(ReferenceEquals(tooFar,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
                SetCanBeHit(nearestNeutral,true); SetRipple(nearestNeutral,0);
                FillVerticalWall(f.Room,7);
                False(ReferenceEquals(nearestNeutral,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
            }),
            ("Flying sword locks, tracks, sweeps and applies one native-style impulse to a JellyFish without damage or death", FlyingSwordJellyFishNative),
            ("Physical target selection and aiming preserve a Creature's nonzero mainBodyChunk", FlyingSwordCreatureMainChunk),
            ("Held JellyFish are excluded from lock and starting-overlap collision", FlyingSwordHeldJellyFish),
            ("JellyFish whitelist preserves weapon, death, room, ripple, range, and wall guards", FlyingSwordJellyFishGuards),
            ("Flying sword retargets a JellyFish after its prior target becomes invalid", FlyingSwordJellyFishRetarget),
            ("Integrated laser independently promotes Light to Heavy before lethal native damage", () => {
                var first=new Fixture(); first.InstallSwordCallbacks();
                var firstFatal=NativeCreature(first.Room,180,100); SetResistance(firstFatal,2f,1f,2f);
                first.Room.abstractRoom.creatures.Add(firstFatal.abstractCreature);
                NativeLaserCreature.BeforeDieProbe=c=>HostSeverity(first.Hosts[c.abstractCreature])=="Light";
                FireLaser(first); Equal(1,firstFatal.DeathCalls);
                True(firstFatal.InfectedBeforeDeath,"first fatal laser must see Light before native Die");

                var second=new Fixture(); second.InstallSwordCallbacks();
                var target=NativeCreature(second.Room,180,100); SetResistance(target,2f,5f,2f);
                second.Room.abstractRoom.creatures.Add(target.abstractCreature);
                FireLaser(second); Equal(0,target.DeathCalls); Equal("Light",HostSeverity(second.Hosts[target.abstractCreature]));
                SetResistance(target,2f,1f,2f);
                NativeLaserCreature.BeforeDieProbe=c=>HostSeverity(second.Hosts[c.abstractCreature])=="Heavy";
                FireLaser(second); Equal(1,target.DeathCalls);
                True(target.InfectedBeforeDeath,"second independent fatal laser must see Heavy before native Die");
                NativeLaserCreature.BeforeDieProbe=null;
            }),
            ("Production face laser crosses solid terrain, hits the full room ray once per creature, and infects before blunt violence", () => {
                var f=new Fixture(); f.InstallSwordCallbacks();
                var target=Creature(f.Room,180,100); Set(target,"bodyChunks",new[]{
                    new BodyChunk(target,0,new Vector2(180,100),5f,1f),new BodyChunk(target,1,new Vector2(184,100),5f,1f)});
                var second=Creature(f.Room,320,100); var behind=Creature(f.Room,70,100); var offRay=Creature(f.Room,180,125);
                f.Room.abstractRoom.creatures.Add(target.abstractCreature); f.Room.abstractRoom.creatures.Add(second.abstractCreature); f.Room.abstractRoom.creatures.Add(behind.abstractCreature);
                f.Room.abstractRoom.creatures.Add(offRay.abstractCreature);
                RangeCreature.BeforeDamageProbe=c=>f.Hosts.Contains(c.abstractCreature);
                var laserType=Plugin.GetType("TheRadiance.FaceLaser",true);
                var laser=Activator.CreateInstance(laserType,Hidden,null,new object[]{f.Owner,1,0},null);
                Set(laser,"room",f.Room);
                laserType.GetMethod("Fire",Hidden).Invoke(laser,new object[]{new Vector2(100,100),10f,8f,f.Plague});
                Equal(1,((RangeCreature)target).AcceptedHits); Equal(0,((RangeCreature)behind).AcceptedHits);
                Equal(1,((RangeCreature)second).AcceptedHits);
                Equal(0,((RangeCreature)offRay).AcceptedHits); True(((RangeCreature)target).WasInfectedBeforeDamage);
                Equal((int)global::Creature.DamageType.Blunt,(int)((RangeCreature)target).LastDamageType);
                Near(10,((RangeCreature)target).LastDamage); Near(0,((RangeCreature)target).LastStun);
                RangeCreature.BeforeDamageProbe=null;
            }),
            ("Production diagonal face laser excludes out-of-room corner chunks but hits legal edge chunks", () => {
                var f=new Fixture(); f.InstallSwordCallbacks();
                var outside=Creature(f.Room,605,590); Set(outside,"bodyChunks",new[]{new BodyChunk(outside,0,new Vector2(605,590),14f,1f)});
                var inside=Creature(f.Room,590,590); Set(inside,"bodyChunks",new[]{new BodyChunk(inside,0,new Vector2(590,590),14f,1f)});
                f.Room.abstractRoom.creatures.Add(outside.abstractCreature); f.Room.abstractRoom.creatures.Add(inside.abstractCreature);
                var laserType=Plugin.GetType("TheRadiance.FaceLaser",true);
                var laser=Activator.CreateInstance(laserType,Hidden,null,new object[]{f.Owner,1,1},null); Set(laser,"room",f.Room);
                laserType.GetMethod("Fire",Hidden).Invoke(laser,new object[]{new Vector2(100,100),10f,8f,f.Plague});
                Equal(0,((RangeCreature)outside).AcceptedHits); Equal(1,((RangeCreature)inside).AcceptedHits);
            }),
            ("Production face laser triples warning and fired visuals, follows head after one hit, and freezes in pause", () => {
                var f=new Fixture(); f.InstallSwordCallbacks();
                var target=Creature(f.Room,180,100); f.Room.abstractRoom.creatures.Add(target.abstractCreature);
                var laserType=Plugin.GetType("TheRadiance.FaceLaser",true);
                var laser=(CosmeticSprite)Activator.CreateInstance(laserType,Hidden,null,new object[]{f.Owner,1,0},null);
                Set(laser,"room",f.Room); var view=View(laser,f.Room);
                laser.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                Near(144,view.Item1.sprites[0].scaleX*16f);
                laserType.GetMethod("Fire",Hidden).Invoke(laser,new object[]{new Vector2(100,100),10f,8f,f.Plague});
                laser.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                Near(1500,view.Item1.sprites[0].scaleX*16f);
                Near(1600,NativeSpriteEndpoint(view.Item1.sprites[0]).x); Near(100,NativeSpriteEndpoint(view.Item1.sprites[0]).y);
                Equal(1,((RangeCreature)target).AcceptedHits);
                var originField=laserType.GetField("origin",Hidden); Vector2 initialOrigin=(Vector2)originField.GetValue(laser);
                var elapsedField=laserType.GetField("elapsed",Hidden); float elapsedBefore=(float)elapsedField.GetValue(laser);
                laserType.GetMethod("AdvanceVisual",Hidden).Invoke(laser,new object[]{0.025f,false,new Vector2(200,140)});
                Vector2 pausedOrigin=(Vector2)originField.GetValue(laser);
                Near(initialOrigin.x,pausedOrigin.x); Near(initialOrigin.y,pausedOrigin.y); Near(elapsedBefore,(float)elapsedField.GetValue(laser));
                laser.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                Near(850,view.Item1.sprites[0].x); Near(100,view.Item1.sprites[0].y);
                laserType.GetMethod("AdvanceVisual",Hidden).Invoke(laser,new object[]{0.025f,true,new Vector2(200,140)});
                laser.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                Near(950,view.Item1.sprites[0].x); Near(140,view.Item1.sprites[0].y);
                Vector2 movedEnd=NativeSpriteEndpoint(view.Item1.sprites[0]);
                Near(1700,movedEnd.x); Near(140,movedEnd.y);
                Near(0.025,(float)elapsedField.GetValue(laser));
                Equal(1,((RangeCreature)target).AcceptedHits); // moving the rendered beam never re-hits.
            }),
            ("Production Blunt beam runs native Creature.Violence and applies base plus type resistance", () => {
                var f=new Fixture(); f.InstallSwordCallbacks();
                var resistant=NativeCreature(f.Room,180,100); SetResistance(resistant,2f,5f,2f);
                var vulnerable=NativeCreature(f.Room,240,100); SetResistance(vulnerable,2f,1f,2f);
                f.Room.abstractRoom.creatures.Add(resistant.abstractCreature); f.Room.abstractRoom.creatures.Add(vulnerable.abstractCreature);
                NativeLaserCreature.BeforeDieProbe=c=>f.Hosts.Contains(c.abstractCreature);
                var laserType=Plugin.GetType("TheRadiance.FaceLaser",true);
                var laser=Activator.CreateInstance(laserType,Hidden,null,new object[]{f.Owner,1,0},null); Set(laser,"room",f.Room);
                laserType.GetMethod("Fire",Hidden).Invoke(laser,new object[]{new Vector2(100,100),10f,8f,f.Plague});
                Equal(0,resistant.DeathCalls); Equal(1,vulnerable.DeathCalls);
                True(vulnerable.InfectedBeforeDeath,"infection did not precede native lethal Violence");
                Equal(1,resistant.stun); // base blunt damage contributes native stun; laser adds zero bonus.
                Near(0,resistant.mainBodyChunk.vel.sqrMagnitude); NativeLaserCreature.BeforeDieProbe=null;
            }),
            ("Production Futile face-laser warning and flash draw a software preview", WriteFaceLaserPreview),
            ("Unobstructed meditation still repels and stuns infected targets", () => {
                var f=new Fixture(); var target=Creature(f.Room,160,100);
                for(int x=0;x<30;x++)for(int y=0;y<30;y++)f.Room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Air;
                f.Room.abstractRoom.creatures.Add(target.abstractCreature); f.Tick(true);
                True(f.Hosts.Contains(target.abstractCreature)); Near(4,target.mainBodyChunk.vel.x); Equal(8,target.stun);
            }),
            ("Players dead targets other rooms and other layers remain excluded", () => {
                var f = new Fixture(); var target = Creature(f.Room,110,100);
                target.abstractCreature.rippleLayer=1; False(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                target.abstractCreature.rippleBothSides=true; True(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                target.room=NewRoom(); False(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                False(InRange(f.Owner,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                target=Creature(f.Room,110,100); target.Die(); False(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
            }),
            ("Infection eyes grow on promotion while preserving original orange", () => {
                var f=new Fixture(); var target=Creature(f.Room,160,100);
                f.Room.abstractRoom.creatures.Add(target.abstractCreature); f.Tick(true);
                var eyes=(CosmeticSprite)f.HostEyes(target); var view=View(eyes,f.Room);
                eyes.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                float lightWidth=view.Item1.sprites[0].width, lightGreen=view.Item1.sprites[0].color.g;
                Color lightColor=view.Item1.sprites[0].color;
                f.SkillHit(target); eyes.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                True(view.Item1.sprites[0].width>lightWidth,"Heavy eyes must visibly grow");
                Near(0.38,lightGreen);
                Near(1,view.Item1.sprites[0].color.r); Near(0.38,view.Item1.sprites[0].color.g); Near(0.05,view.Item1.sprites[0].color.b);
                PreviewEyes(lightWidth,lightColor,view.Item1.sprites[0].width,view.Item1.sprites[0].color);
            }),
            ("Meditation ring is opaque hollow and exactly radius 85", () => {
                var f = new Fixture(); var ring=NewAura(f.Owner); var view=View(ring,f.Room);
                ring.DrawSprites(view.Item1,view.Item2,1,new Vector2(20,30));
                CheckMesh(view.Item1, new Vector2(80,70),85,1);
                Preview(view.Item1,"meditation-ring.png",new Vector2(80,70));
            }),
            ("Death ring is fixed radius and 60 percent transparent throughout its lifetime", () => {
                var f = new Fixture(); var ring=NewBurst(new Vector2(100,100),120); ring.room=f.Room;
                var view=View(ring,f.Room);
                for(int i=0;i<22;i++) {
                    ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                    CheckMesh(view.Item1,new Vector2(100,100),120,0.4f);
                    True(!ring.slatedForDeletetion);
                    if(i==0) Preview(view.Item1,"death-ring.png",new Vector2(100,100));
                    ring.Update(false);
                }
                True(ring.slatedForDeletetion);
            }),
            ("Meditation lifecycle avoids duplicate rings and clears on stop and room change", () => {
                var f=new Fixture(); f.Tick(true); f.Tick(true);
                var rings=Rings(f.Room); Equal(1,rings.Count);
                var first=rings[0]; f.Tick(false); True(first.slatedForDeletetion);
                f.Tick(true); var second=Rings(f.Room)[0];
                f.Owner.room=NewRoom(); f.Tick(true); True(second.slatedForDeletetion); Equal(1,Rings(f.Owner.room).Count);
            }),
            ("A following ring moves with the infection center and dies with its player", () => {
                var f=new Fixture(); var ring=NewAura(f.Owner); ring.room=f.Room;
                f.Owner.mainBodyChunk.pos=new Vector2(140,160); ring.Update(false);
                Near(140,ring.pos.x); Near(160,ring.pos.y);
                Set(f.Owner,"dead",true); ring.Update(false); True(ring.slatedForDeletetion);
            }),
            ("Paused death ring does not expire or advance", () => {
                var f=new Fixture(); var ring=NewBurst(new Vector2(100,100),120); ring.room=f.Room;
                f.Room.game.pauseUpdate=true; for(int i=0;i<50;i++) ring.Update(false);
                False(ring.slatedForDeletetion); f.Room.game.pauseUpdate=false;
                for(int i=0;i<22;i++) ring.Update(false); True(ring.slatedForDeletetion);
            }),
            ("Shutdown releases a player whose destroyed ring was removed before another player tick", () => {
                var f=new Fixture(); f.Tick(true); var ring=Rings(f.Room)[0];
                ring.Destroy(); ring.RemoveFromRoom(); True(ring.room==null);
                f.Shutdown(); Equal(0,f.AuraRingCount);
            }),
            ("Teardown removes a tracked death ring even while the game is paused", () => {
                var f=new Fixture(); var ring=NewBurst(new Vector2(100,100),120);
                f.Track(ring); f.Room.game.pauseUpdate=true; f.ClearRings();
                True(ring.slatedForDeletetion); Equal(0,f.OwnedRingCount);
            }),
            ("Custom meditation image preserves native colors opacity and infection diameter", () => {
                var f=new Fixture(); var style=Art(15); var ring=ArtAura(f.Owner,style); var view=View(ring,f.Room);
                ring.DrawSprites(view.Item1,view.Item2,1,new Vector2(20,30)); var sprite=view.Item1.sprites[0];
                False(sprite is TriangleMesh); True(sprite.element.name=="AuraFixture");
                Near(170,sprite.width); Near(170,sprite.height); Near(80,sprite.x); Near(70,sprite.y);
                Near(1,sprite.alpha); Near(1,sprite.color.r); Near(1,sprite.color.g); Near(1,sprite.color.b);
                PreviewImage(sprite,"custom-ring-aura.png");
                for(int i=0;i<20;i++)ring.Update(false);
                ring.DrawSprites(view.Item1,view.Item2,1,new Vector2(20,30));
                Near(170,sprite.width); Near(1,sprite.alpha);
            }),
            ("Custom death image uses separate artwork configured radius and forty percent opacity", () => {
                var f=new Fixture(); var ring=ArtBurst(new Vector2(100,100),180,Art(15)); var view=View(ring,f.Room);
                ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero); var sprite=view.Item1.sprites[0];
                False(sprite is TriangleMesh); True(sprite.element.name=="DeathFixture");
                Near(360,sprite.width); Near(360,sprite.height); Near(0.4,sprite.alpha);
                PreviewImage(sprite,"custom-ring-death.png");
                for(int i=0;i<20;i++)ring.Update(false);
                ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                Near(360,sprite.width); Near(0.4,sprite.alpha);
                for(int i=0;i<2;i++)ring.Update(false); True(ring.slatedForDeletetion);
            }),
            ("Ring rotation uses simulation seconds and draw interpolation without advancing state", () => {
                var f=new Fixture(); var ring=ArtAura(f.Owner,Art(30)); var view=View(ring,f.Room);
                for(int i=0;i<40;i++)ring.Update(false);
                ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero); Near(30,view.Item1.sprites[0].rotation);
                PreviewImage(view.Item1.sprites[0],"custom-ring-rotated.png");
                ring.DrawSprites(view.Item1,view.Item2,0.5f,Vector2.zero); Near(29.625,view.Item1.sprites[0].rotation);
                for(int i=0;i<100;i++)ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                Near(30,view.Item1.sprites[0].rotation);
            }),
            ("Pause freezes image rotation even if render interpolation changes", () => {
                var f=new Fixture(); var ring=ArtAura(f.Owner,Art(30)); var view=View(ring,f.Room);
                for(int i=0;i<25;i++)ring.Update(false); f.Room.game.pauseUpdate=true;
                for(int i=0;i<50;i++)ring.Update(false);
                ring.DrawSprites(view.Item1,view.Item2,0.1f,Vector2.zero); Near(18.75,view.Item1.sprites[0].rotation);
                ring.DrawSprites(view.Item1,view.Item2,0.9f,Vector2.zero); Near(18.75,view.Item1.sprites[0].rotation);
            }),
            ("Zero and reverse rotation speeds are respected", () => {
                foreach(float speed in new[]{0f,-15f}) {
                    var f=new Fixture(); var ring=ArtAura(f.Owner,Art(speed)); var view=View(ring,f.Room);
                    for(int i=0;i<40;i++)ring.Update(false);
                    ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero); Near(speed,view.Item1.sprites[0].rotation);
                }
            }),
            ("Empty artwork keeps a precise hollow ring rather than hiding the marker", () => {
                var f=new Fixture(); var ring=ArtAura(f.Owner,EmptyArt()); var view=View(ring,f.Room);
                ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero); CheckMesh(view.Item1,new Vector2(100,100),85,1);
            }),
            ("PlayerTick passes configured artwork to its owned meditation ring", () => {
                var f=new Fixture(); f.ConfigureArt(Art(15)); f.Tick(true); var ring=Rings(f.Room)[0]; var view=View(ring,f.Room);
                ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero); True(view.Item1.sprites[0].element.name=="AuraFixture");
            }),
            ("Aura and death markers render after the shadow grab with native character masking", () => {
                var f=new Fixture();
                foreach(var ring in new[]{NewAura(f.Owner),NewBurst(new Vector2(100,100),120),ArtAura(f.Owner,Art(15)),ArtBurst(new Vector2(100,100),120,Art(15))}) {
                    var view=View(ring,f.Room); var camera=view.Item2; var foreground=camera.ReturnFContainer("Foreground");
                    var front=new FSprite("Futile_White"); foreground.AddChild(front);
                    for(int i=0;i<2;i++) {
                        ring.AddToContainer(view.Item1,camera,null); var sprite=view.Item1.sprites[0];
                        True(ReferenceEquals(foreground,sprite.container),"Ring must not enter the Midground shadow-caster grab");
                        Equal(foreground.GetChildIndex(camera.levelGraphic)+1,foreground.GetChildIndex(sprite));
                        True(foreground.GetChildIndex(sprite)<foreground.GetChildIndex(front));
                        True(ReferenceEquals(sprite.shader,f.Room.game.rainWorld.Shaders["Background"]),"Native object mask must keep the ring behind characters without recoloring PNG pixels");
                        True(sprite.facetType.name.StartsWith("RadianceRing"),"Ring needs a private material, not changes to the game's Background material");
                        var standard=new FSprite("Futile_White");
                        False(ReferenceEquals(standard.facetType,sprite.facetType));
                    }
                }
            }),
            ("Fully transparent pixels reject invisible artwork without rejecting faint visible art", () => {
                var type=Plugin.GetType("TheRadiance.PlagueRingArt",true);
                False((bool)Call(type,"HasVisiblePixels",(object)new[]{new Color32(255,255,255,0),new Color32(0,0,0,0)}));
                True((bool)Call(type,"HasVisiblePixels",(object)new[]{new Color32(255,190,60,1),new Color32(0,0,0,0)}));
            })
        };
        if (args.Length > 0)
            cases = cases.Where(test => test.Item1.IndexOf(args[0], StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        if (cases.Length == 0) throw new ArgumentException("No RangeNative test matched: " + args[0]);
        int failed=0,total=0;
        foreach(var test in cases) {
            if (args.Length > 0 && test.Item1.IndexOf(args[0],StringComparison.OrdinalIgnoreCase)<0) continue;
            total++;
            try { test.Item2(); Console.WriteLine("PASS "+test.Item1); }
            catch(Exception e) { failed++; Console.WriteLine("FAIL "+test.Item1+": "+e.GetBaseException()); }
        }
        Console.WriteLine($"{total-failed}/{total} native range/render tests passed");
        return failed==0 && total>0?0:1;
    }
    private static object Call(object target,string method,params object[] args)
    {
        var methodInfo = (target is Type type ? type : target.GetType()).GetMethod(method,Hidden)
            ?? throw new Exception("Missing production behavior: "+method);
        return methodInfo.Invoke(target is Type ? null : target,args);
    }
    private static object NewTeleportSystem(Action<Player> appearanceConsumed = null) => appearanceConsumed == null
        ? Activator.CreateInstance(TeleportType, Hidden, null, new object[] { 120f, 5d, 1d, null }, null)
        : Activator.CreateInstance(TeleportType, Hidden, null, new object[] { 120f, 5d, 1d, null, appearanceConsumed }, null);
    private static void TeleportTick(object system,Player player,object faith,bool eligible,bool controls,bool down,Vector2 direction) =>
        system.GetType().GetMethod("Tick",Hidden).Invoke(system,new object[]{player,faith,true,eligible,controls,down,direction});
    private static CosmeticSprite TeleportMarker(Room room) => (CosmeticSprite)room.updateList.Find(x=>x.GetType().Name=="TeleportPreview" && !x.slatedForDeletetion);
    private static void DrawMarker(CosmeticSprite marker,Room room,Vector2 cameraPos=default) {
        var view=View(marker,room); marker.DrawSprites(view.Item1,view.Item2,1,cameraPos);
    }
    private static CosmeticSprite NewTeleportPreview(Player owner) => (CosmeticSprite)Activator.CreateInstance(
        Plugin.GetType("TheRadiance.TeleportPreview",true),Hidden,null,new object[]{owner},null);
    private static void SetTeleportPreview(CosmeticSprite marker,Vector2 target,Vector2 direction,bool valid) =>
        marker.GetType().GetMethod("SetTarget",Hidden).Invoke(marker,new object[]{target,direction,valid});
    private static void PreviewTeleport(FSprite[] sprites,string file,Vector2 center)
    {
        using(var bmp=new Bitmap(160,160)) using(var g=System.Drawing.Graphics.FromImage(bmp)) {
            g.Clear(System.Drawing.Color.FromArgb(26,32,42)); g.SmoothingMode=SmoothingMode.AntiAlias;
            foreach(var sprite in sprites) {
                if (!sprite.isVisible) continue;
                var c=sprite.color; using(var brush=new SolidBrush(System.Drawing.Color.FromArgb((int)(sprite.alpha*255),(int)(c.r*255),(int)(c.g*255),(int)(c.b*255)))) {
                    if(sprite is TriangleMesh mesh) foreach(var tri in mesh.triangles) {
                        var points=new PointF[3]; int k=0;
                        foreach(int i in new[]{tri.a,tri.b,tri.c}) {var v=mesh.vertices[i]-center; points[k++]=new PointF(80+v.x*3,80-v.y*3);}
                        g.FillPolygon(brush,points);
                    } else {
                        g.ResetTransform(); g.TranslateTransform(80+(sprite.x-center.x)*3,80-(sprite.y-center.y)*3);
                        g.RotateTransform(-sprite.rotation);
                        g.FillRectangle(brush,-sprite.width*1.5f,-sprite.height*1.5f,sprite.width*3,sprite.height*3);
                        g.ResetTransform();
                    }
                }
            }
            bmp.Save(Path.Combine("artifacts",file));
        }
    }
    private static object NewTeleportState() => Activator.CreateInstance(Plugin.GetType("TheRadiance.TeleportState",true),true);
    private static object NewFaith(double amount) => Activator.CreateInstance(Plugin.GetType("TheRadiance.FaithState",true),Hidden,null,new object[]{amount,0d},null);
    private static double FaithLeft(object faith) => (double)faith.GetType().GetProperty("Remaining",Hidden).GetValue(faith);
    private static bool CastTeleport(Player player,object faith,object state,Vector2 dest,float range,double cost,double cooldown, Action<PlayerGraphics> reset=null) =>
        (bool)TeleportType.GetMethod("TryCast",Hidden).Invoke(null,new object[]{player,faith,state,dest,range,cost,cooldown,reset});
    private static Type TeleportType => Plugin.GetType("TheRadiance.TeleportSystem",true);
    private static Vector2? ResolveTeleport(Room room,Player player,Vector2 direction,float range) =>
        (Vector2?)TeleportType.GetMethod("Resolve",Hidden).Invoke(null,new object[]{room,player,direction,range});
    private static bool ValidTeleport(Room room,Player player,Vector2 dest,float range) =>
        (bool)TeleportType.GetMethod("ValidDestination",Hidden).Invoke(null,new object[]{room,player,dest,range});
    private static void Pair(Player player) => Set(player,"bodyChunks",new[]{
        new BodyChunk(player,0,new Vector2(100,100),5,1),new BodyChunk(player,1,new Vector2(100,90),5,1)});
    private static void OpenRoom(Room room) {
        for(int x=0;x<room.TileWidth;x++)for(int y=0;y<room.TileHeight;y++)room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Air;
    }
    private static bool InRange(Creature target,Room room,AbstractCreature source,Vector2 origin,float radius) =>
        (bool)Call(Plugin.GetType("TheRadiance.PlagueSystem",true),"InInfectionRange",target,room,source,origin,radius);

    private static string HostSeverity(object host) {
        var state=host.GetType().GetField("State",Hidden)?.GetValue(host) ?? throw new Exception("Host has no graded state");
        var severity=state.GetType().GetProperty("Severity",Hidden) ?? throw new Exception("Host state has no severity");
        return severity.GetValue(state).ToString();
    }
    private static void FireLaser(Fixture f) {
        var type=Plugin.GetType("TheRadiance.FaceLaser",true);
        var laser=Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,1,0},null);
        Set(laser,"room",f.Room);
        type.GetMethod("Fire",Hidden).Invoke(laser,new object[]{new Vector2(100,100),10f,8f,f.Plague});
    }
    private static bool SwordTarget(Creature target,Player owner) => (bool)Call(Plugin.GetType("TheRadiance.FlyingSword",true),"IsTarget",target,owner);
    private static Creature FindTarget(Room room,Player owner,Vector2 origin) => (Creature)Call(Plugin.GetType("TheRadiance.FlyingSword",true),"FindTarget",room,owner,origin);
    private static PhysicalObject FindPhysicalTarget(Room room,Player owner,Vector2 origin) => (PhysicalObject)Call(Plugin.GetType("TheRadiance.FlyingSword",true),"FindPhysicalTarget",room,owner,origin);
    private static void FlyingSwordJellyFishNative()
    {
        var f=new Fixture(); ClearTiles(f.Room);
        Set(f.Room,"physicalObjects",new List<PhysicalObject>[] { new(), new() });
        JellyFish fish=MakeJellyFish(f.Room,200,100);
        // This ordinary placed object is absent from AbstractRoom.creatures, so the old Creature-only lock cannot see it.
        True(FindTarget(f.Room,f.Owner,new Vector2(100,100))==null);
        Type swordType=Plugin.GetType("TheRadiance.FlyingSword",true);
        if (swordType.GetMethod("FindPhysicalTarget",Hidden)==null)
        {
            // Run the baseline production Update: with no creature target, it never sees the placed JellyFish.
            var dummy=Creature(f.Room,500,100);
            fish.firstChunk.pos=new Vector2(118,100); // One baseline tick crosses the real body-hit radius.
            var oldCtor=swordType.GetConstructor(Hidden,null,new[]{typeof(Player),typeof(Creature),typeof(float),typeof(Action<string>)},null);
            var oldSword=(CosmeticSprite)oldCtor.Invoke(new object[]{f.Owner,dummy,10f,null});
            Set(oldSword,"room",f.Room);
            oldSword.Update(false);
            Near(0,fish.firstChunk.vel.sqrMagnitude);
            True(!oldSword.slatedForDeletetion);
            Console.WriteLine("BASELINE OBSERVATION: Creature-only FindTarget returns null; one production Update sweeps through the close JellyFish but produces no hit impulse.");
            throw new Exception("RED: expected the ordinary JellyFish to be selected as a sword target, but a646 Creature-only FindTarget returned null.");
        }
        True(ReferenceEquals(fish,FindPhysicalTarget(f.Room,f.Owner,new Vector2(100,100))));
        True((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner));

        // Two overlapping chunks verify a single impact per physical object.
        Set(fish,"bodyChunks",new[] {
            new BodyChunk(fish,0,new Vector2(200,100),9.5f,0.2f),
            new BodyChunk(fish,1,new Vector2(201,100),9.5f,0.2f)
        });
        var ctor=swordType.GetConstructor(Hidden,null,new[]{typeof(Player),typeof(PhysicalObject),typeof(float),typeof(float),typeof(float),typeof(Action<string>)},null);
        True(ctor!=null,"PhysicalObject overload must remain explicit");
        var sword=(CosmeticSprite)ctor.Invoke(new object[]{f.Owner,fish,10f,20f,0f,null});
        Set(sword,"room",f.Room);
        fish.bodyChunks[0].pos=new Vector2(200,200); // The locked target moves before the first simulation tick.
        sword.Update(false);
        True(sword.vel.y>0f,"steering should follow the JellyFish after it moves");
        True(!sword.slatedForDeletetion,"the first tracking step must not hit the distant target");
        Vector2 predictedHit=GetVector(sword,"pos")+GetVector(sword,"vel").normalized*18f;
        fish.bodyChunks[0].pos=predictedHit; fish.bodyChunks[1].pos=predictedHit+new Vector2(1,0); // Move it onto the next swept segment.
        sword.Update(false);

        Near(20,fish.firstChunk.vel.magnitude); // 4f impulse / 0.2 chunk mass.
        Near(0,fish.bodyChunks[1].vel.sqrMagnitude); // One projectile hit per object, not one per overlapping chunk.
        True(!fish.slatedForDeletetion,"flying sword must not destroy a JellyFish");
        True(!fish.dead,"flying sword must not kill a JellyFish");
        True(sword.slatedForDeletetion,"Impact consumes the sword after its first contact");
        Equal(0,f.Room.abstractRoom.creatures.Count); // No Creature, infection, or kill/reward path is fabricated.

        // Explicitly excluded non-targets remain ineligible.
        var ripple=(Watcher.RippleJelly)Bare<Watcher.RippleJelly>();
        Set(ripple,"room",f.Room); Set(ripple,"bodyChunks",new[]{new BodyChunk(ripple,0,new Vector2(125,100),9f,0.2f)});
        Set(ripple,"abstractPhysicalObject",Bare<AbstractCreature>());
        Set(ripple,"canBeHitByWeapons",false);
        False((bool)Call(swordType,"IsPhysicalTarget",ripple,f.Owner));
        Set(ripple,"canBeHitByWeapons",true);
        False((bool)Call(swordType,"IsPhysicalTarget",ripple,f.Owner)); // Type allowlist excludes ripple neurons even if the flag is changed.
        var rock=Bare<Rock>(); Set(rock,"abstractPhysicalObject",Bare<AbstractCreature>());
        Set(rock,"room",f.Room); Set(rock,"bodyChunks",new[]{new BodyChunk(rock,0,new Vector2(130,100),5f,0.2f)});
        False((bool)Call(swordType,"IsPhysicalTarget",rock,f.Owner));
    }
    private static void FlyingSwordCreatureMainChunk()
    {
        var f=new Fixture(); ClearTiles(f.Room); EnsurePhysicalLayers(f.Room);
        var creature=Creature(f.Room,900,100);
        Set(creature,"bodyChunks",new[] { new BodyChunk(creature,0,new Vector2(900,100),5f,1f), new BodyChunk(creature,1,new Vector2(140,160),5f,1f) });
        Set(creature,"mainBodyChunkIndex",1);
        Set(creature,"grabbedBy",new List<Creature.Grasp>());
        f.Room.abstractRoom.creatures.Add(creature.abstractCreature); f.Room.physicalObjects[0].Add(creature);
        True(ReferenceEquals(creature,FindPhysicalTarget(f.Room,f.Owner,new Vector2(100,100))));
        var swordType=Plugin.GetType("TheRadiance.FlyingSword",true);
        var ctor=swordType.GetConstructor(Hidden,null,new[]{typeof(Player),typeof(Creature),typeof(float),typeof(float),typeof(float),typeof(Action<string>)},null);
        var sword=(CosmeticSprite)ctor.Invoke(new object[]{f.Owner,creature,10f,20f,0f,null});
        Set(sword,"room",f.Room);
        Vector2 initialVelocity=GetVector(sword,"vel");
        True(initialVelocity.y>0f && initialVelocity.x>0f,"initial aim must use mainBodyChunk at index 1, not distant firstChunk");
        creature.mainBodyChunk.pos=new Vector2(140,250);
        sword.Update(false);
        True(sword.vel.y>initialVelocity.y,"steering must continue to use the Creature mainBodyChunk");
    }
    private static void FlyingSwordHeldJellyFish()
    {
        var f=new Fixture(); ClearTiles(f.Room); EnsurePhysicalLayers(f.Room);
        var fish=MakeJellyFish(f.Room,105,100);
        var swordType=Plugin.GetType("TheRadiance.FlyingSword",true);
        var ctor=swordType.GetConstructor(Hidden,null,new[]{typeof(Player),typeof(PhysicalObject),typeof(float),typeof(float),typeof(float),typeof(Action<string>)},null);
        var sword=(CosmeticSprite)ctor.Invoke(new object[]{f.Owner,fish,10f,20f,0f,null});
        Set(sword,"room",f.Room);
        HoldBy(fish,f.Owner);
        False((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner));
        True(FindPhysicalTarget(f.Room,f.Owner,new Vector2(100,100))==null);
        sword.Update(false); // Starting-overlap must obey the same held-object filter as native swept collision.
        Near(0,fish.firstChunk.vel.sqrMagnitude);
        True(!sword.slatedForDeletetion,"owner-held JellyFish must not consume the sword on overlap");

        var movingFish=MakeJellyFish(f.Room,180,100);
        var movingSword=(CosmeticSprite)ctor.Invoke(new object[]{f.Owner,movingFish,10f,20f,0f,null});
        Set(movingSword,"room",f.Room); movingSword.Update(false);
        Vector2 contact=GetVector(movingSword,"pos")+GetVector(movingSword,"vel").normalized*18f;
        movingFish.firstChunk.pos=contact;
        HoldBy(movingFish,f.Owner); // The item becomes held after launch but before an otherwise colliding sweep.
        movingSword.Update(false);
        Near(0,movingFish.firstChunk.vel.sqrMagnitude);
        True(!movingSword.slatedForDeletetion,"a newly owner-held JellyFish must be filtered before collision");
    }
    private static void FlyingSwordJellyFishGuards()
    {
        var f=new Fixture(); ClearTiles(f.Room); EnsurePhysicalLayers(f.Room);
        var fish=MakeJellyFish(f.Room,180,100);
        var swordType=Plugin.GetType("TheRadiance.FlyingSword",true);
        True((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner));
        Set(fish,"canBeHitByWeapons",false); False((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner)); Set(fish,"canBeHitByWeapons",true);
        Set(fish,"dead",true); False((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner)); Set(fish,"dead",false);
        Set(fish,"slatedForDeletetion",true); False((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner)); Set(fish,"slatedForDeletetion",false);
        Set(fish,"bodyChunks",Array.Empty<BodyChunk>()); False((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner));
        Set(fish,"bodyChunks",new[]{new BodyChunk(fish,0,new Vector2(180,100),9.5f,0.2f)});
        Set(fish,"room",NewRoom()); False((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner)); Set(fish,"room",f.Room);
        Set(fish.abstractPhysicalObject,"rippleLayer",1); False((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner));
        Set(fish.abstractPhysicalObject,"rippleBothSides",true); True((bool)Call(swordType,"IsPhysicalTarget",fish,f.Owner));
        Set(fish.abstractPhysicalObject,"rippleBothSides",false); Set(fish.abstractPhysicalObject,"rippleLayer",0);
        fish.firstChunk.pos=new Vector2(901,100); True(FindPhysicalTarget(f.Room,f.Owner,new Vector2(100,100))==null);
        fish.firstChunk.pos=new Vector2(180,100); FillVerticalWall(f.Room,7);
        True(FindPhysicalTarget(f.Room,f.Owner,new Vector2(100,100))==null);
    }
    private static void FlyingSwordJellyFishRetarget()
    {
        var f=new Fixture(); ClearTiles(f.Room); EnsurePhysicalLayers(f.Room);
        var oldTarget=MakeJellyFish(f.Room,200,100);
        var newTarget=MakeJellyFish(f.Room,250,150);
        var swordType=Plugin.GetType("TheRadiance.FlyingSword",true);
        var ctor=swordType.GetConstructor(Hidden,null,new[]{typeof(Player),typeof(PhysicalObject),typeof(float),typeof(float),typeof(float),typeof(Action<string>)},null);
        var sword=(CosmeticSprite)ctor.Invoke(new object[]{f.Owner,oldTarget,10f,20f,0f,null});
        Set(sword,"room",f.Room); sword.Update(false);
        Set(oldTarget,"dead",true);
        sword.Update(false);
        True(ReferenceEquals(newTarget,swordType.GetField("target",Hidden).GetValue(sword)));
    }
    private static JellyFish MakeJellyFish(Room room,float x,float y)
    {
        EnsurePhysicalLayers(room);
        var fish=Bare<JellyFish>();
        var abstractObject=Bare<AbstractCreature>();
        Set(fish,"abstractPhysicalObject",abstractObject); Set(fish,"room",room); Set(fish,"dead",false);
        Set(abstractObject,"rippleLayer",0);
        Set(fish,"canBeHitByWeapons",true);
        Set(fish,"grabbedBy",new List<Creature.Grasp>());
        Set(fish,"bodyChunks",new[]{new BodyChunk(fish,0,new Vector2(x,y),9.5f,0.2f)});
        room.physicalObjects[0].Add(fish);
        return fish;
    }
    private static void EnsurePhysicalLayers(Room room)
    {
        if (room.physicalObjects==null) Set(room,"physicalObjects",new List<PhysicalObject>[] { new(), new() });
    }
    private static void HoldBy(JellyFish fish,Creature owner)
    {
        var grasp=(Creature.Grasp)Bare<Creature.Grasp>();
        Set(grasp,"grabber",owner);
        fish.grabbedBy.Add(grasp);
    }
    private static Vector2 GetVector(object target,string name) => (Vector2)target.GetType().GetField(name,Hidden).GetValue(target);
    private static bool OriginallyAttackable(object host) => (bool)host.GetType().GetField("OriginallyAttackable",Hidden).GetValue(host);
    private static int HitTarget(Player owner,Creature target)
    {
        int count=0;
        On.Creature.orig_Violence original=(self,source,momentum,chunk,appendage,type,damage,stun)=>{count++;};
        var swordType=Plugin.GetType("TheRadiance.FlyingSword",true);
        var ctor=swordType.GetConstructor(Hidden,null,new[]{typeof(Player),typeof(Creature),typeof(float),typeof(Action<string>)},null);
        var sword=ctor.Invoke(new object[]{owner,target,10f,null});
        Set(sword,"room",target.room);
        try { swordType.GetMethod("Hit",Hidden).Invoke(sword,new object[]{target.mainBodyChunk}); }
        catch(TargetInvocationException e) when(e.InnerException is System.Security.SecurityException) { }
        return target is RangeCreature range ? range.AcceptedHits : count;
    }
    private static void SkillLaserNative()
    {
        var f=new Fixture();ClearTiles(f.Room);
        var target=(RangeCreature)Creature(f.Room,150,100); ((HealthState)target.abstractCreature.state).health=.1f;
        Set(target,"bodyChunks",new[]{new BodyChunk(target,0,new Vector2(150,100),5f,1f),new BodyChunk(target,1,new Vector2(160,100),5f,1f)});
        f.Room.abstractRoom.creatures.Add(target.abstractCreature);
        var behind=(RangeCreature)Creature(f.Room,80,100);f.Room.abstractRoom.creatures.Add(behind.abstractCreature);
        var otherLayer=(RangeCreature)Creature(f.Room,190,100);otherLayer.abstractCreature.rippleLayer=1;f.Room.abstractRoom.creatures.Add(otherLayer.abstractCreature);
        var pet=(RangeCreature)Creature(f.Room,210,100);SetRecognizedFriend(pet,f.Owner);f.Room.abstractRoom.creatures.Add(pet.abstractCreature);
        var outside=(RangeCreature)Creature(f.Room,650,100);f.Room.abstractRoom.creatures.Add(outside.abstractCreature);
        var sword=Plugin.GetType("TheRadiance.FlyingSword",true);sword.GetField("TargetOverride",Hidden).SetValue(null,null);
        RangeCreature.InfectionProbe=c=>f.Hosts.Contains(c.abstractCreature);
        var type=Plugin.GetType("TheRadiance.FaceLaser",true);
        var beam=Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,1,0,.15f},null);
        f.Room.AddObject((UpdatableAndDeletable)beam);
        type.GetMethod("Fire",Hidden).Invoke(beam,new object[]{new Vector2(104,100),10f,8f,f.Plague});
        Equal(1,target.AcceptedHits);True(target.InfectionAtHit);Near(10,target.LastDamage);Near(.1,target.HealthBefore);Near(0,target.LastStun);True(target.LastMomentum==null);
        Equal(0,behind.AcceptedHits);Equal(0,otherLayer.AcceptedHits);Equal(0,pet.AcceptedHits);Equal(0,outside.AcceptedHits);
        True(((HealthState)target.abstractCreature.state).health<0);
        var view=View((CosmeticSprite)beam,f.Room);((CosmeticSprite)beam).DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
        True(Math.Abs(view.Item1.sprites[0].scaleY*16-8)<.01f);True(view.Item1.sprites[0].scaleX*16>=400);PreviewLine(view.Item1.sprites[0],"five-skills-laser-beam.png");
        RangeCreature.InfectionProbe=null;
    }

    private static void NativeLaserViolence()
    {
        var f=new Fixture(); f.InstallSwordCallbacks();
        var resistant=NativeCreature(f.Room,180,100); SetResistance(resistant,2f,5f,2f);
        var vulnerable=NativeCreature(f.Room,240,100); SetResistance(vulnerable,2f,1f,2f);
        f.Room.abstractRoom.creatures.Add(resistant.abstractCreature); f.Room.abstractRoom.creatures.Add(vulnerable.abstractCreature);
        NativeLaserCreature.BeforeDieProbe=c=>f.Hosts.Contains(c.abstractCreature);
        var laserType=Plugin.GetType("TheRadiance.FaceLaser",true);
        var laser=Activator.CreateInstance(laserType,Hidden,null,new object[]{f.Owner,1,0,.15f},null); Set(laser,"room",f.Room);
        laserType.GetMethod("Fire",Hidden).Invoke(laser,new object[]{new Vector2(100,100),10f,8f,f.Plague});
        Equal(0,resistant.DeathCalls); Equal(1,vulnerable.DeathCalls);
        True(vulnerable.InfectedBeforeDeath,"infection did not precede native lethal Violence");
        Equal(1,resistant.stun); // Native base blunt effect remains; the beam adds no stun.
        Near(0,resistant.mainBodyChunk.vel.sqrMagnitude); NativeLaserCreature.BeforeDieProbe=null;
    }

    private static void SkillSpikeAnchorsNative()
    {
        var f=new Fixture();ClearTiles(f.Room);
        for(int x=0;x<f.Room.TileWidth;x++){f.Room.Tiles[x,4].Terrain=Room.Tile.TerrainType.Solid;f.Room.Tiles[x,8].Terrain=Room.Tile.TerrainType.Floor;}
        Type spike=Plugin.GetType("TheRadiance.GroundSpikesEffect",true);
        var anchors=(List<Vector2>)spike.GetMethod("GetAnchors",Hidden).Invoke(null,new object[]{f.Room,256,20f});
        True(anchors.Count>0&&anchors.Count<=256);True(anchors.Exists(p=>Math.Abs(p.x-30)<.01&&Math.Abs(p.y-90)<.01),"20-pixel spike spacing must keep an anchor in the old 40-pixel gap");True(anchors.Exists(p=>Math.Abs(p.y-170)<.01));
        for(int i=0;i<anchors.Count;i++)for(int j=i+1;j<anchors.Count;j++)True((anchors[i]-anchors[j]).magnitude>=20-.001f);
        var capped=(List<Vector2>)spike.GetMethod("GetAnchors",Hidden).Invoke(null,new object[]{f.Room,3,20f});Equal(3,capped.Count);True(capped[0].x<capped[1].x&&capped[1].x<capped[2].x,"Capped anchors should remain room-distributed");
        f.Room.Tiles[4,9].Terrain=Room.Tile.TerrainType.Solid;
        var effect=Activator.CreateInstance(spike,Hidden,null,new object[]{f.Owner,10f,256,20f,100f,8,f.Plague},null);
        Set(effect,"room",f.Room);float top=(float)spike.GetMethod("VisibleTop",Hidden).Invoke(effect,new object[]{new Vector2(90,90),100f});True(top<190);
        var target=(RangeCreature)Creature(f.Room,30,100);Set(target,"bodyChunks",new[]{new BodyChunk(target,0,new Vector2(30,100),5f,1f),new BodyChunk(target,1,new Vector2(31,100),5f,1f)});f.Room.abstractRoom.creatures.Add(target.abstractCreature);
        f.InstallSwordCallbacks();RangeCreature.InfectionProbe=c=>f.Hosts.Contains(c.abstractCreature);f.Room.AddObject((UpdatableAndDeletable)effect);((UpdatableAndDeletable)effect).Update(false);Equal(1,target.AcceptedHits);True(target.InfectionAtHit);RangeCreature.InfectionProbe=null;
    }
    private static void OrbNative()
    {
        var f=new Fixture();ClearTiles(f.Room);
        var first=(RangeCreature)Creature(f.Room,130,100);var second=(RangeCreature)Creature(f.Room,165,100);
        f.Room.abstractRoom.creatures.Add(first.abstractCreature);f.Room.abstractRoom.creatures.Add(second.abstractCreature);
        var sword=Plugin.GetType("TheRadiance.FlyingSword",true);sword.GetField("TargetOverride",Hidden).SetValue(null,null);
        RangeCreature.InfectionProbe=c=>f.Hosts.Contains(c.abstractCreature);
        Type orbType=Plugin.GetType("TheRadiance.HomingOrb",true);
        var orb=Activator.CreateInstance(orbType,Hidden,null,new object[]{f.Owner,first,10f,100f,12f,4d,f.Plague,null},null);
        f.Room.AddObject((UpdatableAndDeletable)orb);
        for(int i=0;i<5&&!((UpdatableAndDeletable)orb).slatedForDeletetion;i++)((UpdatableAndDeletable)orb).Update(false);
        Equal(1,first.AcceptedHits);Equal(1,second.AcceptedHits);True(first.InfectionAtHit&&second.InfectionAtHit);
        Near(10,first.LastDamage);True(first.LastType==global::Creature.DamageType.Explosion);Near(0,first.LastStun);True(first.LastMomentum.HasValue);
        RangeCreature.InfectionProbe=null;
    }

    private static void BigEelOrbBodyHitNative()
    {
        MethodInfo violence=typeof(BigEel).GetMethod("Violence",Hidden);
        True(violence!=null&&(violence.DeclaringType==typeof(BigEel)||violence.DeclaringType==typeof(Creature)),"BigEel must use its native Violence implementation");
        Console.WriteLine("BigEel.Violence implementation: "+violence.DeclaringType.FullName);
        float directDamage=RunBigEelOrbHit(false);
        True(directDamage>0,"A directly hit BigEel must take its native damage, accounting for its configured resistance");
        float tailDamage=RunBigEelOrbHit(true);
        Near(directDamage,tailDamage);
    }

    private static float RunBigEelOrbHit(bool distantHead)
    {
        var f=new Fixture();OpenRoom(f.Room);f.InstallSwordCallbacks();
        var eel=distantHead?MakeBigEelTarget(f.Room,new Vector2(250,100),new Vector2(110,100)):MakeBigEelTarget(f.Room,new Vector2(110,100));
        var health=(HealthState)eel.abstractCreature.state;
        f.Room.abstractRoom.creatures.Add(eel.abstractCreature);
        BigEel nearby=null;HealthState nearbyHealth=null;
        if(distantHead)
        {
            nearby=MakeBigEelTarget(f.Room,new Vector2(260,100),new Vector2(115,100));
            nearbyHealth=(HealthState)nearby.abstractCreature.state;f.Room.abstractRoom.creatures.Add(nearby.abstractCreature);
        }
        True((bool)Call(Plugin.GetType("TheRadiance.SkillEffectMath",true),"Eligible",eel,f.Owner),"BigEel fixture must pass the production target policy");
        True(f.Room.game.IsStorySession&&eel.room==f.Owner.room&&eel.abstractPhysicalObject.rippleLayer==f.Owner.abstractPhysicalObject.rippleLayer,"BigEel fixture must satisfy production infection room/session/layer gates");
        Type orbType=Plugin.GetType("TheRadiance.HomingOrb",true);
        var orb=Activator.CreateInstance(orbType,Hidden,null,new object[]{f.Owner,eel,10f,100f,12f,4d,f.Plague,null},null);
        Set(orb,"pos",new Vector2(100,100));Set(orb,"lastPos",new Vector2(100,100));Set(orb,"vel",new Vector2(12,0));
        f.Room.AddObject((UpdatableAndDeletable)orb);Set(orb,"room",f.Room);
        ((UpdatableAndDeletable)orb).Update(false);
        True(((UpdatableAndDeletable)orb).slatedForDeletetion,"Direct BigEel body impact should resolve one explosion");
        True(f.Hosts.Contains(eel.abstractCreature),"The Orb impact must register plague for the directly hit BigEel");
        Near(10,100f-health.health);
        if(nearby!=null){True(f.Hosts.Contains(nearby.abstractCreature),"The blast must find a nearby BigEel tail even when its main chunk is outside the 100px radius");Near(10,100f-nearbyHealth.health);}
        object hitSet=orbType.GetField("hit",Hidden).GetValue(orb);int orbHits=(int)hitSet.GetType().GetProperty("Count").GetValue(hitSet);
        Equal(distantHead?2:1,orbHits);
        Equal(1,CountOrbBursts(f.Room));
        float healthAfter=health.health,nearbyHealthAfter=nearbyHealth?.health??0f;
        ((UpdatableAndDeletable)orb).Update(false);
        Near(healthAfter,health.health);if(nearbyHealth!=null)Near(nearbyHealthAfter,nearbyHealth.health);Equal(1,CountOrbBursts(f.Room));
        return 100f-health.health;
    }

    private static int CountOrbBursts(Room room) => room.updateList.FindAll(x=>x.GetType().Name=="OrbBurstEffect").Count;

    private static void OrbLaunchTierSnapshotNative()
    {
        var f=new Fixture();ClearTiles(f.Room);f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");
        var target=(RangeCreature)Creature(f.Room,180,100);f.Room.abstractRoom.creatures.Add(target.abstractCreature);f.InstallSwordCallbacks();
        var plugin=(TheRadiance.Plugin)Bare<TheRadiance.Plugin>();InitSkillDispatchPlugin(plugin,f);
        SetConfig(plugin,"orbCost",6d);SetConfig(plugin,"orbCooldown",1d);SetConfig(plugin,"orbDamage",10f);
        SetConfig(plugin,"orbRadius",100f);SetConfig(plugin,"orbSpeed",14.4f);SetConfig(plugin,"orbLifetime",8d);
        var data=f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData;
        data.unrecognizedSaveStrings.Clear();data.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>4");
        var objects=(IList)typeof(TheRadiance.Plugin).GetField("skillObjects",Hidden).GetValue(plugin);
        Type stateType=Plugin.GetType("TheRadiance.SkillPlayerState",true),orbType=Plugin.GetType("TheRadiance.HomingOrb",true);
        object latestState=null;
        object ResolveAtTier(int tier)
        {
            data.karma=tier-1;
            object state=Activator.CreateInstance(stateType,true);
            latestState=state;
            Set(state,"Cast",Enum.Parse(Plugin.GetType("TheRadiance.SkillIntent",true),"Orb"));Set(state,"CastRoom",f.Room);
            object faith=NewFaith(20);
            typeof(TheRadiance.Plugin).GetMethod("ResolveSkill",Hidden).Invoke(plugin,new[]{(object)f.Owner,faith,state});
            True(FaithLeft(faith)<20,"A learned Orb should still spend its configured launch cost.");
            return objects.Cast<object>().Last(x=>x.GetType().Name=="HomingOrb");
        }
        object tierTen=ResolveAtTier(10);
        Equal(240,(int)orbType.GetField("wallWindowTicks",Hidden).GetValue(tierTen));
        Equal(320,(int)orbType.GetField("lifetimeTicks",Hidden).GetValue(tierTen));
        Near(14.4,(float)orbType.GetField("speed",Hidden).GetValue(tierTen));
        object tierOne=ResolveAtTier(1);
        Equal(80,(int)orbType.GetField("wallWindowTicks",Hidden).GetValue(tierOne));
        Equal(240,(int)orbType.GetField("wallWindowTicks",Hidden).GetValue(tierTen));
        Equal(80,(int)orbType.GetField("wallWindowTicks",Hidden).GetValue(ResolveAtTier(6)));
        Equal(160,(int)orbType.GetField("wallWindowTicks",Hidden).GetValue(ResolveAtTier(7)));
        object tierNine=ResolveAtTier(9);
        Equal(160,(int)orbType.GetField("wallWindowTicks",Hidden).GetValue(tierNine));
        Near(1d,(double)stateType.GetField("OrbCooldown",Hidden).GetValue(latestState));
        for(int tick=0;tick<39;tick++)stateType.GetMethod("TickCooldowns",Hidden).Invoke(latestState,new object[]{.025d});
        True((double)stateType.GetField("OrbCooldown",Hidden).GetValue(latestState)>0,"Orb cooldown expired before 40 active ticks.");
        stateType.GetMethod("TickCooldowns",Hidden).Invoke(latestState,new object[]{.025d});
        Near(0,(double)stateType.GetField("OrbCooldown",Hidden).GetValue(latestState));

        Set(f.Room.game,"pauseUpdate",true);
        ((UpdatableAndDeletable)tierTen).Update(false);
        Equal(0,(int)orbType.GetField("age",Hidden).GetValue(tierTen));
        Set(f.Room.game,"pauseUpdate",false);
        ((UpdatableAndDeletable)tierTen).Update(false);
        Equal(1,(int)orbType.GetField("age",Hidden).GetValue(tierTen));
    }

    private static void OrbWallWindowNative()
    {
        foreach(int window in new[]{80,160,240})
        {
            var f=new Fixture();ClearTiles(f.Room);
            for(int y=0;y<f.Room.TileHeight;y++)f.Room.Tiles[7,y].Terrain=Room.Tile.TerrainType.Solid;
            var target=(RangeCreature)Creature(f.Room,300,100);
            Type orbType=Plugin.GetType("TheRadiance.HomingOrb",true);
            var orb=Activator.CreateInstance(orbType,Hidden,null,new object[]{f.Owner,target,10f,100f,12f,10d,f.Plague,null,null,window},null);
            Set(orb,"target",null);Set(orb,"pos",new Vector2(130,100));Set(orb,"lastPos",new Vector2(130,100));Set(orb,"vel",Vector2.zero);
            f.Room.AddObject((UpdatableAndDeletable)orb);
            for(int tick=0;tick<window-1;tick++)((UpdatableAndDeletable)orb).Update(false);
            Set(orb,"pos",new Vector2(130,100));Set(orb,"lastPos",new Vector2(130,100));Set(orb,"vel",new Vector2(12,0));
            ((UpdatableAndDeletable)orb).Update(false);
            Equal(window,(int)orbType.GetField("age",Hidden).GetValue(orb));
            True(!((UpdatableAndDeletable)orb).slatedForDeletetion,"Orb expired before its tier's wall window ended.");
            Vector2 crossed=(Vector2)orbType.GetField("pos",Hidden).GetValue(orb);
            True(f.Room.GetTile(crossed).Solid,"The final active window tick did not permit entering solid terrain.");

            var boundaryFixture=new Fixture();ClearTiles(boundaryFixture.Room);
            for(int y=0;y<boundaryFixture.Room.TileHeight;y++)boundaryFixture.Room.Tiles[7,y].Terrain=Room.Tile.TerrainType.Solid;
            var boundaryOrb=Activator.CreateInstance(orbType,Hidden,null,new object[]{boundaryFixture.Owner,target,10f,100f,12f,10d,boundaryFixture.Plague,null,null,window},null);
            Set(boundaryOrb,"target",null);Set(boundaryOrb,"pos",new Vector2(130,100));Set(boundaryOrb,"lastPos",new Vector2(130,100));Set(boundaryOrb,"vel",Vector2.zero);
            boundaryFixture.Room.AddObject((UpdatableAndDeletable)boundaryOrb);
            for(int tick=0;tick<window;tick++)((UpdatableAndDeletable)boundaryOrb).Update(false);
            Set(boundaryOrb,"pos",new Vector2(130,100));Set(boundaryOrb,"lastPos",new Vector2(130,100));Set(boundaryOrb,"vel",new Vector2(12,0));
            Vector2? expectedWall=SharedPhysics.ExactTerrainRayTracePos(boundaryFixture.Room,new Vector2(130,100),new Vector2(142,100));
            True(expectedWall.HasValue,"The terrain fixture did not expose the expected wall intersection.");
            ((UpdatableAndDeletable)boundaryOrb).Update(false);
            True(((UpdatableAndDeletable)boundaryOrb).slatedForDeletetion,"After the window, terrain collision from open space must return to normal.");
            Vector2 impact=(Vector2)orbType.GetField("pos",Hidden).GetValue(boundaryOrb);
            Near(expectedWall.Value.x,impact.x);Near(expectedWall.Value.y,impact.y);
            Equal(1,CountOrbBursts(boundaryFixture.Room));

            Set(orb,"pos",new Vector2(150,100));Set(orb,"lastPos",new Vector2(150,100));Set(orb,"vel",Vector2.zero);
            ((UpdatableAndDeletable)orb).Update(false);
            True(((UpdatableAndDeletable)orb).slatedForDeletetion,"An orb already embedded in solid terrain at window expiry must explode.");
            Equal(1,CountOrbBursts(f.Room));
        }
    }

    private static void OrbDefaultLifetimeNative()
    {
        Type orbType=Plugin.GetType("TheRadiance.HomingOrb",true);
        var wallFixture=new Fixture();ClearTiles(wallFixture.Room);
        for(int y=0;y<wallFixture.Room.TileHeight;y++)wallFixture.Room.Tiles[7,y].Terrain=Room.Tile.TerrainType.Solid;
        var wallTarget=(RangeCreature)Creature(wallFixture.Room,300,100);
        var wallOrb=Activator.CreateInstance(orbType,Hidden,null,new object[]{wallFixture.Owner,wallTarget,10f,100f,12f,8d,wallFixture.Plague,null,null,240},null);
        Set(wallOrb,"target",null);Set(wallOrb,"pos",new Vector2(130,100));Set(wallOrb,"lastPos",new Vector2(130,100));Set(wallOrb,"vel",Vector2.zero);
        wallFixture.Room.AddObject((UpdatableAndDeletable)wallOrb);
        Equal(320,(int)orbType.GetField("lifetimeTicks",Hidden).GetValue(wallOrb));
        Set(wallFixture.Room.game,"pauseUpdate",true);((UpdatableAndDeletable)wallOrb).Update(false);
        Equal(0,(int)orbType.GetField("age",Hidden).GetValue(wallOrb));Set(wallFixture.Room.game,"pauseUpdate",false);
        for(int tick=0;tick<239;tick++)((UpdatableAndDeletable)wallOrb).Update(false);
        Set(wallOrb,"pos",new Vector2(130,100));Set(wallOrb,"lastPos",new Vector2(130,100));Set(wallOrb,"vel",new Vector2(12,0));
        ((UpdatableAndDeletable)wallOrb).Update(false);
        Equal(240,(int)orbType.GetField("age",Hidden).GetValue(wallOrb));
        True(!((UpdatableAndDeletable)wallOrb).slatedForDeletetion&&wallFixture.Room.GetTile((Vector2)orbType.GetField("pos",Hidden).GetValue(wallOrb)).Solid,
            "The tier-ten wall window should remain open for all 240 active ticks.");
        ((UpdatableAndDeletable)wallOrb).Update(false);
        Equal(241,(int)orbType.GetField("age",Hidden).GetValue(wallOrb));
        True(((UpdatableAndDeletable)wallOrb).slatedForDeletetion,"Terrain collision should resume at tick 241 with 79 ticks of lifetime remaining.");

        var lifeFixture=new Fixture();ClearTiles(lifeFixture.Room);
        var lifeTarget=(RangeCreature)Creature(lifeFixture.Room,300,100);
        var lifeOrb=Activator.CreateInstance(orbType,Hidden,null,new object[]{lifeFixture.Owner,lifeTarget,10f,100f,12f,8d,lifeFixture.Plague,null,null,240},null);
        Set(lifeOrb,"target",null);Set(lifeOrb,"pos",new Vector2(130,100));Set(lifeOrb,"lastPos",new Vector2(130,100));Set(lifeOrb,"vel",Vector2.zero);
        lifeFixture.Room.AddObject((UpdatableAndDeletable)lifeOrb);
        for(int tick=0;tick<320;tick++)((UpdatableAndDeletable)lifeOrb).Update(false);
        Equal(320,(int)orbType.GetField("age",Hidden).GetValue(lifeOrb));
        True(!((UpdatableAndDeletable)lifeOrb).slatedForDeletetion,"An eight-second Orb should remain active through its 320th simulation tick.");
        ((UpdatableAndDeletable)lifeOrb).Update(false);
        Equal(321,(int)orbType.GetField("age",Hidden).GetValue(lifeOrb));
        True(((UpdatableAndDeletable)lifeOrb).slatedForDeletetion,"The Orb should be cleaned up on the active tick after its 320-tick lifetime.");
    }

    // A bare actual BigEel with a minimal controlled template; this is not a game-constructed creature/template.
    private static BigEel MakeBigEelTarget(Room room,params Vector2[] positions)
    {
        var eel=Make<BigEel>(room,positions[0].x,positions[0].y);
        eel.Template.type=CreatureTemplate.Type.BigEel;
        eel.Template.baseDamageResistance=1f;eel.Template.baseStunResistance=1f;eel.Template.instantDeathDamageLimit=1000f;
        eel.Template.damageRestistances[global::Creature.DamageType.Explosion.Index,0]=1f;
        eel.abstractCreature.state=new HealthState(eel.abstractCreature);((HealthState)eel.abstractCreature.state).health=100f;
        var chunks=new BodyChunk[positions.Length];for(int i=0;i<positions.Length;i++)chunks[i]=new BodyChunk(eel,i,positions[i],5f,1f);
        Set(eel,"bodyChunks",chunks);return eel;
    }

    private static void OrbAndRainTerrainNative()
    {
        var f=new Fixture();ClearTiles(f.Room);
        var behind=(RangeCreature)Creature(f.Room,165,100);
        f.Room.abstractRoom.creatures.Add(behind.abstractCreature);
        for(int y=0;y<f.Room.TileHeight;y++)f.Room.Tiles[7,y].Terrain=Room.Tile.TerrainType.Solid;
        var sword=Plugin.GetType("TheRadiance.FlyingSword",true);sword.GetField("TargetOverride",Hidden).SetValue(null,null);
        Type orbType=Plugin.GetType("TheRadiance.HomingOrb",true);var orb=Activator.CreateInstance(orbType,Hidden,null,new object[]{f.Owner,behind,10f,100f,12f,4d,f.Plague,null},null);f.Room.AddObject((UpdatableAndDeletable)orb);
        for(int i=0;i<5&&!((UpdatableAndDeletable)orb).slatedForDeletetion;i++)((UpdatableAndDeletable)orb).Update(false);
        Equal(0,behind.AcceptedHits);Equal(1,CountOrbBursts(f.Room));
        ((UpdatableAndDeletable)orb).Update(false);Equal(0,behind.AcceptedHits);Equal(1,CountOrbBursts(f.Room));
        ClearTiles(f.Room);
        Type rainType=Plugin.GetType("TheRadiance.SwordRainEffect",true);MethodInfo laneCount=rainType.GetMethod("LaneCountForRoom",Hidden);int dense=(int)laneCount.Invoke(null,new object[]{f.Room,20f,256,20});Equal(30,dense);Equal(20,(int)laneCount.Invoke(null,new object[]{f.Room,0f,256,20}));Equal(10,(int)laneCount.Invoke(null,new object[]{f.Room,20f,10,20}));
        var onLane=(RangeCreature)Creature(f.Room,30,300);Set(onLane,"bodyChunks",new[]{new BodyChunk(onLane,0,new Vector2(30,300),5f,1f),new BodyChunk(onLane,1,new Vector2(30,300),5f,1f)});
        var offLane=(RangeCreature)Creature(f.Room,60,300);var pet=(RangeCreature)Creature(f.Room,30,300);SetRecognizedFriend(pet,f.Owner);
        f.Room.abstractRoom.creatures.Add(onLane.abstractCreature);f.Room.abstractRoom.creatures.Add(offLane.abstractCreature);f.Room.abstractRoom.creatures.Add(pet.abstractCreature);
        RangeCreature.InfectionProbe=c=>f.Hosts.Contains(c.abstractCreature);
        var rain=Activator.CreateInstance(rainType,Hidden,null,new object[]{f.Owner,10f,dense,8f,.6d,f.Plague},null);f.Room.AddObject((UpdatableAndDeletable)rain);
        for(int i=0;i<24;i++)((UpdatableAndDeletable)rain).Update(false);
        Equal(1,onLane.AcceptedHits);True(onLane.InfectionAtHit);Equal(0,offLane.AcceptedHits);Equal(0,pet.AcceptedHits);Near(10,onLane.LastDamage);True(onLane.LastType==global::Creature.DamageType.Stab);
        Type intentType=Plugin.GetType("TheRadiance.SkillIntent",true);object rainIntent=Enum.Parse(intentType,"SwordRain");var warning=(CosmeticSprite)Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillWarning",true),Hidden,null,new object[]{f.Owner,rainIntent,256,20f,dense},null);var warningView=View(warning,f.Room);warning.DrawSprites(warningView.Item1,warningView.Item2,1,Vector2.zero);Equal(dense,warningView.Item1.sprites.Length);Near(30,warningView.Item1.sprites[1].x);
        RangeCreature.InfectionProbe=null;
    }
    private static void SwordRainTimingNative()
    {
        var f=new Fixture();ClearTiles(f.Room);
        Type type=Plugin.GetType("TheRadiance.SwordRainEffect",true);
        var slow=(CosmeticSprite)Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,10f,1,8f,1.5d,f.Plague},null);
        f.Room.AddObject(slow);
        var slowView=View(slow,f.Room);
        for(int i=0;i<23;i++)slow.Update(false);
        if(slow.slatedForDeletetion)throw new Exception("early delete age="+(int)type.GetField("age",Hidden).GetValue(slow)+" ownerDead="+f.Owner.dead+" ownerRoom="+(f.Owner.room==f.Room)+" effectRoom="+(slow.room==f.Room));
        var mesh=(TriangleMesh)slowView.Item1.sprites[0];int age=(int)type.GetField("age",Hidden).GetValue(slow);
        foreach(float ts in new[]{0f,.5f,1f}){slow.DrawSprites(slowView.Item1,slowView.Item2,ts,Vector2.zero);float progress=age-1+ts;Near(f.Room.PixelHeight*(1-progress/60f)-40,mesh.vertices[3].y);}
        f.Room.game.pauseUpdate=true;slow.Update(false);slow.DrawSprites(slowView.Item1,slowView.Item2,0,Vector2.zero);
        Near(f.Room.PixelHeight*(1-age/60f)-40,mesh.vertices[3].y);slow.DrawSprites(slowView.Item1,slowView.Item2,1,Vector2.zero);Near(f.Room.PixelHeight*(1-age/60f)-40,mesh.vertices[3].y);Equal(age,(int)type.GetField("age",Hidden).GetValue(slow));
        f.Room.game.pauseUpdate=false;slow.Update(false);slow.DrawSprites(slowView.Item1,slowView.Item2,0,Vector2.zero);Near(f.Room.PixelHeight*(1-age/60f)-40,mesh.vertices[3].y);slow.DrawSprites(slowView.Item1,slowView.Item2,1,Vector2.zero);Near(f.Room.PixelHeight*(1-(age+1)/60f)-40,mesh.vertices[3].y);for(int i=0;i<36;i++)slow.Update(false);
        True(slow.slatedForDeletetion);
    }
    private static void FrozenReleaseNative()
    {
        var f=new Fixture();
        f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");
        var plugin=(TheRadiance.Plugin)Bare<TheRadiance.Plugin>();
        FieldInfo skillStatesField=null;foreach(FieldInfo field in typeof(TheRadiance.Plugin).GetFields(BindingFlags.Instance|BindingFlags.NonPublic))if(field.Name=="skillStates")skillStatesField=field;
        if(skillStatesField==null)throw new Exception("Could not find skill state field; fields: "+string.Join(",",Array.ConvertAll(typeof(TheRadiance.Plugin).GetFields(BindingFlags.Instance|BindingFlags.NonPublic),f=>f.Name)));
        skillStatesField.SetValue(plugin,Activator.CreateInstance(skillStatesField.FieldType));
        FieldInfo laserStatesField=typeof(TheRadiance.Plugin).GetField("faceLaserStates",Hidden);laserStatesField.SetValue(plugin,Activator.CreateInstance(laserStatesField.FieldType));
        Type stateType=typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.SkillPlayerState",true);
        object state=typeof(TheRadiance.Plugin).GetMethod("SkillStateFor",Hidden).Invoke(plugin,new object[]{f.Owner});
        object input=stateType.GetField("Input",Hidden).GetValue(state);input.GetType().GetMethod("Step",Hidden).Invoke(input,new object[]{true,false,false,0f,0f,0f,0f,.2d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});
        SetConfig(plugin,"faceLaserKey",KeyCode.L);SetConfig(plugin,"groundSkillsKey",KeyCode.I);
        Type physicalInput=Plugin.GetType("TheRadiance.FaceLaserInput",true);FieldInfo releaseReader=physicalInput.GetField("ThrowReleaseReader",Hidden);object oldRelease=releaseReader.GetValue(null);bool throwReleased=false;releaseReader.SetValue(null,new Func<Player,bool>(_=>throwReleased));
        bool held=false,throwHeld=false;typeof(TheRadiance.Plugin).GetProperty("PhysicalSkillKeyOverride",Hidden).SetValue(null,new Func<Player,KeyCode,bool>((p,k)=>held),null);
        typeof(TheRadiance.Plugin).GetProperty("PhysicalThrowOverride",Hidden).SetValue(null,new Func<Player,bool>(p=>throwHeld),null);
        // Begin Orb charge before pause; Throw will be pressed only while frozen.
        Set(f.Room.game.session,"Players",new List<AbstractCreature>{f.Owner.abstractCreature});Set(f.Room.game,"paused",true);Set(f.Room.game,"pauseUpdate",true);
        On.RainWorldGame.orig_Update orig=_=>{};
        held=true;typeof(TheRadiance.Plugin).GetMethod("RainWorldGameUpdate",Hidden).Invoke(plugin,new object[]{orig,f.Room.game});
        throwHeld=true;typeof(TheRadiance.Plugin).GetMethod("RainWorldGameUpdate",Hidden).Invoke(plugin,new object[]{orig,f.Room.game});
        // The physical L release is observed by the frozen-game hook while Throw stays held.
        held=false;typeof(TheRadiance.Plugin).GetMethod("RainWorldGameUpdate",Hidden).Invoke(plugin,new object[]{orig,f.Room.game});
        True(input.GetType().GetProperty("Gesture",Hidden).GetValue(input).ToString()=="Consumed");
        True((bool)input.GetType().GetProperty("ThrowSuppressed",Hidden).GetValue(input));
        held=true;typeof(TheRadiance.Plugin).GetMethod("RainWorldGameUpdate",Hidden).Invoke(plugin,new object[]{orig,f.Room.game});
        Set(f.Room.game,"paused",false);Set(f.Room.game,"pauseUpdate",false);
        object r=input.GetType().GetMethod("Step",Hidden).Invoke(input,new object[]{true,false,true,0f,0f,0f,0f,.025d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});True(r.GetType().GetProperty("Intent",Hidden).GetValue(r).ToString()=="None");False((bool)r.GetType().GetProperty("AllowSword",Hidden).GetValue(r));
        input.GetType().GetMethod("Step",Hidden).Invoke(input,new object[]{false,false,true,0f,0f,0f,0f,.025d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});
        throwReleased=true;throwHeld=false;r=input.GetType().GetMethod("Step",Hidden).Invoke(input,new object[]{false,false,false,0f,0f,0f,0f,.025d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});True((bool)r.GetType().GetProperty("AllowSword",Hidden).GetValue(r));
        throwReleased=false;throwHeld=true;r=input.GetType().GetMethod("Step",Hidden).Invoke(input,new object[]{false,false,true,0f,0f,0f,0f,.025d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});True((bool)r.GetType().GetProperty("AllowSword",Hidden).GetValue(r));
        input.GetType().GetMethod("Cancel",Hidden).Invoke(input,null);input.GetType().GetMethod("Step",Hidden).Invoke(input,new object[]{false,false,false,0f,0f,0f,0f,.025d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});
        r=input.GetType().GetMethod("Step",Hidden).Invoke(input,new object[]{true,false,false,1f,0f,0f,0f,.025d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});True(r.GetType().GetProperty("Intent",Hidden).GetValue(r).ToString()=="FaceLaser");
        input.GetType().GetMethod("SetCasting",Hidden).Invoke(input,new object[]{true});
        FieldInfo laserStates=typeof(TheRadiance.Plugin).GetField("faceLaserStates",Hidden);laserStates.SetValue(plugin,Activator.CreateInstance(laserStates.FieldType));
        object laserState=Activator.CreateInstance(Plugin.GetType("TheRadiance.FaceLaserState",true));laserStates.FieldType.GetMethod("Add",Hidden).Invoke(laserStates.GetValue(plugin),new[]{f.Owner.abstractCreature,laserState});
        laserState.GetType().GetMethod("TryStart",Hidden).Invoke(laserState,new object[]{true,true,1,0,.2d});
        held=false;Set(f.Room.game,"paused",true);Set(f.Room.game,"pauseUpdate",true);typeof(TheRadiance.Plugin).GetMethod("RainWorldGameUpdate",Hidden).Invoke(plugin,new object[]{orig,f.Room.game});
        True(laserState.GetType().GetProperty("Phase",Hidden).GetValue(laserState).ToString()=="Telegraph");True((bool)input.GetType().GetProperty("IsCasting",Hidden).GetValue(input));
        typeof(TheRadiance.Plugin).GetProperty("PhysicalSkillKeyOverride",Hidden).SetValue(null,null,null);typeof(TheRadiance.Plugin).GetProperty("PhysicalThrowOverride",Hidden).SetValue(null,null,null);releaseReader.SetValue(null,oldRelease);
    }

    private static void SkillAudioModRootNative()
    {
        Type audio = Plugin.GetType("TheRadiance.SkillAudio", true);
        MethodInfo resolve = audio.GetMethod("ModRootFromPluginLocation", Hidden);
        True(resolve != null, "SkillAudio must expose its testable plugin-location root resolver");
        string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "mod"));
        string plugin = Path.Combine(root, "newest", "plugins", "TheRadiance.dll");
        string actual = (string)resolve.Invoke(null, new object[] { plugin });
        Equal(root, actual);
        True(File.Exists(Path.Combine(actual, "modify", "soundeffects", "sounds.txt")));
    }
    private static void LaserAudioEventNative()
    {
        SkillAudioCallProbe.Reset(true);
        var f = new Fixture();
        var type = Plugin.GetType("TheRadiance.FaceLaser", true);
        var laser = Activator.CreateInstance(type, Hidden, null, new object[] { f.Owner, 1, 0 }, null);
        Set(laser, "room", f.Room);
        type.GetMethod("Fire", Hidden).Invoke(laser, new object[] { new Vector2(100, 100), 10f, 8f, f.Plague });
        type.GetMethod("Fire", Hidden).Invoke(laser, new object[] { new Vector2(100, 100), 10f, 8f, f.Plague });
        Equal(1, SkillAudioCallProbe.Events.Count);
        Equal("LaserFire", SkillAudioCallProbe.Events[0].ToString());
        SkillAudioCallProbe.Reset(true);
        var noRoom = new Fixture();
        Set(noRoom.Owner, "room", null);
        var rejected = Activator.CreateInstance(type, Hidden, null, new object[] { noRoom.Owner, 1, 0 }, null);
        type.GetMethod("Fire", Hidden).Invoke(rejected, new object[] { Vector2.zero, 10f, 8f, noRoom.Plague });
        Equal(0, SkillAudioCallProbe.Events.Count);
    }

    private static void SkillResolveAudioEventNative()
    {
        SkillAudioCallProbe.Reset(true);
        var orb = new Fixture(); ClearTiles(orb.Room); orb.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var target = Creature(orb.Room, 180, 100); orb.Room.abstractRoom.creatures.Add(target.abstractCreature); orb.InstallSwordCallbacks();
        var plugin = Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(plugin, orb);
        SetConfig(plugin, "orbCost", 6d); SetConfig(plugin, "orbCooldown", 1.5d); SetConfig(plugin, "orbDamage", 10f); SetConfig(plugin, "orbRadius", 100f); SetConfig(plugin, "orbSpeed", 12f); SetConfig(plugin, "orbLifetime", 4d);
        ResolveSkill(plugin, orb, "Orb", 10d);
        Equal(1, CountSkillAudio(TheRadiance.SkillSoundEvent.OrbLaunch));
        SkillAudioCallProbe.Reset(true);
        var noTarget = new Fixture(); noTarget.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var denied = Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(denied, noTarget); ResolveSkill(denied, noTarget, "Orb", 10d);
        Equal(0, SkillAudioCallProbe.Events.Count);
        var poor = new Fixture(); ClearTiles(poor.Room); poor.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var poorTarget = Creature(poor.Room, 180, 100); poor.Room.abstractRoom.creatures.Add(poorTarget.abstractCreature); poor.InstallSwordCallbacks();
        var poorPlugin = Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(poorPlugin, poor);
        SetConfig(poorPlugin, "orbCost", 6d); SetConfig(poorPlugin, "orbCooldown", 1.5d); SetConfig(poorPlugin, "orbDamage", 10f); SetConfig(poorPlugin, "orbRadius", 100f); SetConfig(poorPlugin, "orbSpeed", 12f); SetConfig(poorPlugin, "orbLifetime", 4d);
        ResolveSkill(poorPlugin, poor, "Orb", 1d);
        Equal(0, SkillAudioCallProbe.Events.Count);
        SkillAudioCallProbe.Reset(true);
        var cooling = new Fixture(); ClearTiles(cooling.Room); cooling.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var coolingTarget = Creature(cooling.Room, 180, 100); cooling.Room.abstractRoom.creatures.Add(coolingTarget.abstractCreature); cooling.InstallSwordCallbacks();
        var coolingPlugin = Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(coolingPlugin, cooling);
        SetConfig(coolingPlugin, "orbCost", 6d); SetConfig(coolingPlugin, "orbCooldown", 1.5d); SetConfig(coolingPlugin, "orbDamage", 10f); SetConfig(coolingPlugin, "orbRadius", 100f); SetConfig(coolingPlugin, "orbSpeed", 12f); SetConfig(coolingPlugin, "orbLifetime", 4d);
        var coolingState = Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState", true), true); Set(coolingState, "Cast", Enum.Parse(Plugin.GetType("TheRadiance.SkillIntent", true), "Orb")); Set(coolingState, "CastRoom", cooling.Room); Set(coolingState, "OrbCooldown", 0.1d);
        var coolingFaith = Activator.CreateInstance(Plugin.GetType("TheRadiance.FaithState", true), Hidden, null, new object[] { 10d, 0d }, null);
        typeof(TheRadiance.Plugin).GetMethod("ResolveSkill", Hidden).Invoke(coolingPlugin, new object[] { cooling.Owner, coolingFaith, coolingState });
        Equal(0, SkillAudioCallProbe.Events.Count);

        SkillAudioCallProbe.Reset(true);
        var spikes = new Fixture(); ClearTiles(spikes.Room); spikes.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        for (int x = 0; x < spikes.Room.TileWidth; x++) spikes.Room.Tiles[x, 0].Terrain = Room.Tile.TerrainType.Solid;
        var spikePlugin = Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(spikePlugin, spikes);
        SetConfig(spikePlugin, "spikesCost", 8d); SetConfig(spikePlugin, "spikesCooldown", 2d); SetConfig(spikePlugin, "spikesDamage", 10f); SetConfig(spikePlugin, "maxSpikeAnchors", 24); SetConfig(spikePlugin, "spikeSpacing", 40f); SetConfig(spikePlugin, "spikeHeight", 100f); SetConfig(spikePlugin, "spikeActiveTicks", 8);
        ResolveSkill(spikePlugin, spikes, "GroundSpikes", 10d);
        Equal(1, CountSkillAudio(TheRadiance.SkillSoundEvent.SpikesRelease));

        SkillAudioCallProbe.Reset(true);
        var rain = new Fixture(); ClearTiles(rain.Room); rain.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var rainPlugin = Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(rainPlugin, rain);
        SetConfig(rainPlugin, "rainCost", 10d); SetConfig(rainPlugin, "rainCooldown", 3d); SetConfig(rainPlugin, "rainDamage", 10f); SetConfig(rainPlugin, "rainLanes", 256); SetConfig(rainPlugin, "rainLaneSpacing", 0f); SetConfig(rainPlugin, "maxRainLanes", 256); SetConfig(rainPlugin, "rainWidth", 8f); SetConfig(rainPlugin, "rainTravel", 1.5d); SetConfig(rainPlugin, "rainSwordRotate180", false);
        ResolveSkill(rainPlugin, rain, "SwordRain", 12d);
        Equal(1, CountSkillAudio(TheRadiance.SkillSoundEvent.SwordRainRelease));
        var effects = (IList)typeof(TheRadiance.Plugin).GetField("skillObjects", Hidden).GetValue(rainPlugin);
        object rainEffect = null; foreach (object effect in effects) if (effect.GetType().Name == "SwordRainEffect") rainEffect = effect;
        True(rainEffect != null); Equal(256, ((float[])rainEffect.GetType().GetField("lanes", Hidden).GetValue(rainEffect)).Length);
    }

    private static void SkillLearningProductionGatesNative()
    {
        var f=new Fixture();ClearTiles(f.Room);Pair(f.Owner);
        for(int x=0;x<f.Room.TileWidth;x++)f.Room.Tiles[x,0].Terrain=Room.Tile.TerrainType.Solid;
        var plugin=(TheRadiance.Plugin)Bare<TheRadiance.Plugin>();
        SetConfig(plugin,"faceLaserCost",6d);SetConfig(plugin,"orbCost",6d);SetConfig(plugin,"orbCooldown",1.5d);
        SetConfig(plugin,"spikesCost",8d);SetConfig(plugin,"spikesCooldown",2d);SetConfig(plugin,"maxSpikeAnchors",24);SetConfig(plugin,"spikeSpacing",40f);
        SetConfig(plugin,"rainCost",10d);SetConfig(plugin,"rainCooldown",3d);
        var faith=NewFaith(100);var skills=Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState",true),true);
        var laser=Activator.CreateInstance(Plugin.GetType("TheRadiance.FaceLaserState",true),true);
        MethodInfo can=typeof(TheRadiance.Plugin).GetMethod("CanBeginSkillAtPress",Hidden);
        Type intentType=Plugin.GetType("TheRadiance.SkillIntent",true);
        bool Allowed(string intent)=>(bool)can.Invoke(plugin,new[]{Enum.Parse(intentType,intent),f.Owner,faith,skills,laser,(object)true});
        void Stage(int karma,int learned)
        {
            var data=f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData;data.karma=karma;
            data.unrecognizedSaveStrings.Clear();data.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>"+learned);
        }
        Stage(2,0);
        foreach(string intent in new[]{"FaceLaser","Orb","GroundSpikes","SwordRain"})if(Allowed(intent))throw new Exception("locked real-entry precheck passed: "+intent);
        Set(plugin,"skillObjects",new List<UpdatableAndDeletable>());
        Type intentResult=Plugin.GetType("TheRadiance.SkillInputResult",true);
        var begin=typeof(TheRadiance.Plugin).GetMethod("BeginSkill",Hidden);
        var resolve=typeof(TheRadiance.Plugin).GetMethod("ResolveSkill",Hidden);
        foreach(string intent in new[]{"Orb","GroundSpikes","SwordRain"})
        {
            object state=Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState",true),true);
            object intentValue=Enum.Parse(intentType,intent);
            object inputResult=Activator.CreateInstance(intentResult,Hidden,null,new[]{intentValue,(object)0f,0f,false,false,true},null);
            object actionFaith=NewFaith(20);
            SkillAudioCallProbe.Reset(true);
            begin.Invoke(plugin,new[]{(object)f.Owner,actionFaith,state,inputResult});
            Equal("None",state.GetType().GetField("Cast",Hidden).GetValue(state).ToString());
            Equal(intent=="SwordRain"||intent=="GroundSpikes"?"SKILL: 神力10级领悟":"SKILL: 神力4级领悟",state.GetType().GetField("Feedback",Hidden).GetValue(state).ToString());
            Near(20,FaithLeft(actionFaith));Equal(0,SkillAudioCallProbe.Events.Count);
            if(state.GetType().GetField("Warning",Hidden).GetValue(state)!=null)throw new Exception("locked BeginSkill created a warning for "+intent);

            Set(state,"Cast",intentValue);Set(state,"CastRoom",f.Room);SkillAudioCallProbe.Reset(true);
            resolve.Invoke(plugin,new[]{(object)f.Owner,actionFaith,state});
            Equal("None",state.GetType().GetField("Cast",Hidden).GetValue(state).ToString());
            Near(20,FaithLeft(actionFaith));Near(0,(double)state.GetType().GetField(intent=="Orb"?"OrbCooldown":intent=="GroundSpikes"?"SpikesCooldown":"RainCooldown",Hidden).GetValue(state));
            Equal(0,SkillAudioCallProbe.Events.Count);
            Equal(0,((IList)typeof(TheRadiance.Plugin).GetField("skillObjects",Hidden).GetValue(plugin)).Count);
        }
        string teleportRequirement=null;
        object lockedTeleport=Activator.CreateInstance(TeleportType,Hidden,null,
            new object[]{120f,5d,1d,null,null,null,new Action<Player>(p=>teleportRequirement=(string)Call(Plugin.GetType("TheRadiance.SkillLearning",true),"RequiredFeedback",p,Enum.Parse(Plugin.GetType("TheRadiance.RadianceSkill",true),"Teleport")))},null);
        object lockedFaith=NewFaith(20);SkillAudioCallProbe.Reset(true);TeleportTick(lockedTeleport,f.Owner,lockedFaith,true,true,true,Vector2.right);
        if(TeleportMarker(f.Room)!=null)throw new Exception("locked teleport created a preview");Near(20,FaithLeft(lockedFaith));
        Equal("SKILL: 神力4级领悟",teleportRequirement);Equal(0,SkillAudioCallProbe.Events.Count);
        Type swordType=Plugin.GetType("TheRadiance.FlyingSword",true);MethodInfo swordFire=swordType.GetMethods(Hidden).First(m=>m.Name=="TryFireVolley"&&m.GetParameters()[1].ParameterType==typeof(PhysicalObject));
        object lockedAttack=Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState",true),true);int launched=0;
        var launch=new Action<PhysicalObject,float,float,float>((_,__,___,____)=>launched++);
        object lockedSwordFaith=NewFaith(20);
        if((bool)swordFire.Invoke(null,new[]{(object)f.Owner,(PhysicalObject)f.Owner,true,true,lockedAttack,lockedSwordFaith,(object)0d,10f,.4d,launch})||launched!=0)throw new Exception("locked flying sword fired");
        Stage(3,4);
        True(Allowed("FaceLaser"));True(Allowed("Orb"));False(Allowed("GroundSpikes"));False(Allowed("SwordRain"));
        object learnedTeleport=NewTeleportSystem();TeleportTick(learnedTeleport,f.Owner,NewFaith(20),true,true,true,Vector2.right);
        True(TeleportMarker(f.Room)!=null,"tier-4 learned teleport did not expose its preview entry");
        Type skillType=Plugin.GetType("TheRadiance.RadianceSkill",true);
        MethodInfo learned=Plugin.GetType("TheRadiance.SkillLearning",true).GetMethod("IsLearned",Hidden,null,new[]{typeof(Player),skillType},null);
        True((bool)learned.Invoke(null,new[]{(object)f.Owner,Enum.Parse(skillType,"Teleport")}));
        Stage(6,7);
        True(Allowed("FaceLaser"));True(Allowed("Orb"));False(Allowed("GroundSpikes"));False(Allowed("SwordRain"));
        object learnedSwordFaith=NewFaith(20),learnedAttack=Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState",true),true);launched=0;
        True((bool)swordFire.Invoke(null,new[]{(object)f.Owner,(PhysicalObject)f.Owner,true,true,learnedAttack,learnedSwordFaith,(object)0d,10f,.4d,launch}));Equal(2,launched);
        Stage(9,10);
        True(Allowed("GroundSpikes"));True(Allowed("SwordRain"));
        Near(1.5,(float)Call(Plugin.GetType("TheRadiance.SkillLearningRules",true),"TeleportMultiplier",10));
    }

    private static void SkillLearningCurrentTierRangeNative()
    {
        var fallback=new Fixture();ClearTiles(fallback.Room);fallback.ConfigureArt(Art(15));
        var fallbackTarget=(RangeCreature)Creature(fallback.Room,200,100);fallback.Room.abstractRoom.creatures.Add(fallbackTarget.abstractCreature);
        fallback.Tick(true);
        var fallbackRings=(IDictionary)fallback.Plague.GetType().GetField("auraRings",Hidden).GetValue(fallback.Plague);
        object fallbackRing=fallbackRings[fallback.Owner];
        Near(106.25,(float)fallbackRing.GetType().GetProperty("Radius",Hidden).GetValue(fallbackRing));
        True(fallback.Hosts.Contains(fallbackTarget.abstractCreature),"fallback infection did not use the fallback ring radius");
        Near(0,fallbackTarget.mainBodyChunk.vel.sqrMagnitude);Equal(0,fallbackTarget.stun);
        var f=new Fixture();ClearTiles(f.Room);Pair(f.Owner);
        var data=f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData;
        Type rules=Plugin.GetType("TheRadiance.SkillLearningRules",true);
        Set(f.Plague,"MeditationRadiusFor",new Func<Player,float>(p=>(float)Call(rules,"MeditationRadius",p.room.game.GetStorySession.saveState.deathPersistentSaveData.karma+1)));
        f.ConfigureArt(Art(15));
        data.karma=3;f.Tick(true);var rings=(IDictionary)f.Plague.GetType().GetField("auraRings",Hidden).GetValue(f.Plague);
        object ring=rings[f.Owner];PropertyInfo radius=ring.GetType().GetProperty("Radius",Hidden);Near(159.375,(float)radius.GetValue(ring));
        var ringView=View((CosmeticSprite)ring,f.Room);var ringSprite=ringView.Item1.sprites[0];False(ringSprite is TriangleMesh);
        Near(318.75,ringSprite.width);Near(318.75f/512f,ringSprite.scale);
        data.karma=6;f.Tick(true);if(!ReferenceEquals(ring,rings[f.Owner]))throw new Exception("ring was recreated on tier change");Near(212.5,(float)radius.GetValue(ring));
        ((CosmeticSprite)ring).DrawSprites(ringView.Item1,ringView.Item2,1,Vector2.zero);Near(425,ringSprite.width);Near(425f/512f,ringSprite.scale);
        data.karma=9;f.Tick(true);if(!ReferenceEquals(ring,rings[f.Owner]))throw new Exception("ring was recreated on tier change");Near(318.75,(float)radius.GetValue(ring));
        data.karma=2;f.Tick(true);if(!ReferenceEquals(ring,rings[f.Owner]))throw new Exception("ring was recreated on tier change");Near(106.25,(float)radius.GetValue(ring));

        // At tier 4, infection reaches tier-4 range while physical repulsion remains the original 85 px.
        data.karma=3;var victim=(RangeCreature)Creature(f.Room,220,100);f.Room.abstractRoom.creatures.Add(victim.abstractCreature);f.InstallSwordCallbacks();
        for(int i=0;i<20;i++)f.Tick(true);
        True(f.Hosts.Contains(victim.abstractCreature),"current tier-4 range did not infect at 120 px");
        if(victim.mainBodyChunk.vel.sqrMagnitude>0.001f)throw new Exception("expanded infection unexpectedly expanded repulsion");
        True((float)radius.GetValue(rings[f.Owner])==159.375f,"ring radius and infection range diverged");

        // The expanded outer band infects at 150 px without extending the independent repulsion/stun range.
        var outer=(RangeCreature)Creature(f.Room,250,100);f.Room.abstractRoom.creatures.Add(outer.abstractCreature);
        for(int i=0;i<20;i++)f.Tick(true);
        True(f.Hosts.Contains(outer.abstractCreature),"expanded outer meditation band did not infect at 150 px");
        if(outer.mainBodyChunk.vel.sqrMagnitude>0.001f || outer.stun>0)throw new Exception("expanded meditation band unexpectedly repelled or stunned the target");

        // The same non-default 120 px base range is multiplied once for tier 10 and revalidated at tier 9.
        data.karma=9;object system=Activator.CreateInstance(TeleportType,Hidden,null,
            new object[]{120f,5d,0d,null,null,new Func<Player,float>(p=>120f*(float)Call(rules,"TeleportMultiplier",p.room.game.GetStorySession.saveState.deathPersistentSaveData.karma+1)),null},null);
        object faith=NewFaith(20);
        SkillAudioCallProbe.Reset(true);
        TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);
        object session=((IDictionary)TeleportType.GetField("sessions",Hidden).GetValue(system))[f.Owner];
        Vector2 shown=(Vector2)session.GetType().GetField("Shown",Hidden).GetValue(session);Near(280,shown.x);
        var marker=TeleportMarker(f.Room);True(marker!=null);DrawMarker(marker,f.Room);
        TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        Near(280,f.Owner.mainBodyChunk.pos.x);Near(15,FaithLeft(faith)); // 180 px committed through preview/search/final validation with one 5-faith payment.
        Equal(1,CountSkillAudio(TheRadiance.SkillSoundEvent.PlayerAppear));

        foreach(BodyChunk chunk in f.Owner.bodyChunks)chunk.HardSetPosition(new Vector2(100,100));
        data.karma=9;faith=NewFaith(20);TeleportTick(system,f.Owner,faith,true,true,true,Vector2.right);marker=TeleportMarker(f.Room);DrawMarker(marker,f.Room);
        data.karma=8;TeleportTick(system,f.Owner,faith,true,true,false,Vector2.right);
        Near(100,f.Owner.mainBodyChunk.pos.x);Near(20,FaithLeft(faith)); // old 180 px marker cannot commit at tier 9.
        Equal(1,CountSkillAudio(TheRadiance.SkillSoundEvent.PlayerAppear));
    }

    private static void SkillLearningDamageEntriesNative()
    {
        const float maxDamage = 10_000_000f;
        Type damageRules = Plugin.GetType("TheRadiance.SkillDamageRules", true);
        float SelectedBase(Player player, float configured) => (float)Call(damageRules, "ConfiguredAttackBase", player, configured);
        float ConfigValue(object plugin, string name) { object entry = typeof(TheRadiance.Plugin).GetField(name, Hidden).GetValue(plugin); return (float)entry.GetType().GetProperty("Value", Hidden).GetValue(entry); }
        const float laserConfigured = 11f, orbConfigured = 17f, swordConfigured = 13f, spikesConfigured = 29f, rainConfigured = 41f;
        float Expected(int tier, float configured, bool sword = false) => tier == 10 ? maxDamage
            : sword ? configured * (1f + (tier - 1) / 9f) : configured;
        void SetTier(Fixture f, int tier)
        {
            var data = f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData;
            data.karma = tier - 1;
            if (!data.unrecognizedSaveStrings.Contains("THERADIANCE_SKILL_LEARNING_V1<dpB>10"))
                throw new Exception("test precondition: permanent learned stage 10 was lost while changing current tier");
        }
        void CheckLaser(int tier)
        {
            var f = new Fixture(); ClearTiles(f.Room); SetTier(f, tier);
            var victim = (RangeCreature)Creature(f.Room, 180, 100); f.Room.abstractRoom.creatures.Add(victim.abstractCreature); f.InstallSwordCallbacks();
            var plugin = (TheRadiance.Plugin)Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(plugin, f);
            SetConfig(plugin, "faceLaserDamage", laserConfigured);
            Type type = Plugin.GetType("TheRadiance.FaceLaser", true);
            var laser = Activator.CreateInstance(type, Hidden, null, new object[] { f.Owner, 1, 0, .15f }, null); Set(laser, "room", f.Room);
            float baseDamage = SelectedBase(f.Owner, ConfigValue(plugin, "faceLaserDamage"));
            type.GetMethod("Fire", Hidden).Invoke(laser, new object[] { new Vector2(100, 100), baseDamage, 8f, f.Plague });
            Near(Expected(tier, laserConfigured), victim.LastDamage);
        }
        void ResolveEffect(int tier, string intentName, float configuredDamage, Action<Fixture, object, RangeCreature> hit)
        {
            var f = new Fixture(); ClearTiles(f.Room); Pair(f.Owner); SetTier(f, tier);
            var victim = (RangeCreature)Creature(f.Room, 180, 100);
            if (intentName == "GroundSpikes") Set(victim.mainBodyChunk, "pos", new Vector2(170, 100));
            if (intentName == "SwordRain") Set(victim.mainBodyChunk, "pos", new Vector2(180, f.Room.PixelHeight - 5));
            f.Room.abstractRoom.creatures.Add(victim.abstractCreature); f.InstallSwordCallbacks();
            var plugin = (TheRadiance.Plugin)Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(plugin, f);
            string cfg = intentName == "Orb" ? "orbDamage" : intentName == "GroundSpikes" ? "spikesDamage" : "rainDamage";
            SetConfig(plugin, cfg, configuredDamage);
            if (intentName == "Orb") { SetConfig(plugin, "orbCost", 6d); SetConfig(plugin, "orbCooldown", 1.5d); SetConfig(plugin, "orbRadius", 100f); SetConfig(plugin, "orbSpeed", 12f); SetConfig(plugin, "orbLifetime", 4d); }
            if (intentName == "GroundSpikes")
            { for (int x = 0; x < f.Room.TileWidth; x++) f.Room.Tiles[x, 4].Terrain = Room.Tile.TerrainType.Solid; SetConfig(plugin, "spikesCost", 8d); SetConfig(plugin, "spikesCooldown", 2d); SetConfig(plugin, "spikesTelegraph", 0d); SetConfig(plugin, "maxSpikeAnchors", 256); SetConfig(plugin, "spikeSpacing", 20f); SetConfig(plugin, "spikeHeight", 100f); SetConfig(plugin, "spikeActiveTicks", 8); }
            if (intentName == "SwordRain")
            { SetConfig(plugin, "rainCost", 10d); SetConfig(plugin, "rainCooldown", 3d); SetConfig(plugin, "rainTelegraph", 0d); SetConfig(plugin, "rainLanes", 256); SetConfig(plugin, "rainLaneSpacing", 0f); SetConfig(plugin, "maxRainLanes", 256); SetConfig(plugin, "rainWidth", 8f); SetConfig(plugin, "rainTravel", 1.5d); SetConfig(plugin, "rainSwordRotate180", false); }
            var state = Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState", true), true); Set(state, "Cast", Enum.Parse(Plugin.GetType("TheRadiance.SkillIntent", true), intentName)); Set(state, "CastRoom", f.Room);
            var faith = NewFaith(100); SkillAudioCallProbe.Reset(true); typeof(TheRadiance.Plugin).GetMethod("ResolveSkill", Hidden).Invoke(plugin, new[] { (object)f.Owner, faith, state });
            IList objects = (IList)typeof(TheRadiance.Plugin).GetField("skillObjects", Hidden).GetValue(plugin);
            object effect = null; foreach (object item in objects) if (item.GetType().Name == (intentName == "Orb" ? "HomingOrb" : intentName == "GroundSpikes" ? "GroundSpikesEffect" : "SwordRainEffect")) effect = item;
            True(effect != null, "production ResolveSkill did not create " + intentName);
            double cost = intentName == "Orb" ? 6d : intentName == "GroundSpikes" ? 8d : 10d;
            double cooldown = intentName == "Orb" ? 1.5d : intentName == "GroundSpikes" ? 2d : 3d;
            Near(100 - cost, FaithLeft(faith)); Near(cooldown, (double)state.GetType().GetField(intentName == "Orb" ? "OrbCooldown" : intentName == "GroundSpikes" ? "SpikesCooldown" : "RainCooldown", Hidden).GetValue(state));
            var eventName = intentName == "Orb" ? TheRadiance.SkillSoundEvent.OrbLaunch : intentName == "GroundSpikes" ? TheRadiance.SkillSoundEvent.SpikesRelease : TheRadiance.SkillSoundEvent.SwordRainRelease;
            Equal(1, CountSkillAudio(eventName)); hit(f, effect, victim);
            Near(Expected(tier, configuredDamage), victim.LastDamage);
        }
        void CheckSword(int tier)
        {
            var f = new Fixture(); ClearTiles(f.Room); SetTier(f, tier);
            var victim = (RangeCreature)Creature(f.Room, 180, 100); f.Room.abstractRoom.creatures.Add(victim.abstractCreature); f.InstallSwordCallbacks();
            var plugin = (TheRadiance.Plugin)Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(plugin, f);
            SetConfig(plugin, "swordDamage", swordConfigured);
            Type swordType = Plugin.GetType("TheRadiance.FlyingSword", true); var attack = Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState", true), true);
            object sword = null;
            var launch = new Action<PhysicalObject, float, float, float>((target, damage, speed, angle) => { if (sword == null) { var ctor = swordType.GetConstructor(Hidden, null, new[] { typeof(Player), typeof(Creature), typeof(float), typeof(Action<string>) }, null); sword = ctor.Invoke(new object[] { f.Owner, victim, damage, null }); Set(sword, "room", f.Room); } });
            MethodInfo volley = swordType.GetMethods(Hidden).First(m => m.Name == "TryFireVolley" && m.GetParameters()[1].ParameterType == typeof(PhysicalObject));
            object swordFaith = NewFaith(100); float baseDamage = SelectedBase(f.Owner, ConfigValue(plugin, "swordDamage"));
            True((bool)volley.Invoke(null, new[] { (object)f.Owner, victim, true, true, attack, swordFaith, (object)0d, baseDamage, .4d, launch }));
            try { swordType.GetMethod("Hit", Hidden).Invoke(sword, new object[] { victim.mainBodyChunk }); }
            catch (TargetInvocationException e) when (e.InnerException is System.Security.SecurityException) { }
            Near(Expected(tier, swordConfigured, sword: true), victim.LastDamage);
        }

        // Keep the permanent marker at 10 while effective current tier moves 9→10→9.
        foreach (int tier in new[] { 9, 10, 9 })
        {
            CheckLaser(tier);
            ResolveEffect(tier, "Orb", orbConfigured, (f, e, v) => e.GetType().GetMethod("Explode", Hidden).Invoke(e, null));
            ResolveEffect(tier, "GroundSpikes", spikesConfigured, (f, e, v) => ((UpdatableAndDeletable)e).Update(false));
            ResolveEffect(tier, "SwordRain", rainConfigured, (f, e, v) => ((UpdatableAndDeletable)e).Update(false));
            CheckSword(tier);
        }

        var unknown = new Fixture(); Set(unknown.Room.game, "session", null);
        Near(swordConfigured, SelectedBase(unknown.Owner, swordConfigured));

        // At current tier 10 the darkness modifier applies once after the override; plague DOT remains unchanged.
        var dark = new Fixture(); ClearTiles(dark.Room); var darkVictim = (RangeCreature)Creature(dark.Room, 180, 100); dark.Room.abstractRoom.creatures.Add(darkVictim.abstractCreature); dark.InstallSwordCallbacks();
        var darkPlugin = (TheRadiance.Plugin)Bare<TheRadiance.Plugin>(); InitSkillDispatchPlugin(darkPlugin, dark);
        SetConfig(darkPlugin, "orbDamage", 0f); SetConfig(darkPlugin, "orbCost", 6d); SetConfig(darkPlugin, "orbCooldown", 1.5d); SetConfig(darkPlugin, "orbRadius", 100f); SetConfig(darkPlugin, "orbSpeed", 12f); SetConfig(darkPlugin, "orbLifetime", 4d);
        var darkState = Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState", true), true); Set(darkState, "Cast", Enum.Parse(Plugin.GetType("TheRadiance.SkillIntent", true), "Orb")); Set(darkState, "CastRoom", dark.Room);
        Set(darkState, "Weakness", Call(Plugin.GetType("TheRadiance.DarknessProfile", true), "Trial", 3));
        typeof(TheRadiance.Plugin).GetMethod("ResolveSkill", Hidden).Invoke(darkPlugin, new[] { (object)dark.Owner, NewFaith(100), darkState });
        object darkOrb = dark.Room.updateList.First(o => o.GetType().Name == "HomingOrb"); darkOrb.GetType().GetMethod("Explode", Hidden).Invoke(darkOrb, null); Near(5_500_000, darkVictim.LastDamage);
        var plague = new Fixture(); var dot = (RangeCreature)Creature(plague.Room, 180, 100); plague.Room.abstractRoom.creatures.Add(dot.abstractCreature); plague.SkillHit(dot); Set(plague.Owner, "dead", true);
        object host = plague.Hosts[dot.abstractCreature]; Call(plague.Plague, "DamagePulse", host, dot); Near(.25, dot.LastDamage);
    }
    private static void OrbExplosionAudioEventNative()
    {
        SkillAudioCallProbe.Reset(true);
        var f = new Fixture(); ClearTiles(f.Room); f.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var target = Creature(f.Room, 180, 100); f.Room.abstractRoom.creatures.Add(target.abstractCreature); f.InstallSwordCallbacks();
        var type = Plugin.GetType("TheRadiance.HomingOrb", true);
        var orb = Activator.CreateInstance(type, Hidden, null, new object[] { f.Owner, target, 10f, 100f, 12f, 4d, f.Plague, null }, null);
        Set(orb, "room", f.Room);
        type.GetMethod("Explode", Hidden).Invoke(orb, null);
        type.GetMethod("Explode", Hidden).Invoke(orb, null);
        Equal(1, CountSkillAudio(TheRadiance.SkillSoundEvent.OrbExplosion));
        SkillAudioCallProbe.Reset(true);
        var dead = new Fixture(); dead.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var deadTarget = Creature(dead.Room, 180, 100); var deathOrb = Activator.CreateInstance(type, Hidden, null, new object[] { dead.Owner, deadTarget, 10f, 100f, 12f, 4d, dead.Plague, null }, null);
        Set(deathOrb, "room", dead.Room); Set(dead.Owner, "dead", true); ((UpdatableAndDeletable)deathOrb).Update(false);
        Equal(0, SkillAudioCallProbe.Events.Count);
        var moved = new Fixture(); moved.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var movedTarget = Creature(moved.Room, 180, 100); var movedOrb = Activator.CreateInstance(type, Hidden, null, new object[] { moved.Owner, movedTarget, 10f, 100f, 12f, 4d, moved.Plague, null }, null);
        Set(movedOrb, "room", moved.Room); Set(moved.Owner, "room", new Fixture().Room); ((UpdatableAndDeletable)movedOrb).Update(false);
        Equal(0, SkillAudioCallProbe.Events.Count);
    }

    private static void SwordVolleyAudioEventNative()
    {
        MethodInfo fire = typeof(TheRadiance.Plugin).GetMethod("TryFireVolleyWithSound", Hidden);
        True(fire != null, "PlayerUpdate must use the tested single-volley sound boundary");
        var f = new Fixture(); f.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var story = f.Room.game.session as StoryGameSession;
        Set(story, "saveStateNumber", new SlugcatStats.Name("Radiance"));
        var save = Bare<SaveState>(); var persistent = Bare<DeathPersistentSaveData>(); Set(persistent, "karma", 9); Set(save, "deathPersistentSaveData", persistent); Set(story, "saveState", save);
        object attackType = Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState", true), true);
        object faithType = Activator.CreateInstance(Plugin.GetType("TheRadiance.FaithState", true), Hidden, null, new object[] { 20d, 0d }, null);
        var launched = new List<int>(); object target = f.Owner;
        object[] args = { f.Owner, f.Room, target, true, true, attackType, faithType, 2d, 10f, .4d, new Action<PhysicalObject, float, float, float>((_, _, _, _) => launched.Add(1)) };
        SkillAudioCallProbe.Reset(true); RoomSoundCallProbe.Reset();
        True((bool)fire.Invoke(null, args)); True(launched.Count > 1); Equal(1, CountSkillAudio(TheRadiance.SkillSoundEvent.SwordVolley)); Equal(0, RoomSoundCallProbe.Count);
        SkillAudioCallProbe.Reset(false); RoomSoundCallProbe.Reset(); launched.Clear();
        args[5] = Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState", true), true); args[6] = Activator.CreateInstance(Plugin.GetType("TheRadiance.FaithState", true), Hidden, null, new object[] { 20d, 0d }, null);
        True((bool)fire.Invoke(null, args)); True(launched.Count > 1); Equal(1, CountSkillAudio(TheRadiance.SkillSoundEvent.SwordVolley)); Equal(1, RoomSoundCallProbe.Count); Equal(SoundID.Slugcat_Throw_Spear.value, RoomSoundCallProbe.LastSound.value); Near(.6, RoomSoundCallProbe.LastVolume); Near(1.4, RoomSoundCallProbe.LastPitch);
        SkillAudioCallProbe.Reset(true); RoomSoundCallProbe.Reset();
        args[2] = null; args[5] = Activator.CreateInstance(Plugin.GetType("TheRadiance.SwordAttackState", true), true); args[6] = Activator.CreateInstance(Plugin.GetType("TheRadiance.FaithState", true), Hidden, null, new object[] { 20d, 0d }, null);
        False((bool)fire.Invoke(null, args)); Equal(0, SkillAudioCallProbe.Events.Count); Equal(0, RoomSoundCallProbe.Count);
    }

    private static void TeleportWindupAudioNative()
    {
        SkillAudioCallProbe.Reset(true);
        var f = new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
        object system = NewTeleportSystem(), faith = NewFaith(20);
        TeleportTick(system, f.Owner, faith, true, true, true, new Vector2(1, 0));
        Equal(1, CountSkillAudioName("TeleportWindup"));
        var marker = TeleportMarker(f.Room); True(marker != null);
        var cameraA = View(marker, f.Room); var cameraB = View(marker, f.Room);
        for (int i = 0; i < 5; i++) { DrawMarker(marker, f.Room); marker.DrawSprites(cameraA.Item1, cameraA.Item2, .2f, Vector2.zero); marker.DrawSprites(cameraB.Item1, cameraB.Item2, .8f, Vector2.zero); }
        TeleportTick(system, f.Owner, faith, true, true, true, new Vector2(0, 1));
        Equal(1, CountSkillAudioName("TeleportWindup"));

        for (int x = 0; x < f.Room.TileWidth; x++) for (int y = 0; y < f.Room.TileHeight; y++) f.Room.Tiles[x, y].Terrain = Room.Tile.TerrainType.Solid;
        TeleportTick(system, f.Owner, faith, true, true, true, new Vector2(1, 0));
        DrawMarker(marker, f.Room);
        OpenRoom(f.Room);
        TeleportTick(system, f.Owner, faith, true, true, true, new Vector2(1, 0));
        Equal(1, CountSkillAudioName("TeleportWindup")); // valid -> invalid -> valid is still one gesture

        TeleportTick(system, f.Owner, faith, true, false, false, new Vector2(1, 0)); // cancel ends gesture
        TeleportTick(system, f.Owner, faith, true, true, false, new Vector2(1, 0)); // release before fresh press
        TeleportTick(system, f.Owner, faith, true, true, true, new Vector2(1, 0));
        Equal(2, CountSkillAudioName("TeleportWindup"));

        SkillAudioCallProbe.Reset(true);
        var blocked = new Fixture(); Pair(blocked.Owner);
        TeleportTick(NewTeleportSystem(), blocked.Owner, NewFaith(20), true, true, true, new Vector2(1, 0));
        Equal(0, SkillAudioCallProbe.Events.Count);
        var poor = new Fixture(); OpenRoom(poor.Room); Pair(poor.Owner);
        TeleportTick(NewTeleportSystem(), poor.Owner, NewFaith(1), true, true, true, new Vector2(1, 0));
        Equal(0, SkillAudioCallProbe.Events.Count);
        var cooling = new Fixture(); OpenRoom(cooling.Room); Pair(cooling.Owner);
        object coolingSystem = NewTeleportSystem(); TeleportTick(coolingSystem, cooling.Owner, NewFaith(20), true, false, false, Vector2.zero);
        var sessions = (IDictionary)Plugin.GetType("TheRadiance.TeleportSystem", true).GetField("sessions", Hidden).GetValue(coolingSystem);
        object session = sessions[cooling.Owner]; session.GetType().GetField("State", Hidden).FieldType.GetMethod("Commit", Hidden).Invoke(session.GetType().GetField("State", Hidden).GetValue(session), new object[] { 1d });
        TeleportTick(coolingSystem, cooling.Owner, NewFaith(20), true, true, true, new Vector2(1, 0));
        Equal(0, SkillAudioCallProbe.Events.Count);
    }

    private static void TeleportSuccessAudioNative()
    {
        SkillAudioCallProbe.Reset(true);
        var f = new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
        object system = NewTeleportSystem(), faith = NewFaith(20);
        TeleportTick(system, f.Owner, faith, true, true, true, new Vector2(1, 0));
        var marker = TeleportMarker(f.Room); DrawMarker(marker, f.Room);
        TeleportTick(system, f.Owner, faith, true, true, false, new Vector2(1, 0));
        Near(220, f.Owner.bodyChunks[0].pos.x); Near(15, FaithLeft(faith));
        Equal(1, CountSkillAudioName("PlayerAppear"));
        Equal(1, f.Room.updateList.FindAll(item => item.GetType().Name == "TeleportGoldParticles").Count);
        TeleportTick(system, f.Owner, faith, true, true, false, new Vector2(1, 0));
        Equal(1, CountSkillAudioName("PlayerAppear"));

        SkillAudioCallProbe.Reset(true);
        var blocked = new Fixture(); OpenRoom(blocked.Room); Pair(blocked.Owner); object blockedSystem = NewTeleportSystem(), blockedFaith = NewFaith(20);
        TeleportTick(blockedSystem, blocked.Owner, blockedFaith, true, true, true, new Vector2(1, 0));
        var blockedMarker = TeleportMarker(blocked.Room); DrawMarker(blockedMarker, blocked.Room);
        for (int x = 0; x < blocked.Room.TileWidth; x++) for (int y = 0; y < blocked.Room.TileHeight; y++) blocked.Room.Tiles[x, y].Terrain = Room.Tile.TerrainType.Solid;
        DrawMarker(blockedMarker, blocked.Room);
        TeleportTick(blockedSystem, blocked.Owner, blockedFaith, true, true, false, new Vector2(1, 0));
        Near(100, blocked.Owner.bodyChunks[0].pos.x); Near(20, FaithLeft(blockedFaith)); Equal(0, CountSkillAudioName("PlayerAppear"));

        var dead = new Fixture(); OpenRoom(dead.Room); Pair(dead.Owner); object deadSystem = NewTeleportSystem();
        TeleportTick(deadSystem, dead.Owner, NewFaith(20), true, true, true, new Vector2(1, 0));
        Set(dead.Owner, "dead", true); TeleportTick(deadSystem, dead.Owner, NewFaith(20), false, true, false, new Vector2(1, 0));
        Equal(0, CountSkillAudioName("PlayerAppear"));
        var movedRoom = new Fixture(); OpenRoom(movedRoom.Room); Pair(movedRoom.Owner); object movedSystem = NewTeleportSystem();
        TeleportTick(movedSystem, movedRoom.Owner, NewFaith(20), true, true, true, new Vector2(1, 0));
        movedRoom.Owner.room = NewRoom(); TeleportTick(movedSystem, movedRoom.Owner, NewFaith(20), false, true, false, new Vector2(1, 0));
        Equal(0, CountSkillAudioName("PlayerAppear"));
    }

    private static void PlayerAppearAudioNative()
    {
        SkillAudioCallProbe.Reset(true);
        var f = new Fixture(); f.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        var plugin = NewAppearancePlugin();
        UpdateAppearance(plugin, f.Owner, f.Room);
        UpdateAppearance(plugin, f.Owner, f.Room); // another simulation update
        UpdateAppearance(plugin, f.Owner, f.Room); // another camera
        Equal(0, CountSkillAudioName("PlayerAppear"));

        var sameGameRoom = NewRoom(); sameGameRoom.game = f.Room.game; f.Owner.room = sameGameRoom;
        UpdateAppearance(plugin, f.Owner, sameGameRoom);
        var replacement = new Fixture(); replacement.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        Set(replacement.Owner, "abstractPhysicalObject", f.Owner.abstractPhysicalObject); replacement.Owner.room = sameGameRoom;
        UpdateAppearance(plugin, replacement.Owner, sameGameRoom); // re-realized in same session
        Equal(0, CountSkillAudioName("PlayerAppear"));

        var newGameRoom = NewRoom(); f.Owner.room = newGameRoom;
        UpdateAppearance(plugin, f.Owner, newGameRoom);
        Equal(0, CountSkillAudioName("PlayerAppear")); // same abstract player in a new session

        var offscreen = new Fixture(); offscreen.Owner.SlugCatClass = new SlugcatStats.Name("Radiance");
        UpdateAppearance(plugin, offscreen.Owner, offscreen.Room, new Vector2(5000, 5000));
        Equal(0, CountSkillAudioName("PlayerAppear"));
        UpdateAppearance(plugin, offscreen.Owner, offscreen.Room);
        Equal(0, CountSkillAudioName("PlayerAppear"));
    }

    private static void TeleportConstructorCompatibilityNative()
    {
        object legacy = Activator.CreateInstance(TeleportType, Hidden, null, new object[] { 120f, 5d, 1d, null }, null);
        True(legacy != null);
    }

    private static TheRadiance.Plugin NewAppearancePlugin()
    {
        return Bare<TheRadiance.Plugin>();
    }

    private static void UpdateAppearance(TheRadiance.Plugin plugin, Player player, Room room, Vector2 cameraPosition = default)
    {
        var camera = Bare<RoomCamera>(); Set(camera, "room", room); camera.game = room.game; camera.pos = cameraPosition;
        var secondCamera = Bare<RoomCamera>(); Set(secondCamera, "room", room); secondCamera.game = room.game; secondCamera.pos = cameraPosition;
        Set(room.game, "cameras", new[] { camera, secondCamera });
        Set(room.game.session, "Players", new List<AbstractCreature> { player.abstractCreature });
        On.RainWorldGame.orig_Update orig = _ => { };
        typeof(TheRadiance.Plugin).GetMethod("RainWorldGameUpdate", Hidden).Invoke(plugin, new object[] { orig, room.game });
    }

    private static int CountSkillAudioName(string eventName)
    { int count = 0; foreach (var item in SkillAudioCallProbe.Events) if (item.ToString() == eventName) count++; return count; }

    private static void InitSkillDispatchPlugin(TheRadiance.Plugin plugin, Fixture f)
    {
        FieldInfo grabbedBy = typeof(Player).GetField("grabbedBy", Hidden);
        if (grabbedBy != null && grabbedBy.GetValue(f.Owner) == null) Set(f.Owner, "grabbedBy", Activator.CreateInstance(grabbedBy.FieldType));
        typeof(TheRadiance.Plugin).GetField("plague", Hidden).SetValue(plugin, f.Plague);
        typeof(TheRadiance.Plugin).GetField("skillStates", Hidden).SetValue(plugin, Activator.CreateInstance(typeof(TheRadiance.Plugin).GetField("skillStates", Hidden).FieldType));
        typeof(TheRadiance.Plugin).GetField("skillObjects", Hidden).SetValue(plugin, new List<UpdatableAndDeletable>());
    }

    private static void ResolveSkill(TheRadiance.Plugin plugin, Fixture f, string intentName, double balance)
    {
        Type intentType = Plugin.GetType("TheRadiance.SkillIntent", true);
        object state = Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState", true), true);
        Set(state, "Cast", Enum.Parse(intentType, intentName)); Set(state, "CastRoom", f.Room);
        object faith = Activator.CreateInstance(Plugin.GetType("TheRadiance.FaithState", true), Hidden, null, new object[] { balance, 0d }, null);
        typeof(TheRadiance.Plugin).GetMethod("ResolveSkill", Hidden).Invoke(plugin, new object[] { f.Owner, faith, state });
    }

    private static int CountSkillAudio(TheRadiance.SkillSoundEvent soundEvent)
    { int count = 0; foreach (var item in SkillAudioCallProbe.Events) if (item == soundEvent) count++; return count; }
    private static void PluginSkillDispatchNative()
    {
        var f=new Fixture();ClearTiles(f.Room);f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");Set(f.Owner,"stun",0);for(int x=0;x<f.Room.TileWidth;x++)f.Room.Tiles[x,0].Terrain=Room.Tile.TerrainType.Solid;
        FieldInfo grabbed=typeof(Player).GetField("grabbedBy",Hidden);grabbed.SetValue(f.Owner,Activator.CreateInstance(grabbed.FieldType));
        Type spikeType=Plugin.GetType("TheRadiance.GroundSpikesEffect",true);
        var anchors=(List<Vector2>)spikeType.GetMethod("GetAnchors",Hidden).Invoke(null,new object[]{f.Room,24,40f});
        True(anchors.Count>0);var anchor=anchors[0];
        var target=(RangeCreature)Creature(f.Room,anchor.x,anchor.y+10);Set(target,"bodyChunks",new[]{new BodyChunk(target,0,new Vector2(anchor.x,anchor.y+10),5f,1f),new BodyChunk(target,1,new Vector2(anchor.x,anchor.y+10),5f,1f)});f.Room.abstractRoom.creatures.Add(target.abstractCreature);
        f.InstallSwordCallbacks();RangeCreature.InfectionProbe=c=>f.Hosts.Contains(c.abstractCreature);
        var plugin=(TheRadiance.Plugin)Bare<TheRadiance.Plugin>();FieldInfo states=typeof(TheRadiance.Plugin).GetField("skillStates",Hidden);states.SetValue(plugin,Activator.CreateInstance(states.FieldType));
        FieldInfo objects=typeof(TheRadiance.Plugin).GetField("skillObjects",Hidden);objects.SetValue(plugin,Activator.CreateInstance(objects.FieldType));
        typeof(TheRadiance.Plugin).GetField("plague",Hidden).SetValue(plugin,f.Plague);
        SetConfig(plugin,"spikesCost",8d);SetConfig(plugin,"spikesCooldown",2d);SetConfig(plugin,"spikesTelegraph",.3d);SetConfig(plugin,"spikesDamage",10f);
        SetConfig(plugin,"maxSpikeAnchors",24);SetConfig(plugin,"spikeSpacing",40f);SetConfig(plugin,"spikeHeight",100f);SetConfig(plugin,"spikeActiveTicks",8);SetConfig(plugin,"rainLanes",20);
        Type faithType=Plugin.GetType("TheRadiance.FaithState",true);object faith=Activator.CreateInstance(faithType,Hidden,null,new object[]{10d,0d},null);
        object inputState=FormatterServices.GetUninitializedObject(Plugin.GetType("TheRadiance.SkillInputState",true));
        object intent=inputState.GetType().GetMethod("Step",Hidden).Invoke(inputState,new object[]{false,true,false,0f,1f,0f,0f,.025d,true,true,true,true,true,.35d,true,true,true,true,true,false,true});
        object state=typeof(TheRadiance.Plugin).GetMethod("SkillStateFor",Hidden).Invoke(plugin,new object[]{f.Owner});
        typeof(TheRadiance.Plugin).GetMethod("BeginSkill",Hidden).Invoke(plugin,new object[]{f.Owner,faith,state,intent});
        Near(10,(double)faithType.GetProperty("Remaining",Hidden).GetValue(faith));True(state.GetType().GetField("Cast",Hidden).GetValue(state).ToString()=="GroundSpikes");
        Near(.3,(double)state.GetType().GetField("CastRemaining",Hidden).GetValue(state));
        Set(state,"CastRemaining",0d);typeof(TheRadiance.Plugin).GetMethod("ResolveSkill",Hidden).Invoke(plugin,new object[]{f.Owner,faith,state});
        var skillObjects=(IList)objects.GetValue(plugin);foreach(object effect in skillObjects)if(effect.GetType().Name=="GroundSpikesEffect")((UpdatableAndDeletable)effect).Update(false);
        Near(2,(double)faithType.GetProperty("Remaining",Hidden).GetValue(faith));Equal(1,target.AcceptedHits);True(target.InfectionAtHit);Near(10,target.LastDamage);
        Near(2,(double)state.GetType().GetField("SpikesCooldown",Hidden).GetValue(state));
        RangeCreature.InfectionProbe=null;
    }

    private static void PluginSkillPrecheckNative()
    {
        var f=new Fixture();ClearTiles(f.Room);Set(f.Owner,"stun",0);Set(f.Owner,"grabbedBy",Activator.CreateInstance(typeof(Player).GetField("grabbedBy",Hidden).FieldType));
        f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");
        var saveData=f.Owner.room.game.GetStorySession.saveState.deathPersistentSaveData;
        saveData.unrecognizedSaveStrings.Clear();saveData.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>4");
        var target=(RangeCreature)Creature(f.Room,180,100);f.Room.abstractRoom.creatures.Add(target.abstractCreature);
        var plugin=(TheRadiance.Plugin)Bare<TheRadiance.Plugin>();
        SetConfig(plugin,"orbCost",6d);SetConfig(plugin,"orbCooldown",1d);SetConfig(plugin,"orbDamage",10f);SetConfig(plugin,"orbRadius",100f);SetConfig(plugin,"orbSpeed",14.4f);SetConfig(plugin,"orbLifetime",4d);
        typeof(TheRadiance.Plugin).GetField("plague",Hidden).SetValue(plugin,f.Plague);
        var objectList=(IList)Activator.CreateInstance(typeof(List<UpdatableAndDeletable>));typeof(TheRadiance.Plugin).GetField("skillObjects",Hidden).SetValue(plugin,objectList);
        Type faithType=Plugin.GetType("TheRadiance.FaithState",true),stateType=Plugin.GetType("TheRadiance.SkillPlayerState",true),inputType=Plugin.GetType("TheRadiance.SkillInputState",true);
        object faith=Activator.CreateInstance(faithType,Hidden,null,new object[]{10d,0d},null),state=Activator.CreateInstance(stateType,true),laser=Activator.CreateInstance(Plugin.GetType("TheRadiance.FaceLaserState",true),true);
        Type intentType=Plugin.GetType("TheRadiance.SkillIntent",true);object orbIntent=Enum.Parse(intentType,"Orb");
        MethodInfo canBegin=typeof(TheRadiance.Plugin).GetMethod("CanBeginSkillAtPress",Hidden);
        Set(state,"OrbCooldown",.2d);True(!(bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,faith,state,laser,true}),"cooldown-active Orb unexpectedly passed the actual Plugin precheck");
        Set(state,"OrbCooldown",0d);object poorFaith=Activator.CreateInstance(faithType,Hidden,null,new object[]{1d,0d},null);
        True(!(bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,poorFaith,state,laser,true}),"low-faith Orb unexpectedly passed the actual Plugin precheck");
        poorFaith.GetType().GetMethod("Recover",Hidden).Invoke(poorFaith,new object[]{9d});True((bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,poorFaith,state,laser,true}),"recovered faith should make a fresh Orb press available");
        object input=Activator.CreateInstance(inputType,true);
        object Step(bool l,bool throwHeld,double dt,bool available) => inputType.GetMethod("Step",Hidden).Invoke(input,new object[]{l,false,throwHeld,0f,0f,0f,0f,dt,true,true,true,true,true,.35d,true,true,available,true,true,false,true});
        string IntentOf(object result)=>result.GetType().GetProperty("Intent",Hidden).GetValue(result).ToString();
        Set(state,"OrbCooldown",.2d);False((bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,faith,state,laser,true}));Step(true,false,.025,false);
        Set(state,"OrbCooldown",0d);True((bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,faith,state,laser,true}));True(IntentOf(Step(true,false,.5,true))=="None");
        Step(false,false,.025,true);Step(true,false,.025,true);True(IntentOf(Step(true,false,.35,true))=="Orb");
        object poorInput=Activator.CreateInstance(inputType,true);object PoorStep(bool l,double dt,bool available)=>inputType.GetMethod("Step",Hidden).Invoke(poorInput,new object[]{l,false,false,0f,0f,0f,0f,dt,true,true,true,true,true,.35d,true,true,available,true,true,false,true});
        object unspentFaith=Activator.CreateInstance(faithType,Hidden,null,new object[]{1d,0d},null);
        True(!(bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,unspentFaith,state,laser,true}));PoorStep(true,.025,false);
        unspentFaith.GetType().GetMethod("Recover",Hidden).Invoke(unspentFaith,new object[]{9d});True((bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,unspentFaith,state,laser,true}));
        True(IntentOf(PoorStep(true,.5,true))=="None","fund recovery while L was held retried the failed Orb gesture");
        PoorStep(false,.025,true);PoorStep(true,.025,true);True(IntentOf(PoorStep(true,.35,true))=="Orb");
        var skillState=Activator.CreateInstance(stateType,true);MethodInfo begin=typeof(TheRadiance.Plugin).GetMethod("BeginSkill",Hidden),resolve=typeof(TheRadiance.Plugin).GetMethod("ResolveSkill",Hidden);
        object orbResult=Activator.CreateInstance(inputType.Assembly.GetType("TheRadiance.SkillInputResult",true),Hidden,null,new object[]{orbIntent,0f,0f,false,true,true,Enum.Parse(intentType,"None")},null);
        begin.Invoke(plugin,new object[]{f.Owner,poorFaith,skillState,orbResult});resolve.Invoke(plugin,new object[]{f.Owner,poorFaith,skillState});
        Near(4,(double)faithType.GetProperty("Remaining",Hidden).GetValue(poorFaith));Near(1d,(double)stateType.GetMethod("Cooldown",Hidden).Invoke(skillState,new object[]{orbIntent}));
        True(objectList.Count==1&&objectList[0].GetType().Name=="HomingOrb","Orb cast did not create exactly one native projectile");
        Near(14.4,(float)objectList[0].GetType().GetField("speed",Hidden).GetValue(objectList[0]));
        object repeatState=Activator.CreateInstance(stateType,true),repeatFaith=Activator.CreateInstance(faithType,Hidden,null,new object[]{18d,0d},null);
        object repeatInput=stateType.GetField("Input",Hidden).GetValue(repeatState); MethodInfo step=repeatInput.GetType().GetMethod("Step",Hidden);
        object RepeatStep(double dt,bool ready,bool available=true)=>step.Invoke(repeatInput,new object[]{true,false,false,0f,0f,0f,0f,dt,true,true,true,true,true,.35d,true,true,true,true,true,ready,available});
        object firstRepeat=RepeatStep(.35,false);True(firstRepeat.GetType().GetProperty("Intent",Hidden).GetValue(firstRepeat).ToString()=="Orb");
        begin.Invoke(plugin,new object[]{f.Owner,repeatFaith,repeatState,firstRepeat});resolve.Invoke(plugin,new object[]{f.Owner,repeatFaith,repeatState});
        Near(12,(double)faithType.GetProperty("Remaining",Hidden).GetValue(repeatFaith));Near(1d,(double)stateType.GetField("OrbCooldown",Hidden).GetValue(repeatState));
        for(int tick=0;tick<39;tick++)
        {
            stateType.GetMethod("TickCooldowns",Hidden).Invoke(repeatState,new object[]{.025d});
            object waitingRepeat=RepeatStep(.025,false);
            True(waitingRepeat.GetType().GetProperty("Intent",Hidden).GetValue(waitingRepeat).ToString()=="None","held L must wait through the active Orb cooldown");
        }
        True((double)stateType.GetField("OrbCooldown",Hidden).GetValue(repeatState)>0,"Orb cooldown expired before 40 active ticks.");
        False((bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,repeatFaith,repeatState,laser,true}));
        stateType.GetMethod("TickCooldowns",Hidden).Invoke(repeatState,new object[]{.025d});True((bool)canBegin.Invoke(plugin,new object[]{orbIntent,f.Owner,repeatFaith,repeatState,laser,true}));
        object secondRepeat=RepeatStep(.025,true);
        True(secondRepeat.GetType().GetProperty("Intent",Hidden).GetValue(secondRepeat).ToString()=="Orb",
            "After 40 ticks, held L should produce another Orb; gesture="+repeatInput.GetType().GetProperty("Gesture",Hidden).GetValue(repeatInput)
            +" primed="+repeatInput.GetType().GetProperty("OrbPrimed",Hidden).GetValue(repeatInput));
        begin.Invoke(plugin,new object[]{f.Owner,repeatFaith,repeatState,secondRepeat});resolve.Invoke(plugin,new object[]{f.Owner,repeatFaith,repeatState});
        Near(6,(double)faithType.GetProperty("Remaining",Hidden).GetValue(repeatFaith));Near(1d,(double)stateType.GetField("OrbCooldown",Hidden).GetValue(repeatState));
        int orbCount=0;foreach(object item in objectList)if(item.GetType().Name=="HomingOrb")orbCount++;Equal(3,orbCount);          object chargingState=Activator.CreateInstance(stateType,true),chargingFaith=Activator.CreateInstance(faithType,Hidden,null,new object[]{18d,0d},null);
          object chargingInput=stateType.GetField("Input",Hidden).GetValue(chargingState);MethodInfo chargingStep=chargingInput.GetType().GetMethod("Step",Hidden);
          object ChargeStep(bool l,bool i,float vertical,double dt)=>chargingStep.Invoke(chargingInput,new object[]{l,i,false,0f,vertical,0f,0f,dt,true,true,true,true,true,.35d,true,true,true,true,true,false,true});
           True(IntentOf(ChargeStep(true,false,0,.125))=="None");True(IntentOf(ChargeStep(true,true,1,.025))=="None","fresh I after the direction grace must not interrupt initial Orb charge");
           object chargedOrb=ChargeStep(true,true,1,.2);True(IntentOf(chargedOrb)=="Orb","held I must not cancel the actual Plugin Orb launch");
          begin.Invoke(plugin,new object[]{f.Owner,chargingFaith,chargingState,chargedOrb});resolve.Invoke(plugin,new object[]{f.Owner,chargingFaith,chargingState});Near(12,(double)faithType.GetProperty("Remaining",Hidden).GetValue(chargingFaith));
          True(IntentOf(ChargeStep(true,true,1,.025))=="None","I held through launch cannot queue a spike");ChargeStep(true,false,0,.025);
          True(IntentOf(ChargeStep(true,true,1,.025))=="GroundSpikes","a fresh I press after successful launch may interrupt Orb repeat");
    }

    private static void SkillArtworkNative()
    {
        var f=new Fixture();ClearTiles(f.Room);for(int x=0;x<f.Room.TileWidth;x++)f.Room.Tiles[x,0].Terrain=Room.Tile.TerrainType.Solid;
        string[] fixturePaths=WriteSkillArtFixturePngs();
        FAtlasElement orbArt=Element("SkillOrbFixture",64),spikeArt=Element("SkillSpikeFixture",128),rainArt=Element("SkillRainFixture",128);
        var atlasElements=(Dictionary<string,FAtlasElement>)typeof(FAtlasManager).GetField("_allElementsByName",Hidden).GetValue(Futile.atlasManager);
        atlasElements.Add(orbArt.name,orbArt);atlasElements.Add(spikeArt.name,spikeArt);atlasElements.Add(rainArt.name,rainArt);
        Type artworkType=Plugin.GetType("TheRadiance.SkillArtwork",true);var logs=new List<string>();int loads=0;
        Func<string,string> fixtureResolve=path=>path.Contains("orb")?fixturePaths[0]:path.Contains("spike")?fixturePaths[1]:fixturePaths[4];
        Func<string,string,FAtlasElement> atlasLoader=(path,name)=>{loads++;return name.Contains("orb")?orbArt:name.Contains("spike")?spikeArt:rainArt;};
        object artwork=Activator.CreateInstance(artworkType,Hidden,null,new object[]{"orb.png","spike.png","rain.png",new Action<string>(logs.Add),fixtureResolve,atlasLoader},null);
        object loadedOrb=Call(artwork,"Orb"),loadedSpike=Call(artwork,"Spike"),loadedRain=Call(artwork,"RainSword");
        True(ReferenceEquals(orbArt,loadedOrb)&&ReferenceEquals(spikeArt,loadedSpike)&&ReferenceEquals(rainArt,loadedRain),"SkillArtwork must return actual atlas elements for all three names");Equal(3,loads);True(ReferenceEquals(loadedOrb,Call(artwork,"Orb")));Equal(3,loads);Equal(0,logs.Count);
        object missing=Activator.CreateInstance(artworkType,Hidden,null,new object[]{"missing.png","","",new Action<string>(logs.Add),new Func<string,string>(_=>Path.Combine("artifacts","skill-art-density","fixtures","missing.png")),atlasLoader},null);
        True(Call(missing,"Orb")==null);True(Call(missing,"Orb")==null);Equal(1,logs.Count);True(logs[0].Contains("procedural"));
        logs.Clear();object bad=Activator.CreateInstance(artworkType,Hidden,null,new object[]{"bad.png","","",new Action<string>(logs.Add),new Func<string,string>(_=>fixturePaths[5]),new Func<string,string,FAtlasElement>((path,name)=>throw new InvalidDataException("fixture PNG decode failed"))},null);
        True(Call(bad,"Orb")==null);True(Call(bad,"Orb")==null);Equal(1,logs.Count);True(logs[0].Contains("fixture PNG decode failed"));
        logs.Clear();Type ringArt=Plugin.GetType("TheRadiance.PlagueRingArt",true);Color32[] transparent={new Color32(255,255,255,0),new Color32(0,0,0,0)};False((bool)Call(ringArt,"HasVisiblePixels",(object)transparent));True((bool)Call(ringArt,"HasVisiblePixels",(object)new[]{new Color32(255,190,60,1)}));
        object empty=Activator.CreateInstance(artworkType,Hidden,null,new object[]{"transparent.png","","",new Action<string>(logs.Add),new Func<string,string>(_=>fixturePaths[2]),new Func<string,string,FAtlasElement>((path,name)=>{if(!(bool)Call(ringArt,"HasVisiblePixels",(object)transparent))return null;return orbArt;})},null);
        True(Call(empty,"Orb")==null);Equal(1,logs.Count);True(logs[0].Contains("procedural"));
        Type orbType=Plugin.GetType("TheRadiance.HomingOrb",true);var orb=Activator.CreateInstance(orbType,Hidden,null,new object[]{f.Owner,Creature(f.Room,160,100),10f,100f,12f,4d,f.Plague,null,loadedOrb},null);
        var orbView=View((CosmeticSprite)orb,f.Room);((CosmeticSprite)orb).DrawSprites(orbView.Item1,orbView.Item2,1,Vector2.zero);True(orbView.Item1.sprites.Length==1,"custom Orb artwork must not add a separate circular overlay");True(orbView.Item1.sprites[0].element.name==orbArt.name);Near(32,orbView.Item1.sprites[0].width);Near(1,orbView.Item1.sprites[0].color.r);Near(1,orbView.Item1.sprites[0].color.g);Near(1,orbView.Item1.sprites[0].color.b);
        Type spikeType=Plugin.GetType("TheRadiance.GroundSpikesEffect",true);var spikes=Activator.CreateInstance(spikeType,Hidden,null,new object[]{f.Owner,10f,256,20f,100f,8,f.Plague,loadedSpike},null);Set(spikes,"age",7);var spikeView=View((CosmeticSprite)spikes,f.Room);((CosmeticSprite)spikes).DrawSprites(spikeView.Item1,spikeView.Item2,1,Vector2.zero);var spikeMesh=(TriangleMesh)spikeView.Item1.sprites[0];True(spikeMesh.element.name==spikeArt.name);True(spikeMesh.UVvertices[2].y>spikeMesh.UVvertices[0].y,"Spike tip must sample the top of the complete image");Near(0,spikeMesh.UVvertices[0].x);Near(1,spikeMesh.UVvertices[1].x);True(spikeMesh.vertices[2].y>spikeMesh.vertices[0].y);Near(1,spikeMesh.color.r);Near(1,spikeMesh.color.g);Near(1,spikeMesh.color.b);
        Type rainType=Plugin.GetType("TheRadiance.SwordRainEffect",true);var rain=Activator.CreateInstance(rainType,Hidden,null,new object[]{f.Owner,10f,30,8f,1.5d,f.Plague,loadedRain},null);var rainView=View((CosmeticSprite)rain,f.Room);((CosmeticSprite)rain).DrawSprites(rainView.Item1,rainView.Item2,1,Vector2.zero);var rainMesh=(TriangleMesh)rainView.Item1.sprites[0];True(rainMesh.element.name==rainArt.name);True(rainMesh.UVvertices[3].y<rainMesh.UVvertices[0].y,"Rain tip must sample the bottom of the complete image");Near(1,rainMesh.UVvertices[0].y);Near(0,rainMesh.UVvertices[3].y);True(rainMesh.vertices[3].y<rainMesh.vertices[0].y);Near(1,rainMesh.color.r);Near(1,rainMesh.color.g);Near(1,rainMesh.color.b);
        WriteSkillArtworkPreview(orbView.Item1.sprites[0],spikeMesh,rainMesh,fixturePaths[0],fixturePaths[3],fixturePaths[4]);
    }
    private static void HomingOrbArtworkDrawNative()
    {
        var f=new Fixture();
        Type orbType=Plugin.GetType("TheRadiance.HomingOrb",true);
        Func<FAtlasElement,CosmeticSprite> makeOrb=art=>(CosmeticSprite)Activator.CreateInstance(orbType,Hidden,null,
            new object[]{f.Owner,Creature(f.Room,160,100),10f,100f,12f,4d,f.Plague,null,art},null);
        HomingOrbArtworkNativeCases.Run(f.Room,makeOrb,View);
    }
    private static void RainArtworkAspectNative()
    {
        var f=new Fixture();ClearTiles(f.Room);FAtlasElement art=Element("RainAspect59x469",59,469);
        var all=(Dictionary<string,FAtlasElement>)typeof(FAtlasManager).GetField("_allElementsByName",Hidden).GetValue(Futile.atlasManager);all.Add(art.name,art);
        Type type=Plugin.GetType("TheRadiance.SwordRainEffect",true);
        object custom=Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,10f,30,8f,1.5d,f.Plague,art,true},null);
        var view=View((CosmeticSprite)custom,f.Room);((CosmeticSprite)custom).DrawSprites(view.Item1,view.Item2,1,new Vector2(17,29));
        TriangleMesh mesh=(TriangleMesh)view.Item1.sprites[0];True(mesh.vertices.Length==120,"Each of 30 custom lanes must own four vertices");
        float width=mesh.vertices[1].x-mesh.vertices[0].x,height=mesh.vertices[0].y-mesh.vertices[3].y;Near(8,width);Near(8*469d/59d,height);Near(59d/469d,width/height);
        for(int lane=0;lane<30;lane++){int v=lane*4;Near(8,mesh.vertices[v+1].x-mesh.vertices[v].x);Near(height,mesh.vertices[v].y-mesh.vertices[v+3].y);Near(f.Room.PixelWidth*(lane+.5f)/30f-17,(mesh.vertices[v].x+mesh.vertices[v+1].x)/2);Near(f.Room.PixelHeight-29+height*.5f,mesh.vertices[v].y);Near(1,mesh.UVvertices[v].x);Near(0,mesh.UVvertices[v].y);Near(0,mesh.UVvertices[v+1].x);Near(0,mesh.UVvertices[v+1].y);Near(0,mesh.UVvertices[v+2].x);Near(1,mesh.UVvertices[v+2].y);Near(1,mesh.UVvertices[v+3].x);Near(1,mesh.UVvertices[v+3].y);}
        Near(1,mesh.UVvertices[0].x);Near(0,mesh.UVvertices[0].y);Near(0,mesh.UVvertices[1].x);Near(0,mesh.UVvertices[1].y);
        Near(0,mesh.UVvertices[2].x);Near(1,mesh.UVvertices[2].y);Near(1,mesh.UVvertices[3].x);Near(1,mesh.UVvertices[3].y);
        Near(1,mesh.color.r);Near(1,mesh.color.g);Near(1,mesh.color.b);Near(art.sourceSize.x,59);Near(art.sourceSize.y,469);
        Near(f.Room.PixelWidth*(.5f/30f)-17,(mesh.vertices[0].x+mesh.vertices[1].x)/2);Near(f.Room.PixelHeight-29+height*.5f-40,mesh.vertices[0].y-40);
        for(int tick=0;tick<23;tick++)((UpdatableAndDeletable)custom).Update(false);
        int age=(int)type.GetField("age",Hidden).GetValue(custom);
        foreach(float ts in new[]{0f,.5f,1f}){((CosmeticSprite)custom).DrawSprites(view.Item1,view.Item2,ts,new Vector2(17,29));float progress=Math.Max(0,age-1+ts);for(int lane=0;lane<30;lane++){int v=lane*4;Near(f.Room.PixelHeight*(1-progress/60f)-29,(mesh.vertices[v].y+mesh.vertices[v+2].y)*.5f);}}
        f.Room.game.pauseUpdate=true;((UpdatableAndDeletable)custom).Update(false);((CosmeticSprite)custom).DrawSprites(view.Item1,view.Item2,0,new Vector2(17,29));float pausedY=(mesh.vertices[0].y+mesh.vertices[2].y)*.5f;((CosmeticSprite)custom).DrawSprites(view.Item1,view.Item2,1,new Vector2(17,29));Near(pausedY,(mesh.vertices[0].y+mesh.vertices[2].y)*.5f);Near(f.Room.PixelHeight*(1-age/60f)-29,pausedY);
        f.Room.game.pauseUpdate=false;((UpdatableAndDeletable)custom).Update(false);age++;((CosmeticSprite)custom).DrawSprites(view.Item1,view.Item2,0,new Vector2(17,29));Near(f.Room.PixelHeight*(1-(age-1)/60f)-29,(mesh.vertices[0].y+mesh.vertices[2].y)*.5f);((CosmeticSprite)custom).DrawSprites(view.Item1,view.Item2,1,new Vector2(17,29));Near(f.Room.PixelHeight*(1-age/60f)-29,(mesh.vertices[0].y+mesh.vertices[2].y)*.5f);
        object original=Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,10f,30,8f,1.5d,f.Plague,art,false},null);
        var originalView=View((CosmeticSprite)original,f.Room);((CosmeticSprite)original).DrawSprites(originalView.Item1,originalView.Item2,1,Vector2.zero);
        TriangleMesh originalMesh=(TriangleMesh)originalView.Item1.sprites[0];True(originalMesh.vertices.Length==120);Near(8*469d/59d,originalMesh.vertices[0].y-originalMesh.vertices[3].y);
        Near(0,originalMesh.UVvertices[0].x);Near(1,originalMesh.UVvertices[0].y);Near(1,originalMesh.UVvertices[1].x);Near(1,originalMesh.UVvertices[1].y);
        var fallback=Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,10f,30,8f,1.5d,f.Plague},null);var fallbackView=View((CosmeticSprite)fallback,f.Room);((CosmeticSprite)fallback).DrawSprites(fallbackView.Item1,fallbackView.Item2,1,Vector2.zero);
        var fallbackMesh=(TriangleMesh)fallbackView.Item1.sprites[0];True(fallbackMesh.vertices.Length==150);Near(80,fallbackMesh.vertices[0].y-fallbackMesh.vertices[3].y);
        string external=Path.Combine("D:\\SteamLibrary\\steamapps\\common\\Rain World\\RainWorld_Data\\StreamingAssets\\mods\\the-radiance\\illustrations\\radiance_rain_sword.png");
        if(File.Exists(external))WriteRainArtworkPreview(mesh,external,Path.Combine("artifacts","rain-art-aspect","rain-user-art-mesh-preview.png"));
    }
    private static FAtlasElement Element(string name,int width,int height) => new FAtlasElement{
        name=name,sourceSize=new Vector2(width,height),sourcePixelSize=new Vector2(width,height),sourceRect=new Rect(0,0,width,height),uvRect=new Rect(0,0,1,1),uvTopLeft=new Vector2(0,1),uvTopRight=new Vector2(1,1),uvBottomRight=new Vector2(1,0),uvBottomLeft=new Vector2(0,0)
    };
    private static void WriteRainArtworkPreview(TriangleMesh mesh,string image,string output)
    {
        using(var bitmap=new Bitmap(420,500))using(var texture=new Bitmap(image))using(var graphics=System.Drawing.Graphics.FromImage(bitmap))
        {
            graphics.Clear(System.Drawing.Color.FromArgb(25,30,42));graphics.InterpolationMode=InterpolationMode.NearestNeighbor;
            PointF[] points=new PointF[4];Vector2 center=(mesh.vertices[0]+mesh.vertices[2])*.5f;float scale=4f;
            for(int i=0;i<4;i++){Vector2 v=mesh.vertices[i]-center;points[i]=new PointF(210+v.x*scale,250-v.y*scale);}
            var t1=mesh.triangles[0];DrawTexturedTriangle(bitmap,texture,points[t1.a],points[t1.b],points[t1.c],mesh.UVvertices[t1.a],mesh.UVvertices[t1.b],mesh.UVvertices[t1.c]);
            var t2=mesh.triangles[1];DrawTexturedTriangle(bitmap,texture,points[t2.a],points[t2.b],points[t2.c],mesh.UVvertices[t2.a],mesh.UVvertices[t2.b],mesh.UVvertices[t2.c]);
            using(var pen=new Pen(System.Drawing.Color.White,1))graphics.DrawPolygon(pen,points);
            Directory.CreateDirectory(Path.GetDirectoryName(output));bitmap.Save(output);
        }
    }
    private static string[] WriteSkillArtFixturePngs()
    {
        string dir=Path.Combine("artifacts","skill-art-density","fixtures");Directory.CreateDirectory(dir);string[] paths={Path.Combine(dir,"orb-quadrants.png"),Path.Combine(dir,"spike-up-stripes.png"),Path.Combine(dir,"transparent.png"),Path.Combine(dir,"spike-up-stripes.png"),Path.Combine(dir,"rain-down-stripes.png"),Path.Combine(dir,"bad-image.png")};
        using(var orb=new Bitmap(64,64)){for(int y=0;y<64;y++)for(int x=0;x<64;x++){int dx=x-31,dy=y-31;if(dx*dx+dy*dy<=30*30){var c=y<32?(x<32?System.Drawing.Color.FromArgb(255,248,180,45):System.Drawing.Color.FromArgb(255,35,190,220)):(x<32?System.Drawing.Color.FromArgb(255,235,75,165):System.Drawing.Color.FromArgb(255,90,210,110));if(x>=29&&x<=34&&y>=16&&y<=48)c=System.Drawing.Color.White;orb.SetPixel(x,y,c);}}orb.Save(paths[0],System.Drawing.Imaging.ImageFormat.Png);}
        using(var spike=new Bitmap(32,128)){for(int y=0;y<128;y++)for(int x=0;x<32;x++){int half=y<32?Math.Max(1,y/4):y<112?8:Math.Max(1,(128-y)/2);if(Math.Abs(x-16)<=half){var c=y<64?System.Drawing.Color.FromArgb(255,250,75,45):System.Drawing.Color.FromArgb(255,40,170,235);if(x>=14&&x<=17)c=System.Drawing.Color.White;spike.SetPixel(x,y,c);}}spike.Save(paths[1],System.Drawing.Imaging.ImageFormat.Png);}
        using(var transparent=new Bitmap(32,128)){transparent.Save(paths[2],System.Drawing.Imaging.ImageFormat.Png);}
        using(var rain=new Bitmap(32,128)){for(int y=0;y<128;y++)for(int x=0;x<32;x++){int half=y<96?7:Math.Max(1,(128-y)/4);if(Math.Abs(x-16)<=half){var c=y<64?System.Drawing.Color.FromArgb(255,45,210,125):System.Drawing.Color.FromArgb(255,45,105,245);if(x>=14&&x<=17)c=System.Drawing.Color.White;rain.SetPixel(x,y,c);}}rain.Save(paths[4],System.Drawing.Imaging.ImageFormat.Png);}
        File.WriteAllBytes(paths[5],new byte[]{0,1,2,3,4});
        return paths;
    }    private static void OrbBurstVisualNative()
    {
        var f=new Fixture();
        OrbBurstParticleNativeCases.Run(f.Owner,f.Room,
            radius=>(CosmeticSprite)MakeVisual("TheRadiance.OrbBurstEffect",f.Owner,new Vector2(100,100),radius),View);
    }

    private static void SkillVisualContactSheetNative()
    {
        var f=new Fixture();ClearTiles(f.Room);for(int x=0;x<f.Room.TileWidth;x++)f.Room.Tiles[x,0].Terrain=Room.Tile.TerrainType.Solid;
        Type asm=typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.SkillIntent",true);
        object laser=Enum.Parse(asm,"FaceLaser"),spikes=Enum.Parse(asm,"GroundSpikes"),rain=Enum.Parse(asm,"SwordRain");
        var panels=new List<Tuple<string,RoomCamera.SpriteLeaser>>();
        var laserBeam=(CosmeticSprite)MakeVisual("TheRadiance.FaceLaser",f.Owner,1,0,.15f);f.Room.AddObject((UpdatableAndDeletable)laserBeam);
        Add("Laser telegraph",laserBeam);laserBeam.GetType().GetMethod("Fire",Hidden).Invoke(laserBeam,new object[]{new Vector2(100,100),10f,8f,f.Plague});Add("Laser flash",laserBeam);
        Add("Spikes warning",(CosmeticSprite)MakeVisual("TheRadiance.SkillWarning",f.Owner,spikes,24,40f,20));
        var spikeEffect=(CosmeticSprite)MakeVisual("TheRadiance.GroundSpikesEffect",f.Owner,0f,24,40f,100f,8,f.Plague);f.Room.AddObject((UpdatableAndDeletable)spikeEffect);for(int i=0;i<4;i++)spikeEffect.Update(false);Add("Spikes rising",spikeEffect);
        Add("Rain warning",(CosmeticSprite)MakeVisual("TheRadiance.SkillWarning",f.Owner,rain,24,40f,20));
        var rainEffect=(CosmeticSprite)MakeVisual("TheRadiance.SwordRainEffect",f.Owner,0f,20,8f,1.5d,f.Plague);f.Room.AddObject((UpdatableAndDeletable)rainEffect);for(int i=0;i<20;i++)rainEffect.Update(false);Add("Rain falling",rainEffect);
        var burst=(CosmeticSprite)MakeVisual("TheRadiance.OrbBurstEffect",f.Owner,new Vector2(300,300),100f);f.Room.AddObject((UpdatableAndDeletable)burst);for(int i=0;i<2;i++)burst.Update(false);Add("Orb explosion",burst);
        DrawSkillContactSheet(panels,"five-skills-contact-sheet.png");
        void Add(string title,CosmeticSprite visual){var view=View(visual,f.Room);visual.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);panels.Add(Tuple.Create(title,view.Item1));}
    }

    private static object MakeVisual(string typeName,params object[] args)
    {Type type=Plugin.GetType(typeName,true);return Activator.CreateInstance(type,Hidden,null,args,null);}

    private static void WriteSkillArtworkPreview(FSprite orb,TriangleMesh spike,TriangleMesh rain,string orbPath,string spikePath,string rainPath)
    {
        const int panelW=320,panelH=270;string output=Path.Combine("artifacts","skill-art-density","skill-artwork-production-meshes.png");Directory.CreateDirectory(Path.GetDirectoryName(output));
        using(var bmp=new Bitmap(panelW*3,panelH))using(var orbTexture=new Bitmap(orbPath))using(var spikeTexture=new Bitmap(spikePath))using(var rainTexture=new Bitmap(rainPath))
        {
            using(var g=System.Drawing.Graphics.FromImage(bmp)){g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(System.Drawing.Color.FromArgb(20,26,38));g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;g.DrawImage(orbTexture,new Rectangle(90,70,140,140));g.DrawImage(spikeTexture,new Rectangle(panelW+242,74,44,128));g.DrawImage(rainTexture,new Rectangle(panelW*2+242,74,44,128));}
            PointF[] spikePoints=ProjectMesh(spike,0,3,panelW,1.6f,panelH*.55f),rainPoints=ProjectMesh(rain,0,5,panelW*2,2f,panelH*.55f);
            var st=spike.triangles[0];DrawTexturedTriangle(bmp,spikeTexture,spikePoints[st.a],spikePoints[st.b],spikePoints[st.c],spike.UVvertices[st.a],spike.UVvertices[st.b],spike.UVvertices[st.c]);
            foreach(var tri in rain.triangles){if(tri.a>=5||tri.b>=5||tri.c>=5)continue;DrawTexturedTriangle(bmp,rainTexture,rainPoints[tri.a],rainPoints[tri.b],rainPoints[tri.c],rain.UVvertices[tri.a],rain.UVvertices[tri.b],rain.UVvertices[tri.c]);}
            using(var g=System.Drawing.Graphics.FromImage(bmp))using(var title=new Font("Segoe UI",12,FontStyle.Bold))using(var note=new Font("Segoe UI",8,FontStyle.Regular))using(var border=new Pen(System.Drawing.Color.FromArgb(90,160,178,202),1))using(var outline=new Pen(System.Drawing.Color.FromArgb(230,255,245,205),1))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;string[] headings={"Orb · original colors","Spike · UV tip up","Rain sword · UV tip down"};string[] notes={"12px world sprite · quadrants + center stripe","8×100px world mesh · red tip / blue root","8×80px world mesh · red handle / blue tip"};
                for(int i=0;i<3;i++){int x=i*panelW;g.DrawRectangle(border,x+8,8,panelW-16,panelH-16);g.DrawString(headings[i],title,Brushes.White,x+16,18);g.DrawString(notes[i],note,Brushes.LightGray,x+16,panelH-39);g.DrawString("Synthetic PNG atlas fixture — UV check, not final art",note,Brushes.LightGray,x+16,panelH-25);}
                g.DrawPolygon(outline,spikePoints);g.DrawPolygon(outline,rainPoints);
            }
            bmp.Save(output);
        }
        static PointF[] ProjectMesh(TriangleMesh mesh,int start,int count,int panelX,float scale,float centerY)
        {
            float minX=float.MaxValue,maxX=float.MinValue,minY=float.MaxValue,maxY=float.MinValue;for(int i=0;i<count;i++){Vector2 v=mesh.vertices[start+i];minX=Mathf.Min(minX,v.x);maxX=Mathf.Max(maxX,v.x);minY=Mathf.Min(minY,v.y);maxY=Mathf.Max(maxY,v.y);}float cx=(minX+maxX)*.5f,cy=(minY+maxY)*.5f;var points=new PointF[count];for(int i=0;i<count;i++){Vector2 v=mesh.vertices[start+i];points[i]=new PointF(panelX+panelW*.5f+(v.x-cx)*scale,centerY-(v.y-cy)*scale);}return points;
        }
    }
    private static void DrawTexturedTriangle(Bitmap canvas,Bitmap texture,PointF a,PointF b,PointF c,Vector2 ua,Vector2 ub,Vector2 uc)
    {
        float minX=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.X,Mathf.Min(b.X,c.X)))),maxX=Mathf.Min(canvas.Width-1,Mathf.CeilToInt(Mathf.Max(a.X,Mathf.Max(b.X,c.X))));float minY=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.Y,Mathf.Min(b.Y,c.Y)))),maxY=Mathf.Min(canvas.Height-1,Mathf.CeilToInt(Mathf.Max(a.Y,Mathf.Max(b.Y,c.Y))));
        float denominator=(b.Y-c.Y)*(a.X-c.X)+(c.X-b.X)*(a.Y-c.Y);if(Mathf.Abs(denominator)<.0001f)return;
        for(int y=(int)minY;y<=(int)maxY;y++)for(int x=(int)minX;x<=(int)maxX;x++)
        {
            float wa=((b.Y-c.Y)*(x-c.X)+(c.X-b.X)*(y-c.Y))/denominator,wb=((c.Y-a.Y)*(x-c.X)+(a.X-c.X)*(y-c.Y))/denominator,wc=1-wa-wb;if(wa<-.001f||wb<-.001f||wc<-.001f)continue;
            float u=wa*ua.x+wb*ub.x+wc*uc.x,v=wa*ua.y+wb*ub.y+wc*uc.y;int tx=Mathf.Clamp(Mathf.RoundToInt(u*(texture.Width-1)),0,texture.Width-1),ty=Mathf.Clamp(Mathf.RoundToInt((1-v)*(texture.Height-1)),0,texture.Height-1);System.Drawing.Color source=texture.GetPixel(tx,ty);if(source.A==0)continue;System.Drawing.Color background=canvas.GetPixel(x,y);int alpha=source.A,inv=255-alpha;canvas.SetPixel(x,y,System.Drawing.Color.FromArgb(255,(source.R*alpha+background.R*inv+127)/255,(source.G*alpha+background.G*inv+127)/255,(source.B*alpha+background.B*inv+127)/255));
        }
    }
    private static void DrawSkillContactSheet(List<Tuple<string,RoomCamera.SpriteLeaser>> panels,string file)
    {
        const int w=320,h=220,cols=3;Directory.CreateDirectory("artifacts/five-skills");
        using(var bmp=new Bitmap(w*cols,h*((panels.Count+cols-1)/cols)))using(var g=System.Drawing.Graphics.FromImage(bmp))
        using(var font=new Font("Segoe UI",11,FontStyle.Bold))
        {
            g.Clear(System.Drawing.Color.FromArgb(20,26,38));g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int p=0;p<panels.Count;p++)
            {
                int ox=(p%cols)*w,oy=(p/cols)*h;g.DrawString(panels[p].Item1,font,Brushes.White,ox+12,oy+8);
                float scale=.28f,padX=(w-600*scale)*.5f,padY=(h-34-600*scale)*.5f;
                foreach(FSprite sprite in panels[p].Item2.sprites)
                {
                    var c=System.Drawing.Color.FromArgb((int)(Mathf.Clamp01(sprite.alpha)*255),(int)(sprite.color.r*255),(int)(sprite.color.g*255),(int)(sprite.color.b*255));
                    using(var brush=new SolidBrush(c))
                    {
                        if(sprite is TriangleMesh mesh){foreach(var tri in mesh.triangles){PointF[] pts={new PointF(ox+padX+mesh.vertices[tri.a].x*scale,oy+34+padY+(600-mesh.vertices[tri.a].y)*scale),new PointF(ox+padX+mesh.vertices[tri.b].x*scale,oy+34+padY+(600-mesh.vertices[tri.b].y)*scale),new PointF(ox+padX+mesh.vertices[tri.c].x*scale,oy+34+padY+(600-mesh.vertices[tri.c].y)*scale)};g.FillPolygon(brush,pts);}}
                        else{float width=sprite.width,height=sprite.height;var state=g.Save();g.TranslateTransform(ox+padX+sprite.x*scale,oy+34+padY+(600-sprite.y)*scale);g.RotateTransform(-sprite.rotation);g.FillRectangle(brush,-width*scale/2,-height*scale/2,width*scale,height*scale);g.Restore(state);}
                    }
                }
            }
            bmp.Save(Path.Combine("artifacts/five-skills",file));
        }
    }

    private static void SetConfig<T>(object plugin,string fieldName,T value)
    {Type configType=typeof(BepInEx.Configuration.ConfigEntry<>).MakeGenericType(typeof(T));object config=FormatterServices.GetUninitializedObject(configType);configType.GetField("_typedValue",Hidden).SetValue(config,value);typeof(TheRadiance.Plugin).GetField(fieldName,Hidden).SetValue(plugin,config);}

    private static void PreviewLine(FSprite sprite,string file)
    {
        Directory.CreateDirectory("artifacts/five-skills");using(var bmp=new Bitmap(720,620))using(var g=System.Drawing.Graphics.FromImage(bmp))
        {float width=sprite.width,height=sprite.height;g.Clear(System.Drawing.Color.FromArgb(20,26,38));g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(sprite.x,620-sprite.y);g.RotateTransform(-sprite.rotation);using(var brush=new SolidBrush(System.Drawing.Color.FromArgb((int)(sprite.alpha*255),255,248,210)))g.FillRectangle(brush,-width/2,-height/2,width,height);bmp.Save(Path.Combine("artifacts/five-skills",file));}
    }
    private static void ClearTiles(Room room) { for(int x=0;x<30;x++)for(int y=0;y<30;y++)room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Air; }
    private static void SetHostile(Creature creature,Player owner) => creature.Template.relationships[owner.Template.type.Index]=new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Attacks,1f);
    private static void SetRipple(Creature creature,int layer) => creature.abstractCreature.rippleLayer=layer;
    private static void SetCanBeHit(Creature creature,bool value) => Set(creature,"canBeHitByWeapons",value);
    private static void FillVerticalWall(Room room,int x) { for(int y=0;y<30;y++)room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Solid; }
    private static void SetRecognizedFriend(Creature creature,Player owner)
    {
        var ai=Bare<LizardAI>(); var tracker=Bare<FriendTracker>(); Set(tracker,"friend",owner); Set(ai,"friendTracker",tracker);
        object wrapper=FormatterServices.GetUninitializedObject(typeof(AbstractCreature).GetField("abstractAI",Hidden).FieldType);
        Set(wrapper,"RealAI",ai); typeof(AbstractCreature).GetField("abstractAI",Hidden).SetValue(creature.abstractCreature,wrapper);
    }
    private static void SetSocialFriend(Creature creature,Player owner,float like,float tempLike)
    {
        var memory=Bare<SocialMemory>(); var relationship=Bare<SocialMemory.Relationship>();
        Set(relationship,"subjectID",owner.abstractCreature.ID); Set(relationship,"like",like); Set(relationship,"tempLike",tempLike);
        typeof(SocialMemory).GetField("relationShips",Hidden).SetValue(memory,new List<SocialMemory.Relationship>{relationship});
        creature.abstractCreature.state.socialMemory=memory;
    }
    private static CosmeticSprite NewAura(Player owner) => (CosmeticSprite)Activator.CreateInstance(
        Plugin.GetType("TheRadiance.PlagueRing",true),Hidden,null,new object[]{owner,85f},null);
    private static CosmeticSprite NewBurst(Vector2 center,float radius) => (CosmeticSprite)Activator.CreateInstance(
        Plugin.GetType("TheRadiance.PlagueBurst",true),Hidden,null,new object[]{center,radius},null);
    private static CosmeticSprite ArtAura(Player owner,object style) => (CosmeticSprite)Activator.CreateInstance(
        Plugin.GetType("TheRadiance.PlagueRing",true),Hidden,null,new object[]{owner,85f,style},null);
    private static CosmeticSprite ArtBurst(Vector2 center,float radius,object style) => (CosmeticSprite)Activator.CreateInstance(
        Plugin.GetType("TheRadiance.PlagueBurst",true),Hidden,null,new object[]{center,radius,style},null);
    private static object EmptyArt() => Activator.CreateInstance(Plugin.GetType("TheRadiance.PlagueRingArt",true),Hidden,null,
        new object[]{"","",15f,null},null);
    private static object Art(float speed)
    {
        var art=Activator.CreateInstance(Plugin.GetType("TheRadiance.PlagueRingArt",true),Hidden,null,
            new object[]{"unused-aura.png","unused-death.png",speed,null},null);
        // Real native atlas elements stand in for Unity-only texture upload; all sprite
        // selection, sizing, color, alpha, movement and rotation use production code.
        Set(art,"auraElement",Element("AuraFixture",512)); Set(art,"deathElement",Element("DeathFixture",256));
        Set(art,"auraAttempted",true); Set(art,"deathAttempted",true); return art;
    }
    private static FAtlasElement Element(string name,int size) => new FAtlasElement{
        name=name,sourceSize=new Vector2(size,size),sourcePixelSize=new Vector2(size,size),sourceRect=new Rect(0,0,size,size),uvRect=new Rect(0,0,1,1),uvTopLeft=new Vector2(0,1),uvTopRight=new Vector2(1,1),uvBottomRight=new Vector2(1,0),uvBottomLeft=new Vector2(0,0)
    };
    private static void WriteFaceLaserPreview()
    {
        var f=new Fixture();
        var type=Plugin.GetType("TheRadiance.FaceLaser",true);
        var directions=new[]{new[]{0,1},new[]{1,1},new[]{1,0},new[]{1,-1},new[]{0,-1},new[]{-1,-1},new[]{-1,0},new[]{-1,1}};
        var warning=new List<Tuple<RoomCamera.SpriteLeaser,RoomCamera>>();
        foreach(var d in directions) {
            var laser=(CosmeticSprite)Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,d[0],d[1]},null);
            Set(laser,"room",f.Room); var view=View(laser,f.Room);
            laser.DrawSprites(view.Item1,view.Item2,1,Vector2.zero); warning.Add(view);
        }
        var wallTarget=Creature(f.Room,180,100); var secondTarget=Creature(f.Room,320,100);
        f.Room.abstractRoom.creatures.Add(wallTarget.abstractCreature); f.Room.abstractRoom.creatures.Add(secondTarget.abstractCreature);
        f.InstallSwordCallbacks();
        var beam=(CosmeticSprite)Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,1,0},null);
        Set(beam,"room",f.Room);
        type.GetMethod("Fire",Hidden).Invoke(beam,new object[]{new Vector2(100,100),10f,8f,f.Plague});
        var beamView=View(beam,f.Room); beam.DrawSprites(beamView.Item1,beamView.Item2,1,Vector2.zero);
          // FNode.UpdateMatrix rotates vertices by -rotation in world space. Verify a
          // diagonal sprite's rendered endpoint agrees with the actual +45° hit ray.
          var diagonal=(CosmeticSprite)Activator.CreateInstance(type,Hidden,null,new object[]{f.Owner,1,1},null);
          Set(diagonal,"room",f.Room); type.GetMethod("Fire",Hidden).Invoke(diagonal,new object[]{new Vector2(100,100),10f,8f,f.Plague});
          var diagonalView=View(diagonal,f.Room); diagonal.DrawSprites(diagonalView.Item1,diagonalView.Item2,1,Vector2.zero);
          float nativeAngle=-diagonalView.Item1.sprites[0].rotation*Mathf.Deg2Rad;
          True(Mathf.Cos(nativeAngle)>0 && Mathf.Sin(nativeAngle)>0,"diagonal sprite endpoint must follow the +45-degree hit ray");
        Directory.CreateDirectory("artifacts");
        // Render the production lease, advance it through the production visual
        // update, then draw that same lease again at its moved head origin.
        using(var bmp=new Bitmap(1480,760)) using(var g=System.Drawing.Graphics.FromImage(bmp)) {
            g.SmoothingMode=SmoothingMode.AntiAlias; g.Clear(System.Drawing.Color.FromArgb(23,29,39));
            using(var title=new Font("Segoe UI",18,FontStyle.Bold)) using(var label=new Font("Segoe UI",11,FontStyle.Regular))
            using(var goldText=new SolidBrush(System.Drawing.Color.FromArgb(255,246,203,105)))
            using(var dimText=new SolidBrush(System.Drawing.Color.FromArgb(255,192,202,216)))
            using(var wallBrush=new SolidBrush(System.Drawing.Color.FromArgb(255,93,103,117)))
            using(var targetBrush=new SolidBrush(System.Drawing.Color.FromArgb(255,228,119,82)))
            using(var playerBrush=new SolidBrush(System.Drawing.Color.FromArgb(255,236,231,208)))
            using(var border=new Pen(System.Drawing.Color.FromArgb(80,180,194,214),1))
            using(var gold=new Pen(System.Drawing.Color.FromArgb(255,246,198,92),3))
            using(var white=new Pen(System.Drawing.Color.FromArgb(255,255,249,220),2)) {
                g.DrawString("FACE LASER · PRODUCTION FUTILE SPRITES",title,goldText,30,20);
                g.DrawString("Warning · eight locked directions",label,dimText,30,62);
                g.DrawString("Flash · 3× reach · production origin follows the head",label,dimText,770,62);
                g.DrawRectangle(border,20,88,700,620); g.DrawRectangle(border,750,88,710,620);
                float cx=370,cy=390,zoom=2.0f;
                foreach(var view in warning) DrawLaserSprites(g,view.Item1,warning[0].Item2,100,100,cx,cy,zoom);
                g.FillEllipse(playerBrush,cx-10,cy-12,20,24); g.FillEllipse(System.Drawing.Brushes.Black,cx+2,cy-7,3,3);
                g.DrawString("head origin",label,dimText,cx-38,cy+20);
                float scale=0.40f, ox=820, oy=245;
                g.DrawString("BEFORE MOVE",label,dimText,ox,oy-92);
                g.DrawRectangle(border,ox,oy-60,600*scale,120);
                g.FillRectangle(wallBrush,ox+(150-100)*scale,oy-55,10,110);
                g.FillEllipse(playerBrush,ox-8,oy-10,16,20);
                g.FillEllipse(targetBrush,ox+(180-100)*scale-5,oy-5,10,10);
                g.FillEllipse(targetBrush,ox+(320-100)*scale-5,oy-5,10,10);
                DrawLaserSprites(g,beamView.Item1,beamView.Item2,100,100,ox,oy,scale);
                type.GetMethod("AdvanceVisual",Hidden).Invoke(beam,new object[]{0.04f,true,new Vector2(200,140)});
                beam.DrawSprites(beamView.Item1,beamView.Item2,1,Vector2.zero);
                g.DrawString("AFTER HEAD MOVES · SAME LOCKED DIRECTION",label,dimText,ox,oy+105);
                float movedY=540;
                g.DrawRectangle(border,ox,movedY-60,600*scale,120);
                g.FillRectangle(wallBrush,ox+(150-100)*scale,movedY-55,10,110);
                g.FillEllipse(playerBrush,ox+40-8,movedY-16-10,16,20);
                g.FillEllipse(targetBrush,ox+(180-100)*scale-5,movedY-5,10,10);
                g.FillEllipse(targetBrush,ox+(320-100)*scale-5,movedY-5,10,10);
                DrawLaserSprites(g,beamView.Item1,beamView.Item2,100,100,ox,movedY,scale);
                g.DrawString("Walls do not stop the hit ray; only its initial fire hits targets.",label,goldText,ox,655);
            }
            bmp.Save(Path.Combine("artifacts","face-laser-native-preview.png"));
        }
    }
    private static Vector2 NativeSpriteEndpoint(FSprite sprite)
    {
        float angle=-sprite.rotation*Mathf.Deg2Rad;
        float halfLength=8f*sprite.scaleX;
        return new Vector2(sprite.x+Mathf.Cos(angle)*halfLength,sprite.y+Mathf.Sin(angle)*halfLength);
    }
    private static void DrawLaserSprites(System.Drawing.Graphics g,RoomCamera.SpriteLeaser lease,RoomCamera camera,
        float originX,float originY,float panelX,float panelY,float zoom)
    {
        foreach(var sprite in lease.sprites) {
            if(sprite==null || !sprite.isVisible || sprite.alpha<=0) continue;
            float sx=panelX+(sprite.x-originX)*zoom, sy=panelY-(sprite.y-originY)*zoom;
            float w=16*sprite.scaleX*zoom,h=16*sprite.scaleY*zoom;
            var tint=System.Drawing.Color.FromArgb(Mathf.RoundToInt(sprite.alpha*255),Mathf.RoundToInt(sprite.color.r*255),Mathf.RoundToInt(sprite.color.g*255),Mathf.RoundToInt(sprite.color.b*255));
              var state=g.Save(); g.TranslateTransform(sx,sy); g.RotateTransform(sprite.rotation);
            using(var brush=new SolidBrush(tint)) g.FillRectangle(brush,-w/2,-h/2,w,h); g.Restore(state);
        }
    }
    private static List<CosmeticSprite> Rings(Room room) => room.updateList.FindAll(x=>!x.slatedForDeletetion && x.GetType().Name=="PlagueRing").ConvertAll(x=>(CosmeticSprite)x);
    private static Tuple<RoomCamera.SpriteLeaser,RoomCamera> View(CosmeticSprite ring,Room room)
    {
        ring.room=room; var camera=Bare<RoomCamera>(); Set(camera,"room",room); camera.game=room.game;
        // RoomCamera's actual world/postprocess/UI ordering, not a two-layer approximation.
        string[] names={"Shadows","BackgroundShortcuts","Background","Midground","Items","Foreground","Sand","ForegroundLights","Shortcuts","Water","GrabShaders","Bloom","WarpPoint","HUD","HUD2"};
        var layers=new FContainer[names.Length]; var indices=new Dictionary<string,int>();
        for(int i=0;i<names.Length;i++){layers[i]=new FContainer();indices.Add(names[i],i);}
        Set(camera,"SpriteLayers",layers);
        Set(camera,"SpriteLayerIndex",indices);
        camera.levelGraphic=new FSprite("Futile_White"); camera.ReturnFContainer("Foreground").AddChild(camera.levelGraphic);
        var lease=Bare<RoomCamera.SpriteLeaser>(); ring.InitiateSprites(lease,camera);
        return Tuple.Create(lease,camera);
    }
    private static void CheckMesh(RoomCamera.SpriteLeaser lease,Vector2 center,float radius,float opacity)
    {
        True(lease.sprites.Length==1 && lease.sprites[0] is TriangleMesh,"Expected hollow TriangleMesh, not a filled light sprite");
        var mesh=(TriangleMesh)lease.sprites[0]; Near(opacity,mesh.alpha);
        foreach(var p in mesh.vertices) { double r=(p-center).magnitude; True(r<=radius+0.001 && r>=radius-2,"Ring vertex outside thin boundary"); }
        double area=0;
        foreach(var t in mesh.triangles) {
            var a=mesh.vertices[t.a]; var b=mesh.vertices[t.b]; var c=mesh.vertices[t.c];
            area+=Math.Abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))/2;
        }
        True(area>radius*6 && area<radius*13,"Ring must cover circumference only, not a disk");
        Near(radius,(mesh.vertices[1]-center).magnitude);
    }
    private static void Preview(RoomCamera.SpriteLeaser lease,string file,Vector2 center)
    {
        var mesh=(TriangleMesh)lease.sprites[0]; Directory.CreateDirectory("artifacts/five-skills");
        using(var bmp=new Bitmap(320,320)) using(var g=System.Drawing.Graphics.FromImage(bmp)) {
            g.Clear(System.Drawing.Color.FromArgb(26,32,42)); g.SmoothingMode=SmoothingMode.AntiAlias;
            var color=System.Drawing.Color.FromArgb((int)(mesh.alpha*255),(int)(mesh.color.r*255),(int)(mesh.color.g*255),(int)(mesh.color.b*255));
            using(var brush=new SolidBrush(color)) foreach(var t in mesh.triangles) {
                var points=new PointF[3]; int k=0;
                foreach(int i in new[]{t.a,t.b,t.c}) {var p=mesh.vertices[i]-center; points[k++]=new PointF(160+p.x,160-p.y);}
                g.FillPolygon(brush,points);
            }
            bmp.Save(Path.Combine("artifacts/five-skills",file));
        }
    }
    private static void PreviewEyes(float lightWidth, Color light, float heavyWidth, Color heavy)
    {
        // Software approximation of the production sprite dimensions and colors, not Unity's FlatLight shader.
        using(var bmp=new Bitmap(240,110)) using(var g=System.Drawing.Graphics.FromImage(bmp)) {
            g.Clear(System.Drawing.Color.FromArgb(26,32,42)); g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var font=new Font("Arial",9)) using(var text=new SolidBrush(System.Drawing.Color.White)) {
                g.DrawString("Light",font,text,35,8); g.DrawString("Heavy",font,text,150,8);
            }
            foreach(var item in new[]{Tuple.Create(60f,lightWidth,light),Tuple.Create(175f,heavyWidth,heavy)}) {
                var c=item.Item3;
                using(var brush=new SolidBrush(System.Drawing.Color.FromArgb(204,(int)(c.r*255),(int)(c.g*255),(int)(c.b*255)))) {
                    float size=item.Item2*3f;
                    foreach(float dx in new[]{-6f,6f}) g.FillEllipse(brush,item.Item1+dx-size/2,65-size/2,size,size);
                }
            }
            bmp.Save(Path.Combine("artifacts","plague-severity-eyes-preview.png"));
        }
    }

    private static void PreviewImage(FSprite sprite,string file)
    {
        // Explicit fixture artwork, not a user asset or a Unity GPU screenshot.
        using(var art=new Bitmap(512,512)) using(var a=System.Drawing.Graphics.FromImage(art))
        using(var bmp=new Bitmap(440,440)) using(var g=System.Drawing.Graphics.FromImage(bmp)) {
            a.Clear(System.Drawing.Color.Transparent); a.SmoothingMode=SmoothingMode.AntiAlias;
            using(var pen=new Pen(System.Drawing.Color.FromArgb(255,255,190,65),4)) {
                a.DrawEllipse(pen,3,3,506,506); a.DrawEllipse(pen,15,15,482,482);
                for(int i=0;i<3;i++) {
                    double angle=i*Math.PI*2/3-Math.PI/2;
                    float x=256+(float)Math.Cos(angle)*225,y=256+(float)Math.Sin(angle)*225;
                    a.DrawLine(pen,x,y,256+(float)Math.Cos(angle)*250,256+(float)Math.Sin(angle)*250);
                }
                a.DrawEllipse(pen,245,20,22,22);
            }
            g.Clear(System.Drawing.Color.FromArgb(26,32,42)); g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(220,220); g.RotateTransform(sprite.rotation);
            using(var attributes=new System.Drawing.Imaging.ImageAttributes()) {
                var matrix=new System.Drawing.Imaging.ColorMatrix(); matrix.Matrix33=sprite.alpha;
                attributes.SetColorMatrix(matrix);
                g.DrawImage(art,new Rectangle((int)(-sprite.width/2),(int)(-sprite.height/2),(int)sprite.width,(int)sprite.height),
                    0,0,512,512,GraphicsUnit.Pixel,attributes);
            }
            bmp.Save(Path.Combine("artifacts/five-skills",file));
        }
    }
    private static void InitAtlas()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Creature.DamageType).TypeHandle);
        Futile.atlasManager=new FAtlasManager();
        var element=new FAtlasElement{name="Futile_White",sourceSize=new Vector2(16,16),sourcePixelSize=new Vector2(16,16),sourceRect=new Rect(0,0,16,16),uvRect=new Rect(0,0,1,1)};
        Set(Futile.atlasManager,"_allElementsByName",new Dictionary<string,FAtlasElement>{{"Futile_White",element},{"Circle20",Element("Circle20",20,20)},{"smallKarma0",Element("smallKarma0",45,45)},{"smallKarma1",Element("smallKarma1",45,45)}});
    }
    private sealed class Fixture
    {
        internal readonly Room Room=NewRoom(); internal readonly Player Owner;
        private readonly object system;
        internal object Plague => system;
        internal IDictionary Hosts => (IDictionary)system.GetType().GetField("hosts",Hidden).GetValue(system);
        internal int AuraRingCount => ((IDictionary)system.GetType().GetField("auraRings",Hidden).GetValue(system)).Count;
        internal int OwnedRingCount => ((IDictionary)system.GetType().GetField("rangeRings",Hidden).GetValue(system)).Count;
        internal Fixture() {
            Owner=Make<Player>(Room,100,100);
            Owner.SlugCatClass=new SlugcatStats.Name("Radiance",false);
            var story=(StoryGameSession)Room.game.session;var save=Bare<SaveState>();var data=new DeathPersistentSaveData(new SlugcatStats.Name("Radiance",false));
            story.saveStateNumber=new SlugcatStats.Name("Radiance",false);save.saveStateNumber=story.saveStateNumber;
            data.karma=9;data.karmaCap=9;data.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>10");
            save.deathPersistentSaveData=data;story.saveState=save;
            var type=Plugin.GetType("TheRadiance.PlagueSystem",true);
            system=Activator.CreateInstance(type,Hidden,null,new object[]{new Func<Player,bool>(p=>p==Owner),new Func<Player,double,double>((p,n)=>0),0.25f,1d,5d,30d,120f,null},null);
        }
        internal object HostEyes(Creature target) {
            object host=Hosts[target.abstractCreature]; return host.GetType().GetField("Eyes",Hidden).GetValue(host);
        }
        internal void SkillHit(Creature target) {
            system.GetType().GetMethod("ExplicitSkillHit",Hidden).Invoke(system,new object[]{target,Owner});
        }
        internal void Tick(bool meditation) {
            // Invoke void method directly: null return is success, not missing behavior.
            system.GetType().GetMethod("PlayerTick",Hidden).Invoke(system,new object[]{Owner,meditation,true});
        }
        internal void InstallSwordCallbacks()
        {
            var sword=Plugin.GetType("TheRadiance.FlyingSword",true);
            Func<Creature,Player,bool?> target=(creature,player)=>(bool?)Call(system,"SwordTarget",creature,player);
            sword.GetField("TargetOverride",Hidden).SetValue(null,target);
        }
        internal void Shutdown() {
            On.RainWorldGame.orig_ShutDownProcess next = game => {};
            system.GetType().GetMethod("Shutdown",Hidden).Invoke(system,new object[]{next,Room.game});
        }
        internal void Track(CosmeticSprite ring) {
            var method=system.GetType().GetMethod("TrackRing",Hidden)??throw new Exception("Missing death-ring ownership");
            method.Invoke(system,new object[]{ring,Room});
        }
        internal void ClearRings() {
            var method=system.GetType().GetMethod("ClearRings",Hidden)??throw new Exception("Missing owned-ring teardown");
            method.Invoke(system,new object[]{null});
        }
        internal void ConfigureArt(object art) {
            var method=system.GetType().GetMethod("ConfigureRingArt",Hidden)??throw new Exception("Missing ring artwork configuration");
            method.Invoke(system,new[]{art});
        }
    }
    private static Room NewRoom()
    {
        var room=Bare<Room>(); var abs=Bare<AbstractRoom>(); abs.creatures=new List<AbstractCreature>();
        Set(room,"abstractRoom",abs); Set(room,"updateList",new List<UpdatableAndDeletable>()); Set(room,"drawableObjects",new List<IDrawable>());
        room.game=Bare<RainWorldGame>(); Set(room.game,"cameras",new RoomCamera[0]);
        room.game.session=Bare<StoryGameSession>();
        room.game.rainWorld=Bare<RainWorld>(); room.game.rainWorld.options=Bare<Options>();
        room.game.rainWorld.Shaders=new Dictionary<string,FShader>{{"FlatLight",Bare<FShader>()},{"Background",Bare<FShader>()}};
        abs.size=new RWCustom.IntVector2(30,30); room.Tiles=new Room.Tile[30,30];
        Set(room,"Width",30); Set(room,"Height",30);
        for(int x=0;x<30;x++)for(int y=0;y<30;y++) room.Tiles[x,y]=new Room.Tile(x,y,Room.Tile.TerrainType.Solid,false,false,false,0,0);
        return room;
    }
    private static Creature Creature(Room room,float x,float y) => Make<RangeCreature>(room,x,y);
    private static NativeLaserCreature NativeCreature(Room room,float x,float y)
    {
        var creature=Make<NativeLaserCreature>(room,x,y);
        creature.abstractCreature.state=new StatelessCreatureState(creature.abstractCreature);
        return creature;
    }
    private static void SetResistance(NativeLaserCreature creature,float baseResistance,float bluntResistance,float deathLimit)
    {
        creature.Template.baseDamageResistance=baseResistance;
        creature.Template.baseStunResistance=300f;
        creature.Template.instantDeathDamageLimit=deathLimit;
        creature.Template.damageRestistances[global::Creature.DamageType.Blunt.Index,0]=bluntResistance;
    }
    private static T Make<T>(Room room,float x,float y) where T:Creature
    {
        var creature=Bare<T>(); var abs=Bare<AbstractCreature>(); abs.realizedCreature=creature; abs.creatureTemplate=Bare<CreatureTemplate>();
        var template=abs.creatureTemplate; template.type=typeof(T)==typeof(Player)?CreatureTemplate.Type.Slugcat:CreatureTemplate.Type.GreenLizard;
        foreach(var field in typeof(CreatureTemplate).GetFields(Hidden)) if(!field.IsStatic && field.FieldType.IsArray) {
            var lengths=new int[field.FieldType.GetArrayRank()]; for(int i=0;i<lengths.Length;i++)lengths[i]=CreatureTemplate.Type.values.Count;
            field.SetValue(template,Array.CreateInstance(field.FieldType.GetElementType(),lengths));
        }
        for(int i=0;i<template.relationships.Length;i++)template.relationships[i]=new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores,0);
        abs.state=new HealthState(abs); creature.abstractPhysicalObject=abs; creature.room=room; Set(creature,"canBeHitByWeapons",true);
        Set(creature,"bodyChunks",new[]{new BodyChunk(creature,0,new Vector2(x,y),5f,1f)}); return creature;
    }
    private static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Set(object target,string name,object value)
    {
        for(Type t=target.GetType();t!=null;t=t.BaseType) {
            var field=t.GetField(name,Hidden|BindingFlags.DeclaredOnly)??t.GetField("<"+name+">k__BackingField",Hidden|BindingFlags.DeclaredOnly);
            if(field!=null){field.SetValue(target,value);return;}
            var property=t.GetProperty(name,Hidden|BindingFlags.DeclaredOnly); if(property?.GetSetMethod(true)!=null){property.GetSetMethod(true).Invoke(target,new[]{value});return;}
        }
        throw new Exception("Unknown fixture field "+name);
    }
    private static void True(bool x,string message="expected true") {if(!x)throw new Exception(message);}
    private static void False(bool x) => True(!x,"expected false");
    private static void Equal(int a,int b) => True(a==b,$"expected {a}, got {b}");
    private static void Equal(string a,string b) => True(a==b,$"expected {a}, got {b}");
    private static void Near(double a,double b) => True(Math.Abs(a-b)<0.001,$"expected {a}, got {b}");
    private sealed class RangeCreature:Creature {
        private RangeCreature():base(null,null){}
        internal static Func<RangeCreature,bool> InfectionProbe;
        internal static Func<Creature,bool> BeforeDamageProbe;
        internal int AcceptedHits;
        internal BodyChunk LastSource;
        internal float LastDamage,LastStun,HealthBefore;
        internal Vector2? LastMomentum;
        internal global::Creature.DamageType LastType;
        internal bool InfectionAtHit, WasInfectedBeforeDamage;
        internal global::Creature.DamageType LastDamageType;
        public override void Die(){base.dead=true;}
        public override void Violence(BodyChunk source,Vector2? momentum,BodyChunk hitChunk,PhysicalObject.Appendage.Pos appendage,DamageType type,float damage,float stun)
        {
            AcceptedHits++; LastSource=source; LastDamage=damage; LastStun=stun; LastMomentum=momentum; LastType=type; LastDamageType=type;
            WasInfectedBeforeDamage=BeforeDamageProbe?.Invoke(this)??false;
            InfectionAtHit=InfectionProbe?.Invoke(this)??WasInfectedBeforeDamage;
            var health=abstractCreature.state as HealthState; HealthBefore=health?.health??0; if(health!=null)health.health-=damage;
        }
    }
    private sealed class StatelessCreatureState:CreatureState { internal StatelessCreatureState(AbstractCreature creature):base(creature){} }
    private sealed class NativeLaserCreature:Creature
    {
        private NativeLaserCreature():base(null,null){}
        internal static Func<NativeLaserCreature,bool> BeforeDieProbe;
        internal int DeathCalls; internal bool InfectedBeforeDeath;
        public override void Die(){DeathCalls++;InfectedBeforeDeath=BeforeDieProbe?.Invoke(this)??false;base.dead=true;State.Die();}
    }
}



public static class SkillAudioCallProbe
{
    public static readonly List<TheRadiance.SkillSoundEvent> Events = new();
    public static bool Consume = true;
    public static bool Play(TheRadiance.SkillSoundEvent soundEvent, Room room, Vector2 position)
    { Events.Add(soundEvent); return Consume; }
    public static void Reset(bool consume) { Events.Clear(); Consume = consume; }
}

public static class RoomSoundCallProbe
{
    public static int Count;
    public static SoundID LastSound;
    public static float LastVolume, LastPitch;
    public static void Record(Room room, SoundID sound, Vector2 position, float volume, float pitch)
    { Count++; LastSound = sound; LastVolume = volume; LastPitch = pitch; }
    public static void RecordNative(Room room, SoundID sound, Vector2 position, AbstractPhysicalObject source)
    { Count++; LastSound = sound; }
    public static ChunkSoundEmitter RecordChunk(Room room, SoundID sound, BodyChunk chunk)
    { Count++; LastSound = sound; return null; }
    public static void Reset() { Count = 0; LastSound = default; LastVolume = LastPitch = 0f; }
}
