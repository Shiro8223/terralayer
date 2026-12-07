using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.Config;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using System.IO;
using Microsoft.Xna.Framework.Graphics;

namespace Terralayer.Common.Depths
{
	/// <summary>What makes a champion dangerous, shown as the colour of its aura.</summary>
	public enum ChampionAffix : byte
	{
		Brutal,       // hits much harder (red)
		Armored,      // heavy defense and takes 20% less damage (steel blue)
		Vampiric,     // heals when it hits you (magenta)
		Regenerating, // steadily regains life (green)
		Count
	}

	/// <summary>
	/// Tags Depths enemies (room, champion, guardian), pays out gold, and enforces the world rules for NPCs:
	/// no natural spawns, no vanilla townsfolk, no bosses that Terralayer didn't summon.
	/// </summary>
	public class DepthsNPC : GlobalNPC
	{
		public override bool InstancePerEntity => true;

		public bool FromDepths;
		public bool Guardian;
		public bool Champion;
		public bool Mimic;
		public bool Trial;
		public ChampionAffix Affix;
		/// <summary>1.4: more affixes stacked on top of <see cref="Affix"/> (bit per affix): the Colosseum's Paladins.</summary>
		public byte Affixes;
		/// <summary>1.4: a Paladin of the Colosseum. Never despawns; the Colosseum removes them itself.</summary>
		public bool Gladiator;

		/// <summary>Does this champion carry the affix (as its own or stacked)?</summary>
		public bool Has(ChampionAffix a) => Champion && (Affix == a || (Affixes & (1 << (int)a)) != 0);

		/// <summary>Every affix this champion carries, its own first.</summary>
		public IEnumerable<ChampionAffix> AllAffixes()
		{
			if (!Champion)
				yield break;
			yield return Affix;
			for (int i = 0; i < (int)ChampionAffix.Count; i++)
				if (i != (int)Affix && (Affixes & (1 << i)) != 0)
					yield return (ChampionAffix)i;
		}

		/// <summary>The aura colour: a stacked champion cycles through its affixes' colours.</summary>
		public Color AuraColor()
		{
			if (Affixes == 0)
				return AffixColor(Affix);
			var all = new List<ChampionAffix>(AllAffixes());
			float t = Main.GlobalTimeWrappedHourly * 1.5f % all.Count;
			int i = (int)t;
			return Color.Lerp(AffixColor(all[i]), AffixColor(all[(i + 1) % all.Count]), t - i);
		}
		/// <summary>Secret quests: a pirate of the siege; the rare Hallowed Mimic that carries the Key of Light.</summary>
		public bool Pirate;
		public bool HallowedMimic;
		/// <summary>What the enemy was worth when the Depths spawned it; bonus gold is based on this alone.</summary>
		public float SpawnValue;
		public int Room = -1;
		public int Floor;
		/// <summary>How much the floor balance scaled this enemy's contact damage; its projectiles follow suit.</summary>
		public float DamageRatio = 1f;
		private bool grown;

		/// <summary>
		/// 1.3: a freshly spawned enemy in the Depths materialises over 1.25 seconds (fading in, glittering) and can't
		/// hurt you, by touch or shot, until it's done. With safe spawn distances, nothing spawns into an unreactable hit.
		/// Counted per machine from the moment this NPC exists there, so it works the same in multiplayer.
		/// </summary>
		public const int SpawnGrace = 75;
		public int Age;
		private bool graceChecked, graceEligible;

		/// <summary>Also true before the NPC's first AI tick: players update first, and could otherwise be hit on frame one.</summary>
		public bool InGrace => (graceEligible || !graceChecked) && Age < SpawnGrace;

		/// <summary>Climbing spiders swap forms (which resets these fields) every time they reach or leave a wall.</summary>
		private static readonly HashSet<int> Climbers = new() {
			NPCID.WallCreeper, NPCID.WallCreeperWall, NPCID.JungleCreeper, NPCID.JungleCreeperWall, NPCID.BlackRecluse,
			NPCID.BlackRecluseWall, NPCID.BloodCrawler, NPCID.BloodCrawlerWall, NPCID.DesertScorpionWalk, NPCID.DesertScorpionWall,
		};

		private void UpdateGrace(NPC npc)
		{
			if (!graceChecked) {
				graceChecked = true;
				graceEligible = TerralayerWorld.Active && !npc.friendly && !npc.townNPC && !Climbers.Contains(npc.type)
					&& DepthsSystem.Instance.Plan?.RoomAt(npc.Center.ToTileCoordinates()) != null;
			}
			if (Age < SpawnGrace)
				Age++;
		}

		public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot) => !InGrace;

		/// <summary>Materialising: fades in from a third of its opacity.</summary>
		public override Color? GetAlpha(NPC npc, Color drawColor) =>
			InGrace ? drawColor * (0.3f + 0.7f * Age / SpawnGrace) : null;

		public const float ChampionScale = 1.3f;

		// ------------------------------------------------------------------ 1.3.3: the kamikaze bee

		/// <summary>How much harder a champion bee's sting hits on top of a champion's damage (it spends itself on it).</summary>
		public const float KamikazeImpact = 2.5f;

		/// <summary>Chance a kamikaze bee shot down drops the Garland, vanilla's flower crown.</summary>
		public const float FlowerCrownChance = 0.25f;

		public static bool IsBee(int type) => type is NPCID.Bee or NPCID.BeeSmall;

		/// <summary>
		/// A champion bee. Vanilla bees are fragile and mixed up in other NPCs' fights (bees and every other NPC hurt each
		/// other on contact), so a champion bee used to die almost at once. Now only players can hurt it, it's always
		/// hostile, and it's a kamikaze: a rare, fast, very hard sting that spends it (no prize). Shoot it down first.
		/// </summary>
		public bool Kamikaze(NPC npc) => Champion && IsBee(npc.type);

		/// <summary>Set when a kamikaze bee spends itself on a sting: it leaves no prize.</summary>
		public bool Spent;

		/// <summary>1.3.3: the Empress of Light of the Court (1 = night, 2 = day). Server side.</summary>
		public byte CourtPhase;

		public override void Load() => On_NPC.Transform += Transform;

		/// <summary>
		/// 1.3.3: NPC.Transform runs SetDefaults, which wipes every GlobalNPC's fields. Enemies that change form (Lihzahrds
		/// dropping to all fours at half life, creepers climbing onto walls) used to lose everything Terralayer knew about
		/// them: a Lihzahrd champion stopped being a champion, its life pool and its prize went with it. Now the new form
		/// keeps its tags, its life and wounds, its value and (rescaled for its new body) its floor and champion stats.
		/// </summary>
		private static void Transform(On_NPC.orig_Transform orig, NPC self, int newType)
		{
			if (!TerralayerWorld.Active || !self.TryGetGlobalNPC(out DepthsNPC current) || !(current.FromDepths || current.Pirate || current.HallowedMimic)) {
				orig(self, newType);
				return;
			}
			var old = (DepthsNPC)current.MemberwiseClone(); // a copy: SetDefaults may reset the instance itself
			int life = self.life, lifeMax = self.lifeMax;
			float value = self.value;
			orig(self, newType);
			if (!self.active || self.type != newType || !self.TryGetGlobalNPC(out DepthsNPC g))
				return;

			g.FromDepths = old.FromDepths;
			g.Guardian = old.Guardian;
			g.Champion = old.Champion;
			g.Mimic = old.Mimic;
			g.Trial = old.Trial;
			g.Affix = old.Affix;
			g.Affixes = old.Affixes;
			g.Gladiator = old.Gladiator;
			g.Pirate = old.Pirate;
			g.HallowedMimic = old.HallowedMimic;
			g.SpawnValue = old.SpawnValue;
			g.Room = old.Room;
			g.Floor = old.Floor;
			g.DamageRatio = old.DamageRatio;
			g.Age = old.Age;
			g.graceChecked = old.graceChecked;
			g.graceEligible = old.graceEligible;

			// Damage and defence come from the new body, scaled into the floor's band like any room enemy.
			if (g.FromDepths && !g.Guardian && !g.Mimic)
				g.DamageRatio = FloorBalance.Apply(self, g.Floor, DepthsSystem.Instance.FloorLifeMult, (g.Trial ? 1f : TerralayerConfig.Instance.EnemyStrength) * DepthsSystem.Instance.DifficultyStrength);
			self.lifeMax = Math.Max(1, lifeMax);
			self.life = Math.Clamp(life, 1, self.lifeMax);
			self.value = value;
			if (g.Champion)
				DepthsSystem.ApplyChampionStats(self, g.Floor);
			self.netUpdate = true;
		}

		public static string AffixName(ChampionAffix a) => a switch {
			ChampionAffix.Brutal => Loc.T("Brutal"),
			ChampionAffix.Armored => Loc.T("Armored"),
			ChampionAffix.Vampiric => Loc.T("Vampiric"),
			_ => Loc.T("Regenerating"),
		};

		public static Color AffixColor(ChampionAffix a) => a switch {
			ChampionAffix.Brutal => new Color(255, 70, 40),
			ChampionAffix.Armored => new Color(120, 175, 255),
			ChampionAffix.Vampiric => new Color(215, 40, 150),
			_ => new Color(80, 255, 120)
		};

		/// <summary>Makes an NPC bigger, hitbox and all, keeping its feet where they were.</summary>
		public static void Grow(NPC npc, float factor)
		{
			var g = npc.GetGlobalNPC<DepthsNPC>();
			if (g.grown)
				return;
			g.grown = true;
			Vector2 bottom = npc.Bottom;
			npc.scale *= factor;
			npc.width = (int)(npc.width * factor);
			npc.height = (int)(npc.height * factor);
			npc.Bottom = bottom;
		}

		/// <summary>The secret bosses Terralayer summons outside the Depths: the Moon Lord (every part) and Duke Fishron.</summary>
		public static bool IsSecretBoss(NPC npc) => npc.type is NPCID.MoonLordCore or NPCID.MoonLordHead or NPCID.MoonLordHand
			or NPCID.MoonLordFreeEye or NPCID.DukeFishron;

		/// <summary>
		/// Room enemies never despawn: you can fall back and come back to finish the fight. Nor do the secret bosses while
		/// their fight is on (vanilla's despawn timer was pulling them mid-fight); Terralayer removes them itself when
		/// everyone leaves or dies (the Moon Lord withdraws), and Duke Fishron goes back to vanilla rules once nobody is at sea.
		/// </summary>
		public override bool CheckActive(NPC npc)
		{
			if (!TerralayerWorld.Active)
				return true;
			if (CourtPhase > 0)
				return !Secrets.EmpressCourt.Instance.Active; // the Court removes her itself
			if (FromDepths && !Guardian || Gladiator)
				return false;
			if (npc.type == NPCID.DukeFishron)
				return !Secrets.SecretEvents.SomeoneAtSea();
			if (IsSecretBoss(npc))
				return TerralayerWorld.Instance.Moon is not (TerralayerWorld.MoonState.Countdown or TerralayerWorld.MoonState.Fighting);
			return true;
		}

		public override void OnSpawn(NPC npc, IEntitySource source)
		{
			if (!TerralayerWorld.Active || DepthsSystem.Spawning)
				return;

			bool vanillaTownsfolk = npc.townNPC && npc.ModNPC == null;
			// Duke Fishron is welcome at the hidden sea (baited there); any other stray boss is not.
			bool strayBoss = npc.boss && source is not EntitySource_Parent
				&& !(npc.type == NPCID.DukeFishron && Secrets.SecretEvents.SomeoneAtSea());
			// 1.3.4.1: never vanilla's Dungeon Guardian (the 9999-damage skull for pre-Skeletron dungeon visitors). The
			// Depths' dungeon walls count as a Dungeon and a Terralayer world never downs Skeletron.
			if (vanillaTownsfolk || strayBoss || npc.type == NPCID.DungeonGuardian) {
				npc.active = false;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
			}
		}

		public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
		{
			if (TerralayerWorld.Active)
				maxSpawns = 0;
		}

		public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
		{
			if (TerralayerWorld.Active)
				pool.Clear();
		}

		public override void ModifyTypeName(NPC npc, ref string typeName)
		{
			if (Kamikaze(npc))
				typeName = Loc.T("{0} Kamikaze {1}", AffixName(Affix), typeName);
			else if (Champion)
				typeName = Loc.T("{0} Champion {1}", string.Join(" ", System.Linq.Enumerable.Select(AllAffixes(), AffixName)), typeName);
		}

		/// <summary>1.3.3: no champion can be hurt by other NPCs (vanilla bees sting everything they touch). Its prize is yours to win.</summary>
		public override bool CanBeHitByNPC(NPC npc, NPC attacker) => !Champion;

		/// <summary>A kamikaze bee saves its sting for players.</summary>
		public override bool CanHitNPC(NPC npc, NPC target) => !Kamikaze(npc);

		/// <summary>A kamikaze bee is only hurt by players' attacks: not traps, not other monsters' shots.</summary>
		public override bool? CanBeHitByProjectile(NPC npc, Projectile projectile)
		{
			if (GolemShielded(npc))
				return false;
			if (!Kamikaze(npc))
				return null;
			bool players = projectile.friendly && !projectile.hostile && !projectile.npcProj && !projectile.trap
				&& projectile.owner >= 0 && projectile.owner < Main.maxPlayers;
			return players ? null : false;
		}

		/// <summary>Wisps of the affix colour rising off a champion.</summary>
		public override void DrawEffects(NPC npc, ref Color drawColor)
		{
			if (InGrace && Main.rand.NextBool(2)) {
				Dust m = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.MagicMirror, 0f, -1f, 120, default, 1.1f);
				m.noGravity = true;
				m.velocity *= 0.5f;
			}
			if (!Champion || !Main.rand.NextBool(2))
				return;
			Vector2 at = npc.Center + Main.rand.NextVector2CircularEdge(npc.width * 0.7f, npc.height * 0.6f);
			Dust d = Dust.NewDustPerfect(at, DustID.RainbowMk2, new Vector2(0f, -Main.rand.NextFloat(0.6f, 1.6f)), 0, AuraColor(), 1.1f);
			d.noGravity = true;
			d.fadeIn = 0.5f;
		}

		/// <summary>The aura: a pulsing glow in the affix colour behind the champion.</summary>
		public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			if (!Champion)
				return true;
			Texture2D glow = UI.GenTextures.Glow;
			Color c = AuraColor();
			float pulse = 0.75f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 4f + npc.whoAmI);
			float size = Math.Max(npc.width, npc.height) * 2.6f / glow.Width;
			Vector2 at = npc.Center - screenPos + new Vector2(0f, npc.gfxOffY);
			spriteBatch.Draw(glow, at, null, new Color(c.R, c.G, c.B, 0) * (0.55f * pulse), 0f, glow.Size() / 2f, size * pulse, SpriteEffects.None, 0f);
			spriteBatch.Draw(glow, at, null, new Color(c.R, c.G, c.B, 0) * 0.35f, 0f, glow.Size() / 2f, size * 0.6f, SpriteEffects.None, 0f);
			return true;
		}

		public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
		{
			// Anything that strikes the shielded Golem body directly (not through a hit check) does next to nothing.
			if (GolemShielded(npc)) {
				modifiers.SetMaxDamage(1);
				modifiers.HideCombatText();
				modifiers.DisableKnockback();
			}
			if (Has(ChampionAffix.Armored))
				modifiers.FinalDamage *= 0.8f;
		}

		public override void OnHitPlayer(NPC npc, Player target, Player.HurtInfo hurtInfo)
		{
			if (Kamikaze(npc)) {
				Detonate(npc);
				return;
			}
			if (!Has(ChampionAffix.Vampiric) || Main.netMode == NetmodeID.MultiplayerClient)
				return;
			int heal = Math.Max(1, npc.lifeMax / 12);
			npc.life = Math.Min(npc.lifeMax, npc.life + heal);
			npc.HealEffect(heal);
			npc.netUpdate = true;
		}

		/// <summary>The kamikaze bee's sting spends it: a burst of honey and it's gone, with no prize.</summary>
		private void Detonate(NPC npc)
		{
			Spent = true;
			SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.6f, Pitch = 0.4f }, npc.Center);
			SoundEngine.PlaySound(SoundID.NPCDeath1, npc.Center);
			if (Main.netMode != NetmodeID.Server)
				for (int i = 0; i < 24; i++) {
					Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, i % 3 == 0 ? DustID.Torch : DustID.Honey, 0f, 0f, 0, default, 1.4f);
					d.velocity = Main.rand.NextVector2Circular(5f, 5f);
					d.noGravity = true;
				}
			// 1.4 fix: stings land on the stung player's machine, so in multiplayer the server never heard of it and
			// the bee lived on. Now that client tells the server.
			if (Main.netMode == NetmodeID.MultiplayerClient) {
				Net.TerralayerNet.SendTrialsEvent(Net.TrialsEvent.Spent, npc.whoAmI);
				return;
			}
			npc.life = 0;
			npc.active = false;
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
		}

		/// <summary>The server's half of a kamikaze bee's sting, reported by the client it stung.</summary>
		public static void SpendOnServer(NPC npc)
		{
			if (!npc.TryGetGlobalNPC(out DepthsNPC g) || !g.Kamikaze(npc) || g.Spent)
				return;
			g.Spent = true;
			npc.life = 0;
			npc.active = false;
			NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
		}

		private int stuckTicks;
		private Vector2 stuckAnchor;

		/// <summary>
		/// Failsafe: a walking room enemy wedged inside solid tiles (a slime jumping into a wall, a champion that grew
		/// against one) for a second and a half is moved back to open floor in its room.
		/// 1.3.4 fix: this used vanilla's Collision.SolidCollision, which counts a sloped tile as a full block. Every room
		/// is slope-smoothed, so an enemy standing on a slope for a second "was stuck" and teleported to a fresh spot,
		/// hurt as it was. Now only the middle of its body counts, only full unsloped blocks count, and an enemy that's
		/// still getting about isn't stuck.
		/// </summary>
		private void CheckStuck(NPC npc)
		{
			if (!FromDepths || Guardian || npc.noTileCollide || Main.netMode == NetmodeID.MultiplayerClient
				|| (Main.GameUpdateCount + (uint)npc.whoAmI) % 6 != 0)
				return;
			if (!Buried(npc)) {
				stuckTicks = 0;
				return;
			}
			if (stuckTicks == 0)
				stuckAnchor = npc.Center;
			else if (Vector2.Distance(npc.Center, stuckAnchor) > 24f) {
				stuckTicks = 0; // it's moving: it can get itself out
				return;
			}
			stuckTicks += 6;
			if (stuckTicks >= 90) {
				stuckTicks = 0;
				DepthsSystem.Instance.Unstick(npc, Room);
			}
		}

		/// <summary>Is the core of the NPC's body (its middle half each way) inside a full, unsloped solid block?</summary>
		private static bool Buried(NPC npc)
		{
			int insetX = Math.Max(2, npc.width / 4), insetY = Math.Max(2, npc.height / 4);
			int x0 = (int)((npc.position.X + insetX) / 16f), x1 = (int)((npc.position.X + npc.width - insetX) / 16f);
			int y0 = (int)((npc.position.Y + insetY) / 16f), y1 = (int)((npc.position.Y + npc.height - insetY) / 16f);
			for (int x = x0; x <= x1; x++)
				for (int y = y0; y <= y1; y++) {
					if (!WorldGen.InWorld(x, y))
						continue;
					Tile t = Main.tile[x, y];
					if (t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType]
						&& t.Slope == SlopeType.Solid && !t.IsHalfBlock)
						return true;
				}
			return false;
		}

		// ---- 1.3.3: guardians fight with their Expert / Master attacks on harder descents ----
		// 1.3.5: one step up. Expert descents bring vanilla's Master Mode attacks (Master descents too, until they get
		// mechanics of their own). Their strength (2x / 4x life and damage) is unchanged, in DifficultyDefs.
		// Vanilla bosses choose their moves from Main.expertMode / masterMode, i.e. the world's own difficulty, and a
		// Terralayer world is a Normal world. Around a guardian's AI, vanilla's own per-frame override (the one Journey
		// mode's difficulty slider uses) is switched on, then put back: the world file is never touched, and vanilla
		// clears the override itself every frame anyway. Damage taken still follows the world's (Normal) rules.
		private static readonly System.Reflection.FieldInfo ExpertOverride =
			typeof(Main).GetField("_overrideForExpertMode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		private static readonly System.Reflection.FieldInfo MasterOverride =
			typeof(Main).GetField("_overrideForMasterMode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		private static bool modeSwapped;
		private static object savedExpert, savedMaster;

		/// <summary>A guardian (or a segment of one, like the Eater of Worlds' body) on a Depths floor.</summary>
		private static bool IsGuardianBody(NPC npc)
		{
			if (!npc.TryGetGlobalNPC(out DepthsNPC g))
				return false;
			if (g.Guardian)
				return true;
			if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active
				&& Main.npc[npc.realLife].TryGetGlobalNPC(out DepthsNPC head) && head.Guardian)
				return true;
			return npc.boss && g.FromDepths;
		}

		// ---- 1.3.4: casters keep their rhythm ----
		// Vanilla sets a caster's timer (ai[0]) to 400 on every hit, which is past all its casting points (100-300) and
		// short of its teleport (650). Kept under fire, a Dark Caster in the Forbidden Library never cast and never
		// teleported: stun-locked. In the Depths the hit reset is undone, so casters fire on schedule and teleport
		// every ~11 seconds whatever you do. (Rune Wizards and the other special casters keep vanilla's rules.)
		private float lastCasterTimer = -1f;

		private static bool PlainCaster(NPC npc) => npc.aiStyle == NPCAIStyleID.Caster && npc.type is not (NPCID.RuneWizard or 283 or 284 or 533);

		private void UnstunCaster(NPC npc)
		{
			if (!FromDepths || !PlainCaster(npc) || Main.netMode == NetmodeID.MultiplayerClient)
				return;
			// A natural tick only reaches 400 from 399; anything else that lands on 400 was a hit.
			if (npc.ai[0] == 400f && lastCasterTimer >= 1f && lastCasterTimer != 399f) {
				npc.ai[0] = lastCasterTimer;
				npc.netUpdate = true;
			}
		}

		// ---- 1.3.4.1: guardians never see daylight ----
		// Skeletron turns into the Dungeon Guardian (1000 contact damage, 9999 defense, homing) the moment it thinks it's
		// day, and the Empress of Light enrages into one-hit kills. The server holds midnight during a guardian fight, but
		// each machine runs these AIs (and every client works out its own contact damage) by its own clock, which could
		// be a day clock: the fight started at noon and the night hadn't reached that client yet, a time sync lagged, or
		// the hold was lifted. Rarely, Skeletron came out enraged and killed in a hit or two. Now every guardian (not the
		// Empress's Court, which wants its daytime fight) runs its AI at night on every machine, and an enraged
		// Skeletron guardian is calmed back down.
		private static bool daySwapped;
		private static bool savedDayTime;

		private static bool HoldNight(NPC npc) => TerralayerWorld.Active && npc.TryGetGlobalNPC(out DepthsNPC g) && g.CourtPhase == 0 && IsGuardianBody(npc);

		private static void RestoreDay()
		{
			if (!daySwapped)
				return;
			Main.dayTime = savedDayTime;
			daySwapped = false;
		}

		/// <summary>
		/// 1.3.4.1: the Golem's body takes no damage while its head is still attached (vanilla's rule, which a Quake
		/// rune's eruption landing on the head was getting round). Checked on every machine.
		/// </summary>
		public static bool GolemShielded(NPC npc) => npc.type == NPCID.Golem && NPC.AnyNPCs(NPCID.GolemHead);

		public override bool? CanBeHitByItem(NPC npc, Player player, Item item) => GolemShielded(npc) ? false : null;

		public override bool PreAI(NPC npc)
		{
			UnstunCaster(npc);
			if (TerralayerWorld.Active && npc.type == NPCID.DungeonGuardian) {
				// A Dungeon Guardian that slipped in anyway is gone at once (see OnSpawn).
				npc.active = false;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
				return false;
			}
			if (HoldNight(npc)) {
				savedDayTime = Main.dayTime;
				Main.dayTime = false;
				daySwapped = true;
				// Skeletron's ai[1] == 2 is its daylight rage; a guardian never has a reason for it.
				if (npc.type == NPCID.SkeletronHead && npc.ai[1] == 2f) {
					npc.ai[1] = 0f;
					npc.ai[2] = 0f;
					npc.damage = npc.defDamage;
					npc.defense = npc.defDefense;
					npc.netUpdate = true;
				}
			}
			if (GolemShielded(npc))
				npc.dontTakeDamage = true;
			if (ExpertOverride == null || MasterOverride == null || !TerralayerWorld.Active)
				return true;
			DungeonDifficulty d = DepthsSystem.Instance.Difficulty;
			if (d == DungeonDifficulty.Normal || !IsGuardianBody(npc))
				return true;
			savedExpert = ExpertOverride.GetValue(null);
			savedMaster = MasterOverride.GetValue(null);
			ExpertOverride.SetValue(null, (bool?)true);
			MasterOverride.SetValue(null, (bool?)DifficultyDefs.MasterAI(d));
			modeSwapped = true;
			return true;
		}

		private static void RestoreMode()
		{
			if (!modeSwapped)
				return;
			ExpertOverride.SetValue(null, savedExpert);
			MasterOverride.SetValue(null, savedMaster);
			modeSwapped = false;
		}

		public override void PostAI(NPC npc)
		{
			RestoreMode();
			RestoreDay();
			if (GolemShielded(npc))
				npc.dontTakeDamage = true;
			if (FromDepths && PlainCaster(npc))
				lastCasterTimer = npc.ai[0];
			if (Kamikaze(npc)) {
				npc.friendly = false; // a friendly bee that becomes a champion turns on you
				npc.dontTakeDamageFromHostiles = true;
			}
			UpdateGrace(npc);
			CheckStuck(npc);
			// Slimes carry nothing down here (vanilla stuffs a Golden Key, a bomb or a potion inside some of them).
			if (TerralayerWorld.Active && npc.aiStyle == NPCAIStyleID.Slime && npc.ai[1] > 0 && Main.netMode != NetmodeID.MultiplayerClient) {
				npc.ai[1] = 0;
				npc.netUpdate = true;
			}
			if (!Has(ChampionAffix.Regenerating) || Main.netMode == NetmodeID.MultiplayerClient)
				return;
			if (npc.life < npc.lifeMax && (Main.GameUpdateCount + npc.whoAmI) % 60 == 0) {
				int heal = Math.Max(1, npc.lifeMax / 240);
				npc.life = Math.Min(npc.lifeMax, npc.life + heal);
				npc.HealEffect(heal);
			}
		}

		/// <summary>Clients need to know a champion is one, to draw its aura and size.</summary>
		public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
		{
			bitWriter.WriteBit(Champion);
			if (Champion) {
				binaryWriter.Write((byte)Affix);
				binaryWriter.Write(Affixes);
			}
		}

		public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
		{
			bool champion = bitReader.ReadBit();
			if (!champion)
				return;
			Champion = true;
			Affix = (ChampionAffix)binaryReader.ReadByte();
			Affixes = binaryReader.ReadByte();
			Grow(npc, ChampionScale);
		}

		/// <summary>1.4: Midas + Fortune's chance per gilded kill to drop Refinement Shards.</summary>
		public const double MidasShardChance = 0.35;

		/// <summary>1.4: a Hoplite's chance to drop the floor-1 Colosseum torch.</summary>
		public const double HopliteTorchChance = 0.04;

		public override void OnKill(NPC npc)
		{
			if (!TerralayerWorld.Active)
				return;

			var depths = DepthsSystem.Instance;
			if (Guardian)
				depths.OnGuardianKilled();
			if (npc.type == NPCID.MoonLordCore)
				TerralayerWorld.Instance.OnMoonLordSlain();
			if (CourtPhase > 0)
				Secrets.EmpressCourt.Instance.OnEmpressSlain(npc, CourtPhase);
			if (FromDepths && !Guardian && npc.lastInteraction is >= 0 and < Main.maxPlayers && Main.player[npc.lastInteraction].active)
				Main.player[npc.lastInteraction].GetModPlayer<Speedrun.SpeedrunPlayer>().OnKill();
			// 1.3.4.1: a champion counts for every Slayer quest on the descent, not just the last hitter's.
			if (Champion && !Spent)
				Quests.QuestPlayer.ChampionSlain();
			if (!Guardian)
				depths.OnEnemyKilled(FromDepths ? Room : -1, npc.whoAmI);
			if (Pirate)
				Secrets.SecretEvents.Instance.OnPirateKilled();
			if (npc.type == NPCID.DukeFishron && Secrets.OceanArena.InReach(npc.Center))
				Secrets.SecretEvents.Instance.OnDukeSlain();
			// 1.3.6: Duke Fishron alone carries the secret Tide Sigil.
			if (npc.type == NPCID.DukeFishron)
				Item.NewItem(new EntitySource_Misc("TerralayerSecret"), npc.Hitbox, Content.Items.SigilItem.Create(SigilKind.Tide, RarityDefs.Roll(1)));
			// 1.4: the Colosseum's floor-5 torch comes from the Golem guardian.
			if (Guardian && npc.type == NPCID.Golem)
				Item.NewItem(new EntitySource_Misc("TerralayerSecret"), npc.Hitbox, Content.Items.ColosseumTorch.TypeFor(Content.Items.TorchKind.Temple));
			if (HallowedMimic) {
				Item.NewItem(new EntitySource_Misc("TerralayerSecret"), npc.Hitbox, ItemID.LightKey);
				Net.Chat.Announce(Loc.T("The Hallowed Mimic drops a Key of Light. Something, somewhere, is waiting to be unlocked..."), new Color(255, 180, 255));
			}

			if (npc.friendly || npc.townNPC || npc.lifeMax <= 5 || npc.value <= 0)
				return;

			// Gold find (heir traits, Fortune, the run streak) adds coins on top of the normal drop: based on what the
			// enemy was worth when it spawned (never on coins it picked up) and capped at double.
			npc.extraValue = 0;
			float goldFind = 1f;
			HeirClass cls = HeirClass.Knight;
			if (npc.lastInteraction is >= 0 and < Main.maxPlayers && Main.player[npc.lastInteraction].active) {
				var lp = Main.player[npc.lastInteraction].GetModPlayer<LegacyPlayer>();
				goldFind = lp.GoldFind;
				cls = lp.Class;
			}
			float mult = Math.Clamp(goldFind * depths.StreakMultiplier * TerralayerConfig.Instance.GoldMultiplier - 1f, 0f, 2f);
			long extra = FromDepths ? (long)(SpawnValue * mult) : 0;
			if (extra > 0)
				Coins.Drop(npc.GetSource_Loot(), npc.Hitbox, extra);

			var rng = new Random(Main.rand.Next());
			var source = new EntitySource_Misc("Terralayer");
			if (Champion && !Gladiator)
				Item.NewItem(source, npc.Hitbox, Trial ? Loot.RollWeapon(Floor, cls, 2, rng) : Loot.RollMain(Floor, cls, 1, rng, 0.5, 0.25));
			// 1.3.6: the floor's material: 10% from an enemy, 2-3 from a champion.
			if (FromDepths && !Guardian && Floor >= 1) {
				int mats = Champion ? 2 + rng.Next(2) : rng.NextDouble() < Loot.EnemyMaterialChance ? 1 : 0;
				if (mats > 0)
					Item.NewItem(source, npc.Hitbox, Content.Items.FloorMaterial.Create(Floor, mats));
			}
			// 1.4 secret synergy, Midas + Fortune: a gilded foe slain by an heir wearing a Fortune rune may drop shards.
			if (FromDepths && npc.HasBuff(BuffID.Midas) && npc.lastInteraction is >= 0 and < Main.maxPlayers && Main.player[npc.lastInteraction].active
				&& Main.player[npc.lastInteraction].GetModPlayer<LegacyPlayer>().FortuneWorn && rng.NextDouble() < MidasShardChance)
				Item.NewItem(source, npc.Hitbox, Loot.Shards(Champion || Guardian ? 3 : 1));
			if (FromDepths && npc.type == NPCID.GreekSkeleton && rng.NextDouble() < HopliteTorchChance)
				Item.NewItem(source, npc.Hitbox, Content.Items.ColosseumTorch.TypeFor(Content.Items.TorchKind.Halls));
			if (Kamikaze(npc) && !Spent && rng.NextDouble() < FlowerCrownChance)
				Item.NewItem(source, npc.Hitbox, ItemID.GarlandHat);
			if (FromDepths)
				Cosmetics.MaybeVanity(npc, this, rng); // 1.3.3: rare vanity
			if (Mimic)
				DungeonBuilder.DropLoot(npc.Hitbox, ChestKind.Gold, Floor, cls, goldFind * depths.GoldBonus);
		}
	}

	/// <summary>Per-projectile balance for enemy attacks that hit too hard for where they appear.</summary>
	public class HostileProjectileTuning : GlobalProjectile
	{
		/// <summary>No fallen stars: they'd litter the homestead with free mana between descents.</summary>
		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			if (TerralayerWorld.Active && projectile.type == ProjectileID.FallingStar)
				projectile.active = false;
		}

		public override void ModifyHitPlayer(Projectile projectile, Player target, ref Player.HurtModifiers modifiers)
		{
			if (!TerralayerWorld.Active)
				return;
			if (projectile.type == ProjectileID.JavelinHostile)
				modifiers.SourceDamage *= 0.3f; // Hoplite javelins: -70%
		}
	}

	/// <summary>Monsters drop only hearts, mana stars and coins. Real loot comes from Terralayer's chests and champions.</summary>
	public class LootFilter : GlobalItem
	{
		private static readonly HashSet<int> Allowed = new() {
			ItemID.Heart, ItemID.CandyApple, ItemID.CandyCane, ItemID.Star, ItemID.SoulCake, ItemID.SugarPlum,
			ItemID.CopperCoin, ItemID.SilverCoin, ItemID.GoldCoin, ItemID.PlatinumCoin,
		};

		/// <summary>
		/// 1.3.3: vanilla's zone keys never turn up. The Depths' dungeon walls count as a Dungeon, so its 1-in-65 Golden Key
		/// (and slimes carrying one) kept slipping through. Only Terralayer's own scripted drops (EntitySource_Misc) may make them.
		/// </summary>
		private static readonly HashSet<int> Keys = new() {
			ItemID.GoldenKey, ItemID.ShadowKey, ItemID.JungleKey, ItemID.CorruptionKey, ItemID.CrimsonKey, ItemID.HallowedKey,
			ItemID.FrozenKey, ItemID.DungeonDesertKey, ItemID.JungleKeyMold, ItemID.CorruptionKeyMold, ItemID.CrimsonKeyMold,
			ItemID.HallowedKeyMold, ItemID.FrozenKeyMold,
		};

		public override void OnSpawn(Item item, IEntitySource source)
		{
			if (!TerralayerWorld.Active)
				return;
			// 1.3.4.1: an item a player dropped reaches the server as a sync. It's theirs: never filtered (a dropped key
			// used to vanish, as if a monster had dropped it).
			if (source is EntitySource_Sync)
				return;
			if (Keys.Contains(item.type) && source is not EntitySource_Misc) {
				item.TurnToAir(fullReset: true);
				item.active = false;
				return;
			}
			if (Homestead.IsRelicItem(item.type)) {
				item.TurnToAir(fullReset: true);
				item.active = false;
				return;
			}
			// Anything an NPC drops (its loot, or the item a slime carries) is filtered.
			bool fromNpc = source is EntitySource_Loot { Entity: NPC } or EntitySource_Death { Entity: NPC };
			if (fromNpc && !Allowed.Contains(item.type)) {
				item.TurnToAir(fullReset: true);
				item.active = false;
			}
		}
	}
}
