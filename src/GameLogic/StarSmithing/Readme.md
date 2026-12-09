# Star Smithing

Players with the Star Smith's Hammer change their own items (Hidden-Babylon `docs/star_smithing.md`). This folder is the
shell (PR 3): the hammer, the smith's level and experience, and four actions on an item of the inventory. Recipes,
the bench, effects and auras come in the later PRs.

- `StarSmithingFeaturePlugIn` (feature `star_smithing`, bit 26, off by default; `StarSmithingConfiguration`: the hammer's
  group and number, 2/1000; the durability an action takes, 5; the Zen a recolour costs, 500,000). It sends the smith's
  state, `C1 EE 91 StarSmithState` (hammer in a hand, broken, level, experience, experience to the next level, the
  hammer's durability), on every map entry and when the hammer is put on or taken off.
- Actions, each answered by `C1 EE 97 StarSmithResult` and a new EE 91: recolour (`C1 EE 93`, the 31 look bytes of
  `ItemLookBytes`, then the bag slots of the colour dye and of the Radiant Dye; only the colours are kept, a weapon effect
  comes with recipes; costs Zen and spends dyes, below), name (`C1 EE 94`),
  lore (`C2 EE 95`), lock (`C1 EE 96`). `StarSmithRules.Check` decides in this order: the switch, the hammer in a hand,
  its durability (not for a lock), the place (no trade, open shop, duel or event), the item (an item of the inventory,
  not the hammer), the lock, the Zen of a recolour. A name or lore then goes through the text moderation
  (`TextModerationPlugIn.Check`); an empty one removes it. Each change writes the item's `ItemCustomization` (a new
  record is Common), raises its `Version` and calls `ItemCustomizationCache.Forget`, so everyone who sees the item gets
  it at once (EE 39). A lock is permanent for players (`Locked`, `LockedAt`); only an admin unlocks.
- A done action first shows the smith hammering at a bench to the smith and everyone who sees them,
  `C1 EE 92 StarSmithAnimation` (the smith's id as each receiver knows it, the action, 3 strikes); clients hold the
  smith's result line until the last strike (PR 4).
- The smith's level and experience are on `Character` (`StarSmithLevel`, 0 read as 1; `StarSmithExperience`).
  `StarSmithLevels`: 1 to 100, round(100 * L^1.6) to the next level; experience comes with recipes.
- The hammer item and its place in Hanzo's shop are a data update (`AddStarSmithHammerUpdatePlugIn`).

## Dyes
A recolour spends dyes (Hidden-Babylon `docs/star_smithing.md` section 9):
- `StarSmithingConfiguration.Dyes` (`StarSmithDye`: the item, up to 8 swatches as 0xRRGGBB, the strength cap, and the
  Hue, Keep and Radiant flags). The defaults (`DefaultDyes`) are 14/1000-1014: eight basic dyes (four shades of their
  colour, strength up to 85), five rare ones (three special colours, full strength, the keep mask), the Prismatic Dye
  (the hue shift) and the Radiant Dye (the glow).
- `StarSmithDyes.Check` decides a recolour after `StarSmithRules.Check`: the original colours spend no dye; any other
  look needs a colour dye in the slot named, one of its swatches, at most its strength, the hue shift only with a Prismatic
  Dye, the keep mask only with a rare one, and a glow only with a Radiant Dye beside it, in a swatch of the colour dye.
  `EE 97` says `NoDye` (9) or `WrongDye` (10). A done recolour takes one of each dye it used (`SpendOneAsync`: one off the
  stack, or the item when it was the last).
- `C2 EE 98 StarSmithDyes` goes with EE 91 while the hammer is in a hand, so the client shows only swatches the server
  accepts.
- Items and offers are a data update (`AddStarSmithDyesUpdatePlugIn`, `StarSmithDyeItems`): stacks of 20, the basic dyes
  at Hanzo, the others in one drop group on every map from monster level 60 (one kill in 2,500). The Season 21 shops keep
  them at Hanzo like the hammer.
- The website edits the table (`StarSmithingOperations`, `smithing.dyes` and `smithing.setDyes`, previewed and applied,
  checked by `StarSmithDyes.Validate`: at most 64 dyes, each an item that exists, none twice, 1 to 8 colours, the Radiant
  Dye bare). Players get the new table with their next EE 91.

Tests: `tests/MUnique.OpenMU.Tests/Babylon/StarSmithRulesTest.cs`, `StarSmithLevelsTest.cs`, `StarSmithingViewTest.cs`,
`ItemLookBytesReadTest.cs`, `StarSmithDyesTest.cs`; `tests/MUnique.OpenMU.Persistence.Initialization.Tests/StarSmithDyesDataTest.cs`;
`tests/MUnique.OpenMU.Web.Tests/Site/StarSmithingOperationsTests.cs`.

## Constellation Forge

> Since PR 7a the Forge plays by geometry: free nodes, shape matching, fault lines, stash and layers. The sky of 12
> stars, links, hints and voids below is history; "PR 7a contract" at the end is what the code does now. The beat, the
> recipes' targets and ingredients, the outcomes and boosts, the attunement, the Guidebook's rows and the experience
> stay as written here. Code: `StarSmithGeometry`, `StarSmithAccuracy`, `StarSmithHull`, `StarSmithFaults`,
> `StarSmithLayers`, `StarSmithForge`, `StarSmithForgeAttempt`, `StarSmithForgeAttemptMessage`; the item's layers are
> `ItemCustomization.Layers` (migration `AddStarSmithLayers`); the update is `AddStarSmithConstellationsUpdatePlugIn`.
> Tests: `StarSmithGeometryTest`, `StarSmithForgeTest`, `StarSmithForgeWireTest`, `StarSmithGuidebookTest`,
> `StarSmithLayersTravelTest`, `StarSmithConfigValidatorTest`, `ItemCustomizationViewTest`, `StarSmithConstellationsTest`;
> `StarSmithRecipesDataTest` (initialization), `StarSmithConstellationPacketsTest` (packets).

Every recipe attempt is played as the Forge minigame (Hidden-Babylon `docs/star_smithing.md` section 10). This is its
rule core, deterministic from a seed so the server can deal an attempt again and verify it, its wire, the recipes, the
Guidebook and the experience (below). An attempt lives on the player; the Guidebook is stored on the character.

- Recipes: `StarSmithRecipes.Candidates` lists the recipes a target and its ingredients can make, the most specific
  first (`Match` is its first); `Chance` is the base, +0.15% a smith level (15% at most) and the catalysts, capped by
  the recipe's maximum; `Magnitude` scales a roll by `1 + 0.5 * (L / 100)^0.8`. A recipe has a `Shape`, an `OnFail`
  and a `Risky` flag.
- `StarSmithShape`: the stars it links, in drawing order; `Ordered` false lets it start at either end; `Exact` or
  `Extendable` (each link past it adds `ExtensionPercent`, up to `MaximumExtension` links). `IsPrefix` is the guidance
  test, `Extension` the completion test, `Follows` either.
- `StarSmithSky.Deal(seed, recipes, target, level, ingredients, catalysts, bonus, rules)`, with its own SplitMix64
  dice (`StarSmithDice`), draws in a fixed order: 12 positions in the item's box (0 to 1, kept apart), elements (fire,
  frost, storm, shadow, light) and values (1 to 5), then voids. Each recipe rolls its chance; a failed roll puts a void
  on its shape past the first star, so following that shape cracks. Two exploration voids lie on stars of no shape. A
  Jewel of Guardian (14/31) reveals one void. Hints are shape edges, 1 + level / 20 of them, clarity 0.25 to 1. Links
  join each star to its 3 nearest and include every shape edge. Strikes: 2 + the ingredient count, at most 12.
  `Guidance(path, known)` is the recipes the path is still a prefix of. `StarSmithForgeRules` holds the numbers.
- `StarSmithBeat(interval 800, tolerance 90, round-trip cap 150)`: beats fall every interval after the start; a strike
  within tolerance + round trip (capped) of the nearest beat is clean, within twice that (at most half a beat) shaky,
  else late. Server time only. A second strike on the same beat is late.
- `StarSmithForge.Start(sky, beat, start, roundTrip, level, known)`, then `Strike(star, serverTime)` and `Seal()` or
  `Abandon()`; states drafting, sealed, cracked, abandoned. A strike is refused (and changes nothing) when not drafting, for no such star, no
  strikes left, a used star or one not linked to the last. A void cracks: the recipe the path follows decides by its
  `OnFail`; a destroy needs a risky recipe and no Guardian, else the ingredients are lost. A seal gives the longest
  completed shape's recipe (or the attunement, null, capped at Uncommon), the element mix by value and the dominant
  element, the rarity, the magnitude factor and the Guidebook's first-completion flag.
- Rarity rewards pushing your luck. `Progress` is the struck stars over the completed shape's length in permille; an
  extendable shape counts its extensions up to its cap (a 3-star shape with 3 extensions is 2,000). The score is the
  clean share times the progress, plus 250 * level / 100: Common under 300, Uncommon under 500, Rare under 800, Epic
  under 1,300, Legendary under 2,000, else Mythic. So one clean strike and a seal is at most Uncommon, a full shape all
  clean is Epic, a half-clean one at most Rare, and Mythic needs every extension of a short shape struck clean.

### Positions are a layout hint

The rules play on the graph only: stars, links and shapes. A star's `X` and `Y` (0 to 1 in the item's box) are a hint
of the layout. The client lays the stars out over the item's real 2D silhouette, from the rendered picture's alpha,
and may move a star inside the silhouette as long as the stars keep their relative order (left to right, top to
bottom) and every link stays drawable. No rule depends on positions, let alone pixels; the server never checks them
(`RulesIgnoreStarPositions`).

### Wire

Packets `C1 EE 99` to `C1 EE 9F` (`docs/Packets`, generated from `BabylonPackets.xml`); multi-byte numbers are little
endian. The handlers are no-ops while Star Smithing is off (`StarSmithingFeaturePlugIn.Get` is null). The plug-in's side
is `StarSmithingFeaturePlugIn.Forge.cs`.

The client sends:
- `C1 EE 99 StarSmithForgeStart`, 21 bytes: 4 target slot, 5 ingredient count, 6 catalyst count, 7-16 ten ingredient
  slots, 17-20 four catalyst slots (0xFF unused). Checked in this order: an attempt already running (12), then
  `StarSmithRules.Check` for the new action `Forge` (5): hammer, durability, place, item, lock; then the slots (13: empty,
  named twice, the hammer or the item); then at least one ingredient (14 `NoIngredients`; catalysts never count as one). Ingredients no recipe takes still start, the attunement below; 11 `NoRecipe` is no longer sent. Each ingredient slot
  is one unit of its item (a stack gives one); a Jewel of Guardian (14/31) among the catalysts reveals a void and
  protects the item. On a start the ingredients, the catalysts (one each, like a dye: off the stack, or the item when it
  was the last) and the hammer's durability are spent at once, so leaving or losing the connection never keeps them.
- `C1 EE 9A StarSmithForgeStrike`, 5 bytes: 4 the star's index. The server stamps the time on arrival
  (`Environment.TickCount64`).
- `C1 EE 9B StarSmithForgeSeal`, 4 bytes.
- `C1 EE 9C StarSmithForgeAbandon`, 4 bytes: like a crack off every shape (`StarSmithForge.Abandon`, state
  `Abandoned`): the ingredients are lost, the item stays.

The client receives:
- `C2 EE 9D StarSmithForgeSky`: 5 result (0 started, else the EE 97 codes and 11-13 above; then only the header is
  filled), 6 target slot, 7 strikes, 8 risk (`StarSmithSky.Risk`: the worst fate among the sky's recipes after
  protection, 0 ingredients lost, 1 downgraded, 2 destroyed), 9 star count, 10-11 beat interval ms, 12-13 ms to the
  first beat, 14 entry count, then 5-byte entries (kind, A, B, C, D): the stars in index order (0, index, X, Y as 0 to
  255, 1 when it is the void a Guardian reveals), the links (1, a, b, 0, 0), the hints (2, from, to, clarity 0 to 255, 0).
  At most 255 entries. `StarSmithForgeSkyMessage.From` builds it field by field from the sky.
- `C1 EE 9E StarSmithForgeStrikeResult`, 12 + 2 per guidance recipe: 4 answer (0 linked, 1 cracked, 2 no attempt
  running, 3 no such star, 4 no strikes left, 5 the star is struck, 6 not linked to the last), 5 star, 6 element (0
  fire to 4 light), 7 value, 8 flags (1 void), 9 timing (0 clean, 1 shaky, 2 late), 10 strikes left, 11 guidance count,
  then the recipe numbers (2 bytes each, at most 60). A refused strike shows nothing of the star and no guidance.
- `C1 EE 9F StarSmithForgeResult`, 19 bytes: 4 outcome (0 sealed, 1 cracked, 2 abandoned, 3 timed out, 4 seal or abandon
  refused: no attempt or nothing struck, then nothing else is filled), 5 flags (1 the attunement, 2 the first
  completion), 6-7 recipe (on a crack the one the path was on; 0 the attunement), 8 rarity, 9 extension, 10 dominant
  element (0xFF none), 11 fate (0 ingredients lost, 1 downgraded, 2 destroyed; 0xFF when sealed), 12-16 the element mix
  (fire, frost, storm, shadow, light), 17 clean strikes, 18 strikes. Then EE 91 and, for a changed item, its
  customisation as today (EE 39).

Applying: a seal writes the rarity into the item's `ItemCustomization` (`SaveAsync`: a new record when there is none,
`Version` up, `ItemCustomizationCache.Forget`) and shows EE 92 (action 5, `Forge`) to everyone who sees the smith. A
crack applies the fate: a downgrade clears the customisation (name, lore, look, rarity), a destroy removes and deletes
the item. Then the smith's experience and Guidebook (below). PR 6: a seal also rolls the recipe's outcome and stores its
boosts and the smith's level on the record, and a downgrade clears them ("Outcomes and boosts" below).

Never sent before a star is struck: its element, its value and whether it is a void (except the revealed one), nor
which recipes the sky holds beyond the smith's known ones. `StarSmithSky.Stars` holds all of them, so the packet is
built field by field, never by copying a star (`TheSkyHidesUnstruckStarsAsync` compares the bytes of skies that differ
only there).

Every Star Smithing packet writer clears its buffer before it writes: the connection's output memory is pooled, and a
field left unwritten (like the spare last byte of `C1 EE 97 StarSmithResult`) would otherwise carry old bytes.

Decided for the wire step:
- Attempt state: `StarSmithForgeAttempt` on `Player.StarSmithForge`: the seed (a cryptographic random 64-bit number,
  never sent), every input of the deal, the forge, the target's slot and persistent id, and each accepted strike with
  its server time. `Replay()` deals the sky again and plays the strikes and the ending again to verify the attempt. One
  attempt per player; it lives in memory only.
- Round trip: a client claim is never trusted. Since PR 6 the server measures it with its own beat ping (EE F3/F4,
  `StarSmithRoundTrip`, the lowest of the last 3 samples, 0 with none) and a start uses it, capped by `RoundTripCapMs`.
  The beat settings are on `StarSmithingConfiguration` (800, 90, cap 150).
- Timeout: an attempt with no strike for `ForgeIdleTimeoutSeconds` (60) ends as an abandon (outcome 3), the safe choice:
  an idle seal could hand out a result nobody played for, an idle crack could destroy an item.
- A start needs at least one ingredient (14 `NoIngredients`, appended so the other codes keep their numbers; jewels are catalysts, never ingredients). With ingredients and no fitting recipe the attempt starts anyway: a sky with no recipe shape (only the exploration voids), and a seal attunes ("Attunement" below).

### Recipes

`StarSmithingConfiguration.Recipes` defaults to `DefaultRecipes()`: the design's five weapon shapes (the demo
Guidebook of Hidden-Babylon `src/modules/star_smithing/forge.ts`) and, since PR 6, two for armour, two for wings, one
for pendants and one for rings. Each has a `Name`, a hint for its sealed row, the smith `Experience` it gives and an
outcome table (boosts by tier, "Outcomes and boosts" below):

| # | Name | Item | Stars | Match | On fail | Exp | Hint | Boosts |
|---|---|---|---|---|---|---|---|---|
| 1 | The Serpent | weapon | 0, 1, 2, 3, 4, 5, 6 | exact | downgraded | 120 | Seven scales, from the point down to the hand. | damage, crit, excellent, speed |
| 2 | Twin Fangs | weapon | 9, 6, 10 | extendable | lost | 40 | Two fangs bite across the guard. | crit, damage, excellent |
| 3 | Ember Ring | weapon | 6, 7, 8 | extendable | lost | 40 | A ring of embers wraps the grip. | speed, damage, mana |
| 4 | Storm Spine | weapon | 6, 4, 2, 0 | exact | destroyed (risky) | 60 | Lightning climbs the blade in leaps. | damage, speed, crit |
| 5 | Wyrm Coil | weapon | 1, 11, 3, 5 | exact | lost | 60 | Four stars knot themselves around the blade. | excellent, damage, crit |
| 6 | Aegis Weave | armour | 3, 4, 8, 7 | exact | lost | 50 | Four plates lock over the heart. | defense, HP, absorb |
| 7 | Bulwark Knot | armour | 2, 9, 6 | extendable | lost | 40 | A knot of three holds where the blows land. | absorb, defense, HP |
| 8 | Featherfall | wings | 1, 10, 4, 7 | exact | lost | 60 | Four feathers drift and never touch the ground. | HP, absorb, damage |
| 9 | Tempest Pinions | wings | 11, 3, 9, 5, 8 | exact | lost | 70 | ingredient: a Season 6 skill orb (12/7) | speed, damage, mana |
| 10 | Heart of Embers | pendant | 6, 2, 10 | extendable | lost | 40 | none | mana, damage, excellent |
| 11 | Circle of Tides | ring | 0, 4, 8 | extendable | lost | 40 | Three tides meet and never end. | HP, mana, crit |

All have a 60% base chance (95% at most) and take the same family: any mix of the Season 6 skill orbs (12/7-48) and
scrolls (15/0-14), up to ten of each. One family puts every shape of an item kind in one sky, so exploring off the
known shapes finds the hidden ones; the target rule (`StarSmithTargetKind`: weapon, armour piece, wings, pendant, ring,
a minimum level, excellent or not) keeps the kinds apart. A new database gets them with the plug-in's default
configuration; an existing one through `AddStarSmithRecipesUpdatePlugIn` (PR 5: fills an empty list once) and
`AddStarSmithItemRecipesUpdatePlugIn` (PR 6: adds every default number the list lacks and gives a stored default recipe
without outcomes its default table; an operator's recipe on a number is never overwritten).

A recipe's own `Catalysts` add their chance when they are among the attempt's catalysts; the balance's chance bonus
(`StarSmithForgeRules.LevelChance`, set from `Balance.Chance` when the configuration is checked) replaces the fixed
+0.15% a level.

### Outcomes and boosts

- `StarSmithOutcomes.Roll(recipe, rarity, factor, seed, balance)`: one outcome by weight among those whose tier the
  forge's rarity reaches (none: the lowest tier), its own dice from the attempt's seed (salted), each boost rolled in its
  range, times the factor (`1 + extension * ExtensionPercent / 100` times `Balance.LevelFactor(level)`), clamped to the
  PvE per-item cap (a stat without a PvP value: the lower cap), and only the tier's `BoostSlots`.
- The record: `ItemCustomization.Boosts` ("stat:value" x100, `StarSmithBoosts`) and `SmithLevel`, migration
  `AddStarSmithBoosts`.
- In play: `StarSmithBoostBook` (item id to boosts, filled when a player first enters a map with Star Smithing on and on
  every seal or downgrade, which also rebuilds a worn item's power-ups) and `StarSmithItemPowerUpFactory`, the decorator
  `GameContext` puts over `ItemPowerUpFactory` (no boost while the feature is off). Each item's value goes into a pool
  attribute per stat and context; one capped element per pool feeds the real attribute, so the total cap holds whatever
  item came first and is recounted when one comes off. `StarSmithBalance.Ceiling` stops any cap. PvP damage and absorb
  are two new attributes (`Stats.StarSmithDamageIncreasePvp`, `StarSmithDamageReceiveDecrementPvp`) applied in the PvP
  branch of `AttackableExtensions`.
- The tooltip gets them through EE 36 (`ItemCustomizationDetail`, 451 bytes); EE 34 sets flag 32 when an item has any.

### Attunement

Experimenting is never a dead end (design section 3). A seal that completes no shape, and every seal of an attempt whose
ingredients fit no recipe (its sky then has no shape, no recipe void and no hint), is the attunement: no recipe, at
most Uncommon, `AttunementExperience` (10), nothing in the Guidebook, and one small boost from the ingredients' family
(`StarSmithOutcomes.AttunementStat`: the group most ingredients belong to; skill orbs damage 0.5-1%, scrolls max HP
30-60, anything else defense 0.5-1%), rolled by `StarSmithOutcomes.Attunement` and scaled by the smith level and capped
like any outcome. A void still cracks it: the ingredients are lost, the item stays.

### Configuration and the bridge

`StarSmithConfigValidator.Validate` is the one validator (contract above); `Sanitize` runs when the plug-in gets a
configuration and drops only what would break the game (a recipe with a bad number, chance, catalyst, fate, shape or
outcome; a bad balance falls back to the default). `StarSmithConfigJson` reads and writes the bridge's camelCase
shape and names each field it cannot read. `StarSmithingOperations.ConfigAsync` / `SetConfigAsync` are the site
operations `smithing.config` and `smithing.setConfig`; a refusal is an `AdminOperationException` with `Fields`, which
the site bridge returns as `fields`.

### Guidebook

Every recipe is hidden until the smith makes it once. The Guidebook is one column on the character,
`Character.StarSmithGuidebook` (text, migration `AddStarSmithGuidebook`): "number:made:seen" entries joined by ';',
sorted by number (`StarSmithGuidebook.Parse`, `Seen` and `Record`); "seen" is the bit mask of the outcomes the smith
rolled and is left out while 0, so a PR 5 "number:made" pair still reads. Its keys are the known set a start feeds the
forge, so guidance shows only known recipes and a first completion is a recipe not in it. A seal of a recipe records it
(new at 1, else one more) and the outcome it rolled.

`C2 EE 90 StarSmithGuidebook` goes out with EE 91 while the hammer is in a hand, so also after every ended attempt. PR 6
made it v2 (contract above): 75-byte entries, a found row with its shape length followed by its ingredient lines and
its boost lines (per stat the range of the outcomes seen), a sealed row with only its hint kind and hint (a riddle's
text or an ingredient's item). The found rows come first, then a sealed row for every recipe not found, each by
number. Nothing names an unfound recipe. A stored recipe the world no longer has is left out. The writer stops before a
row that would pass the C2 limit.

### Experience

An ended attempt gives the smith experience (design section 3, step 6; `StarSmithLevels.Add` raises the level): a seal
the recipe's `Experience`, doubled on the first completion, or 10 for the attunement; a crack 30% of the recipe the
path was on; an abandon or a timeout nothing. EE 91 shows the new level and experience. The level curve is the
balance's (`StarSmithLevels.ToNext(level, Balance.LevelCurve)`).

Tests: `tests/MUnique.OpenMU.Tests/Babylon/StarSmithRecipesTest.cs`, `StarSmithForgeTest.cs`, `StarSmithForgeWireTest.cs`,
`StarSmithGuidebookTest.cs`, `StarSmithOutcomesTest.cs`, `StarSmithBoostPowerUpTest.cs`, `StarSmithConfigValidatorTest.cs`,
`StarSmithRoundTripTest.cs`; `tests/MUnique.OpenMU.Persistence.Initialization.Tests/StarSmithRecipesDataTest.cs`;
`tests/MUnique.OpenMU.Web.Tests/Site/StarSmithingOperationsTests.cs`.

## PR 6 contract

The contract of PR 6 (Hidden-Babylon `docs/star_smithing.md` section 11), written before the code so the client and the
site can build against it. Multi-byte numbers are little endian unless named big endian. A boost value on the wire is
always the stat's value times 100, as a signed 32-bit integer (6.25% is 625, +300 HP is 30000).

### Boost stats

| Byte | JSON name | Unit | PvE attribute | PvP attribute |
|---|---|---|---|---|
| 0 | `damage` | % | `FinalDamageIncreasePvm` | `StarSmithDamageIncreasePvp` (new) |
| 1 | `defense` | % | `DefensePvm` (multiplied) | `DefensePvp` (multiplied) |
| 2 | `maxHealth` | flat | `MaximumHealth` | the same |
| 3 | `maxMana` | flat | `MaximumMana` | the same |
| 4 | `attackSpeed` | flat | `AttackSpeed` | the same |
| 5 | `criticalRate` | % | `CriticalDamageChance` | the same |
| 6 | `excellentRate` | % | `ExcellentDamageChance` | the same |
| 7 | `damageAbsorbed` | % | `FinalDamageReceiveDecrementPvm` | `StarSmithDamageReceiveDecrementPvp` (new) |

A stat that cannot tell a player from a monster (2 to 6) is capped by the lower of its PvE and PvP caps, so PvP never
sees more than its table.

### Outcomes

- A recipe has 1 to 16 outcomes `{weight, tier, boosts}`; an outcome has 0 to 3 boosts `{stat, min, max}`.
- A seal rolls one outcome by weight among those whose tier is at most the forge's rarity (none: the lowest tier
  outcome). The roll uses the attempt's seed, so `Replay()` gives the same result.
- Each boost of the outcome is rolled in `[min, max]`, multiplied by the seal's `MagnitudeFactor` (extension and smith
  level: `1 + factor * (L / 100)^exponent`, balance `scaling`), then clamped to the PvE per-item cap. Only the first
  `boostSlots` of the forge's rarity tier are kept.
- The item's record keeps the forge's rarity (as in PR 5), the boosts, and the smith level at forging. A new seal
  replaces the boosts. A downgrade clears them. The attunement (no recipe) gives no boost.
- The Guidebook records which outcomes a smith has seen: `number:made:seen`, `seen` a bit mask of outcome indices
  (a PR 5 pair `number:made` reads as seen 0).

### Boosts in play

A decorator over `IItemPowerUpFactory` adds a worn item's boosts. Each item's value is clamped to its per-item cap (PvE
and PvP separately) and goes into a per-player pool attribute per stat and context; one capped element per pool feeds
the real attribute, so the total across all worn items never passes the total cap, whichever item came first. Caps are
clamped again to the code ceilings, whatever the configuration says. Two new attributes and one line in the PvP damage
path carry the PvP damage and absorb.

### Item record and EE 36

`ItemCustomization` gains `SmithLevel` (short, 0 none) and `Boosts` (text, `stat:value` pairs joined by `;`, value x100,
at most 3), migration `AddStarSmithBoosts`.

`C2 EE 34 ItemCustomizations`: flag 32 = boosts waiting; the client asks `EE 35` for them as for the lore (flag 4).

`C2 EE 36 ItemCustomizationDetail` grows from 433 to 451 bytes:

| Index | Size | Field |
|---|---|---|
| 0-12 | | as before (header, storage, objectId big endian, slot, version) |
| 13 | 420 | lore, as before |
| 433 | 2 | smith level at forging (0 not forged) |
| 435 | 1 | boost count (0 to 3) |
| 436 | 3 x 5 | boosts: stat (1 byte, table above), value (int32, x100); unused ones zero |

The value is the stored one (PvE per-item capped); the client shows it in the rarity colour under the name and lore.

### EE 90 v2

`C2 EE 90 StarSmithGuidebook`: 5 the recipe count (for "? of N found"), 6-7 the entry count (u16), then 75-byte entries.
Each entry starts with its kind; a found row is followed by its lines (its ingredient lines, then its boost lines).

| Kind 0 found / 1 sealed | Size | Field |
|---|---|---|
| 0 | 1 | kind |
| 1 | 2 | recipe number (0 sealed) |
| 3 | 2 | made count (0 sealed) |
| 5 | 1 | shape length in stars (0 sealed) |
| 6 | 1 | hint kind: 0 none, 1 riddle, 2 ingredient (found rows send 0) |
| 7 | 1 | hint item group (ingredient hint; else 0) |
| 8 | 2 | hint item number (ingredient hint; else 0) |
| 10 | 1 | lines that follow (found: ingredient lines + boost lines; sealed 0) |
| 11 | 64 | text, UTF-8 zero padded: a found recipe's name, a riddle's text, else empty |

| Kind 2 ingredient line | Size | Field |
|---|---|---|
| 0 | 1 | kind 2 |
| 1 | 1 | count in this line, 1 to 12 |
| 2 | 12 x 5 | ingredients: group (1), number (2), minimum (1), maximum (1); the rest zero |

| Kind 3 boost line | Size | Field |
|---|---|---|
| 0 | 1 | kind 3 |
| 1 | 1 | count in this line, 1 to 8 |
| 2 | 8 x 9 | boosts seen: stat (1), min (int32, x100), max (int32, x100): per stat the range over the outcomes the smith has seen, unscaled; the rest zero |

Found rows come first by number, each followed by its lines; then a sealed row for each recipe not found, by number. A
sealed row carries only its hint kind and the hint (text or item): no number, name, shape length, ingredients or
boosts. The ingredient hint names one of the recipe's ingredients; the client writes "a recipe uses <item name>".

### Beat ping

| Packet | Direction | Layout |
|---|---|---|
| `C1 EE F3 ForkPing` | server to client | 8 bytes: 4-7 token (u32) |
| `C1 EE F4 ForkPong` | client to server | 8 bytes: 4-7 the token of the ping it answers |

The client answers a ping at once and sends nothing else. The server sends one with every EE 91 while Star Smithing is
on, at most one outstanding and at most one per 2 seconds; a pong with another token or after 5 seconds is ignored. The
round trip is the server's own clock from send to answer; the smith's round trip is the lowest of the last 3 samples
(0 with none), and a forge start uses it (`StarSmithBeat.Window`, capped by `RoundTripCapMs`). The client never states
a time.

### Configuration JSON

`StarSmithingConfiguration` gains `Balance`, and each recipe `HintKind`, `HintGroup`, `HintNumber`, `Catalysts` and
`Outcomes`. The bridge speaks camelCase, enums as camelCase strings:

```json
{
  "recipes": [{
    "number": 6, "name": "Aegis Weave", "experience": 50,
    "targets": ["armor"], "minimumItemLevel": 0, "excellent": null,
    "ingredients": [{ "group": 12, "number": 7, "minimum": 0, "maximum": 10 }],
    "baseChance": 6000, "maximumChance": 9500,
    "catalysts": [{ "group": 14, "number": 13, "chance": 500 }],
    "onFail": "ingredientsLost", "risky": false,
    "shape": { "stars": [3, 4, 8, 7], "ordered": true, "match": "exact", "extensionPercent": 10, "maximumExtension": 3 },
    "hint": { "kind": "riddle", "text": "Four plates lock over the heart.", "group": 0, "number": 0 },
    "outcomes": [{ "weight": 60, "tier": "common", "boosts": [{ "stat": "defense", "min": 1, "max": 3 }] }]
  }],
  "balance": {
    "tiers": [{ "name": "Common", "color": "#ffffff", "effectSlots": 0, "boostSlots": 1 }],
    "levelCurve": { "base": 100, "exponent": 1.6 },
    "scaling": { "factor": 0.5, "exponent": 0.8 },
    "chance": { "perLevel": 15, "maximum": 1500 },
    "caps": {
      "pve": { "damage": { "perItem": 6, "total": 15 } },
      "pvp": { "damage": { "perItem": 3, "total": 8 } }
    }
  }
}
```

- `targets`: any of `weapon`, `armor`, `wings`, `pendant`, `ring`. `excellent`: true, false or null (either).
- `onFail`: `ingredientsLost`, `itemDowngraded`, `itemDestroyed`. `match`: `exact`, `extendable`.
- `hint.kind`: `none`, `riddle` (needs `text`), `ingredient` (needs `group` and `number` of one of the ingredients).
- `tier`: `common`, `uncommon`, `rare`, `epic`, `legendary`, `mythic`. Chances in hundredths of a percent.
- Boost `min`/`max` and the caps in the stat's unit (table above), decimals allowed, two places kept.
- `caps` names every stat in both tables. Defaults (PvE per item / total, PvP per item / total, code ceiling):
  damage 6/15, 3/8, 30; defense 6/15, 3/8, 30; maxHealth 300/800, 300/800, 3000; maxMana 300/800, 300/800, 3000;
  attackSpeed 5/12, 5/12, 30; criticalRate 3/8, 2/5, 20; excellentRate 3/8, 2/5, 20; damageAbsorbed 4/10, 2/6, 25.
- `tiers`: exactly 6, Common to Mythic; defaults white 0/1, green 0/2, blue 1/2, purple 1/3, orange 2/3, red 2/3.

Validation (`StarSmithConfigValidator`, run at load and on every bridge write; at load a bad recipe is dropped and
logged): at most 64 recipes, numbers 1 to 32767 and unique; name 1 to 64 UTF-8 bytes; targets not empty; minimum item
level 0 to 15; 1 to 40 ingredients, each an existing item, none twice, minimum at most maximum at most 10; base chance 0
to 10,000, maximum chance from the base to 10,000; at most 4 catalysts, each an existing item, chance 0 to 10,000;
`itemDestroyed` only on a risky recipe; shape 2 to 12 distinct stars, each below the forge's star count, extension 0 to
100 %, at most 6 extension links; 1 to 16 outcomes, weight 1 to 10,000, at most 3 boosts, no stat twice, 0 < min <= max
<= the stat's ceiling; experience 0 to 100,000; hint text at most 64 UTF-8 bytes. Balance: 6 tiers, name 1 to 16
characters, colour `#rrggbb`, effect slots 0 to 2, boost slots 0 to 3; level curve base 1 to 100,000, exponent 1 to 3;
scaling factor 0 to 1, exponent 0.1 to 2; chance per level 0 to 100, maximum 0 to 3,000; each cap 0 <= per item <=
total <= ceiling.

### Bridge

The design's `GET`/`POST admin/star-smithing/config` are site operations like `smithing.dyes`/`smithing.setDyes`
(fork #32), called through the site's `POST admin/cfg/read` and `POST admin/cfg/write` with `{op, args, role}`:

- `smithing.config` (read, role Viewer; site flag `smithing.view`), no arguments. Result:
  `{ "config": {recipes, balance}, "ceilings": {stat: number}, "stats": [...], "items": [{group, number, name}] }`,
  `items` naming every ingredient, catalyst and hint item the config uses.
- `smithing.setConfig` (write, role Operator; site flag `smithing.edit`), arguments `config` (the JSON above as a
  string; a missing `recipes` or `balance` keeps the current one), `apply`, `confirmationToken`. A preview answers
  `{ "change": {kind: "config", recipesBefore, recipesAfter, balanceChanged}, "confirmationToken": ... }` as `setDyes`
  does; the apply writes the plugin configuration, every other setting kept, and the game reads it at once.
- A refusal is HTTP 400 `{ "ok": false, "error": "invalid", "message": "3 fields are wrong.", "fields": [{ "field":
  "recipes[2].outcomes[0].boosts[1].max", "message": "At most 30 (the code ceiling)." }] }`. `field` is the JSON path
  in the camelCase shape above; the site marks those inputs.

### Default recipes

The five weapon recipes get outcome tables. New, all with the skill orb and scroll family, a 60% base chance (95% at
most) and hints: armour 6 Aegis Weave, 7 Bulwark Knot; wings 8 Featherfall, 9 Tempest Pinions; pendant 10 Heart of
Embers; ring 11 Circle of Tides. `AddStarSmithItemRecipesUpdatePlugIn` adds every default number a database lacks and
gives a stored default recipe without outcomes its default table; it never changes anything else.

## PR 7a contract

The contract of PR 7a (Hidden-Babylon `docs/star_smithing.md` sections 12 to 14 and 16, catalogue
`docs/star_constellations.md`), written before the code so the client and the site can build against it. It replaces
the sky of 12 dealt stars, links, hints and voids with free nodes, shape matching, fault lines and layers. Multi-byte
numbers are little endian unless named big endian.

### The box

Every point is in the item's picture box: x from 0 (left) to 65535 (right), y from 0 (top) to 65535 (bottom), as an
unsigned 16-bit number ("box units"). The server reads a point as `(x / 65535, y / 65535)` and measures in that unit
square, so the client draws the picture in a square box (letterboxed when the picture is not square); otherwise
angles are not true.

### A constellation's shape

A constellation (a recipe with a geometry) is drawn as a chain of **placements**, one node per beat:

| Field | Meaning |
|---|---|
| `nodes` (n) | the corners of the shape, 3 to 12 |
| `closed` | the last corner joins the first: the figure needs one more placement, back on its first node, so it has n + 1 placements |
| `turns` | the turn at each inner corner, signed degrees, left positive: n - 2 for an open shape (at nodes 1 to n - 2), n - 1 for a closed one (at nodes 1 to n - 1) |
| `lengths` | each segment's length over the first: n - 1 for an open shape, n for a closed one; the first is always 1 |
| `extension` | optional: one more placement at its own turn (from the last segment) and length (over the first); needed for Chroma |

- A **turn** at a node is the change of heading from the segment into it to the segment out of it, in degrees in
  (-180, 180]. Left is counterclockwise as seen on the screen and positive: with the heading vectors `a` and `b` in box
  coordinates (y down), `turn = -atan2(a.x * b.y - a.y * b.x, a.x * b.x + a.y * b.y)` in degrees. So heading right and
  then up the screen is +90 (90L).
- A **length ratio** is a segment's length over the figure's first segment.
- Rotation and size are free; mirroring is not (a mirrored figure has every turn's sign flipped). The drawing order is
  part of the shape: a figure is matched from its first node, forwards only. A closed shape starts at its own first
  node (no cyclic start); the default closed shapes are regular, so any corner works for them, but only drawn
  counterclockwise (their turns are left turns).
- The extension of a closed shape starts at the closing placement (the first node), its turn measured from the closing
  segment.

### Placing a node

`C1 EE 9A` carries one point. The server checks, in this order (a refused node changes nothing and spends no strike):

1. an attempt is running (else answer 2);
2. the figure is not full: after a closing placement only one more node (the extension) is taken (else 5);
3. a strike is left (else 3);
4. **closing:** the figure has at least 3 placements, is not closed, and the point is within `closeRadius` (0.04) of
   the figure's first node: the node is a closing placement, and its point becomes exactly the first node's;
5. otherwise **too near:** a point within `nodeGap` (0.03) of any node of the attempt (the figure and the banked
   figures) is refused (4);
6. the node is accepted: a strike is spent, the server stamps its clock and judges the timing on the beat as before
   (`StarSmithBeat`: clean, shaky, late; a second node on one beat is late);
7. **fault:** a point within `faultRadius` (0.025) of a fault segment cracks the attempt (answer 1);
8. the figure is matched (below), a first match is found (discovery), and the answer goes out.

A figure is the nodes since the start or the last stash. Every placement costs a strike, the closing one too: Fire is
4 placements, its Chroma 5. Strikes: 2 + the ingredient count, at most 12.

### Accuracy, score and tier

For a figure measured against a shape (P base placements: n open, n + 1 closed):

- Placements 0 and 1 have no geometry (they set the position, heading and scale). From placement 2 on, placement k
  measures the turn at node k - 1 and the length ratio of segment k (the closing placement: the turn at the last
  corner and the closing segment).
- Per measured placement, the angle error `ea = |wrap(turn - target)|` in degrees and the length error
  `el = |ratio - target| / target`, each on the curve `f(e, perfect, miss)`: 1000 when `e <= perfect`, 0 when
  `e >= miss`, else `round(1000 * (1 + cos(pi * (e - perfect) / (miss - perfect))) / 2)` (midpoint away from zero).
  Angle: perfect 2 degrees, miss 15. Length: perfect 0.02, miss 0.20. The placement's **accuracy** is
  `g = min(f(ea, 2, 15), f(el, 0.02, 0.20))`.
- A placement's **timing weight** `w`: clean 1000, shaky 500, late 0.
- The figure **matches** a shape when it has exactly P placements (or P + 1 with the shape's extension), a closed
  shape's last base placement is a closing placement, and every measured placement, the extension included, has
  `g > 0`.
- **Score** `S = (sum of g over the m measured base placements) * (sum of w over all P base placements) /
  (m * P * 1000)`, in 64-bit integers, rounded down (0 to 1000). The extension counts in neither sum.
- **Tier** (section 13's ladder; the item rarity of the same number):

  | Tier | Byte | Rarity | Score |
  |---|---|---|---|
  | Faint | 0 | Common | under 400 |
  | Hue | 1 | Uncommon | 400 to 599 |
  | Lustre | 2 | Rare | 600 to 799 |
  | Venom | 3 | Epic | 800 to 899 |
  | Virulent | 4 | Legendary | 900 and more |
  | Chroma | 5 | Mythic | Virulent, and the extension placed with `g = 1000` and clean |

  The smith's level never changes the tier: the same drawing on the same beat gives the same tier. A drawing with an
  extension that is not perfect and clean keeps its base tier (at most Virulent).
- Two shapes can only match one figure when, at every measured placement, their targets lie within twice the miss of
  each other. The validator keeps them apart: two shapes (or extended shapes) with the same placement count, whose
  target kinds share a kind, must differ at some placement by at least 30 degrees or by a length factor of at least
  1.5. Should a figure still match two, the higher score wins, then the lower number.
- A figure is a **prefix** of a longer shape when it has at least 3 placements, fewer than the shape's P, and every
  measured placement so far has `g > 0` against that shape.

### Fault lines

Each attempt deals `faultCount` (3) short segments from its seed (`StarSmithDice` on the attempt's seed, nothing drawn
before them): per fault, in this order, `x1 = m + u * (1 - 2m)`, `y1 = m + u * (1 - 2m)` (`m` = `faultMargin`, 0.1),
the angle `a = u * pi`, the length `L = min + u * (max - min)` (0.06 to 0.12); `x2 = clamp(x1 + L cos a, 0, 1)`,
`y2 = clamp(y1 + L sin a, 0, 1)`; each `u` is the next `NextDouble()`, and the ends are kept in box units
(`round(v * 65535)`). With a Jewel of Guardian (14/31) among the catalysts one fault is then revealed:
`Next(faultCount)`. Only the revealed fault is ever sent. The Guardian also turns a destroy into ingredients lost, as
before.

### Stash, seal and slots

- **Slots** by the smith's level: 1 (levels 1 to 20), 2 (21 to 49), 3 (50 to 79), 4 (80 to 100). An item holds at most
  4 layers.
- **Stash** (`EE 9B`, action 1) banks the figure: refused when no attempt runs (2), the figure matches nothing (6), its
  hull overlaps a used hull (7), or no slot is free (8). Otherwise the figure is banked with its match, tier, score and
  hull, and the next node starts a new figure.
- **Used hulls:** the item's layers and the banked figures. A hull that overlaps exactly one item layer, of the same
  constellation, and nothing else, is a **reseal** of that layer and needs no slot; any other overlap refuses.
- **Free slots:** the level's slots minus the item's layers (never below 0); each banked figure that is not a reseal
  takes one.
- **Seal** (`EE 9B`, action 0; a 4-byte PR 5/6 `EE 9B` reads as a seal) first banks the figure being drawn when it
  would be accepted as a stash; a figure that would be refused is dropped. Then every banked figure becomes a layer,
  in the order banked: a new one is appended; a reseal raises its layer's tier and takes the new hull when the new tier
  is higher, and otherwise keeps the layer as it is (`kept`). With nothing banked and at least one node placed, the
  seal is the attunement (below). With no node placed it is refused (outcome 4).
- **Crack** (a fault): every banked figure is lost. The fate is the onFail of the constellation the figure was on
  before the cracking node, its match or a shape it is a prefix of (the longest, then the lowest number), else of the first banked figure, else ingredients lost; a
  destroy needs a risky recipe and no Guardian. A downgrade clears the record (name, lore, look, rarity, boosts, smith
  level) and its layers.
- **Abandon** and the idle timeout: as before; the ingredients and the banked figures are lost, the item stays.
- **After a seal** the item's rarity is the highest of the seal's own rarity (the best sealed tier, or the
  attunement's) and every layer's tier. A sealed constellation with an outcome table (recipes 1 to 11) rolls its
  outcome as in PR 6, with its tier as the rarity, and replaces the item's boosts; with several, the highest tier rolls
  (the first banked on a tie). Looks constellations leave the boosts as they are.
- **Attunement:** no layer; the boost from the ingredients' family as in #35, at most Uncommon: Hue when the mean
  timing weight of all placements is 400 or more, else Faint.
- **Experience** of a seal: each sealed figure its recipe's experience, doubled when the smith had never sealed it
  before (made 0); the attunement 10. A crack: 30% of the fate's recipe. Abandon and timeout: nothing.

### Discovery

The first time a figure matches a constellation the smith has not found, it is found: the Guidebook gets it with made 0
(`number:0`; a found row is any entry, made 0 included), and the node's answer sets flag 8 with the constellation's
number and look, for the "Constellation of {Element} found." popup. A find is kept even when the attempt later
cracks. Nothing names an unfound constellation: the guide lists known ones only, and a match is a find.

### The hull and the layer record

- The **hull** of a figure is the convex hull of its distinct placements (the extension included), in box units:
  Andrew's monotone chain over the points sorted by x then y, collinear points dropped, in order around the hull,
  starting at the point with the least x (least y on a tie). More than 8 points: drop the point whose triangle with its
  two neighbours has the least area (the first in order on a tie), until 8 remain.
- **Overlap:** two hulls overlap when no edge normal of either separates them (separating axes, integer arithmetic);
  hulls that only touch do not overlap. A two-point hull is a segment.
- `ItemCustomization.Layers` (text, migration `AddStarSmithLayers`): up to 4 entries joined by `;`, in the order
  sealed, each `number:tier:look:x1,y1,x2,y2,...` (decimal; the hull's 3 to 8 points in box units). The look is stored,
  so a layer keeps its look when the recipe changes or goes. It travels with the item like the rest of the record.

### Looks

A recipe's `look` (byte): 0 none, then the catalogue's numbers: 1 Fire, 2 Poison, 3 Frost, 4 Storm, 5 Shadow,
6 Light, 7 Blood, 8 Earth, 9 Water, 10 Wind, 11 Arcane, 12 Nature, 13 Gold, 14 Silver, 15 Obsidian, 16 Jade,
17 Crimson Steel, 18 Starlight, 19 Prism, 20 Chroma, 21 Pearl, 22 Bronze. The client draws a layer by its look and
tier: the colour family on the hull's part, from Venom the effect, at Chroma the chroma chrome. Look 0 (the boost
recipes 1 to 11) has no colour of its own.

### Default constellations

Recipe numbers 101 to 122 are the catalogue's 1 to 22 plus 100. Every default extension is one more node turning 90
degrees against the shape's last turn, at half the first length. All take the skill orb and scroll family like the
other recipes, fit every item kind, lose the ingredients on a fail, have no hint and no outcome table, and give 10
experience per base placement.

| # | Look | Shape (nodes, turns, lengths) | Extension | Exp |
|---|---|---|---|---|
| 101 | 1 Fire | 3 closed · 120L 120L · 1 : 1 : 1 | 90R 0.5 | 40 |
| 102 | 2 Poison | 4 · 60L 60R · 1 : 1 : 1 | 90L 0.5 | 40 |
| 103 | 3 Frost | 5 · 90L 90L 90L · 1 : 0.5 : 1 : 0.5 | 90R 0.5 | 50 |
| 104 | 4 Storm | 4 · 150L 150R · 1 : 1 : 1 | 90L 0.5 | 40 |
| 105 | 5 Shadow | 4 · 90R 30L · 1 : 2 : 1.5 | 90R 0.5 | 40 |
| 106 | 6 Light | 6 closed · 60L 60L 60L 60L 60L · 1 : 1 : 1 : 1 : 1 : 1 | 90R 0.5 | 70 |
| 107 | 7 Blood | 4 · 120L 150L · 1 : 0.5 : 2 | 90R 0.5 | 40 |
| 108 | 8 Earth | 3 · 120R · 1 : 2 | 90L 0.5 | 30 |
| 109 | 9 Water | 3 · 60R · 1 : 0.5 | 90L 0.5 | 30 |
| 110 | 10 Wind | 3 · 60L · 1 : 2 | 90R 0.5 | 30 |
| 111 | 11 Arcane | 4 · 90L 150R · 1 : 1.5 : 1 | 90L 0.5 | 40 |
| 112 | 12 Nature | 3 · 120L · 1 : 0.5 | 90R 0.5 | 30 |
| 113 | 13 Gold | 4 closed · 90L 90L 90L · 1 : 1 : 1 : 1 | 90R 0.5 | 50 |
| 114 | 14 Silver | 4 · 120R 150R · 1 : 1.5 : 1.5 | 90L 0.5 | 40 |
| 115 | 15 Obsidian | 4 · 120L 120L · 1 : 1.5 : 0.5 | 90R 0.5 | 40 |
| 116 | 16 Jade | 3 · 90R · 1 : 2 | 90L 0.5 | 30 |
| 117 | 17 Crimson Steel | 3 · 120L · 1 : 1.5 | 90R 0.5 | 30 |
| 118 | 18 Starlight | 3 · 30R · 1 : 1.5 | 90L 0.5 | 30 |
| 119 | 19 Prism | 4 · 60R 90L · 1 : 1.5 : 1 | 90R 0.5 | 40 |
| 120 | 20 Chroma | 4 · 90R 150R · 1 : 1.5 : 1.5 | 90L 0.5 | 40 |
| 121 | 21 Pearl | 3 · 90R · 1 : 1 | 90L 0.5 | 30 |
| 122 | 22 Bronze | 3 · 90L · 1 : 0.5 | 90R 0.5 | 30 |

Frost's fifth node lands on its first: it is placed as a closing placement and still matches the open shape (an open
shape does not care whether its last placement closes).

The boost recipes 1 to 11 keep their numbers, names, outcomes and fates and get shapes of their own, apart from the
whole catalogue (all 121 shapes and the extensions), so 7b adds its constellations without a clash:

| # | Name | Shape | Extension |
|---|---|---|---|
| 1 | The Serpent | 6 · 120L 120R 60R 30L · 1 : 1 : 1.5 : 0.5 : 2 | 90R 0.5 |
| 2 | Twin Fangs | 3 · 150L · 1 : 2 | 90R 0.5 |
| 3 | Ember Ring | 3 · 150L · 1 : 0.5 | 90R 0.5 |
| 4 | Storm Spine | 4 · 120R 150L · 1 : 2 : 1 | 90R 0.5 |
| 5 | Wyrm Coil | 4 · 120R 30L · 1 : 1.5 : 1.5 | 90R 0.5 |
| 6 | Aegis Weave | 4 · 60L 150L · 1 : 1 : 0.5 | 90R 0.5 |
| 7 | Bulwark Knot | 3 · 150R · 1 : 0.5 | 90L 0.5 |
| 8 | Featherfall | 4 · 60L 60L · 1 : 0.5 : 0.5 | 90R 0.5 |
| 9 | Tempest Pinions | 5 · 120R 60L 30R · 1 : 2 : 2 : 1.5 | 90L 0.5 |
| 10 | Heart of Embers | 3 · 60L · 1 : 0.5 | 90R 0.5 |
| 11 | Circle of Tides | 3 · 120R · 1 : 0.5 | 90L 0.5 |

`AddStarSmithConstellationsUpdatePlugIn` adds every default number a world lacks and gives a stored default recipe 1
to 11 without a geometry its default one; an operator's own recipe is never changed.

### Wire

Same sub codes as PR 5/6 (the crafting range 90-9F is full), new layouts. A layer on the wire is 37 bytes:

| Index | Size | Field |
|---|---|---|
| 0 | 2 | constellation number |
| 2 | 1 | tier, 0 to 5 |
| 3 | 1 | look |
| 4 | 1 | hull point count, 3 to 8 |
| 5 | 32 | 8 points, x then y, u16 each, in box units; unused zero |

The client sends:

- `C1 EE 99 StarSmithForgeStart`, 21 bytes: unchanged.
- `C1 EE 9A StarSmithForgeNode`, 8 bytes: 4-5 x, 6-7 y (box units). A 5-byte PR 5/6 strike is too short and ignored.
- `C1 EE 9B StarSmithForgeSeal`, 5 bytes: 4 action, 0 seal, 1 stash.
- `C1 EE 9C StarSmithForgeAbandon`, 4 bytes: unchanged.

The client receives:

- `C1 EE 9D StarSmithForgeAttempt`, 179 bytes (was the C2 sky):

  | Index | Size | Field |
  |---|---|---|
  | 4 | 1 | result: 0 started, else the EE 97 codes, 12 attempt running, 13 wrong slot, 14 no ingredients (then only 4-5 are filled) |
  | 5 | 1 | target slot |
  | 6 | 1 | strikes |
  | 7 | 1 | risk: 0 ingredients lost, 1 downgraded, 2 destroyed (the worst fate among the attempt's constellations) |
  | 8 | 1 | free slots on this item |
  | 9 | 1 | the smith's slots by level, 1 to 4 |
  | 10 | 2 | beat interval, ms |
  | 12 | 2 | ms to the first beat |
  | 14 | 1 | flags: 1 a fault is revealed |
  | 15 | 8 | the revealed fault: x1, y1, x2, y2 (box units); zero when none |
  | 23 | 2 | fault radius (box units) |
  | 25 | 2 | close radius (box units) |
  | 27 | 2 | node gap (box units) |
  | 29 | 1 | fault count |
  | 30 | 1 | the item's layer count, 0 to 4 |
  | 31 | 148 | the item's layers, 4 x 37; unused zero |

- `C1 EE 9E StarSmithForgeNodeResult`, 107 bytes, the answer to a node or a stash:

  | Index | Size | Field |
  |---|---|---|
  | 4 | 1 | kind: 0 node, 1 stash |
  | 5 | 1 | answer. Node: 0 placed, 1 cracked, 2 no attempt, 3 no strikes left, 4 too near a node, 5 figure full. Stash: 0 banked, 2 no attempt, 6 no match, 7 overlap, 8 no free slot |
  | 6 | 1 | timing of the node: 0 clean, 1 shaky, 2 late; 0xFF on a refusal and on a stash |
  | 7 | 1 | strikes left |
  | 8 | 1 | flags: 1 the node closed the figure, 2 it hit a fault, 4 the figure's hull overlaps a used hull, 8 a first find, 16 the match counts its extension, 32 the match is a reseal of the item's layer |
  | 9 | 1 | the figure's placements (0 after a stash) |
  | 10 | 1 | banked figures |
  | 11 | 2 | match: the constellation number (0 none); on a stash, the banked one |
  | 13 | 1 | the match's look |
  | 14 | 1 | the match's tier (0xFF none) |
  | 15 | 2 | the match's score, 0 to 1000 |
  | 17 | 2 | the node's measured turn, signed tenths of a degree, left positive (0 for placements 0 and 1) |
  | 19 | 2 | the node's measured length ratio, permille of the first segment (0 for placement 0) |
  | 21 | 1 | guide count, 0 to 8 |
  | 22 | 16 | guide: known constellations the figure is a prefix of, 8 x u16, by number; unused zero |
  | 38 | 36 | per placement of the figure, 12 x 3: timing (1), accuracy (u16, `g` against the match, else the first guide; 1000 for placements 0 and 1; 0xFFFF with neither) |
  | 74 | 1 | hull point count (the figure's; on a stash the banked one's) |
  | 75 | 32 | hull points, 8 x (x, y) u16 |

  A refused node or stash fills only 4-7 and 9-10. The found popup is flag 8: the number at 11, the look at 13.

- `C1 EE 9F StarSmithForgeResult`, 41 bytes:

  | Index | Size | Field |
  |---|---|---|
  | 4 | 1 | outcome: 0 sealed, 1 cracked, 2 abandoned, 3 timed out, 4 refused (nothing else filled) |
  | 5 | 1 | flags: 1 the attunement, 2 a first seal doubled experience |
  | 6 | 1 | the item's rarity after it |
  | 7 | 1 | fate: 0 ingredients lost, 1 downgraded, 2 destroyed; 0xFF sealed |
  | 8 | 1 | clean placements |
  | 9 | 1 | placements |
  | 10 | 4 | experience earned (u32) |
  | 14 | 2 | the fate's constellation (cracked; 0 none) |
  | 16 | 1 | figures: the sealed ones, or on a crack or abandon the banked ones lost |
  | 17 | 24 | sealed figures, 4 x 6: number (u16), tier, look, result (0 added, 1 raised, 2 kept), layer index on the item |

  Then EE 91, EE 90 and the item's EE 39 as before.

- `C2 EE 36 ItemCustomizationDetail` grows from 451 to 600 bytes: 451 the layer count (0 to 4), 452 the layers
  (4 x 37). `C2 EE 34` (and EE 39) set flag 64 when an item has layers; a viewer asks EE 35 for them as for the lore,
  so worn layers are drawn for everyone.
- `C2 EE 90 StarSmithGuidebook` v3: a found row's byte 5 is the shape's base placement count (P), and its lines start
  with a shape line (counted in byte 10), 75 bytes:

  | Index | Size | Field |
  |---|---|---|
  | 0 | 1 | kind 4 |
  | 1 | 1 | nodes (n) |
  | 2 | 1 | flags: 1 closed, 2 has an extension |
  | 3 | 1 | look |
  | 4 | 2 | zero |
  | 6 | 22 | turns, 11 x i16, tenths of a degree, left positive; unused zero |
  | 28 | 24 | lengths, 12 x u16, permille of the first; unused zero |
  | 52 | 2 | the extension's turn (i16 tenths) |
  | 54 | 2 | the extension's length (u16 permille) |
  | 56 | 19 | zero |

  A found constellation never sealed (made 0) is a found row with made 0. Sealed rows are unchanged; the default
  constellations have no hint (kind 0).

**PR 5/6 clients:** keeping them would mean running both Forges side by side; that is not cheap, so they are not
kept. A PR 5/6 client still recolours, names, inscribes, locks, reads the Guidebook's rows and the boosts (EE 36 grows
at its end), but cannot play the Forge: its strikes are ignored and it misreads EE 9D, 9E and 9F. Client and fork ship
together.

### Configuration JSON

A recipe's `shape` (stars) becomes `geometry`, and it gains `look`:

```json
{
  "number": 101, "name": "Fire", "look": "fire",
  "geometry": { "nodes": 3, "closed": true, "turns": [120, 120], "lengths": [1, 1, 1],
                "extension": { "turn": -90, "length": 0.5 } },
  "outcomes": []
}
```

- `look`: `none` or the camelCase names above (`crimsonSteel`). `turns` in degrees, left positive, one decimal kept;
  `lengths` two decimals kept; `extension` may be null.
- Validation: nodes 3 to 12 open, 3 to 11 closed; the turn and length counts above; each turn 10 to 170 degrees
  either way; the first length 1, each length 0.25 to 4; the extension's turn and length the same; P plus the
  extension at most 12; shapes kept apart as said above (field `recipes[i].geometry`, naming the other recipe); 0 to 16
  outcomes, at least one outcome or a look. A recipe without a geometry is dropped at load (logged) and refused by
  the bridge.
- `StarSmithingConfiguration.Forge` (not in the bridge): `FaultCount` 3 (0 to 8), `FaultMargin` 0.1,
  `FaultMinLength` 0.06, `FaultMaxLength` 0.12, `FaultRadius` 0.025, `CloseRadius` 0.04, `NodeGap` 0.03,
  `BaseStrikes` 2, `MaxStrikes` 12, the Guardian 14/31. The PR 5 sky settings (star count, exploration voids,
  neighbours, spacing) are gone.
- A recipe's chance and catalysts no longer roll anything in the Forge (the faults are the risk); they stay in the
  configuration for the editor and a later use.

## PR 7b-1 contract

The contract of PR 7b-1, the effects engine while worn (Hidden-Babylon `docs/star_smithing.md` sections 13 to 16,
catalogue `docs/star_constellations.md`), written before the code so the client and the site can build against it.
Multi-byte numbers are little endian. An effect value on the wire is the value times 100 (signed 32-bit), as boosts.

### Effects in play

- A recipe may carry an **effect** `{kind, value}`: a catalogue entry and its value at Virulent, in the kind's unit
  (table below). Recipes without one work as before; a recipe needs an outcome, a look or an effect.
- A sealed layer gives its recipe's effect while the item is worn (an equipped slot, durability above 0), Star Smithing
  is on, the world still has the recipe with an effect, and the effect's category switch is on. The effect is read
  from the recipe by the layer's number (it lives in the configuration; a layer keeps only number, tier, look and
  hull), so an edited recipe changes a worn item when its power-ups are made again (equip, map entry, a seal).
- **Tier scaling:** Faint 20%, Hue 40%, Lustre 60%, Venom 80%, Virulent 100%, Chroma 120% of the value.
- **Caps:** per kind, `V` = the highest value any recipe of that kind has in the world, clamped to the code ceiling.
  Per item: the sum of its layers of that kind, at most `1.2 V` (the Chroma value). Total across the worn set: at most
  `2.4 V` (twice the per-item cap), through the same per-player pool and capped element as the boosts ("Boosts in
  play"), so whichever item came first the total holds, and it is recounted when one comes off.
- **PvP**, per kind: `self` (the wearer's own stats, resources, speed and rewards) has no PvP value and counts in
  full; `split` has its own PvP attribute and counts half against players; `half` uses an attribute that cannot tell a
  player from a monster, so it counts half everywhere (PR 6's lower-of-both rule).
- **Ceilings** are three times the catalogue value; a value above it is refused, and nothing in play passes
  `1.2` (per item) or `2.4` (total) times it.

| Kind (byte) | JSON | Category | Unit | Value | Ceiling | Attribute | PvP |
|---|---|---|---|---|---|---|---|
| 28 | `strength` | stats | % | 6 | 18 | `TotalStrength` (multiplied) | self |
| 29 | `agility` | stats | % | 6 | 18 | `TotalAgility` (multiplied) | self |
| 30 | `vitality` | stats | % | 6 | 18 | `TotalVitality` (multiplied) | self |
| 31 | `energy` | stats | % | 6 | 18 | `TotalEnergy` (multiplied) | self |
| 32 | `command` | stats | % | 6 | 18 | `TotalLeadership` (multiplied) | self |
| 33 | `theWhole` | stats | % | 3 | 9 | the five above (multiplied) | self |
| 34 | `lifeblood` | stats | % | 8 | 24 | `MaximumHealth` (multiplied) | self |
| 35 | `wellspring` | stats | % | 8 | 24 | `MaximumMana` (multiplied) | self |
| 36 | `fortitude` | stats | % | 8 | 24 | `MaximumShield` (multiplied) | self |
| 37 | `stamina` | stats | % | 8 | 24 | `MaximumAbility` (multiplied) | self |
| 38 | `bulwark` | stats | % | 8 | 24 | `DefensePvm` / `DefensePvp` (multiplied) | split |
| 39 | `swiftness` | stats | flat | 12 | 36 | `AttackSpeed` and `MagicSpeed` | self |
| 40 | `keenEdge` | offence | % | 5 | 15 | `CriticalDamageChance` | half |
| 41 | `brilliance` | offence | % | 5 | 15 | `ExcellentDamageChance` | half |
| 42 | `twinstrike` | offence | % | 4 | 12 | `DoubleDamageChance` | half |
| 43 | `piercing` | offence | % | 4 | 12 | `DefenseIgnoreChance` | half |
| 44 | `wrath` | offence | % | 6 | 18 | `FinalDamageIncreasePvm` / `StarSmithDamageIncreasePvp` | split |
| 55 | `aegis` | defence | % | 5 | 15 | `FinalDamageReceiveDecrementPvm` / `StarSmithDamageReceiveDecrementPvp` | split |
| 56 | `mirror` | defence | % | 6 | 18 | `DamageReflection` (every reflected hit, not only melee) | half |
| 68 | `frugality` | skills | % | 12 | 36 | `ManaUsageReduction` and `AbilityUsageReduction` | self |
| 105 | `fleetfoot` | movement | % | 6 | 18 | `MovementSpeedFactor` (multiplied) | self |
| 110 | `prosperity` | fortune | % | 10 | 30 | `MoneyAmountRate` (multiplied) | self |
| 111 | `treasure` | fortune | % | 5 | 15 | `ItemDropRateBonus` | self |
| 112 | `wisdom` | fortune | % | 5 | 15 | `ExperienceRate` and `MasterExperienceRate` (multiplied) | self |
| 115 | `smithsEye` | fortune | % | 15 | 45 | `StarSmithExperienceIncrease` (new): an ended attempt's experience times (1 + it), rounded down | self |

The rest of the catalogue (Freedom and binding 23-27, Offence 45-54, Defence 57-66, Skill 67 and 69-78, Triggers,
Control, Summoning, Movement 106-109, Ruud 113, Lucky Strike 114) needs hit, event or new server logic: PR 7b-2.

### World switches

`StarSmithingConfiguration.EffectSwitches`: one flag per category, `stats`, `offence`, `defence`, `skills`,
`movement`, `fortune` (on by default), `triggers`, `control`, `summoning` (off by default, for 7b-2). A category off
keeps the layers' looks and drops their effects. The switch is read with each pool's cap and when an item's power-ups
are made, so an off category adds nothing from the next recount of the wearer's attributes (an equip, a map entry, a
seal). Category bytes: 0 stats, 1 offence, 2 defence, 3 skills, 4 movement, 5 fortune, 6 triggers,
7 control, 8 summoning.

### Default effect constellations

Recipe number = 200 + the catalogue number. Like the looks: every item kind, the skill orb and scroll family, no hint,
no outcome table, ingredients lost on a fail, 10 experience per base placement, look 0 (the catalogue gives these no
colour), the default extension (90 degrees against the last turn, half the first length). Shapes are the catalogue's
exactly (`nodes · turns · lengths`); the value is its Virulent value:

| # | Name | Shape | Exp |
|---|---|---|---|
| 228 | Strength | 5 · 90R 30L 150R · 1 : 2 : 1.5 : 1 | 50 |
| 229 | Agility | 4 · 120L 90R · 1 : 0.5 : 1 | 40 |
| 230 | Vitality | 5 · 60R 150R 30R · 1 : 0.5 : 2 : 1 | 50 |
| 231 | Energy | 5 · 30L 120L 90L · 1 : 2 : 1 : 0.5 | 50 |
| 232 | Command | 4 · 60R 90L · 1 : 1.5 : 2 | 40 |
| 233 | The Whole | 5 · 30L 150L 60R · 1 : 1.5 : 2 : 1 | 50 |
| 234 | Lifeblood | 4 · 90L 120L · 1 : 2 : 0.5 | 40 |
| 235 | Wellspring | 4 · 60R 150R · 1 : 0.5 : 1.5 | 40 |
| 236 | Fortitude | 5 · 90R 30L 90R · 1 : 0.5 : 1.5 : 1.5 | 50 |
| 237 | Stamina | 5 · 150L 90R 60L · 1 : 0.5 : 2 : 1 | 50 |
| 238 | Bulwark | 4 · 60L 120R · 1 : 2 : 1 | 40 |
| 239 | Swiftness | 4 · 60L 30R · 1 : 1.5 : 2 | 40 |
| 240 | Keen Edge | 5 · 150L 150R 30L · 1 : 1.5 : 0.5 : 1.5 | 50 |
| 241 | Brilliance | 6 · 30L 150R 120L 30R · 1 : 1 : 2 : 2 : 0.5 | 60 |
| 242 | Twinstrike | 6 · 60R 150R 90R 150R · 1 : 2 : 2 : 1.5 : 0.5 | 60 |
| 243 | Piercing | 5 · 120L 30R 120R · 1 : 0.5 : 0.5 : 1.5 | 50 |
| 244 | Wrath | 6 · 60R 60L 120R 120L · 1 : 0.5 : 2 : 0.5 : 1 | 60 |
| 255 | Aegis | 5 · 120L 30L 30L · 1 : 0.5 : 1.5 : 1.5 | 50 |
| 256 | Mirror | 5 · 90R 150R 120R · 1 : 1 : 1 : 1.5 | 50 |
| 268 | Frugality | 5 · 150L 120R 30R · 1 : 1 : 1.5 : 0.5 | 50 |
| 305 | Fleetfoot | 7 · 90R 60R 150R 150R 120R · 1 : 1.5 : 1.5 : 1 : 1.5 : 2 | 70 |
| 310 | Prosperity | 7 · 90R 150R 120R 90L 150L · 1 : 1 : 0.5 : 2 : 1 : 0.5 | 70 |
| 311 | Treasure | 7 · 30L 60L 90R 30R 30R · 1 : 0.5 : 0.5 : 2 : 1.5 : 0.5 | 70 |
| 312 | Wisdom | 6 · 150R 60R 120R 150R · 1 : 2 : 0.5 : 2 : 0.5 | 60 |
| 315 | Smith's Eye | 7 · 120R 90L 30L 90L 30R · 1 : 1 : 0.5 : 1 : 1.5 : 1 | 70 |

`AddStarSmithEffectsUpdatePlugIn` adds every default number a world lacks; a number the operator took keeps the
operator's recipe, and nothing else changes. The switches need no update (a stored configuration without them reads
the defaults). No migration: layers already persist number and tier, effects live in the configuration.

### Effect wire

- `C2 EE 36 ItemCustomizationDetail` grows from 600 to 640 bytes: 600 the layers' effects, 4 x 10 in the order of the
  layers (451/452), unused zero:

  | Index | Size | Field |
  |---|---|---|
  | 0 | 1 | kind (the table's byte; 0 the layer has no effect) |
  | 1 | 1 | flags: 1 in effect (Star Smithing on and the category's switch on) |
  | 2 | 4 | the value against monsters, x100: the layer's tier-scaled value after the PvP rule, at most the per-item cap |
  | 6 | 4 | the value against players, x100 (equal for `self`) |

  The total cap across the set is not applied here: the client sums the worn items and caps by the Guidebook's
  numbers.
- `C2 EE 90 StarSmithGuidebook`: a found row's shape line (kind 4) carries its effect in bytes that were zero:

  | Index | Size | Field |
  |---|---|---|
  | 56 | 1 | effect kind (0 none) |
  | 57 | 1 | category |
  | 58 | 1 | flags: 1 the category's switch is on |
  | 59 | 1 | unit: 0 percent, 1 flat |
  | 60 | 4 | value at Virulent against monsters, x100 (after the PvP rule) |
  | 64 | 4 | value at Virulent against players, x100 |
  | 68 | 7 | zero |

  The client shows tier n as the value x (20, 40, 60, 80, 100, 120)[n] / 100, the per-item cap as the Chroma value,
  the total cap as twice it.

**PR 7a clients** keep working: EE 36 grows at its end and the shape line uses bytes they read as zero; they show no
effects.

### Effect configuration JSON

A recipe gains `effect` (null or absent: none); the bridge's config gains `effectSwitches`:

```json
{
  "recipes": [{ "number": 228, "name": "Strength", "look": "none", "effect": { "kind": "strength", "value": 6 } }],
  "effectSwitches": { "stats": true, "offence": true, "defence": true, "skills": true, "movement": true,
                      "fortune": true, "triggers": false, "control": false, "summoning": false }
}
```

- `effect.kind`: a JSON name of the table; `effect.value` in the kind's unit, two decimals, more than 0 and at most the
  ceiling (fields `recipes[i].effect.kind`, `recipes[i].effect.value`). At load a recipe with a bad effect is dropped.
- `smithing.config` also answers `"effects": [{ "kind", "byte", "category", "unit", "value", "ceiling", "pvp" }]`
  (the table above) for the editor; `smithing.setConfig` takes `effectSwitches` like `recipes` and `balance` (left
  out: kept), and its preview's change says `switchesChanged`.

Code: `StarSmithEffectKind`, `StarSmithEffectCategory`, `StarSmithEffect`, `StarSmithEffects` (the table, scaling, targets),
`StarSmithEffectTable` (a world's effects and caps), `StarSmithEffectSwitches`, `StarSmithLayerBook`, the factory
`StarSmithItemPowerUpFactory`; the update `AddStarSmithEffectsUpdatePlugIn`. Tests: `StarSmithEffectsTest`,
`StarSmithGuidebookTest` (effect row, Smith's Eye), `ItemCustomizationViewTest` (EE 36), `StarSmithRecipesDataTest`.

## PR 7b-2 contract

The contract of PR 7b-2, effects on a hit or an event (Hidden-Babylon `docs/star_smithing.md` section 16, catalogue
`docs/star_constellations.md`), written before the code. It builds on "PR 7b-1 contract": the same recipes with an
`effect`, the same tier scaling, per-item cap (1.2 V), total cap (2.4 V), ceilings (3 times the catalogue value) and
category switches. Multi-byte numbers are little endian.

### How an event effect is worn

- Every kind below goes through 7b-1's pools: a worn layer adds its tier-scaled value to its kind's pool, one capped
  element per pool feeds a **worn value** attribute of the wearer (`Star Smith <Kind>`, not persisted), so the total
  never passes 2.4 V and a category switched off reads 0 at once. The hooks read only that attribute: an effect works
  when the wearer's worn value is above 0.
- A percent kind's worn value is a factor (8% = 0.08), a flat kind's is its number (tiles, seconds, foes).
- **PvP:** a `split` kind has two worn values; the hook reads the PvP one (half) when the other side of the event is a
  player. A `self` kind acts on the wearer alone and counts in full.
- **Chances** roll with the engine's dice (`StarSmithCombat.Roll`, a value in [0, 1)), **times** come from its clock
  (`StarSmithCombat.Clock`, ms), so tests inject both.
- **Proc damage never procs again:** the extra damage of Thunderclap, Meteor, Echo, Splinter, Lightning Call, Thorns
  and Retribution is dealt as direct damage (no defence roll, a share of the hit that caused it), and a kill by it
  starts no kill effect.
- **Cooldowns are per wearer, never per item:** two Blink items blink once a minute.
- **Bosses:** a monster immune to debuffs takes none of the timed debuffs (burn, venom, slow, bleed, sunder, freeze),
  as for every other debuff. "Boss or elite" (Giantslayer) is a monster immune to debuffs or whose name says Boss or
  Elite.
- Renewal and Shieldwell multiply the existing regeneration attributes (`HealthRecoveryMultiplier` and
  `HealthRecoveryAbsolute`, the shield's pair) by 1 + x; Quickening is a worn value only (OpenMU keeps no skill
  cooldowns, the client shortens its own); Ruud multiplies the Ruud a character finds (bags, event rewards).

### Kinds

Category bytes as 7b-1 (1 offence, 2 defence, 3 skills, 5 fortune, 6 triggers). Triggers are **off by default** on a
world (7b-1's switch); every other category here is on.

| Kind | JSON | Cat | Unit | Value | PvP | Event (hook) |
|---|---|---|---|---|---|---|
| 45 | `emberBite` | 1 | % | 8 | split | a hit burns for x% of its damage over 3 s (effect 0x4B) |
| 46 | `venomBite` | 1 | % | 10 | split | a hit poisons for x% of its damage over 5 s, up to 3 stacks summed (effect 0x37) |
| 47 | `frostbite` | 1 | % | 20 | split | a hit slows movement by x% for 2 s (effect 0x38) |
| 48 | `thunderclap` | 1 | % | 8 | split | x% chance the hit chains to the 2 nearest other monsters within 3 tiles of the target for half its damage |
| 49 | `bleed` | 1 | % | 10 | split | x% chance of a wound: 2% of the target's maximum HP a second, at most the opening hit's damage, for 4 s (effect 0x4A) |
| 50 | `sundering` | 1 | % | 10 | split | a hit lowers the target's defence by x% for 4 s (effect 0x4D, `InnovationDefDecrement`) |
| 51 | `vampire` | 1 | % | 3 | split | heals x% of the damage dealt |
| 52 | `manaThief` | 1 | % | 3 | split | restores x% of the damage dealt as mana |
| 53 | `executioner` | 1 | % | 15 | split | +x% damage against a target under 30% HP |
| 54 | `giantslayer` | 1 | % | 10 | self | +x% damage against a boss or elite monster |
| 57 | `thorns` | 2 | % | 20 | split | an attacker that hits you takes x% of your defence as damage |
| 58 | `ward` | 2 | % | 5 | split | x% chance to block a hit (no damage) |
| 59 | `evasion` | 2 | % | 4 | split | x% chance to dodge a hit (no damage); rolled after Ward |
| 60 | `renewal` | 2 | % | 50 | self | HP regeneration +x% (worn) |
| 61 | `shieldwell` | 2 | % | 50 | self | SD regeneration +x% (worn) |
| 62 | `lastStand` | 2 | % | 30 | split | a hit leaving you under 20% HP opens 6 s of damage taken -x%; once a minute |
| 63 | `unshaken` | 2 | % | 40 | split | a stun, freeze, sleep or slow put on you lasts x% shorter |
| 64 | `phoenix` | 2 | % | 20 | split | a killing blow leaves you at x% of your maximum HP instead; once per 10 minutes |
| 65 | `stoneskin` | 2 | % | 10 | split | after 2 s without moving, damage taken -x% |
| 66 | `cleanse` | 2 | % | 25 | split | x% chance a debuff put on you ends at once |
| 67 | `quickening` | 3 | % | 10 | self | skill cooldowns -x% (worn, client side) |
| 72 | `echo` | 3 | % | 5 | split | x% chance a skill hit lands twice (the same damage again) |
| 74 | `overcharge` | 3 | % | 25 | split | the first skill cast after 5 s without one deals +x% (its hits for 1 s) |
| 76 | `splinter` | 3 | % | 20 | split | a single-target skill hit splashes x% to the monsters within 1 tile of the target |
| 77 | `momentum` | 3 | % | 2 | split | each hit within 2 s of your last one adds a stack, up to 5: +x% damage a stack |
| 79 | `blink` | 6 | tiles | 6 | self | taking a critical or excellent hit moves you up to x tiles away from the attacker; cooldown 60 s |
| 81 | `nova` | 6 | s | 2 | self | a hit leaving you under 40% HP freezes the monsters within 3 tiles for x s; cooldown 45 s |
| 82 | `meteor` | 6 | % | 6 | split | x% chance a critical or excellent hit calls a meteor on the target for 150% of the hit |
| 83 | `lightningCall` | 6 | foes | 3 | self | a kill strikes x monsters (rounded) within 4 tiles of the victim for the killing hit's damage |
| 84 | `haste` | 6 | % | 20 | self | a kill gives +x% movement, attack and magic speed for 4 s |
| 85 | `secondWind` | 6 | % | 3 | self | a kill heals x% of your maximum HP |
| 86 | `timeSlip` | 6 | % | 4 | self | x% chance a skill cast resets that skill's cooldown (the client resets it on the proc) |
| 87 | `veil` | 6 | s | 3 | self | taking damage under 25% HP hides you from monsters for x s; cooldown 120 s |
| 88 | `retribution` | 6 | % | 10 | split | a stun put on you deals x% of your maximum HP to the last one who hit you (within 2 s) |
| 89 | `overflow` | 6 | % | 20 | split | a cast with full mana makes the next skill cast deal +x% (its hits for 1 s) |
| 90 | `rally` | 6 | % | 10 | split | a party member dying within 10 tiles of you gives the party there +x% damage for 10 s |
| 113 | `ruud` | 5 | % | 10 | self | Ruud found +x% |
| 114 | `luckyStrike` | 5 | % | 1 | self | x% chance a kill rolls the monster's drop again and drops the jewels of that roll |

Time Slip and Overflow are in the catalogue's Triggers section, so the triggers switch holds them. Mirror Image (80) is
a decoy summon and comes with the summons in PR 7b-3.

### Hooks

The engine is `StarSmithCombat`, one per world (`StarSmithingFeaturePlugIn.Combat`); nothing runs while Star Smithing
is off.

- `BeforeHitAsync` (in `Player.AttackByAsync` after the damage factor plug-ins, and `AttackableNpcBase.AttackByAsync`):
  Ward, Evasion, Executioner, Giantslayer, Momentum, the cast bonus of Overcharge and Overflow, Rally's buff, Last Stand
  and Stoneskin scale or void the hit.
- `AfterHitAsync` (after the hit landed, both): the offence procs of the attacker, the defence events of the hit player.
- `TrySaveFromDeath` (in `Player.HitAsync`, before death): Phoenix, for any damage.
- `OnEffectAdding` (in `MagicEffectsList.AddEffectAsync`, a player's list): Cleanse, Unshaken, Retribution.
- `OnSkillCastAsync` (in `Player.TryConsumeForSkillAsync`, after the cost): Time Slip, Overcharge, Overflow.
- The feature plug-in's `IAttackableGotKilledPlugIn` (Lightning Call, Haste, Second Wind, Rally) and
  `IAttackableMovedPlugIn` (Stoneskin's stillness); `AttackableNpcBase.DropItemAsync` (Lucky Strike); `AddRuudAsync`
  (Ruud); the monsters' target choice skips a player hidden by Veil (`Stats.IsHiddenFromMonsters`).
- Haste and Veil are timed effects 500 and 501 on the wearer; `MagicEffectsList` keeps numbers from 500 up unseen by
  clients (EE AB shows them). The debuffs use the numbers the client knows: burn 0x4B, venom 0x37, slow 0x38, wound
  0x4A, sunder 0x4D, freeze 0x39.

### Limits

`StarSmithConfigValidator.MaximumRecipes` is 160 (was 64): the 96 defaults after this PR and room for 7b-3, 7c and an
operator's own. The Guidebook's total (EE 90 byte 4) is a byte and holds it.

### Default event constellations

Recipe number = 200 + the catalogue number, made like 7b-1's (every item kind, the skill orb and scroll family, no
hint, no outcome table, ingredients lost on a fail, 10 experience per base placement, look 0, the default extension).
Shapes are the catalogue's exactly; the value is its Virulent value.

| # | Name | Shape | # | Name | Shape |
|---|---|---|---|---|---|
| 245 | Ember Bite | 5 · 60L 30R 60L · 1 : 0.5 : 0.5 : 0.5 | 272 | Echo | 5 · 150R 150L 120R · 1 : 1 : 0.5 : 2 |
| 246 | Venom Bite | 5 · 30R 150R 150L · 1 : 1 : 0.5 : 0.5 | 274 | Overcharge | 6 · 60L 120L 60L 60L · 1 : 1 : 2 : 0.5 : 1 |
| 247 | Frostbite | 5 · 30R 30L 150L · 1 : 1.5 : 1.5 : 0.5 | 276 | Splinter | 6 · 60L 120L 60L 30R · 1 : 0.5 : 2 : 1 : 1 |
| 248 | Thunderclap | 5 · 90L 90L 30R · 1 : 0.5 : 1.5 : 1.5 | 277 | Momentum | 5 · 90R 90L 150L · 1 : 1.5 : 1.5 : 2 |
| 249 | Bleed | 5 · 120R 60R 90R · 1 : 1 : 1.5 : 1.5 | 279 | Blink | 6 · 60L 150L 60R 150R · 1 : 1 : 0.5 : 1 : 0.5 |
| 250 | Sundering | 6 · 30L 120L 30L 120R · 1 : 1.5 : 1.5 : 1.5 : 2 | 281 | Nova | 7 · 60R 60L 60L 60L 60L · 1 : 1.5 : 0.5 : 0.5 : 0.5 : 1 |
| 251 | Vampire | 6 · 60L 60L 120L 60R · 1 : 2 : 1 : 2 : 2 | 282 | Meteor | 6 · 150L 90R 150L 120L · 1 : 1 : 1.5 : 0.5 : 1 |
| 252 | Mana Thief | 6 · 120L 30L 150R 90L · 1 : 0.5 : 1.5 : 0.5 : 2 | 283 | Lightning Call | 7 · 90L 30L 60L 30L 60R · 1 : 1 : 1 : 2 : 0.5 : 1 |
| 253 | Executioner | 5 · 120L 120L 150R · 1 : 1 : 0.5 : 1.5 | 284 | Haste | 7 · 150R 150L 90L 90L 30R · 1 : 0.5 : 1.5 : 1 : 0.5 : 1 |
| 254 | Giantslayer | 5 · 60R 90R 30R · 1 : 2 : 2 : 2 | 285 | Second Wind | 6 · 90R 120L 150L 90R · 1 : 0.5 : 0.5 : 0.5 : 1.5 |
| 257 | Thorns | 6 · 30L 30L 150L 150L · 1 : 2 : 1.5 : 1.5 : 0.5 | 286 | Time Slip | 7 · 60L 60R 30L 150R 30R · 1 : 1.5 : 1 : 0.5 : 1.5 : 1 |
| 258 | Ward | 5 · 30R 150L 60L · 1 : 0.5 : 0.5 : 2 | 287 | Veil | 6 · 60R 30R 60R 120R · 1 : 1 : 1 : 1.5 : 2 |
| 259 | Evasion | 6 · 90L 90L 30R 150R · 1 : 0.5 : 1.5 : 1.5 : 1 | 288 | Retribution | 7 · 30R 60R 150L 120R 120R · 1 : 2 : 1.5 : 1.5 : 0.5 : 0.5 |
| 260 | Renewal | 6 · 90R 90R 150R 120L · 1 : 2 : 0.5 : 1 : 1 | 289 | Overflow | 7 · 60R 90L 60L 120L 90R · 1 : 1.5 : 1 : 2 : 2 : 1.5 |
| 261 | Shieldwell | 6 · 120L 120R 90R 120R · 1 : 1.5 : 1 : 1.5 : 2 | 290 | Rally | 7 · 60R 60L 30R 150R 120R · 1 : 0.5 : 1 : 1.5 : 1.5 : 1 |
| 262 | Last Stand | 5 · 60L 150L 150L · 1 : 1.5 : 1.5 : 1.5 | 313 | Ruud | 7 · 60R 30R 120L 30L 60R · 1 : 1 : 2 : 2 : 0.5 : 2 |
| 263 | Unshaken | 6 · 60L 30L 90L 30L · 1 : 0.5 : 1 : 2 : 2 | 314 | Lucky Strike | 6 · 150L 30L 90L 90L · 1 : 1 : 1.5 : 2 : 0.5 |
| 264 | Phoenix | 6 · 60L 120R 60L 90R · 1 : 2 : 1.5 : 0.5 : 2 | | | |
| 265 | Stoneskin | 6 · 120R 90L 150R 150R · 1 : 1 : 1.5 : 2 : 0.5 | | | |
| 266 | Cleanse | 6 · 60L 30L 120R 30R · 1 : 1 : 0.5 : 1.5 : 1 | | | |
| 267 | Quickening | 5 · 120R 120L 30L · 1 : 2 : 2 : 2 | | | |

`AddStarSmithEventEffectsUpdatePlugIn` adds every default effect number a world lacks (the 7b-1 ones too), as 7b-1's
update did; a number the operator took keeps the operator's recipe.

### Proc wire

EE 36 and the Guidebook carry the new kinds with no change (kind byte, flags, values x100; a flat kind's value is its
number x100). New:

- `C1 EE AB StarSmithEffectProc`, 18 bytes, server to client: an event effect fired. Sent to the wearer and every
  player who sees the wearer, except the rows marked "wearer" below, which only the wearer gets.

  | Index | Size | Field |
  |---|---|---|
  | 4 | 1 | kind (the table's byte) |
  | 5 | 1 | count: stacks, foes or 0, by kind |
  | 6 | 2 | source: the wearer's object id |
  | 8 | 2 | target object id; 0xFFFF none |
  | 10 | 4 | value (signed), by kind |
  | 14 | 1 | x of a point (the target's, or the kind's below) |
  | 15 | 1 | y |
  | 16 | 2 | duration, ms (0 none) |

  | Kind | Target | Value | Count | Point | Duration |
  |---|---|---|---|---|---|
  | 45 burn started | hit one | burn damage in all | 0 | target | 3000 |
  | 46 venom | hit one | damage a second | stacks 1-3 | target | 5000 |
  | 47 frostbite | hit one | slow % x100 | 0 | target | 2000 |
  | 48 thunderclap, one per foe | chained foe | damage | foes chained | foe | 0 |
  | 49 wound opened | hit one | damage a second | 0 | target | 4000 |
  | 50 sundered | hit one | defence -% x100 | 0 | target | 4000 |
  | 51 vampire (wearer) | none | HP healed | 0 | wearer | 0 |
  | 52 mana thief (wearer) | none | mana restored | 0 | wearer | 0 |
  | 53 executioner | hit one | bonus damage | 0 | target | 0 |
  | 54 giantslayer | hit one | bonus damage | 0 | target | 0 |
  | 57 thorns | attacker | damage | 0 | attacker | 0 |
  | 58 blocked | attacker | damage blocked | 0 | wearer | 0 |
  | 59 dodged | attacker | damage dodged | 0 | wearer | 0 |
  | 62 last stand | none | damage -% x100 | 0 | wearer | 6000 |
  | 63 unshaken | none | ms cut off the effect | 0 | wearer | its new duration |
  | 64 phoenix saved you | killer | HP left | 0 | wearer | 0 |
  | 65 stoneskin (first reduced hit of a stillness) | attacker | damage -% x100 | 0 | wearer | 0 |
  | 66 cleansed | none | the effect number ended | 0 | wearer | 0 |
  | 72 echo | hit one | damage | 0 | target | 0 |
  | 74 overcharge | none | bonus % x100 | 0 | wearer | 1000 |
  | 76 splinter, one per foe | splashed foe | damage | foes | foe | 0 |
  | 77 momentum (wearer) | none | bonus % x100 | stacks 1-5 | wearer | 2000 |
  | 79 blink to x,y | attacker | tiles moved | 0 | destination | 0 |
  | 81 nova | none | 0 | foes frozen | wearer | freeze ms |
  | 82 meteor on target | hit one | damage | 0 | target | 0 |
  | 83 lightning, one per foe | struck foe | damage | foes | foe | 0 |
  | 84 haste | none | speed % x100 | 0 | wearer | 4000 |
  | 85 second wind | none | HP healed | 0 | wearer | 0 |
  | 86 time slip | none | the skill number | 0 | wearer | 0 |
  | 87 veil | none | 0 | 0 | wearer | hidden ms |
  | 88 retribution | stunner | damage | 0 | stunner | 0 |
  | 89 overflow | none | bonus % x100 | 0 armed, 1 released | wearer | 1000 when released |
  | 90 rally, one per member | buffed member | damage % x100 | members | member | 10000 |
  | 114 lucky strike | the killed monster | jewels dropped | 0 | the drop point | 0 |

  The kinds without a row (Renewal, Shieldwell, Quickening, Ruud) send nothing.

**PR 7a and 7b-1 clients** keep working: they ignore EE AB, and EE 36 and the Guidebook only carry kind bytes they do
not know, which they show as no effect.

Code: `StarSmithCombat` (the hooks), `StarSmithEffects` (the kinds, worn values), `StarSmithProc` and
`IStarSmithingViewPlugIn.SendEffectProcAsync`; the update `AddStarSmithEventEffectsUpdatePlugIn`. Tests:
`StarSmithCombatTest`, `StarSmithEffectsTest`, `StarSmithEffectProcPacketTest`.

## PR 7b-3 contract

The contract of PR 7b-3, the effects that need new systems (Hidden-Babylon `docs/star_smithing.md` section 16,
catalogue `docs/star_constellations.md`): skill shape, control, summons, the rest of movement and the cosmetics,
written before the code. It builds on "PR 7b-1 contract" and "PR 7b-2 contract": the same recipes with an `effect`,
tier scaling, per-item cap (1.2 V), total cap (2.4 V), ceilings (3 times the catalogue value), worn values
(`StarSmithEffects.Worn`, a percent as a factor, a flat value as its number), the dice and the clock of
`StarSmithCombat`, and cooldowns per wearer. Multi-byte numbers are little endian.

The rule for every kind: the server enforces whatever it can check (ranges, radii, projectiles, durations, control,
summons, recall, step timing); where only the client acts (jumping, gliding, charge bars, the looks) the server carries
the worn value in EE 36 and nothing else, so a client that cheats one of those gains nothing the server would accept.
A count, a tile number or a number of seconds rounds half away from zero (`Math.Round(x, AwayFromZero)`), as Lightning
Call does.

### Categories and switches

| Byte | JSON | Default | Holds |
|---|---|---|---|
| 3 | `skills` | on | Reach, Expanse, Volley, Lingering, Pull, Focus |
| 4 | `movement` | on | Skystep, Waterstride, Homeward, Trailblazer |
| 7 | `control` | off | Dominion, Dread, Snare, Lull, Taunt, Confusion |
| 8 | `summoning` | off | Mirror Image, Wolf Spirit, Ember Imp, Stone Guardian, Wisp, Raven, Swarm, Wraith, Phantom Steed |
| 9 | `cosmetic` (new) | on | Trail, Footfall, Crown, Halo, Wings of Light, Aurora |

Mirror Image sits in the catalogue's Triggers table, but it puts a body in the world, so the summoning switch holds it
with the other summons. `effectSwitches` also gains `controlPvp` (off by default): whether control works on players at
all on this world. A stored configuration without the new switches reads the defaults.

### Kinds

Two PvP rules are new: `pveOnly` (the effect never acts on a player; EE 36 and the Guidebook show 0 against players)
and `control` (the same chance against a player, only where `controlPvp` is on, for a third of the duration).

| Kind | JSON | Cat | Unit | Value | PvP | What the server does (hook) |
|---|---|---|---|---|---|---|
| 69 | `reach` | 3 | tiles | 2 | self | every skill's range +round(x) tiles (`EnhanceTreeEffects.GetReach`, Range) |
| 70 | `expanse` | 3 | % | 20 | self | an area skill's radius +round(radius times x) tiles (`GetReach`, Radius); a cone (a frustum skill) grows its distance and its end width each by round(value times x) tiles, its start width stays (`StarSmithCombat.ConeGrowth`, `AreaSkillTargetSelector.GetLaneFilter`) |
| 71 | `volley` | 3 | projectiles | 1 | self | a multi-projectile skill (`ProjectileCount` above 1) fires round(x) more (`DeferredHitScheduler.GetExtraProjectiles`) |
| 73 | `lingering` | 3 | % | 25 | self | a buff skill (`SkillType.Buff`) the wearer casts lasts x% longer (`ApplyMagicEffectAsync`) |
| 75 | `pull` | 3 | tiles | 1 | pveOnly | an area skill hit draws the monster round(x) tiles toward the wearer, never closer than 1 tile, once a second a monster; never a monster immune to debuffs (`AfterHitAsync`) |
| 78 | `focus` | 3 | % | 25 | self | Nova, OpenMU's one charged skill, charges x% faster: the server's stage delay is 500 ms / (1 + x) (`NovaSkillStartPlugin.StageDelay`); the client follows the stages it is sent |
| 91 | `dominion` | 7 | % | 3 | pveOnly | x% chance on hit: the monster fights for the wearer 8 s (effect 505, `Stats.IsCharmed`: it attacks the nearest other monster and no player); one charmed monster a wearer |
| 92 | `dread` | 7 | % | 5 | control | x% chance on hit: the target flees 3 s (effect 503, `IsStunned`), moved up to 3 tiles away from the wearer (a monster walks, a player is moved) |
| 93 | `snare` | 7 | % | 4 | control | x% chance on hit: the target is rooted 1.5 s (effect 502, `IsFrozen`; monsters and players cannot walk) |
| 94 | `lull` | 7 | % | 4 | control | x% chance on hit: the target sleeps 4 s (effect 0x48, `IsAsleep`; any damage wakes it, as OpenMU's sleep) |
| 95 | `taunt` | 7 | % | 50 | pveOnly | x% chance a hit makes the monster target the wearer |
| 96 | `confusion` | 7 | % | 3 | control | x% chance on hit: the target moves at random 1.5 s (effect 504, `IsStunned`, moved to a random tile within 2) |
| 80 | `mirrorImage` | 8 | s | 4 | self | taking a critical or excellent hit: a decoy stands where the wearer is for x s and the monsters within 5 tiles target it; cooldown 90 s |
| 97 | `wolfSpirit` | 8 | % | 15 | pveOnly | while worn: a wolf companion; each of its hits deals x% of the wearer's damage |
| 98 | `emberImp` | 8 | % | 12 | pveOnly | while worn: an imp companion; each of its hits deals x% of the wearer's damage |
| 99 | `stoneGuardian` | 8 | s | 8 | self | a hit leaving the wearer under 30% HP: a golem for x s, the monsters within 5 tiles target it; cooldown 120 s |
| 100 | `wisp` | 8 | % | 1 | self | while worn: a wisp companion heals the wearer x% of the maximum HP every 5 s |
| 101 | `raven` | 8 | % | 6 | pveOnly | while worn: a raven companion marks the nearest boss or elite within 10 tiles; the wearer's damage to the mark +x% |
| 102 | `swarm` | 8 | bats | 3 | pveOnly | a kill: a swarm for 3 s; each of its bites deals 10% of the wearer's damage to up to round(x) monsters within 2 tiles of its target |
| 103 | `wraith` | 8 | s | 6 | self | a kill of a monster that is no boss or elite: it rises as the wearer's wraith for x s (its own definition, its own damage) |
| 104 | `phantomSteed` | 8 | % | 10 | self | movement speed x% higher while a mount is in the pet slot (Uniria, Dinorant, Dark Horse, Fenrir), in the server's step timing (`PlayerMovement`) |
| 106 | `skystep` | 4 | % | 20 | self | worn value only: the client jumps and glides x% further |
| 107 | `waterstride` | 4 | % | 30 | self | `MovementSpeedUnderwater` (multiplied), so the server's step timing under water agrees with the client's swimming |
| 108 | `homeward` | 4 | % | 20 | self | a killing blow (after Phoenix): x% chance to return to the map's spawn gate with 10% of the maximum HP instead of dying; once an hour, the hour starts on a recall (`TrySaveFromDeathAsync`) |
| 109 | `trailblazer` | 4 | tiles | 2 | self | a skill that moves the caster (`MovesToTarget`) reaches round(x) tiles further (`GetReach`, Range) |
| 116 | `trail` | 9 | flat | 1 | self | none: a look |
| 117 | `footfall` | 9 | flat | 1 | self | none: a look |
| 118 | `crown` | 9 | flat | 1 | self | none: a look |
| 119 | `halo` | 9 | flat | 1 | self | none: a look |
| 120 | `wingsOfLight` | 9 | flat | 1 | self | none: a look |
| 121 | `aurora` | 9 | flat | 1 | self | none: a look |

A cosmetic's value is its strength: the layer's tier-scaled value (0.2 at Faint up to 1.2 at Chroma) is how bright the
client draws it.

Expanse on a cone: the cones are OpenMU's frustum skills (`AreaSkillSettings.UseFrustumFilter`): Twister, Aqua Beam,
Triple Shot, Penetration, Fire Slash, Power Slash, Electric Spike, Force Wave, Stun, Fire Scream, Multi-Shot, Flame
Strike, Chaotic Diseier and the master skills that copy their settings. `FrustumDistance` and `FrustumEndWidth` each
grow by round(value times x) tiles, `FrustumStartWidth` stays; the lane filter (`GetLaneFilter`, cached per growth),
the projectile lanes, the deferred hits, Force Wave and the area query all use the grown cone, and the skill's Radius
in `GetReach` is the distance's growth, so the hit validator accepts the same reach.

### Control

- Never on a boss: a monster immune to debuffs or whose name says Boss. A monster immune to debuffs takes no control at
  all.
- At most one control a hit, rolled in the order Dominion, Dread, Snare, Lull, Confusion; Taunt rolls apart.
- Against a player only where `controlPvp` is on, for a third of the duration (Dread 1 s, Snare 0.5 s, Lull 1.33 s,
  Confusion 0.5 s); Dominion and Taunt never act on players. Unshaken and Cleanse act on them as on any stun, freeze or
  sleep.
- Dominion: the charm ends after its 8 s or with the death of the charmed monster; the monster forgets its target when
  the charm ends.

### Summons

- A summon is OpenMU's player summon (`PlayerSummon`, the one a Summoner or an Elf calls): a monster spawned beside the
  wearer with `SummonedMonsterIntelligence`, so it **counts against OpenMU's limit of one summon a player**. A Star
  Smith summon never replaces a summon the player called with a skill; a skill summon replaces a Star Smith one, as it
  replaces any summon.
- **Bound to the wearer:** it follows and fights for the wearer and never attacks players. **It vanishes on a map
  change** (OpenMU carries a skill summon to the next map; a Star Smith one is removed), and when the worn value of its
  kind is 0 at the next check.
- **Companions** (Wolf Spirit, Ember Imp, Wisp, Raven) appear on the wearer's next hit, given or taken, while worn;
  with several worn the first of 97, 98, 100, 101 with a value is the one. One that died comes back 10 s later at the
  earliest. Wisp and Raven are passive: they follow and never attack.
- **Event summons** (Mirror Image, Stone Guardian, Swarm, Wraith) live for their time and replace a companion or another
  event summon of the wearer while they live; the companion comes back on the next hit after. The decoy never acts.
- The damage of a Wolf, an Imp or a Swarm hit is the wearer's damage times its share: the wearer's damage is the mean of
  the minimum and maximum base damage of the wearer's highest damage type (physical, wizardry, curse).
- If a world has no monster of a body's number, that summon does not appear.

| Kind | Body (monster number) | Life | Acts |
|---|---|---|---|
| 80 Mirror Image | 151 Soldier, drawn by the client as a copy of the wearer | x s | never (stands; taunts on appearing) |
| 97 Wolf Spirit | 1 Hound (the Bloody Wolf, 60, is a giant tusked beast in the Hidden client) | while worn | fights |
| 98 Ember Imp | 37 Devil | while worn | fights |
| 99 Stone Guardian | 32 Stone Golem | x s | fights; taunts on appearing |
| 100 Wisp | 11 Ghost | while worn | passive, heals |
| 101 Raven | 69 Alquamos | while worn | passive, marks |
| 102 Swarm | 419 Polluted Butterfly | 3 s | fights |
| 103 Wraith | the killed monster's own number | x s | fights |
| 104 Phantom Steed | none: the wearer's own mount | while worn | the client draws the mount as a phantom |

The bodies are the server's (hit points, defence, size); a client may draw its own look over a Star Smith summon, named
by EE AB's summon row (wolf, imp, golem, wisp, raven, bats, wraith).

### Cooldowns

Per wearer, never per item: Mirror Image 90 s, Stone Guardian 120 s, Homeward 1 hour, a dead companion 10 s, Pull once
a second per monster, one charmed monster at a time.

### What a client applies

The client reads each kind's worn value as 7b-1's: the sum of the worn items' EE 36 values, capped at twice the
Guidebook's per-item cap.

| Kind | The client | The server |
|---|---|---|
| Reach | adds round(x) tiles to every skill's range when it walks into range | checks the range with the same tiles |
| Expanse | draws and picks targets in the radius grown by round(radius times x) tiles, a cone in its distance and end width grown the same way | accepts hits in that radius or cone only |
| Volley | draws round(x) more projectiles of a multi-projectile skill | picks the lanes and targets of every projectile |
| Lingering | shows a buff it cast x% longer | ends the buff x% later |
| Focus | nothing: it draws the Nova stages the server sends | Nova's stages x% sooner |
| Trailblazer | lets a dash or charge skill target round(x) tiles further | checks that range |
| Skystep | jumps and glides x% further | nothing |
| Waterstride | swims x% faster | times the steps under water x% faster |
| Phantom Steed | rides x% faster with a mount, draws it as a phantom | times the steps x% faster with a mount |
| Cosmetics | draws the look at the tier's strength | nothing |

Everything else (control, summons, Pull, Homeward) is the server's; the client draws EE AB.

### Default constellations of 7b-3

Recipe number = 200 + the catalogue number, made like 7b-1's (every item kind, the skill orb and scroll family, no
hint, no outcome table, ingredients lost on a fail, 10 experience per base placement, look 0, the default extension).
Shapes are the catalogue's exactly; the value is its Virulent value (a cosmetic's is 1). The defaults grow from 96 to
127 recipes, within `MaximumRecipes` (160), which stays.

| # | Name | Shape | # | Name | Shape |
|---|---|---|---|---|---|
| 269 | Reach | 5 · 30R 120R 150L · 1 : 1.5 : 1.5 : 0.5 | 299 | Stone Guardian | 7 · 60R 120L 30L 120R 30L · 1 : 0.5 : 1.5 : 2 : 1.5 : 1 |
| 270 | Expanse | 6 · 30R 120R 120R 60L · 1 : 0.5 : 1.5 : 2 : 1.5 | 300 | Wisp | 7 · 60L 30R 30L 60L 120R · 1 : 2 : 0.5 : 2 : 2 : 1 |
| 271 | Volley | 6 · 120R 90R 120R 120R · 1 : 0.5 : 0.5 : 1.5 : 0.5 | 301 | Raven | 7 · 150L 30R 60R 150R 150R · 1 : 1 : 2 : 1.5 : 2 : 2 |
| 273 | Lingering | 6 · 150R 30R 120L 120R · 1 : 0.5 : 2 : 2 : 1 | 302 | Swarm | 7 · 30L 150L 90R 150L 120R · 1 : 2 : 2 : 1.5 : 2 : 1.5 |
| 275 | Pull | 6 · 150L 90R 120R 60R · 1 : 1.5 : 1.5 : 1 : 1.5 | 303 | Wraith | 6 · 60R 120L 60L 60R · 1 : 2 : 1.5 : 0.5 : 0.5 |
| 278 | Focus | 5 · 120L 30L 30R · 1 : 0.5 : 0.5 : 1.5 | 304 | Phantom Steed | 7 · 30R 120R 90L 60R 120R · 1 : 2 : 1.5 : 0.5 : 1 : 1 |
| 280 | Mirror Image | 6 · 90L 120R 120R 30L · 1 : 0.5 : 1.5 : 2 : 2 | 306 | Skystep | 6 · 90L 120R 150R 150R · 1 : 1 : 0.5 : 2 : 2 |
| 291 | Dominion | 7 · 90L 120L 90R 60R 60L · 1 : 1.5 : 0.5 : 2 : 1 : 1 | 307 | Waterstride | 6 · 90R 60R 90L 120L · 1 : 1.5 : 0.5 : 1 : 2 |
| 292 | Dread | 7 · 90R 120R 150R 60R 30R · 1 : 1 : 0.5 : 0.5 : 1 : 0.5 | 308 | Homeward | 7 · 90R 90R 150L 120L 120L · 1 : 2 : 2 : 0.5 : 1 : 1.5 |
| 293 | Snare | 6 · 60R 60R 30R 60L · 1 : 1 : 0.5 : 1.5 : 2 | 309 | Trailblazer | 6 · 150R 120L 90L 60L · 1 : 1.5 : 2 : 1.5 : 2 |
| 294 | Lull | 7 · 90R 30L 30R 120L 60L · 1 : 2 : 0.5 : 0.5 : 0.5 : 0.5 | 316 | Trail | 6 · 90L 90L 30L 150L · 1 : 2 : 2 : 1 : 1 |
| 295 | Taunt | 6 · 60L 90L 90L 60R · 1 : 1.5 : 1 : 1.5 : 0.5 | 317 | Footfall | 6 · 30L 60R 90L 30L · 1 : 0.5 : 2 : 1.5 : 1.5 |
| 296 | Confusion | 6 · 150R 120R 90L 30R · 1 : 2 : 1.5 : 1.5 : 0.5 | 318 | Crown | 6 · 30R 90L 150L 90R · 1 : 2 : 0.5 : 1.5 : 1.5 |
| 297 | Wolf Spirit | 6 · 90L 90R 60R 90R · 1 : 1 : 1 : 1.5 : 1 | 319 | Halo | 7 · 30R 30R 90R 30R 150L · 1 : 0.5 : 1 : 2 : 1.5 : 0.5 |
| 298 | Ember Imp | 6 · 150R 150R 30R 120R · 1 : 1.5 : 1.5 : 1 : 1.5 | 320 | Wings of Light | 6 · 30R 60L 150L 150R · 1 : 2 : 1 : 1 : 1 |
| | | | 321 | Aurora | 6 · 90R 120L 30R 30L · 1 : 0.5 : 1 : 2 : 2 |

`AddStarSmithSystemEffectsUpdatePlugIn` adds every default effect number a world lacks (the 7b-1 and 7b-2 ones too),
as the earlier updates did; a number the operator took keeps the operator's recipe. No migration: no entity changes
(effects and switches live in the configuration's JSON).

### Proc wire

EE 36 and the Guidebook carry the new kinds with no change (the unit byte is 1, flat, for tiles, projectiles, seconds,
bats and the cosmetics). EE AB (`C1 EE AB StarSmithEffectProc`, 18 bytes, PR 7b-2) gains these rows; the target of a
summon row is the summon's object id, so the client finds its body:

| Kind | Target | Value | Count | Point | Duration |
|---|---|---|---|---|---|
| 75 pull, one per foe | pulled foe | tiles moved | 0 | the foe's new point | 0 |
| 80 mirror image | the decoy | 0 | 0 appeared, 1 vanished | decoy | life ms on appearing |
| 91 dominion | charmed foe | 0 | 0 charmed, 1 charm ended | foe | 8000 when charmed |
| 92 dread | fleeing target | 0 | 0 | the flight's end point | ms |
| 93 snare | rooted target | 0 | 0 | target | ms |
| 94 lull | sleeping target | 0 | 0 | target | ms |
| 95 taunt | taunted foe | 0 | 0 | foe | 0 |
| 96 confusion | confused target | 0 | 0 | the target's new point | ms |
| 97 wolf spirit | the wolf | 0 | 0 appeared, 1 vanished | wolf | 0 |
| 98 ember imp | the imp | 0 | 0 appeared, 1 vanished | imp | 0 |
| 99 stone guardian | the golem | 0 | 0 appeared, 1 vanished | golem | life ms on appearing |
| 100 wisp | the wisp | HP healed on a heal | 0 appeared, 1 vanished, 2 healed (wearer) | wisp, or the wearer on a heal | 0 |
| 101 raven | the raven, or the mark | bonus % x100 on a mark | 0 appeared, 1 vanished, 2 marked | raven, or the mark | 0 |
| 102 swarm | the swarm | 0 | 0 appeared, 1 vanished | swarm | 3000 on appearing |
| 103 wraith | the wraith | the monster number of its body | 0 appeared, 1 vanished | wraith | life ms on appearing |
| 108 homeward | none | HP left | 0 | the point the wearer left | 0 |

Only the wisp's heal (count 2) goes to the wearer alone. Reach, Expanse, Volley, Lingering, Focus, Phantom Steed,
Skystep, Waterstride, Trailblazer and the cosmetics send nothing.

**PR 7b-2 clients** keep working: EE AB rows of kinds they do not know are ignored, the new summons and control effects
arrive as ordinary monsters and magic effects (the numbers from 500 up stay unseen, 0x48 is the client's own sleep).

Code: `StarSmithCombat` (the hooks; its `Control`, `Summons` and `Shape` parts), `StarSmithEffects`,
`StarSmithEffectSwitches` (`Cosmetic`, `ControlPvp`), `PlayerSummon` (a Star Smith kind, removed on a map change),
`SummonedMonsterIntelligence` (passive), `BasicMonsterIntelligence` (charm, taunt); the update
`AddStarSmithSystemEffectsUpdatePlugIn`. Tests: `StarSmithSystemsTest`, `StarSmithRecipesDataTest`.

## PR 7c contract

The contract of PR 7c, Freedom and binding (Hidden-Babylon `docs/star_smithing.md` sections 15 and 16 "7c", catalogue
`docs/star_constellations.md` "Freedom and binding"), written before the code. It builds on the 7b contracts: the same
recipes with an `effect`, tier scaling (Faint 20% to Chroma 120%), per-item cap (1.2 V), total cap (2.4 V), ceilings (3
times the catalogue value), worn values and category switches. Multi-byte numbers are little endian.

### Categories and switches

| Byte | JSON | Default | Holds |
|---|---|---|---|
| 10 | `freedom` | off | Freedom |
| 11 | `binding` | on | Lightness, Endurance, Steadfast, Kinship |

Freedom changes what a server allows, so it is its own switch, off by default (design section 15). With `freedom` off
the constellation **does not exist** on that world: recipe 223 is no candidate of an attempt (a drawing cannot match it),
the Guidebook neither lists it nor counts it, and freed items keep their class lock there. Binding is the catalogue's
"rules of the item itself", on like the other non-risky categories. A stored configuration without the new switches
reads the defaults; `effectSwitches` in `smithing.config` and `smithing.setConfig` gains both names.

### Kinds

| Kind | JSON | Cat | Unit | Value | PvP | What the server does (hook) |
|---|---|---|---|---|---|---|
| 23 | `freedom` | 10 | flat | 1 | self | a seal at Lustre or better on a class-locked item sets the record's `Freed` (below) |
| 24 | `lightness` | 11 | % | 30 | self | the item's own strength and agility requirements times (1 - x) (`Player.CompliesRequirements`) |
| 25 | `endurance` | 11 | % | 60 | self | the item loses durability (1 - x) times as fast (`Player.DecreaseItemDurabilityAsync`) |
| 26 | `steadfast` | 11 | flat | 1 | self | the item never drops on death (`StarSmithBinding.KeepsOnDeath`) |
| 27 | `kinship` | 11 | % | 25 | self | the party member nearest the wearer gets x of the wearer's smithed boosts (below) |

- **Item rules.** Lightness, Endurance and Steadfast act on the item that carries them, never on the rest of the set:
  x is the sum of that item's layers of the kind, tier-scaled, at most the per-item cap (1.2 V), and in code at most
  90% (a requirement or a wear rate never reaches 0, whatever an operator sets). They are read from the item's layers
  (`StarSmithLayerBook`) when the rule runs, so Lightness counts before the item is worn. Requirements round up
  (`ceil(value times (1 - x))`). Steadfast acts at any tier.
- **Kinship** is a worn value like 7b-2's (`Star Smith Kinship`, its pool capped at 2.4 V, a factor). The **giver's
  boosts** are its PR 6 boosts as the giver itself gets them: per stat and context, each worn item's boosts at most the
  per-item cap, summed, at most the total cap. The receiver is the giver's party member nearest to it: alive, on the
  same map, within 10 tiles, the lower party index on a tie. It gets giver's boosts times x, per stat and context,
  into its **own** boost pools, so its own total caps still hold; a share is never shared again (the giver's own items
  only). It follows the giver and the party: it is made again when a party member moves, the giver's worn boosts or
  layers change, or one of them leaves the map, and dropped when the receiver leaves the party or the range.
- **Steadfast's hook:** OpenMU drops no items on a player's death (`Player.OnDeathAsync` has no drop), so the hook is
  the rule every drop-on-death a world adds must ask; nothing else changes today. The client shows it.
- The binding kinds send no EE AB row; EE 36 and the Guidebook carry them like every kind (unit byte 1 for the flat
  ones).

### Freedom

- **The record.** `ItemCustomization` gains `Freed` (bool, default false) and `FreedAt` (time, null), migration
  `AddStarSmithFreedom`, compiled models regenerated for the EntityData, Account and Trade contexts.
- **The threshold.** A seal (a new Freedom layer, or a reseal that raises it) sets `Freed` and `FreedAt` when its tier
  is **Lustre or better**, `freedom` is on, and the item is class-locked (its definition's class list is not every
  class of the configuration). A weaker seal, or one on an item every class may already wear, gives the look only.
  **Nothing a smith does clears it**: a later seal, a weaker reseal and a crack's downgrade (which clears the layers)
  keep it; only an admin's revoke does. Freedom takes a slot like any layer.
- **The equip rule.** `Player.CompliesRequirements` reads the class list as "every class" when the item is freed **and**
  Freedom is in effect (Star Smithing on, `freedom` on); level, stat and other requirements stay. The server knows the
  flag of every item of the inventory from the map entry (`LoadBoostsAsync`), and an item that comes from elsewhere
  (vault, trade) is read once before its first equip check (`StarSmithingFeaturePlugIn.KnowAsync`).
- **Skills stay with their classes:** an item's skill is added only for a class its skill lists (`SkillList`, as
  before); for any other class a freed item gives its defence, damage and options only. Wings keep their own model.
- **A revoke or a switch turned off** does not take an item off a body: it stays worn, as an item whose requirements
  are no longer met does, and the next equip checks the lock again.

### Wire

- `C2 EE 34 ItemCustomizations` (and EE 39): flag **128** of an entry = freed and in effect on this world (every class
  may equip it here), so a client lets any class equip it without asking EE 36. Older clients ignore the bit.
- `C2 EE 36 ItemCustomizationDetail` grows from 640 to **641** bytes:

  | Index | Size | Field |
  |---|---|---|
  | 640 | 1 | Freedom: 1 freed (the record), 2 in effect on this world; 0 not freed |

  The tooltip says "Freed: every class" in place of the class list for 3, and may say the lock holds here for 1.
  **PR 7b clients** keep working: EE 36 grows at its end, EE 34 uses a bit they never read, and the new kind and
  category bytes show as no effect.
- `C2 EE 90 StarSmithGuidebook`: unchanged; the category byte (57) of a shape line is 10 or 11 for the new rows.

### Bridge

- `smithing.freed` (read, role Viewer; site flag `smithing.view`), no arguments. Result, newest first, at most 500:
  `{ "freedomOn": true, "items": [{ "customizationId", "itemId", "group", "number", "itemName", "level", "name",
  "owner": { "kind": "character" | "vault" | "none", "name" }, "freedAt", "version" }] }`.
- `smithing.revokeFreedom` (write, role Operator; site flag `smithing.edit`), arguments `customizationId`, `reason` (1
  to 200 characters), `apply`, `confirmationToken`. A preview answers `{ "change": { "kind": "revokeFreedom", "itemId",
  "freedAt", "version", "reason" }, "confirmationToken" }`; the apply clears `Freed` and `FreedAt`, raises `Version`,
  and forgets the item (`ItemCustomizationCache.Forget`), so viewers are told again (EE 39) and the next equip reads
  the lock. A record that is not freed is refused (`invalid`, "That item is not freed.").

### Default constellations of 7c

Recipe number = 200 + the catalogue number, made like 7b-1's (every item kind, the skill orb and scroll family, no
hint, no outcome table, ingredients lost on a fail, 10 experience per base placement, look 0, the default extension).
Shapes are the catalogue's exactly; the value is its Virulent value. The defaults grow from 127 to 132, within
`MaximumRecipes` (160).

| # | Name | Shape |
|---|---|---|
| 223 | Freedom | 5 · 120R 120L 120L · 1 : 1 : 1 : 1 |
| 224 | Lightness | 4 · 120L 60L · 1 : 1.5 : 2 |
| 225 | Endurance | 4 · 30R 60R · 1 : 1.5 : 1.5 |
| 226 | Steadfast | 4 · 120R 60L · 1 : 0.5 : 1 |
| 227 | Kinship | 5 · 90L 30R 60R · 1 : 1.5 : 1 : 1 |

`AddStarSmithFreedomUpdatePlugIn` adds every default effect number a world lacks (the 7b ones too), as the earlier
updates did; a number the operator took keeps the operator's recipe. The switches need no update.

Code: `StarSmithFreedom` (the threshold, the flag, the equip rule), `StarSmithBinding` (Lightness, Endurance,
Steadfast), `StarSmithKinship`, `StarSmithEffects`, `StarSmithEffectSwitches` (`Freedom`, `Binding`),
`StarSmithingOperations` (`FreedAsync`, `RevokeFreedomAsync`), `IPlayerContext.GetFreedItemsAsync`,
`StarSmithingFeaturePlugIn.KnowAsync`; the update `AddStarSmithFreedomUpdatePlugIn`. Tests: `StarSmithFreedomTest` (Freedom and
the binding kinds), `StarSmithFreedomContractTest`, `ItemCustomizationViewTest`, `StarSmithRecipesDataTest`,
`StarSmithingOperationsTests`, `CompiledModelTests`.
