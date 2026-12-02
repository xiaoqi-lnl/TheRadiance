using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Linq;
using UnityEngine;
using Color = UnityEngine.Color;

// Runs actual production range/lifecycle handlers and Futile mesh drawing, outside Unity.
// An in-memory white atlas entry replaces texture loading; sprites/containers/meshes are native.
internal static class Program
{
    private static readonly Assembly Plugin = typeof(TheRadiance.Plugin).Assembly;
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int Main(string[] args)
    {
        InitAtlas();
        var cases = new (string, Action)[] {
            ("Infection range includes the boundary even in an all-solid room", () => {
                var f = new Fixture(); var target = Creature(f.Room, 185, 100);
                True(InRange(target, f.Room, f.Owner.abstractCreature, new Vector2(100,100), 85));
                False(InRange(Creature(f.Room,185.01f,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
            }),
            ("Death range uses its configured radius and does not require a clear path", () => {
                var f = new Fixture();
                True(InRange(Creature(f.Room,220,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),120));
                False(InRange(Creature(f.Room,220.01f,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),120));
                False(InRange(Creature(f.Room,200,100),f.Room,f.Owner.abstractCreature,new Vector2(100,100),90));
            }),
            ("Meditation infects through a solid wall without knockback or stun", () => {
                var f=new Fixture(); var target=Creature(f.Room,160,100);
                f.Room.abstractRoom.creatures.Add(target.abstractCreature);
                f.Tick(true);
                True(f.Hosts.Contains(target.abstractCreature),"Wall blocked meditation infection");
                Near(0,target.mainBodyChunk.vel.sqrMagnitude); Equal(0,target.stun);
            }),
            ("Actual meditation infection snapshots neutral eligibility for repeated sword hits", () => {
                var f = new Fixture(); ClearTiles(f.Room);
                var target=Creature(f.Room,160,100); f.Room.abstractRoom.creatures.Add(target.abstractCreature);
                f.Tick(true);
                True(f.Hosts.Contains(target.abstractCreature));
                object host=f.Hosts[target.abstractCreature];
                True((bool)host.GetType().GetField("OriginallyAttackable",Hidden).GetValue(host));
                f.InstallSwordCallbacks();
                True(SwordTarget(target,f.Owner));
                True(SwordTarget(target,f.Owner));
                Equal(1,HitTarget(f.Owner,target));
                True(SwordTarget(target,f.Owner));
                Equal(2,HitTarget(f.Owner,target));
            }),
            ("Actual infection snapshots hostile targets while retaining friendTracker and SocialMemory protection", () => {
                var f = new Fixture(); ClearTiles(f.Room);
                var hostile=Creature(f.Room,140,100); SetHostile(hostile,f.Owner); f.Room.abstractRoom.creatures.Add(hostile.abstractCreature);
                var pet=Creature(f.Room,150,100); SetRecognizedFriend(pet,f.Owner); f.Room.abstractRoom.creatures.Add(pet.abstractCreature);
                var memoryPet=Creature(f.Room,170,100); SetSocialFriend(memoryPet,f.Owner,0.8f,0.8f); f.Room.abstractRoom.creatures.Add(memoryPet.abstractCreature);
                f.Tick(true);
                True(f.Hosts.Contains(hostile.abstractCreature)); True(f.Hosts.Contains(pet.abstractCreature)); True(f.Hosts.Contains(memoryPet.abstractCreature));
                True(OriginallyAttackable(f.Hosts[hostile.abstractCreature]));
                False(OriginallyAttackable(f.Hosts[pet.abstractCreature]));
                False(OriginallyAttackable(f.Hosts[memoryPet.abstractCreature]));
                f.InstallSwordCallbacks();
                True(SwordTarget(hostile,f.Owner));
                False(SwordTarget(pet,f.Owner));
                False(SwordTarget(memoryPet,f.Owner));
                SetRecognizedFriend(hostile,f.Owner);
                False(SwordTarget(hostile,f.Owner)); // Current protection cannot be overridden by stale true snapshot.
            }),
            ("FindTarget chooses nearest neutral and rejects wall, range, ripple and weapon-ineligible targets", () => {
                var f=new Fixture(); ClearTiles(f.Room);
                var farHostile=Creature(f.Room,300,100); SetHostile(farHostile,f.Owner);
                var nearestNeutral=Creature(f.Room,180,100);
                f.Room.abstractRoom.creatures.Add(farHostile.abstractCreature); f.Room.abstractRoom.creatures.Add(nearestNeutral.abstractCreature);
                True(ReferenceEquals(nearestNeutral,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
                SetRipple(farHostile,1); SetCanBeHit(nearestNeutral,false);
                False(ReferenceEquals(farHostile,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
                var tooFar=Creature(f.Room,901,100); f.Room.abstractRoom.creatures.Add(tooFar.abstractCreature);
                False(ReferenceEquals(tooFar,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
                SetCanBeHit(nearestNeutral,true); SetRipple(nearestNeutral,0);
                FillVerticalWall(f.Room,7);
                False(ReferenceEquals(nearestNeutral,FindTarget(f.Room,f.Owner,new Vector2(100,100))));
            }),
            ("Unobstructed meditation still repels and stuns infected targets", () => {
                var f=new Fixture(); var target=Creature(f.Room,160,100);
                for(int x=0;x<30;x++)for(int y=0;y<30;y++)f.Room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Air;
                f.Room.abstractRoom.creatures.Add(target.abstractCreature); f.Tick(true);
                True(f.Hosts.Contains(target.abstractCreature)); Near(4,target.mainBodyChunk.vel.x); Equal(8,target.stun);
            }),
            ("Players dead targets other rooms and other layers remain excluded", () => {
                var f = new Fixture(); var target = Creature(f.Room,110,100);
                target.abstractCreature.rippleLayer=1; False(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                target.abstractCreature.rippleBothSides=true; True(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                target.room=NewRoom(); False(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                False(InRange(f.Owner,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
                target=Creature(f.Room,110,100); target.Die(); False(InRange(target,f.Room,f.Owner.abstractCreature,new Vector2(100,100),85));
            }),
            ("Meditation ring is opaque hollow and exactly radius 85", () => {
                var f = new Fixture(); var ring=NewAura(f.Owner); var view=View(ring,f.Room);
                ring.DrawSprites(view.Item1,view.Item2,1,new Vector2(20,30));
                CheckMesh(view.Item1, new Vector2(80,70),85,1);
                Preview(view.Item1,"meditation-ring.png",new Vector2(80,70));
            }),
            ("Death ring is fixed radius and 60 percent transparent throughout its lifetime", () => {
                var f = new Fixture(); var ring=NewBurst(new Vector2(100,100),120); ring.room=f.Room;
                var view=View(ring,f.Room);
                for(int i=0;i<22;i++) {
                    ring.DrawSprites(view.Item1,view.Item2,1,Vector2.zero);
                    CheckMesh(view.Item1,new Vector2(100,100),120,0.4f);
                    True(!ring.slatedForDeletetion);
                    if(i==0) Preview(view.Item1,"death-ring.png",new Vector2(100,100));
                    ring.Update(false);
                }
                True(ring.slatedForDeletetion);
            }),
            ("Meditation lifecycle avoids duplicate rings and clears on stop and room change", () => {
                var f=new Fixture(); f.Tick(true); f.Tick(true);
                var rings=Rings(f.Room); Equal(1,rings.Count);
                var first=rings[0]; f.Tick(false); True(first.slatedForDeletetion);
                f.Tick(true); var second=Rings(f.Room)[0];
                f.Owner.room=NewRoom(); f.Tick(true); True(second.slatedForDeletetion); Equal(1,Rings(f.Owner.room).Count);
            }),
            ("A following ring moves with the infection center and dies with its player", () => {
                var f=new Fixture(); var ring=NewAura(f.Owner); ring.room=f.Room;
                f.Owner.mainBodyChunk.pos=new Vector2(140,160); ring.Update(false);
                Near(140,ring.pos.x); Near(160,ring.pos.y);
                Set(f.Owner,"dead",true); ring.Update(false); True(ring.slatedForDeletetion);
            }),
            ("Paused death ring does not expire or advance", () => {
                var f=new Fixture(); var ring=NewBurst(new Vector2(100,100),120); ring.room=f.Room;
                f.Room.game.pauseUpdate=true; for(int i=0;i<50;i++) ring.Update(false);
                False(ring.slatedForDeletetion); f.Room.game.pauseUpdate=false;
                for(int i=0;i<22;i++) ring.Update(false); True(ring.slatedForDeletetion);
            }),
            ("Shutdown releases a player whose destroyed ring was removed before another player tick", () => {
                var f=new Fixture(); f.Tick(true); var ring=Rings(f.Room)[0];
                ring.Destroy(); ring.RemoveFromRoom(); True(ring.room==null);
                f.Shutdown(); Equal(0,f.AuraRingCount);
            }),
            ("Teardown removes a tracked death ring even while the game is paused", () => {
                var f=new Fixture(); var ring=NewBurst(new Vector2(100,100),120);
                f.Track(ring); f.Room.game.pauseUpdate=true; f.ClearRings();
                True(ring.slatedForDeletetion); Equal(0,f.OwnedRingCount);
            })
        };
        int total=0,failed=0;
        foreach(var test in cases) {
            if(args.Length>0 && test.Item1.IndexOf(args[0],StringComparison.OrdinalIgnoreCase)<0) continue;
            total++;
            try { test.Item2(); Console.WriteLine("PASS "+test.Item1); }
            catch(Exception e) { failed++; Console.WriteLine("FAIL "+test.Item1+": "+e.GetBaseException()); }
        }
        Console.WriteLine($"{total-failed}/{total} native range/render tests passed");
        return failed==0 && total>0?0:1;
    }
    private static object Call(object target,string method,params object[] args)
    {
        MethodInfo info=(target is Type type?type:target.GetType()).GetMethod(method,Hidden)??throw new Exception("Missing production behavior: "+method);
        return info.Invoke(target is Type?null:target,args);
    }
    private static bool InRange(Creature target,Room room,AbstractCreature source,Vector2 origin,float radius) =>
        (bool)Call(Plugin.GetType("TheRadiance.PlagueSystem",true),"InInfectionRange",target,room,source,origin,radius);
    private static bool SwordTarget(Creature target,Player owner) => (bool)Call(Plugin.GetType("TheRadiance.FlyingSword",true),"IsTarget",target,owner);
    private static Creature FindTarget(Room room,Player owner,Vector2 origin) => (Creature)Call(Plugin.GetType("TheRadiance.FlyingSword",true),"FindTarget",room,owner,origin);
    private static bool OriginallyAttackable(object host) => (bool)host.GetType().GetField("OriginallyAttackable",Hidden).GetValue(host);
    private static int HitTarget(Player owner,Creature target)
    {
        int count=0;
        On.Creature.orig_Violence original=(self,source,momentum,chunk,appendage,type,damage,stun)=>{count++;};
        var swordType=Plugin.GetType("TheRadiance.FlyingSword",true);
        var ctor=swordType.GetConstructor(Hidden,null,new[]{typeof(Player),typeof(Creature),typeof(float),typeof(Action<string>)},null);
        var sword=ctor.Invoke(new object[]{owner,target,10f,null});
        Set(sword,"room",target.room);
        try { swordType.GetMethod("Hit",Hidden).Invoke(sword,new object[]{target.mainBodyChunk}); }
        catch(TargetInvocationException e) when(e.InnerException is System.Security.SecurityException) { }
        return target is RangeCreature range ? range.AcceptedHits : count;
    }
    private static void ClearTiles(Room room) { for(int x=0;x<30;x++)for(int y=0;y<30;y++)room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Air; }
    private static void SetHostile(Creature creature,Player owner) => creature.Template.relationships[owner.Template.type.Index]=new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Attacks,1f);
    private static void SetRipple(Creature creature,int layer) => creature.abstractCreature.rippleLayer=layer;
    private static void SetCanBeHit(Creature creature,bool value) => Set(creature,"canBeHitByWeapons",value);
    private static void FillVerticalWall(Room room,int x) { for(int y=0;y<30;y++)room.Tiles[x,y].Terrain=Room.Tile.TerrainType.Solid; }
    private static void SetRecognizedFriend(Creature creature,Player owner)
    {
        var ai=Bare<LizardAI>(); var tracker=Bare<FriendTracker>(); Set(tracker,"friend",owner); Set(ai,"friendTracker",tracker);
        object wrapper=FormatterServices.GetUninitializedObject(typeof(AbstractCreature).GetField("abstractAI",Hidden).FieldType);
        Set(wrapper,"RealAI",ai); typeof(AbstractCreature).GetField("abstractAI",Hidden).SetValue(creature.abstractCreature,wrapper);
    }
    private static void SetSocialFriend(Creature creature,Player owner,float like,float tempLike)
    {
        var memory=Bare<SocialMemory>(); var relationship=Bare<SocialMemory.Relationship>();
        Set(relationship,"like",like); Set(relationship,"tempLike",tempLike);
        var relationships=new Dictionary<EntityID,SocialMemory.Relationship>{{owner.abstractCreature.ID,relationship}};
        Set(relationship,"subjectID",owner.abstractCreature.ID);
        FieldInfo map=typeof(SocialMemory).GetField("relationShips",Hidden);
        var values=new List<SocialMemory.Relationship>{relationship}; map.SetValue(memory,values);
        creature.abstractCreature.state.socialMemory=memory;
    }
    private static CosmeticSprite NewAura(Player owner) => (CosmeticSprite)Activator.CreateInstance(
        Plugin.GetType("TheRadiance.PlagueRing",true),Hidden,null,new object[]{owner,85f},null);
    private static CosmeticSprite NewBurst(Vector2 center,float radius) => (CosmeticSprite)Activator.CreateInstance(
        Plugin.GetType("TheRadiance.PlagueBurst",true),Hidden,null,new object[]{center,radius},null);
    private static List<CosmeticSprite> Rings(Room room) => room.updateList.FindAll(x=>!x.slatedForDeletetion && x.GetType().Name=="PlagueRing").ConvertAll(x=>(CosmeticSprite)x);
    private static Tuple<RoomCamera.SpriteLeaser,RoomCamera> View(CosmeticSprite ring,Room room)
    {
        ring.room=room; var camera=Bare<RoomCamera>(); Set(camera,"room",room); camera.game=room.game;
        Set(camera,"SpriteLayers",new[]{new FContainer()});
        Set(camera,"SpriteLayerIndex",new Dictionary<string,int>{{"Foreground",0},{"Midground",0}});
        var lease=Bare<RoomCamera.SpriteLeaser>(); ring.InitiateSprites(lease,camera);
        return Tuple.Create(lease,camera);
    }
    private static void CheckMesh(RoomCamera.SpriteLeaser lease,Vector2 center,float radius,float opacity)
    {
        True(lease.sprites.Length==1 && lease.sprites[0] is TriangleMesh,"Expected hollow TriangleMesh, not a filled light sprite");
        var mesh=(TriangleMesh)lease.sprites[0]; Near(opacity,mesh.alpha);
        foreach(var p in mesh.vertices) { double r=(p-center).magnitude; True(r<=radius+0.001 && r>=radius-2,"Ring vertex outside thin boundary"); }
        double area=0;
        foreach(var t in mesh.triangles) {
            var a=mesh.vertices[t.a]; var b=mesh.vertices[t.b]; var c=mesh.vertices[t.c];
            area+=Math.Abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))/2;
        }
        True(area>radius*6 && area<radius*13,"Ring must cover circumference only, not a disk");
        Near(radius,(mesh.vertices[1]-center).magnitude);
    }
    private static void Preview(RoomCamera.SpriteLeaser lease,string file,Vector2 center)
    {
        var mesh=(TriangleMesh)lease.sprites[0]; Directory.CreateDirectory("artifacts");
        using(var bmp=new Bitmap(320,320)) using(var g=System.Drawing.Graphics.FromImage(bmp)) {
            g.Clear(System.Drawing.Color.FromArgb(26,32,42)); g.SmoothingMode=SmoothingMode.AntiAlias;
            var color=System.Drawing.Color.FromArgb((int)(mesh.alpha*255),(int)(mesh.color.r*255),(int)(mesh.color.g*255),(int)(mesh.color.b*255));
            using(var brush=new SolidBrush(color)) foreach(var t in mesh.triangles) {
                var points=new PointF[3]; int k=0;
                foreach(int i in new[]{t.a,t.b,t.c}) {var p=mesh.vertices[i]-center; points[k++]=new PointF(160+p.x,160-p.y);}
                g.FillPolygon(brush,points);
            }
            bmp.Save(Path.Combine("artifacts",file));
        }
    }
    private static void InitAtlas()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Creature.DamageType).TypeHandle);
        Futile.atlasManager=new FAtlasManager();
        var element=new FAtlasElement{name="Futile_White",sourceSize=new Vector2(1,1),sourcePixelSize=new Vector2(1,1),sourceRect=new Rect(0,0,1,1),uvRect=new Rect(0,0,1,1)};
        Set(Futile.atlasManager,"_allElementsByName",new Dictionary<string,FAtlasElement>{{"Futile_White",element}});
    }
    private sealed class Fixture
    {
        internal readonly Room Room=NewRoom(); internal readonly Player Owner;
        private readonly object system;
        internal object Plague => system;
        internal IDictionary Hosts => (IDictionary)system.GetType().GetField("hosts",Hidden).GetValue(system);
        internal int AuraRingCount => ((IDictionary)system.GetType().GetField("auraRings",Hidden).GetValue(system)).Count;
        internal int OwnedRingCount => ((IDictionary)system.GetType().GetField("rangeRings",Hidden).GetValue(system)).Count;
        internal Fixture() {
            Owner=Make<Player>(Room,100,100);
            var type=Plugin.GetType("TheRadiance.PlagueSystem",true);
            system=Activator.CreateInstance(type,Hidden,null,new object[]{new Func<Player,bool>(p=>p==Owner),new Func<Player,double,double>((p,n)=>0),0.25f,1d,5d,120f,null},null);
        }
        internal void Tick(bool meditation) {
            // Invoke void method directly: null return is success, not missing behavior.
            system.GetType().GetMethod("PlayerTick",Hidden).Invoke(system,new object[]{Owner,meditation,true});
        }
        internal void InstallSwordCallbacks()
        {
            var sword=Plugin.GetType("TheRadiance.FlyingSword",true);
            Func<Creature,Player,bool?> target=(creature,player)=>(bool?)Call(system,"SwordTarget",creature,player);
            sword.GetField("TargetOverride",Hidden).SetValue(null,target);
        }
        internal void Shutdown() {
            On.RainWorldGame.orig_ShutDownProcess next = game => {};
            system.GetType().GetMethod("Shutdown",Hidden).Invoke(system,new object[]{next,Room.game});
        }
        internal void Track(CosmeticSprite ring) {
            var method=system.GetType().GetMethod("TrackRing",Hidden)??throw new Exception("Missing death-ring ownership");
            method.Invoke(system,new object[]{ring,Room});
        }
        internal void ClearRings() {
            var method=system.GetType().GetMethod("ClearRings",Hidden)??throw new Exception("Missing owned-ring teardown");
            method.Invoke(system,new object[]{null});
        }
    }
    private static Room NewRoom()
    {
        var room=Bare<Room>(); var abs=Bare<AbstractRoom>(); abs.creatures=new List<AbstractCreature>();
        Set(room,"abstractRoom",abs); Set(room,"updateList",new List<UpdatableAndDeletable>()); Set(room,"drawableObjects",new List<IDrawable>());
        room.game=Bare<RainWorldGame>(); Set(room.game,"cameras",new RoomCamera[0]);
        room.game.session=Bare<StoryGameSession>();
        room.game.rainWorld=Bare<RainWorld>(); room.game.rainWorld.Shaders=new Dictionary<string,FShader>{{"FlatLight",Bare<FShader>()}};
        abs.size=new RWCustom.IntVector2(30,30); room.Tiles=new Room.Tile[30,30];
        Set(room,"Width",30); Set(room,"Height",30);
        for(int x=0;x<30;x++)for(int y=0;y<30;y++) room.Tiles[x,y]=new Room.Tile(x,y,Room.Tile.TerrainType.Solid,false,false,false,0,0);
        return room;
    }
    private static Creature Creature(Room room,float x,float y) => Make<RangeCreature>(room,x,y);
    private static T Make<T>(Room room,float x,float y) where T:Creature
    {
        var creature=Bare<T>(); var abs=Bare<AbstractCreature>(); abs.realizedCreature=creature; abs.creatureTemplate=Bare<CreatureTemplate>();
        var template=abs.creatureTemplate; template.type=typeof(T)==typeof(Player)?CreatureTemplate.Type.Slugcat:CreatureTemplate.Type.GreenLizard;
        foreach(var field in typeof(CreatureTemplate).GetFields(Hidden)) if(!field.IsStatic && field.FieldType.IsArray) {
            var lengths=new int[field.FieldType.GetArrayRank()]; for(int i=0;i<lengths.Length;i++)lengths[i]=CreatureTemplate.Type.values.Count;
            field.SetValue(template,Array.CreateInstance(field.FieldType.GetElementType(),lengths));
        }
        for(int i=0;i<template.relationships.Length;i++)template.relationships[i]=new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores,0);
        abs.state=new HealthState(abs); creature.abstractPhysicalObject=abs; creature.room=room; Set(creature,"canBeHitByWeapons",true);
        Set(creature,"bodyChunks",new[]{new BodyChunk(creature,0,new Vector2(x,y),5f,1f)}); return creature;
    }
    private static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Set(object target,string name,object value)
    {
        for(Type t=target.GetType();t!=null;t=t.BaseType) {
            var field=t.GetField(name,Hidden|BindingFlags.DeclaredOnly)??t.GetField("<"+name+">k__BackingField",Hidden|BindingFlags.DeclaredOnly);
            if(field!=null){field.SetValue(target,value);return;}
            var property=t.GetProperty(name,Hidden|BindingFlags.DeclaredOnly); if(property?.GetSetMethod(true)!=null){property.GetSetMethod(true).Invoke(target,new[]{value});return;}
        }
        throw new Exception("Unknown fixture field "+name);
    }
    private static void True(bool x,string message="expected true") {if(!x)throw new Exception(message);}
    private static void False(bool x) => True(!x,"expected false");
    private static void Equal(int a,int b) => True(a==b,$"expected {a}, got {b}");
    private static void Near(double a,double b) => True(Math.Abs(a-b)<0.001,$"expected {a}, got {b}");
    private sealed class RangeCreature:Creature {
        private RangeCreature():base(null,null){}
        internal int AcceptedHits;
        public override void Die(){base.dead=true;}
        public override void Violence(BodyChunk source,Vector2? momentum,BodyChunk hitChunk,PhysicalObject.Appendage.Pos appendage,DamageType type,float damage,float stun){AcceptedHits++;}
    }
}
