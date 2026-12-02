using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using UnityEngine;

// Calls production mesh creation/drawing with native Futile types; no Unity game launch.
internal static class FeatherGraphicsTests
{
    private const BindingFlags All=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    private static readonly Assembly Plugin=typeof(TheRadiance.Plugin).Assembly;
    private static readonly Type Renderer=Plugin.GetType("TheRadiance.FeatherTailGraphics",true);
    private static readonly Type Dynamics=Plugin.GetType("TheRadiance.FeatherDynamics",true);
    private static readonly Type Point=Plugin.GetType("TheRadiance.TailPoint",true);
    internal static void Run()
    {
        var previous=Futile.atlasManager;
        try {
            Futile.atlasManager=new FAtlasManager();
            var e=new FAtlasElement{name="theradiance_feather_render_v1",sourceSize=new Vector2(128,32),
                sourcePixelSize=new Vector2(128,32),sourceRect=new Rect(0,0,128,32),uvRect=new Rect(0,0,1,1),
                uvBottomLeft=new Vector2(0,0),uvBottomRight=new Vector2(1,0),uvTopLeft=new Vector2(0,1),uvTopRight=new Vector2(1,1)};
            typeof(FAtlasManager).GetField("_allElementsByName",All).SetValue(Futile.atlasManager,new Dictionary<string,FAtlasElement>{{e.name,e}});
            var mesh=Mesh(e,false);
            Check(mesh.vertices.Length==18&&mesh.triangles.Length==16,"Expected eight curved sections");
            Near(0,mesh.UVvertices[0].x);Near(1,mesh.UVvertices[16].x);
            Near(0,mesh.UVvertices[0].y);Near(1,Mesh(e,true).UVvertices[0].y);
            var curve=Activator.CreateInstance(Dynamics,true);
            Step(curve,0,0,1,0,40);Step(curve,0,8,1,0,40);
            Render(mesh,curve,0,8,1,0,40,10,new Vector2(100,50));
            var root=(mesh.vertices[0]+mesh.vertices[1])*0.5f;
            var middle=(mesh.vertices[8]+mesh.vertices[9])*0.5f;
            var tip=(mesh.vertices[16]+mesh.vertices[17])*0.5f;
            Near(-100,root.x);Near(-42,root.y);
            Check(Math.Abs(middle.y-(root.y+tip.y)*0.5)>0.1,"Mesh remains rigid");
            foreach(var v in mesh.vertices)Check(!float.IsNaN(v.x)&&!float.IsNaN(v.y),"Invalid vertex");
            for(int i=0;i<9;i++)Near(10,Vector2.Distance(mesh.vertices[i*2],mesh.vertices[i*2+1]));
            // A 180-degree turn must not reverse strip progression between simulation frames.
            Step(curve,0,0,1,0,40);Step(curve,0,0,-1,0,40);
            Render(mesh,curve,0,0,-1,0,40,10,Vector2.zero,0.5f);
            float previousX=0;
            for(int i=1;i<9;i++){
                float x=(mesh.vertices[i*2].x+mesh.vertices[i*2+1].x)*0.5f;
                Check(x<=previousX+0.0001f,"Interpolated turn folds native mesh");previousX=x;
            }
            // Equal local positions in different rooms are NOT the same animation history.
            var animationType=Renderer.GetNestedType("Animation",All);
            var animation=Activator.CreateInstance(animationType,true);
            var roomA=(Room)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Room));
            var roomB=(Room)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Room));
            animationType.GetField("Room",All).SetValue(animation,roomA);
            var curves=(Array)animationType.GetField("Curves",All).GetValue(animation);
            var oldCurve=curves.GetValue(0);Step(oldCurve,0,0,1,0,40);Step(oldCurve,0,8,1,0,40);
            var selector=Renderer.GetMethod("CurveForDraw",All);
            Check(ReferenceEquals(oldCurve,selector.Invoke(null,new object[]{animation,roomA,0})),"Same-room history discarded");
            var newRoomCurve=selector.Invoke(null,new object[]{animation,roomB,0});
            Render(mesh,newRoomCurve,0,8,1,0,40,10,Vector2.zero);
            Near(8,(mesh.vertices[16].y+mesh.vertices[17].y)*0.5f);
            string project=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","..","..","..",".."));
            string art=Path.Combine(project,"mod","illustrations","radiance_feather.png");
            if(File.Exists(art))Preview(e,art,Path.Combine(project,"artifacts","soft-feather-preview.png"));
        } finally {Futile.atlasManager=previous;}
    }
    private static object P(double x,double y)=>Activator.CreateInstance(Point,All,null,new object[]{x,y},null);
    private static TriangleMesh Mesh(FAtlasElement e,bool mirror)=>(TriangleMesh)Renderer.GetMethod("CreateMesh",All).Invoke(null,new object[]{e,mirror});
    private static void Step(object f,double x,double y,double dx,double dy,double length)=>
        Dynamics.GetMethod("Step",All).Invoke(f,new object[]{P(x,y),P(dx,dy),length,true});
    private static void Render(TriangleMesh m,object f,double x,double y,double dx,double dy,float length,float width,Vector2 camera,float stacker=1f)=>
        Renderer.GetMethod("RenderFeather",All).Invoke(null,new object[]{m,f,P(x,y),P(dx,dy),length,width,stacker,camera});
    private static void Preview(FAtlasElement e,string art,string output)
    {
        using(var texture=new Bitmap(art))using(var image=new Bitmap(720,330))using(var g=System.Drawing.Graphics.FromImage(image)){
            g.Clear(System.Drawing.Color.FromArgb(35,40,49));
            string[] labels={"REST","MOVING","SETTLED"};
            for(int panel=0;panel<3;panel++){
                g.DrawString(labels[panel],SystemFonts.DefaultFont,Brushes.White,12+panel*240,12);
                for(int i=0;i<7;i++){
                    int pair=i/2;double angle=i==6?0:(i%2==0?-1:1)*(28-pair*9)*Math.PI/180;
                    double dx=Math.Cos(angle),dy=Math.Sin(angle),x=18+pair*5,y=0;
                    float length=i==6?51:37+pair*4;
                    var f=Activator.CreateInstance(Dynamics,true);Step(f,x,y,dx,dy,length);
                    if(panel>0){y=9;Step(f,x,y,dx,dy,length);}
                    if(panel==2)for(int frame=0;frame<180;frame++)Step(f,x,y,dx,dy,length);
                    var m=Mesh(e,i<6&&i%2==0);Render(m,f,x,y,dx,dy,length,length*0.25f,Vector2.zero);
                    Raster(m,texture,image,panel*240+8,180,2.7f);
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(output));image.Save(output);
        }
        Console.WriteLine("Native feather mesh preview: "+output);
    }
    private static void Raster(TriangleMesh m,Bitmap texture,Bitmap image,int ox,int oy,float scale)
    {
        foreach(var t in m.triangles){
            int[] ids={t.a,t.b,t.c};var p=new PointF[3];var uv=new Vector2[3];
            for(int i=0;i<3;i++){var v=m.vertices[ids[i]];p[i]=new PointF(ox+v.x*scale,oy-v.y*scale);uv[i]=m.UVvertices[ids[i]];}
            double d=(p[1].Y-p[2].Y)*(p[0].X-p[2].X)+(p[2].X-p[1].X)*(p[0].Y-p[2].Y);if(Math.Abs(d)<1e-8)continue;
            int x0=Math.Max(0,(int)Math.Floor(Math.Min(p[0].X,Math.Min(p[1].X,p[2].X))));
            int x1=Math.Min(image.Width-1,(int)Math.Ceiling(Math.Max(p[0].X,Math.Max(p[1].X,p[2].X))));
            int y0=Math.Max(0,(int)Math.Floor(Math.Min(p[0].Y,Math.Min(p[1].Y,p[2].Y))));
            int y1=Math.Min(image.Height-1,(int)Math.Ceiling(Math.Max(p[0].Y,Math.Max(p[1].Y,p[2].Y))));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                double a=((p[1].Y-p[2].Y)*(x+0.5-p[2].X)+(p[2].X-p[1].X)*(y+0.5-p[2].Y))/d;
                double b=((p[2].Y-p[0].Y)*(x+0.5-p[2].X)+(p[0].X-p[2].X)*(y+0.5-p[2].Y))/d,c=1-a-b;
                if(a<0||b<0||c<0)continue;
                int tx=Math.Max(0,Math.Min(texture.Width-1,(int)((a*uv[0].x+b*uv[1].x+c*uv[2].x)*texture.Width)));
                int ty=Math.Max(0,Math.Min(texture.Height-1,(int)((1-a*uv[0].y-b*uv[1].y-c*uv[2].y)*texture.Height)));
                var ink=texture.GetPixel(tx,ty);if(ink.A==0)continue;var old=image.GetPixel(x,y);double alpha=ink.A/255d;
                image.SetPixel(x,y,System.Drawing.Color.FromArgb(255,(int)(ink.R*alpha+old.R*(1-alpha)),(int)(ink.G*alpha+old.G*(1-alpha)),(int)(ink.B*alpha+old.B*(1-alpha))));
            }
        }
    }
    private static void Check(bool v,string m){if(!v)throw new Exception(m);}
    private static void Near(double a,double b){if(Math.Abs(a-b)>0.0001)throw new Exception($"expected {a}, got {b}");}
}
