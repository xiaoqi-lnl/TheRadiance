using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

internal static partial class Program
{
    private static void TargetPriorityNative()
    {
        var f=new Fixture(); ClearTiles(f.Room); EnsurePhysicalLayers(f.Room); f.InstallSwordCallbacks();
        Type priorityType=Plugin.GetType("TheRadiance.TargetInfectionPriority",true);
        FieldInfo providerField=priorityType.GetField("SeverityLookup",Hidden);
        object previousProvider=providerField.GetValue(null);
        try
        {
            MethodInfo lookup=f.Plague.GetType().GetMethod("InfectionPriority",Hidden);
            providerField.SetValue(null,Delegate.CreateDelegate(typeof(Func<AbstractCreature,int>),f.Plague,lookup));

            // Near Heavy, middle Light, far uninfected: severity outranks distance in both actual selectors.
            var heavy=(RangeCreature)Creature(f.Room,140,100);
            var light=(RangeCreature)Creature(f.Room,180,100);
            var clean=(RangeCreature)Creature(f.Room,240,100);
            foreach(var creature in new[]{heavy,light,clean})
            { f.Room.abstractRoom.creatures.Add(creature.abstractCreature); f.Room.physicalObjects[0].Add(creature); }
            f.SkillHit(heavy); MakeHeavy(f,heavy); f.SkillHit(light);
            // Ranking follows the host's actual severity, independent of which player owns its infection.
            var otherPlayer=Make<Player>(f.Room,90,100);
            object heavyHost=f.Hosts[heavy.abstractCreature]; heavyHost.GetType().GetField("Owner",Hidden).SetValue(heavyHost,otherPlayer.abstractCreature);
            Vector2 origin=new Vector2(100,100);
            True(ReferenceEquals(clean,FindTarget(f.Room,f.Owner,origin)),"creature sword selector must prefer uninfected over nearer Heavy/Light");
            True(ReferenceEquals(clean,FindPhysicalTarget(f.Room,f.Owner,origin)),"physical sword selector must apply severity rank");
            True(ReferenceEquals(clean,OrbFindTarget(f.Owner,origin)),"HomingOrb selector must prefer uninfected over nearer Heavy/Light");

            // Invalid candidates cannot win by severity; Light is next, then Heavy.
            SetRipple(clean,1);
            True(ReferenceEquals(light,FindTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(light,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(light,OrbFindTarget(f.Owner,origin)));
            SetCanBeHit(light,false);
            True(ReferenceEquals(heavy,FindTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(heavy,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(heavy,OrbFindTarget(f.Owner,origin)));

            f.Room.abstractRoom.creatures.Clear(); foreach(var layer in f.Room.physicalObjects) layer.Clear();
            var fallback=(RangeCreature)Creature(f.Room,130,100);
            var wallBlocked=(RangeCreature)Creature(f.Room,240,100);
            f.Room.abstractRoom.creatures.Add(fallback.abstractCreature); f.Room.physicalObjects[0].Add(fallback);
            f.Room.abstractRoom.creatures.Add(wallBlocked.abstractCreature); f.Room.physicalObjects[0].Add(wallBlocked);
            f.SkillHit(fallback); // Light candidate in front of the wall.
            FillVerticalWall(f.Room,7);
            True(ReferenceEquals(fallback,FindTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(fallback,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(wallBlocked,OrbFindTarget(f.Owner,origin)),"Orb preserves its original wall-agnostic targeting");
            ClearTiles(f.Room);
            f.SkillHit(wallBlocked); MakeHeavy(f,wallBlocked); Set(wallBlocked,"dead",true);
            True(ReferenceEquals(fallback,FindTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(fallback,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(fallback,OrbFindTarget(f.Owner,origin)));

            // Isolate equal-rank candidates; sword keeps its historical later-equal replacement, Orb keeps first-equal.
            f.Room.abstractRoom.creatures.Clear(); foreach(var layer in f.Room.physicalObjects) layer.Clear();
            var farther=(RangeCreature)Creature(f.Room,200,100);
            var nearer=(RangeCreature)Creature(f.Room,160,100);
            foreach(var creature in new[]{farther,nearer})
            { f.Room.abstractRoom.creatures.Add(creature.abstractCreature); f.Room.physicalObjects[0].Add(creature); f.SkillHit(creature); }
            True(ReferenceEquals(nearer,FindTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(nearer,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(nearer,OrbFindTarget(f.Owner,origin)));

            // True equal-distance ties preserve each selector's prior candidate iteration semantics.
            var equalLater=(RangeCreature)Creature(f.Room,160,100);
            f.Room.abstractRoom.creatures.Add(equalLater.abstractCreature); f.Room.physicalObjects[0].Add(equalLater); f.SkillHit(equalLater);
            True(ReferenceEquals(equalLater,FindTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(equalLater,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(nearer,OrbFindTarget(f.Owner,origin)));

            // Promotion changes the winner among two Light hosts, proving every selector reads current severity.
            MakeHeavy(f,nearer);
            MakeHeavy(f,equalLater);
            True(ReferenceEquals(farther,FindTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(farther,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(ReferenceEquals(farther,OrbFindTarget(f.Owner,origin)));

            f.Room.abstractRoom.creatures.Clear(); foreach(var layer in f.Room.physicalObjects) layer.Clear();
            var exactOrbRange=(RangeCreature)Creature(f.Room,900,100);
            f.Room.abstractRoom.creatures.Add(exactOrbRange.abstractCreature); f.Room.physicalObjects[0].Add(exactOrbRange); f.SkillHit(exactOrbRange);
            True(ReferenceEquals(exactOrbRange,FindTarget(f.Room,f.Owner,origin)),"FlyingSword retains its inclusive LockRange edge");
            True(ReferenceEquals(exactOrbRange,FindPhysicalTarget(f.Room,f.Owner,origin)));
            True(OrbFindTarget(f.Owner,origin)==null,"HomingOrb retains its original strict 800px radius");

            // JellyFish remains a valid non-infectable PhysicalObject and ranks as uninfected.
            var fish=MakeJellyFish(f.Room,130,100);
            True(ReferenceEquals(fish,FindPhysicalTarget(f.Room,f.Owner,origin)),"JellyFish whitelist should remain eligible and default to uninfected rank");
        }
        finally { providerField.SetValue(null,previousProvider); }
    }

    private static Creature OrbFindTarget(Player owner,Vector2 origin) =>
        (Creature)Call(Plugin.GetType("TheRadiance.HomingOrb",true),"FindTarget",owner,origin);
}
