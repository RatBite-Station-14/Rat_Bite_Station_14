using Content.Shared.StatusEffectNew;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;
using Robust.Shared.Toolshed;
using Robust.Shared.Toolshed.Syntax;
using Robust.Shared.Toolshed.TypeParsers;

namespace Content.Server.Toolshed.TypeParsers.StatusEffects;

public sealed class StatusEffectCompletionParser : CustomCompletionParser<EntProtoId>
{
    [Dependency] private readonly IEntitySystemManager _sysMan = default!;
    public override CompletionResult? TryAutocomplete(ParserContext ctx, CommandArgument? arg)
    {
        var effects = _sysMan.GetEntitySystem<StatusEffectsSystem>(); // Ratbite: Edits to this to make it function with non-static StatusEffectPrototypes without porting 3 entire Wizden reworks. Overwrite as desired if goob ever ports them.
        return CompletionResult.FromHintOptions(effects.StatusEffectPrototypes, GetArgHint(arg));
    }
}
