using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Depths;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.UI;
using D = Terralayer.UI.Draw;
using Terralayer.Common.Utilities;

namespace Terralayer.UI
{
	/// <summary>
	/// After a room is cleared: pick one of three cards. 1.3.4: a sleek selector rather than boxed cards. Each choice is
	/// a sheer dark pane edged by a hairline in its rarity's colour, with the icon floating on a soft glow; the whole pane
	/// is the button. Rarity still has weight: rarer cards stand taller and glow brighter, Epic ones carry drifting
	/// motes and Legendary ones slow rays behind the icon. When an offer appears the panes rise and fade in from below,
	/// one after another. The bell mutes the screen: rewards then stack quietly in a gold chest (bottom right, with a
	/// red count) until you click it.
	/// </summary>
	public class RoomRewardUI : UIState
	{
		// 1.3.4: smaller panes, set lower, so the tallest (Legendary, lifted on hover) stays clear of the heading.
		private const int CardW = 236, CardGap = 16, CardTop = 92, CardH = 206, LiftPerTier = 2; // rarer panes stand only a touch taller
		private UIElement root;
		private RewardHeader header;
		private readonly RewardCardView[] cards = new RewardCardView[3];
		private readonly RichText[] bodies = new RichText[3];
		private readonly QuestWarnIcon[] warns = new QuestWarnIcon[3];
		private int shownSerial = -1;
		private float age;

		public override void OnInitialize()
		{
			root = new UIElement { HAlign = 0.5f, VAlign = 0.9f };
			root.Width.Set(3 * CardW + 2 * CardGap + 160, 0); // room either side for the bell and Later
			root.Height.Set(CardTop + CardH + 12, 0);
			Append(root);

			header = new RewardHeader();
			header.Width.Set(0, 1f);
			header.Height.Set(50, 0);
			root.Append(header);

			for (int i = 0; i < 3; i++) {
				var card = new RewardCardView(i);
				card.Left.Set(80 + i * (CardW + CardGap), 0);
				card.Width.Set(CardW, 0);
				card.Height.Set(CardH, 0);
				card.Top.Set(CardTop, 0);
				root.Append(card);
				cards[i] = card;

				bodies[i] = new RichText("", 0.7f, new Color(225, 222, 235), true);
				bodies[i].Left.Set(16, 0);
				bodies[i].Top.Set(RewardCardView.BodyTop, 0);
				bodies[i].Width.Set(-32, 1f);
				card.Append(bodies[i]);

				warns[i] = new QuestWarnIcon();
				warns[i].Width.Set(26, 0);
				warns[i].Height.Set(26, 0);
				warns[i].Left.Set(-36, 1f);
				warns[i].Top.Set(30, 0);
				card.Append(warns[i]);
			}

			var bell = new BellButton();
			bell.Width.Set(34, 0);
			bell.Height.Set(34, 0);
			bell.Left.Set(-48, 1f);
			bell.Top.Set(8, 0);
			root.Append(bell);

			var later = new LaterButton();
			later.Width.Set(70, 0);
			later.Height.Set(24, 0);
			later.Left.Set(-128, 1f);
			later.Top.Set(13, 0);
			root.Append(later);
		}

		/// <summary>Each time the screen opens, the panes rise into place again.</summary>
		public override void OnActivate() => age = 0f;

		private static float EaseOut(float p) => 1f - (1f - p) * (1f - p) * (1f - p);

		public override void Update(GameTime gameTime)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (lp.OfferSerial != shownSerial) {
				shownSerial = lp.OfferSerial;
				age = 0f; // a new offer (the next of a stack, say) rises in afresh
			}
			age += 1f / 60f;
			header.Opacity = MathHelper.Clamp(age / 0.25f, 0f, 1f);

			for (int i = 0; i < 3; i++) {
				RewardCard c = lp.OfferedCards[i];
				CardInfo info = RewardCards.Get(c.Type);
				// Rise and fade in from below, one after another.
				float p = MathHelper.Clamp((age - 0.08f - i * 0.09f) / 0.42f, 0f, 1f);
				float e = EaseOut(p);
				// Rarity has weight: the rarer the card, the taller it stands.
				int lift = (int)info.Rarity * LiftPerTier;
				cards[i].Top.Set(CardTop - lift + (1f - e) * 56f - 4f * cards[i].HoverT, 0);
				cards[i].Height.Set(CardH + lift, 0);
				cards[i].Opacity = e;
				cards[i].Set(info, lp.CardIcon(c), RewardCards.IsRestoration(c.Type));
				bodies[i].SetText(lp.CardText(c));
				bodies[i].Opacity = e;
				warns[i].Text = lp.QuestWarning(c);
				warns[i].Opacity = e;
			}
			root.Recalculate();
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}

		/// <summary>A little bell drawn in gold: a dome, a lip and a clapper, tilted by <paramref name="swing"/>.</summary>
		public static void Bell(SpriteBatch sb, Vector2 c, float scale, float swing, bool muted)
		{
			Color gold = muted ? new Color(150, 140, 120) : Royal.Gold;
			var m = Matrix.CreateRotationZ(swing);
			Vector2 P(float x, float y) => c + Vector2.Transform(new Vector2(x, y) * scale, m);
			// Dome: stacked lines widening downward.
			for (int i = 0; i <= 14; i++) {
				float y = -11 + i;
				float w = 4 + i * 0.6f;
				D.Line(sb, P(-w, y), P(w, y), Color.Lerp(gold, Color.White, i < 4 ? 0.3f : 0f), 1.4f * scale);
			}
			D.Line(sb, P(-13, 4), P(13, 4), gold, 3f * scale);
			SkillArt.DrawDisc(sb, P(0, 8), 3f * scale, gold);
			SkillArt.DrawDisc(sb, P(0, -13), 2.2f * scale, gold);
			if (muted)
				D.Line(sb, c + new Vector2(-14, 12) * scale, c + new Vector2(14, -14) * scale, new Color(230, 60, 60), 3f * scale);
		}
	}

	/// <summary>The reward chest's screen: just the chest, bottom right.</summary>
	public class RewardChestState : UIState
	{
		public override void OnInitialize()
		{
			var chest = new RewardChest { HAlign = 1f, VAlign = 1f };
			chest.Width.Set(60, 0);
			chest.Height.Set(60, 0);
			chest.Left.Set(-34, 0);
			chest.Top.Set(-70, 0);
			Append(chest);
		}
	}

	/// <summary>
	/// 1.3.4: muted room rewards wait behind a gold chest on a golden diamond, like a buff icon: a red count in its corner,
	/// a tooltip on hover, and a click opens the choice for the stack.
	/// </summary>
	public class RewardChest : UIElement
	{
		public RewardChest()
		{
			OnLeftClick += (_, _) => {
				var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
				if (lp.PendingRoomRewards <= 0)
					return;
				lp.RewardsOpen = true;
				SoundEngine.PlaySound(SoundID.Unlock);
			};
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		// Only the diamond counts as the button, not the square around it.
		public override bool ContainsPoint(Vector2 point)
		{
			Vector2 c = GetDimensions().Center();
			return Math.Abs(point.X - c.X) + Math.Abs(point.Y - c.Y) <= GetDimensions().Width / 2f;
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			CalculatedStyle d = GetDimensions();
			Vector2 c = d.Center();
			float t = Main.GlobalTimeWrappedHourly;
			bool hover = IsMouseHovering;
			float pulse = 0.75f + 0.25f * (float)Math.Sin(t * 3f);
			float side = d.Width / 1.414f; // a rotated square whose points touch the box

			// The golden diamond: shadow, dark rim, gold face, a lighter top facet and a sheen.
			Royal.Glow(sb, new Rectangle((int)c.X - 50, (int)c.Y - 50, 100, 100), Royal.Gold, (hover ? 0.55f : 0.3f) * pulse);
			Royal.Diamond(sb, c + new Vector2(2, 3), side, Color.Black * 0.5f);
			Royal.Diamond(sb, c, side, new Color(110, 72, 18));
			Royal.Diamond(sb, c, side - 4, hover ? new Color(255, 214, 100) : new Color(226, 172, 60));
			Royal.Diamond(sb, c, side - 10, hover ? new Color(240, 190, 80) : new Color(196, 140, 40));
			Royal.Diamond(sb, c - new Vector2(0, side * 0.18f), side * 0.42f, Color.White * 0.18f);

			// The gold chest, bobbing a little.
			float bob = (float)Math.Sin(t * 2.2f) * 1.5f;
			Royal.DrawItem(sb, ItemID.GoldChest, c + new Vector2(0, bob), 30, Color.White);

			// The red count.
			var badge = c + new Vector2(side * 0.5f, -side * 0.5f);
			SkillArt.DrawDisc(sb, badge, 11, Color.Black * 0.6f);
			SkillArt.DrawDisc(sb, badge, 10, new Color(220, 40, 40));
			SkillArt.DrawRing(sb, badge, 10, Color.White * 0.9f);
			string n = lp.PendingRoomRewards > 99 ? "99+" : lp.PendingRoomRewards.ToString();
			Utils.DrawBorderString(sb, n, badge + new Vector2(0, 2), Color.White, n.Length > 1 ? 0.62f : 0.74f, 0.5f, 0.5f);

			if (hover) {
				Main.LocalPlayer.mouseInterface = true;
				Main.hoverItemName = Loc.T("{0} room {^1:reward;rewards} waiting\nClick to choose", lp.PendingRoomRewards, lp.PendingRoomRewards);
			}
		}
	}

	/// <summary>The heading: "ROOM CLEARED" between two thin gold rules, and how many more are waiting.</summary>
	public class RewardHeader : UIElement
	{
		public float Opacity = 1f;

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (Opacity <= 0.01f)
				return;
			Rectangle r = GetDimensions().ToRectangle();
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			float a = Opacity;
			const string title = "ROOM CLEARED";
			float w = Royal.Measure(title, 0.46f, big: true).X;
			Royal.Text(sb, title, new Vector2(r.Center.X, r.Y + 8), Royal.Gold * a, 0.46f, 0.5f, 0f, big: true);
			int y = r.Y + 24, gap = (int)(w / 2) + 18, len = 150;
			D.Rect(sb, new Rectangle(r.Center.X - gap - len, y, len, 1), Royal.Gold * 0.45f * a);
			D.Rect(sb, new Rectangle(r.Center.X + gap, y, len, 1), Royal.Gold * 0.45f * a);
			Royal.Diamond(sb, new Vector2(r.Center.X - gap - len - 4, y + 0.5f), 6f, Royal.Gold * 0.7f * a);
			Royal.Diamond(sb, new Vector2(r.Center.X + gap + len + 4, y + 0.5f), 6f, Royal.Gold * 0.7f * a);
			string sub = lp.PendingRoomRewards > 1 ? Loc.T("Choose a reward  -  {0} waiting", lp.PendingRoomRewards) : Loc.T("Choose a reward");
			Royal.Text(sb, sub, new Vector2(r.Center.X, r.Y + 40), Royal.Parchment * 0.75f * a, 0.7f, 0.5f);
		}
	}

	/// <summary>
	/// One choice: a sheer dark pane (no gradient, no heavy frame) edged by hairlines and corner ticks in its rarity's
	/// colour. The rarity sits small at the top, the icon floats on a soft glow, then the name, a rule, the text and a
	/// thin CHOOSE strip. The whole pane is the button; it lifts and warms when hovered.
	/// </summary>
	public class RewardCardView : UIElement
	{
		public const int BodyTop = 92;
		private readonly int slot;
		private CardInfo info;
		private int icon;
		private bool restoration;
		/// <summary>0-1: set by RoomRewardUI as the pane fades in.</summary>
		public float Opacity = 1f;
		/// <summary>0-1: eases towards 1 while hovered.</summary>
		public float HoverT;

		public RewardCardView(int slot)
		{
			this.slot = slot;
			OnLeftClick += (evt, _) => {
				// Not while it's still fading in, and not from the quest warning (hovering that is for reading).
				if (Opacity < 0.6f || evt.Target is QuestWarnIcon)
					return;
				Main.LocalPlayer.GetModPlayer<LegacyPlayer>().PickCard(this.slot);
			};
			// The text inside the pane bubbles its hover up here too: tick only when the pointer first arrives.
			OnMouseOver += (_, _) => {
				if (HoverT < 0.3f && Opacity > 0.6f)
					SoundEngine.PlaySound(SoundID.MenuTick);
			};
		}

		public void Set(CardInfo info, int icon, bool restoration)
		{
			this.info = info;
			this.icon = icon;
			this.restoration = restoration;
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			bool hover = IsMouseHovering && Opacity > 0.6f;
			HoverT = MathHelper.Lerp(HoverT, hover ? 1f : 0f, 0.2f);
		}

		private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (info == null || Opacity <= 0.01f)
				return;
			Rectangle r = GetDimensions().ToRectangle();
			float a = Opacity, h = HoverT;
			float t = Main.GlobalTimeWrappedHourly;
			int tier = (int)info.Rarity;
			Color c = RarityDefs.Color(info.Rarity);
			float pulse = 0.8f + 0.2f * (float)Math.Sin(t * 2.5f + slot);

			// The pane: sheer and dark, warming a touch towards its colour when hovered.
			D.Rect(sb, r, Color.Black * (0.45f + 0.1f * h) * a);
			if (h > 0.01f)
				D.Rect(sb, r, c * (0.08f * h * a));
			D.Border(sb, r, c * ((0.16f + 0.05f * tier + 0.3f * h) * a), 1);
			D.Rect(sb, new Rectangle(r.X, r.Y, r.Width, 2), c * ((0.65f + 0.35f * h) * a)); // the rarity's hairline along the top
			// Corner ticks.
			Color tick = c * ((0.6f + 0.08f * tier + 0.3f * h) * a);
			const int L = 12;
			D.Rect(sb, new Rectangle(r.X, r.Bottom - 2, L, 2), tick);
			D.Rect(sb, new Rectangle(r.X, r.Bottom - L, 2, L), tick);
			D.Rect(sb, new Rectangle(r.Right - L, r.Bottom - 2, L, 2), tick);
			D.Rect(sb, new Rectangle(r.Right - 2, r.Bottom - L, 2, L), tick);
			D.Rect(sb, new Rectangle(r.X, r.Y, 2, L), tick);
			D.Rect(sb, new Rectangle(r.Right - 2, r.Y, 2, L), tick);

			// Epic and Legendary: motes drifting up the pane.
			if (tier >= 3)
				for (int i = 0; i < 8 + tier * 3; i++) {
					float y = r.Bottom - (Hash(i + slot * 50, 1) * r.Height + t * (12 + 14 * Hash(i, 2))) % r.Height;
					float x = r.X + 8 + Hash(i + slot * 50, 3) * (r.Width - 16);
					Royal.Glow(sb, new Rectangle((int)x - 3, (int)y - 3, 6, 6), c, 0.6f * a * (float)Math.Sin((r.Bottom - y) / r.Height * Math.PI));
				}

			// The rarity, small, between two little diamonds.
			string rarity = RarityDefs.Name(info.Rarity).ToUpperInvariant(); // just the rarity
			float rw = Royal.Measure(rarity, 0.6f).X;
			Royal.Text(sb, rarity, new Vector2(r.Center.X, r.Y + 10), c * a, 0.6f, 0.5f);
			Royal.Diamond(sb, new Vector2(r.Center.X - rw / 2 - 10, r.Y + 18), 5f, c * 0.8f * a);
			Royal.Diamond(sb, new Vector2(r.Center.X + rw / 2 + 10, r.Y + 18), 5f, c * 0.8f * a);

			// The icon, floating on a soft glow that grows with rarity.
			var m = new Vector2(r.Center.X, r.Y + 44 + (float)Math.Sin(t * 2f + slot) * 2f);
			float glow = (new[] { 0.14f, 0.22f, 0.32f, 0.44f, 0.58f }[tier] * pulse + 0.2f * h) * a;
			Royal.Glow(sb, new Rectangle((int)m.X - 36, (int)m.Y - 30, 72, 60), c, glow);
			if (icon > 0)
				Royal.DrawItem(sb, icon, m, 30, Color.White * a);

			// The name and a thin rule under it.
			Royal.Text(sb, info.Name, new Vector2(r.Center.X, r.Y + 64), Color.Lerp(c, Color.White, 0.45f) * a, 0.86f, 0.5f, r.Width - 24);
			int rule = (int)(r.Width * 0.55f);
			D.Rect(sb, new Rectangle(r.Center.X - rule / 2, r.Y + 86, rule, 1), c * (0.35f * a));

			// The CHOOSE strip along the bottom: a hairline box that fills faintly on hover.
			var strip = new Rectangle(r.X + 14, r.Bottom - 34, r.Width - 28, 24);
			if (h > 0.01f)
				D.Rect(sb, strip, c * (0.18f * h * a));
			D.Border(sb, strip, c * ((0.3f + 0.6f * h) * a), 1);
			Royal.Text(sb, Loc.T("CHOOSE"), new Vector2(strip.Center.X, strip.Y + 4), Color.Lerp(Royal.Parchment * 0.8f, Color.White, h) * a, 0.7f, 0.5f);
		}
	}

	/// <summary>The bell: mutes the reward screen (rewards stack behind the bell widget), or unmutes it.</summary>
	public class BellButton : UIElement
	{
		public BellButton()
		{
			OnLeftClick += (_, _) => {
				var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
				lp.RewardsMuted = !lp.RewardsMuted;
				if (lp.RewardsMuted) {
					lp.RewardsOpen = false;
					Main.NewText(Loc.T("Room rewards muted: they'll wait in the gold chest, bottom right. Click it to choose."), new Color(230, 200, 140));
				}
				else
					Main.NewText(Loc.T("Room rewards unmuted: they'll pop up as rooms are cleared."), new Color(230, 200, 140));
				SoundEngine.PlaySound(SoundID.Item35 with { Volume = 0.6f, Pitch = lp.RewardsMuted ? -0.3f : 0.3f });
			};
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			bool hover = IsMouseHovering;
			var c = r.Center.ToVector2();
			if (hover)
				Royal.Glow(sb, new Rectangle(r.X - 12, r.Y - 12, r.Width + 24, r.Height + 24), Royal.Gold, 0.3f);
			RoomRewardUI.Bell(sb, c, 0.75f, hover ? (float)Math.Sin(Main.GlobalTimeWrappedHourly * 12f) * 0.2f : 0f, lp.RewardsMuted);
			if (hover)
				Main.hoverItemName = lp.RewardsMuted ? Loc.T("Unmute: rewards pop up as rooms are cleared") : Loc.T("Mute: rewards wait in a chest (bottom right) until you're ready");
		}
	}

	/// <summary>While muted, "Later" puts the reward choice away again without unmuting.</summary>
	public class LaterButton : UIElement
	{
		public LaterButton()
		{
			OnLeftClick += (_, _) => {
				var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
				if (!lp.RewardsMuted)
					return;
				lp.RewardsOpen = false;
				SoundEngine.PlaySound(SoundID.MenuClose);
			};
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (!lp.RewardsMuted)
				return;
			Rectangle r = GetDimensions().ToRectangle();
			bool hover = IsMouseHovering;
			D.Rect(sb, r, Color.Black * (hover ? 0.45f : 0.3f));
			D.Border(sb, r, Royal.Gold * (hover ? 0.8f : 0.35f), 1);
			Royal.Text(sb, Loc.T("Later"), new Vector2(r.Center.X, r.Y + 3), hover ? Color.White : Royal.Parchment * 0.8f, 0.72f, 0.5f);
		}
	}

	/// <summary>
	/// 1.3.3: a red chest in a card's corner when taking it would fail an accepted quest. Hover it to see which.
	/// </summary>
	public class QuestWarnIcon : UIElement
	{
		public string Text;
		public float Opacity = 1f;

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (string.IsNullOrEmpty(Text) || Opacity <= 0.01f)
				return;
			CalculatedStyle d = GetDimensions();
			Vector2 center = d.Center();
			float pulse = 0.8f + 0.2f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 5f);
			Texture2D glow = GenTextures.Glow;
			sb.Draw(glow, center, null, new Color(255, 40, 40, 0) * 0.5f * pulse * Opacity, 0f, glow.Size() / 2f, 0.55f, SpriteEffects.None, 0f);
			int item = ItemID.CrimsonChest;
			Main.instance.LoadItem(item);
			Texture2D tex = TextureAssets.Item[item].Value;
			float scale = Math.Min(1f, 22f / Math.Max(tex.Width, tex.Height));
			sb.Draw(tex, center, null, Color.White * Opacity, 0f, tex.Size() / 2f, scale, SpriteEffects.None, 0f);
			if (IsMouseHovering)
				Main.hoverItemName = UIFactory.Wrap(Text, 380);
		}
	}

	/// <summary>An item icon on a soft glow in the card's rarity colour.</summary>
	public class CardIcon : UIElement
	{
		public int Item;
		public Color Glow;

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (Item <= 0)
				return;
			CalculatedStyle d = GetDimensions();
			Vector2 center = d.Center();
			Texture2D glow = GenTextures.Glow;
			sb.Draw(glow, center, null, new Color(Glow.R, Glow.G, Glow.B, 0) * 0.55f, 0f, glow.Size() / 2f, 0.75f, SpriteEffects.None, 0f);
			Main.instance.LoadItem(Item);
			Texture2D tex = TextureAssets.Item[Item].Value;
			Rectangle frame = Main.itemAnimations[Item] != null ? Main.itemAnimations[Item].GetFrame(tex) : tex.Frame();
			float scale = Math.Min(1f, 30f / Math.Max(frame.Width, frame.Height));
			sb.Draw(tex, center, frame, Color.White, 0f, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
		}
	}
}
