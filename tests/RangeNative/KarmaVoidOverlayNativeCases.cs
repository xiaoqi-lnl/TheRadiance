using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HUD;
using UnityEngine;

internal static partial class Program
{
    private static Type VoidType => Plugin.GetType("TheRadiance.KarmaVoidOverlay", true);

    private static void KarmaVoidCountTableNative()
    {
        int[][] rows = { new[]{1,2,3},new[]{0,1,2},new[]{0,0,1},new[]{0,0,0} };
        for (int tier=1;tier<=10;tier++)
        {
            int group=tier==10?3:(tier-1)/3;
            Equal(0,(int)Call(VoidType,"Count",tier,0));
            for (int darkness=1;darkness<=3;darkness++)
                Equal(rows[group][darkness-1],(int)Call(VoidType,"Count",tier,darkness));
        }
        Equal(0,(int)Call(VoidType,"Count",0,3));
        Equal(0,(int)Call(VoidType,"Count",11,3));
    }

    private sealed class VoidFixture : IDisposable
    {
        internal readonly Fixture World = new Fixture();
        internal readonly KarmaMeter Meter;
        internal readonly FContainer Container = new FContainer();
        internal readonly List<string> Requests = new List<string>();
        internal readonly List<string> Loads = new List<string>();
        internal readonly List<string> Warnings = new List<string>();
        internal int Darkness=3;
        internal readonly object Overlay;
        internal Func<string,bool> Exists = path=>true;
        internal Func<string,string,FAtlasElement> Loader = (path,name)=>Element(name,256,256);
        internal VoidFixture()
        {
            var hud=Bare<HUD.HUD>();Set(hud,"owner",World.Owner);
            Set(hud,"fContainers",new[]{new FContainer(),Container,new FContainer()});
            Meter=Bare<KarmaMeter>();Set(Meter,"hud",hud);
            Meter.karmaSprite=new FSprite("Futile_White");
            Meter.karmaSprite.element=Element("existing-base-art",256,256);
            Meter.karmaSprite.scaleX=.28f;Meter.karmaSprite.scaleY=.31f;
            Meter.karmaSprite.SetPosition(82,61);Meter.karmaSprite.alpha=.4f;
            Container.AddChild(Meter.karmaSprite);
            Container.AddChild(new FSprite("Futile_White")); // Unrelated HUD node must keep its order.
            Overlay=Activator.CreateInstance(VoidType,Hidden,null,new object[]{
                Path.Combine("unused-mod-root","newest","plugins","TheRadiance.dll"),
                new Func<Player,bool>(p=>p.SlugCatClass?.value=="Radiance"),
                new Func<Player,int>(p=>Darkness),new Action<string>(Warnings.Add),
                new Func<string,bool>(path=>{Requests.Add(Path.GetFileName(path));return Exists(path);}),
                new Func<string,string,FAtlasElement>((path,name)=>{Loads.Add(Path.GetFileName(path));return Loader(path,name);})},null);
        }
        internal void Tier(int tier)=>World.Room.game.GetStorySession.saveState.deathPersistentSaveData.karma=tier-1;
        internal void Draw()=>Call(Overlay,"AfterDraw",Meter);
        internal FSprite Sprite {
            get {
                var states=(IDictionary)Field(Overlay,"sprites");
                return states.Contains(Meter)?(FSprite)states[Meter]:null;
            }
        }
        public void Dispose()=>Call(Overlay,"Dispose");
    }

    private static void KarmaVoidBoundariesNative()
    {
        using(var f=new VoidFixture())
        {
            FAtlasElement original=f.Meter.karmaSprite.element;
            f.Tier(3);f.Draw();True(f.Sprite!=null);
            Equal("void_tentacles_3.png",f.Requests[0]);
            f.Tier(4);f.Draw();Equal("void_tentacles_2.png",f.Requests[1]);
            f.Tier(6);f.Draw();Equal(2,f.Requests.Count);
            f.Tier(7);f.Draw();Equal("void_tentacles_1.png",f.Requests[2]);
            f.Tier(9);f.Draw();True(f.Sprite!=null);
            FSprite old=f.Sprite;
            f.Tier(10);f.Draw();True(f.Sprite==null&&old.container==null,"9->10 must remove overlay");
            f.Tier(3);f.Draw();True(f.Sprite!=null);
            old=f.Sprite;f.Darkness=0;f.Draw();True(f.Sprite==null&&old.container==null,"leaving darkness must remove overlay");
            f.Darkness=3;f.Draw();True(f.Sprite!=null);
            f.Darkness=2;f.Draw();True(f.Sprite.element.name.Contains("_2_"),"darkness changes must update quantity");
            True(ReferenceEquals(original,f.Meter.karmaSprite.element),"overlay replaced base artwork");
            Near(.28,f.Meter.karmaSprite.scaleX);Near(.31,f.Meter.karmaSprite.scaleY);Near(.4,f.Meter.karmaSprite.alpha);
            Near(82,f.Sprite.x);Near(61,f.Sprite.y);Near(.4,f.Sprite.alpha);
            Near(f.Meter.karmaSprite.scaleX,f.Sprite.scaleX);Near(f.Meter.karmaSprite.scaleY,f.Sprite.scaleY);
            Equal(f.Container.GetChildIndex(f.Meter.karmaSprite)+1,f.Container.GetChildIndex(f.Sprite));
            f.Meter.karmaSprite.isVisible=false;f.Draw();True(f.Sprite==null);
        }
    }

    private static void KarmaVoidMissingAndCorruptNative()
    {
        using(var f=new VoidFixture())
        {
            f.Tier(3);f.Draw();var stale=f.Sprite;
            f.Exists=path=>!path.EndsWith("_2.png");
            f.Tier(4);f.Draw();True(f.Sprite==null&&stale.container==null,"missing image left previous count visible");
            Equal(1,f.Loads.Count);Equal("void_tentacles_2.png",f.Requests[1]);
            f.Draw();Equal(2,f.Requests.Count); // No per-frame I/O or warning spam.
            f.Tier(7);f.Loader=(path,name)=>throw new InvalidDataException("damaged PNG fixture");
            f.Draw();True(f.Sprite==null);Equal(2,f.Loads.Count);Equal("void_tentacles_1.png",f.Loads[1]);
            f.Draw();Equal(3,f.Requests.Count);Equal(2,f.Warnings.Count);
            f.Tier(3);f.Draw();True(f.Sprite!=null,"other exact-count image should remain usable");
            f.Tier(10);f.Draw();Equal(3,f.Requests.Count);
            True(f.Meter.karmaSprite.element.name=="existing-base-art");
        }
        using(var f=new VoidFixture())
        {
            f.Loader=(path,name)=>Element(name,0,0);
            f.Tier(1);f.Draw();True(f.Sprite==null,"invalid decoded dimensions must be rejected");
        }
    }

    private static void KarmaVoidCorruptFileNative()
    {
        using(var f=new VoidFixture())
        {
            string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"karma-void-fixtures");
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,"void_tentacles_2.png");
            File.WriteAllBytes(path,new byte[]{0x89,0x50,0x4e,0x47,0x0d,0x0a,0x1a,0x0a,0xff});
            Set(f.Overlay,"directory",directory);
            f.Exists=File.Exists;
            f.Loader=(file,name)=>{using(var decoded=new System.Drawing.Bitmap(file))return Element(name,decoded.Width,decoded.Height);};
            f.Tier(4);f.Draw();True(f.Sprite==null,"truncated PNG must leave base intact");
            Equal(1,f.Loads.Count);Equal("void_tentacles_2.png",f.Loads[0]);
            Equal(1,f.Warnings.Count);f.Draw();Equal(1,f.Loads.Count);
            True(f.Meter.karmaSprite.element.name=="existing-base-art");
        }
    }

    private static void KarmaVoidProductionDrawOrderNative()
    {
        using(var f=new VoidFixture())
        {
            f.Tier(3);f.Darkness=2;
            f.Meter.displayKarma=new RWCustom.IntVector2(2,9);
            f.Meter.pos=f.Meter.lastPos=new Vector2(82,61);
            f.Meter.rad=f.Meter.lastRad=22.5f;
            f.Meter.fade=f.Meter.lastFade=.4f;
            f.Meter.darkFade=new FSprite("Futile_White");f.Meter.glowSprite=new FSprite("Futile_White");
            var type=Plugin.GetType("TheRadiance.KarmaArtwork",true);
            object art=Activator.CreateInstance(type,Hidden,null,new object[]{
                Path.Combine("unused-mod-root","newest","plugins","TheRadiance.dll"),
                new Func<Player,bool>(p=>p==f.World.Owner),new Func<float>(()=>1.6f),null,
                new Func<string,bool>(p=>true),new Func<string,string,FAtlasElement>((p,n)=>Element("original-custom-karma",256,256))},null);
            type.GetProperty("VoidOverlay",Hidden).SetValue(art,f.Overlay);
            On.HUD.KarmaMeter.orig_Draw native=(meter,t)=>meter.Draw(t);
            type.GetMethod("DrawHook",Hidden).Invoke(art,new object[]{native,f.Meter,.5f});
            True(f.Meter.karmaSprite.element.name=="original-custom-karma","base artwork changed");
            True(f.Sprite!=null&&f.Sprite.element.name.Contains("_2_"),"overlay did not run after base artwork");
            Near(f.Meter.karmaSprite.scaleX,f.Sprite.scaleX);Near(f.Meter.karmaSprite.scaleY,f.Sprite.scaleY);
            Near(f.Meter.karmaSprite.alpha,f.Sprite.alpha);
            On.HUD.KarmaMeter.orig_ClearSprites clear=meter=>{};
            type.GetMethod("ClearSpritesHook",Hidden).Invoke(art,new object[]{clear,f.Meter});
            True(f.Sprite==null,"native HUD clear did not clear decoration");
            Call(art,"Dispose");
        }
    }

    private static void KarmaVoidLifecycleNative()
    {
        using(var f=new VoidFixture())
        {
            f.Tier(1);f.Draw();var stale=f.Sprite;
            Set(f.World.Owner,"dead",true);f.Draw();True(f.Sprite==null&&stale.container==null,"death retained stale darkness decoration");
            Set(f.World.Owner,"dead",false);f.Draw();stale=f.Sprite;
            f.World.Owner.SlugCatClass=SlugcatStats.Name.White;f.Draw();True(f.Sprite==null&&stale.container==null);
            f.World.Owner.SlugCatClass=new SlugcatStats.Name("Radiance",false);f.Draw();stale=f.Sprite;
            f.World.Owner.room=null;f.Draw();True(f.Sprite==null&&stale.container==null);
            f.World.Owner.room=f.World.Room;f.Draw();stale=f.Sprite;
            Call(f.Overlay,"Clear",f.Meter);True(f.Sprite==null&&stale.container==null);
            f.Draw();stale=f.Sprite;Call(f.Overlay,"Dispose");True(f.Sprite==null&&stale.container==null);
            True(f.Meter.karmaSprite.container==f.Container);
        }
    }

    private static void KarmaVoidReusesEnvironmentNative()
    {
        var f=new Fixture();f.Room.game.GetStorySession.saveState.deathPersistentSaveData.karma=3;
        object system=DarkSystem(f,out var cfg,.7);
        var type=system.GetType();
        var flight=Activator.CreateInstance(Plugin.GetType("TheRadiance.FlightState",true),true);
        Call(system,"Tick",f.Owner,.3d,true,false,flight);
        Equal(2,(int)Call(system,"EnvironmentTier",f.Owner));
        object before=Call(system,"Profile",f.Owner);
        Equal(2,(int)before.GetType().GetField("Tier",Hidden).GetValue(before));
        Equal(1,(int)Call(VoidType,"Count",4,(int)Call(system,"EnvironmentTier",f.Owner)));
        object after=Call(system,"Profile",f.Owner);
        Equal(2,(int)after.GetType().GetField("Tier",Hidden).GetValue(after));
        cfg.Bind("DarknessWeakness","Enabled",true).Value=false;
        Equal(0,(int)Call(system,"EnvironmentTier",f.Owner));
    }
}
