using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// 1.3.3: a Writ of Retraining, only ever seen in the Herald's retraining shop. One per class you can retrain as,
	/// drawn as that class's helmet and priced at the class-change fee. Buying it retrains your heir on the spot
	/// (see <see cref="LegacyPlayer.PostBuyItem"/>); the writ itself never stays in your inventory.
	/// </summary>
	public class ClassWrit : ModItem
	{
		public string KitKey = "";

		public override string Texture => $"Terraria/Images/Item_{ItemID.Book}";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.maxStack = 1;
			Item.value = 0;
			Item.rare = ItemRarityID.Orange;
		}

		/// <summary>A writ for <paramref name="kit"/>, named and priced for the shop.</summary>
		public static Item Create(ClassKit kit)
		{
			var item = new Item(ModContent.ItemType<ClassWrit>());
			var writ = (ClassWrit)item.ModItem;
			writ.KitKey = kit.Key;
			item.SetNameOverride(Loc.T("Retrain: {0}", kit.Name));
			item.shopCustomPrice = (int)LegacyPlayer.ClassChangeFee(kit);
			return item;
		}

		public ClassKit Kit => ClassKits.Get(KitKey);

		/// <summary>The class's helmet (or weapon) stands in for the book.</summary>
		private int IconItem => Kit is ClassKit k ? (k.Armor.FirstOrDefault(a => a > 0) is int head && head > 0 ? head : k.Weapon) : 0;

		public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			int icon = IconItem;
			if (icon <= 0)
				return true;
			Main.instance.LoadItem(icon);
			Texture2D tex = TextureAssets.Item[icon].Value;
			Rectangle f = Main.itemAnimations[icon] != null ? Main.itemAnimations[icon].GetFrame(tex) : tex.Frame();
			float s = System.Math.Min(1f, 30f / System.Math.Max(f.Width, f.Height)) * Main.inventoryScale;
			spriteBatch.Draw(tex, position, f, drawColor, 0f, f.Size() / 2f, s, SpriteEffects.None, 0f);
			return false;
		}

		/// <summary>A writ never stays in an inventory (buying one retrains you at once). Any stray one crumbles.</summary>
		public override void UpdateInventory(Player player) => Item.TurnToAir(fullReset: true);

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip"));
			if (Kit is not ClassKit kit)
				return;
			// 1.3.3: a narrow paragraph rather than a few very long lines (they made the tooltip span the screen).
			ClassInfo info = ClassDefs.Get(kit.Path);
			void Para(string name, string text, Color color)
			{
				string[] lines = global::Terralayer.UI.UIFactory.Wrap(text, 340).Split('\n');
				for (int i = 0; i < lines.Length; i++)
					tooltips.Add(new TooltipLine(Mod, name + i, lines[i]) { OverrideColor = color });
			}
			Para("Path", Loc.T("{0} path. {1}.", info.Name, info.Passive.TrimEnd('.')), info.Color);
			Para("Ability", Loc.T("[F] {0}: {1}", info.AbilityName, info.AbilityDescription), new Color(180, 220, 255));
			Para("Keeps", Loc.T("Retrains you now. Keeps your name, traits and generation."), new Color(150, 150, 170));
		}
	}
}
