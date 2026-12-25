# FietsApp

Virtuele fietsapp voor een slimme trainer, gericht op klimmen. Unity (C#), Windows eerst. Solo hobbyproject van de eigenaar, gebouwd met Claude en de Unity-MCP.

- **Backlog:** `docs/backlog.md` is de bron van waarheid voor stories, sprints en de volgorde van werk (sectie 6 en 8). Elke story is ook een GitHub-issue met de titel `x.y Titel`.
- **Besluiten:** `docs/decisions.md`. Lees die voordat je een ontwerpkeuze maakt; leg nieuwe besluiten daar vast.
- **Taal:** Nederlands voor code-commentaar, commits, PR's, docs en UI-teksten. Identifiers in het Engels.

## Git-workflow

Werk altijd op een eigen branch en lever op via een pull request naar `main`:

1. Branch vanaf een actuele `main`, genoemd naar het werk: `feat/1.1-bluetooth-zoeken`, `docs/...`, `fix/...`.
2. Commit in kleine stappen; noem het story-nummer in het bericht, zoals `feat: ... (1.6)`.
3. Push de branch en open een PR met `gh pr create`. Noem in de body de stories (`Story #<issue>`) en hoe het getest is.
4. Laat het mergen aan de eigenaar. Is een story na het mergen gebouwd volgens zijn criteria, vink die dan af in `docs/backlog.md` en sluit het issue met een korte toelichting. Wat nog op de echte trainer gecontroleerd moet worden, gebeurt bij 1.8; noem dat in het commentaar.

## Bluetooth-brug (`Bridge/`)

Unity heeft op Windows geen Bluetooth LE; `Bridge/FietsBridge` (.NET 10, Windows-API) doet het Bluetooth-werk en praat JSON met Unity via `ws://localhost:8765/` (besluit in `docs/decisions.md`).

- `FietsBridge.Core`: platformloze logica (service-herkenning, apparatenregister, protocol), gedekt door `dotnet test Bridge`.
- `FietsBridge`: de Windows-kant (`BleScanner`, `BridgeServer`). Starten: `dotnet run --project Bridge/FietsBridge`.
- Het protocol staat aan twee kanten: `Bridge/FietsBridge.Core/Protocol.cs` en `FietsApp/Assets/FietsApp/Scripts/Runtime/Bluetooth/BridgeMessages.cs` (veldnamen gelijk voor `JsonUtility`). Wijzig ze samen en houd de voorbeeldberichten in beide testsets gelijk.
- Zonder fietsapparaat test je de Unity-kant met een nepbrug: een klein script dat op `localhost:8765` luistert en `connection`- en `data`-berichten stuurt. Het echte verbindingspad test je door met een willekeurig Bluetooth-apparaat te verbinden; dat moet eindigen in een nette `failed`-melding.
- Bluetooth-UUID's en berichtindelingen controleer je tegen de Bluetooth SIG assigned numbers (`bitbucket.org/bluetooth-SIG/public`: `assigned_numbers/uuids` voor UUID's, `gss/` voor de veldindeling per characteristic). Let op: de huidige GSS wijkt soms af van FTMS 1.0, dat trainers in de praktijk volgen (zie Resistance Level in `IndoorBikeData`).

## Klimmen namaken (`tools/`)

Een klim is één klimpakket (zip) in `FietsApp/Assets/FietsApp/Resources/Klimmen/<id>.klim.bytes`: `klim.json` (naam, gebied, kerncijfers, begroeiing, ondergrond, herkenningspunt, bron en licentie), de GPX (`tools/route_from_osm.py`: weg uit OpenStreetMap, hoogte uit SRTM) en het landschap (`tools/terrain_from_tiles.py`). Zet de klim in `tools/climbs.json` en draai `python tools/build_climbs.py` (fantasieklimmen: `tools/fantasy_climb.py`); alleen opnieuw inpakken na een wijziging in `climbs.json` gaat met `--packages`. Alleen de bergen aan de horizon (`horizon.bytes`) opnieuw maken gaat met `--horizons`. Het script hoogt de versie op en werkt `catalogus.json` bij; de app leest de pakketten tijdens het draaien (`FietsApp.Climbs`, `ClimbLibrary`), er zijn geen `Climb`-assets meer. Pakketten en catalogus op `main` pushen publiceert de klim voor alle geïnstalleerde apps, zonder release (story 4.16). Verander je wat de app uit een pakket leest, verhoog dan `FORMAT` in `tools/climb_package.py` én `ClimbPackage.Format`. Leg bij elke klim de bron vast in `docs/bronnen.md`, en controleer het profiel tegen de bekende cijfers van de klim met een test (zie `MontVentouxTests`). Alleen open data; Strava-segmenten alleen als eigen klim van de rijder (12.3), nooit in de catalogus of in de repo.

## Releases en updates

Elke push naar `production` maakt via `.github/workflows/release.yml` een Windows-release; de app werkt zichzelf daarmee bij (`docs/releases.md`). De pipeline duurt lang, dus werk gaat gewoon naar `main` en de eigenaar zet af en toe een release klaar met een PR van `main` naar `production`. Open die PR alleen als de eigenaar erom vraagt.

- Logica in `FietsApp.Updates` (engine-vrij, getest), lijm in `Runtime/Updates/` en `Runtime/Bluetooth/BridgeLauncher.cs`; ze draaien alleen in de Windows-speler, niet in de Editor.
- `tools/installer/FietsApp.iss` maakt `FietsApp-Setup.exe` (Inno Setup); het updatescript neemt het verwijderprogramma (`unins*`) over uit de oude map, want dat zit niet in de zip.
- `tools/updater/apply-update.ps1` verwisselt de installatie; test wijzigingen met `powershell -ExecutionPolicy Bypass -File tools/updater/test-apply-update.ps1`.
- Assetnamen (`FietsApp-Windows.zip`, `.sha256`) en de tag `v0.1.<run>` staan in de workflow én in `UpdateDecision`; wijzig ze samen.
- Netwerk in de speler via `UnityWebRequest`, niet `HttpClient`: Mono's eigen TLS faalt daar op GitHub ("TrustFailure: Chain instance is empty"), terwijl het in de Editor wel werkt.
- Lokaal proberen: bouw met `Unity.exe -batchmode -quit -projectPath FietsApp -buildTarget Win64 -buildWindows64Player <map>\FietsApp.exe` en start de speler met `-batchmode -nographics -logFile <log>`; zoek naar `[Update]`.
- Prestaties meten: start de speler met `-benchmark` (en `-benchmark-climb <assetnaam>`, standaard `AlpeDHuez`) en `--no-update`; hij rijdt vijf stukken, schrijft `[Benchmark]` met fps in het log en sluit af; met `-benchmark-shots <map>` bewaart hij ook schermbeelden uit de echte app. Voor de geïntegreerde GPU: zet in `HKCU\Software\Microsoft\DirectX\UserGpuPreferences` de waarde `GpuPreference=1;` op het pad van de exe en haal hem daarna weer weg.

## Unity-project (`FietsApp/`)

Code staat in `FietsApp/Assets/FietsApp/`, verdeeld over assembly definitions:

| Assembly | Inhoud | Regel |
|---|---|---|
| `FietsApp.Physics` | Fysicamodel | `noEngineReferences`: puur C#, testbaar zonder Unity |
| `FietsApp.Trainers` | `ITrainer` en implementaties (simulator, later FTMS en ANT+) | `noEngineReferences` |
| `FietsApp.Recording` | Ritopname en `.fit`-bestanden (`RideLog`, `FitWriter`) | `noEngineReferences` |
| `FietsApp.Training` | Rijdersprofiel, vermogenszones, FTP-test en workouts | `noEngineReferences` |
| `FietsApp.Accounts` | GitHub-account (device flow) en profiel-Gist: berichten, JSON-lezer | `noEngineReferences` |
| `FietsApp.Strava` | Strava-koppeling: OAuth-berichten, uploads, welke ritten nog moeten (`UploadQueue`) | `noEngineReferences` |
| `FietsApp.Mobile` | Telefoon en tablet: hoe groot de interface wordt (`UiScale`) | `noEngineReferences` |
| `FietsApp.Updates` | Updater: release-check, download, sha256, staging (`UpdateFlow`) | `noEngineReferences` |
| `FietsApp.Climbs` | Klimpakketten lezen (`ClimbPackage`), meegeleverd + gedownload samenvoegen (`ClimbShelf`), online catalogus (`ClimbSync`) | `noEngineReferences` |
| `FietsApp.Runtime` | MonoBehaviours: `RideController`, `Hud`, invoer, brugclient (`Bluetooth/`) | Mag Unity gebruiken |
| `FietsApp.Tests.EditMode` | NUnit-tests | |

Houd logica in de engine-vrije assemblies, zodat ze met EditMode-tests te dekken zijn; de MonoBehaviours zijn dunne lijmlagen.

- Input: alleen het nieuwe Input System (`Keyboard.current`), de oude `Input`-klasse staat uit.
- UI: uGUI met `LegacyRuntime.ttf`, opgebouwd in code; geen TextMeshPro-assets nodig.
- Na een wijziging in een `.cs`-bestand: laat Unity verversen (`AssetDatabase.Refresh`) en controleer de console op fouten voordat je verder gaat.

### Tests draaien via de Unity-MCP

Met de editor dicht kan het via de command line: `Unity.exe -batchmode -projectPath FietsApp -runTests -testPlatform EditMode -assemblyNames FietsApp.Tests.EditMode -testResults <map>\tests.xml -logFile <log>` (zonder `-quit`). Met de editor open draai je tests met `Unity_RunCommand` via `TestRunnerApi` met `runSynchronously = true`, filter op assembly `FietsApp.Tests.EditMode`, en tel geslaagd/gefaald in een `ICallbacks`-implementatie. Een PR gaat pas open als alle tests groen zijn, ook `dotnet test Bridge` als de brug geraakt is.

### Valkuilen

- Unity's AI Assistant-pakket wijzigt soms vanzelf `ProjectSettings/` (bijvoorbeeld `APP_UI_EDITOR_ONLY`, `SceneTemplateSettings.json`). Commit die niet mee met eigen werk.
- Als de Unity-editor op de achtergrond draait, loopt de Play-modus niet door (ook niet met Run In Background). Zet de editor op pauze (`EditorApplication.isPaused = true`) en roep per `Unity_RunCommand` één keer `EditorApplication.Step()` aan: elke opdracht draait dan ongeveer één frame van 20 ms, inclusief async-voortzettingen en WebSocket-berichten. Herhaal de opdracht tot de toestand er is; een lus van `Step()` binnen één opdracht levert niet meer frames op.
- Beeld controleren: render `Camera.main` naar een `RenderTexture`, sla die op als PNG in de scratchpad en bekijk hem met Read. Overlay-UI komt alleen in beeld als je de canvassen tijdelijk op `ScreenSpaceCamera` zet (en `Canvas.ForceUpdateCanvases()` aanroept). Met `RideController.StartAt(afstand)` spring je naar een plek op de route.
- Beelden zonder MCP (editor dicht): `Unity.exe -batchmode -quit -projectPath FietsApp -executeMethod FietsApp.Editor.WorldShotsBatch.Run -shots <map> -shots-prefix na_ -shots-climb AlpeDHuez,Koppenberg -shots-at 0.2,0.45` maakt beelden langs de weg en van de renner van dichtbij. Niet met `-nographics`.
- Bomen: de indeling van de atlas staat in `tools/tree_atlas.py` én `TreeAtlas`; wijzig ze samen. Na een wijziging in `TreeMeshes` of de atlas maak je de plaatjes voor in de verte opnieuw (menu FietsApp > Plaatjes van verre bomen maken).
- Telefoonbeeld in de editor: zet `ScreenFit.Preview = (1080, 400f)` (pixels hoog, dpi), voeg in Play een `TouchBar` toe (die start alleen vanzelf met een aanraakscherm) en render naar een `RenderTexture` van 2400×1080 met de canvassen op `ScreenSpaceCamera`. Zet `Preview` daarna terug op `null`.
- UI in code: geef een eigen `Graphic`-subklasse expliciet een `CanvasRenderer` mee bij `new GameObject(...)`, anders tekent hij niets (bij `Image` gaat het vanzelf).
- Compileer nooit terwijl de Play-modus loopt: Unity herlaadt dan de scripts tijdens het spelen, niet-geserialiseerde velden worden leeg en componenten werpen NullReferenceExceptions. Stop Play eerst; dat duurt een frame, dus controleer `EditorApplication.isPlaying` in een volgende opdracht.
- `Unity_RunCommand` staat `System.Reflection` niet toe, weigert `AssetDatabase.DeleteAsset` (vraagt om bevestiging; verwijder via git) en ondersteunt geen opmaak zoals `{0:0.0}` in `result.Log` (gebruik `$"..."`). Druk knoppen in via `Button.onClick.Invoke()`.
- `PlayerSettings` via de MCP wijzigen komt niet altijd op schijf; controleer `ProjectSettings.asset` met git diff.
- Referentiewaarden in tests reken je los van de code uit (bijvoorbeeld met een Python-script), anders test je de code tegen zichzelf.
