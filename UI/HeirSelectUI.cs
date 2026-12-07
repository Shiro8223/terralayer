using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Terralayer.UI
{
	/// <summary>
	/// Choose your heir (test theme: dark-fantasy royalty). The curtains part on a stage, each heir stands in a
	/// gold-framed card in their armour before an arcane sigil, with their path mastery, battle art, traits, armour,
	/// weapon and an Attributes sheet of every stat modifier and where it comes from. After a death this is the death screen itself: the
	/// fallen heir's epitaph over the crypt, the heirs below between gathered curtains.
	/// </summary>
	public class HeirSelectUI : UIState
	{
		private DeathBackdrop backdrop;
		private RoyalStage stage;
		private UIElement root;
		private CurtainOverlay curtains;
		public bool DeathMode { get; private set; }

		// 1.3.3: who and which candidates the cards were built for. The screen used to outlive the character it was built
		// for: leave to the menu with the choice up, come back (a fresh player instance), and the old cards stayed, their
		// buttons choosing an heir for the stale instance. The pick "worked" but the prompt never went away.
		private LegacyPlayer builtFor;
		private HeirData[] builtOptions = Array.Empty<HeirData>();
		// 1.3.3, Heraldry Hall: the class picker over the cards, and whether the last build was the death screen.
		private bool pickerOpen;
		private bool lastDeath;
		private bool builtReroll, builtHeraldry;
		private int builtW, builtH;

		/// <summary>Do the cards on screen belong to someone else, or to candidates that have since changed?</summary>
		public bool IsStale(LegacyPlayer lp) => builtFor != lp || !builtOptions.SequenceEqual(lp.HeirOptions)
			|| builtReroll != lp.HeirRerollUsed || builtHeraldry != LegacyPlayer.HeraldryBuilt;

		public override void OnInitialize()
		{
			backdrop = Full(new DeathBackdrop());
			stage = Full(new RoyalStage());
			root = Full(new UIElement());
			curtains = Full(new CurtainOverlay());
			stage.Opened = () => curtains.Opened;
		}

		private T Full<T>(T e) where T : UIElement
		{
			e.Width.Set(0, 1f);
			e.Height.Set(0, 1f);
			Append(e);
			return e;
		}

		// The curtains part each time the screen opens (not on a reroll or a trip to the heralds).
		public override void OnActivate() => curtains?.Reset();

		public void Rebuild(LegacyPlayer lp, bool deathMode)
		{
			DeathMode = deathMode && lp.LastDeath != null;
			backdrop.Record = DeathMode ? lp.LastDeath : null;
			root.RemoveAllChildren();
			if (builtFor != lp || !builtOptions.SequenceEqual(lp.HeirOptions))
				pickerOpen = false; // new candidates: back to the cards
			builtFor = lp;
			builtOptions = lp.HeirOptions.ToArray();
			builtReroll = lp.HeirRerollUsed;
			builtHeraldry = LegacyPlayer.HeraldryBuilt;
			lastDeath = deathMode;

			int W = builtW = UISystem.UIWidth;
			int H = builtH = UISystem.UIHeight;

			stage.Visible = !DeathMode;
			curtains.Visible = true;
			curtains.Valance = !DeathMode;
			curtains.Animate = !DeathMode;
			curtains.Shade = DeathMode ? 0.6f : 1f;
			curtains.RestFraction = DeathMode ? 0.05f : 0.075f;
			float side = W * curtains.RestFraction + 20;

			int cardsTop, cardsH;
			if (DeathMode) {
				int areaTop = DeathBackdrop.ContentBottom(H) + 8;
				cardsTop = areaTop + 50;
				cardsH = H - 20 - cardsTop;
				var heading = new RoyalHeading(Loc.T("The Bloodline Endures. Choose Who Rises."), 0.52f);
				heading.Top.Set(areaTop, 0);
				heading.Width.Set(0, 1f);
				heading.Height.Set(40, 0);
				root.Append(heading);
			}
			else {
				cardsTop = 190;
				cardsH = H - cardsTop - RoyalStage.FloorHeight - 4;
				stage.Title = Loc.T("Choose Your Heir");
				stage.Subtitle = lp.Generation == 0
					? Loc.T("House {0} begins its descent. Choose the first heir to take up the blade.", lp.Player.name)
					: Loc.T("Generation {0} of House {1}. The bloodline must descend again.", lp.Generation + 1, lp.Player.name);
				stage.Fate = lp.Ancestors.Count > 0 ? Loc.T("Last heir: ") + lp.Ancestors[0].Fate : "";
				// 1.3.5: what the new heir inherits, where the choice is made (a retirement's blessings were easy to miss).
				stage.Inheritance = lp.PendingBlessings <= 0 ? ""
					: lp.PendingRetireBlessings > 0
						? Loc.T("Inheritance: {0} {^1:blessing;blessings} for the first descent ({2} from {3}'s retirement)", lp.PendingBlessings, lp.PendingBlessings, lp.PendingRetireBlessings, lp.RetiredBy)
						: Loc.T("Inheritance: {0} {^1:blessing;blessings} for the first descent", lp.PendingBlessings, lp.PendingBlessings);
			}

			int count = Math.Max(1, lp.HeirOptions.Count);
			const int gap = 22;
			float cardW = Math.Min(410f, (W - 2 * side - gap * (count - 1)) / count);
			float totalW = count * cardW + (count - 1) * gap;
			bool compact = cardsH < 480;

			stage.Spots.Clear();
			if (!pickerOpen) {
				for (int i = 0; i < lp.HeirOptions.Count; i++) {
					float left = -totalW / 2f + i * (cardW + gap);
					var card = new RoyalCard(lp.HeirOptions[i], i, count, DeathMode, compact);
					card.Left.Set(left, 0.5f);
					card.Top.Set(cardsTop, 0);
					card.Width.Set(cardW, 0);
					card.Height.Set(cardsH, 0);
					root.Append(card);
					stage.Spots.Add(new Rectangle((int)(W / 2f + left), cardsTop, (int)cardW, cardsH));
				}
			}
			HeraldryButtons(lp, W, H, side, cardsTop, cardsH);
			Recalculate();
		}

		/// <summary>
		/// 1.3.4, Heraldry Hall: a free reroll of the candidates (once per generation) and a class picker (for a fee).
		/// The picker replaces the cards until a class is chosen or it's closed.
		/// </summary>
		private void HeraldryButtons(LegacyPlayer lp, int W, int H, float side, int cardsTop, int cardsH)
		{
			if (!LegacyPlayer.HeraldryBuilt)
				return;
			var reroll = new RoyalButton(lp.HeirRerollUsed ? Loc.T("Heirs Rerolled") : Loc.T("Reroll Heirs (free)"), () => {
				LegacyPlayer current = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
				if (current.RerollHeirs())
					Rebuild(current, lastDeath);
			}, 0.8f).WithEnabled(!lp.HeirRerollUsed);
			var pick = new RoyalButton(pickerOpen ? Loc.T("Back to Heirs") : Loc.T("Choose a Class..."), () => {
				pickerOpen = !pickerOpen;
				Rebuild(Main.LocalPlayer.GetModPlayer<LegacyPlayer>(), lastDeath);
			}, 0.8f);
			const int bw = 230, bh = 32;
			foreach (RoyalButton b in new[] { reroll, pick }) {
				b.Width.Set(bw, 0);
				b.Height.Set(bh, 0);
				root.Append(b);
			}
			if (DeathMode) {
				// Either side of the heading.
				reroll.Left.Set(side, 0);
				pick.Left.Set(-side - bw, 1f);
				reroll.Top.Set(cardsTop - 46, 0);
				pick.Top.Set(cardsTop - 46, 0);
			}
			else {
				// On the stage boards, under the cards.
				reroll.Left.Set(-bw - 8, 0.5f);
				pick.Left.Set(8, 0.5f);
				reroll.Top.Set(H - RoyalStage.FloorHeight + 9, 0);
				pick.Top.Set(H - RoyalStage.FloorHeight + 9, 0);
			}

			if (!pickerOpen)
				return;

			// The heralds' roll: every class heirs can roll, with its fee. Paying makes all three candidates that class.
			float panelW = W - 2 * side;
			var panel = new RoyalFrame();
			panel.Left.Set(-panelW / 2f, 0.5f);
			panel.Top.Set(cardsTop, 0);
			panel.Width.Set(panelW, 0);
			panel.Height.Set(cardsH, 0);
			root.Append(panel);

			var heading = new RoyalHeading(Loc.T("Heraldry Hall"), 0.5f);
			heading.Top.Set(14, 0);
			heading.Width.Set(0, 1f);
			heading.Height.Set(34, 0);
			panel.Append(heading);
			var hint = UIFactory.Text(Loc.T("Trace the bloodline to a class: pay its fee and all three heirs will be of that class. Their traits and weapons still roll."), 0.8f, Royal.Parchment);
			hint.Left.Set(24, 0);
			hint.Top.Set(54, 0);
			hint.Width.Set(-48, 1f);
			panel.Append(hint);

			var list = new UIList();
			list.Left.Set(24, 0);
			list.Top.Set(96, 0);
			list.Width.Set(-60, 1f);
			list.Height.Set(-112, 1f);
			list.ListPadding = 6f;
			list.ManualSortMethod = _ => { };
			panel.Append(list);
			var bar = new RoyalScrollbar(list);
			bar.Left.Set(-26, 1f);
			bar.Top.Set(100, 0);
			bar.Height.Set(-120, 1f);
			panel.Append(bar);
			list.SetScrollbar(bar);

			int perRow = panelW > 900 ? 4 : 3;
			var kits = lp.PickableClasses();
			for (int i = 0; i < kits.Count; i += perRow) {
				var row = new UIElement();
				row.Width.Set(0, 1f);
				row.Height.Set(36, 0);
				for (int j = 0; j < perRow && i + j < kits.Count; j++) {
					ClassKit kit = kits[i + j];
					string label = $"{kit.Name} ({Coins.FormatPlain(LegacyPlayer.ClassFee(kit))})";
					var b = new RoyalButton(label, () => {
						LegacyPlayer current = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
						if (current.ChooseClassForFee(kit)) {
							pickerOpen = false;
							Rebuild(current, lastDeath);
						}
					}, 0.74f) { Accent = ClassDefs.Get(kit.Path).Color };
					b.Left.Set(0, j / (float)perRow);
					b.Width.Set(-8, 1f / perRow);
					b.Height.Set(34, 0);
					row.Append(b);
				}
				list.Add(row);
			}
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			// The screen is modal: the world can't be clicked through it.
			Main.LocalPlayer.mouseInterface = true;
			if ((UISystem.UIWidth != builtW || UISystem.UIHeight != builtH) && builtFor != null)
				Rebuild(Main.LocalPlayer.GetModPlayer<LegacyPlayer>(), lastDeath);
		}
	}

	/// <summary>Big gold heading with a soft glow and a flourish beneath.</summary>
	public class RoyalHeading : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly float scale;

		public RoyalHeading(string text, float scale)
		{
			this.textRaw = text;
			this.scale = scale;
		}

		public override bool ContainsPoint(Vector2 point) => false;

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			float cx = d.X + d.Width / 2f;
			Vector2 size = Royal.Measure(text, scale, big: true);
			Royal.Glow(sb, new Rectangle((int)(cx - size.X * 0.7f), (int)d.Y - 10, (int)(size.X * 1.4f), (int)size.Y + 20), Royal.Gold, 0.2f);
			Royal.Text(sb, text, new Vector2(cx, d.Y), Royal.Gold, scale, 0.5f, d.Width * 0.6f, big: true);
			Royal.Flourish(sb, cx, d.Y + Math.Min(size.Y, 44) + 2, Math.Min(size.X * 0.45f, 200));
		}
	}

	/// <summary>
	/// One heir: a crimson card in a gold frame. The header shows the heir in their armour inside a velvet niche,
	/// their armour pieces down one side and their weapon on the other; the body lists everything about them.
	/// </summary>
	public class RoyalCard : UIElement
	{
		private static readonly string[] BirthOrder = { Loc.T("Firstborn"), Loc.T("Second-born"), Loc.T("Third-born"), Loc.T("Fourth-born"), Loc.T("Fifth-born") };

		private readonly HeirData heir;
		private readonly ClassInfo info;
		private readonly int index;
		private readonly bool compact;
		private readonly int header;
		private readonly Item weapon;
		private readonly Rectangle niche; // relative to the card

		public RoyalCard(HeirData heir, int index, int count, bool death, bool compact)
		{
			this.heir = heir;
			this.index = index;
			this.compact = compact;
			info = ClassDefs.Get(heir.Class);
			weapon = heir.CreateWeapon();
			header = compact ? 120 : 210;
			var weaponRef = RefinedWeapon.Of(weapon);
			Color grade = RarityDefs.Color(weaponRef?.Rarity ?? heir.WeaponRarity);
			var pieces = Enumerable.Range(0, 3).Select(heir.CreateArmor).ToArray();

			// The heir in their armour, facing the middle of the stage.
			int dir = count > 1 && index >= (count + 1) / 2 ? -1 : 1;
			var portrait = new UICharacter(HeirPortraitPlayer.Mannequin(heir, dir), false, false, compact ? 1.1f : 1.45f);
			if (compact) {
				niche = new Rectangle(14, 20, 70, 90);
				portrait.Left.Set(niche.X, 0);
			}
			else {
				niche = new Rectangle(-46, 86, 92, 110); // X is from the card's centre
				portrait.Left.Set(niche.X, 0.5f);
			}
			portrait.Top.Set(niche.Y, 0);
			portrait.Width.Set(niche.Width, 0);
			portrait.Height.Set(niche.Height - 6, 0);
			Append(portrait);

			// Armour on one side, the weapon on the other (hover any of them for the full tooltip).
			for (int s = 0; s < 3; s++) {
				Item piece = pieces[s];
				var icon = new RoyalItemIcon(piece, compact ? 30 : 32, null, piece != null && piece.defense > 0 ? piece.defense.ToString() : null);
				if (compact) {
					icon.Left.Set(96 + s * 34, 0);
					icon.Top.Set(72, 0);
				}
				else {
					icon.Left.Set(niche.X - 14 - 32, 0.5f);
					icon.Top.Set(niche.Y + 2 + s * 37, 0);
				}
				Append(icon);
			}
			string level = weaponRef != null && weaponRef.Level > 1 ? $"+{weaponRef.Level - 1}" : null;
			var weaponIcon = new RoyalItemIcon(weapon, compact ? 30 : 54, grade, level);
			if (compact) {
				weaponIcon.Left.Set(96 + 3 * 34 + 8, 0);
				weaponIcon.Top.Set(72, 0);
			}
			else {
				weaponIcon.Left.Set(-niche.X + 14, 0.5f);
				weaponIcon.Top.Set(niche.Y + 10, 0);
			}
			Append(weaponIcon);

			// The body scrolls.
			var list = new UIList();
			list.Left.Set(16, 0);
			list.Top.Set(header, 0);
			list.Width.Set(-40, 1f);
			list.Height.Set(-header - 58, 1f);
			list.ListPadding = 3f;
			list.ManualSortMethod = _ => { };
			Append(list);
			var bar = new RoyalScrollbar(list);
			bar.Left.Set(-20, 1f);
			bar.Top.Set(header + 4, 0);
			bar.Height.Set(-header - 66, 1f);
			Append(bar);
			list.SetScrollbar(bar);
			Fill(list, pieces, weaponRef);

			var choose = new RoyalButton(death ? Loc.T("Rise Again") : Loc.T("Play!"), () => {
				var current = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
				if (current.PendingHeirChoice && current.HeirOptions.Contains(heir)) {
					SoundEngine.PlaySound(SoundID.ResearchComplete);
					current.ChooseHeir(heir);
				}
			}, 0.44f, primary: true);
			choose.Left.Set(12, 0);
			choose.Width.Set(-24, 1f);
			choose.Height.Set(42, 0);
			choose.Top.Set(-52, 1f);
			Append(choose);
		}

		private static string Hex(Color c) => c.Hex3();

		private void Fill(UIList list, Item[] pieces, RefinedWeapon weaponRef)
		{
			RichText Line(string text, float scale, Color color)
			{
				var t = UIFactory.Text(text, scale, color);
				list.Add(t);
				return t;
			}

			// Path Mastery: the path's passive.
			list.Add(new RoyalSection(Loc.T("Path Mastery"), Loc.T("{0} path", info.Name)));
			Line(info.Passive, 0.76f, Royal.Parchment);

			// The ability.
			string kind = info.Kind == AbilityKind.Sustained ? Loc.T("[F] toggle, {0:0}/s", info.Cost) : Loc.T("[F] {0:0} charge", info.Cost);
			list.Add(new RoyalSection(Loc.T("Battle Art"), kind));
			Line(Loc.T("[c/{0}:{1}]", Hex(new Color(150, 210, 255)), info.AbilityName), 0.84f, Royal.Parchment);
			Line(info.AbilityDescription, 0.74f, Royal.Parchment * 0.9f);

			// Traits: gifts and curses (curses pay a gold tithe).
			list.Add(new RoyalSection(Loc.T("Bloodline Traits"), Loc.T("{0} {^0:trait;traits}", heir.Traits.Count)));
			foreach (HeirTrait t in heir.Traits) {
				TraitInfo ti = TraitDefs.Get(t);
				string tag = ti.Positive ? Loc.T("[c/{0}:Boon]", Hex(Royal.Boon * 0.8f)) : Loc.T("[c/{0}:Bane]  [c/FFD24A:+{1:0}% gold]", Hex(Royal.Bane * 0.85f), ti.GoldBonus * 100);
				Line(Loc.T("[c/{0}:{1}]   {2}", Hex(ti.Positive ? Royal.Boon : Royal.Bane), ti.Name, tag), 0.8f, Royal.Parchment);
				Line(ti.Description, 0.72f, Royal.Parchment * 0.85f);
			}

			// Armour: armour (with runes), the class's accessories, and anything the heir was born with.
			int defense = pieces.Where(p => p != null).Sum(p => p.defense);
			list.Add(new RoyalSection(Loc.T("Armour"), Loc.T("{0} defense", defense)));
			string[] slotName = { Loc.T("Helm"), Loc.T("Chest"), Loc.T("Legs") };
			for (int s = 0; s < 3; s++) {
				Item piece = pieces[s];
				if (piece == null)
					continue;
				string rune = Loc.T("empty rune socket");
				if (heir.ArmorRunes[s] >= 0) {
					ArmorSocket sock = ArmorSocket.Decode(heir.ArmorRunes[s]);
					rune = RarityDefs.Tag(sock.Rarity, Loc.T("{0} rune", ArmorRuneDefs.Get(sock.Type).Name)) + ": " + ArmorRuneDefs.Describe(sock);
				}
				list.Add(new RoyalItemRow(piece, Loc.T("[c/{0}:{1}]", Hex(Royal.GoldPale), piece.Name), Loc.T("{0}  |  +{1} defense  |  {2}", slotName[s], piece.defense, rune)));
			}
			foreach (int acc in heir.Kit.Accessories) {
				var item = new Item(acc);
				string note = SecretClasses.IsSecret(heir.Class) ? Loc.T("Accessory  |  bound to the bloodline: can't be sold") : Loc.T("Accessory  |  class gear");
				list.Add(new RoyalItemRow(item, Loc.T("[c/{0}:{1}]", Hex(Royal.GoldPale), item.Name), note));
			}
			foreach (HeirTrait t in heir.Traits) {
				int innate = TraitDefs.InnateItem(t);
				if (innate > 0) {
					var item = new Item(innate);
					list.Add(new RoyalItemRow(item, Loc.T("[c/{0}:{1}]", Hex(Royal.GoldPale), item.Name), Loc.T("Innate  |  born with it ({0})", TraitDefs.Get(t).Name)));
				}
			}

			// Weapon: the weapon, its numbers, its runes.
			Rarity grade = weaponRef?.Rarity ?? heir.WeaponRarity;
			list.Add(new RoyalSection(Loc.T("Weapon"), $"{RarityDefs.Name(grade)}"));
			string lvl = weaponRef != null && weaponRef.Level > 1 ? $" +{weaponRef.Level - 1}" : "";
			string stats = Loc.T("{0} {1} damage  |  {2} speed  |  ", HeirLedger.WeaponDamage(weapon), HeirLedger.DamageKind(weapon), HeirLedger.SpeedWord(weapon))
				+ Loc.T("{0}% crit  |  {1} knockback", HeirLedger.WeaponCrit(weapon), HeirLedger.KnockbackWord(weapon)) + (weapon.mana > 0 ? Loc.T("  |  {0} mana", weapon.mana) : "");
			list.Add(new RoyalItemRow(weapon, RarityDefs.Tag(grade, weapon.Name + lvl), stats, RarityDefs.Color(grade)));
			foreach (RuneSocket rune in heir.Runes) {
				RuneInfo ri = RuneDefs.Get(rune.Type);
				Line(Loc.T("[c/{0}:Rune of {1}] ({2}): {3}", Hex(ri.Color), ri.Name, RarityDefs.Tag(rune.Rarity, RarityDefs.Name(rune.Rarity)), RuneDefs.Describe(rune)), 0.74f, Royal.Parchment);
			}
			int empty = (weaponRef?.RuneSlots ?? 1) - heir.Runes.Count;
			if (empty > 0)
				Line(Loc.T("{0} empty rune {^1:socket;sockets}: inscribe at the Runeforge", empty, empty), 0.7f, Royal.Muted);

			// Attributes: every modifier, with its source.
			List<LedgerEntry> ledger = HeirLedger.Build(heir, weapon);
			list.Add(new RoyalSection(Loc.T("Attributes"), Loc.T("{0} {^0:modifier;modifiers}", ledger.Count)));
			foreach (LedgerEntry e in ledger.OrderByDescending(e => e.Good))
				list.Add(new LedgerRow(e.Effect, e.Good, e.Source));
			float gold = HeirLedger.GoldFound(heir);
			if (gold > 0)
				Line(Loc.T("[c/FFD24A:Gold find: +{0:0}%]", gold * 100), 0.84f, Royal.Parchment);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			bool hover = ContainsPoint(Main.MouseScreen);
			float cx = r.Center.X;

			// Shadow, hover glow, body.
			Royal.Rect(sb, new Rectangle(r.X + 8, r.Y + 10, r.Width, r.Height), Color.Black * 0.5f);
			if (hover)
				Royal.Glow(sb, new Rectangle(r.X - 40, r.Y - 40, r.Width + 80, r.Height + 80), Color.Lerp(Royal.Gold, info.Color, 0.35f), 0.35f);
			Royal.VGradient(sb, r, Color.Lerp(new Color(78, 10, 28), info.Color, 0.1f), new Color(18, 4, 10), 24);
			Royal.Rect(sb, new Rectangle(r.X + 6, r.Y + 6, r.Width - 12, header - 12), Color.Black * 0.2f);

			// The niche: a plain dark backdrop, a class-coloured glow, a gold frame and a plinth.
			Rectangle n = compact ? new Rectangle(r.X + niche.X, r.Y + niche.Y, niche.Width, niche.Height)
				: new Rectangle((int)cx + niche.X, r.Y + niche.Y, niche.Width, niche.Height);
			// 1.3.4: no arcane sigil behind the heir any more.
			Royal.VGradient(sb, n, Color.Lerp(new Color(30, 8, 16), info.Color, 0.14f), new Color(10, 3, 6), 10);
			Royal.Glow(sb, new Rectangle(n.X - 30, n.Y - 20, n.Width + 60, n.Height + 40), info.Color, 0.5f);
			Royal.Rect(sb, new Rectangle(n.X + 6, n.Bottom - 10, n.Width - 12, 6), Royal.GoldDark);
			Royal.Rect(sb, new Rectangle(n.X + 6, n.Bottom - 10, n.Width - 12, 1), Royal.GoldPale * 0.6f);
			global::Terralayer.UI.Draw.Border(sb, n, Royal.GoldDeep, 2);
			Royal.Diamond(sb, new Vector2(n.Center.X, n.Y), 10f, Royal.GoldDark);
			Royal.Diamond(sb, new Vector2(n.Center.X, n.Y), 6f, Royal.Gold);

			// Name and calling.
			string calling = Loc.T("{0} of the {1} Path", heir.ClassLabel, info.Name);
			if (compact) {
				Royal.Text(sb, heir.FullName, new Vector2(r.X + 96, r.Y + 18), Royal.GoldPale, 0.4f, 0f, r.Width - 110, big: true);
				Royal.Text(sb, calling, new Vector2(r.X + 96, r.Y + 46), info.Color, 0.72f, 0f, r.Width - 110);
			}
			else {
				Royal.Text(sb, heir.FullName, new Vector2(cx, r.Y + 22), Royal.GoldPale, 0.52f, 0.5f, r.Width - 30, big: true);
				Royal.Text(sb, calling, new Vector2(cx, r.Y + 58), info.Color, 0.8f, 0.5f, r.Width - 30);
				// The weapon's headline numbers under it.
				float wx = cx - niche.X + 14 + 27;
				Royal.Text(sb, $"{HeirLedger.WeaponDamage(weapon)} {HeirLedger.DamageKind(weapon)}", new Vector2(wx, r.Y + niche.Y + 72), Royal.Parchment, 0.7f, 0.5f, 110);
				Royal.Text(sb, HeirLedger.SpeedWord(weapon), new Vector2(wx, r.Y + niche.Y + 90), Royal.Muted, 0.64f, 0.5f, 110);
			}
			Royal.Flourish(sb, cx, r.Y + header - 8, r.Width * 0.38f);

			Royal.GoldFrame(sb, r, 1f, hover);

			// The birth-order ribbon across the top edge, crowned.
			string ribbon = (index < BirthOrder.Length ? BirthOrder[index] : Loc.T("Heir {0}", index + 1)).ToUpperInvariant();
			float rw = Royal.Measure(ribbon, 0.7f).X + 44;
			var band = new Rectangle((int)(cx - rw / 2f), r.Y - 11, (int)rw, 22);
			Royal.VGradient(sb, band, new Color(150, 20, 38), new Color(70, 8, 20), 4);
			global::Terralayer.UI.Draw.Border(sb, band, Royal.Gold, 1);
			Royal.Diamond(sb, new Vector2(band.X, band.Center.Y), 10f, Royal.GoldDeep);
			Royal.Diamond(sb, new Vector2(band.Right, band.Center.Y), 10f, Royal.GoldDeep);
			Royal.Text(sb, ribbon, new Vector2(cx, band.Y + 3), Royal.GoldPale, 0.7f, 0.5f);
			// A class-coloured gem set above the ribbon.
			var gem = new Vector2(cx, band.Y - 6);
			float shine = 0.8f + 0.2f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2.4f + index);
			Royal.Glow(sb, new Rectangle((int)gem.X - 22, (int)gem.Y - 22, 44, 44), info.Color, 0.7f * shine);
			Royal.Diamond(sb, gem, 15f, Royal.GoldDark);
			Royal.Diamond(sb, gem, 12f, Royal.GoldDeep);
			Royal.Diamond(sb, gem, 8f, info.Color);
			Royal.Diamond(sb, gem + new Vector2(-1.5f, -1.5f), 3f, Color.White * 0.8f);
		}
	}

	/// <summary>
	/// The death screen's backdrop: darkness closing in from a blood-red vignette, embers drifting up, the heir's
	/// epitaph between two guttering candles.
	/// </summary>
	public class DeathBackdrop : UIElement
	{
		public DeathRecord Record;

		private class Ember
		{
			public Vector2 Pos, Vel;
			public float Life, MaxLife, Size;
		}

		private readonly List<Ember> embers = new();
		private static readonly Color Bone = new(235, 222, 196);
		private static readonly Color Blood = new(205, 35, 45);

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (Record == null)
				return;
			CalculatedStyle d = GetDimensions();
			var screen = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			float t = (Main.GameUpdateCount - Record.Time) / 60f;
			float fade = MathHelper.Clamp(t / 1.2f, 0f, 1f);
			float textFade = MathHelper.Clamp((t - 0.5f) / 1.2f, 0f, 1f);

			// Darkness, then a red-black vignette.
			global::Terralayer.UI.Draw.Rect(sb, screen, Color.Black * (0.80f * fade));
			sb.Draw(GenTextures.Vignette, screen, new Color(120, 8, 16) * fade);
			sb.Draw(GenTextures.Vignette, screen, Color.Black * (0.55f * fade));

			DrawEmbers(sb, screen, fade);

			float cx = screen.Center.X;
			float y = screen.Y + Top(screen.Height);

			// Title with a slow blood-red pulse behind it.
			Texture2D glow = GenTextures.Glow;
			float pulse = 0.75f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2.2f);
			sb.Draw(glow, new Rectangle((int)cx - 340, (int)y - 26, 680, 96), new Color(160, 10, 20, 0) * (0.55f * pulse * textFade));
			Utils.DrawBorderStringBig(sb, Loc.T("YOU HAVE FALLEN"), new Vector2(cx, y), Blood * textFade, 0.9f, 0.5f, 0f);
			y += 66;
			// The ornament with a small tombstone at its heart; the epitaph below, flanked by candles. (Kept tight so
			// the heirs underneath get the room.)
			Ornament(sb, cx, y, 300, textFade);
			Main.instance.LoadItem(ItemID.Tombstone);
			Texture2D stone = TextureAssets.Item[ItemID.Tombstone].Value;
			sb.Draw(stone, new Vector2(cx, y), null, Color.White * textFade, 0f, stone.Size() / 2f, 0.85f, SpriteEffects.None, 0f);
			y += 22;
			Candle(sb, new Vector2(cx - 340, y + 40), textFade, 0f);
			Candle(sb, new Vector2(cx + 340, y + 40), textFade, 1.7f);

			ClassInfo info = ClassDefs.Get(Record.Class);
			Centered(sb, Loc.T("Here lies {0}, {1}  -  generation {2}", Record.Name, Record.ClassName, Record.Generation), cx, y, info.Color, 0.95f, textFade);
			y += 26;
			Centered(sb, Record.Fate, cx, y, new Color(205, 180, 180), 0.82f, textFade);
			y += 22;
			string where = Record.Floor > 0 ? Loc.T("Fell on floor {0}: {1}", Record.Floor, Record.FloorName) : Loc.T("Fell outside the Depths");
			Centered(sb, Loc.T("{0}   |   Rooms cleared: {1}   |   Guardians slain: {2}", where, Record.RoomsCleared, Record.Guardians), cx, y, Bone * 0.9f, 0.78f, textFade);
			y += 22;
			long safe = Coins.InBanks(Main.LocalPlayer);
			string coins = Loc.T("[c/FFD75A:Every coin comes home: {0}]", Coins.FormatPlain(Record.CoinsKept))
				+ (safe > 0 ? Loc.T("   |   Safe untouched: {0}", Coins.FormatPlain(safe)) : "");
			Centered(sb, coins, cx, y, Bone, 0.78f, textFade);
		}

		private static float Top(int screenHeight) => Math.Max(22, screenHeight * 0.035f);

		/// <summary>Where the epitaph ends (UI pixels from the top): the heir cards start under it.</summary>
		public static int ContentBottom(int screenHeight) => (int)(Top(screenHeight) + 66 + 22 + 26 + 22 + 22 + 24);

		private void DrawEmbers(SpriteBatch sb, Rectangle screen, float fade)
		{
			if (!Main.gamePaused) {
				if (embers.Count < 70 && Main.rand.NextBool(2))
					embers.Add(new Ember {
						Pos = new Vector2(screen.X + Main.rand.NextFloat(screen.Width), screen.Bottom + 6),
						Vel = new Vector2(Main.rand.NextFloat(-0.3f, 0.3f), -Main.rand.NextFloat(0.5f, 1.6f)),
						MaxLife = Main.rand.NextFloat(240, 520),
						Size = Main.rand.NextFloat(0.06f, 0.16f),
					});
				foreach (Ember e in embers) {
					e.Life++;
					e.Vel.X += Main.rand.NextFloat(-0.03f, 0.03f);
					e.Pos += e.Vel;
				}
				embers.RemoveAll(e => e.Life >= e.MaxLife || e.Pos.Y < screen.Y - 10);
			}
			Texture2D glow = GenTextures.Glow;
			foreach (Ember e in embers) {
				float a = (float)Math.Sin(Math.PI * e.Life / e.MaxLife) * fade;
				sb.Draw(glow, e.Pos, null, new Color(255, 120, 40, 0) * a, 0f, glow.Size() / 2f, e.Size, SpriteEffects.None, 0f);
				sb.Draw(glow, e.Pos, null, new Color(255, 230, 160, 0) * a, 0f, glow.Size() / 2f, e.Size * 0.35f, SpriteEffects.None, 0f);
			}
		}

		/// <summary>Two lines tapering out from a diamond.</summary>
		private static void Ornament(SpriteBatch sb, float cx, float y, float half, float alpha)
		{
			Color c = new Color(170, 60, 60) * alpha;
			for (int i = 0; i < 12; i++) {
				float f = 1f - i / 12f;
				float x0 = 14 + half * i / 12f;
				float x1 = 14 + half * (i + 1) / 12f;
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)(cx + x0), (int)y, (int)(x1 - x0) + 1, 2), c * f);
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)(cx - x1), (int)y, (int)(x1 - x0) + 1, 2), c * f);
			}
			sb.Draw(TextureAssets.MagicPixel.Value, new Vector2(cx, y + 1), new Rectangle(0, 0, 1, 1), new Color(220, 80, 80) * alpha, MathHelper.PiOver4, new Vector2(0.5f), 9f, SpriteEffects.None, 0f);
		}

		private static void Candle(SpriteBatch sb, Vector2 at, float alpha, float phase)
		{
			Main.instance.LoadItem(ItemID.Candle);
			Texture2D tex = TextureAssets.Item[ItemID.Candle].Value;
			Rectangle frame = Main.itemAnimations[ItemID.Candle] != null ? Main.itemAnimations[ItemID.Candle].GetFrame(tex) : tex.Frame();
			sb.Draw(tex, at, frame, Color.White * alpha, 0f, frame.Size() / 2f, 1.6f, SpriteEffects.None, 0f);
			float flicker = 0.8f + 0.2f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 9f + phase) + 0.08f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 23f + phase);
			Texture2D glow = GenTextures.Glow;
			sb.Draw(glow, at - new Vector2(0, frame.Height * 0.8f), null, new Color(255, 170, 70, 0) * (0.8f * alpha), 0f, glow.Size() / 2f, 1.4f * flicker, SpriteEffects.None, 0f);
		}

		/// <summary>Centered text that understands [c/RRGGBB:...] colour tags.</summary>
		private static void Centered(SpriteBatch sb, string text, float cx, float y, Color color, float scale, float alpha)
		{
			if (string.IsNullOrEmpty(text) || alpha <= 0f)
				return;
			TextSnippet[] snippets = ChatManager.ParseMessage(text, color).ToArray();
			foreach (TextSnippet s in snippets)
				s.Color *= alpha;
			Vector2 size = ChatManager.GetStringSize(FontAssets.MouseText.Value, snippets, new Vector2(scale));
			// Long epitaphs shrink to fit the screen instead of running off both edges.
			float maxWidth = UISystem.UIWidth * 0.84f; // clear of the gathered curtains
			if (size.X > maxWidth) {
				scale *= maxWidth / size.X;
				size = ChatManager.GetStringSize(FontAssets.MouseText.Value, snippets, new Vector2(scale));
			}
			ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, snippets, new Vector2(cx - size.X / 2f, y), 0f, Vector2.Zero, new Vector2(scale), out _);
		}
	}
}
