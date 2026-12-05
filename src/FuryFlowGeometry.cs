using System;
using UnityEngine;

namespace TheRadiance;

// Original screen-space flowing bands shaped from the 21 serialized Fury shard
// placements. No Hollow Knight image or texture data is shipped or sampled.
internal static class FuryFlowGeometry
{
    internal const int FragmentCount = 21;
    internal const int BranchesPerFragment = 3;
    internal const int LongPathCount = FragmentCount * BranchesPerFragment;
    internal const int EdgeStripeCount = 32;
    internal const int TopBottomStripeCount = 10;
    internal const int SideStripeCount = 6;
    internal const int PathCount = LongPathCount + EdgeStripeCount;
    internal const int Segments = 20;
    internal const int VerticesPerPath = (Segments + 1) * 4;
    internal const float MaxAlpha = .18f;

    private const float RootX = .24f, RootY = -.04f, RootScale = 1.5265f;
    private const float InnerX = -.224062f, InnerY = .03784f, InnerScale = 2.507389f;
    private const float OuterX = -.33f, OuterY = .63f, OuterScale = 2.618071f;
    private const float RefHeight = 17.4213276f;

    private readonly struct Pose
    {
        internal readonly float X, Y, Angle, ScaleX, ScaleY;
        internal readonly bool Outer;
        internal Pose(float x, float y, float angle, float scaleX, float scaleY, bool outer)
        { X=x; Y=y; Angle=angle; ScaleX=scaleX; ScaleY=scaleY; Outer=outer; }
    }

    // Positions, angles and scales from resources.assets:_GameCameras/HudCamera/fury_effects_v2.
    // The first 14 sprites belong to the inner transform group; the final 7 to the outer.
    private static readonly Pose[] Poses = {
        new(-5.14f,.74f,-3.5635f,1.0631f,1.2626f,false), new(-3.53f,2.65f,-37.9465f,.9921f,1.3399f,false),
        new(-1.03f,3.33f,-66.1121f,.8145f,1.4857f,false), new(.77f,3.43f,-113.3707f,.7542f,-.9872f,false),
        new(2.35f,3.09f,-132.4685f,.7542f,-.9872f,false), new(3.63f,2.04f,-160.538f,.7542f,-.9872f,false),
        new(4.25f,.25f,-170.266f,.9093f,1.0964f,false), new(3.88f,-1.41f,-211.8044f,.9152f,-1.1476f,false),
        new(-2.48f,-3.52f,-311.3124f,.9152f,-1.1868f,false), new(-4.11f,-2.28f,-316.515f,.9152f,1.3371f,false),
        new(-4.81f,-1.07f,-338.6275f,.7239f,1.1321f,false), new(-.76f,-3.23f,-282.5363f,.8592f,-.9237f,false),
        new(.08f,-3.4f,-252.4799f,.8592f,1.1052f,false), new(2.44f,-2.94f,-239.3549f,.8592f,-1.3738f,false),
        new(-3.0317f,-2.3967f,-310.0344f,.8127f,1.2632f,true), new(-3.7829f,2.689f,323.818f,.8274f,1.0708f,true),
        new(-4.7173f,-.4142f,351.133f,1.046f,-1.1226f,true), new(3.0457f,-3.8731f,-227.8205f,.8601f,1.2531f,true),
        new(4.62f,-.9153f,-190.0231f,.862f,-.9338f,true), new(2.7789f,1.9046f,-123.6665f,.7704f,1.6981f,true),
        new(-2.2394f,3.8709f,-61.118f,1.0056f,1.4431f,true)
    };

    internal static TriangleMesh.Triangle[] CreateTriangles()
    {
        var triangles = new TriangleMesh.Triangle[PathCount * Segments * 6];
        for (int path = 0; path < PathCount; path++)
        {
            int vertex = path * VerticesPerPath, tri = path * Segments * 6;
            for (int i = 0; i < Segments; i++)
            {
                int v = vertex + i * 4, t = tri + i * 6;
                triangles[t] = new TriangleMesh.Triangle(v, v + 1, v + 4);
                triangles[t + 1] = new TriangleMesh.Triangle(v + 1, v + 5, v + 4);
                triangles[t + 2] = new TriangleMesh.Triangle(v + 1, v + 2, v + 5);
                triangles[t + 3] = new TriangleMesh.Triangle(v + 2, v + 6, v + 5);
                triangles[t + 4] = new TriangleMesh.Triangle(v + 2, v + 3, v + 6);
                triangles[t + 5] = new TriangleMesh.Triangle(v + 3, v + 7, v + 6);
            }
        }
        return triangles;
    }

    internal static void BuildPath(int pathIndex, float width, float height, float time,
        Vector2[] vertices, Color[] colors)
        => BuildPath(pathIndex, width, height, time, vertices, colors, 0);

    internal static void BuildPaths(float width, float height, float time, Vector2[] vertices, Color[] colors)
    {
        int total = PathCount * VerticesPerPath;
        if (vertices == null || vertices.Length != total || colors == null || colors.Length != total)
            throw new ArgumentException("Fury flow vertex buffers have an unexpected size.");
        for (int path = 0; path < PathCount; path++)
            BuildPath(path, width, height, time, vertices, colors, path * VerticesPerPath);
    }

    internal static void ScaleVertexAlpha(Color[] colors, float opacity)
    {
        if (colors == null) throw new ArgumentNullException(nameof(colors));
        for (int i = 0; i < colors.Length; i++)
        {
            Color color = colors[i];
            color.a *= opacity;
            colors[i] = color;
        }
    }

    private static void BuildPath(int pathIndex, float width, float height, float time,
        Vector2[] vertices, Color[] colors, int vertexOffset)
    {
        if (pathIndex < 0 || pathIndex >= PathCount) throw new ArgumentOutOfRangeException(nameof(pathIndex));
        if (vertices == null || vertices.Length < vertexOffset + VerticesPerPath ||
            colors == null || colors.Length < vertexOffset + VerticesPerPath)
            throw new ArgumentException("Fury flow path buffers have an unexpected size.");

        if (pathIndex < LongPathCount)
            BuildLongPath(pathIndex, width, height, time, vertices, colors, vertexOffset);
        else
            BuildEdgeStripe(pathIndex - LongPathCount, width, height, time, vertices, colors, vertexOffset);
    }

    private static void BuildLongPath(int pathIndex, float width, float height, float time,
        Vector2[] vertices, Color[] colors, int vertexOffset)
    {
        int fragment = pathIndex / BranchesPerFragment;
        int branch = pathIndex % BranchesPerFragment;
        Pose pose = Poses[fragment];
        float groupX = pose.Outer ? OuterX : InnerX, groupY = pose.Outer ? OuterY : InnerY;
        float groupScale = pose.Outer ? OuterScale : InnerScale;
        float worldX = RootX + RootScale * (groupX + groupScale * pose.X);
        float worldY = RootY + RootScale * (groupY + groupScale * pose.Y);
        float ppu = height / RefHeight;
        Vector2 center = new(width * .5f, height * .5f);
        Vector2 anchor = center + new Vector2(worldX, worldY) * ppu;
        Vector2 ray = anchor - center;
        if (ray.sqrMagnitude < 1f) ray = new Vector2(Mathf.Cos(pose.Angle * Mathf.Deg2Rad), Mathf.Sin(pose.Angle * Mathf.Deg2Rad));
        Vector2 direction = ray.normalized;
        float edge = Mathf.Min(Mathf.Abs((width * .5f) / Mathf.Max(.0001f, Mathf.Abs(direction.x))),
            Mathf.Abs((height * .5f) / Mathf.Max(.0001f, Mathf.Abs(direction.y))));
        Vector2 perpendicular = new(-direction.y, direction.x);

        float seed = Mathf.Abs(Mathf.Sin((fragment + 1) * 12.9898f + pose.Angle * .0174533f));
        float branchSide = branch == 1 ? 1f : branch == 2 ? -1f : 0f;
        float branchAngle = branchSide * (.012f + seed * .028f);
        Vector2 branchDir = new(Mathf.Cos(branchAngle) * direction.x - Mathf.Sin(branchAngle) * direction.y,
            Mathf.Sin(branchAngle) * direction.x + Mathf.Cos(branchAngle) * direction.y);
        Vector2 branchPerp = new(-branchDir.y, branchDir.x);
        float endRatio = branch == 0 ? .19f + seed * .09f : .34f + branch * .045f + seed * .05f;
        float widthScale = branch == 0 ? 1f : branch == 1 ? .62f : .43f;
        float halfWidth = height * (.009f + .015f * seed) * widthScale;
        float wiggle = height * (.010f + .018f * (1f - seed));
        float phase = pose.Angle * Mathf.Deg2Rad + branch * 1.7f + time * .72f;

        for (int step = 0; step <= Segments; step++)
        {
            float t = step / (float)Segments;
            float radius = Mathf.Lerp(edge + height * .035f, edge * endRatio, t);
            float wave = Mathf.Sin(t * (2.2f + seed * 1.6f) + phase) * wiggle * (float)Math.Sin(Math.PI * t);
            float fork = branch == 0 ? 0f : branchSide * height * .04f * t * t;
            Vector2 line = center + branchDir * radius + branchPerp * (wave + fork);
            float widthWave = .78f + .22f * Mathf.Sin(t * 8f + phase * .6f);
            float w = halfWidth * widthWave;
            int v = vertexOffset + step * 4;
            vertices[v] = line - branchPerp * w;
            vertices[v + 1] = line - branchPerp * (w * .42f);
            vertices[v + 2] = line + branchPerp * (w * .42f);
            vertices[v + 3] = line + branchPerp * w;

            float ends = Mathf.SmoothStep(0f, 1f, t / .13f) * Mathf.SmoothStep(0f, 1f, (1f - t) / .22f);
            float baseAlpha = MaxAlpha * ends * (branch == 0 ? 1f : branch == 1 ? .6f : .46f);
            colors[v] = new Color(244f / 255f, 160f / 255f, 74f / 255f, 0f);
            colors[v + 1] = new Color(244f / 255f, 160f / 255f, 74f / 255f, baseAlpha * .68f);
            colors[v + 2] = new Color(244f / 255f, 160f / 255f, 74f / 255f, baseAlpha);
            colors[v + 3] = new Color(244f / 255f, 160f / 255f, 74f / 255f, 0f);
        }
    }

    private static void BuildEdgeStripe(int stripeIndex, float width, float height, float time,
        Vector2[] vertices, Color[] colors, int vertexOffset)
    {
        bool top = stripeIndex < TopBottomStripeCount;
        bool bottom = stripeIndex >= TopBottomStripeCount && stripeIndex < 2 * TopBottomStripeCount;
        bool left = stripeIndex >= 2 * TopBottomStripeCount &&
            stripeIndex < 2 * TopBottomStripeCount + SideStripeCount;
        int ordinal = top ? stripeIndex : bottom ? stripeIndex - TopBottomStripeCount :
            left ? stripeIndex - 2 * TopBottomStripeCount : stripeIndex - 2 * TopBottomStripeCount - SideStripeCount;
        float normalExtent = top || bottom ? height : width;
        float tangentExtent = top || bottom ? width : height;
        float seed = Mathf.Abs(Mathf.Sin((stripeIndex + 7) * 19.193f));
        float along = (ordinal + .5f) / (top || bottom ? TopBottomStripeCount : SideStripeCount);
        float length = normalExtent * (.04f + .05f * seed);
        float startInset = normalExtent * .005f;
        float halfWidth = Mathf.Min(width, height) * (.002f + .0015f * seed);
        float bend = tangentExtent * (.002f + .004f * (1f - seed));
        float normalRipple = normalExtent * .002f;
        float phase = seed * Mathf.PI * 2f + time * .7f;
        float maxAlpha = MaxAlpha * .68f;

        for (int step = 0; step <= Segments; step++)
        {
            float t = step / (float)Segments;
            float arc = (float)Math.Sin(Math.PI * t);
            float tangent = along * tangentExtent + bend * arc * (float)Math.Sin(t * (1.6f + seed) + phase);
            float distance = startInset + length * t + normalRipple * arc * (float)Math.Sin(t * 2.4f + phase);
            Vector2 center;
            Vector2 across;
            if (top)
            {
                center = new Vector2(tangent, height - distance);
                across = Vector2.right;
            }
            else if (bottom)
            {
                center = new Vector2(tangent, distance);
                across = Vector2.right;
            }
            else if (left)
            {
                center = new Vector2(distance, tangent);
                across = Vector2.up;
            }
            else
            {
                center = new Vector2(width - distance, tangent);
                across = Vector2.up;
            }

            float widthWave = .86f + .14f * Mathf.Sin(t * 4f + phase * .5f);
            float w = halfWidth * widthWave;
            int v = vertexOffset + step * 4;
            vertices[v] = center - across * w;
            vertices[v + 1] = center - across * (w * .42f);
            vertices[v + 2] = center + across * (w * .42f);
            vertices[v + 3] = center + across * w;

            float ends = Mathf.SmoothStep(0f, 1f, t / .16f) * Mathf.SmoothStep(0f, 1f, (1f - t) / .24f);
            colors[v] = new Color(244f / 255f, 160f / 255f, 74f / 255f, 0f);
            colors[v + 1] = new Color(244f / 255f, 160f / 255f, 74f / 255f, maxAlpha * ends * .68f);
            colors[v + 2] = new Color(244f / 255f, 160f / 255f, 74f / 255f, maxAlpha * ends);
            colors[v + 3] = new Color(244f / 255f, 160f / 255f, 74f / 255f, 0f);
        }
    }

    internal static bool IsCovered(float width, float height, float normalizedX, float normalizedY)
    {
        var points = new Vector2[VerticesPerPath];
        var colors = new Color[VerticesPerPath];
        Vector2 test = new(width * normalizedX, height * normalizedY);
        for (int path = 0; path < PathCount; path++)
        {
            BuildPath(path, width, height, 0f, points, colors);
            for (int i = 0; i < Segments; i++)
            {
                int v = i * 4, n = v + 4;
                if (Inside(test, points[v], points[v+1], points[n+1]) ||
                    Inside(test, points[v], points[n+1], points[n]) ||
                    Inside(test, points[v+1], points[v+2], points[n+2]) ||
                    Inside(test, points[v+1], points[n+2], points[n+1]) ||
                    Inside(test, points[v+2], points[v+3], points[n+3]) ||
                    Inside(test, points[v+2], points[n+3], points[n+2])) return true;
            }
        }
        return false;
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float s = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
        float t = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        float u = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x);
        return (s >= 0f && t >= 0f && u >= 0f) || (s <= 0f && t <= 0f && u <= 0f);
    }
}
