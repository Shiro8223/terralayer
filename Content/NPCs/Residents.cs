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
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			StructureDef next = TerralayerWorld.Instance.NextStructure;
			string build = next != null ? $" Next on my list: the {next.Name}, for {Coins.FormatPlain(next.Cost)}." : "";
			return Pick(
				$"Welcome home, {lp.HeirTitle}. You have no tools, no pick, no axe - but you have coin, and coin builds.{build}",
				$"Every coin spent here outlives the one who earned it. The Gatekeeper's toll does not.{build}",
				$"Generation {lp.Generation}. The portraits keep multiplying.{build}");
		}

		public override void SetChatButtons(ref string button, ref string button2)
		{
			button = "Estate";
			button2 = "Skill Tree";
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
				return "The family book is still blank.";
			var sb = new StringBuilder("Recent ancestors: ");
			foreach (AncestorRecord a in lp.Ancestors.Take(3))
				sb.Append($"Gen {a.Generation} {ClassDefs.Get(a.Class).Name} - {a.Fate}   ");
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
			more = false;
			long purse = Coins.InPurse(Main.LocalPlayer) * lp.TollPercent / 100;
			long safe = Coins.InBanks(Main.LocalPlayer) * lp.SafeTollPercent / 100;
			string today = $"{lp.TollPercent}% of your purse ({Coins.FormatPlain(purse)}) and {lp.SafeTollPercent}% of what's in the safe ({Coins.FormatPlain(safe)})";
			return Pick(
				$"Down is easy. Up is the hard part. Toll today: {today}. The safe's the cheaper place to keep it.",
				$"Coin in your pocket pays me {lp.TollPercent}%. Coin in the safe pays half that. Whatever you find down there, you keep - if you live.",
				$"The Depths reshape themselves after every descent. Rifts link the rooms. Find the guardian. Toll: {today}.")
				+ $" Difficulty: {(Common.Speedrun.ChallengeWorld.Active ? "Normal (challenge)" : DifficultyDefs.Name(lp.ChosenDifficulty))}.";
		}

		// 1.3.3: short button labels (long ones ran past the chat box). "Difficulty" opens a picker window; with the
		// speedrun board available, the second button is "More..." with both behind it.
		private static bool more;

		public override void SetChatButtons(ref string button, ref string button2)
		{
			bool speedrun = Common.Speedrun.SpeedrunClient.Enabled;
			if (more) {
				button = "Difficulty";
				button2 = "Speedrun";
				return;
			}
			button = "Descend";
			button2 = speedrun ? "More..." : "Difficulty";
		}

		/// <summary>Every descent starts at the top: floor 1.</summary>
		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			bool speedrun = Common.Speedrun.SpeedrunClient.Enabled;
			if (!more && !firstButton && speedrun) {
				more = true;
				Main.npcChatText = "Set how hard the Depths fight back (and how well they pay), or try a speedrun challenge.";
				return;
			}
			bool difficulty = more ? firstButton : !firstButton;
			bool board = more && !firstButton;
			more = false;
			CloseChat();
			if (difficulty)
				ModContent.GetInstance<UISystem>().OpenDifficulty();
			else if (board)
				ModContent.GetInstance<UI.SpeedrunUISystem>().OpenBoard();
			else
				Main.LocalPlayer.GetModPlayer<LegacyPlayer>().RequestEnterRun(1);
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

		public override string GetChat() => Pick(
			"Bring me shards from the Depths and I'll hammer another edge onto that blade. Each one costs more than the last.",
			"Two trinkets that ought to be one? I can put them together. For a fee.",
			"Got gear you're not wearing? I'll buy it. Better coin in your purse than rust in your pack.",
			"I don't sell weapons. The good ones are found, fused and earned.");

		public override void SetChatButtons(ref string button, ref string button2) => button = "Forge";

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (!firstButton)
				return;
			CloseChat();
			ModContent.GetInstance<UISystem>().OpenSmith();
		}
	}

	/// <summary>Rune Sanctum. Sells common runes; three identical runes fuse into a rarer one.</summary>
	[AutoloadHead]
	public class Runeweaver : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.Wizard;
		protected override int VanillaHeadIndex => 10;
		protected override string[] Names => new[] { "Ysmay", "Corvin", "Liesel", "Aurelio", "Thessaly", "Morwen" };
		protected override string Structure => "Sanctum";

		public override string GetChat() => Pick(
			"My stock travels with the threads: six runes, never the same twice. Come back after your next descent and it'll all have changed.",
			"Feeling lucky? A sealed pouch holds one rune. Could be a common scrap, could be a legend with perfect odds.",
			"Carry three runes of one kind and one rarity and they'll fuse into something rarer, and steadier: the fused rune keeps the best odds of the three.");

		public override void SetChatButtons(ref string button, ref string button2) => button = ShopButton;

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (firstButton)
				shopName = "Shop";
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
			for (int i = 0; i < stock.Count; i++)
				if (!lp.RuneStockSold.Contains(i))
					items[slot++] = stock[i];
			var pouch = new Item(ModContent.ItemType<RunePouch>()) { shopCustomPrice = (int)RunePouch.Price };
			items[slot] = pouch;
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
			"Potions, bandages, a stern talking-to. The first two cost money.",
			"The Field Kit upgrade means I pack potions for every heir, free. You're welcome.",
			"I've stitched up three generations of your family. Mostly the same wounds.");

		public override void SetChatButtons(ref string button, ref string button2) => button = ShopButton;

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (firstButton)
				shopName = "Shop";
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
	/// Cartographer's Tower: the homestead's artist. 1.3.3: sells a chart for each opened floor (dearer the deeper it
	/// goes; see FloorChart), and can pin the layout in place.
	/// </summary>
	[AutoloadHead]
	public class Cartographer : LegacyTownNPC
	{
		protected override int VanillaTemplate => NPCID.Painter;
		protected override int VanillaHeadIndex => 17;
		protected override string[] Names => new[] { "Mercator", "Ines", "Ptolemy", "Odile", "Ansel", "Rosalind" };
		protected override string Structure => "Tower";

		public override string GetChat() => TerralayerWorld.Instance.LayoutPinned
			? "Your layout is pinned: same rooms, same rifts, every descent. The Gatekeeper charges extra for it."
			: Pick("The Depths reshape after every descent. I can pin them in place, for a price at the gate.",
				"A chart for every floor you've opened. The deeper the floor, the harder it was to draw. Every room, every rift.",
				"The fifth floor's chart gave me trouble. Some corners wouldn't stay one colour.");

		public override void SetChatButtons(ref string button, ref string button2)
		{
			button = "Buy Charts";
			button2 = TerralayerWorld.Instance.LayoutPinned ? "Unpin Layout" : "Pin Layout";
		}

		public override void AddShops()
		{
			var shop = new NPCShop(Type, "Charts");
			for (int f = 1; f <= FloorDefs.Count; f++)
				shop.Add(FloorChart.Create(f), FloorOpened(f));
			shop.Register();
		}

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (!firstButton) {
				bool now = !TerralayerWorld.Instance.LayoutPinned;
				if (Main.netMode == NetmodeID.MultiplayerClient)
					Common.Net.TerralayerNet.SendWorldAction(Common.Net.WorldAction.TogglePin, 0, "");
				else
					TerralayerWorld.Instance.ApplyAction(Common.Net.WorldAction.TogglePin, 0, "");
				Main.npcChatText = now ? "Pinned. Your next descents will match the last one." : "Unpinned. The Depths will shift again.";
				return;
			}
			shopName = "Charts";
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
		}

		public override bool CheckActive() => false;

		public override bool CanChat() => true;

		public override string GetChat() => Main.rand.Next(3) switch {
			0 => "Ah, a customer! Prices are high down here. Supply and demand, and nobody supplies anything.",
			1 => "Wings, boots, hooks - things that keep your feet off the spikes. Interested?",
			_ => "I've seen a lot of heirs come through. Some even twice. Different faces, same family nose."
		};

		public override void SetChatButtons(ref string button, ref string button2) => button = Terraria.Localization.Language.GetTextValue("LegacyInterface.28");

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (firstButton)
				shopName = "Shop";
		}

		private static Item Priced(int type, int gold, int stack = 1) => new(type, stack) { shopCustomPrice = Item.buyPrice(gold: gold) };

		/// <summary>The shop must exist for vanilla to open it; its contents are replaced every visit (see ModifyActiveShop).</summary>
		public override void AddShops() => new NPCShop(Type, "Shop").Add(ItemID.LesserHealingPotion).Register();

		/// <summary>Everything a Peddler might carry: (minimum floor, weight, how to make it).</summary>
		private static readonly (int floor, int weight, Func<int, Random, Item> make)[] Pool = {
			// Potions
			(1, 6, (f, r) => { Item i = Loot.Healing(f, 2); i.shopCustomPrice = Item.buyPrice(gold: 1 + f); return i; }),
			(1, 3, (f, r) => Priced(ItemID.ManaPotion, 1, 2)),
			(1, 3, (f, r) => Priced(ItemID.IronskinPotion, 2)),
			(1, 3, (f, r) => Priced(ItemID.RegenerationPotion, 2)),
			(1, 3, (f, r) => Priced(ItemID.SwiftnessPotion, 2)),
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
			(1, 3, (f, r) => { Item i = RuneItem.Create((RuneType)r.Next((int)RuneType.Count), r.NextDouble() < 0.25 ? Rarity.Rare : Rarity.Uncommon, r, shop: true); i.shopCustomPrice = Item.buyPrice(gold: 10); return i; }),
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
			// 1.3.3: now and then a Spelunker's Charter, until the family has the class.
			if (!Main.LocalPlayer.GetModPlayer<LegacyPlayer>().UnlockedKits.Contains(SpelunkersCharter.KitKey))
				options.Add(CharterOption);
			int slot = 0;
			items[slot++] = options[0].make(floor, rng); // healing potions, always
			options.RemoveAt(0);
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
