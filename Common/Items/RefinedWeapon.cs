using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terralayer.Common.World;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Microsoft.Xna.Framework;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Items
{
	public struct RuneSocket
	{
		public RuneType Type;
		public Rarity Rarity;
		/// <summary>1.4: lent by a Rune Charm relic, at <see cref="CharmPotency"/> of its potency. Never saved.</summary>
		public bool Charm;

		public const float CharmPotency = 0.5f;

		public RuneSocket(RuneType type, Rarity rarity, bool charm = false)
		{
			Type = type;
			Rarity = rarity;
			Charm = charm;
		}
	}

	/// <summary>
	/// Every weapon carries a refinement level, a rarity and rune sockets. Two copies of the same weapon merge into one
	/// with their levels added together. Only takes effect in Terralayer worlds.
	/// </summary>
	public class RefinedWeapon : GlobalItem
	{
		/// <summary>
		/// 1.3.5: max refinement is +10 (level 11; the game shows level - 1). It was +9. "Max refinement" requirements
		/// (the Legend Shrine and capstones to come) mean this.
		/// </summary>
		public const int MaxLevel = 11;

		public int Level = 1;
		/// <summary>The highest refinement this weapon has ever reached (its mastery).</summary>
		public int Peak = 1;
		/// <summary>Fusions banked toward the next level. Level N needs N fusions to reach N+1.</summary>
		public int Fusion;
		public Rarity Rarity = Rarity.Common;
		public List<RuneSocket> Runes = new();
		/// <summary>Bought from a shop: can't be fed into another weapon as merge material.</summary>
		public bool Bought;
		/// <summary>
		/// 1.3.3: a spare, handed out when the heir turned up with no weapon at all. It never fuses (either way) and can't
		/// be sold: when the heir's own copy turns up again, the spare is simply put away. (Dropping your weapon, taking
		/// the spare, then picking the weapon back up used to fuse the two, a free stack of refinement every time.)
		/// </summary>
		public bool Spare;

		/// <summary>1.3.3: the weapon an heir starts with (or retrains into). It can't be sold; merging and evolving keep the mark.</summary>
		public bool Starter;

		/// <summary>1.4: a Legendary capstone (crafted at the Smith). Its damage is scaled in Terralayer worlds; it has a Signature socket.</summary>
		public bool Capstone;
		/// <summary>1.4: the unique rune in a capstone's Signature socket.</summary>
		public UniqueRune Signature;

		/// <summary>Can this weapon go to a shop? Never a spare or a starter.</summary>
		public static bool CanSell(Item item) => Of(item) is not RefinedWeapon r || !r.Spare && !r.Starter;

		public override bool InstancePerEntity => true;

		public static bool IsWeapon(Item item) =>
			item.damage > 0 && item.maxStack == 1 && !item.accessory && item.useStyle != ItemUseStyleID.None &&
			item.ammo == AmmoID.None && !item.consumable && (item.pick == 0 && item.axe == 0 && item.hammer == 0 || Loot.IsLineWeapon(item.type) || Capstones.IsCapstoneType(item.type)) &&
			item.createTile < 0 && item.headSlot < 0 && item.bodySlot < 0 && item.legSlot < 0;

		public override bool AppliesToEntity(Item entity, bool lateInstantiation) => lateInstantiation && IsWeapon(entity);

		public override GlobalItem Clone(Item from, Item to)
		{
			var clone = (RefinedWeapon)base.Clone(from, to);
			clone.Runes = new List<RuneSocket>(Runes);
			return clone;
		}

		public int RuneSlots => RarityDefs.RuneSlots(Rarity);

		public float DamageMultiplier => (1f + RefineBonus(Level)) * (1f + RarityDefs.DamageBonus(Rarity));

		/// <summary>Diminishing returns: +6% per level to Lv4, +4% to Lv7, +2% from Lv8 on (max +38% at Lv11, i.e. +10).</summary>
		public static float RefineBonus(int level)
		{
			float b = 0f;
			for (int l = 2; l <= level; l++)
				b += l <= 4 ? 0.06f : l <= 7 ? 0.04f : 0.02f;
			return b;
		}

		/// <summary>Everything ever fused into this weapon, counting the levels themselves.</summary>
		public int TotalFusions => Level * (Level - 1) / 2 + Fusion;

		/// <summary>Adds fusions and levels up along the curve (Lv N -> N+1 costs N fusions).</summary>
		public void AddFusions(int n)
		{
			int total = TotalFusions + Math.Max(0, n);
			int level = 1;
			while (level < MaxLevel && (level + 1) * level / 2 <= total)
				level++;
			Level = level;
			Fusion = level >= MaxLevel ? 0 : total - level * (level - 1) / 2;
			Peak = Math.Max(Peak, Level);
		}

		/// <summary>
		/// 1.3.6, evolution rework: at the Smithy a weapon refined to +3 (Lv 4) evolves for certain, for floor materials,
		/// shards and gold (see <see cref="ForgeDefs.EvolveCost"/>). Evolving resets refinement to +0, every time.
		/// </summary>
		public const int SmithyEvolveLevel = 4;

		/// <summary>1.3.6: in the Depths, a merge can still offer an evolution by luck, but only from +5 (Lv 6).</summary>
		public const int DepthsEvolveLevel = 6;

		/// <summary>The Depths' requirement (kept for older callers).</summary>
		public static int EvolveLevelRequired(int stage) => DepthsEvolveLevel;

		/// <summary>
		/// Chance per merge in the Depths that an eligible weapon offers to evolve. 1.3.6: a quarter of the old odds
		/// (10%, 6.25%, 3.75%, 2% for stages 1-4).
		/// </summary>
		public static float EvolveChance(int stage) => (stage switch { 1 => 0.40f, 2 => 0.25f, 3 => 0.15f, _ => 0.08f }) / 4f;

		/// <summary>Can a merge in the Depths offer this weapon an evolution? (Refinement +5, and a next stage.)</summary>
		public bool EvolutionReady(Item item)
		{
			int stage = Loot.StageOf(item.type);
			return stage > 0 && Loot.EvolutionOf(item.type) > 0 && Level >= DepthsEvolveLevel;
		}

		/// <summary>Can the Smithy evolve it? (Refinement +3, and a next stage; the cost is checked apart.)</summary>
		public bool SmithyReady(Item item) => Loot.StageOf(item.type) > 0 && Loot.EvolutionOf(item.type) > 0 && Level >= SmithyEvolveLevel;

		/// <summary>Rough power score of a weapon.</summary>
		public float Score(Item item) => item.damage * DamageMultiplier * (1f + 0.15f * Runes.Count);

		public static RefinedWeapon Of(Item item) => item != null && !item.IsAir && item.TryGetGlobalItem(out RefinedWeapon r) ? r : null;

		public static Item Create(int type, Rarity rarity, int level = 1, IEnumerable<RuneSocket> runes = null)
		{
			var item = new Item(type);
			var r = Of(item);
			if (r != null) {
				r.Rarity = rarity;
				r.Level = Math.Clamp(level, 1, MaxLevel);
				r.Peak = r.Level;
				if (runes != null)
					r.Runes = runes.Take(r.RuneSlots).ToList();
				item.rare = RarityDefs.Vanilla(rarity);
			}
			return item;
		}

		/// <summary>Can <paramref name="other"/> be folded into <paramref name="target"/>? Shop-bought copies can't be material; spares never fuse.</summary>
		public static bool CanMerge(Item target, Item other)
		{
			var t = Of(target);
			var o = Of(other);
			return t != null && o != null && target.type == other.type && !o.Bought && !o.Spare && !t.Spare && t.Level < MaxLevel;
		}

		/// <summary>Folds <paramref name="other"/> into <paramref name="target"/>: +1 refinement, best rarity, spare runes carried over.</summary>
		public static void Merge(Item target, Item other)
		{
			var t = Of(target);
			var o = Of(other);
			if (t == null || o == null)
				return;

			// A plain found copy is one fusion; an already-refined copy brings everything invested in it.
			t.AddFusions(1 + o.TotalFusions);
			t.Peak = Math.Max(t.Peak, o.Peak);
			t.Starter |= o.Starter;
			t.Capstone |= o.Capstone;
			if (t.Signature == UniqueRune.None)
				t.Signature = o.Signature;
			if (o.Rarity > t.Rarity)
				t.Rarity = o.Rarity;
			foreach (RuneSocket rune in o.Runes) {
				if (t.Runes.Count >= t.RuneSlots)
					break;
				t.Runes.Add(rune);
			}
			target.rare = RarityDefs.Vanilla(t.Rarity);
		}

		/// <summary>
		/// The next stage of this weapon's line. Rarity, runes and mastery carry over, but refinement starts again
		/// at +0: that's the price of evolving, and it stops refinement and evolution stacking out of control.
		/// </summary>
		public static Item Evolve(Item from)
		{
			int next = Loot.EvolutionOf(from.type);
			var f = Of(from);
			if (next <= 0 || f == null)
				return null;
			Item evolved = Create(next, f.Rarity, 1, f.Runes);
			var e = Of(evolved);
			if (e != null) {
				e.Peak = f.Peak;
				e.Fusion = 0;
				e.Bought = f.Bought;
			}
			return evolved;
		}

		/// <summary>
		/// A copy of <paramref name="from"/> with a new modifier (prefix): the most valuable of three reforge rolls that
		/// differs from the current one. Refinement, rarity, runes and mastery carry over. Null if nothing rolled.
		/// </summary>
		public static Item Reforged(Item from, int rolls = 3)
		{
			var f = Of(from);
			if (f == null)
				return null;
			int best = 0;
			long bestValue = -1;
			for (int i = 0; i < rolls; i++) {
				var trial = new Item(from.type);
				if (!trial.Prefix(-2) || trial.prefix == from.prefix)
					continue;
				if (trial.value > bestValue) {
					bestValue = trial.value;
					best = trial.prefix;
				}
			}
			if (best <= 0)
				return null;
			var item = new Item(from.type);
			item.Prefix(best);
			var r = Of(item);
			if (r != null) {
				r.Rarity = f.Rarity;
				r.Level = f.Level;
				r.Peak = f.Peak;
				r.Fusion = f.Fusion;
				r.Bought = f.Bought;
				r.Spare = f.Spare;
				r.Starter = f.Starter;
				r.Capstone = f.Capstone;
				r.Signature = f.Signature;
				r.Runes = new List<RuneSocket>(f.Runes);
				item.rare = RarityDefs.Vanilla(f.Rarity);
			}
			return item;
		}

		/// <summary>1.4: does a rune of this class work on this weapon? (Summon runes need a summon weapon or a whip.)</summary>
		public static bool Fits(Item item, Attunement cls) => cls switch {
			Attunement.Melee => item.CountsAsClass(DamageClass.Melee),
			Attunement.Ranged => item.CountsAsClass(DamageClass.Ranged),
			Attunement.Magic => item.CountsAsClass(DamageClass.Magic),
			_ => item.CountsAsClass(DamageClass.Summon) || item.shoot > ProjectileID.None && ProjectileID.Sets.IsAWhip[item.shoot],
		};

		public bool TrySocket(RuneSocket rune)
		{
			if (Runes.Count >= RuneSlots)
				return false;
			Runes.Add(rune);
			return true;
		}

		// ------------------------------------------------------------------ stats

		public override void ModifyWeaponDamage(Item item, Player player, ref StatModifier damage)
		{
			if (TerralayerWorld.Active)
				damage *= DamageMultiplier * (Capstone ? Capstones.Scale(item.type) : 1f);
		}

		public override void ModifyWeaponCrit(Item item, Player player, ref float crit)
		{
			if (TerralayerWorld.Active)
				crit += (Level - 1) * 0.5f + RarityDefs.CritBonus(Rarity);
		}

		public override float UseSpeedMultiplier(Item item, Player player) => TerralayerWorld.Active ? 1f + Math.Min(0.08f, 0.01f * (Level - 1)) : 1f;

		public override void UpdateInventory(Item item, Player player)
		{
			item.rare = RarityDefs.Vanilla(Rarity);
			if (Spare || Starter)
				item.value = 0;
		}

		public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
		{
			if (!TerralayerWorld.Active)
				return;

			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null) {
				name.Text = $"{RarityDefs.Name(Rarity)} {name.Text}" + (Level > 1 ? $" +{Level - 1}" : "");
				name.OverrideColor = RarityDefs.Color(Rarity);
			}

			int bonus = (int)Math.Round((DamageMultiplier - 1f) * 100);
			tooltips.Add(new TooltipLine(Mod, "Refinement", Loc.T("Refinement Lv {0}/{1}  (+{2}% damage)  -  mastery peak Lv {3}", Level, MaxLevel, bonus, Math.Max(Peak, Level))) { OverrideColor = RarityDefs.Color(Rarity) });
			if (Level < MaxLevel)
				tooltips.Add(new TooltipLine(Mod, "Fusion", Loc.T("Next refinement: {0}/{1} fusions", Fusion, Level)) { OverrideColor = new Microsoft.Xna.Framework.Color(170, 190, 230) });
			int next = Loot.EvolutionOf(item.type);
			if (next > 0) {
				int stage = Loot.StageOf(item.type);
				var cost = ForgeDefs.EvolveCost(stage + 1);
				string smithy = Level >= SmithyEvolveLevel
					? Loc.T("at the Smithy now, for {0} {1}, {2} shards and {3}", cost.materials, Lang.GetItemNameValue(ForgeDefs.MaterialType(cost.materialTier)), cost.shards, Coins.FormatPlain(cost.gold))
					: Loc.T("at the Smithy from refinement +{0}", SmithyEvolveLevel - 1);
				string depths = Level >= DepthsEvolveLevel
					? Loc.T("{0:0.##}% chance per merge in the Depths", EvolveChance(stage) * 100)
					: Loc.T("by luck in the Depths from +{0}", DepthsEvolveLevel - 1);
				tooltips.Add(new TooltipLine(Mod, "Evolves", Loc.T("Can evolve into {0}: {1}; {2}. Refinement resets to +0", Lang.GetItemNameValue(next), smithy, depths)) { OverrideColor = new Microsoft.Xna.Framework.Color(200, 170, 255) });
			}
			if (Bought)
				tooltips.Add(new TooltipLine(Mod, "Bought", Loc.T("Shop-bought: can't be fused into another weapon")) { OverrideColor = new Microsoft.Xna.Framework.Color(170, 150, 150) });
			if (Spare)
				tooltips.Add(new TooltipLine(Mod, "Spare", Loc.T("Spare: put away when your own copy turns up. Can't be fused or sold.")) { OverrideColor = new Microsoft.Xna.Framework.Color(170, 150, 150) });
			else if (Starter)
				tooltips.Add(new TooltipLine(Mod, "Starter", Loc.T("Starter weapon: your heir's own. Can't be sold.")) { OverrideColor = new Microsoft.Xna.Framework.Color(170, 150, 150) });
			foreach (RuneSocket rune in Runes) {
				tooltips.Add(new TooltipLine(Mod, "Rune", Loc.T("  {0} Rune ({1}): {2}", RuneDefs.Get(rune.Type).Name, RarityDefs.Name(rune.Rarity), RuneDefs.Describe(rune))) { OverrideColor = RarityDefs.Color(rune.Rarity) });
				// 1.4: a class rune on another class's weapon does nothing.
				if (RuneDefs.ClassOf(rune.Type) is Attunement cls && !Fits(item, cls))
					tooltips.Add(new TooltipLine(Mod, "RuneIdle", Loc.T("    ({0}: no effect on this weapon)", RuneDefs.ClassName(cls))) { OverrideColor = new Microsoft.Xna.Framework.Color(170, 130, 130) });
			}
			// 1.4: the Rune Charm's rune, and the synergies the runes make.
			List<RuneSocket> active = Main.LocalPlayer?.GetModPlayer<Players.LegacyPlayer>().RunesFor(Runes) ?? Runes;
			if (active.Count > Runes.Count && active[^1].Charm)
				tooltips.Add(new TooltipLine(Mod, "CharmRune", Loc.T("  + {0} Rune from your Rune Charm (half potency)", RuneDefs.Get(active[^1].Type).Name)) { OverrideColor = RuneDefs.Get(active[^1].Type).Color });
			foreach (string syn in RuneEffects.Synergies(active))
				tooltips.Add(new TooltipLine(Mod, "Synergy", Loc.T("  Synergy: {0}", syn)) { OverrideColor = new Microsoft.Xna.Framework.Color(255, 200, 120) });
			// 1.3.5: duplicates stack. Show what each stack does as a whole.
			foreach (RuneGroup g in RuneGroup.Of(Runes))
				if (g.Count > 1)
					tooltips.Add(new TooltipLine(Mod, "RuneStack", Loc.T("  {0} {1} runes together: {2}", g.Count, RuneDefs.Get(g.Type).Name, RuneDefs.Describe(g))) { OverrideColor = RuneDefs.Get(g.Type).Color });
			for (int i = Runes.Count; i < RuneSlots; i++)
				tooltips.Add(new TooltipLine(Mod, "EmptySocket", Loc.T("  Empty rune socket")) { OverrideColor = new Microsoft.Xna.Framework.Color(140, 140, 150) });
			if (Capstone) {
				tooltips.Add(Signature == UniqueRune.None
					? new TooltipLine(Mod, "Signature", Loc.T("  Empty Signature socket (unique runes only: right-click one to set it)")) { OverrideColor = new Microsoft.Xna.Framework.Color(200, 170, 110) }
					: new TooltipLine(Mod, "Signature", Loc.T("  Signature: {0}: {1}", UniqueRuneDefs.Name(Signature), UniqueRuneDefs.Summary(Signature))) { OverrideColor = UniqueRuneDefs.Color(Signature) });
				tooltips.Add(new TooltipLine(Mod, "Capstone", Loc.T("Legendary capstone: damage scaled to {0}% in Terralayer worlds", (int)Math.Round(100 * Capstones.Scale(item.type)))) { OverrideColor = new Microsoft.Xna.Framework.Color(255, 175, 40) });
			}
			tooltips.Add(new TooltipLine(Mod, "MergeHint", Loc.T("Pick up a found copy to merge it (+1 refinement)")) { OverrideColor = new Microsoft.Xna.Framework.Color(150, 150, 170) });
		}

		// ------------------------------------------------------------------ runes

		/// <summary>1.4: the runes this weapon fights with in <paramref name="player"/>'s hands (its own plus a Rune Charm's).</summary>
		public List<RuneSocket> ActiveRunes(Player player) => player.GetModPlayer<Players.LegacyPlayer>().RunesFor(Runes);

		public override bool? UseItem(Item item, Player player)
		{
			if (TerralayerWorld.Active && player.whoAmI == Main.myPlayer && ActiveRunes(player) is { Count: > 0 } runes)
				RuneEffects.OnUse(player, item, runes);
			return null;
		}

		public override bool Shoot(Item item, Player player, EntitySource_ItemUse_WithAmmo source, Microsoft.Xna.Framework.Vector2 position, Microsoft.Xna.Framework.Vector2 velocity, int type, int damage, float knockback)
		{
			if (TerralayerWorld.Active && player.whoAmI == Main.myPlayer && ActiveRunes(player) is { Count: > 0 } runes)
				RuneEffects.OnShoot(player, item, runes, source, position, velocity, type, damage, knockback);
			if (TerralayerWorld.Active && player.whoAmI == Main.myPlayer)
				RelicEffects.OnShoot(player, item, position, velocity, damage, knockback); // 1.4: Prism Lens
			return true;
		}

		public override void ModifyHitNPC(Item item, Player player, NPC target, ref NPC.HitModifiers modifiers)
		{
			if (TerralayerWorld.Active && player.whoAmI == Main.myPlayer && ActiveRunes(player) is { Count: > 0 } runes)
				RuneEffects.ModifyHit(player, target, runes, ref modifiers, new RuneHit { Proc = 1f, Class = item.DamageType, From = player.Center });
		}

		public override void OnHitNPC(Item item, Player player, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (TerralayerWorld.Active && player.whoAmI == Main.myPlayer && (ActiveRunes(player) is { Count: > 0 } || Signature != UniqueRune.None))
				RuneEffects.OnHit(player, target, damageDone, player.GetWeaponDamage(item), ActiveRunes(player),
					new RuneHit { Proc = RuneEffects.UseProc(player, item, swing: true), Class = item.DamageType, From = player.Center, Signature = Signature });
		}

		/// <summary>1.4, Cleave: melee swings grow.</summary>
		public override void ModifyItemScale(Item item, Player player, ref float scale)
		{
			if (TerralayerWorld.Active && item.CountsAsClass(DamageClass.Melee) && item.useStyle == ItemUseStyleID.Swing && !item.noMelee
				&& RuneEffects.GroupOf(ActiveRunes(player), RuneType.Cleave) is RuneGroup g)
				scale *= 1f + RuneEffects.CleaveScale(g);
		}

		// ------------------------------------------------------------------ persistence

		public override void SaveData(Item item, TagCompound tag)
		{
			tag["level"] = Level;
			tag["peak"] = Peak;
			tag["fusion"] = Fusion;
			tag["bought"] = Bought;
			if (Spare)
				tag["spare"] = true;
			if (Starter)
				tag["starter"] = true;
			tag["rarity"] = (byte)Rarity;
			tag["runes"] = Runes.Select(r => (int)r.Type * 16 + (int)r.Rarity).ToList();
			if (Capstone)
				tag["capstone"] = true;
			if (Signature != UniqueRune.None)
				tag["signature"] = (byte)Signature;
		}

		public override void LoadData(Item item, TagCompound tag)
		{
			Level = Math.Clamp(tag.GetInt("level"), 1, MaxLevel);
			Peak = Math.Max(Level, tag.GetInt("peak"));
			Fusion = Math.Clamp(tag.GetInt("fusion"), 0, Level);
			Bought = tag.GetBool("bought");
			Spare = tag.ContainsKey("spare");
			Starter = tag.ContainsKey("starter");
			Rarity = (Rarity)tag.GetByte("rarity");
			Runes = tag.GetList<int>("runes").Select(v => new RuneSocket((RuneType)(v / 16), (Rarity)(v % 16))).Where(r => r.Type < RuneType.Count).ToList();
			Capstone = tag.ContainsKey("capstone");
			Signature = (UniqueRune)Math.Min(tag.GetByte("signature"), (byte)(UniqueRune.Count - 1));
		}

		public override void NetSend(Item item, BinaryWriter writer)
		{
			writer.Write((byte)Level);
			writer.Write((byte)Peak);
			writer.Write((byte)Fusion);
			writer.Write(Bought);
			writer.Write(Spare);
			writer.Write(Starter);
			writer.Write((byte)Rarity);
			writer.Write((byte)Runes.Count);
			foreach (RuneSocket r in Runes) {
				writer.Write((byte)r.Type);
				writer.Write((byte)r.Rarity);
			}
			writer.Write(Capstone);
			writer.Write((byte)Signature);
		}

		public override void NetReceive(Item item, BinaryReader reader)
		{
			Level = reader.ReadByte();
			Peak = reader.ReadByte();
			Fusion = reader.ReadByte();
			Bought = reader.ReadBoolean();
			Spare = reader.ReadBoolean();
			Starter = reader.ReadBoolean();
			Rarity = (Rarity)reader.ReadByte();
			int n = reader.ReadByte();
			Runes = new List<RuneSocket>();
			for (int i = 0; i < n; i++)
				Runes.Add(new RuneSocket((RuneType)reader.ReadByte(), (Rarity)reader.ReadByte()));
			Capstone = reader.ReadBoolean();
			Signature = (UniqueRune)reader.ReadByte();
		}
	}

	/// <summary>Carries a weapon's runes onto the projectiles it fires (and the minions it summons).</summary>
	public class RuneProjectile : GlobalProjectile
	{
		public override bool InstancePerEntity => true;

		public List<RuneSocket> Runes;
		public int WeaponDamage;
		/// <summary>1.3.5: the proc coefficient of this projectile's hits (see <see cref="RuneHit"/>).</summary>
		public float Proc = 1f;
		/// <summary>1.3.5: the weapon's damage class, which the rune effects this projectile triggers deal.</summary>
		public DamageClass WeaponClass;

		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			if (!TerralayerWorld.Active)
				return;

			if (source is EntitySource_ItemUse use) {
				var r = RefinedWeapon.Of(use.Item);
				List<RuneSocket> runes = r == null ? null : use.Entity is Player holder ? r.ActiveRunes(holder) : r.Runes;
				if (r != null)
					Signature = r.Signature;
				if (runes != null && (runes.Count > 0 || Signature != UniqueRune.None)) {
					Runes = new List<RuneSocket>(runes);
					WeaponDamage = projectile.damage;
					WeaponClass = use.Item.DamageType;
					Proc = projectile.minion || projectile.sentry ? RuneEffects.MinionProc
						: use.Entity is Player owner ? RuneEffects.UseProc(owner, use.Item, swing: false) : 1f;
					// 1.4, Sentinel: sentries proc as often as a split shot.
					if (projectile.sentry && RuneEffects.Has(Runes, RuneType.Sentinel))
						Proc = RuneEffects.SplitProc;
					// 1.4, Piercing: fired shots pierce more foes (each foe once, so a slow shot can't hit one twice).
					if (use.Item.CountsAsClass(DamageClass.Ranged) && !projectile.minion && !projectile.sentry && projectile.penetrate > 0 && RuneEffects.GroupOf(Runes, RuneType.Piercing) is RuneGroup pg
						&& RuneEffects.Splittable(use.Item, projectile.type)) {
						projectile.penetrate += RuneEffects.ExtraPierce(pg);
						projectile.maxPenetrate = projectile.penetrate;
						if (!projectile.usesLocalNPCImmunity && !projectile.usesIDStaticNPCImmunity) {
							projectile.usesLocalNPCImmunity = true;
							projectile.localNPCHitCooldown = -1;
						}
					}
					if (use.Item.CountsAsClass(DamageClass.Ranged) && RuneEffects.GroupOf(Runes, RuneType.Ricochet) is RuneGroup rg && RuneEffects.Splittable(use.Item, projectile.type))
						Bounces = RuneEffects.RicochetBounces(rg);
					bool ranged = use.Item.CountsAsClass(DamageClass.Ranged);
					Tint = (byte)(!ranged ? 0 : RuneEffects.Has(Runes, RuneType.Ichor) ? 1 : RuneEffects.Has(Runes, RuneType.Cursed) ? 2 : 0);
				}
			}
			else if (source is EntitySource_Parent parent && parent.Entity is Projectile p && p.TryGetGlobalProjectile(out RuneProjectile pr) && pr.Runes != null) {
				// What a projectile spawns (a minion's shots, a held bow's arrows) hits as its parent does.
				Runes = pr.Runes;
				Signature = pr.Signature;
				WeaponDamage = pr.WeaponDamage;
				WeaponClass = pr.WeaponClass;
				Proc = pr.Proc;
			}
		}

		/// <summary>
		/// 1.3.5: a Splitting shot or sword beam just spawned from the weapon's own source (so it carries the weapon's
		/// runes): it counts as an extra shot. Its rune effects still scale from the full shot's damage.
		/// </summary>
		public static void MarkExtra(int index, int shotDamage, DamageClass cls)
		{
			if (index < 0 || index >= Main.maxProjectiles || !Main.projectile[index].TryGetGlobalProjectile(out RuneProjectile pr))
				return;
			pr.Proc = Math.Min(pr.Proc, RuneEffects.SplitProc);
			pr.WeaponDamage = shotDamage;
			pr.WeaponClass ??= cls;
		}

		/// <summary>1.4: the weapon's Signature rune.</summary>
		public UniqueRune Signature;
		/// <summary>1.4, Ricochet: bounces left (fired shots only).</summary>
		public int Bounces;
		/// <summary>1.4: the shot's trail tint (1 Ichor, 2 Cursed): ammo runes tint the shot rather than swap it.</summary>
		public byte Tint;
		/// <summary>1.4 synergy, Hive + Venom: a rune bee that envenoms.</summary>
		public bool VenomBee;
		/// <summary>1.4, Sentinel: banked extra sentry updates.</summary>
		private float haste;
		private bool hasting;

		private bool IsMinionHit(Projectile p) => p.minion || p.sentry || ProjectileID.Sets.MinionShot[p.type] || ProjectileID.Sets.SentryShot[p.type];

		private RuneHit HitOf(Projectile projectile, NPC target, bool spend)
		{
			bool minion = IsMinionHit(projectile);
			var hit = new RuneHit {
				Proc = Proc,
				Class = WeaponClass ?? projectile.DamageType,
				From = projectile.Center,
				Minion = minion,
				Whip = ProjectileID.Sets.IsAWhip[projectile.type],
				Signature = Signature,
			};
			// 1.4, Tagmaster: the first minion hits on a marked foe proc for sure.
			if (minion && spend)
				hit.Sure = Main.player[projectile.owner].GetModPlayer<Players.LegacyPlayer>().TakeTagmaster(target);
			return hit;
		}

		public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
		{
			if (Runes != null && projectile.owner == Main.myPlayer)
				RuneEffects.ModifyHit(Main.player[projectile.owner], target, Runes, ref modifiers, HitOf(projectile, target, spend: false));
		}

		public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (projectile.owner != Main.myPlayer)
				return;
			if (VenomBee)
				target.AddBuff(BuffID.Venom, 180);
			if (Runes == null)
				return;
			RuneEffects.OnHit(Main.player[projectile.owner], target, damageDone, Math.Max(WeaponDamage, projectile.damage), Runes, HitOf(projectile, target, spend: true));
			// 1.4, Ricochet: turn toward the nearest other foe instead of stopping (each bounce keeps 75% damage).
			if (Bounces > 0 && projectile.penetrate is 1 or > 1) {
				NPC next = null;
				float best = 30 * 16;
				foreach (NPC n in Main.ActiveNPCs) {
					if (n.whoAmI == target.whoAmI || n.friendly || n.dontTakeDamage || n.lifeMax <= 5 || !n.CanBeChasedBy(projectile))
						continue;
					float d = Vector2.Distance(n.Center, projectile.Center);
					if (d < best && Collision.CanHitLine(projectile.Center, 1, 1, n.Center, 1, 1)) {
						best = d;
						next = n;
					}
				}
				if (next != null) {
					Bounces--;
					float speed = Math.Max(8f, projectile.velocity.Length());
					projectile.velocity = Vector2.Normalize(next.Center - projectile.Center) * speed;
					projectile.penetrate++;
					projectile.damage = Math.Max(1, (int)(projectile.damage * RuneEffects.RicochetKeep));
					projectile.netUpdate = true;
				}
			}
		}

		public override void PostAI(Projectile projectile)
		{
			if (Runes == null)
				return;
			if (Tint > 0 && Main.rand.NextBool(3) && !Main.dedServ) {
				Dust d = Dust.NewDustDirect(projectile.position, projectile.width, projectile.height, Tint == 1 ? DustID.Ichor : DustID.CursedTorch, 0f, 0f, 100, default, 0.9f);
				d.noGravity = true;
				d.velocity *= 0.3f;
			}
			// 1.4, Sentinel: a sentry runs its AI again now and then (its timers, so it fires faster). Not movement:
			// that happens outside AI.
			if (projectile.sentry && !hasting && RuneEffects.GroupOf(Runes, RuneType.Sentinel) is RuneGroup g) {
				haste += RuneEffects.SentinelHaste(g);
				if (haste >= 1f) {
					haste -= 1f;
					hasting = true;
					projectile.AI();
					hasting = false;
				}
			}
		}
	}
}
