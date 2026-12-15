using System.Threading;
using Content.Goobstation.Common.Speech;
using Content.Server.Administration.Commands;
using Content.Server.Administration.Components;
using System.Numerics;
using System.Threading;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Clothing.Systems;
using Content.Server.Electrocution;
using Content.Server.Explosion.EntitySystems;
using Content.Server.GhostKick;
using Content.Server.Nutrition.EntitySystems;
using Content.Server.Physics.Components;
using Content.Server.Pointing.Components;
using Content.Server.Polymorph.Systems;
using Content.Server.Popups;
using Content.Server.Roles;
using Content.Server.Speech.Components;
using Content.Server.Storage.EntitySystems;
using Content.Server.Tabletop;
using Content.Server.Tabletop.Components;
using Content.Shared.Actions;
using Content.Server.Temperature.Components;
using Content.Shared._Goobstation.Wizard.Traps;
using Content.Shared.Administration;
using Content.Shared.Administration.Components;
using Content.Shared.Administration.Systems;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Clothing.Components;
using Content.Shared.Clumsy;
using Content.Shared.Cluwne;
using Content.Shared.Damage.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Electrocution;
using Content.Shared.Gravity;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Content.Shared.Medical;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Slippery;
using Content.Shared.Storage.Components;
using Content.Shared.Tabletop.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Utility;
using System.Numerics;
using System.Threading;
using Timer = Robust.Shared.Timing.Timer;
using Content.Server.Speech.EntitySystems;
using Content.Shared.Polymorph;
using Content.Shared.Speech.Components;
using Content.Shared.Temperature.Components;
using Robust.Shared.Spawners;
using Content.Server.Administration.Managers;

namespace Content.Server._BRatbite.Administration.Systems;

public sealed partial class RatbiteAdminVerbSystem
{
    [Dependency] private readonly IAdminManager _adminManager = default!;
    [Dependency] private readonly SharedTransformSystem _transformSystem = default!;

    private void AddSmiteVerbs(GetVerbsEvent<Verb> args)
    {
        if (!TryComp(args.User, out ActorComponent? actor))
            return;

        var player = actor.PlayerSession;

        if (!_adminManager.HasAdminFlag(player, AdminFlags.Fun))
            return;

        // 1984.
        if (HasComp<MapComponent>(args.Target) || HasComp<MapGridComponent>(args.Target))
            return;

        var bluespaceName = Loc.GetString("admin-smite-bluespace-lifeline-name").ToLowerInvariant();
        Verb bluespace = new()
        {
            Text = bluespaceName,
            Category = VerbCategory.Smite,
            Icon = new SpriteSpecifier.Rsi(new("/Textures/_Goobstation/Effects/bluespace_lifeline.rsi"), new("bluespace_lifeline")),
            Act = () =>
            {
                var coords = _transformSystem.GetMapCoordinates(args.Target);
                EntityManager.QueueDeleteEntity(args.Target);
                EntityManager.PredictedSpawn("BluespaceLifeline", coords);
            },
            Impact = LogImpact.Extreme,
            Message = string.Join(": ", bluespaceName, Loc.GetString("admin-smite-bluespace-lifeline-description"))
        };
        args.Verbs.Add(bluespace);

        var redspaceName = Loc.GetString("admin-smite-redspace-lifeline-name").ToLowerInvariant();
        Verb redspace = new()
        {
            Text = redspaceName,
            Category = VerbCategory.Smite,
            Icon = new SpriteSpecifier.Rsi(new("/Textures/_Goobstation/Effects/redspace_lifeline.rsi"), new("redspace_lifeline")),
            Act = () =>
            {
                var coords = _transformSystem.GetMapCoordinates(args.Target);
                EntityManager.QueueDeleteEntity(args.Target);
                EntityManager.PredictedSpawn("RedspaceLifeline", coords);
            },
            Impact = LogImpact.Extreme,
            Message = string.Join(": ", redspaceName, Loc.GetString("admin-smite-redspace-lifeline-description"))
        };
        args.Verbs.Add(redspace);
    }
}
