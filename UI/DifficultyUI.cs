using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terralayer.Common.Depths;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace Terralayer.UI
{
	/// <summary>
	/// 1.3.3: the Gatekeeper's difficulty picker. Three icons (vanilla's world-difficulty art): click one to choose it.
	/// The chosen one is framed in its colour; hovering any shows what it does.
	/// </summary>
	public class DifficultyUI : UIState
	{
		private UIPanel root;
		private RichText info;

		public override void OnInitialize()
		{
			root = UIFactory.Panel(520, 270, new Color(26, 24, 40) * 0.97f);
			root.BorderColor = new Color(200, 170, 110);
			Append(root);

			var title = new UIText("Descent difficulty", 0.5f, large: true);
			title.Top.Set(2, 0);
			root.Append(title);

			var close = new TextButton("Close", () => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(80, 0);
			close.Height.Set(32, 0);
			close.HAlign = 1f;
			root.Append(close);

			for (int i = 0; i < (int)DungeonDifficulty.Count; i++) {
				var tile = new DifficultyTile((DungeonDifficulty)i);
				tile.Width.Set(140, 0);
				tile.Height.Set(124, 0);
				tile.Top.Set(44, 0);
				tile.Left.Set(16 + i * 158, 0);
				root.Append(tile);
			}

			info = new RichText("", 0.8f, new Color(220, 220, 235), true);
			info.Top.Set(178, 0);
			info.Width.Set(0, 1f);
			root.Append(info);
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			DungeonDifficulty shown = DifficultyTile.Hovered ?? lp.ChosenDifficulty;
			string text = DifficultyDefs.Describe(shown);
			if (Common.Speedrun.ChallengeWorld.Active)
				text = "A challenge world always runs at Normal difficulty, the same for everyone.";
			else if (DifficultyTile.Hovered == null)
				text = $"Chosen: {DifficultyDefs.Tag(lp.ChosenDifficulty)}. {text} Your choice holds until you change it.";
			info.SetText(text);
			DifficultyTile.Hovered = null;
			UIFactory.CaptureMouse(root);
		}
	}

	/// <summary>One clickable difficulty: its icon, its name, and a frame in its colour when chosen.</summary>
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

		public override void LeftClick(UIMouseEvent evt)
		{
			base.LeftClick(evt);
			if (Common.Speedrun.ChallengeWorld.Active)
				return;
			Main.LocalPlayer.GetModPlayer<LegacyPlayer>().ChosenDifficulty = difficulty;
			SoundEngine.PlaySound(SoundID.MenuTick);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			bool locked = Common.Speedrun.ChallengeWorld.Active;
			bool chosen = (locked ? DungeonDifficulty.Normal : lp.ChosenDifficulty) == difficulty;
			if (IsMouseHovering)
				Hovered = difficulty;
			Rectangle r = GetDimensions().ToRectangle();
			Color c = DifficultyDefs.Color(difficulty);

			global::Terralayer.UI.Draw.Rect(sb, r, (chosen ? Color.Lerp(new Color(34, 32, 54), c, 0.28f) : new Color(34, 32, 54)) * 0.95f);
			global::Terralayer.UI.Draw.Border(sb, r, chosen ? c : IsMouseHovering ? c * 0.6f : new Color(70, 68, 90), chosen ? 3 : 2);

			Texture2D tex = Icon(difficulty);
			float scale = Math.Min(64f / tex.Width, 64f / tex.Height) * (IsMouseHovering ? 1.08f : 1f);
			Color tint = locked && difficulty != DungeonDifficulty.Normal ? Color.Gray * 0.5f : Color.White;
			sb.Draw(tex, new Vector2(r.Center.X, r.Y + 44), null, tint, 0f, tex.Size() / 2f, scale, SpriteEffects.None, 0f);

			string name = DifficultyDefs.Name(difficulty);
			Utils.DrawBorderString(sb, name, new Vector2(r.Center.X, r.Bottom - 40), c, 0.9f, 0.5f);
			string gold = $"{DifficultyDefs.Gold(difficulty):0.##}x gold";
			Utils.DrawBorderString(sb, gold, new Vector2(r.Center.X, r.Bottom - 18), new Color(255, 215, 90), 0.72f, 0.5f);
		}
	}
}
