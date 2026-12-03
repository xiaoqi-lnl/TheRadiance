using System;
using System.Collections.Generic;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal static class SkillEffectMath
{
    internal static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 segment=end-start;
        float denominator=segment.sqrMagnitude;
        float t=denominator<1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(point-start,segment)/denominator);
        return Vector2.Distance(point,start+segment*t);
    }
    internal static bool Eligible(Creature creature, Player owner) => FlyingSword.IsTarget(creature,owner);
    internal static void Hit(Creature creature, BodyChunk chunk, Player owner, Vector2 direction,
        float damage, Creature.DamageType type, PlagueSystem plague, Vector2? momentum=null)
    {
        if (creature==null || chunk==null || owner==null || owner.dead || !Eligible(creature,owner)) return;
        plague.ExplicitSkillHit(creature,owner);
        creature.SetKillTag(owner.abstractCreature);
        creature.Violence(owner.mainBodyChunk, momentum, chunk, null, type, damage, 0f);
    }
}

internal sealed class SkillWarning : CosmeticSprite
{
    private readonly Player owner; private readonly SkillIntent kind; private readonly List<Vector2> anchors; private readonly int laneCount;
    private double age;
    internal SkillWarning(Player owner,SkillIntent kind,int maxAnchors,float spacing,int laneCount)
    {this.owner=owner;this.kind=kind;this.laneCount=Math.Max(1,laneCount);anchors=kind==SkillIntent.GroundSpikes?GroundSpikesEffect.GetAnchors(owner.room,maxAnchors,spacing):new List<Vector2>();pos=lastPos=owner.mainBodyChunk.pos;}
    public override void Update(bool eu)
    {
        if(owner.dead||owner.room!=room||owner.inShortcut||owner.enteringShortCut.HasValue){Destroy();return;}
        if(SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused))return;
        age+=1d/40d;lastPos=pos;pos=owner.mainBodyChunk.pos;
    }
    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser,RoomCamera camera)
    {
        int count=kind==SkillIntent.GroundSpikes?anchors.Count:laneCount;
        leaser.sprites=new FSprite[count];for(int i=0;i<count;i++)leaser.sprites[i]=new FSprite("Futile_White"){color=new Color(1f,.78f,.22f)};AddToContainer(leaser,camera,null);
    }
    public override void DrawSprites(RoomCamera.SpriteLeaser leaser,RoomCamera camera,float timeStacker,Vector2 camPos)
    {
        base.DrawSprites(leaser,camera,timeStacker,camPos);if(slatedForDeletetion||room!=camera.room)return;
        float alpha=.25f+.4f*(float)(Math.Sin(age*60)*.5+.5f);
        if(kind==SkillIntent.GroundSpikes)
        {
            for(int i=0;i<anchors.Count;i++){Vector2 p=anchors[i]-camPos;FSprite marker=leaser.sprites[i];marker.SetPosition(p+Vector2.up*3);marker.width=7;marker.height=12;marker.alpha=alpha;}
        }
        else
        {
            for(int i=0;i<laneCount;i++){float x=room.PixelWidth*(i+.5f)/laneCount-camPos.x;FSprite marker=leaser.sprites[i];marker.SetPosition(new Vector2(x,room.PixelHeight-24-camPos.y));marker.width=8;marker.height=24;marker.alpha=alpha;}
        }
    }
}
internal sealed class HomingOrb : CosmeticSprite
{
    private readonly Player owner; private readonly PlagueSystem plague; private readonly Action<UpdatableAndDeletable> track; private readonly FAtlasElement artwork; private readonly OrbArtworkClock artworkClock=new(); private readonly float damage,explosionRadius,speed; private readonly int lifetimeTicks; private readonly HashSet<AbstractCreature> hit=new(); private Creature target; private int age; private bool exploded;
    internal HomingOrb(Player owner,Creature target,float damage,float explosionRadius,float speed,double lifetimeSeconds,PlagueSystem plague,Action<UpdatableAndDeletable> track=null):this(owner,target,damage,explosionRadius,speed,lifetimeSeconds,plague,track,null){}
    internal HomingOrb(Player owner,Creature target,float damage,float explosionRadius,float speed,double lifetimeSeconds,PlagueSystem plague,Action<UpdatableAndDeletable> track,FAtlasElement artwork){this.owner=owner;this.artwork=artwork;this.target=target;this.damage=damage;this.explosionRadius=explosionRadius;this.speed=speed;this.lifetimeTicks=Math.Max(1,Mathf.RoundToInt((float)lifetimeSeconds*40f));this.plague=plague;this.track=track;pos=lastPos=Plugin.FaceLaserHeadOrigin(owner,(target.mainBodyChunk.pos-owner.mainBodyChunk.pos).normalized);vel=(target.mainBodyChunk.pos-pos).normalized*speed;if(vel.sqrMagnitude<0.01f)vel=Vector2.up*speed;}
    public override void Update(bool eu)
    {
        if(owner.dead||owner.room!=room||owner.inShortcut||owner.enteringShortCut.HasValue){Destroy();return;}if(SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused))return;
        if(++age>lifetimeTicks){Destroy();return;} if(!SkillEffectMath.Eligible(target,owner))target=NearestTarget();
        if(target!=null){Vector2 aim=target.mainBodyChunk.pos-pos;if(aim.sqrMagnitude>1)vel=Vector2.Lerp(vel,aim.normalized*speed,.16f);if(vel.sqrMagnitude>1)vel=vel.normalized*speed;}
        lastPos=pos;pos+=vel;
        Vector2? wall=SharedPhysics.ExactTerrainRayTracePos(room,lastPos,pos);
        if(wall.HasValue){pos=wall.Value;Explode();return;}
        if(pos.x<0||pos.y<0||pos.x>room.PixelWidth||pos.y>room.PixelHeight){Destroy();return;}
        foreach(AbstractCreature abs in room.abstractRoom.creatures){Creature c=abs.realizedCreature;if(!SkillEffectMath.Eligible(c,owner))continue;foreach(BodyChunk chunk in c.bodyChunks)if(SkillEffectMath.DistanceToSegment(chunk.pos,lastPos,pos)<=chunk.rad+5){pos=chunk.pos;Explode();return;}}
    }
    private Creature NearestTarget(){Creature best=null;float d=800*800;foreach(AbstractCreature abs in room.abstractRoom.creatures){Creature c=abs.realizedCreature;if(!SkillEffectMath.Eligible(c,owner))continue;float n=(c.mainBodyChunk.pos-pos).sqrMagnitude;if(n<d){d=n;best=c;}}return best;}
    private void Explode()
    {
        if(exploded){Destroy();return;}
        exploded=true;
        float radiusSquared=explosionRadius*explosionRadius;
        foreach(AbstractCreature abs in room.abstractRoom.creatures)
        {
            Creature creature=abs.realizedCreature;
            if(!SkillEffectMath.Eligible(creature,owner)||hit.Contains(abs))continue;
            BodyChunk selected=null;float selectedDistance=radiusSquared;
            foreach(BodyChunk chunk in creature.bodyChunks)
            {
                float distance=(chunk.pos-pos).sqrMagnitude;
                if(distance>radiusSquared||(selected!=null&&distance>=selectedDistance)||!FlyingSword.ClearPath(room,pos,chunk.pos))continue;
                selected=chunk;selectedDistance=distance;
            }
            if(selected==null)continue;
            hit.Add(abs);
            Vector2 direction=(selected.pos-pos).normalized;
            SkillEffectMath.Hit(creature,selected,owner,direction,damage,Creature.DamageType.Explosion,plague,direction*4f);
        }
        var burst=new OrbBurstEffect(owner,pos,explosionRadius);room.AddObject(burst);track?.Invoke(burst);
        SkillAudio.Play(SkillSoundEvent.OrbExplosion, room, pos);
        Destroy();
    }
    public override void InitiateSprites(RoomCamera.SpriteLeaser l,RoomCamera c)
    {
        var main=new FSprite(artwork?.name??"Futile_White")
        {color=artwork==null?new Color(1f,.76f,.2f):Color.white,anchorX=.5f,anchorY=.5f};
        if(artwork==null)
        {
            var halo=new FSprite("Futile_White")
            {shader=c.game.rainWorld.Shaders["FlatLight"],color=PlagueEyes.Orange,alpha=.5f,anchorX=.5f,anchorY=.5f};
            l.sprites=new[]{main,halo};
        }
        else l.sprites=new[]{main};
        AddToContainer(l,c,null);
    }
    public override void AddToContainer(RoomCamera.SpriteLeaser leaser,RoomCamera camera,FContainer container)
    {
        // Custom PNGs use the foreground so LevelColor's shadow GrabPass cannot
        // turn their transparent edge pixels into a dark silhouette. Keep the
        // procedural orb on CosmeticSprite's original Midground path.
        bool foregroundArtwork=artwork!=null&&container==null;
        base.AddToContainer(leaser,camera,container??(foregroundArtwork?camera.ReturnFContainer("Foreground"):null));
        if(foregroundArtwork)
            foreach(FSprite sprite in leaser.sprites) sprite.MoveInFrontOfOtherNode(camera.levelGraphic);
    }
    public override void DrawSprites(RoomCamera.SpriteLeaser l,RoomCamera c,float ts,Vector2 cam)
    {
        base.DrawSprites(l,c,ts,cam);if(slatedForDeletetion||room!=c.room)return;
        Vector2 p=Vector2.Lerp(lastPos,pos,ts)-cam;
        FSprite orb;
        if(artwork==null)
        {
            orb=l.sprites[0];
            orb.SetPosition(p);orb.width=orb.height=12f;
            var halo=l.sprites[1];halo.SetPosition(p);halo.width=halo.height=26f;
        }
        else
        {
            orb=l.sprites[0];
            orb.SetPosition(p);
            OrbArtworkSize size=OrbArtworkPresentation.Fit(artwork.sourceSize.x,artwork.sourceSize.y);
            orb.width=size.Width;orb.height=size.Height;
            bool paused=room.game!=null&&SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused);
            orb.rotation=artworkClock.DrawDegrees(age,ts,paused);
        }
    }
}

internal sealed class OrbBurstEffect : CosmeticSprite
{
    private const int Segments=32, Lifetime=8;
    private readonly Player owner; private readonly float maxRadius; private int age;
    internal OrbBurstEffect(Player owner,Vector2 origin,float maxRadius){this.owner=owner;this.maxRadius=maxRadius;pos=lastPos=origin;}
    public override void Update(bool eu){if(owner.dead||owner.room!=room||owner.inShortcut||owner.enteringShortCut.HasValue){Destroy();return;}if(SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused))return;if(++age>=Lifetime)Destroy();}
    public override void InitiateSprites(RoomCamera.SpriteLeaser l,RoomCamera c)
    {var triangles=new TriangleMesh.Triangle[Segments*2];for(int i=0;i<Segments;i++){int a=i*2,b=(i+1)%Segments*2;triangles[a]=new TriangleMesh.Triangle(a,a+1,b);triangles[a+1]=new TriangleMesh.Triangle(a+1,b+1,b);}l.sprites=new FSprite[]{new PlagueRingRender.Mesh(triangles,c.game.rainWorld.Shaders["Background"]){color=new Color(1f,.72f,.2f)},new FSprite("Futile_White"){color=Color.white}};AddToContainer(l,c,null);}
    public override void DrawSprites(RoomCamera.SpriteLeaser l,RoomCamera c,float ts,Vector2 cam)
    {base.DrawSprites(l,c,ts,cam);if(slatedForDeletetion||room!=c.room)return;float t=Mathf.Clamp01((age+ts)/Lifetime),radius=Mathf.Lerp(8f,maxRadius,t),width=Mathf.Lerp(5f,1f,t),alpha=1f-t;Vector2 center=pos-cam;TriangleMesh mesh=(TriangleMesh)l.sprites[0];l.sprites[0].alpha=alpha;for(int i=0;i<Segments;i++){float angle=i*Mathf.PI*2f/Segments;Vector2 d=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));mesh.MoveVertice(i*2,center+d*(radius-width));mesh.MoveVertice(i*2+1,center+d*radius);}l.sprites[1].SetPosition(center);l.sprites[1].width=l.sprites[1].height=Mathf.Lerp(10f,24f,t);l.sprites[1].alpha=alpha;}
}

internal sealed class GroundSpikesEffect : CosmeticSprite
{
    private readonly Player owner; private readonly PlagueSystem plague; private readonly FAtlasElement artwork; private readonly float damage,spikeHeight; private readonly int activeTicks; private readonly List<Vector2> anchors; private readonly HashSet<AbstractCreature> hit=new(); private int age;
    internal GroundSpikesEffect(Player owner,float damage,int cap,float spacing,float spikeHeight,int activeTicks,PlagueSystem plague):this(owner,damage,cap,spacing,spikeHeight,activeTicks,plague,null){}
    internal GroundSpikesEffect(Player owner,float damage,int cap,float spacing,float spikeHeight,int activeTicks,PlagueSystem plague,FAtlasElement artwork)
    {this.owner=owner;this.artwork=artwork;this.damage=damage;this.spikeHeight=spikeHeight;this.activeTicks=Math.Max(1,activeTicks);this.plague=plague;anchors=FindAnchors(owner.room,cap,spacing);pos=lastPos=owner.mainBodyChunk.pos;}
    internal static bool HasAnchors(Room room,int cap,float spacing) => room != null && FindAnchors(room,cap,spacing).Count > 0;
    internal static List<Vector2> GetAnchors(Room room,int cap,float spacing) => FindAnchors(room,cap,spacing);
      internal bool HasAnyAnchor => anchors.Count>0;
    private static List<Vector2> FindAnchors(Room room,int cap,float spacing)
    {
        var all=new List<Vector2>();
        for(int x=0;x<room.TileWidth;x++) for(int y=0;y<room.TileHeight-1;y++)
        {
            Room.Tile below=room.GetTile(x,y),above=room.GetTile(x,y+1);
            bool support=below.Terrain==Room.Tile.TerrainType.Solid||below.Terrain==Room.Tile.TerrainType.Floor;
            if(support&&above.Terrain!=Room.Tile.TerrainType.Solid&&above.Terrain!=Room.Tile.TerrainType.Floor)
                all.Add(new Vector2(x*20+10,y*20+10));
        }
        all.Sort((a,b)=>a.x!=b.x?a.x.CompareTo(b.x):a.y.CompareTo(b.y));
        var separated=new List<Vector2>();float min2=spacing*spacing;
        foreach(Vector2 point in all){bool valid=true;foreach(Vector2 prior in separated)if((point-prior).sqrMagnitude<min2){valid=false;break;}if(valid)separated.Add(point);}
        if(separated.Count<=cap)return separated;
        var sampled=new List<Vector2>();
        for(int i=0;i<cap;i++)sampled.Add(separated[(int)Math.Round(i*(separated.Count-1)/(double)Math.Max(1,cap-1))]);
        return sampled;
    }
    public override void Update(bool eu)
    {
        if(owner.dead||owner.room!=room||owner.inShortcut||owner.enteringShortCut.HasValue){Destroy();return;}
        if(SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused))return;
        age++;float height=spikeHeight*Mathf.Clamp01(age/(float)activeTicks);
        foreach(AbstractCreature abs in room.abstractRoom.creatures)
        {
            Creature creature=abs.realizedCreature;if(!SkillEffectMath.Eligible(creature,owner)||hit.Contains(abs))continue;
            foreach(BodyChunk chunk in creature.bodyChunks)
            {
                foreach(Vector2 anchor in anchors)
                {
                    float top=VisibleTop(anchor,height);
                    if(chunk.pos.y<anchor.y||chunk.pos.y>top||Mathf.Abs(chunk.pos.x-anchor.x)>chunk.rad+3.5f)continue;
                    hit.Add(abs);SkillEffectMath.Hit(creature,chunk,owner,Vector2.up,damage,Creature.DamageType.Stab,plague);break;
                }
                if(hit.Contains(abs))break;
            }
        }
        if(age>=activeTicks)Destroy();
    }
    private float VisibleTop(Vector2 anchor,float height)
    {float top=anchor.y+height;for(float y=anchor.y+10;y<top;y+=10)if(room.GetTile(new Vector2(anchor.x,y)).Solid)return y-4;return top;}
      public override void InitiateSprites(RoomCamera.SpriteLeaser l,RoomCamera c){var triangles=new TriangleMesh.Triangle[anchors.Count];for(int i=0;i<anchors.Count;i++)triangles[i]=new TriangleMesh.Triangle(i*3,i*3+1,i*3+2);var mesh=new TriangleMesh(artwork?.name??"Futile_White",triangles,false,false){color=artwork==null?new Color(1f,.84f,.34f):Color.white};if(artwork!=null)for(int i=0;i<anchors.Count;i++){mesh.UVvertices[i*3]=artwork.uvBottomLeft;mesh.UVvertices[i*3+1]=artwork.uvBottomRight;mesh.UVvertices[i*3+2]=(artwork.uvTopLeft+artwork.uvTopRight)*.5f;}l.sprites=new FSprite[]{mesh};AddToContainer(l,c,null);}
    public override void DrawSprites(RoomCamera.SpriteLeaser l,RoomCamera c,float ts,Vector2 cam)
      {base.DrawSprites(l,c,ts,cam);if(slatedForDeletetion||room!=c.room)return;float height=spikeHeight*Mathf.Clamp01((age+ts)/activeTicks);var mesh=(TriangleMesh)l.sprites[0];for(int i=0;i<anchors.Count;i++){Vector2 a=anchors[i]-cam;float top=VisibleTop(anchors[i],height)-cam.y;mesh.MoveVertice(i*3,a+Vector2.left*4);mesh.MoveVertice(i*3+1,a+Vector2.right*4);mesh.MoveVertice(i*3+2,new Vector2(a.x,top));}}
}
internal sealed class SwordRainEffect : CosmeticSprite
{
    private readonly Player owner;private readonly PlagueSystem plague;private readonly FAtlasElement artwork;private readonly float damage,laneWidth;private readonly int travelTicks;private readonly HashSet<AbstractCreature> hit=new();private readonly float[] lanes;private readonly bool rotateRainArt;private int age;
    internal SwordRainEffect(Player owner,float damage,int laneCount,float laneWidth,double travelSeconds,PlagueSystem plague):this(owner,damage,laneCount,laneWidth,travelSeconds,plague,null){}
    internal SwordRainEffect(Player owner,float damage,int laneCount,float laneWidth,double travelSeconds,PlagueSystem plague,FAtlasElement artwork):this(owner,damage,laneCount,laneWidth,travelSeconds,plague,artwork,false){}
    internal SwordRainEffect(Player owner,float damage,int laneCount,float laneWidth,double travelSeconds,PlagueSystem plague,FAtlasElement artwork,bool rotateRainArt){this.owner=owner;this.artwork=artwork;this.rotateRainArt=rotateRainArt;this.damage=damage;this.laneWidth=laneWidth;this.travelTicks=Math.Max(1,Mathf.RoundToInt((float)travelSeconds*40f));this.plague=plague;lanes=new float[Math.Max(1,laneCount)];for(int i=0;i<lanes.Length;i++)lanes[i]=roomWidth(owner.room)*(i+.5f)/lanes.Length;pos=lastPos=Vector2.zero;}
    private static float roomWidth(Room room)=>room.PixelWidth;
    internal static int LaneCountForRoom(Room room,float laneSpacing,int maxLanes,int manualLanes)
    {if(room==null)return 1;int cap=Math.Max(1,maxLanes);if(laneSpacing<=0)return Mathf.Clamp(manualLanes,1,cap);return Mathf.Clamp(Mathf.CeilToInt(room.PixelWidth/laneSpacing),1,cap);}
    public override void Update(bool eu)
    {if(owner.dead||owner.room!=room||owner.inShortcut||owner.enteringShortCut.HasValue){Destroy();return;}if(SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused))return;float old=room.PixelHeight*(1f-age/(float)travelTicks);age++;float now=room.PixelHeight*(1f-age/(float)travelTicks);foreach(AbstractCreature abs in room.abstractRoom.creatures){Creature c=abs.realizedCreature;if(!SkillEffectMath.Eligible(c,owner)||hit.Contains(abs))continue;foreach(BodyChunk chunk in c.bodyChunks)if(chunk.pos.y+chunk.rad>=now&&chunk.pos.y-chunk.rad<=old&&NearLane(chunk.pos.x,chunk.rad)){hit.Add(abs);SkillEffectMath.Hit(c,chunk,owner,Vector2.down,damage,Creature.DamageType.Stab,plague);break;}}if(age>=travelTicks)Destroy();}
    private bool NearLane(float x,float radius){foreach(float lane in lanes)if(Mathf.Abs(x-lane)<=radius+laneWidth*0.5f)return true;return false;}
    public override void InitiateSprites(RoomCamera.SpriteLeaser l,RoomCamera c)
    {
        if(artwork!=null)
        {
            var triangles=new TriangleMesh.Triangle[lanes.Length*2];for(int i=0;i<lanes.Length;i++){int v=i*4,t=i*2;triangles[t]=new TriangleMesh.Triangle(v,v+1,v+2);triangles[t+1]=new TriangleMesh.Triangle(v,v+2,v+3);}var mesh=new TriangleMesh(artwork.name,triangles,false,false){color=Color.white};
            Vector2 tl=artwork.uvTopLeft,tr=artwork.uvTopRight,br=artwork.uvBottomRight,bl=artwork.uvBottomLeft;Vector2 uv0=rotateRainArt?br:tl,uv1=rotateRainArt?bl:tr,uv2=rotateRainArt?tl:br,uv3=rotateRainArt?tr:bl;
            for(int i=0;i<lanes.Length;i++){int v=i*4;mesh.UVvertices[v]=uv0;mesh.UVvertices[v+1]=uv1;mesh.UVvertices[v+2]=uv2;mesh.UVvertices[v+3]=uv3;}
            l.sprites=new FSprite[]{mesh};
        }
        else
        {
            var triangles=new TriangleMesh.Triangle[lanes.Length*3];for(int i=0;i<lanes.Length;i++){int v=i*5,t=i*3;triangles[t]=new TriangleMesh.Triangle(v,v+1,v+2);triangles[t+1]=new TriangleMesh.Triangle(v,v+2,v+3);triangles[t+2]=new TriangleMesh.Triangle(v,v+3,v+4);}l.sprites=new FSprite[]{new TriangleMesh("Futile_White",triangles,false,false){color=new Color(1f,.9f,.58f)}};
        }
        AddToContainer(l,c,null);
    }
    public override void DrawSprites(RoomCamera.SpriteLeaser l,RoomCamera c,float ts,Vector2 cam)
    {
        base.DrawSprites(l,c,ts,cam);
        if(slatedForDeletetion||room!=c.room)return;
        bool paused=room.game==null||SwordMath.IsSimulationPaused(room.game.pauseMenu!=null,room.game.pauseUpdate,room.game.GamePaused);
        float progress=paused?age:Math.Max(0,age-1+Mathf.Clamp01(ts));
        float y=room.PixelHeight*(1f-progress/travelTicks)-cam.y;var mesh=(TriangleMesh)l.sprites[0];
        if(artwork!=null)
        {
            float half=laneWidth*.5f,visualHeight=laneWidth*artwork.sourceSize.y/artwork.sourceSize.x;
            for(int i=0;i<lanes.Length;i++){int v=i*4;float x=lanes[i]-cam.x;mesh.MoveVertice(v,new Vector2(x-half,y+visualHeight*.5f));mesh.MoveVertice(v+1,new Vector2(x+half,y+visualHeight*.5f));mesh.MoveVertice(v+2,new Vector2(x+half,y-visualHeight*.5f));mesh.MoveVertice(v+3,new Vector2(x-half,y-visualHeight*.5f));}
        }
        else
        {
            float half=laneWidth*.5f,point=Mathf.Min(12f,40f);
            for(int i=0;i<lanes.Length;i++){int v=i*5;float x=lanes[i]-cam.x;mesh.MoveVertice(v,new Vector2(x-half,y+40));mesh.MoveVertice(v+1,new Vector2(x+half,y+40));mesh.MoveVertice(v+2,new Vector2(x+half,y-40+point));mesh.MoveVertice(v+3,new Vector2(x,y-40));mesh.MoveVertice(v+4,new Vector2(x-half,y-40+point));}
        }
    }
}
