using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Terralayer.Common.Speedrun
{
	/// <summary>Event types in a run log. Part of the wiki contract: add, never rename.</summary>
	public static class RunEvents
	{
		public const string ChallengeStarted = "challenge_started";
		public const string HeirCreated = "heir_created";
		public const string ClassSelected = "class_selected";
		public const string FloorEntered = "floor_entered";
		public const string RoomEntered = "room_entered";
		public const string GuardianEncountered = "guardian_encountered";
		public const string GuardianDefeated = "guardian_defeated";
		public const string BossEncountered = "boss_encountered";
		public const string BossDefeated = "boss_defeated";
		public const string BoonTaken = "boon_taken";
		public const string HeirDeath = "heir_death";
		public const string RunInvalidated = "run_invalidated";
		public const string ChallengeCompleted = "challenge_completed";
		public const string RunAbandoned = "run_abandoned";

		/// <summary>Events sent as live checkpoints (when the player opted in): the run's spine, never its details.</summary>
		public static readonly HashSet<string> Checkpoints = new() {
			ChallengeStarted, FloorEntered, GuardianDefeated, BossDefeated, HeirDeath, RunInvalidated, ChallengeCompleted, RunAbandoned,
		};
	}

	public enum RunStatus { Active, Completed, Failed, Abandoned }

	public enum SubmitState { None, Declined, Sending, Accepted, Pending, Rejected, Failed }

	public class RunEvent
	{
		[JsonProperty("seq")] public int Seq;
		[JsonProperty("type")] public string Type = "";
		[JsonProperty("elapsedMs")] public long ElapsedMs;
		[JsonProperty("ticks")] public long Ticks;
		[JsonProperty("data")] public Dictionary<string, object> Data = new();
	}

	public class EquipEntry
	{
		[JsonProperty("type")] public string Type = "";   // weapon, armor, accessory, rune, boon
		[JsonProperty("slot")] public int Slot;
		[JsonProperty("item")] public string Item = "";   // internal name: vanilla ItemID name, or Terralayer/<Name>
		[JsonProperty("data")] public Dictionary<string, object> Data = new();
	}

	/// <summary>
	/// One attempt at a challenge: an append-only event log plus the clocks. Events are recorded as they happen (never
	/// reconstructed at the end) and saved with the character; the world and a ledger file keep the event count too.
	/// </summary>
	public class RunState
	{
		[JsonProperty] public string ClientRunId = Guid.NewGuid().ToString();
		[JsonProperty] public string ChallengeId = "";
		[JsonProperty] public string ChallengeSlug = "";
		[JsonProperty] public string ChallengeTitle = "";
		[JsonProperty] public int Seed;
		[JsonProperty] public string Ruleset = "";
		[JsonProperty] public int GenVersion;
		[JsonProperty] public string ModVersion = "";
		[JsonProperty] public int ContractVersion;
		[JsonProperty] public DateTime StartedUtc;
		[JsonProperty] public DateTime? EndedUtc;
		[JsonProperty] public long ElapsedMs;
		[JsonProperty] public long Ticks;
		[JsonProperty] public RunStatus Status = RunStatus.Active;
		[JsonProperty] public bool Qualifying = true;
		[JsonProperty] public string InvalidReason = "";
		[JsonProperty] public int Deaths;
		[JsonProperty] public int Kills;
		[JsonProperty] public int FloorsCleared;
		[JsonProperty] public int GuardiansDefeated;
		[JsonProperty] public int CurrentFloor;
		[JsonProperty] public string HeirName = "";
		[JsonProperty] public string KitKey = "";
		[JsonProperty] public string Path = "";
		[JsonProperty] public string Variant = "";
		[JsonProperty] public List<RunEvent> Events = new();
		[JsonProperty] public List<EquipEntry> Equipment = new();
		/// <summary>Registered online at the start (opt-in): the server issued this id and may hold checkpoints.</summary>
		[JsonProperty] public string ServerRunId = "";
		[JsonProperty] public bool LiveCheckpoints;
		/// <summary>Events up to (not including) this index have been sent as checkpoints.</summary>
		[JsonProperty] public int CheckpointCursor;
		[JsonProperty] public SubmitState Submit = SubmitState.None;
		[JsonProperty] public string SubmitMessage = "";
		[JsonProperty] public string PublicRunId = "";

		[JsonIgnore] public bool Finished => Status != RunStatus.Active;

		public RunEvent Add(string type, Dictionary<string, object> data = null)
		{
			var e = new RunEvent { Seq = Events.Count, Type = type, ElapsedMs = ElapsedMs, Ticks = Ticks, Data = data ?? new() };
			Events.Add(e);
			return e;
		}

		/// <summary>Marks the run as no longer qualifying. Recorded once, with the first reason.</summary>
		public void Invalidate(string reason)
		{
			if (!Qualifying)
				return;
			Qualifying = false;
			InvalidReason = reason;
			Add(RunEvents.RunInvalidated, new() { ["reason"] = reason });
		}

		public string ToJson() => JsonConvert.SerializeObject(this);

		public static RunState FromJson(string json) => JsonConvert.DeserializeObject<RunState>(json);

		/// <summary>The checkpoint events not yet sent.</summary>
		public List<RunEvent> PendingCheckpoints() => Events.Skip(CheckpointCursor).Where(e => RunEvents.Checkpoints.Contains(e.Type)).ToList();

		/// <summary>"12:34.567" (or "1:02:03.456").</summary>
		public static string FormatTime(long ms)
		{
			var t = TimeSpan.FromMilliseconds(ms);
			return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}" : $"{t.Minutes}:{t.Seconds:00}.{t.Milliseconds:000}";
		}
	}
}
