using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>Per-weapon balance changes in Terralayer worlds.</summary>
	public class WeaponTweaks : GlobalItem
	{
		public override bool AppliesToEntity(Item item, bool lateInstantiation) => item.type == ItemID.WoodYoyo;

		/// <summary>1.3: the Wooden Yoyo (the Footpad's starting weapon) deals double damage; it wasn't viable.</summary>
		public override void ModifyWeaponDamage(Item item, Player player, ref StatModifier damage)
		{
			if (TerralayerWorld.Active)
				damage *= 2f;
		}
	}
}
