# MGT2 Overhaul Mod — تقرير الاستعادة الشامل وتدقيق البنية المعمارية

## معلومات نطاق التدقيق

- **نوع المهمة:** read-only investigation وdocumentation.
- **المصدر الأساسي:** ملفات C# الفعلية في المستودع، ملفات المشروع، الاختبارات، الوثائق، وأخطر الكودات الموجودة في الوقت الحالي.
- **لم يتم تعديل أي ملف مصدر أو ملف مشروع.**
- **لم يتم تعديل بيانات الحفظ أو تشغيل اللعبة.**
- تم تنفيذ `dotnet build` وإدخال TestRunner الموجود فقط، كما هو موضح في قسم Build والتحقق.
- المشروع لا يحتوي على مستودع Git؛ لذلك تعذر التحقق من git history أو الفروع أو commits. تاريخ التطوير أعيد بناؤه من الوثائق وتقارير H6/Phase والسياق الموجود في أسماء الملفات وكود التنفيذ.

---

## 1. Executive Summary

مشروع `MGT2 Overhaul Mod` هو mod معماري واسع لـ **Mad Games Tycoon 2** مبني على:

- BepInEx 5
- Harmony
- Unity
- C# / .NET Framework 4.7.2
- Newtonsoft.Json

الهدف ليس مجرد تعديل واجهة أو قيمة ثابتة؛ بل إضافة أنظمة محاكاة مخصصة:

- Digital Storefronts
- Stock Market
- AI Research Departments وAI Research progress
- AI Models وtraining/evaluation/released versions
- AI Studio assignment/pinning
- Sidecar JSON persistence منفصل عن vanilla save
- lifecycle وevent infrastructure

الحالة العامة: المشروع **متقدم تقنيًا وأكثر نضجًا في النواة والاختبارات من المتوسط لمود تجريبي**، لكنه لا يزال مشروعًا قيد التطوير وليس نظامًا إنتاجيًا مكتملًا.

أقوى إنجازات المشروع:

1. وجود نواة وحدات مرتبة ومُدارة بـ `ModManager` و`IModSystem`.
2. وجود `EventBus` مزامن، قوي نسبيًا ضد subscriber mutation/concurrency.
3. وجود sidecar persistence مع backup وatomic replacement وأسماء save slots.
4. تنفيذ AI Research متكامل نسبياً من الهوية، والتوزيع على الغرف، والاختيار، وتوليد العمل، والتقدم، والحفظ.
5. تنفيذ AI Models Phase 6 متقدم جدًا: specialization catalog، training projects، contributions، weekly consumption ledger، evaluation، immutable released versions، task routing، وAI Studio exact-version assignment.
6. تنفيذ Stock Market وStorefront بنماذج نطاقية واختبارات كثيرة.

أضعف أجزاء المشروع:

1. الحزام الخارجي لتشغيل الاختبارات يعتمد على مسار Steam صلب غير موجود في البيئة الحالية.
2. عدم وجود AI technology capability runtime حقيقي.
3. عدم اكتمال v8/settlement/replay/immutable technology snapshots.
4. الاعتماد على بعض integration adapters التي تقوم بـ reflection/fallback، وبعضها لا يثبت نجاح vanilla mutation بوضوح.
5. غياب AI Studio UI وقدرة التنفيذ أو artifact reporting فعليًا.
6. فيضة من الوثائق والـphase reports لم تشفّر كلها في الكود؛ لا ينبغي اعتبار كل report دليل تنفيذ.

النتيجة النهائية: المشروع قابل للإنتقال من مرحلة prototype إلى development منظم، بشرط أن يكون أول عمل هو إغلاق وفجوات الـpersistence/v8 والـjoint weekly transaction أو تثبيت نطاق المنتج المتاح حاليًا قبل إضافة أي capability جديدة.

---

## 2. Project Vision and Design Philosophy

تصور المشروع هو بناء محاكاة overhaul عميقة لـ MGT2 بدل تعديل واحد أو مصنع من القيم:

- فصل الأنظمة عن vanilla save.
- السماح لكل نظام بالعمل كنواة مستقلة مع lifecycle موحد.
- عدم الكتابة مباشرة إلى vanilla save format.
- استخدام Harmony كمستشعر رفيع، لا كمكان لتنفيذ business rules.
- استخدام stable IDs وJSON للبيانات الدائمة.
- جعل الاختبارات مركزية وغير مرتبطة بتشغيل اللعبة قدر الإمكان.
- الحفاظ على deterministic behavior قدر الإمكان للـsave/replay.

الفلسفة ليست “أحكم المود مباشرة على اللعبة”، بل:

```text
Harmony Patch
   -> thin adapter
   -> domain manager/service
   -> immutable/domain state
   -> sidecar persistence
```

هذه الفلسفة موجودة فعليًا في الكود، خصوصًا في AI Research وAI Models وLifecycle وSales patches.

التوجه ليس machine learning حقيقيًا حاليًا؛ الجزء الأكبر هو:

- simulated rules
- typed state machines
- deterministic scoring
- work accumulation
- training progression
- evaluation metrics
- shop/market economy models

لا يوجد، في الكود الذي تم فحصه، inference engine حقيقي أو training model حقيقي أو neural network. مصطلح AI يُستخدم أحيانًا كاسم للأنظمة المحاكاة، وليس كأسلوب تقني تعلم آلي فعلي.

---

## 3. Technology Stack

| التقنية | الدور الفعلي |
|---|---|
| C# .NET Framework 4.7.2 | اللغة الأساسية وruntime target |
| Unity 2022.3 | runtime engine integration وUnity UI |
| BepInEx 5 | plugin loading/config/logging |
| Harmony/HarmonyX | runtime patching والتقاط vanilla methods |
| Newtonsoft.Json | serialization وJObject/JToken persistence |
| UnityEngine.UI | custom AI Research UI |
| Assembly-CSharp reference | أنواع اللعبة الداخلية |
| xUnit-like custom TestRunner | test harness مخصص Console |
| `.csproj` SDK-style | build للمود وTestRunner وdiagnostic probe |

المشروع يحتوي DLLs وgame files داخل مجلد `Mad Games Tycoon 2`، لكن هذا ليس دليلًا أن كل ملفات DLL مطلوبة للإنتاج؛ المشروع يشير إلى بعض التجميعات من مسار Steam في بعض csproj.

---

## 4. Repository Structure

### 4.1 الدليل الأساسي

- `Plugin.cs`: نقطة دخول BepInEx وتجميع runtime composition.
- `Mgt2Mod.csproj`: مشروع المود الرئيسي.
- `ARCHITECTURE.md`: وثيقة معمارية قديمة نسبياً وفيها بعض Roadmap claims.
- `PHASE6A_AI_MODEL_ARCHITECTURE.md`: تصميم Phase 6A.
- `PHASE-7D-*`: سلاسل تصميم وتدقيق H6/technology.
- `run_tests.ps1`: loader تشغيلي للاختبارات؛ يعتمد على Steam assembly paths.
- `RoomDiagnosticProbe/`: مشروع تشخيصي مساعد.

### 4.2 Core

- `Core/ModManager.cs`: central lifecycle registry.
- `Core/IModSystem.cs`: lifecycle contract.
- `Core/Events/EventBus.cs`: synchronous typed event bus.
- `Core/Events/ModEvents.cs`: domain events للـreleases/sales.
- `Core/Lifecycle/GameLifecycleCoordinator.cs`: lifecycle state machine.
- `Core/Persistence/SaveManager.cs`: sidecar envelope/writes/loads.
- `Core/Persistence/SaveIdentity.cs`: save slot identity and sidecar path.
- `Core/Persistence/IModSaveData.cs`: per-system persistence contract.
- `Core/Persistence/ISaveLoadLifecycleParticipant.cs`: pre/post save-load hooks.

### 4.3 Systems

- `Systems/Storefront/`: Digital storefront business systems.
- `Systems/StockMarket/`: listings، trading، valuations، dividends، acquisitions، NPC portfolios.
- `Systems/AIResearch/`: catalogs، progress، departments، work routing، UI.
- `Systems/AIModels/`: specialization catalog، training، technology state، AI Studio، evaluation، versions، persistence.

### 4.4 Patches

- `Patches/Lifecycle/`: new game، save/load، session end، time progression.
- `Patches/AIResearch/`: room identity، employee work، UI، room lifecycle.
- `Patches/Sales/`: release/sales observations.
- `Patches/DiagnosticsPatch.cs`: hook verification.

### 4.5 Tests

يوجد 34 ملف C# اختباري تقريبًا، منها:

- ModManager/EventBus/persistence/lifecycle.
- Storefront domain and integration.
- Stock market valuation/trading/IPO/dividend/acquisition.
- AI Research/department/work/UI.
- AI Models/domain/technology/training/task/studio.
- AI Studio persistence/runtime.

### 4.6 docs

ملفات التقرير الأكبر تغطي مراحل H6 وPhase 7D وH6-D1/D2، وتدرج implementation findings واختبارات واعتراضات معمارية.

---

## 5. Core Architecture

### 5.1 Plugin initialization

`Plugin.Awake()` هو composition root الرئيسي:

```mermaid
flowchart TD
    A[Plugin.Awake] --> B[Create ModManager]
    B --> C[Create CampaignIdentityManager]
    C --> D[Register core systems]
    D --> E[Create AI Research catalog/managers]
    E --> F[Create AI Model catalog/prerequisite provider]
    F --> G[Create AI Model manager/training/evaluation]
    G --> H[Register systems]
    H --> I[ModManager.Initialize]
    I --> J[Create GameLifecycleCoordinator]
    J --> K[Create PlayerCompanyContext]
    K --> L[Create AI Studio runtime composition]
    L --> M[Create AI Research UI]
    M --> N[Harmony.PatchAll]
    N --> O[Validate AI work patch installation]
```

`ModManager`:

- يسجل الأنظمة وفق `Priority`.
- يستدعي `Initialize()` ascending.
- يوزع lifecycle callbacks.
- يوقف الأنظمة reverse priority.
- يفصل exceptions داخل initialization وdispatch.

النقاط الرئيسية:

- لا يمكن تسجيل نظام بعد `Initialize()`.
- duplicate IDs وinstances مرفوضة.
- `IModSaveData` يُسجل تلقائيًا في `SaveManager`.
- فشل initialization لن يتلقى النظام lifecycle لاحقًا.

### 5.2 IModSystem

يعرف:

- `Id`
- `Name`
- `Priority`
- initialization
- new game
- save load
- day/week
- month
- save
- shutdown

هذا العقد مطبق فعليًا على Storefront، StockMarket، AI Research، AI Models، Work processors، Department managers.

### 5.3 EventBus

`EventBus` عبارة عن:

- synchronous
- strongly typed
- subscriber snapshot
- thread-safe subscription storage
- `SubscriptionToken` قابل لـdispose مرة واحدة

التحديثات المتزامنة لـsubscription لا تُعدّل snapshot النشطة. Subscriber exceptions تُستوعب وتسجل ولا توقف الباقي.

الأحداث الفعلية التي تم العثور عليها:

- `GameReleasedEvent`
- `GameSalesRecordedEvent`
- `DigitalSalesRecordedEvent`
- AI Research started/progress/availability/completed
- AI employee work session started/ended/contribution

### 5.4 Lifecycle

الـHarmony patches تتحكم في انتقالات `SessionState`:

```text
Uninitialized
  -> MainMenu
  -> InGame (new game or save load)
  -> Saving
  -> InGame
  -> EndingSession
  -> MainMenu
  -> ShuttingDown
```

معالجة الوقت تعتمد على:

- postfix لـ`mainScript.WochenUpdates`
- postfix لـ`mainScript.MonatlicheUpdates`

النظام يستقبل الأرقام بعد اكتمال Vanilla weekly/monthly logic، ويمنع duplicate tuples داخل `GameLifecycleCoordinator`.

---

## 6. Architecture Diagrams

### 6.1 High-level architecture

```mermaid
flowchart LR
    Game[Mad Games Tycoon 2 Runtime] --> Harmony[Harmony Patches]
    Harmony --> Lifecycle[GameLifecycleCoordinator]
    Harmony --> Sales[Sales/Release Observers]
    Harmony --> Work[AI Research Work Patches]

    Plugin[Plugin Composition Root] --> ModManager
    ModManager --> EventBus
    ModManager --> SaveManager

    ModManager --> Storefront
    ModManager --> StockMarket
    ModManager --> AIResearch
    ModManager --> AIModels

    Sales --> EventBus
    EventBus --> Storefront
    EventBus --> AIResearch

    Work --> AIResearchWorkService
    AIResearchWorkService --> AIResearchProgressProcessor
    AIResearchProgressProcessor --> AIResearchManager

    AIResearch --> AIModelPrerequisites
    AIModelPrerequisites --> AIModelManager
    AIModelManager --> AIStudio
```

### 6.2 Plugin initialization

```mermaid
sequenceDiagram
    participant Bep as BepInEx
    participant P as Plugin
    participant MM as ModManager
    participant Sys as Registered Systems
    participant H as Harmony

    Bep->>P: Awake
    P->>MM: New ModManager
    P->>MM: Register CampaignIdentity
    P->>MM: Register Storefront/StockMarket
    P->>MM: Create/attach AI Research systems
    P->>MM: Create/attach AI Model systems
    P->>MM: Register systems
    P->>MM: Initialize
    MM->>Sys: Initialize ordered by Priority
    P->>P: Create Lifecycle/PlayerContext/AI Studio/UI
    P->>H: PatchAll
    P->>H: Validate patch installation
```

### 6.3 System communication

```mermaid
flowchart TD
    HR[Harmony Sales Patches] --> EB[EventBus]
    EB --> SF[StorefrontManager]
    EB --> SM[StockMarketManager]

    HW[Employee WORK_Forschung] --> WR[AIResearchWorkService]
    WR --> PP[AIResearchProgressProcessor]
    PP --> RM[AIResearchManager]

    RM --> Prereq[AI Research Prerequisite Adapter]
    Prereq --> AM[AIModelManager]
    AM --> Training[Training Progression]
    AM --> Eval[Evaluation Service]
    AM --> Studio[AI Studio Assignment Manager]
```

### 6.4 Save/load data flow

```mermaid
sequenceDiagram
    participant Vanilla as Vanilla Savegame
    participant Patch as Save/Load Patch
    participant Life as Lifecycle Coordinator
    participant MM as ModManager
    participant SM as SaveManager
    participant Sys as IModSaveData Systems

    Vanilla->>Patch: Load/Save completes
    Patch->>Life: OnSaveLoaded/OnGameSaved

    alt Load
        Life->>MM: LoadSaveGame(identity)
        MM->>SM: LoadSave
        SM->>Sys: BeforeSaveLoad
        SM->>Sys: ResetState
        SM->>SM: Read envelope + backup
        SM->>Sys: LoadData
        MM->>Sys: OnSaveLoaded
    else Save
        Life->>MM: SaveGame(identity)
        MM->>Sys: OnSave
        MM->>SM: SaveCurrent
        SM->>Sys: SaveData
        SM->>SM: Write temp, backup, replace
    end
```

### 6.5 AI integration architecture

```mermaid
flowchart TD
    Skills[Employee skill fields] --> WorkRouter[Training/Task Work Router]
    Dept[AI Research Department] --> WorkRouter
    WorkRouter --> RouterStatus[Route validation]
    RouterStatus --> Contributions[Typed task/training contributions]
    Contributions --> AM[AIModelManager]
    AM --> Ledger[Phase 6 consumption ledger]
    AM --> Projects[Training projects]
    AM --> Tech[Technology project state]
    AM --> Eval[Evaluation service]
    Eval --> Versions[Released AIModelVersion]
    Versions --> Studio[AI Studio exact VersionId assignment]

    Research[AIResearchManager] --> Prereq[Prerequisite adapter]
    Prereq --> AM
```

---

## 7. Gameplay Systems

### 7.1 Digital Storefronts

**المهمة:** محاكاة منصات توزيع رقمية، مجموعات storefront، subsidiaries، server infrastructure، hosting contracts، distribution contracts، commission settlement، userbase growth.

**الصفوف الرئيسة:**

- `StorefrontManager`
- `StorefrontSaveData`
- `Storefront`, `StorefrontGroup`, `ServerInfrastructure`, `ServerInstance`
- `HostingContract`, `DistributionContract`
- `VanillaFinancialService`
- `VanillaProgressionService`

**الحالة:** Implemented but partially game-verified.

`StorefrontManager` يعمل كdomain manager و`IModSaveData`:

- ثبتت عمليات الإنشاء والتحقق والrollback integrity.
- يدعم player/NPC store fronts.
- يدعم monthly settlements and pending fees/incomes.
- يشترك في `GameReleasedEvent` و`DigitalSalesRecordedEvent`.
- يملك daily/monthly lifecycle hooks.

**حدود:**

- بعض الـprogression وfinancial adapters تعتمد reflection.
- لا يوجد UI مطابق في المستودع لنظام Storefront.
- وجود I/Manager APIs لا يثبت أن التكامل في vanilla يعمل في-game.

### 7.2 Stock Market

**المهمة:** تسجيل الشركات، share allocation، ownership tiers، trading، IPO، dividends، acquisitions، NPC investors، valuations.

**الصفوف الرئيسة:**

- `StockMarketManager`
- `StockMarketSaveData`
- `FundamentalValuationService`
- `VanillaCompanyDataProvider`
- `VanillaStockFinancialService`
- trading/IPO/dividend/acquisition service types

**الحالة:** Implemented and extensively unit-tested; in-game integration partially verified only by source/tests.

يدعم:

- first/founder share allocation
- float and treasury concepts
- investor portfolios
- valuation
- takeover checks
- 100% acquisition ledger
- synchronization to vanilla publisher ownership
- daily/monthly hooks

**حدود:**

- `VanillaStockFinancialService` يحتوي `void Pay/Earn` وfallback silent في بعض الحالات.
- `VanillaCompanyDataProvider` يستخدم fallback قيم افتراضية عند غياب API؛ لذلك لا توجد guarantee أن القيمة واردة من vanilla في runtime.
- takeover synchronization يجمع ledger mutation مع external reflective calls؛ لا يوجد native transactional guarantee مع vanilla.

### 7.3 AI Research

**المهمة:** إنشاء AI Research Departments داخل Research Room type 2، اختيار node لكل department، تجميع work، وإتمام research nodes عبر prerequisites/work/duration.

**الحالة:** Complete and verified at domain/test level; live in-game behavior partially dependent on Harmony patch installation.

المكونات الرئيسة:

- `AIResearchCatalog`
- `AIResearchManager`
- `AIResearchDepartmentManager`
- `AIResearchDepartmentSelectionManager`
- `AIResearchWorkService`
- `AIResearchProgressProcessor`
- `AIResearchUIService`

تشمل الآلية:

- stable research node IDs
- prerequisite graph
- per-node progress
- minimum duration
- vanilla unlock/adaptation
- department room identity
- employee work routing
- replay protection
- custom UI
- sidecar persistence

#### مشكلة الباحث الذي لا يعمل

المشروع يحتوي معالجة مباشرة للمشكلة المذكورة تاريخيًا:

- يتم منع vanilla `UpdateWork` من تخطي AI department إلى vanilla task prerequisites.
- يتم استخدام direct AI work route عبر `WORK_Forschung`.
- يتم revalidate الموظف والغرفة والـworkstation و`iDoWork`.
- يتم رفض work إذا كانت الهوية أو patches أو processor غير جاهزة.
- لا يتم تمرير work إلى node آخر بعد تغيير الاختيار.

لكن المشكلة لا تزال قابلـة للظهور في runtime إذا:

1. الـtranspiler لم ينزل بنجاح.
2. أحد patch targets غير موجود.
3. يوجد foreign transpiler لـ`UpdateWork`.
4. الموظف ليس assigned للغرفة المسجلة.
5. لا توجد workstation أو scheduler لا يسمح بالعمل.
6. الـprocessor غير متاح.

في الكود، الآلية fail closed. لذلك عدم تقدم بحث لا يعني necessarily bug في حساب progress؛ قد يعني أن pipeline المباشر غير مُثبت أو أن employee eligibility غير متحقق.

الحالة الدقيقة:

- Domain tests: كثير من سيناريوهات employee/departments/work pass.
- Harmony patch installation: يعتمد على live assembly and IL transpiler verification.
- لا يوجد in-game verification في هذا التدقيق.

### 7.4 AI Models

**الحالة:** Implemented in domain and tested; production capability activation incomplete.

الأنظمة المكتوبة:

- 5 specialization IDs: Graphics، Programming، Audio، Animation، Game Intelligence.
- training projects initial/improvement.
- released immutable version history.
- deterministic weekly training.
- cumulative Phase 6 consumption ledger.
- task-bound/contribution settlement types.
- technology catalog/state/objective/evidence contracts.
- AI Studio exact-version assignment.
- v7 persistence and hardening.

لا يوجد بعد:

- complete production technology catalog in Plugin composition.
- production progression policy registry.
- v8 evidence commit/disposition replay facts.
- immutable snapshot field in `AIModelVersion`.
- joint atomic Phase 6 + technology weekly transaction.
- AI Studio capability execution.

الإصدار الأول approved في reports اللاحقة يدعم فقط Graphics/Programming/Audio، مع تأجيل Animation وGame Intelligence.

### 7.5 AI Studio

**الحالة:** Implemented as assignment/eligibility only.

يقوم بـ:

- binding vanilla in-development project
- exact model/version assignment
- workflow category mapping
- campaign/company ownership validation
- pinned version preservation
- save/load/restoration

لا يقوم بـ:

- texture/code/audio generation
- static/audio/image analysis
- producing playable artifacts
- reporting capability result
- executing model-specific capability

لذلك أي technology لا يمتلك runtime service حقيقيًا يجب اعتباره غير موجود رغم وجود `CapabilityId` أو state contracts.

---

## 8. AI Architecture

### 8.1 ما هو موجود فعليًا

- Catalog-based model specialization
- Typed evaluation
- Weighted employee skill contribution
- Training work consumption
- Capacity allocation
- Project lifecycle
- Technology state/evidence domain contracts
- AI Studio assignment validation
- immutable released version objects

### 8.2 ما لا يوجد

- machine learning model
- neural network runtime
- utility-based agent architecture
- behavior tree
- finite-state NPC AI
- pathfinding/employee decision AI جديد
- competitor AI مخصص
- real AI Studio generation

السكانة والموظفين في vanilla يستخدمون vanilla logic؛ المود لا يعيد بناء employee AI. بل يركب routing وwork contribution على `characterScript.UpdateWork` و`WORK_Forschung`.

### 8.3 تعريفات AI حسب النوع

| النوع | الواقع |
|---|---|
| Rule-based AI | AI Research prerequisites, task routing, validation |
| Simulated training | weighted skill totals and cumulative work |
| Deterministic evaluator | pass/fail criteria and immutable evaluation |
| Competitor AI | Storefront and StockMarket NPC models، وليست learning AI |
| Machine learning | غير موجود |
| Utility AI | غير موجود في وظائف المود المفحوصة |
| Behavior Tree/FSM | فقط explicit project/task state machines، ليس agent behavior |

---

## 9. Persistence Architecture

### 9.1 Sidecar location

المكان الافتراضي:

`Application.persistentDataPath`

مع fallback لـ:

`Environment.SpecialFolder.LocalApplicationData/Mad Games Tycoon 2/Saves`

اسم sidecar:

`savegame{slot}.overhaul.json` أو `mp{slot}.overhaul.json`

كل save identity يحتوي:

- slot
- prefix
- save name
- directory
- multiplayer flag

### 9.2 Root envelope

الـenvelope الحالي يحتوي:

- `schemaVersion`
- `modVersion`
- `saveName`
- `slotIndex`
- `createdAtUtc`
- `lastUpdatedAtUtc`
- `systems` dictionary

`SaveDataEnvelope.CurrentSchemaVersion = 1`.

### 9.3 Save keys

تم العثور على مفاتيح رئيسية منها:

- `Storefront`
- `StockMarket`
- `AIResearch`
- `AIResearchDepartments`
- `AIResearchDepartmentSelections`
- `AIModels` عبر `CampaignIdentityManager`

### 9.4 Save flow

عند Save:

1. dispatch `OnSave`.
2. كل persistent system يعيد `JToken`.
3. Envelope يبنى ويحتفظ بـcreated timestamp من موجود قديم.
4. يكتب temp file.
5. ينقل الملف القديم إلى `.bak`.
6. يستبدل main sidecar atomically عبر `File.Replace` أو fallback copy.

عند Load:

1. `BeforeSaveLoad`.
2. reset كل persistent systems.
3. قراءة main؛ عند الفشل محاولة backup.
4. dispatch `LoadData`.
5. dispatch `OnSaveLoaded`.

### 9.5 AIModels persistence

`AIModels` ملك لـ`CampaignIdentityManager` وليس SaveManager نفسه.

الإصدار الداخلي الحالي: v7.

v7 يدعم:

- models/projects/evaluations/versions
- training contributions/consumption ledger
- typed task identities/contributions
- technology projects/objectives/evidence/progression
- AI Studio state
- campaign/company identity

لا يدعم:

- technology commit/disposition ledger v8
- durable replay operation facts
- immutable released technology snapshots
- catalog/policy compatibility fingerprint
- room-owned unassigned work

H6-D2 hardening ينفذ staged capture/restore وretains rejected payload في كثير من السيناريوهات. لكن SaveManager العالمي لا يضمن global cross-SaveKey atomicity؛ قد يكتب بعض SaveKeys ويتجاهل فشل AIModels capture.

### 9.6 مخاطر الاستعادة

- Corrupted main sidecar: backup fallback.
- Unsupported schema: failure explicit.
- Missing sidecar: reset and default state.
- Malformed system payload: system catches and logs.
- AIModels candidate rejection: H6-D2 يحاول الحفاظ على pre-load active state.
- Save while crash: قد توجد vanilla .sav محدثة مع sidecar قديم لأن sidecar يُكتب postfix.
- Concurrent mutation during SaveManager capture: بقيت limitations موثقة في H6-D2.

---

## 10. Development Timeline

لا توجد Git history. الجدول التالي مبني على ملفات reports والكود، لا على claims غير مثبتة.

| المرحلة/المجموعة | Objective | الحالة | Evidence |
|---|---|---:|---|
| Phase 1 Core | plugin, lifecycle, Harmony diagnostics | Complete and verified | `Plugin`, patches, lifecycle tests |
| Phase 2 Architecture | ModManager, IModSystem, EventBus, persistence | Complete | core classes/tests |
| Phase 3 Storefront | storefront, digital sales, economy | Implemented, domain-tested | Storefront classes/tests |
| Phase 4 Stock Market | valuation/trading/IPO/dividend/acquisition | Implemented, extensively tested | StockMarket classes/tests |
| Phase 5 AI Research | departments, node progress, employee work, UI | Implemented, partially in-game-verified | AIResearch classes, 100+ tests |
| Phase 6A AI model architecture | catalogs/models/projects/evaluation | Implemented and tested | AIModels domain/tests |
| Phase 6B/C | task routing, training contributions, weekly progression | Implemented and tested | v7/domain/test suites |
| H6-D1 | AIModels v7 persistence | Reported implemented | v7 classes/tests |
| H6-D2 | persistence hardening | Implemented and tested | H6-D2 report/tests |
| Technology catalog design | typed catalog and capability definitions | Design exists; no production registration | A9/A10 reports |
| H6-C2-A6–A8 | joint weekly/audit/evidence design | Read-only design | reports exist |
| H6-C2-A9 | implementation specification | Read-only design | report exists |
| H6-C2-A10 | capability feasibility | Read-only audit; NOT READY | report exists |
| v8/joint atomic technology processing | missing | Planned/not implemented | v7 and reports |

### آخر عمل فعلي

العمل الأخير المؤكد من الـreports هو H6-D2 Persistence Hardening وH6-C2-A9/A10 documentation. الكود يظهر v7، لا v8، ولا production technology registry.

لا يمكن تحديد آخر commit بشكل مؤكد لأن المشروع ليس git repository. لا يمكن تحديد “آخر ملف عدّل” كدليل git، رغم أن آخر reports تشير إلى A10 وA9.

---

## 11. Current Implementation Status

| Component | Status | Evidence | Missing Work |
|---|---|---|---|
| BepInEx entrypoint | Complete and verified | `Plugin.cs` | in-game deployment verification |
| ModManager lifecycle | Complete and verified | core class/tests | no transactional registration beyond init |
| EventBus | Complete and verified | core class/tests | background/thread dispatch not needed |
| SaveManager sidecar | Complete and verified | persistence tests | cross-key atomicity |
| Lifecycle patches | Implemented but unverified | Harmony patch classes/tests | live in-game callbacks |
| Storefront domain | Implemented but unverified | large test suite | UI/in-game integration |
| StockMarket domain | Implemented but unverified | large test suite | live vanilla financial/acquisition verification |
| AI Research catalog/progression | Complete and verified in tests | AIResearch tests | live Harmony/in-game |
| AI Research departments | Complete and verified in tests | department tests | live room construction/move/copy |
| AI Research work routing | Implemented but unverified | work tests/patches | live employee scheduler/vanilla IL |
| AI Research UI | Implemented but unverified | UI + router/patch | live Unity UI and menu behavior |
| AI Models core/catalog | Complete and verified | AI model tests | balance/calibration |
| AI Models training | Implemented but unverified | 60/54 test suites | live employee work integration |
| AI Models weekly processing | Implemented and tested | progression tests | joint technology transaction |
| Technology catalog contracts | Partially implemented | technology classes/tests | production registration |
| Production technology policies | Scaffold only | policy interface/registry | production implementations and thresholds |
| AI Studio assignments | Complete and verified in tests | 26/24 tests | capability execution/UI |
| AI Studio capability runtime | Planned | none | all |
| Persistence v7 | Complete and tested | v7 test suites | v8 |
| H6-D2 hardening | Complete and tested | report/tests | global SaveManager cross-key atomicity |
| v8 technology accounting | Planned | reports only | implementation |
| Runtime capabilities | Scaffold/none | capability IDs only | real services |
| Git history | Unknown | no `.git` | unavailable |
| In-game runtime verification | Unknown | no game launch | campaign/save/UI/scenarios |

---

## 12. Known Issues and Bugs

### 12.1 حدث الباحث الذي يتوقف عن العمل

**Status: mitigated by source, not confirmed fixed in-game.**

- `WORK_Forschung` يجب أن يمر عبر identity، assignment، workstation، وprocessor.
- إذا فشل أي شرط يتم suppress العمل.
- الـtranspiler قد يفشل إذا تغيّر IL أو توجد foreign patch.
- لا يوجد runtime verification حقيقي.

### 12.2 TestRunner build configuration

`Tests/TestRunner.csproj` يشير إلى:

`F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2`

بينما المشروع الفعلي موجود داخل المستودع في:

`F:\Games-Mood\MGT2_OverhaulMod\Mad Games Tycoon 2`

لذلك build TestRunner فشل عند التحقق بسبب missing references.

### 12.3 Existing test executable crash

الـTestRunner binary الموجود وصل إلى 1222 PASS و0 FAIL في تشغيل partial، ثم توقف عند `AIResearchUpdateWorkTranspilerTests` بسبب Assembly-CSharp hardcoded Steam path.

تشغيلات focused نجحت:

- AI Models: 124 pass
- AI Research before transpiler crash: pass counts, 0 fail in captured output
- AI Studio: 26 pass
- AI Studio persistence: 24 pass
- AI Studio runtime: 1 pass
- AI model management: 56 pass
- AI training progression: 60 pass
- AI task contribution: 44 pass
- AI training contribution: 54 pass

لا يمكن إعلان full suite pass حاليًا بناءً على تشغيل واحد بسبب crash البيئي.

### 12.4 Cross-SaveKey persistence

`SaveManager.SaveCurrent` يستوعب فشل SaveData لكل key ويستمر في باقي النظام. يمكن إنهاء save envelope دون AIModels أو أي key آخر.

### 12.5 Save timing

الـsidecar يُكتب بعد vanilla save postfix. Crash النافذة بين vanilla save and mod sidecar may leave sidecar behind.

### 12.6 Technology runtime

لا توجد real gameplay capability؛ يوجد فقط representation/state/catalog.

### 12.7 AI Studio legacy snapshot

`AIModelVersion` لا يحتوي technology snapshot حاليًا. لذلك لا يجوز استخدامه كمرجع technology capability حتى يتغير.

---

## 13. Technical Debt and Risks

### 13.1 أخطر المخاطر

1. **Mismatch بين docs وruntime.** الكثير من reports تعد بنقاط مستقبلية، ويجب ألا تُفسّر كإنجاز.
2. **No production technology catalog.** لا توجد technology definitions في Plugin.
3. **No v8.** settlement/replay/snapshot facts غير موجودة.
4. **Game assembly coupling.** reflection وhardcoded Steam paths قد تكسر عند تحديث اللعبة.
5. **IL transpiler fragility.** تحديث vanilla قد يخالف insertion assumptions.
6. **Cross-save atomicity gap.** sidecar system ليس transaction عبر SaveKeys.
7. **Overloaded domain manager.** `AIModelManager` يجمع domain, persistence, work budgets, weekly state, technology state, and AI task routing.
8. **Fallback silent defaults.** بعض vanilla adapters تعود إلى 0 أو fallback values بدلاً من explicit failure.
9. **Dual schema ownership.** outer envelope v1 وinner AIModels v7؛ migrations معقدة ومهمة.
10. **Testing infrastructure.** مشروع الاختبار لا يُبنى من المسار الحالي بسبب GameDir ثابت.

### 13.2 نقاط قوة في جودة الكود

- strong validation and no partial state في AIModels tests.
- immutable models/versions/contributions in many classes.
- deterministic ordering in training and technology state.
- explicit ownership and campaign/company checks.
- replay guards and idempotency concepts.
- separate system interfaces and dependency injection in many domain services.

### 13.3 Quality concerns

- broad `catch`/reflection fallbacks بدون logging في بعض Stock/Storefront adapters.
- بعض Pay methods هي void؛ لا يوجد debit success result.
- بعض comments تحتوي ادعاءات دراسات IL لا يمكن تأكيدها runtime بدون اللعبة.
- build artifacts وDLL copied files داخل المستودع كبيرة وقد تُربك source vs build outputs.
- ليس هناك git history لمقارنة التغييرات.

---

## 14. What Was Being Developed When Work Stopped

وفقًا للـreports والكود، العمل الذي توقف عنده النظام كان في مرحلة تصميم وتشخيص قدرات AI Technology، وليس implementation تقريبًا.

التسلسل الظاهر:

1. H6-D1: v7 persistence implementation.
2. H6-D2: persistence hardening.
3. H6-C2-A6–A7: joint weekly architecture/audit.
4. H6-C2-A8: evidence/progression design.
5. H6-C2-A9: implementation specification.
6. H6-C2-A10: feasibility audit.

الحالة الحالية بعد A10:

- لا production technology definitions.
- لا policies.
- لا thresholds.
- لا capability runtime.
- لا snapshots.
- لا v8.
- لا joint atomic weekly processor.

لذلك أول شيء لم يُنجز على المدى القريب ليس feature UI؛ بل **إغلاق contract and persistence prerequisites**.

---

## 15. Recommended Development Roadmap

لا تبدأ implementation على المخطط العام إلا بعد تثبيت قرارات المنتج. الخطة المنطقية هي:

### 15.1 أولًا — تثبيت AI Technology release scope

- لا تسجل أي technology من الستة الآن.
- اختر capability واحدة على الأكثر كبداية.
- يفضل Mix Analysis أو Static Analysis أو تقرير تحليل محدود فقط إذا ثبت وجود input contract.
- افصل نتائج Analysis عن تقرير UI وadvisory output.

### 15.2 ثانيًا — إصلاح TestRunner/build environment

- اجعل TestRunner csproj يستخدم references قابلة لإعادة الاستخدام أو المسار المحلي الحالي.
- أزل hardcoded Steam path من tests.
- انقل أو حقق bundle assembly resolution داخل TestRunner.
- بعدها شغّل full suite وشاهد total exact.

### 15.3 ثالثًا — technology snapshot contract

- أضف immutable snapshot إلى `AIModelVersion`.
- اعلن LegacyUnavailable للإصدارات القديمة.
- لا تستنتج capabilities من current state أو version number.

### 15.4 رابعًا — v8 persistence

- task-bound technology contributions.
- commit allocation facts.
- terminal dispositions.
- replay/operation fingerprints.
- catalog/policy compatibility fingerprints.
- migration deterministic v7→v8.
- keep Pending derived.

### 15.5 خامسًا — evidence intake

- technology task contribution processor مستقل عن Phase 6.
- لا تنقل work consumed by training.
- لا تربط legacy-unbound work إلى task.
- revalidate room/task/revision.

### 15.6 sixth — Joint weekly candidate

- واحد atomic candidate boundary لـ:
  - Phase 6 training
  - evidence allocation
  - progression
  - settlement
  - terminal disposition
  - replay identity

لا تنشئ independent weekly technology processor.

### 15.7 سابعًا — one capability vertical slice

ابدأ بـbounded capability:

- real input
- exact model version binding
- deterministic runtime service
- canonical result
- UI review
- persistence
- failure handling

لا تسجل capability definitions قبل اكتمال vertical slice.

### 15.8 أخيرًا — in-game verification

- room work
- employee assignment
- AI Studio UI
- save/load
- live vanilla project
- crash/reload/replay
- old version snapshots

---

## 16. Final Assessment

### How mature is the project?

المشروع mature جدًا كـ **architectural prototype** وdomain-driven mod، وunderstands persistence and task accounting better than a typical first-pass MGT2 mod.

ولكنه ليس mature كـ **complete gameplay production mod**، لأن:

- technology runtime غير موجود
- live game verification غير موجود
- TestRunner environment broken on current machine
- v8/joint transaction غير منفذ

### What is its strongest architectural achievement?

تركيب النواة:

- `ModManager`
- `IModSystem`
- lifecycle coordinator
- sidecar persistence
- AI Research department/work pipeline
- AI Model domain and exact-version assignment

الأقوى هو الفصل بين:

- domain state
- lifecycle adapters
- Harmony patches
- persistence
- model/released version provenance

### What is its weakest area?

- production completeness في AI Technology
- live Unity/Harmony verification
- cross-SaveKey atomic persistence
- TestRunner build environment
- external adapter reliability

### What is the biggest obstacle to continuing development?

ليس نقص الكود أو نقص الأفكار، بل فجوة contract: design reports متقدمة، لكن الكود لا يدعم production catalog/policy/v8/joint transaction/capability runtime.

البدء في تطوير AI Studio UI أو Technology definitions الآن قد ينتج UI بدون capability حقيقي، ويصطدم بـv7 وA10.

### What should be the very first task when development resumes?

**Fix the test/build environment and establish a reproducible baseline**, ثم نفّذ أول implementation slice صغيرًا: likely `AIModelVersion` immutable technology snapshots أو v8 persistence foundation—لكن only after business decisions.

الأكثر منطقيًا من حيث تنفيذ رسمي:

1. إصلاح مسارات TestRunner references.
2. تشغيل full suite مع baseline exact.
3. اعتماد H6-C2-A10: لا production technology registry.
4. تنفيذ technology snapshot + v8 foundation.
5. لا تُفعل capability قبل وجود execution service واحد وUI واحد وdeterministic result.

---

## 17. Verification record

### Static inspection

- تم فحص Plugin/core/persistence/lifecycle.
- تم فحص AI Research, AI Models, AI Studio, Stock Market, Storefront.
- تم فحص project files/tests/docs.
- لم يتم استخدام Git لأنه غير موجود.

### Build

- **Mod Release build:** succeeded, 0 warnings, 0 errors.
- **TestRunner Release build:** failed because hardcoded/missing game assemblies and missing BepInEx/Harmony/Unity/Assembly-CSharp references.

### Test execution

- Existing AI model-only suite: 124 passed.
- Existing AI model management: 56 passed.
- AI training progression: 60 passed.
- AI task contribution: 44 passed.
- AI training contribution: 54 passed.
- AI Studio: 26 passed.
- AI Studio persistence: 24 passed.
- AI Studio runtime: 1 passed.
- AI Research suite reached:
  - tests pass before `AIResearchUpdateWorkTranspilerTests`
  - then crashed due missing `F:\SteamLibrary\...\Assembly-CSharp.dll`
- Partial full suite captured: 1222 pass, 0 fail before environment crash.

هذه النتائج لا تُعد full-suite pass؛ بعض الاختبارات لم تُكمل بسبب مشكلة المسار.

### Runtime

- لم يتم تشغيل اللعبة.
- لم يتم التحقق من Harmony IL live.
- لم يتم التحقق من employee work live.
- لم يتم التحقق من save/load live.
- لا توجد claims “in-game verified” في هذا التقرير إلا ما أثبته المصدر أو التقرير السابق بوضوح.
