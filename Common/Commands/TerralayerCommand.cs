using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Net;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Commands
{
	/// <summary>Testing shortcuts. Type /tl in chat.</summary>
	public partial class TerralayerCommand : ModCommand
	{
		public override CommandType Type => CommandType.Chat;
		public override string Command => "tl";
		public override string Usage => "/tl enter [floor] | home | heir | unlock <1-5> | secret [all | <tier or name>] | secret lock [all | <tier or name>] | court | empress [setup | win | all | reset] | coins <gold> | wayshards [amount] | shards [amount] | runes [amount] [rarity] | build | boss | boss all | classes | evolve | max | chart | help forge | help trials";
		public override string Description => "Terralayer testing commands.";

		public override void Action(CommandCaller caller, string input, string[] args)
		{
			if (!TerralayerWorld.Active) {
				caller.Reply("This isn't a Terralayer world. Create a new world with the mod enabled.");
				return;
			}
			if (Speedrun.ChallengeWorld.Active) {
				caller.Reply("Testing commands are disabled in speedrun challenge worlds. (/speedrun status shows your run.)");
				return;
			}
			Player player = caller.Player;
			var lp = player.GetModPlayer<LegacyPlayer>();
			string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "";

			switch (sub) {
				case "enter":
					int floor = args.Length > 1 && int.TryParse(args[1], out int f) ? f : 1;
					if (floor > TerralayerWorld.Instance.MaxFloorUnlocked)
						World(WorldAction.SetMaxFloor, floor);
					lp.InRun = false;
					lp.RequestEnterRun(floor);
					break;
				case "home":
					lp.EndRun(RunEnd.Retreat);
					break;
				case "heir":
					lp.PendingHeirChoice = true;
					lp.HeirOptions.Clear();
					break;
				case "unlock":
					World(WorldAction.SetMaxFloor, args.Length > 1 && int.TryParse(args[1], out int n) ? n : FloorDefs.Count);
					caller.Reply("Floors unlocked.");
					break;
				case "coins":
					Coins.GiveCoins(player, (args.Length > 1 && int.TryParse(args[1], out int g) ? g : 50) * Coins.Gold);
					break;
				case "shards":
				case "shard": {
					int amount = args.Length > 1 && int.TryParse(args[1], out int sh) ? Math.Max(1, sh) : 20;
					player.QuickSpawnItem(player.GetSource_Misc("TerralayerTest"), ModContent.ItemType<Content.Items.RefinementShard>(), amount);
					caller.Reply($"{amount} Refinement Shard{(amount == 1 ? "" : "s")} given.");
					break;
				}
				case "runes":
				case "rune": {
					// /tl runes [amount] [common|uncommon|rare|epic|legendary]: random weapon and armour runes.
					int amount = args.Length > 1 && int.TryParse(args[1], out int rn) ? Math.Clamp(rn, 1, 40) : 5;
					Rarity? fixedRarity = args.Length > 2 && Enum.TryParse(args[2], true, out Rarity rr) ? rr : null;
					var rng = new Random(Main.rand.Next());
					for (int i = 0; i < amount; i++)
						player.QuickSpawnItem(player.GetSource_Misc("TerralayerTest"), Loot.RuneOfRarity(fixedRarity ?? RarityDefs.Roll(1, rng), rng));
					caller.Reply($"{amount} rune{(amount == 1 ? "" : "s")} given" + (fixedRarity.HasValue ? $" ({fixedRarity})." : "."));
					break;
				}
				case "wayshards":
				case "wayshard": {
					int amount = args.Length > 1 && int.TryParse(args[1], out int w) ? Math.Max(1, w) : 10;
					player.QuickSpawnItem(player.GetSource_Misc("TerralayerTest"), ModContent.ItemType<Content.Items.Wayshard>(), amount);
					caller.Reply($"{amount} Wayshard{(amount == 1 ? "" : "s")} given.");
					break;
				}
				case "build":
					World(WorldAction.BuildAll, 0);
					break;
				case "boss" when args.Length > 1 && args[1].ToLowerInvariant() == "all": {
					// 1.3.4: the guardians for the world, and every floor's trophy for you. Classes unlock on the Skill
					// Tree by your own trophies, so the world flag alone left them locked.
					bool wasAll = TerralayerWorld.Instance.AllGuardiansSlain;
					World(WorldAction.ToggleAllBosses, 0);
					if (!wasAll) {
						for (int fl = 1; fl <= FloorDefs.Count; fl++)
							lp.Trophies.Add(fl);
						caller.Reply("Every floor trophy is yours too: every class on the Skill Tree is revealed and can be bought. (/tl classes unlocks them all for free.)", new Color(255, 215, 80));
					}
					break;
				}
				case "evolve":
				case "evolution":
					// 1.3.4: the evolution prompt for the held weapon, for testing.
					if (lp.TestEvolution() is string notNow)
						caller.Reply(notNow);
					break;
				case "classes":
				case "class": {
					// 1.3.4: every class (not the secret ones: /tl secret all) unlocked and in the heir pool, for testing.
					int added = ClassKits.All.Where(k => !ClassKits.IsSideClass(k)).Count(k => lp.UnlockedKits.Add(k.Key));
					for (int fl = 1; fl <= FloorDefs.Count; fl++)
						lp.Trophies.Add(fl);
					lp.PoolOff.Clear();
					if (lp.PendingHeirChoice)
						lp.HeirOptions.Clear();
					caller.Reply($"{added} class{(added == 1 ? "" : "es")} unlocked; every class is in the heir pool. Build the Heraldry Hall (/tl build) to switch class at the Herald.", new Color(255, 215, 80));
					break;
				}
				case "max":
					GiveMax(player);
					caller.Reply("Test gear handed out: Zenith, Rod of Harmony, solar armor and endgame accessories.");
					break;
				case "boss": {
					var plan = DepthsSystem.Instance.Plan;
					if (plan == null || !lp.InRun) {
						caller.Reply("Enter the Depths first (/tl enter).");
						break;
					}
					RoomPlan arena = plan.Rooms[plan.BossRoom];
					player.Teleport(FloorPlan.StandPosition(arena.Anchors[(int)Dir.Left], player));
					break;
				}
				case "chart":
					lp.ChartActive = true;
					break;
				case "empress":
					Empress(caller, lp, args.Length > 1 ? args[1].ToLowerInvariant() : "");
					break;
				case "court":
					lp.TestEnterCourt();
					caller.Reply("Into the Empress's Court (night first, then day). Its west rift brings you home.");
					break;
				case "secret":
				case "secrets":
					Secret(caller, lp, args.Skip(1).ToArray());
					break;
				default:
					// 1.3.6 and 1.4 commands live in their own files (TerralayerCommand.Forge.cs, TerralayerCommand.Trials.cs).
					if (!Forge(caller, lp, sub, args) && !Trials(caller, lp, sub, args))
						caller.Reply(Usage);
					break;
			}
		}

		/// <summary>
		/// 1.3.3: /tl secret lists the secret classes; /tl secret all (or a tier 1-5, or a name) unlocks them without
		/// doing their quests; /tl secret lock ... takes them away again. A class whose quest is already done comes back
		/// within a second of being locked (SecretClasses.Grant), so locking is for families that haven't done it.
		/// </summary>
		private static void Secret(CommandCaller caller, LegacyPlayer lp, string[] args)
		{
			bool locking = args.Length > 0 && args[0].Equals("lock", StringComparison.OrdinalIgnoreCase);
			string which = string.Join(" ", locking ? args.Skip(1) : args).Trim();

			if (which.Length == 0 && !locking) {
				foreach (SecretClass s in SecretClasses.All) {
					string name = ClassKits.Get(s.KitKey).Name;
					bool owned = SecretClasses.Unlocked(s, lp);
					caller.Reply($"T{s.Tier} {name}: {(owned ? "unlocked" : "locked")} ({s.Quest}{(SecretClasses.QuestDone(s, lp.Player) ? ", quest done" : "")})",
						owned ? ClassDefs.Get(s.Path).Color : Microsoft.Xna.Framework.Color.Gray);
				}
				caller.Reply("/tl secret all | <tier or name> unlocks; /tl secret lock all | <tier or name> locks.");
				return;
			}

			var targets = which.Length == 0 || which.Equals("all", StringComparison.OrdinalIgnoreCase)
				? SecretClasses.All
				: SecretClasses.All.Where(s => Matches(s, which)).ToArray();
			if (targets.Length == 0) {
				caller.Reply($"No secret class \"{which}\". Use a tier (1-5) or a name: {string.Join(", ", SecretClasses.All.Select(s => ClassKits.Get(s.KitKey).Name))}.");
				return;
			}
			foreach (SecretClass s in targets) {
				// The Empress unlocks her four classes (and, here, her Terraprisma Sovereign too).
				var kits = SecretClasses.KitsOf(s).ToList();
				if (s.Path == HeirClass.Empress)
					kits.Add(SecretClasses.TerraprismaKit);
				string name = s.Path == HeirClass.Empress ? "the Empress's classes" : ClassKits.Get(s.KitKey).Name;
				if (locking) {
					if (kits.Count(k => lp.UnlockedKits.Remove(k)) == 0)
						continue;
					bool back = SecretClasses.QuestDone(s, lp.Player);
					caller.Reply($"T{s.Tier} {name} locked." + (back ? " (Its quest is done, so it unlocks again in a moment.)" : ""));
				}
				else if (kits.Count(k => lp.UnlockedKits.Add(k)) > 0) {
					caller.Reply($"T{s.Tier} {name} unlocked.", ClassDefs.Get(s.Path).Color);
				}
			}
			// Nothing left to roll from a locked class: offer fresh heirs if the choice is up.
			if (locking && lp.PendingHeirChoice)
				lp.HeirOptions.Clear();
		}

		/// <summary>
		/// 1.3.3: the Empress's secret, for testing.
		///   /tl empress        her progress: Rod of Discord, floor-5 chart, daytime wins, the Terraprisma Sovereign
		///   /tl empress setup  everything the secret needs: the Rod of Discord, floor 5 opened, a chart of floor 5
		///   /tl empress win    a daytime victory with the current heir (unlocks her classes; counts the heir's class)
		///   /tl empress all    all four victories (unlocks the Terraprisma Sovereign too)
		///   /tl empress reset  forgets the Court: victories, her classes and her unique quest
		/// </summary>
		private static void Empress(CommandCaller caller, LegacyPlayer lp, string sub)
		{
			Player player = caller.Player;
			var sp = player.GetModPlayer<Secrets.SecretPlayer>();
			var color = ClassDefs.Get(HeirClass.Empress).Color;
			switch (sub) {
				case "setup":
					sp.RodOfDiscord = true;
					sp.EnsureEternals();
					if (TerralayerWorld.Instance.MaxFloorUnlocked < FloorDefs.Count)
						World(WorldAction.SetMaxFloor, FloorDefs.Count);
					player.QuickSpawnItem(player.GetSource_Misc("TerralayerTest"), Content.Items.FloorChart.Create(FloorDefs.Count));
					caller.Reply($"The Rod of Discord is yours, floor {FloorDefs.Count} is open and its chart is in your bag. /tl enter {FloorDefs.Count}, then find the room ringed in rainbow on the map (or /tl court to go straight in).", color);
					break;
				case "win":
					sp.OnCourtVictory();
					caller.Reply($"A daytime victory is recorded for {lp.HeirTitle}. Wins toward the Terraprisma Sovereign: {SecretClasses.EmpressVictories(player)}/4.", color);
					break;
				case "all":
					sp.EmpressSlain = true;
					foreach (string kit in SecretClasses.EmpressKits)
						sp.EmpressVictories.Add(kit);
					SecretClasses.Grant(player);
					caller.Reply("All four daytime victories recorded: the Empress's classes and the Terraprisma Sovereign are unlocked.", color);
					break;
				case "reset": {
					sp.EmpressSlain = false;
					sp.EmpressVictories.Clear();
					foreach (string kit in SecretClasses.EmpressKits.Append(SecretClasses.TerraprismaKit))
						lp.UnlockedKits.Remove(kit);
					var qp = player.GetModPlayer<Quests.QuestPlayer>();
					qp.Unique.RemoveAll(q => q.Type == Quests.QuestType.PrismaticSet);
					qp.Active.RemoveAll(q => q.Type == Quests.QuestType.PrismaticSet);
					qp.UniqueClaimed.Remove(Quests.QuestType.PrismaticSet);
					if (lp.PendingHeirChoice)
						lp.HeirOptions.Clear();
					caller.Reply("The Court is forgotten: no victories, her classes locked, her unique quest withdrawn. (The Rod of Discord stays.)", Microsoft.Xna.Framework.Color.Gray);
					break;
				}
				default: {
					bool chart = player.inventory.Any(i => i.ModItem is Content.Items.FloorChart c && c.Floor == FloorDefs.Count);
					caller.Reply($"Rod of Discord: {(sp.RodOfDiscord ? "claimed" : "not yet")}. Chart of floor {FloorDefs.Count}: {(chart ? "carried" : "not carried")}. Daytime Empress: {(sp.EmpressSlain ? "defeated" : "not yet")}. Wins toward the Terraprisma Sovereign: {SecretClasses.EmpressVictories(player)}/4 ({string.Join(", ", SecretClasses.EmpressKits.Where(sp.EmpressVictories.Contains).Select(k => ClassKits.Get(k).Name))}). Terraprisma Sovereign: {(lp.UnlockedKits.Contains(SecretClasses.TerraprismaKit) ? "unlocked" : "locked")}.", color);
					caller.Reply("/tl empress setup | win | all | reset, and /tl court to enter her Court.");
					break;
				}
			}
		}

		/// <summary>A tier number, the class's name or kit key, or its path name ("Tidecaller", "fishron", "3"...).</summary>
		private static bool Matches(SecretClass s, string arg) =>
			arg == s.Tier.ToString() || arg.Equals($"t{s.Tier}", StringComparison.OrdinalIgnoreCase)
			|| arg.Equals(s.KitKey, StringComparison.OrdinalIgnoreCase)
			|| arg.Equals(ClassKits.Get(s.KitKey).Name, StringComparison.OrdinalIgnoreCase)
			|| arg.Equals(s.Path.ToString(), StringComparison.OrdinalIgnoreCase);

		/// <summary>Overpowered test kit.</summary>
		private static void GiveMax(Player p)
		{
			var source = p.GetSource_Misc("TerralayerTest");
			p.QuickSpawnItem(source, RefinedWeapon.Create(ItemID.Zenith, Rarity.Legendary, RefinedWeapon.MaxLevel));
			foreach (int type in new[] { ItemID.RodOfHarmony, ItemID.SolarFlareHelmet, ItemID.SolarFlareBreastplate, ItemID.SolarFlareLeggings,
				ItemID.EmpressFlightBooster, ItemID.TerrasparkBoots, ItemID.CelestialShell, ItemID.AnkhShield, ItemID.MasterNinjaGear, ItemID.FishronWings })
				p.QuickSpawnItem(source, type);
			p.QuickSpawnItem(source, ItemID.SuperHealingPotion, 30);
		}

		private static void World(WorldAction action, int arg)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient)
				TerralayerNet.SendWorldAction(action, arg, "");
			else
				TerralayerWorld.Instance.ApplyAction(action, arg, "");
		}
	}
}
