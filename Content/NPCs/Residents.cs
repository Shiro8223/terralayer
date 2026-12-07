using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terralayer.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.NPCs
{
	/// <summary>Starts with you. Runs the Estate (buildings, upgrades, classes) and keeps the family history.</summary>
	[AutoloadHead]
	public class Steward : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.Clothier;
		protected override int VanillaHeadIndex => 7;
		protected override string[] Names => new[] { "Edmund", "Harlow", "Percival", "Ambrose", "Tobias", "Ignatius" };
		protected override string Structure => "Hall";

		public override string GetChat()
		{
			// 1.3.4: straight to the Estate (it links to the skill tree).
			if (SkipToScreen(() => ModContent.GetInstance<UISystem>().OpenEstate()))
				return "";
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			StructureDef next = TerralayerWorld.Instance.NextStructure;
			string build = next != null ? Loc.T(" Next on my list: the {0}, for {1}.", next.Name, Coins.FormatPlain(next.Cost)) : "";
			return Pick(
				Loc.T("Welcome home, {0}. You have no tools, no pick, no axe - but you have coin, and coin builds.{1}", lp.HeirTitle, build),
				Loc.T("Every coin spent here outlives the one who earned it. The Gatekeeper's toll does not.{0}", build),
				Loc.T("Generation {0}. The portraits keep multiplying.{1}", lp.Generation, build));
		}

		public override void SetChatButtons(ref string button, ref string button2)
		{
			button = Loc.T("Estate");
			button2 = Loc.T("Skill Tree");
		}

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			CloseChat();
			if (firstButton)
				ModContent.GetInstance<UISystem>().OpenEstate();
			else
				ModContent.GetInstance<UISystem>().OpenSkillTree();
		}

		public static string Lineage(LegacyPlayer lp)
		{
			if (lp.Ancestors.Count == 0)
				return Loc.T("The family book is still blank.");
			var sb = new StringBuilder(Loc.T("Recent ancestors: "));
			foreach (AncestorRecord a in lp.Ancestors.Take(3))
				sb.Append(Loc.T("Gen {0} {1} - {2}   ", a.Generation, ClassDefs.Get(a.Class).Name, a.Fate));
			return sb.ToString();
		}

	}

	/// <summary>Starts with you. Takes the toll and sends you into the Depths.</summary>
	[AutoloadHead]
	public class Gatekeeper : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.TaxCollector;
		protected override int VanillaHeadIndex => 23;
		protected override string[] Names => new[] { "Mordecai", "Silas", "Obadiah", "Crane", "Vex", "Thaddeus" };
		protected override string Structure => "Gatehouse";

		public override string GetChat()
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			long purse = Coins.InPurse(Main.LocalPlayer) * lp.TollPercent / 100;
			long safe = Coins.InBanks(Main.LocalPlayer) * lp.SafeTollPercent / 100;
			string today = Loc.T("{0}% of your purse ({1}) and {2}% of what's in the safe ({3})", lp.TollPercent, Coins.FormatPlain(purse), lp.SafeTollPercent, Coins.FormatPlain(safe));
			return Pick(
				Loc.T("Down is easy. Up is the hard part. Toll today: {0}. The safe's the cheaper place to keep it.", today),
				Loc.T("Coin in your pocket pays me {0}%. Coin in the safe pays half that. Whatever you find down there, you keep - if you live.", lp.TollPercent),
				Loc.T("The Depths reshape themselves after every descent. Rifts link the rooms. Find the guardian. Toll: {0}.", today))
				+ Loc.T(" Difficulty: {0}.", (Common.Speedrun.ChallengeWorld.Active ? Loc.T("Normal (challenge)") : DifficultyDefs.Name(lp.ChosenDifficulty)));
		}

		// 1.3.4: Descend opens the Gate of the Depths, where the difficulty is chosen (your last choice preselected,
		// Normal until you pick another) before going down: choosing it is part of every descent now, not a separate
		// menu. The second button is the speedrun board, when it's available.
		public override void SetChatButtons(ref string button, ref string button2)
		{
			button = Loc.T("Descend");
			if (Common.Speedrun.SpeedrunClient.Enabled)
				button2 = Loc.T("Speedrun");
		}

		/// <summary>Every descent starts at the top: floor 1.</summary>
		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			CloseChat();
			if (firstButton)
				ModContent.GetInstance<UISystem>().OpenDifficulty();
			else
				ModContent.GetInstance<UI.SpeedrunUISystem>().OpenBoard();
		}
	}

	/// <summary>
	/// Smithy. Doesn't sell weapons: it refines yours with the Refinement Shards you find in chests, merges
	/// accessories together, and buys the gear you aren't using.
	/// </summary>
	[AutoloadHead]
	public class Smith : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.Demolitionist;
		protected override int VanillaHeadIndex => 4;
		protected override string[] Names => new[] { "Brunhild", "Torvald", "Hagen", "Magda", "Osric", "Grete" };
		protected override string Structure => "Smithy";

		// 1.3.4: straight to the forge.
		public override string GetChat() => SkipToScreen(() => ModContent.GetInstance<UISystem>().OpenSmith()) ? "" : Pick(
			Loc.T("Bring me shards from the Depths and I'll hammer another edge onto that blade. Each one costs more than the last."),
			Loc.T("Two trinkets that ought to be one? I can put them together. For a fee."),
			Loc.T("Got gear you're not wearing? I'll buy it. Better coin in your purse than rust in your pack."),
			Loc.T("I don't sell weapons. The good ones are found, fused and earned."));

		public override void SetChatButtons(ref string button, ref string button2) => button = Loc.T("Forge");

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (!firstButton)
				return;
			CloseChat();
			ModContent.GetInstance<UISystem>().OpenSmith();
		}
	}

	/// <summary>Rune Sanctum. Sells runes and (1.3.6) Sigils; identical runes merge into a rarer one at the Runeforge.</summary>
	[AutoloadHead]
	public class Runeweaver : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.Wizard;
		protected override int VanillaHeadIndex => 10;
		protected override string[] Names => new[] { "Ysmay", "Corvin", "Liesel", "Aurelio", "Thessaly", "Morwen" };
		protected override string Structure => "Sanctum";

		public override string GetChat() => Pick(
			Loc.T("My stock travels with the threads: six runes, never the same twice. Come back after your next descent and it'll all have changed."),
			Loc.T("Feeling lucky? A sealed pouch holds one rune. Could be a common scrap, could be a legend with perfect odds."),
			Loc.T("Runes of one kind and one rarity merge into something rarer at the Runeforge's merger. Feed it more than it asks and the new rune holds steadier."),
			Loc.T("A rune you'll never use isn't wasted: break it down into Essence at the merger, and the Essence stands in for missing runes."),
			Loc.T("Sigils give armour its class at the Smith, or an accessory its family at the Tinker's Bench. I keep a couple on the shelf."),
			Loc.T("Two runes of one kind on one weapon work together now. Two fires burn hotter than one."),
			Loc.T("The Rune Vault by the forge keeps runes through any death. The safe? Money only, these days."));

		public override void SetChatButtons(ref string button, ref string button2) => button = ShopButton;

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (firstButton)
				shopName = Loc.T("Shop");
		}

		public override void AddShops() => new NPCShop(Type, "Shop").Add(ModContent.ItemType<RunePouch>()).Register();

		/// <summary>The stock is rebuilt each time the shop opens: this heir's current travelling stock, minus what's sold, then pouches.</summary>
		public override void ModifyActiveShop(string shopName, Item[] items)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			for (int i = 0; i < items.Length; i++)
				items[i] = new Item();
			int slot = 0;
			List<Item> stock = RuneStock.Generate(lp.RuneStockSeed);
			for (int i = 0; i < stock.Count; i++) {
				int left = lp.RuneStockLeft(i);
				if (left <= 0)
					continue;
				SetShopStock(stock[i], left);
				items[slot++] = stock[i];
			}
			var pouch = new Item(ModContent.ItemType<RunePouch>()) { shopCustomPrice = (int)RunePouch.Price };
			items[slot] = pouch;
		}

		/// <summary>Marks a rune with how many are left in the shop (-1: not in a shop).</summary>
		public static void SetShopStock(Item item, int left)
		{
			if (item?.ModItem is RuneItem r)
				r.ShopStock = left;
			else if (item?.ModItem is ArmorRuneItem a)
				a.ShopStock = left;
			else if (item?.ModItem is SigilItem s)
				s.ShopStock = left;
		}

		/// <summary>Gives each rune on sale fresh "unproven" odds (shop runes top out 20 points lower).</summary>
		public static void RerollOdds(Item[] items)
		{
			foreach (Item item in items) {
				if (item?.ModItem is RuneItem r)
					r.Chance = RuneOdds.Roll(r.Rarity, null, shop: true);
				else if (item?.ModItem is ArmorRuneItem a)
					a.Chance = RuneOdds.Roll(a.Rarity, null, shop: true);
			}
		}
	}

	/// <summary>Infirmary. Sells potions to carry into the next descent.</summary>
	[AutoloadHead]
	public class Healer : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.Nurse;
		protected override int VanillaHeadIndex => 3;
		protected override string[] Names => new[] { "Agnes", "Rosamund", "Clement", "Wilhelmina", "Faye", "Barnaby" };
		protected override string Structure => "Infirmary";

		public override string GetChat() => Pick(
			Loc.T("Potions, bandages, a stern talking-to. The first two cost money."),
			Loc.T("The Field Kit upgrade means I pack potions for every heir, free. You're welcome."),
			Loc.T("I've stitched up three generations of your family. Mostly the same wounds."));

		public override void SetChatButtons(ref string button, ref string button2) => button = ShopButton;

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (firstButton)
				shopName = Loc.T("Shop");
		}

		public override void AddShops()
		{
			new NPCShop(Type, "Shop")
				.Add(Priced(ItemID.LesserHealingPotion, 0, 50))
				.Add(Priced(ItemID.LesserManaPotion, 0, 30))
				.Add(Priced(ItemID.HealingPotion, 1), FloorOpened(2))
				.Add(Priced(ItemID.ManaPotion, 0, 60), FloorOpened(2))
				.Add(Priced(ItemID.GreaterHealingPotion, 3), FloorOpened(4))
				.Add(Priced(ItemID.IronskinPotion, 1))
				.Add(Priced(ItemID.RegenerationPotion, 1))
				.Add(Priced(ItemID.SwiftnessPotion, 1))
				.Add(Priced(ItemID.ArcheryPotion, 1), FloorOpened(2))
				.Add(Priced(ItemID.MagicPowerPotion, 1), FloorOpened(2))
				.Add(Priced(ItemID.SummoningPotion, 1), FloorOpened(2))
				.Add(Priced(ItemID.WrathPotion, 2), FloorOpened(3))
				.Add(Priced(ItemID.RagePotion, 2), FloorOpened(3))
				.Add(Priced(ItemID.EndurancePotion, 2), FloorOpened(3))
				.Add(Priced(ItemID.LifeforcePotion, 3), FloorOpened(4))
				.Register();
		}
	}

	/// <summary>
	/// Cartographer's Tower: the homestead's artist. 1.3.4: her table (CartographerUI) sells a chart for each floor once
	/// you've explored enough of it (see FloorChart.Conditions), and the Atlas of Fixed Ways, which pins the layout.
	/// </summary>
	[AutoloadHead]
	public class Cartographer : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.Painter;
		protected override int VanillaHeadIndex => 17;
		protected override string[] Names => new[] { "Mercator", "Ines", "Ptolemy", "Odile", "Ansel", "Rosalind" };
		protected override string Structure => "Tower";

		public override string GetChat() => TerralayerWorld.Instance.LayoutPinned
			? Loc.T("Your layout is pinned: same rooms, same rifts, every descent. The Gatekeeper charges extra for it.")
			: Pick(Loc.T("The Depths reshape after every descent. I can pin them in place, for a price at the gate."),
				Loc.T("A chart for every floor you've opened. The deeper the floor, the harder it was to draw. Every room, every rift."),
				Loc.T("The fifth floor's chart gave me trouble. Some corners wouldn't stay one colour."));

		public override void SetChatButtons(ref string button, ref string button2) => button = Loc.T("Charts & Atlas");

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (!firstButton)
				return;
			CloseChat();
			ModContent.GetInstance<UISystem>().OpenCartographer();
		}
	}

	/// <summary>A wandering trader found in merchant rooms deep in the Depths.</summary>
	public class Peddler : ModNPC
	{
		public override string Texture => $"Terraria/Images/NPC_{NPCID.TravellingMerchant}";

		public override void SetStaticDefaults()
		{
			Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.TravellingMerchant];
			NPCID.Sets.ExtraFramesCount[Type] = NPCID.Sets.ExtraFramesCount[NPCID.TravellingMerchant];
			NPCID.Sets.AttackFrameCount[Type] = NPCID.Sets.AttackFrameCount[NPCID.TravellingMerchant];
		}

		public override void SetDefaults()
		{
			NPC.friendly = true;
			NPC.width = 18;
			NPC.height = 40;
			NPC.aiStyle = NPCAIStyleID.FaceClosestPlayer;
			NPC.lifeMax = 250;
			NPC.dontTakeDamage = true;
			NPC.dontTakeDamageFromHostiles = true;
			NPC.immortal = true;
			AnimationType = NPCID.TravellingMerchant;
			// 1.3.4.1: synced to every player wherever they are. Vanilla only sends an NPC to players within about 150
			// tiles when it changes, and the Peddler stands still, so only whoever walked into the trader's camp first
			// ever saw (or could trade with) it.
			NPC.netAlways = true;
		}

		public override bool CheckActive() => false;

		/// <summary>1.3.4.1: a fresh sync every two seconds, for players who joined or arrived after it appeared.</summary>
		public override void PostAI()
		{
			if (Main.netMode == NetmodeID.Server && (Main.GameUpdateCount + (uint)NPC.whoAmI) % 120 == 0)
				NPC.netUpdate = true;
		}

		public override bool CanChat() => true;

		public override string GetChat() => Main.rand.Next(3) switch {
			0 => Loc.T("Ah, a customer! Prices are high down here. Supply and demand, and nobody supplies anything."),
			1 => Loc.T("Wings, boots, hooks - things that keep your feet off the spikes. Interested?"),
			_ => Loc.T("I've seen a lot of heirs come through. Some even twice. Different faces, same family nose.")
		};

		public override void SetChatButtons(ref string button, ref string button2) => button = Terraria.Localization.Language.GetTextValue("LegacyInterface.28");

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (firstButton)
				shopName = Loc.T("Shop");
		}

		private static Item Priced(int type, int gold, int stack = 1) => new(type, stack) { shopCustomPrice = Item.buyPrice(gold: gold) };

		/// <summary>The shop must exist for vanilla to open it; its contents are replaced every visit (see ModifyActiveShop).</summary>
		public override void AddShops() => new NPCShop(Type, "Shop").Add(ItemID.LesserHealingPotion).Register();

		public const int VerdantTorchGold = 25;

		/// <summary>Everything a Peddler might carry: (minimum floor, weight, how to make it).</summary>
		private static readonly (int floor, int weight, Func<int, Random, Item> make)[] Pool = {
			// Potions
			(1, 6, (f, r) => { Item i = Loot.Healing(f, 2); i.shopCustomPrice = Item.buyPrice(gold: 1 + f); return i; }),
			(1, 3, (f, r) => Priced(ItemID.ManaPotion, 1, 2)),
			(1, 3, (f, r) => Priced(ItemID.IronskinPotion, 2)),
			(1, 3, (f, r) => Priced(ItemID.RegenerationPotion, 2)),
			(1, 3, (f, r) => Priced(ItemID.SwiftnessPotion, 2)),
			(1, 2, (f, r) => Priced(ItemID.Bomb, 1, 3)), // 1.4: they can't break the Depths, but they can wake things
			(2, 2, (f, r) => Priced(ItemID.ArcheryPotion, 2)),
			(2, 2, (f, r) => Priced(ItemID.MagicPowerPotion, 2)),
			(2, 2, (f, r) => Priced(ItemID.SummoningPotion, 2)),
			(3, 2, (f, r) => Priced(ItemID.EndurancePotion, 3)),
			(3, 2, (f, r) => Priced(ItemID.WrathPotion, 3)),
			(3, 2, (f, r) => Priced(ItemID.RagePotion, 3)),
			(4, 2, (f, r) => Priced(ItemID.LifeforcePotion, 4)),
			// Mobility and utility accessories
			(1, 3, (f, r) => Priced(ItemID.CloudinaBottle, 8)),
			(1, 3, (f, r) => Priced(ItemID.HermesBoots, 8)),
			(1, 2, (f, r) => Priced(ItemID.Aglet, 4)),
			(1, 2, (f, r) => Priced(ItemID.Shackle, 4)),
			(1, 2, (f, r) => Priced(ItemID.BandofRegeneration, 10)),
			(2, 2, (f, r) => Priced(ItemID.AnkletoftheWind, 8)),
			(2, 2, (f, r) => Priced(ItemID.RocketBoots, 14)),
			(2, 2, (f, r) => Priced(ItemID.LuckyHorseshoe, 10)),
			(2, 2, (f, r) => Priced(ItemID.FrogLeg, 10)),
			(2, 2, (f, r) => Priced(ItemID.FeralClaws, 12)),
			(3, 2, (f, r) => Priced(ItemID.ObsidianSkull, 10)),
			(3, 1, (f, r) => Priced(ItemID.DualHook, 25)),
			(4, 1, (f, r) => Priced(ItemID.FairyWings, 60)),
			// Ammo
			(1, 2, (f, r) => Priced(ItemID.EndlessQuiver, 10)),
			(1, 2, (f, r) => Priced(ItemID.EndlessMusketPouch, 10)),
			// Runes and refinement
			(1, 3, (f, r) => { Item i = RuneItem.Create(RuneDefs.RollType(r), r.NextDouble() < 0.25 ? Rarity.Rare : Rarity.Uncommon, r, shop: true); i.shopCustomPrice = Item.buyPrice(gold: 10); return i; }),
			(1, 3, (f, r) => { Item i = ArmorRuneItem.Create((ArmorRuneType)r.Next((int)ArmorRuneType.Count), r.NextDouble() < 0.25 ? Rarity.Rare : Rarity.Uncommon, r, shop: true); i.shopCustomPrice = Item.buyPrice(gold: 10); return i; }),
			(1, 2, (f, r) => new Item(ModContent.ItemType<RunePouch>()) { shopCustomPrice = (int)RunePouch.Price }),
			(1, 2, (f, r) => { var i = new Item(ModContent.ItemType<RefinementShard>(), 2); i.shopCustomPrice = Item.buyPrice(gold: 3); return i; }),
			// 1.3.2
			(2, 2, (f, r) => new Item(ModContent.ItemType<Wayshard>()) { shopCustomPrice = Item.buyPrice(gold: 6 + 2 * f) }),
		};

		public const int StockSize = 10;

		/// <summary>Weight 1 against a pool of about 60: in roughly one merchant room in seven.</summary>
		private static readonly (int floor, int weight, Func<int, Random, Item> make) CharterOption =
			(2, 1, (f, r) => new Item(ModContent.ItemType<SpelunkersCharter>()) { shopCustomPrice = Item.buyPrice(gold: SpelunkersCharter.PriceGold(f)) });

		/// <summary>
		/// 1.3: a random stock instead of a fixed list. Ten picks from <see cref="Pool"/> (what this floor allows),
		/// always including healing potions. The same for the whole floor (seeded by the layout), new on every floor
		/// and every descent.
		/// </summary>
		public override void ModifyActiveShop(string shopName, Item[] items)
		{
			for (int i = 0; i < items.Length; i++)
				items[i] = new Item();
			var depths = DepthsSystem.Instance;
			int floor = Math.Max(1, depths.Floor);
			var rng = new Random((depths.Plan?.Seed ?? 1) * 7 + floor * 131);
			var options = Pool.Where(p => p.floor <= floor).ToList();
			// 1.3.3: now and then a Spelunker's Charter. 1.3.4.1: whoever you are, so every player sees the same stock
			// (it used to depend on your own family's unlocks); a family that already has the class can't buy it.
			options.Add(CharterOption);
			int slot = 0;
			items[slot++] = options[0].make(floor, rng); // healing potions, always
			options.RemoveAt(0);
			// 1.4: on floor 2, always the Colosseum's Verdant Torch.
			if (floor == 2)
				items[slot++] = new Item(ModContent.ItemType<VerdantTorch>()) { shopCustomPrice = Item.buyPrice(gold: VerdantTorchGold) };
			while (slot < StockSize && slot < items.Length && options.Count > 0) {
				int total = options.Sum(o => o.weight);
				int roll = rng.Next(total);
				int pick = 0;
				for (; pick < options.Count - 1; pick++) {
					roll -= options[pick].weight;
					if (roll < 0)
						break;
				}
				items[slot++] = options[pick].make(floor, rng);
				options.RemoveAt(pick);
			}
		}
	}
}
