using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Net;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace Terralayer.Common.Players
{
	/// <summary>
	/// Room-clear rewards: three cards, each with a rarity. 1.3: the first card is a Common restoration card only when
	/// you need one (life under 70% or ability charge under half); otherwise all three roll, mostly Uncommon and up.
	/// Life-restoring cards only turn up when you're actually missing life.
	/// </summary>
	public partial class LegacyPlayer
	{
		private int Depth => Math.Max(1, DepthsSystem.Instance.Floor);

		/// <summary>The class weapon you carry, in whatever form you've evolved it into (0 if none).</summary>
		private int RefineWeaponType()
		{
			if (Heir == null)
				return 0;
			Item carried = Player.inventory.FirstOrDefault(i => RefinedWeapon.Of(i) != null && Loot.SameLine(i.type, Heir.WeaponType));
			return carried?.type ?? Heir.WeaponType;
		}

		/// <summary>The carried copy of the class weapon, or null.</summary>
		private Item CarriedClassWeapon()
		{
			int type = RefineWeaponType();
			return type > 0 ? Player.inventory.FirstOrDefault(i => i.type == type && RefinedWeapon.Of(i) != null) : null;
		}

		/// <summary>The weapon a Reforge works on: the held weapon, else the class weapon.</summary>
		private Item ReforgeTarget() => RefinedWeapon.Of(Player.HeldItem) != null ? Player.HeldItem : CarriedClassWeapon();

		private bool Valid(CardType t)
		{
			Item w = CarriedClassWeapon();
			var r = RefinedWeapon.Of(w);
			float lifeFrac = Player.statLife / (float)Math.Max(1, Player.statLifeMax2);
			if (RewardCards.IsHealing(t) && t != CardType.CatchBreath && lifeFrac > 0.85f)
				return false;
			return t switch {
				CardType.CatchBreath => Charge < MaxCharge - 15 || lifeFrac <= 0.85f,
				CardType.Recharge => Charge < MaxCharge - 15,
				CardType.FullRestore => lifeFrac < 0.7f || Charge < MaxCharge / 2 || Player.statMana < Player.statManaMax2 / 2,
				CardType.Clarity => ClarityTicks < ClarityDuration / 2,
				CardType.Refine or CardType.DoubleRefine or CardType.Masterwork => r != null && r.Level < RefinedWeapon.MaxLevel,
				CardType.Reforge => ReforgeTarget() != null,
				CardType.Ascension => r != null && (Loot.EvolutionOf(w.type) > 0 || r.Level < RefinedWeapon.MaxLevel),
				// Hone needs a step of rarity to climb; Exalt two whole steps (it never wastes one).
				CardType.Hone => r != null && r.Rarity < Rarity.Legendary,
				CardType.Exalt => r != null && r.Rarity <= Rarity.Rare,
				_ => true
			};
		}

		private void RollRoomReward()
		{
			var rng = new Random(Main.rand.Next());
			var used = new HashSet<CardType>();
			bool needsRestoring = Player.statLife < Player.statLifeMax2 * 0.7f || Charge < MaxCharge / 2;
			for (int slot = 0; slot < 3; slot++) {
				Rarity rarity = slot == 0 && needsRestoring ? Rarity.Common : RewardCards.RollRarity(rng);
				OfferedCards[slot] = RollCard(rarity, rng, used);
				used.Add(OfferedCards[slot].Type);
			}
			OfferSerial++;
			RewardOffered = true;
			// Muted, a quiet chime instead: the reward waits behind the bell widget.
			if (RewardsMuted && !RewardsOpen)
				SoundEngine.PlaySound(SoundID.Item35 with { Volume = 0.35f, Pitch = 0.4f }, Player.Center);
			else
				SoundEngine.PlaySound(SoundID.Item4, Player.Center);
		}

		private RewardCard RollCard(Rarity rarity, Random rng, HashSet<CardType> used)
		{
			// Fall back a rarity at a time if nothing of this one fits right now.
			for (Rarity r = rarity; r >= Rarity.Common; r--) {
				var families = used.Select(RewardCards.Family).Where(f => f != 0).ToHashSet();
				var pool = RewardCards.OfRarity(r).Where(t => !used.Contains(t) && !families.Contains(RewardCards.Family(t)) && Valid(t)).ToList();
				if (pool.Count == 0)
					continue;
				var card = new RewardCard { Type = pool[rng.Next(pool.Count)] };
				FillCard(ref card, rng);
				return card;
			}
			return new RewardCard { Type = CardType.Mend };
		}

		/// <summary>Rolls whatever a card carries (so the card can say exactly what you'll get).</summary>
		private void FillCard(ref RewardCard card, Random rng)
		{
			switch (card.Type) {
				case CardType.Boon:
				case CardType.TwinBoon:
					card.Boon = Boons.Random(rng);
					break;
				case CardType.Arsenal:
					card.Item = Loot.ArsenalWeapon(Class, Depth, RefineWeaponType(), rng);
					card.ItemRarity = RarityDefs.Roll(1, rng);
					break;
				case CardType.GildedArsenal: {
					int[] pool = Loot.WeaponPool(rng.NextDouble() < 0.85 ? Class : (HeirClass)rng.Next((int)HeirClass.Fishron), Math.Min(3, Loot.StageForFloor(Depth, rng) + 1));
					card.Item = pool[rng.Next(pool.Length)];
					card.ItemRarity = (Rarity)Math.Max((int)Rarity.Rare, (int)RarityDefs.Roll(2, rng));
					break;
				}
				case CardType.Charm:
					card.Item = Loot.RollAccessory(Depth, rng).type;
					break;
				case CardType.Trinket:
					card.Item = Loot.RollAccessory(Depth + 1, rng).type;
					break;
			}
		}

		// ------------------------------------------------------------------ what a card says

		public string CardText(RewardCard c)
		{
			int heal(float f) => (int)(Player.statLifeMax2 * f * HealScale);
			Item w = CarriedClassWeapon();
			string weapon = w != null ? w.Name : Loc.T("class weapon");
			BoonInfo b = Boons.Get(c.Boon);
			return c.Type switch {
				CardType.Mend => Loc.T("Restore 35% of your life (+{0}).", heal(0.35f)),
				CardType.Recharge => Loc.T("Restore 50 ability charge."),
				CardType.CatchBreath => Loc.T("Restore 20% life (+{0}) and 30 ability charge.", heal(0.2f)),
				CardType.Bandage => Loc.T("Restore 10% life now, then regenerate for 30 seconds."),
				CardType.Clarity => Loc.T("Restore {0} ability charge, then build charge twice as fast for {1} minutes.", ClarityCharge, ClarityDuration / 3600),
				CardType.Rations => Loc.T("Well Fed for 5 minutes (small boost to most stats) and restore 15% life."),
				CardType.SparePotion => Loc.T("A {0} for later.", Lang.GetItemNameValue(Loot.Healing(Depth, 1).type)),
				CardType.Tonic => Loc.T("Ironskin (+8 defense) for 2 minutes and restore 15% life."),

				CardType.Refine => RefineText(1),
				CardType.Reforge => Loc.T("Reforge your {0}: a new modifier, the best of three rolls. Refinement and runes stay.", ReforgeTarget()?.Name ?? weapon),
				CardType.Boon => Loc.T("{0}: {1} for the rest of this descent.", b.Name, b.PerStack),
				CardType.CoinPurse => $"{Coins.Format(PurseGold())}.",
				CardType.Satchel => Loc.T("Two {0}s and a random buff potion.", Lang.GetItemNameValue(Loot.Healing(Depth, 1).type)),
				CardType.FullRestore => Loc.T("Restore all of your life, mana and ability charge."),
				CardType.Charm => Loc.T("An accessory: {0}.", Lang.GetItemNameValue(c.Item)),

				CardType.Arsenal => Loc.T("A new weapon for your path: {0}.", RarityDefs.Tag(c.ItemRarity, $"{RarityDefs.Name(c.ItemRarity)} {Lang.GetItemNameValue(c.Item)}")),
				CardType.TwinBoon => Loc.T("{0} twice: {1}, two stacks.", b.Name, b.PerStack),
				CardType.RuneStone => Loc.T("A rune stone, likelier than usual to be rare."),
				CardType.Armory => Loc.T("An armor piece from deeper down, with a rune already inscribed."),
				CardType.Trinket => Loc.T("An accessory from the next floor: {0}.", Lang.GetItemNameValue(c.Item)),
				CardType.DoubleRefine => RefineText(2),

				CardType.Mystery => Loc.T("Something rattles inside. A rune, deeper gear, gold, a blessing... or a trap."),
				CardType.AscendantRune => Loc.T("A rune of Rare quality or better."),
				CardType.Triumph => Loc.T("Three random Boons for this descent."),
				CardType.Masterwork => Loc.T("Your {0} gains a full refinement level.", weapon),
				CardType.GildedArsenal => Loc.T("A weapon from a stage deeper: {0}.", RarityDefs.Tag(c.ItemRarity, $"{RarityDefs.Name(c.ItemRarity)} {Lang.GetItemNameValue(c.Item)}")),

				CardType.Ascension => w != null && Loot.EvolutionOf(w.type) > 0
					? Loc.T("Your {0} evolves into {1} right now (refinement resets to +0; rarity and runes stay).", weapon, Lang.GetItemNameValue(Loot.EvolutionOf(w.type)))
					: Loc.T("Your {0} gains two refinement levels.", weapon),
				CardType.LineBlessing => Loc.T("Five random Boons for this descent."),
				CardType.LegendaryRune => Loc.T("A Legendary rune."),
				CardType.Hone => RarityUpText(1),
				CardType.Exalt => RarityUpText(2),
				_ => ""
			};
		}

		/// <summary>
		/// 1.3.3: what taking this card would cost you on the quest board, or null. Cards are never removed from the pool
		/// for it: the reward screen marks them instead (hover the mark to see which quests).
		/// </summary>
		public string QuestWarning(RewardCard c)
		{
			var qp = Player.GetModPlayer<Quests.QuestPlayer>();
			string Names(List<Quests.Quest> qs) => string.Join(", ", qs.Select(q => Loc.T("{0} (floor {1})", Quests.QuestDefs.Title(q), q.Param)));
			List<Quests.Quest> hit;
			switch (c.Type) {
				case CardType.Boon:
				case CardType.TwinBoon:
				case CardType.Triumph:
				case CardType.LineBlessing:
					hit = qp.FailedByBoon();
					return hit.Count > 0 ? Loc.T("Taking this fails: {0} (no Boons on that descent).", Names(hit)) : null;
				case CardType.Mystery:
					hit = qp.FailedByBoon();
					return hit.Count > 0 ? Loc.T("Might fail: {0}. The cache sometimes holds Boons.", Names(hit)) : null;
				case CardType.Ascension:
					hit = CarriedClassWeapon() is Item w && Loot.EvolutionOf(w.type) > 0 ? qp.FailedByEvolving() : new List<Quests.Quest>();
					return hit.Count > 0 ? Loc.T("Taking this fails: {0} (your weapon evolves).", Names(hit)) : null;
				case CardType.Arsenal:
				case CardType.GildedArsenal:
					hit = qp.FailedByOtherWeapon();
					return hit.Count > 0 ? Loc.T("Fighting with this weapon fails: {0} (starting weapon only).", Names(hit)) : null;
				default:
					return null;
			}
		}

		/// <summary>The icon a card shows: the weapon it gives or works on where that makes sense.</summary>
		public int CardIcon(RewardCard c) => c.Type switch {
			CardType.Arsenal or CardType.GildedArsenal or CardType.Charm or CardType.Trinket => c.Item,
			CardType.Refine or CardType.DoubleRefine or CardType.Masterwork or CardType.Ascension or CardType.Hone or CardType.Exalt => CarriedClassWeapon()?.type ?? RewardCards.Get(c.Type).Icon(),
			CardType.Reforge => ReforgeTarget()?.type ?? RewardCards.Get(c.Type).Icon(),
			_ => RewardCards.Get(c.Type).Icon()
		};

		/// <summary>1.3.3, Hone / Exalt: what your class weapon's rarity becomes.</summary>
		private string RarityUpText(int steps)
		{
			Item w = CarriedClassWeapon();
			var r = RefinedWeapon.Of(w);
			if (r == null)
				return Loc.T("Raises your class weapon's rarity.");
			var to = (Rarity)Math.Min((int)Rarity.Legendary, (int)r.Rarity + steps);
			int slots = RarityDefs.RuneSlots(to) - RarityDefs.RuneSlots(r.Rarity);
			return Loc.T("Your {0} rises from {1} to {2}", w.Name, RarityDefs.Tag(r.Rarity, RarityDefs.Name(r.Rarity)), RarityDefs.Tag(to, RarityDefs.Name(to)))
				+ (slots > 0 ? Loc.T(" (+{0} rune {^1:slot;slots}).", slots, slots) : ".");
		}

		private void RaiseRarity(int steps)
		{
			Item w = CarriedClassWeapon();
			var r = RefinedWeapon.Of(w);
			if (r == null)
				return;
			r.Rarity = (Rarity)Math.Min((int)Rarity.Legendary, (int)r.Rarity + steps);
			w.rare = RarityDefs.Vanilla(r.Rarity);
			CombatText.NewText(Player.Hitbox, RarityDefs.Color(r.Rarity), $"{RarityDefs.Name(r.Rarity)}!", true);
		}

		private string RefineText(int copies)
		{
			Item carried = CarriedClassWeapon();
			var r = RefinedWeapon.Of(carried);
			string name = carried?.Name ?? Lang.GetItemNameValue(RefineWeaponType());
			if (r != null && r.Level >= RefinedWeapon.MaxLevel)
				return Loc.T("A copy of your {0}. It is already fully refined.", name);
			string what = copies == 1 ? Loc.T("A copy") : Loc.T("{0} copies", copies);
			return Loc.T("{0} of your {1} to fuse in (+{2} {^3:fusion;fusions}", what, name, copies, copies) + (r != null ? Loc.T("; now {0}/{1} toward Lv {2}).", r.Fusion, r.Level, r.Level + 1) : ").");
		}

		private long PurseGold() => (long)(Coins.Gold * (1 + Depth * 1.5f) * GoldFind);

		private float HealScale => Traits.Contains(HeirTrait.Hemophiliac) ? 0.8f : 1f;

		// ------------------------------------------------------------------ picking

		public void PickCard(int slot)
		{
			if (!RewardOffered || slot < 0 || slot >= OfferedCards.Length)
				return;
			RewardCard c = OfferedCards[slot];
			var rng = new Random(Main.rand.Next());
			switch (c.Type) {
				case CardType.Mend: Restore(0.35f, 0); break;
				case CardType.Recharge: Restore(0f, 50); break;
				case CardType.CatchBreath: Restore(0.20f, 30); break;
				case CardType.Bandage:
					Restore(0.10f, 0);
					Player.AddBuff(BuffID.Regeneration, 60 * 30);
					break;
				case CardType.Clarity:
					// 1.3.3: about ability charge now (it was a mana refill; mana refills itself steadily since 1.3.3).
					Restore(0f, ClarityCharge);
					ClarityTicks = ClarityDuration;
					break;
				case CardType.Rations:
					Restore(0.15f, 0);
					Player.AddBuff(BuffID.WellFed, 60 * 300);
					break;
				case CardType.SparePotion: Give(Loot.Healing(Depth, 1)); break;
				case CardType.Tonic:
					Restore(0.15f, 0);
					Player.AddBuff(BuffID.Ironskin, 60 * 120);
					break;

				case CardType.Refine: GiveRefineCopies(1); break;
				case CardType.Reforge: Reforge(); break;
				case CardType.Boon: AddBoons(c.Boon, 1); break;
				case CardType.CoinPurse:
					Coins.PutInInventory(Player, PurseGold());
					SoundEngine.PlaySound(SoundID.Coins, Player.Center);
					break;
				case CardType.Satchel:
					Give(Loot.Healing(Depth, 2));
					Give(Loot.RollPotion(Depth, rng) is Item p && p.healLife == 0 ? p : new Item(ItemID.SwiftnessPotion));
					break;
				case CardType.FullRestore:
					Restore(1f, MaxCharge);
					Player.statMana = Player.statManaMax2;
					break;
				case CardType.Charm:
				case CardType.Trinket: {
					Give(new Item(c.Item));
					break;
				}

				case CardType.Arsenal:
				case CardType.GildedArsenal: {
					Item weapon = RefinedWeapon.Create(c.Item, c.ItemRarity);
					Give(weapon);
					GiveAmmoFor(weapon);
					break;
				}
				case CardType.TwinBoon: AddBoons(c.Boon, 2); break;
				case CardType.RuneStone: GiveAnnounced(Loot.RollRune(1, rng)); break;
				case CardType.Armory: GiveAnnounced(Loot.RollArmor(Depth + 1, rng, 1)); break;
				case CardType.DoubleRefine: GiveRefineCopies(2); break;

				case CardType.Mystery: OpenMysteryCache(rng); break;
				case CardType.AscendantRune: GiveAnnounced(Loot.RuneOfRarity((Rarity)Math.Max((int)Rarity.Rare, (int)RarityDefs.Roll(2, rng)), rng)); break;
				case CardType.Triumph: RandomBoons(3, rng); break;
				case CardType.Masterwork: {
					var r = RefinedWeapon.Of(CarriedClassWeapon());
					if (r != null) {
						r.AddFusions(r.Level - r.Fusion);
						CombatText.NewText(Player.Hitbox, RarityDefs.Color(Rarity.Epic), Loc.T("Refined to +{0}!", r.Level - 1), true);
					}
					break;
				}

				case CardType.Ascension: Ascend(); break;
				case CardType.LineBlessing: RandomBoons(5, rng); break;
				case CardType.LegendaryRune: GiveAnnounced(Loot.RuneOfRarity(Rarity.Legendary, rng)); break;
				case CardType.Hone: RaiseRarity(1); break;
				case CardType.Exalt: RaiseRarity(2); break;
			}
			Color color = RarityDefs.Color(RewardCards.Get(c.Type).Rarity);
			CombatText.NewText(Player.Hitbox, color, RewardCards.Get(c.Type).Name, true);
			SoundEngine.PlaySound(SoundID.Item37, Player.Center);
			RewardOffered = false;
			PendingRoomRewards = Math.Max(0, PendingRoomRewards - 1);
		}

		/// <summary>Restoration: a share of max life and some ability charge.</summary>
		private void Restore(float lifeShare, float charge)
		{
			int heal = (int)(Player.statLifeMax2 * lifeShare * HealScale);
			if (heal > 0)
				Player.Heal(heal);
			if (charge > 0) {
				Charge = Math.Min(MaxCharge, Charge + charge);
				CombatText.NewText(Player.Hitbox, new Color(230, 190, 60), Loc.T("+{0} charge", (int)charge));
			}
		}

		private void GiveRefineCopies(int copies)
		{
			int type = RefineWeaponType();
			for (int i = 0; i < copies && type > 0; i++)
				Give(RefinedWeapon.Create(type, Rarity.Common)); // found copies: they fuse on the next inventory pass
		}

		private void GiveAnnounced(Item item)
		{
			Give(item);
			Main.NewText(Loc.T("You receive {0}.", item.Name), RarityDefs.Color(RewardCards.Get(CardType.RuneStone).Rarity));
		}

		private void AddBoons(BoonStat stat, int stacks)
		{
			RunBoons[(int)stat] += stacks;
			Player.GetModPlayer<Quests.QuestPlayer>().OnBoonTaken();
			Player.GetModPlayer<Speedrun.SpeedrunPlayer>().OnBoonTaken(stat, stacks);
			BoonInfo b = Boons.Get(stat);
			Main.NewText($"{b.Name}: {b.PerStack}" + (stacks > 1 ? $" x{stacks}" : "") + Loc.T(" for this descent."), b.Color);
		}

		private void RandomBoons(int count, Random rng)
		{
			var names = new List<string>();
			for (int i = 0; i < count; i++) {
				BoonStat s = Boons.Random(rng);
				RunBoons[(int)s]++;
				Player.GetModPlayer<Speedrun.SpeedrunPlayer>().OnBoonTaken(s, 1);
				names.Add($"{Boons.Get(s).Name} ({Boons.Get(s).PerStack})");
			}
			Player.GetModPlayer<Quests.QuestPlayer>().OnBoonTaken();
			Main.NewText(Loc.T("Blessed: ") + string.Join(", ", names), new Color(255, 215, 140));
		}

		private void Reforge()
		{
			Item target = ReforgeTarget();
			if (target == null)
				return;
			int slot = Array.IndexOf(Player.inventory, target);
			Item reforged = RefinedWeapon.Reforged(target);
			if (slot < 0 || reforged == null) {
				Main.NewText(Loc.T("The reforge found nothing better."), Color.Gray);
				return;
			}
			Player.inventory[slot] = reforged;
			Main.NewText(Loc.T("Reforged: {0}.", reforged.Name), RarityDefs.Color(Rarity.Uncommon));
		}

		private void Ascend()
		{
			Item w = CarriedClassWeapon();
			var r = RefinedWeapon.Of(w);
			if (r == null)
				return;
			int slot = Array.IndexOf(Player.inventory, w);
			Item evolved = Loot.EvolutionOf(w.type) > 0 ? RefinedWeapon.Evolve(w) : null;
			if (evolved != null && slot >= 0) {
				string from = w.Name;
				Player.inventory[slot] = evolved;
				SoundEngine.PlaySound(SoundID.Item119, Player.Center);
				Main.NewText(Loc.T("{0} ascends into {1}!", from, evolved.Name), RarityDefs.Color(Rarity.Legendary));
				Player.GetModPlayer<Quests.QuestPlayer>().OnEvolved();
			}
			else {
				r.AddFusions(r.Level - r.Fusion);
				r.AddFusions(r.Level - r.Fusion);
			}
		}

		/// <summary>The Mystery Cache: a rune, deeper gear, gold, a blessing - or an ambush.</summary>
		private void OpenMysteryCache(Random rng)
		{
			var depths = DepthsSystem.Instance;
			double roll = rng.NextDouble();
			Color c = new(200, 160, 255);
			if (roll < 0.28) {
				Item rune = Loot.RollRune(1, rng);
				Give(rune);
				Main.NewText(Loc.T("The cache holds a {0}!", rune.Name), c);
			}
			else if (roll < 0.50) {
				Item acc = Loot.RollAccessory(Depth + 1, rng);
				Give(acc);
				Main.NewText(Loc.T("The cache holds {0}!", acc.Name), c);
			}
			else if (roll < 0.72) {
				long gold = Coins.Gold * Depth * (1 + rng.Next(3));
				Coins.PutInInventory(Player, gold);
				SoundEngine.PlaySound(SoundID.Coins, Player.Center);
				Main.NewText(Loc.T("The cache spills {0}!", Coins.Format(gold)), c);
			}
			else if (roll < 0.92) {
				RandomBoons(2, rng);
			}
			else {
				if (Main.netMode == NetmodeID.MultiplayerClient)
					TerralayerNet.RequestTrial();
				else
					depths.SpawnTrialChampion(Player);
				SoundEngine.PlaySound(SoundID.Roar, Player.Center);
				Main.NewText(Loc.T("It was a trap! A champion bursts from the cache. Defeat it for a strong weapon."), new Color(255, 140, 60));
			}
		}
	}
}
