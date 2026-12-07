using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Items
{
	public enum SetKind : byte
	{
		None,
		/// <summary>Two pieces of one class and an unattuned third: the 2-piece bonus alone.</summary>
		Two,
		Pure,
		Hybrid,
		Prism
	}

	/// <summary>
	/// 1.3.6, The Forge: what an heir's three armour pieces add up to. Each attuned piece gives its class damage; then the
	/// set's attunements make a Pure set (3 of one class), a Hybrid (2 + 1, with a Resonance for the pair) or a Prism
	/// (3 different). A set matching the heir's class (their affinity) is 25% stronger. Weight bonuses go per piece and
	/// for a full set of one weight. Also: the new armour runes' stats (ammo saving, melee size), matched runes, and the
	/// Wardrobe (looks this heir has unlocked; crafted pieces wear one).
	/// </summary>
	public class ArmourSets : ModPlayer
	{
		// ---- worked out every frame
		public SetKind Set;
		public Attunement Main1, Off;
		public bool Affinity;
		public ArmourWeight FullWeight;
		public float AmmoSave;
		public float MeleeScale;
		public bool DebuffWard;
		/// <summary>The armour runes on all three pieces (active sockets only), for matched runes.</summary>
		public readonly List<ArmorRuneType> Matched = new();

		/// <summary>Affinity makes a set bonus 25% stronger.</summary>
		public float Mult => Affinity ? 1.25f : 1f;

		// ---- set effects that build up in a fight
		public int Guard;
		private int guardTimer;
		private int shotCounter;
		private float skirmishBonus;
		private int skirmishTimer;
		private int spellbladeTicks;
		private int warlordTarget = -1;
		private int warlordTicks;
		private int procCooldown;

		/// <summary>The looks this heir has unlocked (vanilla armour item types). Reset with each heir.</summary>
		public HashSet<int> Wardrobe = new();

		public override void ResetEffects()
		{
			Set = SetKind.None;
			Affinity = false;
			FullWeight = ArmourWeight.None;
			AmmoSave = 0f;
			MeleeScale = 0f;
			DebuffWard = false;
			Matched.Clear();
		}

		public static bool Active => TerralayerWorld.Active;

		/// <summary>What one piece of a weight adds, for tooltips.</summary>
		public static string DescribeWeightPiece(ArmourWeight w) => w switch {
			ArmourWeight.Light => Loc.T("Light: +4% damage of its attuned class, +3% movement speed. Full set: +5% crit, faster dash recovery"),
			ArmourWeight.Medium => Loc.T("Medium: +5% ability charge rate. Full set: +1 armour-rune socket on the chest"),
			ArmourWeight.Heavy => Loc.T("Heavy: -3% movement speed. Full set: knockback immunity"),
			_ => ""
		};

		/// <summary>The set an heir's class is at home in (see the affinity table in the design doc).</summary>
		public static (SetKind kind, Attunement a, Attunement b) AffinityOf(HeirClass c) => c switch {
			HeirClass.Knight or HeirClass.Shadowblade or HeirClass.Berserker or HeirClass.Spelunker => (SetKind.Pure, Attunement.Melee, Attunement.Melee),
			HeirClass.Ranger => (SetKind.Pure, Attunement.Ranged, Attunement.Ranged),
			HeirClass.Arcanist => (SetKind.Pure, Attunement.Magic, Attunement.Magic),
			HeirClass.Beastcaller => (SetKind.Pure, Attunement.Summon, Attunement.Summon),
			HeirClass.Riftwalker => (SetKind.Hybrid, Attunement.Ranged, Attunement.Magic),
			HeirClass.Corsair => (SetKind.Hybrid, Attunement.Melee, Attunement.Ranged),
			HeirClass.Fishron => (SetKind.None, Attunement.Melee, Attunement.Melee), // any set with a Tide piece in it
			_ => (SetKind.Prism, Attunement.Melee, Attunement.Melee) // Chronomancer and the other secret classes
		};

		public static string AffinityName(HeirClass c)
		{
			var (kind, a, b) = AffinityOf(c);
			return kind switch {
				SetKind.Pure => Loc.T("Pure {0}", AttunementDefs.Name(a)),
				SetKind.Hybrid => ResonanceName(a, b),
				SetKind.Prism => Loc.T("Prism"),
				_ => Loc.T("any set with a Tide piece")
			};
		}

		public static string ResonanceName(Attunement a, Attunement b)
		{
			int key = 1 << (int)a | 1 << (int)b;
			return key switch {
				0b0011 => Loc.T("Skirmisher"),
				0b0101 => Loc.T("Spellblade"),
				0b1001 => Loc.T("Warlord"),
				0b0110 => Loc.T("Arcane Archer"),
				0b1010 => Loc.T("Huntmaster"),
				0b1100 => Loc.T("Conjurer"),
				_ => ""
			};
		}

		private static bool Pair(Attunement a, Attunement b, Attunement x, Attunement y) => a == x && b == y || a == y && b == x;

		public bool Resonance(Attunement x, Attunement y) => Set == SetKind.Hybrid && Pair(Main1, Off, x, y);

		public override void PostUpdateEquips()
		{
			if (!Active)
				return;
			var lp = Player.GetModPlayer<LegacyPlayer>();
			var pieces = new RunedArmor[3];
			for (int i = 0; i < 3; i++)
				pieces[i] = RunedArmor.Of(Player.armor[i]);

			// Weight: per piece, and the full set.
			int light = 0, medium = 0, heavy = 0;
			foreach (RunedArmor r in pieces) {
				if (r == null)
					continue;
				if (r.Weight == ArmourWeight.Light) light++;
				else if (r.Weight == ArmourWeight.Medium) medium++;
				else if (r.Weight == ArmourWeight.Heavy) heavy++;
			}
			FullWeight = light == 3 ? ArmourWeight.Light : medium == 3 ? ArmourWeight.Medium : heavy == 3 ? ArmourWeight.Heavy : ArmourWeight.None;
			Player.moveSpeed += 0.03f * light - 0.03f * heavy;
			lp.ArmourChargeBonus += 0.05f * medium;
			if (FullWeight == ArmourWeight.Light) {
				Player.GetCritChance(DamageClass.Generic) += 5f;
				if (Player.dashDelay > 0 && Main.GameUpdateCount % 2 == 0)
					Player.dashDelay--; // dash cooldowns run 50% faster
			}
			else if (FullWeight == ArmourWeight.Heavy)
				Player.noKnockback = true;

			// Attunement: count the classes. Tide pieces join the class most of the others share.
			var counts = new int[(int)Attunement.Count];
			int tide = 0, attuned = 0;
			foreach (RunedArmor r in pieces) {
				if (r == null || !r.Attuned)
					continue;
				attuned++;
				if (r.Sigil == SigilKind.Tide)
					tide++;
				else
					counts[(int)r.Sigil]++;
			}
			var aff = AffinityOf(lp.Class);
			Attunement tideJoins = TideClass(counts, aff.a, lp.Class);
			counts[(int)tideJoins] += tide;

			// Per piece: its class damage, and Light pieces' +4% to it.
			foreach (RunedArmor r in pieces) {
				if (r == null || !r.Attuned)
					continue;
				Attunement cls = r.Class ?? tideJoins;
				float dmg = SigilDefs.PieceDamage(r.SigilRarity) + (r.Weight == ArmourWeight.Light ? 0.04f : 0f);
				Player.GetDamage(SigilDefs.DamageOf(cls)) += dmg;
			}

			// The set.
			int distinct = counts.Count(c => c > 0);
			int top = counts.Max();
			Main1 = (Attunement)Array.IndexOf(counts, top);
			if (attuned == 3 && top == 3)
				Set = SetKind.Pure;
			else if (attuned == 3 && top == 2) {
				Set = SetKind.Hybrid;
				Off = (Attunement)Array.FindIndex(counts, c => c == 1);
			}
			else if (attuned == 3 && distinct == 3)
				Set = SetKind.Prism;
			else if (top == 2)
				Set = SetKind.Two;

			Affinity = Set != SetKind.None && (lp.Class == HeirClass.Fishron ? tide > 0 : aff.kind switch {
				SetKind.Pure => Set == SetKind.Pure && Main1 == aff.a,
				SetKind.Hybrid => Set == SetKind.Hybrid && Pair(Main1, Off, aff.a, aff.b),
				SetKind.Prism => Set == SetKind.Prism,
				_ => false
			});

			float m = Mult;
			switch (Set) {
				case SetKind.Two:
				case SetKind.Hybrid:
					Player.GetDamage(SigilDefs.DamageOf(Main1)) += 0.05f * m;
					break;
				case SetKind.Prism:
					Player.GetDamage(DamageClass.Generic) += 0.04f * m;
					break;
				case SetKind.Pure:
					switch (Main1) {
						case Attunement.Melee:
							Player.endurance += Guard * 0.02f * m;
							break;
						case Attunement.Magic:
							if (Player.statMana >= Player.statManaMax2 * 0.8f)
								Player.GetDamage(DamageClass.Magic) += 0.08f * m;
							break;
						case Attunement.Summon:
							Player.maxMinions += 1;
							if (Affinity)
								Player.GetDamage(DamageClass.Summon) += 0.05f; // the slot can't be a quarter bigger
							break;
					}
					break;
			}
			if (Resonance(Attunement.Melee, Attunement.Magic) && spellbladeTicks > 0)
				Player.GetDamage(DamageClass.Magic) += 0.15f * m;

			// Matched runes: one type on all three pieces.
			var perPiece = new List<HashSet<ArmorRuneType>>();
			for (int i = 0; i < 3; i++) {
				if (pieces[i] == null)
					break;
				int cap = pieces[i].Capacity(Player.armor[i], Player);
				perPiece.Add(pieces[i].Runes.Take(cap).Select(s => s.Type).ToHashSet());
			}
			if (perPiece.Count == 3)
				foreach (ArmorRuneType t in perPiece[0].Where(t => perPiece[1].Contains(t) && perPiece[2].Contains(t))) {
					Matched.Add(t);
					ArmorRuneDefs.ApplyMatched(Player, t);
				}
		}

		/// <summary>The class Tide pieces join: the one most of the other pieces share (ties: the heir's own, then the first).</summary>
		private static Attunement TideClass(int[] counts, Attunement heirs, HeirClass c)
		{
			int top = counts.Max();
			if (top == 0) {
				// All Tide (or Tide alone): the heir's main damage class.
				var options = Loot.AttunementsOf(c);
				return options.OrderByDescending(o => o.weight).First().cls;
			}
			if (counts[(int)heirs] == top)
				return heirs;
			return (Attunement)Array.IndexOf(counts, top);
		}

		public override void PostUpdate()
		{
			if (guardTimer > 0 && --guardTimer == 0)
				Guard = Math.Max(0, Guard - 1);
			if (Guard > 0 && guardTimer == 0)
				guardTimer = 60; // after 4s without a hit, a stack falls away every second
			if (skirmishTimer > 0 && --skirmishTimer == 0)
				skirmishBonus = 0f;
			if (spellbladeTicks > 0)
				spellbladeTicks--;
			if (warlordTicks > 0 && --warlordTicks == 0)
				warlordTarget = -1;
			if (procCooldown > 0)
				procCooldown--;
			if (DebuffWard && Main.GameUpdateCount % 4 == 0)
				for (int i = 0; i < Player.buffType.Length; i++)
					if (Player.buffType[i] > 0 && Player.buffTime[i] > 1 && Main.debuff[Player.buffType[i]] && !BuffID.Sets.NurseCannotRemoveDebuff[Player.buffType[i]])
						Player.buffTime[i]--;

			// Looks: whatever vanilla armour this heir carries or wears is unlocked in the Wardrobe.
			if (Player.whoAmI == Main.myPlayer && Active && Main.GameUpdateCount % 60 == 0) {
				for (int i = 0; i < 3; i++)
					Unlock(Player.armor[i]);
				for (int i = 0; i < 50; i++)
					Unlock(Player.inventory[i]);
			}
		}

		/// <summary>Adds a vanilla armour piece's look to the Wardrobe. True if it was new.</summary>
		public bool Unlock(Item item)
		{
			if (item == null || item.IsAir || item.ModItem != null || !RunedArmor.IsArmor(item))
				return false;
			return Wardrobe.Add(item.type);
		}

		public bool Unlock(int type) => type > 0 && type < ItemID.Count && Wardrobe.Add(type);

		/// <summary>The looks for one slot: what this heir has unlocked.</summary>
		public List<int> LooksFor(ArmourSlot slot) => Wardrobe.Where(t => ContentSamples.ItemsByType.TryGetValue(t, out Item i) && (slot switch {
			ArmourSlot.Head => i.headSlot >= 0,
			ArmourSlot.Body => i.bodySlot >= 0,
			_ => i.legSlot >= 0
		})).OrderBy(t => t).ToList();

		/// <summary>Sets a guardian unlocks in the Wardrobe when it falls (looks for the classes vanilla armour leaves out).</summary>
		public static int[] GuardianLooks(int npcType) => npcType switch {
			NPCID.KingSlime => new int[] { ItemID.GladiatorHelmet, ItemID.GladiatorBreastplate, ItemID.GladiatorLeggings },
			NPCID.EyeofCthulhu => new int[] { ItemID.MeteorHelmet, ItemID.MeteorSuit, ItemID.MeteorLeggings },
			NPCID.QueenBee => new int[] { ItemID.BeeHeadgear, ItemID.BeeBreastplate, ItemID.BeeGreaves },
			NPCID.Deerclops => new int[] { ItemID.FossilHelm, ItemID.FossilShirt, ItemID.FossilPants },
			NPCID.SkeletronHead => new int[] { ItemID.SpiderMask, ItemID.SpiderBreastplate, ItemID.SpiderGreaves },
			NPCID.WallofFlesh => new int[] { ItemID.ObsidianHelm, ItemID.ObsidianShirt, ItemID.ObsidianPants },
			NPCID.TheDestroyer or NPCID.SkeletronPrime or NPCID.Retinazer or NPCID.Spazmatism or NPCID.QueenSlimeBoss or NPCID.HallowBoss
				=> new int[] { ItemID.HallowedHelmet, ItemID.HallowedPlateMail, ItemID.HallowedGreaves },
			NPCID.Plantera => new int[] { ItemID.ChlorophyteMask, ItemID.ChlorophytePlateMail, ItemID.ChlorophyteGreaves },
			NPCID.Golem => new int[] { ItemID.BeetleHelmet, ItemID.BeetleShell, ItemID.BeetleLeggings },
			_ => Array.Empty<int>()
		};

		public void OnGuardianSlain(int npcType)
		{
			int[] looks = GuardianLooks(npcType);
			if (looks.Length > 0 && looks.Count(Unlock) > 0 && Player.whoAmI == Main.myPlayer)
				Main.NewText(Loc.T("New looks in your Wardrobe: {0}", string.Join(", ", looks.Select(Lang.GetItemNameValue))), new Color(220, 200, 255));
		}

		// ------------------------------------------------------------------ looks

		public override void FrameEffects()
		{
			if (!Active)
				return;
			for (int i = 0; i < 3; i++) {
				Item piece = Player.armor[i];
				if (!RunedArmor.IsCrafted(piece) || RunedArmor.Of(piece) is not RunedArmor r || r.Look <= 0)
					continue;
				// Vanity on top still wins.
				Item vanity = Player.armor[10 + i];
				if (vanity != null && !vanity.IsAir)
					continue;
				if (!ContentSamples.ItemsByType.TryGetValue(r.Look, out Item look))
					continue;
				switch (i) {
					case 0 when look.headSlot >= 0: Player.head = look.headSlot; break;
					case 1 when look.bodySlot >= 0: Player.body = look.bodySlot; break;
					case 2 when look.legSlot >= 0: Player.legs = look.legSlot; break;
				}
			}
		}

		// ------------------------------------------------------------------ set effects in a fight

		public override bool CanConsumeAmmo(Item weapon, Item ammo) => !(Active && AmmoSave > 0f && Main.rand.NextFloat() < Math.Min(0.6f, AmmoSave));

		public override void ModifyShootStats(Item item, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
		{
			if (!Active || !item.CountsAsClass(DamageClass.Ranged))
				return;
			if (skirmishBonus > 0f) {
				damage = (int)(damage * (1f + skirmishBonus));
				skirmishBonus = 0f;
				skirmishTimer = 0;
			}
			if (Set == SetKind.Pure && Main1 == Attunement.Ranged && ++shotCounter >= 6) {
				shotCounter = 0;
				damage = (int)(damage * (1f + 0.5f * Mult));
				ArmourShot.EmpowerNext = Player.whoAmI;
			}
		}

		private static bool IsMinionHit(Projectile p) => p.minion || p.sentry || ProjectileID.Sets.MinionShot[p.type] || ProjectileID.Sets.SentryShot[p.type];

		public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
		{
			if (!Active || !IsMinionHit(proj))
				return;
			if (Resonance(Attunement.Melee, Attunement.Summon) && target.whoAmI == warlordTarget)
				modifiers.SourceDamage *= 1f + 0.10f * Mult;
			if (Resonance(Attunement.Magic, Attunement.Summon) && target.TryGetGlobalNPC(out ArmourMarks marks) && marks.MarkedBy(Player.whoAmI))
				modifiers.SourceDamage *= 1f + 0.15f * Mult;
		}

		public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) => OnAnyHit(target, item.DamageType, damageDone, null);

		public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone) => OnAnyHit(target, proj.DamageType, damageDone, proj);

		private void OnAnyHit(NPC target, DamageClass cls, int damageDone, Projectile proj)
		{
			if (!Active || Player.whoAmI != Main.myPlayer || target.friendly || target.lifeMax <= 5 || cls == null)
				return;
			bool whip = proj != null && ProjectileID.Sets.IsAWhip[proj.type];
			bool minion = proj != null && IsMinionHit(proj);
			Attunement a = AttunementDefs.Of(cls);
			bool melee = a == Attunement.Melee && !whip && !minion;
			float m = Mult;
			DamageClass procClass = SigilDefs.DamageOf(Main1);

			if (melee && Set == SetKind.Pure && Main1 == Attunement.Melee) {
				Guard = Math.Min(5, Guard + 1);
				guardTimer = 240;
			}
			if (a == Attunement.Magic && Set == SetKind.Pure && Main1 == Attunement.Magic && target.life <= 0)
				Player.statMana = Math.Min(Player.statManaMax2, Player.statMana + (int)(Player.statManaMax2 * 0.15f * m));
			if (proj != null && proj.TryGetGlobalProjectile(out ArmourShot shot) && shot.Empowered)
				ArmourShot.ApplyRuneDebuffs(Player, target);
			if (whip && Set == SetKind.Pure && Main1 == Attunement.Summon)
				ArmourShot.ExtendTags(target, 1f + 0.5f * m);

			if (Set != SetKind.Hybrid)
				return;
			if (melee && Resonance(Attunement.Melee, Attunement.Ranged)) {
				skirmishBonus = 0.25f * m;
				skirmishTimer = 180;
			}
			if (melee && Resonance(Attunement.Melee, Attunement.Magic)) {
				spellbladeTicks = 120;
				if (procCooldown <= 0) {
					procCooldown = 10;
					int mana = (int)(4 * m);
					Player.statMana = Math.Min(Player.statManaMax2, Player.statMana + mana);
					Player.ManaEffect(mana);
				}
			}
			if (melee && Resonance(Attunement.Melee, Attunement.Summon)) {
				warlordTarget = target.whoAmI;
				warlordTicks = 300;
				Player.MinionAttackTargetNPC = target.whoAmI;
			}
			if (a == Attunement.Ranged && !minion && Resonance(Attunement.Ranged, Attunement.Magic) && procCooldown <= 0 && Main.rand.NextFloat() < 0.10f * m) {
				procCooldown = 20;
				Vector2 from = Player.Center;
				int i = Projectile.NewProjectile(Player.GetSource_Misc("TerralayerResonance"), from, Vector2.Normalize(target.Center - from) * 8f, ProjectileID.SpectreWrath,
					Math.Max(1, damageDone / 2), 0f, Player.whoAmI, target.whoAmI);
				if (i >= 0 && i < Main.maxProjectiles)
					Main.projectile[i].DamageType = procClass;
			}
			if (whip && Resonance(Attunement.Ranged, Attunement.Summon) && procCooldown <= 0 && Main.rand.NextFloat() < 0.15f * m) {
				procCooldown = 30;
				for (int k = 0; k < 3; k++) {
					Vector2 from = target.Center + new Vector2(Main.rand.Next(-80, 81), -520);
					int i = Projectile.NewProjectile(Player.GetSource_Misc("TerralayerResonance"), from, Vector2.Normalize(target.Center - from) * 14f, ProjectileID.WoodenArrowFriendly,
						Math.Max(1, (int)(damageDone * 0.6f)), 1f, Player.whoAmI);
					if (i >= 0 && i < Main.maxProjectiles) {
						Main.projectile[i].DamageType = procClass;
						Main.projectile[i].tileCollide = false;
						Main.projectile[i].timeLeft = 60;
					}
				}
			}
			if (a == Attunement.Magic && Resonance(Attunement.Magic, Attunement.Summon) && target.TryGetGlobalNPC(out ArmourMarks marks))
				marks.Mark(Player.whoAmI, 300);
		}

		// ------------------------------------------------------------------ saving (the Wardrobe)

		public override void SaveData(TagCompound tag)
		{
			if (Wardrobe.Count > 0)
				tag["wardrobe"] = Wardrobe.Select(t => ItemID.Search.GetName(t)).ToList();
		}

		public override void LoadData(TagCompound tag)
		{
			Wardrobe = new HashSet<int>();
			foreach (string name in tag.GetList<string>("wardrobe"))
				if (ItemID.Search.TryGetId(name, out int id))
					Wardrobe.Add(id);
		}
	}

	/// <summary>Conjurer marks (Magic + Summon): which players' spells marked this foe, and until when.</summary>
	public class ArmourMarks : GlobalNPC
	{
		public override bool InstancePerEntity => true;

		private readonly uint[] until = new uint[Main.maxPlayers + 1];

		public void Mark(int player, int ticks) => until[player] = Main.GameUpdateCount + (uint)ticks;

		public bool MarkedBy(int player) => until[player] > Main.GameUpdateCount;

		public override void DrawEffects(NPC npc, ref Color drawColor)
		{
			if (MarkedBy(Main.myPlayer) && Main.rand.NextBool(6)) {
				Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.PurpleTorch);
				d.noGravity = true;
				d.velocity *= 0.3f;
			}
		}
	}

	/// <summary>The Ranged Pure set's empowered shot (every 6th), and whip tags lasting longer for the Summon Pure set.</summary>
	public class ArmourShot : GlobalProjectile
	{
		public override bool InstancePerEntity => true;

		public bool Empowered;

		/// <summary>The player whose next fired projectile is empowered (set in ModifyShootStats), or -1.</summary>
		public static int EmpowerNext = -1;

		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			if (EmpowerNext >= 0 && source is EntitySource_ItemUse_WithAmmo use && use.Player?.whoAmI == EmpowerNext && projectile.owner == EmpowerNext) {
				Empowered = true;
				EmpowerNext = -1;
			}
		}

		public override void AI(Projectile projectile)
		{
			if (Empowered && Main.rand.NextBool(2)) {
				Dust d = Dust.NewDustPerfect(projectile.Center, DustID.GoldFlame, Vector2.Zero);
				d.noGravity = true;
				d.scale = 1.1f;
			}
		}

		/// <summary>The empowered shot: the weapon's elemental rune debuffs (Ember, Frost, Venom, Midas), or poison without one.</summary>
		public static void ApplyRuneDebuffs(Player player, NPC target)
		{
			var w = RefinedWeapon.Of(player.HeldItem);
			bool any = false;
			if (w != null)
				foreach (RuneSocket r in w.Runes) {
					int buff = r.Type switch {
						RuneType.Ember => BuffID.OnFire3,
						RuneType.Frost => BuffID.Frostburn2,
						RuneType.Venom => BuffID.Venom,
						RuneType.Midas => BuffID.Midas,
						_ => 0
					};
					if (buff > 0) {
						target.AddBuff(buff, 300);
						any = true;
					}
				}
			if (!any)
				target.AddBuff(BuffID.Poisoned, 300);
		}

		/// <summary>Whip tags on <paramref name="target"/> last <paramref name="mult"/> times as long (once per fresh tag).</summary>
		public static void ExtendTags(NPC target, float mult)
		{
			for (int i = 0; i < target.buffType.Length; i++) {
				int b = target.buffType[i];
				// The whip has just re-applied its tag (vanilla's are 4s): from here it lasts longer.
				if (b > 0 && BuffID.Sets.IsATagBuff[b] && target.buffTime[i] <= 240)
					target.buffTime[i] = (int)(240 * mult);
			}
		}
	}

	/// <summary>The Edge armour rune: bigger melee weapons.</summary>
	public class ArmourScale : GlobalItem
	{
		public override void ModifyItemScale(Item item, Player player, ref float scale)
		{
			if (TerralayerWorld.Active && item.CountsAsClass(DamageClass.Melee) && player.TryGetModPlayer(out ArmourSets sets) && sets.MeleeScale > 0f)
				scale *= 1f + sets.MeleeScale;
		}
	}

	/// <summary>Found armour unlocks its look for the heir who picks it up.</summary>
	public class ArmourPickup : GlobalItem
	{
		public override bool OnPickup(Item item, Player player)
		{
			if (TerralayerWorld.Active && player.whoAmI == Main.myPlayer && player.GetModPlayer<ArmourSets>().Unlock(item))
				CombatText.NewText(player.Hitbox, new Color(220, 200, 255), Loc.T("New look: {0}", item.Name));
			return true;
		}
	}
}
