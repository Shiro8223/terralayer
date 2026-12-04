using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Speedrun
{
	/// <summary>
	/// A world given over to one speedrun challenge. Challenge mode is opt-in, singleplayer, chosen before the first
	/// descent and locked into the world save: from then on every floor of this world is generated from the challenge's
	/// seed (see DepthsSystem / FloorPlan), and ordinary worlds are untouched.
	/// </summary>
	public class ChallengeWorld : ModSystem
	{
		public static ChallengeWorld Instance => ModContent.GetInstance<ChallengeWorld>();

		/// <summary>Is this world running a speedrun challenge? Every challenge-only rule checks this.</summary>
		public static bool Active => Instance?.Challenge != null && TerralayerWorld.Active;

		public ChallengeDef Challenge;
		/// <summary>The run bound to this world (one world, one attempt). Empty until the first descent starts it.</summary>
		public string AttemptId = "";
		/// <summary>How many events the run had logged when the world was last saved: checked against the character.</summary>
		public int LoggedEvents;

		public override void ClearWorld()
		{
			Challenge = null;
			AttemptId = "";
			LoggedEvents = 0;
		}

		public override void SaveWorldData(TagCompound tag)
		{
			if (Challenge == null)
				return;
			// The run's progress as of this save (the character file holds the log itself).
			var run = Main.LocalPlayer?.GetModPlayer<SpeedrunPlayer>()?.Run;
			if (run != null && run.ClientRunId == AttemptId)
				LoggedEvents = run.Events.Count;
			tag["challenge"] = Challenge.Save();
			tag["attempt"] = AttemptId;
			tag["logged"] = LoggedEvents;
		}

		public override void LoadWorldData(TagCompound tag)
		{
			Challenge = tag.ContainsKey("challenge") ? ChallengeDef.Load(tag.GetCompound("challenge")) : null;
			AttemptId = tag.ContainsKey("attempt") ? tag.GetString("attempt") : "";
			LoggedEvents = tag.ContainsKey("logged") ? tag.GetInt("logged") : 0;
		}

		// Clients rebuild floors locally from the seed, so they need to know the world is a challenge world (which
		// changes the guardian pick). Only what generation needs is sent.
		public override void NetSend(BinaryWriter writer)
		{
			writer.Write(Challenge != null);
			if (Challenge != null) {
				writer.Write(Challenge.Id);
				writer.Write(Challenge.Seed);
			}
		}

		public override void NetReceive(BinaryReader reader)
		{
			Challenge = reader.ReadBoolean() ? new ChallengeDef { Id = reader.ReadString(), Seed = reader.ReadInt32() } : null;
		}

		/// <summary>The challenge seed for a floor of this world (only meaningful while <see cref="Active"/>).</summary>
		public int FloorSeed(int floor) => ChallengeGen.FloorSeed(Challenge.Seed, floor);

		/// <summary>Why this player can't begin <paramref name="def"/> here, or null if they can.</summary>
		public string Ineligible(ChallengeDef def, Player player)
		{
			if (Main.netMode != NetmodeID.SinglePlayer)
				return Loc.T("Speedrun challenges are singleplayer only.");
			if (Challenge != null)
				return Challenge.Id == def.Id ? Loc.T("This world is already running that challenge.") : Loc.T("This world is already bound to another challenge. Create a new world for this one.");
			if (def.GenVersion != ChallengeGen.Version)
				return Loc.T("This challenge needs generation version {0}; your Terralayer has version {1}. Update the mod (or wait for a challenge for your version).", def.GenVersion, ChallengeGen.Version);
			if (def.ContractVersion != ChallengeGen.ContractVersion)
				return Loc.T("This challenge was made for a different version of the run format. Update Terralayer.");
			string mine = Mod.Version.ToString();
			if (def.ModVersion != mine)
				return Loc.T("This challenge needs Terralayer {0}; you have {1}.", def.ModVersion, mine);
			var now = System.DateTime.UtcNow;
			if (now < def.StartsAt)
				return Loc.T("This challenge hasn't started yet.");
			if (now > def.EndsAt)
				return Loc.T("This challenge has ended.");

			var lp = player.GetModPlayer<LegacyPlayer>();
			if (lp.PendingHeirChoice || lp.Heir == null)
				return Loc.T("Choose your first heir before beginning.");
			if (lp.InRun)
				return Loc.T("Begin the challenge from the homestead, before your first descent.");
			if (!def.PathAllowed(ClassDefs.Get(lp.Class).Name))
				return Loc.T("This challenge doesn't allow the {0} path. Allowed: {1}.", ClassDefs.Get(lp.Class).Name, string.Join(", ", def.EligiblePaths));
			if (def.FirstHeirOnly && lp.Generation > 1)
				return Loc.T("Only your family's first heir can take this challenge. Start a new character.");

			if (def.FreshFamily) {
				var world = TerralayerWorld.Instance;
				var starters = ClassKits.All.Where(ClassKits.IsStarter).Select(k => k.Key).ToHashSet();
				if (world.MaxFloorUnlocked > 1 || world.BossesSlain.Count > 0)
					return Loc.T("This challenge needs a brand-new world: this one has already been explored.");
				if (world.Built.Any(b => b != "Hall" && b != "Gatehouse"))
					return Loc.T("This challenge needs a brand-new world: buildings have already been raised here.");
				if (lp.Upgrades.Any(u => u > 0) || lp.Trophies.Count > 0 || lp.UnlockedKits.Any(k => !starters.Contains(k)))
					return Loc.T("This challenge needs a brand-new character: this family already has upgrades, trophies or unlocked classes.");
				if (lp.Ancestors.Count > 0)
					return Loc.T("This challenge needs a brand-new character.");
			}
			return null;
		}

		/// <summary>Binds the world to <paramref name="def"/>. The run itself starts on the first descent.</summary>
		public void Bind(ChallengeDef def)
		{
			Challenge = def;
			AttemptId = "";
			LoggedEvents = 0;
		}
	}
}
