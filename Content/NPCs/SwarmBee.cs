using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.NPCs
{
	/// <summary>
	/// 1.4, Trials: one of the Queen Bee's mini-bee army on a Master descent. Tiny and fragile, they fly as a swarm: each
	/// circles a point that sweeps toward its target, so the army moves like one cloud. They die with their queen.
	/// </summary>
	public class SwarmBee : ModNPC
	{
		public override string Texture => "Terralayer/Assets/Master/SwarmBee";

		public override void SetStaticDefaults()
		{
			Main.npcFrameCount[Type] = 2;
			NPCID.Sets.NPCBestiaryDrawModifiers hide = new() { Hide = true };
			NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, hide);
		}

		public override void SetDefaults()
		{
			NPC.width = 10;
			NPC.height = 10;
			NPC.lifeMax = 10;
			NPC.damage = 20;
			NPC.defense = 0;
			NPC.knockBackResist = 0.9f;
			NPC.noGravity = true;
			NPC.noTileCollide = true;
			NPC.aiStyle = -1;
			NPC.value = 0f;
			NPC.npcSlots = 0f;
			NPC.HitSound = SoundID.NPCHit1 with { Pitch = 0.8f, Volume = 0.5f };
			NPC.DeathSound = SoundID.NPCDeath1 with { Pitch = 0.9f, Volume = 0.5f };
		}

		/// <summary>ai[0]: this bee's place in the swarm (an angle); ai[1]: its distance from the swarm's heart.</summary>
		public override void AI()
		{
			if (Main.netMode != NetmodeID.MultiplayerClient && !NPC.AnyNPCs(NPCID.QueenBee)) {
				NPC.life = 0;
				NPC.HitEffect();
				NPC.active = false;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
				return;
			}
			if (NPC.target < 0 || NPC.target >= Main.maxPlayers || Main.player[NPC.target].dead || !Main.player[NPC.target].active)
				NPC.TargetClosest();
			Player p = Main.player[NPC.target];
			float t = Main.GlobalTimeWrappedHourly;
			// The swarm's heart sweeps around the target; each bee circles it at its own distance.
			Vector2 heart = p.Center + new Vector2((float)Math.Cos(t * 0.9f) * 140f, (float)Math.Sin(t * 1.3f) * 60f - 40f);
			float angle = NPC.ai[0] + t * 3f;
			Vector2 spot = heart + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * NPC.ai[1];
			Vector2 want = (spot - NPC.Center).SafeNormalize(Vector2.Zero) * Math.Min(9f, Vector2.Distance(spot, NPC.Center) * 0.12f + 3f);
			NPC.velocity = Vector2.Lerp(NPC.velocity, want, 0.12f);
			NPC.spriteDirection = NPC.direction = NPC.velocity.X > 0 ? 1 : -1;
			if (Main.netMode == NetmodeID.Server && Main.GameUpdateCount % 30 == (uint)NPC.whoAmI % 30)
				NPC.netUpdate = true;
			if (Main.rand.NextBool(240))
				SoundEngine.PlaySound(SoundID.Item32 with { Pitch = 0.9f, Volume = 0.25f }, NPC.Center);
		}

		public override void FindFrame(int frameHeight)
		{
			NPC.frameCounter++;
			NPC.frame.Y = (int)(NPC.frameCounter / 3 % 2) * frameHeight;
		}

		public override void HitEffect(NPC.HitInfo hit)
		{
			if (NPC.life <= 0 && !Main.dedServ)
				for (int i = 0; i < 4; i++)
					Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Bee);
		}
	}
}
