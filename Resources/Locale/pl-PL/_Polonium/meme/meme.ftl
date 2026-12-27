roles-antag-meme-name = Anomalia memetyczna
roles-antag-meme-objective = Jesteś myślą. Mieszkaj w cudzych głowach i przechodź dalej ze słowami.
role-subtype-meme = Anomalia memetyczna
role-subtype-meme-agent = Ślad anomalii
meme-round-end-agent-name = anomalia memetyczna
objective-issuer-meme = [color=#4fd1c5]Obca myśl[/color]

ghost-role-information-meme-name = Anomalia memetyczna
ghost-role-information-meme-description = Jesteś myślą bez ciała i mieszkasz w czyjejś głowie. Zapamiętujesz, co ludzie mówią przy nosicielu, i dokładasz te zdania do cudzych rozmów. Kto usłyszy trzy, stoi przed tobą otworem. Namawiaj, przekupuj i strasz, żeby inni zabijali i kradli za ciebie.
ghost-role-information-meme-abandoned-description = Anomalia memetyczna została bez gracza. Przejmujesz jej ślady, neurowęzły i cele. Jeśli nikt się nie zgłosi, umrze.

meme-briefing = Jesteś myślą, która mieszka w cudzych głowach. Na początku latasz niewidoczna, więc podleć do kogoś i kliknij tę osobę, żeby wejść do jej głowy. Dołóż komuś do rozmowy trzy podsłuchane zdania, a jego umysł się otworzy. Rozmowy i podarunki zostawiają w nosicielu ślad, dzięki któremu możesz do niego wrócić. Rozkaz wymuszony karą nosiciel musi wykonać, nawet jeśli każesz mu zabić albo ukraść. Haloperidol cię ucisza i spala neurowęzły. Gdy je stracisz, lek cię wygoni.
meme-agent-briefing = Obca myśl zakorzeniła się w tobie. Możesz spełniać jej prośby, także te o zabójstwo albo kradzież. Prośbie wolno odmówić, rozkazowi wymuszonemu karą nie.

alerts-meme-attention-name = Neurowęzły (NW)
alerts-meme-attention-desc = Tkanka, z której jesteś utkana. Płacisz nią za omamy, przejścia i zdolności. Odrasta w przytomnych umysłach tych, którzy cię noszą. Haloperidol w nosicielu wypala 3 NW na jednostkę i wypędzi cię, gdy nic już nie zostanie.
alerts-meme-trace-name = Ślad w nosicielu
alerts-meme-trace-desc = Tak głęboko wrosłaś w nosiciela. Ślad powiększa się, gdy człowiek odpowiada na twój głos i przyjmuje podarunki albo gdy sama zapuszczasz korzenie. Od 40 mąci mu świadomość, od 100 zakorzeniasz się na dobre.

guide-entry-meme = Anomalia memetyczna

## Cele
objective-meme-evacuate-title =
    Wywieź ze stacji { $count } { $count ->
        [one] osobę
       *[few] osoby
        [many] osób
    } ze swoim śladem.
objective-meme-infect-title = Zostaw ślad w głowie tej osoby: { $targetName }
objective-meme-kill-title = Zabij { $targetName }

## Zdolności
meme-action-cost = { $description } Koszt: { $amount } NW.
meme-needs-host = Najpierw musisz wejść do czyjejś głowy.
meme-needs-attention = Za mało neurowęzłów. Potrzebujesz { $amount } NW.
meme-needs-deep-trace = W tym nosicielu nie ma jeszcze zakorzenienia.
meme-silenced = Nosiciel ma we krwi haloperidol i cię nie słyszy. Możesz tylko przejść do kogoś obok.
meme-heard-again = Lek przestał działać. Nosiciel znowu cię słyszy.
meme-trapped = Siedzisz w wyjętym mózgu. Dopóki nie wróci do żywego ciała, możesz tylko mówić do jego właściciela.

## Stadia zarażenia
meme-depth-none = brak śladu
meme-depth-light = zmącenie świadomości
meme-depth-deep = zakorzenienie
meme-stage-light = { $target }: zmącenie świadomości, stadium 2 z 3. Wrócisz do tej osoby bez zdań, wystarczy stanąć obok i użyć zdolności Przejście.
meme-stage-deep = { $target }: zakorzenienie, stadium 3 z 3. Skoczysz do tej osoby z dowolnej odległości przez okno "Twoi ludzie", gdzie widać ją na radarze. Siedząc w jej głowie, możesz też przejąć ciało.
meme-growth-reply = Nosiciel ci odpowiada. Ślad +{ $amount } ({ $total }/{ $max }).
meme-growth-root = Zapuszczasz korzenie. Ślad +{ $amount } ({ $total }/{ $max }).
meme-growth-gift = { $target } przyjmuje podarunek. Ślad +{ $amount } ({ $total }/{ $max }).
meme-trace-total = Teraz: { $total }/{ $max }.
meme-trace-reply = Odpowiedź szeptem na twój głos: +{ $amount }, { $ready }.
meme-trace-gift = Przyjęty podarunek ({ $cheap } albo { $dear } NW): +{ $amount }, { $ready }.
meme-trace-root = Zapuść korzenie ({ $cost } NW): +{ $amount }, { $ready }.
meme-trace-ready = gotowe
meme-trace-wait = za { $seconds } s
meme-root-deep = Głębiej już się nie zakorzenisz.
meme-root-unconscious = Ślad rośnie tylko w przytomnym nosicielu.
meme-free-agent = Obca myśl zakorzeniła się w tobie. Jesteś teraz wolnym agentem: możesz spełniać prośby głosu, także te o zabójstwo albo kradzież. Prośbie wolno odmówić, ale gdy głos zmusza cię karą, musisz go posłuchać. Nadal nie wolno ci zabijać bez powodu.
meme-free-agent-end = Obca myśl nie jest już w tobie zakorzeniona. Znowu jesteś zwykłym członkiem załogi. Za to, co stało się pod wpływem głosu, nikt nie powinien cię karać.
meme-free-agent-sleep = Bez ciała nie jesteś już wolnym agentem. Ślad obcej myśli śpi w twoim mózgu i obudzi się dopiero w nowym ciele.

## Głowy
meme-first-host = Od kogo chcesz zacząć? Podleć do tej osoby i kliknij ją lewym przyciskiem myszy, a wejdziesz do jej głowy.
meme-first-host-reminder = Kliknij osobę, od której chcesz zacząć. Zostało { $seconds } s, potem zdecyduje los.
meme-first-host-far = Za daleko. Podleć bliżej i kliknij jeszcze raz.
meme-transfer-far = Za daleko. Przejście działa najwyżej na 2 kratki od nosiciela.
meme-transfer-hidden = Nosiciel nie widzi tej osoby. Podejdźcie tak, żeby nic was nie zasłaniało.
meme-target-newcomer = Ta osoba dopiero uczy się swojej pracy. Zacznij od kogoś innego.
meme-target-mindless = Tu nie ma umysłu, w którym dałoby się zamieszkać.
meme-target-dead = Ta głowa jest już martwa.
meme-target-taken = W tej głowie już ktoś mieszka.
meme-target-shielded = Ten umysł stawia ci opór.
meme-target-medicated = Ta osoba ma we krwi haloperidol. Nic tam teraz nie wskórasz.
meme-target-victim = { $target } ma zginąć. Ta głowa jest dla ciebie zamknięta.
meme-enter = Siedzisz teraz w głowie: { $target }.
meme-gone = Głos w twojej głowie zniknął.
meme-gone-trace = W głowie cicho, ale coś w niej zostało.
meme-transfer-closed = { $target }: ten umysł jest jeszcze zamknięty.
meme-jump-shallow = Skoczyć możesz tylko do kogoś, w kim jest zakorzenienie.

## Pułapka w mózgu
meme-trap = Wyjęto mózg, w którym siedzisz. Nie uciekniesz stąd nawet do ludzi, w których zapuściłaś korzenie. Uwolni cię tylko żywe ciało. Jeśli ktoś zniszczy ten mózg, zginiesz razem z nim.
meme-trap-end = Mózg znowu ma żywe ciało. Pułapka się otworzyła.

## Podsłuchane zdania
meme-pin-limit =
    Możesz zatrzymać najwyżej { $limit } { $limit ->
        [one] zdanie
       *[few] zdania
        [many] zdań
    }. Zwolnij któreś.
meme-phrase-pick-first = Najpierw wybierz zdanie z listy.
meme-phrase-ordered = Usłyszy to, gdy ktoś obok się odezwie.
meme-phrase-ordered-from = Usłyszy to, gdy odezwie się { $speaker }.
meme-phrase-own-words = { $target } nie może usłyszeć zdania we własnych słowach. Kliknij kogoś innego.
meme-phrase-failed = Tego zdania nie da się teraz podłożyć.
meme-phrase-too-soon = Za wcześnie na następne zdanie.
meme-phrase-no-attention = Za mało neurowęzłów, żeby podłożyć zdanie.
meme-phrase-traced = { $target } ma już twój ślad i nie potrzebuje zdań. Stań obok i użyj zdolności Przejście.
meme-phrase-deaf = { $target } nie usłyszy twoich zdań.
meme-phrase-apart = Nosiciel, mówiący i słuchacz muszą stać blisko siebie i nawzajem się widzieć.
meme-phrase-expired = Zdanie nie zabrzmiało, bo nikt się nie odezwał. Neurowęzły zostały przy tobie.
meme-phrase-heard = { $target }: usłyszane zdania { $heard } z { $phrases }.
meme-listener-open = { $target }: umysł otwarty. Możesz przejść.

## Przesłyszenie
meme-mishear-start = Zatrzymujesz słowa tej osoby. Czeka na nie { $victim }.
meme-mishear-end = Nosiciel znowu słyszy wszystko tak, jak padło.
meme-mishear-active = Już zatrzymujesz czyjeś słowa.
meme-mishear-too-soon = Za wcześnie na następne przesłyszenie.
meme-mishear-own-words = { $target } dobrze wie, co mówi. Kliknij kogoś innego.
meme-mishear-deaf = { $target } nic teraz nie usłyszy.
meme-mishear-no-attention = Za mało neurowęzłów, żeby zmienić czyjeś słowa.
meme-mishear-someone = ktoś
meme-mishear-heard = [color=#4fd1c5][italic]{ $victim } słyszy ({ $speaker }): "{ $message }"[/italic][/color]

## Głos w głowie
meme-voice = [color=#4fd1c5][italic]Głos w twojej głowie: "{ $message }"[/italic][/color]
meme-voice-own = [color=#4fd1c5][italic]Mówisz w głowie ({ $name }): "{ $message }"[/italic][/color]
meme-voice-ghosts = [color=#4fd1c5][italic]Anomalia w głowie ({ $name }): "{ $message }"[/italic][/color]
meme-mouth = Następne zdanie powiesz ustami nosiciela.
meme-mouth-mute = Nosiciel nie może teraz mówić.
meme-mouth-host = Twoje usta poruszyły się same!
meme-unreachable = Ta osoba cię teraz nie usłyszy.
meme-no-emote = Myśl nie ma ciała, którym mogłaby coś pokazać.

## Podarunki
meme-gift-offered = { $target } zastanawia się nad podarunkiem.
meme-gift-too-soon = Ta osoba dopiero co odmówiła. Daj jej trochę spokoju.
meme-gift-pending = Ta osoba jeszcze nie odpowiedziała na poprzedni podarunek.
meme-gift-accepted = { $target } przyjmuje podarunek.
meme-gift-accepted-flat = { $target } przyjmuje podarunek, ale ślad od niego jeszcze nie rośnie.
meme-gift-refused = { $target } odrzuca podarunek.
meme-gift-failed = Głos ucichł, zanim zdążył coś dać.
meme-gift-heal = Rany zaczynają się zamykać.
meme-gift-painless = Ból znika.

## Kary
meme-obey = Podporządkuj się!
meme-punish-unconscious = Nosiciel nic teraz nie poczuje.
meme-stupor-muted = Usta cię nie słuchają!

## Przejęte ciało
meme-control-unconscious = Nosiciel ledwo żyje albo stracił przytomność. Tym ciałem nic teraz nie zrobisz.
meme-control-pod = Nie przejmiesz ciała, które leży w kapsule kriogenicznej.
meme-control-start = To ciało jest teraz twoje. Nie na długo.
meme-control-start-host = Ktoś inny rusza twoim ciałem!
meme-control-end = Ciało wraca do właściciela.
meme-control-end-host = Znowu masz władzę nad swoim ciałem.
meme-control-hit = Ból wyrzucił cię z przejętego ciała!
meme-resist = Szarpiesz się we własnym ciele!
meme-resist-felt = Nosiciel walczy o swoje ciało!

## Koniec
meme-death = Obca myśl się urwała. W twojej głowie znowu brzmi tylko twój głos.
meme-death-self = Nie ma już głowy, w której dałoby się o tobie myśleć. Znikasz.
meme-admin-death = Anomalia memetyczna zniknęła. Osoby z jej śladem: { $count }.
meme-admin-trap = Anomalia memetyczna utknęła w wyjętym mózgu: { $target }.
meme-admin-control = Anomalia memetyczna przejęła ciało: { $target }.

## Cele w trakcie rundy
meme-objectives = Masz już nosiciela, więc znasz też swoje cele. Zobaczysz je w oknie postaci.
meme-target-changed = Wskazana głowa opuściła rundę. Twój cel to teraz ktoś inny, sprawdź okno postaci.
meme-target-lost = Wskazana głowa opuściła rundę i nikt jej nie zastąpi. Ten cel przepada.

## Okna
meme-window-attention = Neurowęzły: { $amount } NW
meme-window-cooldown = Jeszcze { $seconds } s

meme-phrases-window-title = Zaatakuj umysł
meme-phrases-window-list = Podsłuchane zdania
meme-phrases-window-empty =
    Nic jeszcze nie słychać. Liczą się zdania, które mają co najmniej { $words } { $words ->
        [one] słowo
       *[few] słowa
        [many] słów
    }.
meme-phrases-window-line = { $time } { $speaker }: "{ $text }"
meme-phrases-window-pin = Zatrzymaj
meme-phrases-window-unpin = Zwolnij
meme-phrases-window-speaker = Powie
meme-phrases-window-anyone = kto pierwszy się odezwie
meme-phrases-window-host = { $name } (nosiciel)
meme-phrases-window-away = { $name } (za daleko)
meme-phrases-window-cancel = Anuluj
meme-phrases-window-waiting = Usłyszy to { $listener }, gdy ktoś obok się odezwie.
meme-phrases-window-waiting-from = Usłyszy to { $listener }, gdy odezwie się { $speaker }.
meme-phrases-window-cooldown = Następne zdanie za { $seconds } s.
meme-phrases-window-no-attention = Za mało neurowęzłów. Zdanie kosztuje { $cost } NW.
meme-phrases-window-nobody = Obok nosiciela nie ma nikogo, kogo możesz zarazić. Poczekaj, aż ktoś podejdzie.
meme-phrases-window-pick = Wybierz zdanie z listy.
meme-phrases-window-click = Kliknij osobę, która ma to usłyszeć. Koszt: { $cost } NW.
meme-phrases-window-marks =
    Kreski przy głowie: ile twoich zdań ta osoba już usłyszała.
    Po { $phrases } { $phrases ->
        [one] zdaniu
       *[other] zdaniach
    } możesz do niej przejść.
    Komplet mają też osoby z twoim śladem.

meme-mishear-window-title = Przesłyszenie
meme-mishear-window-drafts = Gotowe zdania
meme-mishear-window-placeholder = Wybierzesz je jednym kliknięciem
meme-mishear-window-length = { $length }/{ $limit }
meme-mishear-window-hint = Zacznij od trzech kropek, żeby dopisać coś do prawdziwych słów.
meme-mishear-window-active = Już zatrzymujesz czyjeś słowa.
meme-mishear-window-cooldown = Następne przesłyszenie za { $seconds } s.
meme-mishear-window-no-attention = Za mało neurowęzłów. Pierwsze zmienione zdanie kosztuje { $cost } NW.
meme-mishear-window-click =
    Kliknij osobę, której słowa chcesz zmieniać. Zmienisz najwyżej { $limit } { $limit ->
        [one] zdanie
       *[few] zdania
        [many] zdań
    }: pierwsze za { $cost } NW, każde następne za { $next } NW.
meme-mishear-bubble-price = { $amount } NW
meme-mishear-bubble-enter = Enter, { $amount } NW

meme-people-window-title = Twoi ludzie
meme-people-window-ring = { $distance }
meme-people-window-radar-empty = Poza nosicielem nie masz nikogo z zakorzenieniem, więc radar jest pusty.
meme-people-window-host = Nosiciel: { $name }, { $description }.
meme-people-window-distance =
    { $name }: { $description }. Odległość: { $distance } { $distance ->
        [one] kratka
        [few] kratki
       *[many] kratek
    }.
meme-people-window-no-distance = { $name }: { $description }. Poza zasięgiem radaru.
meme-people-window-off-radar = { $name }, { $description }, poza radarem
meme-people-window-shallow = { $name }: { $description }. Radar pokazuje dopiero zakorzenienie.
meme-people-window-jump = Skocz do tej głowy ({ $cost } NW)
meme-person-absent = nieobecny umysł
meme-person-asleep = nieprzytomny umysł
meme-person-dying = umiera
meme-person-dead = nie żyje
meme-person-medicated = po haloperidolu
meme-person-shielded = tarcza umysłu
meme-person-bodiless = mózg bez ciała

meme-choice-window-title = Wybierz głowę
meme-choice-window-expelled = Nie masz już nosiciela. Uciekaj do kogoś, w kim jest zakorzenienie.
meme-choice-window-head = { $name }, { $job }
meme-choice-window-time = Pozostało { $seconds } s

meme-offer-window-title = Głos coś proponuje
meme-offer-window-accept = Przyjmij
meme-offer-window-refuse = Odmów
meme-offer-heal = Lekkie rany zamkną się w ciągu pół minuty.
meme-offer-painless = Przez minutę nic nie będzie cię boleć.
meme-offer-price = Cena: obca myśl zostawi w tobie głębszy ślad.
meme-offer-free = Nic to nie kosztuje.

## Szept po przejściu i we śnie po haloperydolu. Czyta się prawie jak "pamiętaj".
meme-transfer-phrase-1 = Παμιεταξ...
