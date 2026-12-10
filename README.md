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

Programmet är inte signerat, så Windows varnar första gången. Följ stegen nedan så går det bra.

### 1. Ladda ner

Gå till [Releases](../../releases) och ladda ner senaste **V85Heroes.zip**.

### 2. Avblockera zip-filen

Högerklicka på zip-filen, välj **Egenskaper**, kryssa i **Avblockera** längst ner och tryck **OK**.
Gör det *innan* du packar upp, så följer inte blockeringen med till programmet.

![Egenskaper för V85Heroes.zip med Avblockera ikryssad](docs/install/01-avblockera.png)

### 3. Packa upp till en egen mapp

Högerklicka på zip-filen och välj **Extrahera alla**. Skriv `C:\` som mål och tryck **Extrahera**.
Zip-filen innehåller redan mappen `V85Heroes`, så programmet hamnar i `C:\V85Heroes`.
Det går lika bra med en annan mapp eller ett USB-minne.

![Extrahera komprimerade mappar med C:\ som mål](docs/install/02-extrahera.png)

### 4. Starta programmet

Dubbelklicka på **V85Heroes.exe**. Ingen installation behövs.

All data sparas som JSON-filer i mappen `data` bredvid programmet. Ta backup genom att kopiera den mappen.

![Mappen C:\V85Heroes med V85Heroes.exe](docs/install/03-mappen.png)

### 5. Om Windows säger "Windows skyddade datorn"

Klicka på **Mer info** och sedan **Kör ändå**. Det behövs bara första gången.

![SmartScreen: först Mer info, sedan Kör ändå](docs/install/04-smartscreen.png)

### Om det ändå inte startar

Då är troligen **Smart App Control** påslaget, och den släpper aldrig igenom osignerade program,
inte ens med *Kör ändå*. Den går att stänga av i **Windows-säkerhet** → **Appkontroll och webbläsarkontroll**
→ **Inställningar för Smart App Control** → **Av**.

> **Tänk efter först:** det sänker skyddet på datorn, och Smart App Control kan inte slås på igen
> utan att installera om Windows. Gör det bara om du är bekväm med det.

![Smart App Control i Windows-säkerhet, inställd på Av](docs/install/05-smart-app-control.png)

*Bilderna är återskapade för att visa var du ska klicka. Exakt utseende kan skilja lite mellan Windows-versioner.*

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
