using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Depths;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terraria;

namespace Terralayer.UI
{
	/// <summary>
	/// 1.3.3: arrows at the edge of the screen pointing at every rift in the room you're in that's out of sight, in the
	/// rift's own colour (blue new room, green explored, gold home, purple descend...) with its distance in tiles. You
	/// can find the way on without staring at the minimap. Sealed rifts show faded. Drawn in UI space.
	/// </summary>
	public static class RiftArrows
	{
		private const float Margin = 44f;

		public static void Draw(SpriteBatch sb)
		{
			Player p = Main.LocalPlayer;
			var lp = p.GetModPlayer<LegacyPlayer>();
			var depths = DepthsSystem.Instance;
			if (p.dead || !lp.InRun || depths.Plan == null || Main.playerInventory)
				return;
			RoomPlan room = depths.RoomOf(p);
			if (room == null)
				return;

			float w = UISystem.UIWidth, h = UISystem.UIHeight;
			var center = new Vector2(w / 2f, h / 2f);
			Texture2D tex = GenTextures.Arrow;
			var origin = tex.Size() / 2f;
			float bob = 3f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 5f);

			var targets = new System.Collections.Generic.List<(Point pos, Color color, bool active)>();
			foreach (RiftPlan rift in depths.Plan.Rifts) {
				if (rift.Room != room.Id)
					continue;
				var (visible, color, _) = RiftRenderer.Look(lp, depths, rift);
				if (visible)
					targets.Add((rift.Pos, color, depths.RiftActive(rift)));
			}
			// 1.3.3: the prismatic rift to the Empress's Court, when it's in this room.
			if (Common.Secrets.EmpressCourt.PortalShown(lp) && Common.Secrets.EmpressCourt.PortalSpot(out int courtRoom, out Point courtSpot) && courtRoom == room.Id)
				targets.Add((courtSpot, Main.DiscoColor, true));

			foreach (var (pos, color, active) in targets) {
				var world = new Vector2(pos.X * 16 + 8, (pos.Y - 2) * 16);
				Vector2 screen = Vector2.Transform(world - Main.screenPosition, Main.GameViewMatrix.ZoomMatrix) / Main.UIScale;
				if (screen.X >= Margin && screen.X <= w - Margin && screen.Y >= Margin && screen.Y <= h - Margin)
					continue; // in sight: the rift speaks for itself

				// Where the line from the screen's centre to the rift leaves the inner rectangle.
				Vector2 dir = screen - center;
				float tx = Math.Abs(dir.X) > 0.01f ? ((dir.X > 0 ? w - Margin : Margin) - center.X) / dir.X : float.MaxValue;
				float ty = Math.Abs(dir.Y) > 0.01f ? ((dir.Y > 0 ? h - Margin : Margin) - center.Y) / dir.Y : float.MaxValue;
				Vector2 unit = Vector2.Normalize(dir);
				Vector2 at = center + dir * Math.Min(tx, ty) + unit * bob;
				float rot = dir.ToRotation();

				float alpha = active ? 1f : 0.4f;
				sb.Draw(tex, at, null, Color.Black * (0.75f * alpha), rot, origin, 0.62f, SpriteEffects.None, 0f);
				sb.Draw(tex, at, null, color * alpha, rot, origin, 0.5f, SpriteEffects.None, 0f);
				int tiles = (int)(Vector2.Distance(p.Center, world) / 16f);
				Utils.DrawBorderString(sb, tiles.ToString(), at - unit * 26f, color * alpha, 0.72f, 0.5f, 0.5f);
			}
		}
	}
}
