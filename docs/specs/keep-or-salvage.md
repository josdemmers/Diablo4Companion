# Keep or Salvage: Unique item annotations

| | |
| --- | --- |
| **Status** | Draft, open for review |
| **Tracking issue** | [#152](https://github.com/josdemmers/Diablo4Companion/issues/152) |
| **Delivery** | Incremental PRs; see [Delivery plan](#10-delivery-plan) |

## 1. Summary

D4 Companion should tell the player whether a hovered Unique (or Mythic) item is worth keeping.

1. On request, the app reads Maxroll's build tier lists for all classes and downloads the planner of each
   ranked build.
2. It lists the Uniques equipped by any variant of those builds.
3. A Unique used by at least one **top build** is annotated **Keep**. A gear Unique that top builds only use
   to craft its Unique charm is annotated **Charm**. Any other Unique is annotated **Salvage**: it isn't used
   by any build, or only by builds below the top-build threshold.
4. When the player hovers a Unique in game, the overlay shows a `KEEP`, `CHARM` or `SALVAGE` marker in the
   top-left corner of the tooltip.

The player controls what counts as a top build and can override the verdict for classes, builds and
individual Uniques. They can also move the marker and show the icons of the classes that keep the item.

## 2. Goals and non-goals

### Goals

- Decide automatically, without user setup, which Uniques the current top Maxroll builds use.
- Show a clear Keep, Charm or Salvage marker on hovered Unique tooltips, using the existing tooltip detection
  and overlay.
- Let the user tune the criteria, override verdicts and position the marker.
- Keep the verdict independent of the selected affix preset and of multi-build mode, since it's a global
  "is this item useful to anyone" signal.

### Non-goals (first version)

- Judging an individual item's rolls (greater affixes, item power, affix values). The verdict is about the
  item's identity only.
- Legendary aspects and non-unique gear. The existing affix and aspect presets already cover these.
- Build sources other than Maxroll. The data model keeps a `source` field so Mobalytics, d4builds and
  others can be added later.
- Any input automation, such as salvaging or marking items in game. The app only draws an overlay.
- The Leveling tier list.
- Explaining the verdict in the overlay (e.g. "used by S-tier Whirlwind Barbarian") beyond the optional class
  icons. The reasons are shown in the app UI only (§8).

Features planned for later are listed in [Future work](#14-future-work).

## 3. Current state (what this builds on)

| Area | Today | Reused for |
| --- | --- | --- |
| Maxroll planners | [`BuildsManagerMaxroll.DownloadMaxrollBuild`](../../D4Companion.Services/BuildsManagerMaxroll.cs) fetches `https://planners.maxroll.gg/profiles/d4/{id}` and saves it as `.\Builds\Maxroll\{id}.json`. `LoadAvailableMaxrollBuilds` lists **every** JSON in that folder in the import dialog. | Same planner endpoint and JSON entities ([`MaxrollBuildJson`](../../D4Companion.Entities/MaxrollBuildJson.cs)). Crawled planners must be stored **elsewhere**, or they would flood the user's import list. |
| Build importers | One manager per site (`IBuildsManagerMaxroll`, `IBuildsManagerMobalytics`, ...), registered as a singleton in [`App.xaml.cs`](../../D4Companion/App.xaml.cs). | The tier list reader is a manager of the same kind, `ITierListManagerMaxroll` (§9). |
| Tier lists and guides | Not read. The app only imports planners the user picks. These pages have no JSON endpoint: the page data routes (`?_data=routes/d4.tierlists`, `.data`) answer 403 and 404. Each page embeds its data as JSON in `window.__remixContext` instead. | The tier list reader parses that JSON (§6.1). |
| Unique catalog | `Data\Uniques.{lang}.json` ([`UniqueInfo`](../../D4Companion.Entities/UniqueInfo.cs)): `IdName`, Maxroll item ids in `IdNameItem` (`;`-separated, including talisman-charm copies) and as a list in `IdNameItemList`, `IdNameItemActor`, localised `Name`, `MagicType` (2 = Unique, 4 = Mythic) and `AllowedForPlayerClass`. `CreatePresetFromMaxrollBuild` finds a planner item with a substring match on `IdNameItem`, which picks the wrong Unique for 4 item ids (§6.1). | Maps planner item ids to Uniques with an exact match in `IdNameItemList`, after the import gets the same fix. Gives localised names in the UI. |
| Tooltip detection | [`ScreenProcessHandler.ProcessScreen`](../../D4Companion.Services/ScreenProcessHandler.cs) finds the tooltip and reads the item type line: type, rarity and power. `FindItemAspectLocations` sets `IsUniqueItem` from the `_unique`/`_mythic` aspect icon. `FindItemUniqueAspects` OCRs the **unique power text**, and `AffixManager.GetUnique` resolves it to the Unique's `IdName`. The item **title is not OCR'd** today. | Identifies the hovered Unique and checks its rarity (§7.1). |
| Overlay | [`OverlayHandler`](../../D4Companion.Services/OverlayHandler.cs) draws on `TooltipDataReadyMessage`. `DrawGraphicsAspects` puts a dot on the unique power line, coloured by the selected preset. | New draw step for the marker (§7.2). |
| Settings | [`SettingsD4`](../../D4Companion.Entities/SettingsD4.cs), persisted by `SettingsManager` to `Config/Settings.json`. UI strings come from `D4Companion.Localization/Resources*.resx`. | New settings (§8). |

The repo owner has permission from Maxroll to crawl their build guides.

## 4. Definitions

- **Activity**: a Maxroll tier list. Endgame, Push, Speedfarming and Bossing are supported; Leveling is
  ignored. Tiers rank S > A > B > C > D > F.
- **Build**: one entry on a tier list, identified by its guide URL (`https://maxroll.gg/d4/build-guides/{slug}`).
  A build has one tier per activity it's listed on, and one planner.
- **Planner**: the 8-character Maxroll planner id linked from the guide page.
- **Variant**: a planner profile (Starter, Midgame, Endgame, Push, Speedfarm, ...). Planners also contain
  legacy profiles marked `hidden: true`, such as "Old Rush Paragon" or "All Paragon Steps".
- **Top build**: a build ranked at the minimum tier or better on at least one selected activity.
  - Default: **S tier** on **Endgame, Push or Speedfarming**.
- **Unique key**: the Unique's `IdName` plus its category, **Gear** or **Charm**. The same unique power can
  exist on gear and on a talisman charm (e.g. Accord of the Wilds as `Ring_Unique_Druid_04_x2` and
  `Talisman_Charm_Unique_Ring_Unique_Druid_04_x2`). A gear Unique can be used to craft the Unique charm with
  the same power, so a build that uses the charm also keeps the gear item (§5).

## 5. Verdict rules

For a hovered Unique, the app works out a verdict of **Keep**, **Charm**, **Salvage** or **Unknown**. The
first matching rule wins:

1. **Unique override**: the user set the Unique to *Always keep* (Keep) or *Always salvage* (Salvage). One
   override covers the gear item and its Unique charm, and it applies even before any data is downloaded.
2. **Builds**: decide which builds count. Mythics follow the same rules as other Uniques.
   - Start with the top builds.
   - Apply class overrides, then build overrides (a build override beats its class override):
     - *Keep* treats the class or build as a top build, whatever its tier.
     - *Ignore* drops it from the calculation.
   - Ignoring a build does **not** force its Uniques to Salvage. Another counted build can still keep them.
3. **Variants**: every visible variant of a counted build counts. Hidden variants count only if
   *Include hidden variants* is on (default: off).
4. **Use**: what the counted variants equip decides the verdict.
   - A Unique charm is used only when a variant equips the charm.
   - A gear Unique is used when a variant equips it, or equips the Unique charm with the same power (the
     gear item is crafting material for that charm).
   - **Keep** if a counted variant equips the item itself.
   - **Charm** if the counted variants only use a gear Unique through its charm.
   - **Salvage** if no counted variant uses the item.
5. **Unknown** (no marker) in any of these cases:
   - the item's type line isn't Unique, Mythic or Mythic Unique, or its unique power couldn't be identified
     (§7.1);
   - no data has been downloaded yet, and there's no Unique override;
   - the Unique isn't in the local catalog.

Each verdict carries its **reasons**: the top builds, variants, slots and tiers that use the item. When no top
build uses it, the reasons list the other builds that do (lower tier or ignored). The app UI shows them, and
the unit tests check them.

## 6. Data refresh

### 6.1 Sources

Each refresh fetches the following, in order:

1. **Tier lists**: all four are fetched, including unselected activities, so the UI can show every
   build's tiers:
   - `https://maxroll.gg/d4/tierlists/endgame-tier-list`
   - `https://maxroll.gg/d4/tierlists/push-tier-list`
   - `https://maxroll.gg/d4/tierlists/speedfarming-tier-list`
   - `https://maxroll.gg/d4/tierlists/bossing-builds-tier-list`

   Maxroll has no JSON endpoint for these pages (§3), so the parser reads the JSON each page embeds in
   `window.__remixContext` and looks for the `maxroll/tierlist` block by its `blockName`. The block's
   attributes hold:
   - `tiers`: the declared tiers, best first (`S` to `F`);
   - `items`: one entry per build, with `name`, `tier`, `link` (`https://maxroll.gg/d4/build-guides/{slug}`)
     and `icon` (`d4/{class}`).

   The parser collects `(activity, tier, position, name, guideUrl)`:
   - Items aren't stored in rank order, so they're grouped by tier, keeping their order within a tier.
   - Items whose tier isn't declared are skipped; the page doesn't show them either. Currently these are
     hidden "(Bugged)" copies of ranked builds, with tier `X`.
   - Items without a guide link are reported and skipped, because their planner can't be found.
2. **Guide to planner**: a build's guide page embeds its data the same way. Its `maxroll/planner-page` block
   has a `link` attribute, `https://maxroll.gg/d4/planner/{id}#{variant}`.
   - Fallback: the first `/d4/planner/{id}` link on the page.
   - Guide pages are large (about 1 MB each), so the `guideUrl → plannerId` mapping is cached. It's fetched
     again only for builds new to a tier list, when the planner download fails, or once the mapping is
     older than 7 days.
3. **Planner**: `https://planners.maxroll.gg/profiles/d4/{id}`, the endpoint the app already uses. Planners
   are downloaded for every ranked build, not only top builds, so changing the criteria or overrides doesn't
   need another refresh.
   - For each profile, read its `name`, its `hidden` flag and its items (slot key → item id).
   - Map each item id to a Unique: an exact match in `IdNameItemList`, else `IdNameItemActor` equals it.
     The import's substring match on `IdNameItem` maps 4 item ids to the wrong Unique. For example,
     `Amulet_Unique_Generic_100` (Melted Heart of Selig) matches `OPAL_Amulet_Unique_Generic_100` (Bell of
     the Bovine). The import gets the same fix first (PR 1, §10).
   - Slot keys 21–26 (Talisman Charm) give the **Charm** category; the other equipment slots give **Gear**.
   - Item ids that don't match the catalog are logged and counted.

### 6.2 Storage

Everything goes under `.\Builds\KeepOrSalvage\`, **not** `.\Builds\Maxroll\` (§3):

- `tierlists.json`: parsed tier lists with fetch time.
- `guides.json`: the `guideUrl → plannerId` cache with resolve time.
- `planners\{id}.json`: raw planner responses.
- `snapshot.json`: the computed model the verdict engine reads.
  - Builds: class, name, guide URL, planner id, tiers per activity.
  - Each build's variants (name, hidden flag) with the Unique keys and slots they use.
  - The refresh time and a warnings summary.

### 6.3 Refresh behaviour

- **Trigger**: the *Refresh from Maxroll* button. Nothing is sent until the feature is enabled and the user
  clicks it. Automatic refresh is future work (§14).
- **Politeness**:
  - Requests go one at a time through the shared `IHttpClientHandler` (User-Agent `D4Companion`), with a
    delay of at least 1 s between them.
  - The first refresh costs 4 tier lists, about 85 guide pages and about 85 planners. Later refreshes within
    7 days cost 4 tier lists and about 85 planners.
- **Atomicity**:
  - A new snapshot replaces the last good one only if every selected tier list parsed and at least 90% of
    the ranked builds with a guide link resolved to a planner.
  - Otherwise the old snapshot stays and a warning is raised (`WarningOccurredMessage`).
- **Reporting**: the log and the UI show:
  - the last refresh time;
  - the number of builds and top builds, and of Keep, Charm and Salvage Uniques;
  - top builds without a planner, unresolved guides and unknown item ids.
- The refresh runs off the UI and capture threads and reports its progress to the page. The overlay keeps
  using the previous snapshot until the new one is published (`KeepOrSalvageDataUpdatedMessage`).

## 7. In-game annotation

### 7.1 Identifying the hovered Unique

The first version reuses the existing **unique power** detection instead of reading the title. The power
detection already works in all 14 game languages and uses the existing fuzzy matching (`MinimalOcrMatchType`).
OCR of the title would need new templates and OCR tuning for the decorative title font in every language.

- Only items whose type line reads Unique, Mythic or Mythic Unique (`ItemRarity`) get a verdict. The unique
  power icon alone isn't enough: a non-Unique item compared against an equipped Unique lists that Unique's
  power under "Properties lost when equipped", with the same icon.
- After `FindItemUniqueAspects`, `ScreenProcessHandler` looks up the verdict for `ItemAspect.Id` and the
  category from `ItemType` (Charm vs Gear). It stores the result on `ItemTooltipDescriptor.KeepOrSalvage`,
  with the classes that keep the item.
- Unique power OCR must also run when Keep or Salvage is enabled, even if *Unique detection* (preset
  colouring) is off. The preset dot on the unique power line is still drawn only when *Unique detection* is
  on.
- The verdict ignores the affix preset, multi-build mode and the item power limit.
- `ProcessScreen` currently skips affixes on Charm and Horadric Seal tooltips as "not implemented". The
  marker PR must check in game that the unique power is detected on Unique charm tooltips. Charm markers are
  enabled only once that works.

### 7.2 Drawing

- `OverlayHandler.DrawGraphicsKeepOrSalvage` draws one marker per tooltip, in the top-left corner of the
  tooltip header:
  - the tooltip's top edge isn't detected, so the marker is placed from the top splitter (the line under the
    item type and power), moved up by the height of the area the app reads above it (`TooltipMaxHeight`);
  - on a scrolled tooltip whose header isn't visible, it's placed next to the unique power instead;
  - X/Y offsets are configurable, because the header differs between system presets.
- The marker is a box with `KEEP` (green), `CHARM` (blue) or `SALVAGE` (red) in the overlay font, sized by
  `OverlayFontSize`. The words are localised.
- *Show class icons* (default: off) adds the icons of the classes whose top builds keep the item, after `KEEP`
  or `CHARM`. They come from the verdict's reasons, so they follow the same criteria and overrides. The icons
  are the existing `Images\class_icon_*.png`.
- It follows the existing overlay: nothing is drawn while the overlay is off or in paragon mode, the same as
  affix markers.
- *Unknown* draws nothing.

## 8. Settings and UI

A new **Keep or Salvage** page in the hamburger menu. The top of the page is always visible:

- *Enable Keep or Salvage* (default: off). Until it's on, the app sends no Maxroll requests and draws no
  markers.
- *Refresh from Maxroll*, with its progress and the result of the last refresh.
- A summary: the last refresh time, the current criteria, the number of builds and top builds, the number of
  Keep, Charm and Salvage Uniques, top builds without a planner, unresolved guides and unknown item ids.

Below it, four tabs:

1. **Uniques**: every Unique, with its verdict, the classes it's kept for, its charm's verdict, its type
   (Unique or Mythic), its classes and the builds that use it. A search box filters on all of these.
   - Override buttons: ✓ *Always keep*, – *Default* and 🗑 *Always salvage*. Overridden rows are coloured
     green or red.
2. **Ranked builds**: every ranked build, with its class, its name linking to the guide, its tier on each
   tier list, whether it's a top build and whether its planner was downloaded. A search box filters on name
   and class.
   - Override buttons: ✓ *Keep*, – *Default* and ⊘ *Ignore*. Overridden rows are coloured green or red.
3. **Settings**:
   - Top builds: the tier lists (Endgame ✓, Push ✓, Speedfarming ✓, Bossing ☐), the minimum tier (S to D;
     default S) and *Include hidden variants* (☐).
   - Overlay: the marker's X/Y offset and *Show class icons* (☐).
   - Classes: *Default*, *Keep* or *Ignore* for each of the eight classes.
4. **Warnings**: the warnings of the last refresh, unresolved guides and unknown item ids.

Changes are saved straight away and apply to the next hovered item.

Persistence:

- Scalars go in `SettingsD4`.
- Overrides are lists in `SettingsD4`, like `MultiBuildList`. They use stable keys:
  - class: the class name used in Maxroll planners (e.g. `Barbarian`);
  - build: the guide URL, which survives planner changes;
  - Unique: its `IdName`. One override covers the gear item and its charm.
- New UI strings go in `Resources.resx`. Other languages fall back to English until they're translated.

## 9. Architecture

```
KeepOrSalvageManager (IKeepOrSalvageManager, singleton in App.xaml.cs)
 ├─ TierListManagerMaxroll (ITierListManagerMaxroll, singleton) – requests and caching (§6), uses IHttpClientHandler
 │   └─ MaxrollParsers – pure, static: ParseTierList(html), ParsePlannerId(guideHtml),
 │                       ExtractUniqueUses(plannerJson, uniques)
 ├─ KeepOrSalvageRules – pure, static: GetVerdict(uniqueKey, snapshot, criteria, overrides) → verdict + reasons
 └─ snapshot + settings – publishes KeepOrSalvageDataUpdatedMessage
ScreenProcessHandler  → sets ItemTooltipDescriptor.KeepOrSalvage
OverlayHandler        → DrawGraphicsKeepOrSalvage
KeepOrSalvageView/ViewModel → page in §8
```

- `TierListManagerMaxroll` follows the build importers: one manager per site, registered in DI and injected
  where it's needed. It only downloads, caches and reads Maxroll data, and returns the ranked builds.
  `KeepOrSalvageManager` decides whether a refresh is good enough to publish and works out the verdicts, so
  another site could be added as another tier list manager.
- New entities in `D4Companion.Entities`:
  - `KeepOrSalvageSnapshot`, `TierListEntry`, `RankedBuild`, `BuildVariant`, `UniqueUse`, `UniqueKey`;
  - `KeepOrSalvageCriteria`: minimum tier, activities and hidden variants;
  - `KeepOrSalvageVerdict`: `Keep` / `Charm` / `Salvage` / `Unknown`, plus reasons;
  - override records.
- New messages in `D4Companion.Messages`: data updated, refresh started, refresh progress, refresh finished.
- Parsers and rules have no UI or I/O dependencies, so they can be tested.

## 10. Delivery plan

Each step is one reviewable PR that builds, passes the tests and leaves the app working:

- Internal PRs add code that nothing uses yet.
- Each feature PR is usable on its own. It documents the feature in the wiki, with screenshots of the app
  and of the game.
- PRs 2 to 6 are opened one at a time, each after the previous one is merged. PR 1 is independent.

| # | PR | Type | Contents | Docs |
| --- | --- | --- | --- | --- |
| 0 | Spec | Docs | This document. Not merged; it tracks progress. | — |
| 1 | Maxroll Unique matching | Bug fix | `CreatePresetFromMaxrollBuild` matches item ids exactly, through `IdNameItemList`. Fixes 4 Uniques imported as a different Unique (§6.1). | — |
| 2 | Maxroll tier list data | Internal | Entities, parsers for the embedded JSON, and `TierListManagerMaxroll` with caching. Tests with saved Maxroll pages. | — |
| 3 | Verdicts | Internal | `KeepOrSalvageRules` with the criteria (tier, activities, hidden variants), the charm rule and reasons. Rule tests. | — |
| 4 | Keep or Salvage marker | Feature | Manager, messages and settings. The page with *Enable*, *Refresh from Maxroll*, the summary, and the Settings and Warnings tabs. The tooltip hook with the rarity check, and the marker with its offsets. | New wiki page *How to use Keep or Salvage*, sidebar and README entries. Screenshots of the page and of each marker in game. |
| 5 | Uniques and builds | Feature | The Uniques and Ranked builds tabs, read-only, with reasons and search. Class icons on the marker. | Wiki section, screenshots. |
| 6 | Overrides | Feature | Class, build and Unique overrides in the rules, the settings and the page. | Wiki section, screenshots. |

## 11. Testing

- **Unit tests** (NUnit, `D4Companion.Tests`):
  - tier list parsing from saved pages: tiers, order within a tier, guide URLs, undeclared tiers, builds
    without a guide link;
  - guide → planner id: the `maxroll/planner-page` block, the fallback link, no planner;
  - planner → Unique extraction: hidden variants, charm vs gear, unknown ids, the same Unique in two slots,
    exact item id matching;
  - a refresh against a fake `IHttpClientHandler`: the requests sent and the guide cache;
  - the refresh acceptance rule (§6.3);
  - verdicts: Keep, Charm, Salvage and Unknown; the criteria; hidden variants; the rarity check; override
    precedence (Unique > build > class > tier rule); an ignored build doesn't force Salvage;
  - one `[Explicit]` test against the live site, run by hand.
- **Manual testing in game** with at least the 1080p and 1440p system presets:
  - a Keep, a Charm and a Salvage Unique, and a Mythic;
  - a Unique charm;
  - a non-Unique item compared against an equipped Unique: no marker;
  - a tooltip next to the equipped-item comparison;
  - the overlay off and on, and *Unique detection* off.

## 12. Risks

| Risk | Mitigation |
| --- | --- |
| Maxroll changes its page data | The parsers look for named JSON blocks (`maxroll/tierlist`, `maxroll/planner-page`), not markup. The last good snapshot is kept, warnings are clear, and tests with saved pages make fixes quick. |
| Load on Maxroll | Requests are sequential and throttled. The guide-to-planner mapping is cached, and nothing is sent until the feature is enabled. |
| A new season's Uniques aren't yet in `Data\Uniques.*.json` | Unknown item ids are counted and reported. The verdict is *Unknown* rather than *Salvage*. |
| An OCR misread gives the wrong verdict | Only annotate when the existing match threshold is met; otherwise *Unknown*. |
| A non-Unique item compared against an equipped Unique shows that Unique's power | Only items whose type line reads Unique or Mythic get a verdict (§7.1). |
| The title position differs by resolution or language | Anchor to the detected tooltip and make the offsets configurable. |

## 13. Decisions

| # | Topic | Decision |
| --- | --- | --- |
| 1 | Identification | Reuse the existing unique power OCR. The marker is only *placed* in the tooltip header; the title isn't OCR'd (§7.1). |
| 2 | Ignore override | *Ignore* on a class or build only stops counting it. Another counted build can still keep its Uniques (§5). |
| 3 | Mythics | Same rules as other Uniques; no special case (§5). |
| 4 | Bossing | Offered as an activity, unchecked by default (§4, §8). |
| 5 | Variants | Every visible variant counts, including Starter and Midgame. Hidden legacy variants are off by default, with a toggle (§5). |
| 6 | Charms | A charm used by a top build also keeps the gear Unique with the same power, since the gear item can be crafted into that charm. When top builds only use the gear Unique that way, its verdict is **Charm** instead of Keep (§4, §5). |
| 7 | Defaults | Opt-in (off by default). Refresh is manual in the first version (§6.3). |
| 8 | Marker | `KEEP`, `CHARM` or `SALVAGE` in the top-left corner of the tooltip, with optional class icons (§7.2). In-game icons are future work (§14). |
| 9 | Data source | Tier lists and guides are read from the JSON embedded in Maxroll's pages, since they have no JSON endpoint. Planners use the JSON endpoint the app already uses (§6.1). |
| 10 | Tier list reader | `TierListManagerMaxroll`, registered in DI like the build importers (§9). |
| 11 | Unique matching | Exact item id match through `IdNameItemList`. The Maxroll import gets the same fix first (§6.1, PR 1). |

## 14. Future work

Not in the first version. Each would be its own PR:

- **Automatic refresh**: on startup and while running, whenever the snapshot is older than a set interval
  (e.g. 24 h).
- **Marker styles**: the game's *Favorite* icon for Keep and *Junk* icon for Salvage, coloured shapes or
  text; visibility (both, Keep only, Salvage only); colours and size; an optional `?` for *Unknown*.
- **Other build sites** (Mobalytics, d4builds, ...), as more tier list managers.
- **Reading the item title** instead of the unique power, if the power proves unreliable.
