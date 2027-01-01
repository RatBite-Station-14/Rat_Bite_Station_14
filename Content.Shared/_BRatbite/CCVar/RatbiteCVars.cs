using Robust.Shared.Configuration;

namespace Content.Shared._BRatbite.CCVar;

[CVarDefs]
public sealed partial class RatbiteCVars
{
    /// <summary>
    ///     Alt server to connect to (Default is ratbite 2)
    /// </summary>
    public static readonly CVarDef<string> AltServerIP =
        CVarDef.Create("misc.alt_server_ip", "136.243.32.120", CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    ///     Alt server port to connect to (Default is ratbite 2)
    /// </summary>
    public static readonly CVarDef<int> AltServerPort =
        CVarDef.Create("misc.alt_server_port", 25503, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    ///     How many seconds between requests
    /// </summary>
    public static readonly CVarDef<int> PopCountRefreshSeconds =
        CVarDef.Create("misc.pop_count_refresh_seconds", 60, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<string> AltServerName =
        CVarDef.Create("misc.alt_server_name", "Ratbite 2", CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> GridSlimeCountCap =
        CVarDef.Create("xenobiology.breeding_population_cap", 80, CVar.SERVERONLY);

    public static readonly CVarDef<float> PointerScale = CVarDef.Create("accessibility.pointer_scale", 1f, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<bool> PointerOutline = CVarDef.Create("accessibility.pointer_outline", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    public static readonly CVarDef<bool> CybercreditsEnabled =
        CVarDef.Create("cybercredits.enabled", false, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> CybercreditsBalanceMin =
        CVarDef.Create("cybercredits.balance_min", -100000, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> CybercreditsBalanceMax =
        CVarDef.Create("cybercredits.balance_max", 100000, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<int> CybercreditsRoundCap =
        CVarDef.Create("cybercredits.round_cap", 1000, CVar.SERVER | CVar.REPLICATED);

    public static readonly CVarDef<float> CybercreditsDepositFee =
        CVarDef.Create("cybercredits.deposit_fee", 0.9f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    ///     Autofill criminal records based on player DB. Disable for tests.
    /// </summary>
    public static readonly CVarDef<bool> CriminalRecordEnabled =
        CVarDef.Create("criminal_record.enabled", true, CVar.SERVERONLY);
}
