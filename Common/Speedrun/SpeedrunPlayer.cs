using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terralayer.UI;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Speedrun
{
	/// <summary>
	/// Records a challenge attempt from the first descent to the final guardian (or the heir's end). Everything is
	/// appended as it happens and saved with the character. Nothing is uploaded from here: see SpeedrunClient, which
	/// only sends what the player agreed to.
	/// </summary>
	public class SpeedrunPlayer : ModPlayer
	{
		public RunState Run;
		/// <summary>Monotonic clock reading at the last update (0 = not timing, e.g. just entered the world).</summary>
		private long lastStamp;
		/// <summary>Shown once per session when the run stopped qualifying, so the player knows straight away.</summary>
		public bool ShowCompletion;

		public static SpeedrunPlayer Local => Main.LocalPlayer?.GetModPlayer<SpeedrunPlayer>();

		private static ChallengeWorld CW => ChallengeWorld.Instance;

		// ------------------------------------------------------------------ save / load

		public override void SaveData(TagCompound tag)
		{
			if (Run == null)
				return;
			tag["speedrun"] = Run.ToJson();
			Ledger.Record(Run.ClientRunId, Run.Events.Count);
		}

		public override void LoadData(TagCompound tag)
		{
			Run = null;
			if (tag.ContainsKey("speedrun")) {
				try {
					Run = RunState.FromJson(tag.GetString("speedrun"));
				}
				catch (Exception e) {
					Mod.Logger.Warn("Unreadable speedrun log; it was dropped.", e);
				}
			}
		}

		/// <summary>
		/// The character, the world and the ledger must agree on the run's progress. Restoring an older copy of any one
		/// of them (say, a character backup from before a death) leaves them out of step, and the run stops qualifying.
		/// </summary>
		public override void OnEnterWorld()
		{
			lastStamp = 0;
			if (Run == null || Run.Finished)
				return;
			if (!ChallengeWorld.Active || CW.AttemptId != Run.ClientRunId) {
				Run.Invalidate("left the challenge world mid-run");
				End(RunStatus.Abandoned, "left the challenge world");
				return;
			}
			// The character may be ahead of the world after a crash (it can be saved last), but never behind: an older
			// character than world or ledger means a backup was restored, e.g. to undo a death.
			int ledger = Ledger.Get(Run.ClientRunId);
			if (Run.Events.Count < CW.LoggedEvents || Run.Events.Count < ledger)
				Run.Invalidate("save files are out of step (a character backup was restored)");
		}

		// ------------------------------------------------------------------ the clock

		public override void PostUpdate()
		{
			if (Player.whoAmI != Main.myPlayer || Run == null || Run.Finished)
				return;
			long now = Stopwatch.GetTimestamp();
			if (lastStamp != 0) {
				// Real time while in the world (pauses and menus included, like any real-time speedrun timer).
				Run.ElapsedMs += (now - lastStamp) * 1000 / Stopwatch.Frequency;
			}
			lastStamp = now;
			if (!Main.gamePaused)
				Run.Ticks++;
		}

		// ------------------------------------------------------------------ hooks from the game

		/// <summary>The player arrived on a floor (LegacyPlayer.ArriveInDepths).</summary>
		public void OnArrive(int floor, bool newDescent)
		{
			if (!ChallengeWorld.Active || Player.whoAmI != Main.myPlayer)
				return;
			if (newDescent) {
				if (Run != null && Run.ClientRunId == CW.AttemptId && Run.Finished) {
					Main.NewText(Loc.T("This world's challenge attempt is over. Create a new world to try again."), Color.Orange);
					return;
				}
				if (CW.AttemptId == "")
					Begin(floor);
				else if (Run == null || Run.ClientRunId != CW.AttemptId) {
					Main.NewText(Loc.T("This world's challenge attempt belongs to another character, so this descent isn't recorded."), Color.Orange);
					return;
				}
			}
			if (Run == null || Run.Finished || Run.ClientRunId != CW.AttemptId)
				return;
			var plan = DepthsSystem.Instance.Plan;
			if (floor != Run.CurrentFloor + 1)
				Run.Invalidate($"floor {floor} entered out of order");
			Run.CurrentFloor = floor;
			Run.Add(RunEvents.FloorEntered, new() {
				["floor"] = floor,
				["seed"] = plan?.Seed ?? 0,
				["fingerprint"] = plan?.Fingerprint ?? "",
				["rooms"] = plan?.Rooms.Count ?? 0,
				["guardian"] = plan != null ? NPCID.Search.GetName(plan.Rooms[plan.BossRoom].Guardian) : "",
			});
			if (plan != null && plan.Seed != CW.FloorSeed(floor))
				Run.Invalidate("floor generated from the wrong seed");
			SpeedrunClient.SendCheckpoints(Run);
		}

		private void Begin(int floor)
		{
			var lp = Player.GetModPlayer<LegacyPlayer>();
			ChallengeDef def = CW.Challenge;
			Run = new RunState {
				ChallengeId = def.Id, ChallengeSlug = def.Slug, ChallengeTitle = def.Title, Seed = def.Seed, Ruleset = def.Ruleset,
				GenVersion = ChallengeGen.Version, ModVersion = Mod.Version.ToString(), ContractVersion = ChallengeGen.ContractVersion,
				StartedUtc = DateTime.UtcNow, HeirName = lp.HeirTitle, KitKey = lp.Heir?.KitKey ?? "", Path = ClassDefs.Get(lp.Class).Name,
				Variant = lp.Heir?.Variant ?? "", LiveCheckpoints = SpeedrunClient.PendingLive,
			};
			lastStamp = Stopwatch.GetTimestamp();
			CW.AttemptId = Run.ClientRunId;
			Run.Add(RunEvents.ChallengeStarted, new() {
				["challengeId"] = def.Id, ["seed"] = def.Seed, ["ruleset"] = def.Ruleset, ["generationVersion"] = ChallengeGen.Version,
				["modVersion"] = Run.ModVersion, ["contractVersion"] = ChallengeGen.ContractVersion, ["clientRunId"] = Run.ClientRunId,
			});
			Run.Add(RunEvents.HeirCreated, new() { ["name"] = lp.HeirTitle, ["generation"] = lp.Generation });
			Run.Add(RunEvents.ClassSelected, new() {
				["kit"] = Run.KitKey, ["path"] = Run.Path, ["variant"] = Run.Variant,
				["weapon"] = lp.Heir != null ? ItemName(lp.Heir.WeaponType) : "",
			});
			if (floor != 1)
				Run.Invalidate("the descent didn't start on floor 1");
			if (lp.Generation > 1 && def.FirstHeirOnly)
				Run.Invalidate("not the family's first heir");
			Main.NewText(Loc.T("Challenge started: {0}. The clock is running. One heir, one life.", def.Title), new Color(110, 230, 255));
			SpeedrunClient.RegisterIfConsented(Run);
		}

		public void OnRoomEntered(int floor, RoomPlan room)
		{
			if (!Tracking())
				return;
			Run.Add(RunEvents.RoomEntered, new() { ["floor"] = floor, ["room"] = room.Id, ["kind"] = room.Kind.ToString(), ["arch"] = room.Arch.ToString() });
		}

		public void OnBoonTaken(BoonStat stat, int stacks)
		{
			if (Tracking())
				Run.Add(RunEvents.BoonTaken, new() { ["boon"] = Boons.Get(stat).Name, ["stacks"] = stacks });
		}

		public void OnKill()
		{
			if (Tracking())
				Run.Kills++;
		}

		public static void NotifyGuardianSpawned(int floor, int npcType)
		{
			var sp = Local;
			if (sp == null || !sp.Tracking())
				return;
			bool final = floor >= FloorDefs.Count;
			sp.Run.Add(final ? RunEvents.BossEncountered : RunEvents.GuardianEncountered, new() { ["floor"] = floor, ["npc"] = NPCID.Search.GetName(npcType) });
		}

		public static void NotifyGuardianDefeated(int floor, int npcType)
		{
			var sp = Local;
			if (sp == null || !sp.Tracking())
				return;
			RunState run = sp.Run;
			bool final = floor >= FloorDefs.Count;
			run.GuardiansDefeated++;
			run.FloorsCleared = Math.Max(run.FloorsCleared, floor);
			run.Add(final ? RunEvents.BossDefeated : RunEvents.GuardianDefeated, new() {
				["floor"] = floor, ["npc"] = NPCID.Search.GetName(npcType), ["kills"] = run.Kills,
			});
			if (final) {
				run.Add(RunEvents.ChallengeCompleted, new() {
					["elapsedMs"] = run.ElapsedMs, ["ticks"] = run.Ticks, ["deaths"] = run.Deaths, ["floors"] = run.FloorsCleared,
					["kills"] = run.Kills, ["guardians"] = run.GuardiansDefeated,
				});
				sp.End(RunStatus.Completed, null);
				Main.NewText(Loc.T("CHALLENGE COMPLETED in {0}!", RunState.FormatTime(run.ElapsedMs)), new Color(255, 215, 80));
			}
			else
				SpeedrunClient.SendCheckpoints(run);
		}

		public void OnHeirDeath(string cause, int floor)
		{
			if (!Tracking())
				return;
			Run.Deaths++;
			Run.Add(RunEvents.HeirDeath, new() { ["floor"] = floor, ["cause"] = cause ?? "" });
			if (CW.Challenge.FirstHeirOnly || Run.Deaths > CW.Challenge.DeathsAllowed) {
				Run.Invalidate("the heir died");
				End(RunStatus.Failed, null);
				Main.NewText(Loc.T("Your heir has fallen. This challenge attempt is over."), Color.OrangeRed);
			}
		}

		/// <summary>The descent ended without the final guardian falling (retreat, or going home after a guardian).</summary>
		public void OnRunEnd(RunEnd how)
		{
			if (!Tracking())
				return;
			Run.Add(RunEvents.RunAbandoned, new() { ["how"] = how.ToString(), ["floor"] = Run.CurrentFloor });
			End(RunStatus.Abandoned, null);
			Main.NewText(Loc.T("You left the Depths before the final guardian fell. This challenge attempt is over."), Color.Orange);
		}

		// ------------------------------------------------------------------ ending

		private bool Tracking() => Main.netMode == NetmodeID.SinglePlayer && Player.whoAmI == Main.myPlayer && ChallengeWorld.Active && Run != null && !Run.Finished && Run.ClientRunId == CW.AttemptId;

		private void End(RunStatus status, string reason)
		{
			if (Run.Finished)
				return;
			if (reason != null)
				Run.InvalidReason = Run.InvalidReason == "" ? reason : Run.InvalidReason;
			Run.Status = status;
			Run.EndedUtc = DateTime.UtcNow;
			if (status != RunStatus.Completed)
				Run.Qualifying = false;
			SnapshotEquipment();
			SpeedrunClient.SendCheckpoints(Run);
			ShowCompletion = true;
			ModContent.GetInstance<SpeedrunUISystem>()?.ShowResult();
		}

		private static string ItemName(int type) => type <= 0 ? "" : type < ItemID.Count ? ItemID.Search.GetName(type) : ItemLoader.GetItem(type) is ModItem m ? $"{m.Mod.Name}/{m.Name}" : type.ToString();

		/// <summary>What the heir finished with: worn armor (with runes), accessories (with forge stage), weapons, boons.</summary>
		private void SnapshotEquipment()
		{
			var list = new List<EquipEntry>();
			for (int i = 0; i < 3; i++) {
				Item a = Player.armor[i];
				if (a == null || a.IsAir)
					continue;
				var e = new EquipEntry { Type = "armor", Slot = i, Item = ItemName(a.type) };
				var r = RunedArmor.Of(a);
				if (r != null && r.HasRune) {
					e.Data["rune"] = ArmorRuneDefs.Get(r.Rune.Type).Name;
					e.Data["runeRarity"] = r.Rune.Rarity.ToString();
				}
				list.Add(e);
			}
			for (int i = 3; i < 3 + 7; i++) {
				Item a = Player.armor[i];
				if (a == null || a.IsAir)
					continue;
				var e = new EquipEntry { Type = "accessory", Slot = i - 3, Item = ItemName(a.type) };
				var f = AccessoryForge.Of(a);
				if (f != null && f.Stage > 0)
					e.Data["forgeStage"] = f.Stage;
				if (a.prefix > 0)
					e.Data["prefix"] = Lang.prefix[a.prefix].Value;
				list.Add(e);
			}
			for (int i = 0; i < 10; i++) {
				Item w = Player.inventory[i];
				var r = RefinedWeapon.Of(w);
				if (r == null)
					continue;
				var e = new EquipEntry { Type = "weapon", Slot = i, Item = ItemName(w.type) };
				e.Data["rarity"] = r.Rarity.ToString();
				e.Data["level"] = r.Level;
				if (r.Runes.Count > 0)
					e.Data["runes"] = r.Runes.Select(x => $"{RuneDefs.Get(x.Type).Name}:{x.Rarity}").ToList();
				if (w.prefix > 0)
					e.Data["prefix"] = Lang.prefix[w.prefix].Value;
				list.Add(e);
			}
			var lp = Player.GetModPlayer<LegacyPlayer>();
			for (int i = 0; i < (int)BoonStat.Count; i++)
				if (lp.RunBoons[i] > 0)
					list.Add(new EquipEntry { Type = "boon", Slot = i, Item = Boons.Get((BoonStat)i).Name, Data = new() { ["stacks"] = lp.RunBoons[i] } });
			Run.Equipment = list;
		}
	}

	/// <summary>
	/// A small file next to the saves that remembers how far each run's log had got at the last save. It's one more
	/// thing a restored backup has to match. (Determined players can edit files: this raises the bar, it isn't proof.
	/// Online checkpoints are the stronger check.)
	/// </summary>
	public static class Ledger
	{
		private static string FilePath => Path.Combine(Main.SavePath, "Terralayer", "speedrun-ledger.json");

		private static Dictionary<string, int> Read()
		{
			try {
				return File.Exists(FilePath) ? JsonConvert.DeserializeObject<Dictionary<string, int>>(File.ReadAllText(FilePath)) ?? new() : new();
			}
			catch {
				return new();
			}
		}

		public static int Get(string runId) => Read().TryGetValue(runId, out int n) ? n : -1;

		public static void Record(string runId, int events)
		{
			try {
				var d = Read();
				d[runId] = events;
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				File.WriteAllText(FilePath, JsonConvert.SerializeObject(d));
			}
			catch (Exception e) {
				ModContent.GetInstance<global::Terralayer.Terralayer>().Logger.Warn("Couldn't write the speedrun ledger.", e);
			}
		}
	}
}
