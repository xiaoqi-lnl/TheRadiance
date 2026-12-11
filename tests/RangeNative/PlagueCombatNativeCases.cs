using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

internal static partial class Program
{
    private static void PlagueDamageScalingNative()
    {
        var f=new Fixture();
        var target=(RangeCreature)Creature(f.Room,180,100);
        var attacker=(RangeCreature)Creature(f.Room,120,100);
        f.SkillHit(attacker); MakeHeavy(f,attacker);
        BodyChunk source=attacker.mainBodyChunk;
        float outer=0,inner=0,independent=0;
        ScopeDamage(f,target,source,global::Creature.DamageType.Blunt,10f,x=>{
            outer=x;
            ScopeDamage(f,target,source,global::Creature.DamageType.Blunt,x,y=>inner=y);
            var otherSource=new BodyChunk(attacker,0,new Vector2(120,100),5f,1f);
            ScopeDamage(f,target,otherSource,global::Creature.DamageType.Blunt,15f,y=>independent=y);
        });
        Near(15,outer); Near(15,inner); Near(22.5,independent);

        float protectedDamage=0;
        ScopeDamage(f,f.Owner,source,global::Creature.DamageType.Blunt,10f,x=>protectedDamage=x);
        Near(10,protectedDamage);
        float environment=0;
        ScopeDamage(f,target,null,global::Creature.DamageType.Blunt,10f,x=>environment=x);
        Near(10,environment); // Plague DOT and unowned environment share no attacker source.

        var light=(RangeCreature)Creature(f.Room,140,100); f.SkillHit(light);
        float lightDamage=0;
        ScopeDamage(f,target,light.mainBodyChunk,global::Creature.DamageType.Blunt,10f,x=>lightDamage=x);
        Near(10,lightDamage);

        var weapon=(Weapon)Bare<Spear>(); Set(weapon,"thrownBy",attacker);
        var weaponSource=new BodyChunk(weapon,0,new Vector2(130,100),2f,1f);
        var damageAttacker=f.Plague.GetType().GetMethod("DamageAttacker",Hidden).Invoke(f.Plague,new object[]{weaponSource});
        True(ReferenceEquals(attacker,damageAttacker),"thrown Weapon must attribute damage to its thrower");
        float weaponDamage=0;
        ScopeDamage(f,target,weaponSource,global::Creature.DamageType.Blunt,10f,x=>weaponDamage=x);
        Near(15,weaponDamage);

        var maggot=(DartMaggot)Bare<DartMaggot>(); Set(maggot,"shotBy",attacker);
        var maggotSource=new BodyChunk(maggot,0,new Vector2(130,100),1f,1f);
        True(ReferenceEquals(attacker,f.Plague.GetType().GetMethod("DamageAttacker",Hidden).Invoke(f.Plague,new object[]{maggotSource})),
            "DartMaggot must attribute its numeric hit to the explicit shotBy creature");
        float maggotDamage=0;
        ScopeDamage(f,target,maggotSource,global::Creature.DamageType.Blunt,.07f,x=>maggotDamage=x);
        Near(.105,maggotDamage);
        // Use the real Centipede.Violence receiver adapter; its native shell path changes Stab to Blunt before base.
        object damageHooks=Plugin.GetType("TheRadiance.PlagueSystem",true).GetField("damageHooks",Hidden).GetValue(f.Plague);
        EventInfo centipedeViolence=typeof(On.Centipede).GetEvent("Violence");
        Delegate centipedeHandler=(Delegate)damageHooks.GetType().GetMethod("CreateHandler",Hidden).Invoke(damageHooks,new object[]{centipedeViolence});
        Centipede centipede=Make<Centipede>(f.Room,180,100);
        var originalType=centipedeViolence.EventHandlerType.GetMethod("Invoke").GetParameters()[0].ParameterType;
        Delegate originalCentipede=Delegate.CreateDelegate(originalType,typeof(Program).GetMethod(nameof(CentipedeTypeChangingOriginal),Hidden));
        combatTestSystem=f.Plague; centipedeOuterDamage=centipedeBaseDamage=0; centipedeOuterStun=centipedeBaseStun=0;
        Vector2? kick=new Vector2(2,3);
        centipedeHandler.DynamicInvoke(new object[]{originalCentipede,centipede,source,kick,centipede.mainBodyChunk,null,global::Creature.DamageType.Stab,10f,4f});
        Near(15,centipedeOuterDamage); Near(15,centipedeBaseDamage);
        Near(4,centipedeOuterStun); Near(4,centipedeBaseStun);
        True(centipedeOuterMomentum==kick && centipedeBaseMomentum==kick,"type conversion must preserve stun/momentum");
        float baseOnly=0;
        MethodInfo baseDamageHook=Plugin.GetType("TheRadiance.PlagueSystem",true).GetMethod("Violence",Hidden);
        On.Creature.orig_Violence nativeBase=(self,src,momentum,chunk,appendage,damageType,value,stun)=>baseOnly=value;
        baseDamageHook.Invoke(f.Plague,new object[]{nativeBase,target,source,kick,target.mainBodyChunk,null,global::Creature.DamageType.Blunt,10f,4f});
        Near(15,baseOnly);
        // Native overrides include both species which bypass/replace Creature.Violence.
        var hooks=Plugin.GetType("TheRadiance.PlagueDamageHooks",true);
        var events=(IEnumerable<EventInfo>)hooks.GetMethod("NativeEvents",Hidden).Invoke(null,null);
        var covered=events.Select(e=>e.DeclaringType.Name).ToHashSet(StringComparer.Ordinal);
        True(covered.Contains("Lizard"),"Lizard.Violence override missing from native hit hooks");
        True(covered.Contains("BigSpider"),"BigSpider.Violence override missing from native hit hooks");
        True(covered.Count>1,"expected all declared Creature Violence overrides");
    }

    private static object combatTestSystem;
    private static float centipedeOuterDamage,centipedeBaseDamage,centipedeOuterStun,centipedeBaseStun;
    private static Vector2? centipedeOuterMomentum,centipedeBaseMomentum;
    private static void CentipedeTypeChangingOriginal(Centipede self,BodyChunk source,Vector2? momentum,BodyChunk hitChunk,
        PhysicalObject.Appendage.Pos appendage,global::Creature.DamageType type,float damage,float stun)
    {
        centipedeOuterDamage=damage; centipedeOuterStun=stun; centipedeOuterMomentum=momentum;
        On.Creature.orig_Violence native=(creature,from,kick,chunk,hitA,damageType,value,stunValue)=>{
            centipedeBaseDamage=value; centipedeBaseStun=stunValue; centipedeBaseMomentum=kick;
        };
        MethodInfo baseHook=Plugin.GetType("TheRadiance.PlagueSystem",true).GetMethod("Violence",Hidden);
        baseHook.Invoke(combatTestSystem,new object[]{native,self,source,momentum,hitChunk,appendage,global::Creature.DamageType.Blunt,damage,stun});
    }
    private static void PlagueHeavyMovementNative()
    {
        var f=new Fixture();
        var lizard=Make<Lizard>(f.Room,100,100); f.SkillHit(lizard); MakeHeavy(f,lizard);
        float bodyForce=1.5f;
        var nativeFrameSpeed=(On.Lizard.orig_GetFrameSpeed)((self,runSpeed)=>100f*Mathf.Lerp(runSpeed,1f,bodyForce-1f));
        var lizardHook=f.Plague.GetType().GetMethod("LizardGetFrameSpeed",Hidden);
        float native=100f*Mathf.Lerp(.5f,1f,bodyForce-1f);
        float boosted=(float)lizardHook.Invoke(f.Plague,new object[]{nativeFrameSpeed,lizard,.5f});
        Near(native*1.3f,boosted); Near(97.5f,boosted);
        bodyForce=2f; native=100f*Mathf.Lerp(.5f,1f,bodyForce-1f);
        boosted=(float)lizardHook.Invoke(f.Plague,new object[]{nativeFrameSpeed,lizard,.5f});
        Near(130f,boosted); // The native runSpeed interpolation can saturate; post-process its final push scalar.
        var lightLizard=Make<Lizard>(f.Room,120,100); f.SkillHit(lightLizard); bodyForce=1.5f;
        native=100f*Mathf.Lerp(.5f,1f,bodyForce-1f);
        Near(native,(float)lizardHook.Invoke(f.Plague,new object[]{nativeFrameSpeed,lightLizard,.5f}));
        var animation=(Lizard.MovementAnimation)Bare<Lizard.MovementAnimation>(); Set(animation,"parent",lizard);
        float nativeAnimationPush=0;
        var animationHook=f.Plague.GetType().GetMethod("LizardMovementAnimationUpdate",Hidden);
        var nativeAnimation=(On.Lizard.MovementAnimation.orig_Update)((self,speedFac)=>nativeAnimationPush=speedFac);
        animationHook.Invoke(f.Plague,new object[]{nativeAnimation,animation,2f});
        Near(2.6f,nativeAnimationPush); // Only speedFac changes; native friction/random push remain in orig.
        Set(animation,"parent",lightLizard); nativeAnimationPush=0;
        animationHook.Invoke(f.Plague,new object[]{nativeAnimation,animation,2f});
        Near(2f,nativeAnimationPush);

        var spider=Make<BigSpider>(f.Room,150,100); f.SkillHit(spider); MakeHeavy(f,spider);
        BodyChunk main=spider.mainBodyChunk, secondary=new BodyChunk(spider,1,new Vector2(140,100),5f,1f);
        Set(spider,"bodyChunks",new[]{main,secondary});
        var nativeMove=(On.BigSpider.orig_MoveTowards)((self,dest)=>{
            float nativeFactor=Mathf.Lerp(.5f,1f,self.runSpeed);
            Vector2 push=Vector2.right*nativeFactor;
            self.mainBodyChunk.vel+=push*4.1f; self.bodyChunks[1].vel-=push*.9f;
        });
        var spiderHook=f.Plague.GetType().GetMethod("SpiderMoveTowards",Hidden);
        foreach(float runSpeed in new[]{.5f,1f})
        {
            Set(spider,"runSpeed",runSpeed); main.vel=new Vector2(6,2); secondary.vel=new Vector2(3,4);
            float nativeFactor=Mathf.Lerp(.5f,1f,runSpeed);
            spiderHook.Invoke(f.Plague,new object[]{nativeMove,spider,Vector2.right});
            Near(6+4.1f*nativeFactor*1.3f,main.vel.x);
            Near(3-.9f*nativeFactor*1.3f,secondary.vel.x);
            Near(runSpeed,spider.runSpeed);
        }
    }
    private static void MakeHeavy(Fixture f,Creature attacker)
    {
        object host=f.Hosts[attacker.abstractCreature]; object state=host.GetType().GetField("State",Hidden).GetValue(host);
        state.GetType().GetMethod("TryUpgradeToHeavy",Hidden).Invoke(state,null);
    }

    private static void ScopeDamage(Fixture f,Creature target,BodyChunk source,global::Creature.DamageType type,float damage,Action<float> native)
    {
        f.Plague.GetType().GetMethod("ScopeScaledNativeDamage",Hidden).Invoke(f.Plague,
            new object[]{target,source,type,damage,null,null,native});
    }
    private static void PlagueElectricOwnerNative()
    {
        var f=new Fixture(); var target=(RangeCreature)Creature(f.Room,180,100);
        var attacker=(RangeCreature)Creature(f.Room,120,100); f.SkillHit(attacker); MakeHeavy(f,attacker);
        var shock=(UnderwaterShock)Bare<UnderwaterShock>();
        var ctor=Plugin.GetType("TheRadiance.PlagueSystem",true).GetMethod("ShockCreated",Hidden);
        var originalCtor=(On.UnderwaterShock.orig_ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color)
            ((self,room,exempt,pos,life,rad,damage,owner,color)=>{});
        ctor.Invoke(f.Plague,new object[]{originalCtor,shock,f.Room,null,Vector2.zero,10,40f,1f,attacker,Color.white});
        float attributed=0;
        var update=Plugin.GetType("TheRadiance.PlagueSystem",true).GetMethod("ShockUpdate",Hidden);
        var originalUpdate=(On.UnderwaterShock.orig_Update)((self,eu)=>ScopeDamage(f,target,null,global::Creature.DamageType.Electric,10f,x=>attributed=x));
        update.Invoke(f.Plague,new object[]{originalUpdate,shock,false});
        Near(15,attributed);

        f.Hosts.Remove(attacker.abstractCreature); // The emitted effect keeps its Heavy snapshot after owner removal.
        bool protectedDuringUpdate=false;
        var protectUpdate=(On.UnderwaterShock.orig_Update)((self,eu)=>protectedDuringUpdate=(bool)f.Plague.GetType().GetMethod("BlocksDamage",Hidden).Invoke(f.Plague,new object[]{f.Owner,null,global::Creature.DamageType.Electric}));
        update.Invoke(f.Plague,new object[]{protectUpdate,shock,false});
        True(protectedDuringUpdate,"an emitted Heavy shock retains Radiance protection after owner removal");
        // A stale killTag without a real owner must not turn environmental electricity into an attack.
        var environmental=(UnderwaterShock)Bare<UnderwaterShock>(); Set(environmental,"killTagHolder",attacker);
        float unowned=0;
        var unownedUpdate=(On.UnderwaterShock.orig_Update)((self,eu)=>ScopeDamage(f,target,null,global::Creature.DamageType.Electric,10f,x=>unowned=x));
        update.Invoke(f.Plague,new object[]{unownedUpdate,environmental,false});
        Near(10,unowned);
    }
}

