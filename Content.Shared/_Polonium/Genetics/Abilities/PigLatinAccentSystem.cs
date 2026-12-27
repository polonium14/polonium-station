using Content.Shared.Speech.EntitySystems;
using Content.Shared.Speech;
using System.Text.RegularExpressions;

namespace Content.Shared._Polonium.Genetics.Abilities;

public sealed partial class PigLatinAccentSystem : RelayAccentSystem<PigLatinAccentComponent>
{
    private const string Suffix = "ay";

    // the consonants before the first vowel, including the polish ones, and the rest of the word
    private static readonly Regex Word = new(@"\b([^\W\d_aeiouyąęóAEIOUYĄĘÓ]*)([aeiouyąęóAEIOUYĄĘÓ]\w*)", RegexOptions.Compiled);

    protected override void OnAccent(Entity<PigLatinAccentComponent> ent, ref AccentGetEvent args)
    {
        args.Message = Word.Replace(args.Message, Convert);
    }

    private static string Convert(Match match)
    {
        var start = match.Groups[1].Value;
        var rest = match.Groups[2].Value;
        if (match.Length < 2)
            return match.Value;

        // everything is shouted
        if (match.Value == match.Value.ToUpperInvariant())
            return rest + start + Suffix.ToUpperInvariant();

        if (start.Length > 0 && char.IsUpper(start[0]))
            rest = rest[..1].ToUpperInvariant() + rest[1..];

        return rest + start.ToLowerInvariant() + Suffix;
    }
}
