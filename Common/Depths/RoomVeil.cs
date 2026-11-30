using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.World;
using Terralayer.UI;
using Terraria;
using Terraria.ModLoader;

namespace Terralayer.Common.Depths
{
	/// <summary>
	/// 1.3: while you're in a Depths room, everything beyond its outer walls is veiled in darkness. Rooms are separate
	/// places joined only by rifts, but Terraria draws anything lit, even through solid rock, so you could see what
	/// lay outside: other rooms' shells floating in the sky, or leftovers of older floors cut in half by the room you
	/// stand in (worlds from before 1.3 kept every session's last floor). The veil fades in over the outermost tiles
	/// of the room's shell and covers everything past it. Players, NPCs and projectiles still draw on top.
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public class RoomVeil : ModSystem
	{
		/// <summary>How many tiles of the shell the veil fades in over.</summary>
		private const int Fade = 4;

		public override void PostDrawTiles()
		{
			if (!TerralayerWorld.Active || Main.gameMenu)
				return;
			RoomPlan room = DepthsSystem.Instance.RoomOf(Main.LocalPlayer);
			if (room == null)
				return;

			Vector2 screen = Main.screenPosition;
			var view = new Rectangle((int)screen.X - 64, (int)screen.Y - 64, Main.screenWidth + 128, Main.screenHeight + 128);
			var bounds = new Rectangle(room.Bounds.X * 16, room.Bounds.Y * 16, room.Bounds.Width * 16, room.Bounds.Height * 16);
			if (bounds.Contains(view))
				return; // nothing outside the room is on screen

			SpriteBatch sb = Main.spriteBatch;
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
				RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);

			// Solid darkness outside the room.
			Outside(sb, view, bounds, screen, Color.Black);
			// A soft edge: rings over the shell's outermost tiles, darker toward the outside.
			for (int k = 1; k <= Fade; k++) {
				Rectangle outer = bounds, inner = bounds;
				outer.Inflate(-(k - 1) * 16, -(k - 1) * 16);
				inner.Inflate(-k * 16, -k * 16);
				Ring(sb, outer, inner, screen, Color.Black * (1f - k / (float)(Fade + 1)));
			}
			sb.End();
		}

		/// <summary>Fills the part of <paramref name="view"/> outside <paramref name="hole"/> (world pixels).</summary>
		private static void Outside(SpriteBatch sb, Rectangle view, Rectangle hole, Vector2 screen, Color color)
		{
			int top = hole.Top, bottom = hole.Bottom;
			if (top > view.Top)
				Fill(sb, new Rectangle(view.Left, view.Top, view.Width, top - view.Top), screen, color);
			if (bottom < view.Bottom)
				Fill(sb, new Rectangle(view.Left, bottom, view.Width, view.Bottom - bottom), screen, color);
			int midTop = System.Math.Max(top, view.Top), midBottom = System.Math.Min(bottom, view.Bottom);
			if (midBottom <= midTop)
				return;
			if (hole.Left > view.Left)
				Fill(sb, new Rectangle(view.Left, midTop, hole.Left - view.Left, midBottom - midTop), screen, color);
			if (hole.Right < view.Right)
				Fill(sb, new Rectangle(hole.Right, midTop, view.Right - hole.Right, midBottom - midTop), screen, color);
		}

		/// <summary>Fills the frame between <paramref name="outer"/> and <paramref name="inner"/> (world pixels).</summary>
		private static void Ring(SpriteBatch sb, Rectangle outer, Rectangle inner, Vector2 screen, Color color)
		{
			Fill(sb, new Rectangle(outer.Left, outer.Top, outer.Width, inner.Top - outer.Top), screen, color);
			Fill(sb, new Rectangle(outer.Left, inner.Bottom, outer.Width, outer.Bottom - inner.Bottom), screen, color);
			Fill(sb, new Rectangle(outer.Left, inner.Top, inner.Left - outer.Left, inner.Height), screen, color);
			Fill(sb, new Rectangle(inner.Right, inner.Top, outer.Right - inner.Right, inner.Height), screen, color);
		}

		private static void Fill(SpriteBatch sb, Rectangle world, Vector2 screen, Color color)
		{
			if (world.Width <= 0 || world.Height <= 0)
				return;
			Draw.Rect(sb, new Rectangle(world.X - (int)screen.X, world.Y - (int)screen.Y, world.Width, world.Height), color);
		}
	}
}
