using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.World;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Items
{
	/// <summary>
	/// 1.3.3: cosmetics from the Depths, sorted into Terralayer's five rarities.
	/// Dyes: every 50th kill of an enemy type (per family) has a 50% chance to drop a random dye.
	/// Vanity: any Depths enemy can drop a random piece of vanity, rarely; champions, mimics and guardians far more often.
	/// Either way the rarity is rolled first (common dyes and costumes are everywhere, legendary ones are once-a-family
	/// finds), then an item from that rarity's pool. Every dye and vanity piece in the pools shows its rarity.
	/// </summary>
	public static class Cosmetics
	{
		// ------------------------------------------------------------------ dyes

		public const int DyeKillStep = 50;
		public const float DyeChance = 0.5f;

		/// <summary>Chance of each rarity when a dye drops: Common, Uncommon, Rare, Epic, Legendary.</summary>
		public static readonly float[] DyeOdds = { 0.55f, 0.27f, 0.12f, 0.05f, 0.01f };

		public static readonly int[][] Dyes = {
			// Common: the fifteen plain dyes.
			new int[] { ItemID.RedDye, ItemID.OrangeDye, ItemID.YellowDye, ItemID.LimeDye, ItemID.GreenDye, ItemID.TealDye, ItemID.CyanDye,
				ItemID.SkyBlueDye, ItemID.BlueDye, ItemID.PurpleDye, ItemID.VioletDye, ItemID.PinkDye, ItemID.BlackDye, ItemID.BrownDye, ItemID.SilverDye },
			// Uncommon: bright, two-tone, flame and gradient dyes.
			new int[] { ItemID.BrightRedDye, ItemID.BrightOrangeDye, ItemID.BrightYellowDye, ItemID.BrightLimeDye, ItemID.BrightGreenDye, ItemID.BrightTealDye,
				ItemID.BrightCyanDye, ItemID.BrightSkyBlueDye, ItemID.BrightBlueDye, ItemID.BrightPurpleDye, ItemID.BrightVioletDye, ItemID.BrightPinkDye,
				ItemID.BrightBrownDye, ItemID.BrightSilverDye, ItemID.RedandBlackDye, ItemID.OrangeandBlackDye, ItemID.YellowandBlackDye, ItemID.LimeandBlackDye,
				ItemID.GreenandBlackDye, ItemID.TealandBlackDye, ItemID.CyanandBlackDye, ItemID.SkyBlueandBlackDye, ItemID.BlueandBlackDye,
				ItemID.PurpleandBlackDye, ItemID.VioletandBlackDye, ItemID.PinkandBlackDye, ItemID.BrownAndBlackDye, ItemID.SilverAndBlackDye,
				ItemID.RedandSilverDye, ItemID.FlameDye, ItemID.FlameAndBlackDye, ItemID.GreenFlameDye, ItemID.BlueFlameDye,
				ItemID.YellowGradientDye, ItemID.CyanGradientDye, ItemID.VioletGradientDye, ItemID.RainbowDye },
			// Rare: the strange dyes.
			new int[] { ItemID.ReflectiveDye, ItemID.ShadowDye, ItemID.TwilightDye, ItemID.AcidDye, ItemID.RedAcidDye, ItemID.BlueAcidDye, ItemID.MushroomDye,
				ItemID.PurpleOozeDye, ItemID.NegativeDye, ItemID.GelDye, ItemID.PinkGelDye, ItemID.PixieDye, ItemID.WispDye, ItemID.ChlorophyteDye,
				ItemID.GrimDye, ItemID.PhaseDye, ItemID.BloodbathDye, ItemID.FogboundDye, ItemID.ReflectiveSilverDye, ItemID.ReflectiveCopperDye,
				ItemID.ReflectiveObsidianDye, ItemID.IntenseFlameDye, ItemID.IntenseGreenFlameDye, ItemID.IntenseBlueFlameDye },
			// Epic: the showpieces.
			new int[] { ItemID.IntenseRainbowDye, ItemID.MidnightRainbowDye, ItemID.HadesDye, ItemID.BurningHadesDye, ItemID.ShadowflameHadesDye,
				ItemID.MartianArmorDye, ItemID.ShiftingSandsDye, ItemID.ShiftingPearlSandsDye, ItemID.MirageDye, ItemID.ReflectiveGoldDye,
				ItemID.ReflectiveMetalDye, ItemID.InfernalWispDye, ItemID.UnicornWispDye, ItemID.LivingOceanDye, ItemID.LivingFlameDye,
				ItemID.LivingRainbowDye, ItemID.BlackAndWhiteDye },
			// Legendary: the lunar dyes, the Empress's Prismatic Dye, the Void Dye and the developers' own.
			new int[] { ItemID.SolarDye, ItemID.NebulaDye, ItemID.VortexDye, ItemID.StardustDye, ItemID.HallowBossDye, ItemID.VoidDye,
				ItemID.DevDye, ItemID.LokisDye },
		};

		// ------------------------------------------------------------------ vanity

		/// <summary>Chance per kill that a vanity piece drops.</summary>
		public const float VanityChance = 0.003f;
		public const float VanityChampionChance = 0.08f;
		public const float VanityMimicChance = 0.10f;
		public const float VanityGuardianChance = 0.20f;

		/// <summary>Chance of each rarity when a vanity piece drops. Guardians roll one rarity higher.</summary>
		public static readonly float[] VanityOdds = { 0.55f, 0.28f, 0.12f, 0.04f, 0.01f };

		public static readonly int[][] Vanity = {
			// Common: everyday costumes.
			new int[] { ItemID.TopHat, ItemID.TuxedoShirt, ItemID.TuxedoPants, ItemID.SummerHat, ItemID.Sunglasses, ItemID.Goggles, ItemID.EyePatch,
				ItemID.Fez, ItemID.JungleRose, ItemID.FamiliarWig, ItemID.FamiliarShirt, ItemID.FamiliarPants, ItemID.ArchaeologistsHat,
				ItemID.ArchaeologistsJacket, ItemID.ArchaeologistsPants, ItemID.PlumbersHat, ItemID.PlumbersShirt, ItemID.PlumbersPants, ItemID.RobotHat,
				ItemID.ClownHat, ItemID.ClownShirt, ItemID.ClownPants, ItemID.MummyMask, ItemID.MummyShirt, ItemID.MummyPants, ItemID.PirateHat,
				ItemID.PirateShirt, ItemID.PiratePants, ItemID.Robe, ItemID.RainHat, ItemID.RainCoat, ItemID.GreenCap, ItemID.BunnyHood },
			// Uncommon: dressier sets.
			new int[] { ItemID.HerosHat, ItemID.HerosShirt, ItemID.HerosPants, ItemID.Kimono, ItemID.GypsyRobe, ItemID.Gi, ItemID.MimeMask,
				ItemID.TheDoctorsShirt, ItemID.TheDoctorsPants, ItemID.GoldCrown, ItemID.PlatinumCrown, ItemID.CowboyHat, ItemID.CowboyJacket,
				ItemID.CowboyPants, ItemID.PrinceUniform, ItemID.PrinceCape, ItemID.PrincessDress, ItemID.PrincessHat, ItemID.SailorHat,
				ItemID.SailorShirt, ItemID.SailorPants, ItemID.MushroomCap, ItemID.BeeHat, ItemID.BeeShirt, ItemID.BeePants, ItemID.FishCostumeMask,
				ItemID.FishCostumeShirt, ItemID.FishCostumeFinskirt, ItemID.GarlandHat, ItemID.FlowerBoyHat, ItemID.FlowerBoyShirt, ItemID.FlowerBoyPants },
			// Rare: full character costumes.
			new int[] { ItemID.TreasureHunterShirt, ItemID.TreasureHunterPants, ItemID.DryadCoverings, ItemID.DryadLoincloth, ItemID.BrideofFrankensteinMask,
				ItemID.BrideofFrankensteinDress, ItemID.KarateTortoiseMask, ItemID.KarateTortoiseShirt, ItemID.KarateTortoisePants, ItemID.UnicornMask,
				ItemID.UnicornShirt, ItemID.UnicornPants, ItemID.ReaperHood, ItemID.ReaperRobe, ItemID.FoxMask, ItemID.FoxShirt, ItemID.FoxPants,
				ItemID.WitchHat, ItemID.WitchDress, ItemID.WitchBoots, ItemID.VampireMask, ItemID.VampireShirt, ItemID.VampirePants, ItemID.RobotMask,
				ItemID.RobotShirt, ItemID.RobotPants, ItemID.SpaceCreatureMask, ItemID.SpaceCreatureShirt, ItemID.SpaceCreaturePants },
			// Epic: royalty, stars and plague doctors.
			new int[] { ItemID.StarPrincessCrown, ItemID.StarPrincessDress, ItemID.CapricornMask, ItemID.CapricornChestplate, ItemID.CapricornLegs,
				ItemID.CapricornTail, ItemID.GameMasterShirt, ItemID.GameMasterPants, ItemID.GhostarSkullPin, ItemID.GhostarShirt, ItemID.GhostarPants,
				ItemID.RoyalTiara, ItemID.RoyalDressTop, ItemID.RoyalDressBottom, ItemID.PlaguebringerHelmet, ItemID.PlaguebringerChestplate,
				ItemID.PlaguebringerGreaves },
			// Legendary: the superhero and the developers' sets.
			new int[] { ItemID.SuperHeroMask, ItemID.SuperHeroCostume, ItemID.SuperHeroTights, ItemID.CenxsTiara, ItemID.CenxsBreastplate,
				ItemID.CenxsLeggings, ItemID.RedsHelmet, ItemID.RedsBreastplate, ItemID.RedsLeggings, ItemID.LokisHelm, ItemID.LokisShirt,
				ItemID.LokisPants },
		};

		// ------------------------------------------------------------------ lookups

		private static Dictionary<int, (Rarity rarity, bool dye)> byType;

		/// <summary>The rarity Terralayer gives a dye or vanity piece from its pools, if it's in one.</summary>
		public static bool TryGet(int type, out Rarity rarity, out bool dye)
		{
			if (byType == null) {
				byType = new Dictionary<int, (Rarity, bool)>();
				for (int r = 0; r < Vanity.Length; r++)
					foreach (int t in Vanity[r])
						byType[t] = ((Rarity)r, false);
				for (int r = 0; r < Dyes.Length; r++)
					foreach (int t in Dyes[r])
						byType[t] = ((Rarity)r, true); // a dye's own rarity wins (none are vanity too)
			}
			bool found = byType.TryGetValue(type, out var v);
			rarity = v.rarity;
			dye = v.dye;
			return found;
		}

		/// <summary>Rolls a rarity from <paramref name="odds"/> (one chance per rarity), then shifts it up <paramref name="bias"/> steps.</summary>
		public static Rarity RollRarity(float[] odds, Random rng, int bias = 0)
		{
			double roll = rng.NextDouble(), acc = 0;
			int r = odds.Length - 1;
			for (int i = 0; i < odds.Length; i++) {
				acc += odds[i];
				if (roll < acc) {
					r = i;
					break;
				}
			}
			return (Rarity)Math.Clamp(r + bias, 0, odds.Length - 1);
		}

		public static int Pick(int[][] pools, Rarity rarity, Random rng)
		{
			int[] pool = pools[(int)rarity];
			return pool[rng.Next(pool.Length)];
		}

		/// <summary>
		/// Does this kill count toward dyes: a monster killed during a descent (nothing spawns naturally in a Terralayer
		/// world, so that's a Depths monster), not a critter or a statue's spawn? Decided on the killer's own machine,
		/// which in multiplayer doesn't know the server's Depths tags, hence the descent check.
		/// </summary>
		public static bool Counts(NPC npc, Player killer) =>
			npc.type > 0 && npc.type < NPCID.Count && !npc.friendly && !npc.townNPC && npc.lifeMax > 5 && !npc.SpawnedFromStatue
			&& !NPCID.Sets.CountsAsCritter[npc.type] && killer.GetModPlayer<Players.LegacyPlayer>().InRun;

		/// <summary>Server side (or singleplayer), from DepthsNPC.OnKill: maybe a piece of vanity.</summary>
		public static void MaybeVanity(NPC npc, DepthsNPC g, Random rng)
		{
			float chance = g.Guardian ? VanityGuardianChance : g.Mimic ? VanityMimicChance : g.Champion ? VanityChampionChance : VanityChance;
			if (rng.NextDouble() >= chance)
				return;
			Rarity rarity = RollRarity(VanityOdds, rng, g.Guardian ? 1 : 0);
			int type = Pick(Vanity, rarity, rng);
			Item.NewItem(new EntitySource_Misc("TerralayerVanity"), npc.Hitbox, type);
			Net.Chat.Announce(Loc.T("A {0} piece of vanity falls from the {1}: {2}!", RarityDefs.Name(rarity).ToLower(), npc.TypeName, Lang.GetItemNameValue(type)), RarityDefs.Color(rarity));
		}
	}

	/// <summary>Counts the family's kills of each enemy type, for the dye drops. Local player, client side.</summary>
	public class CosmeticsPlayer : ModPlayer
	{
		public Dictionary<int, int> Kills = new();

		public override void SaveData(TagCompound tag)
		{
			tag["killTypes"] = Kills.Keys.ToArray();
			tag["killCounts"] = Kills.Values.ToArray();
		}

		public override void LoadData(TagCompound tag)
		{
			Kills = new Dictionary<int, int>();
			if (!tag.ContainsKey("killTypes"))
				return;
			int[] types = tag.GetIntArray("killTypes"), counts = tag.GetIntArray("killCounts");
			for (int i = 0; i < types.Length && i < counts.Length; i++)
				if (types[i] > 0 && types[i] < NPCID.Count)
					Kills[types[i]] = counts[i];
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (!TerralayerWorld.Active || Player.whoAmI != Main.myPlayer || target.life > 0 || !Cosmetics.Counts(target, Player))
				return;
			Kills.TryGetValue(target.type, out int n);
			Kills[target.type] = ++n;
			if (n % Cosmetics.DyeKillStep != 0)
				return;

			var rng = new Random(Main.rand.Next());
			string name = Lang.GetNPCNameValue(target.type);
			if (rng.NextDouble() >= Cosmetics.DyeChance) {
				Main.NewText(Loc.T("{0} {1} kills... no dye this time.", n, name), new Color(150, 150, 165));
				return;
			}
			Rarity rarity = Cosmetics.RollRarity(Cosmetics.DyeOdds, rng);
			int type = Cosmetics.Pick(Cosmetics.Dyes, rarity, rng);
			// 1.3.4.1: made on this client, so it has to be sent to the server like any item a player drops. It never
			// was: in multiplayer the dye existed only in a hidden local slot, so nobody (not even the killer) ever saw it,
			// picked it up or got to put it on.
			int index = Item.NewItem(Player.GetSource_Misc("TerralayerDye"), target.Hitbox, type);
			if (Main.netMode == NetmodeID.MultiplayerClient)
				NetMessage.SendData(MessageID.SyncItem, -1, -1, null, index, 1f);
			Main.NewText(Loc.T("{0} {1} kills! A {2} dye drops: {3}", n, name, RarityDefs.Tag(rarity, RarityDefs.Name(rarity).ToLower()), RarityDefs.Tag(rarity, Lang.GetItemNameValue(type))), new Color(230, 225, 210));
		}
	}

	/// <summary>Shows the rarity of the dyes and vanity in Terralayer's pools.</summary>
	public class CosmeticRarity : GlobalItem
	{
		public override bool AppliesToEntity(Item entity, bool lateInstantiation) => lateInstantiation && Cosmetics.TryGet(entity.type, out _, out _);

		public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
		{
			if (!TerralayerWorld.Active || !Cosmetics.TryGet(item.type, out Rarity rarity, out bool dye))
				return;
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null)
				name.OverrideColor = RarityDefs.Color(rarity);
			tooltips.Add(new TooltipLine(Mod, "CosmeticRarity", $"{RarityDefs.Name(rarity)} {(dye ? "dye" : "vanity")}") { OverrideColor = RarityDefs.Color(rarity) });
		}
	}
}

namespace Terralayer.Common.Items
{
	/// <summary>
	/// 1.4, Dogmere (a Signature rune): a Meowmere capstone's cats become dogs. Same projectile and behaviour, a puppy
	/// drawn in its place. Read from the owner's held weapon, which every client knows, so everyone sees the dogs.
	/// </summary>
	public class DogmereProjectile : GlobalProjectile
	{
		public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.type == ProjectileID.Meowmere;

		public static bool Dogs(Projectile p) =>
			p.owner >= 0 && p.owner < Main.maxPlayers && RefinedWeapon.Of(Main.player[p.owner].HeldItem) is { Signature: UniqueRune.Dogmere };

		/// <summary>A bark in place of the cats' meow (two takes, pitched up a little with each bounce).</summary>
		public static readonly Terraria.Audio.SoundStyle Woof = new("Terralayer/Assets/Sounds/Woof_", 0, 2) { PitchVariance = 0.25f, MaxInstances = 6 };

		/// <summary>Black and red in place of the cats' rainbow.</summary>
		public static Microsoft.Xna.Framework.Color DogColor(float f) =>
			Microsoft.Xna.Framework.Color.Lerp(new Microsoft.Xna.Framework.Color(225, 30, 30), new Microsoft.Xna.Framework.Color(20, 6, 8), (float)Math.Abs(Math.Sin(f * Math.PI * 2f)));

		public override void PostAI(Projectile projectile)
		{
			if (!Dogs(projectile) || Main.dedServ)
				return;
			// The trail: black and red embers instead of rainbow.
			if (Main.rand.NextBool(2)) {
				Dust d = Dust.NewDustDirect(projectile.position, projectile.width, projectile.height, DustID.RainbowMk2, 0f, 0f, 150, DogColor(Main.rand.NextFloat()), 0.8f);
				d.noGravity = true;
				d.velocity *= 0.3f;
			}
			Lighting.AddLight(projectile.Center, 0.6f, 0.08f, 0.08f);
		}

		/// <summary>
		/// Vanilla's bounce (Projectile.HandleMovement, type 502) meows and bursts into rainbow: the same bounce here, with a
		/// woof and black and red. Five bounces, then it's spent; each bounce deals its area hit as vanilla does.
		/// </summary>
		public override bool OnTileCollide(Projectile projectile, Vector2 oldVelocity)
		{
			if (!Dogs(projectile))
				return true;
			projectile.ai[0] += 1f;
			Terraria.Audio.SoundEngine.PlaySound(Woof with { Pitch = -0.1f + projectile.ai[0] * 0.06f }, projectile.position);
			if (projectile.ai[0] >= 5f) {
				projectile.position += projectile.velocity;
				projectile.Kill();
				return false;
			}
			if (projectile.velocity.Y != oldVelocity.Y)
				projectile.velocity.Y = -oldVelocity.Y;
			if (projectile.velocity.X != oldVelocity.X)
				projectile.velocity.X = -oldVelocity.X;
			Burst(projectile);
			if (Main.myPlayer == projectile.owner) {
				int w = projectile.width, h = projectile.height, pen = projectile.penetrate;
				Vector2 c = projectile.Center;
				projectile.width = projectile.height = 40 + 8 * (int)projectile.ai[0];
				projectile.Center = c;
				projectile.penetrate = -1;
				projectile.Damage();
				projectile.penetrate = pen;
				projectile.width = w;
				projectile.height = h;
				projectile.Center = c;
			}
			return false;
		}

		private static void Burst(Projectile projectile)
		{
			if (Main.dedServ)
				return;
			Vector2 spin = new Vector2(0f, -3f - projectile.ai[0]).RotatedByRandom(Math.PI);
			float count = 10f + projectile.ai[0] * 4f;
			for (float i = 0f; i < count; i++) {
				Dust d = Dust.NewDustPerfect(projectile.Center, DustID.RainbowMk2, spin.RotatedBy(Math.PI * 2f * i / count) * new Vector2(1.05f, 1f) * (0.8f + Main.rand.NextFloat() * 0.4f), 0, DogColor(i / count), 1f + projectile.ai[0] / 3f);
				d.noGravity = true;
			}
		}

		public override bool PreKill(Projectile projectile, int timeLeft)
		{
			if (!Dogs(projectile))
				return true;
			// Vanilla's death puff is rainbow; this one is black and red.
			if (!Main.dedServ)
				for (int i = 0; i < 12; i++) {
					Dust d = Dust.NewDustDirect(projectile.position, projectile.width, projectile.height, DustID.RainbowMk2, 0f, 0f, 150, DogColor(Main.rand.NextFloat()), 0.9f);
					d.noGravity = true;
				}
			return false;
		}

		public override bool PreDraw(Projectile projectile, ref Microsoft.Xna.Framework.Color lightColor)
		{
			if (!Dogs(projectile))
				return true;
			Main.instance.LoadProjectile(ProjectileID.Puppy);
			var tex = Terraria.GameContent.TextureAssets.Projectile[ProjectileID.Puppy].Value;
			int frames = Math.Max(1, Main.projFrames[ProjectileID.Puppy]);
			int h = tex.Height / frames;
			// Running frames, faster when the dog flies faster.
			int frame = 1 + (int)(Main.GlobalTimeWrappedHourly * (8f + projectile.velocity.Length())) % Math.Max(1, Math.Min(6, frames - 1));
			var src = new Rectangle(0, frame * h, tex.Width, h);
			var fx = projectile.velocity.X < 0 ? Microsoft.Xna.Framework.Graphics.SpriteEffects.FlipHorizontally : Microsoft.Xna.Framework.Graphics.SpriteEffects.None;
			Main.EntitySpriteDraw(tex, projectile.Center - Main.screenPosition, src, lightColor, projectile.velocity.Y * 0.04f * (projectile.velocity.X < 0 ? -1 : 1),
				new Vector2(tex.Width / 2f, h / 2f), projectile.scale, fx);
			return false;
		}
	}
}
