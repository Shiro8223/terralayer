using System;
using System.Collections.Generic;
using System.Linq;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Heirs
{
	/// <summary>One line of the Attributes sheet: what changes, whether it helps, and where it comes from.</summary>
	public record LedgerEntry(string Effect, bool Good, string Source);

	/// <summary>
	/// The heir screen's stat breakdown. The numbers aren't typed out a second time: the class passive and each trait
	/// are applied to a blank stand-in player and the difference is read back, so the ledger can't drift from the
	/// code that really applies them.
	/// </summary>
	public static class HeirLedger
	{
		private struct Snapshot
		{
			public int Defense, Minions, Mana;
			public float Move, Luck, Thorns, Jump, Fall, Potion;
			public float Dmg, Melee, Ranged, Magic, Summon;
			public float Crit, RangedCrit;
			public float Speed, MeleeSpeed;
			public bool Treasure, Danger, Coins, Swim, Dark;

			public static Snapshot Of(Player p) => new() {
				Defense = p.statDefense,
				Minions = p.maxMinions,
				Mana = p.statManaMax2,
				Move = p.moveSpeed,
				Luck = p.luck,
				Thorns = p.thorns,
				Jump = p.jumpSpeedBoost,
				Fall = p.maxFallSpeed,
				Potion = p.potionDelayTime,
				Dmg = p.GetDamage(DamageClass.Generic).Additive,
				Melee = p.GetDamage(DamageClass.Melee).Additive,
				Ranged = p.GetDamage(DamageClass.Ranged).Additive,
				Magic = p.GetDamage(DamageClass.Magic).Additive,
				Summon = p.GetDamage(DamageClass.Summon).Additive,
				Crit = p.GetCritChance(DamageClass.Generic),
				RangedCrit = p.GetCritChance(DamageClass.Ranged),
				Speed = p.GetAttackSpeed(DamageClass.Generic),
				MeleeSpeed = p.GetAttackSpeed(DamageClass.Melee),
				Treasure = p.findTreasure,
				Danger = p.dangerSense,
				Coins = p.goldRing,
				Swim = p.accFlipper,
				Dark = p.HasBuff(BuffID.Darkness),
			};
		}

		public static string Pct(float v) => (v > 0 ? "+" : "") + Math.Round(v * 100f).ToString("0") + "%";

		/// <summary>Runs <paramref name="apply"/> on a blank stand-in and lists what it changed.</summary>
		private static IEnumerable<LedgerEntry> Diff(Action<Player> apply, string source)
		{
			var rows = new List<LedgerEntry>();
			Snapshot a, b;
			try {
				var p = new Player { whoAmI = Main.maxPlayers }; // never the local player: local-only hooks stay out
				a = Snapshot.Of(p);
				apply(p);
				b = Snapshot.Of(p);
			}
			catch (Exception) {
				return rows; // a ledger line is not worth a crash
			}

			void P(float d, string stat)
			{
				if (Math.Abs(d) > 0.004f)
					rows.Add(new($"{Pct(d)} {stat}", d > 0, source));
			}

			if (b.Defense != a.Defense)
				rows.Add(new(Loc.T("{0:+0;-0} Defense", b.Defense - a.Defense), b.Defense > a.Defense, source));
			if (b.Mana != a.Mana)
				rows.Add(new(Loc.T("{0:+0;-0} Max Mana", b.Mana - a.Mana), b.Mana > a.Mana, source));
			P(b.Dmg - a.Dmg, Loc.T("Damage"));
			P(b.Melee - a.Melee, Loc.T("Melee Damage"));
			P(b.Ranged - a.Ranged, Loc.T("Ranged Damage"));
			P(b.Magic - a.Magic, Loc.T("Magic Damage"));
			P(b.Summon - a.Summon, Loc.T("Summon Damage"));
			if (Math.Abs(b.Crit - a.Crit) > 0.01f)
				rows.Add(new(Loc.T("{0:+0;-0}% Crit Chance", b.Crit - a.Crit), b.Crit > a.Crit, source));
			if (Math.Abs(b.RangedCrit - a.RangedCrit) > 0.01f)
				rows.Add(new(Loc.T("{0:+0;-0}% Ranged Crit", b.RangedCrit - a.RangedCrit), b.RangedCrit > a.RangedCrit, source));
			P(b.Speed - a.Speed, Loc.T("Attack Speed"));
			P(b.MeleeSpeed - a.MeleeSpeed, Loc.T("Melee Speed"));
			P(b.Move - a.Move, Loc.T("Movement Speed"));
			if (b.Minions != a.Minions)
				rows.Add(new(Loc.T("{0:+0;-0} Minion Slot", b.Minions - a.Minions), b.Minions > a.Minions, source));
			if (Math.Abs(b.Luck - a.Luck) > 0.001f)
				rows.Add(new(Loc.T("{0:+0.##;-0.##} Luck", b.Luck - a.Luck), b.Luck > a.Luck, source));
			if (b.Thorns > a.Thorns)
				rows.Add(new(Loc.T("Reflects {0:0}% contact damage", Math.Round((b.Thorns - a.Thorns) * 100)), true, source));
			if (b.Jump < a.Jump)
				rows.Add(new(Loc.T("Lower jumps"), false, source));
			else if (b.Jump > a.Jump)
				rows.Add(new(Loc.T("Higher jumps"), true, source));
			if (b.Fall > a.Fall)
				rows.Add(new(Loc.T("Falls faster"), false, source));
			if (a.Potion > 0 && Math.Abs(b.Potion / a.Potion - 1f) > 0.01f)
				rows.Add(new(Loc.T("{0} Potion Sickness", Pct(b.Potion / a.Potion - 1f)), b.Potion < a.Potion, source));
			if (b.Treasure && !a.Treasure)
				rows.Add(new(Loc.T("Treasure glows through walls"), true, source));
			if (b.Danger && !a.Danger)
				rows.Add(new(Loc.T("Traps glow through walls"), true, source));
			if (b.Coins && !a.Coins)
				rows.Add(new(Loc.T("Coins fly to you"), true, source));
			if (b.Swim && !a.Swim)
				rows.Add(new(Loc.T("Swims like a fish"), true, source));
			if (b.Dark && !a.Dark)
				rows.Add(new(Loc.T("Darkness clouds your sight"), false, source));
			return rows;
		}

		/// <summary>Every modifier this heir would take into the Depths, each with the name of where it comes from.</summary>
		public static List<LedgerEntry> Build(HeirData heir, Item weapon)
		{
			var rows = new List<LedgerEntry>();
			ClassInfo info = ClassDefs.Get(heir.Class);
			string birth = Loc.T("{0} path", info.Name);

			float life = ClassDefs.LifeDelta(heir.Class);
			if (life != 0f)
				rows.Add(new(Loc.T("{0} Max Life", Pct(life)), life > 0, birth));
			rows.AddRange(Diff(p => ClassDefs.ApplyPassive(p, heir.Class), birth));
			if (heir.Class == HeirClass.Spelunker) {
				rows.Add(new(Loc.T("{0} Gold Found", Pct(LegacyPlayer.SpelunkerGold)), true, birth));
				rows.Add(new(Loc.T("{0} Tool Damage", Pct(ToolWeapons.SpelunkerBonus)), true, birth));
			}

			foreach (HeirTrait t in heir.Traits) {
				TraitInfo ti = TraitDefs.Get(t);
				float lifeMult = 1f, manaMult = 1f;
				rows.AddRange(Diff(p => TraitDefs.Apply(p, t, ref lifeMult, ref manaMult), ti.Name));
				if (Math.Abs(lifeMult - 1f) > 0.001f)
					rows.Add(new(Loc.T("{0} Max Life", Pct(lifeMult - 1f)), lifeMult > 1f, ti.Name));
				if (Math.Abs(manaMult - 1f) > 0.001f)
					rows.Add(new(Loc.T("{0} Max Mana", Pct(manaMult - 1f)), manaMult > 1f, ti.Name));
				int innate = TraitDefs.InnateItem(t);
				if (innate > 0)
					rows.Add(new(Loc.T("Born with {0}", Lang.GetItemNameValue(innate)), true, ti.Name));
				if (t == HeirTrait.Bloodthirsty)
					rows.Add(new(Loc.T("Heals 5 life per kill"), true, ti.Name));
				if (t == HeirTrait.NightEyes)
					rows.Add(new(Loc.T("Gives off a soft light"), true, ti.Name));
				if (t == HeirTrait.Brittle)
					rows.Add(new(Loc.T("+25% Damage Taken"), false, ti.Name));
				if (t == HeirTrait.Hemophiliac)
					rows.Add(new(Loc.T("No regeneration, heals -20%"), false, ti.Name));
				if (ti.GoldBonus > 0)
					rows.Add(new(Loc.T("{0} Gold Found", Pct(ti.GoldBonus)), true, ti.Name + Loc.T(" (bane)")));
			}

			int defense = 0;
			for (int s = 0; s < 3; s++) {
				Item piece = heir.CreateArmor(s);
				if (piece == null)
					continue;
				defense += piece.defense;
				if (heir.ArmorRunes[s] >= 0) {
					ArmorSocket sock = ArmorSocket.Decode(heir.ArmorRunes[s]);
					rows.Add(new(ArmorRuneDefs.Describe(sock), true, Loc.T("{0} rune", ArmorRuneDefs.Get(sock.Type).Name)));
				}
			}
			if (defense > 0)
				rows.Add(new(Loc.T("+{0} Defense", defense), true, Loc.T("Armour")));

			if (RefinedWeapon.Of(weapon) is RefinedWeapon r) {
				float grade = RarityDefs.DamageBonus(r.Rarity);
				if (grade > 0)
					rows.Add(new(Loc.T("{0} Weapon Damage", Pct(grade)), true, Loc.T("{0} grade", RarityDefs.Name(r.Rarity))));
				if (RarityDefs.CritBonus(r.Rarity) > 0)
					rows.Add(new(Loc.T("+{0}% Weapon Crit", RarityDefs.CritBonus(r.Rarity)), true, Loc.T("{0} grade", RarityDefs.Name(r.Rarity))));
				if (r.Level > 1) {
					rows.Add(new(Loc.T("{0} Weapon Damage", Pct(RefinedWeapon.RefineBonus(r.Level))), true, Loc.T("Refinement +{0}", r.Level - 1)));
					rows.Add(new(Loc.T("+{0:0.#}% Weapon Crit", (r.Level - 1) * 0.5f), true, Loc.T("Refinement +{0}", r.Level - 1)));
					rows.Add(new(Loc.T("+{0}% Weapon Speed", Math.Min(8, r.Level - 1)), true, Loc.T("Refinement +{0}", r.Level - 1)));
				}
			}
			return rows;
		}

		/// <summary>Total extra gold this heir finds (traits, plus the Spelunker's path mastery).</summary>
		public static float GoldFound(HeirData heir) => heir.GoldBonus + (heir.Class == HeirClass.Spelunker ? LegacyPlayer.SpelunkerGold : 0f);

		// ------------------------------------------------------------------ weapon readout

		/// <summary>The weapon's damage as it will hit (refinement and grade included, before the heir's own bonuses).</summary>
		public static int WeaponDamage(Item weapon) =>
			(int)Math.Round(weapon.damage * (RefinedWeapon.Of(weapon)?.DamageMultiplier ?? 1f));

		public static int WeaponCrit(Item weapon)
		{
			float crit = weapon.crit + 4;
			if (RefinedWeapon.Of(weapon) is RefinedWeapon r)
				crit += (r.Level - 1) * 0.5f + RarityDefs.CritBonus(r.Rarity);
			return (int)crit;
		}

		/// <summary>"melee", "ranged", "magic", "summon"... from the weapon's damage class.</summary>
		public static string DamageKind(Item weapon)
		{
			string name = weapon.DamageType?.DisplayName?.Value ?? "";
			name = name.Replace(" damage", "").Replace(" Damage", "").Trim();
			return name.Length == 0 ? "damage" : name.ToLowerInvariant();
		}

		/// <summary>Vanilla's speed words.</summary>
		public static string SpeedWord(Item weapon)
		{
			int t = weapon.useAnimation;
			return t <= 8 ? Loc.T("Insanely fast") : t <= 20 ? Loc.T("Very fast") : t <= 25 ? Loc.T("Fast") : t <= 30 ? Loc.T("Average")
				: t <= 35 ? Loc.T("Slow") : t <= 45 ? Loc.T("Very slow") : t <= 55 ? Loc.T("Extremely slow") : Loc.T("Snail");
		}

		/// <summary>Vanilla's knockback words.</summary>
		public static string KnockbackWord(Item weapon)
		{
			float k = weapon.knockBack;
			return k <= 0 ? Loc.T("No") : k <= 1.5f ? Loc.T("Extremely weak") : k <= 3 ? Loc.T("Very weak") : k <= 4 ? Loc.T("Weak") : k <= 6 ? Loc.T("Average")
				: k <= 7 ? Loc.T("Strong") : k <= 9 ? Loc.T("Very strong") : k <= 11 ? Loc.T("Extremely strong") : Loc.T("Insane");
		}
	}

	/// <summary>
	/// Marks the stand-in players drawn as heir portraits: they're lit as if on a stage, not by whatever the world
	/// happens to be like behind the screen.
	/// </summary>
	public class HeirPortraitPlayer : ModPlayer
	{
		public bool Portrait;

		public override void DrawEffects(Terraria.DataStructures.PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
		{
			if (Portrait)
				fullBright = true;
		}

		/// <summary>A stand-in with the local player's looks (it's the same bloodline) wearing this heir's armour.</summary>
		public static Player Mannequin(HeirData heir, int direction)
		{
			Player src = Main.LocalPlayer;
			var p = new Player {
				whoAmI = Main.maxPlayers,
				name = heir.Name,
				Male = src.Male,
				skinVariant = src.skinVariant,
				hair = src.hair,
				hairColor = src.hairColor,
				skinColor = src.skinColor,
				eyeColor = src.eyeColor,
				shirtColor = src.shirtColor,
				underShirtColor = src.underShirtColor,
				pantsColor = src.pantsColor,
				shoeColor = src.shoeColor,
				direction = direction,
			};
			for (int s = 0; s < 3; s++)
				p.armor[s] = heir.CreateArmor(s) ?? new Item();
			p.GetModPlayer<HeirPortraitPlayer>().Portrait = true;
			return p;
		}
	}
}
