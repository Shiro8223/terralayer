using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terralayer.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Players
{
	/// <summary>
	/// 1.3.5: the Rune Vault. A store for runes at the homestead Runeforge that survives every heir's death, like coins in
	/// the family safe. It holds weapon runes, armour runes and sealed Rune Pouches, 10 to start and 6 more for each level
	/// of the Rune Vault node in the family skill tree. The family safe holds money only now (runes in it used to
	/// survive; saves from before 1.3.5 have theirs moved here, over capacity if need be).
	/// </summary>
	public partial class LegacyPlayer
	{
		public const int VaultBase = 10;
		public const int VaultPerLevel = 6;

		public List<Item> RuneVault = new();
		/// <summary>Runes once kept in the safe have been moved to the vault.</summary>
		private bool vaultMigrated;

		public int VaultCapacity => VaultBase + VaultPerLevel * Upgrades[(int)UpgradeType.RuneVault];

		/// <summary>Runes in the vault (a stack of pouches counts each pouch; 1.3.6: a stack of Essence counts once).</summary>
		public int VaultCount => RuneVault.Sum(VaultWeight);

		public static int VaultWeight(Item i) => i.ModItem is RuneEssence ? 1 : i.stack;

		/// <summary>Stores what's in inventory slot <paramref name="slot"/> (as much of the stack as fits). Returns how many went in.</summary>
		public int StoreInVault(int slot)
		{
			Item it = Player.inventory[slot];
			if (!IsRune(it))
				return 0;
			int room = VaultCapacity - VaultCount;
			// 1.3.6: Essence piles onto the stack already stored, taking no room of its own.
			Item essence = it.ModItem is RuneEssence ? RuneVault.FirstOrDefault(v => v.type == it.type && v.stack < v.maxStack) : null;
			if (essence != null) {
				int add = Math.Min(it.stack, essence.maxStack - essence.stack);
				essence.stack += add;
				it.stack -= add;
				if (it.stack <= 0)
					it.TurnToAir(fullReset: true);
				SoundEngine.PlaySound(SoundID.Grab);
				return add;
			}
			if (room <= 0) {
				Main.NewText(Loc.T("The Rune Vault is full ({0}/{1}). The Rune Vault node in the family skill tree makes room.", VaultCount, VaultCapacity), Color.OrangeRed);
				return 0;
			}
			int n = it.ModItem is RuneEssence ? it.stack : Math.Min(room, it.stack);
			Item stored = it.Clone();
			stored.stack = n;
			stored.favorited = false;
			Item same = RuneVault.FirstOrDefault(v => v.type == stored.type && v.ModItem is RunePouch && v.stack + n <= v.maxStack);
			if (same != null)
				same.stack += n;
			else
				RuneVault.Add(stored);
			it.stack -= n;
			if (it.stack <= 0)
				it.TurnToAir(fullReset: true);
			SoundEngine.PlaySound(SoundID.Grab);
			return n;
		}

		/// <summary>Moves vault entry <paramref name="index"/> into an empty inventory slot.</summary>
		public bool TakeFromVault(int index)
		{
			if (index < 0 || index >= RuneVault.Count)
				return false;
			int slot = Array.FindIndex(Player.inventory, 0, 50, i => i.IsAir);
			if (slot < 0) {
				Main.NewText(Loc.T("No room in your inventory."), Color.OrangeRed);
				return false;
			}
			Player.inventory[slot] = RuneVault[index];
			RuneVault.RemoveAt(index);
			SoundEngine.PlaySound(SoundID.Grab);
			return true;
		}

		/// <summary>Before 1.3.5, runes in the safe survived a death. They move to the vault once, however many there are.</summary>
		private void MoveSafeRunesToVault()
		{
			if (vaultMigrated)
				return;
			vaultMigrated = true;
			int moved = 0;
			foreach (Item[] bank in Coins.Banks(Player))
				for (int i = 0; i < bank.Length; i++) {
					if (!IsRune(bank[i]))
						continue;
					Item it = bank[i].Clone();
					it.favorited = false;
					RuneVault.Add(it);
					moved += it.stack;
					bank[i].TurnToAir(fullReset: true);
				}
			if (moved > 0)
				Main.NewText(Loc.T("The family safe holds money only now. The {0} {^0:rune;runes} in it went to the new Rune Vault at the Runeforge, where they survive every heir.", moved), new Color(200, 170, 255));
		}

		private void SaveVault(TagCompound tag)
		{
			tag["runeVault"] = RuneVault.Where(i => !i.IsAir).Select(ItemIO.Save).ToList();
			tag["vaultMigrated"] = vaultMigrated;
		}

		private void LoadVault(TagCompound tag)
		{
			RuneVault = Safe(() => tag.GetList<TagCompound>("runeVault").Select(ItemIO.Load).Where(i => !i.IsAir).ToList(), new List<Item>());
			vaultMigrated = Safe(() => tag.GetBool("vaultMigrated"), false);
		}
	}
}
