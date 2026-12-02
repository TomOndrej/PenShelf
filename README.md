# PenShelf

**English** | [Čeština](README.cs.md)

A desktop app for managing books on the Albi talking pen ("Albi tužka"): browse the catalog of available books and (later) copy them to the pen in a two-panel, Total Commander-like window.

> Unofficial project, not affiliated with Albi.

## Status

Early skeleton. The left panel lists the book catalog from [albi-katalog](https://github.com/TomOndrej/albi-katalog) with covers and search. The right (pen) panel is a placeholder.

## Tech

- .NET 11, [Avalonia](https://avaloniaui.net/) 12 (Windows now, macOS and Linux later), CommunityToolkit.Mvvm
- `src/PenShelf.Core` – UI-independent logic (catalog download and offline cache, cover cache, search)
- `src/PenShelf.App` – Avalonia UI
- `tests/PenShelf.Core.Tests` – xUnit tests

## Running

```
dotnet run --project src/PenShelf.App            # Czech UI (default)
dotnet run --project src/PenShelf.App -- --lang en
```

The catalog and covers are cached in the per-user data folder (`%LOCALAPPDATA%\PenShelf` on Windows), so the app also works offline. `PENSHELF_CATALOG_URL` overrides the catalog URL.

## License

[MIT](LICENSE)
