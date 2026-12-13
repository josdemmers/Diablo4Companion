# Keep or Salvage: Unique item annotations

| | |
| --- | --- |
| **Status** | Draft, open for review |
| **Tracking issue** | [#152](https://github.com/josdemmers/Diablo4Companion/issues/152) |
| **Delivery** | Incremental PRs; see [Delivery plan](#10-delivery-plan) |

## 1. Summary

D4 Companion should tell the player whether a hovered Unique (or Mythic) item is worth keeping.

1. The app periodically reads Maxroll's build tier lists for all classes and downloads the planner of each
   ranked build.
2. It lists the Uniques equipped by any variant of those builds.
3. A Unique used by at least one **top build** is annotated **Keep**. Any other Unique is annotated
   **Salvage**: it isn't used by any build, or only by builds below the top-build threshold.
4. When the player hovers a Unique in game, the overlay shows a Keep or Salvage icon next to the item title.

The player controls what counts as a top build and can override the verdict for classes, builds and
individual Uniques. They also choose how the annotation looks and when data is refreshed.

## 2. Goals and non-goals

### Goals

- Decide automatically, without user setup, which Uniques the current top Maxroll builds use.
- Show a clear Keep or Salvage marker on hovered Unique tooltips, using the existing tooltip detection and
  overlay.
- Let the user tune the criteria, override verdicts, customise the marker and control refreshes.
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
- Explaining the verdict in the overlay (e.g. "used by S-tier Whirlwind Barbarian"). The reasons are shown in
  the app UI only (§8).

## 3. Current state (what this builds on)

| Area | Today | Reused for |
| --- | --- | --- |
| Maxroll planners | [`BuildsManagerMaxroll.DownloadMaxrollBuild`](../../D4Companion.Services/BuildsManagerMaxroll.cs) fetches `https://planners.maxroll.gg/profiles/d4/{id}` and saves it as `.\Builds\Maxroll\{id}.json`. `LoadAvailableMaxrollBuilds` lists **every** JSON in that folder in the import dialog. | Same planner endpoint and JSON entities ([`MaxrollBuildJson`](../../D4Companion.Entities/MaxrollBuildJson.cs)). Crawled planners must be stored **elsewhere**, or they would flood the user's import list. |
| Tier lists | Not read. The app only imports planners the user picks. | New crawler (§6). |
| Unique catalog | `Data\Uniques.{lang}.json` ([`UniqueInfo`](../../D4Companion.Entities/UniqueInfo.cs)): `IdName`, Maxroll item ids in `IdNameItem` (`;`-separated, including talisman-charm copies), `IdNameItemActor`, localised `Name`, `MagicType` (2 = Unique, 4 = Mythic) and `AllowedForPlayerClass`. | Maps planner item ids to Uniques the same way `CreatePresetFromMaxrollBuild` does, and gives localised names in the UI. |
| Tooltip detection | [`ScreenProcessHandler.ProcessScreen`](../../D4Companion.Services/ScreenProcessHandler.cs) finds the tooltip and reads the item type and power. `FindItemAspectLocations` sets `IsUniqueItem` from the `_unique`/`_mythic` aspect icon. `FindItemUniqueAspects` OCRs the **unique power text**, and `AffixManager.GetUnique` resolves it to the Unique's `IdName`. The item **title is not OCR'd** today. | Identifies the hovered Unique (§7.1). |
| Overlay | [`OverlayHandler`](../../D4Companion.Services/OverlayHandler.cs) draws on `TooltipDataReadyMessage`. `DrawGraphicsAspects` puts a dot on the unique power line, coloured by the selected preset. | New draw step for the Keep or Salvage marker (§7.2). |
| Settings | [`SettingsD4`](../../D4Companion.Entities/SettingsD4.cs), persisted by `SettingsManager` to `Config/Settings.json`. UI strings come from `D4Companion.Localization/Resources*.resx`. | New settings (§8). |

The repo owner has permission from Maxroll to crawl their build guides.

## 4. Definitions

- **Activity**: a Maxroll tier list. Endgame, Push, Speedfarming and Bossing are supported; Leveling is
  ignored. Tiers rank S > A > B > C > D.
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

For a hovered Unique, the app works out a verdict of **Keep**, **Salvage** or **Unknown**. The first
matching rule wins:

1. **Unique override**: the user set the Unique to *Always keep* or *Always salvage*.
2. **Builds**: decide which builds count. Mythics follow the same rules as other Uniques.
   - Start with the top builds.
   - Apply class overrides, then build overrides (a build override beats its class override):
     - *Keep* treats the class or build as a top build, whatever its tier.
     - *Ignore* drops it from the calculation.
   - Ignoring a build does **not** force its Uniques to Salvage. Another counted build can still keep them.
3. **Variants**: every visible variant of a counted build counts. Hidden variants count only if
   *Include hidden variants* is on (default: off).
4. **Keep** if any counted variant uses the item. Otherwise **Salvage**.
   - A gear Unique is used when a variant equips it, or equips the Unique charm with the same power (the
     gear item is crafting material for that charm).
   - A Unique charm is used only when a variant equips the charm.
5. **Unknown** (no marker by default) in any of these cases:
   - the Unique couldn't be identified;
   - no data has been downloaded yet;
   - the Unique isn't in the local catalog.

Each verdict carries its **reasons**: the builds, variants, slots and tiers that keep the item, or the
lower-tier builds that use it. The app UI shows them, and the unit tests check them.

## 6. Data refresh (Maxroll crawler)

### 6.1 Sources

Each refresh fetches the following, in order:

1. **Tier lists**: all four are fetched, including unselected activities, so the UI can show every
   build's tiers:
   - `https://maxroll.gg/d4/tierlists/endgame-tier-list`
   - `https://maxroll.gg/d4/tierlists/push-tier-list`
   - `https://maxroll.gg/d4/tierlists/speedfarming-tier-list`
   - `https://maxroll.gg/d4/tierlists/bossing-builds-tier-list`

   The pages are server-rendered. In page order, the parser reads the tier headings
   (`_Tierlist__tierName*`) and the build links (`_Tierlist__tierItem*` → `/d4/build-guides/{slug}`). It
   collects `(activity, tier, position, name, guideUrl)`. The class name suffixes are build hashes, so the
   parser matches prefixes only.
2. **Guide to planner**: a build's guide page holds a `maxroll/planner-page` block linking
   `https://maxroll.gg/d4/planner/{id}#{variant}`.
   - Fallback: the first `/d4/planner/{id}` link on the page.
   - Guide pages are large (about 1 MB each), so the `guideUrl → plannerId` mapping is cached. It's fetched
     again only for builds new to a tier list, when the planner download fails, or once the mapping is
     older than 7 days.
3. **Planner**: `https://planners.maxroll.gg/profiles/d4/{id}`, the endpoint the app already uses.
   - For each profile, read its `name`, its `hidden` flag and its items (slot key → item id).
   - Map each item id to a Unique with the existing matching: `IdNameItem` contains the id, else
     `IdNameItemActor` equals it.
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

- **Triggers**:
  - *Refresh now* button.
  - Automatic refresh, on startup and while running, whenever the snapshot is older than the configured
    interval (default: 24 h).
  - The first refresh runs when the feature is enabled.
- **Politeness**:
  - Requests go one at a time through the shared `IHttpClientHandler` (User-Agent `D4Companion`), with a
    delay of at least 1 s between them.
  - The first refresh costs about 4 tier lists, about 90 guide pages and about 90 planners. Later refreshes
    cost about 4 tier lists and about 90 planners.
- **Atomicity**:
  - A new snapshot replaces the last good one only if every selected tier list parsed and at least 90% of
    ranked builds resolved to a planner.
  - Otherwise the old snapshot stays and a warning is raised (`WarningOccurredMessage`).
- **Reporting**: the log and the UI show:
  - the last refresh time;
  - the number of builds, top builds and kept Uniques;
  - unresolved guides and unknown item ids.
- The refresh runs off the UI and capture threads. The overlay keeps using the previous snapshot until the
  new one is published (`KeepOrSalvageDataUpdatedMessage`).

## 7. In-game annotation

### 7.1 Identifying the hovered Unique

The first version reuses the existing **unique power** detection instead of reading the title. The power
detection already works in all 14 game languages and uses the existing fuzzy matching (`MinimalOcrMatchType`).
OCR of the title would need new templates and OCR tuning for the decorative title font in every language.

- After `FindItemUniqueAspects`, `ScreenProcessHandler` looks up the verdict for `ItemAspect.Id` and the
  category from `ItemType` (Charm vs Gear). It stores the result on `ItemTooltipDescriptor.KeepOrSalvage`.
- Unique power OCR must also run when Keep or Salvage is enabled, even if *Unique detection* (preset
  colouring) is off.
- The verdict ignores the affix preset, multi-build mode and the item power limit.
- `ProcessScreen` currently skips affixes on Charm and Horadric Seal tooltips as "not implemented". The
  overlay PR must check in game that the unique power is detected on Unique charm tooltips. Charm markers are
  enabled only once that works.

### 7.2 Drawing

- `OverlayHandler.DrawGraphicsKeepOrSalvage` draws one marker per tooltip, next to the item title:
  - the anchor is the top edge of the detected tooltip (`Location`), right-aligned on the first title line;
  - X/Y offsets are configurable, because the title position varies between system presets.
- It follows the existing overlay toggle: nothing is drawn while the overlay is off, the same as affix
  markers.
- Marker styles:
  - **In-game icons** (default): Keep uses the game's *Favorite* icon and Salvage uses the game's *Junk*
    icon, both shipped as PNGs under `Images\` like the existing game icons.
  - **Generic markers**: a coloured shape (default: green circle for Keep, red cross for Salvage) with
    configurable colours.
  - **Text**: `KEEP` or `SALVAGE` in the overlay font.
- Visibility: *Both* (default), *Keep only* or *Salvage only*. *Unknown* shows nothing by default; an
  optional `?` marker helps debugging.
- Size: follows `OverlayFontSize`, with a scale setting.

## 8. Settings and UI

A new **Keep or Salvage** page in the hamburger menu, with these sections:

1. **General**: *Enable Keep or Salvage* (default: off). Until it's on, the app sends no Maxroll
   requests.
2. **Top builds**:
   - minimum tier (S / A / B / C / D; default S);
   - activities (Endgame ✓, Push ✓, Speedfarming ✓, Bossing ☐);
   - *Include hidden variants* (☐).
3. **Classes and builds**:
   - The eight classes, each set to *Default*, *Keep* or *Ignore*.
   - A list of every ranked build: class, name, tier per activity, top-build flag and a link to the guide.
     Each build is set to *Default*, *Keep* or *Ignore*.
4. **Uniques**: a searchable list of every Unique, filterable by class, slot and verdict. For each one:
   - the localised name and current verdict;
   - the reasons (expandable);
   - an override: *Default*, *Always keep* or *Always salvage*.
5. **Annotation**: style, visibility, colours, size and X/Y offset.
6. **Data**:
   - automatic refresh on or off and the interval (default: 24 h);
   - *Refresh now*;
   - the last refresh time and the summary or warnings from §6.3.

Persistence:

- Scalars go in `SettingsD4`.
- Overrides are lists in `SettingsD4`, like `MultiBuildList`. They use stable keys:
  - class: the class id;
  - build: the guide URL, which survives planner changes;
  - Unique: the Unique key.
- New UI strings go in `Resources.resx`. Other languages fall back to English until they're translated.

## 9. Architecture

```
KeepOrSalvageManager (IKeepOrSalvageManager, singleton in App.xaml.cs)
 ├─ MaxrollTierListCrawler  – HTTP + caching (§6), uses IHttpClientHandler
 ├─ MaxrollParsers          – pure, static: ParseTierList(html), ParsePlannerId(guideHtml),
 │                            ExtractUniqueUses(plannerJson, uniques)
 ├─ KeepOrSalvageRules      – pure, static: GetVerdict(uniqueKey, snapshot, criteria, overrides) → Verdict + reasons
 └─ snapshot + settings     – publishes KeepOrSalvageDataUpdatedMessage
ScreenProcessHandler  → sets ItemTooltipDescriptor.KeepOrSalvage
OverlayHandler        → DrawGraphicsKeepOrSalvage
KeepOrSalvageView/ViewModel → page in §8
```

- New entities in `D4Companion.Entities`:
  - `KeepOrSalvageSnapshot`, `TierListEntry`, `RankedBuild`, `BuildVariant`, `UniqueUse`, `UniqueKey`;
  - `KeepOrSalvageVerdict`: `Keep` / `Salvage` / `Unknown`, plus reasons;
  - override records.
- New messages in `D4Companion.Messages`: data updated, refresh started, refresh finished.
- Parsers and rules have no UI or I/O dependencies, so they can be tested.

## 10. Delivery plan

Each step is one reviewable PR that builds and leaves the app working:

| # | PR | Contents |
| --- | --- | --- |
| 0 | Spec | This document. |
| 1 | Data | Entities, parsers, crawler, caching and `snapshot.json`. A minimal Keep or Salvage page with *Refresh now* and the summary. Parser tests with saved Maxroll fixtures. |
| 2 | Verdicts | The rules engine with criteria (tier, activities, hidden variants) and the charm-to-gear rule. The Uniques list with verdicts and reasons, read-only. Rule tests. |
| 3 | Overlay | Wire the verdict into `ScreenProcessHandler`. Draw generic markers next to the title, with the offset settings. |
| 4 | Overrides | Class, build and Unique overrides in the UI and in settings. |
| 5 | Annotation styles | In-game icons, text style, visibility, colours and size. |
| 6 | Refresh and docs | Automatic refresh and interval. Wiki page `.github/wiki/How-to-use-keep-or-salvage.md` and README entry. |

## 11. Testing

- **Unit tests** (NUnit, `D4Companion.Tests`):
  - tier list parsing (tiers, order, guide URLs) and guide → planner id parsing, both with saved HTML
    fixtures;
  - planner → Unique extraction: hidden variants, charm vs gear, unknown ids, the same Unique in two slots;
  - verdict precedence: Unique override > build override > class override > tier rule;
  - a charm used by a top build keeps both the charm and the gear Unique with the same power, while gear
    used by a top build keeps only the gear item.
- **Manual testing in game** with at least the 1080p and 1440p system presets:
  - a kept Unique, a salvage Unique and a Mythic;
  - a Unique charm;
  - a tooltip next to the equipped-item comparison;
  - the overlay off and on.

## 12. Risks

| Risk | Mitigation |
| --- | --- |
| Maxroll changes its markup | Parsers match prefixes, the last good snapshot is kept, warnings are clear, and fixture tests make fixes quick. |
| Load on Maxroll | Requests are sequential and throttled. The guide-to-planner mapping is cached, and nothing is sent until the feature is enabled. |
| A new season's Uniques aren't yet in `Data\Uniques.*.json` | Unknown item ids are counted and reported. The verdict is *Unknown* rather than *Salvage*. |
| An OCR misread gives the wrong verdict | Only annotate when the existing match threshold is met; otherwise *Unknown*. |
| The title position differs by resolution or language | Anchor to the detected tooltip and make the offsets configurable. |

## 13. Decisions

| # | Topic | Decision |
| --- | --- | --- |
| 1 | Identification | Reuse the existing unique power OCR. The marker is only *placed* next to the title; the title isn't OCR'd (§7.1). |
| 2 | Ignore override | *Ignore* on a class or build only stops counting it. Another counted build can still keep its Uniques (§5). |
| 3 | Mythics | Same rules as other Uniques; no special case (§5). |
| 4 | Bossing | Offered as an activity, unchecked by default (§4, §8). |
| 5 | Variants | Every visible variant counts, including Starter and Midgame. Hidden legacy variants are off by default, with a toggle (§5). |
| 6 | Charms | A charm used by a top build also keeps the gear Unique with the same power, since the gear item can be crafted into that charm (§4, §5). |
| 7 | Defaults | Opt-in (off by default). Once enabled, it refreshes automatically every 24 h (§6.3, §8). |
| 8 | Icons | In-game *Favorite* icon for Keep and *Junk* icon for Salvage by default (§7.2). |
