using System;
using Microsoft.Xna.Framework;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>1.4: what the Relics do (see Content/Items/Relics.cs). Runs on the wearer's own client.</summary>
	public static class RelicEffects
	{
		public const int PrismEvery = 10;
		public const int MarkStreakNeeded = 5;
		public const float MarkBonus = 0.15f;
		public const float HourglassRefund = 0.2f;
		public const float BatonRange = 12 * 16;

		/// <summary>Ashen Heart: when hurt, ignite nearby foes and throw fireballs at up to three of them (once a second).</summary>
		public static void OnHurt(Player player, LegacyPlayer lp)
		{
			if (!lp.AshenHeart || !lp.SynergyReady(10, 60))
				return;
			int dmg = Math.Max(12, (int)(player.GetWeaponDamage(player.HeldItem) * 0.6f));
			int thrown = 0;
			foreach (NPC n in Main.ActiveNPCs) {
				if (n.friendly || n.lifeMax <= 5 || n.dontTakeDamage || Vector2.Distance(n.Center, player.Center) > 12 * 16)
					continue;
				n.AddBuff(BuffID.OnFire, 240);
				if (thrown < 3) {
					thrown++;
					int i = Projectile.NewProjectile(player.GetSource_Misc("TerralayerRelic"), player.Center, Vector2.Normalize(n.Center - player.Center) * 9f, ProjectileID.BallofFire, dmg, 2f, player.whoAmI);
					if (i >= 0 && i < Main.maxProjectiles)
						Main.projectile[i].DamageType = DamageClass.Generic;
				}
			}
			for (int d = 0; d < 20; d++)
				Dust.NewDustPerfect(player.Center, DustID.Torch, Main.rand.NextVector2Circular(6, 6), Scale: 1.6f).noGravity = true;
		}

		/// <summary>Prism Lens: every 10th magic shot also fires a rainbow beam (half again the shot's damage).</summary>
		public static void OnShoot(Player player, Item weapon, Vector2 position, Vector2 velocity, int damage, float knockback)
		{
			var lp = player.GetModPlayer<LegacyPlayer>();
			if (!lp.PrismLens || !weapon.CountsAsClass(DamageClass.Magic))
				return;
			if (++lp.PrismCount < PrismEvery)
				return;
			lp.PrismCount = 0;
			Vector2 dir = velocity.LengthSquared() > 0.01f ? Vector2.Normalize(velocity) : player.DirectionTo(Main.MouseWorld);
			int i = Projectile.NewProjectile(player.GetSource_Misc("TerralayerRelic"), position, dir * 10f, ProjectileID.ShadowBeamFriendly, (int)(damage * 1.5f), knockback, player.whoAmI);
			if (i >= 0 && i < Main.maxProjectiles && Main.projectile[i].TryGetGlobalProjectile(out RelicProjectile rp)) {
				rp.Rainbow = true;
				Main.projectile[i].DamageType = DamageClass.Magic;
			}
		}

		/// <summary>Cracked Hourglass: an ability that cost charge gives a fifth of it back.</summary>
		public static void OnAbility(LegacyPlayer lp, float cost)
		{
			if (lp.CrackedHourglass && cost > 0)
				lp.Charge = Math.Min(LegacyPlayer.MaxCharge, lp.Charge + cost * HourglassRefund);
		}
	}

	/// <summary>1.4: relic effects carried by projectiles (the Prism Lens's beam) and on projectile hits.</summary>
	public class RelicProjectile : GlobalProjectile
	{
		public override bool InstancePerEntity => true;

		public bool Rainbow;

		public override void PostAI(Projectile projectile)
		{
			if (Rainbow && !Main.dedServ) {
				Dust d = Dust.NewDustPerfect(projectile.Center, DustID.RainbowMk2, Vector2.Zero, 0, Main.hslToRgb(Main.GlobalTimeWrappedHourly * 0.7f % 1f, 1f, 0.6f), 1.1f);
				d.noGravity = true;
			}
		}

		private static bool Ranged(Projectile p) => p.CountsAsClass(DamageClass.Ranged) && !p.minion && !p.sentry;

		public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
		{
			if (!TerralayerWorld.Active || projectile.owner != Main.myPlayer || !projectile.friendly || projectile.npcProj)
				return;
			var lp = Main.player[projectile.owner].GetModPlayer<LegacyPlayer>();
			// Hunter's Mark: from the 6th ranged hit in a row on one foe, +15%.
			if (lp.HuntersMark && Ranged(projectile) && lp.MarkTarget == target.whoAmI && lp.MarkStreak >= RelicEffects.MarkStreakNeeded)
				modifiers.SourceDamage *= 1f + RelicEffects.MarkBonus;
		}

		public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (!TerralayerWorld.Active || projectile.owner != Main.myPlayer || !projectile.friendly || projectile.npcProj)
				return;
			var lp = Main.player[projectile.owner].GetModPlayer<LegacyPlayer>();
			if (lp.HuntersMark && Ranged(projectile)) {
				if (lp.MarkTarget == target.whoAmI)
					lp.MarkStreak++;
				else {
					lp.MarkTarget = target.whoAmI;
					lp.MarkStreak = 1;
				}
				if (lp.MarkStreak == RelicEffects.MarkStreakNeeded)
					CombatText.NewText(target.Hitbox, new Color(255, 120, 90), Loc.T("Marked!"));
			}
			// Conductor's Baton: copy the whip's tags on the foe to every foe near it.
			if (lp.ConductorBaton && ProjectileID.Sets.IsAWhip[projectile.type]) {
				for (int b = 0; b < target.buffType.Length; b++) {
					int type = target.buffType[b];
					if (type <= 0 || target.buffTime[b] <= 0 || !BuffID.Sets.IsATagBuff[type])
						continue;
					foreach (NPC n in Main.ActiveNPCs)
						if (n.whoAmI != target.whoAmI && !n.friendly && n.lifeMax > 5 && Vector2.Distance(n.Center, target.Center) < RelicEffects.BatonRange)
							n.AddBuff(type, target.buffTime[b]);
				}
			}
		}
	}
}
