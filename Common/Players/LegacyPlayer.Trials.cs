using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.Items;
using Terralayer.Common.World;
using Terraria;
using Terraria.DataStructures;

namespace Terralayer.Common.Players
{
	/// <summary>1.4, Trials: the per-heir state of the class runes and their synergies.</summary>
	public partial class LegacyPlayer
	{
		/// <summary>Riposte: hits before this tick deal bonus damage (set when the heir is hurt).</summary>
		public uint RiposteUntil;
		/// <summary>Tagmaster: the foe a Tagmaster whip last marked, and how many sure minion procs remain on it.</summary>
		public int TagmasterTarget = -1;
		public int TagmasterCharges;

		private readonly Dictionary<int, uint> synergyCooldowns = new();

		// ---- 1.4 Relics (set each tick by the equipped relic, see Content/Items/Relics.cs)
		/// <summary>Rune Charm: the rune it lends to every weapon, at half potency. Only one charm counts.</summary>
		public RuneSocket? CharmRune;
		public bool AshenHeart, PrismLens, ConductorBaton, HuntersMark, CrackedHourglass;
		/// <summary>A Fortune armour rune is worn (Midas + Fortune synergy).</summary>
		public bool FortuneWorn;
		/// <summary>1.4: this heir has eaten a Demon Heart (Heart of the Wall): one extra accessory slot. Saved; lost on death.</summary>
		public bool DemonHeart;
		/// <summary>Prism Lens: magic shots fired since the last rainbow beam.</summary>
		public int PrismCount;
		/// <summary>Hunter's Mark: the foe hit in a row, and how many times.</summary>
		public int MarkTarget = -1, MarkStreak;

		private void ResetTrials()
		{
			CharmRune = null;
			AshenHeart = PrismLens = ConductorBaton = HuntersMark = CrackedHourglass = FortuneWorn = false;
		}

		/// <summary>The runes a weapon fights with: its own, plus the Rune Charm's (at half potency).</summary>
		public List<RuneSocket> RunesFor(List<RuneSocket> own)
		{
			if (CharmRune is not RuneSocket charm || !TerralayerWorld.Active)
				return own;
			var all = new List<RuneSocket>(own.Count + 1);
			all.AddRange(own);
			all.Add(charm);
			return all;
		}

		/// <summary>One cooldown per synergy (0: Thermal Shock), like <see cref="RuneReady"/>.</summary>
		public bool SynergyReady(int key, int cooldownTicks)
		{
			synergyCooldowns.TryGetValue(key, out uint until);
			if (Main.GameUpdateCount < until)
				return false;
			synergyCooldowns[key] = Main.GameUpdateCount + (uint)cooldownTicks;
			return true;
		}

		/// <summary>Should this minion hit on <paramref name="target"/> spend a Tagmaster charge for a sure proc?</summary>
		public bool TakeTagmaster(NPC target)
		{
			if (TagmasterCharges <= 0 || target.whoAmI != TagmasterTarget)
				return false;
			TagmasterCharges--;
			return true;
		}

		private struct Echo
		{
			public Item Weapon;
			public Vector2 Offset, Velocity;
			public int Type, Damage, Delay;
			public float Knockback;
		}

		private readonly List<Echo> echoes = new();

		/// <summary>Echo: the cast repeats in <see cref="RuneEffects.EchoDelay"/> ticks, from the heir, aimed the same way.</summary>
		public void QueueEcho(Item weapon, Vector2 offset, Vector2 velocity, int type, int damage, float knockback)
		{
			if (echoes.Count < 8)
				echoes.Add(new Echo { Weapon = weapon, Offset = offset, Velocity = velocity, Type = type, Damage = damage, Knockback = knockback, Delay = RuneEffects.EchoDelay });
		}

		/// <summary>Called from PostUpdate on the heir's own client.</summary>
		private void UpdateTrials()
		{
			if (TagmasterCharges > 0 && (TagmasterTarget < 0 || !Main.npc[TagmasterTarget].active))
				TagmasterCharges = 0;
			for (int i = echoes.Count - 1; i >= 0; i--) {
				Echo e = echoes[i];
				if (--e.Delay > 0) {
					echoes[i] = e;
					continue;
				}
				echoes.RemoveAt(i);
				if (Player.dead || e.Weapon == null || e.Weapon.IsAir)
					continue;
				// The weapon's own source, so the echo carries its runes; it counts as an extra shot (half the proc chance).
				int index = Projectile.NewProjectile(Player.GetSource_ItemUse(e.Weapon), Player.Center + e.Offset, e.Velocity, e.Type, e.Damage, e.Knockback, Player.whoAmI);
				RuneProjectile.MarkExtra(index, e.Damage * 2, e.Weapon.DamageType);
				for (int d = 0; d < 6; d++)
					Dust.NewDustPerfect(Player.Center + e.Offset, Terraria.ID.DustID.PurpleTorch, Main.rand.NextVector2Circular(2, 2)).noGravity = true;
			}
		}

		/// <summary>Riposte: being hurt opens the bonus window.</summary>
		private void TrialsHurt()
		{
			RiposteUntil = Main.GameUpdateCount + RuneEffects.RiposteTicks;
			if (TerralayerWorld.Active)
				RelicEffects.OnHurt(Player, this);
		}
	}
}
