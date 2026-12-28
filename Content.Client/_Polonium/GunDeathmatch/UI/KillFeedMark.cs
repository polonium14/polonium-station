using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.GunDeathmatch.UI;

/// <summary>
/// A small sign next to a name in the kill feed.
/// </summary>
public sealed partial class KillFeedMark : KillFeedPicture
{
    [Dependency] private IEntityManager _entMan = default!;

    private readonly Texture _texture;

    public KillFeedMark(string mark)
    {
        IoCManager.InjectDependencies(this);

        MouseFilter = MouseFilterMode.Ignore;
        _texture = _entMan.System<SpriteSystem>().Frame0(new SpriteSpecifier.Rsi(GunDeathmatchSystem.FeedIcons, mark));
    }

    protected override Vector2i PictureSize => _texture.Size;

    protected override void DrawPicture(DrawingHandleScreen handle, UIBox2 box)
    {
        handle.DrawTextureRect(_texture, box);
    }
}
