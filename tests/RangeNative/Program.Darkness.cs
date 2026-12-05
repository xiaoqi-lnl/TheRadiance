using System;
using System.Linq;
using UnityEngine;
internal static partial class Program
{
    private static void DarknessPaidOrbNative()
    {
        var f=new Fixture();ClearTiles(f.Room);f.Owner.SlugCatClass=new SlugcatStats.Name("Radiance");
        var target=Creature(f.Room,180,100);f.Room.abstractRoom.creatures.Add(target.abstractCreature);f.InstallSwordCallbacks();
        var plugin=Bare<TheRadiance.Plugin>();InitSkillDispatchPlugin(plugin,f);
        SetConfig(plugin,"orbCost",6d);SetConfig(plugin,"orbCooldown",1.5d);SetConfig(plugin,"orbDamage",10f);
        SetConfig(plugin,"orbRadius",100f);SetConfig(plugin,"orbSpeed",12f);SetConfig(plugin,"orbLifetime",4d);
        var state=Activator.CreateInstance(Plugin.GetType("TheRadiance.SkillPlayerState",true),true);
        Set(state,"Cast",Enum.Parse(Plugin.GetType("TheRadiance.SkillIntent",true),"Orb"));Set(state,"CastRoom",f.Room);
        var profile=Plugin.GetType("TheRadiance.DarknessProfile",true).GetMethod("Trial",Hidden).Invoke(null,new object[]{3});
        Set(state,"Weakness",profile);
        var faith=NewFaith(20);
        typeof(TheRadiance.Plugin).GetMethod("ResolveSkill",Hidden).Invoke(plugin,new[]{(object)f.Owner,faith,state});
        Near(9.5,FaithLeft(faith));
        var orb=f.Room.updateList.First(o=>o.GetType().Name=="HomingOrb");
        Near(5.5,(float)orb.GetType().GetField("damage",Hidden).GetValue(orb));
    }
}
