# V85 Heroes

En portabel Windows-app för ett gäng travkompisar som spelar ATG:s stora lördagsspel
(V75, och V85 när den körs) och vill följa hur det går varje månad.

- Lägg till deltagare och fyll i allas rader.
- Appen hämtar omgångar och resultat från ATG när den startar, och varje minut medan en omgång pågår.
- Statistik per deltagare och månad: insats, vinst, netto och antal rätt.

> ATG pausade V85 den 28 november 2026 och V75 är tillbaka på lördagar (0,60 kr per rad).
> Appen hanterar båda spelformerna.

## Installera

1. Gå till [Releases](../../releases) och ladda ner senaste `V85Heroes.zip`.
2. Packa upp mappen var du vill, t.ex. på skrivbordet eller ett USB-minne.
3. Starta `V85Heroes.exe`. Ingen installation behövs.

All data sparas som JSON-filer i mappen `data` bredvid programmet. Ta backup genom att kopiera den mappen.

Windows kan varna för att programmet inte är signerat. Välj *Mer info* → *Kör ändå*.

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
