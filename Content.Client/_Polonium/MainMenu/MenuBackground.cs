using System.Numerics;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.MainMenu;

public sealed partial class MenuBackground : Control
{
    private static readonly ProtoId<ShaderPrototype> Shader = "PoloniumMenuBackground";
    private const string TexturePath = "/Textures/_Polonium/Interface/MenuBackground/";
    private const string AsteroidsPath = "/Textures/Parallaxes/Asteroids.png";
    private static readonly string[] Textures = ["gas", "palette", "extents"];

    // Obraz składa się z bloków pikseli zajmujących cały ekran i jest zaprojektowany z myślą o takiej właśnie liczbie pikseli
    private static readonly Vector2 VirtualSize = new(640f, 360f);

    // Menu nie dostosowuje się do rozmiaru okna, więc w przypadku małych okien bloki pozostają tej samej wielkości
    private const float MinPixelScale = 3f;

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IResourceCache _cache = default!;

    private readonly ShaderInstance _shader;
    private readonly Texture _asteroids;
    private readonly TimeSpan _start;

    public MenuBackground()
    {
        IoCManager.InjectDependencies(this);

        _shader = _proto.Index(Shader).InstanceUnique();
        _shader.SetParameter("map1", LoadTexture("disk_map1"));
        _shader.SetParameter("map2", LoadTexture("disk_map2"));
        foreach (var name in Textures)
        {
            _shader.SetParameter(name, LoadTexture(name));
        }

        _asteroids = _cache.GetResource<TextureResource>(AsteroidsPath).Texture;
        _start = _timing.RealTime;
    }

    private Texture LoadTexture(string name)
    {
        return _cache.GetResource<TextureResource>($"{TexturePath}{name}.png").Texture;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (PixelSize.X <= 0 || PixelSize.Y <= 0)
            return;

        var time = _cfg.GetCVar(CCVars.ReducedMotion) ? 0f : (float)(_timing.RealTime - _start).TotalSeconds;
        var fit = MathF.Min(PixelSize.X / VirtualSize.X, PixelSize.Y / VirtualSize.Y);
        _shader.SetParameter("time", time);
        _shader.SetParameter("viewSize", (Vector2)PixelSize);
        _shader.SetParameter("pixelScale", MathF.Max(1f, MathF.Floor(MathF.Max(MinPixelScale * UIScale, fit) + 0.5f)));

        handle.UseShader(_shader);
        handle.DrawTextureRect(_asteroids, PixelSizeBox);
        handle.UseShader(null);
    }
}
