# MGT2 Overhaul Mod — System Architecture & Design Specification

> **Project Vision:**  
> A high-fidelity modular C# overhaul for *Mad Games Tycoon 2* (Unity 2022.3, .NET 4.7.2, BepInEx 5, Harmony) designed as a functional proof-of-concept and portfolio prototype for a next-generation tycoon simulation (*MGT3*).

---

## 1. Architectural Principles

1. **Thin Interceptor Pattern (Harmony Isolation):**
   - Harmony patches **must never** house core business logic.
   - Patches act solely as sensory probes and interceptors: extract parameters, pass them to the appropriate domain manager, and return cleanly.
   - When modifications or replacements are required, wrap calls in defensive `try/catch` blocks to ensure a mod exception never crashes the vanilla simulation thread.

2. **Decoupled Event-Driven Subsystems:**
   - Systems communicate via a central lightweight `EventBus`.
   - The *Stock Market* listens to studio sales events emitted by the *Storefront* or vanilla engine without holding a tight reference to the *Storefront* internals.

3. **Safe Sidecar Persistence:**
   - Never mutate or tamper with the vanilla save binary layout.
   - Save custom mod state as structured sidecar JSON files (`<SaveName>.overhaul.json`) keyed to the current save slot. This eliminates corruption risks and enables backward compatibility with vanilla saves.

4. **Lifecycle Uniformity (`IModSystem`):**
   - Every major gameplay system implements a unified `IModSystem` interface managed by a single orchestrator (`ModManager`).
   - Standardized lifecycle stages: `Initialize`, `OnNewGame`, `OnSaveLoaded`, `OnDayPassed`, `OnMonthPassed`, `OnSave`, `OnShutdown`.

---

## 2. Solution Structure & Directory Layout

```
f:\Games-Mood\MGT2_OverhaulMod\
├── Core\
│   ├── ModManager.cs               # Central coordinator managing system lifecycles
│   ├── IModSystem.cs               # Standard contract for all feature systems
│   ├── Events\
│   │   ├── EventBus.cs             # Strongly-typed, synchronous event bus (Implemented)
│   │   └── ModEvents.cs            # (Phase 2 - Step 3: Event payload definitions)
│   ├── Persistence\                # (Phase 2 - Step 4: Sidecar storage)
│   │   ├── SaveManager.cs          # Sidecar JSON serialization & slot mapping
│   │   └── IModSaveData.cs         # Per-system data contract for serialization
│   └── Logging\
│       └── ModLogger.cs            # Structured logging wrappers with log levels
│
├── Systems\
│   ├── Storefront\                 # (Phase 3)
│   │   ├── StorefrontManager.cs    # Orchestrates digital platforms, exclusivity, cuts, users
│   │   ├── Models\                 # StorefrontData, PlatformTier, DistributionContract
│   │   └── Services\               # UserGrowthCalculator, RoyaltyCalculator
│   │
│   ├── StockMarket\                # (Phase 4)
│   │   ├── StockMarketManager.cs   # Market ticks, company valuations, index updates
│   │   ├── Models\                 # StockCompany, ShareHolder, MarketOrder, TickerHistory
│   │   └── Services\               # ValuationEngine, HostileTakeoverCalculator, DividendService
│   │
│   └── AIResearch\                 # (Phase 5)
│       ├── AIResearchManager.cs    # Automated tech tree exploration and auto-allocations
│       ├── Models\                 # ResearchProject, AIResearchPolicy, PatentAsset
│       └── Services\               # DiscoveryRateCalculator, AutoAssignmentDirector
│
├── UI\                             # (Phase 6)
│   ├── Framework\                  # Canvas injector, custom UI skin/theme definitions, UI factory
│   ├── Common\                     # Generic widgets (ModalWindow, DataGrid, LineChart, TickerBar)
│   └── Views\
│       ├── StorefrontWindow.cs     # Digital storefront management dashboard
│       ├── StockMarketWindow.cs    # Financial exchange, portfolio, and company trading UI
│       └── AIResearchWindow.cs     # Automated R&D director & patent management UI
│
├── Patches\
│   ├── DiagnosticsPatch.cs         # Early boot & scene verification (Implemented)
│   ├── Lifecycle\                  # Game start, save/load, day/month/year tick hooks (Phase 2 - Step 5)
│   ├── Storefront\                 # Game release, digital sales hooks, royalty intercepts
│   ├── StockMarket\                # Financial updates, studio valuation triggers, balance sheet
│   └── AIResearch\                 # Room task updates, research point generation intercepts
│
├── Plugin.cs                       # BepInEx entrypoint & Harmony bootstrapper
├── Mgt2Mod.csproj                  # SDK-style build configuration with auto-deployment
└── ARCHITECTURE.md                 # This document
```

---

## 3. Subsystem Breakdown & Roadmaps

### Subsystem 0: Core Infrastructure & Lifecycle
- **Responsibilities:**
  - Inject cleanly during game startup (`mainScript.Start`, `GUI_Main.Awake`).
  - Listen to in-game time progression (`UpdateTime`, `dayTimer`, month/year rollovers) and dispatch deterministic ticks.
  - Coordinate save/load events without touching vanilla save binaries.
- **Key Classes:** `ModManager`, `EventBus`, `SaveManager`.

---

### Subsystem 1: Digital Storefronts System
- **Gameplay Vision:**
  - Shift late-game publishing dynamics from physical media / retail contracts to digital distribution (Steam/Epic/GOG analogues + player-owned proprietary launcher).
  - Manage cut percentages (30% standard down to 12%), userbase acquisition curves, regional bandwidth/server maintenance costs, and exclusivity deals.
- **Engine Touchpoints:**
  - Intercept game sales calculations (`mainScript.UpdateTasks`, game sales distribution methods).
  - Calculate digital vs. physical sales ratios based on current in-game year (e.g., 1980s 0% digital -> 2000s emergence -> 2010s digital dominance).

---

### Subsystem 2: Stock Market Mechanics
- **Gameplay Vision:**
  - Public listings (IPO) for AI studios and the player studio once valuation thresholds are met.
  - Valuation algorithm driven by real in-game metrics: annual revenue, IP/catalog value, studio reputation, and recent review scores.
  - Share trading, full-ownership acquisitions, and dividend payouts. Majority control at 50% is not a vanilla acquisition.
  - Deterministic monthly NPC investors use finite persisted cash accounts and existing float-trading validation. Demand nudges share prices by at most 2% around the fundamental valuation, with the same hard price bounds.
- **Engine Touchpoints:**
  - Intercept monthly financial statements (`mainScript.UpdateTime`, financial overview scripts).
  - Read rival developer data (`developerScript`, `publisherScript`) for market valuation.
  - After a ledger-confirmed 100% acquisition by the player, synchronize `publisherScript` ownership with `SetAsTochterfirma`; do not call the vanilla purchase menu or repeat its payment.

---

### Subsystem 3: AI Research Departments
- **Gameplay Vision:**
  - Players assign employees of any existing profession to persistent AI Research Departments, choose a project per department, and contribute to a shared AI research tree.
- **Implemented through Phase 5 work scheduling:**
  - AI Research Departments have a mod-owned logical identity keyed by the vanilla room ID; physical room type remains the vanilla Research Room type `2`.
  - Department identity, per-department project selection, global per-node progress, completed-node state, and weekly duration are stored through versioned JSON sidecars.
  - Every supported profession can work in a valid AI department. An AI-only `UpdateWork` transpiler skips only the vanilla research-task ID/object prerequisites; workstation allocation, employee availability, pause/wait checks, and the game's `iDoWork` state remain owned by the vanilla scheduler.
  - Direct AI work is published as an immutable contribution targeting the node selected at publication time. The processor revalidates employee assignment and department identity, validates that exact node, and never redirects work to a later selection.
  - AI work never invokes vanilla `taskForschung.Work(float)`. Ordinary Research Rooms retain their original vanilla path; invalid AI identity or missing hooks fail closed.
  - Progress is shared per research node. Departments can contribute to different nodes independently or pool work into the same node; prerequisites and completion remain global.
  - Base work follows the vanilla research formula: `(0.1 + s_forschen * 0.1 * random[0,1]) * (1 + (workstationQuality - 1) / 10)`, passed through vanilla `GetWorkResult` (including its personal-pressure adjustment and rounding); a successful `GetCritic(0)` adds the vanilla research bonus through `GetWorkResult`. Final AI work is multiplied by `1.25` for profession 7 (Researcher by default) and `1.0` for professions 0-6. The Researcher multiplier is configurable from `1.01` to `3.0`; `GetWorkSpeed`/motivation continue to affect the game's work cadence. Generated employees begin with skills in the 10-20 range, then the profession's primary skill is generated in the 30-40 range plus studio-level bonus; Researcher profession 7's primary skill is `s_forschen`. The extra configurable factor ensures a strict Researcher advantage when underlying work conditions and skills are equal. The vanilla `Learn(..., true)` research-skill update runs only after a contribution is accepted, once per contribution.
  - Runtime balance and end-to-end in-game behavior still require the Phase 5 integration campaign.

### Subsystem 4: AI Model Development (Phase 6B domain and Phase 6C-B identity foundation)

- AI Models are independent of AI Research. The current domain foundation defines stable specialization IDs, immutable catalog entries with validated AI Research node prerequisites, and contracts for campaign/company-owned model identities, initial/improvement projects, evaluation results, and immutable released versions.
- The default five specializations currently share the existing `ai.foundation.computation` prerequisite; more specific specialization gates remain a balance/design decision. The model prerequisite adapter reads completion through `IAIResearchService` and fails closed for unknown nodes or an unavailable provider.
- Phase 6C-B adds the version-1 `AIModels` sidecar payload for a campaign GUID and a fail-closed player-company context. Company identity is accepted only when the supported `publisherScript` ID matches `mainScript.myID` and the publisher is marked player-owned, developer, and publisher. The campaign GUID is not evidence of company ownership.
- This phase adds no model registry, training execution, employee scheduling, compute allocation, financial transactions, evaluation formulas, or UI. Existing root sidecar schema and Phase 5 AI Research behavior are unchanged.

---

## 4. Manager Contract Specification (`IModSystem`) & System Registry (`ModManager`)

### Role of `IModSystem`
`IModSystem` defines the fundamental contract implemented by all feature subsystems (Storefront, Stock Market, AI Research, and foundational services).

```csharp
namespace MGT2_OverhaulMod.Core
{
    public interface IModSystem
    {
        string Id { get; }
        string Name { get; }
        int Priority { get; }

        void Initialize();
        void OnNewGame();
        void OnSaveLoaded();
        void OnDayPassed(int day, int month, int year);
        void OnMonthPassed(int month, int year);
        void OnSave();
        void OnShutdown();
    }
}
```

### System Registration & Execution Order
1. **Registration:**
   - Registration is handled by `ModManager.RegisterSystem(IModSystem system)`.
   - Null systems, systems with missing/empty IDs, duplicate instances, and duplicate IDs (case-insensitive) are rejected with diagnostic warnings.
   - All systems must be registered **before** `ModManager.Initialize()` is called. Registration attempts post-initialization are rejected to preserve deterministic ordering.
2. **Deterministic Priority-Based Ordering:**
   - During `Initialize()`, registered systems are sorted ascending by `Priority`.
   - Negative priorities (e.g., `-100` to `-1`) indicate foundational infrastructure.
   - Priority `0` represents standard gameplay subsystems.
   - Positive priorities (e.g., `10` to `100`) represent UI observers and late analytics.
   - Systems with identical priority levels retain their insertion order via a stable sort.
3. **Shutdown Order:**
   - Teardown executes in **reverse priority order** (highest priority shuts down first, lowest priority last), allowing higher-level systems to unbind event handlers and release resources before low-level services shut down.

### Failure Isolation & Error Policies
1. **Initialization Failures:**
   - If a system throws an exception during `Initialize()`, the error is logged as critical.
   - The failing system is **excluded** from `_initializedSystems` and marked inactive.
   - Remaining systems continue initializing without interruption.
   - Systems that failed initialization will never receive subsequent lifecycle dispatches or `OnShutdown()` calls.
2. **Lifecycle Dispatch Failures:**
   - During lifecycle dispatches (`OnDayPassed`, `OnMonthPassed`, `OnNewGame`, `OnSaveLoaded`, `OnSave`), every system call is wrapped in a defensive `try/catch`.
   - If one system throws, the exception is logged with the system's `Id` and `Name`.
   - The dispatcher proceeds immediately to the next system, guaranteeing that one buggy system cannot bring down the entire simulation loop.

---

## 5. EventBus Infrastructure (`Core/Events/EventBus.cs`)

### Role & Architectural Purpose
The `EventBus` provides a lightweight, strongly-typed, synchronous messaging backbone that decouples gameplay subsystems. Subsystems publish and observe domain changes without maintaining direct references to each other.

```csharp
// Subscribing (returns a disposable token)
var token = modManager.Events.Subscribe<TEvent>(OnEventReceived);

// Unsubscribing
token.Dispose();
// OR
modManager.Events.Unsubscribe<TEvent>(OnEventReceived);

// Publishing
modManager.Events.Publish(new TEvent { ... });
```

### Core Design & Behavioral Rules
1. **Strongly-Typed Generic Dispatch:**
   - Events are identified by their concrete C# `Type`. No string identifiers, magic constants, or reflection-based dynamic invokes.
   - Delegates are stored and invoked directly as `Action<TEvent>`.
2. **Synchronous Execution & Threading Policy:**
   - Publishing is strictly synchronous on the caller's thread. Subscribers execute sequentially per `Publish` call, and `Publish` does not return until all subscribers in its snapshot have completed.
   - *Concurrent Publishing Note:* Concurrent `Publish()` calls initiated from different threads execute subscriber callbacks concurrently.
   - *Unity Main Thread Requirement:* Callers that publish events interacting with Unity APIs (GameObjects, UI, MonoBehaviours) are responsible for publishing from the Unity Main Thread. The EventBus itself does not spin background worker threads.
3. **Concurrency Hardening & Synchronization Boundary:**
   - Internal subscription collections operate under a single, unified synchronization boundary (`_lock`).
   - Subscriber-list lookup, creation, handler insertion, unsubscription, and snapshot captures are strictly atomic. This eliminates any race condition where a subscription could be attached to a list detached by a concurrent `Unsubscribe` or `Clear`.
   - `SubscriptionToken.Dispose()` utilizes atomic `Interlocked.Exchange` and volatile reads, ensuring idempotent disposal without holding locks while executing.
   - Locks are strictly released **before** invoking subscriber delegates, preventing deadlocks during nested or concurrent publishing.
4. **Deterministic Dispatch Order:**
   - Subscribers to an event type execute strictly in their registration order.
4. **Subscription Management & Duplicate Policy:**
   - `Subscribe<TEvent>(null)` is rejected safely and returns `null`.
   - Duplicate subscriptions (same delegate instance for the same event type) are rejected, log a diagnostic warning, and return `null`.
   - `SubscriptionToken` implements `IDisposable`. Calling `token.Dispose()` unregisters the subscriber. Repeated disposal is an idempotent, safe no-op.
5. **Mutation Safety via Snapshot Semantics:**
   - When `Publish<TEvent>` is invoked, it captures an atomic array snapshot (`CreateSnapshot()`) of active subscribers under an internal lock.
   - Any subscription mutations (subscribing, unsubscribing, or disposing) occurring while handling an event modify the underlying subscriber list for subsequent dispatches without disrupting the active loop.
   - If Subscriber A unsubscribes Subscriber B during dispatch, Subscriber B will still execute if already in the active snapshot, but will not receive future dispatches.
   - If a new subscriber is added during dispatch, it will not receive the current dispatch, but will receive subsequent dispatches.
6. **Reentrancy & Nested Publishing:**
   - Reentrant synchronous dispatches (e.g., Subscriber A receives `Event1` and immediately calls `Publish(Event2)`) execute safely.
   - Internal synchronization locks are released **before** invoking subscriber delegates, preventing deadlocks during nested publishing.
   - Nested dispatches observe any subscription changes committed prior to the nested `Publish` call.
7. **Error Isolation:**
   - Every subscriber callback execution is wrapped in a defensive `try/catch`.
   - If a subscriber throws an unhandled exception, it is caught, logged with the declaring class, method name, and event type, and dispatch continues to remaining subscribers.
8. **Ownership & Lifecycle Access:**
   - `EventBus` is owned as an instance property on `ModManager` (`modManager.Events`), accessible globally via `Plugin.ModManager.Events`.
   - During `ModManager.Shutdown()`, `Events.Clear()` flushes all registered handlers, preventing memory leaks when systems unload.
   - Feature systems should subscribe during their `Initialize()` method and retain their `SubscriptionToken` instances (or call `Unsubscribe`) during `OnShutdown()`.

---

## 6. Foundational Cross-System Events (`Core/Events/ModEvents.cs`)

### Design Tenets
1. **Factual Immutability:** Events represent historical facts that have completed, not commands. Payloads are constructed once and are read-only (`{ get; }`).
2. **Unity Independence:** Event definitions are pure C# POCOs (Plain Old CLR Objects) with zero references to `UnityEngine`, `MonoBehaviour`, or game assembly types.
3. **Semantic Precision:** Financial properties strictly differentiate between gross consumer spending (`GrossRevenue`) and net studio earnings (`NetRevenue`).

### Event Definitions

#### 1. `GameReleasedEvent`
* **Real-World / Gameplay Fact:** A software title has officially launched and entered the commercial marketplace.
* **Payload Fields:**
  - `int GameId`: Unique identifier matching MGT2's internal game ID.
  - `string GameTitle`: Display title of the released game.
  - `int DeveloperId`: ID of the developing studio.
  - `int PublisherId`: ID of the distributing entity.
  - `int ReleaseYear` / `int ReleaseMonth`: In-game calendar coordinates of the release.
  - `bool IsPlayerGame`: True if developed or published by the player's studio.
* **Intended Publishers:** Future Harmony release interceptor (`game.Release()`).
* **Intended Subscribers:**
  - `StorefrontManager`: Registers title for digital distribution, applies platform cut contracts.
  - `StockMarketManager`: Updates studio product catalog value and market sentiment.

#### 2. `GameSalesRecordedEvent`
* **Real-World / Gameplay Fact:** Periodic sales calculations have been finalized for a game in retail/digital circulation.
* **Payload Fields:**
  - `int GameId`: ID of the target title.
  - `long UnitsSold`: Units sold during this reporting cycle.
  - `long GrossRevenue`: Total consumer expenditure at retail price before platform cuts.
  - `long NetRevenue`: Actual revenue received by the publisher/studio after platform fee deductions.
  - `int WeekNumber`: Week index since release or calendar week.
  - `int Year` / `int Month`: In-game reporting date.
  - `int PlatformId`: Target hardware identifier (-1 for aggregate).
* **Intended Publishers:** Future sales calculation interceptor (`mainScript.UpdateTasks` / weekly sales tick).
* **Intended Subscribers:**
  - `StorefrontManager`: Computes storefront cut percentage and userbase expansion.
  - `StockMarketManager`: Feeds quarterly financial statements and company valuation models.

### Subsystem-Specific Events Notice
Subsystem-specific events (e.g., storefront creation, stock ticker fluctuations, AI research breakthroughs, patent royalties) will be designed and implemented during their respective development phases (Phases 3, 4, and 5) after inspecting the underlying game integration points.

---

## 7. Persistence Engine (`Core/Persistence/`)

### Role & Architectural Purpose
The Persistence Engine provides isolated, versioned JSON sidecar storage for all modular systems without modifying, hooking, or risking the integrity of original Mad Games Tycoon 2 save files (`.sav`).

### Sidecar Naming & Slot Association Strategy
- **Vanilla Save Format:** MGT2 utilizes Easy Save 3 (`ES3Writer` / `ES3Reader`) storing files in `Application.persistentDataPath` (`%USERPROFILE%\AppData\LocalLow\Eggcode Games\Mad Games Tycoon 2\`).
- **Slot Identification:**
  - Single-Player: `savegame{i}.sav` (e.g., `savegame0.sav` for Autosave, `savegame1.sav` .. `savegameN.sav` for manual saves).
  - Multiplayer: `mp{i}.sav` (e.g., `mp0.sav` for Autosave, `mp1.sav` .. `mpN.sav` for manual saves).
- **Sidecar Naming:** `<SaveName>.overhaul.json` residing alongside the vanilla save in the exact same directory (e.g. `savegame1.overhaul.json`, `mp0.overhaul.json`).
- **Path Sanitization:** `SaveIdentity` strips directory traversal markers (`..`, `/`, `\`) and non-alphanumeric characters from prefixes to ensure strict sandbox isolation.

### JSON Envelope Schema
```json
{
  "schemaVersion": 1,
  "modVersion": "1.0.0",
  "saveName": "savegame1",
  "slotIndex": 1,
  "createdAtUtc": "2026-11-03T12:00:00.0000000Z",
  "lastUpdatedAtUtc": "2026-11-03T12:30:00.0000000Z",
  "systems": {
    "Storefront": {
      "Userbase": 450000,
      "PlatformCut": 0.18
    },
    "StockMarket": {
      "PortfolioValue": 12500000
    }
  }
}
```

### System Data Contract (`IModSaveData`)
Subsystems implement `IModSaveData` to persist state independently:
- `SaveKey`: Unique stable identifier (e.g., "Storefront", "StockMarket").
- `JToken SaveData()`: Serializes runtime state to a JSON token.
- `void LoadData(JToken data)`: Rehydrates state, handling missing or null tokens gracefully.
- `void ResetState()`: Resets system to clean defaults when starting a new game or transitioning between slots.

### Atomic Write & Recovery Strategy
1. **Atomic Write Pipeline:**
   - Serialize envelope to JSON using `Newtonsoft.Json`.
   - Write to `<SaveName>.overhaul.json.tmp`.
   - Flush stream buffers (`Flush(true)`) to ensure physical disk write.
   - If destination sidecar already exists, copy to `<SaveName>.overhaul.json.bak` as a valid backup.
   - Atomically replace or move `.tmp` to final `.overhaul.json` (`File.Replace` / `File.Move`).
   - Clean up temporary files on completion or failure.
2. **Defensive Backup & Recovery:**
   - Detects malformed/corrupted JSON on load.
   - If main sidecar is corrupted, attempts automated recovery from `.bak`.
   - If both main and backup are corrupted, preserves files without deleting (no silent data loss) and reports `CorruptedNoBackup`.
   - Unmodded vanilla saves (missing sidecar) are handled safely with `SidecarNotFound`, resetting systems to clean default state without errors.

### Lifecycle Integration Sequence
1. **New Game (`OnNewGame`):** Clears `ActiveIdentity`, invokes `ResetState()` on all persistent systems, then dispatches `IModSystem.OnNewGame()`.
2. **Save Load (`LoadSaveGame`):** Clears previous slot state, loads and parses sidecar envelope, rehydrates systems via `LoadData()`, sets `ActiveIdentity`, and dispatches `IModSystem.OnSaveLoaded()`.
3. **Save Game (`SaveGame`):** Dispatches `IModSystem.OnSave()` to allow systems to flush in-memory transactions, collects tokens via `SaveData()`, and executes atomic disk write.
4. **Shutdown (`Shutdown`):** Teardown in reverse priority order, flushes EventBus, and clears active save context (`ClearActiveContext()`).

---

## 8. Development Milestones & Phasing

- [x] **Phase 1: Foundation Setup**
  - Project configuration (`.csproj`, BepInEx 5, Harmony references, assembly isolation).
  - Diagnostics patch validating hook communication with `GUI_Main` and `mainScript`.
- [x] **Phase 2: Core Architecture & Manager Scaffold**
  - [x] **Step 1: Core Contracts & System Registry (`IModSystem`, `ModManager`, deterministic priority dispatcher)**
  - [x] **Step 2: EventBus Infrastructure (Lightweight, strongly-typed synchronous pub/sub channel)**
  - [x] **Step 3: Mod Events Definitions (Foundational factual events: GameReleasedEvent, GameSalesRecordedEvent)**
  - [x] **Step 4: Persistence Engine (Safe sidecar JSON storage)**
  - [x] **Step 5: Game Lifecycle Interceptors (Connecting time ticks and save/load Harmony hooks)**
- [x] **Phase 3: Digital Storefronts System**
  - Data models, era-based digital market share, store creation, sales intercepts.
- [x] **Phase 4: Stock Market Engine**
  - Valuation formulas, stock portfolio, trading mechanics, quarterly financials.
- [X] **Phase 5: AI Research Departments**
  - [x] **Steps 5A–5E: Department construction, identity, researcher routing, UI selection, and per-node progress implementation.**
  - [x] Comprehensive in-game and integration verification.
- [ ] **Phase 6: UI Polish & Production Readiness**
  - Custom Unity Canvas views, modern UI skins matching MGT2 aesthetic, balanced tuning.
