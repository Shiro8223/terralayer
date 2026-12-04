using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terralayer.Common.Depths;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using D = Terralayer.UI.Draw;
using Terralayer.Common.Utilities;

namespace Terralayer.UI
{
	/// <summary>
	/// The Gate of the Depths: the Gatekeeper's Descend opens it. One click on a difficulty remembers it and goes down;
	/// the last one picked is outlined (Normal until another is chosen). A small x backs out. Kept plain and dark.
	/// </summary>
	public class DifficultyUI : UIState
	{
		public static readonly Color Blood = new(170, 34, 40);
		public static readonly Color Bone = new(226, 214, 196);

		private GatePanel root;
		private RichText info;

		public override void OnInitialize()
		{
			root = new GatePanel { HAlign = 0.5f, VAlign = 0.5f };
			root.Width.Set(560, 0);
			root.Height.Set(286, 0);
			Append(root);

			var close = new CloseX(() => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(26, 0);
			close.Height.Set(26, 0);
			close.Left.Set(-34, 1f);
			close.Top.Set(8, 0);
			root.Append(close);

			for (int i = 0; i < (int)DungeonDifficulty.Count; i++) {
				var tile = new DifficultyTile((DungeonDifficulty)i);
				tile.Width.Set(160, 0);
				tile.Height.Set(150, 0);
				tile.Top.Set(52, 0);
				tile.Left.Set(24 + i * 176, 0);
				root.Append(tile);
			}

			info = new RichText("", 0.76f, Bone, true);
			info.Left.Set(24, 0);
			info.Top.Set(212, 0);
			info.Width.Set(-48, 1f);
			root.Append(info);
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			bool challenge = Common.Speedrun.ChallengeWorld.Active;
			DungeonDifficulty last = challenge ? DungeonDifficulty.Normal : lp.ChosenDifficulty;
			DungeonDifficulty shown = DifficultyTile.Hovered ?? last;
			string text = challenge
				? Loc.T("A challenge world always runs at Normal difficulty. Click to descend.")
				: DifficultyDefs.Describe(shown) + (DifficultyTile.Hovered == null ? Loc.T(" Last chosen: {0}.", DifficultyDefs.Tag(last)) : "");
			info.SetText(text);
			DifficultyTile.Hovered = null;
			UIFactory.CaptureMouse(root);
		}
	}

	/// <summary>A plain dark panel with a thin blood-red edge and the title.</summary>
	public class GatePanel : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			D.Rect(sb, new Rectangle(r.X + 6, r.Y + 8, r.Width, r.Height), Color.Black * 0.5f);
			Royal.VGradient(sb, r, new Color(22, 14, 18), new Color(8, 5, 7), 8);
			D.Border(sb, r, DifficultyUI.Blood * 0.8f, 1);
			Utils.DrawBorderString(sb, Loc.T("Choose your descent"), new Vector2(r.X + 24, r.Y + 14), DifficultyUI.Bone, 1f);
			D.Rect(sb, new Rectangle(r.X + 24, r.Y + 40, r.Width - 48, 1), DifficultyUI.Blood * 0.5f);
		}
	}

	/// <summary>A small x that closes the window.</summary>
	public class CloseX : UIElement
	{
		public CloseX(Action onClick)
		{
			OnLeftClick += (_, _) => {
				SoundEngine.PlaySound(SoundID.MenuClose);
				onClick?.Invoke();
			};
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Color c = IsMouseHovering ? Color.White : DifficultyUI.Bone * 0.6f;
			var m = r.Center.ToVector2();
			D.Line(sb, m + new Vector2(-6, -6), m + new Vector2(6, 6), c, 2f);
			D.Line(sb, m + new Vector2(-6, 6), m + new Vector2(6, -6), c, 2f);
		}
	}

	/// <summary>One difficulty: its icon, name and gold. One click remembers it and descends.</summary>
	public class DifficultyTile : UIElement
	{
		public static DungeonDifficulty? Hovered;

		private readonly DungeonDifficulty difficulty;
		private static Asset<Texture2D>[] icons;

		public DifficultyTile(DungeonDifficulty d) => difficulty = d;

		private static Texture2D Icon(DungeonDifficulty d)
		{
			icons ??= new[] {
				Main.Assets.Request<Texture2D>("Images/UI/WorldCreation/IconDifficultyNormal"),
				Main.Assets.Request<Texture2D>("Images/UI/WorldCreation/IconDifficultyExpert"),
				Main.Assets.Request<Texture2D>("Images/UI/WorldCreation/IconDifficultyMaster"),
			};
			return icons[(int)d].Value;
		}

		private bool Locked => Common.Speedrun.ChallengeWorld.Active && difficulty != DungeonDifficulty.Normal;

		public override void MouseOver(UIMouseEvent evt)
		{
			base.MouseOver(evt);
			if (!Locked)
				SoundEngine.PlaySound(SoundID.MenuTick);
		}

		public override void LeftClick(UIMouseEvent evt)
		{
			base.LeftClick(evt);
			if (Locked)
				return;
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (!Common.Speedrun.ChallengeWorld.Active)
				lp.ChosenDifficulty = difficulty; // remembered for every descent after
			ModContent.GetInstance<UISystem>().CloseAll();
			SoundEngine.PlaySound(SoundID.MenuOpen);
			lp.RequestEnterRun(1);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			bool last = (Common.Speedrun.ChallengeWorld.Active ? DungeonDifficulty.Normal : lp.ChosenDifficulty) == difficulty;
			bool hover = IsMouseHovering && !Locked;
			if (IsMouseHovering)
				Hovered = difficulty;
			Rectangle r = GetDimensions().ToRectangle();
			Color c = DifficultyDefs.Color(difficulty);

			D.Rect(sb, r, hover ? Color.Lerp(new Color(26, 18, 22), c, 0.12f) : new Color(18, 12, 15));
			D.Border(sb, r, hover ? c : last ? c * 0.6f : new Color(56, 40, 44), hover || last ? 2 : 1);

			Texture2D tex = Icon(difficulty);
			float scale = Math.Min(56f / tex.Width, 56f / tex.Height);
			sb.Draw(tex, new Vector2(r.Center.X, r.Y + 46), null, Locked ? Color.Gray * 0.4f : hover ? Color.White : new Color(200, 190, 190), 0f, tex.Size() / 2f, scale, SpriteEffects.None, 0f);
			Utils.DrawBorderString(sb, DifficultyDefs.Name(difficulty), new Vector2(r.Center.X, r.Bottom - 50), c, 0.9f, 0.5f);
			Utils.DrawBorderString(sb, Loc.T("{0:0.##}x gold", DifficultyDefs.Gold(difficulty)), new Vector2(r.Center.X, r.Bottom - 27), new Color(230, 200, 110), 0.7f, 0.5f);
		}
	}
}
