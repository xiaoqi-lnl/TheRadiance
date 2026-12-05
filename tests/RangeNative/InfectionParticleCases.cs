using System;
using System.Linq;
using System.Drawing;
using System.IO;
using UnityEngine;

internal static partial class Program
{
    private static CosmeticSprite InfectionEmitter(Fixture f, Creature target)
    {
        f.Room.abstractRoom.creatures.Add(target.abstractCreature);
        f.Tick(true);
        return (CosmeticSprite)f.HostEyes(target);
    }
    private static CosmeticSprite[] InfectionParticles(Room room) => room.updateList
        .Where(x => x.GetType().Name == "PlagueParticle" && !x.slatedForDeletetion).Cast<CosmeticSprite>().ToArray();

    private static void InfectionParticleDensityNative()
    {
        var light = new Fixture(); var heavy = new Fixture();
        var a = Creature(light.Room,160,100); var b = Creature(heavy.Room,160,100);
        // Use two body chunks to verify emission is distributed, not only at the eyes.
        Set(b,"bodyChunks",new[]{new BodyChunk(b,0,new Vector2(160,100),5,1),new BodyChunk(b,1,new Vector2(190,100),5,1)});
        var le = InfectionEmitter(light,a); var he = InfectionEmitter(heavy,b);
        heavy.SkillHit(b);
        for(int i=0;i<5;i++){le.Update(false);he.Update(false);}
        Equal(4,InfectionParticles(heavy.Room).Length); // Doubled from two particles per Heavy burst.
        Equal(0,InfectionParticles(light.Room).Length);
        Equal(4,InfectionParticles(heavy.Room).Select(p=>p.pos).Distinct().Count());
        for(int i=5;i<40;i++){le.Update(false);he.Update(false);}
        Equal(4,InfectionParticles(light.Room).Length); Equal(32,InfectionParticles(heavy.Room).Length);
        var lp=InfectionParticles(light.Room)[0];var hp=InfectionParticles(heavy.Room)[0];
        var lv=View(lp,light.Room);var hv=View(hp,heavy.Room);
        lp.DrawSprites(lv.Item1,lv.Item2,1,Vector2.zero);hp.DrawSprites(hv.Item1,hv.Item2,1,Vector2.zero);
        Near(4,lv.Item1.sprites[0].width);Near(8,hv.Item1.sprites[0].width);
        Equal("Futile_White",lv.Item1.sprites[0].element.name);Equal("Circle20",hv.Item1.sprites[0].element.name);
        foreach(var sprite in new[]{lv.Item1.sprites[0],hv.Item1.sprites[0]}) {
            Near(1,sprite.color.r);Near(.38,sprite.color.g);Near(.05,sprite.color.b);
        }
        True(InfectionParticles(heavy.Room).Any(p=>p.pos.x>180),"heavy particles must also emit from the second body chunk");
        // Pause must not emit or advance existing particle motion/lifetime.
        Set(heavy.Room.game,"paused",true);int count=InfectionParticles(heavy.Room).Length;var before=hp.pos;
        for(int i=0;i<80;i++){he.Update(false);hp.Update(false);}
        Equal(count,InfectionParticles(heavy.Room).Length);Near(before.x,hp.pos.x);Near(before.y,hp.pos.y);
        False(hp.slatedForDeletetion);Set(heavy.Room.game,"paused",false);
        for(int i=0;i<31;i++)hp.Update(false);
        True(hp.slatedForDeletetion,"particles must expire within their fixed lifetime");
        var deadParticle=InfectionParticles(heavy.Room)[0];b.Die();he.Update(false);deadParticle.Update(false);
        True(he.slatedForDeletetion && deadParticle.slatedForDeletetion,"death must stop the emitter and its particles");
        var roomChanged=InfectionParticles(light.Room)[0];a.room=NewRoom();roomChanged.Update(false);le.Update(false);
        True(roomChanged.slatedForDeletetion && le.slatedForDeletetion,"room transitions must clean both particles and emitter");
    }

    private static void InfectionParticlePreviewNative()
    {
        Directory.CreateDirectory("artifacts");
        using(var bmp=new Bitmap(600,200))using(var g=System.Drawing.Graphics.FromImage(bmp)) {
            g.Clear(System.Drawing.Color.FromArgb(24,28,32));
            for(int panel=0;panel<2;panel++) {
                var f=new Fixture();var c=Creature(f.Room,160,100);var emitter=InfectionEmitter(f,c);if(panel==1)f.SkillHit(c);
                // Actual production simulation and sprite draws, not a gameplay screenshot.
                for(int tick=0;tick<40;tick++) {
                    foreach(var p in InfectionParticles(f.Room))p.Update(false);
                    emitter.Update(false);
                }
                g.DrawString(panel==0?"LIGHT / 4px":"HEAVY / 8px",SystemFonts.DefaultFont,Brushes.White,panel*300+16,16);
                foreach(var p in InfectionParticles(f.Room)) {
                    var view=View(p,f.Room);p.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);var s=view.Item1.sprites[0];
                    using(var brush=new SolidBrush(System.Drawing.Color.FromArgb((int)(s.alpha*255),255,97,13))) {
                        var bounds=new RectangleF(panel*300+150+(s.x-160)*3-s.width*1.5f,120-(s.y-100)*3-s.height*1.5f,s.width*3,s.height*3);
                        if(s.element.name=="Circle20")g.FillEllipse(brush,bounds);else g.FillRectangle(brush,bounds);
                    }
                }
            }
            bmp.Save(Path.Combine("artifacts","infection-particles-preview.png"));
        }
    }
}