using HarmonyLib;
using Robust.Shared.Console;
using Robust.Shared.Toolshed;
using Robust.Shared.Toolshed.Errors;
using Robust.Shared.Utility;

namespace Content.Server._BRatbite.Security;

public static class ToolshedSessionGuard
{
    private const string HarmonyId = "ratbite.toolshed-session-guard";

    private static bool _applied;
    private static ISawmill? _log;

    public static void Apply(ISawmill log)
    {
        if (_applied)
            return;

        _log = log;
        var harmony = new Harmony(HarmonyId);

        var invoke = AccessTools.Method(typeof(ToolshedManager), nameof(ToolshedManager.InvokeCommand),
            new[] { typeof(IInvocationContext), typeof(string), typeof(object), typeof(object).MakeByRefType() });
        var completions = AccessTools.Method(typeof(ToolshedManager), nameof(ToolshedManager.GetCompletions),
            new[] { typeof(IInvocationContext), typeof(string) });

        if (invoke == null || completions == null)
        {
            log.Error("ToolshedSessionGuard: could not find Toolshed invoke methods, exploit guard NOT applied.");
            return;
        }

        harmony.Patch(invoke, prefix: new HarmonyMethod(typeof(ToolshedSessionGuard), nameof(InvokePrefix)));
        harmony.Patch(completions, prefix: new HarmonyMethod(typeof(ToolshedSessionGuard), nameof(CompletionsPrefix)));

        _applied = true;
        log.Info("ToolshedSessionGuard: detached player contexts can no longer run Toolshed commands.");
    }

    public static bool IsDetached(IInvocationContext ctx)
    {
        return ctx.User != null && ctx.Session == null;
    }

    public static bool InvokePrefix(IInvocationContext ctx, string command, ref object? result, ref bool __result)
    {
        if (!IsDetached(ctx))
            return true;

        _log?.Warning($"Blocked Toolshed command from detached session {ctx.User}: {command}");

        ctx.ClearErrors();
        ctx.ReportError(new DetachedSessionError());
        result = null;
        __result = false;
        return false;
    }

    public static bool CompletionsPrefix(IInvocationContext ctx, ref CompletionResult? __result)
    {
        if (!IsDetached(ctx))
            return true;

        __result = null;
        return false;
    }

    public sealed class DetachedSessionError : ConError
    {
        public override FormattedMessage DescribeInner()
        {
            return FormattedMessage.FromUnformatted("Your session is not ready to run commands.");
        }
    }
}
