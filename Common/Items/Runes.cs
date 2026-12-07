using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Players;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Items
{
	public enum RuneType : byte
	{
		Reaping,
		Splitting,
		Ember,
		Frost,
		Storm,
		Vampiric,
		Starfall,
		Hive,
		Venom,
		Midas,
		Quake,
		Count
	}

	public record RuneInfo(string NameText, string SummaryText, Color Color)
	{
		public string Name => Loc.T(NameText);
		public string Summary => Loc.T(SummaryText);
	}

	public static class RuneDefs
	{
		private static readonly RuneInfo[] Infos = {
			new(Loc.N("Reaping"), Loc.N("Attacks also hurl a demon scythe"), new Color(170, 80, 255)),
			new(Loc.N("Splitting"), Loc.N("Attacks split into extra projectiles"), new Color(120, 220, 255)),
			new(Loc.N("Ember"), Loc.N("Hits set foes ablaze and may burst into fireballs"), new Color(255, 120, 40)),
			new(Loc.N("Frost"), Loc.N("Hits frostburn and slow foes"), new Color(140, 220, 255)),
			new(Loc.N("Storm"), Loc.N("Hits may arc lightning to nearby foes"), new Color(255, 245, 120)),
			new(Loc.N("Vampiric"), Loc.N("Hits heal you"), new Color(220, 40, 60)),
			new(Loc.N("Starfall"), Loc.N("Hits may call down falling stars"), new Color(255, 230, 150)),
			new(Loc.N("Hive"), Loc.N("Hits may release bees"), new Color(250, 200, 40)),
			new(Loc.N("Venom"), Loc.N("Hits poison foes"), new Color(120, 230, 80)),
			new(Loc.N("Midas"), Loc.N("Hits gild foes: they drop more gold"), new Color(255, 210, 60)),
			new(Loc.N("Quake"), Loc.N("Every 4th hit erupts in an explosion"), new Color(200, 140, 90)),
		};

		public static RuneInfo Get(RuneType t) => Infos[(int)t];

		/// <summary>What one rune does on its own.</summary>
		public static string Describe(RuneSocket r) => Describe(new RuneGroup(r.Type, new[] { RarityDefs.Potency(r.Rarity) }, RuneGroup.Shots(r.Rarity)));

		/// <summary>1.3.5: what a weapon's runes of one type do together (one rune is a group of one).</summary>
		public static string Describe(RuneGroup g)
		{
			return g.Type switch {
				RuneType.Reaping => Loc.T("Attacks hurl a demon scythe ({0}% damage)", (int)(100 * RuneEffects.ReapingDamage(g))),
				RuneType.Splitting => Loc.T("Fires {0} extra projectile(s) ({1}% damage each); melee weapons whose swing can't split throw a sword beam instead", RuneEffects.SplitShots(g), (int)(100 * RuneEffects.SplitDamage(g))),
				RuneType.Ember => Loc.T("Ignites foes; {0}% chance to burst a fireball", Pct(RuneEffects.EmberChance(g))),
				RuneType.Frost => Loc.T("Frostburns and slows foes; {0}% chance of an ice bolt", Pct(RuneEffects.FrostChance(g))),
				RuneType.Storm => Loc.T("{0}% chance to arc to {1} foes", Pct(RuneEffects.StormChance(g)), RuneEffects.StormJumps(g)),
				RuneType.Vampiric => Loc.T("Heal {0:0.#}% of damage dealt", 100 * RuneEffects.VampiricShare(g)),
				RuneType.Starfall => Loc.T("{0}% chance to call a falling star", Pct(RuneEffects.StarfallChance(g))),
				RuneType.Hive => Loc.T("{0}% chance to release bees", Pct(RuneEffects.HiveChance(g))),
				RuneType.Venom => g.Best >= 1.7f ? Loc.T("Envenoms foes") : Loc.T("Poisons foes"),
				RuneType.Midas => Loc.T("Gilds foes for {0}s (more coins)", (int)(5 * g.Total)),
				RuneType.Quake => Loc.T("Every 4th hit explodes ({0}% damage)", (int)(100 * RuneEffects.QuakeDamage(g))),
				_ => ""
			};
		}

		private static int Pct(float chance) => (int)Math.Round(100 * chance);
	}

	/// <summary>
	/// 1.3.5: a weapon's runes of one type, taken together. One cooldown per type stays, but the effect grows: chances
	/// combine as 1 - (1 - p1)(1 - p2)..., damage adds up, and Splitting's extra shots add up (capped).
	/// </summary>
	public sealed class RuneGroup
	{
		public readonly RuneType Type;
		/// <summary>Each rune's potency (see <see cref="RarityDefs.Potency"/>).</summary>
		public readonly float[] Potencies;
		/// <summary>Splitting: the extra shots the runes add before the cap.</summary>
		public readonly int RawShots;

		public RuneGroup(RuneType type, float[] potencies, int rawShots)
		{
			Type = type;
			Potencies = potencies;
			RawShots = rawShots;
		}

		public int Count => Potencies.Length;
		public float Total => Potencies.Sum();
		public float Best => Potencies.Max();

		/// <summary>Chance that at least one rune procs, each with its own chance (each capped as a single rune is).</summary>
		public float Combined(Func<float, float> chanceOf)
		{
			float miss = 1f;
			foreach (float p in Potencies)
				miss *= 1f - Math.Clamp(chanceOf(p), 0f, 1f);
			return 1f - miss;
		}

		/// <summary>Splitting: Common, Uncommon and Rare add one extra shot each; Epic and Legendary two.</summary>
		public static int Shots(Rarity r) => r >= Rarity.Epic ? 2 : 1;

		/// <summary>A weapon's runes grouped by type, in the order the types first appear.</summary>
		public static List<RuneGroup> Of(List<RuneSocket> runes)
		{
			var groups = new List<RuneGroup>(runes.Count);
			foreach (RuneSocket r in runes) {
				if (groups.Exists(g => g.Type == r.Type))
					continue;
				var mine = runes.Where(x => x.Type == r.Type).ToList();
				groups.Add(new RuneGroup(r.Type, mine.Select(x => RarityDefs.Potency(x.Rarity)).ToArray(), mine.Sum(x => Shots(x.Rarity))));
			}
			return groups;
		}
	}

	/// <summary>
	/// Where a rune-carrying hit came from (1.3.5). <see cref="Proc"/> is the proc coefficient, as in Risk of Rain: every
	/// proc chance (and Vampiric's healing, and Quake's count) is scaled by it. Direct hits and fired shots: 1.0, scaled
	/// by use time (slow weapons higher, fast ones lower). Split and extra shots: 0.5. Minions and sentries: 0.3. Rune
	/// effects themselves: 0, they carry no runes, so procs never chain.
	/// </summary>
	public struct RuneHit
	{
		public float Proc;
		/// <summary>The weapon's damage class: rune projectiles deal this kind of damage (a sword's scythe is melee).</summary>
		public DamageClass Class;
		/// <summary>Where the hit came from (the player for a swing, the projectile otherwise).</summary>
		public Vector2 From;
		/// <summary>A minion or sentry hit: Reaping fires from these, since a summon staff's own swing doesn't throw it.</summary>
		public bool Minion;
	}

	/// <summary>What runes actually do. Called on the attacking player's own client.</summary>
	public static class RuneEffects
	{
		private static IEntitySource Source(Player p) => p.GetSource_Misc("TerralayerRune");

		public const float SplitProc = 0.5f;
		public const float MinionProc = 0.3f;
		/// <summary>The most extra projectiles Splitting can add, however many runes are stacked.</summary>
		public const int MaxSplitShots = 6;

		/// <summary>Proc coefficient of a direct swing or a fired shot: 1.0 at 20 ticks per use, up to 1.5 for slow weapons, down to 0.5 for fast ones.</summary>
		public static float UseProc(Player player, Item weapon, bool swing)
		{
			if (weapon.channel)
				return SplitProc; // yoyos, flails, held beams: they hit many times per use
			float ticks = (swing ? weapon.useAnimation : weapon.useTime) / Math.Max(0.1f, player.GetWeaponAttackSpeed(weapon));
			return Math.Clamp(MathF.Sqrt(Math.Max(1f, ticks) / 20f), 0.5f, 1.5f);
		}

		// ------------------------------------------------------------------ numbers (shared with the tooltips)

		public static float ReapingDamage(RuneGroup g) => 0.6f * g.Total;
		public static int SplitShots(RuneGroup g) => Math.Min(MaxSplitShots, g.RawShots);
		/// <summary>Each extra shot's share of the shot's damage. Past two extra shots it falls, so the total grows ever more slowly.</summary>
		public static float SplitDamage(RuneGroup g)
		{
			int n = SplitShots(g);
			return 0.4f * Math.Min(g.Best, 2.5f) * (n > 2 ? MathF.Sqrt(2f / n) : 1f);
		}
		public static float EmberChance(RuneGroup g) => g.Combined(p => 0.12f * p);
		public static float FrostChance(RuneGroup g) => g.Combined(p => 0.10f * p);
		public static float StormChance(RuneGroup g) => g.Combined(p => Math.Min(0.6f, 0.2f * p));
		public static int StormJumps(RuneGroup g) => Math.Min(8, 1 + (int)g.Total);
		public static float VampiricShare(RuneGroup g) => 0.03f * g.Total;
		public static float StarfallChance(RuneGroup g) => g.Combined(p => Math.Min(0.6f, 0.15f * p));
		public static float HiveChance(RuneGroup g) => g.Combined(p => Math.Min(0.7f, 0.25f * p));
		public static float QuakeDamage(RuneGroup g) => 0.8f * g.Total;

		/// <summary>
		/// Can Splitting copy this shot? Only fired projectiles: not minions or sentries, not channelled ones (yoyos,
		/// flails, held beams), not held ones (spears, shortswords, drills), not whips or boomerangs (each would block
		/// the next use until all of them came back).
		/// </summary>
		public static bool Splittable(Item weapon, int type)
		{
			if (weapon.channel || type <= ProjectileID.None || !ContentSamples.ProjectilesByType.TryGetValue(type, out Projectile p))
				return false;
			if (p.minion || p.sentry || p.ownerHitCheck || ProjectileID.Sets.IsAWhip[type])
				return false;
			return p.aiStyle switch {
				ProjAIStyleID.Boomerang or ProjAIStyleID.Flail or ProjAIStyleID.Spear or ProjAIStyleID.Drill
					or ProjAIStyleID.HeldProjectile or ProjAIStyleID.Yoyo or ProjAIStyleID.ShortSword or ProjAIStyleID.Whip => false,
				_ => true
			};
		}

		/// <summary>Does this weapon summon (a minion or sentry staff)? Its own swing throws nothing; its minions carry the runes.</summary>
		public static bool Summons(Item weapon) => weapon.shoot > ProjectileID.None
			&& ContentSamples.ProjectilesByType.TryGetValue(weapon.shoot, out Projectile p) && (p.minion || p.sentry);

		/// <summary>Spawns a rune effect: no runes of its own (so procs don't chain), dealing the weapon's kind of damage.</summary>
		private static int Spawn(Player player, DamageClass cls, Vector2 pos, Vector2 vel, int type, int damage, float knockback, float ai0 = 0f, float ai1 = 0f)
		{
			int i = Projectile.NewProjectile(Source(player), pos, vel, type, damage, knockback, player.whoAmI, ai0, ai1);
			if (i >= 0 && i < Main.maxProjectiles && cls != null)
				Main.projectile[i].DamageType = cls;
			return i;
		}

		// ------------------------------------------------------------------ hooks

		public static void OnUse(Player player, Item weapon, List<RuneSocket> runes)
		{
			var lp = player.GetModPlayer<LegacyPlayer>();
			int dmg = player.GetWeaponDamage(weapon);
			Vector2 aim = player.DirectionTo(Main.MouseWorld);

			foreach (RuneGroup g in RuneGroup.Of(runes)) {
				switch (g.Type) {
					case RuneType.Reaping:
						// A summon staff's swing throws nothing: its minions throw the scythes (see OnHit).
						if (!Summons(weapon) && lp.RuneReady(RuneType.Reaping, (int)(45 / Math.Sqrt(g.Best))))
							Spawn(player, weapon.DamageType, player.Center, aim * 7f, ProjectileID.DemonScythe, (int)(dmg * ReapingDamage(g)), 3f);
						break;

					case RuneType.Splitting:
						// Melee weapons that fire nothing splittable (swords, spears, yoyos, flails) throw sword beams
						// instead: one per two extra shots, up to three. They're extra shots, so they carry the
						// weapon's other runes at half the proc coefficient.
						if (weapon.CountsAsClass(DamageClass.Melee) && !Splittable(weapon, weapon.shoot) && lp.RuneReady(RuneType.Splitting, 20)) {
							int beams = Math.Min(3, (SplitShots(g) + 1) / 2);
							for (int i = 0; i < beams; i++) {
								float angle = MathHelper.ToRadians(6f * ((i + 1) / 2)) * (i % 2 == 0 ? 1 : -1);
								int index = Projectile.NewProjectile(player.GetSource_ItemUse(weapon), player.Center, aim.RotatedBy(angle) * 11f, ProjectileID.EnchantedBeam,
									(int)(dmg * SplitDamage(g)), 2f, player.whoAmI);
								RuneProjectile.MarkExtra(index, dmg, weapon.DamageType);
							}
						}
						break;
				}
			}
		}

		public static void OnShoot(Player player, Item weapon, List<RuneSocket> runes, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
		{
			foreach (RuneGroup g in RuneGroup.Of(runes)) {
				if (g.Type != RuneType.Splitting || !Splittable(weapon, type))
					continue;
				int extra = SplitShots(g);
				int each = Math.Max(1, (int)(damage * SplitDamage(g)));
				for (int i = 0; i < extra; i++) {
					// Fan out: +7, -7, +14, -14, ... degrees.
					float angle = MathHelper.ToRadians(7f * (i / 2 + 1)) * (i % 2 == 0 ? 1 : -1);
					// The weapon's own source, so splits carry its other runes (Ember splits ignite), at half the proc coefficient.
					int index = Projectile.NewProjectile(source, position, velocity.RotatedBy(angle), type, each, knockback, player.whoAmI);
					RuneProjectile.MarkExtra(index, damage, weapon.DamageType);
				}
			}
		}

		public static void OnHit(Player player, NPC target, int damageDone, int weaponDamage, List<RuneSocket> runes, RuneHit hit)
		{
			if (target.friendly || target.lifeMax <= 5 || target.immortal || hit.Proc <= 0f)
				return;
			var lp = player.GetModPlayer<LegacyPlayer>();
			int baseDmg = Math.Max(1, weaponDamage);
			float proc = hit.Proc;
			DamageClass cls = hit.Class ?? DamageClass.Generic;
			// Effects start at the point of impact, heading the way the blow was going.
			Vector2 dir = target.Center - hit.From;
			dir = dir.LengthSquared() > 1f ? Vector2.Normalize(dir) : new Vector2(player.direction, 0f);

			foreach (RuneGroup g in RuneGroup.Of(runes)) {
				switch (g.Type) {
					case RuneType.Reaping:
						// Only minions and sentries throw scythes on hit (a staff's own swing doesn't). Less often: the
						// cooldown stretches by the proc coefficient.
						if (hit.Minion && lp.RuneReady(RuneType.Reaping, (int)(45 / Math.Sqrt(g.Best) / proc)))
							Spawn(player, cls, hit.From, dir * 7f, ProjectileID.DemonScythe, (int)(baseDmg * ReapingDamage(g)), 3f);
						break;

					case RuneType.Ember:
						target.AddBuff(g.Best >= 1.7f ? BuffID.OnFire3 : BuffID.OnFire, 180);
						if (Main.rand.NextFloat() < EmberChance(g) * proc && lp.RuneReady(RuneType.Ember, 15))
							Spawn(player, cls, target.Center, Main.rand.NextVector2Circular(4, 4), ProjectileID.BallofFire, (int)(baseDmg * 0.5f * g.Best), 1f);
						break;

					case RuneType.Frost:
						target.AddBuff(g.Best >= 1.7f ? BuffID.Frostburn2 : BuffID.Frostburn, 180);
						if (!target.boss)
							target.velocity *= 0.85f;
						if (Main.rand.NextFloat() < FrostChance(g) * proc && lp.RuneReady(RuneType.Frost, 15))
							Spawn(player, cls, target.Center, dir * 10f, ProjectileID.FrostBoltSword, (int)(baseDmg * 0.5f * g.Best), 1f);
						break;

					case RuneType.Storm:
						if (Main.rand.NextFloat() < StormChance(g) * proc && lp.RuneReady(RuneType.Storm, 10))
							ChainLightning(player, target, StormJumps(g), (int)(baseDmg * 0.5f * g.Best), cls);
						break;

					case RuneType.Vampiric:
						if (lp.RuneReady(RuneType.Vampiric, 20)) {
							int heal = Math.Clamp((int)(damageDone * VampiricShare(g) * proc), 1, 6 + (int)(2 * g.Total));
							player.Heal(heal);
						}
						break;

					case RuneType.Starfall:
						if (Main.rand.NextFloat() < StarfallChance(g) * proc && lp.RuneReady(RuneType.Starfall, 20)) {
							Vector2 from = target.Center + new Vector2(Main.rand.Next(-120, 121), -600);
							Spawn(player, cls, from, Vector2.Normalize(target.Center - from) * 16f, ProjectileID.Starfury, (int)(baseDmg * 0.7f * g.Best), 2f);
						}
						break;

					case RuneType.Hive:
						if (Main.rand.NextFloat() < HiveChance(g) * proc && lp.RuneReady(RuneType.Hive, 20)) {
							int count = 1 + Main.rand.Next(1 + Math.Min(6, (int)g.Total));
							for (int i = 0; i < count; i++)
								Spawn(player, cls, target.Center, Main.rand.NextVector2Circular(3, 3), g.Best >= 2.2f ? ProjectileID.GiantBee : ProjectileID.Bee, (int)(baseDmg * 0.3f * g.Best), 0f);
						}
						break;

					case RuneType.Venom:
						target.AddBuff(g.Best >= 1.7f ? BuffID.Venom : BuffID.Poisoned, 240 * Math.Min(3, g.Count));
						break;

					case RuneType.Midas:
						target.AddBuff(BuffID.Midas, (int)(300 * g.Total));
						break;

					case RuneType.Quake:
						// 1.3.4.1: no eruption off a target that can't be hurt (the Golem's shielded body, say).
						if (target.dontTakeDamage || Depths.DepthsNPC.GolemShielded(target))
							break;
						// 1.3.5: one count per hit however many Quake runes there are (two used to erupt every 2nd hit);
						// a hit counts for its proc coefficient.
						lp.QuakeCounter += proc;
						if (lp.QuakeCounter >= 4f) {
							lp.QuakeCounter = 0f;
							Spawn(player, cls, target.Center, Vector2.Zero, ProjectileID.SolarWhipSwordExplosion, (int)(baseDmg * QuakeDamage(g)), 6f, 0f, 0.85f + Main.rand.NextFloat() * 1.15f);
						}
						break;
				}
			}
		}

		private static void ChainLightning(Player player, NPC origin, int jumps, int damage, DamageClass cls)
		{
			var hit = new HashSet<int> { origin.whoAmI };
			NPC from = origin;
			for (int j = 0; j < jumps; j++) {
				NPC next = null;
				float best = 22 * 16;
				foreach (NPC n in Main.ActiveNPCs) {
					if (hit.Contains(n.whoAmI) || n.friendly || n.dontTakeDamage || n.lifeMax <= 5)
						continue;
					float d = Vector2.Distance(n.Center, from.Center);
					if (d < best) {
						best = d;
						next = n;
					}
				}
				if (next == null)
					return;

				for (float t = 0; t <= 1f; t += 0.08f) {
					Dust d = Dust.NewDustPerfect(Vector2.Lerp(from.Center, next.Center, t) + Main.rand.NextVector2Circular(4, 4), DustID.Electric);
					d.noGravity = true;
					d.scale = 0.9f;
				}
				next.SimpleStrikeNPC(damage, Math.Sign(next.Center.X - from.Center.X), damageType: cls);
				hit.Add(next.whoAmI);
				from = next;
			}
		}
	}
}
