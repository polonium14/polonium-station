## Kreślenie
blood-cult-rune-draw-start = Zaczynasz kreślić runę własną krwią...
blood-cult-rune-draw-blocked = Tu nie nakreślisz runy.
blood-cult-rune-draw-occupied = W tym miejscu jest już runa.
blood-cult-rune-draw-limit = Kult nie może mieć więcej takich run.
blood-cult-rune-draw-power = Moc kultu jest za słaba ({ $power }%). Portalowi zabrakłoby mocy, by się otworzyć!
blood-cult-rune-draw-station = Ta runa działa tylko na stacji.
blood-cult-rune-draw-announcement = { $name } próbuje przywołać pradawne bóstwo. Miejsce: { $location }. Przerwijcie rytuał za wszelką cenę!
blood-cult-rune-power-note = Wymaga { $power }% mocy kultu.
blood-cult-rune-erase-start = Zaczynasz ścierać runę...
blood-cult-rune-erased = Runa znika.
blood-cult-rune-blessed = Runa syczy i blaknie.
blood-cult-rune-only-cultists = Te znaki nic ci nie mówią.

## Przywoływanie
blood-cult-rune-invoke-closer = Musisz stanąć bliżej runy.
blood-cult-rune-invoke-delay = Runa jeszcze nie odpoczęła.
blood-cult-rune-invoke-more =
    { $count ->
        [one] Przy runie brakuje jeszcze jednego przywołującego.
       *[other] Przy runie brakuje jeszcze { $count } przywołujących.
    }

## Ofiara
blood-cult-offering-empty = Na runie nie ma kogo ofiarować.
blood-cult-offering-convert-more =
    { $count ->
        [one] Brakuje jeszcze jednego przywołującego, by przejąć umysł. Cel: { $name }.
       *[other] Brakuje jeszcze { $count } przywołujących, by przejąć umysł. Cel: { $name }.
    }
blood-cult-offering-sacrifice-more =
    { $name }: nawrócenie niemożliwe. { $count ->
        [one] Do złożenia ofiary brakuje jeszcze jednego przywołującego.
       *[other] Do złożenia ofiary brakuje jeszcze { $count } przywołujących.
    }
blood-cult-offering-shielded =
    Coś osłania ten umysł! Cel: { $name }. { $count ->
        [one] Do złożenia ofiary brakuje jeszcze jednego przywołującego.
       *[other] Do złożenia ofiary brakuje jeszcze { $count } przywołujących.
    }
blood-cult-offering-converted = { $name } klęka przed Nar'Sie!
blood-cult-offering-sacrificed = Runa rozrywa ofiarę na strzępy! Ginie { $name }.
blood-cult-prisoner-shackled = Krwawe macki oplatają nadgarstki ofiary! Więzień: { $name }.
blood-cult-prisoner-self =
    Coś obcego sięga do twojego umysłu, ale się cofa. Krwawe więzy krępują ci ręce.
    Jesteś więźniem kultu. Kult jest pełny, więc na razie cię nie nawróci. Uciekaj, zanim zwolni się miejsce!
blood-cult-prisoner-invoker = Kult jest pełny ({ $count }/{ $limit }). { $name } zostaje więźniem. Nawracanie na runie Ofiary będzie możliwe, gdy zwolni się miejsce.

## Teleportacja i przywołanie
blood-cult-destination-title = Wybierz cel
blood-cult-name-title = Nazwij runę
blood-cult-name-placeholder = Nazwa widoczna dla kultu
blood-cult-name-confirm = Zapisz
blood-cult-teleport-no-runes = Nie ma innych run Teleportacji.
blood-cult-teleport-unnamed = runa bez nazwy
blood-cult-teleport-entry = { $name } ({ $location })
blood-cult-teleport-empty = Na runie nie ma czego przenieść.
blood-cult-teleport-moved = Cel jest już za daleko.
blood-cult-summon-nobody = Nie ma kogo przywołać.
blood-cult-summon-dead = { $name } nie żyje.
blood-cult-summon-cuffed = { $name } ma skute ręce i nie przejdzie przez runę.
blood-cult-summon-far = { $name } jest zbyt daleko od tego świata.

## Pozostałe runy
blood-cult-empowered = Runa cię wzmacnia. Przygotuj czary, zanim z niej zejdziesz.
blood-cult-revive-nobody = Na runie nie ma martwych kultystów!
blood-cult-revive-souls =
    { $count ->
        [one] Najpierw trzeba złożyć w ofierze jeszcze jedną duszę.
        [few] Najpierw trzeba złożyć w ofierze jeszcze { $count } dusze.
       *[other] Najpierw trzeba złożyć w ofierze jeszcze { $count } dusz.
    }
blood-cult-revived = { $name } powstaje w imię Nar'Sie!
blood-cult-blood-boil = Krew wrze ci w żyłach!
blood-cult-dispelled = Dotykasz bariery sztyletem i bariera znika.
blood-cult-barrier-desc = Rozproszysz ją rytualnym sztyletem.
blood-cult-narsie-power = Moc kultu jest za słaba ({ $power }%). Dokończcie rytuały!
blood-cult-narsie-active = Rytuał na tej runie już trwa!
blood-cult-narsie-started = Zasłona między wymiarami się rozdziera. Miejsce: { $location }. Istota wejdzie do tego świata za { $seconds } s. Przerwijcie rytuał za wszelką cenę!
blood-cult-narsie-stopped = Rozdarcie zasłony się zamknęło. Rytuał przerwano.

## Co kultysta widzi, gdy obejrzy runę
blood-cult-rune-offering-desc = Oddaje Nar'Sie tego, kto na niej leży. Żywych nawraca przy 2 przywołujących, martwych składa w ofierze przy jednym, a tych, których nie da się nawrócić, przy 3. Gdy kult jest pełny, skuwa ofiarę.
blood-cult-rune-empower-desc = Pozwala przygotować do czterech czarów dużo mniejszym kosztem.
blood-cult-rune-teleport-desc = Przenosi wszystko, co na niej leży, do innej wybranej runy Teleportacji.
blood-cult-rune-revive-desc = Wskrzesza martwego kultystę, który na niej leży. Każde wskrzeszenie kosztuje 3 dusze złożone w ofierze.
blood-cult-rune-barrier-desc = Tworzy barierę, przez którą przejdą tylko kultyści. Ponowne przywołanie ją usuwa.
blood-cult-rune-summon-desc = Przywołuje na runę wybranego kultystę. Wymaga 2 przywołujących.
blood-cult-rune-boil-desc = Zagotowuje krew niewiernych, którzy ją widzą. Wymaga 3 przywołujących i mocno ich rani.
blood-cult-rune-rending-desc = Rozdziera zasłonę między wymiarami i przywołuje Nar'Sie. Wymaga 3 przywołujących i 100% mocy kultu.

## Inkantacje
blood-cult-incantation-offering = Mah'weyh pleggh at e'ntrath!
blood-cult-incantation-sacrifice = Barhah hra zar'garis!
blood-cult-incantation-empower = H'drak v'loso, mir'kanas verbot!
blood-cult-incantation-teleport = Sas'so c'arta forbici!
blood-cult-incantation-revive = Pasnar val'keriam usinar. Savrae ines amutan. Yam'toth remium il'tarat!
blood-cult-incantation-barrier = Khari'd! Eske'te tannin!
blood-cult-incantation-summon = N'ath reth sh'yro eth d'rekkathnor!
blood-cult-incantation-boil = Dedo ol'btoh!
blood-cult-incantation-narsie = TOK-LYR RQA-NAP G'OLT-ULOFT!!
blood-cult-incantation-stun = Fuu ma'jin!
blood-cult-incantation-emp = Ta'gh fara'qha fel d'amar det!
blood-cult-incantation-shackles = In'totum Lig'abis!
blood-cult-incantation-construction = Ethra p'ni dedol!
blood-cult-incantation-conceal = Kla'atu barada nikt'o!
blood-cult-incantation-equipment = Wur d'dai leev'mai k'sagan!
blood-cult-incantation-rites = Fel'th Dol Ab'orod!
