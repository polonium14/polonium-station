## Maszyna

patient-intake-verb-on = Włącz
patient-intake-verb-off = Wyłącz
patient-intake-verb-missing = Zgłoś zaginięcie pacjenta

patient-intake-popup-on = Bluespace NFZ uruchamia się.
patient-intake-popup-off = Bluespace NFZ wyłącza się.
patient-intake-popup-access = Brak dostępu! Do włączenia potrzebny jest dostęp medyczny.
patient-intake-popup-missing-access = Brak dostępu! Może to zrobić tylko ordynator albo kapitan.
patient-intake-popup-mind = Szuflada się nie zamknie! Leży na niej członek załogi.
patient-intake-popup-no-patient = Szuflada się nie zamknie! Do środka może trafić tylko ciało przydzielonego pacjenta.

patient-intake-examine-running = [color=green]Przyjmuje zlecenia[/color].
patient-intake-examine-stopped = [color=red]Nie przyjmuje zleceń[/color].
patient-intake-examine-case = Aktywne zlecenie: {$case}.
patient-intake-examine-time = Zostało około {$minutes} min.
patient-intake-examine-overdue = [color=red]Limit czasu minął.[/color]
patient-intake-examine-stasis = [color=lightblue]Jeszcze {$seconds} s stazy: metabolizm i leki działają wolniej.[/color]

patient-intake-examine-fit = [color=green]Gotowość do wypisu.[/color]
patient-intake-examine-unfit = [color=red]Nie nadaje się do wypisu:[/color]
patient-intake-examine-line = - {$line}

patient-intake-radio-warning = Bluespace NFZ: na pacjenta {$name} zostało {$minutes} min. Potem wypłata zacznie maleć.
patient-intake-radio-warning-debit = Bluespace NFZ: na pacjenta {$name} zostało {$minutes} min. Potem obciążymy konto działu.
patient-intake-radio-arrived = Bluespace NFZ: przybył pacjent {$name} ({$case}{ $total ->
    [1] {""}
   *[other] , pacjent {$patient} z {$total}
}).
patient-intake-radio-finished = Bluespace NFZ: przyjęcie ({$case}) zakończone! Przelano {$amount} spesos do budżetu medycznego.
patient-intake-radio-finished-debit = Bluespace NFZ: przyjęcie ({$case}) zakończone, budżet medyczny został obciążony kwotą {$amount} spesos.

patient-intake-round-end-header = [bold]Bluespace NFZ[/bold]
patient-intake-round-end-line = - zamknięte zlecenia Bluespace NFZ™: {$cases}! Udało się zarobić {$amount} spesos
patient-intake-round-end-line-loss = - zamknięte zlecenia Bluespace NFZ™: {$cases}. Budżet medyczny stracił {$amount} spesos

## Rodzaje zleceń

patient-intake-case-easy = Rutynowe
patient-intake-case-medium = Standardowe
patient-intake-case-hard = Skomplikowane
patient-intake-case-timed = Zlecenie pilne
patient-intake-case-super-hard = Zlecenie krytyczne
patient-intake-case-mass-casualty = Zdarzenie masowe
patient-intake-case-request = Życzenie pacjenta
patient-intake-case-carp-attack = Atak kosmicznych karpi
patient-intake-case-burn-ward = Oddział oparzeń
patient-intake-case-workplace-accident = Wypadek przy pracy

## Karta pacjenta

patient-intake-file-name = karta pacjenta: {$name}
patient-intake-doc-header = { "[color=#50afbf][mono]█▄ █ ▀█▀[/mono]    [head=2]" }{$title}{ "[/head][/color]" }
    { "[color=#50afbf][mono]█ ▀█  █[/mono]     [head=3]Sektor: " }{$station} | NFZ-MED{ "[/head][/color]" }
    ==============================================
    { "[bold]Data:[/bold] " }{$date}
    { "[bold]Nadawca:[/bold] " }Bluespace NFZ
    { "[bold]Rodzaj zlecenia:[/bold] " }{$case}
    ==============================================
patient-intake-doc-footer = { "[mono]▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄▄[/mono]" }
    { "[mono]▄▄  ▄▄   ▄▄▄▄     ▄▄▄▄▄▄         ▄▄[/mono]" }
    { "[italic]Miejsce na pieczątkę:[/italic]" }
patient-intake-doc-item = {$index}. {$line}

patient-intake-file-title = Skierowanie do leczenia
patient-intake-file-identity = - [bold]Tożsamość pacjenta:[/bold] {$name}
patient-intake-file-patient = - [bold]Gatunek:[/bold] {$species}
patient-intake-file-internals = - [color=orange]Pacjent oddycha tylko z wydanej butli: pilnuj, żeby była podłączona, i w porę ją napełnij albo wymień.[/color]
patient-intake-file-deadline = - [bold]Limit czasu:[/bold] {$minutes} min
patient-intake-file-deadline-hard = - [bold]Limit czasu:[/bold] {$minutes} min [color=orange](opóźnienia obciążą budżet medyczny!)[/color]
patient-intake-file-payout = - [bold]Wynagrodzenie:[/bold] do {$amount} spesos
patient-intake-file-mass = To zlecenie obejmuje {$count} pacjentów. Przybywają pojedynczo: wyjmij pacjenta i zamknij pustą szufladę, aby przyjąć kolejnego. Każdego oddaj osobno.
patient-intake-file-issues = - [bold]Rozpoznanie:[/bold]
patient-intake-file-symptoms = - [bold]Zgłaszane objawy:[/bold]
patient-intake-file-gear = - [bold]Rzeczy osobiste:[/bold]

## Pokwitowanie

patient-intake-receipt-name = pokwitowanie Bluespace NFZ
patient-intake-receipt-title = Rozliczenie zlecenia
patient-intake-receipt-pass = {$name}: [color=green]wynik pozytywny[/color], {$amount} spesos.
patient-intake-receipt-pass-late = {$name}: [color=green]wynik pozytywny[/color], ale [color=yellow]po terminie[/color], {$amount} spesos.
patient-intake-receipt-fail = {$name}: [color=red]leczenie niezakończone[/color], bez zapłaty.
patient-intake-receipt-dead = {$name}: [color=red]zgon przed oddaniem[/color], obciążenie {$amount} spesos.
patient-intake-receipt-late = {$name}: [color=red]oddanie po terminie[/color], obciążenie {$amount} spesos.
patient-intake-receipt-gibbed = {$name}: [color=red]ciało zniszczone[/color], obciążenie {$amount} spesos.
patient-intake-receipt-destroyed = {$name}: [color=red]ciało utracone[/color], obciążenie {$amount} spesos.
patient-intake-receipt-mind = {$name}: [color=red]ciało przejęte[/color], obciążenie {$amount} spesos.
patient-intake-receipt-missing = Zlecenie zgłoszone jako zaginione, obciążenie {$amount} spesos.
patient-intake-receipt-expired = Zlecenie przepadło: skończył się czas na jego realizację. Obciążenie: {$amount} spesos.
patient-intake-receipt-gear = - Brak rzeczy osobistych (sztuk: {$count}): -{$amount} spesos ({$percent}%)
patient-intake-receipt-time = - Czas: {$time} (limit {$limit} min)
patient-intake-receipt-time-unopened = - Czas: szuflada nie została otwarta
patient-intake-receipt-base = - Stawka podstawowa: {$amount} spesos
patient-intake-receipt-time-cut = - Kara za czas: -{$amount} spesos
patient-intake-receipt-total = [bold]Razem: {$amount} spesos.[/bold]
patient-intake-receipt-bonus = - Premia {$percent}%, {$name}: {$amount} spesos na konto osobiste
patient-intake-receipt-bonus-kept = - Premia, {$name}: {$amount} spesos zostaje w dziale (brak aktywnego konta osobistego)
patient-intake-receipt-bonus-none = - Bez premii dla personelu: zlecenie rozliczone na minusie

## Niezaliczone

patient-intake-failure-dead = Pacjent nie żyje
patient-intake-failure-damage = Ciało wciąż uszkodzone
patient-intake-failure-limbdamage = {$part}: obrażenia
patient-intake-failure-organdamage = {$part}: uszkodzenie narządu
patient-intake-failure-trauma = {$part}: uraz
patient-intake-failure-bleeding = Krwawienie
patient-intake-failure-missingpart = Brak: {$part}
patient-intake-failure-unfinishedsurgery = {$part}: niedokończona operacja
patient-intake-failure-cavityitem = {$part}: ciało obce w środku
patient-intake-failure-lowblood = Zbyt niski poziom krwi
patient-intake-failure-harmfulreagent = Szkodliwa substancja we krwi: {$part}
patient-intake-failure-blind = Uszkodzenia oczu
patient-intake-failure-requestnotdone = Narząd nie został wymieniony: {$part}

patient-intake-part-torso = tułów
patient-intake-part-head = głowa
patient-intake-part-armleft = lewa ręka
patient-intake-part-armright = prawa ręka
patient-intake-part-handleft = lewa dłoń
patient-intake-part-handright = prawa dłoń
patient-intake-part-legleft = lewa noga
patient-intake-part-legright = prawa noga
patient-intake-part-footleft = lewa stopa
patient-intake-part-footright = prawa stopa
patient-intake-part-brain = mózg
patient-intake-part-eyes = oczy
patient-intake-part-tongue = język
patient-intake-part-appendix = wyrostek
patient-intake-part-ears = uszy
patient-intake-part-lungs = płuca
patient-intake-part-heart = serce
patient-intake-part-stomach = żołądek
patient-intake-part-liver = wątroba
patient-intake-part-kidneys = nerki
patient-intake-part-lungleft = lewe płuco
patient-intake-part-lungright = prawe płuco
patient-intake-part-kidneyleft = lewa nerka
patient-intake-part-kidneyright = prawa nerka
patient-intake-part-spleen = śledziona
patient-intake-part-beak = dziób

## Dolegliwości

patient-intake-issue-bruising = Uraz tępy kończyny
patient-intake-symptom-bruising = Siniaki i ból
patient-intake-issue-crush = Ciężki uraz zmiażdżeniowy kończyny
patient-intake-symptom-crush = Przygniecenie ciężkim przedmiotem
patient-intake-issue-laceration = Głęboka rana cięta
patient-intake-symptom-laceration = Poważne skaleczenie
patient-intake-issue-puncture = Rana kłuta
patient-intake-symptom-puncture = Upadek na coś ostrego
patient-intake-issue-burn = Oparzenia
patient-intake-symptom-burn = Kontakt z gorącą powierzchnią
patient-intake-issue-severe-burn = Ciężkie oparzenia
patient-intake-symptom-severe-burn = Pożar
patient-intake-issue-frostbite = Odmrożenia
patient-intake-symptom-frostbite = Długi pobyt w chłodni
patient-intake-issue-fracture = Złamana kość
patient-intake-symptom-fracture = Upadek ze schodów, kończyna niesprawna
patient-intake-issue-organ = Uszkodzenie narządu wewnętrznego
patient-intake-symptom-organ = Ból brzucha po wypadku
patient-intake-issue-eye-trauma = Uraz oka
patient-intake-symptom-eye-trauma = Uderzenie w głowę
patient-intake-issue-foreign-body = Ciało obce w klatce piersiowej
patient-intake-symptom-foreign-body = Ucisk w klatce piersiowej, „coś tam jest”
patient-intake-issue-poisoning = Zatrucie toksyną
patient-intake-symptom-poisoning = Mdłości po zjedzeniu czegoś dziwnego
patient-intake-issue-carp-poisoning = Zatrucie karpiotoksyną
patient-intake-symptom-carp-poisoning = Źle przyrządzona ryba
patient-intake-issue-blood-loss = Utrata krwi z rany
patient-intake-symptom-blood-loss = Bladość, zawroty głowy, duża utrata krwi
patient-intake-issue-blind = Uszkodzenie oczu
patient-intake-symptom-blind = Nieostre widzenie
patient-intake-issue-missing-organ = Brak narządu wewnętrznego: {$part}
patient-intake-symptom-missing-organ = Ofiara kradzieży narządu
patient-intake-issue-missing-extremity = Brak dłoni lub stopy: {$part}
patient-intake-symptom-missing-extremity = Utrata dłoni lub stopy w wypadku
patient-intake-issue-missing-limb = Brak ręki lub nogi: {$part}
patient-intake-symptom-missing-limb = Utrata kończyny w wypadku
patient-intake-issue-replace-eyes = Prośba o nowe oczy (przeszczep)
patient-intake-issue-replace-liver = Prośba o przeszczep wątroby
patient-intake-issue-replace-lungs = Prośba o przeszczep płuc
patient-intake-issue-replace-spleen = Prośba o przeszczep śledziony
patient-intake-issue-prosthesis = Prośba o protezę: {$part}

## Łączenie urządzeń

patient-intake-fax-sender = Bluespace NFZ

signal-port-name-patient-intake-fax = Faks
signal-port-description-patient-intake-fax = Wysyła karty pacjentów i pokwitowania do faksu.
signal-port-name-patient-intake-fax-receiver = Bluespace NFZ
signal-port-description-patient-intake-fax-receiver = Drukuje karty pacjentów i pokwitowania z Bluespace NFZ.

## Admin komendy

cmd-patientintake_start-desc = Kończy oczekiwanie na kolejne oferty Bluespace NFZ, więc pojawią się od razu.
cmd-patientintake_start-help = Użycie: patientintake_start <uid maszyny>
cmd-patientintake_start-arg-machine = <uid maszyny>
cmd-patientintake_start-no-machine = {$uid} nie jest maszyną Bluespace NFZ.
cmd-patientintake_start-done = Zakończono oczekiwanie. Oferty pojawią się, gdy maszyna będzie włączona i zasilana.

guide-entry-patient-intake = Bluespace NFZ

patient-intake-popup-use-console = Szufladę obsługuje się z konsoli Bluespace NFZ.
patient-intake-popup-console-access = Brak dostępu! Zlecenia przyjmuje tylko personel medyczny.
patient-intake-popup-staff = Za mało personelu klinicznego: to zlecenie wymaga { $count ->
    [one] {$count} osoby
   *[other] {$count} osób
}.
patient-intake-popup-tray-busy = Najpierw opróżnij szufladę: ktoś na niej leży.
patient-intake-popup-no-return = Na szufladzie nie ma pacjenta.
patient-intake-return-unfit = {$name} nie nadaje się do wypisu:

patient-intake-console-title = Bluespace NFZ
patient-intake-console-staff = Personel kliniczny: {$count}
patient-intake-console-next-offers = Nowe oferty za {$time}
patient-intake-console-offers = Oferty
patient-intake-console-no-offers = Na razie brak ofert.
patient-intake-console-offer-meta = {$minutes} min · {$patients} { $patients ->
    [one] pacjent
   *[other] pacjentów
} · min. obsada {$staff}
patient-intake-console-offer-locked = Za mało personelu klinicznego
patient-intake-console-offer-debit = Spóźnienie obciąża dział
patient-intake-console-card = Karta zlecenia NFZ
patient-intake-console-field-kind = Rodzaj
patient-intake-console-field-pay = Stawka
patient-intake-console-field-limit = Limit czasu
patient-intake-console-field-patients = Pacjenci
patient-intake-console-field-late = Za spóźnienie
patient-intake-console-symptoms = Zgłaszane objawy
patient-intake-console-minutes = {$minutes} min
patient-intake-console-late-pay = wypłata maleje do zera
patient-intake-console-late-debit = -{$amount} spesos z konta działu
patient-intake-console-stamp-open = Do realizacji
patient-intake-console-stamp-locked = Wstrzymane: brak obsady
patient-intake-console-reject = Odrzuć ofertę
patient-intake-console-accept = Przyjmij zlecenie
patient-intake-console-pay = {$amount} spesos
patient-intake-console-case-number = Zlecenie nr {$number}
patient-intake-console-patient = {$name} · {$species}
patient-intake-console-limit = Limit czasu: {$minutes} { $minutes ->
    [one] minuta
    [few] minuty
   *[other] minut
}
patient-intake-console-bullet = • {$line}
patient-intake-console-to-spawn = Kolejni pacjenci w drodze: {$count}
patient-intake-console-missing = Zgłoś zaginięcie (-{$amount} spesos)
patient-intake-console-return = Oddaj pacjenta
patient-intake-console-receipt = Pokwitowanie
patient-intake-console-receipt-shift = Zlecenia tej zmiany
patient-intake-console-history = {$number} {$case}
patient-intake-console-confirm-title = Oddać pacjenta mimo braków?
patient-intake-console-confirm-hint = Za pacjenta oddanego teraz nie będzie zapłaty. Szuflada się zamknie, a wszystko, co na niej leży, zniknie.
patient-intake-console-confirm-back = Wróć do leczenia
patient-intake-console-confirm-return = Oddaj mimo to
