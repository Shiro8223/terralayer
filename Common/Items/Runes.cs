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
using Terralayer.Common.Heirs;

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
		// 1.4: class runes (see RuneDefs.ClassOf). Append only: saved runes are stored by number.
		Ichor,
		Cursed,
		Ricochet,
		Piercing,
		Riposte,
		Cleave,
		Echo,
		Overflow,
		PackTactics,
		Tagmaster,
		Sentinel,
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
			// 1.4: class runes.
			new(Loc.N("Ichor"), Loc.N("Shots may splash foes with Ichor"), new Color(255, 220, 60)),
			new(Loc.N("Cursed"), Loc.N("Shots may set foes alight with Cursed Inferno"), new Color(150, 255, 60)),
			new(Loc.N("Ricochet"), Loc.N("Shots bounce to a nearby foe"), new Color(255, 180, 120)),
			new(Loc.N("Piercing"), Loc.N("Shots pierce more foes"), new Color(200, 230, 255)),
			new(Loc.N("Riposte"), Loc.N("Hits right after you are hurt deal bonus damage"), new Color(255, 120, 120)),
			new(Loc.N("Cleave"), Loc.N("Swings hit in a wider arc"), new Color(255, 90, 60)),
			new(Loc.N("Echo"), Loc.N("Casts may repeat at half damage"), new Color(170, 140, 255)),
			new(Loc.N("Overflow"), Loc.N("Kills refund mana"), new Color(90, 160, 255)),
			new(Loc.N("Pack Tactics"), Loc.N("Minions hit harder for each minion you have out"), new Color(190, 150, 110)),
			new(Loc.N("Tagmaster"), Loc.N("Whip tags make your minions' next hits proc runes for sure"), new Color(240, 120, 220)),
			new(Loc.N("Sentinel"), Loc.N("Sentries fire faster and proc runes more often"), new Color(120, 230, 200)),
		};

		/// <summary>
		/// 1.4: the class a rune is about (null: it works for every class). Class runes do nothing on other weapons:
		/// Ricochet needs shots, Riposte and Cleave a melee weapon, Echo and Overflow a magic one, the summon runes
		/// minions, sentries or whips.
		/// </summary>
		public static Attunement? ClassOf(RuneType t) => t switch {
			RuneType.Ichor or RuneType.Cursed or RuneType.Ricochet or RuneType.Piercing => Attunement.Ranged,
			RuneType.Riposte or RuneType.Cleave => Attunement.Melee,
			RuneType.Echo or RuneType.Overflow => Attunement.Magic,
			RuneType.PackTactics or RuneType.Tagmaster or RuneType.Sentinel => Attunement.Summon,
			_ => null
		};

		public static string ClassName(Attunement a) => a switch {
			Attunement.Melee => Loc.T("Melee rune"),
			Attunement.Ranged => Loc.T("Ranged rune"),
			Attunement.Magic => Loc.T("Magic rune"),
			_ => Loc.T("Summon rune")
		};

		/// <summary>
		/// 1.4: a random rune type. Half the time (when the heir is known) from the general runes plus the heir's own
		/// class runes, so class runes for other classes turn up less; otherwise any type.
		/// </summary>
		public static RuneType RollType(Random rng, HeirClass? favored = null)
		{
			if (favored.HasValue && rng.NextDouble() < 0.5) {
				Attunement mine = Loot.RollAttunement(favored.Value, rng);
				var pool = Enumerable.Range(0, (int)RuneType.Count).Select(i => (RuneType)i)
					.Where(t => ClassOf(t) is not Attunement a || a == mine).ToArray();
				return pool[rng.Next(pool.Length)];
			}
			return (RuneType)rng.Next((int)RuneType.Count);
		}

		/// <summary>The runes from before 1.4, which work on any weapon (a new heir's starting rune is one of these).</summary>
		public const int GeneralCount = (int)RuneType.Ichor;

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
				RuneType.Ichor => Loc.T("{0}% chance a hit applies Ichor (lower defense)", Pct(RuneEffects.IchorChance(g))),
				RuneType.Cursed => Loc.T("{0}% chance a hit applies Cursed Inferno", Pct(RuneEffects.IchorChance(g))),
				RuneType.Ricochet => Loc.T("Shots bounce to {0} more foe(s) ({1}% damage per bounce)", RuneEffects.RicochetBounces(g), (int)(100 * RuneEffects.RicochetKeep)),
				RuneType.Piercing => Loc.T("Shots pierce {0} more foe(s)", RuneEffects.ExtraPierce(g)),
				RuneType.Riposte => Loc.T("+{0}% damage for {1}s after you are hurt", (int)(100 * RuneEffects.RiposteBonus(g)), RuneEffects.RiposteTicks / 60),
				RuneType.Cleave => Loc.T("+{0}% swing size", (int)(100 * RuneEffects.CleaveScale(g))),
				RuneType.Echo => Loc.T("{0}% chance a cast repeats at 50% damage", Pct(RuneEffects.EchoChance(g))),
				RuneType.Overflow => Loc.T("Kills refund {0}% of the spell's mana cost (at least {1} mana)", (int)(100 * RuneEffects.OverflowShare(g)), RuneEffects.OverflowMin),
				RuneType.PackTactics => Loc.T("Minions deal +{0:0.#}% damage per minion slot in use (up to +{1}%)", 100 * RuneEffects.PackPerSlot(g), (int)(100 * RuneEffects.PackCap)),
				RuneType.Tagmaster => Loc.T("A whip hit makes your minions' next {0} hit(s) on that foe proc runes for sure", RuneEffects.TagCharges(g)),
				RuneType.Sentinel => Loc.T("Sentries act {0}% faster; their hits proc runes as often as a split shot", (int)(100 * RuneEffects.SentinelHaste(g))),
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
				groups.Add(new RuneGroup(r.Type, mine.Select(x => RarityDefs.Potency(x.Rarity) * (x.Charm ? RuneSocket.CharmPotency : 1f)).ToArray(),
					mine.Sum(x => x.Charm ? 1 : Shots(x.Rarity))));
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
		/// <summary>1.4: a whip's hit (Tagmaster marks the foe).</summary>
		public bool Whip;
		/// <summary>1.4: Tagmaster's sure proc: every chance roll of this hit succeeds (cooldowns still apply).</summary>
		public bool Sure;
		/// <summary>1.4: the weapon's Signature rune (capstones only).</summary>
		public UniqueRune Signature;

		public bool Roll(float chance) => Sure || Main.rand.NextFloat() < chance * Proc;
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

		// 1.4: class runes.
		public static float IchorChance(RuneGroup g) => g.Combined(p => Math.Min(0.6f, 0.15f * p));
		public const float RicochetKeep = 0.75f;
		public static int RicochetBounces(RuneGroup g) => Math.Min(4, Math.Max(1, (int)(g.Total * 0.75f + 0.5f)));
		public static int ExtraPierce(RuneGroup g) => Math.Min(6, Math.Max(1, (int)(g.Total + 0.25f)));
		public const int RiposteTicks = 120;
		public static float RiposteBonus(RuneGroup g) => Math.Min(1f, 0.2f * g.Total);
		public static float CleaveScale(RuneGroup g) => Math.Min(0.6f, 0.12f * g.Total);
		public static float EchoChance(RuneGroup g) => g.Combined(p => Math.Min(0.5f, 0.12f * p));
		public const int OverflowMin = 5;
		public static float OverflowShare(RuneGroup g) => Math.Min(4f, 1f * g.Total);
		public const float PackCap = 0.6f;
		public static float PackPerSlot(RuneGroup g) => 0.025f * g.Total;
		public static int TagCharges(RuneGroup g) => Math.Min(5, Math.Max(1, (int)g.Total));
		public static float SentinelHaste(RuneGroup g) => Math.Min(0.6f, 0.1f * g.Total);
		public const int EchoDelay = 12;

		// 1.4: synergies (hand-picked pairs on one weapon). Midas + Fortune lives in the loot code and stays unlisted.
		public static bool ThermalShock(List<RuneSocket> runes) => Has(runes, RuneType.Ember) && Has(runes, RuneType.Frost);
		public static bool VenomBees(List<RuneSocket> runes) => Has(runes, RuneType.Hive) && Has(runes, RuneType.Venom);
		public static bool FrozenArcs(List<RuneSocket> runes) => Has(runes, RuneType.Storm) && Has(runes, RuneType.Frost);
		public static bool Has(List<RuneSocket> runes, RuneType t) => runes != null && runes.Exists(r => r.Type == t);
		public static RuneGroup GroupOf(List<RuneSocket> runes, RuneType t) => runes == null ? null : RuneGroup.Of(runes).Find(g => g.Type == t);

		/// <summary>The synergies these runes make, for tooltips.</summary>
		public static IEnumerable<string> Synergies(List<RuneSocket> runes)
		{
			if (ThermalShock(runes))
				yield return Loc.T("Thermal Shock (Ember + Frost): a burning, frostburnt foe takes a burst of bonus damage");
			if (VenomBees(runes))
				yield return Loc.T("Hive + Venom: bees inflict Venom");
			if (FrozenArcs(runes))
				yield return Loc.T("Storm + Frost: lightning leaps further between frostburnt foes");
			if (Has(runes, RuneType.Splitting) && runes.Exists(r => r.Type != RuneType.Splitting))
				yield return Loc.T("Splitting: split shots carry the other runes at half the proc chance");
		}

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
			// 1.4: Echo repeats the cast a moment later.
			TryEcho(player, weapon, runes, position - player.Center, velocity, type, damage, knockback);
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
						if (hit.Roll(EmberChance(g)) && lp.RuneReady(RuneType.Ember, 15))
							Spawn(player, cls, target.Center, Main.rand.NextVector2Circular(4, 4), ProjectileID.BallofFire, (int)(baseDmg * 0.5f * g.Best), 1f);
						break;

					case RuneType.Frost:
						target.AddBuff(g.Best >= 1.7f ? BuffID.Frostburn2 : BuffID.Frostburn, 180);
						Depths.MasterGuardian.FrostTouch(target); // 1.4 secret: the Eye's fire turns blue
						if (!target.boss)
							target.velocity *= 0.85f;
						if (hit.Roll(FrostChance(g)) && lp.RuneReady(RuneType.Frost, 15))
							Spawn(player, cls, target.Center, dir * 10f, ProjectileID.FrostBoltSword, (int)(baseDmg * 0.5f * g.Best), 1f);
						break;

					case RuneType.Storm:
						if (hit.Roll(StormChance(g)) && lp.RuneReady(RuneType.Storm, 10))
							ChainLightning(player, target, StormJumps(g), (int)(baseDmg * 0.5f * g.Best), cls, FrozenArcs(runes));
						break;

					case RuneType.Vampiric:
						if (lp.RuneReady(RuneType.Vampiric, 20)) {
							int heal = Math.Clamp((int)(damageDone * VampiricShare(g) * proc), 1, 6 + (int)(2 * g.Total));
							player.Heal(heal);
						}
						break;

					case RuneType.Starfall:
						if (hit.Roll(StarfallChance(g)) && lp.RuneReady(RuneType.Starfall, 20)) {
							Vector2 from = target.Center + new Vector2(Main.rand.Next(-120, 121), -600);
							Spawn(player, cls, from, Vector2.Normalize(target.Center - from) * 16f, ProjectileID.Starfury, (int)(baseDmg * 0.7f * g.Best), 2f);
						}
						break;

					case RuneType.Hive:
						if (hit.Roll(HiveChance(g)) && lp.RuneReady(RuneType.Hive, 20)) {
							int count = 1 + Main.rand.Next(1 + Math.Min(6, (int)g.Total));
							bool venom = VenomBees(runes);
							for (int i = 0; i < count; i++) {
								int bee = Spawn(player, cls, target.Center, Main.rand.NextVector2Circular(3, 3), g.Best >= 2.2f ? ProjectileID.GiantBee : ProjectileID.Bee, (int)(baseDmg * 0.3f * g.Best), 0f);
								// 1.4 synergy: Hive + Venom bees inflict Venom.
								if (venom && bee >= 0 && bee < Main.maxProjectiles && Main.projectile[bee].TryGetGlobalProjectile(out RuneProjectile rp))
									rp.VenomBee = true;
							}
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

					// ---- 1.4: class runes
					case RuneType.Ichor:
						if (cls.CountsAsClass(DamageClass.Ranged) && hit.Roll(IchorChance(g)))
							target.AddBuff(BuffID.Ichor, 300);
						break;

					case RuneType.Cursed:
						if (cls.CountsAsClass(DamageClass.Ranged) && hit.Roll(IchorChance(g)))
							target.AddBuff(BuffID.CursedInferno, 240);
						break;

					case RuneType.Overflow:
						// Kills refund mana: a share of the held spell's cost, at least a few points, at most 40% of max mana.
						if (target.life <= 0 && cls.CountsAsClass(DamageClass.Magic) && lp.RuneReady(RuneType.Overflow, 6)) {
							int cost = Math.Max(0, player.HeldItem?.mana ?? 0);
							int back = Math.Min((int)(player.statManaMax2 * 0.4f), Math.Max(OverflowMin, (int)(cost * OverflowShare(g))));
							if (back > 0 && player.statMana < player.statManaMax2) {
								player.statMana = Math.Min(player.statManaMax2, player.statMana + back);
								player.ManaEffect(back);
							}
						}
						break;

					case RuneType.Tagmaster:
						// A whip carrying Tagmaster marks the foe: the minions' next hits on it proc for sure.
						if (hit.Whip) {
							lp.TagmasterTarget = target.whoAmI;
							lp.TagmasterCharges = TagCharges(g);
						}
						break;
				}
			}

			// 1.4, Bluefire (a Signature rune): blue flame burns and frostburns at once.
			bool bluefire = hit.Signature == UniqueRune.Bluefire;
			if (bluefire) {
				target.AddBuff(BuffID.OnFire3, 240);
				target.AddBuff(BuffID.Frostburn2, 240);
				for (int i = 0; i < 4; i++)
					Dust.NewDustDirect(target.position, target.width, target.height, DustID.BlueTorch, 0f, -2f, 100, default, 1.5f).noGravity = true;
			}

			// 1.4 synergy: Thermal Shock. A foe both burning and frostburnt takes a burst, once a second at most.
			if ((ThermalShock(runes) || bluefire) && Burning(target) && Frostburnt(target) && lp.SynergyReady(0, 60)) {
				float pot = bluefire ? RarityDefs.Potency(Rarity.Legendary) : (GroupOf(runes, RuneType.Ember).Best + GroupOf(runes, RuneType.Frost).Best) / 2f;
				target.SimpleStrikeNPC(Math.Max(1, (int)(baseDmg * 0.6f * pot)), Math.Sign(target.Center.X - player.Center.X), damageType: cls);
				for (int i = 0; i < 18; i++) {
					Dust d = Dust.NewDustPerfect(target.Center, i % 2 == 0 ? DustID.Torch : DustID.IceTorch, Main.rand.NextVector2Circular(5, 5), Scale: 1.4f);
					d.noGravity = true;
				}
			}
		}

		public static bool Burning(NPC n) => n.HasBuff(BuffID.OnFire) || n.HasBuff(BuffID.OnFire3);
		public static bool Frostburnt(NPC n) => n.HasBuff(BuffID.Frostburn) || n.HasBuff(BuffID.Frostburn2);

		/// <summary>
		/// 1.4: runes that change a hit's damage before it lands: Riposte (after you are hurt, melee), Pack Tactics
		/// (minion hits, per minion slot in use).
		/// </summary>
		public static void ModifyHit(Player player, NPC target, List<RuneSocket> runes, ref NPC.HitModifiers modifiers, RuneHit hit)
		{
			if (runes == null || runes.Count == 0 || target.friendly)
				return;
			var lp = player.GetModPlayer<LegacyPlayer>();
			foreach (RuneGroup g in RuneGroup.Of(runes)) {
				switch (g.Type) {
					case RuneType.Riposte:
						if (!hit.Minion && (hit.Class ?? DamageClass.Generic).CountsAsClass(DamageClass.Melee) && Main.GameUpdateCount < lp.RiposteUntil)
							modifiers.SourceDamage *= 1f + RiposteBonus(g);
						break;
					case RuneType.PackTactics:
						if (hit.Minion)
							modifiers.SourceDamage *= 1f + Math.Min(PackCap, PackPerSlot(g) * Math.Max(1f, player.slotsMinions));
						break;
				}
			}
		}

		/// <summary>1.4, Echo: a magic shot may repeat a moment later at half damage (from the player, aimed as the first was).</summary>
		public static void TryEcho(Player player, Item weapon, List<RuneSocket> runes, Vector2 offset, Vector2 velocity, int type, int damage, float knockback)
		{
			RuneGroup g = GroupOf(runes, RuneType.Echo);
			if (g == null || !weapon.CountsAsClass(DamageClass.Magic) || !Splittable(weapon, type) || Main.rand.NextFloat() >= EchoChance(g) * UseProc(player, weapon, false))
				return;
			player.GetModPlayer<LegacyPlayer>().QueueEcho(weapon, offset, velocity, type, Math.Max(1, damage / 2), knockback);
		}

		private static void ChainLightning(Player player, NPC origin, int jumps, int damage, DamageClass cls, bool frozenArcs = false)
		{
			var hit = new HashSet<int> { origin.whoAmI };
			NPC from = origin;
			for (int j = 0; j < jumps; j++) {
				NPC next = null;
				// 1.4 synergy, Storm + Frost: from a frostburnt foe, lightning reaches 60% further to another one.
				const float best = 22 * 16;
				float reach = frozenArcs && Frostburnt(from) ? 35 * 16 : best;
				foreach (NPC n in Main.ActiveNPCs) {
					if (hit.Contains(n.whoAmI) || n.friendly || n.dontTakeDamage || n.lifeMax <= 5)
						continue;
					float d = Vector2.Distance(n.Center, from.Center);
					float limit = reach > best && Frostburnt(n) ? reach : best;
					if (d < limit && (next == null || d < Vector2.Distance(next.Center, from.Center)))
						next = n;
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
