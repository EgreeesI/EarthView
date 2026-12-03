# EarthView

🇬🇧 [English version](README.md)

[![Latest release](https://img.shields.io/github/v/release/EgreeesI/EarthView?label=release)](https://github.com/EgreeesI/EarthView/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![Platform: Windows 10/11](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6)
![Linux & macOS: coming soon](https://img.shields.io/badge/Linux%20%26%20macOS-coming%20soon-orange)

> [!IMPORTANT]
> **Pripravujú sa verzie pre Linux a macOS.** EarthView zatiaľ beží na Windows 10/11 (64-bit).
> Natívne verzie pre Linux a macOS sú plánované v niektorej z ďalších verzií – sleduj repozitár (Watch / Star), aby ti neunikli.

![EarthView](docs/screenshot.png)

Aplikácia pre Windows 11, ktorá zobrazuje Zem ako z vesmíru zo satelitu s **osvetlením Slnka v reálnom čase**, **živou oblačnosťou** a **nočnými svetlami miest**. Dá sa použiť aj ako **živá tapeta** pracovnej plochy.

## Stiahnutie

Hotovú prenosnú verziu nájdeš v **[Releases](https://github.com/EgreeesI/EarthView/releases/latest)** – stiahni ZIP, rozbaľ ho a spusti `Start EarthView.cmd`. Netreba nič inštalovať (Windows 10/11, 64-bit). Návod je v súbore `NAVOD-SK.txt` v ZIP-e.

## Galéria

| | |
|---|---|
| ![Europe and Africa](docs/gallery/europe-africa.jpg) | ![The Americas](docs/gallery/americas.jpg) |
| Európa a Afrika – živé oblaky a hranica dňa a noci | Amerika – oblaky z družíc GOES-East/West |
| ![City lights at night](docs/gallery/city-lights-night.jpg) | ![Milky Way](docs/gallery/milky-way.jpg) |
| Tmavšia nočná strana so svetlami miest | Mliečna dráha za Zemou |

## Funkcie

- **Realistické osvetlenie:** poloha Slnka sa počíta algoritmom NOAA (presnosť ~0,01°). Terminátor má mäkký súmrakový prechod, na vode je odlesk Slnka a atmosféra sa rozptyľuje na okraji disku.
- **Vysoké rozlíšenie:** NASA Blue Marble Next Generation, 21 600 × 10 800 px (500 m na pixel). Zemeguľa sa vykresľuje per-pixel na grafickej karte, preto je ostrá pri každom priblížení.
- **Ročné obdobia:** aplikácia plynule prelína medzi pribalenými mesiacmi (predvolene január a júl). Sneh a vegetácia tak zodpovedajú dátumu.
- **Živé oblaky:** globálna mapa oblačnosti z družíc EUMETSAT sa aktualizuje každé 3 hodiny; oblasti mimo dosahu Meteosatu dopĺňajú infračervené snímky GOES-East, GOES-West a Himawari (NASA GIBS). Bez internetu sa použije posledná stiahnutá mapa.
- **Nočné svetlá:** NASA Black Marble 2016.
- **Voľba pohľadu:** ťahanie myšou, koliesko na priblíženie, dvojklik na vycentrovanie, vyhľadávanie mesta alebo súradníc, obľúbené pohľady a klik do mapy dňa a noci.
- **Čas:** živý čas, posun o ±24 h a časozber ×60 / ×600 / ×3600.
- **Moja poloha:** zadáva sa ručne. Zobrazí sa značka a čas východu a západu Slnka.
- **Len zemeguľa** (kláves `H`): skryje všetky ovládacie prvky.
- **Jazyky:** slovenčina a angličtina – pri prvom spustení podľa jazyka Windows, prepínač je v bočnom paneli.
- **Atmosféra:** rozptyl svetla s modrým oparom k okraju disku a žiariacim lemom; farba a viditeľnosť sa dajú nastaviť.
- **Oblaky:** posuvník viditeľnosti (0–100 %) a tiene oblakov na povrchu.
- **Mliečna dráha:** naša galaxia na skutočnom mieste oblohy, otáča sa s hviezdami; posuvník viditeľnosti.
- **Tmavšia noc:** potlačí modrastý nádych nočnej textúry, svetlá miest ostanú; posuvník intenzity.
- **Živá tapeta** (kláves `W`): zemeguľa sa vykreslí v rozlíšení monitora a nastaví ako tapeta Windows; obnovuje sa každých 30 s – 5 min. Ovládanie je cez ikonu v oblasti oznámení. Dá sa spúšťať aj automaticky so štartom Windows.

## Klávesové skratky

| Kláves | Akcia |
|---|---|
| `H` | Len zemeguľa / zobraziť ovládanie |
| `Esc` | Späť z režimu „len zemeguľa“ alebo celej obrazovky |
| `F11` | Celá obrazovka |
| `W` | Živá tapeta |
| `F9` | Diagnostika (ladiace zobrazenia) |
| `L` | Návrat do živého času |
| `C` | Oblaky zap./vyp. |
| `G` | Mriežka |
| `+` / `−` | Priblíženie / oddialenie |
| šípky | Otáčanie |

## Zostavenie (build)

Potrebuješ:

1. **Windows 10/11 x64** a grafickú kartu s OpenGL 3.3 (všetky bežné karty z posledných ~10 rokov).
2. **.NET SDK 8**: `winget install Microsoft.DotNet.SDK.8`
3. Voliteľne **Inno Setup 6** na inštalátor (`winget install JRSoftware.InnoSetup`) – inak si build skript stiahne prenosnú kópiu.

Potom v PowerShell v tomto priečinku spusti:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Skript:

1. stiahne textúry NASA (~80 MB, iba prvýkrát),
2. rozreže ich na dlaždice a skomprimuje do formátu BC1 s mipmapami (trvá niekoľko minút),
3. skompiluje aplikáciu (self-contained, netreba inštalovať .NET runtime),
4. vytvorí `dist\EarthView-<verzia>-portable.zip` a inštalátor `dist\EarthView-<verzia>-Setup.exe`.

Číslo verzie je v `<Version>` v súbore `src/EarthView/EarthView.csproj`; každá zmena je zapísaná v [CHANGELOG.md](CHANGELOG.md).

Ďalšie mesiace pridáš napríklad takto: `.\build.ps1 -Months 1,4,7,10`. Každý mesiac pridá ~155 MB.

Na rýchly vývoj stačí po prvom behu skriptu otvoriť `EarthView.sln` vo Visual Studiu alebo spustiť `dotnet run --project src\EarthView`. Priečinok `data\` sa kopíruje automaticky.

## Štruktúra

```
src/EarthView/
  Core/          výpočty polohy Slnka, kamera, formát textúr, nastavenia, zoznam miest, preklady (Loc.cs)
  Rendering/     OpenGL renderer + shadery (globe.frag = celý vzhľad Zeme)
  Services/      oblaky, živá tapeta (IDesktopWallpaper), ikona v oblasti oznámení, autoštart, záznam
  MainWindow     rozhranie podľa návrhu B „Riadiace centrum“
tools/TexTool/   príprava textúr pri builde
installer/       skript Inno Setup
release/         spúšťacie skripty a návody pre prenosný ZIP
docs/            snímka obrazovky a galéria
graphify-out/    graf kódu projektu (Graphify)
```

Nastavenia sa ukladajú do `%APPDATA%\EarthView\settings.json` a cache oblakov do `%LOCALAPPDATA%\EarthView`.

## Zdroje dát a licencie

- **NASA Blue Marble Next Generation** (Reto Stöckli, NASA Earth Observatory) a **NASA Black Marble 2016**: verejná doména (dielo vlády USA).
- **Oblačnosť:** *Contains modified EUMETSAT data.* Spracováva projekt [live-cloud-maps](https://github.com/matteason/live-cloud-maps) (CC0). Aplikácia sťahuje najviac raz za 3 hodiny. Oblasti mimo dosahu Meteosatu dopĺňajú snímky GOES-East, GOES-West a Himawari z [NASA GIBS](https://earthdata.nasa.gov/gibs).

## Zoznam zmien

Každá aktualizácia zvyšuje číslo verzie a je zapísaná v [CHANGELOG.md](CHANGELOG.md) aj v poznámkach ku každému [vydaniu](https://github.com/EgreeesI/EarthView/releases).

## Licencia

Zdrojový kód je zverejnený pod licenciou [MIT](LICENSE). Textúry a dáta o oblačnosti pochádzajú od tretích strán – podrobnosti sú v súbore [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Poznámky

- **Režim tapety** používa oficiálne rozhranie Windows `IDesktopWallpaper`, takže funguje na všetkých verziách Windows 10/11 (aj 24H2+) a pre každý monitor zvlášť. Po ukončení sa vráti pôvodná tapeta.
- **Diagnostika:** kláves `F9` prepína ladiace zobrazenia textúr; záznam o behu je v `earthview.log` vedľa programu. Shader v priečinku `shaders\` sa dá upravovať za behu.
- Pri slabšej grafickej karte zvoľ v paneli rozlíšenie textúry 10K alebo 5K. Šetrí to pamäť grafickej karty: 21K ≈ 400 MB, 10K ≈ 100 MB.

## Graf kódu

![EarthView code graph](graphify-out/graph.png)

Mapa tried, metód a ich vzťahov v zdrojovom kóde (interaktívna verzia: [`graphify-out/graph.html`](graphify-out/graph.html), prehľad: [`GRAPH_REPORT.md`](graphify-out/GRAPH_REPORT.md)).
Vygenerované nástrojom **[Graphify](https://github.com/Graphify-Labs/graphify)** (graphify.com, Apache-2.0) lokálnou AST analýzou – zdrojový kód sa neposielal žiadnej externej službe.
