using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace Terralayer.UI
{
	/// <summary>
	/// 1.4, Trials: the Armoury's Relics mode (set a weapon rune or a Sigil into a Trinket) and Capstone mode (forge a
	/// stage-5 weapon at +10 into its class's Legendary capstone; the secret Zenith from three swords and a Meowmere).
	/// </summary>
	public partial class SmithUI
	{
		public static RelicKind RelicPick = RelicKind.RuneCharm;
		/// <summary>The rune or Sigil (an inventory slot) going into the relic.</summary>
		public static int IngredientPick = -1;
		/// <summary>Capstone mode: the Zenith, picked in place of a weapon.</summary>
		public const int ZenithCode = -2;

		private static readonly RelicKind[] Crafted = { RelicKind.RuneCharm, RelicKind.ConductorBaton, RelicKind.HuntersMark, RelicKind.CrackedHourglass };

		private static int TrinketType => ModContent.ItemType<RelicTrinket>();

		private void BuildTrialsMode()
		{
			bool relics = Mode == ArmouryMode.Relics;
			UIList list = SideList(relics ? Loc.T("RELICS") : Loc.T("STAGE-5 WEAPONS"), 300);
			var scene = new ArmouryScene();
			scene.Left.Set(310, 0);
			scene.Width.Set(-310, 1f);
			scene.Height.Set(0, 1f);
			page.Append(scene);
			AppendModeChips(scene);
			if (relics)
				BuildRelics(list, scene);
			else
				BuildCapstone(list, scene);
		}

		// ------------------------------------------------------------------ relics

		private static List<int> Ingredients(RelicKind k) => InventoryCodes().Where(i => RelicDefs.Accepts(k, Me.inventory[i])).ToList();

		private void BuildRelics(UIList list, UIElement scene)
		{
			foreach (RelicKind k in Crafted) {
				RelicKind kind = k;
				list.Add(new PickTile(RelicDefs.Create(kind), () => RelicPick == kind, () => {
					RelicPick = kind;
					IngredientPick = -1;
					SelectedAt = DateTime.UtcNow;
					SoundEngine.PlaySound(SoundID.MenuTick);
					needsRebuild = true;
				}, () => Loc.T("Trinket + {0}", RelicDefs.Needs(kind))));
			}
			list.Add(Note(Loc.T("The Ashen Heart and the Prism Lens can't be made: they lie in the Cinder Keep and Prism Spire guardians' hoards.")));

			List<int> owned = Ingredients(RelicPick);
			if (!owned.Contains(IngredientPick))
				IngredientPick = owned.Count > 0 ? owned[0] : -1;
			var row = new IconRow(RelicPick == RelicKind.RuneCharm ? Loc.T("Weapon rune") : Loc.T("Sigil"), owned.Select(i => Me.inventory[i]).ToList(),
				k => owned[k] == IngredientPick, k => {
					IngredientPick = owned[k];
					SoundEngine.PlaySound(SoundID.MenuTick);
				}, Loc.T("Nothing in your pack fits: it needs {0}.", RelicDefs.Needs(RelicPick)));
			row.Width.Set(-40, 1f);
			row.Left.Set(20, 0);
			row.Height.Set(62, 0);
			row.Top.Set(-128, 1f);
			scene.Append(row);

			var go = new ForgeButton(Loc.T("SET RELIC"), SetRelic, CanSetRelic) { Sub = RelicSub };
			go.Width.Set(340, 0);
			go.Height.Set(48, 0);
			go.Left.Set(-170, 0.5f);
			go.Top.Set(-54, 1f);
			scene.Append(go);
		}

		private static bool CanSetRelic()
		{
			var (tier, count, gold) = RelicDefs.Cost(RelicPick);
			return At(IngredientPick) is Item ing && RelicDefs.Accepts(RelicPick, ing) && ForgeDefs.Count(Me, TrinketType) >= 1
				&& ForgeDefs.Count(Me, ForgeDefs.MaterialType(tier)) >= count && Me.CanAfford(gold);
		}

		private static string RelicSub()
		{
			var (tier, count, gold) = RelicDefs.Cost(RelicPick);
			int mat = ForgeDefs.MaterialType(tier), have = ForgeDefs.Count(Me, mat), trinkets = ForgeDefs.Count(Me, TrinketType);
			return $"[i:{TrinketType}] [c/{(trinkets >= 1 ? "E6D2B4" : "FF7A6E")}:1 ({trinkets})]  [i:{mat}] [c/{(have >= count ? "E6D2B4" : "FF7A6E")}:{count} ({have})]  [c/{(Me.CanAfford(gold) ? "FFD75A" : "FF7A6E")}:{Coins.FormatPlain(gold)}]";
		}

		private void SetRelic()
		{
			if (!CanSetRelic())
				return;
			var (tier, count, gold) = RelicDefs.Cost(RelicPick);
			if (!Me.BuyItem(gold))
				return;
			Item ingredient = At(IngredientPick);
			Item made = RelicDefs.Create(RelicPick, ingredient);
			ForgeDefs.Take(Me, TrinketType, 1);
			ForgeDefs.Take(Me, ForgeDefs.MaterialType(tier), count);
			// The rune or Sigil (never stacked) becomes the relic, in its slot.
			Me.inventory[IngredientPick] = made;
			SyncCode(IngredientPick);
			IngredientPick = -1;
			StruckAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item37);
			SoundEngine.PlaySound(SoundID.Item29);
			CombatText.NewText(Me.Hitbox, new Color(255, 175, 40), Loc.T("Relic made: {0}!", made.Name), true);
			needsRebuild = true;
		}

		// ------------------------------------------------------------------ capstones

		private static List<int> CapstoneWeapons() => InventoryCodes().Where(i => Capstones.CapstoneFor(Me.inventory[i].type) > 0 && RefinedWeapon.Of(Me.inventory[i]) != null).ToList();

		private void BuildCapstone(UIList list, UIElement scene)
		{
			List<int> weapons = CapstoneWeapons();
			bool zenith = Capstones.ZenithSlots(Me) != null;
			if (!weapons.Contains(PiecePick) && !(zenith && PiecePick == ZenithCode))
				PiecePick = weapons.Count > 0 ? weapons[0] : zenith ? ZenithCode : -1;
			foreach (int code in weapons) {
				int c = code;
				list.Add(new PickTile(At(c), () => PiecePick == c, () => {
					PiecePick = c;
					SelectedAt = DateTime.UtcNow;
					SoundEngine.PlaySound(SoundID.Item52 with { Volume = 0.5f });
					needsRebuild = true;
				}, () => Capstones.Ready(At(c), out string why) ? Loc.T("-> {0}", Lang.GetItemNameValue(Capstones.CapstoneFor(At(c).type))) : why));
			}
			// The secret: shown only once all four weapons are carried.
			if (zenith)
				list.Add(new PickTile(new Item(Capstones.Zenith), () => PiecePick == ZenithCode, () => {
					PiecePick = ZenithCode;
					SoundEngine.PlaySound(SoundID.Item29);
					needsRebuild = true;
				}, () => Loc.T("True Excalibur, Terra Blade and the Horseman's Blade at +10, and a Meowmere")));
			if (weapons.Count == 0 && !zenith)
				list.Add(Note(Loc.T("You carry no stage-5 weapon of a class with a capstone. Evolve a weapon to its line's last stage and refine it to +10.")));

			if (PiecePick >= 0 && At(PiecePick) is Item weapon) {
				List<int> owned = InventoryCodes().Where(i => Capstones.SigilFits(weapon, Me.inventory[i])).ToList();
				if (!owned.Contains(SigilPick))
					SigilPick = owned.Count > 0 ? owned[0] : -1;
				var row = new IconRow(Loc.T("Legendary {0} Sigil", SigilDefs.Name(Capstones.SigilFor(weapon))), owned.Select(i => Me.inventory[i]).ToList(), k => owned[k] == SigilPick, k => {
					SigilPick = owned[k];
					SoundEngine.PlaySound(SoundID.MenuTick);
				}, Loc.T("No Legendary {0} Sigil in your pack. Merge Epic ones at the Runeforge, or find one in the Sunken Temple guardian's hoard.", SigilDefs.Name(Capstones.SigilFor(weapon))));
				row.Width.Set(-40, 1f);
				row.Left.Set(20, 0);
				row.Height.Set(62, 0);
				row.Top.Set(-128, 1f);
				scene.Append(row);
			}

			var go = new ForgeButton(PiecePick == ZenithCode ? Loc.T("FORGE THE ZENITH") : Loc.T("FORGE CAPSTONE"), ForgeCapstone, CanForgeCapstone) { Sub = CapstoneSub };
			go.Width.Set(420, 0);
			go.Height.Set(48, 0);
			go.Left.Set(-210, 0.5f);
			go.Top.Set(-54, 1f);
			scene.Append(go);
		}

		private static bool CanForgeCapstone()
		{
			if (PiecePick == ZenithCode)
				return Capstones.ZenithSlots(Me) != null;
			return At(PiecePick) is Item w && Capstones.Ready(w, out _) && Capstones.SigilFits(w, At(SigilPick)) && Capstones.HasMaterials(Me) && Me.CanAfford(Capstones.Gold);
		}

		private static string CapstoneSub()
		{
			if (PiecePick == ZenithCode)
				return Loc.T("[c/E6D2B4:the four weapons become one]");
			var parts = new List<string>();
			for (int t = 1; t <= ForgeDefs.Tiers; t++) {
				int mat = ForgeDefs.MaterialType(t), have = ForgeDefs.Count(Me, mat);
				parts.Add($"[i:{mat}][c/{(have >= Capstones.MaterialsEach ? "E6D2B4" : "FF7A6E")}:{have}]");
			}
			parts.Add($"[c/{(Me.CanAfford(Capstones.Gold) ? "FFD75A" : "FF7A6E")}:{Coins.FormatPlain(Capstones.Gold)}]");
			return string.Join(" ", parts);
		}

		private void ForgeCapstone()
		{
			if (!CanForgeCapstone())
				return;
			Item made;
			int slot;
			if (PiecePick == ZenithCode) {
				int[] slots = Capstones.ZenithSlots(Me);
				// The Meowmere's runes, mastery and Signature carry over; the three swords are used up.
				slot = slots[3];
				made = Capstones.Forge(At(slot), Capstones.Zenith);
				for (int i = 0; i < 3; i++) {
					Me.inventory[slots[i]].TurnToAir(fullReset: true);
					SyncCode(slots[i]);
				}
			}
			else {
				slot = PiecePick;
				if (!Me.BuyItem(Capstones.Gold))
					return;
				Capstones.TakeMaterials(Me);
				Item sigil = At(SigilPick);
				if (--sigil.stack <= 0)
					sigil.TurnToAir(fullReset: true);
				SyncCode(SigilPick);
				made = Capstones.Forge(At(slot), Capstones.CapstoneFor(At(slot).type));
			}
			Me.inventory[slot] = made;
			SyncCode(slot);
			PiecePick = slot;
			StruckAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item37);
			SoundEngine.PlaySound(SoundID.Roar with { Volume = 0.5f, Pitch = 0.4f });
			Main.NewText(Loc.T("{0} forges the Legendary {1}!", Me.name, made.Name), new Color(255, 175, 40));
			needsRebuild = true;
		}

		// ------------------------------------------------------------------ the scene

		public static void DrawTrialsScene(SpriteBatch sb, Rectangle r, Rectangle stand)
		{
			Vector2 c = stand.Center.ToVector2();
			float tx = r.Center.X;
			float y = stand.Bottom + 8;
			float bob = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2f) * 2f;
			if (Mode == ArmouryMode.Relics) {
				Item preview = RelicDefs.Create(RelicPick, At(IngredientPick));
				Royal.DrawItem(sb, TrinketType, c + new Vector2(-55, bob), 48, Color.White);
				Royal.Text(sb, "->", new Vector2(c.X, c.Y - 12), Royal.Gold, 0.9f, 0.5f);
				Royal.Glow(sb, new Rectangle((int)c.X + 10, (int)c.Y - 55, 110, 110), new Color(255, 175, 40), 0.4f);
				Royal.DrawItem(sb, preview.type, c + new Vector2(55, bob), 58, Color.White);
				Royal.Text(sb, preview.Name, new Vector2(tx, r.Y + 44), new Color(255, 200, 120), 0.92f, 0.5f, r.Width - 30);
				Royal.Text(sb, RelicDefs.Effect(RelicPick), new Vector2(tx, y), new Color(255, 225, 180), 0.72f, 0.5f, r.Width - 30);
				y += 20;
				if (RelicPick == RelicKind.RuneCharm && At(IngredientPick)?.ModItem is RuneItem rune)
					Royal.Text(sb, Loc.T("Lends a {0} {1} Rune at half potency. The rune is set for good.", RarityDefs.Name(rune.Rarity), RuneDefs.Get(rune.Kind).Name), new Vector2(tx, y), RuneDefs.Get(rune.Kind).Color, 0.68f, 0.5f, r.Width - 30);
				else
					Royal.Text(sb, Loc.T("The Trinket and what you set in it are used up."), new Vector2(tx, y), new Color(190, 180, 170), 0.66f, 0.5f, r.Width - 30);
				return;
			}

			if (PiecePick == ZenithCode) {
				Royal.Glow(sb, new Rectangle((int)c.X - 80, (int)c.Y - 80, 160, 160), new Color(120, 255, 200), 0.5f);
				Royal.DrawItem(sb, Capstones.Zenith, c + new Vector2(0, bob), 70, Color.White);
				Royal.Text(sb, Lang.GetItemNameValue(Capstones.Zenith), new Vector2(tx, r.Y + 44), new Color(160, 255, 220), 0.96f, 0.5f, r.Width - 30);
				Royal.Text(sb, Loc.T("Every blade you carried this far, made one. The Meowmere's runes and Signature carry over."), new Vector2(tx, y), new Color(210, 240, 230), 0.7f, 0.5f, r.Width - 30);
				return;
			}
			Item item = At(PiecePick);
			if (item == null || item.IsAir) {
				Royal.Text(sb, Loc.T("Choose a weapon from the list."), new Vector2(tx, c.Y - 10), new Color(220, 200, 180), 0.86f, 0.5f);
				return;
			}
			int cap = Capstones.CapstoneFor(item.type);
			Royal.DrawItem(sb, item.type, c + new Vector2(-55, bob), 54, Color.White);
			Royal.Text(sb, "->", new Vector2(c.X, c.Y - 12), Royal.Gold, 0.9f, 0.5f);
			Royal.Glow(sb, new Rectangle((int)c.X + 10, (int)c.Y - 55, 110, 110), new Color(255, 175, 40), 0.5f);
			if (cap > 0)
				Royal.DrawItem(sb, cap, c + new Vector2(55, bob), 58, Color.White);
			Royal.Text(sb, cap > 0 ? Loc.T("Legendary {0}", Lang.GetItemNameValue(cap)) : item.Name, new Vector2(tx, r.Y + 44), RarityDefs.Color(Rarity.Legendary), 0.92f, 0.5f, r.Width - 30);
			string ready = Capstones.Ready(item, out string why) ? Loc.T("Ready.") : Loc.T("Not yet: {0}.", why);
			Royal.Text(sb, ready + " " + Loc.T("Runes and mastery carry over, refinement resets to +0, and it gains a Signature socket for a unique rune."),
				new Vector2(tx, y), new Color(220, 210, 190), 0.68f, 0.5f, r.Width - 30);
			y += 36;
			Royal.Text(sb, Loc.T("Needs a Legendary {0} Sigil, {1} of each floor's material and {2}.", SigilDefs.Name(Capstones.SigilFor(item)), Capstones.MaterialsEach, Coins.FormatPlain(Capstones.Gold)),
				new Vector2(tx, y), new Color(190, 180, 170), 0.66f, 0.5f, r.Width - 30);
		}
	}
}
