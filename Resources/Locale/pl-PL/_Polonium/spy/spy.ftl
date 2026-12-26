# Rola

roles-antag-spy-name = Szpieg
roles-antag-spy-objective = Wykonuj zlecenia z uplinku w PDA. Skanuj nim przedmioty, maszyny i ludzi, odbieraj za to nagrody i realizuj swoje cele.
role-subtype-spy = Szpieg
objective-issuer-spy = [color=#c9302c]Zleceniodawca szpiega[/color]
guide-entry-spies = Szpiedzy
store-category-spy-rewards = Nagrody szpiega

spy-role-greeting =
    Jesteś szpiegiem!
    Nieznany zleceniodawca płaci sprzętem za rzeczy ze stacji. Na liście zleceń masz przedmioty, maszyny, dokumenty, a nawet części ludzi.
    Podejdź do celu i zeskanuj go swoim PDA. Cel zniknie, a w PDA będzie czekać nagroda.
    Inni szpiedzy widzą tę samą listę. Kto pierwszy zeskanuje cel, ten dostaje nagrodę.
spy-role-greeting-uplink = Uplink jest w twoim PDA, w zakładce ustawień.
spy-role-greeting-no-uplink = Nie masz przy sobie PDA. Zdobądź dowolne i wybierz z jego menu pod prawym przyciskiem myszy „Przerób na uplink szpiega”.
spy-role-briefing = Zlecenia znajdziesz w swoim PDA, w ustawieniach. Zeskanuj cel tym PDA, żeby go zabrać i dostać nagrodę. Stracony uplink odtworzysz w dowolnym innym PDA przez menu pod prawym przyciskiem myszy.

spy-round-end-agent-name = szpieg
spy-round-end-claimed =
    { $count ->
        [0] { $name }: brak wykonanych zleceń.
        [one] { $name }: { $count } wykonane zlecenie. Nagroda: { $rewards }.
        [few] { $name }: { $count } wykonane zlecenia. Nagrody: { $rewards }.
       *[other] { $name }: { $count } wykonanych zleceń. Nagrody: { $rewards }.
    }

admin-verb-text-make-spy = Zrób Szpiega
admin-verb-make-spy = Zamień cel w Szpiega.
cmd-spyrefresh-desc = Od razu losuje nową listę zleceń szpiegów.
cmd-spyrefresh-help = Użycie: spyrefresh
cmd-spyrefresh-done = Odświeżone listy zleceń: { $count }.

# Uplink

spy-uplink-pda-button = Uplink szpiega
spy-uplink-pda-button-description = Lista zleceń i nagrody do odebrania
spy-uplink-title = Uplink szpiega
spy-uplink-footer = Zostaw po sobie puste miejsce.
spy-uplink-tab-bounties = Zlecenia
spy-uplink-tab-rewards = Nagrody ({ $count })
spy-uplink-refresh-time = Nowe zlecenia za { $time }
spy-uplink-no-rewards = Żadna nagroda nie czeka na odbiór.
spy-uplink-reward = [bold]Nagroda:[/bold] { $reward }
spy-uplink-collect = Odbierz
spy-uplink-status-claimed = Wykonane
spy-uplink-status-blocked = Nie dla ciebie
spy-uplink-difficulty-easy = Łatwe
spy-uplink-difficulty-medium = Średnie
spy-uplink-difficulty-hard = Trudne

spy-uplink-examine = [color=#c9302c]To twój uplink. Lista zleceń jest w ustawieniach tego PDA.[/color]
spy-uplink-verb-scan = Zeskanuj uplinkiem
spy-uplink-verb-make = Przerób na uplink szpiega
spy-uplink-made = To PDA jest teraz twoim uplinkiem.

spy-uplink-scan-done = Zlecenie wykonane. Do odebrania: { $reward }.
spy-uplink-scan-wrong-target = Tego nie ma na liście zleceń: { $target }.
spy-uplink-scan-expired = Tego zlecenia już nie ma na liście.
spy-uplink-scan-claimed = To zlecenie ktoś już wykonał.
spy-uplink-scan-blocked = Tego zlecenia nie możesz przyjąć.
spy-uplink-scan-has-mind = Uplink nie zabierze kogoś, kto ma własny rozum.
spy-uplink-scan-not-helpless = Ta osoba musi być bezbronna: nieprzytomna, ogłuszona, uśpiona albo skuta.
spy-uplink-scan-photo-dead = Na zdjęciu ta osoba musi być żywa.
spy-uplink-scan-photo-place = To zdjęcie zrobiono w złym miejscu.
spy-uplink-victim = Czujesz, że czegoś ci brakuje: { $item }!

# Zlecenia

spy-bounty-item-name = Przedmiot: { $item }
spy-bounty-item-desc = Znajdź na stacji i zeskanuj: { $item }. Nie liczy się, do kogo należy.
spy-bounty-machine-name = Urządzenie: { $machine }
spy-bounty-machine-desc = Zeskanuj: { $machine }. Miejsce: { $place }. Zaliczy się każde takie urządzenie stamtąd, nawet jeśli ktoś je przeniesie.
spy-bounty-belonging-name = { $item }, właściciel: { $person }
spy-bounty-belonging-desc = Zeskanuj tę rzecz albo jej bezbronnego właściciela. { $person }, stanowisko: { $job }.
spy-bounty-organ-name = { $organ }, właściciel: { $person }
spy-bounty-organ-desc = Zeskanuj bezbronnego właściciela albo samą odciętą część. { $person }, stanowisko: { $job }.
spy-bounty-photo-name = Zdjęcie: { $person }
spy-bounty-photo-desc = Zrób tej osobie zdjęcie, póki żyje, i zeskanuj je. Celuj aparatem prosto w nią. Stanowisko: { $job }. Kopia z faksu się nie liczy.
spy-bounty-photo-place-desc = Zrób tej osobie zdjęcie, póki żyje, i zeskanuj je. Celuj aparatem prosto w nią. Stanowisko: { $job }. Miejsce: { $place }. Kopia z faksu się nie liczy.

spy-photo-place-command = obszar dowództwa (mostek, biura, skarbiec)
spy-photo-place-security = Dział Ochrony
spy-photo-place-engineering = Dział Inżynierii
spy-photo-place-medical = Dział Medyczny
spy-photo-place-science = Dział Badań i Rozwoju
spy-photo-place-cargo = Dział Zaopatrzenia
