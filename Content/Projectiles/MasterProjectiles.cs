using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.UI;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.Projectiles
{
	// =====================================================================================================
	// 1.4, Trials: the guardians' Master attacks. All hostile, all spawned by the server (or a single-player game)
	// from MasterGuardian; clients simulate them like any vanilla hostile shot.
	// =====================================================================================================

	/// <summary>A flamethrower jet (the Eye of Cthulhu's breath, Plantera's cursed flame). ai[0]: 0 fire, 1 blue fire, 2 cursed flame, 3 sparks.</summary>
	public class MasterFlame : ModProjectile
	{
		public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

		public override void SetDefaults()
		{
			Projectile.width = 14;
			Projectile.height = 14;
			Projectile.hostile = true;
			Projectile.penetrate = -1;
			Projectile.extraUpdates = 2;
			Projectile.timeLeft = 75;
			Projectile.alpha = 255;
			Projectile.ignoreWater = true;
		}

		public static int DustOf(float kind) => kind switch { 1f => DustID.IceTorch, 2f => DustID.CursedTorch, 3f => DustID.Electric, _ => DustID.Torch };

		public override void AI()
		{
			Projectile.velocity *= 0.985f;
			if (Main.dedServ || Projectile.timeLeft % 2 != 0)
				return;
			int dust = Projectile.ai[0] == 1f ? DustID.BlueTorch : DustOf(Projectile.ai[0]);
			Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, dust, Projectile.velocity.X * 0.3f, Projectile.velocity.Y * 0.3f, 100, default, 2.2f - Projectile.timeLeft * 0.006f);
			d.noGravity = true;
		}

		public override bool OnTileCollide(Vector2 oldVelocity) => true;

		public override void OnHitPlayer(Player target, Player.HurtInfo info)
		{
			switch ((int)Projectile.ai[0]) {
				case 1: target.AddBuff(BuffID.Frostburn, 180); break;
				case 2: target.AddBuff(BuffID.CursedInferno, 150); break;
				case 3: target.AddBuff(BuffID.Electrified, 120); break;
				default: target.AddBuff(BuffID.OnFire, 180); break;
			}
		}

		public override bool PreDraw(ref Color lightColor) => false;
	}

	/// <summary>Fire falling from the ceiling (the Wall of Flesh's arena), arcing under gravity.</summary>
	public class MasterFireball : ModProjectile
	{
		public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

		public override void SetDefaults()
		{
			Projectile.width = 18;
			Projectile.height = 18;
			Projectile.hostile = true;
			Projectile.timeLeft = 300;
			Projectile.ignoreWater = true;
		}

		public override void AI()
		{
			// No tile collision for the first moments, so it can drop out of the ceiling.
			Projectile.tileCollide = Projectile.timeLeft < 280;
			Projectile.velocity.Y = Math.Min(11f, Projectile.velocity.Y + 0.12f);
			Projectile.rotation += 0.2f;
			Lighting.AddLight(Projectile.Center, 0.9f, 0.4f, 0.1f);
			if (!Main.dedServ && Main.rand.NextBool(2)) {
				Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Torch, 0f, -1f, 100, default, 1.6f);
				d.noGravity = true;
			}
		}

		public override void OnKill(int timeLeft)
		{
			SoundEngine.PlaySound(SoundID.Item20 with { Volume = 0.5f }, Projectile.Center);
			if (!Main.dedServ)
				for (int i = 0; i < 12; i++)
					Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Torch, 0f, 0f, 100, default, 1.8f).velocity *= 2.5f;
		}

		public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.OnFire, 180);

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D glow = GenTextures.Glow;
			Vector2 at = Projectile.Center - Main.screenPosition;
			Main.EntitySpriteDraw(glow, at, null, new Color(255, 120, 30, 0) * 0.9f, 0f, glow.Size() / 2f, 0.7f, SpriteEffects.None);
			Main.EntitySpriteDraw(glow, at, null, new Color(255, 230, 160, 0), 0f, glow.Size() / 2f, 0.32f, SpriteEffects.None);
			return false;
		}
	}

	/// <summary>
	/// An icicle dropping from the ceiling (Deerclops's ice rain). It hangs and shivers for ai[0] ticks first (the
	/// warning), then falls. With a sideways velocity it's thrown instead, and falls at once.
	/// </summary>
	public class MasterIcicle : ModProjectile
	{
		public override string Texture => "Terralayer/Assets/Master/Icicle";

		public override void SetDefaults()
		{
			Projectile.width = 10;
			Projectile.height = 24;
			Projectile.hostile = true;
			Projectile.timeLeft = 300;
			Projectile.ignoreWater = true;
			Projectile.tileCollide = false;
		}

		public override void AI()
		{
			if (Projectile.ai[0] > 0f) {
				Projectile.ai[0]--;
				Projectile.velocity = Vector2.Zero;
				Projectile.timeLeft = 300;
				Projectile.rotation = (float)Math.Sin(Projectile.ai[0] * 1.3f) * 0.08f;
				if (!Main.dedServ && Main.rand.NextBool(6))
					Dust.NewDustDirect(Projectile.position, Projectile.width, 4, DustID.Ice, 0f, 1f, 100, default, 0.8f);
				return;
			}
			Projectile.tileCollide = Projectile.timeLeft < 280;
			Projectile.velocity.X *= 0.99f;
			Projectile.velocity.Y = Math.Min(15f, Projectile.velocity.Y + 0.35f);
			Projectile.rotation = Projectile.velocity.X == 0f ? 0f : Projectile.velocity.ToRotation() - MathHelper.PiOver2;
		}

		/// <summary>Still hanging: it can't hurt anyone yet.</summary>
		public override bool CanHitPlayer(Player target) => Projectile.ai[0] <= 0f;

		public override void OnKill(int timeLeft)
		{
			SoundEngine.PlaySound(SoundID.Item27 with { Volume = 0.5f }, Projectile.Center);
			if (!Main.dedServ)
				for (int i = 0; i < 8; i++)
					Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Ice, 0f, -2f);
		}

		public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.Chilled, 120);
	}

	/// <summary>
	/// A spike rising out of the floor (the Golem's stomp). Each spike raises the next one along, so the stomp sends a
	/// wave both ways. ai[0]: direction (-1 or 1); ai[1]: spikes still to come after this one.
	/// </summary>
	public class MasterSpike : ModProjectile
	{
		public override string Texture => "Terralayer/Assets/Master/Spike";

		public const int Life = 40;

		public override void SetDefaults()
		{
			Projectile.width = 14;
			Projectile.height = 30;
			Projectile.hostile = true;
			Projectile.tileCollide = false;
			Projectile.penetrate = -1;
			Projectile.timeLeft = Life;
			Projectile.ignoreWater = true;
		}

		/// <summary>How far out of the ground it is (0-1).</summary>
		private float Rise => Math.Clamp((Life - Projectile.timeLeft) / 8f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);

		public override void AI()
		{
			Projectile.velocity = Vector2.Zero;
			if (Projectile.timeLeft == Life - 1) {
				SoundEngine.PlaySound(SoundID.Item70 with { Volume = 0.4f, Pitch = 0.3f }, Projectile.Center);
				if (!Main.dedServ)
					for (int i = 0; i < 5; i++)
						Dust.NewDustDirect(new Vector2(Projectile.position.X, Projectile.Bottom.Y - 4), Projectile.width, 4, DustID.Dirt, 0f, -3f);
			}
			// The next spike, a tile and a half further, on the floor there (the wave stops at a wall or a drop).
			if (Projectile.timeLeft == Life - 5 && Projectile.ai[1] > 0 && Main.netMode != NetmodeID.MultiplayerClient) {
				float x = Projectile.Center.X + Projectile.ai[0] * 24f;
				if (Floor(x, Projectile.Bottom.Y, out float y))
					Projectile.NewProjectile(Projectile.GetSource_FromThis(), new Vector2(x, y - Projectile.height / 2f), Vector2.Zero, Type, Projectile.damage, 0f, Main.myPlayer, Projectile.ai[0], Projectile.ai[1] - 1);
			}
		}

		/// <summary>The floor under (x, y), within a tile and a half up or down; none if a wall or a drop is there.</summary>
		public static bool Floor(float x, float y, out float floorY)
		{
			floorY = y;
			int tx = (int)(x / 16f);
			for (int ty = (int)(y / 16f) - 2; ty <= (int)(y / 16f) + 2; ty++) {
				if (!WorldGen.InWorld(tx, ty, 2))
					return false;
				if (WorldGen.SolidTile(tx, ty) && !WorldGen.SolidTile(tx, ty - 1) && !WorldGen.SolidTile(tx, ty - 2)) {
					floorY = ty * 16f;
					return true;
				}
			}
			return false;
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			int h = (int)(Projectile.height * Rise);
			return h > 6 && new Rectangle(projHitbox.X, projHitbox.Bottom - h, projHitbox.Width, h).Intersects(targetHitbox);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D tex = TextureAssets.Projectile[Type].Value;
			int h = (int)(tex.Height * Rise);
			if (h <= 0)
				return false;
			var src = new Rectangle(0, 0, tex.Width, h);
			Vector2 at = new Vector2(Projectile.Center.X, Projectile.Bottom.Y) - Main.screenPosition;
			Main.EntitySpriteDraw(tex, at, src, lightColor, 0f, new Vector2(tex.Width / 2f, h), 1f, SpriteEffects.None);
			return false;
		}
	}

	/// <summary>King Slime's golden gel, spat in an arc.</summary>
	public class GoldGel : ModProjectile
	{
		public override string Texture => "Terralayer/Assets/Master/GoldGel";

		public override void SetDefaults()
		{
			Projectile.width = 12;
			Projectile.height = 12;
			Projectile.hostile = true;
			Projectile.timeLeft = 240;
		}

		public override void AI()
		{
			Projectile.velocity.Y = Math.Min(10f, Projectile.velocity.Y + 0.2f);
			Projectile.rotation += Projectile.velocity.X * 0.05f;
			if (!Main.dedServ && Main.rand.NextBool(4))
				Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.GoldCoin, 0f, 0f, 100, default, 0.9f).noGravity = true;
		}

		public override void OnKill(int timeLeft)
		{
			if (!Main.dedServ)
				for (int i = 0; i < 6; i++)
					Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.GoldCoin);
		}

		public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.Slimed, 240);
	}

	/// <summary>A star called down by Skeletron's Starfall arm. Passes through the walls.</summary>
	public class MasterStar : ModProjectile
	{
		public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

		public override void SetDefaults()
		{
			Projectile.width = 20;
			Projectile.height = 20;
			Projectile.hostile = true;
			Projectile.tileCollide = false;
			Projectile.timeLeft = 150;
			Projectile.ignoreWater = true;
		}

		public override void AI()
		{
			Projectile.rotation += 0.25f;
			Lighting.AddLight(Projectile.Center, 1f, 0.9f, 0.5f);
			if (!Main.dedServ && Main.rand.NextBool(2))
				Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.YellowStarDust, 0f, 0f, 100, default, 1.2f).noGravity = true;
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D star = GenTextures.Star;
			Vector2 at = Projectile.Center - Main.screenPosition;
			Main.EntitySpriteDraw(star, at, null, new Color(255, 230, 120, 0), Projectile.rotation, star.Size() / 2f, 0.55f, SpriteEffects.None);
			Main.EntitySpriteDraw(GenTextures.Glow, at, null, new Color(255, 200, 80, 0) * 0.6f, 0f, GenTextures.Glow.Size() / 2f, 0.6f, SpriteEffects.None);
			return false;
		}
	}

	/// <summary>Plantera's poison gas: a slow cloud that drifts after you and poisons what it touches.</summary>
	public class PoisonCloud : ModProjectile
	{
		public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

		public override void SetDefaults()
		{
			Projectile.width = 44;
			Projectile.height = 44;
			Projectile.hostile = true;
			Projectile.tileCollide = false;
			Projectile.penetrate = -1;
			Projectile.timeLeft = 360;
			Projectile.ignoreWater = true;
		}

		public override void AI()
		{
			Player target = Main.player[Player.FindClosest(Projectile.position, Projectile.width, Projectile.height)];
			if (target.active && !target.dead)
				Projectile.velocity = Vector2.Lerp(Projectile.velocity, Projectile.DirectionTo(target.Center) * 2.4f, 0.02f);
			Projectile.rotation += 0.01f;
			if (!Main.dedServ && Main.rand.NextBool(3)) {
				Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Poisoned, 0f, 0f, 120, default, 1.3f);
				d.noGravity = true;
				d.velocity *= 0.4f;
			}
		}

		public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.Poisoned, 300);

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D glow = GenTextures.Glow;
			float fade = Math.Min(1f, Projectile.timeLeft / 60f);
			Vector2 at = Projectile.Center - Main.screenPosition;
			for (int i = 0; i < 3; i++) {
				Vector2 off = new Vector2(10f, 0f).RotatedBy(Projectile.rotation * 3f + i * MathHelper.TwoPi / 3f);
				Main.EntitySpriteDraw(glow, at + off, null, new Color(110, 200, 60) * 0.35f * fade, 0f, glow.Size() / 2f, 1.0f, SpriteEffects.None);
			}
			return false;
		}
	}

	/// <summary>
	/// The Wall of Flesh's eye laser: a purple beam fired from one eye for 3 seconds, slowly turning after its target
	/// and passing through everything. First a one-second wind-up: the eye gathers light and a thin line shows where it
	/// aims, and nothing is hurt yet. ai[0]: the eye (NPC index); ai[1]: the beam's angle.
	/// </summary>
	public class WallBeam : ModProjectile
	{
		public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

		public const int Duration = 180;
		public const int Windup = 60;
		public const float Length = 2400f;
		public const float TurnRate = 0.006f;

		public override void SetDefaults()
		{
			Projectile.width = 24;
			Projectile.height = 24;
			Projectile.hostile = true;
			Projectile.tileCollide = false;
			Projectile.penetrate = -1;
			Projectile.timeLeft = Duration + Windup;
			Projectile.ignoreWater = true;
			Projectile.hide = false;
		}

		public override void AI()
		{
			int eye = (int)Projectile.ai[0];
			if (eye < 0 || eye >= Main.maxNPCs || !Main.npc[eye].active) {
				Projectile.Kill();
				return;
			}
			NPC n = Main.npc[eye];
			Projectile.Center = n.Center;
			Player target = Main.player[n.target];
			if (target.active && !target.dead) {
				float want = (target.Center - n.Center).ToRotation();
				Projectile.ai[1] = Projectile.ai[1].AngleTowards(want, Charging ? TurnRate * 3f : TurnRate);
			}
			if (Projectile.timeLeft == Duration)
				SoundEngine.PlaySound(SoundID.Zombie104 with { Volume = 0.7f }, Projectile.Center);
			if (Charging) {
				if (Projectile.timeLeft == Duration + Windup - 1)
					SoundEngine.PlaySound(SoundID.Item13 with { Volume = 0.8f, Pitch = -0.4f }, Projectile.Center);
				if (!Main.dedServ)
					for (int i = 0; i < 2; i++) {
						Vector2 from = Main.rand.NextVector2CircularEdge(70f, 70f);
						Dust d = Dust.NewDustPerfect(Projectile.Center + from, DustID.PurpleTorch, -from * 0.08f, 100, default, 1.5f);
						d.noGravity = true;
					}
				return;
			}
			if (Main.netMode == NetmodeID.Server && Projectile.timeLeft % 20 == 0)
				Projectile.netUpdate = true;
			Lighting.AddLight(Projectile.Center, 0.8f, 0.3f, 1f);
			if (!Main.dedServ) {
				Vector2 dir = Projectile.ai[1].ToRotationVector2();
				for (int i = 0; i < 3; i++) {
					Dust d = Dust.NewDustPerfect(Projectile.Center + dir * Main.rand.NextFloat(Length * 0.6f), DustID.PurpleTorch, dir.RotatedBy(MathHelper.PiOver2) * Main.rand.NextFloat(-2f, 2f), 100, default, 1.6f);
					d.noGravity = true;
				}
			}
		}

		/// <summary>Still winding up.</summary>
		private bool Charging => Projectile.timeLeft > Duration;

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			if (Charging)
				return false;
			float point = 0f;
			Vector2 end = Projectile.Center + Projectile.ai[1].ToRotationVector2() * Length;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center, end, 26f, ref point);
		}

		public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.ShadowFlame, 120);

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D px = TextureAssets.MagicPixel.Value;
			Vector2 at = Projectile.Center - Main.screenPosition;
			float rot = Projectile.ai[1];
			float t = Projectile.timeLeft;
			if (Charging) {
				float charge = 1f - (t - Duration) / Windup;
				Main.EntitySpriteDraw(px, at, new Rectangle(0, 0, 1, 1), new Color(200, 90, 255, 0) * (0.25f + 0.35f * charge), rot, new Vector2(0f, 0.5f), new Vector2(Length, 2f), SpriteEffects.None);
				Main.EntitySpriteDraw(GenTextures.Glow, at, null, new Color(200, 100, 255, 0), 0f, GenTextures.Glow.Size() / 2f, 0.4f + 0.9f * charge, SpriteEffects.None);
				return false;
			}
			float grow = Math.Min(1f, (Duration - t) / 12f) * Math.Min(1f, t / 12f);
			float pulse = 1f + 0.12f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 30f);
			var src = new Rectangle(0, 0, 1, 1);
			Main.EntitySpriteDraw(px, at, src, new Color(140, 40, 255, 0) * 0.55f, rot, new Vector2(0f, 0.5f), new Vector2(Length, 44f * grow * pulse), SpriteEffects.None);
			Main.EntitySpriteDraw(px, at, src, new Color(210, 120, 255, 0) * 0.8f, rot, new Vector2(0f, 0.5f), new Vector2(Length, 22f * grow * pulse), SpriteEffects.None);
			Main.EntitySpriteDraw(px, at, src, new Color(255, 240, 255, 0), rot, new Vector2(0f, 0.5f), new Vector2(Length, 8f * grow), SpriteEffects.None);
			Main.EntitySpriteDraw(GenTextures.Glow, at, null, new Color(200, 100, 255, 0), 0f, GenTextures.Glow.Size() / 2f, 1.4f * grow * pulse, SpriteEffects.None);
			return false;
		}
	}

	/// <summary>The Queen Bee's wing gust: a pale crescent of wind flung in an arc. ai[0]: fade-in ticks spent.</summary>
	public class WingGust : ModProjectile
	{
		public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";

		public override void SetDefaults()
		{
			Projectile.width = 22;
			Projectile.height = 22;
			Projectile.hostile = true;
			Projectile.tileCollide = false;
			Projectile.penetrate = -1;
			Projectile.timeLeft = 120;
			Projectile.ignoreWater = true;
		}

		public override void AI()
		{
			Projectile.velocity *= 1.015f;
			Projectile.rotation = Projectile.velocity.ToRotation();
			if (!Main.dedServ && Main.rand.NextBool(3)) {
				Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Cloud, -Projectile.velocity.X * 0.2f, -Projectile.velocity.Y * 0.2f, 150, default, 0.9f);
				d.noGravity = true;
			}
		}

		public override void OnHitPlayer(Player target, Player.HurtInfo info) => target.AddBuff(BuffID.Slow, 90);

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D glow = GenTextures.Glow;
			Vector2 at = Projectile.Center - Main.screenPosition;
			float fade = Math.Min(1f, Projectile.timeLeft / 20f);
			var scale = new Vector2(0.35f, 1.1f);
			Main.EntitySpriteDraw(glow, at, null, new Color(255, 245, 200, 0) * 0.55f * fade, Projectile.rotation, glow.Size() / 2f, scale, SpriteEffects.None);
			Main.EntitySpriteDraw(glow, at - Projectile.velocity * 0.6f, null, new Color(255, 255, 255, 0) * 0.3f * fade, Projectile.rotation, glow.Size() / 2f, scale * 0.8f, SpriteEffects.None);
			return false;
		}
	}
}
