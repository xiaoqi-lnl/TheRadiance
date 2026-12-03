using System;
using System.Collections.Generic;
using UnityEngine;
namespace TheRadiance;

// Reversible visual-only shiver. Never changes input, stun, shaders, containers or body physics.
internal sealed class DarknessShiver
{
    private sealed class Offset{internal WeakReference<RoomCamera.SpriteLeaser> Leaser;internal float X,Y;}
    private readonly List<Offset> offsets=new();
    internal void Before(RoomCamera.SpriteLeaser leaser)
    {
        for(int i=offsets.Count-1;i>=0;i--)
        {
            if(!offsets[i].Leaser.TryGetTarget(out var target)){offsets.RemoveAt(i);continue;}
            if(target!=leaser)continue;
            Move(leaser,-offsets[i].X,-offsets[i].Y);offsets.RemoveAt(i);
        }
    }
    internal void After(RoomCamera.SpriteLeaser leaser,int tier,int tick)
    {
        if(tier<=0||tick%180>=5)return;
        float x=(float)Math.Sin(tick*2.1)*tier*.45f,y=(float)Math.Cos(tick*1.7)*tier*.2f;
        Move(leaser,x,y);offsets.Add(new Offset{Leaser=new WeakReference<RoomCamera.SpriteLeaser>(leaser),X=x,Y=y});
    }
    internal void Clear(){foreach(var o in offsets)if(o.Leaser.TryGetTarget(out var target))Move(target,-o.X,-o.Y);offsets.Clear();}
    private static void Move(RoomCamera.SpriteLeaser leaser,float x,float y)
    {if(leaser?.sprites==null)return;foreach(var sprite in leaser.sprites)if(sprite!=null){sprite.x+=x;sprite.y+=y;}}
}
