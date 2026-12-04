using System;
using System.Linq;
using UnityEngine;

internal static partial class Program
{
    private static BigEel LongEel(Room room, Vector2? lastChunk = null)
    {
        var points=Enumerable.Repeat(new Vector2(500,100),20).ToArray();
        if(lastChunk.HasValue)points[19]=lastChunk.Value;
        return MakeBigEelTarget(room,points);
    }
    private static BigEelGraphics AddEelTail(BigEel eel, Vector2 tip)
    {
        var graphics=Bare<BigEelGraphics>();graphics.eel=eel;Set(graphics,"owner",eel);
        graphics.tail=new TailSegment[60];
        for(int i=0;i<graphics.tail.Length;i++) {
            var segment=Bare<TailSegment>();segment.pos=segment.lastPos=new Vector2(500,100);graphics.tail[i]=segment;
        }
        graphics.tail[59].pos=graphics.tail[59].lastPos=tip;
        Set(eel,"graphicsModule",graphics);return graphics;
    }
    private static void MeditationEelBodyRangeNative()
    {
        var f=new Fixture();ClearTiles(f.Room);
        var eel=LongEel(f.Room,new Vector2(150,100));f.Room.abstractRoom.creatures.Add(eel.abstractCreature);
        True((eel.mainBodyChunk.pos-f.Owner.mainBodyChunk.pos).magnitude>85,"precondition: head must be outside aura");
        f.Tick(true);
        True(f.Hosts.Contains(eel.abstractCreature),"meditation must infect when the BigEel's last body chunk is near, even with a distant head");
        Equal("Light",HostSeverity(f.Hosts[eel.abstractCreature]));
        for(int i=0;i<21;i++)f.Tick(true);
        Equal(1,f.Hosts.Count);Equal("Light",HostSeverity(f.Hosts[eel.abstractCreature]));
        Equal(0,eel.stun);foreach(var chunk in eel.bodyChunks)Near(0,chunk.vel.sqrMagnitude);
        // A range-only tail fix must not expand native repulsion/stun or promote infection.
    }
    private static void MeditationEelVisualTailNative()
    {
        var f=new Fixture();var eel=LongEel(f.Room);var graphics=AddEelTail(eel,new Vector2(150,100));
        f.Room.abstractRoom.creatures.Add(eel.abstractCreature);
        True(eel.bodyChunks.All(c=>(c.pos-f.Owner.mainBodyChunk.pos).magnitude>85),"precondition: no physical chunk is in range");
        f.Tick(true);
        True(f.Hosts.Contains(eel.abstractCreature),"the BigEel's real 60-segment graphical tail must be infectable, not just its 20 body chunks");
        Equal("Light",HostSeverity(f.Hosts[eel.abstractCreature]));Near(0,eel.stun);
        var center=f.Owner.mainBodyChunk.pos;
        graphics.tail[59].pos=center+Vector2.right*85;True(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));
        graphics.tail[59].pos=center+Vector2.right*86;False(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));
        // Fins/decorative body parts do not extend the infection domain.
        var fin=Bare<TailSegment>();fin.pos=center;graphics.fins=new[]{new TailSegment[,]{{fin}}};
        False(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));
        graphics.tail[59].pos=center;
        eel.abstractCreature.rippleLayer=1;False(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));
        eel.abstractCreature.rippleBothSides=true;True(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));
        eel.abstractCreature.rippleBothSides=false;eel.abstractCreature.rippleLayer=0;
        eel.room=NewRoom();False(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));eel.room=f.Room;
        Set(eel,"slatedForDeletetion",true);False(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));Set(eel,"slatedForDeletetion",false);
        Set(eel,"dead",true);False(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));Set(eel,"dead",false);
        Set(eel,"bodyChunks",new BodyChunk[0]);False(InRange(eel,f.Room,f.Owner.abstractCreature,center,85));
        var otherPlayer=Make<Player>(f.Room,110,100);False(InRange(otherPlayer,f.Room,f.Owner.abstractCreature,center,85));
    }
    private static void EelTailDeathSpreadNative()
    {
        var f=new Fixture();var source=Creature(f.Room,160,100);f.Room.abstractRoom.creatures.Add(source.abstractCreature);f.Tick(true);f.SkillHit(source);
        var eel=LongEel(f.Room);AddEelTail(eel,new Vector2(200,100));f.Room.abstractRoom.creatures.Add(eel.abstractCreature);
        // Exercise the actual death-spread entry, not a copy of its geometry math.
        Type deathType=Plugin.GetType("TheRadiance.PlagueSystem",true).GetNestedType("Death",Hidden);
        var death=Activator.CreateInstance(deathType,true);Set(death,"Host",f.Hosts[source.abstractCreature]);Set(death,"Room",f.Room);Set(death,"Pos",source.mainBodyChunk.pos);
        Call(f.Plague,"SpreadInfection",death);
        True(f.Hosts.Contains(eel.abstractCreature),"death spores must share the corrected whole-body/tail range policy");
        Equal("Light",HostSeverity(f.Hosts[eel.abstractCreature]));
    }
}