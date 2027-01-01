---
name: testy-i-klient
description: Buduje i sprawdza zmiany w Polonium Station. Wybór i uruchamianie testów integracyjnych, pisanie potrzebnego testu, klient bez grafiki (kontrola sandboxa), serwer z dwoma klientami do sprawdzenia predykcji oraz szukanie przyczyny czerwonego CI. Użyj po zmianach w kodzie lub prototypach, gdy test się nie powiódł albo gdy użytkownik pyta, czemu CI jest czerwone.
---

# Testy i klient bez grafiki

Komendy uruchamiaj z głównego folderu repozytorium. Zapis ze zmienną przed komendą (`ZMIENNA=1 dotnet ...`) działa w Bashu, także w Git Bash na Windowsie. W PowerShellu ustaw ją wcześniej: `$env:ZMIENNA = "1"`.

## Co uruchomić

Dobierz sprawdzenie do zmiany. Pełny zestaw trwa kilkanaście minut i bierze kilkanaście GB pamięci, więc uruchamiaj go tylko za zgodą użytkownika.

| Zmiana | Wystarczy |
| --- | --- |
| Liczba w YAML, tekst, kilka linii | budowanie, jeśli zmienił się kod, i linter po zmianie YAML |
| System po stronie serwera | budowanie i testy tej funkcji |
| `Content.Client` | budowanie i kontrola sandboxa |
| Sieć, predykcja, UI | to samo oraz serwer z dwoma klientami |
| Wspólny system, silnik, aktualizacja z upstreamu | pełny zestaw testów |

## Budowanie

```bash
dotnet build --configuration DebugOpt
```

Przeczytaj ostrzeżenia dla plików, które zmieniłeś. W CI, które buduje w `Release`, większość z nich to błędy. Wyjątkiem są ostrzeżenia o przestarzałym API (`CS0618`, `CS0612`, `CS0672`).

Linter YAML zbudowany poza `Release` zgłasza cztery fałszywe błędy `non-zero time offsets in prototypes are not supported`: `Screen`, `ArrivalsShuttleTimer`, `ScreenTimer` i `BrigTimer`.

## Testy integracyjne

Wybrane testy:

```bash
DOTNET_gcServer=1 dotnet test --no-build --configuration DebugOpt \
  Content.IntegrationTests/Content.IntegrationTests.csproj \
  --filter "FullyQualifiedName~NazwaTestu" \
  -- NUnit.ConsoleOut=0 NUnit.MapWarningTo=Failed
```

Zawsze podawaj `NUnit.MapWarningTo=Failed`. Bez tego nieudany test może się pokazać jako pominięty, a cała komenda zakończy się sukcesem.

Gdy na pełny zestaw brakuje pamięci, uruchom go w częściach, jedną po drugiej:

```bash
for i in 1 2 3 4; do
  DOTNET_gcServer=1 dotnet test --no-build --configuration DebugOpt \
    Content.IntegrationTests/Content.IntegrationTests.csproj \
    -- NUnit.ConsoleOut=0 NUnit.MapWarningTo=Failed "NUnit.Where=partition=$i/4"
done
```

- Nie uruchamiaj dwóch procesów testów z tego samego folderu `bin/Content.IntegrationTests` naraz. Drugi nie wystartuje.
- Nie zmieniaj plików w `Resources/`, dopóki testy trwają. Prototypy są czytane z dysku.

### Jak czytać wynik

- **`Test was dirty-disposed`** to skutek, nie przyczyna. Prawdziwy komunikat jest często przypisany do innego testu z tego samego przebiegu. Szukaj go w całym pliku wyników.
- **Setki błędów `OutOfMemoryException`** albo **`Pool manager has not been initialized`** oznaczają brak pamięci lub przekroczony limit czasu. Uruchom testy w częściach i dopiero wtedy oceniaj wynik.
- Jeden nieudany test w miejscu niezwiązanym ze zmianą uruchom ponownie osobno. Jeśli nadal się nie udaje, sprawdź go na czystym `master`, zanim uznasz, że to nie twoja wina.

## Pisanie testu

Najpierw sprawdź, czy test jest potrzebny: sekcja "Kiedy pisać test integracyjny" w [AGENTS.md](../../../AGENTS.md).

- Dziedzicz po `GameTest`, a dla kliknięć i interakcji po `InteractionTest`. Mają gotowe metody, np. `SSpawn` i `SpawnAtPosition`, które sprzątają po teście. Systemy pobieraj przez `[SidedDependency]`.
- Jeden test sprawdza jedną rzecz, widoczną dla gracza albo ważną dla działania rundy.
- Wartości ustawiane w prototypach (czas, obrażenia, dźwięk) czytaj z komponentu encji. Przepisane do testu zepsują go przy pierwszej zmianie balansu.
- Własne prototypy testowe zawierają tylko to, czego test potrzebuje.
- Warunki początkowe, które należą do innych systemów, sprawdzaj przez `Assume.That`, a badane zachowanie przez `Assert.That`.
- Upewnij się, że test umie się nie udać: cofnij na chwilę poprawkę i uruchom go.
- Pula testów wyłącza PVS (`net.pvs`). Jeśli badasz, co dostaje klient, włącz go w teście.

## Kontrola sandboxa klienta

Po każdej zmianie w `Content.Client`, bo budowanie i testy tego nie wykryją:

```bash
cd bin/Content.Client && timeout 75 dotnet Content.Client.dll --headless 2>&1 \
  | grep -E "ERRO|FATL|failed type checks|Checked assembly"
```

Dobry wynik to trzy linie `Checked assembly` i żadnego błędu. Klient sam się nie wyłącza, dlatego komenda ma limit czasu. Na macOS zamiast `timeout` użyj `gtimeout` z pakietu coreutils.

## Serwer i dwóch klientów

Przydaje się do sprawdzenia predykcji, synchronizacji i UI kilku graczy. Własny port nie koliduje z serwerem, który użytkownik mógł uruchomić sam:

```bash
mkdir -p artifacts/logs
(cd bin/Content.Server && timeout 120 dotnet Content.Server.dll \
  --cvar net.port=12125 --cvar status.enabled=false --cvar game.lobbyenabled=false \
  > ../../artifacts/logs/server.log 2>&1) &
sleep 30
for n in Test1 Test2; do
  (cd bin/Content.Client && timeout 60 dotnet Content.Client.dll --headless \
    --connect --connect-address localhost:12125 --username $n \
    > ../../artifacts/logs/$n.log 2>&1) &
done
wait
grep -E "ERRO|FATL" artifacts/logs/*.log
```

Sama komenda sprawdza tylko, czy gracze wchodzą do gry bez błędów. Żeby zbadać konkretną sytuację, napisz tymczasowy kod, który ją wywoła, trzymaj go w `artifacts/` i usuń z drzewa projektu przed oddaniem pracy. Zamykaj tylko procesy, które sam uruchomiłeś.

Klient bez grafiki nie pokaże wyglądu okien, efektów ani dźwięku. Powiedz użytkownikowi, co ma obejrzeć w grze i jak to wywołać.

## Czerwone CI

1. `gh pr checks <numer> --repo polonium14/polonium-station` pokaże, które zadanie się nie powiodło.
2. `gh run view <id> --repo polonium14/polonium-station --log-failed` wypisze log tego zadania.
3. Przy testach integracyjnych pobierz pełne wyniki: `gh run download <id> --repo polonium14/polonium-station -n nunit3-results`. W pliku `Content.IntegrationTests.xml` szukaj `failure/message` we wszystkich testach.

Typowe przyczyny:

- zadania "Test Packaging", "YAML Linter" i "Build & Test Map Renderer" czerwone naraz: ostrzeżenie, które w `Release` jest błędem,
- testy integracyjne przerwane po 24 minutach: limit czasu na wolnej maszynie, wystarczy uruchomić zadanie ponownie,
- błąd w pliku, którego PR nie zmienia: sprawdź, czy `master` też jest czerwony.
