using System;
namespace TheRadiance;

// Same body coefficients as native PlayerGraphics.Update's lungsExhausted animation.
// Applied after native motion so running cannot overwrite it; never changes oxygen or physics chunks.
internal static class DarknessGasp
{
    internal static void Apply(PlayerGraphics graphics,double cycle)
    {
        if(graphics?.drawPositions==null||graphics.drawPositions.GetLength(0)<1||graphics.drawPositions.GetLength(1)<1)return;
        float wave=(float)Math.Sin(cycle*Math.PI*2);
        graphics.lookDirection=UnityEngine.Vector2.zero;
        if(graphics.head!=null)graphics.head.vel.y+=wave;
        graphics.drawPositions[0,0].y+=wave*2.5f;
        graphics.blink=1;
    }
}
