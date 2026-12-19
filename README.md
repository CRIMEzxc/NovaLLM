# NovaLLM

Készíti: **NOVALabs**. Letöltés és kiadások: a [Releases](../../releases) oldalon, vagy a weboldalon.


Helyi AI-chat a saját gépeden: Ollama, LM Studio vagy bármilyen OpenAI-kompatibilis szerver.

## Indítás

1. Csomagold ki, és nyisd meg a `NovaLLM.sln` fájlt Visual Studióban.
2. **Ctrl+Shift+B** (fordítás), aztán **F5** (indítás).
3. Az első indításkor válaszd ki a motort: Ollama, LM Studio vagy saját szerver.

A korábbi NOVA beszélgetései megjelennek itt is (`%APPDATA%\NOVA`). Első induláskor másolat készül róluk `state.before-novallm.json` néven. A régi NOVÁ-t ne futtasd egyszerre ezzel.

## Telepítők

| Fájl | Mire való |
|---|---|
| `NovaLLM-Setup.msi` | Windows 10 és 11, 64 bites. Dupla kattintás, és magától telepít, parancsikont tesz az asztalra, elindul. Nem kell hozzá rendszergazda és .NET sem. Eltávolítás: Gépház, Alkalmazások. A beszélgetéseid megmaradnak. |
| `NovaLLM-Mac.zip` | macOS 14 vagy újabb, Apple Silicon és Intel. Csomagold ki, és húzd a `NovaLLM.app`-ot az Alkalmazások mappába. A háttérben fut, a felülete a böngészőben nyílik meg. |

**Figyelmeztetés az első indításkor.** A telepítők nincsenek digitálisan aláírva, mert ahhoz fizetős tanúsítvány kell.

- Windowson a SmartScreen szólhat: **További információ**, aztán **Futtatás mindenképpen**.
- Macen az első indítást letiltja a rendszer: **Rendszerbeállítások, Adatvédelem és biztonság**, lent **Megnyitás mindenképpen**.

**Letöltés a weboldalról.** A weboldal gombjai a `website/downloads/` mappában keresik a két fájlt. Mindkettő közel 100 MB, és sok ingyenes tárhely ekkora fájlt nem enged. Ilyenkor tedd őket GitHub Releases alá, és a `website/index.html`-ben cseréld le a két `downloads/...` címet a GitHub-linkekre. (A `website-src/page.html`-ben is, hogy a következő `build.py` ne írja vissza.)

**Új telepítő készítése** Linuxon: `installer/make-msi.py` és `installer/make-mac.py`. A használatuk a fájlok elején olvasható. Új kiadásnál mindig növeld a verziószámot.

## Memória, gépfigyelő, felolvasás

- **Memória:** írd a chatbe, hogy „Jegyezd meg, hogy...” vagy „Remember that...”, és minden beszélgetésben tudni fogja. A Settings lapon látod és törölheted, amit megjegyzett. Csak a gépeden tárolja.
- **This PC** (Ctrl+P): processzor, memória, tárhely, NVIDIA videokártya élőben. Egy gombbal megkérdezheted róla a modellt. (Macen nincs.)
- **Felolvasás:** a hangszóró gomb a válaszok alatt. Magyar hanghoz a Windowsban a magyar beszédcsomagnak telepítve kell lennie.

## Toolok és pluginok (3.2.0-tól)

A modell magától használhat toolokat, ha szüksége van rájuk: **óra** (mai dátum, idő) és **számológép** (pontos számolás). A Settings lap **Tools and plugins** részén ki-be kapcsolhatod őket. Csak olyan modellel működik, amelyik tud toolt használni (pl. Llama 3.1, Qwen 2.5, Qwen 3, Mistral). A többi modell ugyanúgy válaszol, mint eddig.

**Saját tool (plugin):** a `%APPDATA%\NOVA\plugins` mappában minden almappa egy plugin, benne egy `plugin.json`. Egy tool vagy egy webcímet hív meg (`http`), vagy egy programot futtat (`command`, pl. Python-szkript). Részletes leírás és 4 példa (időjárás, Wikipédia, szószámláló, Home Assistant) az első indításkor oda kerül: `plugins\README.txt` és `plugins\_examples`. Egy példa kipróbálása: másold a mappáját eggyel feljebb, a Settingsben nyomd meg a **Reload** gombot, és kapcsold be.

Biztonság:
- Az új pluginok alapból ki vannak kapcsolva.
- Programot futtató tool előtt mindig megkérdez (van „Always allow” is, a Settingsben visszavonható).
- Webes tool akkor kérdez, ha nem csak lekérdez (POST stb.), vagy ha a plugin kéri.
- A modell által adott értékek nem tudnak új parancsot „becsempészni”: minden argumentum külön megy át, parancsértelmező nélkül.
- Titkot (pl. API-tokent) ne a plugin.json-ba írj, hanem környezeti változóba, és így hivatkozz rá: `{env_NEV}`.

A kód: `Services/Tools/` (Tool.cs az alap, BuiltInTools.cs, PluginTool.cs, ToolRegistry.cs, PluginExamples.cs). Új beépített toolhoz elég egy új `Tool` osztály, és felvenni a `ToolRegistry.BuiltIn()` listába.

## Új verzió kiadása (automatikusan)

A telepítőket a GitHub készíti el, minden új verziónál magától:

1. Írd be a változásokat a `CHANGELOG.md` tetejére (első sor: rövid összefoglaló, utána `- New:`, `- Improved:`, `- Fixed:` sorok).
2. Írd át a verziót a `NovaLLM/NovaLLM.csproj` és a `NovaLLM.Mac/NovaLLM.Mac.csproj` fájlban.
3. Commit, push, aztán egy tag: `git tag v3.2.0` és `git push origin v3.2.0` (GitHub Desktopban: History → jobb klikk a commitra → Create tag, majd Push).

Kb. 10 perc múlva a GitHub Releases alatt ott a `NovaLLM-Setup.msi` (Windows) és a `NovaLLM-Mac.dmg` (Mac), a CHANGELOG szövegével és a fájlok SHA-256 kódjával.
A weboldal ezeket magától beolvassa: a Releases lapon megjelenik az új verzió, a letöltőgombok pedig mindig a legújabb telepítőt töltik le, közvetlenül, oldal megnyitása nélkül.
A folyamat leírása: `.github/workflows/release.yml`.

## Csatlakozás másik gépről

1. A NovaLLM-ben nyomd meg a **Connect** gombot, és kapcsold be az **Allow connections** kapcsolót. Megjelenik egy 8 karakteres kód.
2. A másik eszközön nyisd meg a weboldalt, és írd be a kódot.
3. A gépeden nyomd meg az **Allow** gombot. Kész.

A kód egyszer használható, és 10 percig él. A weboldal két helyről nyitható meg:

- **Azonos Wi-Fin:** a Connect lapon látható címen (például `http://192.168.1.20:8765`). Nem kell hozzá internet. Ha a Windows tűzfala kérdez, a „Magánhálózatok” lehetőséget engedélyezd.
- **Bárhonnan:** tedd fel a `website` mappát egy ingyenes tárhelyre. A legegyszerűbb: húzd rá a mappát a https://app.netlify.com/drop oldalra. Ingyenes fiókkal vedd birtokba (Claim), különben az oldal rövid időn belül törlődik. Jó a GitHub Pages és a Cloudflare is.

### Mennyire biztonságos?

- Az interneten át menő üzenetek ingyenes nyilvános közvetítőkön (EMQX, HiveMQ) haladnak át, de végponttól végpontig titkosítva (ECDH P-256, AES-256-GCM). A közvetítő nem tudja elolvasni őket. Azt látja, hogy mikor és milyen IP-címekről beszél egymással két eszköz.
- A Wi-Fis kapcsolat sima http, nincs titkosítva. Otthoni hálózaton rendben van, nyilvános Wi-Fin ne használd.
- Aki csatlakozott, minden beszélgetésedet látja. A Connect lapon bármikor eltávolíthatod.
- Ezek a közvetítők tesztelésre valók, nincs rájuk garancia. Ha egyszer megszűnnek, a cím két helyen cserélhető: `NovaLLM/Remote/RemoteHub.cs` (Brokers) és `website-src/page.js` (RELAYS).

## Szerkesztés a Visual Studio tervezőjében

Előbb fordítsd le a projektet (Ctrl+Shift+B), aztán dupla kattintás egy `.xaml` fájlra.

| Fájl | Mi ez |
|---|---|
| `MainWindow.xaml` | a főablak |
| `Views/BootView.xaml` | boot animáció. A `Scene` elem `Progress` értékével (0..1) végignézheted. A hossza a `Boot` storyboardban állítható |
| `Views/SetupView.xaml` | motorválasztó |
| `Views/ModelsView.xaml`, `Views/ModelRow.xaml` | modellkönyvtár |
| `Views/DevicesView.xaml` | csatlakozás kóddal |
| `Views/SettingsView.xaml` | beállítások |
| `Views/WelcomeView.xaml` | kezdőképernyő és a kártyák |
| `Views/BotMessage.xaml`, `Views/UserMessage.xaml` | üzenetek |
| `Themes/Colors.xaml` | a tervezőben látható alapszínek és betűk |
| `Themes/ThemeManager.cs` | **a hat színtéma**. Új témához elég egy új sor |
| `Themes/Styles.xaml` | gombok, mezők, kapcsolók formája |

Az elemek `x:Name` nevét ne írd át, mert a kód ezen a néven keresi őket.

## A kód

| Fájl | Mi ez |
|---|---|
| `Services/ChatEngine.cs` | a csevegés |
| `Services/OllamaProvider.cs`, `Services/OpenAiProvider.cs` | a motorok |
| `Assets/models-ollama.txt`, `Assets/models-lmstudio.txt` | a beépített modell-lista, kézzel bővíthető |
| `Models/AppState.cs` | beállítások és a szerepek (Persona) |
| `Remote/` | távoli kapcsolat és titkosítás |
| `Services/Memory.cs`, `Services/Speaker.cs`, `Services/SystemInfo.cs` | memória, felolvasás, gépfigyelő |
| `NovaLLM.Mac/` | a Mac-változat. Ugyanazt a motort használja, a felülete a weboldal |
| `Controls/` | csillag, háttér, animációk, formázott szöveg |

A weboldal forrása a `website-src` mappa. Módosítás után futtasd: `python website-src/build.py`. Ez frissíti a `website` mappát és az appba épített oldalt is.

## Exe készítése

Dupla kattintás a `build.bat`-ra, az eredmény a `dist\NovaLLM.exe`. Másik gépen .NET 11 Desktop Runtime és ASP.NET Core Runtime kell hozzá. Ha ezek nélkül is működnie kell, a `build.bat`-ban írd át: `--self-contained true`.

## Licencek

A telepítőkben benne van a Microsoft .NET futtatókörnyezete (MIT licenc, a szövege a `runtime` mappában).

A betűtípusok (Onest, Unbounded) a SIL Open Font License alatt használhatók, a szövegük az `Assets/Fonts` mappában van.

## Weboldal a Neocities-en

A `site/neocities` mappa a teljes weboldal a Neocities-hez. Ezeket a fájlokat kell feltölteni a Neocities-oldalra
(Dashboard → Upload, vagy húzd rá őket): `index.html`, `releases.json`, és a rövid címekhez a többi `.html`
(így működik pl. a `/blog`, `/download`, `/releases`, `/help`).

Az ingyenes Neocities-oldal nem kérhet le adatot más oldalakról, ezért:
- a kiadások listáját a `site/releases.js`-ből olvassa (a jsDelivr-en keresztül); ezt minden kiadás után a GitHub magától frissíti,
  így a Releases lap és a letöltőgombok újrafeltöltés nélkül is naprakészek;
- a **Connect** lap a GitHub Pages-en futó példányt mutatja beágyazva. Ehhez egyszer be kell kapcsolni:
  a repóban **Settings → Pages → Source: GitHub Actions**;
- a **Join the team** űrlap a kitöltött Google-űrlapot nyitja meg, ott kell a Submit gombot megnyomni.

Ha azt szeretnéd, hogy a Neocities-oldal is magától frissüljön: a Neocities-en **Settings → API Key** alatt
készíts kulcsot, és a GitHub-repóban **Settings → Secrets and variables → Actions → New repository secret**
névvel `NEOCITIES_API_KEY` add hozzá. Onnantól minden változás után a Website workflow tölti fel.
