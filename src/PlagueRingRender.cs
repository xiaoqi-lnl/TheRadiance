using UnityEngine;

namespace TheRadiance;

// Draw after LevelColor's creature/shadow grab, using its native object mask to
// stay behind characters. Private facet types isolate these material overrides
// from the game's real background sprites. No global shader state is changed.
internal static class PlagueRingRender
{
    private static readonly FFacetType ImageFacets = FFacetType.CreateFacetType(
        "RadianceRingImage", 2, 2, 4, (stage, type, atlas, shader) => new ImageLayer(stage, type, atlas, shader));
    private static readonly FFacetType MeshFacets = FFacetType.CreateFacetType(
        "RadianceRingMesh", 192, 192, 384, (stage, type, atlas, shader) => new MeshLayer(stage, type, atlas, shader));

    internal sealed class Image : FSprite
    {
        internal Image(FAtlasElement element, FShader maskShader) : base(element)
        {
            _facetType = ImageFacets;
            shader = maskShader;
        }
    }

    internal sealed class Mesh : TriangleMesh
    {
        internal Mesh(TriangleMesh.Triangle[] triangles, FShader maskShader)
            : base("Futile_White", triangles, false, false)
        {
            _facetType = MeshFacets;
            shader = maskShader;
        }
    }

    private static void Configure(Material material)
    {
        // Mark the overlay as farther than terrain, but retain _GrabTexture's
        // creature silhouette. Preserve texture RGB and normal alpha blending.
        // A range marker should remain readable against back walls too.
        material.SetTexture("_LevelTex", Texture2D.whiteTexture);
        material.SetTexture("_SlopedTerrainMask", Texture2D.blackTexture);
    }

    private sealed class ImageLayer : FQuadRenderLayer
    {
        internal ImageLayer(FStage stage, FFacetType type, FAtlas atlas, FShader shader)
            : base(stage, type, atlas, shader) { Configure(_material); }
    }

    private sealed class MeshLayer : FTriangleRenderLayer
    {
        internal MeshLayer(FStage stage, FFacetType type, FAtlas atlas, FShader shader)
            : base(stage, type, atlas, shader) { Configure(_material); }
    }
}
