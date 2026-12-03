# EarthView

🇬🇧 [English version](README.md)

![EarthView](docs/screenshot.png)

Aplikácia pre Windows 11, ktorá zobrazuje Zem ako z vesmíru zo satelitu s **osvetlením Slnka v reálnom čase**, **živou oblačnosťou** a **nočnými svetlami miest**. Dá sa použiť aj ako **živá tapeta** pracovnej plochy.

## Funkcie

- **Realistické osvetlenie:** poloha Slnka sa počíta algoritmom NOAA (presnosť ~0,01°). Terminátor má mäkký súmrakový prechod, na vode je odlesk Slnka a atmosféra sa rozptyľuje na okraji disku.
- **Vysoké rozlíšenie:** NASA Blue Marble Next Generation, 21 600 × 10 800 px (500 m na pixel). Zemeguľa sa vykresľuje per-pixel na grafickej karte, preto je ostrá pri každom priblížení.
- **Ročné obdobia:** aplikácia plynule prelína medzi pribalenými mesiacmi (predvolene január a júl). Sneh a vegetácia tak zodpovedajú dátumu.
- **Živé oblaky:** globálna mapa oblačnosti z družíc EUMETSAT sa aktualizuje každé 3 hodiny. Bez internetu sa použije posledná stiahnutá mapa.
- **Nočné svetlá:** NASA Black Marble 2016.
- **Voľba pohľadu:** ťahanie myšou, koliesko na priblíženie, dvojklik na vycentrovanie, vyhľadávanie mesta alebo súradníc, obľúbené pohľady a klik do mapy dňa a noci.
- **Čas:** živý čas, posun o ±24 h a časozber ×60 / ×600 / ×3600.
- **Moja poloha:** zadáva sa ručne. Zobrazí sa značka a čas východu a západu Slnka.
- **Len zemeguľa** (kláves `H`): skryje všetky ovládacie prvky.
- **Atmosféra:** rozptyl svetla s modrým oparom k okraju disku a žiariacim lemom; farba a viditeľnosť sa dajú nastaviť.
- **Oblaky:** posuvník viditeľnosti (0–100 %) a tiene oblakov na povrchu.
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
3. Voliteľne **Inno Setup 6** na inštalátor: `winget install JRSoftware.InnoSetup`

Potom v PowerShell v tomto priečinku spusti:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Skript:

1. stiahne textúry NASA (~80 MB, iba prvýkrát),
2. rozreže ich na dlaždice a skomprimuje do formátu BC1 s mipmapami (trvá niekoľko minút),
3. skompiluje aplikáciu (self-contained, netreba inštalovať .NET runtime),
4. vytvorí `dist\EarthView-Setup.exe` (alebo `dist\EarthView-portable.zip`, ak nie je Inno Setup).

Ďalšie mesiace pridáš napríklad takto: `.\build.ps1 -Months 1,4,7,10`. Každý mesiac pridá ~155 MB.

Na rýchly vývoj stačí po prvom behu skriptu otvoriť `EarthView.sln` vo Visual Studiu alebo spustiť `dotnet run --project src\EarthView`. Priečinok `data\` sa kopíruje automaticky.

## Štruktúra

```
src/EarthView/
  Core/          výpočty polohy Slnka, kamera, formát textúr, nastavenia, zoznam miest
  Rendering/     OpenGL renderer + shadery (globe.frag = celý vzhľad Zeme)
  Services/      oblaky, živá tapeta (IDesktopWallpaper), ikona v oblasti oznámení, autoštart, záznam
  MainWindow     rozhranie podľa návrhu B „Riadiace centrum“
tools/TexTool/   príprava textúr pri builde
installer/       skript Inno Setup
```

Nastavenia sa ukladajú do `%APPDATA%\EarthView\settings.json` a cache oblakov do `%LOCALAPPDATA%\EarthView`.

## Zdroje dát a licencie

- **NASA Blue Marble Next Generation** (Reto Stöckli, NASA Earth Observatory) a **NASA Black Marble 2016**: verejná doména (dielo vlády USA).
- **Oblačnosť:** *Contains modified EUMETSAT data.* Spracováva projekt [live-cloud-maps](https://github.com/matteason/live-cloud-maps) (CC0). Aplikácia sťahuje najviac raz za 3 hodiny.

## Licencia

Zdrojový kód je zverejnený pod licenciou [MIT](LICENSE). Textúry a dáta o oblačnosti pochádzajú od tretích strán – podrobnosti sú v súbore [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Poznámky

- **Režim tapety** používa oficiálne rozhranie Windows `IDesktopWallpaper`, takže funguje na všetkých verziách Windows 10/11 (aj 24H2+) a pre každý monitor zvlášť. Po ukončení sa vráti pôvodná tapeta.
- **Diagnostika:** kláves `F9` prepína ladiace zobrazenia textúr; záznam o behu je v `earthview.log` vedľa programu. Shader v priečinku `shaders\` sa dá upravovať za behu.
- Pri slabšej grafickej karte zvoľ v paneli rozlíšenie textúry 10K alebo 5K. Šetrí to pamäť grafickej karty: 21K ≈ 400 MB, 10K ≈ 100 MB.
