using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terralayer.Content.Projectiles;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Depths
{
	/// <summary>
	/// 1.4, Trials: on a Master descent every guardian gets mechanics of its own on top of vanilla's Master AI (which
	/// Expert descents keep, see DepthsNPC). One GlobalNPC for the guardians and the minions that matter.
	///
	/// Who decides what: the server (or a single-player game) spawns every shot and minion and makes every random
	/// choice; anything a client must know to draw or hit-test (the Eye's blue fire, a Skeletron arm's rune, a probe's
	/// kind, a detached tentacle, the freed Golem head's spin, Retinazer's orbit) travels with the NPC's sync. Anything
	/// that follows from synced state alone (King Slime's gold, Queen Slime's sticky floor) is worked out on every machine.
	/// </summary>
	public class MasterGuardian : GlobalNPC
	{
		public override bool InstancePerEntity => true;

		private static readonly HashSet<int> Types = new() {
			NPCID.KingSlime, NPCID.EyeofCthulhu, NPCID.QueenBee, NPCID.Deerclops, NPCID.SkeletronHead, NPCID.SkeletronHand,
			NPCID.WallofFlesh, NPCID.TheDestroyer, NPCID.TheDestroyerBody, NPCID.TheDestroyerTail, NPCID.Probe,
			NPCID.SkeletronPrime, NPCID.Retinazer, NPCID.Spazmatism, NPCID.QueenSlimeBoss, NPCID.Plantera,
			NPCID.PlanterasTentacle, NPCID.Golem, NPCID.GolemFistLeft, NPCID.GolemFistRight, NPCID.GolemHeadFree, NPCID.HallowBoss,
		};

		public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => lateInstantiation && Types.Contains(entity.type);

		// ------------------------------------------------------------------ when it's on

		/// <summary>Dev (/tl master force): Master mechanics for these NPCs wherever they are, on any difficulty. Single player only.</summary>
		public static bool DevAnywhere;

		/// <summary>A Master guardian fight is on. Works on clients too: the plan, difficulty and guardian state are synced.</summary>
		public static bool Fight
		{
			get {
				if (!TerralayerWorld.Active)
					return false;
				var d = DepthsSystem.Instance;
				return d.Plan != null && d.Difficulty == DungeonDifficulty.Master && d.Guardian == GuardianState.Fighting;
			}
		}

		public static bool InArena(Vector2 at)
		{
			var d = DepthsSystem.Instance;
			return d.Plan != null && d.Plan.BossRoom >= 0 && d.Plan.BossRoom < d.Plan.Rooms.Count
				&& d.Plan.Rooms[d.Plan.BossRoom].Bounds.Contains(at.ToTileCoordinates());
		}

		/// <summary>This NPC fights with its Master mechanics right now.</summary>
		public static bool On(NPC npc) => npc.active && ((DevAnywhere && Main.netMode == NetmodeID.SinglePlayer) || (Fight && InArena(npc.Center)));

		private static bool Server => Main.netMode != NetmodeID.MultiplayerClient;

		private static readonly EntitySource_Misc Source = new("TerralayerMaster");

		/// <summary>
		/// A share of the NPC's contact damage for one of its shots. defDamage already carries the Master strength; vanilla
		/// doubles hostile projectile damage against players, hence the half.
		/// </summary>
		public static int ShotDamage(NPC from, float share) => Math.Max(1, (int)(from.defDamage * share / 2f));

		private static int Shoot(NPC from, Vector2 at, Vector2 velocity, int type, float share, float ai0 = 0f, float ai1 = 0f) =>
			Projectile.NewProjectile(Source, at, velocity, type, ShotDamage(from, share), 0f, Main.myPlayer, ai0, ai1);

		private static Player TargetOf(NPC npc)
		{
			if (npc.target < 0 || npc.target >= Main.maxPlayers)
				return null;
			Player p = Main.player[npc.target];
			return p.active && !p.dead ? p : null;
		}

		/// <summary>The ceiling above a point (the underside of the first solid tile within <paramref name="reach"/> tiles), else that far up.</summary>
		public static float CeilingAbove(Vector2 at, int reach)
		{
			int x = (int)(at.X / 16f);
			int y0 = (int)(at.Y / 16f);
			for (int y = y0; y > y0 - reach && y > 10; y--)
				if (WorldGen.InWorld(x, y) && WorldGen.SolidTile(x, y))
					return (y + 1) * 16f;
			return at.Y - reach * 16f;
		}

		/// <summary>Keeps an x position inside the guardian arena (when there is one).</summary>
		private static float ClampToArena(float x)
		{
			var d = DepthsSystem.Instance;
			if (d.Plan == null || d.Plan.BossRoom < 0 || d.Plan.BossRoom >= d.Plan.Rooms.Count)
				return x;
			Rectangle I = d.Plan.Rooms[d.Plan.BossRoom].Interior;
			return MathHelper.Clamp(x, (I.X + 2) * 16f, (I.Right - 2) * 16f);
		}

		// ------------------------------------------------------------------ state

		private int timer;
		private int timer2;

		// King Slime
		private bool golden;
		/// <summary>King Slime: the frame (this machine) its crown began to dissolve.</summary>
		private uint dissolveAt;
		// Eye of Cthulhu (synced)
		public bool BlueFire;
		// Skeletron
		private bool handsSeen, regrown;
		private float armShift;
		/// <summary>A regrown Skeletron arm's rune (synced). 0 none, else 1 + index into <see cref="ArmRunes"/>.</summary>
		public byte ArmRune;
		// Destroyer probes (synced)
		public ProbeKind Probe;
		// Plantera's tentacles
		public bool Detached;
		private int detachAt;
		// The freed Golem head
		private bool headReady;
		public int SpinLeft;
		// Golem
		private float lastFall;
		// Retinazer's orbit (synced)
		public float OrbitLeft, OrbitAngle, OrbitRadius;
		public sbyte OrbitDir = 1;
		// Empress of Light
		private float healed, healCarry;
		private int healShown, lastLife;
		/// <summary>Empress of Light: her life rose lately (seen on every machine), so her boss bar shows green.</summary>
		public uint HealingUntil;
		public bool Healing => HealingUntil > Main.GameUpdateCount;

		public enum ProbeKind : byte { None, Kamikaze, Defensive, HighDamage }

		public static readonly RuneType[] ArmRunes = { RuneType.Starfall, RuneType.Ember, RuneType.Frost, RuneType.Storm };

		public RuneType? ArmRuneType => ArmRune > 0 && ArmRune <= ArmRunes.Length ? ArmRunes[ArmRune - 1] : null;

		public static Color ProbeColor(ProbeKind k) => k switch {
			ProbeKind.Kamikaze => new Color(255, 60, 50),
			ProbeKind.Defensive => new Color(80, 150, 255),
			ProbeKind.HighDamage => new Color(255, 220, 60),
			_ => Color.White
		};

		// ------------------------------------------------------------------ numbers

		public const float GoldDefenseMult = 2f;
		public const int GoldDefenseBonus = 25;
		public const int GoldSpitEvery = 100;
		public const int BreathEvery = 300, BreathLength = 75;
		public const int SwarmEvery = 600, SwarmSize = 12, SwarmCap = 24;
		public const int GustEvery = 420, GustCount = 7;
		public const int IceRainEvery = 240, IceRainCount = 8, IcicleHang = 45;
		public const float ArmLifeShare = 0.12f;
		public const int ArmAttackEvery = 150;
		public const int SickleEvery = 360, SickleCount = 7;
		public const int FireRainEvery = 50;
		public const int BeamEvery = 600;
		public const float DefensiveProbeCut = 0.25f;
		public const int PrimeRingEvery = 30, PrimeRingCount = 8, PrimeEyesEvery = 180;
		public const int SpazRingEvery = 240, SpazRingCount = 12, SpazDashEvery = 150, SpazBounces = 3;
		public const int RetSpreadEvery = 150, RetOrbitEvery = 720;
		public const float OrbitSpeed = 0.055f;
		public const int StickyTicks = 600;
		public const int QueenDashEvery = 300;
		public const int GasEvery = 300, CursedEvery = 360, CursedLength = 60;
		public const float MouthCone = MathHelper.PiOver4, OffAngleDamage = 0.5f;
		public const int SpikeCount = 14;
		public const float HeadLifeShare = 0.25f;
		public const int SpinEvery = 540, SpinLength = 150;
		public const float SunDanceHeal = 0.07f;
		public const int SunDanceTicks = 180;

		// ------------------------------------------------------------------ AI

		public override bool PreAI(NPC npc)
		{
			if (!On(npc))
				return true;
			switch (npc.type) {
				case NPCID.SkeletronHand:
					// The regrown arms sit above and below the old pair: the AI sees the arm where an old arm would be, so
					// it rests (only while resting: its swings aim true) that far off. Put back in PostAI.
					armShift = ArmOffset(npc);
					npc.position.Y -= armShift;
					break;
				case NPCID.PlanterasTentacle:
					if (Detached) {
						ChaseLoose(npc);
						return false;
					}
					break;
				case NPCID.GolemHeadFree:
					if (SpinLeft > 0) {
						Spin(npc);
						return false;
					}
					break;
				case NPCID.Retinazer:
					if (OrbitLeft > 0f) {
						Orbit(npc);
						return false;
					}
					break;
				case NPCID.Probe:
					if (Probe == ProbeKind.Kamikaze) {
						Dive(npc);
						return false;
					}
					break;
			}
			return true;
		}

		public override void PostAI(NPC npc)
		{
			if (armShift != 0f) {
				npc.position.Y += armShift;
				armShift = 0f;
			}
			if (!On(npc)) {
				if (golden && npc.type == NPCID.KingSlime)
					npc.color = ContentSamples.NpcsByNetId[NPCID.KingSlime].color;
				golden = false;
				return;
			}
			switch (npc.type) {
				case NPCID.KingSlime: KingSlime(npc); break;
				case NPCID.EyeofCthulhu: Eye(npc); break;
				case NPCID.QueenBee: QueenBee(npc); break;
				case NPCID.Deerclops: Deerclops(npc); break;
				case NPCID.SkeletronHead: Skeletron(npc); break;
				case NPCID.SkeletronHand: Arm(npc); break;
				case NPCID.WallofFlesh: Wall(npc); break;
				case NPCID.Probe: ProbeAI(npc); break;
				case NPCID.SkeletronPrime: Prime(npc); break;
				case NPCID.Spazmatism: Spazmatism(npc); break;
				case NPCID.Retinazer: Retinazer(npc); break;
				case NPCID.QueenSlimeBoss: QueenSlime(npc); break;
				case NPCID.Plantera: Plantera(npc); break;
				case NPCID.PlanterasTentacle: Tentacle(npc); break;
				case NPCID.Golem: Golem(npc); break;
				case NPCID.GolemFistLeft:
				case NPCID.GolemFistRight:
					// Twice the speed while punching and pulling back, so twice the reach.
					if (npc.ai[0] is 1f or 2f)
						npc.position += npc.velocity;
					break;
				case NPCID.GolemHeadFree: FreeHead(npc); break;
				case NPCID.HallowBoss: Empress(npc); break;
			}
		}

		// ---- King Slime: at half life its crown dissolves and it turns to gold: far tougher, and it spits gel.

		private void KingSlime(NPC npc)
		{
			bool now = npc.life < npc.lifeMax / 2;
			if (now && !golden) {
				dissolveAt = Main.GameUpdateCount;
				SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -0.3f }, npc.Center);
				if (!Main.dedServ)
					for (int i = 0; i < 40; i++) {
						Dust d = Dust.NewDustDirect(new Vector2(npc.Center.X - 30, npc.position.Y - 20), 60, 30, DustID.GoldCoin, 0f, 2f, 0, default, 1.5f);
						d.velocity *= 1.5f;
					}
				if (Server)
					Net.Chat.Announce(Loc.T("King Slime's crown dissolves into it. It hardens into gold!"), new Color(255, 215, 80));
			}
			golden = now;
			// The body's tint is npc.color (vanilla slimes subtract it from the light), so gold goes there, not only in DrawEffects.
			Color blue = ContentSamples.NpcsByNetId[NPCID.KingSlime].color;
			npc.color = golden ? new Color(255, 196, 40, blue.A) : blue;
			if (!golden)
				return;
			npc.defense = (int)(npc.defDefense * GoldDefenseMult) + GoldDefenseBonus;
			if (!Server || ++timer < GoldSpitEvery)
				return;
			timer = 0;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			SoundEngine.PlaySound(SoundID.Item95 with { Pitch = 0.2f }, npc.Center);
			float dx = p.Center.X - npc.Center.X;
			for (int i = 0; i < 5; i++) {
				var v = new Vector2(MathHelper.Clamp(dx / 55f, -9f, 9f) + (i - 2) * 1.6f, -8f + Math.Abs(i - 2) * 0.6f + Main.rand.NextFloat(-0.5f, 0.5f));
				Shoot(npc, npc.Top + new Vector2(0f, 16f), v, ModContent.ProjectileType<GoldGel>(), 0.45f);
			}
		}

		// ---- Eye of Cthulhu: breathes fire in its second phase. A Frost rune turns the fire blue.

		private void Eye(NPC npc)
		{
			if (BlueFire && !Main.dedServ && Main.rand.NextBool(3)) {
				Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.IceTorch, 0f, 0f, 100, default, 1.4f);
				d.noGravity = true;
			}
			if (!Server || npc.ai[0] != 3f)
				return;
			int t = timer++ % BreathEvery;
			if (t >= BreathLength || t % 4 != 0)
				return;
			if (t == 0)
				SoundEngine.PlaySound(SoundID.Item34, npc.Center);
			Vector2 facing = (npc.rotation + MathHelper.PiOver2).ToRotationVector2();
			Shoot(npc, npc.Center + facing * 50f, facing * 9f + npc.velocity * 0.5f, ModContent.ProjectileType<MasterFlame>(), 0.35f, BlueFire ? 1f : 0f);
		}

		/// <summary>A Frost rune struck an NPC (on the attacker's machine). Turns a Master Eye's fire blue.</summary>
		public static void FrostTouch(NPC npc)
		{
			if (npc.type != NPCID.EyeofCthulhu || !On(npc) || !npc.TryGetGlobalNPC(out MasterGuardian g) || g.BlueFire)
				return;
			if (Main.netMode == NetmodeID.MultiplayerClient) {
				Net.TerralayerNet.SendTrialsEvent(Net.TrialsEvent.FrostEye, npc.whoAmI);
				return;
			}
			g.BlueFire = true;
			npc.netUpdate = true;
			Net.Chat.Announce(Loc.T("Frost creeps into the Eye. Its fire burns blue..."), new Color(120, 200, 255));
		}

		/// <summary>/tl bluefire: every Eye of Cthulhu burns blue, Master or not (for testing the secret's drop and looks).</summary>
		public static void DevBluefire()
		{
			bool any = false;
			foreach (NPC npc in Main.npc)
				if (npc.active && npc.type == NPCID.EyeofCthulhu && npc.TryGetGlobalNPC(out MasterGuardian g)) {
					g.BlueFire = true;
					npc.netUpdate = true;
					any = true;
				}
			if (any)
				Net.Chat.Announce(Loc.T("Frost creeps into the Eye. Its fire burns blue..."), new Color(120, 200, 255));
		}

		// ---- Queen Bee: an army of tiny bees that moves as one swarm, and gusts of wind from her wings.

		private void QueenBee(NPC npc)
		{
			if (!Server)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			timer++;
			if (timer % SwarmEvery == 240 && NPC.CountNPCS(ModContent.NPCType<Content.NPCs.SwarmBee>()) < SwarmCap) {
				SoundEngine.PlaySound(SoundID.Item97 with { Pitch = 0.4f }, npc.Center);
				float strength = DepthsSystem.Instance.DifficultyStrength;
				for (int i = 0; i < SwarmSize; i++) {
					int b = NPC.NewNPC(npc.GetSource_FromAI(), (int)npc.Center.X + Main.rand.Next(-30, 31), (int)npc.Center.Y + Main.rand.Next(-20, 21),
						ModContent.NPCType<Content.NPCs.SwarmBee>(), 0, i * MathHelper.TwoPi / SwarmSize + Main.rand.NextFloat(0.3f), 20f + Main.rand.Next(50));
					if (b >= Main.maxNPCs)
						continue;
					NPC bee = Main.npc[b];
					bee.lifeMax = bee.life = (int)(10 * strength);
					bee.damage = bee.defDamage = Math.Max(10, (int)(npc.defDamage * 0.3f));
					bee.target = npc.target;
					bee.netUpdate = true;
				}
			}
			if (timer % GustEvery == 120) {
				SoundEngine.PlaySound(SoundID.Item32 with { Pitch = -0.6f, Volume = 1.2f }, npc.Center);
				float aim = (p.Center - npc.Center).ToRotation();
				for (int i = 0; i < GustCount; i++) {
					float a = aim + MathHelper.Lerp(-0.6f, 0.6f, i / (float)(GustCount - 1));
					Shoot(npc, npc.Center, a.ToRotationVector2() * 6f, ModContent.ProjectileType<WingGust>(), 0.4f);
				}
			}
		}

		// ---- Deerclops: icicles shiver on the ceiling, then fall.

		private void Deerclops(NPC npc)
		{
			if (!Server || ++timer % IceRainEvery != 100)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			SoundEngine.PlaySound(SoundID.Item30 with { Pitch = -0.4f }, p.Center);
			for (int i = 0; i < IceRainCount; i++) {
				float x = ClampToArena(p.Center.X + (i - (IceRainCount - 1) / 2f) * 80f + Main.rand.NextFloat(-24f, 24f));
				float y = CeilingAbove(new Vector2(x, p.Center.Y), 40) + 12f;
				Shoot(npc, new Vector2(x, y), Vector2.Zero, ModContent.ProjectileType<MasterIcicle>(), 0.4f, IcicleHang + i * 4);
			}
		}

		// ---- Skeletron: once its first two arms fall it grows four more, each carrying a rune.

		private void Skeletron(NPC npc)
		{
			if (!Server || regrown)
				return;
			int hands = 0;
			for (int i = 0; i < Main.maxNPCs; i++)
				if (Main.npc[i].active && Main.npc[i].type == NPCID.SkeletronHand && Main.npc[i].ai[1] == npc.whoAmI)
					hands++;
			if (hands > 0) {
				handsSeen = true;
				return;
			}
			if (!handsSeen)
				return;
			regrown = true;
			SoundEngine.PlaySound(SoundID.Roar, npc.Center);
			Net.Chat.Announce(Loc.T("Skeletron grows four new arms, each burning with a rune!"), new Color(255, 120, 80));
			for (int r = 0; r < ArmRunes.Length; r++) {
				int side = r % 2 == 0 ? -1 : 1;
				int h = NPC.NewNPC(npc.GetSource_FromAI(), (int)npc.Center.X + side * 80, (int)npc.Center.Y + (r < 2 ? -60 : 80), NPCID.SkeletronHand, npc.whoAmI);
				if (h >= Main.maxNPCs)
					continue;
				NPC hand = Main.npc[h];
				hand.ai[0] = side;
				hand.ai[1] = npc.whoAmI;
				hand.ai[2] = 0f;
				hand.ai[3] = r * 40f;
				hand.lifeMax = hand.life = Math.Max(100, (int)(npc.lifeMax * ArmLifeShare));
				hand.damage = hand.defDamage = (int)(npc.defDamage * 0.8f);
				hand.GetGlobalNPC<MasterGuardian>().ArmRune = (byte)(r + 1);
				hand.netUpdate = true;
			}
		}

		/// <summary>How far a regrown arm rests above (negative) or below the old pair. Nothing while it swings.</summary>
		private float ArmOffset(NPC npc)
		{
			if (ArmRune == 0 || !(npc.ai[2] == 0f || npc.ai[2] == 3f))
				return 0f;
			return ArmRune <= 2 ? -70f : 80f;
		}

		private void Arm(NPC npc)
		{
			if (ArmRuneType is not RuneType rune)
				return;
			Color c = RuneDefs.Get(rune).Color;
			Lighting.AddLight(npc.Center, c.ToVector3() * 0.6f);
			if (!Main.dedServ && Main.rand.NextBool(3)) {
				Dust d = Dust.NewDustPerfect(npc.Center + Main.rand.NextVector2Circular(npc.width / 2f, npc.height / 2f), DustID.RainbowMk2, new Vector2(0f, -1f), 0, c, 1.1f);
				d.noGravity = true;
			}
			if (!Server || ++timer % ArmAttackEvery != ArmRune * 30)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			Vector2 to = (p.Center - npc.Center).SafeNormalize(Vector2.UnitY);
			switch (rune) {
				case RuneType.Starfall:
					SoundEngine.PlaySound(SoundID.Item9, p.Center);
					for (int i = 0; i < 3; i++) {
						Vector2 from = p.Center + new Vector2(Main.rand.NextFloat(-240f, 240f), -520f);
						Shoot(npc, from, (p.Center - from).SafeNormalize(Vector2.UnitY) * 10f, ModContent.ProjectileType<MasterStar>(), 0.4f);
					}
					break;
				case RuneType.Ember:
					SoundEngine.PlaySound(SoundID.Item20, npc.Center);
					for (int i = -1; i <= 1; i++)
						Shoot(npc, npc.Center, new Vector2(to.X * 6f + i * 1.5f, -6f), ModContent.ProjectileType<MasterFireball>(), 0.4f);
					break;
				case RuneType.Frost:
					SoundEngine.PlaySound(SoundID.Item28, npc.Center);
					for (int i = -2; i <= 1; i++)
						Shoot(npc, npc.Center, to.RotatedBy(i * 0.18f + 0.09f) * 9f, ModContent.ProjectileType<MasterIcicle>(), 0.35f);
					break;
				case RuneType.Storm:
					SoundEngine.PlaySound(SoundID.Item94, npc.Center);
					for (int i = 0; i < 8; i++)
						Shoot(npc, npc.Center, (i * MathHelper.TwoPi / 8f).ToRotationVector2() * 6f, ModContent.ProjectileType<MasterFlame>(), 0.3f, 3f);
					break;
			}
		}

		// ---- Wall of Flesh: arcs of demon scythes, fire raining from the ceiling, and a purple eye laser.

		private void Wall(NPC npc)
		{
			if (!Server)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			timer++;
			if (timer % SickleEvery == 180) {
				SoundEngine.PlaySound(SoundID.Item8, npc.Center);
				float aim = (p.Center - npc.Center).ToRotation();
				for (int i = 0; i < SickleCount; i++) {
					float a = aim + MathHelper.Lerp(-0.55f, 0.55f, i / (float)(SickleCount - 1));
					Shoot(npc, npc.Center, a.ToRotationVector2() * 1.5f, ProjectileID.DemonSickle, 0.35f);
				}
			}
			if (timer % FireRainEvery == 0) {
				float x = ClampToArena(p.Center.X + Main.rand.NextFloat(-640f, 640f));
				float y = CeilingAbove(new Vector2(x, p.Center.Y), 45);
				Shoot(npc, new Vector2(x, y + 8f), new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), 1f), ModContent.ProjectileType<MasterFireball>(), 0.35f);
			}
			if (timer % BeamEvery == 300) {
				var eyes = new List<int>();
				for (int i = 0; i < Main.maxNPCs; i++)
					if (Main.npc[i].active && Main.npc[i].type == NPCID.WallofFleshEye)
						eyes.Add(i);
				if (eyes.Count > 0) {
					int eye = eyes[Main.rand.Next(eyes.Count)];
					float angle = (p.Center - Main.npc[eye].Center).ToRotation();
					Shoot(npc, Main.npc[eye].Center, Vector2.Zero, ModContent.ProjectileType<WallBeam>(), 0.6f, eye, angle);
				}
			}
		}

		// ---- The Destroyer: probes come in three kinds; its head kills on touch.

		// A probe gets its kind as it spawns, so the spawn packet already carries it; the first AI tick catches any other.
		public override void OnSpawn(NPC npc, IEntitySource source)
		{
			if (npc.type == NPCID.Probe && Server && On(npc))
				RollProbe(npc);
		}

		private void RollProbe(NPC npc)
		{
			if (Probe != ProbeKind.None)
				return;
			Probe = (ProbeKind)(1 + Main.rand.Next(3));
			if (Probe == ProbeKind.Kamikaze)
				npc.damage = npc.defDamage = npc.defDamage * 2;
			npc.netUpdate = true;
		}

		private void ProbeAI(NPC npc)
		{
			if (Server)
				RollProbe(npc);
			if (Main.dedServ || Probe == ProbeKind.None || !Main.rand.NextBool(3))
				return;
			Dust d = Dust.NewDustPerfect(npc.Center, DustID.RainbowMk2, Main.rand.NextVector2Circular(1f, 1f), 0, ProbeColor(Probe), 1f);
			d.noGravity = true;
		}

		/// <summary>A kamikaze probe flies straight at you and spends itself on the hit.</summary>
		private void Dive(NPC npc)
		{
			Player p = TargetOf(npc);
			if (p == null) {
				npc.TargetClosest();
				return;
			}
			Vector2 want = (p.Center - npc.Center).SafeNormalize(Vector2.Zero) * 10f;
			npc.velocity = Vector2.Lerp(npc.velocity, want, 0.07f);
			npc.rotation = npc.velocity.ToRotation() + MathHelper.Pi;
			if (Server && Main.GameUpdateCount % 20 == (uint)npc.whoAmI % 20)
				npc.netUpdate = true;
		}

		public static bool DefensiveProbeUp()
		{
			for (int i = 0; i < Main.maxNPCs; i++) {
				NPC n = Main.npc[i];
				if (n.active && n.type == NPCID.Probe && n.TryGetGlobalNPC(out MasterGuardian g) && g.Probe == ProbeKind.Defensive)
					return true;
			}
			return false;
		}

		/// <summary>Touching a Master Destroyer's head is a one-shot: the only exception to the hit cap.</summary>
		public static bool OneShot(NPC npc) => npc.type == NPCID.TheDestroyer && On(npc);

		// ---- Skeletron Prime: its spin throws a ring of lasers; its eyes fire now and then.

		private void Prime(NPC npc)
		{
			if (!Server)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			timer++;
			if (npc.ai[1] == 1f) {
				if (timer % PrimeRingEvery == 0) {
					SoundEngine.PlaySound(SoundID.Item33, npc.Center);
					timer2++;
					for (int i = 0; i < PrimeRingCount; i++)
						Shoot(npc, npc.Center, (i * MathHelper.TwoPi / PrimeRingCount + timer2 * 0.2f).ToRotationVector2() * 7f, ProjectileID.DeathLaser, 0.3f);
				}
			}
			else if (timer % PrimeEyesEvery == 0) {
				SoundEngine.PlaySound(SoundID.Item12, npc.Center);
				for (int side = -1; side <= 1; side += 2) {
					Vector2 eye = npc.Center + new Vector2(side * 12f, -6f);
					Shoot(npc, eye, (p.Center - eye).SafeNormalize(Vector2.UnitY) * 9f, ProjectileID.DeathLaser, 0.3f);
				}
			}
		}

		// ---- The Twins. The line between them is electrified (see MasterHazards).

		private void Spazmatism(NPC npc)
		{
			if (!Server || npc.ai[0] != 3f)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			timer++;
			if (timer % SpazRingEvery == 0) {
				SoundEngine.PlaySound(SoundID.Item20, npc.Center);
				for (int i = 0; i < SpazRingCount; i++) {
					int s = Shoot(npc, npc.Center, (i * MathHelper.TwoPi / SpazRingCount).ToRotationVector2() * 6f, ProjectileID.CursedFlameHostile, 0.3f);
					if (s >= 0 && s < Main.maxProjectiles)
						MasterShot.Mark(Main.projectile[s], MasterShot.Kind.Bounce);
				}
			}
			// A lunge mid-breath: its flamethrower mode is ai[1] == 0.
			if (npc.ai[1] == 0f && timer % SpazDashEvery == 75) {
				npc.velocity = (p.Center - npc.Center).SafeNormalize(Vector2.Zero) * 14f;
				npc.netUpdate = true;
			}
		}

		private void Retinazer(NPC npc)
		{
			if (!Server)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			timer++;
			// Second phase (ai[0] == 3): an arc of five red death lasers, the middle one big, slow and Ichor-laden.
			if (npc.ai[0] == 3f && timer % RetSpreadEvery == 0) {
				SoundEngine.PlaySound(SoundID.Item33, npc.Center);
				float aim = (p.Center - npc.Center).ToRotation();
				for (int i = -2; i <= 2; i++) {
					bool heavy = i == 0;
					int s = Shoot(npc, npc.Center, (aim + i * 0.18f).ToRotationVector2() * (heavy ? 6f : 10f), ProjectileID.DeathLaser, heavy ? 0.45f : 0.3f);
					if (s >= 0 && s < Main.maxProjectiles)
						MasterShot.Mark(Main.projectile[s], heavy ? MasterShot.Kind.Heavy : MasterShot.Kind.Big);
				}
			}
			float dist = Vector2.Distance(p.Center, npc.Center);
			if (timer % RetOrbitEvery == 400 && dist is > 180f and < 800f) {
				OrbitLeft = MathHelper.TwoPi * Main.rand.NextFloat(1f, 1.5f); // 360 to 540 degrees
				OrbitAngle = (npc.Center - p.Center).ToRotation();
				OrbitRadius = MathHelper.Clamp(dist, 260f, 520f);
				OrbitDir = (sbyte)(Main.rand.NextBool() ? 1 : -1);
				SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.4f }, npc.Center);
				npc.netUpdate = true;
			}
		}

		/// <summary>Retinazer circles the player at its distance, fast and firing, for 360 to 540 degrees.</summary>
		private void Orbit(NPC npc)
		{
			Player p = TargetOf(npc);
			if (p == null) {
				OrbitLeft = 0f;
				return;
			}
			OrbitAngle += OrbitDir * OrbitSpeed;
			OrbitLeft -= OrbitSpeed;
			Vector2 spot = p.Center + OrbitAngle.ToRotationVector2() * OrbitRadius;
			Vector2 move = spot - npc.Center;
			if (move.Length() > 30f)
				move = move.SafeNormalize(Vector2.Zero) * 30f;
			npc.velocity = move;
			npc.rotation = (p.Center - npc.Center).ToRotation() - MathHelper.PiOver2;
			if (!Main.dedServ && Main.rand.NextBool(2))
				Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.RedTorch, 0f, 0f, 100, default, 1.3f).noGravity = true;
			if (!Server)
				return;
			if (++timer2 % 14 == 0) {
				SoundEngine.PlaySound(SoundID.Item12, npc.Center);
				// The first phase's purple eye lasers; the second phase's big red death lasers.
				bool second = npc.ai[0] == 3f;
				int s = Shoot(npc, npc.Center, (p.Center - npc.Center).SafeNormalize(Vector2.UnitY) * 10f, second ? ProjectileID.DeathLaser : ProjectileID.EyeLaser, 0.3f);
				if (second && s >= 0 && s < Main.maxProjectiles)
					MasterShot.Mark(Main.projectile[s], MasterShot.Kind.Big);
			}
			if (timer2 % 20 == 0 || OrbitLeft <= 0f)
				npc.netUpdate = true;
		}

		// ---- Queen Slime: the ground she lands on turns sticky; in the air she dashes.

		/// <summary>Tiles Queen Slime has touched, and the tick (on this machine) they stop being sticky.</summary>
		public static readonly Dictionary<Point, uint> Sticky = new();

		public static bool IsSticky(int x, int y) => Sticky.TryGetValue(new Point(x, y), out uint until) && until > Main.GameUpdateCount;

		private void QueenSlime(NPC npc)
		{
			bool flying = npc.life <= npc.lifeMax / 2;
			// On the ground (gravity may already be added when PostAI runs; the tile check rules out mid-air).
			if (!flying && npc.velocity.Y >= 0f && npc.velocity.Y < 1.5f) {
				int y = (int)((npc.Bottom.Y + 4f) / 16f);
				for (int x = (int)(npc.position.X / 16f); x <= (int)(npc.Right.X / 16f); x++)
					if (WorldGen.InWorld(x, y) && WorldGen.SolidOrSlopedTile(x, y))
						Sticky[new Point(x, y)] = Main.GameUpdateCount + StickyTicks;
			}
			if (Main.GameUpdateCount % 120 == 0)
				PruneSticky();
			if (!Server || !flying || ++timer % QueenDashEvery != 0)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			SoundEngine.PlaySound(SoundID.Item154, npc.Center);
			npc.velocity = (p.Center - npc.Center).SafeNormalize(Vector2.Zero) * 18f;
			npc.netUpdate = true;
		}

		public static void PruneSticky()
		{
			if (Sticky.Count == 0)
				return;
			var gone = new List<Point>();
			foreach (var (at, until) in Sticky)
				if (until <= Main.GameUpdateCount)
					gone.Add(at);
			foreach (Point at in gone)
				Sticky.Remove(at);
		}

		// ---- Plantera: poison gas, stinging vines (see MasterHazards), cursed flame in phase two, a mouth to aim for.

		private static Vector2 Mouth(NPC npc) => (npc.rotation - MathHelper.PiOver2).ToRotationVector2();

		private void Plantera(NPC npc)
		{
			if (!Server)
				return;
			Player p = TargetOf(npc);
			if (p == null)
				return;
			timer++;
			Vector2 mouth = Mouth(npc);
			if (timer % GasEvery == 150) {
				SoundEngine.PlaySound(SoundID.Item45 with { Pitch = -0.4f }, npc.Center);
				Shoot(npc, npc.Center + mouth * 40f, mouth * 3f, ModContent.ProjectileType<PoisonCloud>(), 0.3f);
			}
			if (npc.life <= npc.lifeMax / 2) {
				int t = timer % CursedEvery;
				if (t < CursedLength && t % 4 == 0) {
					if (t == 0)
						SoundEngine.PlaySound(SoundID.Item34, npc.Center);
					Shoot(npc, npc.Center + mouth * 50f, mouth * 9f + npc.velocity * 0.5f, ModContent.ProjectileType<MasterFlame>(), 0.3f, 2f);
				}
			}
		}

		/// <summary>In phase two only hits from in front of her mouth land in full.</summary>
		private static void MouthGuard(NPC npc, Vector2 from, ref NPC.HitModifiers modifiers)
		{
			if (npc.type != NPCID.Plantera || npc.life > npc.lifeMax / 2 || !On(npc))
				return;
			Vector2 to = from - npc.Center;
			if (to == Vector2.Zero)
				return;
			float off = Math.Abs(MathHelper.WrapAngle(to.ToRotation() - Mouth(npc).ToRotation()));
			if (off > MouthCone)
				modifiers.FinalDamage *= OffAngleDamage;
		}

		public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers) => MouthGuard(npc, player.Center, ref modifiers);

		public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers) => MouthGuard(npc, projectile.Center, ref modifiers);

		private void Tentacle(NPC npc)
		{
			if (!Server || Detached)
				return;
			if (detachAt == 0)
				detachAt = 300 + Main.rand.Next(420);
			if (++timer < detachAt)
				return;
			Detached = true;
			npc.netUpdate = true;
			SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = 0.4f }, npc.Center);
		}

		/// <summary>A tentacle that has torn loose hunts you down. It dies with Plantera.</summary>
		private void ChaseLoose(NPC npc)
		{
			if (Server && !NPC.AnyNPCs(NPCID.Plantera)) {
				npc.life = 0;
				npc.HitEffect();
				npc.active = false;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
				return;
			}
			if (TargetOf(npc) == null)
				npc.TargetClosest();
			Player p = TargetOf(npc);
			if (p == null)
				return;
			npc.velocity = Vector2.Lerp(npc.velocity, (p.Center - npc.Center).SafeNormalize(Vector2.Zero) * 7f, 0.05f);
			npc.rotation = npc.velocity.ToRotation() - MathHelper.PiOver2;
			if (!Main.dedServ && Main.rand.NextBool(4))
				Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.JungleSpore, 0f, 0f, 100).noGravity = true;
			if (Server && Main.GameUpdateCount % 30 == (uint)npc.whoAmI % 30)
				npc.netUpdate = true;
		}

		// ---- Golem: each landing sends a wave of spikes; its fists are twice as fast; its freed head can be slain.

		private void Golem(NPC npc)
		{
			if (!Server)
				return;
			// Landed: falling fast last tick, and the fall cut short since (gravity only adds to it, a jump starts from
			// the ground, so only the floor does this; the speed left over on landing varies, so don't look for 0).
			if (lastFall > 2f && npc.velocity.Y < lastFall * 0.5f) {
				SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.5f }, npc.Bottom);
				for (int dir = -1; dir <= 1; dir += 2) {
					float x = npc.Center.X + dir * (npc.width / 2f + 12f);
					if (MasterSpike.Floor(x, npc.Bottom.Y, out float y))
						Shoot(npc, new Vector2(x, y - 15f), Vector2.Zero, ModContent.ProjectileType<MasterSpike>(), 0.4f, dir, SpikeCount);
				}
			}
			lastFall = npc.velocity.Y;
		}

		private void FreeHead(NPC npc)
		{
			npc.dontTakeDamage = false;
			if (SpinLeft > 0)
				return;
			npc.rotation *= 0.85f;
			if (!Server)
				return;
			if (!headReady) {
				headReady = true;
				int golem = NPC.FindFirstNPC(NPCID.Golem);
				if (golem >= 0) {
					npc.lifeMax = npc.life = Math.Max(500, (int)(Main.npc[golem].lifeMax * HeadLifeShare));
					npc.damage = npc.defDamage = (int)(Main.npc[golem].defDamage * 0.7f);
				}
				npc.netUpdate = true;
			}
			if (++timer % SpinEvery == 0) {
				SpinLeft = SpinLength;
				SoundEngine.PlaySound(SoundID.Roar, npc.Center);
				npc.netUpdate = true;
			}
		}

		/// <summary>The freed head's Skeletron-style spinning chase.</summary>
		private void Spin(NPC npc)
		{
			SpinLeft--;
			npc.rotation += 0.45f;
			npc.dontTakeDamage = false;
			if (TargetOf(npc) == null)
				npc.TargetClosest();
			Player p = TargetOf(npc);
			if (p != null)
				npc.velocity = Vector2.Lerp(npc.velocity, (p.Center - npc.Center).SafeNormalize(Vector2.Zero) * 9.5f, 0.06f);
			if (Server && (SpinLeft == 0 || SpinLeft % 30 == 0))
				npc.netUpdate = true;
		}

		// ---- Empress of Light: her Sun Dance mends 7% of her life.

		private void Empress(NPC npc)
		{
			// Life read from sync on clients, so a client sees her mend too.
			if (lastLife > 0 && npc.life > lastLife)
				HealingUntil = Main.GameUpdateCount + 45;
			lastLife = npc.life;
			if (npc.ai[0] != 6f) {
				healed = 0f;
				return;
			}
			if (!Main.dedServ && Main.rand.NextBool(2)) {
				Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.GoldFlame, 0f, -2f, 100, default, 1.4f);
				d.noGravity = true;
			}
			if (!Server || healed >= SunDanceHeal * npc.lifeMax || npc.life >= npc.lifeMax)
				return;
			float step = SunDanceHeal * npc.lifeMax / SunDanceTicks;
			healed += step;
			healCarry += step;
			int whole = (int)healCarry;
			if (whole <= 0)
				return;
			healCarry -= whole;
			npc.life = Math.Min(npc.lifeMax, npc.life + whole);
			healShown += whole;
			if (++timer2 % 30 == 0) {
				npc.HealEffect(healShown);
				healShown = 0;
				npc.netUpdate = true;
			}
		}

		// ------------------------------------------------------------------ hits

		public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
		{
			if (npc.type is NPCID.TheDestroyer or NPCID.TheDestroyerBody or NPCID.TheDestroyerTail && On(npc) && DefensiveProbeUp())
				modifiers.FinalDamage *= 1f - DefensiveProbeCut;
		}

		public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
		{
			if (!OneShot(npc))
				return;
			int lethal = target.statLifeMax2 * 3;
			modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) => info.Damage = Math.Max(info.Damage, lethal);
		}

		public override void OnHitPlayer(NPC npc, Player target, Player.HurtInfo hurtInfo)
		{
			if (!On(npc))
				return;
			switch (ArmRuneType) {
				case RuneType.Ember: target.AddBuff(BuffID.OnFire, 180); break;
				case RuneType.Frost: target.AddBuff(BuffID.Frostburn, 180); target.AddBuff(BuffID.Chilled, 120); break;
				case RuneType.Storm: target.AddBuff(BuffID.Electrified, 120); break;
			}
			if (npc.type == NPCID.Probe && Probe == ProbeKind.Kamikaze) {
				SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.6f }, npc.Center);
				// The hit lands on the stung player's machine: a client tells the server.
				if (Main.netMode == NetmodeID.MultiplayerClient)
					Net.TerralayerNet.SendTrialsEvent(Net.TrialsEvent.Spent, npc.whoAmI);
				else
					SpendProbe(npc);
			}
		}

		/// <summary>A kamikaze probe spends itself on its hit.</summary>
		public static void SpendProbe(NPC npc)
		{
			if (npc.type != NPCID.Probe || !npc.TryGetGlobalNPC(out MasterGuardian g) || g.Probe != ProbeKind.Kamikaze)
				return;
			npc.life = 0;
			npc.HitEffect();
			npc.active = false;
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
		}

		public override void OnKill(NPC npc)
		{
			if (!TerralayerWorld.Active)
				return;
			var source = new EntitySource_Misc("TerralayerSecret");
			if (npc.type == NPCID.EyeofCthulhu && BlueFire) {
				Item.NewItem(source, npc.Hitbox, Content.Items.UniqueRuneItem.TypeFor(UniqueRune.Bluefire));
				Net.Chat.Announce(Loc.T("The Eye's blue flame gutters out, leaving a rune behind: Bluefire!"), new Color(120, 200, 255));
			}
			if (ArmRuneType is RuneType rune)
				Item.NewItem(source, npc.Hitbox, Content.Items.RuneItem.Create(rune, Rarity.Rare));
		}

		// ------------------------------------------------------------------ looks

		public override void DrawEffects(NPC npc, ref Color drawColor)
		{
			if (npc.type == NPCID.KingSlime && golden)
				drawColor = Color.Lerp(drawColor, new Color(255, 205, 60), 0.65f);
			else if (npc.type == NPCID.Probe && Probe != ProbeKind.None)
				drawColor = Color.Lerp(drawColor, ProbeColor(Probe), 0.6f);
			else if (ArmRuneType is RuneType rune)
				drawColor = Color.Lerp(drawColor, RuneDefs.Get(rune).Color, 0.45f);
			else if (npc.type == NPCID.TheDestroyer && On(npc) && !Main.dedServ && Main.rand.NextBool(2)) {
				Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Blood, 0f, 0f, 0, default, 1.3f);
				d.noGravity = true;
			}
		}

		/// <summary>Frames the King Slime's crown takes to dissolve once it turns to gold.</summary>
		public const int CrownDissolve = 75;

		private static ReLogic.Content.Asset<Texture2D> crownKept;

		/// <summary>
		/// A golden King Slime has no crown: vanilla draws it from Extra[39] after the body, so that texture is swapped for
		/// an empty one around the slime's draw (put back in PostDraw), and the crown is drawn here, sinking and fading into
		/// the gold over <see cref="CrownDissolve"/> frames.
		/// </summary>
		private void DissolveCrown(NPC npc, SpriteBatch sb, Vector2 screenPos, Color drawColor)
		{
			crownKept = TextureAssets.Extra[39];
			TextureAssets.Extra[39] = ModContent.Request<Texture2D>("Terralayer/Assets/Master/Empty");
			float t = (Main.GameUpdateCount - dissolveAt) / (float)CrownDissolve;
			if (t >= 1f || dissolveAt == 0)
				return;
			Texture2D crown = crownKept.Value;
			int frameH = TextureAssets.Npc[npc.type].Height() / Main.npcFrameCount[npc.type];
			float lift = (npc.frame.Y / Math.Max(1, frameH)) switch { 1 => -6f, 3 => 10f, 5 => 0f, _ => 2f };
			Vector2 at = npc.Center;
			at.Y += npc.gfxOffY - (70f - lift) * npc.scale + t * 30f * npc.scale; // sinks into the body
			Color c = Color.Lerp(drawColor, new Color(255, 205, 60), t) * (1f - t);
			var fx = npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
			sb.Draw(crown, at - screenPos, null, c, 0f, crown.Size() / 2f, new Vector2(1f + t * 0.3f, 1f - t * 0.6f), fx, 0f);
			if (!Main.gamePaused && Main.rand.NextBool(2)) {
				Dust d = Dust.NewDustDirect(at - crown.Size() / 2f, crown.Width, crown.Height, DustID.GoldCoin, 0f, 1.5f, 0, default, 1.2f);
				d.noGravity = true;
			}
		}

		public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			if (crownKept != null) {
				TextureAssets.Extra[39] = crownKept;
				crownKept = null;
			}
		}

		public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			if (npc.type == NPCID.KingSlime && golden && !npc.IsABestiaryIconDummy)
				DissolveCrown(npc, spriteBatch, screenPos, drawColor);
			if (npc.type == NPCID.Retinazer && On(npc))
				MasterHazards.DrawTwinsLine(spriteBatch, screenPos);
			if (npc.type == NPCID.TheDestroyer && On(npc)) {
				Texture2D glow = UI.GenTextures.Glow;
				float pulse = 0.6f + 0.4f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 8f);
				spriteBatch.Draw(glow, npc.Center - screenPos, null, new Color(255, 30, 30, 0) * pulse, 0f, glow.Size() / 2f, 1.3f, SpriteEffects.None, 0f);
			}
			return true;
		}

		// ------------------------------------------------------------------ sync

		public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
		{
			switch (npc.type) {
				case NPCID.EyeofCthulhu: bitWriter.WriteBit(BlueFire); break;
				case NPCID.SkeletronHand: binaryWriter.Write(ArmRune); break;
				case NPCID.Probe: binaryWriter.Write((byte)Probe); break;
				case NPCID.PlanterasTentacle: bitWriter.WriteBit(Detached); break;
				case NPCID.GolemHeadFree: binaryWriter.Write((short)SpinLeft); break;
				case NPCID.Retinazer:
					binaryWriter.Write(OrbitLeft);
					binaryWriter.Write(OrbitAngle);
					binaryWriter.Write(OrbitRadius);
					binaryWriter.Write(OrbitDir);
					break;
			}
		}

		public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
		{
			switch (npc.type) {
				case NPCID.EyeofCthulhu: BlueFire = bitReader.ReadBit(); break;
				case NPCID.SkeletronHand: ArmRune = binaryReader.ReadByte(); break;
				case NPCID.Probe: Probe = (ProbeKind)binaryReader.ReadByte(); break;
				case NPCID.PlanterasTentacle: Detached = bitReader.ReadBit(); break;
				case NPCID.GolemHeadFree: SpinLeft = binaryReader.ReadInt16(); break;
				case NPCID.Retinazer:
					OrbitLeft = binaryReader.ReadSingle();
					OrbitAngle = binaryReader.ReadSingle();
					OrbitRadius = binaryReader.ReadSingle();
					OrbitDir = binaryReader.ReadSByte();
					break;
			}
		}
	}

	/// <summary>
	/// 1.4: vanilla shots changed by a Master guardian fight. Spazmatism's cursed flames bounce; Retinazer's second-phase
	/// lasers are bigger; a high-damage probe's lasers hit twice as hard; Retinazer's heavy spread laser is big and slow.
	/// The kind travels with the projectile's sync, so every machine sizes and bounces it the same.
	/// </summary>
	public class MasterShot : GlobalProjectile
	{
		public enum Kind : byte { None, Bounce, Big, Hot, Heavy }

		public override bool InstancePerEntity => true;

		public Kind Mode;
		private bool sized;
		private int bounces;

		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
			lateInstantiation && entity.type is ProjectileID.CursedFlameHostile or ProjectileID.DeathLaser or ProjectileID.PinkLaser or ProjectileID.EyeLaser;

		public static void Mark(Projectile p, Kind kind)
		{
			if (!p.TryGetGlobalProjectile(out MasterShot s))
				return;
			s.Mode = kind;
			if (kind == Kind.Hot)
				p.damage *= 2;
			p.netUpdate = true;
		}

		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			if (source is not EntitySource_Parent { Entity: NPC npc } || !MasterGuardian.On(npc))
				return;
			if (npc.type == NPCID.Spazmatism && projectile.type == ProjectileID.CursedFlameHostile)
				Mark(projectile, Kind.Bounce);
			else if (npc.type == NPCID.Retinazer && npc.ai[0] == 3f && projectile.type == ProjectileID.DeathLaser)
				Mark(projectile, Kind.Big);
			else if (npc.type == NPCID.Probe && npc.TryGetGlobalNPC(out MasterGuardian g) && g.Probe == MasterGuardian.ProbeKind.HighDamage)
				Mark(projectile, Kind.Hot);
		}

		public override void PostAI(Projectile projectile)
		{
			if (sized || Mode is not (Kind.Big or Kind.Heavy))
				return;
			sized = true;
			float f = Mode == Kind.Big ? 1.7f : 1.5f;
			Vector2 c = projectile.Center;
			projectile.scale *= f;
			projectile.width = (int)(projectile.width * f);
			projectile.height = (int)(projectile.height * f);
			projectile.Center = c;
		}

		public override bool OnTileCollide(Projectile projectile, Vector2 oldVelocity)
		{
			if (Mode != Kind.Bounce || bounces >= MasterGuardian.SpazBounces)
				return true;
			bounces++;
			if (projectile.velocity.X != oldVelocity.X)
				projectile.velocity.X = -oldVelocity.X;
			if (projectile.velocity.Y != oldVelocity.Y)
				projectile.velocity.Y = -oldVelocity.Y;
			SoundEngine.PlaySound(SoundID.Item10 with { Volume = 0.4f }, projectile.Center);
			return false;
		}

		public override void OnHitPlayer(Projectile projectile, Player target, Player.HurtInfo info)
		{
			if (Mode == Kind.Heavy)
				target.AddBuff(BuffID.Ichor, 300);
		}

		public override Color? GetAlpha(Projectile projectile, Color lightColor) => Mode switch {
			Kind.Hot => new Color(255, 230, 90, 0),
			Kind.Heavy => new Color(255, 120, 60, 0),
			_ => null
		};

		public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter binaryWriter) => binaryWriter.Write((byte)Mode);

		public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader binaryReader) => Mode = (Kind)binaryReader.ReadByte();
	}

	/// <summary>
	/// 1.4: the hazards each player checks for themselves (hits land on the machine of the player hit): the Twins'
	/// electrified line, Plantera's stinging vines, Queen Slime's sticky floor.
	/// </summary>
	public class MasterHazards : ModPlayer
	{
		public const float TwinsReach = 1400f;
		public const float TwinsShare = 0.45f, VineShare = 0.3f;

		private static bool TwinsLine(out NPC ret, out NPC spaz)
		{
			ret = spaz = null;
			int r = NPC.FindFirstNPC(NPCID.Retinazer), s = NPC.FindFirstNPC(NPCID.Spazmatism);
			if (r < 0 || s < 0)
				return false;
			ret = Main.npc[r];
			spaz = Main.npc[s];
			return MasterGuardian.On(ret) && Vector2.Distance(ret.Center, spaz.Center) < TwinsReach;
		}

		private bool Crosses(Vector2 a, Vector2 b, float width)
		{
			float point = 0f;
			return Collision.CheckAABBvLineCollision(Player.position, Player.Size, a, b, width, ref point);
		}

		public override void PostUpdate()
		{
			if (Player.whoAmI != Main.myPlayer || Player.dead || !TerralayerWorld.Active)
				return;
			if (TwinsLine(out NPC ret, out NPC spaz) && !Player.immune && Crosses(ret.Center, spaz.Center, 14f)) {
				Player.Hurt(PlayerDeathReason.ByNPC(ret.whoAmI), Math.Max(1, (int)(ret.defDamage * TwinsShare)), Player.Center.X < ret.Center.X ? -1 : 1);
				Player.AddBuff(BuffID.Electrified, 90);
			}
			int plantera = NPC.FindFirstNPC(NPCID.Plantera);
			if (plantera >= 0 && MasterGuardian.On(Main.npc[plantera]) && !Player.immune) {
				NPC pl = Main.npc[plantera];
				for (int i = 0; i < Main.maxNPCs; i++) {
					NPC hook = Main.npc[i];
					if (!hook.active || hook.type != NPCID.PlanterasHook || !Crosses(pl.Center, hook.Center, 10f))
						continue;
					Player.Hurt(PlayerDeathReason.ByNPC(pl.whoAmI), Math.Max(1, (int)(pl.defDamage * VineShare)), Player.Center.X < pl.Center.X ? -1 : 1);
					Player.AddBuff(BuffID.Poisoned, 240);
					break;
				}
			}
		}

		/// <summary>Standing on Queen Slime's sticky ground halves your speed.</summary>
		public bool OnSticky()
		{
			if (MasterGuardian.Sticky.Count == 0 || Player.velocity.Y != 0f)
				return false;
			int y = (int)((Player.Bottom.Y + 4f) / 16f);
			for (int x = (int)(Player.position.X / 16f); x <= (int)((Player.position.X + Player.width - 1) / 16f); x++)
				if (MasterGuardian.IsSticky(x, y))
					return true;
			return false;
		}

		public override void PostUpdateRunSpeeds()
		{
			if (!TerralayerWorld.Active || !OnSticky())
				return;
			Player.maxRunSpeed *= 0.45f;
			Player.accRunSpeed *= 0.45f;
			Player.runAcceleration *= 0.5f;
			if (!Main.dedServ && Main.rand.NextBool(4)) {
				Dust d = Dust.NewDustDirect(new Vector2(Player.position.X, Player.Bottom.Y - 4f), Player.width, 6, DustID.PinkSlime, 0f, -1f, 100, new Color(255, 120, 220), 1.1f);
				d.velocity *= 0.3f;
			}
		}

		/// <summary>A crackling cyan current between the Twins, drawn before Retinazer.</summary>
		public static void DrawTwinsLine(SpriteBatch sb, Vector2 screenPos)
		{
			if (!TwinsLine(out NPC ret, out NPC spaz))
				return;
			Texture2D px = TextureAssets.MagicPixel.Value;
			var src = new Rectangle(0, 0, 1, 1);
			Vector2 a = ret.Center, b = spaz.Center;
			const int Segments = 14;
			var rng = new Random((int)(Main.GameUpdateCount / 3));
			Vector2 normal = (b - a).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
			Vector2 prev = a;
			for (int i = 1; i <= Segments; i++) {
				Vector2 next = Vector2.Lerp(a, b, i / (float)Segments);
				if (i < Segments)
					next += normal * (float)(rng.NextDouble() * 16 - 8);
				Vector2 d = next - prev;
				float rot = d.ToRotation();
				sb.Draw(px, prev - screenPos, src, new Color(80, 220, 255, 0) * 0.5f, rot, new Vector2(0f, 0.5f), new Vector2(d.Length(), 8f), SpriteEffects.None, 0f);
				sb.Draw(px, prev - screenPos, src, new Color(220, 255, 255, 0), rot, new Vector2(0f, 0.5f), new Vector2(d.Length(), 2.5f), SpriteEffects.None, 0f);
				prev = next;
			}
			Lighting.AddLight(Vector2.Lerp(a, b, 0.5f), 0.2f, 0.6f, 0.8f);
		}
	}

	/// <summary>1.4: draws Queen Slime's sticky ground, and forgets it once no Master fight is on.</summary>
	public class MasterDraw : ModSystem
	{
		public override void PostUpdateWorld()
		{
			if (!MasterGuardian.Fight && MasterGuardian.Sticky.Count > 0 && !MasterGuardian.DevAnywhere)
				MasterGuardian.Sticky.Clear();
		}

		public override void PostUpdateEverything()
		{
			// Clients don't run PostUpdateWorld.
			if (Main.netMode == NetmodeID.MultiplayerClient && !MasterGuardian.Fight && MasterGuardian.Sticky.Count > 0)
				MasterGuardian.Sticky.Clear();
		}

		public override void OnWorldUnload()
		{
			MasterGuardian.Sticky.Clear();
			MasterGuardian.DevAnywhere = false;
		}

		public override void PostDrawTiles()
		{
			if (MasterGuardian.Sticky.Count == 0)
				return;
			Texture2D px = TextureAssets.MagicPixel.Value;
			var src = new Rectangle(0, 0, 1, 1);
			Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
			foreach (var (at, until) in MasterGuardian.Sticky) {
				if (until <= Main.GameUpdateCount)
					continue;
				Vector2 pos = new Vector2(at.X * 16f, at.Y * 16f - 3f) - Main.screenPosition;
				if (pos.X < -16 || pos.Y < -16 || pos.X > Main.screenWidth + 16 || pos.Y > Main.screenHeight + 16)
					continue;
				float fade = Math.Min(1f, (until - Main.GameUpdateCount) / 120f);
				Color c = Lighting.GetColor(at.X, at.Y - 1).MultiplyRGB(new Color(255, 120, 220)) * (0.75f * fade);
				Main.spriteBatch.Draw(px, pos, src, c, 0f, Vector2.Zero, new Vector2(16f, 5f), SpriteEffects.None, 0f);
			}
			Main.spriteBatch.End();
		}
	}

	/// <summary>
	/// 1.4: the Empress of Light's boss bar turns green while her Sun Dance mends her. The bar's two fill rows of the
	/// vanilla sheet are copied once with red and green swapped, and that copy is drawn in place of the sheet.
	/// </summary>
	public class MasterBossBar : GlobalBossBar
	{
		private static Texture2D green;

		public override bool PreDraw(SpriteBatch spriteBatch, NPC npc, ref BossBarDrawParams drawParams)
		{
			if (npc.type == NPCID.HallowBoss && npc.TryGetGlobalNPC(out MasterGuardian g) && g.Healing && GreenOf(drawParams.BarTexture) is Texture2D t)
				drawParams.BarTexture = t;
			return true;
		}

		private static Texture2D GreenOf(Texture2D sheet)
		{
			if (green != null && !green.IsDisposed)
				return green;
			if (sheet == null)
				return null;
			var data = new Color[sheet.Width * sheet.Height];
			sheet.GetData(data);
			int rowH = sheet.Height / 6;
			// Rows 1 (the fill's leading edge) and 2 (the fill) of six.
			for (int y = rowH; y < rowH * 3; y++)
				for (int x = 0; x < sheet.Width; x++) {
					Color c = data[y * sheet.Width + x];
					data[y * sheet.Width + x] = new Color(c.G, c.R, c.B / 2, c.A);
				}
			green = new Texture2D(Main.graphics.GraphicsDevice, sheet.Width, sheet.Height);
			green.SetData(data);
			return green;
		}

		public override void Unload()
		{
			var t = green;
			green = null;
			if (t != null)
				Main.QueueMainThreadAction(t.Dispose);
		}
	}
}
