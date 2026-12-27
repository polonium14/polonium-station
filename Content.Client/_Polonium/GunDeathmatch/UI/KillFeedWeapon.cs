using System.Numerics;
using Content.Shared._Polonium.GunDeathmatch;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.GunDeathmatch.UI;

/// <summary>
/// The weapon of a kill as a light silhouette, so that a dark gun can be told apart on the dark chat.
/// It lies on a streak that runs from the killer to the victim.
/// </summary>
public sealed partial class KillFeedWeapon : KillFeedPicture
{
    private static readonly ProtoId<ShaderPrototype> Shader = "PoloniumKillFeedWeapon";

    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly WeaponSilhouette _silhouette;
    private readonly ShaderInstance _shader;
    private readonly Color _streakColor;
    private readonly Color _weaponColor;
    private readonly DrawVertexUV2DColor[] _streak = new DrawVertexUV2DColor[6];

    public KillFeedWeapon(EntityPrototype weapon, KillFeedTone tone)
    {
        IoCManager.InjectDependencies(this);

        MouseFilter = MouseFilterMode.Pass;
        ToolTip = weapon.Name;
        _silhouette = _entMan.System<GunDeathmatchSystem>().GetSilhouette(weapon);
        _shader = _proto.Index(Shader).Instance();
        (_streakColor, _weaponColor) = tone switch
        {
            KillFeedTone.Own => (Color.FromHex("#2489C7"), Color.White),
            KillFeedTone.Death => (Color.FromHex("#D0342A"), Color.FromHex("#FFE3DC")),
            KillFeedTone.Leader => (Color.FromHex("#C08A1E"), Color.FromHex("#FFF3D0")),
            _ => (Color.FromHex("#7E3D38"), Color.FromHex("#F3EAE4")),
        };
    }

    protected override Vector2i PictureSize => _silhouette.Crop.Size;
    protected override float Gap => 11f;
    protected override float Drop => 0f;
    protected override float Rise => 4f;

    protected override void Draw(DrawingHandleScreen handle)
    {
        DrawStreak(handle);
        base.Draw(handle);
    }

    private void DrawStreak(DrawingHandleScreen handle)
    {
        var (width, height) = (PixelSize.X, PixelSize.Y);
        var middle = height / 2f;
        var tip = width - middle;

        SetPoint(0, 0, middle, _streakColor.WithAlpha(0f));
        SetPoint(1, middle, 0, _streakColor.WithAlpha(0.25f));
        SetPoint(2, middle, height, _streakColor.WithAlpha(0.25f));
        SetPoint(3, tip, 0, _streakColor);
        SetPoint(4, tip, height, _streakColor);
        SetPoint(5, width, middle, _streakColor);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, Texture.White, _streak);
    }

    private void SetPoint(int index, float x, float y, Color color)
    {
        _streak[index] = new DrawVertexUV2DColor(new Vector2(x, y), color);
    }

    protected override void DrawPicture(DrawingHandleScreen handle, UIBox2 box)
    {
        handle.UseShader(_shader);
        foreach (var texture in _silhouette.Layers)
        {
            handle.DrawTextureRectRegion(texture, box, _silhouette.Crop, _weaponColor);
        }

        handle.UseShader(null);
    }
}

/// <param name="Crop">The part of the sprite that is not empty.</param>
public sealed record WeaponSilhouette(List<Texture> Layers, UIBox2i Crop);
