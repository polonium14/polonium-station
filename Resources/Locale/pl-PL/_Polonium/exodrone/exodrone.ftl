guide-entry-exodrones = Drony eksploracyjne
research-technology-exploration-drones = Drony eksploracyjne

exodrone-station = stacja
exodrone-slot-fuel = Paliwo

exodrone-examine-slots = Wolne miejsca: { $free } z { $total }.
exodrone-examine-tools = Narzędzia: { $tools }.
exodrone-examine-fuel = Pozostałe starty: { $uses }.

exodrone-verb-unload = Opróżnij
exodrone-popup-forbidden = { CAPITALIZE($item) } nie może opuścić stacji.
exodrone-popup-too-big = { CAPITALIZE($item) } się nie zmieści.
exodrone-popup-full = Brak wolnych miejsc.
exodrone-popup-loaded = Wkładasz przedmiot do ładowni: { $item }.
exodrone-popup-unloaded = Ładownia opróżniona: { $drone }.
exodrone-popup-crash = { CAPITALIZE($drone) } spada z nieba!
exodrone-popup-contract-accepted = Kontrakt przyjęty do bazy dostaw.
exodrone-popup-contract-known = Stacja ma już ten kontrakt.
exodrone-popup-contract-no-station = Ta konsola nie jest połączona z żadną stacją.

## Narzędzia

exodrone-tool-welder = spawarka
exodrone-tool-welder-description = Wytrzymała spawarka.
exodrone-tool-translator = tłumacz
exodrone-tool-translator-description = Mocne oprogramowanie do tłumaczenia i zapisu danych.
exodrone-tool-laser = laser
exodrone-tool-laser-description = Wielofunkcyjne narzędzie do walki i precyzyjnego cięcia.
exodrone-tool-multitool = multitool
exodrone-tool-multitool-description = Wielofunkcyjne narzędzie do elektroniki. Ma zestaw czujników promieniowania i fal radiowych.
exodrone-tool-drill = wiertło
exodrone-tool-drill-description = Wytrzymałe wiertło, przydatne w górnictwie.

## Towary na wymianę

exodrone-good-power-cell = bateria o dużej pojemności
exodrone-good-manipulator = manipulator (część maszyn)
exodrone-good-heart = serce
exodrone-good-liver = wątroba
exodrone-good-stomach = żołądek
exodrone-good-eyes = oczy
exodrone-good-armor = kamizelka pancerna
exodrone-good-jackboots = glany

## Dziennik

exodrone-log-launched = Start: { $start }. Cel: { $goal }.
exodrone-log-discovered = Odkryto: { $site }, { $coordinates }.
exodrone-log-arrived = Dotarto na miejsce: { $site }, { $coordinates }.
exodrone-log-landed = Lądowanie: { $launcher }.
exodrone-log-crashed = Brak wyrzutni do lądowania. Awaryjne lądowanie { $place }.
exodrone-log-nothing-left = Nie zostało już nic ciekawego: { $site }.
exodrone-log-adventure = Natrafiono na coś ciekawego.
exodrone-log-trader = Natrafiono na: { $name }. Do zdobycia: { $gives }, w zamian za: { $wants }.
exodrone-log-trader-unknown = Natrafiono na: { $name }, ale bez tłumacza nie wiadomo, czego chce.
exodrone-log-traded = Oddano na wymianę: { $item }.
exodrone-log-acquired = Zdobyto: { $item }.
exodrone-log-abandoned = Porzucono z braku miejsca: { $item }.
exodrone-log-jettisoned = Wyrzucono: { $item }.
exodrone-log-damaged = Otrzymano obrażenia: { $damage }.

## Spotkania

exodrone-trader-description = Natrafiasz na: { $name }. Chętnie wymieni { $wants } na { $gives } (pozostało wymian: { $amount }).
exodrone-trader-description-unknown = Natrafiasz na: { $name }, ale bez tłumacza nie rozumiesz, czego chce.
exodrone-action-trade = Wymień
exodrone-action-ignore = Zignoruj

## Stan

exodrone-status-idle = Bezczynny
exodrone-status-travel = Leci do: { $site }
exodrone-status-returning = Wraca na stację
exodrone-status-exploring = Bada: { $site }
exodrone-status-waiting = Czeka na miejsce do lądowania
exodrone-status-working = Pracuje...

exodrone-error-busy = Dron jest zajęty
exodrone-error-no-launcher = Dron nie leży na wyrzutni
exodrone-error-no-power = Wyrzutnia nie ma zasilania
exodrone-error-no-fuel = Brak paliwa w wyrzutni
exodrone-error-forbidden = W ładowni jest niedozwolony przedmiot!

## Miejsca

exodrone-site-coordinates = ℓ:{ $longitude }°, b:{ $inclination }°
exodrone-site-unknown = Anomalia
exodrone-site-no-data = Brak danych

## Konsola dronów

exodrone-ui-title = Sterowanie dronami eksploracyjnymi
exodrone-ui-signal-lost = UTRACONO SYGNAŁ
exodrone-ui-confirm = Potwierdź
exodrone-ui-drones = Drony
exodrone-ui-no-drones = Nie znaleziono dronów.
exodrone-ui-control = Steruj
exodrone-ui-controlled = Steruje nim inna konsola
exodrone-ui-release = Zakończ sterowanie
exodrone-ui-self-destruct = Autodestrukcja
exodrone-ui-self-destruct-confirm = Zniszczyć drona?
exodrone-ui-integrity = Wytrzymałość: { $current }/{ $max }
exodrone-ui-equipment = Ładownia i narzędzia ({ $used }/{ $total })
exodrone-ui-tools = Narzędzia
exodrone-ui-tools-locked = Narzędzia zmienisz tylko na stacji.
exodrone-ui-jettison = Wyrzuć
exodrone-ui-jettison-confirm = Wyrzucić?
exodrone-ui-empty-hold = Ładownia jest pusta.
exodrone-ui-log = Dziennik
exodrone-ui-travel = Cele podróży
exodrone-ui-return = Powrót na stację
exodrone-ui-fly = Leć ({ $time })
exodrone-ui-fly-no-time = Leć
exodrone-ui-no-sites = Brak znanych miejsc. Znajdź je antenami skanującymi.
exodrone-ui-distance = odległość { $distance }
exodrone-ui-here = Obecne miejsce
exodrone-ui-explore = Badaj
exodrone-ui-known = Wróć do:
exodrone-ui-time-left = Pozostały czas: { $time }
exodrone-ui-band-plasma = Pasmo absorpcji plazmy: { $value }
exodrone-ui-band-life = Węglowodory i tlen cząsteczkowy: { $value }
exodrone-ui-band-technology = Wąskopasmowe fale radiowe: { $value }
exodrone-ui-band-radiation = Egzotyczne promieniowanie: { $value }
exodrone-ui-band-density = Zwiększona gęstość: { $value }
exodrone-ui-band-none = Brak nietypowych odczytów.

## Konsola skanerów

exoscanner-ui-title = Sterowanie skanerami
exoscanner-ui-failed = SKAN NIEUDANY!
exoscanner-ui-failed-description = W czasie skanu spadła moc anten.
exoscanner-ui-scanning = Trwa skanowanie
exoscanner-ui-power = Moc anten: { $power }
exoscanner-ui-stop = ZATRZYMAJ SKAN
exoscanner-ui-wide = Skan szeroki
exoscanner-ui-wide-description = Znajduje nowe miejsca. Każdy kolejny skan sięga dalej i trwa dłużej.
exoscanner-ui-wide-done = Wszystko w zasięgu jest już odkryte.
exoscanner-ui-scan = Skanuj ({ $time })
exoscanner-ui-scan-impossible = Żadna antena tego nie zeskanuje
exoscanner-ui-scan-done = Wykonano
exoscanner-ui-no-power = Brak działających anten.
exoscanner-ui-sites = Znane miejsca
exoscanner-ui-no-sites = Brak znanych miejsc. Zacznij od skanu szerokiego.
exoscanner-ui-select = Wybierz miejsce z listy.
exoscanner-ui-site-power = Moc anten dla tego miejsca: { $power }
exoscanner-ui-conditions = Specjalne warunki skanu
exoscanner-ui-bands = Dane spektrograficzne
exoscanner-ui-point = Skan punktowy
exoscanner-ui-point-description = Pokazuje, co to za miejsce, i jego dane spektrograficzne.
exoscanner-ui-deep = Skan głęboki
exoscanner-ui-deep-description = Pokazuje ślady tego, co można znaleźć na miejscu.

exoscanner-scan-wide = Skan szeroki
exoscanner-scan-point = Skan punktowy: { $site }
exoscanner-scan-deep = Skan głęboki: { $site }

exoscanner-condition-nebula = Mgławica: miejsce leży w wyjątkowo gęstej mgławicy. Żeby ograniczyć szum, rozstaw anteny co najmniej 15 kratek od siebie.
exoscanner-condition-pulsar = Pulsar: pulsar w pobliżu miejsca wymaga osłonięcia anten przed szumem elektromagnetycznym. Upewnij się, że w promieniu 2 kratek od anteny nie pracują inne maszyny.
exoscanner-condition-asteroid-belt = Pas asteroid: zasłania linię widzenia między stacją a miejscem. Postaw anteny poza stacją.
exoscanner-condition-black-hole = Czarna dziura: czarna dziura w tle wymaga precyzyjnego ustawienia punktu skanu. Otocz każdą antenę co najmniej 7 ścianami.
exoscanner-condition-easy = Łatwy skan: moc wszystkich anten jest podwojona.

## Komenda

cmd-exodroneadventure-desc = Tworzy obok stacji miejsce z wybraną przygodą dla drona.
cmd-exodroneadventure-help = Użycie: exodroneadventure <przygoda>
cmd-exodroneadventure-hint = <przygoda>
cmd-exodroneadventure-success = Utworzono miejsce: { $site }.
