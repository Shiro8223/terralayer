using System;
using System.Collections.Generic;
using System.Linq;
using Terralayer.Common.Heirs;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.ID;

namespace Terralayer.Common.Items
{
	public enum ChestKind
	{
		Wooden,   // rare finds in ordinary rooms
		Gold,     // treasure vaults
		Champion, // appears when an ambush room is cleared
		Guardian  // appears when a floor's guardian falls
	}

	/// <summary>
	/// Terralayer's loot. Weapons come in evolution lines of five stages; chests only ever hand out the early stages,
	/// and the late ones (Excalibur, Horseman's Blade...) are reached by merging and evolving. Every chest is one main
	/// item plus a couple of small extras.
	/// </summary>
	public static class Loot
	{
		public const int Stages = 5;

		/// <summary>Lines[path][line][stage]. Merging two copies can evolve a weapon to the next stage of its line.</summary>
		private static readonly Dictionary<HeirClass, int[][]> Lines = new() {
			[HeirClass.Knight] = new[] {
				new int[] { ItemID.CopperBroadsword, ItemID.EnchantedSword, ItemID.Muramasa, ItemID.Excalibur, ItemID.TrueExcalibur },
				new int[] { ItemID.IronBroadsword, ItemID.BladeofGrass, ItemID.NightsEdge, ItemID.TrueNightsEdge, ItemID.TerraBlade },
				new int[] { ItemID.CactusSword, ItemID.FieryGreatsword, ItemID.BreakerBlade, ItemID.ChlorophyteSaber, ItemID.TheHorsemansBlade },
			},
			[HeirClass.Ranger] = new[] {
				new int[] { ItemID.WoodenBow, ItemID.GoldBow, ItemID.MoltenFury, ItemID.HallowedRepeater, ItemID.Tsunami },
				new int[] { ItemID.FlintlockPistol, ItemID.Handgun, ItemID.PhoenixBlaster, ItemID.Uzi, ItemID.VenusMagnum },
				new int[] { ItemID.Boomstick, ItemID.Minishark, ItemID.Shotgun, ItemID.Megashark, ItemID.ChainGun },
			},
			[HeirClass.Arcanist] = new[] {
				new int[] { ItemID.AmethystStaff, ItemID.DiamondStaff, ItemID.CrystalStorm, ItemID.CrystalSerpent, ItemID.RazorbladeTyphoon },
				new int[] { ItemID.WandofSparking, ItemID.Flamelash, ItemID.CursedFlames, ItemID.RainbowRod, ItemID.ShadowbeamStaff },
				new int[] { ItemID.Vilethorn, ItemID.WaterBolt, ItemID.SkyFracture, ItemID.MagicalHarp, ItemID.BubbleGun },
			},
			[HeirClass.Shadowblade] = new[] {
				new int[] { ItemID.Katana, ItemID.Starfury, ItemID.DeathSickle, ItemID.PsychoKnife, ItemID.InfluxWaver },
				new int[] { ItemID.WoodYoyo, ItemID.Rally, ItemID.Valor, ItemID.Amarok, ItemID.Kraken },
				new int[] { ItemID.Code1, ItemID.Cascade, ItemID.FormatC, ItemID.Yelets, ItemID.TheEyeOfCthulhu },
			},
			[HeirClass.Berserker] = new[] {
				new int[] { ItemID.Spear, ItemID.Trident, ItemID.DarkLance, ItemID.Gungnir, ItemID.NorthPole },
				new int[] { ItemID.BallOHurt, ItemID.BlueMoon, ItemID.Sunfury, ItemID.DaoofPow, ItemID.Flairon },
				new int[] { ItemID.WoodenBoomerang, ItemID.EnchantedBoomerang, ItemID.ThornChakram, ItemID.LightDisc, ItemID.PossessedHatchet },
			},
			[HeirClass.Beastcaller] = new[] {
				new int[] { ItemID.SlimeStaff, ItemID.HornetStaff, ItemID.SpiderStaff, ItemID.OpticStaff, ItemID.RavenStaff },
				new int[] { ItemID.BabyBirdStaff, ItemID.ImpStaff, ItemID.PirateStaff, ItemID.Smolstar, ItemID.PygmyStaff },
				new int[] { ItemID.BlandWhip, ItemID.ThornWhip, ItemID.BoneWhip, ItemID.SwordWhip, ItemID.ScytheWhip },
			},
			[HeirClass.Riftwalker] = new[] {
				new int[] { ItemID.MagicMissile, ItemID.SpaceGun, ItemID.LaserRifle, ItemID.HeatRay, ItemID.ChargedBlasterCannon },
				new int[] { ItemID.ThunderStaff, ItemID.MagicDagger, ItemID.ShadowFlameKnife, ItemID.VampireKnives, ItemID.ScourgeoftheCorruptor },
				new int[] { ItemID.ZapinatorGray, ItemID.ZapinatorOrange, ItemID.MeteorStaff, ItemID.LaserMachinegun, ItemID.SpectreStaff },
			},
			[HeirClass.Chronomancer] = new[] {
				new int[] { ItemID.SapphireStaff, ItemID.FlowerofFrost, ItemID.FrostStaff, ItemID.BlizzardStaff, ItemID.StaffoftheFrostHydra },
				new int[] { ItemID.TheUndertaker, ItemID.Revolver, ItemID.ClockworkAssaultRifle, ItemID.SniperRifle, ItemID.Xenopopper },
				new int[] { ItemID.LeadBroadsword, ItemID.LightsBane, ItemID.Cutlass, ItemID.Keybrand, ItemID.Seedler },
			},
			// Tidecaller (secret): weapons of the deep
			[HeirClass.Fishron] = new[] {
				new int[] { ItemID.Swordfish, ItemID.PurpleClubberfish, ItemID.ObsidianSwordfish, ItemID.Bladetongue, ItemID.Anchor },
				new int[] { ItemID.Harpoon, ItemID.Musket, ItemID.Toxikarp, ItemID.Gatligator, ItemID.TacticalShotgun },
				new int[] { ItemID.AquaScepter, ItemID.GoldenShower, ItemID.CrystalVileShard, ItemID.VenomStaff, ItemID.TempestStaff },
			},
			// Spelunker (1.3.3): mining tools as weapons. The terrain stays protected, so they only ever hit monsters.
			[HeirClass.Spelunker] = new[] {
				new int[] { ItemID.CopperPickaxe, ItemID.GoldPickaxe, ItemID.ReaverShark, ItemID.Picksaw, ItemID.ShroomiteDiggingClaw },
				new int[] { ItemID.DeathbringerPickaxe, ItemID.MoltenPickaxe, ItemID.AdamantiteDrill, ItemID.ChlorophyteDrill, ItemID.LaserDrill },
				new int[] { ItemID.LeadHammer, ItemID.MeteorHamaxe, ItemID.MoltenHamaxe, ItemID.Pwnhammer, ItemID.TheAxe },
			},
			// Corsair (secret, 1.3.3): cutlasses, flintlocks and chains.
			[HeirClass.Corsair] = new[] {
				new int[] { ItemID.GoldBroadsword, ItemID.FalconBlade, ItemID.BeamSword, ItemID.Frostbrand, ItemID.DD2SquireBetsySword },
				new int[] { ItemID.RedRyder, ItemID.QuadBarrelShotgun, ItemID.OnyxBlaster, ItemID.VortexBeater, ItemID.SDMG },
				new int[] { ItemID.ChainKnife, ItemID.Mace, ItemID.FlamingMace, ItemID.KOCannon, ItemID.ChainGuillotines },
			},
			// Discordant (secret, 1.3.3): staves, summons and phaseblades of chaos. (The Empress of Light's own weapons
			// belong to the Empress class.)
			[HeirClass.Discordant] = new[] {
				new int[] { ItemID.EmeraldStaff, ItemID.RubyStaff, ItemID.UnholyTrident, ItemID.InfernoFork, ItemID.NebulaArcanum },
				new int[] { ItemID.FlinxStaff, ItemID.StormTigerStaff, ItemID.XenoStaff, ItemID.StardustCellStaff, ItemID.RainbowCrystalStaff },
				new int[] { ItemID.PurplePhaseblade, ItemID.PurplePhasesaber, ItemID.Arkhalis, ItemID.DD2SquireDemonSword, ItemID.DayBreak },
			},
			// Lunarch (secret, 1.3.3): blades, bows and tomes that end in the Moon Lord's treasures.
			[HeirClass.Lunarch] = new[] {
				new int[] { ItemID.PlatinumBroadsword, ItemID.BoneSword, ItemID.TitaniumSword, ItemID.StarWrath, ItemID.Meowmere },
				new int[] { ItemID.PlatinumBow, ItemID.HellwingBow, ItemID.DaedalusStormbow, ItemID.DD2BetsyBow, ItemID.Phantasm },
				new int[] { ItemID.TopazStaff, ItemID.BookofSkulls, ItemID.ClingerStaff, ItemID.NebulaBlaze, ItemID.LastPrism },
			},
			// Empress (secret, 1.3.3): five lines, each ending in one of the Empress of Light's treasures.
			[HeirClass.Empress] = new[] {
				new int[] { ItemID.PearlwoodSword, ItemID.WhitePhaseblade, ItemID.WhitePhasesaber, ItemID.ChlorophyteClaymore, ItemID.PiercingStarlight },
				new int[] { ItemID.PearlwoodBow, ItemID.DemonBow, ItemID.Marrow, ItemID.PulseBow, ItemID.FairyQueenRangedItem },
				new int[] { ItemID.AbigailsFlower, ItemID.FireWhip, ItemID.CoolWhip, ItemID.MaceWhip, ItemID.RainbowWhip },
				new int[] { ItemID.AmberStaff, ItemID.DemonScythe, ItemID.NimbusRod, ItemID.RainbowGun, ItemID.FairyQueenMagicItem },
				new int[] { ItemID.VampireFrogStaff, ItemID.SanguineStaff, ItemID.DeadlySphereStaff, ItemID.MoonlordTurretStaff, ItemID.EmpressBlade },
			},
		};

		private static HashSet<int> lineWeapons;

		/// <summary>Is this item a stage of any evolution line? (Mining tools only count as weapons when they are.)</summary>
		public static bool IsLineWeapon(int type)
		{
			lineWeapons ??= Lines.Values.SelectMany(l => l).SelectMany(l => l).ToHashSet();
			return lineWeapons.Contains(type);
		}

		/// <summary>The last stage of the line <paramref name="type"/> belongs to (itself if it's in none).</summary>
		public static int EvolutionLineEnd(int type)
		{
			foreach (int[][] path in Lines.Values)
				foreach (int[] line in path)
					if (Array.IndexOf(line, type) >= 0)
						return line[^1];
			return type;
		}

		// Thin pools, mobility early. No wings before tier 4. No basic Grappling Hook: every heir already starts with one.
		// 1.3.5: every tier gained class accessories and a defensive piece, and half of all accessory drops come from the
		// heir's own class (see RollAccessory). Each entry is tagged with the damage class it serves (null: any class).
		private static readonly (int type, Attunement? cls)[][] Accessories = {
			// (No Band of Regeneration: life only comes back through restoration in Terralayer.)
			new (int, Attunement?)[] { (ItemID.CloudinaBottle, null), (ItemID.HermesBoots, null), (ItemID.Aglet, null), (ItemID.ShinyRedBalloon, null),
				(ItemID.FeralClaws, Attunement.Melee), (ItemID.ClimbingClaws, null) },
			new (int, Attunement?)[] { (ItemID.AmethystHook, null), (ItemID.BlizzardinaBottle, null), (ItemID.LuckyHorseshoe, null), (ItemID.AnkletoftheWind, null),
				(ItemID.ObsidianSkull, null), (ItemID.SharkToothNecklace, null), (ItemID.BandofStarpower, Attunement.Magic), (ItemID.FrogLeg, null), (ItemID.ShoeSpikes, null),
				(ItemID.YoYoGlove, Attunement.Melee), (ItemID.ManaFlower, Attunement.Magic) },
			new (int, Attunement?)[] { (ItemID.RubyHook, null), (ItemID.SandstorminaBottle, null), (ItemID.RocketBoots, null), (ItemID.MagmaStone, Attunement.Melee),
				(ItemID.CelestialMagnet, Attunement.Magic), (ItemID.PanicNecklace, null), (ItemID.HoneyComb, null), (ItemID.TitanGlove, Attunement.Melee), (ItemID.CobaltShield, null),
				(ItemID.MagicQuiver, Attunement.Ranged), (ItemID.RifleScope, Attunement.Ranged), (ItemID.MagicCuffs, Attunement.Magic),
				(ItemID.ApprenticeScarf, Attunement.Summon), (ItemID.PygmyNecklace, Attunement.Summon), (ItemID.WormScarf, null), (ItemID.ObsidianShield, null) },
			new (int, Attunement?)[] { (ItemID.DualHook, null), (ItemID.FairyWings, null), (ItemID.WarriorEmblem, Attunement.Melee), (ItemID.RangerEmblem, Attunement.Ranged),
				(ItemID.SorcererEmblem, Attunement.Magic), (ItemID.SummonerEmblem, Attunement.Summon), (ItemID.CrossNecklace, null), (ItemID.StarCloak, null),
				(ItemID.PowerGlove, Attunement.Melee), (ItemID.MoltenQuiver, Attunement.Ranged), (ItemID.ArcaneFlower, Attunement.Magic),
				(ItemID.HerculesBeetle, Attunement.Summon), (ItemID.NecromanticScroll, Attunement.Summon), (ItemID.FrozenTurtleShell, null) },
			new (int, Attunement?)[] { (ItemID.IlluminantHook, null), (ItemID.LeafWings, null), (ItemID.AvengerEmblem, null), (ItemID.CharmofMyths, null),
				(ItemID.SpectreBoots, null), (ItemID.FleshKnuckles, null),
				(ItemID.BerserkerGlove, Attunement.Melee), (ItemID.FireGauntlet, Attunement.Melee), (ItemID.ReconScope, Attunement.Ranged),
				(ItemID.CelestialCuffs, Attunement.Magic), (ItemID.PapyrusScarab, Attunement.Summon), (ItemID.PaladinsShield, null) },
		};

		/// <summary>1.3.5: the share of accessory drops rolled from the heir's own class (the rest come from the whole tier).</summary>
		public const double ClassAccessoryChance = 0.5;

		private static readonly Dictionary<HeirClass, (Attunement cls, int weight)[]> pathClasses = new();

		/// <summary>
		/// 1.3.5: the damage classes a path fights with, weighted by how many of its weapons deal each, read from its own
		/// weapon lines (a Chronomancer's are magic, ranged and melee; a Riftwalker's magic and, from its knives, melee).
		/// </summary>
		public static (Attunement cls, int weight)[] AttunementsOf(HeirClass path)
		{
			if (pathClasses.TryGetValue(path, out var known))
				return known;
			var counts = new int[(int)Attunement.Count];
			if (Lines.TryGetValue(path, out int[][] lines))
				foreach (int[] line in lines)
					foreach (int type in line)
						if (ContentSamples.ItemsByType.TryGetValue(type, out Item sample) && sample.DamageType != null)
							counts[(int)AttunementDefs.Of(sample.DamageType)]++;
			var list = new List<(Attunement, int)>();
			for (int i = 0; i < counts.Length; i++)
				if (counts[i] > 0)
					list.Add(((Attunement)i, counts[i]));
			if (list.Count == 0)
				list.Add((Attunement.Melee, 1));
			return pathClasses[path] = list.ToArray();
		}

		/// <summary>One of the path's damage classes, by weight.</summary>
		public static Attunement RollAttunement(HeirClass path, Random rng)
		{
			var options = AttunementsOf(path);
			int roll = rng.Next(options.Sum(o => o.weight));
			foreach (var (cls, weight) in options) {
				if (roll < weight)
					return cls;
				roll -= weight;
			}
			return options[0].cls;
		}

		private static readonly int[][] Armor = {
			new int[] { ItemID.TinHelmet, ItemID.TinChainmail, ItemID.TinGreaves, ItemID.SilverHelmet, ItemID.SilverChainmail, ItemID.SilverGreaves },
			new int[] { ItemID.TungstenHelmet, ItemID.TungstenChainmail, ItemID.TungstenGreaves, ItemID.JungleHat, ItemID.JungleShirt, ItemID.JunglePants },
			new int[] { ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves, ItemID.NecroHelmet, ItemID.NecroBreastplate, ItemID.NecroGreaves },
			new int[] { ItemID.CobaltHelmet, ItemID.CobaltBreastplate, ItemID.CobaltLeggings, ItemID.MythrilHelmet, ItemID.MythrilChainmail, ItemID.MythrilGreaves },
			new int[] { ItemID.AdamantiteHelmet, ItemID.AdamantiteBreastplate, ItemID.AdamantiteLeggings, ItemID.TitaniumMask, ItemID.TitaniumBreastplate, ItemID.TitaniumLeggings },
		};

		private static readonly int[] HealingPotion = { ItemID.LesserHealingPotion, ItemID.LesserHealingPotion, ItemID.HealingPotion, ItemID.HealingPotion, ItemID.GreaterHealingPotion };
		private static readonly int[] ManaPotion = { ItemID.LesserManaPotion, ItemID.LesserManaPotion, ItemID.ManaPotion, ItemID.ManaPotion, ItemID.GreaterManaPotion };
		/// <summary>Only potions that help in a fight. (No spelunker, gravitation, gills, featherfall and the like.)</summary>
		private static readonly int[] BuffPotions = {
			ItemID.IronskinPotion, ItemID.RegenerationPotion, ItemID.SwiftnessPotion, ItemID.ArcheryPotion, ItemID.MagicPowerPotion,
			ItemID.SummoningPotion, ItemID.ThornsPotion, ItemID.WrathPotion, ItemID.RagePotion, ItemID.EndurancePotion, ItemID.ManaRegenerationPotion,
		};

		public static int ClampTier(int tier) => Math.Clamp(tier, 1, Stages);

		/// <summary>Stage-N weapons across all lines of a path (the Smith sells stage 1).</summary>
		public static int[] WeaponPool(HeirClass c, int stage)
		{
			int[][] lines = Lines[c];
			var pool = new int[lines.Length];
			for (int i = 0; i < lines.Length; i++)
				pool[i] = lines[i][ClampTier(stage) - 1];
			return pool;
		}

		/// <summary>The next stage of a weapon's evolution line, or 0 if it has none (or is the last stage).</summary>
		public static int EvolutionOf(int itemType)
		{
			foreach (var pair in Lines)
				foreach (int[] line in pair.Value) {
					int i = Array.IndexOf(line, itemType);
					if (i >= 0 && i + 1 < line.Length)
						return line[i + 1];
				}
			return 0;
		}

		/// <summary>1-based stage of a weapon within its line, or 0 if it isn't in a line.</summary>
		public static int StageOf(int itemType)
		{
			foreach (var pair in Lines)
				foreach (int[] line in pair.Value) {
					int i = Array.IndexOf(line, itemType);
					if (i >= 0)
						return i + 1;
				}
			return 0;
		}

		/// <summary>A weapon from the path at this floor's stage, from a different line than <paramref name="avoidLineOf"/>.</summary>
		public static int ArsenalWeapon(HeirClass path, int floor, int avoidLineOf, Random rng)
		{
			int[] pool = WeaponPool(path, StageForFloor(floor, rng));
			var others = Array.FindAll(pool, w => !SameLine(w, avoidLineOf));
			int[] from = others.Length > 0 ? others : pool;
			return from[rng.Next(from.Length)];
		}

		/// <summary>Are two weapons stages of the same evolution line?</summary>
		public static bool SameLine(int a, int b)
		{
			if (a == b)
				return true;
			foreach (var pair in Lines)
				foreach (int[] line in pair.Value)
					if (Array.IndexOf(line, a) >= 0 && Array.IndexOf(line, b) >= 0)
						return true;
			return false;
		}

		public static HeirClass ClassOf(int itemType)
		{
			foreach (var pair in Lines)
				foreach (int[] line in pair.Value)
					if (Array.IndexOf(line, itemType) >= 0)
						return pair.Key;
			return HeirClass.Knight;
		}

		/// <summary>Which stage chests hand out on a floor: never beyond stage 3. The rest comes from evolving.</summary>
		public static int StageForFloor(int floor, Random rng) => floor switch {
			<= 1 => 1,
			2 => rng.NextDouble() < 0.25 ? 2 : 1,
			3 => 2,
			4 => rng.NextDouble() < 0.3 ? 3 : 2,
			_ => 3
		};

		/// <summary>Rolls a weapon: 85% for <paramref name="favored"/>'s path.</summary>
		public static Item RollWeapon(int floor, HeirClass favored, int rarityBias, Random rng)
		{
			// The odd off-path weapon only ever comes from the eight open paths, never a secret class's lines.
			HeirClass cls = rng.NextDouble() < 0.85 ? favored : (HeirClass)rng.Next((int)HeirClass.Fishron);
			int[] pool = WeaponPool(cls, StageForFloor(floor, rng));
			return RefinedWeapon.Create(pool[rng.Next(pool.Length)], RarityDefs.Roll(rarityBias, rng));
		}

		/// <summary>
		/// An accessory from this floor's tier (no modifier: forge stages come from merging copies). 1.3.5: half the time
		/// it's one for <paramref name="favored"/>'s class, from this tier (or, where the tier has none for that class, the
		/// nearest tier below that does); the rest of the time anything from the tier.
		/// </summary>
		public static Item RollAccessory(int floor, Random rng, HeirClass? favored = null)
		{
			int tier = ClampTier(floor);
			if (favored.HasValue && rng.NextDouble() < ClassAccessoryChance) {
				Attunement cls = RollAttunement(favored.Value, rng);
				for (int t = tier; t >= 1; t--) {
					int[] mine = Accessories[t - 1].Where(a => a.cls == cls).Select(a => a.type).ToArray();
					if (mine.Length > 0)
						return new Item(mine[rng.Next(mine.Length)]);
				}
			}
			var pool = Accessories[tier - 1];
			return new Item(pool[rng.Next(pool.Length)].type);
		}

		/// <summary>Every accessory the Depths can drop, by tier (for tests and tables).</summary>
		public static IEnumerable<(int tier, int type, Attunement? cls)> AllAccessories() =>
			Accessories.SelectMany((pool, i) => pool.Select(a => (i + 1, a.type, a.cls)));

		/// <summary>1.3.6: the share of found armour that comes attuned (a Common or Uncommon Sigil's worth).</summary>
		public const double FoundAttunedChance = 0.4;

		/// <summary>
		/// A found armor piece. It always comes with an armor rune already inscribed, so a new piece has something to
		/// offer over the one you're wearing (the rune lasts as long as the piece, i.e. this descent). 1.3.6: it also has
		/// its floor's tier and a random weight, which set its defence instead of the vanilla item's, and 40% of the
		/// time a Common or Uncommon attunement (half of those to the heir's own class).
		/// </summary>
		public static Item RollArmor(int floor, Random rng, int runeBias = 0, HeirClass? favored = null)
		{
			int tier = ClampTier(floor);
			int[] pool = Armor[tier - 1];
			var item = new Item(pool[rng.Next(pool.Length)]);
			var r = RunedArmor.Of(item);
			if (r != null) {
				r.HasRune = true;
				r.Rune = new ArmorSocket((ArmorRuneType)rng.Next((int)ArmorRuneType.Count), RarityDefs.Roll(runeBias, rng));
				r.Tier = tier;
				r.Weight = (ArmourWeight)(1 + rng.Next(3));
				if (rng.NextDouble() < FoundAttunedChance) {
					r.Attuned = true;
					r.Sigil = SigilDefs.Of(favored.HasValue && rng.NextDouble() < 0.5 ? RollAttunement(favored.Value, rng) : (Attunement)rng.Next((int)Attunement.Count));
					r.SigilRarity = rng.NextDouble() < 0.7 ? Rarity.Common : Rarity.Uncommon;
				}
				r.SyncDefence(item);
			}
			return item;
		}

		/// <summary>1.3.6: found armour or, 40% of the time, a bare Armour Base to craft with.</summary>
		public static Item RollArmorOrBase(int floor, Random rng, int runeBias, HeirClass? favored) =>
			rng.NextDouble() < 0.4 ? ArmourBase.Roll(ClampTier(floor), rng) : RollArmor(floor, rng, runeBias, favored);

		/// <summary>1.3.6: a Sigil. Half the time for one of the heir's own damage classes.</summary>
		public static Item RollSigil(Rarity r, Random rng, HeirClass? favored = null)
		{
			Attunement a = favored.HasValue && rng.NextDouble() < 0.5 ? RollAttunement(favored.Value, rng) : (Attunement)rng.Next((int)Attunement.Count);
			return SigilItem.Create(SigilDefs.Of(a), r);
		}

		/// <summary>A weapon or armour rune of a rolled rarity (half each).</summary>
		public static Item RollRune(int rarityBias, Random rng) => RuneOfRarity(RarityDefs.Roll(rarityBias, rng), rng);

		/// <summary>A random weapon or armor rune of exactly this rarity. (Cards and pouches promise a rune, so never a Sigil.)</summary>
		public static Item RuneOfRarity(Rarity r, Random rng, HeirClass? favored = null) => rng.NextDouble() < 0.5
			? RuneItem.Create(RuneDefs.RollType(rng, favored), r, rng)
			: ArmorRuneItem.Create((ArmorRuneType)rng.Next((int)ArmorRuneType.Count), r, rng);

		/// <summary>1.3.6: the share of chest runes that come as a Sigil instead.</summary>
		public const double ChestSigilShare = 0.2;

		/// <summary>1.3.6, a chest's rune: a weapon rune, an armour rune or a Sigil (40% / 40% / 20%).</summary>
		public static Item RollRuneOrSigil(int rarityBias, Random rng, HeirClass? favored = null)
		{
			Rarity r = RarityDefs.Roll(rarityBias, rng);
			return rng.NextDouble() < ChestSigilShare ? RollSigil(r, rng, favored) : RuneOfRarity(r, rng, favored);
		}

		/// <summary>1.3.6: floor materials in a chest: wooden 1-2, gold 2-4, champion 3-5, guardian hoard 10-15.</summary>
		public static Item Materials(ChestKind kind, int floor, Random rng) => FloorMaterial.Create(ClampTier(floor), kind switch {
			ChestKind.Wooden => 1 + rng.Next(2),
			ChestKind.Gold => 2 + rng.Next(3),
			ChestKind.Champion => 3 + rng.Next(3),
			_ => 10 + rng.Next(6)
		});

		/// <summary>1.3.6: the chance an enemy on its floor drops one of the floor's material (champions always drop 2-3).</summary>
		public const double EnemyMaterialChance = 0.10;

		public static Item Healing(int floor, int stack) => new(HealingPotion[ClampTier(floor) - 1], stack);

		public static Item RollPotion(int floor, Random rng)
		{
			double r = rng.NextDouble();
			if (r < 0.5)
				return new Item(HealingPotion[ClampTier(floor) - 1], 1 + rng.Next(2));
			if (r < 0.65)
				return new Item(ManaPotion[ClampTier(floor) - 1], 2);
			return new Item(BuffPotions[rng.Next(BuffPotions.Length)]);
		}

		/// <summary>The headline item: a weapon, an accessory or an armor piece.</summary>
		public static Item RollMain(int floor, HeirClass favored, int bias, Random rng, double weaponChance = 0.45, double accessoryChance = 0.3)
		{
			double r = rng.NextDouble();
			if (r < weaponChance)
				return RollWeapon(floor, favored, bias, rng);
			if (r < weaponChance + accessoryChance)
				return RollAccessory(floor, rng, favored);
			return RollArmorOrBase(floor, rng, bias, favored);
		}

		/// <summary>One MAIN item, then SIDES: a potion and some coins (and a rune in the best chests).</summary>
		public static List<Item> ChestContents(ChestKind kind, int floor, HeirClass favored, float goldMult, Random rng)
		{
			var items = new List<Item>();
			long goldBase = (long)(Coins.Silver * 12 * Math.Pow(1.8, floor - 1));

			switch (kind) {
				case ChestKind.Wooden:
					items.Add(RollMain(floor, favored, 0, rng));
					items.Add(Shards(1 + rng.Next(2) + floor / 2));
					items.Add(Materials(kind, floor, rng));
					items.Add(RollPotion(floor, rng));
					MaybeWayshard(items, 0.05, rng);
					AddGold(items, (long)(goldBase * (0.6 + rng.NextDouble()) * goldMult));
					break;
				case ChestKind.Gold:
					items.Add(RollMain(floor, favored, 1, rng));
					items.Add(Shards(2 + rng.Next(3) + floor / 2));
					items.Add(Materials(kind, floor, rng));
					items.Add(RollPotion(floor, rng));
					if (rng.NextDouble() < 0.25)
						items.Add(RollRuneOrSigil(0, rng, favored));
					MaybeWayshard(items, 0.12, rng);
					AddGold(items, (long)(goldBase * (1.5 + rng.NextDouble()) * goldMult));
					break;
				case ChestKind.Champion:
					items.Add(RollMain(floor, favored, 1, rng, 0.55, 0.3));
					items.Add(Shards(3 + rng.Next(3) + floor));
					items.Add(Materials(kind, floor, rng));
					items.Add(Healing(floor, 2));
					MaybeWayshard(items, 0.20, rng);
					AddGold(items, (long)(goldBase * (2 + rng.NextDouble()) * goldMult));
					break;
				case ChestKind.Guardian:
					items.Add(RollMain(floor, favored, 1, rng, 0.6, 0.25));
					items.Add(Shards(5 + rng.Next(4) + floor));
					items.Add(RollRuneOrSigil(0, rng, favored));
					// 1.3.6: the guardian's hoard: a big batch of the floor's material, often an Armour Base or a Sigil.
					items.Add(Materials(kind, floor, rng));
					if (rng.NextDouble() < 0.5)
						items.Add(ArmourBase.Roll(ClampTier(floor), rng));
					if (rng.NextDouble() < 0.35)
						items.Add(RollSigil(RarityDefs.Roll(0, rng), rng, favored));
					// 1.4: Relics. A Trinket to set one in; the Cinder Keep and Prism Spire guardians guard their own
					// relics, and the Sunken Temple's now and then a Legendary Sigil (for a capstone).
					if (rng.NextDouble() < TrinketChance)
						items.Add(new Item(Terraria.ModLoader.ModContent.ItemType<RelicTrinket>()));
					if (floor == 3 && rng.NextDouble() < GuardianRelicChance)
						items.Add(RelicDefs.Create(RelicKind.AshenHeart));
					if (floor == 4 && rng.NextDouble() < GuardianRelicChance)
						items.Add(RelicDefs.Create(RelicKind.PrismLens));
					if (floor >= 5 && rng.NextDouble() < LegendarySigilChance)
						items.Add(RollSigil(Rarity.Legendary, rng, favored));
					items.Add(Healing(floor, 2));
					AddGold(items, (long)(goldBase * (6 + rng.NextDouble() * 3) * goldMult));
					break;
			}
			AddAmmo(items, endless: kind is ChestKind.Champion or ChestKind.Guardian);
			return items;
		}

		/// <summary>1.4: a guardian hoard's odds of a Trinket, of its own relic (floors 3 and 4) and of a Legendary Sigil (floor 5).</summary>
		public const double TrinketChance = 0.5, GuardianRelicChance = 0.3, LegendarySigilChance = 0.1;

		/// <summary>1.3.2: chests sometimes hold a Wayshard (wooden 5%, gold 12%, champion 20%).</summary>
		public const double WayshardWooden = 0.05, WayshardGold = 0.12, WayshardChampion = 0.20;

		private static void MaybeWayshard(List<Item> items, double chance, Random rng)
		{
			if (rng.NextDouble() < chance)
				items.Add(new Item(Terraria.ModLoader.ModContent.ItemType<Wayshard>()));
		}

		/// <summary>Refinement shards for the Smith.</summary>
		public static Item Shards(int count) => new(Terraria.ModLoader.ModContent.ItemType<RefinementShard>(), System.Math.Max(1, count));

		public static int EndlessAmmoFor(Item weapon) =>
			weapon.useAmmo == AmmoID.Arrow ? ItemID.EndlessQuiver
			: weapon.useAmmo == AmmoID.Bullet ? ItemID.EndlessMusketPouch
			: 0;

		public static Item AmmoStackFor(Item weapon) =>
			weapon.useAmmo == AmmoID.Arrow ? new Item(ItemID.WoodenArrow, 300)
			: weapon.useAmmo == AmmoID.Bullet ? new Item(ItemID.MusketBall, 300)
			: null;

		private static void AddAmmo(List<Item> items, bool endless)
		{
			foreach (Item weapon in items.ToArray()) {
				if (weapon.useAmmo == AmmoID.None)
					continue;
				Item ammo = endless && EndlessAmmoFor(weapon) > 0 ? new Item(EndlessAmmoFor(weapon)) : AmmoStackFor(weapon);
				if (ammo != null)
					items.Insert(items.IndexOf(weapon) + 1, ammo);
			}
		}

		private static void AddGold(List<Item> items, long copper)
		{
			foreach ((int type, int stack) in Coins.Split(copper))
				items.Add(new Item(type, stack));
		}

		public static void Fill(Chest chest, List<Item> items)
		{
			for (int i = 0; i < chest.item.Length; i++)
				chest.item[i] = i < items.Count ? items[i] : new Item();
		}
	}
}
