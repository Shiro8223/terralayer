using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Net;
using Terralayer.Common.Players;
using Terralayer.Common.Quests;
using Terralayer.Common.Secrets;
using Terralayer.Content.Items;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Commands
{
	/// <summary>1.4, Trials: test commands for the new runes, Relics, capstones, Master guardians, the Demon Heart and the Colosseum.</summary>
	public partial class TerralayerCommand
	{
		private static readonly string[] TrialsHelp = {
			"/tl newrunes [rarity]: the eleven 1.4 class runes (default Rare).",
			"/tl synergy <thermal|venom|frozen|all> [rarity]: the rune pair for a synergy (Ember+Frost, Hive+Venom, Storm+Frost).",
			"/tl forms: a weapon rune, an armour rune and a Sigil at every rarity, to compare their looks.",
			"/tl unique [dogmere|bluefire|both]: unique runes (for a capstone's Signature socket).",
			"/tl relic [all|<name>|trinket [n]|charm <rune> [rarity]]: Relics (all six), Trinkets, or a Rune Charm holding a rune.",
			"/tl capstone [<class>|all]: forged capstones. /tl capstone ready [class]: a stage-5 weapon at +10 with the Sigil, materials and gold to forge it.",
			"/tl zenith: the three swords at +10 and a Meowmere (the Zenith's recipe).",
			"/tl signature <dogmere|bluefire|none>: sets the held capstone's Signature rune.",
			"/tl difficulty <normal|expert|master>: your next descent's difficulty.",
			"/tl master [on|off]: Master guardian mechanics on any boss, anywhere (single player).",
			"/tl guardian <kingslime|eye|queenbee|deerclops|skeletron|wof|destroyer|twins|prime|queenslime|plantera|golem|empress>: spawns one near you (single player).",
			"/tl bluefire: every Eye of Cthulhu alive burns blue (the Bluefire secret's state).",
			"/tl heart [give|slot|clear|quest|complete]: a Demon Heart, its slot on or off, or the Heart of the Wall quest pinned or done.",
			"/tl torches [halls|verdant|cinder|prism|temple|all]: Colosseum torches (default: the full set).",
			"/tl marble [clear]: to this floor's Marble Cave room, or clear the room you're in.",
			"/tl colosseum <status|open|enter|skip|reset>: the Paladin Colosseum (open: a portal in the room you're in).",
		};

		/// <summary>Handles the 1.4 commands; false if <paramref name="sub"/> isn't one of them.</summary>
		private static bool Trials(CommandCaller caller, LegacyPlayer lp, string sub, string[] args)
		{
			Player player = caller.Player;
			var source = player.GetSource_Misc("TerralayerTest");
			bool single = Main.netMode == NetmodeID.SinglePlayer;
			string a1 = Arg(args, 1)?.ToLowerInvariant();
			switch (sub) {
				case "newrunes": {
					Rarity rarity = ParseRarity(a1) ?? Rarity.Rare;
					for (var t = RuneType.Ichor; t < RuneType.Count; t++)
						player.QuickSpawnItem(source, RuneItem.Create(t, rarity));
					caller.Reply($"The eleven class runes ({rarity}): Ichor, Cursed, Ricochet, Piercing (ranged); Riposte, Cleave (melee); Echo, Overflow (magic); Pack Tactics, Tagmaster, Sentinel (summon). Each works only on its class's weapons.");
					return true;
				}

				case "synergy":
				case "synergies": {
					Rarity rarity = ParseRarity(Arg(args, 2)) ?? Rarity.Rare;
					var pairs = new List<(string name, RuneType a, RuneType b)> {
						("Thermal Shock", RuneType.Ember, RuneType.Frost),
						("Venom Bees", RuneType.Hive, RuneType.Venom),
						("Frozen Arcs", RuneType.Storm, RuneType.Frost),
					};
					var pick = a1 switch {
						"thermal" or "thermalshock" or "shock" => pairs.Take(1),
						"venom" or "bees" or "hive" => pairs.Skip(1).Take(1),
						"frozen" or "arcs" or "storm" => pairs.Skip(2),
						"all" => pairs,
						_ => null
					};
					if (pick == null) {
						caller.Reply("/tl synergy <thermal|venom|frozen|all> [rarity]");
						return true;
					}
					foreach (var (name, a, b) in pick) {
						player.QuickSpawnItem(source, RuneItem.Create(a, rarity));
						player.QuickSpawnItem(source, RuneItem.Create(b, rarity));
						caller.Reply($"{name}: {a} + {b} ({rarity}). Socket both in one weapon; the tooltip lists the synergy.", new Color(255, 200, 120));
					}
					return true;
				}

				case "forms": {
					for (var r = Rarity.Common; r <= Rarity.Legendary; r++) {
						player.QuickSpawnItem(source, RuneItem.Create(RuneType.Starfall, r));
						player.QuickSpawnItem(source, ArmorRuneItem.Create(ArmorRuneType.Fortitude, r));
						player.QuickSpawnItem(source, SigilItem.Create(SigilKind.Melee, r));
					}
					caller.Reply("A Starfall rune, a Fortitude rune and a Melee Sigil at every rarity, Common to Legendary: each rarity has its own form.");
					return true;
				}

				case "unique": {
					bool dog = a1 is null or "both" or "all" or "dogmere" or "dog";
					bool blue = a1 is null or "both" or "all" or "bluefire" or "blue";
					if (!dog && !blue) {
						caller.Reply("/tl unique [dogmere|bluefire|both]");
						return true;
					}
					if (dog)
						player.QuickSpawnItem(source, UniqueRuneItem.TypeFor(UniqueRune.Dogmere));
					if (blue)
						player.QuickSpawnItem(source, UniqueRuneItem.TypeFor(UniqueRune.Bluefire));
					caller.Reply("Unique runes given. Hold a capstone and right-click one to set it in the Signature socket (/tl capstone for a capstone).");
					return true;
				}

				case "relic":
				case "relics":
					Relic(caller, player, args);
					return true;

				case "capstone":
				case "capstones":
					Capstone(caller, lp, args);
					return true;

				case "zenith": {
					foreach (int type in Capstones.ZenithSwords)
						player.QuickSpawnItem(source, RefinedWeapon.Create(type, Rarity.Epic, RefinedWeapon.MaxLevel));
					player.QuickSpawnItem(source, RefinedWeapon.Create(ItemID.Meowmere, Rarity.Legendary));
					for (int t = 1; t <= ForgeDefs.Tiers; t++)
						player.QuickSpawnItem(source, ForgeDefs.MaterialType(t), Capstones.MaterialsEach);
					Utilities.Coins.GiveCoins(player, Capstones.Gold);
					caller.Reply($"True Excalibur, Terra Blade and The Horseman's Blade at +{RefinedWeapon.MaxLevel - 1}, a Meowmere, and the materials and gold: forge the Zenith at the Smith's Armoury (Capstones).", new Color(255, 215, 80));
					return true;
				}

				case "signature": {
					var r = RefinedWeapon.Of(player.HeldItem);
					if (r == null || !r.Capstone) {
						caller.Reply("Hold a capstone first (/tl capstone gives one).");
						return true;
					}
					UniqueRune u = a1 switch {
						"dogmere" or "dog" => UniqueRune.Dogmere,
						"bluefire" or "blue" => UniqueRune.Bluefire,
						"none" or "clear" or "off" => UniqueRune.None,
						_ => UniqueRune.Count
					};
					if (u == UniqueRune.Count) {
						caller.Reply("/tl signature <dogmere|bluefire|none>");
						return true;
					}
					r.Signature = u;
					caller.Reply(u == UniqueRune.None ? $"{player.HeldItem.Name}'s Signature socket is empty." : $"{player.HeldItem.Name} carries {UniqueRuneDefs.Name(u)} in its Signature socket.");
					return true;
				}

				case "difficulty": {
					DungeonDifficulty? d = a1 switch {
						"normal" or "n" => DungeonDifficulty.Normal,
						"expert" or "e" => DungeonDifficulty.Expert,
						"master" or "m" => DungeonDifficulty.Master,
						_ => null
					};
					if (d == null) {
						caller.Reply($"Your next descent is on {lp.ChosenDifficulty}. /tl difficulty <normal|expert|master> to change it.");
						return true;
					}
					lp.ChosenDifficulty = d.Value;
					caller.Reply($"Your next descent is on {d.Value}. (The current one keeps its own: /tl home, then /tl enter.)");
					return true;
				}

				case "master": {
					if (!single) {
						caller.Reply("/tl master is single player only. In multiplayer, set /tl difficulty master and fight a guardian in its arena.");
						return true;
					}
					MasterGuardian.DevAnywhere = a1 == "on" || a1 != "off" && !MasterGuardian.DevAnywhere;
					caller.Reply(MasterGuardian.DevAnywhere
						? "Master guardian mechanics are on for every boss, anywhere (until /tl master off or you leave the world). /tl guardian <name> spawns one."
						: "Master guardian mechanics are back to Master descents only, in the guardian's arena.", new Color(255, 120, 80));
					return true;
				}

				case "guardian":
					Guardian(caller, player, a1);
					return true;

				case "bluefire":
					if (!Main.npc.Any(n => n.active && n.type == NPCID.EyeofCthulhu)) {
						caller.Reply("No Eye of Cthulhu is alive. /tl guardian eye spawns one (or freeze one with a Frost rune on a Master descent, the real way).");
						return true;
					}
					World(WorldAction.Bluefire, 0);
					caller.Reply("The Eye burns blue: its breath turns blue and it drops the Bluefire rune when it dies.", new Color(120, 200, 255));
					return true;

				case "heart":
					Heart(caller, lp, a1);
					return true;

				case "torch":
				case "torches": {
					var kinds = new List<TorchKind>();
					if (a1 is null or "all" or "set")
						for (var k = TorchKind.Halls; k < TorchKind.Count; k++)
							kinds.Add(k);
					else if (Enum.TryParse(a1, true, out TorchKind one) && one < TorchKind.Count)
						kinds.Add(one);
					else {
						caller.Reply("/tl torches [halls|verdant|cinder|prism|temple|all]");
						return true;
					}
					foreach (TorchKind k in kinds)
						player.QuickSpawnItem(source, ColosseumTorch.TypeFor(k));
					caller.Reply(kinds.Count > 1
						? "The five Colosseum torches. On a Master descent, floor 1: clear the Marble Cave (/tl marble), plant them all, then set off a bomb by one of its rifts."
						: $"A {Lang.GetItemNameValue(ColosseumTorch.TypeFor(kinds[0]))} given.");
					return true;
				}

				case "marble":
					Marble(caller, lp, a1);
					return true;

				case "colosseum":
					ColosseumCommand(caller, lp, a1);
					return true;
			}
			return false;
		}

		private static void Relic(CommandCaller caller, Player player, string[] args)
		{
			var source = player.GetSource_Misc("TerralayerTest");
			string what = Arg(args, 1)?.ToLowerInvariant();
			switch (what) {
				case null:
				case "all":
					for (var k = RelicKind.RuneCharm; k < RelicKind.Count; k++)
						player.QuickSpawnItem(source, k == RelicKind.RuneCharm
							? RelicDefs.Create(k, RuneItem.Create(RuneType.Ember, Rarity.Rare))
							: RelicDefs.Create(k));
					caller.Reply("All six Relics (the Rune Charm holds a Rare Ember rune). They're accessories: equip them.");
					return;
				case "trinket":
				case "trinkets": {
					int n = IntArg(args, 2, 5, 1, 99);
					player.QuickSpawnItem(source, ModContent.ItemType<RelicTrinket>(), n);
					caller.Reply($"{n} Trinket{(n == 1 ? "" : "s")}: set a rune or a Sigil into one at the Smith's Armoury (Relics). /tl mats for the materials.");
					return;
				}
				case "charm": {
					string runeName = Arg(args, 2);
					if (runeName == null || !Enum.TryParse(runeName, true, out RuneType rune) || rune >= RuneType.Count) {
						caller.Reply("/tl relic charm <rune> [rarity], e.g. /tl relic charm frost epic");
						return;
					}
					Rarity rarity = ParseRarity(Arg(args, 3)) ?? Rarity.Rare;
					player.QuickSpawnItem(source, RelicDefs.Create(RelicKind.RuneCharm, RuneItem.Create(rune, rarity)));
					caller.Reply($"A Rune Charm holding a {rarity} {rune} rune (half potency, on whatever weapon you use; only one charm works at a time).");
					return;
				}
			}
			RelicKind? kind = what switch {
				"runecharm" => RelicKind.RuneCharm,
				"ashen" or "ashenheart" or "heart" => RelicKind.AshenHeart,
				"prism" or "prismlens" or "lens" => RelicKind.PrismLens,
				"baton" or "conductor" or "conductorbaton" => RelicKind.ConductorBaton,
				"mark" or "hunter" or "huntersmark" => RelicKind.HuntersMark,
				"hourglass" or "crackedhourglass" => RelicKind.CrackedHourglass,
				_ => null
			};
			if (kind == null) {
				caller.Reply("/tl relic [all | runecharm | ashen | prism | baton | mark | hourglass | trinket [n] | charm <rune> [rarity]]");
				return;
			}
			player.QuickSpawnItem(source, kind == RelicKind.RuneCharm
				? RelicDefs.Create(kind.Value, RuneItem.Create(RuneType.Ember, Rarity.Rare))
				: RelicDefs.Create(kind.Value));
			caller.Reply($"{RelicDefs.Name(kind.Value)}: {RelicDefs.Effect(kind.Value)}.");
		}

		private static HeirClass? ParseCapstoneClass(string s)
		{
			if (s == null)
				return null;
			if (s is "tidecaller" or "tide")
				return HeirClass.Fishron;
			return Enum.TryParse(s, true, out HeirClass c) && Capstones.ByClass.ContainsKey(c) ? c : null;
		}

		private static void Capstone(CommandCaller caller, LegacyPlayer lp, string[] args)
		{
			Player player = caller.Player;
			var source = player.GetSource_Misc("TerralayerTest");
			string what = Arg(args, 1)?.ToLowerInvariant();
			string classes = string.Join(", ", Capstones.ByClass.Keys.Select(c => c == HeirClass.Fishron ? "tidecaller" : c.ToString().ToLowerInvariant()));

			if (what == "ready") {
				HeirClass cls = ParseCapstoneClass(Arg(args, 2)?.ToLowerInvariant())
					?? (Capstones.ByClass.ContainsKey(lp.Class) ? lp.Class : HeirClass.Knight);
				int[] pool = Loot.WeaponPool(cls, Loot.Stages);
				if (pool.Length == 0) {
					caller.Reply($"{cls} has no stage-5 weapons.");
					return;
				}
				Item weapon = RefinedWeapon.Create(pool[0], Rarity.Epic, RefinedWeapon.MaxLevel);
				player.QuickSpawnItem(source, weapon);
				player.QuickSpawnItem(source, SigilItem.Create(Capstones.SigilFor(weapon), Rarity.Legendary));
				for (int t = 1; t <= ForgeDefs.Tiers; t++)
					player.QuickSpawnItem(source, ForgeDefs.MaterialType(t), Capstones.MaterialsEach);
				Utilities.Coins.GiveCoins(player, Capstones.Gold);
				caller.Reply($"{Lang.GetItemNameValue(pool[0])} at +{RefinedWeapon.MaxLevel - 1}, a Legendary {Capstones.SigilFor(weapon)} Sigil, {Capstones.MaterialsEach} of each material and {Utilities.Coins.FormatPlain(Capstones.Gold)}: forge {Lang.GetItemNameValue(Capstones.ByClass[cls])} at the Smith's Armoury (Capstones).", new Color(255, 215, 80));
				return;
			}

			IEnumerable<HeirClass> which;
			if (what is "all")
				which = Capstones.ByClass.Keys;
			else if (what == null)
				which = new[] { Capstones.ByClass.ContainsKey(lp.Class) ? lp.Class : HeirClass.Knight };
			else if (ParseCapstoneClass(what) is HeirClass one)
				which = new[] { one };
			else {
				caller.Reply($"/tl capstone [<class>|all|ready [class]]. Classes: {classes}.");
				return;
			}
			var names = new List<string>();
			foreach (HeirClass c in which) {
				int type = Capstones.ByClass[c];
				player.QuickSpawnItem(source, Capstones.Forge(new Item(type), type));
				names.Add(Lang.GetItemNameValue(type));
			}
			caller.Reply($"Forged capstone{(names.Count == 1 ? "" : "s")}: {string.Join(", ", names)} (Legendary, +0, an empty Signature socket).", new Color(255, 215, 80));
		}

		private static readonly Dictionary<string, int[]> GuardianNames = new() {
			["kingslime"] = new int[] { NPCID.KingSlime },
			["eye"] = new int[] { NPCID.EyeofCthulhu },
			["eoc"] = new int[] { NPCID.EyeofCthulhu },
			["queenbee"] = new int[] { NPCID.QueenBee },
			["deerclops"] = new int[] { NPCID.Deerclops },
			["skeletron"] = new int[] { NPCID.SkeletronHead },
			["wof"] = new int[] { NPCID.WallofFlesh },
			["wall"] = new int[] { NPCID.WallofFlesh },
			["destroyer"] = new int[] { NPCID.TheDestroyer },
			["twins"] = new int[] { NPCID.Retinazer, NPCID.Spazmatism },
			["prime"] = new int[] { NPCID.SkeletronPrime },
			["queenslime"] = new int[] { NPCID.QueenSlimeBoss },
			["plantera"] = new int[] { NPCID.Plantera },
			["golem"] = new int[] { NPCID.Golem },
			["empress"] = new int[] { NPCID.HallowBoss },
			["eol"] = new int[] { NPCID.HallowBoss },
		};

		private static readonly HashSet<int> NightGuardians = new() {
			NPCID.EyeofCthulhu, NPCID.SkeletronHead, NPCID.TheDestroyer, NPCID.Retinazer, NPCID.Spazmatism, NPCID.SkeletronPrime,
		};

		private static void Guardian(CommandCaller caller, Player player, string name)
		{
			if (Main.netMode != NetmodeID.SinglePlayer) {
				caller.Reply("/tl guardian is single player only. In multiplayer: /tl difficulty master, /tl enter <floor>, /tl boss.");
				return;
			}
			if (name == null || !GuardianNames.TryGetValue(name, out int[] types)) {
				caller.Reply("/tl guardian <kingslime|eye|queenbee|deerclops|skeletron|wof|destroyer|twins|prime|queenslime|plantera|golem|empress>");
				return;
			}
			if (types.Any(NightGuardians.Contains) && Main.dayTime) {
				Main.dayTime = false;
				Main.time = 0;
			}
			int dir = player.direction == 0 ? 1 : player.direction;
			for (int i = 0; i < types.Length; i++) {
				int type = types[i];
				int x = (int)player.Center.X + dir * (420 + i * 160);
				int y = (int)player.Center.Y - (type == NPCID.WallofFlesh || type == NPCID.Golem || type == NPCID.KingSlime || type == NPCID.Deerclops ? 40 : 320);
				DepthsSystem.SpawnGate(() => NPC.NewNPC(player.GetSource_Misc("TerralayerTest"), x, y, type, Start: 1, Target: player.whoAmI));
			}
			string note = MasterGuardian.DevAnywhere ? "Master mechanics are on." : "Master mechanics are off (/tl master on to see them here).";
			if (types[0] == NPCID.WallofFlesh)
				note += " The Wall is built for its own arena: for a faithful fight, /tl enter 3 then /tl boss.";
			caller.Reply($"{string.Join(" and ", types.Select(t => Lang.GetNPCNameValue(t)))} spawned. {note}", new Color(255, 120, 80));
		}

		private static void Heart(CommandCaller caller, LegacyPlayer lp, string what)
		{
			Player player = caller.Player;
			switch (what) {
				case null:
				case "give":
					player.QuickSpawnItem(player.GetSource_Misc("TerralayerTest"), ItemID.DemonHeart);
					caller.Reply(lp.DemonHeart
						? "A Demon Heart given. Your heart slot is already open, so it won't eat."
						: "A Demon Heart given. Right-click it to eat it: it opens an extra accessory slot in Terralayer worlds (Normal worlds included).");
					return;
				case "slot":
				case "on":
					lp.DemonHeart = true;
					caller.Reply("The Demon Heart's accessory slot is open.");
					return;
				case "clear":
				case "off":
					lp.DemonHeart = false;
					caller.Reply("The Demon Heart's slot is closed (an accessory left in it stays there, unused, until the slot reopens).");
					return;
				case "quest":
					player.GetModPlayer<QuestPlayer>().DevHeart(false);
					caller.Reply("Heart of the Wall is pinned to the Herald's board. To do it for real: accept it, then on Master start from floor 1 and slay the Wall of Flesh on floor 3.");
					return;
				case "complete":
				case "done":
					player.GetModPlayer<QuestPlayer>().DevHeart(true);
					caller.Reply("Heart of the Wall is accepted and complete: claim it at the Herald.");
					return;
			}
			caller.Reply("/tl heart [give|slot|clear|quest|complete]");
		}

		private static RoomPlan MarbleRoom() =>
			DepthsSystem.Instance.Plan?.Rooms.FirstOrDefault(r => r.Arch == Depths.Archetype.MarbleCave);

		private static void Marble(CommandCaller caller, LegacyPlayer lp, string what)
		{
			Player player = caller.Player;
			var depths = DepthsSystem.Instance;
			if (depths.Plan == null || !lp.InRun) {
				caller.Reply("Enter the Depths first (/tl difficulty master, then /tl enter 1).");
				return;
			}
			if (what == "clear") {
				RoomPlan here = depths.RoomOf(player);
				if (here == null || here.Id == depths.Plan.BossRoom) {
					caller.Reply("Stand in the room to clear (not the guardian's arena).");
					return;
				}
				World(WorldAction.ClearRoom, here.Id);
				caller.Reply($"Room {here.Id} ({here.Arch}) cleared: its enemies are slain.");
				return;
			}
			RoomPlan room = MarbleRoom();
			if (room == null) {
				caller.Reply($"Floor {depths.Floor}'s layout has no Marble Cave room. It appears on floor 1 layouts only some of the time: /tl home and /tl enter 1 for a fresh one.");
				return;
			}
			player.Teleport(FloorPlan.StandPosition(room.Feature, player));
			string state = room.Id < depths.Rooms.Length && depths.Rooms[room.Id].Cleared ? "cleared" : "not cleared yet (/tl marble clear once its enemies arrive)";
			caller.Reply($"Into the Marble Cave (room {room.Id}, {state}).", new Color(230, 230, 240));
		}

		private static void ColosseumCommand(CommandCaller caller, LegacyPlayer lp, string what)
		{
			Player player = caller.Player;
			var c = Colosseum.Instance;
			var depths = DepthsSystem.Instance;
			switch (what) {
				case null:
				case "status": {
					string planted = string.Join(", ", Enumerable.Range(0, (int)TorchKind.Count)
						.Where(i => c.Planted[i] != Point.Zero).Select(i => ((TorchKind)i).ToString()));
					caller.Reply($"Colosseum: {c.State}{(c.State == Colosseum.Phase.Fighting ? $", wave {c.Wave} of {Colosseum.WaveSizes.Length}" : "")}; arena {(c.Built ? "built" : "not built")}; " +
						$"torches planted: {(planted.Length == 0 ? "none" : planted)}{(c.Room >= 0 ? $" (room {c.Room})" : "")}.");
					return;
				}
				case "open": {
					RoomPlan here = depths.RoomOf(player);
					if (here == null || !lp.InRun) {
						caller.Reply("Stand in a Depths room first: the portal opens there (any room, any difficulty, for testing).");
						return;
					}
					World(WorldAction.ColosseumOpen, here.Id);
					caller.Reply($"The Colosseum's portal opens in room {here.Id}. Walk to it and press the interact key, or /tl colosseum enter.");
					return;
				}
				case "enter": {
					RoomPlan here = depths.RoomOf(player);
					if (!Colosseum.PortalIn(here)) {
						caller.Reply("Stand in the room with the Colosseum's portal first (/tl colosseum open makes one where you are).");
						return;
					}
					if (Main.netMode == NetmodeID.MultiplayerClient)
						TerralayerNet.SendTrialsEvent(TrialsEvent.EnterColosseum, 0);
					else
						player.Teleport(c.Enter(player));
					return;
				}
				case "skip":
					if (c.State != Colosseum.Phase.Fighting) {
						caller.Reply("No Colosseum fight is on.");
						return;
					}
					World(WorldAction.ColosseumSkip, 0);
					caller.Reply("This wave's Paladins fall.");
					return;
				case "reset":
					World(WorldAction.ColosseumReset, 0);
					caller.Reply("The Colosseum is back to idle (torches cleared, portal shut). Anyone in the arena: /tl home.");
					return;
			}
			caller.Reply("/tl colosseum <status|open|enter|skip|reset>");
		}
	}
}
