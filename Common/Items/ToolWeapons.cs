using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terraria;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>
	/// 1.3.3: mining tools in the Spelunker's evolution lines are weapons in Terralayer worlds (the terrain itself stays
	/// protected, so they can't dig). Vanilla gives tools about half a sword's damage, so these hit 75% harder; a
	/// Spelunker's passive adds another 25%.
	/// </summary>
	public class ToolWeapons : GlobalItem
	{
		public const float LineBonus = 0.75f;
		public const float SpelunkerBonus = 0.25f;

		public override bool AppliesToEntity(Item item, bool lateInstantiation) =>
			lateInstantiation && (item.pick > 0 || item.axe > 0 || item.hammer > 0) && Loot.IsLineWeapon(item.type);

		public override void ModifyWeaponDamage(Item item, Player player, ref StatModifier damage)
		{
			if (!TerralayerWorld.Active)
				return;
			damage *= 1f + LineBonus;
			if (player.GetModPlayer<LegacyPlayer>().Class == HeirClass.Spelunker)
				damage += SpelunkerBonus;
		}
	}
}
