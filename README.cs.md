# PenShelf

[English](README.md) | **Čeština**

Desktopová aplikace pro správu knížek v Albi tužce. Umí procházet katalog dostupných knížek a později je i nahrávat do tužky ve dvoupanelovém okně ve stylu Total Commanderu.

> Neoficiální projekt, nemá nic společného se společností Albi.

## Stav

Zatím jen první kostra. Levý panel zobrazuje katalog knížek z [albi-katalog](https://github.com/TomOndrej/albi-katalog) s obálkami a vyhledáváním. Pravý panel pro tužku je zatím jen zástupný.

## Technologie

- .NET 11, [Avalonia](https://avaloniaui.net/) 12 (zatím Windows, později macOS a Linux), CommunityToolkit.Mvvm
- `src/PenShelf.Core`: logika nezávislá na UI (stažení katalogu a uložená kopie pro offline, cache obálek, vyhledávání)
- `src/PenShelf.App`: rozhraní v Avalonii
- `tests/PenShelf.Core.Tests`: testy (xUnit)

## Spuštění

```
dotnet run --project src/PenShelf.App            # české rozhraní (výchozí)
dotnet run --project src/PenShelf.App -- --lang en
```

Katalog a obálky se ukládají do uživatelské složky s daty (`%LOCALAPPDATA%\PenShelf` ve Windows), takže aplikace funguje i offline. Proměnnou `PENSHELF_CATALOG_URL` lze změnit adresu katalogu.

## Licence

[MIT](LICENSE)
