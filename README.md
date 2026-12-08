# Terralayer: 500k impressions - 105k views - 2k plays 

A tModLoader mod that turns Terraria into its own lineage roguelite. You get a homestead you grow with gold, heirs that replace each other on death, and five procedurally generated floors whose rooms are carved across the whole world and joined by rifts.

> **Use a fresh character and a new world, and disable other content mods for Terralayer worlds.** Terralayer replaces world generation entirely. Any character entering a Terralayer world is stripped of all items, banks and consumed crystals, and is set to Softcore. A confirmation screen appears first, and you can leave instead. New characters also start with nothing, in any world.

## Building

This folder is linked into tModLoader as `Documents\My Games\Terraria\tModLoader\ModSources\Terralayer`.
- **In game:** Workshop → Develop Mods → Terralayer → **Build + Reload**.
- **Terminal:** `.\build.ps1`. Always build through the junction path; building from the real path names the mod `terralayer`.
- To regenerate the placeholder art: `python tools/make_art.py`.

## The loop

1. **The homestead.** You start in a valley with the **Steward** (Estate and Skill Tree), the **Gatekeeper** (the Depths), the **Herald** (quest board) on the plaza, the **Runeforge** and two **training dummies** east of spawn. (The old Shrine of Guardians over spawn is gone: trophies now hang in floor 1's Trophy Room, and older worlds have it taken down automatically.) A sign on the plaza credits Reshiro YT. You have no tools, and the terrain can't be edited.
   - **Exchange Chest (1.3.5):** a gold chest on the plaza, just left of spawn, for swapping items with other players. Everything put in it is tagged with the character and heir who put it there; if that heir dies or retires before someone else takes it, it's destroyed (coins, vanity, dyes and Eternal rewards excepted), so the chest can't be used to dodge the death rule. Quick stack skips it: deposits go in through the open chest.
   - **Homestead speed (1.3.5):** at home (not on a descent, not in the Moon arena) your heir runs as if on asphalt: 3.5x top speed, no tiles needed.
2. **Pick an heir.** Each card shows a **class** (an armour set, a weapon, sometimes accessories), its **variant** (e.g. an Acolyte who tames a slime instead of a finch), 1–3 traits (burdens pay bonus gold) and any runes. Every heir also gets a grappling hook. Heirs come only from your best class on each path: once you unlock a class's successor (say, Knight), the older one (Squire) retires from the heir pool. Blessings an heir leaves the family (retiring, quest rewards, the Reliquary) show on the heir screen as the new heir's **inheritance**, and as a **Blessings of the Line** buff that lists them, at home and on the descent they go with (1.3.5).
3. **Grow the estate.** Raise buildings in order, each unlocking upgrade nodes on the **Skill Tree**. The tree has two pages: *Upgrades* (Might, Survival, Agility, Arcane and Fortune branches) and *Classes*. Hovering a node shows a word-wrapped description.
4. **Quests.** The Herald posts five notices; accept up to three. Each has a **1–5 star rating** (green, blue, purple, orange, crimson) and an array of rewards that grows with the stars: gold, a rune of matching rarity, healing potions, tempering (refinement on your heir's weapon) and boons for your next descent. Quests stay accepted across heirs until you claim or abandon them; reposting the board costs 2g. Types: slay a floor's guardian (plain, with only your starting weapon and no evolving, taking 3 hits or fewer, within a time limit, without Boons, without potions, or with a burdened heir), bring home gold earned in one descent, slay champions, enter every room of a floor, use shrines, and dive from floor 1 to a deeper floor in one go.
5. **The toll.** The Gatekeeper takes 50% of the coins in your purse and **half that rate (25%) of the coins in the Gatehouse safe**. Coins in the safe survive death and every descent. Since 1.3.5 the safe holds money only: runes survive in the **Rune Vault** at the Runeforge instead (see Gear), and older saves have the runes from their safe moved there.
6. **The Depths.** Every descent starts on **floor 1**, in the family's **Trophy Room**: every guardian you've felled hangs as a trophy on its back wall (empty frames show what's left). Duke Fishron and the Moon Lord are secret: their frames only appear once slain. Once every guardian has fallen, the **Moon Lord's portal** opens here (stepping through ends the descent as a retreat would, keeping everything). The retreat rift home stands in the middle. A combat room **seals its rifts to new rooms until it's cleared**, but you can always **fall back** through rifts to rooms already explored; room enemies never despawn, so the fight waits for you. The guardian's arena is just another room: no need to clear the whole floor first. Only **ambush** rooms send a second wave (with a champion); they look like ordinary chambers until it arrives. A room with no kills for 75 seconds (while you're in it) releases you. Rifts, shrines and forges are used by **right-clicking**. A rift glows **blue** if it leads somewhere new and turns **green** once the room behind it has been explored (back-travel), grey while sealed. Special rooms have colours of their own: **orange** treasure, **magenta** merchant, **white** shrine, **teal** Runeforge. On the last floor the guardian leaves a single big gold rift home.
   - **Grappling hooks** hold for 3 seconds in the Depths, then slip, and need up to 2 seconds to recharge (less if you let go early). Thin bars under your heir show the hold time and the cooldown. The **Grappling** node (Agility branch) adds 1s of hold and takes 0.35s off the cooldown per level. Hooks are unrestricted at the homestead.
   - **Buffs** show under the hotbar as in vanilla; right-click one to cancel it or dismiss a summon.
   - **Safe spawns:** enemies never spawn within 22 tiles of a player in the room (when it has the space), and every new enemy materialises over 1.25 seconds, fading in, unable to hurt you until it has. A guardian appears on the far side of its arena if you're standing on its spawn point.
   - **Rooms are sealed worlds:** everything beyond a room's outer walls is veiled in darkness while you're inside, and the previous floor's rooms are always filled back in (open sky in the sky band) before a new floor is carved, even across save-and-quit.
   - **Map:** Terralayer's map replaces vanilla's. **M** (or N) opens it full screen with a sidebar showing your heir, traits and ability, your **stats** (life, mana, defence, damage, crit, attack and move speed, regeneration, gold find), each with the share this descent's boons add as **(+X%)**, the descent's progress, and your **quests in full** (objective, progress and rewards); during a descent a minimap sits under the life bars.
   - **No natural regeneration:** life and ability charge don't come back on their own. Charge builds by hitting enemies; both refill fully when a descent starts and when you get home, and otherwise come from **restoration** rewards, potions and regeneration effects.
   - **Room rewards:** clearing a room offers three cards, each with a rarity colour. The first is a **Common restoration** card (Mend, Recharge, Catch Your Breath, Bandage, Clarity, Field Rations, Spare Potion, Ironskin Tonic) only when you need one (life under 70% or charge under half), and life-restoring cards only appear while you're missing life. Otherwise every card rolls (Common 12%, Uncommon 43%, Rare 30%, Epic 12%, Legendary 3%): **Uncommon** (Refine, Reforge, Boon, Coin Purse, Potion Satchel, Full Restore, Charm), **Rare** (Arsenal: a new weapon, Twin Boon, Rune Stone, Armory, Trinket, Double Refine), **Epic** (Mystery Cache, Ascendant Rune, Triumph, Masterwork, Gilded Arsenal), **Legendary** (Ascension, Blessing of the Line, Legendary Rune). Since 1.3.5 Ascension only rolls for a carried weapon at refinement +5 or more that can still evolve, and evolves it (no refinement fallback).
   - **Potions (1.3.5):** clearing a room ends Potion Sickness and resets the potion cooldown, so every fight can open with a potion.
   - **Ambushes** (one per floor, sometimes two from floor 3) are the champion rooms; they hold no chest, the champion's drop is the prize.
   - **Champions** have 7x life (8x from a Shrine of Trials or a trapped cache), +50% damage, heavy armour, no knockback, a bigger body, and an affix shown as a coloured aura: Brutal (red), Armored (blue), Vampiric (magenta), Regenerating (green: 25% less life, slow regeneration).
   - **Guardians** you've beaten sit out of their floor's pool until you've beaten every guardian on that floor. They are fixed per layout and each gets a themed arena (slime pit, crimson hollow, royal hive, frozen den, bone cathedral, iron foundry, crystal court, overgrowth, sun altar, prism sanctum). Their life comes from a band per floor (normal-mode life clamped into it, pairs sharing it): floor 1 1,800–3,000, floor 2 4,500–7,500, floor 3 12,000–15,000, floor 4 24,000–36,000, floor 5 40,000–60,000, plus half the trophy scaling.
   - **Floor balance:** every room enemy is rescaled from its normal-mode stats into its floor's band, so pre-Hardmode and Hardmode monsters fit where they appear. Floor 1: at most 100 life and 18 contact damage; floor 2: 220 / 32; floor 3: 380 / 48; floor 4: 800 / 75; floor 5: 1,300 / 100 (defence capped too, projectiles follow their shooter). Red Devils, Lava Bats and Hoplites are toned down further. **Nothing but a champion can one-shot you**: a regular enemy's hit takes at most 30% of your max life on floor 1 (35/40/50/55% deeper), anything else (guardians, traps, lava) at most 50–65%. Champions are exempt from all of it.
   - Enemies can't pick up coins in Terralayer worlds, and gold-find bonus coins per kill are capped at double.
   **Room rewards:** clearing a room offers three cards; pick one. *Refine* gives a found copy of your class weapon in its current form (+1 fusion); 40% of the time this card is *Arsenal* instead, a different weapon from your path at a better rarity. *Boon* gives a random minor stat for this descent (stacks; shown on the HUD). *Mystery Cache* is a rune, deeper accessory, gold, a double blessing, or a trap champion that drops a strong weapon.
7. **The guardian.** A boss is picked at random from the floor's list, except floor 3, which is always the **Wall of Flesh** on an ~860-tile hellbridge over lava, always at nearly the same depth (within 4 tiles of the middle of the underworld band). The Wall's mouth and eyes are pinned to the arena's fightable height (mouth centred between the ash ceiling and the bridge, eyes evenly above and below it). Midnight is forced during the fight. The first kill of each guardian puts its trophy on the Trophy Room wall. On **Expert and Master** descents guardians fight with their Master Mode attacks (1.3.5; their life and damage multipliers are unchanged). **Since 1.4** Master descents add new attacks to every guardian inside its arena: King Slime turns gold, the Eye breathes fire, Queen Bee's swarm and wing gusts, Deerclops' falling icicles, Skeletron's four rune arms, the Wall's sickles, fire rain and eye beam, the Destroyer's deadly head and three kinds of probe, Prime's laser ring, the Twins' electric line, bouncing flames and laser spread, Queen Slime's sticky ground, Plantera's gas, vines and armoured sides, the Golem's spikes and spinning head, and the Empress healing in the Sun Dance.
8. **Death.** A custom death screen shows the fallen heir's epitaph (cause, floor, rooms cleared, coins carried home) and the next three heirs; the one you pick rises at once. **Death costs no coins** (the death tax was removed in 1.3): every coin you carried comes home, and the safe is untouched. Everything else the heir carried is lost, except the coins in the safe and the runes in the Rune Vault. **Coming home alive keeps your whole inventory** and the heir.

## Gear

- **The Smith** sells no weapons. His forge refines a weapon a level for **Refinement Shards** from chests (2 shards for +1, then 4, 6 ... 18, plus a gold fee) and, since 1.3.6, **evolves** it from +3 for floor materials, shards and gold. The **Armoury** tab (1.3.6) crafts, salvages and re-attunes armour (see Armour below). The **Tinker's Bench** merges accessories using the Tinkerer's Workshop recipes (e.g. Hermes + Rocket Boots = Spectre Boots), keeping the better part's forge stage and family since 1.3.6, and its **Attune with a Sigil** mode sets an accessory's modifier family. The Storefront buys spare gear (never your class weapon, held or favourited items).
- **Accessories** never drop with a modifier. Two copies merge into one a **forge stage** higher, each stage a better modifier of one family: stage 1 green, 2 blue, 3 yellow. Without a Sigil the family is defence, damage or speed. **Since 1.3.6** a Sigil at the Tinker's Bench picks it instead: Melee is melee speed (Wild / Rash / Violent), Ranged is ranged crit (Steady / Keen / Deadeye; stage 3 also saves ammo), Magic is max mana (Lucid / Arcane / Sage; stage 3 also cuts mana cost) and Summon is summon damage (Loyal / Devoted / Sovereign; stage 3 also speeds whips). Traits like Cloud Step give a real **innate** accessory instead of an invisible effect.
- **Armour (1.3.6, The Forge):** vanilla set bonuses stay off. Instead every Depths piece has a **tier** (its floor) and a **weight**, and its defence comes from those: a full set is 6/9/12 defence at tier 1 (Light/Medium/Heavy) up to 28/42/56 at tier 5, split 30% helm, 40% chest, 30% legs. Light pieces add 3% move speed each and 4% more class damage, Medium pieces 5% ability charge, Heavy pieces cost 3% move speed. A full Light set adds 5% crit and faster dashes, a full Medium set an extra rune socket on the chest, a full Heavy set knockback immunity.
  - **Sigils** give a piece its class: +3% to +8% of that class's damage per piece (by the Sigil's rarity) and 1 armour-rune socket (2 from Epic). Two pieces of one class: +5% to it. Three pieces of one class (**Pure**): Melee builds Guard (2% damage reduction per hit taken, up to 5), Ranged empowers every 6th shot, Magic deals +8% above 80% mana and refunds mana on kills, Summon gets +1 minion. Two classes (**Hybrid**) give a named resonance (Skirmisher, Spellblade, Warlord, Arcane Archer, Huntmaster, Conjurer). Three classes (**Prism**): +4% to everything. Your class's own set (its **affinity**) makes the set bonus 25% stronger. The **Tide Sigil**, from Duke Fishron, joins whichever class the other pieces share.
  - **Crafting** at the Smith's Armoury: an **Armour Base** (from chests and guardians) + a Sigil + that tier's floor material + gold. Choose a **look** from your **Wardrobe**: every vanilla armour piece you carry or wear unlocks its look, and guardians unlock sets the vanilla game leaves out. **Salvaging** a found piece gives its Base back with some material, its runes and its look. **Re-attuning** a crafted piece swaps its Sigil for a Wayshard; restyling is free.
  - **Floor materials** (Ancient Iron, Livingroot Fibre, Cinder Ingot, Prism Shard, Temple Relic) come from every chest and sometimes from enemies.
- **Evolution lines:** every class weapon belongs to a 5-stage line, e.g. Copper Broadsword → Enchanted Sword → Muramasa → Excalibur → True Excalibur. Chests only give stages 1–3; stages 4–5 come from evolving.
- **Merging:** a found copy of a weapon you carry is one *fusion*. Going from Lv N to N+1 takes N fusions (Lv1→2 needs 1, 2→3 needs 2 …, 55 to max), and refined copies pass on everything invested in them. Damage per level falls off: +6% to Lv4, +4% to Lv7, +2% to Lv11 (+38% max). Since 1.3.5 the cap is **+10** (Lv11; it was +9). **Evolution** (1.3.6): choose it at the Smith's forge from refinement +3, for the next floor's material, Refinement Shards and gold (stage 2: 8 Livingroot Fibre, 5 shards, 10g, up to stage 5: 20 Temple Relics, 20 shards, 80g). In the Depths a merge can still offer it from +5, at a quarter of the old odds. Evolving **resets refinement to +0** (rarity and runes stay). Weapons remember their peak mastery, and shop-bought copies can't be fused in.
- **Rarity:** Common 70%, Uncommon 22%, Rare 6.5%, Epic 1.4%, Legendary 0.1%. Rarity adds a modest bonus and 1–3 rune sockets.
- **Weapon runes** (22: the 11 general runes, and since 1.4 eleven class runes that only work on their class's weapons: Ichor, Cursed, Ricochet, Piercing, Riposte, Cleave, Echo, Overflow, Pack Tactics, Tagmaster, Sentinel) and **armour runes** (14: Fortitude, Vigor, Swiftness, Warding, Renewal, Fury, Zephyr, Focus, Fortune, Thorns, and since 1.3.6 the class runes Quiver, Leash, Flow and Edge) are inscribed for gold at a **Runeforge**. Since 1.3.6 an armour rune also gives a **matched** bonus while every worn piece carries it.
  - **Inscription odds:** every rune stone shows its odds as green success : red failure. A failed inscription shatters the rune (the fee is still paid). Never below 30%: Common runes roll 30–83%; each rarity up raises the floor by 5 and the ceiling by 4 (Legendary 50–99%). Shop runes top out 20 points lower and re-roll each visit.
  - The **Runeweaver** is a travelling merchant: six random runes (random type, rarity and odds) and, since 1.3.6, two Sigils, all changing after every descent, plus **Sealed Rune Pouches** (5g, right-click for one completely random rune).
  - Both the homestead forge and **Field Runeforge** rooms work on your hotbar weapons and worn armour (field forges at 1.5× the fee).
  - **Rune Merger (1.3.6),** at either Runeforge (top left): identical runes (same type and rarity) merge into the next rarity: 4 Commons, 5 Uncommons, 6 Rares or 7 Epics, plus **Rune Essence** (2 / 4 / 8 / 16), a floor material from Rare up (3 Cinder Ingots, 4 Prism Shards, 5 Temple Relics) and gold. Essence can stand in for up to half the runes (two runes' worth each). It never fails; the result keeps the best odds +6%, and every extra rune fed in adds 4%. Unwanted runes and Sigils break down into Essence (1 / 2 / 4 / 8 / 16 by rarity). Sigils merge the same way. Favourited runes are left out. (Right-click fusing, from 1.3.5, is gone.)
  - **Stacking (1.3.5):** duplicate runes on one weapon work together. Chances combine as 1 - (1 - p)^n (two 20% runes: 36%), damage adds up (Reaping, Quake, Vampiric, Midas), and Splitting's extra shots add up (+1 each for Common to Rare, +2 each for Epic and Legendary; at most 6, and past two each shot deals less). One cooldown per rune type, and two Quake runes still erupt every 4th hit (they used to every 2nd). The weapon tooltip shows each stack's combined effect.
  - **Proc coefficients (1.3.5):** every proc chance (and Vampiric's healing, and Quake's count) scales with where the hit came from: direct hits and fired shots 1.0, scaled by use time (0.5 for fast weapons up to 1.5 for slow ones); channelled weapons (yoyos, flails, held beams), split shots and sword beams 0.5; minions and sentries 0.3; rune effects never trigger runes.
  - **Rune projectiles (1.3.5)** deal the weapon's damage type (a sword's scythe is melee, a whip's is summon) and start at the point of impact. Splitting only splits fired projectiles (not minions, sentries, yoyos, flails, spears, shortswords, whips or boomerangs), and its splits now carry the weapon's other runes; melee weapons without a splittable shot throw sword beams instead (one per two extra shots, up to three). On a summon staff, Reaping fires from the minions' hits rather than the staff's swing.
  - **Rune Vault (1.3.5):** a store at the homestead Runeforge (the button at its top right) for weapon runes, armour runes, sealed pouches and (1.3.6) Sigils and Essence (a stack of Essence takes one space) that survives every heir's death. It holds 10, plus 6 per level of the **Rune Vault** node (Arcane branch, after Rune Affinity; 5 levels, 15g for the first, x1.7 each).
  - **Synergies (1.4):** Ember + Frost is **Thermal Shock** (a burning, frostburnt foe takes a burst of damage), Hive + Venom bees inflict Venom, Storm + Frost lightning leaps further between frostburnt foes, and split shots carry the other runes at half the proc chance. Rolled runes lean towards your heir's class.
  - **Rune forms (1.4):** each rarity has its own stone (Crumble, Fragment, Slab, Runestone, Glyph) with the rune's glyph on top, so rarity reads without colour. Names follow the form ("Frost Slab").
- **Chests** are rare (15% of combat rooms). Each holds one main item (a weapon, accessory or armour piece) plus a potion and coins. Your path's weapons show up 85% of the time, and since 1.3.5 half of all accessory drops come from your heir's own damage classes (read from the path's weapons: melee, ranged, magic or summon). Ranged weapons come with ammo. **Looted armour always comes with a random armour rune** already inscribed, and since 1.3.6 a tier, a weight and sometimes a Sigil (40%; or it comes as an Armour Base instead). Every chest also holds the floor's material, and a chest's rune is a Sigil a fifth of the time. Room-reward **Hone** and **Exalt** cards stop at Epic since 1.3.6: Legendary comes from drops, merging and the Legend Shrine. The basic Grappling Hook is never loot (every heir starts with one).
- **Wayshards** (1.3.2) are rare rift splinters: in the Depths, pick an explored, cleared room on the map and channel for 1.5 s to step through. A hit breaks the channel (the shard is kept), they won't open from a sealed room, and each is single use (carry 3). Anyone with Rift Jump is attuned instead: a Wayshard restores 50 ability charge. Found in wooden (5%), treasure (12%) and champion (20%) chests, and at the Peddler from floor 2.
- **Relics (1.4):** Terralayer accessories with effects vanilla doesn't have. Rune Charm (lends its rune to any weapon at half strength, one at a time), Conductor's Baton (whip tags spread), Hunter's Mark (+15% after 5 ranged hits in a row) and Cracked Hourglass (ability refunds 20% charge) are crafted at the Smith's Armoury (Relics tab) from a **Relic Trinket** (about half of guardian hoards) plus a rune or Sigil, material and gold. The Ashen Heart (floor 3) and Prism Lens (floor 4) come from guardian hoards.
- **Legendary capstones (1.4):** at the Smith's Armoury (Capstone tab), a stage-5 weapon at +10, a Legendary Sigil of its class, 10 of each floor's material and 100g forge the class's capstone (Meowmere, S.D.M.G., Last Prism, Terrarian, Daybreak, Stardust Dragon Staff, Nebula Blaze, Lunar Flare, Piranha Gun, Solar Flare Drill), scaled to about 1.3x the class's best stage-5 weapon. Three +10 swords and a Meowmere forge the **Zenith**. A capstone has a **Signature socket** for a unique rune (Dogmere, Bluefire), set by right-click.
- **Wings** don't drop before floor 4 and get only 35% of their normal flight time.
- Monsters drop only hearts, mana stars and coins.
- The **Wooden Yoyo** deals double damage in Terralayer worlds.
- The **Peddler** in merchant rooms carries a random stock of ten (potions, mobility accessories, ammo pouches, runes, rune pouches, refinement shards; better goods deeper down), always with healing potions. It's fixed for the floor and changes with every floor and descent.
- **Enemies scale with your trophies, not your upgrades (1.3):** +8% enemy life per floor trophy (at most +40% with all five), locked in when a descent starts. Skill-tree upgrades no longer make enemies tougher. Each floor caps it: ×1.10 on floor 1, ×1.20 on floor 2, ×1.30 on floor 3 and ×1.40 below. Guardians take half of it. The map sidebar shows the multiplier in effect.
- **Mana:** every heir starts with 60 max mana (vanilla's 20 + 40), and no trait can push it below 40, so 16-mana spells like the Grey Zapinator always fire.

## Classes (Skill Tree → Classes)

Classes are armour sets plus a weapon; higher tiers add accessories. A path's identity is its passive and its ability (armour set bonuses are off). Each tier needs its parent class, the trophy from that floor's guardian, and gold: 10g, 30g, 75g, 150g, then 300g (3 platinum at most; 1.3 cut them from up to 7.5 platinum). Tier-0 and tier-1 classes have **variants** with different starting weapons. The five **secret classes** (1.3.3) live in the Secrets branch on the skill tree's Upgrades page, one per tier, and each unlocks when its secret quest is done (no gold).

| Path | Ability | Tier 0 → … → top |
|---|---|---|
| Guardian | **Aegis Charge**: shield-dash, untouchable, bowling enemies over, then 40% damage reduction for 3s | Squire → Knight → Templar → Molten Champion → Paladin → Juggernaut |
| Marksman | **Arrowstorm**: vault back and rain fire arrows on the cursor for 2s | Hunter → Marksman → Fossil Ranger → Necro Gunner → Frost Ranger → Shroomite Sniper |
| Arcane | **Arcane Orbit** (toggle): three orbs circle you, burning foes and firing bolts; spells cost 40% less | Apprentice → Magus → Meteor Mage → Crystal Sorcerer → Hallowed Mage → Spectre Archmage |
| Shadow | **Shade Step**: blink 20 tiles; the next hit within 2s is a 150% critical ambush | Footpad → Shade → Duelist → Crystal Assassin → Ninja Master |
| Warrior | **Earthshatter**: plunge and slam, shockwaves roll both ways, then 5s of rage (+20% damage, lifesteal) | Brawler → Gladiator → Berserker → Warlord |
| Beastmaster | **Spirit Pack**: three spectral wolves hunt for 8s; minions and whips +25% meanwhile | Acolyte → Beekeeper → Whipmaster → Spider Queen → Tiki Shaman |
| Riftwalker | **Rift Jump**: open the map and step into any explored room (a short blink at home); rift travel gives a burst of speed | Rift Initiate → Waystrider → Voidwalker → Rift Lord |
| Chronomancer | **Rewind**: snap back to where you were 3s ago, with that moment's life if higher, shedding debuffs | Timekeeper → Hourwarden → Chronarch → the Timeless |

**Secret classes** (Secrets branch, 1.3.3):

| Tier | Class | Ability and passive | Secret quest |
|---|---|---|---|
| T1 | Spelunker | **Gold Rush**: a spray of gold coins, nearby enemies gilded (Midas), 8s of +50% gold found. +25% gold found, +25% tool damage, coin magnet, treasure sight | Buy and use a **Spelunker's Charter** (the Peddler, rarely, from floor 2) |
| T2 | Corsair | **Broadside**: six cannonballs at the cursor, then 5s of +25% attack speed. +8% melee and ranged damage, +8 defense; Lucky Coin | Win the **pirate siege** on the Wall of Flesh's bridge |
| T3 | Tidecaller | **Typhoon**: six seeking razor typhoons. +8% damage, swims; built-in Fishron Wings | Slay **Duke Fishron** at the hidden sea |
| T4 | Discordant | **Discord**: tear 25 tiles toward the cursor; crystal shards burst at both ends, enemies at the landing confused. +10% magic and summon damage; Chaos State wears off twice as fast | Claim the **Rod of Discord** (Key of Light to the Empress's hallowed chest) |
| T5 | Lunarch | **Moonfall**: phantasmal arrows rain on the cursor, then 5s of +15% damage. +8% damage, +4% crit, +20 mana, +1 minion; Stardust armor and Star Wrath | Slay the **Moon Lord** |
| T6 | The Empress | **Prismatic Rain**: a prismatic star on each of up to ten enemies, then 5s of +10% damage and no knockback. +10% damage, +5% crit, +10% speed. Four classes: Starlight Knight, Eventide Archer, Kaleidoscope Dancer, Nightglow Sage; the **Terraprisma Sovereign** after beating her by day as each | **The Empress's Court**: with the Rod of Discord, the floor-5 chart reveals a prismatic rift; defeat the Empress by night, then by day |

## Shrines

Blood Altar (max life → strong rune) · Fortune Altar (gold → deeper gear) · Altar of Change (swap your ability for another path's) · Wayward Shrine (random teleport) · Shrine of Trials (champion → strong weapon) · Healing Spring · Gambler's Shrine · Shrine of Refinement (+1 refinement for max life) · Legend Shrine (1.3.6, floors 3-5 and rare: an Epic weapon at +10 becomes Legendary for 5 of each floor's material and 50g)

No fallen stars fall in Terralayer worlds.

Each shrine's chamber is built in its own materials: crimtane and flesh (Blood), gold and platinum (Fortune), glowing amethyst (Change), sunplate and clouds (Wayward), hellstone and obsidian (Trials), marble with a pool and fountain (Spring), a ruby-and-obsidian checkerboard (Gambler), cobalt and silver with an anvil and forge (Refinement).

## Secrets

Hidden quests whose rewards are **eternal**: the family keeps them through every death (and they can't be sold).

- **The Key of Light.** On floors 4 and 5 a treasure room may hide a **Hallowed Mimic**; it drops a Key of Light. When the Empress of Light falls, a hallowed chest appears in her arena: put the key in it and it becomes the **Rod of Discord**.
- **The hidden sea.** A crimson chest waits at the far right end of the Wall of Flesh's hellbridge, holding a **Pirate Map**. Use it on the bridge once the Wall is dead and a pirate army boards; defeat 50 and the wind carries you to a hidden sea at the world's edge. The **Angler** waits there ("I never thought someone would make it here. Prove it wasn't a fluke.") and gives you a **Golden Bug Net**: from then on golden creatures turn up in Depths rooms, and a rift on the plaza (past the Gatehouse) leads back to the sea.
- **Duke Fishron.** Bring the Angler five golden creatures for a **Golden Fishing Rod** and a **Truffle Worm**; fish the hidden sea with the worm and Duke Fishron rises, as in vanilla (the worm is used up; the Angler trades another for each golden creature). Defeat him and his secret frame appears in the Trophy Room, and the **Tidecaller** secret class unlocks (Secrets branch, tier 3): built-in Fishron Wings, the Typhoon ability (six seeking razor typhoons) and three weapon lines of its own (Swordfish to Anchor, Harpoon to Tactical Shotgun, Aqua Scepter to Tempest Staff).
- **Bluefire (1.4).** On a Master descent, hit the Eye of Cthulhu with a Frost rune proc: its fire turns blue, and it drops the **Bluefire** unique rune.
- **Heart of the Wall (1.4).** On Master, start from floor 1 and slay the Wall of Flesh on floor 3 without going home: it drops a **Demon Heart** for each party member. Eat it for an extra accessory slot for that heir. The Herald posts it as a unique quest once your rank is Master.
- **The Paladin Colosseum (1.4).** Gather the five Colosseum torches (Hoplites, the floor-2 Peddler, floor-3 rooms, floor-4 quests, the Golem). On a Master descent, clear floor 1's white Marble Cave, plant all five and set off a bomb near one of its rifts: a portal opens to an arena of three Paladin waves (6 with one affix, 3 with two, 1 with all four). The prize is a Paladin's Hammer and the **Dogmere** rune.

## Rooms

No two connected rooms share a layout, and rooms are roughened (stalactites, wall bulges, low floor humps) with platforms in their own materials. Natural caves come in stone, mushroom, ice, desert, crystal, marble and granite.

General rooms: halls, caverns, shafts, lava forges, sky gardens, trap gauntlets and workshops (the flooded hall is gone, and caverns no longer have pools). **Themed halls** bring their own monsters:

| Room | Floors | Monsters |
|---|---|---|
| Hoplite Barracks (marble) | 1 | Hoplites, skeletons |
| Granite Hollow | 1–2 | Granite golems and elementals |
| Ossuary (bone galleries, graves) | 1 | Angry bones, cursed skulls, skeletons |
| Forbidden Library | 1 | Dark casters, cursed skulls |
| Slime Pit (gel floor, bounce pads) | 1, 4 | Slimes; illuminant slimes and toxic sludge deeper down |
| Hive | 2, 5 | Hornets and bees; moss hornets deeper down |
| Spider Nest | 2, 5 | Wall creepers, jungle creepers; black recluses deeper down |
| Imp Den (demon altar) | 3 | Fire imps, demons, hellbats |
| Unicorn Meadow (open sky) | 4 | Unicorns, pixies |
| Lihzahrd Sanctum (spear traps) | 5 | Lihzahrds, flying snakes |

## Floors

| # | Floor | Rooms | Guardians |
|---|---|---|---|
| 1 | Forgotten Halls | 15–17 | King Slime, Eye of Cthulhu |
| 2 | Verdant Depths | 17–19 | Queen Bee, Deerclops, Skeletron |
| 3 | Cinder Keep | 18–20 | **Wall of Flesh** (fixed, hellbridge arena) |
| 4 | Prism Spire | 19–21 | The Destroyer, Skeletron Prime, The Twins, Queen Slime |
| 5 | Sunken Temple | 20–23 | Plantera, Golem, Empress of Light |

## Speedrun challenges

Seeded challenges published on the wiki (terralayer-wiki.vercel.app/community/speedruns). Talk to the Gatekeeper and choose **Speedrun challenges**, or type `/speedrun`.

- **Binding:** a challenge is bound to a fresh world before the first descent, singleplayer only. From then on every floor of that world comes from the challenge seed (`ChallengeGen.FloorSeed`), with a fixed guardian pick. Ordinary worlds are untouched.
- **Recording:** `SpeedrunPlayer` records the attempt as an event log with a real-time clock and a game-tick counter. A death, a restored save backup, leaving the world mid-run or going home early ends qualification. Testing commands are off in challenge worlds.
- **Nothing is uploaded unless the player asks:**
  - linking the game to a wiki account (device code);
  - optionally registering the attempt and sending live checkpoints (chosen at the start);
  - submitting at the end (the result screen asks first).
- **Layout code:** the floor maze lives in `Common/Depths/LayoutGraph.cs` (pure C#), mirrored by the wiki's server. **Bump `ChallengeGen.Version` whenever maze generation changes.**
- Commands: `/speedrun` (board), `/speedrun result` (submit later), `/speedrun status`, `/speedrun fingerprint <seed>`.

## Testing commands (chat)

`/tl enter [floor]` (skips the toll; the only way to start below floor 1) · `/tl home` · `/tl heir` · `/tl unlock <1-5>` · `/tl coins <gold>` · `/tl build` (raise every building) · `/tl boss` (warp to the arena) · `/tl chart` (reveal the map) · `/tl boss all` (toggle every guardian slain: trophies and the Moon Lord portal, from the next descent) · `/tl max` (Zenith, Rod of Harmony, solar armor and endgame accessories)

`/tl help forge` lists the 1.3.6 commands (materials, Sigils, armour, the merger, the Legend Shrine) and `/tl help trials` the 1.4 ones (new runes, Relics, capstones, Master guardians, the Demon Heart, the Colosseum). The test plan for both is `devlog/tests-1.3.6-1.4.md`.

## Status and known gaps

- Verified on a headless server (small and medium worlds):
  - World generation, including the training dummies.
  - All five floors, with every rift reachable using a conservative 5-tile jump.
  - Room sealing and the guardian-rift gate.
  - A real Wall of Flesh spawning and advancing, with no hardmode conversion on its death.
  - Trial champions, and the Moon arena build.
- Also verified headlessly: back-travel and forward-sealing rifts and the open arena on every floor, the safe toll, rune odds and fusion, quest generation and saving, every shrine theme, the credit sign and the Herald.
- **Not yet verified in the game client:** the screens (skill tree, Runeforge, quest board, death screen, evolution popup), rift and portal drawing, abilities, shops, how the vanilla bosses behave in their arenas, and the Moon Lord fight itself.
- 1.3.5's new logic (rune stacking and proc coefficients, the Rune Vault, the Exchange Chest, the QoL changes, Ascension, Master AI and accessory weighting) was checked on a headless server (122 checks, see `devlog/1.3.5.md`); its screens haven't been seen in the game client yet. A second round (multiplayer sweep, the rift fix for players joining mid-descent, character ids, retirement blessings) passed 6,397 headless checks.
- 1.3.6 (The Forge) and 1.4 (Trials) are **in development, on GitHub only (not on the Steam Workshop)**. Their rules were checked on a headless server (842 and 892 checks, see `devlog/1.3.6.md` and `devlog/1.4.md`), including a run of every Master guardian; their screens and fights haven't been seen in the game client yet. `devlog/tests-1.3.6-1.4.md` is the manual test plan.
- Multiplayer has networking code and 1.3.4.1 fixed the first round of player reports (chests, quests, the Peddler, arrivals, terrain), but it still hasn't been played with two real clients; treat the mod as singleplayer-first.
- NPCs use vanilla sprites. Override `Texture`/`HeadTexture` in `Content/NPCs`, or add PNGs, to use custom art.

## Code map

- `Common/World`: world gen, homestead structures, upgrades, tile protection, `Gen` editing helpers
- `Common/Depths`: floor definitions, `FloorPlan` (room graph and world placement), `Rooms/` (room types; `ThemedRooms.cs` for the monster halls), `DungeonBuilder`, `DepthsSystem` (run state, spawns, champions, guardian), `RewardCards` (room-clear card pool), `RiftRenderer`
- `Common/Items`: rarity, `RefinedWeapon` (refinement, merging, runes on weapons), rune effects, loot tables
- `Common/Heirs`, `Common/Players/LegacyPlayer.cs`: heirs, classes and variants, traits, charge, death, run start and end; `LegacyPlayer.Abilities.cs`: the eight class abilities; `LegacyPlayer.Rewards.cs`: rolling and applying room-clear cards; `LegacyPlayer.Hooks.cs`: hook hold timer and cooldown
- `Common/Quests`: quest definitions, generation and rewards (`Quests.cs`), tracking and the board (`QuestPlayer.cs`)
- `Common/Depths/InstancedChests.cs` (1.3.4.1): per-player loot from the same chest in multiplayer
- 1.3.5: `Common/World/ExchangeChest.cs` (the homestead Exchange Chest and its death rule), `Common/Players/LegacyPlayer.Vault.cs` (the Rune Vault), `Common/Items/Attunement.cs` (damage classes for accessory weighting); rune stacking and proc coefficients live in `Common/Items/Runes.cs`
- 1.3.6: `Content/Items/ForgeItems.cs` (materials, Sigils, Armour Bases, Essence, crafted armour), `Common/Items/Forge.cs` (`ForgeDefs`: tier and weight) and `Common/Items/ArmourSets.cs` (set bonuses), `Common/Items/RuneMerger.cs`, `UI/SmithUI.Forge.cs` (Armoury), `UI/RuneforgeUI.Merger.cs`
- 1.4: `Common/Depths/MasterGuardians.cs` (Master attacks, shots and hazards), `Common/Items/Capstones.cs` (capstones, unique runes), `Content/Items/Relics.cs` and `Common/Items/RelicEffects.cs`, `Common/Items/RuneForms.cs`, `Common/Secrets/Colosseum.cs` and `Content/Items/ColosseumTorches.cs`, `Content/Items/DemonHeartSlot.cs`, `UI/SmithUI.Trials.cs` (Relics and Capstone tabs), `Common/Commands/TerralayerCommand.Trials.cs`
- `Common/Depths/Rooms/TrophyRoom.cs`: floor 1's Trophy Room; `Common/Depths/FloorBalance.cs`: per-floor enemy and guardian bands, and the hit cap; `Common/Depths/WallOfFleshArena.cs`: pins the Wall of Flesh to the hellbridge; `Common/Depths/RoomVeil.cs`: darkness beyond the current room's walls
- Release notes: `devlog/`
- `UI`: heir select and death screen, quest board, Estate, wipe warning, floor map (and Rift Jump picker); HUD in `Common/Systems/UISystem.cs`; `GenTextures` draws the star, glow and vignette textures in code
- `Content`: NPCs (including the Herald), rune items, ability projectiles; `Assets` and `tools/make_art.py` for art
