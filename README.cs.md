<img src="src/PenShelf.App/Assets/penshelf.svg" width="96" alt="Ikona PenShelf">

# PenShelf

[English](README.md) | **Čeština**

Desktopová aplikace pro správu knížek v Albi tužce. Ve dvoupanelovém okně ve stylu Total Commanderu ukazuje vlevo katalog dostupných knížek a vpravo obsah připojené tužky.

> Neoficiální projekt, nemá nic společného se společností Albi.

## Co umí

- **Katalog**: knížky z [albi-katalog](https://github.com/TomOndrej/albi-katalog) s obálkami, vyhledáváním a štítkem, jestli je knížka ve vybrané tužce (není v tužce, starší verze, v tužce, ve frontě).
- **Tužka**: rozpozná připojené tužky (i víc najednou), ukáže volné místo a knížky v tužce a spáruje je s katalogem (aktuální, starší verze, neznámá, duplicita).
- **Nahrávání**: stáhne knížku (ověřenou přes SHA-256, uloží si ji v počítači) a nahraje ji do tužky s kontrolou. Nahrávání jde postupně přes frontu.
- **Aktualizace a mazání**: aktualizace nahradí starší verzi knížky v tužce, mazání se nejdřív zeptá. Každý soubor, který z tužky zmizí, se předtím uloží do ověřené zálohy v počítači. Jde to hned vrátit zpět nebo 30 dní obnovit z okna Zálohy.
- **Filtry**: vyhledávání a klikací štítky v obou panelech.
- Rozhraní česky a anglicky, s uloženým katalogem funguje i offline.

## Technologie

- .NET 11, [Avalonia](https://avaloniaui.net/) 12 (zatím Windows, později macOS a Linux), CommunityToolkit.Mvvm
- `src/PenShelf.Core`: logika nezávislá na UI (katalog a jeho kopie pro offline, rozpoznání tužky, párování, nahrávání, zálohy)
- `src/PenShelf.App`: rozhraní v Avalonii
- `tests/PenShelf.Core.Tests`: unit testy jádra
- `tests/PenShelf.App.UnitTests`: unit testy logiky aplikace
- `tests/PenShelf.App.UiTests`: klikací testy hlavního okna bez zobrazení (Avalonia.Headless)

## Spuštění

```
dotnet run --project src/PenShelf.App            # české rozhraní (výchozí)
dotnet run --project src/PenShelf.App -- --lang en
dotnet test                                       # všechny testy
```

Katalog, obálky, stažené knížky a zálohy se ukládají do uživatelské složky s daty (`%LOCALAPPDATA%\PenShelf` ve Windows), takže aplikace funguje i offline. Proměnnou `PENSHELF_CATALOG_URL` lze změnit adresu katalogu.

## Diagnostika

Aplikace zapisuje log do `%LOCALAPPDATA%\PenShelf\logs` (denní soubory, uchovávají se týden; `--verbose` přidá ladicí zprávy). Nic se nikam neodesílá. Tlačítko **?** vedle nadpisu katalogu nebo okno, které se objeví po neočekávané chybě, umožní zkopírovat report (verze aplikace, systém, chyba a konec logu, se skrytou cestou k uživatelské složce) a otevřít předvyplněné [hlášení na GitHubu](https://github.com/TomOndrej/PenShelf/issues/new). Reporty o pádech se ukládají i jako `crash-*.txt` ve stejné složce.

## Přístupnost

PenShelf jde ovládat jen klávesnicí i s Narrátorem, ve vysokém kontrastu a s přiblížením až na 200 % (cíl: WCAG 2.2 AA / EN 301 549). Klávesové zkratky, známá omezení a pravidla pro přispěvatele jsou v [docs/accessibility.md](docs/accessibility.md) (anglicky).

## Licence

[MIT](LICENSE)
