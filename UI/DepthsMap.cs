using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Quests;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Terralayer.UI
{
	/// <summary>
	/// Terralayer's map, which replaces vanilla's entirely. The Depths are rooms scattered across the world and joined
	/// by rifts, so this draws the room graph. Full screen (the map key) it also carries everything the HUD used to
	/// show: heir, traits, ability, floor progress, boons and quests. In a descent a minimap sits where vanilla's was.
	/// A Riftwalker's Rift Jump opens it to pick a destination.
	/// </summary>
	public static class DepthsMap
	{
		public static (string icon, Color color) Style(RoomKind kind) => kind switch {
			RoomKind.Start => ("S", new Color(120, 220, 120)),
			RoomKind.Ambush => ("!", new Color(255, 140, 60)),
			RoomKind.Treasure => ("$", new Color(255, 210, 60)),
			RoomKind.Shrine => ("+", new Color(230, 90, 120)),
			RoomKind.Merchant => ("M", new Color(90, 220, 230)),
			RoomKind.Forge => ("R", new Color(200, 140, 255)),
			RoomKind.Boss => ("B", new Color(255, 70, 70)),
			_ => ("", new Color(150, 150, 170))
		};

		public static string KindName(RoomKind kind) => kind switch {
			RoomKind.Start => Loc.T("Entrance"),
			RoomKind.Ambush => Loc.T("Ambush"),
			RoomKind.Treasure => Loc.T("Treasure"),
			RoomKind.Shrine => Loc.T("Shrine"),
			RoomKind.Merchant => Loc.T("Merchant"),
			RoomKind.Forge => Loc.T("Runeforge"),
			RoomKind.Boss => Loc.T("Guardian"),
			_ => Loc.T("Chamber")
		};

		/// <summary>Rooms the player knows about: visited, next to a visited room, or everything with a chart.</summary>
		public static HashSet<int> Known(LegacyPlayer lp, FloorPlan plan)
		{
			if (lp.ChartActive)
				return plan.Rooms.Select(r => r.Id).ToHashSet();
			var known = new HashSet<int>(lp.VisitedRooms);
			foreach (int id in lp.VisitedRooms)
				foreach (int link in plan.Rooms[id].Links)
					if (link >= 0)
						known.Add(link);
			known.Add(plan.StartRoom);
			return known;
		}

		public static bool KindRevealed(LegacyPlayer lp, RoomPlan room) =>
			lp.VisitedRooms.Contains(room.Id) || lp.ChartActive || room.Kind == RoomKind.Boss || lp.Upgrades[(int)UpgradeType.Scouting] > 0;

		/// <summary>
		/// What kind a room looks like. An ambush passes for an ordinary chamber until its second wave springs
		/// (unless a chart or Scouting gave it away).
		/// </summary>
		public static RoomKind ShownKind(LegacyPlayer lp, RoomPlan room)
		{
			if (room.Kind != RoomKind.Ambush || lp.ChartActive || lp.Upgrades[(int)UpgradeType.Scouting] > 0)
				return room.Kind;
			var depths = DepthsSystem.Instance;
			RoomState s = room.Id < depths.Rooms.Length ? depths.Rooms[room.Id] : null;
			return s != null && (s.Sprung || s.Cleared) ? RoomKind.Ambush : RoomKind.Combat;
		}

		// The UI layer has already scaled the screen size for the UI scale.
		private static int ScreenW => UISystem.UIWidth;
		private static int ScreenH => UISystem.UIHeight;

		private static bool Live(LegacyPlayer lp) => !Main.gameMenu && !lp.PendingHeirChoice && !lp.Player.dead && !Main.mapFullscreen;

		// ------------------------------------------------------------------ layout of the room graph

		private class Graph
		{
			public List<RoomPlan> Rooms;
			public HashSet<int> Known;
			public int MinX, MinY, Cw, Ch, Gap;
			public Point Origin;

			public Rectangle Cell(RoomPlan r) => new(Origin.X + (r.Grid.X - MinX) * (Cw + Gap), Origin.Y + (r.Grid.Y - MinY) * (Ch + Gap), Cw, Ch);
		}

		/// <summary>Fits the known rooms into <paramref name="area"/>, cells no bigger than <paramref name="maxCw"/>.</summary>
		private static Graph Fit(LegacyPlayer lp, FloorPlan plan, Rectangle area, int maxCw, bool select, bool alignRight)
		{
			var depths = DepthsSystem.Instance;
			HashSet<int> known = Known(lp, plan);
			if (select)
				for (int i = 0; i < depths.Rooms.Length && i < plan.Rooms.Count; i++)
					if (depths.Rooms[i].Entered)
						known.Add(i);
			var rooms = plan.Rooms.Where(r => known.Contains(r.Id)).ToList();
			var g = new Graph { Rooms = rooms, Known = known };
			g.MinX = rooms.Min(r => r.Grid.X);
			g.MinY = rooms.Min(r => r.Grid.Y);
			int cols = rooms.Max(r => r.Grid.X) - g.MinX + 1;
			int rows = rooms.Max(r => r.Grid.Y) - g.MinY + 1;
			// Cells are 3:2 with a gap of 40% of the width; shrink until the graph fits.
			float byW = area.Width / (cols * 1.4f - 0.4f);
			float byH = area.Height / (rows * (2f / 3f + 0.4f) - 0.4f);
			g.Cw = Math.Max(10, (int)Math.Min(maxCw, Math.Min(byW, byH)));
			g.Ch = g.Cw * 2 / 3;
			g.Gap = (int)(g.Cw * 0.4f);
			int gw = cols * (g.Cw + g.Gap) - g.Gap;
			int gh = rows * (g.Ch + g.Gap) - g.Gap;
			g.Origin = alignRight
				? new Point(area.Right - gw, area.Y)
				: new Point(area.Center.X - gw / 2, area.Center.Y - gh / 2);
			return g;
		}

		private static void DrawGraph(SpriteBatch sb, LegacyPlayer lp, FloorPlan plan, Graph g, bool select, int hovered, bool big)
		{
			var depths = DepthsSystem.Instance;
			RoomPlan current = depths.RoomOf(lp.Player);
			MapArt.Theme theme = MapArt.For(depths.Floor);
			float pulse = 0.6f + 0.4f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 6f);
			// 1.3.3: the room hiding the prismatic rift, ringed in shifting colour on a floor-5 chart.
			int courtRoom = Common.Secrets.EmpressCourt.PortalShown(lp) && Common.Secrets.EmpressCourt.PortalSpot(out int cr, out _) ? cr : -1;

			// Rifts first so rooms draw over them. A rift to a room you haven't set foot in is faint.
			foreach (RoomPlan r in g.Rooms)
				for (int d = 0; d < 4; d++) {
					int link = r.Links[d];
					if (link < 0 || link < r.Id && g.Known.Contains(link) || !g.Known.Contains(link))
						continue;
					bool walked = lp.VisitedRooms.Contains(r.Id) && lp.VisitedRooms.Contains(link);
					MapArt.Rift(sb, g.Cell(r).Center.ToVector2(), g.Cell(plan.Rooms[link]).Center.ToVector2(), theme.Rift, big, r.Id * 7 + link, !walked);
				}

			foreach (RoomPlan r in g.Rooms) {
				Rectangle rect = g.Cell(r);
				bool visited = lp.VisitedRooms.Contains(r.Id);
				bool revealed = KindRevealed(lp, r);
				RoomKind kind = ShownKind(lp, r);
				(_, Color color) = Style(kind);
				RoomState state = r.Id < depths.Rooms.Length ? depths.Rooms[r.Id] : null;
				bool target = select && lp.CanPickRoom(r.Id);
				bool court = r.Id == courtRoom;
				bool here = current?.Id == r.Id;

				// The room itself: a mosaic of its block once seen (dim if only charted), fog if not.
				if (visited || revealed && lp.ChartActive)
					MapArt.Mosaic(sb, rect, MapArt.TileFor(r, plan.Info), visited ? 0.8f : 0.38f, r.Id);
				else
					MapArt.Fog(sb, rect, r.Id);
				if (court)
					Draw.Rect(sb, rect, Main.DiscoColor * 0.25f);
				if (state != null && state.Locked)
					Draw.Rect(sb, rect, new Color(200, 20, 20) * (0.25f + 0.15f * pulse));
				if (select && !target)
					Draw.Rect(sb, rect, Color.Black * 0.55f);
				if (target && hovered == r.Id)
					Draw.Rect(sb, rect, new Color(110, 230, 255) * 0.3f);

				// The frame: white and glowing where you stand, the kind's colour once visited, the floor's colour otherwise.
				Color border = here ? Color.White : visited ? color : theme.Accent * 0.45f;
				int thickness = here ? (big ? 3 : 2) : big ? 2 : 1;
				if (state != null && state.Locked)
					border = new Color(255, 70, 60);
				if (target) {
					border = new Color(110, 230, 255) * (hovered == r.Id ? 1f : 0.5f + 0.5f * pulse);
					thickness = hovered == r.Id ? 3 : 2;
				}
				if (here) {
					Rectangle halo = rect;
					halo.Inflate(6, 6);
					Royal.Glow(sb, halo, Color.White, 0.25f * pulse);
				}
				Draw.Border(sb, rect, border, thickness);

				float iconSize = Math.Min(rect.Height * 0.62f, big ? 34f : 14f);
				Vector2 mid = rect.Center.ToVector2();
				if (court) {
					// 1.3.3: the Empress's Court is marked plainly: a pulsing rainbow star in a ringed room.
					Rectangle ring = rect;
					ring.Inflate(3, 3);
					Draw.Border(sb, ring, Main.DiscoColor, big ? 3 : 2);
					Texture2D star = GenTextures.Star;
					float size = Math.Max(rect.Height, 12) * 1.25f / star.Width * (0.9f + 0.1f * pulse);
					sb.Draw(GenTextures.Glow, mid, null, new Color(255, 255, 255, 0) * 0.35f, 0f, GenTextures.Glow.Size() / 2f, size * 1.6f, SpriteEffects.None, 0f);
					sb.Draw(star, mid, null, Color.Black * 0.8f, 0f, star.Size() / 2f, size * 1.15f, SpriteEffects.None, 0f);
					sb.Draw(star, mid, null, Main.DiscoColor, Main.GlobalTimeWrappedHourly * 0.6f, star.Size() / 2f, size, SpriteEffects.None, 0f);
					if (big)
						Utils.DrawBorderString(sb, Loc.T("Empress's Court"), new Vector2(rect.Center.X, rect.Bottom + 10), Main.DiscoColor, 0.7f, 0.5f, 0.5f);
				}
				else if (!revealed) {
					if (rect.Height >= 10)
						Utils.DrawBorderString(sb, "?", new Vector2(mid.X, mid.Y + 2), new Color(170, 170, 190), Math.Clamp(rect.Height / 26f, 0.45f, 1.1f), 0.5f, 0.5f);
				}
				else if (state != null && state.Cleared && visited && r.Kind is RoomKind.Combat or RoomKind.Ambush)
					MapArt.Tick(sb, mid, iconSize * 0.8f);
				else
					MapArt.Icon(sb, MapArt.IconFor(kind), mid, iconSize, color);

				// (1.3.4: no player head on the room you're in: its white, glowing frame marks it.)
			}
		}

		// ------------------------------------------------------------------ minimap

		/// <summary>Top right, under the life/mana/charge bars, during a descent. Returns its bottom edge (0 if not drawn).</summary>
		public static int DrawMinimap(SpriteBatch sb)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			var depths = DepthsSystem.Instance;
			FloorPlan plan = depths.Plan;
			if (!Live(lp) || !lp.InRun || plan == null || Main.playerInventory)
				return 0; // (the inventory's equipment slots live where the minimap sits)

			const int width = UISystem.HudWidth;
			int right = UISystem.HudRight;
			var caption = new Rectangle(right - width, 102, width, 40);
			var area = new Rectangle(right - width + 8, caption.Bottom + 6, width - 16, 120);
			Graph g = Fit(lp, plan, area, 22, false, alignRight: false);
			int gw = g.Rooms.Max(r => g.Cell(r).Right) - g.Origin.X;
			int gh = g.Rooms.Max(r => g.Cell(r).Bottom) - g.Origin.Y;
			// Hug the graph, anchored to the top right.
			g.Origin = new Point(right - 8 - gw, area.Y);
			var panel = new Rectangle(caption.X, caption.Y, width, caption.Height + 12 + gh);

			MapArt.Theme theme = MapArt.For(depths.Floor);
			// 1.3.4: everything stays inside the panel (the backdrop's motifs and the rooms' and rifts' glows used to spill out).
			var clip = Clip.Begin(sb, panel);
			MapArt.Background(sb, panel, depths.Floor);
			Draw.Rect(sb, panel, Color.Black * 0.25f);
			Draw.Border(sb, panel, theme.Accent * 0.85f, 2);
			Draw.Rect(sb, new Rectangle(panel.X + 2, panel.Y + 2, panel.Width - 4, 38), Color.Black * 0.35f);
			int total = plan.Rooms.Count(r => r.Kind is RoomKind.Combat or RoomKind.Ambush);
			int cleared = total - depths.ChambersRemaining();
			Utils.DrawBorderString(sb, Loc.T("Floor {0}: {1}", depths.Floor, plan.Info.Name), new Vector2(panel.X + 8, panel.Y + 5), theme.Accent, 0.78f);
			string status = depths.Guardian switch {
				GuardianState.Awakening => Loc.T("[c/FF7850:The guardian awakens!]"),
				GuardianState.Fighting => Loc.T("[c/FF5050:GUARDIAN FIGHT]"),
				GuardianState.Defeated => Loc.T("[c/FFD75A:Guardian slain]"),
				_ => depths.RoomSealed(depths.RoomOf(lp.Player)) ? Loc.T("Cleared {0}/{1}  [c/FF7070:room sealed]", cleared, total) : Loc.T("Cleared {0}/{1}", cleared, total)
			};
			DrawTagged(sb, status, new Vector2(panel.X + 8, panel.Y + 22), new Color(210, 210, 225), 0.72f);
			DrawGraph(sb, lp, plan, g, false, -1, false);
			Utils.DrawBorderString(sb, Loc.T("[{0}] map", KeybindSystem.MapKeyName), new Vector2(panel.Right - 6, panel.Y + 5), new Color(190, 190, 205), 0.62f, 1f);
			Clip.End(sb, clip);
			Draw.Border(sb, panel, theme.Accent * 0.85f, 2);
			return panel.Bottom;
		}

		// ------------------------------------------------------------------ full screen

		/// <summary>The full map with its stats sidebar. In <paramref name="select"/> mode, clicking an explored room Rift Jumps there.</summary>
		public static void DrawFull(SpriteBatch sb, bool select)
		{
			Player player = Main.LocalPlayer;
			var lp = player.GetModPlayer<LegacyPlayer>();
			if (!Live(lp))
				return;
			var depths = DepthsSystem.Instance;
			FloorPlan plan = lp.InRun ? depths.Plan : null;

			var screen = new Rectangle(0, 0, ScreenW, ScreenH);
			int floor = plan != null ? depths.Floor : 0;
			MapArt.Theme theme = MapArt.For(floor);
			Draw.Rect(sb, screen, Color.Black * 0.6f);
			var frame = new Rectangle(40, 40, ScreenW - 80, ScreenH - 80);
			if (frame.Contains(Main.MouseScreen.ToPoint()))
				player.mouseInterface = true;

			// The floor's own living backdrop behind the whole map.
			Draw.Rect(sb, new Rectangle(frame.X + 8, frame.Y + 10, frame.Width, frame.Height), Color.Black * 0.5f);
			MapArt.Background(sb, frame, floor);

			// Header: the floor's name in its colour, its flavour beneath.
			var header = new Rectangle(frame.X, frame.Y, frame.Width, 56);
			Royal.VGradient(sb, header, Color.Black * 0.75f, Color.Black * 0.35f, 6);
			Draw.Rect(sb, new Rectangle(header.X, header.Bottom - 1, header.Width, 1), theme.Accent * 0.6f);
			bool shard = lp.PickMode == LegacyPlayer.RiftPickMode.Wayshard;
			string title = select ? (shard ? Loc.T("Wayshard: choose a cleared room") : Loc.T("Rift Jump: choose an explored room"))
				: plan != null ? Loc.T("Floor {0}: {1}", depths.Floor, plan.Info.Name)
				: Loc.T("The Homestead");
			Color titleColor = select ? new Color(140, 235, 255) : theme.Accent;
			Royal.Glow(sb, new Rectangle(header.X, header.Y - 10, 520, header.Height + 20), titleColor, 0.15f);
			Royal.Text(sb, title, new Vector2(header.X + 20, header.Y + 6), titleColor, 0.55f, 0f, frame.Width * 0.55f, big: true);
			if (plan != null && !select)
				Utils.DrawBorderString(sb, plan.Info.Flavor, new Vector2(header.X + 22, header.Y + 38), new Color(200, 200, 210) * 0.85f, 0.66f);
			string key = KeybindSystem.MapKeyName;
			string hint = select
				? (shard ? Loc.T("Click a glowing room, then hold still: a hit breaks the channel   |   [{0}] to cancel", key) : Loc.T("Click a glowing room   |   [{0}] or [{1}] to cancel", KeybindSystem.KeyName(KeybindSystem.Ability), key))
				: Loc.T("[{0}] or Esc to close", key);
			Utils.DrawBorderString(sb, hint, new Vector2(header.Right - 18, header.Y + 22), new Color(190, 190, 205), 0.75f, 1f, 0.5f);
			// The purse sits in the header, just left of the hint.
			string purse = Coins.PurseAndSafe(player);
			float hintW = FontAssets.MouseText.Value.MeasureString(hint).X * 0.75f;
			float purseW = TagWidth(purse, 0.78f);
			var purseAt = new Vector2(header.Right - 18 - hintW - 36 - purseW, header.Y + 13);
			var purseBox = new Rectangle((int)purseAt.X - 34, header.Y + 9, (int)purseW + 44, 34);
			Draw.Rect(sb, purseBox, Color.Black * 0.45f);
			Draw.Border(sb, purseBox, theme.Accent * 0.4f, 1);
			Royal.DrawItem(sb, Terraria.ID.ItemID.GoldCoin, new Vector2(purseBox.X + 16, purseBox.Center.Y), 18, Color.White);
			DrawTagged(sb, purse, purseAt, Color.White, 0.78f);

			// Sidebar
			const int sideW = 340;
			var side = new Rectangle(frame.Right - sideW, header.Bottom, sideW, frame.Bottom - header.Bottom);
			DrawStats(sb, lp, side, theme);

			// The ornate frame over it all, in the floor's colour.
			Draw.Border(sb, frame, theme.Accent * 0.9f, 2);
			Draw.Border(sb, new Rectangle(frame.X + 5, frame.Y + 5, frame.Width - 10, frame.Height - 10), theme.Accent * 0.25f, 1);
			if (select)
				Draw.Border(sb, frame, new Color(110, 230, 255), 2);
			foreach (Vector2 c in new[] { new Vector2(frame.X, frame.Y), new Vector2(frame.Right, frame.Y), new Vector2(frame.X, frame.Bottom), new Vector2(frame.Right, frame.Bottom) }) {
				Royal.Diamond(sb, c, 18f, Color.Black * 0.8f);
				Royal.Diamond(sb, c, 13f, theme.Accent);
				Royal.Diamond(sb, c, 5f, Color.White * 0.8f);
			}

			// Map area and legend
			var area = new Rectangle(frame.X + 34, header.Bottom + 30, side.X - frame.X - 68, frame.Bottom - header.Bottom - 30 - 56);
			if (plan == null) {
				Utils.DrawBorderString(sb, Loc.T("You are home. The floor map fills in as you explore the Depths."), area.Center.ToVector2(), new Color(190, 190, 210), 0.95f, 0.5f, 0.5f);
				Utils.DrawBorderString(sb, Loc.T("Deepest floor opened: {0}", TerralayerWorld.Instance.MaxFloorUnlocked), area.Center.ToVector2() + new Vector2(0, 30), new Color(150, 150, 170), 0.8f, 0.5f, 0.5f);
				return;
			}
			Graph g = Fit(lp, plan, area, 78, select, alignRight: false);
			int hovered = -1;
			Point mouse = Main.MouseScreen.ToPoint();
			foreach (RoomPlan r in g.Rooms)
				if (g.Cell(r).Contains(mouse))
					hovered = r.Id;
			DrawGraph(sb, lp, plan, g, select, hovered, true);

			DrawLegend(sb, new Rectangle(frame.X + 20, frame.Bottom - 40, side.X - frame.X - 40, 30), lp, theme);

			if (hovered >= 0) {
				RoomPlan h = plan.Rooms[hovered];
				if (select)
					Main.hoverItemName = lp.CanPickRoom(hovered)
						? Loc.T("{0} to: {1}", (shard ? Loc.T("Wayshard") : Loc.T("Rift Jump")), (KindRevealed(lp, h) ? KindName(ShownKind(lp, h)) : Loc.T("explored room")))
						: depths.RoomOf(player)?.Id == hovered ? Loc.T("You are here") : shard && depths.Rooms[hovered].Entered ? Loc.T("Not cleared yet") : Loc.T("Not explored yet");
				else if (Common.Secrets.EmpressCourt.PortalShown(lp) && Common.Secrets.EmpressCourt.PortalSpot(out int courtRoom, out _) && courtRoom == hovered)
					Main.hoverItemName = Loc.T("{0}: a prismatic rift to the Empress's Court waits here", (KindRevealed(lp, h) ? KindName(ShownKind(lp, h)) : Loc.T("Unexplored")));
				else
					Main.hoverItemName = KindRevealed(lp, h) ? KindName(ShownKind(lp, h)) : Loc.T("Unexplored");

				// Either mouse button picks the room (everything else in Terralayer is right-click).
				bool click = Main.mouseLeft && Main.mouseLeftRelease || Main.mouseRight && Main.mouseRightRelease;
				if (select && click && lp.CanPickRoom(hovered)) {
					Main.mouseLeftRelease = false;
					Main.mouseRightRelease = false;
					lp.CompletePick(hovered);
				}
			}
		}

		/// <summary>The legend along the bottom: each room icon with its name.</summary>
		private static void DrawLegend(SpriteBatch sb, Rectangle box, LegacyPlayer lp, MapArt.Theme theme)
		{
			Royal.VGradient(sb, box, Color.Black * 0.55f, Color.Black * 0.35f, 3);
			Draw.Border(sb, box, theme.Accent * 0.3f, 1);
			var entries = new List<(RoomKind kind, string label)> {
				(RoomKind.Start, Loc.T("Entrance")), (RoomKind.Ambush, Loc.T("Ambush")), (RoomKind.Treasure, Loc.T("Treasure")), (RoomKind.Shrine, Loc.T("Shrine")),
				(RoomKind.Forge, Loc.T("Runeforge")), (RoomKind.Merchant, Loc.T("Merchant")), (RoomKind.Boss, Loc.T("Guardian")),
			};
			float total = entries.Sum(e => 30 + FontAssets.MouseText.Value.MeasureString(e.label).X * 0.66f) + 220;
			float scale = Math.Min(1f, box.Width / total);
			float x = box.X + 12;
			foreach (var (kind, label) in entries) {
				MapArt.Icon(sb, MapArt.IconFor(kind), new Vector2(x + 9, box.Center.Y), 18 * scale, Style(kind).color);
				Utils.DrawBorderString(sb, label, new Vector2(x + 22, box.Center.Y - 8 * scale), new Color(215, 215, 225), 0.66f * scale);
				x += (30 + FontAssets.MouseText.Value.MeasureString(label).X * 0.66f) * scale;
			}
			MapArt.Tick(sb, new Vector2(x + 8, box.Center.Y), 14 * scale);
			Utils.DrawBorderString(sb, Loc.T("Cleared"), new Vector2(x + 20, box.Center.Y - 8 * scale), new Color(215, 215, 225), 0.66f * scale);
			x += 78 * scale;
			Utils.DrawBorderString(sb, "?", new Vector2(x, box.Center.Y - 9 * scale), new Color(170, 170, 190), 0.8f * scale);
			Utils.DrawBorderString(sb, Loc.T("Unexplored"), new Vector2(x + 12, box.Center.Y - 8 * scale), new Color(215, 215, 225), 0.66f * scale);
			x += 94 * scale;
			Draw.Rect(sb, new Rectangle((int)x, box.Center.Y - 6, 12, 12), new Color(200, 30, 30));
			Utils.DrawBorderString(sb, Common.Secrets.EmpressCourt.PortalShown(lp) ? Loc.T("Sealed   (rainbow star: the Empress's Court)") : Loc.T("Sealed"), new Vector2(x + 18, box.Center.Y - 8 * scale), new Color(215, 215, 225), 0.66f * scale);
		}

		/// <summary>
		/// The sidebar: your heir (face, name, trait badges, ability charge), stat tiles, this descent, quest cards and
		/// the purse. Hover a trait badge for what it does.
		/// </summary>
		private static void DrawStats(SpriteBatch sb, LegacyPlayer lp, Rectangle side, MapArt.Theme theme)
		{
			Royal.VGradient(sb, side, new Color(16, 14, 24) * 0.94f, new Color(6, 5, 10) * 0.96f, 12);
			Draw.Rect(sb, new Rectangle(side.X, side.Y, 2, side.Height), theme.Accent * 0.6f);
			var box = new Rectangle(side.X + 16, side.Y + 14, side.Width - 30, side.Height - 24);
			float y = box.Y;
			Point mouse = Main.MouseScreen.ToPoint();

			void Line(string text, Color color, float scale = 0.8f, float gap = 4f, int indent = 0)
			{
				foreach (string l in Wrap(text, box.Width - indent, scale)) {
					DrawTagged(sb, l, new Vector2(box.X + indent, y), color, scale);
					y += 22 * scale / 0.8f;
				}
				y += gap;
			}
			void Heading(string text)
			{
				y += 8;
				Royal.Diamond(sb, new Vector2(box.X + 4, y + 9), 7f, theme.Accent * 0.6f);
				Royal.Diamond(sb, new Vector2(box.X + 4, y + 9), 4f, Color.White * 0.8f);
				Utils.DrawBorderString(sb, text.ToUpperInvariant(), new Vector2(box.X + 14, y), theme.Accent, 0.78f);
				float x = box.X + 22 + FontAssets.MouseText.Value.MeasureString(text.ToUpperInvariant()).X * 0.78f;
				Draw.Rect(sb, new Rectangle((int)x, (int)y + 9, (int)(box.Right - x), 1), theme.Accent * 0.35f);
				y += 24;
			}

			if (lp.Heir != null) {
				ClassInfo info = lp.ClassInfo;
				// The heir's card: face in a ringed medallion, name, calling.
				var card = new Rectangle(box.X - 4, (int)y - 4, box.Width + 8, 62);
				Royal.VGradient(sb, card, Color.Lerp(Color.Black, info.Color, 0.18f) * 0.8f, Color.Black * 0.5f, 4);
				Draw.Border(sb, card, info.Color * 0.5f, 1);
				var medal = new Vector2(card.X + 30, card.Center.Y);
				Royal.Glow(sb, new Rectangle((int)medal.X - 30, (int)medal.Y - 30, 60, 60), info.Color, 0.45f);
				Main.MapPlayerRenderer.DrawPlayerHead(Main.Camera, lp.Player, medal, 1f, 1.5f, info.Color);
				Royal.Text(sb, lp.HeirTitle, new Vector2(card.X + 60, card.Y + 8), info.Color, 0.95f, 0f, card.Width - 70);
				Royal.Text(sb, Loc.T("{0}  |  generation {1}", lp.Heir.ClassLabel, lp.Generation), new Vector2(card.X + 60, card.Y + 32), new Color(205, 205, 215), 0.7f, 0f, card.Width - 70);
				y = card.Bottom + 8;

				// Trait badges (hover for the effect).
				float bx = box.X;
				foreach (HeirTrait t in lp.Traits) {
					TraitInfo ti = TraitDefs.Get(t);
					float w = FontAssets.MouseText.Value.MeasureString(ti.Name).X * 0.68f + 16;
					if (bx + w > box.Right) {
						bx = box.X;
						y += 24;
					}
					var badge = new Rectangle((int)bx, (int)y, (int)w, 20);
					Color c = ti.Positive ? new Color(120, 220, 120) : new Color(240, 120, 110);
					Draw.Rect(sb, badge, Color.Lerp(Color.Black, c, 0.25f) * 0.9f);
					Draw.Border(sb, badge, c * 0.8f, 1);
					Utils.DrawBorderString(sb, ti.Name, new Vector2(badge.Center.X, badge.Y + 3), c, 0.68f, 0.5f);
					if (badge.Contains(mouse))
						Main.hoverItemName = $"{ti.Name}: {ti.Description}" + (ti.GoldBonus > 0 ? Loc.T(" (+{0:0}% gold)", ti.GoldBonus * 100) : "");
					bx += w + 6;
				}
				y += 28;
				if (lp.Heir.GoldBonus > 0)
					Line(Loc.T("Gold found +{0:0}%", lp.Heir.GoldBonus * 100), new Color(255, 210, 74), 0.72f, 2f);

				// The ability, with a charge bar.
				ClassInfo ab = lp.AbilityInfo;
				Utils.DrawBorderString(sb, $"[{KeybindSystem.KeyName(KeybindSystem.Ability)}] {ab.AbilityName}", new Vector2(box.X, y), ab.Color, 0.76f);
				y += 20;
				var bar = new Rectangle(box.X, (int)y, box.Width, 14);
				Draw.Rect(sb, bar, Color.Black * 0.6f);
				Royal.VGradient(sb, new Rectangle(bar.X, bar.Y, (int)(bar.Width * MathHelper.Clamp(lp.Charge / 100f, 0f, 1f)), bar.Height), ab.Color, Color.Lerp(ab.Color, Color.Black, 0.4f), 3);
				Draw.Border(sb, bar, ab.Color * 0.6f, 1);
				Utils.DrawBorderString(sb, Loc.T("{0}% charge", (int)lp.Charge), new Vector2(bar.Center.X, bar.Y), Color.White, 0.62f, 0.5f);
				y += 22;

				// 1.3: base stats, each with the share this descent's boons add (+X%).
				Heading(Loc.T("Stats"));
				var cells = StatCells(lp);
				const int cols = 3;
				float cw = (box.Width - (cols - 1) * 6) / (float)cols;
				for (int i = 0; i < cells.Count; i++) {
					var tile = new Rectangle((int)(box.X + (i % cols) * (cw + 6)), (int)y, (int)cw, 40);
					Draw.Rect(sb, tile, Color.White * 0.04f);
					Draw.Border(sb, tile, theme.Accent * 0.2f, 1);
					Utils.DrawBorderString(sb, cells[i].label, new Vector2(tile.X + 6, tile.Y + 3), new Color(160, 160, 175), 0.6f);
					Utils.DrawBorderString(sb, cells[i].value, new Vector2(tile.X + 6, tile.Y + 18), Color.White, 0.76f);
					DrawTagged(sb, cells[i].tag, new Vector2(tile.Right - 4 - TagWidth(cells[i].tag, 0.56f), tile.Y + 4), Color.White, 0.56f);
					if (i % cols == cols - 1 || i == cells.Count - 1)
						y += 46;
				}
			}

			var depths = DepthsSystem.Instance;
			if (lp.InRun && depths.Plan != null) {
				Heading(Loc.T("This descent"));
				int total = depths.Plan.Rooms.Count(r => r.Kind is RoomKind.Combat or RoomKind.Ambush);
				Line(Loc.T("Chambers cleared: {0}/{1}", total - depths.ChambersRemaining(), total), new Color(220, 220, 230), 0.76f, 1f);
				Line(Loc.T("Gold x{0:0.00}", lp.GoldFind * depths.StreakMultiplier) + (depths.FloorLifeMult > 1.001f ? Loc.T("   Foes x{0:0.00} life", depths.FloorLifeMult) : ""), new Color(255, 210, 120), 0.76f, 1f);
				// (Boons show in the stat tiles above, as the green +X% on each.)
				// 1.3.5: the share the family's blessings (a retirement's, quest rewards) gave this descent at the start.
				if (lp.LineBoons.Any(b => b > 0))
					Line(Loc.T("Blessings of the line: {0}", Boons.Summary(lp.LineBoons)), new Color(255, 215, 140), 0.72f, 1f);
			}

			var qp = lp.Player.GetModPlayer<QuestPlayer>();
			Heading(Loc.T("Quests  {0}/{1}  |  {2}", qp.SlotsUsed, qp.Slots, qp.RankInfo.Name));
			if (qp.Active.Count == 0)
				Line(Loc.T("None accepted. Visit the Herald on the plaza."), new Color(170, 170, 185), 0.74f);
			// 1.3: full details: what to do and progress, each on its own little card.
			string weapon = qp.StartingWeaponName();
			foreach (Quest q in qp.Active) {
				float top = y;
				Color sc = QuestDefs.StarColor(q.Stars);
				string mark = q.Complete ? Loc.T("  [c/78FF8C:done - claim it]") : QuestDefs.Target(q) > 1 ? $"  {q.Progress}/{QuestDefs.Target(q)}" : "";
				y += 4;
				Line($"{new string('*', q.Stars)} {QuestDefs.Title(q)}{mark}", sc, 0.72f, 0f, 10);
				Line(QuestDefs.Describe(q, weapon), new Color(185, 185, 200), 0.64f, 0f, 10);
				y += 2; // 1.3.4: no rewards line here (the Herald's board shows them)
				var qcard = new Rectangle(box.X - 2, (int)top, box.Width + 4, (int)(y - top) + 2);
				Draw.Border(sb, qcard, sc * 0.35f, 1);
				Draw.Rect(sb, new Rectangle(qcard.X, qcard.Y, 3, qcard.Height), sc * 0.85f);
				y += 6;
			}
		}

		private static float TagWidth(string tagged, float scale) => FontAssets.MouseText.Value.MeasureString(StripTags(tagged)).X * scale;

		/// <summary>A quest reward in a few words.</summary>
		private static string RewardLabel(QuestReward r) => r.Kind switch {
			RewardKind.Gold => $"{r.Amount}g",
			RewardKind.WeaponRune => Loc.T("{0} weapon rune", RarityDefs.Name(r.Rarity)),
			RewardKind.ArmorRune => Loc.T("{0} armour rune", RarityDefs.Name(r.Rarity)),
			RewardKind.Potions => Loc.T("{0} potions", r.Amount),
			RewardKind.Tempering => Loc.T("+{0} tempering", r.Amount),
			RewardKind.Blessing => Loc.T("{0} boon", r.Amount) + (r.Amount == 1 ? "" : "s"),
			_ => QuestDefs.RewardText(r)
		};

		/// <summary>"(+9%)" in green for a boon bonus, "(-4%)" in red for a penalty, a grey "(+0%)" for none.</summary>
		private static string BoonTag(double pct) => pct > 0.5 ? Loc.T("[c/78FF8C:+{0:0}%]", pct) : pct < -0.5 ? Loc.T("[c/FF6E6E:{0:0}%]", pct) : Loc.T("[c/8C8C9B:+0%]");

		/// <summary>How much a flat boon bonus adds, as a share of the stat without it.</summary>
		private static double Share(double boon, double total) => boon == 0 ? 0 : boon / Math.Max(1, total - boon) * 100;

		/// <summary>The current heir's stats (label, value), each with what this descent's boons add.</summary>
		private static List<(string label, string value, string tag)> StatCells(LegacyPlayer lp)
		{
			Player p = lp.Player;
			int[] b = lp.RunBoons;
			int life = p.statLifeMax2, mana = p.statManaMax2, def = p.statDefense;
			double dmg = (p.GetTotalDamage(DamageClass.Generic).Additive - 1f) * 100;
			double crit = p.GetTotalCritChance(DamageClass.Generic);
			double atk = (p.GetTotalAttackSpeed(DamageClass.Generic) - 1f) * 100;
			double move = (p.moveSpeed - 1f) * 100;
			double regen = p.lifeRegen / 2.0;
			double gold = (lp.GoldFind - 1f) * 100;
			string Signed(double v) => v >= 0 ? $"+{v:0}" : $"{v:0}";
			int regenBoon = b[(int)BoonStat.Regen];
			return new List<(string, string, string)> {
				(Loc.T("Life"), $"{life}", BoonTag(Share(15 * b[(int)BoonStat.Life], life))),
				(Loc.T("Mana"), $"{mana}", BoonTag(Share(20 * b[(int)BoonStat.Mana], mana))),
				(Loc.T("Defense"), $"{def}", BoonTag(Share(2 * b[(int)BoonStat.Defense], def))),
				(Loc.T("Damage"), $"{Signed(dmg)}%", BoonTag(4 * b[(int)BoonStat.Damage])),
				(Loc.T("Crit"), $"{crit:0}%", BoonTag(3 * b[(int)BoonStat.Crit])),
				(Loc.T("Atk speed"), $"{Signed(atk)}%", BoonTag(4 * b[(int)BoonStat.AttackSpeed])),
				(Loc.T("Move"), $"{Signed(move)}%", BoonTag(5 * b[(int)BoonStat.Speed])),
				(Loc.T("Regen"), Loc.T("{0:0.#}/s", regen), regenBoon > 0 ? Loc.T("[c/78FF8C:+{0}/s]", regenBoon) : Loc.T("[c/8C8C9B:+0/s]")),
				(Loc.T("Gold"), $"{Signed(gold)}%", BoonTag(6 * b[(int)BoonStat.GoldFind])),
			};
		}

		// ------------------------------------------------------------------ text helpers

		private static void DrawTagged(SpriteBatch sb, string text, Vector2 at, Color color, float scale)
		{
			var snippets = ChatManager.ParseMessage(text, color).ToArray();
			ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, snippets, at, 0f, Vector2.Zero, new Vector2(scale), out _);
		}

		/// <summary>Word-wraps text; a [c/RRGGBB:...] colour tag is kept whole so it never splits across lines.</summary>
		private static IEnumerable<string> Wrap(string text, float width, float scale)
		{
			var font = FontAssets.MouseText.Value;
			string line = "";
			var words = System.Text.RegularExpressions.Regex.Matches(text, @"\[c/[0-9A-Fa-f]{6}:[^\]]*\]|\S+").Select(m => m.Value);
			foreach (string word in words) {
				string attempt = line.Length == 0 ? word : line + " " + word;
				if (line.Length > 0 && font.MeasureString(StripTags(attempt)).X * scale > width) {
					yield return line;
					line = word;
				}
				else
					line = attempt;
			}
			if (line.Length > 0)
				yield return line;
		}

		private static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"\[c/[0-9A-Fa-f]{6}:([^\]]*)\]", "$1");
	}
}
