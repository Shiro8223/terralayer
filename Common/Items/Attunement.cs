using Microsoft.Xna.Framework;
using Terralayer.Common.Utilities;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>
	/// 1.3.5: the four damage classes. Accessory drops lean toward the heir's (see Loot.RollAccessory); the armour
	/// overhaul's attunements will use the same four. Saved as a byte: add new values only at the end.
	/// </summary>
	public enum Attunement : byte
	{
		Melee,
		Ranged,
		Magic,
		Summon,
		Count
	}

	public static class AttunementDefs
	{
		public static string Name(Attunement a) => a switch {
			Attunement.Ranged => Loc.T("Ranged"),
			Attunement.Magic => Loc.T("Magic"),
			Attunement.Summon => Loc.T("Summon"),
			_ => Loc.T("Melee")
		};

		public static Color Color(Attunement a) => a switch {
			Attunement.Ranged => new Color(120, 220, 120),
			Attunement.Magic => new Color(120, 170, 255),
			Attunement.Summon => new Color(200, 140, 255),
			_ => new Color(255, 150, 90)
		};

		/// <summary>
		/// Which of the four a damage class counts as. Whips (summon damage, melee speed) are Summon; anything that counts
		/// as none of them (Generic, a mod's own class) is Melee.
		/// </summary>
		public static Attunement Of(DamageClass d)
		{
			if (d.CountsAsClass(DamageClass.Summon))
				return Attunement.Summon;
			if (d.CountsAsClass(DamageClass.Magic))
				return Attunement.Magic;
			if (d.CountsAsClass(DamageClass.Ranged))
				return Attunement.Ranged;
			return Attunement.Melee;
		}
	}
}
