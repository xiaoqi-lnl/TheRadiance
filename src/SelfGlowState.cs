using UnityEngine;

namespace TheRadiance;

internal sealed class SelfGlowState
{
    private readonly PlayerGraphics graphics;
    private readonly Player owner;
    private readonly RainWorldGame owningGame;
    private Room boundRoom;
    private LightSource light;
    private bool ownsLight;
    private float borrowedSetRadius;

    internal SelfGlowState(PlayerGraphics graphics)
    {
        this.graphics = graphics;
        owner = graphics?.owner as Player;
        owningGame = owner?.room?.game;
    }

    internal PlayerGraphics Graphics => graphics;
    internal Player Owner => owner;

    internal bool BelongsTo(RainWorldGame game) => ReferenceEquals(owningGame, game) || boundRoom?.game == game || owner?.room?.game == game;

    internal void Update(PlayerGraphics graphics, int tier, bool eligible, bool frozen,
        float tier1To3Radius, float tier4To6Radius, float tier7To9Radius, float tier10Radius)
    {
        Player player = graphics?.owner as Player;
        Room room = player?.room;
        if (boundRoom != null && boundRoom != room) Clear();
        bool canMaintain = SelfGlowRules.CanMaintain(eligible, room != null, player?.dead == true,
            player?.inShortcut == true, player?.enteringShortCut.HasValue == true,
            player?.DreamState == true, player?.mainBodyChunk != null);
        if (!canMaintain)
        {
            Clear();
            return;
        }
        if (frozen) return;

        float radius = SelfGlowRules.RadiusForTier(tier, tier1To3Radius, tier4To6Radius, tier7To9Radius, tier10Radius);
        LightSource native = graphics.lightSource;
        if (native != null && !native.slatedForDeletetion && native.room == room)
        {
            if (!ReferenceEquals(light, native) || ownsLight)
            {
                Clear();
                light = native;
                ownsLight = false;
                boundRoom = native.room;
                borrowedSetRadius = SelfGlowRules.EffectiveBorrowRadius(native.setRad, native.Rad);
            }
            light.setPos = player.mainBodyChunk.pos;
            light.setRad = radius;
            light.stayAlive = true;
            return;
        }

        if (light != null && !ownsLight) Clear();
        if (room.Darkness(player.mainBodyChunk.pos) <= 0f)
        {
            Clear();
            return;
        }
        if (light == null || light.slatedForDeletetion || light.room != room)
        {
            Clear();
            Color slugcat = ModManager.MSC && player.SlugCatClass?.value == "Slugpup"
                ? player.ShortCutColor()
                : PlayerGraphics.SlugcatColor(graphics.CharacterForColor);
            light = new LightSource(player.mainBodyChunk.pos, false, Color.Lerp(Color.white, slugcat, 0.5f), player)
            {
                requireUpKeep = true,
                noGameplayImpact = true
            };
            room.AddObject(light);
            boundRoom = room;
            ownsLight = true;
        }
        light.stayAlive = true;
        light.setPos = player.mainBodyChunk.pos;
        light.setRad = radius;
        light.setAlpha = 1f;
    }

    internal void Clear()
    {
        if (light != null)
        {
            if (ownsLight)
            {
                if (!light.slatedForDeletetion) light.Destroy();
            }
            else if (!light.slatedForDeletetion)
            {
                light.setRad = borrowedSetRadius;
            }
        }
        light = null;
        boundRoom = null;
        ownsLight = false;
        borrowedSetRadius = 0f;
    }
}
