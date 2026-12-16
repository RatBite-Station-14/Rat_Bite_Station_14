using System;
using Content.Shared.Verbs;

namespace Content.Server._BRatbite.Administration.Systems;

public sealed partial class RatbiteAdminVerbSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GetVerbsEvent<Verb>>(GetVerbs);
    }

    private void GetVerbs(GetVerbsEvent<Verb> args)
    {
        AddSmiteVerbs(args);
    }
}
