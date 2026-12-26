roles-antag-pulse-demon-name = Demon Impulsu
roles-antag-pulse-demon-objective = Mieszkaj w kablach, przejmuj APC i wysysaj prąd ze stacji.
role-subtype-pulse-demon = Demon Impulsu
pulse-demon-round-end-agent-name = demon impulsu
objective-issuer-pulse-demon = [color=#ffd65c]Głód prądu[/color]

ghost-role-information-pulse-demon-name = Demon Impulsu
ghost-role-information-pulse-demon-description = Jesteś żywym wyładowaniem. Poruszaj się po kablach, przejmuj APC i obróć maszyny stacji przeciwko niej samej.
ghost-role-information-pulse-demon-rules =
    Jesteś pobocznym antagonistą. Przejmuj APC, wysysaj prąd i przetrwaj.
    Możesz zabić tych, którzy stoją ci na drodze, ale nie próbuj wybić załogi ani rozwalić stacji.
pulse-demon-briefing = Mieszkasz w kablach zasilających i bez nich giniesz. Zatrzymaj się w APC, żeby je przejąć. Za każde przejęte APC kupisz nowe zdolności, a siedząc w nim, sterujesz maszynami, które zasila, tak jak SI stacji. Pod podłogą, w ścianie i w maszynie nikt cię nie widzi i zrani cię tylko impuls elektromagnetyczny. Tam, gdzie kable są odsłonięte, można cię zobaczyć i uderzyć.

## Cele
objective-condition-pulse-demon-hijack-title = Przejmij APC: { $count }
objective-condition-pulse-demon-hijack-description = Liczy się każde APC, które udało ci się przejąć, nawet jeśli ktoś je potem rozbierze.
objective-condition-pulse-demon-drain-title = Wyssij { $count } MJ energii
objective-condition-pulse-demon-drain-description = Liczy się tylko energia z baterii: z APC, podstacji i SMES-ów. Te duże dają dziesięć razy więcej.

## Życie
pulse-demon-admin-no-cable = Demon impulsu się nie pojawił: żaden kabel na stacji nie ma prądu.
pulse-demon-emp = Impuls rozdziera cię na kawałki!
pulse-demon-death = Demon z zawodzeniem rozpryskuje się w iskry!
pulse-demon-crackle = Coś trzeszczy w kablach...
alerts-pulse-demon-charge-name = Ładunek
alerts-pulse-demon-charge-desc = Twoja energia w kilodżulach. Płacisz nią za zdolności. Z każdym przejętym APC zmieścisz jej więcej.
alerts-pulse-demon-no-power-name = Brak Zasilania
alerts-pulse-demon-no-power-desc = Nie masz się tu czym żywić. Tracisz zdrowie!
alerts-pulse-demon-no-regen-name = Zakłócenie
alerts-pulse-demon-no-regen-desc = Oberwałeś(-aś) impulsem elektromagnetycznym. Przez chwilę się nie leczysz.

## Przejmowanie
pulse-demon-hijack-start = Przejmujesz APC. Nie ruszaj się...
pulse-demon-hijack-done = APC jest twoje! Przejęte do tej pory: { $count }.
pulse-demon-hijack-failed = Nie możesz tego teraz przejąć.
pulse-demon-apc-lost = Tracisz jedno ze swoich APC!
pulse-demon-apc-examine = [color=#ffd65c]Brzęczy nierówno, a po ekranie skaczą iskry. Coś przejęło nad nim kontrolę. Powinno pomóc rozebranie go.[/color]
pulse-demon-verb-bolt = Zarygluj
pulse-demon-verb-unbolt = Odrygluj
pulse-demon-verb-electrify = Podłącz prąd do drzwi
pulse-demon-verb-unelectrify = Odłącz prąd od drzwi
pulse-demon-verb-emergency-on = Włącz dostęp awaryjny
pulse-demon-verb-emergency-off = Wyłącz dostęp awaryjny

## Zdolności
pulse-demon-needs-charge = Potrzebujesz { $amount } kJ.
pulse-demon-needs-apc = Musisz siedzieć w przejętym APC.
pulse-demon-not-powered-by-apc = Przejęte APC, w którym siedzisz, tego nie zasila.
pulse-demon-no-cameras = To APC nie zasila żadnej kamery.
pulse-demon-drain-on = Wysysasz baterie, w których siedzisz.
pulse-demon-drain-off = Zostawiasz baterie w spokoju.
pulse-demon-sustain-on = Możesz teraz wyjść z kabli.
pulse-demon-sustain-off = Trzymasz się kabli.
pulse-demon-sustain-needs-cable = Najpierw wróć do kabla, inaczej zginiesz!
pulse-demon-shocks-on = Twoje wstrząsy przebijają izolację.
pulse-demon-shocks-off = Izolacja znowu chroni przed twoimi wstrząsami.
pulse-demon-hop-no-cable = Tam nie ma kabla.
pulse-demon-emag-failed = Nie ma tu czego odblokować.
pulse-demon-emp-too-far = To za daleko.
pulse-demon-drain-no-source = Nie ma tu czego wysysać.
pulse-demon-drained = Wyssano: { $amount } kJ.
pulse-demon-overload-failed = Tego nie przeciążysz.
pulse-demon-overload-warning = { CAPITALIZE($machine) } buczy coraz głośniej!
pulse-demon-overload-stopped = { CAPITALIZE($machine) } cichnie.

## Szept
pulse-demon-whisper-no-mind = Nie ma tu do kogo mówić.
pulse-demon-whisper-title = Demoniczny Szept
pulse-demon-whisper-prompt = Wiadomość do: { $target }
pulse-demon-whisper-heard = [color=#ffd65c][italic]Nagle w twojej głowie rozbrzmiewa dziwny, trzeszczący głos:[/italic] { $message }[/color]
pulse-demon-whisper-own = [color=#ffd65c][italic]Szepczesz do: { $name }:[/italic] { $message }[/color]
pulse-demon-whisper-ghosts = [color=#ffd65c][italic]Demon impulsu szepcze do: { $name }:[/italic] { $message }[/color]

## Sklep
store-currency-display-pulse-demon-apc = APC
store-category-pulse-demon-abilities = Zdolności
store-category-pulse-demon-ability-upgrades = Ulepszenia Zdolności
store-category-pulse-demon-body = Ciało
store-pulse-demon-cable-hop-name = Skok po Kablach
store-pulse-demon-cable-hop-desc = Przeskocz do innego kabla w promieniu 15 kratek za 200 kJ. Iskra razi każdego, kto stoi jej na drodze.
store-pulse-demon-emag-name = Elektromagnetyczna Ingerencja
store-pulse-demon-emag-desc = Odblokuj ukryte funkcje maszyn zasilanych z przejętego APC. Kosztuje 200 kJ.
store-pulse-demon-emp-name = Impuls Elektromagnetyczny
store-pulse-demon-emp-desc = Wywołaj impuls w klikniętym miejscu za 300 kJ. Uważaj, żeby nie trafić siebie!
store-pulse-demon-overload-name = Przeciążenie Maszyny
store-pulse-demon-overload-desc = Wysadź maszynę zasilaną z przejętego APC za 500 kJ. Po pełnym ulepszeniu wybuch przebija kadłub.
store-pulse-demon-remote-hijack-name = Zdalne Przejęcie
store-pulse-demon-remote-hijack-desc = Przejmij APC z odległości do 10 kratek za 200 kJ.
store-pulse-demon-remote-drain-name = Zdalne Wysysanie
store-pulse-demon-remote-drain-desc = Wyssij naraz dużo energii ze źródła oddalonego o najwyżej 10 kratek. Kosztuje 50 kJ.
store-pulse-demon-strong-shocks-name = Silne Wstrząsy
store-pulse-demon-strong-shocks-desc = Twoje wstrząsy mogą przebijać izolowane rękawice, każdy za 200 kJ.
store-pulse-demon-cable-hop-upgrade-name = Szybszy Skok
store-pulse-demon-cable-hop-upgrade-desc = Możesz częściej używać Skoku po Kablach: czekasz o jedną trzecią krócej.
store-pulse-demon-emag-upgrade-name = Szybsza Ingerencja
store-pulse-demon-emag-upgrade-desc = Możesz częściej używać Elektromagnetycznej Ingerencji: czekasz o jedną trzecią krócej.
store-pulse-demon-emp-upgrade-name = Szybszy Impuls
store-pulse-demon-emp-upgrade-desc = Możesz częściej używać Impulsu Elektromagnetycznego: czekasz o jedną trzecią krócej.
store-pulse-demon-overload-upgrade-name = Szybsze Przeciążenie
store-pulse-demon-overload-upgrade-desc = Możesz częściej używać Przeciążenia Maszyny: czekasz o jedną trzecią krócej. Po czwartym ulepszeniu wybuch przebija kadłub.
store-pulse-demon-remote-drain-upgrade-name = Szybsze Zdalne Wysysanie
store-pulse-demon-remote-drain-upgrade-desc = Możesz częściej używać Zdalnego Wysysania: czekasz o jedną trzecią krócej.
store-pulse-demon-hijack-speed-name = Szybkość
store-pulse-demon-hijack-speed-desc = Przejmujesz APC o 3 sekundy szybciej, ale zawsze trwa to co najmniej 6 sekund.
store-pulse-demon-drain-name = Pochłanianie
store-pulse-demon-drain-desc = Szybciej wysysasz baterie: o 5 kW z APC, a z podstacji i SMES-ów dziesięć razy tyle.
store-pulse-demon-max-health-name = Wytrzymałość
store-pulse-demon-max-health-desc = Masz o połowę więcej zdrowia.
store-pulse-demon-regeneration-name = Regeneracja
store-pulse-demon-regeneration-desc = Z zasilaniem leczysz się o 1 punkt zdrowia na sekundę szybciej.
store-pulse-demon-endurance-name = Siła
store-pulse-demon-endurance-desc = Tracisz mniej zdrowia bez prądu i poza kablami. Po pięciu ulepszeniach nie tracisz go wcale.
store-pulse-demon-cable-charge-name = Wydajność
store-pulse-demon-cable-charge-desc = Ładują cię też same kable pod napięciem, o 1 kW mocniej z każdym ulepszeniem.
store-pulse-demon-capacity-name = Pojemność
store-pulse-demon-capacity-desc = Mieścisz o 100 kJ więcej.
store-pulse-demon-off-cable-speed-name = Pełzanie
store-pulse-demon-off-cable-speed-desc = Poza kablami poruszasz się szybciej.
