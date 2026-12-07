using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Secrets;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.Items
{
	/// <summary>1.4: the five Colosseum torches, one from each floor.</summary>
	public enum TorchKind : byte
	{
		Halls,   // floor 1: a rare Hoplite drop
		Verdant, // floor 2: sold by the Peddler
		Cinder,  // floor 3: a rare room-clear reward
		Prism,   // floor 4: a quest reward
		Temple,  // floor 5: dropped by the Golem
		Count
	}

	/// <summary>
	/// 1.4, the Paladin Colosseum: a marked torch. Ordinary torches can't stand in. Planted in a cleared floor-1 Marble
	/// Cave on a Master descent (only by someone carrying the whole set, counting any already planted there); once all
	/// five burn, a bomb at one of the room's rifts opens the way. Lost on death like anything carried.
	/// </summary>
	public abstract class ColosseumTorch : ModItem
	{
		public abstract TorchKind Kind { get; }

		/// <summary>The vanilla torch it looks like.</summary>
		public abstract int Look { get; }

		public override string Texture => $"Terraria/Images/Item_{Look}";

		public static int TypeFor(TorchKind k) => k switch {
			TorchKind.Halls => ModContent.ItemType<HallsTorch>(),
			TorchKind.Verdant => ModContent.ItemType<VerdantTorch>(),
			TorchKind.Cinder => ModContent.ItemType<CinderTorch>(),
			TorchKind.Prism => ModContent.ItemType<PrismTorch>(),
			_ => ModContent.ItemType<TempleTorch>()
		};

		public static int LookOf(TorchKind k) => k switch {
			TorchKind.Halls => ItemID.Torch,
			TorchKind.Verdant => ItemID.JungleTorch,
			TorchKind.Cinder => ItemID.DemonTorch,
			TorchKind.Prism => ItemID.PinkTorch,
			_ => ItemID.BlueTorch
		};

		public static Color FlameOf(TorchKind k) => k switch {
			TorchKind.Halls => new Color(255, 190, 90),
			TorchKind.Verdant => new Color(170, 255, 90),
			TorchKind.Cinder => new Color(220, 90, 255),
			TorchKind.Prism => new Color(255, 120, 210),
			_ => new Color(90, 150, 255)
		};

		public static string FloorOf(TorchKind k) => k switch {
			TorchKind.Halls => Loc.T("a rare Hoplite drop on floor 1"),
			TorchKind.Verdant => Loc.T("sold by the Peddler on floor 2"),
			TorchKind.Cinder => Loc.T("a rare reward for clearing a room on floor 3"),
			TorchKind.Prism => Loc.T("a reward for some floor 4 quests"),
			_ => Loc.T("dropped by the Golem on floor 5")
		};

		public override void SetDefaults()
		{
			Item.width = 14;
			Item.height = 16;
			Item.maxStack = 1;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.consumable = true;
			Item.rare = ItemRarityID.Yellow;
			Item.value = 0;
			Item.holdStyle = ItemHoldStyleID.HoldFront;
			Item.flame = false;
		}

		public override bool CanUseItem(Player player)
		{
			if (Colosseum.CanPlant(player, Kind, out string why))
				return true;
			if (player.whoAmI == Main.myPlayer && player.itemAnimation == 0)
				Colosseum.Warn(why);
			return false;
		}

		public override bool? UseItem(Player player)
		{
			if (player.whoAmI == Main.myPlayer)
				Colosseum.RequestPlant(player, Kind);
			return true;
		}

		public override void HoldItem(Player player)
		{
			Vector3 c = FlameOf(Kind).ToVector3();
			Lighting.AddLight(player.itemLocation, c * 0.9f);
		}

		public override void PostUpdate() => Lighting.AddLight(Item.Center, FlameOf(Kind).ToVector3() * 0.7f);

		public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			// The mark: a little gold laurel glow in the corner.
			Texture2D glow = UI.GenTextures.Glow;
			spriteBatch.Draw(glow, position + new Vector2(10f, -10f) * Main.inventoryScale, null, new Color(255, 215, 80, 0) * 0.8f, 0f, glow.Size() / 2f, 0.12f * Main.inventoryScale, SpriteEffects.None, 0f);
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "Colosseum", Loc.T("Colosseum torch {0} of 5 ({1}).", (int)Kind + 1, FloorOf(Kind))) { OverrideColor = new Color(255, 215, 80) });
			tooltips.Add(new TooltipLine(Mod, "ColosseumUse", Loc.T("A Paladin's Hammer is said to wait behind the white cave of the Forgotten Halls, for a {0} descent that lights all five torches there and wakes its rifts with a blast.", Common.Depths.DifficultyDefs.Tag(Common.Depths.DungeonDifficulty.Master))));
		}
	}

	public class HallsTorch : ColosseumTorch
	{
		public override TorchKind Kind => TorchKind.Halls;
		public override int Look => ItemID.Torch;
	}

	public class VerdantTorch : ColosseumTorch
	{
		public override TorchKind Kind => TorchKind.Verdant;
		public override int Look => ItemID.JungleTorch;
	}

	public class CinderTorch : ColosseumTorch
	{
		public override TorchKind Kind => TorchKind.Cinder;
		public override int Look => ItemID.DemonTorch;
	}

	public class PrismTorch : ColosseumTorch
	{
		public override TorchKind Kind => TorchKind.Prism;
		public override int Look => ItemID.PinkTorch;
	}

	public class TempleTorch : ColosseumTorch
	{
		public override TorchKind Kind => TorchKind.Temple;
		public override int Look => ItemID.BlueTorch;
	}
}
