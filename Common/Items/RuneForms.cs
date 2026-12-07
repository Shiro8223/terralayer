using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	public enum RuneFamily : byte
	{
		Weapon,
		Armour,
		Sigil
	}

	/// <summary>
	/// 1.4: a rune's rarity shows in its form, not only its colour (which helps colour-blind players). Each family
	/// (weapon runes, armour runes, Sigils) has 5 base stones, one per rarity, and each rune one glyph; the glyph is
	/// tinted with the rune's colour and drawn over the stone. A Legendary Glyph's mark glows and pulses.
	/// </summary>
	public static class RuneForms
	{
		private static readonly string[] Files = { "Crumble", "Fragment", "Slab", "Runestone", "Glyph" };

		/// <summary>The form's name, which the item's name uses ("Ember Slab").</summary>
		public static string Form(Rarity r) => r switch {
			Rarity.Common => Loc.T("Crumble"),
			Rarity.Uncommon => Loc.T("Fragment"),
			Rarity.Rare => Loc.T("Slab"),
			Rarity.Epic => Loc.T("Rune"),
			_ => Loc.T("Glyph")
		};

		/// <summary>How strongly the glyph shows: faint on loose chips, full on a carved runestone.</summary>
		public static float GlyphAlpha(Rarity r) => r switch {
			Rarity.Common => 0.45f,
			Rarity.Uncommon => 0.7f,
			Rarity.Rare => 0.85f,
			_ => 1f
		};

		private static string Folder(RuneFamily f) => f switch {
			RuneFamily.Weapon => "Runes",
			RuneFamily.Armour => "ArmorRunes",
			_ => "Sigils"
		};

		private static readonly Dictionary<string, Asset<Texture2D>> cache = new();

		private static Texture2D Tex(string path)
		{
			if (!cache.TryGetValue(path, out Asset<Texture2D> a))
				cache[path] = a = ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad);
			return a.Value;
		}

		public static void Clear() => cache.Clear();

		public static string FormPath(RuneFamily f, Rarity r) => $"Terralayer/Assets/{Folder(f)}/Forms/{Files[Math.Clamp((int)r, 0, 4)]}";
		public static string GlyphPath(RuneFamily f, string glyph) => $"Terralayer/Assets/{Folder(f)}/Glyphs/{glyph}";

		private static Color Bright(Color c) => new(c.R + (255 - c.R) * 35 / 100, c.G + (255 - c.G) * 35 / 100, c.B + (255 - c.B) * 35 / 100);

		/// <summary>Draws the stone, then its glyph, centred on <paramref name="center"/>.</summary>
		public static void Draw(SpriteBatch sb, RuneFamily family, string glyph, Rarity rarity, Color tint, Vector2 center, float scale, float rotation, Color light)
		{
			Texture2D stone = Tex(FormPath(family, rarity));
			Texture2D mark = Tex(GlyphPath(family, glyph));
			sb.Draw(stone, center, null, light, rotation, stone.Size() / 2f, scale, SpriteEffects.None, 0f);
			// The glyph is half lit by the world and half its own glow.
			Color lit = Color.Lerp(light, Color.White, 0.5f);
			Color g = Bright(tint).MultiplyRGBA(lit) * GlyphAlpha(rarity);
			if (rarity >= Rarity.Legendary) {
				float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3f);
				Color glow = Bright(tint) * (0.25f + 0.3f * pulse);
				for (int i = 0; i < 4; i++)
					sb.Draw(mark, center + new Vector2(1f, 0f).RotatedBy(MathHelper.PiOver2 * i) * scale, null, glow, rotation, mark.Size() / 2f, scale, SpriteEffects.None, 0f);
			}
			sb.Draw(mark, center, null, g, rotation, mark.Size() / 2f, scale, SpriteEffects.None, 0f);
		}

		/// <summary>Where vanilla draws an item lying in the world (bottom-aligned on its hitbox).</summary>
		public static Vector2 WorldCenter(Item item) =>
			new(item.position.X - Main.screenPosition.X + item.width * 0.5f, item.position.Y - Main.screenPosition.Y + item.height - 12f + 2f);
	}

	public class RuneFormSystem : ModSystem
	{
		public override void Unload() => RuneForms.Clear();
	}
}
