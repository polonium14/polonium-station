---
name: nowa-funkcja
description: Prowadzi pracę nad nową treścią w Polonium Station (mechanika, maszyna, przedmiot z logiką, rola, antagonista, tryb gry) od rozmowy z użytkownikiem przez plan do gotowej zmiany. Użyj, gdy użytkownik chce dodać do gry coś nowego albo mocno przerobić istniejącą funkcję. Nie używaj przy drobnych poprawkach i zmianach samych liczb.
---

# Nowa funkcja

Zasady kodu są w [AGENTS.md](../../../AGENTS.md). Ten skill opisuje kolejność pracy. Nie przechodź do następnego kroku, dopóki poprzedni nie jest gotowy.

Jeśli użytkownik poprosił o samodzielną pracę, kroki 1 i 3 wykonaj sam: zapisz swoje decyzje i przedstaw je na końcu.

## 1. Rozmowa

Pomysł należy do użytkownika. Twoje pytania mają go doprecyzować.

Zacznij od jednego otwartego pytania o wizję: co ma się wydarzyć w rundzie i co będzie w tym fajnego. Potem pytaj narzędziem do pytań (`AskUserQuestion` albo odpowiednik), po 1-4 pytania naraz, aż poniższe tematy będą jasne. Pomiń te, na które użytkownik już odpowiedział albo które go nie dotyczą.

- **Cel:** kto tego używa, kiedy i po co. Jaki problem rozgrywki to rozwiązuje.
- **Przebieg:** co gracz robi krok po kroku, co widzi i słyszy, kiedy się to kończy.
- **Druga strona:** jak inni to zauważą i jak mogą przeciwdziałać.
- **Porażka:** co się dzieje, gdy gracz zginie, wyjdzie z gry, straci przedmiot albo zabraknie prądu.
- **Liczby:** czas, koszt, zasięg, obrażenia, limity. Podaj dla porównania wartości podobnych rzeczy z gry.
- **Nazwy i teksty:** nazwa po polsku, opis, komunikaty.
- **Wygląd i dźwięk:** co jest gotowe w grze, co zrobi człowiek. Grafik i dźwięków z AI nie dodajemy.
- **Dostęp:** skąd gracz to weźmie (mapa, badania, cargo, uplink, crafting) i kto zmapuje, jeśli trzeba.

Dobre pytanie:

- opisuje sytuację w grze, a nie klasy i komponenty,
- podaje 2-4 różne warianty ze skutkami i zostawia miejsce na własną odpowiedź,
- zawiera fakty z kodu potrzebne do wyboru, np. "łom zadaje tyle, a skrzynka narzędziowa tyle",
- nie ukrywa wady wariantu, który polecasz.

Gdy użytkownik chce czegoś nietypowego, pomóż to zrobić dobrze. Nie proponuj w zamian zwykłej wersji. Jeśli pomysł psuje balans albo wydajność, powiedz to wprost i zapytaj, co z tym zrobić.

Przy nowym antagoniście albo trybie gry przypomnij, że potrzebna jest zgoda maintainerów na Discordzie.

## 2. Rozpoznanie

Zanim cokolwiek zaprojektujesz, znajdź w grze to, co działa podobnie. Szukaj po zachowaniu:

1. Zapisz mechanikę jednym zdaniem bez nazwy funkcji, np. "gracz steruje z konsoli okiem, które widzi inne miejsce".
2. Przeszukaj `Content.Shared`, `Content.Server` i `Content.Client` po czasownikach, API i komponentach z tego zdania, także w `_Polonium` i folderach innych forków.
3. Sprawdź prototypy: podobny przedmiot często składa się z samych gotowych komponentów i nie potrzebuje C#.
4. Otwórz dwa lub trzy najbliższe systemy i przeczytaj je w całości.

Gotowe mechanizmy, które najczęściej wystarczą:

| Potrzeba | Gdzie szukać |
| --- | --- |
| Skutek działania na encji | `Content.Shared/EntityEffects` |
| "Gdy stanie się X, zrób Y" | `Content.Shared/Trigger` |
| Zdolność na pasku akcji | `Content.Shared/Actions` |
| Stan czasowy na mobie | `Content.Shared/StatusEffectNew` |
| Ładunki i ich odnawianie | `Content.Shared/Charges` |
| Losowa zawartość | `Content.Shared/EntityTable` |
| Miejsce na przedmiot w maszynie | `Content.Shared/Containers/ItemSlots` |
| Filtr "co pasuje" | `Content.Shared/Whitelist` |
| Wygląd zależny od stanu | `GenericVisualizer` i `AppearanceSystem` |
| Nasłuchiwanie mowy | `ActiveListener` |

Zapisz wynik: co wykorzystasz, co rozszerzysz, czego brakuje. Jeśli piszesz własny system obok podobnego, podaj konkretny powód.

## 3. Plan

Pokaż plan i poczekaj na zgodę. Ma się zmieścić na jednym ekranie:

```markdown
**Co zobaczy gracz:** 2-4 zdania.

**Co wykorzystuję:** istniejące systemy i komponenty.

**Nowe komponenty:**
- NazwaComponent: za co odpowiada, jakie dane trzyma, czy jest sieciowy

**Właściciel danych:** gdzie jest zapisany każdy stan (bez kopii)

**Predykcja:** co liczy klient, co tylko serwer i dlaczego

**UI:** skąd okno wie o zmianie

**Balans w YAML:** lista pól do strojenia

**Dostęp w rundzie:** skąd gracz to weźmie, kto mapuje

**Podział na PR-y:** 1. ..., 2. ...

**Otwarte pytania:** ...
```

Sprawdź plan pytaniami:

- Czy kolejny wariant da się dodać w samym YAML?
- Czy któryś komponent odpowiada za więcej niż jedną rzecz?
- Czy jakiś stan jest zapisany w dwóch miejscach?
- Czy coś działa co tick, chociaż wystarczyłby event?
- Czy każda część planu działa samodzielnie i da się ją sprawdzić w grze?

## 4. Kod

Pisz częściami i po każdej zbuduj projekt:

1. komponenty, eventy i prototypy,
2. logika w systemach: przewidywana w `Content.Shared`, reszta w `Content.Server`,
3. klient: UI i wygląd,
4. teksty w `en-US` i `pl-PL`,
5. podręcznik ([zasady](../../../Resources/ServerInfo/AGENTS.md)).

Jeśli w trakcie okaże się, że plan nie pasuje do kodu albo pojawia się nowy wybór widoczny dla gracza, wróć do użytkownika. Nie rozstrzygaj tego po cichu.

Testy integracyjne pisz tylko w przypadkach z sekcji "Kiedy pisać test integracyjny" w [AGENTS.md](../../../AGENTS.md).

## 5. Próba zepsucia

Przejdź po kolei i popraw to, co nie działa:

- gracz umiera, zostaje wskrzeszony, wychodzi z serwera, traci ciało,
- encja, na której trwa `DoAfter`, znika albo odchodzi,
- maszyna traci prąd, jest otwarta albo odkręcona,
- dwóch graczy robi to samo w tej samej chwili,
- klient wysyła wiadomość, której UI by nie pozwoliło wysłać,
- runda się kończy, mapa nie ma stacji,
- funkcji używa ktoś, dla kogo jej nie projektowałeś: borg, zwierzę, duch, inny antagonista.

## 6. Oddanie

Przejdź listy "Nowa funkcja albo antagonista" i "Zanim oddasz pracę" z [AGENTS.md](../../../AGENTS.md), a potem napisz użytkownikowi:

- co powstało i jak to uruchomić w grze krok po kroku (komendy, ID prototypów),
- co sprawdziłeś, a co musi sprawdzić człowiek,
- jakie decyzje podjąłeś za niego,
- co zostało na kolejne PR-y, w tym mapowanie.
