using System;
using System.Collections.Generic;
using TheRadiance;

internal static class DreamCases
{
    static void Check(bool ok) { if (!ok) throw new Exception("Unexpected dream state"); }
    static void Hold(int y, DreamAction expected, int ticks)
    {
        var input = new DreamInput();
        for (int i=1;i<ticks;i++) Check(input.Step(true,y,true)==DreamAction.None);
        Check(input.Step(true,y,true)==expected);
        for (int i=0;i<100;i++) Check(input.Step(true,y,true)==DreamAction.None);
        input.Step(false,0,true);
        Check(!input.Locked);
    }
    internal static readonly (string Name, Action Test)[] Cases = {
        ("Dream audio fades around all pages",()=>{
            Check(DreamBlend.Voice(1,95,false)==0 && DreamBlend.Voice(17,79,false)==.5f);
            Check(DreamBlend.Voice(95,1,false)==1 && DreamBlend.Voice(96,95,true)==1);
            Check(DreamBlend.Voice(170,21,true)==.5f && DreamBlend.Voice(190,1,true)==0);
        }),
        ("Dream panel feathers and halo stays clear",()=>{
            Check(DreamBlend.Smooth(-1)==0 && DreamBlend.Smooth(0)==0 && DreamBlend.Smooth(1)==1);
            Check(DreamBlend.Edge(0,192,32)==0 && DreamBlend.Edge(191,192,32)==0);
            Check(DreamBlend.Edge(16,192,32)==.5f && DreamBlend.Edge(96,192,32)==1);
        }),
        ("Dream read once",()=>Hold(0,DreamAction.Read,65)),
        ("Dream set once",()=>Hold(-1,DreamAction.Set,60)),
        ("Dream travel once",()=>Hold(1,DreamAction.Travel,60)),
        ("Dream chord grace and interruption",()=>{
            var i=new DreamInput();
            i.Step(true,0,true);i.Step(true,1,true);
            Check(i.Mode==DreamAction.Travel && i.Ticks==1);
            i.Step(true,0,true);Check(!i.Locked && i.Mode==DreamAction.Travel);
            i.Step(true,-1,true);Check(i.Locked);
            i.Step(false,0,true);
            for(int n=0;n<64;n++)i.Step(true,0,true);
            Check(i.Step(true,0,false)==DreamAction.None && i.Locked);
        }),
        ("Dream delayed direction latches",()=>{
            var i=new DreamInput();
            for(int n=0;n<17;n++)i.Step(true,0,true);
            i.Step(true,-1,true);
            for(int n=0;n<58;n++)Check(i.Step(true,0,true)==DreamAction.None);
            Check(i.Step(true,0,true)==DreamAction.Set);
        }),
        ("Dream waits for sound",()=>{
            var i=new DreamInput();
            for(int n=0;n<74;n++)Check(i.Step(true,0,true,true)==DreamAction.None);
            Check(i.Step(true,0,true,false)==DreamAction.Read);
        }),
        ("Dream point save isolation",()=>{
            var entries=new List<string>{"other"};
            var d=new DreamPoint{Region="SU",Room="SU_A01",X=75,Y=40,Camera=2};
            d.Store(entries);d.Region="LF";d.Room="LF_A01";d.Store(entries);
            var p=DreamPoint.Read(entries);
            Check(entries.Count==2 && entries[0]=="other" && p.Region=="LF" && p.Room=="LF_A01" && p.X==75 && p.Y==40 && p.Camera==2);
            entries[1]+="bad";Check(DreamPoint.Read(entries)==null);
        }),
        ("Dream oracle file routes tier 10 and fallbacks",()=>{
            bool All(string f) => true;
            bool No10(string f) => !f.EndsWith("_10", StringComparison.Ordinal);
            bool BaseOnly(string f) => f == "moon" || f == "pebbles";
            Check(DreamOracleFile.Select("moon", 1, false, All) == "moon");
            Check(DreamOracleFile.Select("moon", 6, false, All) == "moon");
            Check(DreamOracleFile.Select("moon", 7, false, All) == "moon_7");
            Check(DreamOracleFile.Select("moon", 9, false, All) == "moon_7");
            Check(DreamOracleFile.Select("moon", 10, false, All) == "moon_10");
            Check(DreamOracleFile.Select("pebbles", 10, false, No10) == "pebbles_7");
            Check(DreamOracleFile.Select("moon", 7, false, BaseOnly) == "moon");
            Check(DreamOracleFile.Select("pebbles", 10, false, BaseOnly) == "pebbles");
            Check(DreamOracleFile.Select("moon", 10, true, All) == "moon_infected");
        })
    };
}
