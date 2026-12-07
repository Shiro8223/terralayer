using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Depths
{
	/// <summary>
	/// 1.3 balance pass: one band of stats per floor, matched to where a family should be when it gets there.
	/// The Depths mix pre-Hardmode and Hardmode monsters, whose vanilla numbers have nothing to do with Terralayer's
	/// floors, so every room enemy is re-scaled from its normal-mode stats into its floor's band. Life is the base
	/// times the floor's multiplier, clamped to the band (floor 1: never above 100); contact damage and defence are
	/// scaled and capped the same way, and the enemy's projectiles follow its damage. Each floor is clearly harder
	/// than the last, and floors 4 and 5 are meant to be very hard.
	/// Champions are exempt (they're built from the normalised stats, then multiplied); mimics keep their old rules.
	/// </summary>
	public record FloorBand(
		float LifeMult, int LifeMin, int LifeMax,
		float DamageMult, int DamageMax,
		int DefenseMax,
		float HitCap,          // a regular enemy's hit (or projectile) can take at most this share of your max life
		float BossHitCap,      // the same for guardians, their minions, traps and anything else (never a one-shot)
		int GuardianLifeMin, int GuardianLifeMax);

	public static class FloorBalance
	{
		private static readonly FloorBand[] Bands = {
			//        life x, min,  max   dmg x, max  def  hit   boss  guardian life
			new(1.0f,  15,  100,  0.80f, 18,  8, 0.30f, 0.50f,  1800,  3000), // 1 Forgotten Halls: a fresh heir, ~100 life
			new(1.8f,  40,  220,  1.00f, 32, 14, 0.35f, 0.50f,  4500,  7500), // 2 Verdant Depths: tier-1 class, ~150 life
			new(1.8f,  80,  380,  0.90f, 48, 20, 0.40f, 0.55f, 12000, 15000), // 3 Cinder Keep: tier-2 class, ~200-250 life
			new(2.5f, 200,  800,  0.90f, 75, 28, 0.50f, 0.60f, 24000, 36000), // 4 Prism Spire: very hard
			new(2.6f, 350, 1300,  0.95f, 100, 36, 0.55f, 0.65f, 40000, 60000), // 5 Sunken Temple: very hard
		};

		public static FloorBand For(int floor) => Bands[Math.Clamp(floor, 1, Bands.Length) - 1];

		/// <summary>Normal-mode stats replaced before scaling, for monsters far out of line with where they appear.</summary>
		private static readonly Dictionary<int, (int life, int damage, int defense)> Overrides = new() {
			[NPCID.GreekSkeleton] = (20, 20, 10), // Hoplite: brutal on floor 1 at its usual 70 life
			[NPCID.RedDevil] = (150, 40, 16),     // was 300 life, 80 damage, 40 defence and a hard-hitting trident on floor 3
			[NPCID.Lavabat] = (60, 40, 10),       // a Hardmode bat on floor 3
		};

		/// <summary>An NPC type's normal-mode life, damage and defence (before Expert/Master scaling).</summary>
		public static (int life, int damage, int defense) BaseStats(int type, NPC fallback)
		{
			if (Overrides.TryGetValue(type, out var o))
				return o;
			if (ContentSamples.NpcsByNetId.TryGetValue(type, out NPC sample))
				return (sample.lifeMax, sample.damage, sample.defense);
			return (fallback.lifeMax, fallback.damage, fallback.defense);
		}

		/// <summary>Rescales a room enemy into its floor's band. Returns the damage ratio its projectiles should follow.</summary>
		public static float Apply(NPC npc, int floor, float lifeMult, float strength)
		{
			FloorBand b = For(floor);
			var (life, damage, defense) = BaseStats(npc.type, npc);
			int newLife = (int)Math.Clamp(life * b.LifeMult, b.LifeMin, b.LifeMax);
			npc.lifeMax = Math.Max(1, (int)(newLife * lifeMult * strength));
			npc.life = npc.lifeMax;
			int oldDamage = npc.damage;
			npc.damage = damage <= 0 ? 0 : Math.Clamp((int)(damage * b.DamageMult * strength), 1, (int)(b.DamageMax * Math.Max(1f, strength)));
			npc.defense = Math.Min(defense, b.DefenseMax);
			npc.defDefense = npc.defense;
			npc.defDamage = npc.damage;
			// 1.3.3: the ceiling rises with strength, or Expert/Master shots would stay at Normal's.
			return oldDamage > 0 ? Math.Clamp(npc.damage / (float)oldDamage, 0.25f, 1.5f * Math.Max(1f, strength)) : 1f;
		}

		/// <summary>
		/// A guardian's life, from its normal-mode life clamped to the floor's guardian band (bosses that come as a pair
		/// share the band in proportion), then half of the family's trophy scaling. Replaces the old flat +2000/+7000.
		/// </summary>
		public static int GuardianLife(int type, int[] pick, int floor, float familyMult, NPC fallback)
		{
			FloorBand b = For(floor);
			int total = 0;
			foreach (int t in pick)
				total += BaseStats(t, fallback).life;
			int target = Math.Clamp(total, b.GuardianLifeMin, b.GuardianLifeMax);
			float share = BaseStats(type, fallback).life / (float)Math.Max(1, total);
			return Math.Max(1, (int)(target * share * (1f + (familyMult - 1f) * 0.5f)));
		}
	}

	/// <summary>Hostile projectiles fired by room enemies follow their shooter's damage scaling and the floor's cap.</summary>
	public class DepthsProjectile : GlobalProjectile
	{
		public override bool InstancePerEntity => true;

		/// <summary>Fired by a champion: exempt from the per-hit cap.</summary>
		public bool FromChampion;
		/// <summary>Fired by a regular room enemy: capped at the floor's regular hit share.</summary>
		public bool FromRoomEnemy;

		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			if (!World.TerralayerWorld.Active || !projectile.hostile || source is not EntitySource_Parent { Entity: NPC npc })
				return;
			var g = npc.GetGlobalNPC<DepthsNPC>();
			if (g.InGrace) {
				projectile.active = false; // still materialising: nothing gets fired yet
				return;
			}
			float strength = Depths.DepthsSystem.Instance.DifficultyStrength;
			if (g.Champion) {
				FromChampion = !g.Gladiator; // 1.4: a Colosseum Paladin's hammer takes the boss share, like its touch
				return;
			}
			if (g.Guardian && strength > 1f) {
				projectile.damage = (int)(projectile.damage * strength); // 1.3.3: guardians' shots scale with difficulty
				return;
			}
			if (!g.FromDepths || g.Guardian || g.Mimic)
				return;
			FromRoomEnemy = true;
			FloorBand b = FloorBalance.For(g.Floor);
			projectile.damage = Math.Min((int)(projectile.damage * g.DamageRatio), (int)(b.DamageMax * strength));
		}
	}
}
