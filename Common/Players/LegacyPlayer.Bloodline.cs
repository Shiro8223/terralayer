using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace Terralayer.Common.Players
{
	/// <summary>
	/// 1.3.3, the Herald's Bloodline services: ways to move on from an heir without dying.
	/// Retire: the heir steps down at home. The next one inherits more than a death leaves (carried runes, blessings).
	/// Change class: the same heir (name, traits, generation) retrains in another class. Costs a lot.
	/// </summary>
	public partial class LegacyPlayer
	{
		/// <summary>Descents the current heir has started. Retiring takes at least one (no retiring a fresh heir to reroll).</summary>
		public int HeirDescents;

		public const int RetireBlessings = 2;
		public const int MaxRetireBlessings = 5;

		/// <summary>Blessings a retirement grants: two, plus one per two descents this heir made, at most five.</summary>
		public int RetirementBlessings => Math.Min(MaxRetireBlessings, RetireBlessings + HeirDescents / 2);

		/// <summary>What a class change costs: 50 gold per tier (starter classes count as tier 1); secret classes 1.5 platinum.</summary>
		public static long ClassChangeFee(ClassKit k) => SecretClasses.For(k.Path) != null
			? 150 * Coins.Gold
			: 50 * Math.Max(1, k.Tier) * Coins.Gold;

		/// <summary>Why the heir can't use the Bloodline services right now, or null if they can.</summary>
		public string BloodlineBlocked()
		{
			if (!TerralayerWorld.Active || Heir == null || PendingHeirChoice)
				return Loc.T("There's no heir to speak of yet.");
			if (InRun || Player.dead)
				return Loc.T("Come back when you're home and breathing.");
			if (!TerralayerWorld.Instance.InLobby(Player.Center.ToTileCoordinates()))
				return Loc.T("This is homestead business. Find me at home.");
			return null;
		}

		public string RetireBlocked() => BloodlineBlocked()
			?? (HeirDescents < 1 ? Loc.T("{0} hasn't been down even once. Retire from what, exactly? One descent first.", HeirTitle) : null);

		/// <summary>The heir steps down. Coins and carried runes stay; the next heir gets blessings for their first descent.</summary>
		public bool Retire()
		{
			if (RetireBlocked() is string why) {
				Main.NewText(why, Color.OrangeRed);
				return false;
			}
			int blessings = RetirementBlessings;
			Ancestors.Insert(0, new AncestorRecord { Name = HeirTitle, Class = Class, Generation = Generation, Fate = Loc.T("{0} retired to the estate after {1} {^2:descent;descents}", HeirTitle, HeirDescents, HeirDescents) });
			if (Ancestors.Count > 15)
				Ancestors.RemoveRange(15, Ancestors.Count - 15);

			AbilityOn = false;
			ResetAbilityState();
			PendingEvolutionSlot = -1;
			ClearRunRewards();
			Wipe(keepCoins: true, keepRunes: true, keepCosmetics: true);
			ExchangeChest.HeirsGone(Player, Generation + 1); // 1.3.5: retiring is leaving, too
			PendingBlessings += blessings;
			PendingRetireBlessings += blessings;
			RetiredBy = HeirTitle;
			BloodDebt = 0f;
			RefreshRuneStock(quiet: true);
			HeirOptions = RollHeirs();
			PendingHeirChoice = true; // the heir screen opens (the plain picker: nobody died)
			SoundEngine.PlaySound(SoundID.Item4);
			Main.NewText(Loc.T("{0} hangs up their gear. The next heir keeps the coin and runes, and carries {1} {^2:blessing;blessings} into their first descent.", HeirTitle, blessings, blessings), new Color(255, 215, 140));
			return true;
		}

		/// <summary>
		/// The Herald's retraining shop sold a writ: retrain now, and the writ is gone. If retraining can't happen after
		/// all (a race with the class pool, say), the fee comes back.
		/// </summary>
		private void BoughtWrit(Item item)
		{
			// Vanilla hands over a fresh copy of the bought item (SetDefaults), so the writ's class is lost by now: it
			// was noted from the shop slot itself in CanBuyItem.
			ClassKit kit = ClassKits.Get(pendingWritKit ?? "");
			pendingWritKit = null;
			item.TurnToAir(fullReset: true);
			if (Main.mouseItem.ModItem is Content.Items.ClassWrit)
				Main.mouseItem.TurnToAir(fullReset: true);
			if (kit == null) {
				Main.NewText(Loc.T("The heralds lost track of that writ. Tell the developer!"), Color.Gray);
				return;
			}
			if (!ChangeClass(kit, prepaid: true)) {
				Coins.PutInInventory(Player, ClassChangeFee(kit));
				Main.NewText(Loc.T("The heralds hand your fee back."), Color.Gray);
				return;
			}
			Main.npcChatText = "";
			Player.SetTalkNPC(-1);
		}

		private string pendingWritKit;

		/// <summary>The shop slot's own writ (with its class) is passed here just before the purchase goes through.</summary>
		public override bool CanBuyItem(NPC vendor, Item[] shopInventory, Item item)
		{
			if (item.ModItem is Content.Items.ClassWrit writ) {
				if (writ.Kit == null || BloodlineBlocked() is string why) {
					Main.NewText(BloodlineBlocked() ?? Loc.T("That writ is blank."), Color.OrangeRed);
					return false;
				}
				pendingWritKit = writ.KitKey;
			}
			// 1.3.4.1: every player sees the Peddler's Charter now; a family that already holds it isn't sold another.
			if (item.ModItem is Content.Items.SpelunkersCharter && UnlockedKits.Contains(Content.Items.SpelunkersCharter.KitKey)) {
				Main.NewText(Loc.T("Your family already holds the Spelunker's charter."), Color.Gray);
				return false;
			}
			return true;
		}

		/// <summary>The classes a class change can pick: the heir pool, minus the class the heir already is.</summary>
		public System.Collections.Generic.List<ClassKit> ClassChangeOptions() => PickableClasses().Where(k => k.Key != Heir?.KitKey).ToList();

		/// <summary>
		/// The same heir retrains as <paramref name="kit"/>: new class weapon (keeping the best refinement level you carry),
		/// armor and accessories; the old armor goes to your inventory. Name, traits and generation stay.
		/// </summary>
		public bool ChangeClass(ClassKit kit, bool prepaid = false)
		{
			if (BloodlineBlocked() is string why) {
				Main.NewText(why, Color.OrangeRed);
				return false;
			}
			if (kit == null || !HeirPool().Contains(kit.Key) || kit.Key == Heir.KitKey)
				return false;
			if (!prepaid && !Player.BuyItem(ClassChangeFee(kit))) {
				Main.NewText(Loc.T("Retraining as a {0} costs {1}.", kit.Name, Coins.FormatPlain(ClassChangeFee(kit))), Color.OrangeRed);
				return false;
			}

			int bestLevel = Player.inventory.Select(RefinedWeapon.Of).Where(r => r != null).Select(r => r.Level).DefaultIfEmpty(1).Max();
			int startLevel = Math.Max(bestLevel, 1 + Upgrades[(int)UpgradeType.ForgeMastery]);
			float affinity = 0.25f * Upgrades[(int)UpgradeType.RuneAffinity];
			HeirData fresh = HeirGenerator.Roll(new[] { kit.Key }, 1, startLevel, affinity)[0];
			fresh.Name = Heir.Name;
			fresh.Traits = Heir.Traits.ToList(); // the heir is the same person: same traits

			AbilityOn = false;
			ResetAbilityState();
			AbilityOverride = null;
			// Old armor off to the inventory, so the new class's goes on.
			for (int s = 0; s < 3; s++) {
				if (Player.armor[s].IsAir)
					continue;
				Give(Player.armor[s]);
				Player.armor[s].TurnToAir(fullReset: true);
			}
			// The old class's starter is just a weapon now: it can be sold (the new one gets the mark in GiveKit).
			foreach (Item[] set in new[] { Player.inventory }.Concat(Coins.Banks(Player)))
				foreach (Item it in set)
					if (RefinedWeapon.Of(it) is RefinedWeapon old)
						old.Starter = false;
			if (RefinedWeapon.Of(Main.mouseItem) is RefinedWeapon held && Player.whoAmI == Main.myPlayer)
				held.Starter = false;
			Heir = fresh;
			Charge = MaxCharge;
			GiveKit();
			SoundEngine.PlaySound(SoundID.Coins);
			Main.NewText(Loc.T("{0} retrains as a {1}.", HeirTitle, Heir.ClassLabel), ClassInfo.Color);
			return true;
		}
	}
}
