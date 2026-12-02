using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace Terralayer.UI
{
	public enum SkillPage { Upgrades, Classes, Secrets }

	/// <summary>
	/// The family skill tree (1.3.3 overhaul), in three tabs. Upgrades: the five branches of permanent bonuses.
	/// Classes: the eight paths; each tier needs its parent class, that floor's guardian trophy and gold. Secrets: the
	/// secret classes, one per tier, unlocked by their secret quests. On both class tabs, clicking an unlocked class puts
	/// it into the heir pool or takes it out: heirs only ever roll from the pool.
	/// </summary>
	public class SkillTreeUI : UIState
	{
		private UIPanel root;
		private RichText purse;
		private SkillTreeCanvas canvas;
		private readonly TextButton[] tabs = new TextButton[3];

		public override void OnInitialize()
		{
			root = UIFactory.Panel(1140, 660);
			Append(root);

			var title = new UIText("Family Skill Tree", 0.6f, large: true);
			title.Top.Set(2, 0);
			root.Append(title);

			string[] names = { "Upgrades", "Classes", "Secrets" };
			for (int i = 0; i < tabs.Length; i++) {
				var page = (SkillPage)i;
				tabs[i] = new TextButton(names[i], () => SetPage(page), 0.85f);
				tabs[i].Left.Set(340 + i * 106, 0);
				tabs[i].Width.Set(100, 0);
				tabs[i].Height.Set(34, 0);
				root.Append(tabs[i]);
			}

			purse = new RichText("", 0.85f, Color.White, false);
			purse.Top.Set(10, 0);
			purse.Left.Set(674, 0);
			root.Append(purse);

			var close = new TextButton("Close", () => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(90, 0);
			close.Height.Set(34, 0);
			close.HAlign = 1f;
			root.Append(close);

			canvas = new SkillTreeCanvas();
			canvas.Top.Set(46, 0);
			canvas.Width.Set(0, 1f);
			canvas.Height.Set(-46, 1f);
			root.Append(canvas);
			SetPage(SkillPage.Upgrades);
		}

		public void SetPage(SkillPage page)
		{
			canvas.Page = page;
			for (int i = 0; i < tabs.Length; i++)
				tabs[i].WithEnabled(i != (int)page);
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			purse.SetText(Coins.PurseAndSafe(Main.LocalPlayer));
			UIFactory.CaptureMouse(root);
		}
	}

	public class SkillTreeCanvas : UIElement
	{
		public SkillPage Page;
		private bool leftWasHeld;
		private Tip tip;

		private static readonly Color Gold = new(255, 215, 120);
		private static readonly Color Muted = new(150, 150, 170);
		private static readonly Color Secret = new(200, 150, 255);

		// ---- Upgrades (condensed)
		private const int UNode = 46;
		private const int UCol = 160;
		private const int URow = 108;
		private const int UTop = 78;

		// ---- Classes (condensed)
		private const int CNode = 40;
		private const int CRow = 80;
		private const int CTop = 62;
		/// <summary>The eight open paths; the secret classes have their own tab.</summary>
		private const int MainPaths = (int)HeirClass.Fishron;

		// ---- Secrets
		private const int SNode = 40;
		private const int SRow = 88;
		private const int STop = 46;
		private const int SKitLeft = 610;
		private const int SKitStep = 100;

		private Vector2 UpgradeCenter(int col, int row)
		{
			CalculatedStyle d = GetDimensions();
			float left = d.X + (d.Width - UCol * (Upgrades.Branches.Length - 1)) / 2f;
			return new Vector2(left + col * UCol, d.Y + UTop + row * URow);
		}

		private float ClassColumn => Math.Min(136f, (GetDimensions().Width - 110f) / (MainPaths - 1));

		private Vector2 ClassCenter(ClassKit k)
		{
			CalculatedStyle d = GetDimensions();
			float left = d.X + 40f + (d.Width - 40f - ClassColumn * (MainPaths - 1)) / 2f;
			return new Vector2(left + k.Col * ClassColumn, d.Y + CTop + k.Tier * CRow);
		}

		private float SecretRowY(int tier) => GetDimensions().Y + STop + (tier - 1) * SRow;

		private Vector2 SecretKitCenter(int tier, int index) => new(GetDimensions().X + SKitLeft + index * SKitStep, SecretRowY(tier));

		private static ClassKit[] SecretKits(SecretClass s) => s.Path == HeirClass.Empress
			? SecretClasses.EmpressKits.Append(SecretClasses.TerraprismaKit).Select(ClassKits.Get).ToArray()
			: new[] { ClassKits.Get(s.KitKey) };

		private static bool ParentOk(LegacyPlayer lp, UpgradeInfo info) => info.Parent < 0 || lp.Upgrades[info.Parent] > 0;

		/// <summary>Null when unlocked; "" when it can be bought now; otherwise what stands in the way.</summary>
		private static string KitBlocker(LegacyPlayer lp, ClassKit k)
		{
			if (lp.UnlockedKits.Contains(k.Key))
				return null;
			if (k.Key == SecretClasses.TerraprismaKit)
				return $"Defeat the daytime Empress as each of her four classes ({SecretClasses.EmpressVictories(lp.Player)}/4).";
			if (ClassKits.IsSideClass(k))
				return "Secret quest: " + SecretClasses.For(k.Path).HowTo;
			if (k.Parent != null && !lp.UnlockedKits.Contains(k.Parent))
				return $"Requires the {ClassKits.Get(k.Parent).Name} class.";
			int floor = ClassKits.RequiredFloor(k);
			if (floor > 0 && !lp.Trophies.Contains(floor))
				return $"Requires the trophy from floor {floor}'s guardian.";
			return "";
		}

		// ------------------------------------------------------------------ input

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			bool leftHeld = Main.mouseLeft;
			bool clicked = leftHeld && !leftWasHeld;
			leftWasHeld = leftHeld;
			if (!clicked || !ContainsPoint(Main.MouseScreen))
				return;

			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			switch (Page) {
				case SkillPage.Upgrades:
					for (var t = (UpgradeType)0; t < UpgradeType.Count; t++) {
						UpgradeInfo info = Upgrades.Get(t);
						if (Vector2.Distance(Main.MouseScreen, UpgradeCenter(info.Col, info.Row)) <= UNode / 2f) {
							TryBuy(lp, t, info);
							return;
						}
					}
					break;
				case SkillPage.Classes:
					foreach (ClassKit k in ClassKits.All)
						if (!ClassKits.IsSideClass(k) && Vector2.Distance(Main.MouseScreen, ClassCenter(k)) <= CNode / 2f) {
							ClickKit(lp, k);
							return;
						}
					break;
				case SkillPage.Secrets:
					foreach (SecretClass s in SecretClasses.All) {
						ClassKit[] kits = SecretKits(s);
						for (int i = 0; i < kits.Length; i++)
							if (Vector2.Distance(Main.MouseScreen, SecretKitCenter(s.Tier, i)) <= SNode / 2f) {
								ClickKit(lp, kits[i]);
								return;
							}
					}
					break;
			}
		}

		private static void Fail(string why)
		{
			Main.NewText(why, Color.OrangeRed);
			SoundEngine.PlaySound(SoundID.MenuClose);
		}

		/// <summary>An unlocked class toggles in or out of the heir pool; a locked one is bought (or explains why not).</summary>
		private static void ClickKit(LegacyPlayer lp, ClassKit k)
		{
			if (lp.UnlockedKits.Contains(k.Key)) {
				if (!lp.TogglePool(k.Key, out string why)) {
					Fail(why);
					return;
				}
				SoundEngine.PlaySound(SoundID.MenuTick);
				return;
			}
			string blocker = KitBlocker(lp, k);
			if (blocker != "") {
				Fail(blocker);
				return;
			}
			if (!Main.LocalPlayer.BuyItem(k.Cost)) {
				Fail("You cannot afford that.");
				return;
			}
			lp.UnlockedKits.Add(k.Key);
			string retired = "";
			if (k.Parent != null && lp.PoolOff.Add(k.Parent))
				retired = $" The {ClassKits.Get(k.Parent).Name} leaves the heir pool (click it on the Skill Tree to bring it back).";
			SoundEngine.PlaySound(SoundID.Item37);
			SoundEngine.PlaySound(SoundID.Coins);
			Main.NewText($"The {k.Name} class is unlocked! Future heirs may be {k.Name}s.{retired}", ClassDefs.Get(k.Path).Color);
		}

		private static void TryBuy(LegacyPlayer lp, UpgradeType t, UpgradeInfo info)
		{
			int level = lp.Upgrades[(int)t];
			if (level >= info.MaxLevel)
				Fail("Already mastered.");
			else if (!TerralayerWorld.Instance.HasBuilt(info.Structure))
				Fail($"Build the {Structures.Get(info.Structure).Name} first.");
			else if (!ParentOk(lp, info))
				Fail($"Learn {Upgrades.Get((UpgradeType)info.Parent).Name} first.");
			else if (!Main.LocalPlayer.BuyItem(Upgrades.CostFor(t, level)))
				Fail("You cannot afford that.");
			else {
				lp.Upgrades[(int)t]++;
				SoundEngine.PlaySound(SoundID.Item37);
				SoundEngine.PlaySound(SoundID.Coins);
			}
		}

		// ------------------------------------------------------------------ drawing

		protected override void DrawSelf(SpriteBatch sb)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			tip = null;
			switch (Page) {
				case SkillPage.Upgrades: DrawUpgrades(sb, lp); break;
				case SkillPage.Classes: DrawClasses(sb, lp); break;
				default: DrawSecrets(sb, lp); break;
			}
			if (tip != null)
				DrawTip(sb, tip);
		}

		private static void Icon(SpriteBatch sb, int item, Vector2 at, float size, bool lit)
		{
			if (item <= 0)
				return;
			Main.instance.LoadItem(item);
			Texture2D tex = TextureAssets.Item[item].Value;
			Rectangle frame = Main.itemAnimations[item] != null ? Main.itemAnimations[item].GetFrame(tex) : tex.Frame();
			float scale = Math.Min(1f, size / Math.Max(frame.Width, frame.Height));
			sb.Draw(tex, at, frame, lit ? Color.White : Color.Gray * 0.5f, 0f, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
		}

		private static void Footer(SpriteBatch sb, CalculatedStyle d, string text) =>
			Utils.DrawBorderString(sb, text, new Vector2(d.X + d.Width / 2f, d.Y + d.Height - 10), Muted, 0.7f, 0.5f, 1f);

		/// <summary>A class node: its armor (or weapon) icon, a border for its state, and a corner badge when it's in the heir pool.</summary>
		private void KitNode(SpriteBatch sb, LegacyPlayer lp, ClassKit k, Vector2 c, int size, Color accent, string label)
		{
			string blocker = KitBlocker(lp, k);
			bool owned = blocker == null;
			bool available = blocker == "";
			bool inPool = owned && lp.InPool(k.Key);
			var rect = new Rectangle((int)(c.X - size / 2f), (int)(c.Y - size / 2f), size, size);
			Color border = inPool ? new Color(110, 230, 110) : owned ? new Color(120, 135, 170) : available ? new Color(255, 205, 80) : new Color(65, 62, 82);
			global::Terralayer.UI.Draw.Rect(sb, rect, owned || available ? new Color(40, 38, 64) : new Color(22, 20, 30));
			global::Terralayer.UI.Draw.Border(sb, rect, border, inPool || available ? 3 : 2);
			Icon(sb, k.Armor[1] > 0 ? k.Armor[1] : k.Weapon, c, size - 10, owned || available);
			if (owned) {
				// The pool badge: a filled green square in the pool, a hollow one out of it.
				var badge = new Rectangle(rect.Right - 9, rect.Y - 3, 12, 12);
				global::Terralayer.UI.Draw.Rect(sb, badge, inPool ? new Color(90, 220, 100) : new Color(30, 28, 40));
				global::Terralayer.UI.Draw.Border(sb, badge, inPool ? Color.White : Muted, 1);
			}
			Utils.DrawBorderString(sb, label, c + new Vector2(0, size / 2f + 9), owned ? accent : Color.Gray, 0.6f, 0.5f, 0.5f);
			if (rect.Contains(Main.MouseScreen.ToPoint()))
				tip = KitTip(lp, k, blocker);
		}

		// ------------------------------------------------------------------ upgrades

		private void DrawUpgrades(SpriteBatch sb, LegacyPlayer lp)
		{
			var world = TerralayerWorld.Instance;
			for (int c = 0; c < Upgrades.Branches.Length; c++)
				Utils.DrawBorderString(sb, Upgrades.Branches[c], UpgradeCenter(c, 0) - new Vector2(0, 50), Gold, 0.95f, 0.5f, 0.5f);

			for (var t = (UpgradeType)0; t < UpgradeType.Count; t++) {
				UpgradeInfo info = Upgrades.Get(t);
				if (info.Parent < 0)
					continue;
				UpgradeInfo parent = Upgrades.Get((UpgradeType)info.Parent);
				bool lit = lp.Upgrades[info.Parent] > 0;
				global::Terralayer.UI.Draw.Line(sb, UpgradeCenter(parent.Col, parent.Row) + new Vector2(0, UNode / 2f + 30), UpgradeCenter(info.Col, info.Row) - new Vector2(0, UNode / 2f), lit ? new Color(230, 190, 90) : new Color(70, 70, 90), lit ? 3 : 2);
			}

			for (var t = (UpgradeType)0; t < UpgradeType.Count; t++) {
				UpgradeInfo info = Upgrades.Get(t);
				int level = lp.Upgrades[(int)t];
				bool built = world.HasBuilt(info.Structure);
				bool parentOk = ParentOk(lp, info);
				bool maxed = level >= info.MaxLevel;
				bool available = built && parentOk && !maxed;
				Vector2 c = UpgradeCenter(info.Col, info.Row);
				var rect = new Rectangle((int)(c.X - UNode / 2f), (int)(c.Y - UNode / 2f), UNode, UNode);
				Color border = maxed ? new Color(110, 230, 110) : level > 0 ? new Color(100, 160, 255) : available ? new Color(255, 205, 80) : new Color(70, 70, 85);
				global::Terralayer.UI.Draw.Rect(sb, rect, built && parentOk ? new Color(40, 38, 64) : new Color(22, 20, 30));
				if (level > 0) {
					int h = rect.Height * level / info.MaxLevel;
					global::Terralayer.UI.Draw.Rect(sb, new Rectangle(rect.X, rect.Bottom - h, rect.Width, h), border * 0.25f);
				}
				global::Terralayer.UI.Draw.Border(sb, rect, border, available || level > 0 ? 3 : 2);
				Icon(sb, info.Icon, c, UNode - 12, built && parentOk);
				Utils.DrawBorderString(sb, info.Name, c + new Vector2(0, UNode / 2f + 10), built ? Color.White : Color.Gray, 0.66f, 0.5f, 0.5f);
				Utils.DrawBorderString(sb, $"{level}/{info.MaxLevel}", c + new Vector2(0, UNode / 2f + 25), border, 0.66f, 0.5f, 0.5f);

				if (rect.Contains(Main.MouseScreen.ToPoint())) {
					string status = maxed ? "Mastered."
						: !built ? $"Requires the {Structures.Get(info.Structure).Name} (build it at the Estate)."
						: !parentOk ? $"Requires {Upgrades.Get((UpgradeType)info.Parent).Name}."
						: $"Next level: {Coins.FormatPlain(Upgrades.CostFor(t, level))}. Click to learn.";
					tip = new Tip(info.Name, Gold)
						.Add("Effect", info.Description)
						.Add("Level", $"{level} of {info.MaxLevel}")
						.Add("Building", Structures.Get(info.Structure).Name)
						.Status(status, maxed ? new Color(110, 230, 110) : available ? Gold : new Color(240, 120, 110));
				}
			}
			int learned = lp.Upgrades.Sum();
			Footer(sb, GetDimensions(), $"{learned} levels learned. Click a node to learn its next level; new branches open as the homestead grows.");
		}

		// ------------------------------------------------------------------ classes

		private void DrawClasses(SpriteBatch sb, LegacyPlayer lp)
		{
			CalculatedStyle d = GetDimensions();
			for (int p = 0; p < MainPaths; p++) {
				ClassInfo info = ClassDefs.Get((HeirClass)p);
				Utils.DrawBorderString(sb, info.Name, ClassCenter(ClassKits.Starter((HeirClass)p)) - new Vector2(0, 38), info.Color, 0.82f, 0.5f, 0.5f);
			}
			for (int tier = 0; tier <= 5; tier++)
				Utils.DrawBorderString(sb, tier == 0 ? "Start" : $"Floor {tier}", new Vector2(d.X + 12, d.Y + CTop + tier * CRow), Muted, 0.62f, 0f, 0.5f);

			foreach (ClassKit k in ClassKits.All) {
				if (k.Parent == null || ClassKits.IsSideClass(k))
					continue;
				bool lit = lp.UnlockedKits.Contains(k.Parent);
				global::Terralayer.UI.Draw.Line(sb, ClassCenter(ClassKits.Get(k.Parent)) + new Vector2(0, CNode / 2f + 18), ClassCenter(k) - new Vector2(0, CNode / 2f + 4), lit ? new Color(230, 190, 90) : new Color(70, 70, 90), 2);
			}
			foreach (ClassKit k in ClassKits.All)
				if (!ClassKits.IsSideClass(k))
					KitNode(sb, lp, k, ClassCenter(k), CNode, Color.White, k.Name);

			int pool = lp.HeirPool().Count;
			Utils.DrawBorderString(sb, $"Heir pool: {pool} class{(pool == 1 ? "" : "es")}", new Vector2(d.X + d.Width - 12, d.Y + d.Height - 30), new Color(110, 230, 110), 0.72f, 1f, 1f);
			Footer(sb, d, "Click a class to unlock it. Click an unlocked class to put it in or take it out of the heir pool (green corner: in the pool). Secret classes: Secrets tab.");
		}

		// ------------------------------------------------------------------ secrets

		private void DrawSecrets(SpriteBatch sb, LegacyPlayer lp)
		{
			CalculatedStyle d = GetDimensions();
			foreach (SecretClass s in SecretClasses.All) {
				float y = SecretRowY(s.Tier);
				ClassInfo path = ClassDefs.Get(s.Path);
				bool unlocked = SecretClasses.Unlocked(s, lp);
				bool empress = s.Path == HeirClass.Empress;
				Color accent = empress && unlocked ? Main.DiscoColor : path.Color;

				// The row: a band, the tier badge, the class and its secret quest.
				var band = new Rectangle((int)d.X + 14, (int)(y - SRow / 2f + 6), (int)d.Width - 28, SRow - 12);
				global::Terralayer.UI.Draw.Rect(sb, band, new Color(28, 24, 44) * 0.85f);
				global::Terralayer.UI.Draw.Border(sb, band, (unlocked ? accent : new Color(70, 60, 95)) * 0.7f, 1);
				var badge = new Rectangle(band.X + 10, (int)y - 18, 40, 36);
				global::Terralayer.UI.Draw.Rect(sb, badge, new Color(45, 36, 70));
				global::Terralayer.UI.Draw.Border(sb, badge, empress ? Main.DiscoColor : Secret, 2);
				Utils.DrawBorderString(sb, $"T{s.Tier}", badge.Center.ToVector2() + new Vector2(0, 2), empress ? Main.DiscoColor : Secret, 0.85f, 0.5f, 0.5f);

				string name = empress ? "The Empress" : ClassKits.Get(s.KitKey).Name;
				Utils.DrawBorderString(sb, unlocked ? name : "???", new Vector2(badge.Right + 14, y - 22), unlocked ? accent : Color.Gray, 0.95f);
				Utils.DrawBorderString(sb, s.Quest, new Vector2(badge.Right + 14, y - 2), Secret * 0.9f, 0.72f);
				Utils.DrawBorderString(sb, unlocked ? "Unlocked" : "Locked: finish its secret quest", new Vector2(badge.Right + 14, y + 16), unlocked ? new Color(110, 230, 110) : Muted, 0.66f);

				var info = new Rectangle(band.X, band.Y, SKitLeft - 60, band.Height);
				if (info.Contains(Main.MouseScreen.ToPoint())) {
					tip = new Tip($"{name}: secret class, tier {s.Tier}", accent)
						.Add("Secret quest", s.Quest)
						.Add("How", s.HowTo)
						.Add("Passive", path.Passive)
						.Add("Ability", $"{path.AbilityName}: {path.AbilityDescription}")
						.Status(unlocked ? "Unlocked. Click a class on the right to put it in or take it out of the heir pool." : "Locked. Never bought: it unlocks the moment its quest is done.",
							unlocked ? new Color(110, 230, 110) : Muted);
				}

				ClassKit[] kits = SecretKits(s);
				for (int i = 0; i < kits.Length; i++)
					KitNode(sb, lp, kits[i], SecretKitCenter(s.Tier, i), SNode, accent, lp.UnlockedKits.Contains(kits[i].Key) ? ShortName(kits[i]) : "???");
			}
			Footer(sb, d, "Secret classes unlock through their secret quests, never with gold. Click an unlocked class to put it in or take it out of the heir pool.");
		}

		/// <summary>Shorter labels for the Empress's kit nodes (they sit side by side).</summary>
		private static string ShortName(ClassKit k) => k.Name.Split(' ')[0];

		// ------------------------------------------------------------------ tooltips

		private static Tip KitTip(LegacyPlayer lp, ClassKit k, string blocker)
		{
			ClassInfo path = ClassDefs.Get(k.Path);
			SecretClass secret = SecretClasses.For(k.Path);
			string armor = string.Join(", ", k.Armor.Where(a => a > 0).Select(a => Lang.GetItemNameValue(a)));
			string weapons = string.Join(" / ", ClassKits.VariantsOf(k).Select(v => v.Name == k.Name ? Lang.GetItemNameValue(v.Weapon) : $"{Lang.GetItemNameValue(v.Weapon)} ({v.Name})"));
			var t = new Tip(k.Name, secret?.Path == HeirClass.Empress ? Main.DiscoColor : path.Color)
				.Add("Path", secret != null ? $"{path.Name}, secret class (tier {secret.Tier})" : $"{path.Name}, tier {k.Tier}")
				.Add("Armor", armor + " (no set bonuses in Terralayer)");
			if (k.Accessories.Length > 0)
				t.Add("Accessories", string.Join(", ", k.Accessories.Select(a => Lang.GetItemNameValue(a))));
			t.Add("Starts with", weapons)
				.Add("Passive", path.Passive)
				.Add("Ability", $"{path.AbilityName}: {path.AbilityDescription}");

			if (blocker == null) {
				bool inPool = lp.InPool(k.Key);
				t.Status(inPool ? "In the heir pool. Click to take it out." : "Out of the heir pool. Click to put it back in.", inPool ? new Color(110, 230, 110) : Muted);
			}
			else if (blocker == "") {
				t.Status($"Unlock for {Coins.FormatPlain(k.Cost)}. Click to buy.", Gold);
			}
			else {
				t.Status(blocker, new Color(240, 120, 110));
			}
			return t;
		}

		/// <summary>A tooltip: a coloured title, labelled lines and a status line, wrapped to one width.</summary>
		private class Tip
		{
			public readonly string Title;
			public readonly Color Color;
			public readonly List<(string label, string text)> Lines = new();
			public string StatusText;
			public Color StatusColor;

			public Tip(string title, Color color)
			{
				Title = title;
				Color = color;
			}

			public Tip Add(string label, string text)
			{
				Lines.Add((label, text));
				return this;
			}

			public Tip Status(string text, Color color)
			{
				StatusText = text;
				StatusColor = color;
				return this;
			}
		}

		private const float TipWidth = 420f;
		private const float TipScale = 0.76f;

		private static List<string> Wrap(string text, float width, float scale)
		{
			var font = FontAssets.MouseText.Value;
			var lines = new List<string>();
			string line = "";
			foreach (string word in text.Split(' ')) {
				string attempt = line.Length == 0 ? word : line + " " + word;
				if (line.Length > 0 && font.MeasureString(attempt).X * scale > width) {
					lines.Add(line);
					line = word;
				}
				else {
					line = attempt;
				}
			}
			if (line.Length > 0)
				lines.Add(line);
			return lines;
		}

		private static void DrawTip(SpriteBatch sb, Tip t)
		{
			var font = FontAssets.MouseText.Value;
			const float pad = 12f, labelWidth = 92f, lineH = 19f;
			float textWidth = TipWidth - pad * 2 - labelWidth;

			// Lay it out first to know how tall it is.
			var rows = new List<(string label, List<string> lines)>();
			float height = pad + 26 + 6;
			foreach (var (label, text) in t.Lines) {
				var wrapped = Wrap(text, textWidth, TipScale);
				rows.Add((label, wrapped));
				height += wrapped.Count * lineH + 4;
			}
			List<string> status = t.StatusText != null ? Wrap(t.StatusText, TipWidth - pad * 2, TipScale) : new List<string>();
			if (status.Count > 0)
				height += 8 + status.Count * lineH;
			height += pad;

			// Beside the cursor, kept on screen.
			float x = Main.mouseX + 20, y = Main.mouseY + 20;
			if (x + TipWidth > UISystem.UIWidth - 8)
				x = Main.mouseX - TipWidth - 12;
			if (y + height > UISystem.UIHeight - 8)
				y = Math.Max(8, UISystem.UIHeight - 8 - height);
			var box = new Rectangle((int)x, (int)y, (int)TipWidth, (int)height);

			global::Terralayer.UI.Draw.Rect(sb, box, new Color(16, 14, 26) * 0.96f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(box.X, box.Y, box.Width, 4), t.Color);
			global::Terralayer.UI.Draw.Border(sb, box, t.Color * 0.8f, 2);

			float cy = box.Y + pad;
			Utils.DrawBorderString(sb, t.Title, new Vector2(box.X + pad, cy), t.Color, 1f);
			cy += 26;
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(box.X + (int)pad, (int)cy, box.Width - (int)pad * 2, 1), t.Color * 0.35f);
			cy += 6;
			foreach (var (label, lines) in rows) {
				Utils.DrawBorderString(sb, label, new Vector2(box.X + pad, cy), new Color(170, 165, 200), TipScale);
				foreach (string line in lines) {
					Utils.DrawBorderString(sb, line, new Vector2(box.X + pad + labelWidth, cy), new Color(235, 232, 245), TipScale);
					cy += lineH;
				}
				cy += 4;
			}
			if (status.Count > 0) {
				cy += 4;
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(box.X + (int)pad, (int)cy - 2, box.Width - (int)pad * 2, 1), t.Color * 0.35f);
				cy += 4;
				foreach (string line in status) {
					Utils.DrawBorderString(sb, line, new Vector2(box.X + pad, cy), t.StatusColor, TipScale);
					cy += lineH;
				}
			}
		}
	}
}
