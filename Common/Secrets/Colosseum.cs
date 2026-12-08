using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Depths;
using Terralayer.Common.Depths.Rooms;
using Terralayer.Common.Items;
using Terralayer.Common.Net;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terralayer.Content.Items;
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
	/// 1.4, Trials: the Paladin Colosseum, a Master secret behind floor 1's white cave (the Marble Cave, which isn't on
	/// every layout). Clear the room, plant the five Colosseum torches there (only someone carrying the whole set can,
	/// counting any already burning), then set off a bomb at one of the room's rifts: a portal opens and the torches are
	/// spent. Inside, three waves of Paladin champions whose affixes stack (6 with one each, 3 with two, 1 with all four).
	/// The prize is a Paladin's Hammer and the Dogmere rune, and a portal back to the cave, whose own rifts never move.
	///
	/// No tile is ever placed: the planted torches are Terralayer's own (drawn and lit by every machine), so terrain
	/// protection stays whole. Server-authoritative; clients learn the state from NetSend. Can be run on any Master
	/// descent, as often as a fresh set of torches is gathered.
	/// </summary>
	public class Colosseum : ModSystem
	{
		public static Colosseum Instance => ModContent.GetInstance<Colosseum>();

		public enum Phase : byte { Idle, Open, Fighting, Won }

		public Phase State;
		/// <summary>The arena has been carved into this world (saved).</summary>
		public bool Built;
		/// <summary>The layout (plan seed) and room the torches and portal belong to.</summary>
		public int Seed = int.MinValue;
		public int Room = -1;
		/// <summary>Where each torch burns (the floor tile it stands on), Point.Zero for none.</summary>
		public readonly Point[] Planted = new Point[(int)TorchKind.Count];
		/// <summary>The portal's bottom-centre tile, in the white cave, once open.</summary>
		public Point Portal;
		public int Wave;

		private int timer, away;
		private bool waveLive;
		private readonly List<int> gladiators = new();

		// ------------------------------------------------------------------ numbers

		public static readonly int[] WaveSizes = { 6, 3, 1 };
		public static readonly int[] WaveAffixes = { 1, 2, 4 };
		/// <summary>Each Paladin's life on top of a floor-5 Master enemy's: fewer Paladins, more life each.</summary>
		public static readonly float[] WaveLife = { 1.5f, 2.5f, 5f };
		/// <summary>How close (tiles) to a rift the bomb must go off.</summary>
		public const int BombReach = 8;
		public const int WaveGap = 4 * 60;
		public const int AwayLimit = 5 * 60;

		// ------------------------------------------------------------------ the arena

		public const int Width = 150;
		public const int Height = 54;

		/// <summary>East of the Empress's Court, in the same band Depths rooms never use.</summary>
		public static Rectangle Area => new(EmpressCourt.Shell.Right + 40, (int)Main.worldSurface - 22, Width, Height);

		public static Rectangle Shell => new(Area.X - 4, Area.Y - 4, Area.Width + 8, Area.Height + 8);

		public static int FloorY => Area.Bottom - 6;

		public static Point ReturnPortal => new(Area.X + 10, FloorY);

		public static Vector2 Arrival(Player p) => new((Area.X + 24) * 16 + 8 - p.width / 2f, FloorY * 16 - p.height - 1);

		public static bool InArena(Vector2 worldPos)
		{
			Rectangle s = Shell;
			s.Inflate(8, 8);
			return s.Contains(worldPos.ToTileCoordinates());
		}

		public static bool AnyoneInside(int except = -1) =>
			Instance.State != Phase.Idle && Main.player.Any(p => p.active && !p.dead && p.whoAmI != except && InArena(p.Center));

		private void Build()
		{
			Gen.Run(() => {
				Rectangle shell = Shell, a = Area;
				Gen.ClearEntities(shell);
				Gen.Reset(shell, TileID.MarbleBlock, WallID.MarbleBlock);
				Gen.Air(a);
				Gen.Wall(a, WallID.MarbleBlock);
				// Sand on marble: the arena floor, with a raised marble lip at each end.
				Gen.Solid(new Rectangle(a.X, FloorY, a.Width, a.Bottom - FloorY), TileID.MarbleBlock);
				Gen.Solid(new Rectangle(a.X + 6, FloorY, a.Width - 12, 1), TileID.Sand);
				// Columns along the back wall (walls, so nothing to snag on), and two tiers of stands to fight from.
				for (int x = a.X + 8; x < a.Right - 8; x += 14)
					Gen.Wall(new Rectangle(x, a.Y + 4, 3, FloorY - a.Y - 4), WallID.Marble);
				for (int tier = 1; tier <= 2; tier++) {
					int y = FloorY - 11 * tier;
					for (int x = a.X + 16 + (tier % 2) * 18; x < a.Right - 24; x += 36)
						Gen.Platform(x, y, 16, 29);
				}
				for (int x = a.X + 4; x < a.Right - 4; x += 16) {
					Gen.Torch(x, FloorY - 3, 0);
					Gen.Torch(x + 8, a.Y + 5, 0);
				}
				Gen.FrameArea(shell);
				Gen.Resync(shell);
			});
		}

		// ------------------------------------------------------------------ planting

		/// <summary>Is the current state about this layout and room?</summary>
		private bool Here(RoomPlan room)
		{
			var depths = DepthsSystem.Instance;
			return depths.Plan != null && Seed == depths.Plan.Seed && Room == room.Id;
		}

		public bool AllPlanted => Planted.All(p => p != Point.Zero);

		public int PlantedCount => Planted.Count(p => p != Point.Zero);

		private static bool Carries(Player p, TorchKind k) => p.inventory.Any(i => !i.IsAir && i.ModItem is ColosseumTorch t && t.Kind == k);

		/// <summary>The floor tile in front of the player a torch would stand on.</summary>
		public static bool FloorSpot(Player p, out Point at)
		{
			int x = (int)((p.Center.X + p.direction * 20f) / 16f);
			int y0 = (int)(p.Bottom.Y / 16f);
			for (int y = y0 - 1; y <= y0 + 3; y++)
				if (Gen.InWorld(x, y) && WorldGen.SolidTile(x, y) && !WorldGen.SolidTile(x, y - 1) && !WorldGen.SolidTile(x, y - 2)) {
					at = new Point(x, y);
					return true;
				}
			at = Point.Zero;
			return false;
		}

		public static bool CanPlant(Player p, TorchKind kind, out string why)
		{
			var depths = DepthsSystem.Instance;
			why = "";
			var lp = p.GetModPlayer<LegacyPlayer>();
			if (!TerralayerWorld.Active || depths.Plan == null || !lp.InRun) {
				why = Loc.T("This torch belongs somewhere in the Depths.");
				return false;
			}
			if (depths.Difficulty != DungeonDifficulty.Master || depths.Floor != 1) {
				why = Loc.T("It won't light here. It wants the Forgotten Halls, on a {0} descent.", DifficultyDefs.Tag(DungeonDifficulty.Master));
				return false;
			}
			RoomPlan room = depths.RoomOf(p);
			if (room == null || room.Arch != Archetype.MarbleCave) {
				why = Loc.T("It won't light here. It wants the white cave (the Marble Cave).");
				return false;
			}
			if (room.Id >= depths.Rooms.Length || !depths.Rooms[room.Id].Cleared) {
				why = Loc.T("Clear the cave first.");
				return false;
			}
			var c = Instance;
			bool here = c.Here(room);
			if (here && c.State != Phase.Idle) {
				why = Loc.T("The way is already open.");
				return false;
			}
			if (here && c.Planted[(int)kind] != Point.Zero) {
				why = Loc.T("That torch already burns here.");
				return false;
			}
			for (int k = 0; k < (int)TorchKind.Count; k++)
				if (!Carries(p, (TorchKind)k) && !(here && c.Planted[k] != Point.Zero)) {
					why = Loc.T("The torches only take if you carry the whole set: all five Colosseum torches.");
					return false;
				}
			if (!FloorSpot(p, out _)) {
				why = Loc.T("Stand on firm ground to set it down.");
				return false;
			}
			return true;
		}

		private static uint lastWarn;

		public static void Warn(string text)
		{
			if (string.IsNullOrEmpty(text) || Main.GameUpdateCount - lastWarn < 90)
				return;
			lastWarn = Main.GameUpdateCount;
			Main.NewText(text, new Color(255, 200, 120));
		}

		/// <summary>The planting player's machine: tells the server (or plants, in single player).</summary>
		public static void RequestPlant(Player p, TorchKind kind)
		{
			if (!FloorSpot(p, out Point at))
				return;
			if (Main.netMode == NetmodeID.MultiplayerClient)
				TerralayerNet.SendTrialsEvent(TrialsEvent.PlantTorch, ((at.Y * 9000) + at.X) * 8 + (int)kind);
			else
				Instance.Plant(kind, at);
		}

		/// <summary>Server or single player: a torch goes down at <paramref name="at"/>.</summary>
		public void Plant(TorchKind kind, Point at)
		{
			var depths = DepthsSystem.Instance;
			RoomPlan room = depths.Plan?.RoomAt(at);
			if (room == null || room.Arch != Archetype.MarbleCave || depths.Difficulty != DungeonDifficulty.Master || depths.Floor != 1
				|| kind >= TorchKind.Count || room.Id >= depths.Rooms.Length || !depths.Rooms[room.Id].Cleared)
				return;
			if (!Here(room)) {
				Array.Clear(Planted);
				State = Phase.Idle;
				Seed = depths.Plan.Seed;
				Room = room.Id;
			}
			if (State != Phase.Idle)
				return;
			Planted[(int)kind] = at;
			SoundEngine.PlaySound(SoundID.Item45 with { Pitch = 0.3f }, at.ToWorldCoordinates());
			Chat.Announce(AllPlanted
				? Loc.T("All five torches burn in the white cave. Its rifts hum, as if a blast might wake them...")
				: Loc.T("A Colosseum torch burns in the white cave ({0} of 5).", PlantedCount), new Color(255, 215, 80));
			Sync();
		}

		// ------------------------------------------------------------------ the blast

		/// <summary>Server or single player: an explosion at <paramref name="at"/> (world pixels).</summary>
		public void Bomb(Vector2 at)
		{
			var depths = DepthsSystem.Instance;
			if (State != Phase.Idle || !AllPlanted || depths.Plan == null || Seed != depths.Plan.Seed || Room < 0 || Room >= depths.Plan.Rooms.Count)
				return;
			bool nearRift = depths.Plan.Rifts.Any(r => r.Room == Room && Vector2.Distance(r.Hitbox.Center.ToVector2(), at) < BombReach * 16);
			if (!nearRift)
				return;
			RoomPlan room = depths.Plan.Rooms[Room];
			Portal = room.Feature;
			var rng = new Random(depths.Plan.Seed ^ 0xC0105E);
			for (int tries = 0; tries < 12; tries++)
				if (RoomArchetype.FindFloorSpot(room.Interior, rng, 3, out Point s, 6) && depths.Plan.Rifts.All(r => Math.Abs(r.Pos.X - s.X) > 6 || Math.Abs(r.Pos.Y - s.Y) > 6)) {
					Portal = s;
					break;
				}
			State = Phase.Open;
			Array.Clear(Planted);
			SoundEngine.PlaySound(SoundID.Item119, Portal.ToWorldCoordinates());
			Chat.Announce(Loc.T("The blast shakes the white cave. The torches flare and burn out... and a portal opens onto sand and marble."), new Color(255, 230, 160));
			Sync();
		}

		// ------------------------------------------------------------------ the fight

		/// <summary>Is the portal open in this player's room?</summary>
		public static bool PortalIn(RoomPlan room) => room != null && Instance.State != Phase.Idle && Instance.Here(room);

		/// <summary>Someone steps through: builds the arena if needed and (if the portal was just opened) starts the waves.</summary>
		public Vector2 Enter(Player p)
		{
			if (!Built) {
				Build();
				Built = true;
			}
			if (State == Phase.Open) {
				State = Phase.Fighting;
				Wave = 0;
				timer = WaveGap;
				waveLive = false;
				away = 0;
				gladiators.Clear();
				Chat.Announce(Loc.T("Sand underfoot, marble all around. The Colosseum's gates grind open..."), new Color(255, 230, 160));
				Sync();
			}
			return Arrival(p);
		}

		/// <summary>Where the way back leads: the portal in the white cave, or the floor's start if that layout is gone.</summary>
		public Vector2 ReturnTo(Player p)
		{
			var depths = DepthsSystem.Instance;
			if (depths.Plan == null)
				return Vector2.Zero;
			if (Seed == depths.Plan.Seed && Room >= 0)
				return FloorPlan.StandPosition(new Point(Portal.X + 3, Portal.Y), p);
			return FloorPlan.StandPosition(depths.Plan.Rooms[depths.Plan.StartRoom].Feature, p);
		}

		public override void PostUpdateWorld()
		{
			if (!TerralayerWorld.Active || State == Phase.Idle && Room < 0)
				return;
			var depths = DepthsSystem.Instance;
			bool layoutGone = depths.Plan == null || depths.Plan.Seed != Seed;
			var inside = Main.player.Where(pl => pl.active && !pl.dead && InArena(pl.Center)).ToList();

			if (layoutGone && inside.Count == 0 && State != Phase.Fighting) {
				ResetAll();
				return;
			}
			if (State == Phase.Won && inside.Count == 0 && layoutGone) {
				ResetAll();
				return;
			}
			if (State != Phase.Fighting)
				return;

			if (inside.Count == 0) {
				if (++away < AwayLimit)
					return;
				RemoveGladiators();
				State = layoutGone ? Phase.Idle : Phase.Open;
				Chat.Announce(Loc.T("The Colosseum's gates close on an empty arena. The portal waits."), Color.Gray);
				Sync();
				return;
			}
			away = 0;

			gladiators.RemoveAll(i => !Main.npc[i].active || Main.npc[i].type != NPCID.Paladin || !Main.npc[i].GetGlobalNPC<DepthsNPC>().Gladiator);
			if (gladiators.Count > 0)
				return;
			if (waveLive) {
				waveLive = false;
				if (Wave >= WaveSizes.Length) {
					Win();
					return;
				}
				timer = WaveGap;
				Chat.Announce(Loc.T("Wave {0} falls. The crowd that isn't there roars. The next wave is stronger...", Wave), new Color(255, 215, 80));
			}
			if (--timer > 0)
				return;
			SpawnWave(++Wave, inside[Main.rand.Next(inside.Count)]);
		}

		private void SpawnWave(int wave, Player target)
		{
			int count = WaveSizes[wave - 1];
			int stack = WaveAffixes[wave - 1];
			var rng = new Random(Main.rand.Next());
			// Wave 1: one affix each, every affix at least once (with six Paladins, two repeat).
			var singles = Enumerable.Range(0, (int)ChampionAffix.Count).OrderBy(_ => rng.Next()).ToList();
			while (singles.Count < count)
				singles.Add(rng.Next((int)ChampionAffix.Count));
			float strength = DifficultyDefs.Strength(DungeonDifficulty.Master);
			for (int i = 0; i < count; i++) {
				List<int> affixes = stack == 1 ? new List<int> { singles[i] }
					: Enumerable.Range(0, (int)ChampionAffix.Count).OrderBy(_ => rng.Next()).Take(stack).ToList();
				// Out of the far gate: the side of the arena away from whoever they're after.
				bool left = target.Center.X / 16f > Area.Center.X;
				int x = (left ? Area.X + 14 + rng.Next(40) : Area.Right - 14 - rng.Next(40)) * 16;
				int y = (FloorY - 4) * 16;
				int index = DepthsSystem.SpawnGate(() => NPC.NewNPC(new EntitySource_Misc("TerralayerColosseum"), x, y, NPCID.Paladin, Target: target.whoAmI));
				if (index >= Main.maxNPCs)
					continue;
				NPC npc = Main.npc[index];
				var g = npc.GetGlobalNPC<DepthsNPC>();
				g.Champion = true;
				g.Gladiator = true;
				g.Floor = DepthsSystem.Instance.Floor;
				g.Affix = (ChampionAffix)affixes[0];
				g.Affixes = 0;
				foreach (int a in affixes.Skip(1))
					g.Affixes |= (byte)(1 << a);
				// No scaling down for floor 1: a floor-5 Master enemy, then a champion, with more life the fewer they are.
				FloorBalance.Apply(npc, FloorDefs.Count, 1f, strength);
				npc.lifeMax = Math.Max(1, (int)(npc.lifeMax * WaveLife[wave - 1] * (g.Has(ChampionAffix.Regenerating) ? 0.85f : 1f)));
				npc.life = npc.lifeMax;
				DepthsSystem.ApplyChampionStats(npc, FloorDefs.Count);
				npc.value = Item.buyPrice(gold: 5 * wave);
				if (wave == WaveSizes.Length)
					FinalPaladin.Make(npc);
				npc.netUpdate = true;
				gladiators.Add(index);
			}
			waveLive = gladiators.Count > 0;
			SoundEngine.PlaySound(SoundID.Roar, target.Center);
			Chat.Announce(wave == WaveSizes.Length
				? Loc.T("The last Paladin steps onto the sand, every champion's mark upon it!")
				: Loc.T("Wave {0}: {1} Paladin champions, {2} {^2:mark;marks} each!", wave, count, stack), new Color(255, 120, 80));
			Sync();
		}

		/// <summary>
		/// The last Paladin's call (see <see cref="FinalPaladin"/>): Brutal Hoplite champions march in from both gates.
		/// They're gladiators (no champion loot, never despawn) and leave with the Paladins.
		/// </summary>
		public void SpawnHoplites(Player target, int count)
		{
			int live = Main.npc.Count(n => n.active && n.type == NPCID.GreekSkeleton && n.GetGlobalNPC<DepthsNPC>().Gladiator);
			count = Math.Min(count, FinalPaladin.HopliteCap - live);
			if (count <= 0)
				return;
			float strength = DifficultyDefs.Strength(DungeonDifficulty.Master);
			for (int i = 0; i < count; i++) {
				bool left = i % 2 == 0;
				int x = (left ? Area.X + 12 + Main.rand.Next(16) : Area.Right - 12 - Main.rand.Next(16)) * 16;
				int y = (FloorY - 4) * 16;
				int index = DepthsSystem.SpawnGate(() => NPC.NewNPC(new EntitySource_Misc("TerralayerColosseum"), x, y, NPCID.GreekSkeleton, Target: target.whoAmI));
				if (index >= Main.maxNPCs)
					continue;
				NPC npc = Main.npc[index];
				var g = npc.GetGlobalNPC<DepthsNPC>();
				g.Champion = true;
				g.Gladiator = true;
				g.Floor = DepthsSystem.Instance.Floor;
				g.Affix = ChampionAffix.Brutal;
				g.Affixes = 0;
				FloorBalance.Apply(npc, FloorDefs.Count, 1f, strength);
				npc.lifeMax = Math.Max(1, (int)(npc.lifeMax * FinalPaladin.HopliteLife));
				npc.life = npc.lifeMax;
				DepthsSystem.ApplyChampionStats(npc, FloorDefs.Count);
				npc.value = Item.buyPrice(silver: 50);
				npc.netUpdate = true;
			}
			SoundEngine.PlaySound(SoundID.Item113 with { Pitch = -0.4f }, target.Center);
			Chat.Announce(Loc.T("The Paladin raises its hammer: Brutal Hoplites march out of the gates!"), new Color(255, 90, 60));
		}

		/// <summary>Every gladiator that isn't a Paladin (the last Paladin's Hoplites).</summary>
		private static void RemoveHoplites()
		{
			for (int i = 0; i < Main.maxNPCs; i++) {
				NPC n = Main.npc[i];
				if (!n.active || n.type == NPCID.Paladin || !n.GetGlobalNPC<DepthsNPC>().Gladiator)
					continue;
				n.active = false;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
			}
		}

		private void Win()
		{
			RemoveHoplites();
			State = Phase.Won;
			var source = new EntitySource_Misc("TerralayerSecret");
			var at = new Rectangle((Area.X + 40) * 16, (FloorY - 3) * 16, 32, 32);
			Item.NewItem(source, at, ItemID.PaladinsHammer);
			Item.NewItem(source, at, UniqueRuneItem.TypeFor(UniqueRune.Dogmere));
			SoundEngine.PlaySound(SoundID.ResearchComplete);
			Chat.Announce(Loc.T("The Colosseum falls silent. A Paladin's Hammer lies on the sand, and beside it a rune that barks: Dogmere! The way back waits at the west end."), Main.DiscoColor);
			Sync();
		}

		private void RemoveGladiators()
		{
			foreach (int i in gladiators)
				if (Main.npc[i].active && Main.npc[i].type == NPCID.Paladin) {
					Main.npc[i].active = false;
					if (Main.netMode == NetmodeID.Server)
						NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
				}
			gladiators.Clear();
			waveLive = false;
			RemoveHoplites();
		}

		private void ResetAll()
		{
			RemoveGladiators();
			State = Phase.Idle;
			Array.Clear(Planted);
			Room = -1;
			Seed = int.MinValue;
			Wave = 0;
			Sync();
		}

		// ------------------------------------------------------------------ dev

		/// <summary>/tl colosseum open: opens the portal in the player's room (any room, any difficulty).</summary>
		public void DevOpen(RoomPlan room)
		{
			var depths = DepthsSystem.Instance;
			Seed = depths.Plan.Seed;
			Room = room.Id;
			Array.Clear(Planted);
			Portal = room.Feature;
			State = Phase.Open;
			Sync();
		}

		public void DevSkipWave()
		{
			foreach (int i in gladiators.ToList())
				if (Main.npc[i].active)
					Main.npc[i].StrikeInstantKill();
		}

		/// <summary>/tl colosseum reset: back to Idle (the arena stays built; anyone inside walks home with /tl home).</summary>
		public void DevReset() => ResetAll();

		// ------------------------------------------------------------------ looks

		public override void PostDrawTiles()
		{
			if (!TerralayerWorld.Active || PlantedCount == 0)
				return;
			var depths = DepthsSystem.Instance;
			if (depths.Plan == null || depths.Plan.Seed != Seed)
				return;
			Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
			for (int k = 0; k < Planted.Length; k++) {
				Point at = Planted[k];
				if (at == Point.Zero)
					continue;
				var kind = (TorchKind)k;
				Vector2 foot = new Vector2(at.X * 16 + 8, at.Y * 16) - Main.screenPosition;
				if (foot.X < -32 || foot.Y < -32 || foot.X > Main.screenWidth + 32 || foot.Y > Main.screenHeight + 32)
					continue;
				Texture2D tex = TextureAssets.Item[ColosseumTorch.LookOf(kind)].Value;
				Color flame = ColosseumTorch.FlameOf(kind);
				Main.spriteBatch.Draw(tex, foot, null, Color.White, 0f, new Vector2(tex.Width / 2f, tex.Height), 1.2f, SpriteEffects.None, 0f);
				float flicker = 0.85f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 9f + k);
				Main.spriteBatch.Draw(UI.GenTextures.Glow, foot - new Vector2(0f, tex.Height * 1.1f), null, new Color(flame.R, flame.G, flame.B, 0) * 0.7f, 0f, UI.GenTextures.Glow.Size() / 2f, 0.3f * flicker, SpriteEffects.None, 0f);
				Lighting.AddLight(new Vector2(at.X * 16 + 8, at.Y * 16 - 20), flame.ToVector3() * flicker);
				if (Main.rand.NextBool(6)) {
					Dust d = Dust.NewDustPerfect(new Vector2(at.X * 16 + 8, at.Y * 16 - 22), DustID.RainbowMk2, new Vector2(0f, -1.2f), 0, flame, 0.9f);
					d.noGravity = true;
				}
			}
			Main.spriteBatch.End();
		}

		// ------------------------------------------------------------------ housekeeping

		private static void Sync()
		{
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.WorldData);
		}

		public override void ClearWorld()
		{
			State = Phase.Idle;
			Built = false;
			Seed = int.MinValue;
			Room = -1;
			Array.Clear(Planted);
			Wave = 0;
			gladiators.Clear();
			waveLive = false;
			RemoveHoplites();
		}

		public override void SaveWorldData(TagCompound tag)
		{
			if (Built)
				tag["colosseumBuilt"] = true;
		}

		public override void LoadWorldData(TagCompound tag) => Built = tag.ContainsKey("colosseumBuilt");

		public override void NetSend(BinaryWriter writer)
		{
			writer.Write((byte)State);
			writer.Write(Built);
			writer.Write(Seed);
			writer.Write((short)Room);
			foreach (Point p in Planted) {
				writer.Write((short)p.X);
				writer.Write((short)p.Y);
			}
			writer.Write((short)Portal.X);
			writer.Write((short)Portal.Y);
			writer.Write((byte)Wave);
		}

		public override void NetReceive(BinaryReader reader)
		{
			State = (Phase)reader.ReadByte();
			Built = reader.ReadBoolean();
			Seed = reader.ReadInt32();
			Room = reader.ReadInt16();
			for (int i = 0; i < Planted.Length; i++)
				Planted[i] = new Point(reader.ReadInt16(), reader.ReadInt16());
			Portal = new Point(reader.ReadInt16(), reader.ReadInt16());
			Wave = reader.ReadByte();
		}
	}

	/// <summary>1.4: a bomb going off near the white cave's rifts (watched on the thrower's machine).</summary>
	public class ColosseumBlast : GlobalProjectile
	{
		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
			lateInstantiation && (ProjectileID.Sets.Explosive[entity.type] || entity.aiStyle == ProjAIStyleID.Explosive);

		public override void OnKill(Projectile projectile, int timeLeft)
		{
			if (!TerralayerWorld.Active || Main.netMode == NetmodeID.Server || projectile.owner != Main.myPlayer || projectile.hostile)
				return;
			var c = Colosseum.Instance;
			if (c.State != Colosseum.Phase.Idle || !c.AllPlanted)
				return;
			if (Main.netMode == NetmodeID.MultiplayerClient) {
				Point t = projectile.Center.ToTileCoordinates();
				TerralayerNet.SendTrialsEvent(TrialsEvent.ColosseumBomb, t.Y * 9000 + t.X);
			}
			else
				c.Bomb(projectile.Center);
		}
	}
}
