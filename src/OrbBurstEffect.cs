using System;
using UnityEngine;

namespace TheRadiance;

// A single tracked cosmetic owns the whole cloud; particles never become physics/damage objects.
internal sealed class OrbBurstEffect : CosmeticSprite
{
    private const int ParticleCount=48, Lifetime=24;
    private const float Drag=.87f;
    private static readonly System.Random random=new();
    private readonly Player owner;
    private readonly Particle[] particles=new Particle[ParticleCount];
    private readonly float radius;
    private int age;
    private float presentedAge;

    private struct Particle
    {
        internal Vector2 Start,Travel;
        internal Color Color;
        internal float Size,Rotation,Spin;
        internal int Life;
    }

    internal OrbBurstEffect(Player owner,Vector2 origin,float maxRadius)
    {
        this.owner=owner;radius=maxRadius;pos=lastPos=origin;
        float orientation=(float)(random.NextDouble()*Math.PI*2);
        for(int i=0;i<ParticleCount;i++)
        {
            bool core=i%3==0;
            float angle=orientation+(i+Next()*.8f)*Mathf.PI*2/ParticleCount;
            float startAngle=Next()*Mathf.PI*2;
            float startRadius=radius*.04f*(float)Math.Sqrt(Next());
            // Stratified core reaches guarantee a few central sparks instead of a hollow dotted ring.
            float radial=core?((i/3*7%16)+Next())/16f:Next();
            float reach=radius*(core?.02f+.30f*radial*radial:.18f+.64f*(float)Math.Sqrt(radial));
            particles[i]=new Particle
            {
                Start=new Vector2(Mathf.Cos(startAngle),Mathf.Sin(startAngle))*startRadius,
                Travel=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*reach,
                Color=core?new Color(1f,.95f,.7f):new Color(1f,Mathf.Lerp(.68f,.8f,Next()),Mathf.Lerp(.1f,.26f,Next())),
                Size=core?Mathf.Lerp(2f,3f,Next()):Mathf.Lerp(1.25f,2.45f,Next()),
                Rotation=Next()*90f,Spin=i%2==0?2f:-2f,Life=Lifetime-i%8
            };
        }
    }

    private static float Next()=>(float)random.NextDouble();

    public override void Update(bool eu)
    {
        if(owner.dead||owner.room!=room||owner.inShortcut||owner.enteringShortCut.HasValue){Destroy();return;}
        if(SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused))return;
        if(++age>=Lifetime)Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser,RoomCamera camera)
    {
        leaser.sprites=new FSprite[ParticleCount];
        for(int i=0;i<ParticleCount;i++)
            leaser.sprites[i]=new FSprite("Futile_White"){color=particles[i].Color,anchorX=.5f,anchorY=.5f};
        AddToContainer(leaser,camera,null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser,RoomCamera camera,FContainer container)
        =>base.AddToContainer(leaser,camera,container??camera.ReturnFContainer("GrabShaders"));

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser,RoomCamera camera,float timeStacker,Vector2 camPos)
    {
        base.DrawSprites(leaser,camera,timeStacker,camPos);
        if(slatedForDeletetion||room!=camera.room)return;
        bool paused=SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused);
        // Latch the fractional pose on pause; a second camera or lower resume interpolation cannot rewind it.
        if(!paused)presentedAge=Mathf.Max(presentedAge,Mathf.Clamp(age+timeStacker,0f,Lifetime));
        float expansion=(1f-Mathf.Pow(Drag,presentedAge))/(1f-Mathf.Pow(Drag,Lifetime));
        Vector2 center=pos-camPos;
        Vector2 settling=Vector2.down*(radius*.00014f*presentedAge*presentedAge);
        for(int i=0;i<ParticleCount;i++)
        {
            Particle p=particles[i];FSprite sprite=leaser.sprites[i];
            float progress=Mathf.Clamp01(presentedAge/p.Life),alpha=1f-progress*progress;
            sprite.SetPosition(center+p.Start+p.Travel*expansion+settling);
            sprite.width=sprite.height=p.Size*(.7f+.3f*alpha);
            sprite.rotation=p.Rotation+p.Spin*presentedAge;
            sprite.alpha=alpha;
        }
    }
}
