using System.Linq;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;

namespace Content.Server._BRatbite.Cybercredits;

[AdminCommand(AdminFlags.Admin)]
public sealed class CybercreditsCommand : LocalizedEntityCommands
{
    [Dependency] private readonly IPlayerLocator _playerLocator = default!;
    [Dependency] private readonly IPlayerManager _players = default!;
    [Dependency] private readonly CybercreditSystem _cybercredits = default!;

    public override string Command => "cybercredits";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 2 or > 3)
        {
            shell.WriteLine(Help);
            return;
        }

        var action = args[0].ToLowerInvariant();
        int amount = 0;
        if (action is "set" or "add")
        {
            if (args.Length != 3 || !int.TryParse(args[2], out amount))
            {
                shell.WriteLine(Help);
                return;
            }
        }
        else if (action != "get")
        {
            shell.WriteLine(Help);
            return;
        }

        var data = await _playerLocator.LookupIdByNameOrIdAsync(args[1].Trim());
        if (data == null)
        {
            shell.WriteError(Loc.GetString("cmd-cybercredits-player-not-found", ("player", args[1])));
            return;
        }

        int? balance = action switch
        {
            "set" => await _cybercredits.SetBalance(data.UserId, amount),
            "add" => await _cybercredits.AddBalance(data.UserId, amount),
            _ => await _cybercredits.GetStoredBalance(data.UserId),
        };

        if (balance == null)
        {
            shell.WriteError(Loc.GetString("cmd-cybercredits-player-not-found", ("player", args[1])));
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-cybercredits-balance", ("player", data.Username), ("balance", balance.Value)));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromOptions(["get", "set", "add"]),
            2 => CompletionResult.FromHintOptions(_players.Sessions.Select(s => s.Name), Loc.GetString("cmd-cybercredits-hint-player")),
            3 => CompletionResult.FromHint(Loc.GetString("cmd-cybercredits-hint-amount")),
            _ => CompletionResult.Empty,
        };
    }
}
