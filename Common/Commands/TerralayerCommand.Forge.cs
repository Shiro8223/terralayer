using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Commands
{
	/// <summary>1.3.6, The Forge: test commands for materials, Sigils, armour, the Wardrobe, the merger and the Legend Shrine.</summary>
	public partial class TerralayerCommand
	{
		private static readonly string[] ForgeHelp = {
			"/tl mats [amount]: every floor's material (default 20 each).",
			"/tl sigil [melee|ranged|magic|summon|tide|all] [rarity] [amount]: Sigils (default: one of each class, Common).",
			"/tl base [helm|chest|legs|all] [tier 1-5] [light|medium|heavy]: Armour Bases (default: a full Tier 1 Medium set).",
			"/tl armour <light|medium|heavy> [tier] [melee|ranged|magic|summon|tide] [rarity]: a full crafted set.",
			"/tl found [floor]: three found armour pieces from that floor (to salvage at the Smith).",
			"/tl essence [amount]: Rune Essence (default 100).",
			"/tl dupes [amount] [rarity]: copies of one random rune, for the merger (default 7 Common).",
			"/tl wardrobe [all | clear]: list unlocked looks, unlock every vanilla armour look, or clear them.",
			"/tl sets: your armour set right now (weights, classes, affinity, matched runes).",
			"/tl refine <0-10>: sets the held weapon's refinement.",
			"/tl evolvecost: the Smithy's price to evolve the held weapon.",
			"/tl legend [on | off | ready]: every shrine is a Legend Shrine (this client only), or make the held weapon Epic +10 with the materials and gold to pay.",
		};

		private static Rarity? ParseRarity(string s) => s != null && Enum.TryParse(s, true, out Rarity r) && r <= Rarity.Legendary ? r : null;

		private static SigilKind? ParseSigil(string s) => s != null && Enum.TryParse(s, true, out SigilKind k) && k < SigilKind.Count ? k : null;

		private static ArmourWeight? ParseWeight(string s) => s?.ToLowerInvariant() switch {
			"light" or "l" => ArmourWeight.Light,
			"medium" or "m" => ArmourWeight.Medium,
			"heavy" or "h" => ArmourWeight.Heavy,
			_ => null
		};

		private static ArmourSlot? ParseSlot(string s) => s?.ToLowerInvariant() switch {
			"helm" or "head" or "helmet" => ArmourSlot.Head,
			"chest" or "body" or "chestplate" => ArmourSlot.Body,
			"legs" or "leggings" or "greaves" => ArmourSlot.Legs,
			_ => null
		};

		private static string Arg(string[] args, int i) => args.Length > i ? args[i] : null;

		private static int IntArg(string[] args, int i, int fallback, int min, int max) =>
			args.Length > i && int.TryParse(args[i], out int v) ? Math.Clamp(v, min, max) : fallback;

		/// <summary>Handles the 1.3.6 commands; false if <paramref name="sub"/> isn't one of them.</summary>
		private static bool Forge(CommandCaller caller, LegacyPlayer lp, string sub, string[] args)
		{
			Player player = caller.Player;
			var source = player.GetSource_Misc("TerralayerTest");
			switch (sub) {
				case "help":
					string topic = Arg(args, 1)?.ToLowerInvariant();
					if (topic == "forge")
						foreach (string line in ForgeHelp)
							caller.Reply(line);
					else if (topic == "trials")
						foreach (string line in TrialsHelp)
							caller.Reply(line);
					else
						caller.Reply("/tl help forge (1.3.6 commands) | /tl help trials (1.4 commands)");
					return true;

				case "mats":
				case "materials": {
					int n = IntArg(args, 1, 20, 1, 999);
					for (int t = 1; t <= ForgeDefs.Tiers; t++)
						player.QuickSpawnItem(source, ForgeDefs.MaterialType(t), n);
					caller.Reply($"{n} of each floor's material given (Ancient Iron, Livingroot Fibre, Cinder Ingot, Prism Shard, Temple Relic).");
					return true;
				}

				case "sigil":
				case "sigils": {
					string which = Arg(args, 1)?.ToLowerInvariant() ?? "classes";
					Rarity rarity = ParseRarity(Arg(args, 2)) ?? Rarity.Common;
					int n = IntArg(args, 3, 1, 1, 20);
					SigilKind[] kinds = which switch {
						"all" => Enum.GetValues<SigilKind>().Where(k => k < SigilKind.Count).ToArray(),
						"classes" => new[] { SigilKind.Melee, SigilKind.Ranged, SigilKind.Magic, SigilKind.Summon },
						_ => ParseSigil(which) is SigilKind k ? new[] { k } : Array.Empty<SigilKind>()
					};
					if (kinds.Length == 0) {
						caller.Reply("Sigil kinds: melee, ranged, magic, summon, tide, or all.");
						return true;
					}
					foreach (SigilKind k in kinds)
						for (int i = 0; i < n; i++)
							player.QuickSpawnItem(source, SigilItem.Create(k, rarity));
					caller.Reply($"{n * kinds.Length} {rarity} Sigil{(n * kinds.Length == 1 ? "" : "s")} given ({string.Join(", ", kinds)}).");
					return true;
				}

				case "base":
				case "bases": {
					string which = Arg(args, 1)?.ToLowerInvariant() ?? "all";
					int tier = IntArg(args, 2, 1, 1, ForgeDefs.Tiers);
					ArmourWeight weight = ParseWeight(Arg(args, 3)) ?? ArmourWeight.Medium;
					ArmourSlot[] slots = which == "all" ? new[] { ArmourSlot.Head, ArmourSlot.Body, ArmourSlot.Legs }
						: ParseSlot(which) is ArmourSlot one ? new[] { one } : Array.Empty<ArmourSlot>();
					if (slots.Length == 0) {
						caller.Reply("Slots: helm, chest, legs or all.");
						return true;
					}
					foreach (ArmourSlot s in slots)
						player.QuickSpawnItem(source, ArmourBase.Create(s, tier, weight));
					caller.Reply($"Tier {tier} {weight} Armour Base{(slots.Length == 1 ? "" : "s")} given. Craft at the Smith's Armoury tab.");
					return true;
				}

				case "armour":
				case "armor": {
					if (ParseWeight(Arg(args, 1)) is not ArmourWeight weight) {
						caller.Reply("/tl armour <light|medium|heavy> [tier] [melee|ranged|magic|summon|tide] [rarity]");
						return true;
					}
					int tier = IntArg(args, 2, 3, 1, ForgeDefs.Tiers);
					SigilKind kind = ParseSigil(Arg(args, 3)) ?? SigilKind.Melee;
					Rarity rarity = ParseRarity(Arg(args, 4)) ?? Rarity.Rare;
					foreach (ArmourSlot s in new[] { ArmourSlot.Head, ArmourSlot.Body, ArmourSlot.Legs })
						player.QuickSpawnItem(source, CraftedArmour.Create(s, weight, tier, kind, rarity, 0));
					caller.Reply($"A Tier {tier} {weight} set attuned to {kind} ({rarity} Sigils) given: {ForgeDefs.SetTotal(tier, weight)} defence in all.");
					return true;
				}

				case "found": {
					int floor = IntArg(args, 1, 2, 1, ForgeDefs.Tiers);
					var rng = new Random(Main.rand.Next());
					for (int i = 0; i < 3; i++)
						player.QuickSpawnItem(source, Loot.RollArmor(floor, rng, 1, lp.Class));
					caller.Reply($"Three found armour pieces from floor {floor} given. Salvage them at the Smith's Armoury tab.");
					return true;
				}

				case "essence": {
					int n = IntArg(args, 1, 100, 1, 9999);
					player.QuickSpawnItem(source, ModContent.ItemType<RuneEssence>(), n);
					caller.Reply($"{n} Rune Essence given.");
					return true;
				}

				case "dupes":
				case "dupe": {
					int n = IntArg(args, 1, 7, 1, 30);
					Rarity rarity = ParseRarity(Arg(args, 2)) ?? Rarity.Common;
					var rng = new Random(Main.rand.Next());
					Item first = Loot.RuneOfRarity(rarity, rng);
					player.QuickSpawnItem(source, first);
					for (int i = 1; i < n; i++) {
						Item copy = first.ModItem is RuneItem w ? RuneItem.Create(w.Kind, rarity, rng) : ArmorRuneItem.Create(((ArmorRuneItem)first.ModItem).Kind, rarity, rng);
						player.QuickSpawnItem(source, copy);
					}
					caller.Reply($"{n} copies of {rarity} {first.Name} given. Merge them at a Runeforge (Rune Merger, top left).");
					return true;
				}

				case "wardrobe": {
					var sets = player.GetModPlayer<ArmourSets>();
					string what = Arg(args, 1)?.ToLowerInvariant();
					if (what == "all") {
						int added = 0;
						for (int t = 1; t < ItemID.Count; t++)
							if (ContentSamples.ItemsByType.TryGetValue(t, out Item i) && RunedArmor.IsArmor(i) && sets.Unlock(t))
								added++;
						caller.Reply($"{added} looks added: every vanilla armour piece is in your Wardrobe.");
					}
					else if (what == "clear") {
						sets.Wardrobe.Clear();
						caller.Reply("Wardrobe cleared.");
					}
					else
						caller.Reply($"Wardrobe: {sets.LooksFor(ArmourSlot.Head).Count} helms, {sets.LooksFor(ArmourSlot.Body).Count} chests, {sets.LooksFor(ArmourSlot.Legs).Count} legs. (/tl wardrobe all | clear)");
					return true;
				}

				case "sets":
				case "set": {
					var sets = player.GetModPlayer<ArmourSets>();
					string pieces = string.Join(", ", Enumerable.Range(0, 3).Select(i => player.armor[i]).Where(i => !i.IsAir).Select(i => {
						var r = RunedArmor.Of(i);
						return r == null ? i.Name : $"{i.Name} (T{r.Tier} {r.Weight}{(r.Attuned ? $", {r.SigilRarity} {r.Sigil}" : "")}, {r.Runes.Count}/{r.Capacity(i, player)} runes)";
					}));
					caller.Reply($"Worn: {(pieces.Length > 0 ? pieces : "nothing")}.");
					caller.Reply($"Set: {sets.Set}  main {sets.Main1}, off {sets.Off}  |  full weight: {sets.FullWeight}  |  affinity: {(sets.Affinity ? "yes" : "no")} ({ArmourSets.AffinityName(lp.Class)})  |  defence {player.statDefense}");
					if (sets.Matched.Count > 0)
						caller.Reply($"Matched runes: {string.Join(", ", sets.Matched)}.");
					return true;
				}

				case "refine": {
					var r = RefinedWeapon.Of(player.HeldItem);
					if (r == null) {
						caller.Reply("Hold a Terralayer weapon first.");
						return true;
					}
					int to = IntArg(args, 1, RefinedWeapon.MaxLevel - 1, 0, RefinedWeapon.MaxLevel - 1);
					r.Level = to + 1;
					r.Fusion = 0;
					caller.Reply($"{player.HeldItem.Name} is now +{to}.");
					return true;
				}

				case "evolvecost": {
					int slot = player.selectedItem;
					if (lp.SmithyEvolveCost(slot) is var (mat, n, shards, gold))
						caller.Reply($"Evolving {player.HeldItem.Name} at the Smithy costs {n} {Lang.GetItemNameValue(mat)}, {shards} Refinement Shards and {Coins.FormatPlain(gold)}. You {(lp.CanPaySmithyEvolve(slot) ? "can" : "can't")} pay it.");
					else
						caller.Reply($"The held item can't evolve at the Smithy (it needs a Terralayer weapon with a next stage, refined to +{RefinedWeapon.SmithyEvolveLevel - 1}, and not a spare).");
					return true;
				}

				case "legend": {
					string what = Arg(args, 1)?.ToLowerInvariant();
					if (what == "ready") {
						var r = RefinedWeapon.Of(player.HeldItem);
						if (r == null) {
							caller.Reply("Hold a Terralayer weapon first.");
							return true;
						}
						r.Rarity = Rarity.Epic;
						r.Level = RefinedWeapon.MaxLevel;
						r.Fusion = 0;
						player.HeldItem.rare = RarityDefs.Vanilla(Rarity.Epic);
						for (int t = 1; t <= ForgeDefs.Tiers; t++)
							player.QuickSpawnItem(source, ForgeDefs.MaterialType(t), ForgeDefs.LegendMaterials);
						Coins.GiveCoins(player, ForgeDefs.LegendGold);
						caller.Reply($"{player.HeldItem.Name} is Epic at +{RefinedWeapon.MaxLevel - 1}, and you have the materials and gold the Legend Shrine wants. (/tl legend on makes every shrine one.)");
						return true;
					}
					Shrines.ForceLegend = what == "on" || what != "off" && !Shrines.ForceLegend;
					caller.Reply(Shrines.ForceLegend
						? "Every shrine acts as a Legend Shrine for you now (this client only; the room's decoration doesn't change). /tl legend off to stop."
						: $"Shrines are back to normal: a Legend Shrine replaces {Shrines.LegendChance:P0} of shrines from floor {Shrines.LegendFloor}.", new Color(255, 170, 60));
					return true;
				}
			}
			return false;
		}
	}
}
