using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Players
{
	/// <summary>
	/// 1.3.3: steadier mana in Terralayer worlds. Vanilla's mana regen punishes running low twice over: the pause after
	/// a cast grows from about half a second (bar full) to over three seconds (bar empty), and once it starts, the refill
	/// runs at anywhere from 100% down to 20% speed depending on how full the bar already is. Casters spent their fights
	/// waiting on a trickle exactly when they needed mana most.
	/// Here the pause is always half a second and the refill speed doesn't care how full you are. Everything else works
	/// as in vanilla: standing still (or hanging from a hook) doubles the rate and shortens the pause, the Mana
	/// Regeneration Band and Potion, mana regen bonuses (the Focus rune, Arcane Orbit), the Arcane Crystal, Nebula armor's
	/// mana boosters and the full-mana chime.
	/// </summary>
	public class ManaFlow : ModSystem
	{
		/// <summary>The pause after spending mana, in ticks, however low the bar is (vanilla: 31 at full to 199 at empty).</summary>
		public const float FlatDelay = 30f;

		public override void Load() => On_Player.UpdateManaRegen += UpdateManaRegen;

		private static void UpdateManaRegen(On_Player.orig_UpdateManaRegen orig, Player self)
		{
			if (TerralayerWorld.Active)
				Regen(self);
			else
				orig(self);
		}

		/// <summary>Vanilla's Player.UpdateManaRegen with the flat pause and without the fullness factor.</summary>
		private static void Regen(Player p)
		{
			// Nebula armor's mana boosters, unchanged.
			if (p.nebulaLevelMana > 0) {
				p.nebulaManaCounter += p.nebulaLevelMana;
				if (p.nebulaManaCounter >= 6) {
					p.nebulaManaCounter -= 6;
					p.statMana++;
					if (p.statMana >= p.statManaMax2)
						p.statMana = p.statManaMax2;
				}
			}
			else {
				p.nebulaManaCounter = 0;
			}

			// Casting sets the pause from how empty the bar is; it never gets longer than half a second here.
			if (p.manaRegenDelay > FlatDelay)
				p.manaRegenDelay = FlatDelay;
			bool still = p.IsStandingStillForSpecialEffects || p.grappling[0] >= 0 || p.manaRegenBuff;
			if (p.manaRegenDelay > 0f) {
				p.manaRegenDelay -= 1f + p.manaRegenDelayBonus;
				if (still)
					p.manaRegenDelay -= 1f;
				if (p.usedArcaneCrystal)
					p.manaRegenDelay -= 0.05f;
			}
			if (p.manaRegenBuff && p.manaRegenDelay > 20f)
				p.manaRegenDelay = 20f;

			if (p.manaRegenDelay <= 0f) {
				p.manaRegenDelay = 0f;
				int regen = p.statManaMax2 / 3 + 1 + p.manaRegenBonus;
				if (still)
					regen += p.statManaMax2 / 3;
				if (p.usedArcaneCrystal)
					regen += p.statManaMax2 / 50;
				// Vanilla multiplies this by (0.2 + 0.8 x how full the bar is) unless the potion is up. Not here.
				p.manaRegen = (int)(regen * 1.15);
			}
			else {
				p.manaRegen = 0;
			}

			p.manaRegenCount += p.manaRegen;
			while (p.manaRegenCount >= 120) {
				bool gained = false;
				p.manaRegenCount -= 120;
				if (p.statMana < p.statManaMax2) {
					p.statMana++;
					gained = true;
				}
				if (p.statMana < p.statManaMax2)
					continue;
				if (p.whoAmI == Main.myPlayer && gained) {
					SoundEngine.PlaySound(SoundID.MaxMana);
					for (int i = 0; i < 5; i++) {
						Dust d = Dust.NewDustDirect(p.position, p.width, p.height, DustID.ManaRegeneration, 0f, 0f, 255, default, Main.rand.Next(20, 26) * 0.1f);
						d.noLight = true;
						d.noGravity = true;
						d.velocity *= 0.5f;
					}
				}
				p.statMana = p.statManaMax2;
			}
		}
	}
}
