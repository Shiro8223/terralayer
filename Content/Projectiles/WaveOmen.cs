using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.UI;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.Projectiles
{
	/// <summary>
	/// An ambush's tell: a blue summoning aura where each second-wave enemy is about to appear. Purely visual (no
	/// damage); the room spawns the enemy on this exact spot when the omen runs out. A projectile so it syncs to every
	/// client by itself. ai[0] = the enemy's height in pixels (the aura fits the body), ai[1] = 1 for the champion.
	/// </summary>
	public class WaveOmen : ModProjectile
	{
		/// <summary>How long the aura shows before the enemy arrives (ticks).</summary>
		public const int Duration = 120;

		public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

		public override void SetDefaults()
		{
			Projectile.width = 16;
			Projectile.height = 16;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.damage = 0;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = Duration;
			Projectile.hide = false;
		}

		public override bool? CanDamage() => false;
		public override bool? CanCutTiles() => false;

		private float Progress => 1f - Projectile.timeLeft / (float)Duration;
		private bool Champion => Projectile.ai[1] >= 1f;
		private float BodyHeight => Math.Max(24f, Projectile.ai[0]);

		public override void AI()
		{
			Projectile.velocity = Vector2.Zero;
			float t = Progress;
			Color light = Champion ? new Color(150, 110, 255) : new Color(80, 170, 255);
			Lighting.AddLight(Projectile.Center, light.ToVector3() * (0.4f + 0.8f * t));
			if (Main.dedServ)
				return;

			// Motes drawn up into the spot, faster as the arrival nears.
			float h = BodyHeight;
			if (Main.rand.NextFloat() < 0.35f + 0.6f * t) {
				Vector2 from = Projectile.Center + new Vector2(Main.rand.NextFloat(-1f, 1f) * h * 0.9f, h * 0.5f + Main.rand.NextFloat(0, 10));
				var d = Dust.NewDustPerfect(from, DustID.BlueFairy, new Vector2(0, -Main.rand.NextFloat(1f, 2.5f + 3f * t)), 0, default, 0.9f + 0.4f * t);
				d.noGravity = true;
			}
			if (Champion && Main.rand.NextBool(3)) {
				var d = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(h * 0.6f, h * 0.6f), DustID.PurpleTorch, Vector2.Zero, 0, default, 1.3f);
				d.noGravity = true;
			}
		}

		public override void OnKill(int timeLeft)
		{
			if (Main.dedServ)
				return;
			// The burst as the enemy steps through.
			for (int i = 0; i < 24; i++) {
				var d = Dust.NewDustPerfect(Projectile.Center, DustID.BlueFairy, Main.rand.NextVector2Circular(4f, 4f), 0, default, 1.3f);
				d.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			float t = Progress;
			float h = BodyHeight * (Champion ? 1.15f : 1f);
			Vector2 c = Projectile.Center - Main.screenPosition;
			Texture2D glow = GenTextures.Glow;
			float pulse = 0.75f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * (6f + 10f * t));
			float fadeIn = MathHelper.Clamp(t * 4f, 0f, 1f);
			Color outer = (Champion ? new Color(140, 90, 255, 0) : new Color(60, 140, 255, 0)) * (0.55f * fadeIn * pulse);
			Color inner = new Color(170, 225, 255, 0) * ((0.25f + 0.6f * t) * fadeIn);

			// A tall aura the size of what's coming, a bright core that swells, and a ring on the floor.
			float w = h * 0.9f + 24f;
			Main.EntitySpriteDraw(glow, c, null, outer, 0f, glow.Size() / 2f, new Vector2(w, h * 1.5f + 30f) / glow.Width, SpriteEffects.None, 0);
			Main.EntitySpriteDraw(glow, c, null, inner, 0f, glow.Size() / 2f, new Vector2(w * 0.45f, h * (0.5f + 0.7f * t)) / glow.Width, SpriteEffects.None, 0);
			Vector2 floor = c + new Vector2(0, h * 0.5f);
			Main.EntitySpriteDraw(glow, floor, null, outer * 1.2f, 0f, glow.Size() / 2f, new Vector2(w * (1.3f - 0.3f * t), 14f) / glow.Width, SpriteEffects.None, 0);
			return false;
		}
	}
}
