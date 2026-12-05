using System;
using UnityEngine;
namespace TheRadiance;

// Local body pose, consumed by native character drawing and restored in this call.
// No screen, sprite-set, material, container or physics-body translation.
internal static class DarknessShiver
{
    internal static void Draw(PlayerGraphics graphics,double offset,Action draw)
    {
        if(graphics?.drawPositions==null||graphics.drawPositions.GetLength(0)<2||graphics.drawPositions.GetLength(1)<2||Math.Abs(offset)<1e-9){draw();return;}
        var positions=graphics.drawPositions;
        Vector2 upperNow=positions[0,0],upperLast=positions[0,1],lowerNow=positions[1,0],lowerLast=positions[1,1];
        var head=graphics.head;Vector2 headNow=head?.pos??Vector2.zero,headLast=head?.lastPos??Vector2.zero;
        float x=(float)offset;
        positions[0,0].x+=x;positions[0,1].x+=x;
        positions[1,0].x-=x*.35f;positions[1,1].x-=x*.35f;
        if(head!=null){head.pos.x-=x*.7f;head.lastPos.x-=x*.7f;}
        try{draw();}
        finally
        {
            positions[0,0]=upperNow;positions[0,1]=upperLast;positions[1,0]=lowerNow;positions[1,1]=lowerLast;
            if(head!=null){head.pos=headNow;head.lastPos=headLast;}
        }
    }
}
