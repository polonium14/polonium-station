chat-radio-abductor = Statek-matka

role-subtype-abductor = Porywacz

roles-antag-abductor-lone-name = Samotny porywacz
roles-antag-abductor-scientist-name = Naukowiec porywaczy
roles-antag-abductor-agent-name = Agent porywaczy
roles-antag-abductor-objective = Porywaj członków załogi, badaj ich na swoim statku i odsyłaj z powrotem na stację.
abductor-round-end-agent-name = porywacz

ghost-role-information-abductor-lone-name = Samotny porywacz
ghost-role-information-abductor-lone-description = Pracujesz dla Wydziału Sondowania. Porywasz członków załogi, badasz ich na swoim statku i odsyłasz z powrotem na stację.
ghost-role-information-abductor-lone-rules = Jesteś [color={ role-type-solo-antagonist-color }][bold]{ role-type-solo-antagonist-name }[/bold][/color]. Liczą się dla ciebie okazy, więc nie niszcz stacji.
ghost-role-information-abductor-scientist-name = Naukowiec porywaczy
ghost-role-information-abductor-scientist-description = Prowadzisz badania Wydziału Sondowania na pokładzie statku i operujesz okazy dostarczone przez agenta.
ghost-role-information-abductor-agent-name = Agent porywaczy
ghost-role-information-abductor-agent-description = Zdobywasz okazy dla Wydziału Sondowania. Schodzisz na stację i dostarczasz członków załogi naukowcowi na statek.
ghost-role-information-abductor-team-rules = Jesteś [color={ role-type-team-antagonist-color }][bold]{ role-type-team-antagonist-name }[/bold][/color]. Współpracuj z drugim porywaczem. Liczą się dla was okazy, więc nie niszczcie stacji.

name-format-abductor-lone = Badacz { $part0 }
name-format-abductor-scientist = Naukowiec { $part0 }
name-format-abductor-agent = Agent { $part0 }

names-abductor-designation-1 = Alfa
names-abductor-designation-2 = Beta
names-abductor-designation-3 = Gamma
names-abductor-designation-4 = Delta
names-abductor-designation-5 = Epsilon
names-abductor-designation-6 = Dzeta
names-abductor-designation-7 = Eta
names-abductor-designation-8 = Theta
names-abductor-designation-9 = Jota
names-abductor-designation-10 = Kappa
names-abductor-designation-11 = Lambda
names-abductor-designation-12 = Omikron

abductor-unfamiliar = Nie masz pojęcia, jak to działa.

abductor-baton-mode = Tryb pałki: { $mode }.
abductor-baton-examine = Tryb pałki: [color=#ff0099]{ $mode }[/color].
abductor-baton-mode-stun = ogłuszanie
abductor-baton-mode-sleep = usypianie
abductor-baton-mode-cuff = kajdanki
abductor-baton-mode-mark = znacznik
abductor-baton-sleep-needs-subdued = Usypianie działa tylko na obezwładniony okaz.
abductor-baton-sleep-progress = Okaz słabnie: { $hits } z { $needed }.
abductor-baton-mark-needs-subdued = Znacznik można założyć tylko obezwładnionemu okazowi.
abductor-baton-cannot-cuff = Tego okazu nie da się skuć.
abductor-baton-marked = Znacznik założony: { $target }.

abductor-no-telepad = Telepad nie odpowiada.
abductor-retrieve-no-mark = Żaden okaz nie ma znacznika.
abductor-retrieve-blocked = Okaz musi być obezwładniony i nie może być przypięty ani zamknięty.
abductor-release-set = Punkt zwrotu ustawiony.
abductor-landing-blocked = Tu nie da się wylądować. Miejsce musi być wolne i widoczne dla kamer stacji.
abductor-teleport-buckled = Najpierw trzeba się odpiąć.
abductor-observation-read-only = Konsolą steruje już ktoś inny. Widzisz kamery, ale niczego stąd nie uruchomisz.
abductor-observation-no-signal = Brak obrazu ze stacji.

abductor-chamber-empty = Komora jest pusta.
abductor-chamber-returned = Budzisz się z bólem głowy. Ostatnie minuty zniknęły z pamięci.
abductor-console-status = Zbadane okazy: { $experiments }. Kredyty: { $credits }.
abductor-console-hypothesis = Bieżąca hipoteza: [color=#ff0099]{ $hypothesis }[/color]. Potwierdzone: { $confirmed }.
abductor-console-hypothesis-pending = Kurator przygotowuje następną hipotezę. Potwierdzone: { $confirmed }.

abductor-pulse-no-specimen = Pod okiem nie ma okazu z czynnym gruczołem. Miejsce musi być widoczne dla kamer stacji.
abductor-pulse-recharging = Ten gruczoł nie odpoczął jeszcze po ostatnim impulsie.
abductor-pulse-passive = Gruczoł odebrał impuls, ale ten typ działa stale i nie ma czego wyzwolić.
abductor-pulse-felt = Coś w twojej piersi drga i na moment rozbłyska.
abductor-pulse-seen = Spod ubrania bije na moment różowe światło.

abductor-hypothesis-unmet = Impuls wysłany, ale warunki hipotezy nie zostały spełnione.
abductor-hypothesis-drop-verb = Odrzuć hipotezę
abductor-hypothesis-drop-too-soon = Hipotezę można odrzucić pięć minut po jej otrzymaniu.

abductor-swap-verb = Zamień umysły okazów
abductor-swap-not-authorised = Komora odmawia. Zamiana umysłów wymaga hipotezy, która na nią pozwala.
abductor-swap-same-department = Kurator wymaga okazów z różnych działów.
abductor-swap-no-pair = Potrzebne są dwa żywe okazy z rejestru: jeden w komorze, drugi na pokładzie.
abductor-swap-briefing = Budzisz się w cudzym ciele, w twoim chodzi teraz ktoś inny. Za około { $minutes } min wszystko wróci na miejsce. To ciało nie jest twoje i jego właściciel po nie wróci.
abductor-swap-ended = Świat szarpie tobą i znów patrzysz własnymi oczami.

abductor-verdict-title = [color=#ff0099][bold]Werdykt Kuratora Wydziału Sondowania[/bold][/color]
abductor-verdict-register = { $experiments ->
        [0] Rejestr pozostał pusty.
       *[other] Okazy w rejestrze: { $experiments }, w tym zamknięte bez zarzutu: { $clean }.
    }
abductor-verdict-hypotheses = Potwierdzone hipotezy: { $hypotheses }. Impulsy wysłane do gruczołów: { $pulses }.
abductor-verdict-swaps-intact = Zamienione umysły wróciły do żywych ciał. Gatunek jest wymienny bardziej, niż sam twierdzi.
abductor-verdict-swaps-lost = Po zamianie umysłów nie każde ciało doczekało zwrotu. Gatunek źle pilnuje cudzej własności.
abductor-verdict-resonance = Rezonans gruczołów doprowadzono do końca. Reakcja stada na bodziec zbiorowy została zapisana w całości.
abductor-verdict-undisturbed = Załoga stacji nie odnalazła statku ani badaczy. Zmysł obserwacji: niski.
abductor-verdict-boarded = Załoga stacji dotarła na pokład statku. Ciekawość i upór: wysokie.
abductor-verdict-crew-lost = Zespół badawczy nie przeżył kontaktu z załogą stacji. Agresja: wysoka.
abductor-verdict-ship-lost = Statek badawczy został zniszczony. Agresja: bardzo wysoka, sprzęt do odpisania.
abductor-verdict-recommend-nothing = Zalecenie: brak danych, zespół wraca na szkolenie.
abductor-verdict-recommend-distance = Zalecenie: dalsze badania prowadzić z większej odległości.
abductor-verdict-recommend-continue = Zalecenie: kontynuować sondowanie, materiał jest obiecujący.
abductor-verdict-recommend-expand = Zalecenie: rozszerzyć program, gatunek dobrze reaguje na bodźce.
abductor-verdict-recommend-permanent = Zalecenie: objąć sektor stałym programem badań.

abductor-gland-research-dormant = Ten gruczoł nigdy nie pracował w żywym ciele. Serwer nie znajduje w nim żadnych danych.
abductor-gland-research-done = Serwer odczytuje gruczoł i zyskuje { $points } pkt badań. Z gruczołu zostaje popiół.
abductor-gland-popup-egg = Coś przesuwa się w twoim brzuchu. Na ziemię spada jajko.
abductor-gland-popup-scram = Świat przeskakuje o kilka klatek.
abductor-gland-popup-gravity = Coś w twojej piersi ciągnie wszystko do siebie.
abductor-gland-popup-flash = Spod twojej skóry bije oślepiające światło!
abductor-gland-popup-smoke = Z twoich porów zaczyna się unosić dym.
abductor-gland-popup-sleepgas = Z twoich ust wydobywa się słodkawy gaz.
abductor-gland-popup-arcs = Po twojej skórze przeskakują iskry!
abductor-gland-popup-swap = Stoisz nagle w zupełnie innym miejscu.
abductor-gland-popup-emp = Coś w twojej piersi wysyła niewidzialną falę. Elektronika wokół gaśnie.
abductor-gland-popup-slime = Zwracasz coś żywego. Ma bardzo zły humor.
abductor-gland-popup-spiders = Coś chodzi pod twoją skórą. Małe pająki wychodzą na zewnątrz.
abductor-gland-popup-creature-call = Z twojego gardła wyrywa się cudzy głos.
abductor-gland-popup-outburst = Język wymyka ci się spod kontroli.

abductor-gland-call-cow = przeciągle muczy.
abductor-gland-call-dog = szczeka na całe gardło.
abductor-gland-call-cat = żałośnie miauczy.
abductor-gland-call-sheep = beczy drżącym głosem.
abductor-gland-call-goat = uparcie meczy.
abductor-gland-call-pig = chrząka z zadowoleniem.
abductor-gland-call-chicken = gdacze jak kura nad jajkiem.
abductor-gland-call-duck = głośno kwacze.
abductor-gland-call-goose = gęga ostrzegawczo.
abductor-gland-call-frog = rechocze jak żaba.
abductor-gland-call-snake = syczy przez zęby jak wąż.
abductor-gland-call-mouse = cienko piszczy jak mysz.
abductor-gland-call-bear = ryczy niczym niedźwiedź.
abductor-gland-call-monkey = wrzeszczy jak małpa.
abductor-gland-call-parrot = skrzeczy jak papuga.
abductor-gland-call-maupa = drze ryja jak maupa.
abductor-gland-call-zombie = jęczy przeciągle: "maaazg..."

objective-issuer-abductor = [color=#ff0099]Wydział Sondowania[/color]
objective-abductor-experiments-title = Uzupełnij rejestr
objective-abductor-experiments-description = Okaz ma wrócić na stację żywy i z gruczołem zamiast serca. Liczba okazów do zbadania: { $count }.

store-abductor-name = Katalog Wydziału Sondowania
store-category-abductor-equipment = Sprzęt
store-currency-display-abductor-credit = KR
store-abductor-cow-name = Krowa z pszenicą
store-abductor-cow-desc = Żywa krowa i zapas pszenicy, dostarczone na telepad. Wydział nie pyta, po co.
store-abductor-chem-kit-name = Zestaw do budowy dozownika środków chemicznych
store-abductor-chem-kit-desc = Torba z płytką, materiałami i narzędziami. Złożenie maszyny należy do ciebie.

guide-entry-abductors = Porywacze

abductor-drive-ui-title = Napęd statku
abductor-drive-ui-charge = Ładunek
abductor-drive-ui-charge-value = { $charge } / { $max }
abductor-drive-ui-flow = Gruczoły: +{ $income }/min. Maskowanie: -{ $drain }/min.
abductor-drive-ui-flow-uncloaked = Gruczoły: +{ $income }/min. Maskowanie: wyłączone.
abductor-drive-ui-cloak-on = Statek jest ukryty przed radarami.
abductor-drive-ui-cloak-off = Statek jest widoczny na radarach.
abductor-drive-ui-cloak-enable = Włącz maskowanie
abductor-drive-ui-cloak-disable = Wyłącz maskowanie
abductor-drive-ui-jump = Skok ({ $cost })
abductor-drive-ui-jump-ready = Napęd jest gotowy do skoku.
abductor-drive-ui-jump-cooldown = Napęd stygnie jeszcze { $seconds } s.
abductor-drive-ui-jump-flight = Statek jest w skoku.
abductor-drive-ui-jump-no-charge = Za mało ładunku na skok.
abductor-drive-ui-credits = Kredyty statku: { $credits }
abductor-drive-ui-burn = Spal kredyt (+{ $charge })
abductor-drive-ui-resonance = Rezonans ({ $cost })
abductor-drive-ui-resonance-ready = Napęd jest gotowy do rezonansu.
abductor-drive-ui-resonance-no-charge = Rezonans wymaga { $cost } ładunku.
abductor-drive-ui-resonance-running = Rezonans trwa jeszcze { $seconds } s.
abductor-drive-in-flight = Statek jest w skoku.
abductor-drive-cooling = Napęd jeszcze stygnie po poprzednim skoku.
abductor-drive-no-charge = Za mało ładunku.
abductor-drive-no-destination = Napęd nie znalazł wolnego miejsca na wyjście ze skoku.
abductor-drive-full = Napęd nie przyjmie więcej ładunku.
abductor-drive-no-credits = Statek nie ma kredytów.
abductor-drive-resonating = Napęd jest zajęty rezonansem.
abductor-drive-resonance-locked = Kurator nie czeka teraz na rezonans.
abductor-drive-resonance-no-carriers = Na stacji nie ma żadnego czynnego gruczołu.
abductor-drive-resonance-announcement = Czujniki dalekiego zasięgu wykryły silny sygnał z niezidentyfikowanego obiektu w pobliżu stacji. Sygnał pobudza obce narządy w ciałach części załogi.
abductor-drive-resonance-end-announcement = Sygnał z obiektu w pobliżu stacji ustał.
abductor-drive-announcement = Czujniki dalekiego zasięgu wykryły w pobliżu stacji niezidentyfikowany obiekt.
