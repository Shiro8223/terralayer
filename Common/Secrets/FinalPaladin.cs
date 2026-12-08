using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Secrets
{
	/// <summary>
	/// The Colosseum's last Paladin (wave 3): a boss of its own. 50,000 life and a boss bar, half again the size of a
	/// champion, a shield that halves hits from the side it faces, hammers thrown faster and split three ways, and a
	/// call that brings Brutal Hoplites out of the gates. The flag travels with the NPC's sync, so every machine sizes it,
	/// shows its bar and blocks with its shield.
	/// </summary>
	public class FinalPaladin : GlobalNPC
	{
		public const int Life = 50000;
		public const float Size = 1.5f;
		/// <summary>Damage taken from the side its shield faces.</summary>
		public const float ShieldTaken = 0.5f;
		public const float HammerSpeed = 1.35f;
		/// <summary>Angle (radians) between the split hammers.</summary>
		public const float HammerSpread = 0.22f;
		public const int HopliteEvery = 14 * 60, HopliteFirst = 6 * 60, HopliteCount = 4, HopliteCap = 8;
		public const float HopliteLife = 2f;

		public override bool InstancePerEntity => true;

		public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => lateInstantiation && entity.type == NPCID.Paladin;

		public bool Final;
		private bool big;
		private int hopliteTimer;
		private uint clinkAt;

		/// <summary>Server (or single player): makes a freshly spawned Colosseum Paladin the last one.</summary>
		public static void Make(NPC npc)
		{
			var f = npc.GetGlobalNPC<FinalPaladin>();
			f.Final = true;
			npc.lifeMax = Life;
			npc.life = Life;
			f.hopliteTimer = HopliteEvery - HopliteFirst;
			f.Apply(npc);
		}

		private void Apply(NPC npc)
		{
			npc.BossBar = ModContent.GetInstance<FinalPaladinBar>();
			if (big)
				return;
			big = true;
			Vector2 bottom = npc.Bottom;
			npc.scale *= Size;
			npc.width = (int)(npc.width * Size);
			npc.height = (int)(npc.height * Size);
			npc.Bottom = bottom;
		}

		public static bool Is(NPC npc) => npc.type == NPCID.Paladin && npc.TryGetGlobalNPC(out FinalPaladin f) && f.Final;

		public override void PostAI(NPC npc)
		{
			if (!Final || Main.netMode == NetmodeID.MultiplayerClient)
				return;
			if (++hopliteTimer < HopliteEvery)
				return;
			hopliteTimer = 0;
			if (npc.target is >= 0 and < Main.maxPlayers && Main.player[npc.target] is { active: true, dead: false } p && Colosseum.InArena(p.Center))
				Colosseum.Instance.SpawnHoplites(p, HopliteCount);
		}

		// ---- the shield: hits from the side it faces are halved

		private void Shield(NPC npc, Vector2 from, ref NPC.HitModifiers modifiers)
		{
			if (!Final || (from.X - npc.Center.X) * npc.direction <= 0f)
				return;
			modifiers.FinalDamage *= ShieldTaken;
			if (Main.dedServ || Main.GameUpdateCount - clinkAt < 12)
				return;
			clinkAt = Main.GameUpdateCount;
			SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = 0.3f, Volume = 0.7f }, npc.Center);
			Vector2 face = new(npc.Center.X + npc.direction * npc.width * 0.45f, npc.Center.Y);
			for (int i = 0; i < 6; i++) {
				Dust d = Dust.NewDustPerfect(face, DustID.GoldFlame, new Vector2(npc.direction * Main.rand.NextFloat(1f, 3f), Main.rand.NextFloat(-2f, 2f)), 0, default, 1.1f);
				d.noGravity = true;
			}
		}

		public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers) => Shield(npc, player.Center, ref modifiers);

		public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers) => Shield(npc, projectile.Center, ref modifiers);

		// ---- sync

		public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter) => bitWriter.WriteBit(Final);

		public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
		{
			Final = bitReader.ReadBit();
			if (Final)
				Apply(npc);
		}
	}

	/// <summary>The last Paladin's hammers: thrown faster, and each throw splits into three.</summary>
	public class FinalPaladinHammer : GlobalProjectile
	{
		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => lateInstantiation && entity.type == ProjectileID.PaladinsHammerHostile;

		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			// Only the thrower's own hammer (the split ones come from this projectile, so they don't split again).
			if (Main.netMode == NetmodeID.MultiplayerClient || source is not EntitySource_Parent { Entity: NPC npc } || !FinalPaladin.Is(npc))
				return;
			projectile.velocity *= FinalPaladin.HammerSpeed;
			projectile.netUpdate = true;
			for (int side = -1; side <= 1; side += 2)
				Projectile.NewProjectile(projectile.GetSource_FromThis(), projectile.Center, projectile.velocity.RotatedBy(side * FinalPaladin.HammerSpread),
					projectile.type, projectile.damage, projectile.knockBack, projectile.owner, projectile.ai[0], projectile.ai[1], projectile.ai[2]);
		}
	}

	/// <summary>The last Paladin's boss bar, with the Paladin's Hammer for its icon.</summary>
	public class FinalPaladinBar : ModBossBar
	{
		// A ModBossBar's Texture is the bar's sprite sheet (BossBarLoader swaps it in for UI_BossBar), not its icon:
		// keep vanilla's sheet. The icon comes from GetIconTexture.
		public override string Texture => "Terraria/Images/UI/UI_BossBar";

		public override Asset<Texture2D> GetIconTexture(ref Rectangle? iconFrame)
		{
			Main.instance.LoadItem(ItemID.PaladinsHammer);
			return TextureAssets.Item[ItemID.PaladinsHammer];
		}

		public override bool PreDraw(SpriteBatch spriteBatch, NPC npc, ref BossBarDrawParams drawParams)
		{
			// The hammer is bigger than the bar's icon box.
			Rectangle f = drawParams.IconFrame;
			drawParams.IconScale = Math.Min(1f, 28f / Math.Max(1, Math.Max(f.Width, f.Height)));
			return true;
		}
	}
}
