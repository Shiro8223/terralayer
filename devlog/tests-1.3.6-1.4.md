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
