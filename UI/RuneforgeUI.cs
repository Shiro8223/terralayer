using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using D = Terralayer.UI.Draw;

namespace Terralayer.UI
{
	/// <summary>
	/// The Runeforge, as a ritual chamber. Vessels (your hotbar weapons and worn armour) on the left, your runes on the
	/// right. In the middle the chosen vessel floats inside turning sigils with its sockets orbiting it, and the chosen
	/// rune hovers above in a ring showing its odds. Inscribing draws the rune down into the vessel, then it either seats
	/// in a burst of its colour or shatters. At home it works on gear that lasts between descents; in a forge room in the
	/// Depths the fees are 50% higher.
	/// </summary>
	public partial class RuneforgeUI : UIState
	{
		public static long InscribeCost(Rarity r) => r switch {
			Rarity.Common => 2 * Coins.Gold,
			Rarity.Uncommon => 4 * Coins.Gold,
			Rarity.Rare => 8 * Coins.Gold,
			Rarity.Epic => 15 * Coins.Gold,
			_ => 30 * Coins.Gold
		};


		public static readonly Color Arcane = new(175, 125, 255);
		public static readonly Color Aether = new(110, 225, 255);
		public static readonly Color Mist = new(215, 205, 240);

		/// <summary>Something runes can go onto.</summary>
		private class Target
		{
			public string Label;
			public Item Item;
			public bool Armor;
			public int Slots;
			public Func<List<(Color color, string name)>> Filled;
			public Func<int> Used;
			public Action<object> Add;   // RuneSocket or ArmorSocket
			public Action Clear;
			/// <summary>Removes the rune in socket <c>i</c>.</summary>
			public Action<int> RemoveAt;
		}

		/// <summary>A rune in your pack, whichever kind.</summary>
		private class RuneChoice
		{
			public int Slot;
			public string Name, Effect;
			public Rarity Rarity;
			public int Chance;
			public Color Color;
			public Func<object> Socket;
		}

		private ArcaneFrame root;
		private RichText purse;
		private UIList vessels, runes;
		private bool needsRebuild;
		private bool field;
		/// <summary>1.3.5: showing the Rune Vault (home only) instead of the inscription circle.</summary>
		private bool vault;
		private int selected;
		private int runeSlot = -1;

		// What the circle shows (refreshed on every rebuild) and the ritual in progress.
		private Target target;
		private RuneChoice rune;
		private DateTime ritualAt = DateTime.MinValue;
		private bool ritualWon;
		/// <summary>The ritual is an unbinding (runes drawn out) rather than an inscription.</summary>
		private bool ritualUnbind;
		private readonly List<Color> unbound = new();
		private RitualCircle circle;
		private UIElement controls;

		/// <summary>A rune dragged into an empty socket, waiting for INSCRIBE.</summary>
		private class Staged
		{
			public int Socket;
			public RuneChoice Rune;
		}

		private readonly List<Staged> staged = new();
		/// <summary>The last inscription: each rune's socket, colour, item and whether it held.</summary>
		private readonly List<(int socket, Color color, int item, bool won)> batch = new();
		private RuneChoice drag;
		private bool dragActive;
		private Vector2 dragFrom;

		public override void OnInitialize()
		{
			root = new ArcaneFrame { HAlign = 0.5f, VAlign = 0.5f };
			root.Width.Set(0, 0.92f);
			root.MaxWidth.Set(1060, 0);
			root.Height.Set(0, 0.9f);
			root.MaxHeight.Set(660, 0);
			Append(root);

			purse = new RichText("", 0.82f, Color.White, false);
			purse.Left.Set(26, 0);
			purse.Top.Set(20, 0);
			root.Append(purse);

			var close = new CloseX(() => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(28, 0);
			close.Height.Set(28, 0);
			close.Left.Set(-42, 1f);
			close.Top.Set(14, 0);
			root.Append(close);

			vessels = SideList(Loc.T("VESSELS"), 0f, 250);
			runes = SideList(Loc.T("RUNES"), 1f, 270);
			((ArcanePanel)vessels.Parent).Title = () => merger ? Loc.T("MERGE") : vault ? Loc.T("CARRIED RUNES") : Loc.T("VESSELS");
			((ArcanePanel)runes.Parent).Title = () => merger ? Loc.T("BREAK DOWN") : vault ? Loc.T("RUNE VAULT") : Loc.T("RUNES");

			// 1.3.6: the rune merger, at either forge (top left, under the purse).
			var mergerButton = new ArcaneButton(Loc.T("RUNE MERGER"), () => {
				merger = !merger;
				vault = false;
				breakSlot = -1;
				needsRebuild = true;
				SoundEngine.PlaySound(SoundID.MenuOpen);
			}, () => !Ritual, false) {
				Label = () => merger ? Loc.T("Back to the forge") : Loc.T("Rune Merger"),
			};
			mergerButton.Width.Set(236, 0);
			mergerButton.Height.Set(20, 0);
			mergerButton.Left.Set(14, 0);
			mergerButton.Top.Set(42, 0);
			root.Append(mergerButton);

			// 1.3.5: the Rune Vault, at the homestead forge only.
			var vaultButton = new ArcaneButton(Loc.T("RUNE VAULT"), () => {
				vault = !vault;
				merger = false;
				needsRebuild = true;
				SoundEngine.PlaySound(SoundID.MenuOpen);
			}, () => !field && !Ritual, false) {
				Label = () => field ? Loc.T("Rune Vault: at home only")
					: vault ? Loc.T("Back to the forge")
					: Loc.T("Rune Vault ({0}/{1})", Main.LocalPlayer.GetModPlayer<LegacyPlayer>().VaultCount, Main.LocalPlayer.GetModPlayer<LegacyPlayer>().VaultCapacity),
			};
			vaultButton.Width.Set(210, 0);
			vaultButton.Height.Set(28, 0);
			vaultButton.Left.Set(-262, 1f); // top right, beside the close button (the title is centred)
			vaultButton.Top.Set(16, 0);
			root.Append(vaultButton);

			circle = new RitualCircle(this);
			circle.Left.Set(270, 0);
			circle.Top.Set(66, 0);
			circle.Width.Set(-270 - 290, 1f);
			circle.Height.Set(-80, 1f);
			root.Append(circle);

			controls = new UIElement();
			controls.Width.Set(0, 1f);
			controls.Height.Set(100, 0);
			controls.Top.Set(-100, 1f);
			circle.Append(controls);
		}

		/// <summary>
		/// The buttons under the circle. A full vessel trades INSCRIBE for unbinding (1, 2 or all of its runes, chosen at
		/// random, a Wayshard each); a part-filled one keeps INSCRIBE with small unbind buttons tucked above it.
		/// </summary>
		private void BuildControls()
		{
			controls.RemoveAllChildren();
			int used = target?.Used() ?? 0;
			bool full = target != null && used >= target.Slots;
			if (full) {
				const int w = 160;
				float x0 = -(used * (w + 10) - 10) / 2f;
				for (int n = 1; n <= used; n++) {
					int count = n;
					string label = n == used && n > 1 ? Loc.T("UNBIND ALL ({0})", n) : Loc.T("UNBIND {0}", n);
					var b = new ArcaneButton(label, () => Unbind(count), () => CanUnbind(count), true) { Shards = () => count };
					b.Width.Set(w, 0);
					b.Height.Set(42, 0);
					b.Left.Set(x0 + (n - 1) * (w + 10), 0.5f);
					b.Top.Set(-52, 1f);
					controls.Append(b);
				}
			}
			else {
				// The price for everything being sealed sits right on the button.
				var inscribe = new ArcaneButton(Loc.T("INSCRIBE"), () => Inscribe(), () => CanInscribe(out _), true) { Price = () => TotalFee() };
				inscribe.Width.Set(220, 0);
				inscribe.Height.Set(42, 0);
				inscribe.Left.Set(-110, 0.5f);
				inscribe.Top.Set(-52, 1f);
				controls.Append(inscribe);
				// 1.3.4.1: with a socket or two filled, the small unbind buttons now show their Wayshard price (and what you
				// carry) too; only a full vessel used to say that unbinding takes Wayshards.
				if (used > 0) {
					var note = new ShardNote();
					note.Width.Set(124, 0);
					note.Height.Set(16, 0);
					note.Left.Set(118, 0.5f);
					note.Top.Set(-74, 1f);
					controls.Append(note);
				}
				for (int n = 1; n <= used; n++) {
					int count = n;
					var b = new ArcaneButton(n == used && n > 1 ? Loc.T("Unbind all ({0})", n) : Loc.T("Unbind {0}", n), () => Unbind(count), () => CanUnbind(count), false) { Shards = () => count };
					b.Width.Set(124, 0);
					b.Height.Set(20, 0);
					b.Left.Set(118, 0.5f);
					b.Top.Set(-54 + (n - 1) * 23, 1f);
					controls.Append(b);
				}
			}
			controls.Recalculate();
		}

		public static int Wayshards() => Main.LocalPlayer.inventory.Where(i => i.type == ModContent.ItemType<Wayshard>()).Sum(i => i.stack);

		private bool CanUnbind(int count) => !Ritual && target != null && target.Used() >= count && Wayshards() >= count;

		/// <summary>Draws <paramref name="count"/> runes, chosen at random, out of the vessel: a Wayshard each.</summary>
		private void Unbind(int count)
		{
			if (!CanUnbind(count))
				return;
			int left = count;
			Item[] inv = Main.LocalPlayer.inventory;
			for (int i = 0; i < inv.Length && left > 0; i++) {
				if (inv[i].type != ModContent.ItemType<Wayshard>())
					continue;
				int take = Math.Min(left, inv[i].stack);
				inv[i].stack -= take;
				left -= take;
				if (inv[i].stack <= 0)
					inv[i].TurnToAir(fullReset: true);
			}
			var filled = target.Filled();
			var order = Enumerable.Range(0, filled.Count).OrderBy(_ => Main.rand.Next()).Take(count).OrderByDescending(i => i).ToList();
			unbound.Clear();
			var names = new List<string>();
			foreach (int i in order) {
				unbound.Add(filled[i].color);
				names.Add(filled[i].name);
				target.RemoveAt(i);
			}
			ritualUnbind = true;
			ritualWon = true;
			batch.Clear();
			ritualAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.6f, Pitch = -0.3f });
			Main.NewText(Loc.T("The Runeforge draws out {0} ({1} {^2:Wayshard;Wayshards}).", string.Join(", ", names), count, count), new Color(200, 170, 255));
			pendingSound = true;
			needsRebuild = true;
		}

		private UIList SideList(string title, float align, int width)
		{
			var panel = new ArcanePanel(title);
			panel.Width.Set(width, 0);
			panel.Height.Set(-80, 1f);
			panel.Top.Set(66, 0);
			panel.Left.Set(align == 0f ? 14 : -14 - width, align);
			root.Append(panel);
			var list = new UIList { ListPadding = 6f, ManualSortMethod = _ => { } };
			list.Left.Set(10, 0);
			list.Top.Set(40, 0);
			list.Width.Set(-30, 1f);
			list.Height.Set(-50, 1f);
			panel.Append(list);
			var bar = new RoyalScrollbar(list) { Track = Arcane * 0.25f, Handle = Arcane * 0.7f, HandleHot = Arcane, Shine = Color.White * 0.4f };
			bar.Left.Set(-18, 1f);
			bar.Top.Set(44, 0);
			bar.Height.Set(-58, 1f);
			panel.Append(bar);
			list.SetScrollbar(bar);
			return list;
		}

		public void Open(bool inField)
		{
			if (field != inField)
				selected = 0;
			field = inField;
			vault = false;
			merger = false;
			runeSlot = -1;
			root.Field = inField;
			Rebuild();
		}

		private long Cost(Rarity r) => field ? InscribeCost(r) * 3 / 2 : InscribeCost(r);

		private bool Ritual => (DateTime.UtcNow - ritualAt).TotalSeconds < 1.6;

		/// <summary>Your hotbar weapons and worn armour. (Gear comes home with a living heir, so both forges work on it.)</summary>
		private static List<Target> Targets(LegacyPlayer lp)
		{
			var targets = new List<Target>();
			Player p = lp.Player;
			for (int i = 0; i < 10; i++) {
				Item item = p.inventory[i];
				var r = RefinedWeapon.Of(item);
				if (r == null)
					continue;
				List<RuneSocket> list = r.Runes;
				targets.Add(new Target {
					Label = $"{item.Name}" + (r.Level > 1 ? $" +{r.Level - 1}" : ""),
					Item = item,
					Armor = false,
					Slots = r.RuneSlots,
					Used = () => list.Count,
					Filled = () => list.Select(x => (RarityDefs.Color(x.Rarity), RuneDefs.Get(x.Type).Name)).ToList(),
					Add = o => list.Add((RuneSocket)o),
					Clear = () => list.Clear(),
					RemoveAt = i => list.RemoveAt(i),
				});
			}
			for (int s = 0; s < 3; s++) {
				Item piece = p.armor[s];
				var ra = RunedArmor.Of(piece);
				if (ra == null)
					continue;
				// 1.3.6: crafted pieces have one or two sockets (and a Medium chest one more in a full Medium set).
				targets.Add(new Target {
					Label = piece.Name,
					Item = piece,
					Armor = true,
					Slots = Math.Max(ra.Capacity(piece, p), ra.Runes.Count),
					Used = () => ra.Runes.Count,
					Filled = () => ra.Runes.Select(x => (RarityDefs.Color(x.Rarity), ArmorRuneDefs.Get(x.Type).Name)).ToList(),
					Add = o => ra.Runes.Add((ArmorSocket)o),
					Clear = () => ra.Runes.Clear(),
					RemoveAt = i => { if (i >= 0 && i < ra.Runes.Count) ra.Runes.RemoveAt(i); },
				});
			}
			return targets;
		}

		private List<RuneChoice> RuneChoices(bool armor)
		{
			var list = new List<RuneChoice>();
			Item[] inv = Main.LocalPlayer.inventory;
			for (int i = 0; i < inv.Length; i++) {
				int slot = i;
				if (!armor && inv[i].ModItem is RuneItem w)
					list.Add(new RuneChoice {
						Slot = i, Rarity = w.Rarity, Chance = w.Chance, Color = RuneDefs.Get(w.Kind).Color,
						Name = Loc.T("{0} {1} Rune", RarityDefs.Name(w.Rarity), RuneDefs.Get(w.Kind).Name), Effect = RuneDefs.Describe(w.Socket),
						Socket = () => (inv[slot].ModItem as RuneItem)?.Socket,
					});
				else if (armor && inv[i].ModItem is ArmorRuneItem a)
					list.Add(new RuneChoice {
						Slot = i, Rarity = a.Rarity, Chance = a.Chance, Color = ArmorRuneDefs.Get(a.Kind).Color,
						Name = Loc.T("{0} {1} Rune", RarityDefs.Name(a.Rarity), ArmorRuneDefs.Get(a.Kind).Name), Effect = ArmorRuneDefs.Describe(a.Socket),
						Socket = () => (inv[slot].ModItem as ArmorRuneItem)?.Socket,
					});
			}
			return list;
		}

		public void Rebuild()
		{
			vessels.Clear();
			runes.Clear();
			staged.Clear(); // a new vessel, or runes just spent: stage afresh
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (merger) {
				RebuildMerger();
				return;
			}
			if (vault && !field) {
				RebuildVault(lp);
				return;
			}
			vault = false;
			List<Target> targets = Targets(lp);
			target = null;
			rune = null;
			if (targets.Count == 0) {
				vessels.Add(Note(Loc.T("You carry no weapon in your hotbar and wear no armour.")));
				BuildControls();
				return;
			}
			selected = Math.Clamp(selected, 0, targets.Count - 1);
			target = targets[selected];
			for (int i = 0; i < targets.Count; i++) {
				int index = i;
				Target t = targets[i];
				var w = RefinedWeapon.Of(t.Item);
				Color c = w != null ? RarityDefs.Color(w.Rarity) : Mist;
				vessels.Add(new ArcaneTile(t.Item, t.Label, Loc.T("{0}  |  {1}/{2} sockets", (t.Armor ? Loc.T("Armour") : Loc.T("Weapon")), t.Used(), t.Slots), c, () => selected == index, () => {
					if (Ritual)
						return;
					selected = index;
					runeSlot = -1;
					needsRebuild = true;
					SoundEngine.PlaySound(SoundID.Item8 with { Volume = 0.4f, Pitch = 0.4f });
				}));
			}

			List<RuneChoice> choices = RuneChoices(target.Armor);
			if (choices.All(r => r.Slot != runeSlot))
				runeSlot = choices.Count > 0 ? choices[0].Slot : -1;
			rune = choices.FirstOrDefault(r => r.Slot == runeSlot);
			foreach (RuneChoice r in choices) {
				RuneChoice choice = r;
				runes.Add(new ArcaneTile(Main.LocalPlayer.inventory[r.Slot], r.Name, Loc.T("[c/5AF064:{0}%] : [c/FF5A5A:{1}%]   {2}", r.Chance, 100 - r.Chance, Coins.FormatPlain(Cost(r.Rarity))), RarityDefs.Color(r.Rarity),
					() => runeSlot == choice.Slot, () => {
						if (Ritual)
							return;
						runeSlot = choice.Slot;
						rune = choice;
						SoundEngine.PlaySound(SoundID.Item8 with { Volume = 0.4f, Pitch = 0.7f });
					}) {
					// Press and drag it onto a glowing socket to stage it.
					OnPress = () => {
						if (Ritual)
							return;
						drag = choice;
						dragActive = false;
						dragFrom = Main.MouseScreen;
					},
					Marked = () => staged.Any(x => x.Rune.Slot == choice.Slot),
				});
			}
			if (choices.Count == 0)
				runes.Add(Note(Loc.T("You carry no {0} runes. Find them in the Depths, or buy them from the Runeweaver or a Peddler.", (target.Armor ? Loc.T("armour") : Loc.T("weapon")))));
			BuildControls();
		}

		/// <summary>A rune item's display name and colour, whichever kind.</summary>
		private static (string name, Color color, int chance) Describe(Item item) => item.ModItem switch {
			RuneItem w => (Loc.T("{0} {1} Rune", RarityDefs.Name(w.Rarity), RuneDefs.Get(w.Kind).Name), RarityDefs.Color(w.Rarity), w.Chance),
			ArmorRuneItem a => (Loc.T("{0} {1} Rune", RarityDefs.Name(a.Rarity), ArmorRuneDefs.Get(a.Kind).Name), RarityDefs.Color(a.Rarity), a.Chance),
			_ => (item.stack > 1 ? $"{item.Name} x{item.stack}" : item.Name, new Color(220, 180, 255), -1)
		};

		/// <summary>1.3.5: the Rune Vault. Carried runes on the left (click to store), the vault on the right (click to take).</summary>
		private void RebuildVault(LegacyPlayer lp)
		{
			target = null;
			rune = null;
			controls.RemoveAllChildren();
			Item[] inv = Main.LocalPlayer.inventory;
			for (int i = 0; i < Main.InventorySlotsTotal; i++) {
				if (!LegacyPlayer.IsRune(inv[i]))
					continue;
				int slot = i;
				var (name, color, chance) = Describe(inv[i]);
				vessels.Add(new ArcaneTile(inv[i], name, chance >= 0 ? Loc.T("{0}% odds  |  click to store", chance) : Loc.T("Click to store"), color, () => false, () => {
					if (lp.StoreInVault(slot) > 0)
						needsRebuild = true;
				}));
			}
			if (vessels.Count == 0)
				vessels.Add(Note(Loc.T("You carry no runes.")));

			var order = Enumerable.Range(0, lp.RuneVault.Count)
				.OrderBy(i => lp.RuneVault[i].ModItem is RuneItem ? 0 : lp.RuneVault[i].ModItem is ArmorRuneItem ? 1 : 2)
				.ThenByDescending(i => lp.RuneVault[i].rare)
				.ThenBy(i => lp.RuneVault[i].type)
				.ToList();
			foreach (int i in order) {
				Item stored = lp.RuneVault[i];
				var (name, color, chance) = Describe(stored);
				runes.Add(new ArcaneTile(stored, name, chance >= 0 ? Loc.T("{0}% odds  |  click to take", chance) : Loc.T("Click to take"), color, () => false, () => {
					int index = lp.RuneVault.IndexOf(stored);
					if (lp.TakeFromVault(index))
						needsRebuild = true;
				}));
			}
			if (lp.RuneVault.Count == 0)
				runes.Add(Note(Loc.T("The vault is empty. Click a carried rune to store it here.")));
			controls.Recalculate();
		}

		/// <summary>What INSCRIBE would seal: everything staged, else the chosen rune in the next free socket.</summary>
		private List<Staged> Batch()
		{
			if (staged.Count > 0)
				return staged.ToList();
			if (target != null && rune != null && target.Used() < target.Slots)
				return new List<Staged> { new() { Socket = target.Used(), Rune = rune } };
			return new List<Staged>();
		}

		/// <summary>The fee for everything INSCRIBE would seal.</summary>
		private long TotalFee() => Batch().Sum(b => Cost(b.Rune.Rarity));

		private bool CanInscribe(out long cost)
		{
			cost = 0;
			if (Ritual || target == null || target.Used() >= target.Slots)
				return false;
			List<Staged> b = Batch();
			if (b.Count == 0)
				return false;
			cost = TotalFee();
			return Main.LocalPlayer.CanAfford(cost);
		}

		/// <summary>Stages <paramref name="r"/> in empty socket <paramref name="socket"/> (moving it if it was staged elsewhere).</summary>
		private void Stage(int socket, RuneChoice r)
		{
			if (target == null || socket < target.Used() || socket >= target.Slots)
				return;
			staged.RemoveAll(x => x.Rune.Slot == r.Slot || x.Socket == socket);
			staged.Add(new Staged { Socket = socket, Rune = r });
			SoundEngine.PlaySound(SoundID.Item8 with { Volume = 0.5f, Pitch = 0.9f });
		}

		/// <summary>
		/// Pays the fee for every rune being sealed and rolls each one's own odds: each either takes or shatters. The
		/// circle plays it out.
		/// </summary>
		private void Inscribe()
		{
			if (!CanInscribe(out long cost))
				return;
			List<Staged> list = Batch().Where(b => b.Rune.Socket() != null).ToList();
			if (list.Count == 0 || !Pay(cost))
				return;
			batch.Clear();
			Item[] inv = Main.LocalPlayer.inventory;
			foreach (Staged st in list) {
				object sock = st.Rune.Socket();
				int item = inv[st.Rune.Slot].type;
				inv[st.Rune.Slot].TurnToAir(fullReset: true);
				bool won = Main.rand.Next(100) < st.Rune.Chance;
				if (won) {
					target.Add(sock);
					Main.NewText(Loc.T("{0}: seared into place. ({1}% odds held)", st.Rune.Name, st.Rune.Chance), new Color(120, 240, 130));
				}
				else
					Main.NewText(Loc.T("{0}: cracked under the heat and shattered. ({1}% chance of failure)", st.Rune.Name, 100 - st.Rune.Chance), new Color(255, 100, 100));
				batch.Add((st.Socket, st.Rune.Color, item, won));
			}
			ritualWon = batch.Any(b => b.won);
			ritualUnbind = false;
			ritualAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.6f });
			pendingSound = true;
			runeSlot = -1;
			needsRebuild = true;
		}

		private bool pendingSound;

		private static bool Pay(long cost)
		{
			if (Main.LocalPlayer.BuyItem(cost)) {
				SoundEngine.PlaySound(SoundID.Coins);
				return true;
			}
			Main.NewText(Loc.T("You cannot afford that."), Color.OrangeRed);
			return false;
		}

		private static UIElement Note(string text)
		{
			var t = UIFactory.Text(text, 0.76f, Mist);
			t.Height.Set(60, 0);
			return t;
		}

		public override void Update(GameTime gameTime)
		{
			if (needsRebuild) {
				needsRebuild = false;
				Rebuild();
			}
			// The ritual's outcome sounds as the runes land (a chime for any that held, a shatter for any that broke).
			if (pendingSound && (DateTime.UtcNow - ritualAt).TotalSeconds > 0.7) {
				pendingSound = false;
				if (ritualUnbind || batch.Any(b => b.won))
					SoundEngine.PlaySound(SoundID.Item4);
				if (!ritualUnbind && batch.Any(b => !b.won))
					SoundEngine.PlaySound(SoundID.Shatter);
			}
			// Dragging a rune: past a few pixels it's a drag; let go over an empty socket to stage it there.
			if (drag != null) {
				if (Main.mouseLeft) {
					if (!dragActive && Vector2.Distance(Main.MouseScreen, dragFrom) > 6f)
						dragActive = true;
				}
				else {
					if (dragActive) {
						int sock = circle.SocketAt(Main.MouseScreen);
						if (sock >= 0)
							Stage(sock, drag);
					}
					drag = null;
					dragActive = false;
				}
			}
			base.Update(gameTime);
			purse.SetText(Coins.PurseAndSafe(Main.LocalPlayer));
			UIFactory.CaptureMouse(root);
		}

		// ------------------------------------------------------------------ the ritual circle

		/// <summary>
		/// The centre of the chamber: sigils, the vessel and its sockets (empty ones glow when a rune can go in; staged
		/// runes sit in theirs with their own odds), the chosen rune and the fee, and the ritual itself.
		/// </summary>
		private class RitualCircle : UIElement
		{
			private readonly RuneforgeUI ui;

			public RitualCircle(RuneforgeUI ui)
			{
				this.ui = ui;
				// Click a staged rune in its socket to take it back.
				OnLeftClick += (_, _) => {
					if (ui.Ritual)
						return;
					int s = SocketAt(Main.MouseScreen);
					if (s >= 0 && ui.staged.RemoveAll(x => x.Socket == s) > 0)
						SoundEngine.PlaySound(SoundID.MenuTick);
				};
			}

			private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

			/// <summary>Where each socket was drawn last frame (screen space), for drag-and-drop.</summary>
			private Vector2[] sockets = Array.Empty<Vector2>();

			/// <summary>The socket under <paramref name="p"/>, or -1.</summary>
			public int SocketAt(Vector2 p)
			{
				for (int i = 0; i < sockets.Length; i++)
					if (Vector2.Distance(p, sockets[i]) <= 18f)
						return i;
				return -1;
			}

			/// <summary>1.3.5: the vault's fill as a ring, the count inside, and how it works beneath.</summary>
			private static void DrawVault(SpriteBatch sb, Rectangle r, Vector2 c, float radius)
			{
				var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
				int count = lp.VaultCount, cap = lp.VaultCapacity;
				const int segs = 48;
				float ringR = radius * 0.62f;
				for (int i = 0; i < segs; i++) {
					float a0 = -MathHelper.PiOver2 + MathHelper.TwoPi * i / segs;
					float a1 = -MathHelper.PiOver2 + MathHelper.TwoPi * (i + 0.8f) / segs;
					bool filled = i < Math.Min(1f, count / (float)Math.Max(1, cap)) * segs;
					D.Line(sb, c + new Vector2((float)Math.Cos(a0), (float)Math.Sin(a0)) * ringR, c + new Vector2((float)Math.Cos(a1), (float)Math.Sin(a1)) * ringR,
						filled ? (count > cap ? new Color(255, 140, 90) : Aether) : Arcane * 0.35f, 4f);
				}
				Royal.Text(sb, Loc.T("RUNE VAULT"), new Vector2(c.X, c.Y - 30), new Color(220, 200, 255), 0.8f, 0.5f);
				Royal.Text(sb, $"{count} / {cap}", new Vector2(c.X, c.Y - 6), count >= cap ? new Color(255, 170, 110) : Color.White, 1.1f, 0.5f);
				float y = c.Y + radius + 26;
				foreach (string line in new[] {
					Loc.T("Runes here survive every heir's death, like coins in the safe."),
					Loc.T("Click a carried rune to store it, a stored one to take it back."),
					count > cap ? Loc.T("Over capacity (runes moved from the old safe): take some out before storing more.")
						: Loc.T("The Rune Vault node in the family skill tree adds {0} room per level.", LegacyPlayer.VaultPerLevel),
				}) {
					Royal.Text(sb, line, new Vector2(c.X, y), Mist, 0.7f, 0.5f, r.Width - 30);
					y += 22;
				}
			}

			private static void OddsRing(SpriteBatch sb, Vector2 at, float ringR, int chance, float thickness)
			{
				const int segs = 40;
				for (int i = 0; i < segs; i++) {
					float a0 = -MathHelper.PiOver2 + MathHelper.TwoPi * i / segs;
					float a1 = -MathHelper.PiOver2 + MathHelper.TwoPi * (i + 0.85f) / segs;
					bool ok = i < chance / 100f * segs;
					D.Line(sb, at + new Vector2((float)Math.Cos(a0), (float)Math.Sin(a0)) * ringR, at + new Vector2((float)Math.Cos(a1), (float)Math.Sin(a1)) * ringR,
						ok ? new Color(90, 240, 100) : new Color(255, 90, 90), thickness);
				}
			}

			protected override void DrawSelf(SpriteBatch sb)
			{
				Rectangle r = GetDimensions().ToRectangle();
				float t = Main.GlobalTimeWrappedHourly;
				float since = (float)(DateTime.UtcNow - ui.ritualAt).TotalSeconds;
				bool ritual = since < 1.6f;
				float charge = ritual ? MathHelper.Clamp(since / 0.7f, 0f, 1f) : 0f;
				float radius = Math.Min(r.Width * 0.42f, r.Height * 0.31f);
				var c = new Vector2(r.Center.X, r.Y + radius + 30);
				float spin = t * 0.25f + (ritual ? since * since * 2f : 0f);

				// The circle: a soft violet well, two sigils turning against each other, motes orbiting.
				Royal.Glow(sb, new Rectangle((int)(c.X - radius * 1.6f), (int)(c.Y - radius * 1.6f), (int)(radius * 3.2f), (int)(radius * 3.2f)), Arcane, 0.3f + 0.4f * charge);
				SkillArt.DrawDisc(sb, c, radius * 0.95f, new Color(10, 6, 22) * 0.7f);
				Royal.Sigil(sb, c, radius, Arcane, spin);
				Royal.Sigil(sb, c, radius * 0.72f, Aether * 0.85f, -spin * 1.5f);
				SkillArt.DrawRing(sb, c, radius * 0.5f, Arcane * 0.35f);
				for (int i = 0; i < 10; i++) {
					float a = -spin * 0.8f + i * MathHelper.TwoPi / 10f;
					var p = c + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * radius * 1.08f;
					Royal.Glow(sb, new Rectangle((int)p.X - 8, (int)p.Y - 8, 16, 16), i % 2 == 0 ? Arcane : Aether, 0.8f);
				}

				if (ui.merger) {
					sockets = Array.Empty<Vector2>();
					ui.DrawMerger(sb, r, c, radius);
					return;
				}
				if (ui.vault) {
					sockets = Array.Empty<Vector2>();
					DrawVault(sb, r, c, radius);
					return;
				}

				Target target = ui.target;
				if (target == null) {
					sockets = Array.Empty<Vector2>();
					Royal.Text(sb, Loc.T("Bring a weapon or wear armour to inscribe."), new Vector2(c.X, c.Y - 10), Mist, 0.84f, 0.5f, r.Width - 30);
					return;
				}

				// The vessel, floating in the middle.
				float bob = (float)Math.Sin(t * 1.8f) * 4f;
				var vessel = c + new Vector2(0, bob);
				var w = RefinedWeapon.Of(target.Item);
				Royal.Glow(sb, new Rectangle((int)vessel.X - 60, (int)vessel.Y - 60, 120, 120), w != null ? RarityDefs.Color(w.Rarity) : Mist, 0.45f);
				Main.instance.LoadItem(target.Item.type);
				Texture2D tex = TextureAssets.Item[target.Item.type].Value;
				ForgeScene.DrawBig(sb, target.Item.type, vessel, Math.Min(2.6f, radius * 0.55f / Math.Max(tex.Width, tex.Height)), Color.White);

				// The sockets orbiting it. Inscribed ones are lit gems; staged runes sit in theirs with their odds; empty
				// ones glow and pulse while a rune can be slotted (brighter under the cursor while dragging).
				var filled = target.Filled();
				int justWon = ui.batch.Count(b => b.won);
				if (ritual && !ui.ritualUnbind && since < 0.7f)
					filled.RemoveRange(Math.Max(0, filled.Count - justWon), Math.Min(justWon, filled.Count));
				bool canSlot = !ritual && target.Used() < target.Slots && (ui.dragActive || ui.rune != null);
				if (sockets.Length != target.Slots)
					sockets = new Vector2[target.Slots];
				for (int i = 0; i < target.Slots; i++) {
					float a = -MathHelper.PiOver2 + spin * 0.5f + i * MathHelper.TwoPi / target.Slots;
					var p = c + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * radius * 0.5f;
					sockets[i] = p;
					Staged st = ui.staged.Find(x => x.Socket == i);
					SkillArt.DrawDisc(sb, p, 12, new Color(10, 6, 20));
					if (i < filled.Count) {
						Royal.Glow(sb, new Rectangle((int)p.X - 20, (int)p.Y - 20, 40, 40), filled[i].color, 0.8f);
						SkillArt.DrawDisc(sb, p, 8, filled[i].color);
						SkillArt.DrawDisc(sb, p - new Vector2(2, 2), 2.5f, Color.White * 0.9f);
						SkillArt.DrawRing(sb, p, 12, filled[i].color);
					}
					else if (st != null && !ritual) {
						Royal.Glow(sb, new Rectangle((int)p.X - 26, (int)p.Y - 26, 52, 52), st.Rune.Color, 0.7f);
						Royal.DrawItem(sb, Main.LocalPlayer.inventory[st.Rune.Slot].type, p, 20, Color.White);
						OddsRing(sb, p, 16, st.Rune.Chance, 2.5f);
						Utils.DrawBorderString(sb, $"{st.Rune.Chance}%", p + new Vector2(0, 22), new Color(140, 245, 150), 0.6f, 0.5f);
					}
					else {
						bool near = ui.dragActive && Vector2.Distance(Main.MouseScreen, p) < 26f;
						if (canSlot) {
							float pulse = 0.55f + 0.45f * (float)Math.Sin(t * 5f + i);
							Royal.Glow(sb, new Rectangle((int)p.X - 30, (int)p.Y - 30, 60, 60), Aether, (near ? 0.9f : 0.45f) * pulse + (near ? 0.3f : 0f));
						}
						SkillArt.DrawRing(sb, p, 12, canSlot ? (near ? Color.White : Aether) : Arcane * 0.5f);
					}
				}
				string socketsLine = filled.Count == 0 ? Loc.T("No runes inscribed") : string.Join("  |  ", filled.Select(f => $"[c/{f.color.Hex3()}:{f.name}]"));
				string label = Loc.T("{0}: {1}/{2} sockets", target.Label, target.Used(), target.Slots);
				Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, label, new Vector2(c.X - Royal.Measure(label, 0.8f).X / 2f, c.Y + radius + 12), Mist, 0f, Vector2.Zero, new Vector2(0.8f));
				float sw = FontAssets.MouseText.Value.MeasureString(System.Text.RegularExpressions.Regex.Replace(socketsLine, @"\[c/[0-9A-Fa-f]{6}:([^\]]*)\]", "$1")).X * 0.7f;
				Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, socketsLine, new Vector2(c.X - sw / 2f, c.Y + radius + 32), Color.Gray, 0f, Vector2.Zero, new Vector2(0.7f));

				var top = new Vector2(c.X, r.Y + 26);
				if (ritual && ui.ritualUnbind) {
					// The unbinding: the sigils spin up, then each rune drawn out flies from the vessel to the rim and fades.
					Royal.Glow(sb, new Rectangle((int)c.X - 100, (int)c.Y - 100, 200, 200), Arcane, 0.5f * (1f - Math.Abs(since - 0.7f) / 0.9f));
					if (since > 0.4f) {
						float k = MathHelper.Clamp((since - 0.4f) / 1.0f, 0f, 1f);
						for (int i = 0; i < ui.unbound.Count; i++) {
							float a = -MathHelper.PiOver2 + i * MathHelper.TwoPi / Math.Max(1, ui.unbound.Count) + 0.4f;
							var dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
							Vector2 p = c + dir * radius * 1.1f * k;
							Color col = ui.unbound[i];
							for (int j = 1; j <= 5; j++) {
								Vector2 trail = c + dir * radius * 1.1f * Math.Max(0f, k - j * 0.05f);
								Royal.Glow(sb, new Rectangle((int)trail.X - 10, (int)trail.Y - 10, 20, 20), col, 0.5f * (1f - j / 6f) * (1f - k));
							}
							Royal.Glow(sb, new Rectangle((int)p.X - 22, (int)p.Y - 22, 44, 44), col, 0.9f * (1f - k));
							SkillArt.DrawDisc(sb, p, 7 * (1f - k * 0.5f), col * (1f - k));
						}
						Royal.Text(sb, ui.unbound.Count > 1 ? Loc.T("UNBOUND x{0}", ui.unbound.Count) : Loc.T("UNBOUND"), new Vector2(c.X, c.Y - radius * 0.35f - k * 20), new Color(210, 180, 255) * (1f - k * 0.7f), 0.5f, 0.5f, big: true);
					}
					return;
				}
				if (ritual) {
					// The inscription: every rune glides from its socket into the vessel together, then each seats or shatters.
					if (since < 0.7f) {
						float k = since / 0.7f;
						k = k * k * (3f - 2f * k);
						foreach (var b in ui.batch) {
							Vector2 from = b.socket >= 0 && b.socket < sockets.Length ? sockets[b.socket] : top;
							var p = Vector2.Lerp(from, c, k);
							for (int i = 1; i <= 5; i++) {
								var trail = Vector2.Lerp(from, c, Math.Max(0f, k - i * 0.05f));
								Royal.Glow(sb, new Rectangle((int)trail.X - 10, (int)trail.Y - 10, 20, 20), b.color, 0.5f * (1f - i / 6f));
							}
							Royal.Glow(sb, new Rectangle((int)p.X - 26, (int)p.Y - 26, 52, 52), b.color, 0.9f);
							Royal.DrawItem(sb, b.item, p, 24, Color.White);
						}
					}
					else {
						float k = (since - 0.7f) / 0.9f;
						int won = 0, lost = 0;
						for (int n = 0; n < ui.batch.Count; n++) {
							var b = ui.batch[n];
							if (b.won) {
								won++;
								float ring = radius * (0.2f + 1.2f * k) * (1f - 0.12f * n);
								SkillArt.DrawRing(sb, c, ring, b.color * (1f - k));
								Royal.Glow(sb, new Rectangle((int)c.X - 110, (int)c.Y - 110, 220, 220), b.color, 0.6f * (1f - k));
							}
							else {
								lost++;
								for (int i = 0; i < 14; i++) {
									float a = Hash(i + n * 31, 1) * MathHelper.TwoPi;
									var p = c + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * (k * radius * (0.8f + 0.6f * Hash(i + n * 31, 2))) + new Vector2(0, k * k * 60);
									Royal.Diamond(sb, p, 6 + 4 * Hash(i, 3), new Color(255, 80, 80) * (1f - k));
								}
							}
						}
						string result = lost == 0 ? (won > 1 ? Loc.T("INSCRIBED x{0}", won) : Loc.T("INSCRIBED")) : won == 0 ? (lost > 1 ? Loc.T("SHATTERED x{0}", lost) : Loc.T("SHATTERED")) : Loc.T("{0} INSCRIBED  |  {1} SHATTERED", won, lost);
						Color rc = lost == 0 ? new Color(140, 255, 160) : won == 0 ? new Color(255, 110, 100) : new Color(255, 220, 140);
						Royal.Text(sb, result, new Vector2(c.X, c.Y - radius * 0.35f - k * 20), rc * (1f - k * 0.7f), 0.5f, 0.5f, r.Width - 30, big: true);
					}
					return;
				}

				if (target.Used() >= target.Slots) {
					// Just above the Unbind buttons.
					Royal.Text(sb, Loc.T("Every socket is full. Unbind runes to make room: they're drawn out at random, one Wayshard each."), new Vector2(c.X, r.Bottom - 98), new Color(255, 170, 120), 0.7f, 0.5f, r.Width - 30);
					Royal.Text(sb, Loc.T("Wayshards: {0}", Wayshards()), new Vector2(c.X, r.Bottom - 78), new Color(200, 180, 255), 0.74f, 0.5f);
					return;
				}

				// At the top: what to do. With nothing staged, the chosen rune hovers there in its odds ring.
				if (ui.dragActive)
					Royal.Text(sb, Loc.T("Drop it on a glowing socket"), new Vector2(c.X, top.Y - 8), Aether, 0.8f, 0.5f);
				else if (ui.staged.Count > 0)
					Royal.Text(sb, Loc.T("{0} {^1:rune;runes} staged: click one in its socket to take it back", ui.staged.Count, ui.staged.Count), new Vector2(c.X, top.Y - 8), Mist, 0.72f, 0.5f, r.Width - 30);
				else if (ui.rune != null) {
					RuneChoice rune = ui.rune;
					float hover = (float)Math.Sin(t * 2.4f) * 3f;
					var at = top + new Vector2(0, 14 + hover);
					OddsRing(sb, at, 22f, rune.Chance, 3f);
					Royal.Glow(sb, new Rectangle((int)at.X - 30, (int)at.Y - 30, 60, 60), rune.Color, 0.7f);
					Royal.DrawItem(sb, Main.LocalPlayer.inventory[rune.Slot].type, at, 26, Color.White);
					Royal.Text(sb, $"{rune.Chance}%", new Vector2(at.X - 32, at.Y - 9), new Color(110, 245, 120), 0.8f, 1f);
					Royal.Text(sb, $"{100 - rune.Chance}%", new Vector2(at.X + 32, at.Y - 9), new Color(255, 110, 110), 0.8f, 0f);
					Royal.Text(sb, Loc.T("Drag runes onto the glowing sockets to slot several at once"), new Vector2(c.X, c.Y + radius + 52), Aether * 0.85f, 0.66f, 0.5f, r.Width - 20);
				}
				if (ui.staged.Count > 0) {
					string list = string.Join("   ", ui.staged.Select(s => Loc.T("[c/{0}:{1}] [c/5AF064:{2}%]", s.Rune.Color.Hex3(), s.Rune.Name, s.Rune.Chance)));
					float lw = FontAssets.MouseText.Value.MeasureString(System.Text.RegularExpressions.Regex.Replace(list, @"\[c/[0-9A-Fa-f]{6}:([^\]]*)\]", "$1")).X * 0.66f;
					float ls = lw > r.Width - 20 ? 0.66f * (r.Width - 20) / lw : 0.66f;
					lw = Math.Min(lw, r.Width - 20);
					Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, list, new Vector2(c.X - lw / 2f, c.Y + radius + 52), Color.White, 0f, Vector2.Zero, new Vector2(ls));
				}

				// The rune being dragged follows the cursor.
				if (ui.dragActive && ui.drag != null) {
					Royal.Glow(sb, new Rectangle(Main.mouseX - 30, Main.mouseY - 30, 60, 60), ui.drag.Color, 0.8f);
					Royal.DrawItem(sb, Main.LocalPlayer.inventory[ui.drag.Slot].type, Main.MouseScreen, 26, Color.White);
				}
			}
		}
	}

	/// <summary>The chamber: a night-violet void with stars and drifting arcane motes inside a silver-violet frame.</summary>
	public class ArcaneFrame : UIElement
	{
		public bool Field;

		private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			float t = Main.GlobalTimeWrappedHourly;
			D.Rect(sb, new Rectangle(r.X + 10, r.Y + 14, r.Width, r.Height), Color.Black * 0.55f);
			Royal.VGradient(sb, r, new Color(24, 14, 44), new Color(6, 4, 14), 14);
			for (int i = 0; i < 110; i++) {
				float tw = 0.3f + 0.7f * Math.Abs((float)Math.Sin(t * (0.6f + Hash(i, 1)) + i));
				D.Rect(sb, new Rectangle((int)(r.X + Hash(i, 2) * r.Width), (int)(r.Y + Hash(i, 3) * r.Height), 1, 1), Color.White * (0.5f * tw));
			}
			for (int i = 0; i < 26; i++) {
				float y = r.Bottom - (Hash(i, 4) * r.Height + t * (10 + 14 * Hash(i, 5))) % r.Height;
				float x = r.X + Hash(i, 6) * r.Width + (float)Math.Sin(t * 0.8f + i) * 12;
				Royal.Glow(sb, new Rectangle((int)x - 6, (int)y - 6, 12, 12), i % 2 == 0 ? RuneforgeUI.Arcane : RuneforgeUI.Aether, 0.5f);
			}
			sb.Draw(GenTextures.Vignette, r, Color.Black * 0.5f);
			D.Border(sb, r, RuneforgeUI.Arcane * 0.85f, 2);
			D.Border(sb, new Rectangle(r.X + 5, r.Y + 5, r.Width - 10, r.Height - 10), RuneforgeUI.Aether * 0.25f, 1);
			foreach (Vector2 c in new[] { new Vector2(r.X, r.Y), new Vector2(r.Right, r.Y), new Vector2(r.X, r.Bottom), new Vector2(r.Right, r.Bottom) }) {
				Royal.Diamond(sb, c, 16f, new Color(14, 8, 26));
				Royal.Diamond(sb, c, 11f, RuneforgeUI.Arcane);
				Royal.Diamond(sb, c, 4f, Color.White);
			}
			float pulse = 0.8f + 0.2f * (float)Math.Sin(t * 1.5f);
			Royal.Glow(sb, new Rectangle(r.Center.X - 260, r.Y - 6, 520, 66), RuneforgeUI.Arcane, 0.3f * pulse);
			Royal.Text(sb, Field ? Loc.T("FIELD RUNEFORGE") : Loc.T("THE RUNEFORGE"), new Vector2(r.Center.X, r.Y + 12), new Color(225, 200, 255), 0.66f, 0.5f, r.Width * 0.45f, big: true);
		}
	}

	/// <summary>A dark violet panel with a glowing title, for the vessel and rune lists.</summary>
	public class ArcanePanel : UIElement
	{
		private readonly string titleRaw;
		/// <summary>1.3.5: a title that changes (the Rune Vault reuses the vessel and rune panels).</summary>
		public Func<string> Title;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string title => Title?.Invoke() ?? Loc.T(titleRaw);
		public ArcanePanel(string title) => this.titleRaw = title;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Royal.VGradient(sb, r, new Color(28, 16, 48) * 0.92f, new Color(10, 6, 20) * 0.92f, 8);
			D.Border(sb, r, RuneforgeUI.Arcane * 0.55f, 1);
			Royal.Diamond(sb, new Vector2(r.X + 16, r.Y + 19), 7f, RuneforgeUI.Aether);
			Royal.Text(sb, title, new Vector2(r.X + 28, r.Y + 10), new Color(220, 200, 255), 0.8f);
			D.Rect(sb, new Rectangle(r.X + 12, r.Y + 32, r.Width - 24, 1), RuneforgeUI.Arcane * 0.4f);
		}
	}

	/// <summary>A selectable entry: the item, a coloured name and a line beneath. The chosen one glows. Hover for the tooltip.</summary>
	public class ArcaneTile : UIElement
	{
		private readonly Item item;
		private readonly string name, sub;
		private readonly Color color;
		private readonly Func<bool> selected;

		public ArcaneTile(Item item, string name, string sub, Color color, Func<bool> selected, Action onPick)
		{
			this.item = item;
			this.name = name;
			this.sub = sub;
			this.color = color;
			this.selected = selected;
			Width.Set(0, 1f);
			Height.Set(48, 0);
			OnLeftClick += (_, _) => onPick();
			OnLeftMouseDown += (_, _) => OnPress?.Invoke();
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		/// <summary>Called when the mouse goes down on the tile (starts a drag).</summary>
		public Action OnPress;
		/// <summary>Shows a STAGED tag (a rune waiting in a socket).</summary>
		public Func<bool> Marked;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool sel = selected();
			bool hover = IsMouseHovering;
			if (sel)
				Royal.Glow(sb, new Rectangle(r.X - 14, r.Y - 10, r.Width + 28, r.Height + 20), RuneforgeUI.Arcane, 0.4f);
			Royal.VGradient(sb, r, sel ? new Color(70, 40, 110) : hover ? new Color(44, 28, 70) : new Color(26, 16, 42), new Color(12, 8, 22), 4);
			D.Border(sb, r, sel ? RuneforgeUI.Aether : RuneforgeUI.Arcane * (hover ? 0.7f : 0.35f), sel ? 2 : 1);
			var c = new Vector2(r.X + 24, r.Center.Y);
			SkillArt.DrawDisc(sb, c, 17, Color.Black * 0.5f);
			SkillArt.DrawRing(sb, c, 17, color * 0.7f);
			if (item != null && !item.IsAir)
				ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, c, 1f, 26f, Color.White);
			Royal.Text(sb, name, new Vector2(r.X + 48, r.Y + 6), color, 0.74f, 0f, r.Width - 54);
			if (Marked?.Invoke() == true) {
				var tag = new Rectangle(r.Right - 62, r.Y + 26, 54, 16);
				D.Rect(sb, tag, new Color(40, 90, 110));
				D.Border(sb, tag, RuneforgeUI.Aether, 1);
				Utils.DrawBorderString(sb, Loc.T("STAGED"), new Vector2(tag.Center.X, tag.Y + 2), Color.White, 0.56f, 0.5f);
			}
			// The line under the name shrinks to fit the tile (the merger's recipe and break-down lines run long, more so translated).
			float subScale = 0.64f, room = r.Width - 54 - (Marked?.Invoke() == true ? 60 : 0);
			float subWidth = Terraria.UI.Chat.ChatManager.GetStringSize(FontAssets.MouseText.Value, sub, Vector2.One).X;
			if (subWidth * subScale > room && subWidth > 0)
				subScale = Math.Max(0.42f, room / subWidth);
			Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, sub, new Vector2(r.X + 48, r.Y + 26 + (0.64f - subScale) * 14f), new Color(190, 180, 215), 0f, Vector2.Zero, new Vector2(subScale));
			if (hover && item != null && !item.IsAir) {
				Main.HoverItem = item.Clone();
				Main.hoverItemName = item.Name;
			}
		}
	}

	/// <summary>A glowing arcane button: violet and alive when it can be used, dim when it can't.</summary>
	/// <summary>1.3.4.1: "Wayshards: N" over the small unbind buttons, so a part-filled vessel says what unbinding costs.</summary>
	public class ShardNote : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			int have = RuneforgeUI.Wayshards();
			string label = Loc.T("1 per rune, you have {0}", have);
			float w = Royal.Measure(label, 0.62f).X;
			float x0 = r.Center.X - (14 + 4 + w) / 2f;
			Royal.DrawItem(sb, ModContent.ItemType<Wayshard>(), new Vector2(x0 + 7, r.Center.Y), 14, Color.White);
			Royal.Text(sb, label, new Vector2(x0 + 18, r.Center.Y - Royal.Measure(label, 0.62f).Y * 0.4f), have > 0 ? new Color(200, 180, 255) : new Color(255, 110, 100), 0.62f);
			if (IsMouseHovering)
				Main.hoverItemName = Loc.T("Unbinding draws runes out of the vessel at random: one Wayshard for each rune.");
		}
	}

	public class ArcaneButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.5: a label that changes.</summary>
		public Func<string> Label;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Label?.Invoke() ?? Loc.T(textRaw);
		private readonly Func<bool> enabled;
		private readonly bool main;
		/// <summary>A price shown on the button with a coin (red when you can't afford it).</summary>
		public Func<long> Price;
		/// <summary>1.3.4.1: a Wayshard price shown on the button (red when you carry too few), explained on hover.</summary>
		public Func<int> Shards;

		public ArcaneButton(string text, Action onClick, Func<bool> enabled, bool main)
		{
			this.textRaw = text;
			this.enabled = enabled;
			this.main = main;
			OnLeftClick += (_, _) => {
				if (enabled())
					onClick();
				else
					SoundEngine.PlaySound(SoundID.MenuClose);
			};
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool on = enabled();
			bool hover = IsMouseHovering && on;
			float pulse = 0.75f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f);
			if (on && main)
				Royal.Glow(sb, new Rectangle(r.X - 30, r.Y - 22, r.Width + 60, r.Height + 44), RuneforgeUI.Arcane, (hover ? 0.6f : 0.35f) * pulse);
			Royal.VGradient(sb, r, on ? (hover ? new Color(130, 80, 220) : new Color(90, 50, 170)) : new Color(40, 34, 50), on ? new Color(30, 14, 60) : new Color(18, 14, 24), 6);
			D.Border(sb, r, on ? (hover ? RuneforgeUI.Aether : RuneforgeUI.Arcane) : new Color(70, 64, 84), main ? 2 : 1);
			if (main && on) {
				Royal.Diamond(sb, new Vector2(r.X, r.Center.Y), 9f, RuneforgeUI.Aether);
				Royal.Diamond(sb, new Vector2(r.Right, r.Center.Y), 9f, RuneforgeUI.Aether);
			}
			float scale = main ? 0.95f : 0.72f;
			long price = Price?.Invoke() ?? 0;
			int shards = Shards?.Invoke() ?? 0;
			if (shards > 0) {
				int have = RuneforgeUI.Wayshards();
				string cost = $"x{shards}";
				float iconSize = main ? 20f : 14f;
				float cs = main ? 0.8f : 0.66f;
				// Shrink label and price together if a long (translated) label wouldn't fit the button.
				float full = Royal.Measure(text, scale).X + 8 + iconSize + 2 + Royal.Measure(cost, cs).X;
				float fit = Math.Min(1f, (r.Width - 12) / Math.Max(1f, full));
				scale *= fit;
				cs *= fit;
				iconSize *= fit;
				float tw = Royal.Measure(text, scale).X;
				float cw = Royal.Measure(cost, cs).X;
				float x0 = r.Center.X - (tw + 8 + iconSize + 2 + cw) / 2f;
				Royal.Text(sb, text, new Vector2(x0, r.Center.Y - Royal.Measure(text, scale).Y * 0.4f), on ? Color.White : new Color(140, 135, 150), scale);
				Royal.DrawItem(sb, ModContent.ItemType<Wayshard>(), new Vector2(x0 + tw + 8 + iconSize / 2f, r.Center.Y), iconSize, Color.White);
				Royal.Text(sb, cost, new Vector2(x0 + tw + 8 + iconSize + 2, r.Center.Y - Royal.Measure(cost, cs).Y * 0.4f), have >= shards ? new Color(200, 180, 255) : new Color(255, 110, 100), cs);
				if (IsMouseHovering)
					Main.hoverItemName = Loc.T("Unbinding draws {0} {^0:rune;runes} out at random and takes {0} {^0:Wayshard;Wayshards}. You have {1}.", shards, have);
			}
			else if (price > 0) {
				string cost = Coins.FormatPlain(price);
				float cw = Royal.Measure(cost, 0.8f).X;
				float tw = Royal.Measure(text, scale).X;
				float x0 = r.Center.X - (tw + 14 + 18 + cw) / 2f;
				Royal.Text(sb, text, new Vector2(x0, r.Center.Y - Royal.Measure(text, scale).Y * 0.4f), on ? Color.White : new Color(140, 135, 150), scale);
				bool afford = Main.LocalPlayer.CanAfford(price);
				Royal.DrawItem(sb, ItemID.GoldCoin, new Vector2(x0 + tw + 14 + 8, r.Center.Y), 16, Color.White);
				Royal.Text(sb, cost, new Vector2(x0 + tw + 14 + 18, r.Center.Y - Royal.Measure(cost, 0.8f).Y * 0.4f), afford ? new Color(255, 215, 90) : new Color(255, 110, 100), 0.8f);
			}
			else
				Royal.Text(sb, text, new Vector2(r.Center.X, r.Center.Y - Royal.Measure(text, scale).Y * 0.4f), on ? Color.White : new Color(140, 135, 150), scale, 0.5f, r.Width - 16);
		}
	}
}
