using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Server.Players.PlayTimeTracking;
using Content.Server.Radio.EntitySystems;
using Content.Shared.Database;
using Content.Shared.Inventory;
using Content.Shared.Radio;
using Robust.Shared.Asynchronous;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._BRatbite.PermaBrig
{
    /// <summary>
    /// Handles getting and setting values in database for perma sentences
    /// Modified version of GoobStations ServerCurrencyManager
    /// </summary>
    public sealed class PermaBrigManager
    {
        [Dependency] private readonly IServerDbManager _db = default!;
        [Dependency] private readonly ITaskManager _task = default!;
        [Dependency] private readonly IEntityManager _entManager = default!;
        [Dependency] private readonly IAdminLogManager _adminLogger = default!;
        [Dependency] private readonly ILogManager _logManager = default!;

        public sealed class PrisonerData
        {
            public int BrigTime { get; set; }
            public bool Inpatient { get; set; }
            public bool Dirty { get; set; }
        }

        private readonly List<Task> _pendingSaveTasks = new();
        private readonly Dictionary<NetUserId, PrisonerData> _cachedPrisoners = new();

        private ProtoId<RadioChannelPrototype> SecurityChannel = "Security";

        public void Shutdown()
        {
            _task.BlockWaitOnTask(Task.WhenAll(_pendingSaveTasks));
        }

        private ISawmill? _sawmillInstance;
        private ISawmill _sawmill => _sawmillInstance ??= _logManager.GetSawmill("server_permabrig");

        public void Initialize()
        {
        }

        /// <summary>
        /// Adds perma minutes to a player.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="minutes">The number of minutes to add in perma.</param>
        /// <returns>An integer containing the new total of minutes to serve.</returns>
        public int AddBrigTime(NetUserId userId, int minutes)
        {
            if (_cachedPrisoners.TryGetValue(userId, out var prisonerData))
            {
                prisonerData.BrigTime += minutes;
                prisonerData.Dirty = true;
                _sawmill.Info($"Added {minutes} minutes to {userId} sentence. Current sentence: {prisonerData.BrigTime}");
                return prisonerData.BrigTime;
            }

            var newTotal = ModifyBrigTime(userId, minutes);
            _sawmill.Info($"Added {minutes} minutes to {userId} sentence. Current sentence: {newTotal}");
            return newTotal;
        }

        public bool ShouldPlayerBeBrigged(ICommonSession session)
        {
            return GetBrigTime(session.UserId) != 0;
        }

        public void UpdateTimeServed(TimeSpan time, ICommonSession session)
        {
            RemoveBrigTime(session.UserId, (int) time.TotalMinutes);
        }

        public string GetTimeLabel(TimeSpan time)
        {
            string label = "";
            if (time.Days > 0)
            {
                label = label + time.Days + " day(s) ";
            }

            if (time.Hours > 0)
            {
                label = label + time.Hours + " hours(s) ";
            }

            if (time.Minutes > 0)
            {
                label = label + time.Minutes + " minutes(s) ";
            }

            return label;
        }

        public string GetTimeLabel(int minutes)
        {
            if (minutes == 0)
            {
                return " served";
            }

            var time = new TimeSpan(0, minutes, 0);
            string label = "";
            if (time.Days > 0)
            {
                label = label + time.Days + " day(s) ";
            }

            if (time.Hours > 0)
            {
                label = label + time.Hours + " hours(s) ";
            }

            if (time.Minutes > 0)
            {
                label = label + time.Minutes + " minutes(s) ";
            }

            return label;
        }

        public async Task UpdatePlayerOnJoin(NetUserId userId, string name)
        {
            var brigSentence = await GetBrigSentenceAsync(userId); // Transfer old brig time
            if (brigSentence != 0)
            {
                var newTotal = await _db.ModifyPermaTimeLeft(userId, brigSentence * 60);
                _sawmill.Info($"Added {brigSentence * 60} minutes to {userId} sentence. Current sentence: {newTotal}");
                await _db.SetPermaRoundsLeft(userId, 0);
            }

            var record = await _db.GetPlayerRecordByUserId(userId, CancellationToken.None);
            if (record is null)
                return;

            var timeSpan = DateTime.UtcNow.Subtract(record.LastSeenTime.DateTime);
            var time = (int) timeSpan.TotalMinutes / 24;
            var remaining = await _db.ModifyPermaTimeLeft(userId, -time);
            if (remaining < 0)
                await _db.SetPermaTimeLeft(userId, 0);

            _sawmill.Info($"Removed {time} minutes from {userId} sentence. Current sentence: {Math.Max(remaining, 0)}");
            _adminLogger.Add(LogType.Action,
                LogImpact.High,
                $"{name} served {time} minutes of perma after being offline.");
            var remainingMinutes = await _db.GetPermaTimeLeft(userId);
            var isInpatient = await _db.GetPermaInpatient(userId);

            _cachedPrisoners[userId] = new PrisonerData
            {
                BrigTime = remainingMinutes,
                Inpatient = isInpatient,
                Dirty = false
            };
            _sawmill.Info($"Updated cached data for {userId}. Current sentence: {remainingMinutes}, Inpatient: {isInpatient}");
        }
        public async Task LoadPlayerPermaDataAsync(NetUserId userId)
        {
            var remainingMinutes = await _db.GetPermaTimeLeft(userId);
            var isInpatient = await _db.GetPermaInpatient(userId);

            _cachedPrisoners[userId] = new PrisonerData
            {
                BrigTime = remainingMinutes,
                Inpatient = isInpatient,
                Dirty = false
            };
        }
        /// <summary>
        /// Removes perma minutes from a player.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="minutes">The number of minutes to remove in perma.</param>
        /// <returns>An integer containing the new total of minutes to serve.</returns>
        public int RemoveBrigTime(NetUserId userId, int minutes)
        {
            if (_cachedPrisoners.TryGetValue(userId, out var prisonerData))
            {
                prisonerData.BrigTime = Math.Max(0, prisonerData.BrigTime - minutes);
                prisonerData.Dirty = true;

                _sawmill.Info($"Removed {minutes} minutes from {userId} sentence. Current sentence: {prisonerData.BrigTime}");

                return prisonerData.BrigTime;
            }

            return 0;
        }

        public async Task SaveCachedPrisonerDataAsync(NetUserId userId, bool evictFromCache = false)
        {
            if (_cachedPrisoners.TryGetValue(userId, out var prisonerData) && prisonerData.Dirty)
            {
                await _db.SetPermaTimeLeft(userId, prisonerData.BrigTime);
                await _db.SetPermaInpatient(userId, prisonerData.Inpatient);
                prisonerData.Dirty = false;
                _sawmill.Info($"Saved cached data for {userId}. Current sentence: {prisonerData.BrigTime}, Inpatient: {prisonerData.Inpatient}");
            }

            if (evictFromCache)
            {
                _cachedPrisoners.Remove(userId);
                _sawmill.Info($"Evicted {userId} from cache.");
            }
        }

        /// <summary>
        /// Saves all dirty prisoners when round ends.
        /// </summary>
        public async Task SaveAllDirtyPrisonersAsync()
        {
            foreach (var kvp in _cachedPrisoners)
            {
                var userId = kvp.Key;
                var prisonerData = kvp.Value;

                if (prisonerData.Dirty)
                {
                    await _db.SetPermaTimeLeft(userId, prisonerData.BrigTime);
                    await _db.SetPermaInpatient(userId, prisonerData.Inpatient);
                    prisonerData.Dirty = false;
                    _sawmill.Info($"Saved cached data for {userId}. Current sentence: {prisonerData.BrigTime}, Inpatient: {prisonerData.Inpatient}");
                }
            }
        }

        public void SavePlayer(NetUserId userId, bool evictFromCache = false)
        {
            TrackPending(SaveCachedPrisonerDataAsync(userId, evictFromCache));
        }

        public void SavePrisonerData(NetUserId userId, bool evictFromCache = false) => SavePlayer(userId, evictFromCache);

        public void SaveAllDirtyPrisoners()
        {
            TrackPending(SaveAllDirtyPrisonersAsync());
        }

        public void SaveAllDirtyPrisonerData() => SaveAllDirtyPrisoners();

        /// <summary>
        /// Sets perma minutes for player.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="minutes">The number of minutes to spend in perma</param>
        /// <returns>An integer containing the old sentence attributed to the player.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetBrigSentence(NetUserId)"/> prior to this.</remarks>
        public int SetBrigTime(NetUserId userId, int minutes)
        {
            if (_cachedPrisoners.TryGetValue(userId, out var prisonerData))
            {
                var old = prisonerData.BrigTime;
                prisonerData.BrigTime = minutes;
                prisonerData.Dirty = true;
                _sawmill.Info($"Setting {userId} sentence to {minutes} minutes from {old}");
                return old;
            }

            var oldSentence = Task.Run(() => SetBrigTimeAsync(userId, minutes)).GetAwaiter().GetResult();
            _sawmill.Info($"Setting {userId} sentence to {minutes} minutes from {oldSentence}");
            return oldSentence;
        }

        /// <summary>
        /// Gets a player's perma time.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>The players current time in minutes.</returns>
        public int GetBrigTime(NetUserId userId)
        {
            if (_cachedPrisoners.TryGetValue(userId, out var prisonerData))
            {
                return prisonerData.BrigTime;
            }

            return 0;
        }

        /// <summary>
        /// Check wether a prisoner is a inpatient
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>The players current time in minutes.</returns>
        public bool GetBrigInpatient(NetUserId userId)
        {
            if (_cachedPrisoners.TryGetValue(userId, out var prisonerData))
            {
                return prisonerData.Inpatient;
            }

            return false;
        }

        /// <summary>
        /// Check wether a prisoner is a inpatient
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>The players current time in minutes.</returns>
        public void SetBrigInpatient(NetUserId userId, bool status)
        {
            if (_cachedPrisoners.TryGetValue(userId, out var prisonerData))
            {
                prisonerData.Inpatient = status;
                prisonerData.Dirty = true;
                return;
            }

            Task.Run(() => SetBrigInpatientAsync(userId, status)).GetAwaiter().GetResult();
        }


        /// <summary>
        /// Gets a player's perma time.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>The players current time as a formatted string.</returns>
        public string GetBrigTimeLabel(NetUserId userId)
        {
            return GetTimeLabel(GetBrigTime(userId));
        }

        public async void UpdateTimeLastSeen(ICommonSession session)
        {
            var record = await _db.GetPlayerRecordByUserId(session.UserId, CancellationToken.None);
            if (record is not null)
            {
                await _db.UpdatePlayerRecordAsync(record.UserId,
                    record.LastSeenUserName,
                    record.LastSeenAddress ?? IPAddress.None,
                    record.HWId);
            }
        }

        /// <summary>
        /// Sets perma rounds for player.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="rounds">The number of rounds to spend in perma</param>
        /// <returns>An integer containing the old sentence attributed to the player.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetBrigSentence(NetUserId)"/> prior to this.</remarks>
        [Obsolete]
        public int SetBrigSentence(NetUserId userId, int rounds)
        {
            var oldSentence = Task.Run(() => SetBrigSentenceAsync(userId, rounds)).GetAwaiter().GetResult();
            _sawmill.Info($"Setting {userId} sentence to {rounds} rounds from {oldSentence}");
            return oldSentence;
        }

        /// <summary>
        /// Gets a player's perma sentence.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>The players current sentence.</returns>
        [Obsolete]
        public int GetBrigSentence(NetUserId userId)
        {
            return Task.Run(() => GetBrigSentenceAsync(userId)).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Adds PPpoints to a player.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">The amount of PPpoints to add.</param>
        /// <returns>An integer containing the new amount of PPpoints attributed to the player.</returns>
        public int AddPPpoints(NetUserId userId, int amount)
        {
            var newAmount = ModifyPPpoints(userId, amount);
            _sawmill.Info($"Added {amount} PPpoints to {userId} account. Current PPpoint total: {newAmount}");
            return newAmount;
        }

        /// <summary>
        /// Removes PPpoints from a player.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">The amount of PPpoints to remove.</param>
        /// <returns>An integer containing the old amount of PPpoints attributed to the player.</returns>
        public int RemovePPpoints(NetUserId userId, int amount)
        {
            var oldAmount = ModifyPPpoints(userId, -amount);
            _sawmill.Info($"Removed {amount} PPpoints from {userId} account. Previous PPpoint total: {oldAmount}");
            return oldAmount;
        }

        /// <summary>
        /// Sets a player's PPpoint total.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">The amount of PPpoints that will be set.</param>
        /// <returns>An integer containing the old amount of PPpoints attributed to the player.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetPPpoints(NetUserId)"/> prior to this.</remarks>
        public int SetPPpoints(NetUserId userId, int amount)
        {
            var oldAmount = Task.Run(() => SetPPpointsAsync(userId, amount)).GetAwaiter().GetResult();
            _sawmill.Info($"Setting {userId} PPpoint total to {amount} from {oldAmount}");
            return oldAmount;
        }

        /// <summary>
        /// Gets a player's PPpoint total.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>The players PPpoint total.</returns>
        public int GetPPpoints(NetUserId userId)
        {
            return Task.Run(() => GetPPpointsAsync(userId)).GetAwaiter().GetResult();
        }

        #region INTERNAL/ASYNC

        /// <summary>
        /// Modifies a player's brig time in minutes.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amountDelta">The time in minutes to add to the perma sentence</param>
        /// <returns>An integer containing the additional minutes in perma.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetBrigSentence(NetUserId)"/> after to this.</remarks>
        private int ModifyBrigTime(NetUserId userId, int amountDelta)
        {
            var result = Task.Run(() => ModifyBrigTimeAsync(userId, amountDelta)).GetAwaiter().GetResult();
            if (result < 0)
            {
                SetBrigTime(userId, 0);
                result = 0;
            }

            return result;
        }

        /// <summary>
        /// Sets a player's brig time.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">The number of minutes in perma to set.</param>
        /// <param name="oldAmount">The number of minutes originally set.</param>
        /// <remarks>This and its classes will block server shutdown until execution finishes.</remarks>
        private async Task SetBrigTimeAsyncInternal(NetUserId userId, int amount, int oldAmount)
        {
            var task = Task.Run(() => _db.SetPermaTimeLeft(userId, amount));
            TrackPending(task);
            await task;
        }

        /// <summary>
        /// Sets a player's brig sentence.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">he number of minutes in perma to set.</param>
        /// <returns>The number of rounds originally set.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetBrigSentence(NetUserId)"/> prior to this.</remarks>
        private async Task<int> SetBrigTimeAsync(NetUserId userId, int amount)
        {
            // We need to block it first to ensure we don't read our own amount, hence sync function
            var oldAmount = GetBrigTime(userId);
            await SetBrigTimeAsyncInternal(userId, amount, oldAmount);
            return oldAmount;
        }

        /// <summary>
        /// Gets the number of rounds a player needs to serve in perma.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>An integer containing the rounds left to serve.</returns>
        private async Task<int> GetBrigTimeAsync(NetUserId userId) => await _db.GetPermaTimeLeft(userId);

        /// <summary>
        /// Gets the number of rounds a player needs to serve in perma.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>An integer containing the rounds left to serve.</returns>
        private async Task<bool> GetBrigInpatientAsync(NetUserId userId) => await _db.GetPermaInpatient(userId);

        /// <summary>
        /// Gets the number of rounds a player needs to serve in perma.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>An integer containing the rounds left to serve.</returns>
        private async Task SetBrigInpatientAsync(NetUserId userId, bool status) => await _db.SetPermaInpatient(userId, status);

        /// <summary>
        /// Modifies a player's sentence in minutes.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amountDelta">The time in minutes to add to the perma sentence</param>
        /// <returns>An integer containing the additional rounds in perma.</returns>
        /// <remarks>This and its classes will block server shutdown until execution finishes.</remarks>
        private async Task<int> ModifyBrigTimeAsync(NetUserId userId, int amountDelta)
        {
            var task = Task.Run(() => _db.ModifyPermaTimeLeft(userId, amountDelta));
            TrackPending(task);
            return await task;
        }

        /// <summary>
        /// Sets a player's brig sentence.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">The number of rounds in perma to set.</param>
        /// <param name="oldAmount">The number of rounds originally set.</param>
        /// <remarks>This and its classes will block server shutdown until execution finishes.</remarks>
        [Obsolete]
        private async Task SetBrigSentenceAsyncInternal(NetUserId userId, int amount, int oldAmount)
        {
            var task = Task.Run(() => _db.SetPermaRoundsLeft(userId, amount));
            TrackPending(task);
            await task;
        }

        /// <summary>
        /// Sets a player's brig sentence.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">he number of rounds in perma to set.</param>
        /// <returns>The number of rounds originally set.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetBrigSentence(NetUserId)"/> prior to this.</remarks>
        [Obsolete]
        private async Task<int> SetBrigSentenceAsync(NetUserId userId, int amount)
        {
            // We need to block it first to ensure we don't read our own amount, hence sync function
            var oldAmount = GetBrigSentence(userId);
            await SetBrigSentenceAsyncInternal(userId, amount, oldAmount);
            return oldAmount;
        }

        /// <summary>
        /// Gets the number of rounds a player needs to serve in perma.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>An integer containing the rounds left to serve.</returns>
        [Obsolete]
        private async Task<int> GetBrigSentenceAsync(NetUserId userId) => await _db.GetPermaRoundsLeft(userId);

        /// <summary>
        /// Modifies a player's sentence in rounds.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amountDelta">The rounds in perma that will to add.</param>
        /// <returns>An integer containing the additional rounds in perma.</returns>
        /// <remarks>This and its classes will block server shutdown until execution finishes.</remarks>
        [Obsolete]
        private async Task<int> ModifyBrigSentenceAsync(NetUserId userId, int amountDelta)
        {
            var task = Task.Run(() => _db.ModifyPermaRoundsLeft(userId, amountDelta));
            TrackPending(task);
            return await task;
        }

        /// <summary>
        /// Adds to a player's PPpoints total.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amountDelta">The PPpoints to add.</param>
        /// <returns>An integer containing the new PPpoints.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetPPpoints(NetUserId)"/> after to this.</remarks>
        private int ModifyPPpoints(NetUserId userId, int amountDelta)
        {
            var result = Task.Run(() => ModifyPPpointsAsync(userId, amountDelta)).GetAwaiter().GetResult();
            return result;
        }

        /// <summary>
        /// Sets a player's PPpoints total.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">The number of PPpoints to set.</param>
        /// <param name="oldAmount">The number of PPpoints originally set.</param>
        /// <remarks>This and its classes will block server shutdown until execution finishes.</remarks>
        private async Task SetPPpointsAsyncInternal(NetUserId userId, int amount, int oldAmount)
        {
            var task = Task.Run(() => _db.SetPPpoints(userId, amount));
            TrackPending(task);
            await task;
        }

        /// <summary>
        /// Sets a player's PPpoints total.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amount">he number of PPpoints set.</param>
        /// <returns>The number of PPpoints originally set.</returns>
        /// <remarks>Use the return value instead of calling <see cref="GetPPpoints(NetUserId)"/> prior to this.</remarks>
        private async Task<int> SetPPpointsAsync(NetUserId userId, int amount)
        {
            // We need to block it first to ensure we don't read our own amount, hence sync function
            var oldAmount = GetPPpoints(userId);
            await SetPPpointsAsyncInternal(userId, amount, oldAmount);
            return oldAmount;
        }

        /// <summary>
        /// Gets the number of PPpoints a player has.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <returns>An integer containing the PPpoints total.</returns>
        private async Task<int> GetPPpointsAsync(NetUserId userId) => await _db.GetPPpoints(userId);

        /// <summary>
        /// Modifies a player's PPpoints total.
        /// </summary>
        /// <param name="userId">The player's NetUserId</param>
        /// <param name="amountDelta">The amount of PPpoints that will be given or taken.</param>
        /// <returns>An integer containing the new amount of PPpoints attributed to the player.</returns>
        /// <remarks>This and its classes will block server shutdown until execution finishes.</remarks>
        private async Task<int> ModifyPPpointsAsync(NetUserId userId, int amountDelta)
        {
            var task = Task.Run(() => _db.ModifyPPpoints(userId, amountDelta));
            TrackPending(task);
            return await task;
        }

        /// <summary>
        /// Track a database save task to make sure we block server shutdown on it.
        /// </summary>
        private async void TrackPending(Task task)
        {
            _pendingSaveTasks.Add(task);

            try
            {
                await task;
            }
            finally
            {
                _pendingSaveTasks.Remove(task);
            }
        }

        #endregion
    }
}
