# Test plan: 1.3.6 "The Forge" and 1.4 "Trials"

Manual tests for a person in the game client. A headless server already checked the rules (see each version's dev log). This plan covers what it can't: the UI, the look of things, feel, and two real clients in multiplayer.

**Setup:** a fresh Terralayer world on tModLoader with this build. All `/tl` commands are typed in chat. `/tl help forge` and `/tl help trials` list the commands for each version.

**Recording results:** tick each box. For a failure, note what happened, the language, and singleplayer or multiplayer. Take a screenshot of anything drawn wrong.

**Multiplayer:** use a server and two clients (A and B). Tests marked **MP** need both.

---

# 1.3.6 "The Forge"

## F1. New items and drops
- [ ] `/tl mats 5`: five each of Ancient Iron, Livingroot Fibre, Cinder Ingot, Prism Shard and Temple Relic. Each has its own sprite and a tooltip naming its floor.
- [ ] `/tl sigil all epic`: five Epic Sigils (Melee, Ranged, Magic, Summon, Tide), each with its own sprite and colour. The tooltip says what it does on armour and on accessories (Tide: armour only).
- [ ] `/tl base all 3 heavy`: three Tier 3 Heavy Armour Bases. The tooltip names the tier and weight and the crafting cost.
- [ ] `/tl essence 50`: Rune Essence stacks to 50 in one slot.
- [ ] On a descent, open several wooden, gold and champion chests. Each holds some of the floor's material. Now and then a chest's rune is a Sigil.
- [ ] Beat a guardian: the hoard has 10-15 of the floor's material, often an Armour Base or a Sigil.
- [ ] Kill Depths enemies: now and then one drops a single material. Champions drop 2-3.
- [ ] Beat Duke Fishron if a floor offers him: he drops a Tide Sigil.

## F2. Armour stats
- [ ] `/tl armour light 1 melee rare`, then `/tl armour heavy 5 ranged epic`. Put each set on and check the defence: 6 for the Tier 1 Light set, 56 for the Tier 5 Heavy set.
- [ ] Each piece's tooltip shows its tier, weight, Sigil, socket count and defence. Defence matches the table in the 1.3.6 dev log.
- [ ] Light set: you move faster. Dashes (Tabi, Shield of Cthulhu) recover faster. `/tl sets` reports the full weight as Light.
- [ ] Heavy set: you move slower and take no knockback.
- [ ] Medium set (`/tl armour medium 3 magic epic`): the chest shows one more socket while the whole set is worn, and loses it when the helm comes off. A rune in that socket goes quiet ("sleeps") and comes back.
- [ ] Pure Melee set: getting hit builds Guard (the damage reduction in `/tl sets` grows, up to 5 stacks) and it fades.
- [ ] Pure Ranged set: every 6th shot is visibly stronger.
- [ ] Pure Magic set: more damage while mana is above 80%; killing with magic gives some mana back.
- [ ] Pure Summon set: one more minion slot.
- [ ] Mixed sets: 2 Melee + 1 Ranged gives Skirmisher (`/tl sets` names it). Three different classes give Prism.
- [ ] Play an heir whose class matches the set (a Knight in Pure Melee): `/tl sets` says affinity "yes".
- [ ] Tide: two Melee pieces and a Tide piece count as Pure Melee.
- [ ] Put the same armour rune on all three pieces at the Runeforge: `/tl sets` lists it under matched runes, and its matched bonus applies.
- [ ] The four new armour runes (Quiver, Leash, Flow, Edge) appear from chests and the Runeforge accepts them. Each tooltip describes its effect.
- [ ] Wear any vanilla armour set (Shadow, Molten): the vanilla set bonus does not apply. A crafted piece over vanilla pieces never triggers one.
- [ ] Old characters: armour from before 1.3.6 with a rune still shows its rune after loading.

## F3. The Smith's Armoury
- [ ] Open the Smith: four tabs (The Forge, Armoury, Tinker's Bench, Storefront). The tab labels fit. The top-left line shows your floor materials on the Armoury tab.
- [ ] **Craft:** with a Base, a Sigil, materials and gold, the scene shows the Base, an arrow and the result in the chosen look. The cost line turns red where you're short. CRAFT is grey until you can pay.
- [ ] Craft a piece: the Base becomes the crafted piece in the same slot, the Sigil is used up, and materials and gold are taken. The piece's icon is the chosen look.
- [ ] Wear it: your character shows the chosen look. Put a vanity piece over it: the vanity piece shows.
- [ ] **Look picker:** with more looks than fit, the arrows page through them. The first look is the weight's default.
- [ ] **Salvage:** `/tl found 3`, then salvage one. You get a Base of the same tier, weight and slot, 2-4 of the material, the piece's runes (in your pack), and "New look in your Wardrobe" the first time.
- [ ] **Re-attune:** with a crafted piece, a different Sigil and a Wayshard. The Sigil changes, the Wayshard and new Sigil are used. Re-attune a worn piece and its stats change at once.
- [ ] **Restyle:** pick another look and press RESTYLE (free). The worn look changes.
- [ ] Favourited and worn pieces appear where expected (worn pieces are marked "(worn)" in Re-attune).
- [ ] **MP:** client A restyles a worn piece. Client B sees A's new look straight away.

## F4. Wardrobe
- [ ] Pick up any vanilla armour piece: within a second it's in the Wardrobe (it shows in the look picker for its slot).
- [ ] `/tl wardrobe` counts looks by slot. `/tl wardrobe all` unlocks every vanilla look; the picker pages through them without lag.
- [ ] Beat King Slime: "New looks in your Wardrobe: Gladiator ..." appears. Check one more guardian.
- [ ] The Wardrobe belongs to the heir: a new heir starts empty.

## F5. Evolution
- [ ] Hold a Terralayer weapon at +2: `/tl refine 2`. The forge's EVOLVE button says "needs refinement +3".
- [ ] `/tl refine 3` and `/tl evolvecost`: the price matches the dev log for the next stage. Without the materials, EVOLVE shows the shortfall in red.
- [ ] With everything, press EVOLVE: the Smith closes, the evolution prompt opens and shows the Smith's price. Decline: nothing is taken. Accept: the price is taken and the weapon evolves to +0.
- [ ] Spend the materials while the prompt is open (drop them), then accept: "The Smith shakes their head" and nothing changes.
- [ ] In the Depths, merging copies of a weapon at +5 or more sometimes offers evolution (rarely). Below +5 it never does.
- [ ] The weapon tooltip shows the Smithy and Depths requirements.
- [ ] `/tl evolve` still opens the free test prompt.

## F6. Tinker's Bench and accessory families
- [ ] Merge two accessories at the bench where one part is stage 2: the result is stage 2 with that part's family.
- [ ] Click "Attune with a Sigil" (top right of the bench): the list shows your accessories (worn and carried, not innate ones), a Sigil row, and the family change.
- [ ] Attune a stage 2 accessory with a Ranged Sigil: it becomes "Keen". The tooltip shows +5% ranged crit. Shards, gold and the Sigil are taken.
- [ ] Stage 3 with Magic gives "Sage" (+60 mana and lower mana cost). Stage 1 with Summon gives "Loyal".
- [ ] Attune a stage 0 accessory with Magic, then pick up a second copy: the merged copy is "Lucid".
- [ ] Save and quit, reload: the Keen, Sage and Lucid accessories keep their modifiers.
- [ ] The Goblin Tinkerer's reforge (if available) never rolls Steady, Keen, Deadeye, Lucid, Arcane, Sage, Loyal, Devoted or Sovereign.
- [ ] The Tide Sigil doesn't appear in the bench's Sigil row.

## F7. Legend Shrine, Hone and Exalt
- [ ] `/tl legend ready` (holding a Terralayer weapon): it becomes Epic +10 and you get the materials and 50g. Then `/tl legend on`, `/tl enter 1`, find a shrine.
- [ ] The prompt reads "Legend Shrine - raise your held Epic weapon at +10 to Legendary ...". Using it makes the weapon Legendary, takes 5 of each material and 50g, and keeps refinement and runes.
- [ ] Try with a Rare weapon, at +9, without one material, without the gold: each gives its own message and takes nothing.
- [ ] `/tl legend off`. On floors 3-5, a natural Legend Shrine turns up now and then (amber and gold room, with an Adamantite Forge).
- [ ] Room rewards: Hone is never offered for an Epic weapon; Exalt only for Uncommon or Common. The card text shows the rarity it will reach.
- [ ] **MP:** client A uses a Legend Shrine. Client B sees A's weapon as Legendary (its glow and name colour).

## F8. Rune Merger
- [ ] Open a Runeforge: "Rune Merger" sits under the purse. It works at home and at a Field Runeforge.
- [ ] `/tl dupes 7` and `/tl essence 20`. In the merger, the left list groups the seven runes ("x7 | 4 for Uncommon").
- [ ] The circle shows the result in the middle, the inputs around it and the recipe below. MERGE is lit.
- [ ] "Feed +1" three times: the result odds go up 4% each. "Feed +1" stops when no runes are left.
- [ ] Merge: one Uncommon rune of the same type appears with the odds shown. The used runes, Essence and gold are gone.
- [ ] With only 2 runes and enough Essence, the recipe shows Essence standing in for 2 runes, and the merge works. With 1 rune it doesn't.
- [ ] Uncommon to Rare asks for 3 Cinder Ingots (`/tl mats`).
- [ ] Break down: click a rune on the right once (it asks again), then again: the rune is gone and Essence appears. Clicking a different rune in between doesn't break the first.
- [ ] Sigils: `/tl sigil melee common 4`, merge them into an Uncommon Melee Sigil.
- [ ] Favourited runes don't appear in either list.
- [ ] Right-clicking a rune in the inventory no longer fuses it. The rune tooltip points to the merger.
- [ ] The Rune Vault accepts Sigils and Essence. A stack of Essence takes one space.

## F9. Runeweaver
- [ ] Her shop has six runes, then two Sigils, then the pouch. Sigils show "In stock".
- [ ] Buy a Sigil: the stock counts down, and the last one leaves the shelf. After the next descent the stock changes.
- [ ] Her new lines mention the merger, Essence and Sigils. None mention right-click fusing.
- [ ] **MP:** A and B each see their own stock and buying doesn't affect the other's shelf.

## F10. Languages
- [ ] Switch to German, then Chinese: new item and modifier names are translated. New tooltips and UI text are English (expected for now) and nothing shows a raw key like `Mods.Terralayer...`.
- [ ] The Smith's tabs and the Runeforge buttons still fit in German.

---

# 1.4 "Trials"

`/tl help trials` lists the commands used below. Most Master tests are quickest in single player with `/tl master on` and `/tl guardian <name>`. Repeat a few for real: `/tl difficulty master`, `/tl enter <floor>`, `/tl boss`. The real fight also checks that the mechanics stay inside the arena.

## T1. New weapon runes
- [ ] `/tl newrunes`: eleven Rare runes. Each tooltip names its class ("Ranged rune", "Melee rune" and so on) and its effect.
- [ ] Socket a class rune into a weapon of another class (Cleave into a bow): the weapon tooltip adds "(Melee rune: no effect on this weapon)" under it, and it does nothing in a fight.
- [ ] **Ranged:** Ichor and Cursed shots sometimes inflict their debuff. Ricochet shots bounce to a nearby enemy. Piercing shots go through more enemies.
- [ ] **Melee:** Riposte: a hit soon after you take damage deals visibly more. Cleave: swings hit enemies in a wider arc.
- [ ] **Magic:** Echo: a cast sometimes repeats a moment later at half damage. Overflow: kills give mana back.
- [ ] **Summon:** Pack Tactics: minions hit harder the more you have out. Tagmaster: after a whip tag, a minion's next hit always procs its runes. Sentinel: sentries fire faster.
- [ ] Chests and room rewards drop the new runes, and more often your heir's class runes. The Runeforge and the merger accept them.

## T2. Synergies
- [ ] `/tl synergy all`. Socket Ember and Frost into one weapon: the tooltip lists "Thermal Shock". Hit an enemy until it is burning and frostburnt: a burst of bonus damage, at most about once a second.
- [ ] Hive and Venom on one weapon: the bees inflict Venom (green-purple dust on the enemy).
- [ ] Storm and Frost on one weapon: lightning reaches further between frostburnt enemies.
- [ ] Splitting with any other rune: the tooltip notes that split shots carry the other runes at half the proc chance.
- [ ] A Midas weapon with Fortune armour: enemies sometimes drop Refinement Shards. There is no tooltip line for this (on purpose).

## T3. Rune forms
- [ ] `/tl forms`: a Starfall rune, a Fortitude rune and a Melee Sigil at each rarity. Each rarity has its own stone shape: Crumble, Fragment, Slab, Runestone, Glyph.
- [ ] The rune's glyph sits over the stone in the rune's colour. It is faint on Common and strong on Legendary, and the Legendary glyph pulses.
- [ ] Item names use the form: "Starfall Slab", "Fortitude Glyph".
- [ ] Check the same items in the inventory, dropped on the ground, in the Rune Vault, and in the Runeforge and merger lists. Each looks right and is the right size.
- [ ] Turn on a colour-blind check (grey-scale screenshot): you can still tell the five rarities apart by shape.

## T4. Relics
- [ ] `/tl relic all`: six Relics with their own sprites. Each tooltip says what it does.
- [ ] Rune Charm (holding Ember): any weapon you use procs Ember at half strength. Equip a second Rune Charm: only one works (the tooltip says so).
- [ ] The Rune Charm can't go into the Demon Heart slot (T9).
- [ ] Ashen Heart: getting hurt sets nearby enemies on fire and throws fireballs at them, at most about once a second.
- [ ] Prism Lens: every 10th magic shot also fires a rainbow beam.
- [ ] Conductor's Baton: a whip tag spreads to enemies near the tagged one.
- [ ] Hunter's Mark: after 5 ranged hits in a row on one enemy, the next hits deal +15%.
- [ ] Cracked Hourglass: using your heir ability gives back 20% of its charge.
- [ ] **Crafting:** `/tl relic trinket 3`, `/tl mats 10`, `/tl coins 50`, `/tl sigil all epic`, plus a rune. At the Smith, open Armoury > Relics. Each craftable Relic shows what it needs (a rune for the Charm, a Summon Sigil for the Baton, a Ranged Sigil for the Mark, an Epic or better Sigil for the Hourglass). The cost turns red where you're short.
- [ ] Craft a Rune Charm from a Frost Runestone: the charm keeps the rune and its rarity (check the tooltip).
- [ ] The Ashen Heart and Prism Lens show as guardian finds only (floor 3 and floor 4 hoards). They can't be crafted.
- [ ] Beat a guardian a few times: Trinkets turn up in about half the hoards.

## T5. Capstones
- [ ] `/tl capstone ready knight`: a stage-5 Knight weapon at +10, a Legendary Melee Sigil, the materials and the gold. At the Smith, Armoury > Capstone shows the weapon, an arrow and Meowmere.
- [ ] Forge it: Meowmere is Legendary at +0. It keeps the old weapon's runes and mastery, and the tooltip shows an empty Signature socket.
- [ ] Try with a weapon at +9, a spare, a stage-4 weapon, an Epic Sigil, a Sigil of another class, or without one material. Each gives its own reason and takes nothing.
- [ ] A Tide Sigil works for any class.
- [ ] `/tl capstone all`: all ten capstones. In a Terralayer world, check that their damage is about 1.3x the best stage-5 weapon of the class: strong, but not a one-shot on floor 5.
- [ ] `/tl zenith`: forge the Zenith from the three swords at +10 and the Meowmere. All four are used up, and the Zenith is about 1.5x.
- [ ] The Corsair, Discordant, Lunarch and Empress have no capstone: their stage-5 weapons are refused with "not a stage-5 weapon with a capstone". (The Tidecaller, also secret, has the Piranha Gun.)
- [ ] **MP:** A forges a capstone. B sees it as Legendary (glow and name colour) in A's hand.

## T6. Unique runes and the Signature socket
- [ ] `/tl unique` and `/tl capstone knight`. Hold the Meowmere and right-click Dogmere: it goes into the Signature socket and the tooltip names it.
- [ ] Meowmere with Dogmere fires dogs instead of cats, with the same damage. Swap to `/tl signature none`: cats again.
- [ ] Right-click Bluefire onto a capstone: hits burn and frostburn at once. With an Ember or Frost rune too, Thermal Shock goes off with no second rune needed.
- [ ] A unique rune can't go into a normal socket (the Runeforge doesn't take it). Right-clicking one with no capstone in your pack says "You carry no Legendary capstone to set it in."
- [ ] Right-click a different unique rune onto a capstone that already has one: they swap (the old rune comes back to you). The held capstone is used first, else one with an empty socket.
- [ ] Save, quit and reload: the Signature stays.

## T7. Master guardians (single player, quick pass)
`/tl master on`, then `/tl guardian <name>` for each. Check that the attack appears, hurts about right (not a one-shot unless stated), and looks clean.
- [ ] **King Slime:** below half life it turns gold (an announcement, much higher defence) and spits gold gel at you.
- [ ] **Eye of Cthulhu:** in phase 2 it breathes a cone of fire. `/tl bluefire`: the flames turn blue, and killing it drops the Bluefire rune.
- [ ] **Bluefire for real:** on a Master descent, hit the Eye with a Frost rune proc. The announcement plays once, and the Eye drops Bluefire.
- [ ] **Queen Bee:** a swarm of tiny bees moves as one cloud (at most 24). Pale wind crescents arc from her wings and slow you.
- [ ] **Deerclops:** icicles hang from the ceiling, shiver and fall. They don't hurt while hanging.
- [ ] **Skeletron:** kill both hands. Four rune arms grow back: Starfall stars, Ember fireballs, Frost icicles thrown at you, and a Storm spark ring. Their hits inflict their debuff. Each arm drops its Rare rune when killed. The arms don't jitter or teleport while idle.
- [ ] **Wall of Flesh** (`/tl enter 3`, `/tl boss` on Master): demon sickles in an arc, fireballs raining from the ceiling, and a laser from one of its eyes. The laser shows a thin aim line for a second before it fires. Dodge the aim line and you're safe.
- [ ] **The Destroyer:** its head glows red, and touching it kills you outright (on Master only). Probes come in three kinds: kamikaze probes dive at you and die when they hit; defensive probes make the segments take 25% less damage while any is alive; high-damage probes hit harder.
- [ ] **Skeletron Prime:** while it spins, it fires a ring of red lasers. Otherwise its eyes fire lasers.
- [ ] **The Twins:** a thin electric line joins them. Touching it hurts and electrifies you. In phase 2, Spazmatism fires a ring of cursed flames and dashes every few seconds. Retinazer fires a spread of 5 lasers (the middle one is big and inflicts Ichor) and sometimes circles you.
- [ ] **Queen Slime:** the ground she lands on turns sticky (a pink overlay) and slows you. It clears when the fight ends. In phase 2 she dashes.
- [ ] **Plantera:** poison clouds. Her vines to her hooks hurt and poison. In phase 2 she spits cursed flames. Hits from the front (into her mouth) deal full damage, hits from the sides and back deal half. Her tentacles sometimes break loose and chase you.
- [ ] **Golem:** spikes burst up when it lands. Its fists move twice as fast while punching. When the body is beaten, the freed head spins and can be hit (a quarter of the Golem's life).
- [ ] **Empress of Light:** during the Sun Dance she heals a little (about 7%).
- [ ] `/tl master off`: the same bosses fight as before 1.4.

## T8. Master guardians (real descents and multiplayer)
- [ ] `/tl difficulty master`, `/tl enter 1`, `/tl boss`: the floor guardian uses its Master attacks only in the arena. Leave the arena: no more Master attacks follow you.
- [ ] Damage check: on floors 1 and 5, a Master guardian's attacks are dangerous but you survive several hits in fitting armour.
- [ ] `/tl difficulty expert` and fight a guardian: no Master attacks (Expert still uses Master AI, as in 1.3.5).
- [ ] Floor 4 on Master with the Destroyer as guardian (repeat `/tl enter 4` until it's the Destroyer): it arrives with its whole body, and the body stays attached for the fight. (A head in the first NPC slot used to lose its body.)
- [ ] Floor 5 Golem on Master: spikes burst up each time it lands from a jump, not only once.
- [ ] Floor 4 Queen Slime on Master: the pink sticky overlay appears where she lands, during the real fight and not only with `/tl guardian`.
- [ ] Twins on Master: Spazmatism's cursed flames, its phase-2 ring included, bounce off walls a few times before they fade.
- [ ] **MP:** the Twins' line hurts whoever touches it, on both clients. Both see it in the same place.
- [ ] **MP:** Queen Slime's sticky ground slows both players, and both see the overlay.
- [ ] **MP:** a kamikaze probe that hits B disappears for A too (it doesn't keep flying on the server).
- [ ] **MP:** B's Frost rune hits the Eye: the Eye turns blue for both, and the announcement shows once.
- [ ] **MP:** Skeletron's rune arms, Plantera's loose tentacles, the Golem's spinning head and Retinazer's circling look the same on both clients (no rubber-banding).
- [ ] **MP:** the Destroyer head's touch kills A and B alike.

## T9. Heart of the Wall and the Demon Heart
- [ ] `/tl heart quest`: "Heart of the Wall" appears on the Herald's board as a unique notice. It needs Master and says to start from floor 1 and slay the Wall on floor 3.
- [ ] Without `/tl`: reach a Master adventurer rank and beat the Wall once; the notice appears by itself.
- [ ] Accept it, `/tl difficulty master`, `/tl enter 1`, then reach floor 3 and beat the Wall: the quest completes. Start from floor 2 instead: it doesn't.
- [ ] Beating the Wall on Master after starting from floor 1 drops a Demon Heart for each party member, with an announcement (the quest isn't needed for the drop).
- [ ] `/tl heart give`: right-click the Demon Heart. It's eaten and an extra accessory slot appears. This works in a Normal world too.
- [ ] Right-click another Demon Heart: nothing happens (the tooltip says your slot is already open).
- [ ] Put an accessory in the new slot: its effect works. Put a Rune Charm there: refused while another Rune Charm is worn.
- [ ] Save, quit, reload: the slot and its accessory are still there.
- [ ] When the heir's line ends and a new heir starts, the slot is gone with everything else (it belongs to the heir). The new heir can eat a new Demon Heart.
- [ ] `/tl heart clear` hides the slot; `/tl heart slot` shows it again with the accessory still in it.
- [ ] **MP:** B eats a Demon Heart. A sees B's extra accessory working (for example its visible effect).

## T10. Colosseum torches
- [ ] `/tl torches`: five torches (Halls, Verdant, Cinder, Prism, Temple), each with its own flame colour and a tooltip naming where it comes from.
- [ ] Sources: the Halls torch drops from Hoplites now and then; the Peddler always sells the Verdant torch on floor 2; floor 3 room clears sometimes give the Cinder torch; floor 4 floor quests sometimes reward the Prism torch; the floor 5 guardian (Golem) drops the Temple torch.
- [ ] The Peddler now sometimes sells Bombs.
- [ ] Using a torch anywhere else gives a reason: not Master, not floor 1, not in the Marble Cave, room not cleared, missing part of the set, that torch already planted, or no floor in front of you.

## T11. The Paladin Colosseum
- [ ] `/tl difficulty master`, `/tl enter 1`, `/tl marble`. If there's no Marble Cave, `/tl home` and `/tl enter 1` until there is one.
- [ ] Clear the room (fight, or `/tl marble clear` once the enemies arrive). `/tl torches`, then plant each torch: it appears where you stand and lights the area. An announcement counts them.
- [ ] Throw a bomb near one of the room's rifts (within about 8 tiles): a portal opens and the torches are spent. Away from the rifts, nothing happens.
- [ ] Step into the portal: you arrive in a marble and sand arena. Wave 1 is six Paladin champions, each with one affix, coming from the far side.
- [ ] Wave 2: three Paladins with two affixes each. Wave 3: one Paladin with all four. Each Paladin's name lists its affixes and its aura colour blends them.
- [ ] A Paladin's hit never takes more than 90% of your max life (the guardian hit cap on Master), even at full life with no armour. Six at once can still kill you.
- [ ] Gladiators don't drop champion loot. Winning drops a Paladin's Hammer and the Dogmere rune, with an announcement.
- [ ] The return portal at the west end ("Back to the white cave") takes you back beside the portal. The cave's own rifts still work.
- [ ] Leave the arena mid-fight (die or `/tl home`): after 5 seconds the gates close and the portal waits. Enter again: the fight restarts from wave 1.
- [ ] While someone is in the arena, other floor rooms keep their enemies, and the next floor doesn't start.
- [ ] `/tl colosseum status`, `skip`, `reset` all work and report correctly.
- [ ] **MP:** A plants three torches and B, who carries the full set, plants the other two. A sets off the bomb. Both can enter, both fight the same waves, and both see the torches, portal and Paladins in the same places.
- [ ] **MP:** A stays in the cave while B fights: A's floor doesn't reset or lose its rooms.

## T12. Dev commands
- [ ] Each command in `/tl help trials` does what its line says, in single player.
- [ ] In multiplayer, `/tl master` and `/tl guardian` say they're single player only. `/tl colosseum open`, `skip`, `reset`, `/tl marble clear` and `/tl bluefire` work from a client and affect both players.

## T13. Languages
- [ ] German and Chinese: the new item, NPC and projectile names are translated. New tooltips, announcements and UI text may be English. Nothing shows a raw key like `Mods.Terralayer...`.
