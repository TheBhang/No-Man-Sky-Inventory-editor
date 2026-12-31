# Upravená verze NMSE

Základ: [vectorcmdr/NMSE](https://github.com/vectorcmdr/NMSE) 1.7.4, commit `6186f8c`. Upraveno 31. 12. 2026.
Licence zůstává AGPL-3.0 (viz `LICENSE`). Části odvozené ze hry autor NMSE z licence vyjímá (viz `README-NMSE.md`).

- Ukládání je zablokované, když No Man's Sky běží.
- Před uložením se ukáže seznam změn proti savu na disku.
- Když se nepodaří záloha, save se nezapíše.
- Zápis jde nejdřív do dočasného souboru a hotový save se znovu načte a porovná.
- Nezdařené nebo zrušené uložení při zavírání už nezahodí úpravy.
- Nástroje > Odstranit teleporty zrušených základen.
- Čeština (`Resources/ui/lang/cs-CZ.json`), jména ze hry a některé technické popisky jsou anglicky.
- Oprava: v jiném jazyce než angličtině mohlo Soubor > Uložit zůstat neaktivní.
- Aktualizace se nekontroluje při startu a oficiální verze tuto sama nepřepíše.
- Nástroje > Mise: dokončení a vrácení osmi řad misí. Odměny se nepřidávají (kromě otevření fialových systémů).
  Řady závislé na místech ve vaší galaxii (základna, exocraft, farmář...) jsou vynechané.
- Nástroje > Přebarvit základnu: klasické, dřevěné a kovové díly a korvety. Jen barvy doložené na skutečných dílech.
- Data misí a barev: viz `LICENCE-DATA.txt`.

## Vzhled a ovládání
- Hlavní záložky nahradila nabídka vlevo, rozdělená podle témat.
- Nahoře zůstal jen výběr savu, Načíst a Uložit. Cesty ke složkám otevře tlačítko Složky vpravo.
- U tlačítka Uložit se ukazuje, že máte neuložené změny.
- Nový světlý a tmavý motiv. Bez vlastní volby se řídí nastavením Windows (menu Motiv).
- Karta Hráč se přeskládá podle šířky okna.
- Opraveno: na kartě Základny nebyla vidět některá pole (verze základny, RID, uživatelská data, automatické napájení).

## Galerie vzhledů
- Tlačítko Galerie… u seedu na kartách Multi-tooly a Lodě. Vzhled se vybírá podle obrázku.
- 113 vzhledů z expedic, Twitche a platforem: 39 multi-toolů a 74 lodí. Modely a seedy jsou z tabulky odměn hry (`Resources/json/Appearance Presets.json`), obrázky jsou ikony ze hry.
- Mění se jen vzhled, u lodí i typ a vlastní díly a barvy. Zapíše se to až uložením.

## Rychlejší start
- Start trvá asi 4 s místo 15 s a spotřebuje 5 s procesorového času místo 24 s. Měřeno na i7-12700KF se 125% zvětšením.
- Ikony předmětů se načítají až ve chvíli, kdy jsou vidět. Dřív se při startu načítaly všechny na všech jádrech.
- Rozložení stránek se při stavbě okna, změně jazyka a škálování počítá jednou, ne po každém prvku.
- Skryté stránky už při startu nevytvářejí systémová okna (16 místo 1234).
- Databáze předmětů se čte souběžně se stavbou okna.


## Přehled, vylepšení a zásoby
- Úvodní stránka Přehled: postava, multi-tool v ruce, aktivní loď, měny a rozdělané mise, s odkazy na úpravy.
- Vylepšení na jedno kliknutí (Přehled nebo Nástroje) pro postavu, multi-tool a loď. Stupně Low, Medium a Max, předem je vidět seznam změn.
  Nic nezhorší ani neodebere. Základní statistiky lodí a zbraní nemění a pohon Atlantid vynechává, protože patří k příběhu.
- Doplnění zásob: palivo, střelivo, suroviny a výrobky do nákladu exosuitu na zvolené množství, volitelně i dobití technologií.
- Salvaged Data (buried technology) jde změnit na Přehledu a na kartě Hráč.
- Moje vzhledy v galerii: uložení vlastního vzhledu lodi nebo multi-toolu pod jménem (soubor `Favourite Looks.json` vedle `NMSE.conf`). Korvety uložit nejdou.
- Opraveno: Editor JSON po návratu na stránku neukazoval poslední úpravy.
- Opraveno: úpravy psané v Editoru JSON jako text se vůbec neuložily. Text s chybou teď ukládání zastaví a upozorní na ni.
- Opraveno: Nástroje (dokončení misí, opravy, dobití, doplnění) mohla otevřená stránka vrátit do původního stavu.
- Načtení jiného savu se zeptá, když máte neuložené změny.
- Opraveno: pouhé prohlížení karet Hráč a Katalog mohlo v savu přepsat počítadlo vesmírné bitvy a doplnit nulové statistiky slov.
