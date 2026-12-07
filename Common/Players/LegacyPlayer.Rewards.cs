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

		// ---- 1.3.4.1: weapon cards pick a weapon ----
		// Refine, Double Refine, Masterwork, Ascension, Hone and Exalt only ever worked on the class weapon, so no other
		// weapon could be upgraded from a room clear; Reforge worked on whatever you held, and switching weapons while the
		// cards were up changed the card. Now each weapon card names one carried weapon, chosen at random (from those it
		// can still improve) when the card is rolled, and works on that weapon whatever you hold.

		/// <summary>Cards that work on one of your weapons.</summary>
		public static bool TargetsWeapon(CardType t) => t is CardType.Refine or CardType.DoubleRefine or CardType.Masterwork
			or CardType.Ascension or CardType.Hone or CardType.Exalt or CardType.Reforge;

		/// <summary>Can a card of type <paramref name="t"/> improve this weapon?</summary>
		private static bool CanImprove(CardType t, Item w, RefinedWeapon r) => t switch {
			CardType.Refine or CardType.DoubleRefine or CardType.Masterwork => r.Level < RefinedWeapon.MaxLevel,
			CardType.Reforge => true,
			// 1.3.5: a rare roll, only for a weapon refined to +5 or more that can still evolve (no refinement fallback).
			CardType.Ascension => Loot.EvolutionOf(w.type) > 0 && r.Level >= AscensionLevel,
			// Hone needs a step of rarity to climb; Exalt two whole steps (it never wastes one). 1.3.6: both stop at
			// Epic; the Legend Shrine is the crafted road to Legendary.
			CardType.Hone => r.Rarity < CardRarityCap,
			CardType.Exalt => r.Rarity <= CardRarityCap - 2,
			_ => false
		};

		/// <summary>1.3.6: the highest rarity a Hone or Exalt card can raise a weapon to.</summary>
		public const Rarity CardRarityCap = Rarity.Epic;

		/// <summary>1.3.5: the Ascension card only rolls for a weapon at refinement +5 (level 6) or more.</summary>
		public const int AscensionLevel = 6;

		/// <summary>Every carried Terralayer weapon (not a spare) a card of type <paramref name="t"/> could improve.</summary>
		private List<Item> WeaponsFor(CardType t)
		{
			var list = new List<Item>();
			for (int i = 0; i < 50; i++) {
				Item item = Player.inventory[i];
				var r = RefinedWeapon.Of(item);
				if (r != null && !r.Spare && CanImprove(t, item, r))
					list.Add(item);
			}
			return list;
		}

		/// <summary>
		/// The weapon a card works on: the one it was rolled for, wherever it's been moved (on the cursor included); if
		/// that exact item is gone (merged away, say), a carried weapon of the same kind; else null.
		/// </summary>
		private Item CardWeapon(RewardCard c)
		{
			if (c.Weapon != null && !c.Weapon.IsAir && RefinedWeapon.Of(c.Weapon) != null
				&& (Array.IndexOf(Player.inventory, c.Weapon) >= 0 || c.Weapon == Main.mouseItem))
				return c.Weapon;
			if (c.WeaponType <= 0)
				return null;
			return Player.inventory.FirstOrDefault(i => i.type == c.WeaponType && RefinedWeapon.Of(i) is RefinedWeapon r && !r.Spare);
		}

		/// <summary>The card's weapon, or (if it's no longer carried) another weapon the card can still improve.</summary>
		private Item CardWeaponOrAny(RewardCard c)
		{
			Item w = CardWeapon(c);
			if (w != null)
				return w;
			List<Item> others = WeaponsFor(c.Type);
			return others.Count > 0 ? others[Main.rand.Next(others.Count)] : null;
		}

		private string CardWeaponName(RewardCard c) => CardWeapon(c)?.Name
			?? (c.WeaponType > 0 ? Lang.GetItemNameValue(c.WeaponType) : Loc.T("class weapon"));

		private bool Valid(CardType t)
		{
			float lifeFrac = Player.statLife / (float)Math.Max(1, Player.statLifeMax2);
			if (RewardCards.IsHealing(t) && t != CardType.CatchBreath && lifeFrac > 0.85f)
				return false;
			if (TargetsWeapon(t))
				return WeaponsFor(t).Count > 0;
			return t switch {
				CardType.CatchBreath => Charge < MaxCharge - 15 || lifeFrac <= 0.85f,
				CardType.Recharge => Charge < MaxCharge - 15,
				CardType.FullRestore => lifeFrac < 0.7f || Charge < MaxCharge / 2 || Player.statMana < Player.statManaMax2 / 2,
				CardType.Clarity => ClarityTicks < ClarityDuration / 2,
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
			if (TargetsWeapon(card.Type)) {
				List<Item> pool = WeaponsFor(card.Type);
				if (pool.Count > 0) {
					card.Weapon = pool[rng.Next(pool.Count)];
					card.WeaponType = card.Weapon.type;
				}
			}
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
					card.Item = Loot.RollAccessory(Depth, rng, Class).type;
					break;
				case CardType.Trinket:
					card.Item = Loot.RollAccessory(Depth + 1, rng, Class).type;
					break;
			}
		}

		// ------------------------------------------------------------------ what a card says

		public string CardText(RewardCard c)
		{
			int heal(float f) => (int)(Player.statLifeMax2 * f * HealScale);
			Item w = CardWeapon(c);
			string weapon = CardWeaponName(c);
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

				CardType.Refine => RefineText(c, 1),
				CardType.Reforge => Loc.T("Reforge your {0}: a new modifier, the best of three rolls. Refinement and runes stay.", weapon),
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
				CardType.DoubleRefine => RefineText(c, 2),

				CardType.Mystery => Loc.T("Something rattles inside. A rune, deeper gear, gold, a blessing... or a trap."),
				CardType.AscendantRune => Loc.T("A rune of Rare quality or better."),
				CardType.Triumph => Loc.T("Three random Boons for this descent."),
				CardType.Masterwork => Loc.T("Your {0} gains a full refinement level.", weapon),
				CardType.GildedArsenal => Loc.T("A weapon from a stage deeper: {0}.", RarityDefs.Tag(c.ItemRarity, $"{RarityDefs.Name(c.ItemRarity)} {Lang.GetItemNameValue(c.Item)}")),

				CardType.Ascension => w != null && Loot.EvolutionOf(w.type) > 0
					? Loc.T("Your {0} evolves into {1} right now (refinement resets to +0; rarity and runes stay).", weapon, Lang.GetItemNameValue(Loot.EvolutionOf(w.type)))
					: Loc.T("Your {0} evolves right now (refinement resets to +0; rarity and runes stay).", weapon),
				CardType.LineBlessing => Loc.T("Five random Boons for this descent."),
				CardType.LegendaryRune => Loc.T("A Legendary rune."),
				CardType.Hone => RarityUpText(c, 1),
				CardType.Exalt => RarityUpText(c, 2),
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
					hit = CardWeapon(c) is Item w && Loot.EvolutionOf(w.type) > 0 ? qp.FailedByEvolving() : new List<Quests.Quest>();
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
			CardType.Refine or CardType.DoubleRefine or CardType.Masterwork or CardType.Ascension or CardType.Hone or CardType.Exalt
				or CardType.Reforge => CardWeapon(c)?.type ?? (c.WeaponType > 0 ? c.WeaponType : RewardCards.Get(c.Type).Icon()),
			_ => RewardCards.Get(c.Type).Icon()
		};

		/// <summary>1.3.3, Hone / Exalt: what the card's weapon's rarity becomes.</summary>
		private string RarityUpText(RewardCard c, int steps)
		{
			Item w = CardWeapon(c);
			var r = RefinedWeapon.Of(w);
			if (r == null)
				return Loc.T("Raises your class weapon's rarity.");
			var to = (Rarity)Math.Min((int)CardRarityCap, (int)r.Rarity + steps);
			int slots = RarityDefs.RuneSlots(to) - RarityDefs.RuneSlots(r.Rarity);
			return Loc.T("Your {0} rises from {1} to {2}", w.Name, RarityDefs.Tag(r.Rarity, RarityDefs.Name(r.Rarity)), RarityDefs.Tag(to, RarityDefs.Name(to)))
				+ (slots > 0 ? Loc.T(" (+{0} rune {^1:slot;slots}).", slots, slots) : ".");
		}

		private void RaiseRarity(RewardCard c, int steps)
		{
			Item w = CardWeaponOrAny(c);
			var r = RefinedWeapon.Of(w);
			if (r == null)
				return;
			r.Rarity = (Rarity)Math.Max((int)r.Rarity, Math.Min((int)CardRarityCap, (int)r.Rarity + steps));
			w.rare = RarityDefs.Vanilla(r.Rarity);
			CombatText.NewText(Player.Hitbox, RarityDefs.Color(r.Rarity), $"{RarityDefs.Name(r.Rarity)}!", true);
		}

		private string RefineText(RewardCard c, int copies)
		{
			Item carried = CardWeapon(c);
			var r = RefinedWeapon.Of(carried);
			string name = CardWeaponName(c);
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

				case CardType.Refine: GiveRefineCopies(c, 1); break;
				case CardType.Reforge: Reforge(c); break;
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
				case CardType.Armory: GiveAnnounced(Loot.RollArmor(Depth + 1, rng, 1, Class)); break;
				case CardType.DoubleRefine: GiveRefineCopies(c, 2); break;

				case CardType.Mystery: OpenMysteryCache(rng); break;
				case CardType.AscendantRune: GiveAnnounced(Loot.RuneOfRarity((Rarity)Math.Max((int)Rarity.Rare, (int)RarityDefs.Roll(2, rng)), rng)); break;
				case CardType.Triumph: RandomBoons(3, rng); break;
				case CardType.Masterwork: {
					var r = RefinedWeapon.Of(CardWeaponOrAny(c));
					if (r != null) {
						r.AddFusions(r.Level - r.Fusion);
						CombatText.NewText(Player.Hitbox, RarityDefs.Color(Rarity.Epic), Loc.T("Refined to +{0}!", r.Level - 1), true);
					}
					break;
				}

				case CardType.Ascension: Ascend(c); break;
				case CardType.LineBlessing: RandomBoons(5, rng); break;
				case CardType.LegendaryRune: GiveAnnounced(Loot.RuneOfRarity(Rarity.Legendary, rng)); break;
				case CardType.Hone: RaiseRarity(c, 1); break;
				case CardType.Exalt: RaiseRarity(c, 2); break;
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

		private void GiveRefineCopies(RewardCard c, int copies)
		{
			int type = CardWeapon(c)?.type ?? c.WeaponType;
			if (type <= 0)
				type = RefineWeaponType();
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

		/// <summary>Puts <paramref name="replacement"/> where <paramref name="old"/> is (an inventory slot or the cursor).</summary>
		private bool Replace(Item old, Item replacement)
		{
			int slot = Array.IndexOf(Player.inventory, old);
			if (slot >= 0) {
				Player.inventory[slot] = replacement;
				return true;
			}
			if (old == Main.mouseItem) {
				Main.mouseItem = replacement;
				return true;
			}
			return false;
		}

		private void Reforge(RewardCard c)
		{
			Item target = CardWeaponOrAny(c);
			if (target == null)
				return;
			Item reforged = RefinedWeapon.Reforged(target);
			if (reforged == null || !Replace(target, reforged)) {
				Main.NewText(Loc.T("The reforge found nothing better."), Color.Gray);
				return;
			}
			Main.NewText(Loc.T("Reforged: {0}.", reforged.Name), RarityDefs.Color(Rarity.Uncommon));
		}

		private void Ascend(RewardCard c)
		{
			Item w = CardWeaponOrAny(c);
			var r = RefinedWeapon.Of(w);
			if (r == null)
				return;
			// 1.3.5: evolving is all it does now (it used to fall back to two refinement levels).
			Item evolved = Loot.EvolutionOf(w.type) > 0 ? RefinedWeapon.Evolve(w) : null;
			string from = w.Name;
			if (evolved != null && Replace(w, evolved)) {
				SoundEngine.PlaySound(SoundID.Item119, Player.Center);
				Main.NewText(Loc.T("{0} ascends into {1}!", from, evolved.Name), RarityDefs.Color(Rarity.Legendary));
				Player.GetModPlayer<Quests.QuestPlayer>().OnEvolved();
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
				Item acc = Loot.RollAccessory(Depth + 1, rng, Class);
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
