## Rola
roles-antag-blood-cultist-name = Kultysta krwi
roles-antag-blood-cultist-objective = Zbieraj moc kultu rytuałami, nawracaj załogę i przywołaj Nar'Sie.
role-subtype-blood-cultist = Kultysta krwi
role-subtype-blood-cult-construct = Konstrukt kultu krwi
role-subtype-purified-construct = Oczyszczony konstrukt
blood-cult-role-greeting =
    Jesteś sługą Nar'Sie, Geometry Krwi. Razem z innymi kultystami przywołasz ją na tę stację.
    Kreśl runy rytualnym sztyletem, nawracaj załogę na runie Ofiary i kończ rytuały wypisane w oknie postaci. To one napełniają moc kultu. Gdy dojdzie do 100%, nakreślcie runę Nar'Sie i przywołajcie boginię w trzech kultystów.
    Z resztą kultu porozmawiasz przez :k.
blood-cult-role-briefing = Służysz Nar'Sie. Kończ rytuały, nawracaj załogę i przywołaj Geometrę Krwi. Kanał kultu: :k.
blood-cult-role-briefing-construct = Jesteś sługą kultu krwi. Słuchaj kultystów i pomóż im przywołać Nar'Sie. Kanał kultu: :k.
blood-cult-role-briefing-purified-construct = Oczyszczono cię z wpływu Nar'Sie. Pomóż kapelanowi i załodze powstrzymać kult krwi.
objective-issuer-blood-cult = [color=crimson]Nar'Sie[/color]

ghost-role-information-soul-shard-name = Odłamek duszy
ghost-role-information-soul-shard-description = Dusza uwięziona w odłamku, która może zostać konstruktem kultu krwi.
ghost-role-information-soul-shard-rules = Jesteś sługą kultu krwi. Słuchaj kultystów i pomóż im przywołać Nar'Sie.
ghost-role-information-purified-shard-name = Oczyszczony odłamek duszy
ghost-role-information-purified-shard-description = Oczyszczona dusza w odłamku, która może zostać konstruktem i pomóc załodze w walce z kultem krwi.

alerts-blood-cult-empowered-name = Wzmocnienie
alerts-blood-cult-empowered-desc = Możesz przygotować do czterech czarów, szybciej i mniejszym kosztem krwi. Nie schodź z runy ani z podłogi kultu.

chat-radio-blood-cult = Kult
contraband-examine-text-BloodCult =
    { $type ->
       *[item] [color={ $color }]Ten przedmiot należy do kultu krwi i jest wysoce nielegalny![/color]
        [reagent] [color={ $color }]Ten odczynnik należy do kultu krwi i jest wysoce nielegalny![/color]
    }

admin-verb-text-make-bloodcult = Uczyń kultystą krwi
admin-verb-make-bloodcult = Zmienia cel w kultystę krwi.
blood-cult-title = Kult krwi
blood-cult-description = Wśród załogi ukrywają się słudzy Nar'Sie. Znajdźcie ich, zanim przywołają swoją boginię.
guide-entry-blood-cult = Kult krwi

## Wiadomości
blood-cult-message = [color=crimson][bold]{ $message }[/bold][/color]
blood-cult-announcement-sender = Departament Spraw Wyższych Wymiarów
blood-cult-deconverted-others = { $name } najwyraźniej wraca do dawnej wiary!

## Koniec rundy
blood-cult-round-end-agent-name = kultysta krwi
blood-cult-round-end-win = [color=crimson]Kult przywołał Nar'Sie![/color]
blood-cult-round-end-loss = [color=green]Załoga powstrzymała kult krwi.[/color]
blood-cult-round-end-power = Moc kultu: { $power }%. Złożeni w ofierze członkowie załogi: { $sacrificed }.
blood-cult-round-end-prisoners = Więźniowie kultu: { $names }.
blood-cult-round-end-name = - [color=white]{ $name }[/color] ([color=gray]{ $username }[/color])

## Okno postaci
blood-cult-status-power = [bold]Moc kultu: { $power }%[/bold]
blood-cult-status-limit = Żywi kultyści: { $count }/{ $limit }
blood-cult-status-souls = Dusze na wskrzeszanie kultystów: { $count }
blood-cult-status-prisoners = Więźniowie: { $names }
blood-cult-status-personal = [bold]Twoje rytuały[/bold]
blood-cult-status-shared = [bold]Rytuały całego kultu[/bold]
blood-cult-status-ritual = - { $name } ({ $progress }/{ $goal }, +{ $power }%): { $description }

## Moc
blood-cult-ritual-done = { $name } kończy rytuał „{ $ritual }”.
blood-cult-ritual-done-shared = Kult kończy rytuał „{ $ritual }”.
blood-cult-power-gained = { $reason } Moc kultu: { $power }%.
blood-cult-power-eyes = Zasłona słabnie wraz z mocą kultu, a twoje oczy zaczynają świecić...
blood-cult-power-halo = Twój kult rośnie w siłę, a czerwone żniwa nadchodzą. Nie ukryjesz już długo swojej prawdziwej natury!
blood-cult-power-full = Moc kultu jest pełna! Nakreślcie na stacji runę Nar'Sie. Potrzeba na niej 3 kultystów.
blood-cult-admin-power-full = Kult krwi zebrał 100% mocy i może już przywołać Nar'Sie.
blood-cult-admin-narsie = { $name } przywołuje Nar'Sie: { $location }.

## Rytuały
blood-cult-ritual-animal = Ofiara ze zwierzęcia
blood-cult-ritual-animal-desc = Złóż w ofierze zwierzę (mysz, małpę lub inne) na runie Ofiary.
blood-cult-ritual-cameras = Oślep kamery
blood-cult-ritual-cameras-desc = Wyłącz 3 działające kamery zaklęciem impulsu elektromagnetycznego.
blood-cult-ritual-confusion = Zasiej zamęt
blood-cult-ritual-confusion-desc = Ześlij halucynacje na 2 różne osoby spoza kultu.
blood-cult-ritual-blood = Pierwsza krew
blood-cult-ritual-blood-desc = Zrań bronią kultu (sztyletem, mieczem, włócznią) 3 różne osoby spoza kultu.
blood-cult-ritual-silencing = Uciszenie
blood-cult-ritual-silencing-desc = Ogłusz zaklęciem ogłuszenia 2 różne osoby spoza kultu.
blood-cult-ritual-soul = Nowa dusza
blood-cult-ritual-soul-desc = Nawróć albo uwięź kogoś na runie Ofiary.
blood-cult-ritual-circle = Pełny krąg
blood-cult-ritual-circle-desc = Zapełnijcie kult do limitu kultystów.
blood-cult-ritual-servants = Słudzy z kamienia
blood-cult-ritual-servants-desc = Stwórzcie konstrukty 3 różnych rodzajów.
blood-cult-ritual-station = Ślepa stacja
blood-cult-ritual-station-desc = Wyłączcie 10 działających kamer zaklęciem impulsu elektromagnetycznego.
blood-cult-ritual-command = Ofiara z dowództwa
blood-cult-ritual-command-desc = Złóżcie w ofierze na runie Ofiary członka dowództwa.
blood-cult-ritual-signs = Znaki na ścianach
blood-cult-ritual-signs-desc = Nakreślcie runy w 6 różnych miejscach stacji.
blood-cult-ritual-tribute = Krwawa danina
blood-cult-ritual-tribute-desc = Złóżcie w ofierze na runie Ofiary 2 członków załogi.

## Utrata wiary
entity-effect-guidebook-blood-cult-deconvert =
    { $chance ->
        [1] Uwalnia
       *[other] uwalniają
    } kultystę krwi spod wpływu Nar'Sie po minucie działania
blood-cult-deconversion-start = Woda święcona wypala twoją więź z Nar'Sie! Pozbądź się jej, zanim minie minuta!
blood-cult-deconversion-stop = Pieczenie ustaje. Nar'Sie nadal nad tobą czuwa.
blood-cult-deconversion-scream = krzyczy z bólu!
blood-cult-deconversion-purge = Sztylet wyciąga wodę święconą. Cel: { $name }.
blood-cult-deconversion-speech-1 = Av'te Nar'Sie!
blood-cult-deconversion-speech-2 = Pa'lid Mors!
blood-cult-deconversion-speech-3 = INO INO ORA ANA!
blood-cult-deconversion-speech-4 = SAT ANA!
blood-cult-deconversion-speech-5 = Daim'niodeis Arc'iai Le'eones!
blood-cult-deconversion-speech-6 = R'ge Na'sie!
blood-cult-deconversion-speech-7 = Diabo us Vo'iscum!
blood-cult-deconversion-speech-8 = Eld' Mon Nobis!
blood-cult-deconversion-whisper-1 = Twoja krew pamięta przysięgę.
blood-cult-deconversion-whisper-2 = Nie pozwól, żeby cię jej odebrali.
blood-cult-deconversion-whisper-3 = Geometra odwraca od ciebie wzrok.
blood-cult-deconversion-whisper-4 = Za tym światłem nic nie ma.
