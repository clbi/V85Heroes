# V85 Heroes

En portabel Windows-app för ett gäng travkompisar som spelar ATG:s stora lördagsspel
(V75, och V85 när den körs) och vill följa hur det går varje månad.

- Lägg till deltagare och fyll i allas rader.
- Appen hämtar omgångar och resultat från ATG när den startar, och varje minut medan en omgång pågår.
- Live-topplista under omgången: rätt hittills per deltagare och avdelning.
- Statistik per deltagare, månad och år: insats, vinst, netto, återbetalning och antal rätt, med grafer.
- Exportera en interaktiv HTML-fil med statistik och grafer, eller tryck *Dela via mail* för att
  öppna ett nytt mail till hela gänget med filen bifogad (Outlook klassisk, Thunderbird m.fl.).
- Exportera alla resultat till CSV för Excel.

> ATG pausade V85 den 28 november 2026 och V75 är tillbaka på lördagar (0,60 kr per rad).
> Appen hanterar båda spelformerna.

## Installera

1. Gå till [Releases](../../releases) och ladda ner senaste `V85Heroes.zip`.
2. Packa upp mappen var du vill, t.ex. på skrivbordet eller ett USB-minne.
3. Starta `V85Heroes.exe`. Ingen installation behövs.

All data sparas som JSON-filer i mappen `data` bredvid programmet. Ta backup genom att kopiera den mappen.

Windows kan varna för att programmet inte är signerat. Välj *Mer info* → *Kör ändå*.

## Regler som appen räknar med

- Antal rader = produkten av antal valda hästar per avdelning. Radpris V75 0,60 kr, V85 0,50 kr (ändringsbart).
- Vinst räknas på ATG:s utdelning per rad för 8/7/6/5 rätt (V85) eller 7/6/5 rätt (V75).
- En struken häst ersätts med loppets mest spelade häst.
- Reducerade system och V7 räknas inte automatiskt: skriv in vinsten för hand på raden.
- En månad räknas efter omgångens datum. Alla spelar var för sig.

## Data från ATG

Appen använder samma öppna JSON-API som atg.se (`https://www.atg.se/services/racinginfo/v1/api`).
API:t är inofficiellt och kan ändras. All tolkning finns i `src/V85Heroes.Core/Atg/AtgParser.cs`.

## Utveckling

- `src/V85Heroes.Core` – modeller, lagring, ATG-klient och beräkningar (.NET 10).
- `src/V85Heroes.App` – WPF-gränssnittet.
- `tests/V85Heroes.Core.Tests` – xUnit-tester med riktiga ATG-svar som testdata.

```
dotnet test
dotnet publish src/V85Heroes.App -c Release -o publish
```

GitHub Actions bygger, testar och röktestar appen på Windows vid varje PR, och skapar en release vid varje merge till `main`.
