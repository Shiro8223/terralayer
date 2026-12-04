using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.Quests;
using Terralayer.Common.Utilities;
using Terraria.ID;
using Terralayer.Common.World;
using Terralayer.UI;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Terralayer.Common.Systems
{
	public class KeybindSystem : ModSystem
	{
		public static ModKeybind Ability { get; private set; }
		public static ModKeybind Estate { get; private set; }

		public override void Load()
		{
			Ability = KeybindLoader.RegisterKeybind(Mod, "ClassAbility", "F");
			Estate = KeybindLoader.RegisterKeybind(Mod, "OpenEstate", "U");
			// 1.3.4: no separate Depths Map key any more. Vanilla's Map key (M by default) opens Terralayer's map
			// (UISystem hooks TryOpeningFullscreenMap); two map keys fought each other, one press opening and the
			// other straight away closing.
		}

		public override void Unload()
		{
			Ability = null;
			Estate = null;
		}

		public static string KeyName(ModKeybind bind) => bind?.GetAssignedKeys().FirstOrDefault() ?? "unbound";

		/// <summary>Vanilla's full-map key, as bound in the controls (M by default).</summary>
		public static string MapKeyName
		{
			get {
				try {
					var keys = Terraria.GameInput.PlayerInput.CurrentProfile.InputModes[Terraria.GameInput.InputMode.Keyboard].KeyStatus["MapFull"];
					return keys.Count > 0 ? keys[0] : "unbound";
				}
				catch (Exception) {
					return "M";
				}
			}
		}
	}

	/// <summary>
	/// Hides vanilla's hearts and mana stars (whatever display style is chosen) in Terralayer worlds, where Terralayer
	/// draws its own bars. Unlike switching off vanilla's whole resource layer, this leaves the buff icons working.
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public class HideVanillaResources : ModResourceOverlay
	{
		public override bool PreDrawResourceDisplay(Terraria.GameContent.UI.ResourceSets.PlayerStatsSnapshot snapshot,
			Terraria.GameContent.UI.ResourceSets.IPlayerResourcesDisplaySet displaySet, bool drawingLife, ref Color textColor, out bool drawText)
		{
			drawText = !TerralayerWorld.Active;
			return !TerralayerWorld.Active;
		}

		public override bool DisplayHoverText(Terraria.GameContent.UI.ResourceSets.PlayerStatsSnapshot snapshot,
			Terraria.GameContent.UI.ResourceSets.IPlayerResourcesDisplaySet displaySet, bool drawingLife) => !TerralayerWorld.Active;
	}

	/// <summary>Terralayer's screens and HUD. Replaces vanilla's life/mana display with its own bars in Terralayer worlds.</summary>
	[Autoload(Side = ModSide.Client)]
	public class UISystem : ModSystem
	{
		private UserInterface heirInterface;
		private UserInterface screenInterface; // Estate, Skill Tree or Runeforge: one at a time
		private UserInterface wipeInterface;
		private HeirSelectUI heirUI;
		private EstateUI estateUI;
		private SkillTreeUI skillTreeUI;
		private RuneforgeUI runeforgeUI;
		private WipeWarningUI wipeUI;
		private UserInterface evolveInterface;
		private EvolveUI evolveUI;
		private UserInterface rewardInterface;
		private RoomRewardUI rewardUI;
		private UserInterface chestInterface;
		private RewardChestState chestState;
		private QuestUI questUI;
		private SmithUI smithUI;
		private CartographerUI cartographerUI;
		private RetrainUI retrainUI;
		private DifficultyUI difficultyUI;
		private bool heirShownDead;
		public bool BigMap;

		/// <summary>Terralayer's full-screen map is up (opened with the map key, or by Rift Jump).</summary>
		public bool MapOpen => BigMap || Main.LocalPlayer.GetModPlayer<LegacyPlayer>().RiftSelecting;

		/// <summary>The heir choice is up as the death screen.</summary>
		public bool DeathScreenUp => heirInterface?.CurrentState != null && heirUI.DeathMode;

		public override void Load()
		{
			heirUI = new HeirSelectUI();
			heirUI.Activate();
			estateUI = new EstateUI();
			estateUI.Activate();
			skillTreeUI = new SkillTreeUI();
			skillTreeUI.Activate();
			runeforgeUI = new RuneforgeUI();
			runeforgeUI.Activate();
			questUI = new QuestUI();
			questUI.Activate();
			smithUI = new SmithUI();
			smithUI.Activate();
			cartographerUI = new CartographerUI();
			cartographerUI.Activate();
			retrainUI = new RetrainUI();
			retrainUI.Activate();
			difficultyUI = new DifficultyUI();
			difficultyUI.Activate();
			wipeUI = new WipeWarningUI();
			wipeUI.Activate();
			evolveUI = new EvolveUI();
			evolveUI.Activate();
			evolveInterface = new UserInterface();
			rewardUI = new RoomRewardUI();
			rewardUI.Activate();
			rewardInterface = new UserInterface();
			chestState = new RewardChestState();
			chestState.Activate();
			chestInterface = new UserInterface();
			heirInterface = new UserInterface();
			screenInterface = new UserInterface();
			wipeInterface = new UserInterface();

			// 1.3.3: vanilla's map never draws in a Terralayer world, in any style. Hiding its interface layer only
			// covered the framed minimap: the overlay style (F9 cycles frame / overlay / off) is drawn straight from
			// Main.DoDraw, and showed the whole world, every Depths room included, over the screen.
			On_Main.DrawMap += (orig, self, gameTime) => {
				if (!TerralayerWorld.Active || Main.gameMenu)
					orig(self, gameTime);
			};

			// Vanilla's fullscreen map never opens in a Terralayer world: its key opens Terralayer's map instead.
			On_Player.TryOpeningFullscreenMap += (orig, self) => {
				if (TerralayerWorld.Active && self.whoAmI == Main.myPlayer && !Main.gameMenu)
					ToggleMap();
				else
					orig(self);
			};
		}

		public bool ScreenOpen => screenInterface?.CurrentState != null;

		/// <summary>1.3.3: nothing stays up across a trip to the menu (screens kept stale player references).</summary>
		public override void OnWorldUnload()
		{
			heirInterface?.SetState(null);
			screenInterface?.SetState(null);
			wipeInterface?.SetState(null);
			evolveInterface?.SetState(null);
			rewardInterface?.SetState(null);
			BigMap = false;
		}

		private bool CanOpenScreen(bool allowInRun = false)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (lp.InRun && !allowInRun) {
				Main.NewText(Loc.T("That can only be done back at the homestead."), Color.Gray);
				return false;
			}
			return !lp.PendingHeirChoice && !lp.PendingWipeConfirm;
		}

		public void CloseAll() => screenInterface?.SetState(null);

		public void ToggleEstate()
		{
			if (screenInterface.CurrentState == estateUI)
				CloseAll();
			else
				OpenEstate();
		}

		public void OpenEstate()
		{
			if (!CanOpenScreen())
				return;
			estateUI.Rebuild();
			screenInterface.SetState(estateUI);
		}

		public void OpenSkillTree()
		{
			if (CanOpenScreen())
				screenInterface.SetState(skillTreeUI);
		}

		public void OpenRuneforge(bool field)
		{
			if (!CanOpenScreen(allowInRun: field))
				return;
			runeforgeUI.Open(field);
			screenInterface.SetState(runeforgeUI);
		}

		/// <summary>1.3.4: the Class Changer, for retraining the heir in another class.</summary>
		public void OpenRetrain()
		{
			if (!CanOpenScreen())
				return;
			retrainUI.Rebuild();
			screenInterface.SetState(retrainUI);
		}

		/// <summary>1.3.4: the Cartographer's table (charts and the Atlas of Fixed Ways).</summary>
		public void OpenCartographer()
		{
			if (!CanOpenScreen())
				return;
			cartographerUI.Rebuild();
			screenInterface.SetState(cartographerUI);
		}

		public void OpenSmith()
		{
			if (!CanOpenScreen())
				return;
			smithUI.Open();
			screenInterface.SetState(smithUI);
		}

		/// <summary>1.3.3: the Gatekeeper's difficulty picker.</summary>
		public void OpenDifficulty()
		{
			if (!CanOpenScreen())
				return;
			screenInterface.SetState(difficultyUI);
		}

		public void OpenQuestBoard()
		{
			if (!CanOpenScreen())
				return;
			questUI.Rebuild();
			screenInterface.SetState(questUI);
		}

		private uint lastMapToggle = uint.MaxValue;

		/// <summary>
		/// Esc pressed (called from LegacyPlayer.SetControls, before vanilla toggles the inventory): closes the open screen
		/// (the quest board pulls itself up first) or the map. True if it did, so the key press is used up.
		/// </summary>
		public bool HandleEscape()
		{
			if (ScreenOpen) {
				if (screenInterface.CurrentState is QuestUI board)
					board.BeginClose();
				else {
					CloseAll();
					Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuClose);
				}
				return true;
			}
			if (MapOpen) {
				BigMap = false;
				Main.LocalPlayer.GetModPlayer<LegacyPlayer>().RiftSelecting = false;
				Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuClose);
				return true;
			}
			return false;
		}

		public void ToggleMap()
		{
			// Our key and vanilla's map key (routed here too) can be the same key: one press, one toggle.
			if (lastMapToggle == Main.GameUpdateCount)
				return;
			lastMapToggle = Main.GameUpdateCount;
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (lp.RiftSelecting) {
				lp.RiftSelecting = false;
				return;
			}
			if (!BigMap && (lp.PendingHeirChoice || Main.LocalPlayer.dead))
				return;
			BigMap = !BigMap;
			Terraria.Audio.SoundEngine.PlaySound(BigMap ? Terraria.ID.SoundID.MenuOpen : Terraria.ID.SoundID.MenuClose);
		}

		/// <summary>Set by a chat button that opened a screen: the conversation ends at the start of the next frame.</summary>
		public static bool CloseChatNextFrame;

		public override void UpdateUI(GameTime gameTime)
		{
			if (CloseChatNextFrame) {
				CloseChatNextFrame = false;
				if (!Main.gameMenu)
					Main.LocalPlayer.SetTalkNPC(-1);
			}
			if (Main.gameMenu || !TerralayerWorld.Active)
				return;
			// Hidden under the settings menu, so not clickable through it either.
			if (SettingsOpen)
				return;

			Player player = Main.LocalPlayer;
			var lp = player.GetModPlayer<LegacyPlayer>();

			Toggle(wipeInterface, wipeUI, lp.PendingWipeConfirm);

			// After a death the heir choice *is* the death screen; otherwise it's the plain picker.
			bool wantHeir = !lp.PendingWipeConfirm && lp.PendingHeirChoice;
			if (wantHeir && (heirInterface.CurrentState == null || heirShownDead != player.dead || heirUI.IsStale(lp))) {
				lp.EnsureHeirOptions();
				heirShownDead = player.dead;
				heirUI.Rebuild(lp, player.dead);
				CloseAll();
			}
			Toggle(heirInterface, heirUI, wantHeir);

			// Anything that still opens vanilla's fullscreen map (the inventory's map button) opens ours instead.
			if (Main.mapFullscreen) {
				Main.mapFullscreen = false;
				BigMap = true;
			}
			// Esc / the inventory key closes the map rather than opening the inventory.
			if (MapOpen && Main.playerInventory) {
				Main.playerInventory = false;
				BigMap = false;
				lp.RiftSelecting = false;
			}
			if (MapOpen && (player.dead || lp.PendingHeirChoice || ScreenOpen)) {
				BigMap = false;
				lp.RiftSelecting = false;
			}

			if (ScreenOpen && (player.dead || lp.InRun && screenInterface.CurrentState != runeforgeUI))
				CloseAll();
			Toggle(evolveInterface, evolveUI, lp.PendingEvolutionSlot >= 0 && !player.dead);
			evolveInterface.Update(gameTime);
			// The evolution popup takes the same spot, so a reward waits until it's answered.
			// 1.3.4: muted, the reward screen only shows once the bell widget is clicked (until the stack is empty).
			if (lp.PendingRoomRewards <= 0)
				lp.RewardsOpen = false;
			Toggle(rewardInterface, rewardUI, lp.RewardOffered && !player.dead && lp.PendingEvolutionSlot < 0 && (!lp.RewardsMuted || lp.RewardsOpen));
			rewardInterface.Update(gameTime);
			// The reward chest (bottom right) while muted rewards are waiting: a real UI element, so its click registers.
			Toggle(chestInterface, chestState, lp.RewardsMuted && lp.PendingRoomRewards > 0 && !lp.RewardsOpen && !player.dead && !ScreenOpen && !DeathScreenUp);
			chestInterface.Update(gameTime);

			wipeInterface.Update(gameTime);
			heirInterface.Update(gameTime);
			screenInterface.Update(gameTime);
		}

		private static void Toggle(UserInterface ui, UIState state, bool want)
		{
			if (want && ui.CurrentState == null)
				ui.SetState(state);
			else if (!want && ui.CurrentState != null)
				ui.SetState(null);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			if (!TerralayerWorld.Active)
				return;

			// Terralayer's map replaces vanilla's: no minimap, no fullscreen map.
			foreach (GameInterfaceLayer layer in layers)
				if (layer.Name == "Vanilla: Map / Minimap")
					layer.Active = false;

			// The death screen replaces vanilla's "You were slain..." and clears the clutter around it.
			if (DeathScreenUp)
				foreach (GameInterfaceLayer layer in layers)
					if (layer.Name is "Vanilla: Death Text" or "Vanilla: Map / Minimap" or "Vanilla: Info Accessories Bar" or "Vanilla: Builder Accessories Bar" or "Vanilla: Hotbar")
						layer.Active = false;

			// Vanilla's resource layer stays on: it also draws the buff icons (right-click one to cancel it, or to
			// dismiss a summon) and the breath meter. Only vanilla's hearts and stars are hidden, by HideVanillaResources.
			int bars = layers.FindIndex(l => l.Name == "Vanilla: Resource Bars");
			if (bars >= 0) {
				layers.Insert(bars, new LegacyGameInterfaceLayer("Terralayer: Resource Bars", () => {
					DrawResources();
					return true;
				}, InterfaceScaleType.UI));
			}

			int health = layers.FindIndex(l => l.Name == "Vanilla: Entity Health Bars");
			if (health >= 0) {
				layers.Insert(health, new LegacyGameInterfaceLayer("Terralayer: Charge Bar", () => {
					DrawChargeUnderPlayer();
					return true;
				}, InterfaceScaleType.Game));
			}

			int mouse = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
			if (mouse >= 0) {
				layers.Insert(mouse, new LegacyGameInterfaceLayer("Terralayer: Screens", () => {
					// 1.3.3: this layer sits near the top of the stack, so it used to draw the minimap, purse and any open
					// screen over the settings menu (Esc) and its sub-pages (keybinds, mod config). Not any more.
					if (SettingsOpen)
						return true;
					var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
					if (!DeathScreenUp) {
						if (MapOpen)
							DepthsMap.DrawFull(Main.spriteBatch, lp.RiftSelecting);
						else {
							RiftArrows.Draw(Main.spriteBatch);
							int bottom = DepthsMap.DrawMinimap(Main.spriteBatch);
							int below = DrawPurse(Math.Max(bottom, 96) + 8);
							DrawQuestTimers(below + 8);
						}
					}
					screenInterface.Draw(Main.spriteBatch, new GameTime());
					evolveInterface.Draw(Main.spriteBatch, new GameTime());
					rewardInterface.Draw(Main.spriteBatch, new GameTime());
					chestInterface.Draw(Main.spriteBatch, new GameTime());
					heirInterface.Draw(Main.spriteBatch, new GameTime());
					wipeInterface.Draw(Main.spriteBatch, new GameTime());
					return true;
				}, InterfaceScaleType.UI));
			}
		}

		/// <summary>Vanilla's settings menu or one of its full-screen pages (keybinds, mod config) is open.</summary>
		public static bool SettingsOpen => Main.ingameOptionsWindow || Main.inFancyUI;

		/// <summary>Life, mana and ability charge as bars, top right.</summary>
		// The bars ease toward their values instead of snapping, so a max-mana or max-life change (equipping gear)
		// reads as the bar growing rather than jumping about.
		private static float shownLife = -1f, shownMana = -1f;

		/// <summary>Right edge shared by the bars, the minimap and the purse. (UI layers already work in UI-scaled space.)</summary>
		public static int HudRight => UIWidth - 24;

		/// <summary>The screen's width in UI-scaled pixels, from the real resolution (Main.screenWidth depends on zoom state).</summary>
		public static int UIWidth => (int)(Terraria.GameInput.PlayerInput.RealScreenWidth / Main.UIScale);

		public static int UIHeight => (int)(Terraria.GameInput.PlayerInput.RealScreenHeight / Main.UIScale);

		public const int HudWidth = 270;

		/// <summary>Life, mana and ability charge as bars, top right. Hover the ability bar to see what it does.</summary>
		private static void DrawResources()
		{
			Player p = Main.LocalPlayer;
			var lp = p.GetModPlayer<LegacyPlayer>();
			if (p.dead)
				return;
			SpriteBatch sb = Main.spriteBatch;
			int x = HudRight - HudWidth;
			int y = 18;
			const int h = 18;
			Point mouse = Main.MouseScreen.ToPoint();

			int lifeMax = Math.Max(1, p.statLifeMax2);
			int manaMax = Math.Max(1, p.statManaMax2);
			int life = Math.Clamp(p.statLife, 0, lifeMax);
			int mana = Math.Clamp(p.statMana, 0, manaMax);
			float lifeFrac = life / (float)lifeMax, manaFrac = mana / (float)manaMax;
			shownLife = shownLife < 0 ? lifeFrac : MathHelper.Lerp(shownLife, lifeFrac, 0.18f);
			shownMana = shownMana < 0 ? manaFrac : MathHelper.Lerp(shownMana, manaFrac, 0.18f);

			var lifeBar = new Rectangle(x, y, HudWidth, h);
			var manaBar = new Rectangle(x, y + h + 5, HudWidth, h);
			// 1.3.4: framed gauges (life, mana and the ability share one look).
			HudArt.Bar(sb, lifeBar, shownLife, new Color(210, 40, 52), new Color(40, 8, 12) * 0.95f, Loc.T("Life {0} / {1}", life, lifeMax), new Color(230, 110, 110), lifeFrac < 0.25f ? 0.2f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 8f) : 0f);
			HudArt.Bar(sb, manaBar, shownMana, new Color(60, 100, 230), new Color(8, 12, 40) * 0.95f, Loc.T("Mana {0} / {1}", mana, manaMax), new Color(120, 150, 240));
			if (lifeBar.Contains(mouse))
				Main.hoverItemName = UIFactory.Wrap(Loc.T("Life doesn't regenerate on its own here.\nRestore it with restoration rewards from cleared rooms, potions and regeneration effects."), 420);

			if (lp.Heir != null) {
				ClassInfo info = lp.AbilityInfo;
				float t = Main.GlobalTimeWrappedHourly;
				bool ready = info.Kind == AbilityKind.Burst ? lp.Charge >= info.Cost : lp.Charge >= ClassDefs.SustainMinimum;
				// The ability's gauge: the class's colour, a tick per use, a medallion with its key; it glows when ready
				// and pulses hot while a sustained ability is on.
				Color fill = lp.AbilityOn ? Color.Lerp(info.Color, new Color(255, 150, 40), 0.5f + 0.5f * (float)Math.Sin(t * 10f)) : info.Color;
				string state = lp.AbilityOn ? Loc.T("ACTIVE") : info.Kind == AbilityKind.Burst ? Loc.T("{0} uses", (int)(lp.Charge / info.Cost)) : ready ? Loc.T("ready") : Loc.T("charging");
				var bar = new Rectangle(x + 14, y + (h + 5) * 2 + 2, HudWidth - 14, h + 2);
				float[] ticks = info.Kind == AbilityKind.Burst
					? System.Linq.Enumerable.Range(1, (int)(LegacyPlayer.MaxCharge / Math.Max(1f, info.Cost))).Select(i => i * info.Cost / LegacyPlayer.MaxCharge).ToArray()
					: new[] { ClassDefs.SustainMinimum / LegacyPlayer.MaxCharge };
				float glow = lp.AbilityOn ? 0.45f : ready ? 0.15f + 0.1f * (float)Math.Sin(t * 3f) : 0f;
				HudArt.Bar(sb, bar, lp.Charge / LegacyPlayer.MaxCharge, fill, new Color(20, 16, 10) * 0.95f,
					$"{info.AbilityName}: {(int)lp.Charge}% ({state})", Color.Lerp(info.Color, Color.White, 0.3f), glow, ticks, 8f);
				HudArt.Medallion(sb, new Vector2(x + 6, bar.Center.Y), 14f, info.Color, KeybindSystem.KeyName(KeybindSystem.Ability), ready ? 0.3f : 0f);
				if (bar.Contains(mouse)) {
					string cost = info.Kind == AbilityKind.Sustained
						? Loc.T("Toggle: drains {0:0} charge a second while on (needs {1:0} to start)", info.Cost, ClassDefs.SustainMinimum)
						: Loc.T("Costs {0:0} charge", info.Cost);
					Main.hoverItemName = UIFactory.Wrap(Loc.T("{0} ({1} path)\n{2}\n{3}. Charge builds as you hit enemies; restoration rewards refill it.", info.AbilityName, info.Name, info.AbilityDescription, cost), 420);
				}
			}
		}

		/// <summary>The money panel: purse and safe as coin stacks, under the minimap (or the bars at home).</summary>
		private static int DrawPurse(int top)
		{
			Player p = Main.LocalPlayer;
			if (p.dead || Main.playerInventory)
				return top;
			SpriteBatch sb = Main.spriteBatch;
			long purse = Coins.InPurse(p), safe = Coins.InBanks(p);
			// 1.3.4: a framed purse/safe plate; a gold flash and a floating "+amount" when money comes in.
			float now = Main.GlobalTimeWrappedHourly;
			if (lastPurse >= 0 && purse > lastPurse) {
				gainAmount = purse - lastPurse + (now - gainAt < 1.6f && now >= gainAt ? gainAmount : 0);
				gainAt = now;
			}
			lastPurse = purse;
			float since = now - gainAt;
			float flash = since >= 0 && since < 1.6f ? 1f - since / 1.6f : 0f;
			int rows = safe > 0 ? 2 : 1;
			var panel = new Rectangle(HudRight - HudWidth, top, HudWidth, 4 + rows * 30);
			int bottom = HudArt.Money(sb, panel, purse, safe, flash * 0.8f);
			if (flash > 0f)
				Utils.DrawBorderString(sb, "+" + Coins.FormatPlain(gainAmount), new Vector2(panel.X - 10, panel.Y + 6 - (1f - flash) * 14f), new Color(255, 220, 100) * Math.Min(1f, flash * 2f), 0.8f, 1f);
			return bottom;
		}

		private static long lastPurse = -1, gainAmount;
		private static float gainAt = -10f;

		/// <summary>
		/// 1.3.3: a countdown for every timed quest running right now (Swift Descent on its floor), under the purse.
		/// Turns orange in the last minute, red when time's up.
		/// </summary>
		private static int DrawQuestTimers(int top)
		{
			Player p = Main.LocalPlayer;
			if (p.dead || Main.playerInventory)
				return top - 8;
			var timers = p.GetModPlayer<Quests.QuestPlayer>().Timers();
			if (timers.Count == 0)
				return top - 8;
			SpriteBatch sb = Main.spriteBatch;
			var panel = new Rectangle(HudRight - HudWidth, top, HudWidth, 8 + timers.Count * 22);
			Draw.Rect(sb, panel, new Color(20, 22, 34) * 0.8f);
			Draw.Border(sb, panel, new Color(120, 160, 230) * 0.8f, 2);
			int y = panel.Y + 5;
			foreach ((Quests.Quest q, int left) in timers) {
				int secs = Math.Max(0, left) / 60;
				string time = left > 0 ? $"{secs / 60}:{secs % 60:00}" : Loc.T("time's up");
				Color c = left <= 0 ? new Color(255, 80, 80) : left < 3600 ? new Color(255, 170, 60) : new Color(220, 230, 255);
				Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(sb, Terraria.GameContent.FontAssets.MouseText.Value, Quests.QuestDefs.Title(q), new Vector2(panel.X + 8, y), new Color(190, 200, 230), 0f, Vector2.Zero, new Vector2(0.72f));
				Utils.DrawBorderString(sb, time, new Vector2(panel.Right - 8, y), c, 0.8f, 1f);
				y += 22;
			}
			return panel.Bottom;
		}


		/// <summary>
		/// Thin bars under the player: ability charge while it isn't full, and (1.3) the hook's hold time while latched
		/// or its cooldown while it recharges.
		/// </summary>
		private static void DrawChargeUnderPlayer()
		{
			Player p = Main.LocalPlayer;
			var lp = p.GetModPlayer<LegacyPlayer>();
			if (p.dead || lp.Heir == null)
				return;
			SpriteBatch sb = Main.spriteBatch;
			Vector2 pos = p.Bottom - Main.screenPosition + new Vector2(0, 10);
			// 1.3.4: a small framed charge gauge in the class's colour under the feet.
			if (lp.Charge < LegacyPlayer.MaxCharge || lp.AbilityOn) {
				ClassInfo info = lp.AbilityInfo;
				Color fill = lp.AbilityOn ? Color.Lerp(info.Color, new Color(255, 150, 40), 0.5f + 0.5f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 10f)) : info.Color;
				HudArt.Bar(sb, new Rectangle((int)pos.X - 24, (int)pos.Y, 48, 5), lp.Charge / LegacyPlayer.MaxCharge, fill, Color.Black * 0.8f, null, info.Color * 0.8f);
			}

			// The grappling hook's ring gauge beside the player: draining while latched, refilling on cooldown, a flash
			// when it's ready again.
			bool holding = lp.HookHeld > 0;
			bool cooling = !holding && lp.HookCooldown > 0;
			if (wasCooling && !cooling && !holding)
				hookReadyAt = Main.GlobalTimeWrappedHourly;
			wasCooling = cooling;
			float flash = Math.Max(0f, 1f - (Main.GlobalTimeWrappedHourly - hookReadyAt) / 0.5f);
			if (flash > 1f)
				flash = 0f; // the clock wrapped
			if (holding || cooling || flash > 0f) {
				int hook = !p.miscEquips[4].IsAir ? p.miscEquips[4].type : Terraria.ID.ItemID.GrapplingHook;
				float frac = holding ? 1f - lp.HookHeld / (float)Math.Max(1, lp.HookHoldMax)
					: cooling ? 1f - lp.HookCooldown / (float)Math.Max(1, lp.HookCooldownMax) : 1f;
				HudArt.HookGauge(sb, p.Center - Main.screenPosition + new Vector2(p.width / 2f + 20, -10), hook, frac, holding, flash);
			}
		}

		private static bool wasCooling;
		private static float hookReadyAt = -10f;
	}
}
