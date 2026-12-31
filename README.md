# No Man Sky - Inventory editor

Český editor savů pro **No Man's Sky** (7.16 Forsaken & Holiday) na Windows. Zdarma a s otevřeným kódem.

[**Stáhnout**](../../releases/latest) · [Co umí navíc](UPRAVY.md) · [Nahlásit chybu](../../issues)

![Přehled savu](docs/img/cz/prehled.png)

## Co umí

- **Přehled savu:** postava, loď, multi-tool, měny a rozdělané mise na jedné stránce.
- **Vylepšení na jedno kliknutí:** stupně Low, Medium a Max pro postavu, multi-tool i loď. Předem vidíte každou změnu.
- **Doplnění zásob:** palivo, střelivo, suroviny a výrobky, a také Salvaged Data (buried technology).
- **Galerie vzhledů:** 113 lodí a multi-toolů s obrázky a vlastní uložené vzhledy.
- **Mise a základny:** dokončení řad misí, přebarvení základny, odstranění teleportů zrušených základen.
- **Bezpečné ukládání:** seznam změn před uložením, povinná záloha a kontrola zapsaného savu.
- A všechno, co umí původní NMSE: inventáře, lodě, flotila, exocrafty, společníci, osady, katalog a editor JSON.

| Vylepšení | Galerie |
|---|---|
| ![Vylepšení na jedno kliknutí](docs/img/cz/vylepseni.png) | ![Galerie vzhledů](docs/img/cz/galerie.png) |

## Instalace

1. Stáhněte ZIP z [Releases](../../releases/latest) a celý ho rozbalte, třeba do Dokumentů. Nedávejte ho do Program Files, editor si vedle sebe ukládá nastavení a zálohy.
2. Spusťte `NMSE.exe`. Program není digitálně podepsaný, takže se může ozvat Windows SmartScreen.
3. Před ukládáním úplně vypněte hru. Zálohy najdete ve složce `Save Backups`.

Testováno automaticky a na kopiích savů ze Steamu, ne důkladně přímo ve hře. Používáte na vlastní riziko, zálohy si nechte.

## Sestavení ze zdrojového kódu

Potřebujete .NET 10 SDK na Windows.

```
dotnet publish NMSE.csproj -c Release -p:PublishAot=false --self-contained true
dotnet test NMSE.Tests/NMSE.Tests.csproj
```

## Původ a licence

**No Man Sky - Inventory editor** je upravená verze editoru [**NMSE** od vectorcmdr](https://github.com/vectorcmdr/NMSE) a jeho přispěvatelů, vychází z verze 1.7.4 (commit `6186f8c`). Většina programu je jejich práce. Tahle verze není oficiální, její chyby proto hlaste tady, ne autorovi originálu. Původní popis je v [README-NMSE.md](README-NMSE.md).

Úpravy (31. 12. 2026, seznam v [UPRAVY.md](UPRAVY.md)) vznikly s pomocí AI (Claude).

Licence je [AGPL-3.0](LICENSE) jako u originálu. Podle autora NMSE se nevztahuje na části odvozené ze hry. Data misí a barev: [LICENCE-DATA.txt](LICENCE-DATA.txt). No Man's Sky a obrázky ze hry patří Hello Games, projekt s nimi není nijak spojený.

---

**English:** No Man Sky - Inventory editor is an unofficial modified version of [NMSE](https://github.com/vectorcmdr/NMSE) by vectorcmdr and contributors: Czech translation, a reworked UI, one-click upgrades, supplies, a look gallery, mission tools and safer saving. The English UI is included (menu *Language* / *Jazyk*). Licensed under AGPL-3.0; please report bugs of this version here, not upstream.
