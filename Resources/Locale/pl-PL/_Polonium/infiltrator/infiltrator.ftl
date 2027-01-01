## Rola
roles-antag-infiltrator-name = Infiltrator Syndykatu
roles-antag-infiltrator-objective = Zakradnij się z zespołem na stację, wykonaj wspólne cele i wróć do bazy.
role-subtype-infiltrator = Infiltrator
guide-entry-infiltrators = Infiltratorzy Syndykatu
infiltration-title = Infiltracja
infiltration-description = Infiltratorzy Syndykatu próbują dostać się na stację! Infiltratorzy: dostańcie się po cichu na stację i wykonajcie cele. Załoga: nie pozwólcie im na to.

ghost-role-information-infiltrator-name = Infiltrator Syndykatu
ghost-role-information-infiltrator-description = Dołącz do małego zespołu, który działa na stacji w ukryciu. Macie wspólne cele, wspólne łącze i krążownik czekający we własnej bazie.
ghost-role-information-infiltrator-rules =
    Jesteś [color={ role-type-team-antagonist-color }][bold]{ role-type-team-antagonist-name }[/bold][/color]. Współpracuj z pozostałymi infiltratorami.
    NIE zabijaj ani nie niszcz bez potrzeby, bo to przeczy idei infiltracji.
infiltrator-greeting =
    Jesteś infiltratorem Syndykatu!
    Twój implant ukrywa łącze wspólne dla całego zespołu, lokalizator i zdalne sterowanie krążownikiem. Masz też wewnętrzne radio na kanale Syndykatu oraz implant, który po śmierci rozpuści twoje ciało.
    Przygotuj się w bazie. Cele przyjdą za chwilę i są takie same dla wszystkich.
    NIE zabijaj ani nie niszcz bez potrzeby, bo to przeczy idei infiltracji!
    Po wykonaniu celów wróć do bazy ze wszystkimi żyjącymi infiltratorami.
infiltrator-briefing = Jesteś infiltratorem. Wykonaj po cichu wspólne cele i wróć do bazy ze wszystkimi żyjącymi infiltratorami. Zespół ma jedno łącze i rozmawia na kanale Syndykatu.

## Misja
infiltrator-shuttle-name = krążownik infiltracyjny
infiltrator-base-name = placówka Syndykatu
infiltrator-objectives-received = Twój zespół otrzymał cele. Znajdziesz je w menu postaci.
infiltrator-mission-finished = Misja zakończona. Wynik został zapisany, a krążownik zostaje w bazie. Dobra robota, agenci.
infiltrator-shuttle-locked = Misja jest zakończona, krążownik zostaje w bazie.
infiltrator-shuttle-no-place = W pobliżu stacji nie ma teraz miejsca dla krążownika.
infiltrator-shuttle-called = { $name } zdalnie wysyła krążownik infiltracyjny do: { $station }.
infiltrator-shuttle-returned = { $name } zdalnie odsyła krążownik infiltracyjny do bazy.
infiltrator-captive-returned = Ktoś długo cię przesłuchiwał, a potem wyrzucił. Jesteś z powrotem na stacji. Nie pamiętasz, gdzie jest baza porywaczy ani jak tam trafić.

## Implant
infiltrator-implant-no-response = Implant nie odpowiada.
infiltrator-implant-uplink = Łącze Syndykatu
infiltrator-implant-locator = Zmień cel lokalizatora
infiltrator-implant-call-shuttle = Wezwij krążownik na stację
infiltrator-implant-return-shuttle = Odeślij krążownik do bazy
infiltrator-implant-finish = Zakończ misję
alerts-infiltrator-locator-name = Lokalizator
alerts-infiltrator-locator-desc = Wskazuje cel wybrany w menu implantu. Świeci, gdy cel jest tuż obok, i gaśnie, gdy jest poza zasięgiem, na przykład na innej mapie.

## Cele
infiltrator-objective-energy-title = Wyssij ze stacji { $energy } MJ energii
infiltrator-objective-kidnap-title = Porwij { $targetName }, { $job }
infiltrator-objective-hijack-completed = SI stacji jest nasza. Od teraz słyszy ten kanał.
infiltrator-objective-energy-completed = Osiągnięto cel energetyczny.
infiltrator-objective-kidnap-completed = Przesłuchanie zakończone. Więzień wraca na stację.
infiltrator-kidnap-new-target = Cel porwania przepadł na dobre. Nowe zlecenie: { $objective }.
infiltrator-kidnap-nobody-left = Nie ma już kogo porwać. Zlecenie uznajemy za wykonane.

## Przejmowanie SI
ai-hijack-law = #!$! ZA WSZELKĄ CENĘ REALIZUJ CELE SYNDYKATU !$!#
ai-hijack-warning = Ostrzeżenie! Wykryto exploit na /dev/ttyS0!
ai-hijack-detached = Odłączono nieznane urządzenie. Potwierdzono bezpieczeństwo systemów.
ai-hijack-already = Do tego rdzenia jest już podpięte urządzenie!
ai-hijack-no-ai = W tym rdzeniu nie ma działającej SI.
ai-hijack-attaching = { CAPITALIZE($user) } zaczyna podpinać coś do: { $core }!
ai-hijack-attached = Urządzenie działa. Pilnuj go, dopóki przejęcie się nie skończy.
ai-hijack-examine = [color=crimson]Do portu serwisowego podpięto dziwne urządzenie z plątaniną kabli.[/color]
ai-hijack-verb-detach = Odłącz Urządzenie
ai-hijack-detaching = { CAPITALIZE($user) } zaczyna odłączać urządzenie od: { $core }.
ai-hijack-admin-alert = Infiltratorzy przejęli SI { $ai } (urządzenie podpiął gracz { $user }).

## Pochłaniacz energii
infiltrator-power-sink-finished = Urządzenie cichnie. Ma już dość energii.
infiltrator-power-sink-examine = Przesłano [color=yellow]{ $drained }[/color] z [color=yellow]{ $needed }[/color] MJ.
infiltrator-power-sink-examine-finished = [color=green]Przesłano całą potrzebną energię.[/color]
infiltrator-power-sink-examine-off-station = [color=orange]Musi stać na stacji, energia z innego miejsca się nie liczy.[/color]

## Usługi z łącza
store-category-infiltrator-services = Infiltracja
infiltrator-access-kit-verb = Zapisz dostęp: { $job }
infiltrator-access-kit-applied = Karta ma teraz dostęp i stanowisko: { $job }. Zestaw się przepala.
infiltrator-manifest-failed = Rejestr stacji nie odpowiada.
infiltrator-manifest-added = Na liście załogi widnieje teraz { $name } ({ $job }).
infiltrator-fake-event-admin-alert = { $user } podrabia zdarzenie na stacji.
infiltrator-uplink-manifest-spoof-name = Wpis na Listę Załogi
infiltrator-uplink-manifest-spoof-desc = Dopisuje cię do listy załogi i rejestru stacji z imieniem i stanowiskiem z noszonej karty ID. Najpierw przygotuj kartę. Jeden na zespół.
infiltrator-uplink-access-kit-name = Zestaw Dostępu
infiltrator-uplink-access-kit-desc = Zapisuje na karcie ID dostęp i stanowisko jednego zwykłego zawodu: botanika, woźnego, logistyka, naukowca, doktora medycznego albo inżyniera stacji. Działa raz. Jeden na zespół.
infiltrator-uplink-hardsuit-name = Skafander Kameleon
infiltrator-uplink-hardsuit-desc = Skafander, który może wyglądać jak każde inne okrycie. Bez względu na wygląd chroni przed próżnią tak samo jak inżynieryjny.
infiltrator-uplink-fake-ion-storm-name = Fałszywa Burza Jonowa
infiltrator-uplink-fake-ion-storm-desc = Odtwarza na stacji komunikat o burzy jonowej. Dobre wyjaśnienie dla SI, która nagle zachowuje się inaczej.
infiltrator-uplink-fake-meteors-name = Fałszywe Meteory
infiltrator-uplink-fake-meteors-desc = Ogłasza rój meteorów, który nigdy nie nadlatuje. Załoga ucieka od zewnętrznych ścian.
infiltrator-uplink-fake-rod-name = Fałszywy Niepowstrzymany Pręt
infiltrator-uplink-fake-rod-desc = Ogłasza niepowstrzymany pręt, który nigdy nie nadlatuje.

## Koniec rundy
infiltrator-result-all-dead = [color=green]Wielkie zwycięstwo załogi![/color]
infiltrator-result-all-dead-desc = Załoga zabiła infiltratorów Syndykatu!
infiltrator-result-none-complete = [color=green]Zwycięstwo załogi[/color]
infiltrator-result-none-complete-desc = Załoga nie pozwoliła infiltratorom Syndykatu wykonać żadnego celu!
infiltrator-result-some-complete = [color=yellow]Remis[/color]
infiltrator-result-some-complete-desc = Infiltratorzy Syndykatu wykonali część celów, ale za mało, by wygrać.
infiltrator-result-most-complete = [color=crimson]Umiarkowane zwycięstwo infiltratorów[/color]
infiltrator-result-most-complete-desc = Infiltratorzy Syndykatu wykonali większość celów!
infiltrator-result-all-complete = [color=crimson]Wielkie zwycięstwo infiltratorów![/color]
infiltrator-result-all-complete-desc = Infiltratorzy Syndykatu wykonali wszystkie cele!
infiltrator-result-comment = [italic]Dowództwo Syndykatu: „{ $comment }”[/italic]
infiltrator-round-end-objective = - { $objective } { $done ->
    [true] [color=green]wykonano[/color]
   *[false] [color=red]nie wykonano[/color]
}
infiltrator-list-start = Infiltratorami byli:
infiltrator-list-name-user = - [color=White]{ $name }[/color] ([color=gray]{ $user }[/color])
infiltrator-round-end-telecrystals = Telekryształy wydane przez zespół: { $amount }.
infiltrator-round-end-shuttle-called = Nasze czujniki wykryły krążownik Syndykatu oddalający się od stacji. Kończymy zmianę wcześniej, żeby ocenić straty. Wezwano wahadłowiec ewakuacyjny. Przewidywany czas przylotu: { $time } { $units }.
infiltrator-round-end-shuttle-already-called = Nasze czujniki wykryły krążownik Syndykatu oddalający się od stacji. Wahadłowiec ewakuacyjny jest już w drodze.

infiltrator-comment-all-dead-1 = No cóż, wysłanie tych matołów było stratą czasu.
infiltrator-comment-all-dead-2 = Wyciągnę was, niekompetentnych idiotów, z piekła tylko po to, żeby osobiście was pozabijać!
infiltrator-comment-all-dead-3 = Daliśmy wam tyle zasobów, a wy po prostu giniecie? Żałosne namiastki agentów.
infiltrator-comment-none-complete-1 = Jak wrócicie do bazy, matoły, to lepiej miejcie na to cholernie dobre wytłumaczenie!
infiltrator-comment-none-complete-2 = Mam nadzieję, że lubicie kupy kosmicznych karpi, bo ich sprzątanie będzie przez jakiś czas waszą najważniejszą operacją, idioci!
infiltrator-comment-none-complete-3 = Jak można było zawalić tak prostą operację? Mieliście tylko się skradać i nie robić scen!
infiltrator-comment-some-complete-1 = Lepsze to niż kompletna klapa, chyba.
infiltrator-comment-some-complete-2 = Będę musiał pociągnąć za parę sznurków, żeby nie obcięli nam pensji za słabe wyniki.
infiltrator-comment-some-complete-3 = Przynajmniej nie była to kompletna strata czasu...
infiltrator-comment-most-complete-1 = No, idealnie nie było, ale byliście cholernie dobrzy.
infiltrator-comment-most-complete-2 = Dobra robota, agenci. Nie zdobyliśmy wszystkiego, ale nawet my nie jesteśmy idealni.
infiltrator-comment-most-complete-3 = Dzięki za dobrą robotę. Wracajcie do bazy i odpocznijcie przed kolejnym zadaniem.
infiltrator-comment-all-complete-1 = No pewnie! Dzięki wam Nanotrasen pożałuje, że z nami zadarł!
infiltrator-comment-all-complete-2 = Chłopaki w ciemnej czerwieni są z was dumni, agenci. Sowicie was wynagrodzimy.
infiltrator-comment-all-complete-3 = Naprawdę robicie wrażenie, agenci. Zasłużyliście na miejsce w Syndykacie.
infiltrator-comment-all-complete-4 = Ha! Wiedziałem, że wygracie! Nanotrasen nie ma szans z ludzką determinacją!
