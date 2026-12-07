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
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using D = Terralayer.UI.Draw;

namespace Terralayer.UI
{
	/// <summary>
	/// 1.3.6, The Forge: the Smith's Armoury (craft a piece from an Armour Base, a Sigil and a look; salvage a found
	/// piece back into its Base; re-attune or restyle a crafted piece), the EVOLVE button at the forge, and the Tinker's
	/// Bench's Sigil mode (choose an accessory's modifier family).
	/// </summary>
	public partial class SmithUI
	{
		/// <summary>1.4 adds Relics (set a rune or Sigil into a Trinket) and Capstone (forge a Legendary capstone).</summary>
		public enum ArmouryMode { Craft, Salvage, Reattune, Relics, Capstone }

		public static ArmouryMode Mode;
		/// <summary>The chosen piece: an inventory slot, or 100 + an equipment slot (armour 0-2, accessories 3-9).</summary>
		public static int PiecePick = -1;
		public static int SigilPick = -1;
		/// <summary>The chosen look's item type; 0 is the weight's default look.</summary>
		public static int LookPick;
		public static int AccPick = -1;
		private bool attuneMode;

		public const int AttuneShards = 3;
		public static readonly long AttuneGold = 3 * Coins.Gold;

		/// <summary>The item a pick code points at (null if none).</summary>
		public static Item At(int code)
		{
			if (code < 0)
				return null;
			if (code >= 100)
				return code - 100 < Me.armor.Length ? Me.armor[code - 100] : null;
			return code < Main.InventorySlotsTotal ? Me.inventory[code] : null;
		}

		/// <summary>Sends an equipment slot to the others after its item's data changed in place.</summary>
		private static void SyncCode(int code)
		{
			if (Main.netMode != NetmodeID.MultiplayerClient || code < 0)
				return;
			int slot = code >= 100 ? PlayerItemSlotID.Armor0 + (code - 100) : PlayerItemSlotID.Inventory0 + code;
			NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, Me.whoAmI, slot);
		}

		private static string MaterialsText()
		{
			var parts = new List<string>();
			for (int t = 1; t <= ForgeDefs.Tiers; t++)
				parts.Add($"[i:{ForgeDefs.MaterialType(t)}] {ForgeDefs.Count(Me, ForgeDefs.MaterialType(t))}");
			return string.Join("   ", parts);
		}

		private static IEnumerable<int> InventoryCodes() => Enumerable.Range(0, Main.InventorySlotsTotal);

		private static List<int> SigilSlots(bool tide) => InventoryCodes()
			.Where(i => Me.inventory[i].ModItem is SigilItem s && (tide || s.Kind != SigilKind.Tide)).ToList();

		private static SigilItem SigilAt(int code) => At(code)?.ModItem as SigilItem;

		/// <summary>The Sigil chosen in the current scene (null if none).</summary>
		public static SigilItem SigilPickItem() => SigilAt(SigilPick);

		// ------------------------------------------------------------------ the armoury

		private List<int> ArmouryPieces() => Mode switch {
			ArmouryMode.Craft => InventoryCodes().Where(i => Me.inventory[i].ModItem is ArmourBase).ToList(),
			ArmouryMode.Salvage => InventoryCodes().Where(i => RunedArmor.Of(Me.inventory[i]) is RunedArmor r && r.Found(Me.inventory[i])).ToList(),
			_ => Enumerable.Range(100, 3).Concat(InventoryCodes()).Where(c => RunedArmor.IsCrafted(At(c))).ToList(),
		};

		private static ArmourSlot? SlotOfPick()
		{
			Item item = At(PiecePick);
			if (item?.ModItem is ArmourBase b)
				return b.Slot;
			return item != null && !item.IsAir && RunedArmor.IsArmor(item) ? RunedArmor.SlotOf(item) : null;
		}

		private void BuildArmoury()
		{
			if (Mode >= ArmouryMode.Relics) {
				BuildTrialsMode();
				return;
			}
			string title = Mode switch {
				ArmouryMode.Craft => Loc.T("ARMOUR BASES"),
				ArmouryMode.Salvage => Loc.T("FOUND ARMOUR"),
				_ => Loc.T("CRAFTED ARMOUR")
			};
			UIList list = SideList(title, 300);
			List<int> pieces = ArmouryPieces();
			if (!pieces.Contains(PiecePick)) {
				PiecePick = pieces.Count > 0 ? pieces[0] : -1;
				LookPick = 0;
				SelectedAt = DateTime.UtcNow;
			}
			foreach (int code in pieces) {
				int c = code;
				Item item = At(c);
				list.Add(new PickTile(item, () => PiecePick == c, () => {
					PiecePick = c;
					LookPick = RunedArmor.Of(At(c)) is RunedArmor r && r.Look > 0 ? r.Look : 0;
					SelectedAt = DateTime.UtcNow;
					SoundEngine.PlaySound(SoundID.Item52 with { Volume = 0.5f });
					needsRebuild = true;
				}, () => PieceStatus(c)));
			}
			if (pieces.Count == 0)
				list.Add(Note(Mode switch {
					ArmouryMode.Craft => Loc.T("You carry no Armour Bases. They come from chests, guardians and salvaging found armour."),
					ArmouryMode.Salvage => Loc.T("You carry no found armour (armour from the Depths with a tier)."),
					_ => Loc.T("You have no crafted armour, worn or carried.")
				}));

			var scene = new ArmouryScene();
			scene.Left.Set(310, 0);
			scene.Width.Set(-310, 1f);
			scene.Height.Set(0, 1f);
			page.Append(scene);

			AppendModeChips(scene);

			ArmourSlot? slot = SlotOfPick();
			bool sigils = Mode != ArmouryMode.Salvage;
			bool looks = Mode != ArmouryMode.Salvage && slot != null;
			if (sigils) {
				List<int> owned = SigilSlots(tide: true);
				if (!owned.Contains(SigilPick))
					SigilPick = owned.Count > 0 ? owned[0] : -1;
				var row = new IconRow(Loc.T("Sigil"), owned.Select(i => Me.inventory[i]).ToList(), k => owned[k] == SigilPick, k => {
					SigilPick = owned[k];
					SoundEngine.PlaySound(SoundID.MenuTick);
				}, Loc.T("No Sigils in your pack."));
				row.Width.Set(-40, 1f);
				row.Left.Set(20, 0);
				row.Height.Set(62, 0);
				row.Top.Set(-196, 1f);
				scene.Append(row);
			}
			if (looks) {
				var me = Me.GetModPlayer<ArmourSets>();
				var types = new List<int> { 0 };
				types.AddRange(me.LooksFor(slot.Value));
				if (!types.Contains(LookPick))
					LookPick = 0;
				int fallback = CraftedArmour.TypeFor(slot.Value, WeightOfPick());
				var icons = types.Select(t => t == 0 ? new Item(new Item(fallback).ModItem is CraftedArmour ca ? ca.DefaultLook : fallback) : new Item(t)).ToList();
				var row = new IconRow(Loc.T("Look ({0} unlocked)", types.Count - 1), icons, k => types[k] == LookPick, k => {
					LookPick = types[k];
					SoundEngine.PlaySound(SoundID.MenuTick);
				}, "");
				row.Width.Set(-40, 1f);
				row.Left.Set(20, 0);
				row.Height.Set(62, 0);
				row.Top.Set(-128, 1f);
				scene.Append(row);
			}

			if (Mode == ArmouryMode.Reattune) {
				var attune = new ForgeButton(Loc.T("RE-ATTUNE"), Reattune, () => CanReattune()) {
					Sub = () => {
						int have = RuneforgeUI.Wayshards();
						return Loc.T("[c/{0}:{1} Wayshard (you hold {2})]", have >= ForgeDefs.ReattuneWayshards ? "9BE8FF" : "FF7A6E", ForgeDefs.ReattuneWayshards, have);
					},
				};
				attune.Width.Set(250, 0);
				attune.Height.Set(48, 0);
				attune.Left.Set(-256, 0.5f);
				attune.Top.Set(-54, 1f);
				scene.Append(attune);
				var restyle = new ForgeButton(Loc.T("RESTYLE"), Restyle, () => CanRestyle()) { Sub = () => Loc.T("[c/B4F0B4:free]") };
				restyle.Width.Set(250, 0);
				restyle.Height.Set(48, 0);
				restyle.Left.Set(6, 0.5f);
				restyle.Top.Set(-54, 1f);
				scene.Append(restyle);
			}
			else {
				bool craft = Mode == ArmouryMode.Craft;
				var go = new ForgeButton(craft ? Loc.T("CRAFT") : Loc.T("SALVAGE"), craft ? Craft : Salvage, () => craft ? CanCraft(out _, out _, out _) : CanSalvage()) {
					Sub = () => craft ? CraftSub() : SalvageSub(),
				};
				go.Width.Set(320, 0);
				go.Height.Set(48, 0);
				go.Left.Set(-160, 0.5f);
				go.Top.Set(-54, 1f);
				scene.Append(go);
			}
		}

		/// <summary>The Armoury's services, as chips across the top of the scene.</summary>
		private void AppendModeChips(UIElement scene)
		{
			string[] modes = { Loc.T("Craft"), Loc.T("Salvage"), Loc.T("Re-attune"), Loc.T("Relics"), Loc.T("Capstone") };
			for (int i = 0; i < modes.Length; i++) {
				var m = (ArmouryMode)i;
				var chip = new ModeChip(modes[i], () => Mode == m, () => {
					Mode = m;
					PiecePick = -1;
					SigilPick = -1;
					needsRebuild = true;
				});
				chip.Width.Set(100, 0);
				chip.Height.Set(28, 0);
				chip.Left.Set(-258 + i * 104, 0.5f);
				chip.Top.Set(8, 0);
				scene.Append(chip);
			}
		}

		private static ArmourWeight WeightOfPick()
		{
			Item item = At(PiecePick);
			if (item?.ModItem is ArmourBase b)
				return b.Weight;
			return RunedArmor.Of(item)?.Weight ?? ArmourWeight.Medium;
		}

		private static string PieceStatus(int code)
		{
			Item item = At(code);
			if (item?.ModItem is ArmourBase b)
				return Loc.T("Tier {0} {1} {2}", b.Tier, WeightDefs.Name(b.Weight), ForgeDefs.SlotName(b.Slot));
			var r = RunedArmor.Of(item);
			if (r == null)
				return "";
			string where = code >= 100 ? Loc.T(" (worn)") : "";
			string sigil = r.Attuned ? $"{RarityDefs.Name(r.SigilRarity)} {SigilDefs.Name(r.Sigil)}" : Loc.T("unattuned");
			return Loc.T("Tier {0} {1}, {2}", r.Tier, WeightDefs.Name(r.Weight), sigil) + where;
		}

		// Crafting: the Base becomes a crafted piece of its slot, tier and weight, with the Sigil's class and the chosen look.
		private static bool CanCraft(out int materialType, out int materials, out long gold)
		{
			materialType = 0;
			materials = 0;
			gold = 0;
			if (At(PiecePick)?.ModItem is not ArmourBase b || SigilAt(SigilPick) == null)
				return false;
			materialType = ForgeDefs.MaterialType(b.Tier);
			materials = ForgeDefs.CraftMaterials(b.Tier, b.Slot);
			gold = ForgeDefs.CraftGold(b.Tier, b.Slot);
			return ForgeDefs.Count(Me, materialType) >= materials && Me.CanAfford(gold);
		}

		private static string CraftSub()
		{
			if (At(PiecePick)?.ModItem is not ArmourBase b)
				return null;
			int mat = ForgeDefs.MaterialType(b.Tier), n = ForgeDefs.CraftMaterials(b.Tier, b.Slot), have = ForgeDefs.Count(Me, mat);
			long gold = ForgeDefs.CraftGold(b.Tier, b.Slot);
			return $"[i:{mat}] [c/{(have >= n ? "E6D2B4" : "FF7A6E")}:{n} ({have})]   [c/{(Me.CanAfford(gold) ? "FFD75A" : "FF7A6E")}:{Coins.FormatPlain(gold)}]";
		}

		private void Craft()
		{
			if (!CanCraft(out int mat, out int n, out long gold) || At(PiecePick)?.ModItem is not ArmourBase b || SigilAt(SigilPick) is not SigilItem s)
				return;
			if (!Me.BuyItem(gold))
				return;
			ForgeDefs.Take(Me, mat, n);
			SigilKind kind = s.Kind;
			Rarity rarity = s.Rarity;
			Item sigil = At(SigilPick);
			if (--sigil.stack <= 0)
				sigil.TurnToAir(fullReset: true);
			Item made = CraftedArmour.Create(b.Slot, b.Weight, b.Tier, kind, rarity, LookPick);
			made.favorited = At(PiecePick).favorited;
			Me.inventory[PiecePick] = made;
			SyncCode(PiecePick);
			StruckAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item37);
			SoundEngine.PlaySound(SoundID.Item52);
			CombatText.NewText(Me.Hitbox, RarityDefs.Color(rarity), Loc.T("Forged: {0}!", made.Name), true);
			needsRebuild = true;
		}

		// Salvage: a found piece gives back its Base and some of its tier's material, its runes, and its look.
		private static bool CanSalvage() => At(PiecePick) is Item item && RunedArmor.Of(item) is RunedArmor r && r.Found(item) && PiecePick < 100;

		private static string SalvageSub()
		{
			if (!CanSalvage())
				return null;
			var r = RunedArmor.Of(At(PiecePick));
			return Loc.T("[c/E6D2B4:gives a Tier {0} Base]   [i:{1}] [c/E6D2B4:{2}]", r.Tier, ForgeDefs.MaterialType(r.Tier), ForgeDefs.SalvageMaterials(r.Tier));
		}

		private void Salvage()
		{
			if (!CanSalvage())
				return;
			Item item = At(PiecePick);
			var r = RunedArmor.Of(item);
			ArmourSlot slot = RunedArmor.SlotOf(item);
			Item b = ArmourBase.Create(slot, r.Tier, r.Weight == ArmourWeight.None ? ArmourWeight.Medium : r.Weight);
			var source = Me.GetSource_GiftOrReward();
			foreach (ArmorSocket rune in r.Runes)
				Me.QuickSpawnItem(source, ArmorRuneItem.Create(rune.Type, rune.Rarity));
			Me.QuickSpawnItem(source, FloorMaterial.Create(r.Tier, ForgeDefs.SalvageMaterials(r.Tier)));
			bool fresh = Me.GetModPlayer<ArmourSets>().Unlock(item);
			string name = item.Name;
			Me.inventory[PiecePick] = b;
			SyncCode(PiecePick);
			StruckAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item37);
			CombatText.NewText(Me.Hitbox, new Color(230, 210, 180), Loc.T("Salvaged {0}", name), true);
			if (fresh)
				Main.NewText(Loc.T("New look in your Wardrobe: {0}", name), new Color(220, 200, 255));
			needsRebuild = true;
		}

		// Re-attune: a Wayshard swaps a crafted piece's Sigil (the old one is lost). Restyle: change its look, free.
		private static bool CanReattune() => RunedArmor.IsCrafted(At(PiecePick)) && SigilAt(SigilPick) != null && RuneforgeUI.Wayshards() >= ForgeDefs.ReattuneWayshards;

		private void Reattune()
		{
			if (!CanReattune() || SigilAt(SigilPick) is not SigilItem s)
				return;
			var r = RunedArmor.Of(At(PiecePick));
			r.Attuned = true;
			r.Sigil = s.Kind;
			r.SigilRarity = s.Rarity;
			At(PiecePick).rare = RarityDefs.Vanilla(s.Rarity);
			Item sigil = At(SigilPick);
			if (--sigil.stack <= 0)
				sigil.TurnToAir(fullReset: true);
			ForgeDefs.Take(Me, ModContent.ItemType<Wayshard>(), ForgeDefs.ReattuneWayshards);
			SyncCode(PiecePick);
			StruckAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item29);
			CombatText.NewText(Me.Hitbox, SigilDefs.Color(r.Sigil), Loc.T("Attuned to {0}", SigilDefs.Name(r.Sigil)), true);
			needsRebuild = true;
		}

		private static bool CanRestyle() => RunedArmor.Of(At(PiecePick)) is RunedArmor r && RunedArmor.IsCrafted(At(PiecePick)) && r.Look != LookPick;

		private void Restyle()
		{
			if (!CanRestyle())
				return;
			RunedArmor.Of(At(PiecePick)).Look = LookPick;
			SyncCode(PiecePick);
			SoundEngine.PlaySound(SoundID.Item52);
			needsRebuild = true;
		}

		// ------------------------------------------------------------------ evolving at the forge

		private static bool CanEvolve(out string why)
		{
			why = null;
			if (SelectedWeapon < 0)
				return false;
			return Me.GetModPlayer<LegacyPlayer>().CanPaySmithyEvolve(SelectedWeapon);
		}

		private static void StartEvolve()
		{
			if (SelectedWeapon < 0 || !Me.GetModPlayer<LegacyPlayer>().OfferSmithyEvolution(SelectedWeapon))
				return;
			SoundEngine.PlaySound(SoundID.Item29);
			ModContent.GetInstance<UISystem>().CloseAll();
		}

		private static string EvolveSub()
		{
			if (SelectedWeapon < 0 || Me.inventory[SelectedWeapon] is not Item item || RefinedWeapon.Of(item) is not RefinedWeapon r)
				return null;
			if (Loot.EvolutionOf(item.type) <= 0)
				return Loc.T("[c/8C8C96:last of its line]");
			if (r.Spare)
				return Loc.T("[c/8C8C96:spares can't evolve]");
			if (!r.SmithyReady(item))
				return Loc.T("[c/8C8C96:needs refinement +{0}]", RefinedWeapon.SmithyEvolveLevel - 1);
			if (Me.GetModPlayer<LegacyPlayer>().SmithyEvolveCost(SelectedWeapon) is not var (mat, n, shards, gold))
				return null;
			int haveMat = ForgeDefs.Count(Me, mat), haveShards = ShardCount();
			return $"[i:{mat}] [c/{(haveMat >= n ? "E6D2B4" : "FF7A6E")}:{n} ({haveMat})]  [c/{(haveShards >= shards ? "E6B4FF" : "FF7A6E")}:{Loc.T("{0} shards", shards)}]  [c/{(Me.CanAfford(gold) ? "FFD75A" : "FF7A6E")}:{Coins.FormatPlain(gold)}]";
		}

		// ------------------------------------------------------------------ the tinker's bench, with a Sigil

		private void AppendAttuneToggle(UIElement scene)
		{
			var chip = new ModeChip(attuneMode ? Loc.T("Back to recipes") : Loc.T("Attune with a Sigil"), () => attuneMode, () => {
				attuneMode = !attuneMode;
				needsRebuild = true;
			});
			chip.Width.Set(190, 0);
			chip.Height.Set(28, 0);
			chip.Left.Set(-200, 1f);
			chip.Top.Set(8, 0);
			scene.Append(chip);
		}

		private static List<int> AttunableAccessories() => Enumerable.Range(103, 7).Where(c => c - 100 < Me.armor.Length).Concat(InventoryCodes())
			.Where(c => AccessoryForge.Of(At(c)) is AccessoryForge f && !f.Innate).ToList();

		private void BuildAttune()
		{
			UIList list = SideList(Loc.T("ACCESSORIES"), 320);
			List<int> accs = AttunableAccessories();
			if (!accs.Contains(AccPick))
				AccPick = accs.Count > 0 ? accs[0] : -1;
			foreach (int code in accs) {
				int c = code;
				list.Add(new PickTile(At(c), () => AccPick == c, () => {
					AccPick = c;
					SelectedAt = DateTime.UtcNow;
					SoundEngine.PlaySound(SoundID.MenuTick);
				}, () => {
					var f = AccessoryForge.Of(At(c));
					if (f == null)
						return "";
					string fam = f.Family >= 0 ? AccessoryForge.FamilyName(f.Family) : Loc.T("no family yet");
					return Loc.T("Stage {0}, {1}", f.Stage, fam) + (c >= 100 ? Loc.T(" (worn)") : "");
				}));
			}
			if (accs.Count == 0)
				list.Add(Note(Loc.T("You have no accessories to attune (innate ones can't be).")));

			var scene = new AttuneScene();
			scene.Left.Set(330, 0);
			scene.Width.Set(-330, 1f);
			scene.Height.Set(0, 1f);
			page.Append(scene);

			List<int> owned = SigilSlots(tide: false);
			if (!owned.Contains(SigilPick))
				SigilPick = owned.Count > 0 ? owned[0] : -1;
			var row = new IconRow(Loc.T("Sigil"), owned.Select(i => Me.inventory[i]).ToList(), k => owned[k] == SigilPick, k => {
				SigilPick = owned[k];
				SoundEngine.PlaySound(SoundID.MenuTick);
			}, Loc.T("No class Sigils in your pack (the Tide Sigil serves armour only)."));
			row.Width.Set(-40, 1f);
			row.Left.Set(20, 0);
			row.Height.Set(62, 0);
			row.Top.Set(-128, 1f);
			scene.Append(row);

			var go = new ForgeButton(Loc.T("ATTUNE"), Attune, () => CanAttune()) {
				Sub = () => {
					int have = ShardCount();
					return Loc.T("[c/{0}:{1} shards (you hold {2})]   [c/{3}:{4}]", have >= AttuneShards ? "E6B4FF" : "FF7A6E", AttuneShards, have, Me.CanAfford(AttuneGold) ? "FFD75A" : "FF7A6E", Coins.FormatPlain(AttuneGold));
				},
			};
			go.Width.Set(300, 0);
			go.Height.Set(48, 0);
			go.Left.Set(-150, 0.5f);
			go.Top.Set(-54, 1f);
			scene.Append(go);
			AppendAttuneToggle(scene);
		}

		public static int AttuneFamily() => SigilAt(SigilPick) is SigilItem s ? AccessoryForge.FamilyOf(s.Kind) : -1;

		private static bool CanAttune()
		{
			var f = AccessoryForge.Of(At(AccPick));
			return f != null && !f.Innate && SigilAt(SigilPick) is SigilItem s && s.Kind != SigilKind.Tide && f.Family != AccessoryForge.FamilyOf(s.Kind)
				&& ShardCount() >= AttuneShards && Me.CanAfford(AttuneGold);
		}

		private void Attune()
		{
			if (!CanAttune() || SigilAt(SigilPick) is not SigilItem s || !Me.BuyItem(AttuneGold))
				return;
			TakeShards(AttuneShards);
			SigilKind kind = s.Kind;
			Item sigil = At(SigilPick);
			if (--sigil.stack <= 0)
				sigil.TurnToAir(fullReset: true);
			Item before = At(AccPick);
			Item result = AccessoryForge.Attuned(before, kind);
			result.favorited = before.favorited;
			if (AccPick >= 100)
				Me.armor[AccPick - 100] = result;
			else
				Me.inventory[AccPick] = result;
			SyncCode(AccPick);
			StruckAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item37);
			CombatText.NewText(Me.Hitbox, SigilDefs.Color(kind), Loc.T("{0}: {1} family", result.Name, AccessoryForge.FamilyName(AccessoryForge.FamilyOf(kind))), true);
			needsRebuild = true;
		}
	}

	/// <summary>A small iron chip that switches a scene's mode; lit while its mode is on.</summary>
	public class ModeChip : UIElement
	{
		private readonly string textRaw;
		private string text => Loc.T(textRaw);
		private readonly Func<bool> on;

		public ModeChip(string text, Func<bool> on, Action onClick)
		{
			textRaw = text;
			this.on = on;
			OnLeftClick += (_, _) => {
				SoundEngine.PlaySound(SoundID.MenuOpen);
				onClick();
			};
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool lit = on();
			bool hover = IsMouseHovering;
			if (lit)
				Royal.Glow(sb, new Rectangle(r.X - 12, r.Y - 8, r.Width + 24, r.Height + 16), SmithUI.Ember, 0.3f);
			Royal.VGradient(sb, r, lit ? new Color(96, 60, 40) : hover ? new Color(70, 64, 66) : new Color(46, 42, 44), new Color(20, 18, 18), 4);
			D.Border(sb, r, lit ? SmithUI.Ember : new Color(110, 106, 112), 1);
			Royal.Text(sb, text, new Vector2(r.Center.X, r.Center.Y - 9), lit || hover ? Color.White : new Color(210, 205, 205), 0.76f, 0.5f, r.Width - 10);
		}
	}

	/// <summary>A titled row of item icons to pick one from, paged with arrows when they don't all fit. Hover for the tooltip.</summary>
	public class IconRow : UIElement
	{
		private const int Cell = 40, Gap = 6;
		private readonly string titleRaw;
		private readonly List<Item> items;
		private readonly Func<int, bool> selected;
		private readonly Action<int> onPick;
		private readonly string emptyRaw;
		private int page;

		public IconRow(string title, List<Item> items, Func<int, bool> selected, Action<int> onPick, string empty)
		{
			titleRaw = title;
			this.items = items;
			this.selected = selected;
			this.onPick = onPick;
			emptyRaw = empty;
			// Start on the page with the current choice.
			int sel = items.FindIndex((_) => true);
			for (int k = 0; k < items.Count; k++)
				if (selected(k)) {
					sel = k;
					break;
				}
			pendingSelect = sel;
			OnLeftClick += (_, _) => Click();
		}

		private int pendingSelect;

		private int PerPage(Rectangle r) => Math.Max(1, (r.Width - 2 * 28 + Gap) / (Cell + Gap));

		private Rectangle CellAt(Rectangle r, int i) => new(r.X + 28 + i * (Cell + Gap), r.Y + 20, Cell, Cell);

		private void Click()
		{
			Rectangle r = GetDimensions().ToRectangle();
			int per = PerPage(r);
			int pages = Math.Max(1, (items.Count + per - 1) / per);
			Point m = Main.MouseScreen.ToPoint();
			if (m.Y < r.Y + 20)
				return;
			if (m.X < r.X + 26) {
				page = (page + pages - 1) % pages;
				SoundEngine.PlaySound(SoundID.MenuTick);
				return;
			}
			if (m.X > r.Right - 26) {
				page = (page + 1) % pages;
				SoundEngine.PlaySound(SoundID.MenuTick);
				return;
			}
			for (int i = 0; i < per; i++) {
				int k = page * per + i;
				if (k < items.Count && CellAt(r, i).Contains(m)) {
					onPick(k);
					return;
				}
			}
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			int per = PerPage(r);
			if (pendingSelect >= 0) {
				page = pendingSelect / per;
				pendingSelect = -1;
			}
			int pages = Math.Max(1, (items.Count + per - 1) / per);
			page = Math.Clamp(page, 0, pages - 1);
			Royal.Text(sb, Loc.T(titleRaw).ToUpperInvariant() + (pages > 1 ? $"   {page + 1}/{pages}" : ""), new Vector2(r.X + 28, r.Y), SmithUI.Steel, 0.7f);
			if (items.Count == 0) {
				Royal.Text(sb, Loc.T(emptyRaw), new Vector2(r.X + 28, r.Y + 30), new Color(200, 160, 150), 0.72f, 0f, r.Width - 40);
				return;
			}
			Point m = Main.MouseScreen.ToPoint();
			for (int i = 0; i < per; i++) {
				int k = page * per + i;
				if (k >= items.Count)
					break;
				Rectangle c = CellAt(r, i);
				bool sel = selected(k), hover = IsMouseHovering && c.Contains(m);
				if (sel)
					Royal.Glow(sb, new Rectangle(c.X - 8, c.Y - 8, c.Width + 16, c.Height + 16), SmithUI.Ember, 0.4f);
				D.Rect(sb, c, sel ? new Color(70, 44, 30) : hover ? new Color(50, 44, 44) : new Color(26, 22, 22));
				D.Border(sb, c, sel ? SmithUI.Ember : new Color(80, 74, 76), sel ? 2 : 1);
				Item it = items[k];
				ItemSlot.DrawItemIcon(it, ItemSlot.Context.InventoryItem, sb, c.Center.ToVector2(), 1f, 32f, Color.White);
				if (it.stack > 1)
					Royal.Text(sb, it.stack.ToString(), new Vector2(c.X + 3, c.Bottom - 16), Color.White, 0.6f);
				if (hover) {
					Main.HoverItem = it.Clone();
					Main.hoverItemName = it.Name;
				}
			}
			if (pages > 1) {
				Color arrow = new(220, 200, 180);
				Royal.Text(sb, "<", new Vector2(r.X + 10, r.Y + 30), arrow, 1f, 0.5f);
				Royal.Text(sb, ">", new Vector2(r.Right - 12, r.Y + 30), arrow, 1f, 0.5f);
			}
		}
	}

	/// <summary>
	/// The armoury: the forge's back wall and table, with the chosen piece on a stand in the middle, what it is above
	/// it, and what the service will do below it.
	/// </summary>
	public class ArmouryScene : UIElement
	{
		public static void Backdrop(SpriteBatch sb, Rectangle r, out Rectangle stand)
		{
			float t = Main.GlobalTimeWrappedHourly;
			float flick = 0.8f + 0.12f * (float)Math.Sin(t * 7f) + 0.08f * (float)Math.Sin(t * 17f);
			Royal.VGradient(sb, r, new Color(28, 22, 20), new Color(10, 7, 7), 8);
			for (int y = r.Y, row = 0; y < r.Bottom; y += 22, row++)
				for (int x = r.X + (row % 2 == 0 ? 0 : 24); x < r.Right; x += 48)
					D.Border(sb, new Rectangle(x, y, Math.Min(48, r.Right - x), Math.Min(22, r.Bottom - y)), Color.Black * 0.2f, 1);
			Royal.Glow(sb, new Rectangle(r.Center.X - 300, r.Y + 20, 600, r.Height), SmithUI.Ember, 0.22f * flick);
			int h = Math.Clamp(r.Height - 300, 90, 200);
			stand = new Rectangle(r.Center.X - 110, r.Y + 70, 220, h);
			D.Rect(sb, new Rectangle(stand.X + 6, stand.Y + 8, stand.Width, stand.Height), Color.Black * 0.45f);
			Tavern.Wood(sb, stand, new Color(150, 115, 85), 3);
			Royal.VGradient(sb, stand, Color.White * 0.06f, Color.Black * 0.3f, 6);
			D.Border(sb, stand, Tavern.OakDeep, 2);
			float since = (float)(DateTime.UtcNow - SmithUI.StruckAt).TotalSeconds;
			if (since < 0.8f)
				Royal.Glow(sb, new Rectangle(stand.Center.X - 140, stand.Center.Y - 140, 280, 280), Color.White, 0.6f * (1f - since / 0.8f));
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Backdrop(sb, r, out Rectangle stand);
			if (SmithUI.Mode >= SmithUI.ArmouryMode.Relics) {
				SmithUI.DrawTrialsScene(sb, r, stand);
				return;
			}
			Item item = SmithUI.At(SmithUI.PiecePick);
			Vector2 c = stand.Center.ToVector2();
			float tx = r.Center.X;
			float y = stand.Bottom + 8;
			if (item == null || item.IsAir) {
				Royal.Text(sb, Loc.T("Choose a piece from the list."), new Vector2(tx, c.Y - 10), new Color(220, 200, 180), 0.86f, 0.5f);
				return;
			}
			float bob = (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2f) * 2f;

			switch (SmithUI.Mode) {
				case SmithUI.ArmouryMode.Craft when item.ModItem is ArmourBase b: {
					// The Base on the left of the stand, what it becomes (in the chosen look) on the right.
					int look = SmithUI.LookPick > 0 ? SmithUI.LookPick : (new Item(CraftedArmour.TypeFor(b.Slot, b.Weight)).ModItem as CraftedArmour)?.DefaultLook ?? 0;
					Royal.DrawItem(sb, item.type, c + new Vector2(-55, bob), 54, Color.White);
					Royal.Text(sb, "->", new Vector2(c.X, c.Y - 12), Royal.Gold, 0.9f, 0.5f);
					var s = SmithUI.SigilPickItem();
					Color glow = s != null ? SigilDefs.Color(s.Kind) : WeightDefs.Color(b.Weight);
					Royal.Glow(sb, new Rectangle((int)c.X + 10, (int)c.Y - 55, 110, 110), glow, 0.45f);
					Royal.DrawItem(sb, look, c + new Vector2(55, bob), 58, Color.White);
					Royal.Text(sb, Loc.T("Tier {0} {1} {2}", b.Tier, WeightDefs.Name(b.Weight), ForgeDefs.SlotName(b.Slot)), new Vector2(tx, r.Y + 44), WeightDefs.Color(b.Weight), 0.92f, 0.5f, r.Width - 30);
					Royal.Text(sb, Loc.T("Defence {0}.  {1}", ForgeDefs.Defence(b.Tier, b.Weight, b.Slot), ArmourSets.DescribeWeightPiece(b.Weight)), new Vector2(tx, y), new Color(200, 225, 200), 0.7f, 0.5f, r.Width - 30);
					y += 20;
					if (s != null) {
						string sockets = SigilDefs.Sockets(s.Rarity) > 1 ? Loc.T("2 armour-rune sockets") : Loc.T("1 armour-rune socket");
						string cls = s.Kind == SigilKind.Tide ? Loc.T("joins your set's class") : Loc.T("+{0:0}% {1} damage", SigilDefs.PieceDamage(s.Rarity) * 100, SigilDefs.Name(s.Kind));
						Royal.Text(sb, Loc.T("{0} {1} Sigil: {2}, {3}. The Sigil is used up.", RarityDefs.Name(s.Rarity), SigilDefs.Name(s.Kind), cls, sockets), new Vector2(tx, y), SigilDefs.Color(s.Kind), 0.68f, 0.5f, r.Width - 30);
					}
					else
						Royal.Text(sb, Loc.T("A Sigil gives the piece its class. Sigils come from chests, guardians and the Runeweaver."), new Vector2(tx, y), new Color(220, 170, 150), 0.68f, 0.5f, r.Width - 30);
					break;
				}
				case SmithUI.ArmouryMode.Salvage: {
					var ra = RunedArmor.Of(item);
					Royal.DrawItem(sb, item.type, c + new Vector2(-55, bob), 54, Color.White);
					Royal.Text(sb, "->", new Vector2(c.X, c.Y - 12), Royal.Gold, 0.9f, 0.5f);
					if (ra != null)
						Royal.DrawItem(sb, ArmourBase.TypeFor(RunedArmor.SlotOf(item)), c + new Vector2(55, bob), 54, Color.White);
					Royal.Text(sb, item.Name, new Vector2(tx, r.Y + 44), new Color(230, 220, 200), 0.92f, 0.5f, r.Width - 30);
					if (ra != null) {
						Royal.Text(sb, Loc.T("Gives back a Tier {0} {1} {2} Base and {3} {4}.", ra.Tier, WeightDefs.Name(ra.Weight), ForgeDefs.SlotName(RunedArmor.SlotOf(item)), ForgeDefs.SalvageMaterials(ra.Tier), Lang.GetItemNameValue(ForgeDefs.MaterialType(ra.Tier))), new Vector2(tx, y), new Color(220, 210, 180), 0.7f, 0.5f, r.Width - 30);
						y += 20;
						if (ra.Runes.Count > 0) {
							Royal.Text(sb, Loc.T("Its runes come back to you."), new Vector2(tx, y), new Color(200, 180, 255), 0.68f, 0.5f, r.Width - 30);
							y += 18;
						}
						bool known = Main.LocalPlayer.GetModPlayer<ArmourSets>().Wardrobe.Contains(item.type);
						Royal.Text(sb, known ? Loc.T("Its look is already in your Wardrobe.") : Loc.T("Its look joins your Wardrobe."), new Vector2(tx, y), new Color(220, 200, 255), 0.68f, 0.5f, r.Width - 30);
					}
					break;
				}
				default: {
					var ra = RunedArmor.Of(item);
					int look = SmithUI.LookPick > 0 ? SmithUI.LookPick : (item.ModItem as CraftedArmour)?.DefaultLook ?? item.type;
					if (ra != null && ra.Attuned)
						Royal.Glow(sb, new Rectangle((int)c.X - 70, (int)c.Y - 70, 140, 140), SigilDefs.Color(ra.Sigil), 0.4f);
					Royal.DrawItem(sb, look, c + new Vector2(0, bob), 64, Color.White);
					Royal.Text(sb, item.Name, new Vector2(tx, r.Y + 44), ra != null ? RarityDefs.Color(ra.SigilRarity) : Color.White, 0.92f, 0.5f, r.Width - 30);
					if (ra == null)
						break;
					string now = ra.Attuned ? Loc.T("{0} {1} Sigil", RarityDefs.Name(ra.SigilRarity), SigilDefs.Name(ra.Sigil)) : Loc.T("no Sigil");
					var s = SmithUI.SigilPickItem();
					string next = s != null ? Loc.T("{0} {1} Sigil", RarityDefs.Name(s.Rarity), SigilDefs.Name(s.Kind)) : Loc.T("(choose a Sigil)");
					Royal.Text(sb, Loc.T("Now: {0}   ->   {1}", now, next), new Vector2(tx, y), new Color(200, 220, 240), 0.72f, 0.5f, r.Width - 30);
					y += 20;
					if (s != null && SigilDefs.Sockets(s.Rarity) < ra.Runes.Count)
						Royal.Text(sb, Loc.T("Runes past the new socket count stay on the piece but sleep."), new Vector2(tx, y), new Color(255, 190, 140), 0.66f, 0.5f, r.Width - 30);
					else
						Royal.Text(sb, Loc.T("The old Sigil is lost. Restyling (changing the look) is free."), new Vector2(tx, y), new Color(190, 180, 170), 0.66f, 0.5f, r.Width - 30);
					break;
				}
			}
		}
	}

	/// <summary>The bench in Sigil mode: the accessory on the stand, its family now and the one the Sigil gives.</summary>
	public class AttuneScene : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			ArmouryScene.Backdrop(sb, r, out Rectangle stand);
			Item item = SmithUI.At(SmithUI.AccPick);
			Vector2 c = stand.Center.ToVector2();
			float tx = r.Center.X;
			Royal.Text(sb, Loc.T("A Sigil sets an accessory's modifier family, keeping its forge stage."), new Vector2(tx, r.Y + 44), new Color(220, 200, 180), 0.74f, 0.5f, r.Width - 230);
			var f = AccessoryForge.Of(item);
			if (f == null) {
				Royal.Text(sb, Loc.T("Choose an accessory from the list."), new Vector2(tx, c.Y - 10), new Color(220, 200, 180), 0.86f, 0.5f);
				return;
			}
			var s = SmithUI.SigilPickItem();
			if (s != null)
				Royal.Glow(sb, new Rectangle((int)c.X - 70, (int)c.Y - 70, 140, 140), SigilDefs.Color(s.Kind), 0.4f);
			ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, c, 1.6f, 64f, Color.White);
			float y = stand.Bottom + 8;
			string now = f.Family >= 0 ? AccessoryForge.FamilyName(f.Family) : Loc.T("none yet");
			string next = s != null ? AccessoryForge.FamilyName(AccessoryForge.FamilyOf(s.Kind)) : Loc.T("(choose a Sigil)");
			Royal.Text(sb, Loc.T("{0}, forge stage {1}", item.Name, f.Stage), new Vector2(tx, y), AccessoryForge.ColorFor(Math.Max(1, f.Stage)), 0.8f, 0.5f, r.Width - 30);
			y += 22;
			Royal.Text(sb, Loc.T("Family: {0}   ->   {1}", now, next), new Vector2(tx, y), new Color(200, 220, 240), 0.72f, 0.5f, r.Width - 30);
			y += 20;
			Royal.Text(sb, f.Stage == 0 ? Loc.T("Stage 0: the family is set now and its modifier arrives with the first merge.") : Loc.T("The modifier is replaced by the new family's at the same stage. The Sigil is used up."),
				new Vector2(tx, y), new Color(190, 180, 170), 0.66f, 0.5f, r.Width - 30);
		}
	}
}
