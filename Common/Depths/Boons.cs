using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Depths
{
	/// <summary>Small stat boosts picked after clearing a room. They stack, and last until the descent ends.</summary>
	public enum BoonStat
	{
		Damage,
		Life,
		Defense,
		Crit,
		Speed,
		AttackSpeed,
		Regen,
		Mana,
		GoldFind,
		Count
	}

	public record BoonInfo(string NameText, string PerStackText, Color Color)
	{
		public string Name => Loc.T(NameText);
		public string PerStack => Loc.T(PerStackText);
	}

	public static class Boons
	{
		private static readonly BoonInfo[] Infos = {
			new(Loc.N("Might"), Loc.N("+4% damage"), new Color(255, 120, 90)),
			new(Loc.N("Vigor"), Loc.N("+15 max life"), new Color(230, 70, 90)),
			new(Loc.N("Stone Skin"), Loc.N("+2 defense"), new Color(170, 170, 200)),
			new(Loc.N("Precision"), Loc.N("+3% crit chance"), new Color(255, 200, 90)),
			new(Loc.N("Fleetness"), Loc.N("+5% movement speed"), new Color(120, 230, 200)),
			new(Loc.N("Frenzy"), Loc.N("+4% attack speed"), new Color(255, 160, 60)),
			new(Loc.N("Renewal"), Loc.N("+1 life regeneration"), new Color(120, 230, 110)),
			new(Loc.N("Insight"), Loc.N("+20 max mana"), new Color(120, 140, 255)),
			new(Loc.N("Greed"), Loc.N("+6% gold found"), new Color(255, 215, 60)),
		};

		public static BoonInfo Get(BoonStat s) => Infos[(int)s];

		/// <summary>Everything except life and mana (those go through ModifyMaxStats).</summary>
		public static void Apply(Player p, int[] stacks, ref float goldFind)
		{
			p.GetDamage(DamageClass.Generic) += 0.04f * stacks[(int)BoonStat.Damage];
			p.statDefense += 2 * stacks[(int)BoonStat.Defense];
			p.GetCritChance(DamageClass.Generic) += 3 * stacks[(int)BoonStat.Crit];
			p.moveSpeed += 0.05f * stacks[(int)BoonStat.Speed];
			p.GetAttackSpeed(DamageClass.Generic) += 0.04f * stacks[(int)BoonStat.AttackSpeed];
			p.lifeRegen += 2 * stacks[(int)BoonStat.Regen];
			goldFind += 0.06f * stacks[(int)BoonStat.GoldFind];
		}

		/// <summary>"+8% damage, +30 max life" style summary of the boons held.</summary>
		public static string Summary(int[] stacks)
		{
			var parts = new List<string>();
			if (stacks[(int)BoonStat.Damage] > 0) parts.Add(Loc.T("+{0}% dmg", 4 * stacks[(int)BoonStat.Damage]));
			if (stacks[(int)BoonStat.Life] > 0) parts.Add(Loc.T("+{0} life", 15 * stacks[(int)BoonStat.Life]));
			if (stacks[(int)BoonStat.Defense] > 0) parts.Add(Loc.T("+{0} def", 2 * stacks[(int)BoonStat.Defense]));
			if (stacks[(int)BoonStat.Crit] > 0) parts.Add(Loc.T("+{0}% crit", 3 * stacks[(int)BoonStat.Crit]));
			if (stacks[(int)BoonStat.Speed] > 0) parts.Add(Loc.T("+{0}% speed", 5 * stacks[(int)BoonStat.Speed]));
			if (stacks[(int)BoonStat.AttackSpeed] > 0) parts.Add(Loc.T("+{0}% atk speed", 4 * stacks[(int)BoonStat.AttackSpeed]));
			if (stacks[(int)BoonStat.Regen] > 0) parts.Add(Loc.T("+{0} regen", stacks[(int)BoonStat.Regen]));
			if (stacks[(int)BoonStat.Mana] > 0) parts.Add(Loc.T("+{0} mana", 20 * stacks[(int)BoonStat.Mana]));
			if (stacks[(int)BoonStat.GoldFind] > 0) parts.Add(Loc.T("+{0}% gold", 6 * stacks[(int)BoonStat.GoldFind]));
			return string.Join(", ", parts);
		}

		public static BoonStat Random(Random rng) => (BoonStat)rng.Next((int)BoonStat.Count);
	}
}
