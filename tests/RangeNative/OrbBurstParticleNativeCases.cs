using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Drawing = System.Drawing;

// Actual production sprites and lifecycle; preview uses software Basic alpha blending, not Unity GPU passes.
internal static class OrbBurstParticleNativeCases
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static readonly Vector2 Origin=new Vector2(100,100);

    internal static void Run(Player owner,Room room,Func<float,CosmeticSprite> make,
        Func<CosmeticSprite,Room,Tuple<RoomCamera.SpriteLeaser,RoomCamera>> view)
    {
        var burst=make(100);var v=view(burst,room);Draw(burst,v,0);
        Check(v.Item1.sprites.Length==48,"impact must be a bounded 48-particle cloud, not the old ring/flash");
        foreach(FSprite p in v.Item1.sprites)
        {
            Check(!(p is TriangleMesh),"impact must not retain an expanding ring mesh");
            Check(p.element.name=="Futile_White","small particles need no new artwork");
            Check(ReferenceEquals(p.container,v.Item2.ReturnFContainer("GrabShaders")),"particles must retain the proven emissive world layer");
            Check(p.shader!=v.Item2.game.rainWorld.Shaders["FlatLight"],"no circular halo/backing disk");
            Check(p.width>=1&&p.width<=3.2&&Math.Abs(p.width-p.height)<.001,"particles must be tiny square/diamond sparks");
            Near(1,p.alpha,"initial particle alpha");Near(1,p.color.r,"particle gold red");
            Check(p.color.g>=.65&&p.color.b>=.08,"gold must not become dark/brown");
        }
        int cores=v.Item1.sprites.Count(p=>p.color.b>.5f);
        Check(cores==16,"cloud needs a smaller white-gold core and warm-gold scatter");
        float initial=MeanRadius(v.Item1.sprites);
        Check(v.Item1.sprites.All(p=>Distance(p)<=6),"birth must read as a dense cluster, not a premade ring");
        Advance(burst,4);Draw(burst,v,0);float at4=MeanRadius(v.Item1.sprites);
        Check(v.Item1.sprites.Count(p=>p.color.b>.5f&&Distance(p)<6)>=3,"expanding cloud must retain a dense bright center rather than a dotted ring");
        Advance(burst,4);Draw(burst,v,.25f);float at8=MeanRadius(v.Item1.sprites);
        Check(at4>initial+8&&at8>at4,"cloud must burst outward");
        Check(at8-at4<at4-initial,"outward motion must slow down after the initial burst");
        Check(v.Item1.sprites.Max(Distance)>v.Item1.sprites.Min(Distance)*2,"cloud must have varied depths, not form a thin ring");
        Check(v.Item1.sprites.Where(p=>p.color.b>.5f).Average(p=>Distance(p))<
            v.Item1.sprites.Where(p=>p.color.b<=.5f).Average(p=>Distance(p)),"bright core must stay denser than warm outer particles");
        Check(v.Item1.sprites.All(p=>p.alpha>0&&p.alpha<1),"particles fade independently during flight");

        Pose[] frozen=Snapshot(v.Item1.sprites);int age=Age(burst);room.game.pauseUpdate=true;
        Advance(burst,10);Draw(burst,v,.95f);Same(frozen,Snapshot(v.Item1.sprites),"paused interpolation cannot move/fade particles");
        Draw(burst,v,.05f);Same(frozen,Snapshot(v.Item1.sprites),"paused redraw must hold the last presented pose");
        Check(Age(burst)==age,"pause must freeze lifetime");room.game.pauseUpdate=false;
        Draw(burst,v,.1f);Same(frozen,Snapshot(v.Item1.sprites),"resume cannot snap backwards within the same tick");
        Draw(burst,v,.9f);Pose[] beforeSecond=Snapshot(v.Item1.sprites);
        var second=view(burst,room);burst.DrawSprites(second.Item1,second.Item2,.9f,new Vector2(17,29));
        for(int i=0;i<48;i++)
        {
            Near(beforeSecond[i].X-17,second.Item1.sprites[i].x,"camera-relative x");
            Near(beforeSecond[i].Y-29,second.Item1.sprites[i].y,"camera-relative y");
            Near(beforeSecond[i].Alpha,second.Item1.sprites[i].alpha,"multiple-camera fade");
        }
        Check(Age(burst)==age,"drawing multiple cameras must not advance simulation");
        Advance(burst,15);Check(!burst.slatedForDeletetion&&Age(burst)==23,"effect must remain through the final active tick");
        Draw(burst,v,.5f);Check(v.Item1.sprites.Any(p=>p.alpha>0)&&v.Item1.sprites.All(p=>p.alpha<.1f),"last particles become faint before 0.6 seconds");
        Advance(burst,1);Check(burst.slatedForDeletetion,"all particles must finish by 24 ticks / 0.6 seconds");
        Draw(burst,v,1);Draw(burst,second,1);
        Check(v.Item1.sprites.All(p=>p.container==null)&&second.Item1.sprites.All(p=>p.container==null),"expiry cleans every camera's particle sprites");

        foreach(float radius in new[]{10f,400f})
        {
            var scaled=make(radius);var sv=view(scaled,room);Advance(scaled,16);Draw(scaled,sv,0);
            Check(sv.Item1.sprites.Length==48&&sv.Item1.sprites.All(p=>p.width<=3.2),"radius must not inflate particle size/count");
            Check(sv.Item1.sprites.All(p=>Distance(p)<radius),"configured radius scales the visual spread without a screen-filling disk");
            scaled.Destroy();Draw(scaled,sv,1);
        }
        var dead=make(100);var dv=view(dead,room);bool wasDead=owner.dead;typeof(Creature).GetProperty("dead",Hidden).SetValue(owner,true);
        dead.Update(false);typeof(Creature).GetProperty("dead",Hidden).SetValue(owner,wasDead);Check(dead.slatedForDeletetion,"owner death tears down the burst");Draw(dead,dv,1);
        var left=make(100);var lv=view(left,room);Room previousRoom=owner.room;owner.room=null;
        left.Update(false);owner.room=previousRoom;Check(left.slatedForDeletetion,"room departure tears down the burst");Draw(left,lv,1);
        Check(dv.Item1.sprites.All(p=>p.container==null)&&lv.Item1.sprites.All(p=>p.container==null),"early teardown removes particle sprites");
        WritePreview(room,make,view);
    }

    private static void Draw(CosmeticSprite b,Tuple<RoomCamera.SpriteLeaser,RoomCamera> v,float t)
        =>b.DrawSprites(v.Item1,v.Item2,t,Vector2.zero);
    private static int Age(CosmeticSprite b)=>(int)b.GetType().GetField("age",Hidden).GetValue(b);
    private static void Advance(CosmeticSprite b,int ticks){for(int i=0;i<ticks;i++)b.Update(false);}
    private static float Distance(FSprite p)=>new Vector2(p.x-Origin.x,p.y-Origin.y).magnitude;
    private static float MeanRadius(FSprite[] ps)=>ps.Average(Distance);
    private static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    private static void Near(float expected,float actual,string why){if(Math.Abs(expected-actual)>.001f)throw new InvalidOperationException(why+": "+expected+" != "+actual);}
    private struct Pose {internal float X,Y,Size,Alpha,Rotation;internal Color Color;}
    private static Pose[] Snapshot(FSprite[] ps)=>ps.Select(p=>new Pose{X=p.x,Y=p.y,Size=p.width,Alpha=p.alpha,Rotation=p.rotation,Color=p.color}).ToArray();
    private static void Same(Pose[] a,Pose[] b,string why)
    {for(int i=0;i<a.Length;i++){Near(a[i].X,b[i].X,why);Near(a[i].Y,b[i].Y,why);Near(a[i].Size,b[i].Size,why);Near(a[i].Alpha,b[i].Alpha,why);Near(a[i].Rotation,b[i].Rotation,why);}}

    private static void WritePreview(Room room,Func<float,CosmeticSprite> make,
        Func<CosmeticSprite,Room,Tuple<RoomCamera.SpriteLeaser,RoomCamera>> view)
    {
        var b=make(100);var v=view(b,room);int[] ticks={0,4,10,18};var frames=new Pose[4][];
        for(int i=0;i<ticks.Length;i++){while(Age(b)<ticks[i])b.Update(false);Draw(b,v,0);frames[i]=Snapshot(v.Item1.sprites);}
        b.Destroy();Draw(b,v,1);
        string path="artifacts/orb-particle-burst-20261203/production-particle-poses.png";Directory.CreateDirectory(Path.GetDirectoryName(path));
        const int width=320,height=290;const float scale=1.5f;
        using(var bitmap=new Drawing.Bitmap(width*4,height*2))using(var g=Drawing.Graphics.FromImage(bitmap))
        using(var font=new Drawing.Font("Segoe UI",10))using(var small=new Drawing.Font("Segoe UI",8))
        {
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for(int row=0;row<2;row++)for(int col=0;col<4;col++)
            {
                int x=col*width,y=row*height;var bg=row==0?Drawing.Color.FromArgb(19,21,30):Drawing.Color.FromArgb(190,182,170);
                using(var background=new Drawing.SolidBrush(bg))g.FillRectangle(background,x,y,width,height);
                Drawing.Brush text=row==0?Drawing.Brushes.Gainsboro:Drawing.Brushes.Black;
                g.DrawString((ticks[col]*25)+" ms / "+(row==0?"dark":"pale"),font,text,x+12,y+10);
                foreach(Pose p in frames[col])
                {
                    var state=g.Save();g.TranslateTransform(x+width*.5f+(p.X-Origin.x)*scale,y+height*.5f-(p.Y-Origin.y)*scale);
                    g.RotateTransform(-p.Rotation);var c=p.Color;
                    using(var brush=new Drawing.SolidBrush(Drawing.Color.FromArgb((int)(p.Alpha*255),(int)(c.r*255),(int)(c.g*255),(int)(c.b*255))))
                        g.FillRectangle(brush,-p.Size*scale*.5f,-p.Size*scale*.5f,p.Size*scale,p.Size*scale);
                    g.Restore(state);
                }
                g.DrawString("Actual production sprites / software alpha / 1.5x",small,text,x+12,y+height-23);
            }
            bitmap.Save(path,Drawing.Imaging.ImageFormat.Png);
        }
    }
}
