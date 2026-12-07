using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terralayer.Common.Config;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Net;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terralayer.Content.Items;
using Terralayer.Content.Projectiles;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Players
{
	public enum RunEnd
	{
		Retreat,   // walked out through the start room's rift
		Victory,   // took the gold rift after a guardian
		Conquered  // beat the final floor
	}

	/// <summary>
	/// Everything Terralayer tracks about a character: the current heir and lineage, upgrades, unlocked classes,
	/// trophies, the ability charge bar and the state of the current descent.
	/// </summary>
	/// <summary>What the death screen shows about the heir who just fell.</summary>
	public class DeathRecord
	{
		public string Name = "";
		public string ClassName = "";
		public HeirClass Class;
		public int Generation;
		public string Fate = "";
		public int Floor;
		public string FloorName = "";
		public int RoomsCleared;
		public int Guardians;
		public long CoinsKept;
		public uint Time;
	}

	public partial class LegacyPlayer : ModPlayer
	{
		// ---- Current heir ----
		public HeirData Heir;
		public HeirClass Class => Heir?.Class ?? HeirClass.Knight;
		public ClassKit Kit => Heir?.Kit;
		public List<HeirTrait> Traits => Heir?.Traits ?? new List<HeirTrait>();
		public int Generation;
		/// <summary>Set by an Altar of Change: this heir uses another path's ability.</summary>
		public HeirClass? AbilityOverride;

		// ---- Lineage ----
		public bool PendingHeirChoice = true;
		public List<HeirData> HeirOptions = new();
		/// <summary>1.3.3, Heraldry Hall: this generation's free reroll of the candidates has been used.</summary>
		public bool HeirRerollUsed;
		public List<AncestorRecord> Ancestors = new();

		// ---- Meta progression ----
		public int[] Upgrades = new int[(int)UpgradeType.Count];
		public HashSet<string> UnlockedKits = new();
		/// <summary>1.3.3: unlocked classes the family has taken out of the heir pool (chosen on the Skill Tree).</summary>
		public HashSet<string> PoolOff = new();
		public HashSet<int> Trophies = new();
		/// <summary>
		/// 1.3.4: floor charts bought from the Cartographer since the last return from the Depths (their scrolls stay
		/// rolled up until then), and whether the Atlas was pinned in that time.
		/// </summary>
		public HashSet<int> ChartsTaken = new();
		public bool AtlasTaken;
		public HashSet<string> InitializedWorlds = new();

		// ---- Current descent ----
		public bool InRun;
		public int RunFloor;
		/// <summary>1.3.3: the difficulty this family descends at, chosen at the Gatekeeper.</summary>
		public DungeonDifficulty ChosenDifficulty;
		public bool SecondWindUsed;
		public bool RevealNextFloor;
		public bool ChartActive;
		public float BloodDebt;
		public HashSet<int> VisitedRooms = new();

		/// <summary>1.3.4, family-wide (survives every heir): rooms explored on each floor (index = floor), for the charts.</summary>
		public int[] RoomsExplored = new int[8];
		/// <summary>1.3.4, family-wide: room kinds set foot in, per floor (floor * 16 + kind), for the charts.</summary>
		public HashSet<int> KindsSeen = new();

		/// <summary>Distinct room kinds seen on <paramref name="floor"/> (0 = on any floor).</summary>
		public int KindsSeenOn(int floor) => floor == 0
			? KindsSeen.Select(k => k % 16).Distinct().Count()
			: KindsSeen.Count(k => k / 16 == floor);
		public HashSet<int> UsedShrines = new();
		private int visitedSeed;

		// ---- Runtime ----
		public float Charge = 100f;
		public bool AbilityOn;
		public float GoldFind = 1f;
		public float ArmorGoldBonus;
		/// <summary>1.3.6: Medium armour pieces each add 5% ability charge rate (set by ArmourSets every frame).</summary>
		public float ArmourChargeBonus;
		public float QuakeCounter;
		public bool PendingWipeConfirm;
		public int PendingEvolutionSlot = -1;

		// ---- Room-clear rewards (pick one of three) ----
		public int[] RunBoons = new int[(int)BoonStat.Count];
		public int PendingRoomRewards;
		public bool RewardOffered;
		/// <summary>
		/// 1.3.4: the bell. Muted, room rewards stack quietly behind a bell widget (bottom right, with a count) instead of
		/// popping up; clicking the widget opens the choice (RewardsOpen) until the stack is empty. Saved.
		/// </summary>
		public bool RewardsMuted;
		public bool RewardsOpen;
		/// <summary>The three cards on offer after a room clear (see LegacyPlayer.Rewards.cs).</summary>
		public RewardCard[] OfferedCards = new RewardCard[3];
		/// <summary>Bumped whenever a new set of cards is rolled, so the UI knows to rebuild.</summary>
		public int OfferSerial;
		public int PendingEvolutionType;
		public RiftPlan HoverRift;
		public bool HoverShrine;
		public bool HoverForge;
		public bool HoverMoonPortal;
		public bool HoverCourtPortal, HoverCourtReturn;
		/// <summary>1.4: the Colosseum's portal in the white cave, and its way back.</summary>
		public bool HoverColosseum, HoverColosseumReturn;
		public bool HoverMoonReturn;
		public bool HoverSea;
		public bool HoverSeaReturn;
		public bool InteractInRange;
		private RunEnd? pendingEnd;
		/// <summary>The fallen heir's epitaph, for the death screen. Not saved.</summary>
		public DeathRecord LastDeath;
		/// <summary>Random boons granted at the start of the next descent (quest rewards, retirement). Saved.</summary>
		public int PendingBlessings;
		/// <summary>1.3.5: how many of <see cref="PendingBlessings"/> a retirement left, and who retired. Saved.</summary>
		public int PendingRetireBlessings;
		public string RetiredBy = "";
		/// <summary>1.3.5: the boons this descent started with from the family's blessings (shown apart from earned ones).</summary>
		public int[] LineBoons = new int[(int)BoonStat.Count];
		/// <summary>1.3.5: how many of <see cref="LineBoons"/> came from a retirement, and whose.</summary>
		public int LineFromRetire;
		public string LineRetiredBy = "";

		/// <summary>
		/// 1.3.5: a random id for this character, made once and saved with it. The Exchange Chest tags deposits with it,
		/// so two characters who happen to share a name never share each other's deposits.
		/// </summary>
		public string CharacterId = "";

		/// <summary>The local character's id, made on first use.</summary>
		public string EnsureCharacterId()
		{
			if (string.IsNullOrEmpty(CharacterId))
				CharacterId = Guid.NewGuid().ToString("N");
			return CharacterId;
		}

		/// <summary>The first few characters of an id, to tell same-named characters apart in a tooltip.</summary>
		public static string ShortId(string id) => string.IsNullOrEmpty(id) ? "" : "#" + id[..Math.Min(4, id.Length)];
		public int RunRoomsCleared;
		/// <summary>The Runeweaver's current travelling stock (a seed) and which of its runes are sold. Saved.</summary>
		public int RuneStockSeed;
		/// <summary>Every purchase from the Runeweaver's stock, by entry index (an entry appears once per copy bought).</summary>
		public List<int> RuneStockSold = new();

		/// <summary>1.3.4: copies of stock entry <paramref name="i"/> still for sale.</summary>
		public int RuneStockLeft(int i) => RuneStock.Quantity(RuneStockSeed, i) - RuneStockSold.Count(x => x == i);
		public int RunGuardians;
		private int riftCooldown;
		private bool rightWasHeld;
		private int retreatConfirm;
		/// <summary>1.3.4.1: the gold rift home takes a second right-click (except on the last floor).</summary>
		private int homeConfirm;
		private int abilityTapCooldown;
		private long stashedCoins;
		private bool refill;
		private readonly Dictionary<RuneType, int> runeCooldowns = new();

		public const float MaxCharge = 100f;
		public const int InteractRange = 10 * 16;

		/// <summary>1.3: every heir starts with 60 max mana (vanilla's 20 + 40), so 16-mana spells like the Grey Zapinator work.</summary>
		public const int BaselineManaBonus = 40;

		/// <summary>No trait can push max mana below this.</summary>
		public const int MinimumMana = 40;

		public HeirClass AbilityClass => AbilityOverride ?? Class;
		public ClassInfo ClassInfo => ClassDefs.Get(Class);
		public ClassInfo AbilityInfo => ClassDefs.Get(AbilityClass);
		public string HeirTitle => Heir == null ? Player.name : Heir.FullName;
		public string ClassName => Kit?.Name ?? ClassInfo.Name;

		/// <summary>
		/// 1.3 rework. The Depths grow tougher only as the family earns guardian trophies: +8% enemy life per trophy, so
		/// at most +40% with all five. Skill-tree upgrades no longer feed it, so every upgrade you buy is a real gain
		/// rather than being taxed back by tougher enemies (that compounding was what made reruns feel exponential).
		/// Each floor also caps the multiplier (see <see cref="DepthsSystem.FloorLifeCap"/>). Locked in when a descent starts.
		/// </summary>
		public float EnemyLifeScaling => 1f + TrophyLifeStep * Math.Min(Trophies.Count, FloorDefs.Count);

		public const float TrophyLifeStep = 0.08f;

		public int TollPercent
		{
			get {
				int baseToll = TerralayerConfig.Instance.TollPercent - 8 * Upgrades[(int)UpgradeType.TollRelief];
				if (TerralayerWorld.Instance.LayoutPinned)
					baseToll += TerralayerConfig.Instance.PinnedLayoutExtraToll;
				return Math.Clamp(baseToll, 0, 100);
			}
		}

		/// <summary>Coins in the safe are tolled at half the purse rate.</summary>
		public int SafeTollPercent => TollPercent / 2;

		public override void Initialize()
		{
			UnlockedKits = new HashSet<string>(ClassKits.All.Where(ClassKits.IsStarter).Select(k => k.Key));
		}

		// ------------------------------------------------------------------ save / load

		public override void SaveData(TagCompound tag)
		{
			if (Heir != null)
				tag["heir"] = Heir.Save();
			tag["generation"] = Generation;
			tag["abilityOverride"] = AbilityOverride.HasValue ? (int)AbilityOverride.Value : -1;
			tag["pending"] = PendingHeirChoice;
			tag["heirRerollUsed"] = HeirRerollUsed;
			tag["heirDescents"] = HeirDescents;
			tag["difficulty"] = (byte)ChosenDifficulty;
			tag["options"] = HeirOptions.Select(o => o.Save()).ToList();
			tag["ancestors"] = Ancestors.Select(a => a.Save()).ToList();
			tag["upgrades"] = Upgrades;
			tag["unlockedKits"] = UnlockedKits.ToList();
			tag["poolOff"] = PoolOff.ToList();
			tag["trophies"] = Trophies.ToList();
			tag["chartsTaken"] = ChartsTaken.ToList();
			tag["atlasTaken"] = AtlasTaken;
			tag["worlds"] = InitializedWorlds.ToList();
			tag["revealNext"] = RevealNextFloor;
			tag["blessings"] = PendingBlessings;
			tag["retireBlessings"] = PendingRetireBlessings;
			tag["retiredBy"] = RetiredBy ?? "";
			tag["charId"] = EnsureCharacterId();
			tag["runeStock"] = RuneStockSeed;
			tag["rewardsMuted"] = RewardsMuted;
			tag["roomsExplored"] = RoomsExplored.ToList();
			tag["kindsSeen"] = KindsSeen.ToList();
			tag["runeSold"] = RuneStockSold;
			tag["demonHeart"] = DemonHeart;
			SaveVault(tag);
		}

		public override void LoadData(TagCompound tag)
		{
			// Every field loads on its own: a field saved in an older format must never take the rest down with it.
			Heir = Safe(() => tag.ContainsKey("heir") ? HeirData.Load(tag.GetCompound("heir")) : null, null);
			Generation = Safe(() => tag.GetInt("generation"), 0);
			int ov = Safe(() => tag.ContainsKey("abilityOverride") ? tag.GetInt("abilityOverride") : -1, -1);
			AbilityOverride = ov >= 0 && ov < (int)HeirClass.Count ? (HeirClass)ov : null;
			PendingHeirChoice = Safe(() => !tag.ContainsKey("pending") || tag.GetBool("pending"), true) || Heir == null;
			HeirOptions = Safe(() => tag.GetList<TagCompound>("options").Select(HeirData.Load).ToList(), new List<HeirData>());
			HeirRerollUsed = tag.GetBool("heirRerollUsed");
			HeirDescents = Safe(() => tag.GetInt("heirDescents"), 0);
			ChosenDifficulty = (DungeonDifficulty)Math.Min((int)Safe(() => tag.GetByte("difficulty"), (byte)0), (int)DungeonDifficulty.Master);
			Ancestors = Safe(() => tag.GetList<TagCompound>("ancestors").Select(AncestorRecord.Load).ToList(), new List<AncestorRecord>());
			int[] saved = Safe(() => tag.GetIntArray("upgrades"), Array.Empty<int>());
			Upgrades = new int[(int)UpgradeType.Count];
			Array.Copy(saved, Upgrades, Math.Min(saved.Length, Upgrades.Length));
			foreach (string k in Safe(() => tag.GetList<string>("unlockedKits"), (IList<string>)new List<string>()))
				if (ClassKits.Get(k) != null)
					UnlockedKits.Add(k);
			// The heir pool. Saves from before 1.3.3 start as the old rule left them: a class upgraded past is out.
			PoolOff = tag.ContainsKey("poolOff")
				? new HashSet<string>(Safe(() => tag.GetList<string>("poolOff"), (IList<string>)new List<string>()))
				: new HashSet<string>(UnlockedKits.Where(key => ClassKits.All.Any(k => k.Parent == key && UnlockedKits.Contains(k.Key))));
			Trophies = new HashSet<int>(Safe(() => tag.GetList<int>("trophies"), (IList<int>)new List<int>()));
			ChartsTaken = new HashSet<int>(Safe(() => tag.GetList<int>("chartsTaken"), (IList<int>)new List<int>()));
			AtlasTaken = Safe(() => tag.GetBool("atlasTaken"), false);
			InitializedWorlds = new HashSet<string>(Safe(() => tag.GetList<string>("worlds"), (IList<string>)new List<string>()));
			RevealNextFloor = Safe(() => tag.GetBool("revealNext"), false);
			PendingBlessings = Safe(() => tag.GetInt("blessings"), 0);
			PendingRetireBlessings = Math.Min(PendingBlessings, Safe(() => tag.GetInt("retireBlessings"), 0));
			RetiredBy = Safe(() => tag.GetString("retiredBy"), "") ?? "";
			CharacterId = Safe(() => tag.GetString("charId"), "") ?? "";
			EnsureCharacterId();
			RuneStockSeed = Safe(() => tag.GetInt("runeStock"), 0);
			RewardsMuted = Safe(() => tag.GetBool("rewardsMuted"), false);
			var explored = Safe(() => tag.GetList<int>("roomsExplored").ToList(), new List<int>());
			for (int i = 0; i < RoomsExplored.Length && i < explored.Count; i++)
				RoomsExplored[i] = explored[i];
			KindsSeen = Safe(() => tag.GetList<int>("kindsSeen").ToHashSet(), new HashSet<int>());
			RuneStockSold = Safe(() => tag.GetList<int>("runeSold").ToList(), new List<int>());
			DemonHeart = Safe(() => tag.GetBool("demonHeart"), false);
			if (RuneStockSeed == 0)
				RefreshRuneStock(quiet: true);
			LoadVault(tag);
		}

		private T Safe<T>(Func<T> read, T fallback)
		{
			try {
				return read();
			}
			catch (Exception e) {
				Mod.Logger.Warn($"Skipped an unreadable Terralayer save field: {e.Message}");
				return fallback;
			}
		}

		// ---- Multiplayer sync ----
		// Only the owning client knows the whole heir (traits, upgrades, boons), so it sends the results other machines
		// need: the server reads gold find / class / run state on kills, other clients draw ability visuals.
		private float netGoldFind = 1f;

		public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
		{
			ModPacket p = TerralayerNet.StartPlayerSync(Player.whoAmI);
			p.Write((byte)Class);
			p.Write((short)(AbilityOverride.HasValue ? (int)AbilityOverride.Value : -1));
			p.Write(GoldFind);
			p.Write(InRun);
			p.Write((byte)RunFloor);
			p.Write(AbilityOn);
			p.Write(CharacterId ?? "");
			p.Write(SecretFlags());
			p.Send(toWho, fromWho);
		}

		/// <summary>
		/// 1.3.5: the secret milestones the server checks for other players (the Golden Bug Net's golden critters need
		/// MetAngler; the prismatic rift needs the Rod of Discord). They used to stay on the owner's machine, so on a
		/// server no golden critter ever appeared.
		/// </summary>
		private byte SecretFlags()
		{
			var sp = Player.GetModPlayer<Secrets.SecretPlayer>();
			return (byte)((sp.MetAngler ? 1 : 0) | (sp.RodOfDiscord ? 2 : 0) | (DemonHeart ? 4 : 0)); // 1.4: the Demon Heart's slot
		}

		private byte lastSecretFlags;

		public void ReceiveSync(BinaryReader r)
		{
			var cls = (HeirClass)r.ReadByte();
			short over = r.ReadInt16();
			float gold = r.ReadSingle();
			bool inRun = r.ReadBoolean();
			int floor = r.ReadByte();
			bool on = r.ReadBoolean();
			string id = r.ReadString();
			byte secrets = r.ReadByte();
			if (Player.whoAmI == Main.myPlayer)
				return; // never let an echo overwrite our own state
			var sp = Player.GetModPlayer<Secrets.SecretPlayer>();
			sp.MetAngler = (secrets & 1) != 0;
			sp.RodOfDiscord = (secrets & 2) != 0;
			DemonHeart = (secrets & 4) != 0;
			// The server keeps the first id a client gives for its slot (the Exchange Chest purges by it).
			if (Main.netMode != NetmodeID.Server || string.IsNullOrEmpty(CharacterId))
				CharacterId = id;
			Heir ??= new HeirData();
			Heir.Class = cls;
			AbilityOverride = over < 0 ? null : (HeirClass)over;
			netGoldFind = GoldFind = gold;
			InRun = inRun;
			RunFloor = floor;
			AbilityOn = on;
		}

		public override void CopyClientState(ModPlayer targetCopy)
		{
			var c = (LegacyPlayer)targetCopy;
			c.Heir ??= new HeirData();
			c.Heir.Class = Class;
			c.AbilityOverride = AbilityOverride;
			c.GoldFind = GoldFind;
			c.InRun = InRun;
			c.RunFloor = RunFloor;
			c.AbilityOn = AbilityOn;
			c.CharacterId = CharacterId;
			c.lastSecretFlags = SecretFlags();
		}

		public override void SendClientChanges(ModPlayer clientPlayer)
		{
			var c = (LegacyPlayer)clientPlayer;
			if (c.Class != Class || c.AbilityOverride != AbilityOverride || Math.Abs(c.GoldFind - GoldFind) > 0.001f
				|| c.InRun != InRun || c.RunFloor != RunFloor || c.AbilityOn != AbilityOn || c.CharacterId != CharacterId
				|| c.lastSecretFlags != SecretFlags())
				SyncPlayer(-1, Main.myPlayer, false);
		}

		// ------------------------------------------------------------------ entering a world

		public override void ModifyStartingInventory(IReadOnlyDictionary<string, List<Item>> itemsByMod, bool mediumCoreDeath)
		{
			foreach (List<Item> list in itemsByMod.Values)
				list.Clear();
		}

		public override void OnEnterWorld()
		{
			if (!TerralayerWorld.Active)
				return;
			string id = TerralayerWorld.Instance.WorldId;
			if (InitializedWorlds.Contains(id)) {
				MoveSafeRunesToVault(); // 1.3.5: the safe holds money only
				// 1.3.5: heirs who died or retired while away (another world, a lost packet) lose their Exchange Chest deposits.
				ExchangeChest.HeirsGone(Player, PendingHeirChoice ? Generation + 1 : Generation);
				// 1.3.3: arriving without a weapon used to hand out the whole kit again (weapon, armor, potions): a free
				// kit, fusable and sellable, every time you rejoined. Now it's just the spare weapon (RearmIfEmptyHanded).
				if (Heir != null && !PendingHeirChoice && !Player.inventory.Any(i => RefinedWeapon.Of(i) != null))
					RearmIfEmptyHanded();
				if (Heir != null && !InRun)
					EquipHook();
				if (Heir != null && !PendingHeirChoice)
					EnsureInnateAccessories();
				return;
			}
			if (CarriesAnything())
				PendingWipeConfirm = true;
			else
				AcceptWorld();
		}

		private bool CarriesAnything()
		{
			bool Any(Item[] items) => items.Any(i => i != null && !i.IsAir);
			return Any(Player.inventory) || Any(Player.armor) || Any(Player.dye) || Any(Player.miscEquips) || Any(Player.miscDyes)
				|| Any(Player.bank.item) || Any(Player.bank2.item) || Any(Player.bank3.item) || Any(Player.bank4.item)
				|| Player.ConsumedLifeCrystals > 0 || Player.ConsumedLifeFruit > 0 || Player.ConsumedManaCrystals > 0;
		}

		public void AcceptWorld()
		{
			PendingWipeConfirm = false;
			Wipe(keepCoins: false, keepBankCoins: false);
			Player.ConsumedLifeCrystals = 0;
			Player.ConsumedLifeFruit = 0;
			Player.ConsumedManaCrystals = 0;
			Player.extraAccessory = false;
			Player.difficulty = PlayerDifficultyID.SoftCore;
			InitializedWorlds.Add(TerralayerWorld.Instance.WorldId);
			if (Heir == null)
				PendingHeirChoice = true;
			else if (!PendingHeirChoice)
				GiveKit();
		}

		/// <summary>
		/// Empties inventory, every equipment loadout, modded accessory slots and banks; dismisses minions and pets and
		/// clears buffs. Coins (and runes) can be kept.
		/// 1.3.4: <paramref name="keepCosmetics"/> keeps vanity and dyes (worn, carried, in a loadout or in the safe) for
		/// the next heir: looks are the family's, not the heir's. Only true vanity counts: real armour or accessories
		/// parked in a vanity slot are still cleared, so those slots can't smuggle gear between heirs.
		/// </summary>
		public void Wipe(bool keepCoins, bool keepRunes = false, bool keepBankCoins = true, bool keepCosmetics = false)
		{
			// (Every TurnToAir here is a full reset: the plain one leaves the old item's headSlot/bodySlot/legSlot behind,
			// and vanilla draws armour straight from those, so a wiped heir's successor appeared to wear the old armour.)
			bool Keep(Item i) => keepCosmetics && IsCosmetic(i);
			for (int i = 0; i < Player.inventory.Length; i++) {
				Item it = Player.inventory[i];
				if (keepCoins && Coins.ValueOf(it) > 0)
					continue;
				if (keepBankCoins && Secrets.EternalItem.Is(it))
					continue; // secret-quest rewards stay with the family
				if (keepRunes && IsRune(it))
					continue;
				if (Keep(it))
					continue;
				it.TurnToAir(fullReset: true);
			}
			WipeEquipment(Player.armor, Player.dye, Keep);
			foreach (Item i in Player.miscEquips)
				i.TurnToAir(fullReset: true);
			foreach (Item i in Player.miscDyes)
				if (!Keep(i))
					i.TurnToAir(fullReset: true);
			// The safe keeps the family's coins through every heir (and vanity and dyes, with keepCosmetics). Anything else
			// in it doesn't. 1.3.5: runes no longer survive in the safe; the Rune Vault at the Runeforge keeps them.
			foreach (Item[] bank in Coins.Banks(Player))
				foreach (Item i in bank)
					if (!keepBankCoins || Coins.ValueOf(i) == 0 && !Keep(i))
						i.TurnToAir(fullReset: true);
			if (!keepBankCoins)
				RuneVault.Clear(); // a new world starts the family over: the vault goes with the safe
			foreach (EquipmentLoadout loadout in Player.Loadouts)
				WipeEquipment(loadout.Armor, loadout.Dye, Keep);
			ClearModdedAccessorySlots(keepCosmetics);
			Player.trashItem.TurnToAir(fullReset: true);
			if (Player.whoAmI == Main.myPlayer && !Main.mouseItem.IsAir && Coins.ValueOf(Main.mouseItem) == 0 && !Keep(Main.mouseItem))
				Main.mouseItem.TurnToAir(fullReset: true);

			// Summons and pets outlive their items unless dismissed.
			foreach (Projectile proj in Main.ActiveProjectiles)
				if (proj.owner == Player.whoAmI && (proj.minion || proj.sentry || Main.projPet[proj.type]))
					proj.Kill();
			for (int b = Player.buffType.Length - 1; b >= 0; b--)
				if (Player.buffType[b] > 0)
					Player.DelBuff(b);
			// 1.3.6: Wardrobe looks unlock per heir.
			Player.GetModPlayer<ArmourSets>().Wardrobe.Clear();
			// 1.4: the Demon Heart's extra slot is the heir's, lost with everything else (its contents went above).
			DemonHeart = false;
		}

		/// <summary>
		/// Armour and accessory slots 0-9 are always cleared; the vanity slots (10-19) keep true vanity when
		/// <paramref name="keep"/> says so, and dye slots keep their dyes.
		/// </summary>
		private static void WipeEquipment(Item[] armor, Item[] dye, Func<Item, bool> keep)
		{
			for (int s = 0; s < armor.Length; s++)
				if (s < 10 || !keep(armor[s]))
					armor[s].TurnToAir(fullReset: true);
			foreach (Item d in dye)
				if (!keep(d))
					d.TurnToAir(fullReset: true);
		}

		/// <summary>Vanity clothing, vanity accessories, dyes and hair dyes.</summary>
		public static bool IsCosmetic(Item i) => i != null && !i.IsAir && (i.vanity || i.dye > 0 || i.hairDye >= 0);

		/// <summary>Weapon runes, armour runes and sealed Rune Pouches: what the Rune Vault holds (and the safe did, before 1.3.5).</summary>
		/// <summary>What the Rune Vault keeps and a living heir carries home: runes, pouches, and (1.3.6) Sigils and Essence.</summary>
		public static bool IsRune(Item i) => i != null && !i.IsAir && (i.ModItem is RuneItem || i.ModItem is ArmorRuneItem || i.ModItem is RunePouch || i.ModItem is UniqueRuneItem
			|| i.ModItem is SigilItem || i.ModItem is RuneEssence);

		/// <summary>Extra accessory slots added by other mods live outside the vanilla arrays.</summary>
		private void ClearModdedAccessorySlots(bool keepCosmetics)
		{
			try {
				Type t = typeof(ModPlayer).Assembly.GetType("Terraria.ModLoader.Default.ModAccessorySlotPlayer");
				MethodInfo get = typeof(Player).GetMethods().First(m => m.Name == "GetModPlayer" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
				object slots = get.MakeGenericMethod(t).Invoke(Player, null);
				foreach (string name in new[] { "exAccessorySlot", "exDyesAccessory" })
					if (t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(slots) is Item[] items)
						foreach (Item i in items)
							if (!(keepCosmetics && IsCosmetic(i)))
								i?.TurnToAir(fullReset: true);
				// Each equipment loadout keeps its own copy of those slots; left alone, old gear came back (and kept
				// working) after a death.
				if (t.GetField("exLoadouts", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(slots) is Array loadouts)
					foreach (object l in loadouts)
						foreach (string prop in new[] { "ExAccessorySlot", "ExDyesAccessory" })
							if (l?.GetType().GetProperty(prop)?.GetValue(l) is Item[] copy)
								foreach (Item i in copy)
									if (!(keepCosmetics && IsCosmetic(i)))
										i?.TurnToAir(fullReset: true);
			}
			catch (Exception e) {
				Mod.Logger.Debug("Couldn't clear modded accessory slots: " + e.Message);
			}
		}

		/// <summary>The Runeweaver moves on to new stock (after each descent, or a death).</summary>
		public void RefreshRuneStock(bool quiet = false)
		{
			RuneStockSeed = Main.rand.Next(1, int.MaxValue);
			RuneStockSold.Clear();
			if (!quiet && TerralayerWorld.Instance.HasBuilt("Sanctum"))
				Main.NewText(Loc.T("The Runeweaver has new runes in stock."), new Color(200, 160, 255));
		}

		public override void PostBuyItem(NPC vendor, Item[] shopInventory, Item item)
		{
			if (item.ModItem is Content.Items.ClassWrit) {
				BoughtWrit(item);
				return;
			}
			if (vendor.type == ModContent.GetInstance<Content.NPCs.Runeweaver>().Type && (item.ModItem is RuneItem || item.ModItem is ArmorRuneItem || item.ModItem is SigilItem)) {
				List<Item> stock = RuneStock.Generate(RuneStockSeed);
				Content.NPCs.Runeweaver.SetShopStock(item, -1); // the copy you bought isn't on a shelf any more
				for (int i = 0; i < stock.Count; i++)
					if (RuneStockLeft(i) > 0 && RuneStock.Same(stock[i], item)) {
						RuneStockSold.Add(i);
						int left = RuneStockLeft(i);
						// Count the shelf down, and empty it when the last copy goes.
						for (int s = 0; s < shopInventory.Length; s++)
							if (shopInventory[s] != null && !shopInventory[s].IsAir && RuneStock.Same(shopInventory[s], stock[i])) {
								if (left <= 0)
									shopInventory[s].TurnToAir(fullReset: true);
								else
									Content.NPCs.Runeweaver.SetShopStock(shopInventory[s], left);
								break;
							}
						break;
					}
			}
			var r = RefinedWeapon.Of(item);
			if (r != null)
				r.Bought = true; // can't be fed into another copy to refine it
		}

		// ------------------------------------------------------------------ stats

		public override void ModifyMaxStats(out StatModifier health, out StatModifier mana)
		{
			health = StatModifier.Default;
			mana = StatModifier.Default;
			if (!TerralayerWorld.Active)
				return;

			health.Base += 15 * Upgrades[(int)UpgradeType.Vitality] + 10 * Trophies.Count + 15 * RunBoons[(int)BoonStat.Life];
			mana.Base += BaselineManaBonus + 20 * Upgrades[(int)UpgradeType.Arcana] + 20 * RunBoons[(int)BoonStat.Mana];

			float lifeMult = 1f + 0.05f * Upgrades[(int)UpgradeType.LegacyOfKings] + ClassDefs.LifeDelta(Class) - BloodDebt;
			float manaMult = 1f;
			foreach (HeirTrait t in Traits) {
				lifeMult += t switch { HeirTrait.GlassBones => -0.35f, HeirTrait.CursedPurse => -0.15f, _ => 0f };
				if (t == HeirTrait.FrailMind)
					manaMult -= 0.5f;
			}
			health *= Math.Max(0.25f, lifeMult);
			mana *= manaMult;
		}

		public override void ResetEffects()
		{
			GoldFind = 1f;
			ArmorGoldBonus = 0f;
			ArmourChargeBonus = 0f;
			ResetTrials();
		}

		public override void PostUpdateEquips()
		{
			if (!TerralayerWorld.Active)
				return;

			// Permanent Night Owl: the Depths are dark enough without fumbling for torches.
			Player.nightVision = true;

			// 1.3.3: at the homestead you always have vanilla's DPS Meter readout (for testing on the target dummies).
			if (!InRun && TerralayerWorld.Instance.InLobby(Player.Center.ToTileCoordinates()))
				Player.accDreamCatcher = true;

			ClassDefs.ApplyPassive(Player, Class);
			if (AbilityOn)
				ClassDefs.ApplySustained(Player, AbilityClass);
			ApplyAbilityEffects();
			float ignoredLife = 0f, ignoredMana = 0f;
			foreach (HeirTrait t in Traits)
				TraitDefs.Apply(Player, t, ref ignoredLife, ref ignoredMana);

			Player.GetDamage(DamageClass.Generic) += 0.05f * Upgrades[(int)UpgradeType.Might]
				+ 0.05f * Upgrades[(int)UpgradeType.LegacyOfKings] + 0.02f * Trophies.Count;
			Player.statDefense += 2 * Upgrades[(int)UpgradeType.Bulwark];
			Player.moveSpeed += 0.04f * Upgrades[(int)UpgradeType.Fleetfoot];

			// Every heir can cast their starting spell a few times, whatever their traits (a Frail Mind used to leave a
			// Zapper unable to fire its Grey Zapinator at all).
			if (Player.statManaMax2 < MinimumMana)
				Player.statManaMax2 = MinimumMana;

			// 1.3.3: no fall damage at the homestead (or anywhere outside a descent): you can't kill yourself in spawn.
			if (!InRun || TerralayerWorld.Instance.InLobby(Player.Center.ToTileCoordinates()))
				Player.noFallDmg = true;

			// Wings are a luxury down here: about a third of their usual flight time.
			if (Player.wingTimeMax > 0)
				Player.wingTimeMax = Math.Max(20, (int)(Player.wingTimeMax * 0.35f));

			float boonGold = 0f;
			Boons.Apply(Player, RunBoons, ref boonGold);
			// Other machines can't compute this (no traits/upgrades/boons here): use what the owner sent.
			if (Main.netMode != NetmodeID.SinglePlayer && Player.whoAmI != Main.myPlayer) {
				GoldFind = netGoldFind;
				return;
			}
			GoldFind = 1f + (Heir?.GoldBonus ?? 0f) + 0.08f * Upgrades[(int)UpgradeType.Fortune] + ArmorGoldBonus + boonGold
				+ (Class == HeirClass.Spelunker ? SpelunkerGold : 0f) + (GoldRushTicks > 0 ? GoldRushGold : 0f);
		}

		public override void UpdateLifeRegen()
		{
			if (TerralayerWorld.Active && Traits.Contains(HeirTrait.Hemophiliac) && Player.lifeRegen > 0)
				Player.lifeRegen = 0;
		}

		/// <summary>
		/// No natural life regeneration in the Depths' world: life comes back from restoration rewards, potions and
		/// regeneration effects (buffs, accessories, runes, boons).
		/// </summary>
		public override void NaturalLifeRegen(ref float regen)
		{
			if (TerralayerWorld.Active)
				regen = 0f;
		}

		/// <summary>Hemophiliac heirs get less out of every heal.</summary>
		public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
		{
			if (TerralayerWorld.Active && Traits.Contains(HeirTrait.Hemophiliac))
				healValue = (int)(healValue * 0.8f);
		}

		public override void ModifyHurt(ref Player.HurtModifiers modifiers)
		{
			if (!TerralayerWorld.Active)
				return;
			if (Traits.Contains(HeirTrait.Brittle))
				modifiers.FinalDamage *= 1.25f;
			float cap = HitCap(modifiers.DamageSource);
			// 1.3.3: harder descents let more of each hit through (never past 90%: still no one-shots but champions').
			if (cap > 0f && InRun)
				cap = Math.Min(0.9f, cap * DifficultyDefs.HitCapScale(DepthsSystem.Instance.Difficulty));
			if (cap > 0f)
				modifiers.SetMaxDamage(Math.Max(1, (int)(Player.statLifeMax2 * cap)));
		}

		/// <summary>
		/// 1.3: during a descent nothing but a champion can one-shot you. A regular room enemy (or its projectile) takes
		/// at most the floor's hit share of your max life (30% on floor 1 up to 55% on floor 5); guardians, their
		/// minions, traps and lava at most the floor's boss share (50-65%). Champions are exempt (not the Colosseum's
		/// Paladins, which take the boss share). Returns 0 for no cap.
		/// </summary>
		private float HitCap(PlayerDeathReason source)
		{
			// 1.3.3, the Empress's Court: by night her hits take at most 55% of your life, by day (enraged) 75%. In
			// vanilla the daytime Empress kills in one hit; here it takes two.
			var court = Secrets.EmpressCourt.Instance;
			if (court.Active && Secrets.EmpressCourt.InCourt(Player.Center))
				return court.Daytime ? 0.75f : 0.55f;
			if (!InRun)
				return 0f;
			FloorBand band = FloorBalance.For(DepthsSystem.Instance.Floor);
			if (source.SourceNPCIndex >= 0 && source.SourceNPCIndex < Main.maxNPCs) {
				NPC npc = Main.npc[source.SourceNPCIndex];
				var g = npc.GetGlobalNPC<DepthsNPC>();
				// 1.4: a Master Destroyer's head kills on touch. The Colosseum's Paladins are champions with a
				// guardian's cap: they'd otherwise kill in one hit, with six of them at once.
				if (g.Champion && !g.Gladiator || MasterGuardian.OneShot(npc))
					return 0f;
				return g.FromDepths && !g.Guardian && !g.Mimic ? band.HitCap : band.BossHitCap;
			}
			if (source.SourceProjectileLocalIndex >= 0 && source.SourceProjectileLocalIndex < Main.maxProjectiles) {
				var g = Main.projectile[source.SourceProjectileLocalIndex].GetGlobalProjectile<DepthsProjectile>();
				if (g.FromChampion)
					return 0f;
				return g.FromRoomEnemy ? band.HitCap : band.BossHitCap;
			}
			return band.BossHitCap;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (!TerralayerWorld.Active || target.friendly || target.lifeMax <= 5)
				return;
			if (target.life <= 0 && Traits.Contains(HeirTrait.Bloodthirsty))
				Player.Heal(5);
			OnAbilityHit(target, damageDone);
		}

		// Charge comes from your own weapons and minions only. (1.3.3) It used to come from every hit, so an ability's
		// own projectiles refilled it: three Spirit Pack wolves biting for ten seconds earned more than the 50 charge
		// the pack cost, and a Beastmaster could keep it up forever. Aegis Charge's hits (ApplyDamageToNPC) and any
		// projectile an ability spawned now earn nothing.
		public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) => GainCharge(target, damageDone);

		public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (!AbilityProjectile.Is(proj))
				GainCharge(target, damageDone);
		}

		/// <summary>1.3.3: charge from hits halved (2% of damage dealt, at most 1.5 a hit; was 4% and 3), so abilities take twice as long to build.</summary>
		public const float ChargePerDamage = 0.02f, ChargePerHitCap = 1.5f;

		private void GainCharge(NPC target, int damageDone)
		{
			if (!TerralayerWorld.Active || target.friendly || target.lifeMax <= 5 || AbilityOn)
				return;
			float rate = (1f + 0.15f * Upgrades[(int)UpgradeType.ChargeMastery] + ArmourChargeBonus) * (ClarityTicks > 0 ? ClarityRate : 1f);
			Charge = Math.Min(MaxCharge, Charge + Math.Min(ChargePerHitCap, damageDone * ChargePerDamage) * rate);
		}

		public bool RuneReady(RuneType type, int cooldownTicks)
		{
			runeCooldowns.TryGetValue(type, out int until);
			if (Main.GameUpdateCount < until)
				return false;
			runeCooldowns[type] = (int)Main.GameUpdateCount + cooldownTicks;
			return true;
		}

		// ------------------------------------------------------------------ per tick

		public override void PostUpdate()
		{
			if (!TerralayerWorld.Active)
				return;
			// Permanent Shine (same glow as the potion).
			Lighting.AddLight(Player.Center, 0.8f, 0.95f, 1f);
			if (Traits.Contains(HeirTrait.NightEyes))
				Lighting.AddLight(Player.Center, 0.8f, 0.8f, 1f);
			UpdateCharge();

			if (Player.whoAmI != Main.myPlayer)
				return;

			if (refill && !Player.dead) {
				refill = false;
				Player.statLife = Player.statLifeMax2;
				Player.statMana = Player.statManaMax2;
			}

			// Run endings happen here, outside the item-use update, so nothing equipped lingers.
			if (pendingEnd.HasValue) {
				RunEnd how = pendingEnd.Value;
				pendingEnd = null;
				FinishRun(how);
			}

			UpdateAbilities();
			UpdateHooks();
			UpdateExchange();
			UpdateTrials();
			if (Content.Buffs.LineBlessing.Shown(this))
				Player.AddBuff(ModContent.BuffType<Content.Buffs.LineBlessing>(), 2);
			if (Main.GameUpdateCount % 15 == 0)
				MergeInventory();
			if (Main.GameUpdateCount % 60 == 0)
				RearmIfEmptyHanded();
			if (PendingRoomRewards > 0 && !RewardOffered && !Player.dead)
				RollRoomReward();
			TrackRun();
		}

		/// <summary>
		/// 1.3.5: the homestead runs like asphalt (vanilla's powerrun: 3.5x top speed, twice the braking) on any ground at
		/// home, so crossing the valley between buildings doesn't take a minute. Not on a run, not in the Moon arena,
		/// and not stacked on real asphalt.
		/// </summary>
		public override void PostUpdateRunSpeeds()
		{
			if (!TerralayerWorld.Active || InRun || Player.powerrun || Player.sticky || Player.velocity.Y != 0f || Player.mount.Active)
				return;
			if (!TerralayerWorld.Instance.OnHomestead(Player.Bottom.ToTileCoordinates()))
				return;
			Player.maxRunSpeed *= 3.5f;
			Player.runSlowdown *= 2f;
		}

		private bool exchangeHinted;

		/// <summary>1.3.5: the Exchange Chest is open: tag what we put in, and explain the rule once a session.</summary>
		private void UpdateExchange()
		{
			if (!ExchangeChest.Is(Player.chest))
				return;
			if (!exchangeHinted) {
				exchangeHinted = true;
				Main.NewText(Loc.T("The Exchange Chest: leave items here for another player to take. Whatever your heir leaves is lost if they die or retire before someone takes it. Coins, vanity and dyes are always safe."), new Color(230, 200, 140));
			}
			ExchangeChest.TagDeposits(Player, PendingHeirChoice ? Generation + 1 : Generation);
		}

		/// <summary>
		/// At home, alive, with an heir but no weapon at all (a lost save field, a wipe, anything): re-issue the kit.
		/// </summary>
		private void RearmIfEmptyHanded()
		{
			if (InRun || Player.dead || Heir == null || PendingHeirChoice || PendingWipeConfirm || pendingEnd.HasValue)
				return;
			if (Player.inventory.Any(i => RefinedWeapon.Of(i) != null) || RefinedWeapon.Of(Main.mouseItem) != null)
				return;
			Item weapon = Heir.CreateWeapon();
			RefinedWeapon.Of(weapon).Spare = true;
			Give(weapon);
			GiveAmmoFor(weapon);
			Main.NewText(Loc.T("{0} picks up a spare {1}.", HeirTitle, weapon.Name), ClassInfo.Color);
		}

		/// <summary>Sustained abilities drain charge. There's no passive refill: charge comes from hitting things and from restoration.</summary>
		private void UpdateCharge()
		{
			if (AbilityOn) {
				Charge -= AbilityInfo.Cost / 60f;
				if (Charge <= 0f || Player.dead) {
					Charge = Math.Max(0f, Charge);
					AbilityOn = false;
				}
				if (Main.rand.NextBool(3)) {
					Dust d = Dust.NewDustDirect(Player.position, Player.width, Player.height, DustID.GoldFlame);
					d.noGravity = true;
					d.velocity *= 0.4f;
				}
			}
			if (abilityTapCooldown > 0)
				abilityTapCooldown--;
		}

		/// <summary>
		/// Folds found duplicates into the weapon you already carry (+1 refinement), then maybe offers an evolution.
		/// Also fuses triples of identical runes. Local player only.
		/// </summary>
		private void MergeInventory()
		{
			var seen = new Dictionary<int, int>();
			for (int i = 0; i < 58; i++) {
				Item item = Player.inventory[i];
				if (RefinedWeapon.Of(item) == null)
					continue;
				if (!seen.TryGetValue(item.type, out int first)) {
					seen[item.type] = i;
					continue;
				}
				if (i == Player.selectedItem && Player.itemAnimation > 0)
					continue;

				if (RefinedWeapon.Of(Player.inventory[first]).Spare || RefinedWeapon.Of(item).Spare) {
					seen[item.type] = ResolveSpare(first, i);
					continue;
				}

				int target = first, material = i;
				if (!RefinedWeapon.CanMerge(Player.inventory[target], Player.inventory[material])) {
					(target, material) = (material, target);
					if (!RefinedWeapon.CanMerge(Player.inventory[target], Player.inventory[material]))
						continue; // e.g. a shop-bought copy, or already at max refinement
				}

				RefinedWeapon.Merge(Player.inventory[target], Player.inventory[material]);
				Player.inventory[material].TurnToAir(fullReset: true);
				seen[item.type] = target;
				var merged = RefinedWeapon.Of(Player.inventory[target]);
				string progress = merged.Level >= RefinedWeapon.MaxLevel ? "max" : $"{merged.Fusion}/{merged.Level}";
				CombatText.NewText(Player.Hitbox, RarityDefs.Color(merged.Rarity), Loc.T("Fused! {0} +{1} ({2})", Player.inventory[target].Name, merged.Level - 1, progress), true);
				SoundEngine.PlaySound(SoundID.Item37, Player.Center);

				// A coin-flip chance the merge can push the weapon to the next stage of its line - your choice.
				int stage = Loot.StageOf(Player.inventory[target].type);
				if (PendingEvolutionSlot < 0 && merged.EvolutionReady(Player.inventory[target]) && Main.rand.NextFloat() < RefinedWeapon.EvolveChance(stage)) {
					PendingEvolutionSlot = target;
					PendingEvolutionType = Player.inventory[target].type;
					SmithyEvolve = false;
					SoundEngine.PlaySound(SoundID.Item29, Player.Center);
				}
			}

			MergeAccessories(); // runes no longer fuse by themselves (1.3.6: they merge at the Runeforge, see RuneMerger)
		}

		/// <summary>
		/// 1.3.3: two copies of a weapon where one is a spare (see <see cref="RefinedWeapon.Spare"/>). A spare never fuses
		/// with anything: if it did, its free refinement could be turned into real refinement. When the other copy has at
		/// least as much invested (the heir's own weapon turning up), the spare is put away; otherwise both are left as
		/// they are. Returns the slot to treat as this type's first copy.
		/// </summary>
		private int ResolveSpare(int a, int b)
		{
			RefinedWeapon ra = RefinedWeapon.Of(Player.inventory[a]), rb = RefinedWeapon.Of(Player.inventory[b]);
			if (ra.Spare && rb.Spare) {
				Player.inventory[b].TurnToAir(fullReset: true);
				return a;
			}
			int spare = ra.Spare ? a : b, other = ra.Spare ? b : a;
			Item s = Player.inventory[spare], o = Player.inventory[other];
			if (RefinedWeapon.Of(o).TotalFusions < RefinedWeapon.Of(s).TotalFusions)
				return other;
			CombatText.NewText(Player.Hitbox, new Color(190, 190, 205), Loc.T("Your own {0} is back: the spare is put away", o.Name));
			s.TurnToAir(fullReset: true);
			return other;
		}

		/// <summary>1.3.3: a spare weapon can't be sold (it would be a free weapon to sell every time you dropped yours).</summary>
		public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item) =>
			!TerralayerWorld.Active || RefinedWeapon.CanSell(item)
				&& !(Heir != null && RefinedWeapon.Of(item) != null && Loot.SameLine(item.type, Heir.WeaponType));

		/// <summary>Two copies of an accessory (carried or worn) merge into one a forge stage higher, kept where the worn one was.</summary>
		private void MergeAccessories()
		{
			var slots = new List<(Item[] arr, int index)>();
			for (int i = 3; i < 10 && i < Player.armor.Length; i++)
				slots.Add((Player.armor, i));
			for (int i = 0; i < 50; i++)
				slots.Add((Player.inventory, i));
			var first = new Dictionary<int, (Item[] arr, int index)>();
			foreach (var (arr, index) in slots) {
				Item item = arr[index];
				if (!AccessoryForge.CanMerge(item) || item.favorited && arr == Player.inventory)
					continue;
				if (!first.TryGetValue(item.type, out var keep)) {
					first[item.type] = (arr, index);
					continue;
				}
				Item merged = AccessoryForge.Merge(keep.arr[keep.index], item);
				keep.arr[keep.index] = merged;
				item.TurnToAir(fullReset: true);
				var f = AccessoryForge.Of(merged);
				CombatText.NewText(Player.Hitbox, AccessoryForge.ColorFor(f.Stage), Loc.T("Forged! {0} (stage {1})", merged.Name, f.Stage), true);
				SoundEngine.PlaySound(SoundID.Item37, Player.Center);
				return; // one merge per pass
			}
		}

		/// <summary>1.3.6: the evolution on offer was asked for at the Smithy, and is paid for when accepted.</summary>
		public bool SmithyEvolve;

		/// <summary>The Smithy's price to evolve the weapon in <paramref name="slot"/>; null if it can't evolve there.</summary>
		public (int materialType, int materials, int shards, long gold)? SmithyEvolveCost(int slot)
		{
			Item item = slot >= 0 && slot < Main.InventorySlotsTotal ? Player.inventory[slot] : null;
			var r = RefinedWeapon.Of(item);
			if (r == null || r.Spare || !r.SmithyReady(item))
				return null;
			var c = ForgeDefs.EvolveCost(Loot.StageOf(item.type) + 1);
			return (ForgeDefs.MaterialType(c.materialTier), c.materials, c.shards, c.gold);
		}

		public bool CanPaySmithyEvolve(int slot) => SmithyEvolveCost(slot) is var (mat, n, shards, gold)
			&& ForgeDefs.Count(Player, mat) >= n && ForgeDefs.Count(Player, ModContent.ItemType<RefinementShard>()) >= shards && Player.CanAfford(gold);

		/// <summary>Offers the Smithy evolution for the weapon in <paramref name="slot"/> (the EvolveUI asks; paid on accepting).</summary>
		public bool OfferSmithyEvolution(int slot)
		{
			if (!CanPaySmithyEvolve(slot))
				return false;
			PendingEvolutionSlot = slot;
			PendingEvolutionType = Player.inventory[slot].type;
			SmithyEvolve = true;
			return true;
		}

		public void AcceptEvolution()
		{
			int slot = PendingEvolutionSlot;
			bool smithy = SmithyEvolve;
			PendingEvolutionSlot = -1;
			SmithyEvolve = false;
			if (slot < 0 || Player.inventory[slot].type != PendingEvolutionType)
				return;
			if (smithy) {
				// Paid now: check again (the pack may have changed while the prompt was up).
				if (!CanPaySmithyEvolve(slot) || SmithyEvolveCost(slot) is not var (mat, n, shards, gold) || !Player.BuyItem(gold)) {
					Main.NewText(Loc.T("The Smith shakes their head: you can't cover the cost any more."), new Color(255, 150, 120));
					return;
				}
				ForgeDefs.Take(Player, mat, n);
				ForgeDefs.Take(Player, ModContent.ItemType<RefinementShard>(), shards);
			}
			Item evolved = RefinedWeapon.Evolve(Player.inventory[slot]);
			if (evolved == null)
				return;
			string from = Player.inventory[slot].Name;
			Player.inventory[slot] = evolved;
			SoundEngine.PlaySound(SoundID.Item119, Player.Center);
			Main.NewText(Loc.T("{0} evolves into {1}!", from, evolved.Name), RarityDefs.Color(RefinedWeapon.Of(evolved).Rarity));
			Player.GetModPlayer<Quests.QuestPlayer>().OnEvolved();
		}

		public void DeclineEvolution()
		{
			PendingEvolutionSlot = -1;
			SmithyEvolve = false;
		}

		/// <summary>The /tl evolve test: offers the evolution for the held weapon straight away (if its line has a next stage).</summary>
		public string TestEvolution()
		{
			int slot = Player.selectedItem;
			Item item = Player.inventory[slot];
			if (RefinedWeapon.Of(item) == null)
				return Loc.T("Hold a Terralayer weapon (one from the Depths) in your hotbar first.");
			if (Loot.EvolutionOf(item.type) <= 0)
				return Loc.T("{0} is the last stage of its line: nothing to evolve into.", item.Name);
			PendingEvolutionSlot = slot;
			PendingEvolutionType = item.type;
			SmithyEvolve = false;
			SoundEngine.PlaySound(SoundID.Item29, Player.Center);
			return null;
		}

		// ------------------------------------------------------------------ class ability

		public override void ProcessTriggers(TriggersSet triggersSet)
		{
			if (!TerralayerWorld.Active)
				return;
			if (KeybindSystem.Ability.JustPressed)
				ToggleAbility();
			if (KeybindSystem.Estate.JustPressed)
				ModContent.GetInstance<UISystem>().ToggleEstate();
			// (The map opens on vanilla's Map key: UISystem hooks Player.TryOpeningFullscreenMap.)
		}

		public void Teleport(Vector2 pos, int style)
		{
			Player.RemoveAllGrapplingHooks();
			Player.Teleport(pos, style);
			if (Main.netMode == NetmodeID.MultiplayerClient) {
				NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, Player.whoAmI, pos.X, pos.Y, style);
				if (Player.whoAmI == Main.myPlayer) {
					// 1.3.4.1: hold still until the server has sent the tiles here (see OnTilesReady).
					tileHold = TileHoldMax;
					tileHoldAt = Player.position;
					TerralayerNet.RequestTiles(Player.Center);
				}
			}
		}

		// ---- 1.3.4.1: no falling through a world that hasn't arrived yet ----
		// In multiplayer, a client that teleports somewhere it hasn't been since that floor was built has the tiles there
		// only as they were (or none at all) until the server sends the new ones, a moment later. Following the host down
		// to a new floor, or joining a descent already under way, could drop you straight through the floor. Now after
		// every Terralayer teleport the client asks for those tiles and holds still (no falling, no fall damage) until
		// the server says they're sent, for three seconds at most.
		private const int TileHoldMax = 180;
		private int tileHold;
		private Vector2 tileHoldAt;

		/// <summary>The server has sent the tiles around where we landed (they arrive before this message).</summary>
		public void OnTilesReady()
		{
			if (tileHold > 0)
				tileHold = Math.Min(tileHold, 2); // a couple of ticks for them to settle
		}

		/// <summary>Back to the homestead's spawn point (dropping any hold for tiles at the old spot).</summary>
		private void GoHome()
		{
			tileHold = 0;
			Player.Spawn(PlayerSpawnContext.RecallFromItem);
		}

		/// <summary>Holds the player in place while the tiles around them load. True while holding (from PreUpdateMovement).</summary>
		private bool HoldForTiles()
		{
			if (tileHold <= 0)
				return false;
			tileHold--;
			if (Player.dead)
				return false;
			Player.position = tileHoldAt;
			Player.velocity = Vector2.Zero;
			Player.fallStart = (int)(Player.position.Y / 16f);
			return true;
		}

		// ------------------------------------------------------------------ death and second wind

		public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
		{
			if (!TerralayerWorld.Active)
				return true;

			if (InRun && Upgrades[(int)UpgradeType.SecondWind] > 0 && !SecondWindUsed) {
				SecondWindUsed = true;
				Player.statLife = Math.Max(1, Player.statLifeMax2 * 3 / 10);
				Player.immune = true;
				Player.immuneTime = 120;
				CombatText.NewText(Player.Hitbox, new Color(255, 120, 120), Loc.T("Second Wind!"), true);
				SoundEngine.PlaySound(SoundID.Item119, Player.Center);
				return false;
			}

			if (Player.whoAmI == Main.myPlayer) {
				stashedCoins = Coins.InPurse(Player);
				for (int i = 0; i < Player.inventory.Length; i++)
					if (Coins.ValueOf(Player.inventory[i]) > 0)
						Player.inventory[i].TurnToAir(fullReset: true);
			}
			return true;
		}

		public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
		{
			if (!TerralayerWorld.Active || Player.whoAmI != Main.myPlayer)
				return;

			// The new-heir screen comes first, so nothing below can ever skip it.
			tileHold = 0;
			bool wasInRun = InRun;
			InRun = false;
			if (wasInRun)
				ReopenCartographer();
			AbilityOn = false;
			ResetAbilityState();
			PendingEvolutionSlot = -1;
			PendingHeirChoice = true;
			ClearRunRewards();

			try {
				string fate = damageSource.GetDeathText(HeirTitle).ToString();
				Player.GetModPlayer<Speedrun.SpeedrunPlayer>().OnHeirDeath(fate, wasInRun ? RunFloor : 0);
				LastDeath = new DeathRecord {
					Name = HeirTitle,
					ClassName = Heir?.ClassLabel ?? ClassName,
					Class = Class,
					Generation = Generation,
					Fate = fate,
					Floor = wasInRun ? RunFloor : 0,
					FloorName = wasInRun ? FloorDefs.Get(RunFloor).Name : "",
					RoomsCleared = RunRoomsCleared,
					Guardians = RunGuardians,
					Time = Main.GameUpdateCount,
				};
				Player.GetModPlayer<Quests.QuestPlayer>().OnDeath();
				if (wasInRun)
					fate += Loc.T(" (floor {0}: {1})", RunFloor, FloorDefs.Get(RunFloor).Name);
				if (Heir != null) {
					Ancestors.Insert(0, new AncestorRecord { Name = HeirTitle, Class = Class, Generation = Generation, Fate = fate });
					if (Ancestors.Count > 15)
						Ancestors.RemoveRange(15, Ancestors.Count - 15);
				}
				Wipe(keepCoins: false, keepCosmetics: true);
				ExchangeChest.HeirsGone(Player, Generation + 1); // 1.3.5: and what they left in the Exchange Chest
			}
			catch (Exception e) {
				Mod.Logger.Error("Error while handling an heir's death", e);
			}
			finally {
				// 1.3: no more death tax. Every coin the fallen heir carried comes home to the next one.
				Coins.PutInInventory(Player, stashedCoins);
				if (LastDeath != null)
					LastDeath.CoinsKept = stashedCoins;
				stashedCoins = 0;
				BloodDebt = 0f;
				RunRoomsCleared = 0;
				RunGuardians = 0;
				RefreshRuneStock(quiet: true);
				HeirOptions = RollHeirs();
			}
		}

		/// <summary>The death screen is the heir choice: stay down until someone takes up the name.</summary>
		public override void UpdateDead()
		{
			if (TerralayerWorld.Active && Player.whoAmI == Main.myPlayer && PendingHeirChoice && !PendingWipeConfirm)
				Player.respawnTimer = Math.Max(Player.respawnTimer, 2);
		}

		public List<HeirData> RollHeirs()
		{
			int startLevel = 1 + Upgrades[(int)UpgradeType.ForgeMastery];
			float affinity = 0.25f * Upgrades[(int)UpgradeType.RuneAffinity];
			return HeirGenerator.Roll(HeirPool(), 3, startLevel, affinity);
		}

		/// <summary>
		/// The classes heirs can roll. 1.3.3: the family chooses them on the Skill Tree: every unlocked class is in unless
		/// it's been taken out (unlocking a successor takes its parent out by default; it can be put back). Never empty.
		/// </summary>
		public List<string> HeirPool()
		{
			EnsurePathsInPool();
			var pool = UnlockedKits.Where(k => !PoolOff.Contains(k)).ToList();
			return pool.Count > 0 ? pool : UnlockedKits.ToList();
		}

		public bool InPool(string key) => UnlockedKits.Contains(key) && !PoolOff.Contains(key);

		/// <summary>The unlocked, non-secret classes of <paramref name="path"/> still in the heir pool.</summary>
		private int InPoolOfPath(HeirClass path) => UnlockedKits.Select(ClassKits.Get)
			.Count(k => k != null && k.Path == path && !ClassKits.IsSideClass(k) && !PoolOff.Contains(k.Key));

		/// <summary>
		/// 1.3.4: every class path you've unlocked keeps at least one class in the heir pool (taking them all out used to
		/// shrink the pool to a single class). Older saves that did are mended here: the path's highest unlocked class
		/// goes back in. Secret classes aren't held to this.
		/// </summary>
		private void EnsurePathsInPool()
		{
			foreach (var group in UnlockedKits.Select(ClassKits.Get).Where(k => k != null && !ClassKits.IsSideClass(k)).GroupBy(k => k.Path))
				if (group.All(k => PoolOff.Contains(k.Key)))
					PoolOff.Remove(group.OrderByDescending(k => k.Tier).First().Key);
		}

		/// <summary>
		/// Puts an unlocked class into the heir pool or takes it out. 1.3.4: each class path keeps at least one class in
		/// the pool; secret classes can be taken out freely.
		/// </summary>
		public bool TogglePool(string key, out string why)
		{
			why = null;
			ClassKit kit = ClassKits.Get(key);
			if (kit == null || !UnlockedKits.Contains(key)) {
				why = Loc.T("Unlock that class first.");
				return false;
			}
			if (PoolOff.Remove(key))
				return true;
			if (!ClassKits.IsSideClass(kit) && InPoolOfPath(kit.Path) <= 1) {
				why = Loc.T("At least one {0} class has to stay in the heir pool.", ClassDefs.Get(kit.Path).Name);
				return false;
			}
			if (UnlockedKits.Count(k => !PoolOff.Contains(k)) <= 1) {
				why = Loc.T("At least one class has to stay in the heir pool.");
				return false;
			}
			PoolOff.Add(key);
			return true;
		}

		public void EnsureHeirOptions()
		{
			if (HeirOptions.Count == 0)
				HeirOptions = RollHeirs();
		}

		// ------------------------------------------------------------------ Heraldry Hall (1.3.3)

		public static bool HeraldryBuilt => TerralayerWorld.Active && TerralayerWorld.Instance.HasBuilt("Heraldry");

		/// <summary>What the Heraldry Hall charges to choose a class: rising with the tier; secret classes by their Secrets tier.</summary>
		public static long ClassFee(ClassKit k)
		{
			SecretClass secret = SecretClasses.For(k.Path);
			return (secret != null ? 20 * secret.Tier : 8 + 12 * k.Tier) * Coins.Gold;
		}

		/// <summary>The classes the Hall can offer: the same ones heirs roll from.</summary>
		public List<ClassKit> PickableClasses() => HeirPool().Select(ClassKits.Get).Where(k => k != null).OrderBy(k => ClassKits.IsSideClass(k)).ThenBy(k => k.Path).ThenBy(k => k.Tier).ToList();

		/// <summary>Heraldry Hall: one free reroll of the three candidates per generation.</summary>
		public bool RerollHeirs()
		{
			if (!HeraldryBuilt || !PendingHeirChoice || HeirRerollUsed)
				return false;
			HeirRerollUsed = true;
			HeirOptions = RollHeirs();
			SoundEngine.PlaySound(SoundID.Item4);
			return true;
		}

		/// <summary>Heraldry Hall: pay to make all three candidates heirs of <paramref name="kit"/> (traits and weapons still roll).</summary>
		public bool ChooseClassForFee(ClassKit kit)
		{
			if (!HeraldryBuilt || !PendingHeirChoice || kit == null || !HeirPool().Contains(kit.Key))
				return false;
			if (!Player.BuyItem(ClassFee(kit))) {
				Main.NewText(Loc.T("The heralds want their fee first."), Color.OrangeRed);
				return false;
			}
			int startLevel = 1 + Upgrades[(int)UpgradeType.ForgeMastery];
			float affinity = 0.25f * Upgrades[(int)UpgradeType.RuneAffinity];
			HeirOptions = HeirGenerator.Roll(new[] { kit.Key }, 3, startLevel, affinity);
			SoundEngine.PlaySound(SoundID.Coins);
			Main.NewText(Loc.T("The heralds trace the bloodline: three {0}s step forward.", kit.Name), ClassDefs.Get(kit.Path).Color);
			return true;
		}

		public void ChooseHeir(HeirData heir)
		{
			Heir = heir;
			AbilityOverride = null;
			Generation++;
			PendingHeirChoice = false;
			HeirRerollUsed = false;
			HeirDescents = 0;
			HeirOptions.Clear();
			Charge = MaxCharge;
			AbilityOn = false;
			refill = true;
			Main.NewText(Loc.T("Generation {0}: {1} the {2} takes up the family name.", Generation, HeirTitle, Heir.ClassLabel), ClassInfo.Color);
			GiveKit();
			if (Player.dead)
				Player.respawnTimer = 0; // rise at once
		}

		// ------------------------------------------------------------------ kit

		/// <summary>The class's armor (with its runes), accessories, weapon, a hook, ammo and potions.</summary>
		private void GiveKit()
		{
			if (Heir == null)
				return;
			Item weapon = Heir.CreateWeapon();
			if (RefinedWeapon.Of(weapon) is RefinedWeapon starter)
				starter.Starter = true; // 1.3.3: the heir's own weapon can't be sold
			Give(weapon);
			GiveAmmoFor(weapon);
			EquipHook();

			for (int s = 0; s < 3; s++) {
				Item piece = Heir.CreateArmor(s);
				if (piece == null)
					continue;
				if (Player.armor[s].IsAir)
					Player.armor[s] = piece;
				else
					Give(piece);
			}
			foreach (int acc in Heir.Kit.Accessories) {
				var item = new Item(acc);
				if (SecretClasses.IsSecret(Class) && AccessoryForge.Of(item) is AccessoryForge f)
					f.Innate = true; // part of the class (Fishron Wings, the Corsair's Lucky Coin...): can't be sold or merged
				EquipAccessory(item);
			}
			EnsureInnateAccessories();

			Give(Loot.Healing(1, 2 + 2 * Upgrades[(int)UpgradeType.FieldKit]));
			if (Class == HeirClass.Ranger) {
				GiveIfMissing(ItemID.EndlessQuiver);
				GiveIfMissing(ItemID.EndlessMusketPouch);
			}
			if (Class == HeirClass.Arcanist)
				Give(new Item(ItemID.LesserManaPotion, 5));
		}

		/// <summary>Gives the heir any innate trait accessory they're missing, equipped if there's a free slot.</summary>
		public void EnsureInnateAccessories()
		{
			foreach (HeirTrait t in Traits) {
				int type = TraitDefs.InnateItem(t);
				if (type == 0 || Player.inventory.Any(i => i.type == type) || Player.armor.Any(i => i.type == type))
					continue;
				var item = new Item(type);
				var f = AccessoryForge.Of(item);
				if (f != null)
					f.Innate = true;
				EquipAccessory(item);
			}
		}

		/// <summary>Field Kit: every descent starts with at least 2 (+2 per level) lesser healing potions.</summary>
		private void TopUpPotions()
		{
			int want = 2 + 2 * Upgrades[(int)UpgradeType.FieldKit];
			int have = Player.inventory.Where(i => i.type == ItemID.LesserHealingPotion).Sum(i => i.stack);
			if (have < want)
				Give(new Item(ItemID.LesserHealingPotion, want - have));
		}

		private void EquipAccessory(Item item)
		{
			for (int i = 3; i < 8; i++)
				if (Player.armor[i].type == item.type)
					return;
			for (int i = 3; i < 8; i++) {
				if (Player.armor[i].IsAir) {
					Player.armor[i] = item;
					return;
				}
			}
			Give(item);
		}

		private void GiveAmmoFor(Item weapon)
		{
			int ammo = Loot.EndlessAmmoFor(weapon);
			if (ammo > 0)
				GiveIfMissing(ammo);
		}

		private void GiveIfMissing(int type)
		{
			if (!Player.inventory.Any(i => i.type == type))
				Give(new Item(type));
		}

		private void EquipHook()
		{
			if (!Player.miscEquips[4].IsAir || Player.inventory.Any(i => i.shoot > 0 && Main.projHook[i.shoot]))
				return;
			Player.miscEquips[4] = new Item(ItemID.GrapplingHook);
		}

		/// <summary>Quest reward: the heir's own weapon gains refinement levels (kept while the heir lives).</summary>
		public bool TemperHeirWeapon(int levels)
		{
			if (Heir == null || Heir.WeaponLevel >= RefinedWeapon.MaxLevel)
				return false;
			Heir.WeaponLevel = Math.Min(RefinedWeapon.MaxLevel, Heir.WeaponLevel + levels);
			foreach (Item item in Player.inventory) {
				var r = RefinedWeapon.Of(item);
				if (r != null && item.type == Heir.WeaponType && r.Level < Heir.WeaponLevel) {
					r.Level = Heir.WeaponLevel;
					r.Fusion = 0;
					r.Peak = Math.Max(r.Peak, r.Level);
				}
			}
			return true;
		}

		private void Give(Item item)
		{
			if (item == null || item.IsAir)
				return;
			// 1.3.4: onto a matching stack first (potions, ammo...), then into a free slot. It used to always take a
			// new slot, so potions from rewards and the kit lay in separate stacks.
			if (item.maxStack > 1) {
				item = item.Clone();
				for (int i = 0; i < 58 && item.stack > 0; i++) {
					Item slot = Player.inventory[i];
					if (slot.IsAir || slot.type != item.type || slot.stack >= slot.maxStack || !ItemLoader.CanStack(slot, item))
						continue;
					int add = Math.Min(item.stack, slot.maxStack - slot.stack);
					slot.stack += add;
					item.stack -= add;
				}
				if (item.stack <= 0)
					return;
			}
			for (int i = 0; i < 50; i++) {
				if (Player.inventory[i].IsAir) {
					Player.inventory[i] = item.Clone();
					return;
				}
			}
			Player.QuickSpawnItem(Player.GetSource_Misc("TerralayerKit"), item, item.stack);
		}

		// ------------------------------------------------------------------ the descent

		/// <summary>Every descent starts on floor 1 (the test command can still pick another).</summary>
		public void RequestEnterRun(int floor = 1)
		{
			if (PendingHeirChoice || Heir == null) {
				Main.NewText(Loc.T("Choose your heir first."), Color.OrangeRed);
				return;
			}
			if (InRun)
				return;

			long taken = Coins.TakePurseShare(Player, TollPercent);
			long fromSafe = Coins.TakeBankShare(Player, SafeTollPercent);
			if (taken > 0 || fromSafe > 0) {
				string parts = (taken > 0 ? Loc.T("{0} from your purse ({1}%)", Coins.Format(taken), TollPercent) : "")
					+ (taken > 0 && fromSafe > 0 ? " and " : "")
					+ (fromSafe > 0 ? Loc.T("{0} from your safe ({1}%)", Coins.Format(fromSafe), SafeTollPercent) : "");
				Main.NewText(Loc.T("The Gatekeeper takes {0} as toll.", parts), new Color(220, 190, 120));
			}

			float goldMult = GoldFind;
			if (Main.netMode == NetmodeID.MultiplayerClient)
				TerralayerNet.RequestRun(floor, Class, goldMult, EnemyLifeScaling, ChosenDifficulty);
			else
				ArriveInDepths(DepthsSystem.Instance.StartRun(floor, Player, Class, goldMult, EnemyLifeScaling, ChosenDifficulty), DepthsSystem.Instance.Floor);
		}

		public void ArriveInDepths(Vector2 position, int floor)
		{
			Teleport(position, TeleportationStyleID.TeleporterTile);
			Player.immune = true;
			Player.immuneTime = 90;
			bool newRun = !InRun;
			InRun = true;
			RunFloor = floor;
			riftCooldown = 45;
			if (newRun) {
				HeirDescents++;
				SecondWindUsed = false;
				BloodDebt = 0f;
				ClearRunRewards();
				RunRoomsCleared = 0;
				RunGuardians = 0;
				// A pinned layout reuses the same seed, which used to carry last descent's "explored" rifts over.
				VisitedRooms.Clear();
				UsedShrines.Clear();
				// Nothing regenerates down there, so every descent starts fresh.
				refill = true;
				Charge = MaxCharge;
				TopUpPotions();
				if (Upgrades[(int)UpgradeType.AncestralBlessing] > 0)
					PendingBlessings++;
				if (PendingBlessings > 0) {
					var rng = new Random(Main.rand.Next());
					var names = new List<string>();
					for (int i = 0; i < PendingBlessings; i++) {
						BoonStat b = Boons.Random(rng);
						RunBoons[(int)b]++;
						LineBoons[(int)b]++;
						names.Add($"{Boons.Get(b).Name} ({Boons.Get(b).PerStack})");
					}
					// 1.3.5: the line's blessings are easy to miss in chat, so they also show over the heir and as a buff.
					LineFromRetire = PendingRetireBlessings;
					LineRetiredBy = RetiredBy;
					CombatText.NewText(Player.Hitbox, new Color(255, 215, 140), Loc.T("Blessed by the line x{0}", PendingBlessings), true);
					PendingBlessings = 0;
					PendingRetireBlessings = 0;
					RetiredBy = "";
					Main.NewText(Loc.T("Blessings go with you: ") + string.Join(", ", names), new Color(255, 215, 140));
				}
			}
			ChartActive = false;
			Player.GetModPlayer<Quests.QuestPlayer>().OnArrive(floor, newRun);
			if (!newRun && Class == HeirClass.Riftwalker)
				RiftSurge();

			var info = FloorDefs.Get(floor);
			Main.NewText(Loc.T("Floor {0}: {1}. {2}", floor, info.Name, info.Flavor), new Color(120, 220, 255));
			Main.NewText(Loc.T("New rooms stay sealed until the room you're in is cleared, but you can always fall back to rooms you've explored. Find the guardian's arena. Right-click rifts to travel."), new Color(170, 170, 190));

			if (RevealNextFloor) {
				// A chart bought before 1.3.3 (they revealed whichever floor came next).
				RevealNextFloor = false;
				ChartActive = true;
				Main.NewText(Loc.T("The Cartographer's chart reveals this floor."), new Color(200, 230, 160));
			}
			else if (UseChartFor(floor)) {
				ChartActive = true;
				Main.NewText(Loc.T("Your chart of floor {0} fills itself in: every room and rift.", floor), new Color(200, 230, 160));
				if (Secrets.EmpressCourt.PortalShown(this))
					Main.NewText(Loc.T("One corner of the chart won't stay one colour. Somewhere on this floor, a prismatic rift waits..."), Main.DiscoColor);
			}
			Player.GetModPlayer<Speedrun.SpeedrunPlayer>().OnArrive(floor, newRun);
		}

		/// <summary>1.3.3: a carried chart of this floor is used up to reveal it.</summary>
		private bool UseChartFor(int floor)
		{
			for (int i = 0; i < Player.inventory.Length; i++)
				if (Player.inventory[i].ModItem is FloorChart c && c.Floor == floor) {
					Player.inventory[i].TurnToAir(fullReset: true);
					return true;
				}
			return false;
		}

		/// <summary>Ends the descent (on the next update). The heir comes home with everything they carry.</summary>
		public void EndRun(RunEnd how)
		{
			if (InRun)
				pendingEnd = how;
		}

		/// <summary>Back from the Depths (portal, death or a side trip out of the run): the Cartographer's scrolls unroll again.</summary>
		private void ReopenCartographer()
		{
			ChartsTaken.Clear();
			AtlasTaken = false;
		}

		private void FinishRun(RunEnd how)
		{
			if (!InRun)
				return;
			ReopenCartographer();
			Player.GetModPlayer<Speedrun.SpeedrunPlayer>().OnRunEnd(how);
			long purse = Coins.InPurse(Player);
			long bonus = how switch {
				RunEnd.Victory => purse * 15 / 100,
				RunEnd.Conquered => purse / 2,
				_ => 0
			};
			Player.GetModPlayer<Quests.QuestPlayer>().OnRunEnd(how, purse + bonus);
			InRun = false;
			AbilityOn = false;
			ResetAbilityState();
			BloodDebt = 0f;
			PendingEvolutionSlot = -1;
			ClearRunRewards();
			Player.RemoveAllGrapplingHooks();
			GoHome();
			// Coming home alive keeps everything you carry: gear, gold, runes. Only death strips an heir.
			EquipHook();
			refill = true;
			Charge = MaxCharge;
			RefreshRuneStock();
			if (bonus > 0)
				Coins.PutInInventory(Player, bonus);

			string msg = how switch {
				RunEnd.Conquered => Loc.T("THE DEPTHS ARE CONQUERED! {0} returns a legend. (+{1} glory bonus)", HeirTitle, Coins.FormatPlain(bonus)),
				RunEnd.Victory => Loc.T("{0} returns home victorious. (+{1} homecoming bonus)", HeirTitle, Coins.FormatPlain(bonus)),
				_ => Loc.T("{0} retreats to the homestead with everything they carry.", HeirTitle)
			};
			Main.NewText(msg, new Color(255, 215, 80));
		}

		private void TrackRun()
		{
			var depths = DepthsSystem.Instance;
			if (riftCooldown > 0)
				riftCooldown--;
			if (retreatConfirm > 0)
				retreatConfirm--;
			if (homeConfirm > 0)
				homeConfirm--;

			if (InRun && !Player.dead && TerralayerWorld.Instance.InLobby(Player.Center.ToTileCoordinates()) && !pendingEnd.HasValue) {
				EndRun(RunEnd.Retreat);
				return;
			}

			if (depths.Plan == null)
				return;
			if (visitedSeed != depths.Plan.Seed * 8 + depths.Floor) {
				visitedSeed = depths.Plan.Seed * 8 + depths.Floor;
				VisitedRooms.Clear();
				UsedShrines.Clear();
			}
			RoomPlan room = depths.RoomOf(Player);
			if (room != null && !Player.dead) {
				if (VisitedRooms.Add(room.Id)) {
					Player.GetModPlayer<Speedrun.SpeedrunPlayer>().OnRoomEntered(depths.Floor, room);
					// 1.3.4: the family's exploration record, for the Cartographer's charts.
					if (depths.Floor > 0 && depths.Floor < RoomsExplored.Length)
						RoomsExplored[depths.Floor]++;
					KindsSeen.Add(depths.Floor * 16 + (int)room.Kind);
				}
				if (!InRun && !pendingEnd.HasValue) {
					InRun = true;
					RunFloor = depths.Floor;
				}
			}
		}

		// ------------------------------------------------------------------ right-click interactions

		public static Rectangle AltarArea(RoomPlan room) => new((room.Feature.X - 3) * 16, (room.Feature.Y - 5) * 16, 7 * 16, 5 * 16);

		/// <summary>Rifts, shrines, forges and portals: hover with the mouse and right-click, like a chest.</summary>
		public override bool PreItemCheck()
		{
			if (!TerralayerWorld.Active || Player.whoAmI != Main.myPlayer)
				return true;

			bool rightHeld = Main.mouseRight;
			bool rightPressed = rightHeld && !rightWasHeld;
			rightWasHeld = rightHeld;

			HoverRift = null;
			HoverShrine = HoverForge = HoverMoonPortal = HoverMoonReturn = HoverSea = HoverSeaReturn = false;
			HoverCourtPortal = HoverCourtReturn = false;
			HoverColosseum = HoverColosseumReturn = false;
			InteractInRange = false;
			if (Player.dead || Main.mapFullscreen || Main.drawingPlayerChat || Player.talkNPC >= 0 || Main.playerInventory && Player.mouseInterface)
				return true;
			if (ModContent.GetInstance<UISystem>()?.MapOpen == true)
				return true;

			var world = TerralayerWorld.Instance;
			Point mouse = Main.MouseWorld.ToPoint();
			var secrets = Player.GetModPlayer<Secrets.SecretPlayer>();

			bool Hover(Rectangle area, int icon)
			{
				if (!area.Contains(mouse))
					return false;
				InteractInRange = Vector2.Distance(Player.Center, area.Center.ToVector2()) <= InteractRange;
				if (InteractInRange) {
					Player.cursorItemIconEnabled = true;
					Player.cursorItemIconID = icon;
				}
				return true;
			}

			// The hidden sea: a rift on the plaza (once you've met the Angler) and one home from the beach.
			if (secrets.MetAngler && !InRun && Hover(Homestead.PortalArea(Homestead.SeaPortalPos(world)), ItemID.GoldenBugNet)) {
				HoverSea = true;
				if (rightPressed && InteractInRange) {
					if (Main.netMode != NetmodeID.MultiplayerClient)
						Secrets.SecretEvents.Instance.OpenSea();
					Teleport(Secrets.OceanArena.Arrival(Player), TeleportationStyleID.TeleporterTile);
					return false;
				}
				return true;
			}
			// The Empress's Court: the way home from its west end.
			if (Secrets.EmpressCourt.Instance.Built && Secrets.EmpressCourt.InCourt(Player.Center)
				&& Hover(Homestead.PortalArea(Secrets.EmpressCourt.ReturnPortal), ItemID.MagicMirror)) {
				HoverCourtReturn = true;
				if (rightPressed && InteractInRange) {
					Player.RemoveAllGrapplingHooks();
					GoHome();
					return false;
				}
				return true;
			}
			// 1.4: the Colosseum's way back to the white cave, once its last Paladin falls.
			var colosseum = Secrets.Colosseum.Instance;
			if (colosseum.Built && colosseum.State == Secrets.Colosseum.Phase.Won && Secrets.Colosseum.InArena(Player.Center)
				&& Hover(Homestead.PortalArea(Secrets.Colosseum.ReturnPortal), ItemID.MagicMirror)) {
				HoverColosseumReturn = true;
				if (rightPressed && InteractInRange && riftCooldown <= 0) {
					riftCooldown = 30;
					Vector2 back = colosseum.ReturnTo(Player);
					if (back == Vector2.Zero || !InRun)
						GoHome();
					else
						Teleport(back, TeleportationStyleID.TeleporterTile);
					return false;
				}
				return true;
			}
			if (world.SeaBuilt && Hover(Homestead.PortalArea(Secrets.OceanArena.ReturnPortal), ItemID.MagicMirror)) {
				HoverSeaReturn = true;
				if (rightPressed && InteractInRange) {
					if (InRun)
						EndRun(DepthsSystem.Instance.Floor >= FloorDefs.Count ? RunEnd.Conquered : RunEnd.Victory);
					else {
						Player.RemoveAllGrapplingHooks();
						GoHome();
					}
					return false;
				}
				return true;
			}

			if (!InRun) {
				if (Hover(world.RuneforgeArea, ModContent.ItemType<EmberRune>())) {
					HoverForge = true;
					if (rightPressed && InteractInRange) {
						ModContent.GetInstance<UISystem>().OpenRuneforge(field: false);
						return false;
					}
					return true;
				}
				if (world.Moon != TerralayerWorld.MoonState.Idle && Hover(Homestead.PortalArea(Homestead.MoonReturnPos(world)), ItemID.MagicMirror)) {
					HoverMoonReturn = true;
					if (rightPressed && InteractInRange) {
						Player.RemoveAllGrapplingHooks();
						GoHome();
						return false;
					}
					return true;
				}
			}

			var depths = DepthsSystem.Instance;
			if (depths.Plan == null)
				return true;
			RoomPlan room = depths.RoomOf(Player);
			if (room == null)
				return true;

			// The Moon Lord's portal opens in floor 1's Trophy Room once every guardian has fallen.
			if (room.Arch == Archetype.TrophyRoom && world.AllGuardiansSlain
				&& Hover(Homestead.PortalArea(Depths.Rooms.TrophyRoom.MoonPortalSpot(room)), ItemID.CelestialSigil)) {
				HoverMoonPortal = true;
				if (rightPressed && InteractInRange && riftCooldown <= 0) {
					EnterMoonFight();
					return false;
				}
				return true;
			}

			// 1.4: the Colosseum's portal, once the white cave's torches are lit and its rifts blasted awake.
			if (Secrets.Colosseum.PortalIn(room) && Hover(Homestead.PortalArea(Secrets.Colosseum.Instance.Portal), ItemID.PaladinsHammer)) {
				HoverColosseum = true;
				if (rightPressed && InteractInRange && riftCooldown <= 0) {
					riftCooldown = 30;
					if (Main.netMode == NetmodeID.MultiplayerClient)
						TerralayerNet.SendTrialsEvent(TrialsEvent.EnterColosseum, 0);
					else
						Teleport(Secrets.Colosseum.Instance.Enter(Player), TeleportationStyleID.TeleporterTile);
					return false;
				}
				return true;
			}

			// 1.3.3: the prismatic rift to the Empress's Court, on floor 5 for a chart-holder with the Rod of Discord.
			if (Secrets.EmpressCourt.PortalShown(this) && Secrets.EmpressCourt.PortalSpot(out int courtRoom, out Point courtSpot)
				&& courtRoom == room.Id && Hover(Homestead.PortalArea(courtSpot), ItemID.EmpressButterfly)) {
				HoverCourtPortal = true;
				if (rightPressed && InteractInRange && riftCooldown <= 0) {
					EnterCourt();
					return false;
				}
				return true;
			}

			foreach (RiftPlan rift in depths.Plan.Rifts) {
				if (rift.Room != room.Id)
					continue;
				bool shown = rift.Kind is RiftKind.Link or RiftKind.Retreat || depths.RiftActive(rift);
				Rectangle area = rift.Hitbox;
				area.Inflate(8, 8);
				if (rift.Kind == RiftKind.ReturnHome && depths.Plan.IsFinalFloor)
					area.Inflate(16, 24); // the big rift home on the last floor
				if (shown && Hover(area, ItemID.MagicMirror)) {
					HoverRift = rift;
					break;
				}
			}
			if (HoverRift == null && room.Kind == RoomKind.Shrine && !UsedShrines.Contains(room.Id) && Hover(AltarArea(room), ItemID.LifeCrystal))
				HoverShrine = true;
			if (HoverRift == null && room.Kind == RoomKind.Forge && Hover(AltarArea(room), ModContent.ItemType<EmberRune>()))
				HoverForge = true;

			if (!rightPressed || !InteractInRange || riftCooldown > 0)
				return true;
			if (HoverShrine)
				UseShrine(room);
			else if (HoverForge)
				ModContent.GetInstance<UISystem>().OpenRuneforge(field: true);
			else if (HoverRift != null)
				UseRift(HoverRift);
			else
				return true;
			return false;
		}

		/// <summary>
		/// Through the Trophy Room's tear to the Moon Lord. The descent ends quietly (you keep everything, as when you
		/// retreat), and the Moon arena's own portal brings you home afterwards.
		/// </summary>
		private void EnterMoonFight()
		{
			riftCooldown = 30;
			if (InRun) {
				pendingEnd = null;
				InRun = false;
				ReopenCartographer();
				AbilityOn = false;
				ResetAbilityState();
				BloodDebt = 0f;
				PendingEvolutionSlot = -1;
				ClearRunRewards();
				RefreshRuneStock(quiet: true);
			}
			if (Main.netMode == NetmodeID.MultiplayerClient)
				TerralayerNet.RequestMoonFight();
			else
				Teleport(TerralayerWorld.Instance.StartMoonFight(Player), TeleportationStyleID.TeleporterTile);
		}

		/// <summary>
		/// 1.3.3: through the prismatic rift to the Empress's Court. As with the Moon Lord, the descent ends quietly (you
		/// keep everything) and the Court's own rift brings you home afterwards.
		/// </summary>
		/// <summary>The /tl court test shortcut: straight into the Empress's Court.</summary>
		public void TestEnterCourt() => EnterCourt();

		private void EnterCourt()
		{
			riftCooldown = 30;
			if (InRun) {
				pendingEnd = null;
				InRun = false;
				ReopenCartographer();
				AbilityOn = false;
				ResetAbilityState();
				BloodDebt = 0f;
				PendingEvolutionSlot = -1;
				ClearRunRewards();
				RefreshRuneStock(quiet: true);
			}
			if (Main.netMode == NetmodeID.MultiplayerClient)
				TerralayerNet.RequestCourt();
			else
				Teleport(Secrets.EmpressCourt.Instance.Start(Player), TeleportationStyleID.TeleporterTile);
		}

		private void UseRift(RiftPlan rift)
		{
			var depths = DepthsSystem.Instance;
			riftCooldown = 30;
			if (!depths.RiftActive(rift)) {
				string why = rift.Kind != RiftKind.Link ? Loc.T("Defeat the guardian first")
					: rift.Room == depths.Plan.BossRoom ? Loc.T("No escape mid-fight!")
					: Loc.T("Clear this room to go somewhere new (explored rooms stay open)");
				CombatText.NewText(Player.Hitbox, Color.Gray, why);
				return;
			}

			switch (rift.Kind) {
				case RiftKind.Link: {
					RiftPlan target = depths.Plan.Rifts[rift.Target];
					Teleport(FloorPlan.StandPosition(target.Pos, Player), TeleportationStyleID.TeleporterTile);
					Player.immune = true;
					Player.immuneTime = Math.Max(Player.immuneTime, 40);
					if (Class == HeirClass.Riftwalker)
						RiftSurge();
					break;
				}
				case RiftKind.Retreat:
					if (retreatConfirm <= 0) {
						retreatConfirm = 180;
						CombatText.NewText(Player.Hitbox, Color.Orange, Loc.T("Right-click again to abandon the descent"), true);
						return;
					}
					EndRun(RunEnd.Retreat);
					break;
				case RiftKind.ReturnHome:
					// 1.3.4.1: a stray right-click near the guardian's chest used to end the descent on the spot. Now going
					// home takes a second click, like the retreat rift. The last floor's great rift is the end of the
					// descent anyway, so it still goes on one.
					if (!depths.Plan.IsFinalFloor && homeConfirm <= 0) {
						homeConfirm = 180;
						CombatText.NewText(Player.Hitbox, new Color(255, 215, 80), Loc.T("Right-click again to go home with your spoils"), true);
						return;
					}
					homeConfirm = 0;
					EndRun(depths.Floor >= FloorDefs.Count ? RunEnd.Conquered : RunEnd.Victory);
					break;
				case RiftKind.Descend:
					if (depths.Floor >= FloorDefs.Count) {
						EndRun(RunEnd.Conquered);
						return;
					}
					if (Main.netMode == NetmodeID.MultiplayerClient)
						TerralayerNet.RequestDescend();
					else
						depths.Descend();
					break;
			}
		}

		private void UseShrine(RoomPlan room)
		{
			riftCooldown = 30;
			var depths = DepthsSystem.Instance;
			var rng = new Random(Main.rand.Next());
			ShrineType type = Shrines.TypeOf(room);
			Color color = Shrines.Get(type).Color;

			switch (type) {
				case ShrineType.Blood:
					BloodDebt += 0.15f;
					Give(Loot.RollRune(2, rng));
					SoundEngine.PlaySound(SoundID.NPCDeath13, Player.Center);
					Main.NewText(Loc.T("The Blood Altar drinks deep and grants a powerful rune."), color);
					break;

				case ShrineType.Fortune: {
					long price = Shrines.FortunePrice(depths.Floor);
					if (!Player.BuyItem(price)) {
						Main.NewText(Loc.T("The Fortune Altar wants {0}.", Coins.Format(price)), color);
						return;
					}
					Give(Loot.RollMain(depths.Floor + 1, Class, 1, rng, 0.3, 0.5));
					SoundEngine.PlaySound(SoundID.Coins, Player.Center);
					Main.NewText(Loc.T("The Fortune Altar accepts your offering."), color);
					break;
				}

				case ShrineType.Change: {
					var options = Enumerable.Range(0, (int)HeirClass.Count).Select(i => (HeirClass)i).Where(c => c != AbilityClass).ToList();
					AbilityOverride = options[rng.Next(options.Count)];
					AbilityOn = false;
					Charge = MaxCharge;
					SoundEngine.PlaySound(SoundID.Item6, Player.Center);
					Main.NewText(Loc.T("The Altar of Change reshapes you: your ability is now {0}.", AbilityInfo.AbilityName), AbilityInfo.Color);
					break;
				}

				case ShrineType.Wayward: {
					var candidates = depths.Plan.Rooms.Where(r => r.Id != room.Id && r.Kind != RoomKind.Boss).ToList();
					RoomPlan dest = candidates[rng.Next(candidates.Count)];
					RiftPlan landing = depths.Plan.Rifts.FirstOrDefault(r => r.Room == dest.Id);
					Point at = landing?.Pos ?? dest.Feature;
					Teleport(FloorPlan.StandPosition(at, Player), TeleportationStyleID.RodOfDiscord);
					Main.NewText(Loc.T("The Wayward Shrine flings you elsewhere..."), color);
					break;
				}

				case ShrineType.Trial:
					if (Main.netMode == NetmodeID.MultiplayerClient)
						TerralayerNet.RequestTrial();
					else
						depths.SpawnTrialChampion(Player);
					SoundEngine.PlaySound(SoundID.Roar, Player.Center);
					Main.NewText(Loc.T("The Shrine of Trials summons a champion. Prove yourself."), color);
					break;

				case ShrineType.Spring:
					Player.Heal(Player.statLifeMax2);
					Player.statMana = Player.statManaMax2;
					Player.AddBuff(BuffID.Regeneration, 60 * 180);
					Player.AddBuff(BuffID.Ironskin, 60 * 180);
					Player.AddBuff(BuffID.Endurance, 60 * 120);
					SoundEngine.PlaySound(SoundID.Item4, Player.Center);
					Main.NewText(Loc.T("The Healing Spring restores you."), color);
					break;

				case ShrineType.Gamble: {
					long stake = Math.Max(Coins.Gold, Coins.InPurse(Player) / 5);
					if (!Player.BuyItem(stake)) {
						Main.NewText(Loc.T("The Gambler's Shrine wants a stake of at least {0}.", Coins.Format(stake)), color);
						return;
					}
					if (rng.NextDouble() < 0.5) {
						Coins.PutInInventory(Player, stake * 5 / 2);
						SoundEngine.PlaySound(SoundID.Coins, Player.Center);
						Main.NewText(Loc.T("Fortune smiles! You win {0}.", Coins.Format(stake * 5 / 2)), color);
					}
					else {
						SoundEngine.PlaySound(SoundID.NPCDeath6, Player.Center);
						Main.NewText(Loc.T("The shrine swallows your {0}.", Coins.Format(stake)), color);
					}
					break;
				}

				case ShrineType.Refinement: {
					var held = RefinedWeapon.Of(Player.HeldItem);
					if (held == null || held.Level >= RefinedWeapon.MaxLevel) {
						Main.NewText(Loc.T("Hold a weapon (below max refinement) to offer it to the shrine."), color);
						return;
					}
					BloodDebt += 0.10f;
					held.AddFusions(held.Level - held.Fusion); // a full level along the curve
					SoundEngine.PlaySound(SoundID.Item37, Player.Center);
					Main.NewText(Loc.T("{0} is refined to +{1}.", Player.HeldItem.Name, held.Level - 1), color);
					break;
				}

				case ShrineType.Legend: {
					// 1.3.6: the crafted road to Legendary. Refinement, runes and mastery stay as they are.
					var held = RefinedWeapon.Of(Player.HeldItem);
					if (held == null || held.Rarity != Rarity.Epic || held.Level < RefinedWeapon.MaxLevel) {
						Main.NewText(Loc.T("The Legend Shrine wants an Epic weapon at +{0} in your hand.", RefinedWeapon.MaxLevel - 1), color);
						return;
					}
					var missing = Enumerable.Range(1, ForgeDefs.Tiers).Where(t => ForgeDefs.Count(Player, ForgeDefs.MaterialType(t)) < ForgeDefs.LegendMaterials).ToList();
					if (missing.Count > 0) {
						Main.NewText(Loc.T("The Legend Shrine wants {0} of each floor's material. Missing: {1}.", ForgeDefs.LegendMaterials,
							string.Join(", ", missing.Select(t => Lang.GetItemNameValue(ForgeDefs.MaterialType(t))))), color);
						return;
					}
					if (!Player.BuyItem(ForgeDefs.LegendGold)) {
						Main.NewText(Loc.T("The Legend Shrine wants {0}.", Coins.Format(ForgeDefs.LegendGold)), color);
						return;
					}
					for (int t = 1; t <= ForgeDefs.Tiers; t++)
						ForgeDefs.Take(Player, ForgeDefs.MaterialType(t), ForgeDefs.LegendMaterials);
					held.Rarity = Rarity.Legendary;
					Player.HeldItem.rare = RarityDefs.Vanilla(Rarity.Legendary);
					if (Main.netMode == NetmodeID.MultiplayerClient)
						NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, Player.whoAmI, PlayerItemSlotID.Inventory0 + Player.selectedItem);
					SoundEngine.PlaySound(SoundID.Item119, Player.Center);
					SoundEngine.PlaySound(SoundID.Item4, Player.Center);
					Main.NewText(Loc.T("{0} awakens: it is Legendary!", Player.HeldItem.Name), RarityDefs.Color(Rarity.Legendary));
					break;
				}
			}
			UsedShrines.Add(room.Id);
			// 1.3.4.1: a shrine counts once for the whole party's Pilgrim quests, whoever uses it.
			int shrineKey = depths.Floor * 1000 + room.Id;
			Player.GetModPlayer<Quests.QuestPlayer>().OnSharedEvent(QuestEventKind.ShrineUsed, shrineKey);
			TerralayerNet.ShareQuestEvent(QuestEventKind.ShrineUsed, shrineKey);
		}

		// ------------------------------------------------------------------ room-clear rewards

		/// <summary>Called when a room this player is in gets cleared.</summary>
		public void OnRoomCleared()
		{
			if (!InRun)
				return;
			PendingRoomRewards++;
			RunRoomsCleared++;
			// 1.3.5: clearing a room settles the stomach. The potion cooldown resets, so every fight starts with a heal.
			if (Player.potionDelay > 0 || Player.HasBuff(BuffID.PotionSickness)) {
				Player.potionDelay = 0;
				Player.ClearBuff(BuffID.PotionSickness);
				CombatText.NewText(Player.getRect(), new Color(255, 120, 150), Loc.T("Potion ready"));
			}
		}

		private void ClearRunRewards()
		{
			Array.Clear(RunBoons);
			Array.Clear(LineBoons);
			LineFromRetire = 0;
			LineRetiredBy = "";
			PendingRoomRewards = 0;
			RewardOffered = false;
			ClarityTicks = 0;
		}

		/// <summary>
		/// A floor's guardian fell. 1.3.4.1: the whole party hears of it, for their quests; the trophy (and the death
		/// screen's guardian count) is still for those who were in the arena.
		/// </summary>
		public void OnGuardianSlain(int floor, bool inArena = true)
		{
			Player.GetModPlayer<Quests.QuestPlayer>().OnGuardianSlain(floor, inArena);
			if (!inArena)
				return;
			// 1.3.6: a fallen guardian unlocks its set of looks in the Wardrobe.
			var plan = DepthsSystem.Instance?.Plan;
			if (plan != null && plan.Floor == floor && plan.BossRoom >= 0 && plan.BossRoom < plan.Rooms.Count)
				Player.GetModPlayer<ArmourSets>().OnGuardianSlain(plan.Rooms[plan.BossRoom].Guardian);
			RunGuardians++;
			if (Trophies.Add(floor))
				Main.NewText(Loc.T("Trophy earned: Guardian of the {0}! (+2% damage, +10 max life, permanently)", FloorDefs.Get(floor).Name), new Color(255, 215, 80));
		}
	}
}
