slime-breed-grey = szary
slime-breed-orange = pomarańczowy
slime-breed-purple = fioletowy
slime-breed-blue = niebieski
slime-breed-metal = metalowy
slime-breed-yellow = żółty
slime-breed-dark-purple = ciemnofioletowy
slime-breed-dark-blue = ciemnoniebieski
slime-breed-silver = srebrny
slime-breed-red = czerwony
slime-breed-green = zielony
slime-breed-pink = różowy
slime-breed-gold = złoty
slime-breed-bluespace = bluespace'owy
slime-breed-sepia = sepiowy
slime-breed-cerulean = lazurowy
slime-breed-pyrite = pirytowy
slime-breed-oil = oleisty
slime-breed-light-pink = jasnoróżowy
slime-breed-black = czarny
slime-breed-adamantine = adamantowy
slime-breed-rainbow = tęczowy
slime-breed-dark-green = ciemnozielony
slime-breed-cobalt = kobaltowy
slime-breed-dark-grey = ciemnoszary
slime-breed-crimson = karmazynowy

xeno-slime-name-baby = młody { $breed } szlam
xeno-slime-name-adult = { $breed } szlam
xeno-slime-name-old = stary { $breed } szlam
xeno-slime-name-elder = prastary { $breed } szlam
xeno-slime-examine-tamer = [color=green]Na twój widok radośnie się trzęsie.[/color]
xeno-slime-examine-friend = [color=green]Chyba nic do ciebie nie ma.[/color]
xeno-slime-tame-taken = Ufa już komuś innemu.
xeno-slime-tame-success = Szlam ci zaufał.
xeno-slime-latch-invalid = Tym się nie pożywisz.
xeno-slime-latch-attempt = { CAPITALIZE(THE($slime)) } próbuje oblepić cel: { THE($target) }!
xeno-slime-latch-success = { CAPITALIZE(THE($slime)) } oblepia ofiarę i zaczyna się pożywiać: { THE($target) }!
xeno-slime-torn-off = { CAPITALIZE(THE($slime)) } zostaje oderwany od ofiary: { THE($victim) }!
xeno-slime-toxin-yawn = Ziewasz.

xeno-slime-say-greet = Cześć... przyjaciel...
xeno-slime-say-follow = Idę za tobą...
xeno-slime-say-stop = Stoję...
xeno-slime-say-refuse = Nie...
xeno-slime-say-attack = Zjem to...
xeno-slime-say-attack-whom = Kogo...?
xeno-slime-say-attack-friend = Nie... przyjaciel...

slime-extract-reaction = Ekstrakt zaczyna bulgotać!
slime-extract-no-room = Szlamów jest już za dużo. Ekstrakt nie reaguje.
slime-extract-examine = { $uses ->
    [0] Nic już z niego nie będzie.
    [one] Może zareagować jeszcze [color=yellow]raz[/color].
    *[other] Może zareagować jeszcze [color=yellow]{ $uses }[/color] razy.
}

slime-grinder-refuses = Tego młynek nie przyjmie.
monkey-recycler-refuses = Można tu wrzucać tylko martwe małpy.

xeno-vac-slot-nozzle = Dysza
xeno-vac-examine = Szlamy w zbiorniku: [color=yellow]{ $count }/{ $max }[/color].
xeno-vac-invalid = Dysza tego nie wciągnie.
xeno-vac-full = Zbiornik jest pełny.
xeno-vac-empty = Zbiornik jest pusty.
xeno-vac-no-tank = Musisz mieć na sobie zbiornik ksenoodkurzacza.

xenobiology-console-no-access = Brak dostępu.
xenobiology-console-in-use = Ktoś już korzysta z tej konsoli.
xenobiology-cubes-full = Nie zmieści się już więcej kostek z małpami.
xenobiology-console-potions-full = Nie zmieści się już więcej mikstur.
xenobiology-cubes-stored = { $count ->
    [one] Wkładasz { $count } kostkę z małpami.
    [few] Wkładasz { $count } kostki z małpami.
    *[other] Wkładasz { $count } kostek z małpami.
}
xenobiology-console-examine = W środku: szlamy [color=yellow]{ $slimes }[/color], kostki z małpami [color=yellow]{ $cubes }[/color], mikstury [color=yellow]{ $potions }[/color].
xenobiology-console-no-slime = Nie ma tu szlamu.
xenobiology-console-slimes-full = Nie zmieści się już więcej szlamów.
xenobiology-console-slimes-empty = W konsoli nie ma żadnych szlamów.
xenobiology-console-blocked = Coś stoi na przeszkodzie.
xenobiology-console-cubes-empty = Skończyły się kostki z małpami.
xenobiology-console-no-recycler = W pobliżu nie ma działającego przetwarzacza małp.
xenobiology-console-no-monkey = Nie ma tu martwej małpy.
xenobiology-console-potions-empty = Skończyły się mikstury.
xenobiology-console-scan = { $name }: rasa { $breed }, najedzenie { NATURALFIXED($hunger, 0) }/{ NATURALFIXED($goal, 0) }, mutacja { $mutation }%, ekstrakty { $extracts }. Szlamy na stacji: { $population }/{ $max }.
xenobiology-console-status-slimes = Szlamy: { $count }/{ $max }
xenobiology-console-status-cubes = Kostki z małpami: { $count }
xenobiology-console-status-potions = Mikstury: { $count }

slime-scanner-title = Skaner Szlamów
slime-scanner-empty = Przeskanuj szlama albo ekstrakt
slime-scanner-breed = Rasa: [color=yellow]{ $breed }[/color]
slime-scanner-hunger-baby = Najedzenie: [color=yellow]{ NATURALFIXED($hunger, 0) }[/color], dorośnie przy { NATURALFIXED($goal, 0) }
slime-scanner-hunger-adult = Najedzenie: [color=yellow]{ NATURALFIXED($hunger, 0) }[/color], podzieli się przy { NATURALFIXED($goal, 0) }
slime-scanner-mutation = Szansa na mutację: [color=yellow]{ $chance }%[/color]
slime-scanner-mutations = Możliwe mutacje: { $breeds }
slime-scanner-extracts = Ekstrakty z młynka: [color=yellow]{ $count }[/color]
slime-scanner-special = Całe potomstwo będzie inne: [color=yellow]{ $breed }[/color]
slime-scanner-population = Szlamy na stacji: [color=yellow]{ $count }/{ $max }[/color]
slime-scanner-uses = Pozostałe reakcje: [color=yellow]{ $count }[/color]

slime-reaction-reagent = { $reagent } { $amount }u
slime-reaction-line = [color=yellow]{ $reagents }[/color]: { $effect }
slime-guide-mutations = Możliwe mutacje: { $breeds }.
slime-guide-no-mutations = Dalej już nie mutuje.
slime-guide-special = Rodzi go { $breed } szlam: { $hint }.

slime-potion-invalid = Mikstura na to nie działa.
slime-potion-no-effect = Mikstura niczego by tu nie zmieniła.
slime-potion-already-coated = Ta mikstura już to pokrywa.
slime-potion-dead = Na mikstury jest już za późno.
slime-potion-has-mind = Ktoś już tam mieszka.
slime-potion-asked = Czekasz na odpowiedź...
slime-potion-name-title = Nowe imię
slime-potion-name-prompt = Imię
slime-potion-name-invalid = To imię się nie nadaje.
slime-potion-name-consent = { $user } chce wylać na ciebie miksturę, która zmieni twoje imię na „{ $name }”. Zgadzasz się?
slime-potion-sex-consent = { $user } chce wylać na ciebie miksturę, która zmieni twoją płeć. Zgadzasz się?
slime-potion-consent-title = Dziwna Mikstura
slime-potion-consent-accept = Zgadzam Się
slime-potion-consent-refuse = Odmawiam

slime-potion-steroid-applied = Szlam puchnie. Zostawi po sobie więcej ekstraktów.
slime-potion-stabilizer-applied = Szlam się uspokaja. Jego potomstwo będzie rzadziej mutować.
slime-potion-mutation-applied = Po szlamie przebiegają fale. Jego potomstwo będzie częściej mutować.
slime-potion-docility-applied = Szlam robi się łagodny jak baranek.
slime-potion-enhancer-applied = Ekstrakt znów nadaje się do użytku.
slime-potion-fireproof-applied = { CAPITALIZE(THE($target)) }: powierzchnię pokrywa ognioodporna warstwa.
slime-potion-speed-applied = { CAPITALIZE(THE($target)) }: to ubranie nikogo już nie spowolni.
slime-potion-mech-applied = { CAPITALIZE(THE($target)) }: stawy poruszają się bez oporu.
slime-potion-radio-applied = { CAPITALIZE(THE($target)) } słyszy teraz głosy z radia.
slime-potion-sentience-applied = { CAPITALIZE(THE($target)) }: w oczach pojawia się błysk zrozumienia.
slime-potion-name-applied = Od teraz to { THE($target) }.
slime-potion-sex-applied = { CAPITALIZE(THE($target)) }: ciało zmienia kształt.
slime-potion-mind-applied = Patrzysz na świat cudzymi oczami.

slime-reaction-grey-water = w ekstrakcie powstaje epinefryna
slime-reaction-grey-plasma = pojawiają się trzy młode szare szlamy
slime-reaction-grey-blood = powstają trzy kostki z małpami
slime-reaction-orange-water = wydobywa się chmura gazu łzawiącego
slime-reaction-orange-plasma = po 3 sekundach oślepia i podpala wszystkich w pobliżu
slime-reaction-orange-blood = w ekstrakcie powstaje olejek kapsaicynowy
slime-reaction-purple-water = powstaje fragment artefaktu
slime-reaction-purple-plasma = powstaje steryd dla szlamów
slime-reaction-purple-blood = w ekstrakcie powstaje galaretka regeneracyjna
slime-reaction-blue-water = wydobywa się śliska piana
slime-reaction-blue-plasma = w ekstrakcie powstaje olej mroźny
slime-reaction-blue-blood = powstaje stabilizator szlamów
slime-reaction-metal-water = powstaje szkło i szkło zbrojone
slime-reaction-metal-plasma = powstaje stal i plastal
slime-reaction-metal-blood = powstaje losowe danie i losowy napój
slime-reaction-yellow-water = powstaje rdzeń, który sam świeci
slime-reaction-yellow-plasma = powstaje bateria, która sama się ładuje
slime-reaction-yellow-blood = po 3 sekundach wyzwala impuls elektromagnetyczny
slime-reaction-dark-purple-water = powstaje 30 arkuszy plastiku
slime-reaction-dark-purple-plasma = powstają 3 arkusze plazmy
slime-reaction-dark-blue-water = powstaje mikstura ognioodporności
slime-reaction-dark-blue-plasma = po 3 sekundach wychładza wszystkich w pobliżu i gasi na nich ogień
slime-reaction-dark-blue-blood = w ekstrakcie powstaje leporazyna
slime-reaction-silver-water = wydobywa się metalowa piana, która zatyka dziury w kadłubie
slime-reaction-silver-plasma = powstają 2 sztabki srebra
slime-reaction-silver-blood = powstają trzy kule mazi
slime-reaction-bluespace-water = powstaje 30 płytek bluespace i mikstura radia bluespace
slime-reaction-bluespace-plasma = powstaje zlewka bluespace
slime-reaction-bluespace-blood = po 3 sekundach teleportuje wszystkich w pobliżu
slime-reaction-sepia-water = stworzenia w pobliżu przez 30 sekund atakują wszystko
slime-reaction-sepia-plasma = po 3 sekundach paraliżuje wszystkich w pobliżu
slime-reaction-sepia-blood = powstaje 30 płytek w kolorze sepii
slime-reaction-cerulean-plasma = powstaje wzmacniacz ekstraktów
slime-reaction-cerulean-blood = wydobywa się piana, która czyści podłogę
slime-reaction-pyrite-water = na minutę ukrywa wszystkich w pobliżu
slime-reaction-pyrite-plasma = powstaje pistolet natryskowy z zapasem farby
slime-reaction-pyrite-blood = powstają kredki
slime-reaction-red-water = powstaje mikstura lekkości
slime-reaction-red-plasma = powstaje mutator szlamów
slime-reaction-red-blood = powstaje olej do mechów
slime-reaction-green-plasma = w ekstrakcie powstaje toksyna, która na 10 minut zmienia w szlamoluda
slime-reaction-green-blood = w ekstrakcie powstaje toksyna, która na 10 minut zmienia w człowieka
slime-reaction-green-radium = w ekstrakcie powstaje toksyna, która na 10 minut zmienia w losowy gatunek
slime-reaction-pink-water = rośliny w pobliżu mutują
slime-reaction-pink-plasma = powstaje mikstura łagodności
slime-reaction-pink-blood = powstaje mikstura zmiany płci
slime-reaction-pink-radium = po 2 sekundach leczy wszystkich w pobliżu
slime-reaction-gold-water = pojawiają się trzy łagodne zwierzęta
slime-reaction-gold-blood = pojawiają się trzy zwierzęta, które pilnują własnych spraw
slime-reaction-gold-plasma = po 5 sekundach pojawiają się trzy niebezpieczne stworzenia
slime-reaction-oil-water = w ekstrakcie powstaje kosmosmar
slime-reaction-oil-plasma = po 5 sekundach wybucha
slime-reaction-oil-blood = w ekstrakcie powstaje olej kukurydziany
slime-reaction-light-pink-water = wydobywa się uspokajająca piana i powstaje mikstura zmiany imienia
slime-reaction-light-pink-plasma = w ekstrakcie powstaje świadomizyna, a obok mikstura rozumu
slime-reaction-black-water = w ekstrakcie powstaje galaretka, która chroni przed próżnią
slime-reaction-black-plasma = w ekstrakcie powstaje toksyna, która na 3 minuty zmienia w szlama
slime-reaction-black-blood = powstaje bateria o hiperpojemności
slime-reaction-adamantine-water = powstaje 10 arkuszy plastali
slime-reaction-adamantine-plasma = powstaje cenna sztabka adamantu
slime-reaction-rainbow-plasma = powstaje losowy ekstrakt
slime-reaction-rainbow-radium = pojawia się losowy szlam
slime-reaction-rainbow-blood = powstaje mikstura przeniesienia umysłu
slime-reaction-dark-green-water = w ekstrakcie powstaje nawóz „Robust Harvest”
slime-reaction-dark-green-omnizine = powstają losowe nasiona
slime-reaction-cobalt-plasma = po 3 sekundach odrzuca wszystko w pobliżu
slime-reaction-cobalt-blood = po 3 sekundach przyciąga wszystko w pobliżu
slime-reaction-dark-grey-plasma = powstają trzy losowe bryły rudy
slime-reaction-dark-grey-blood = po 5 sekundach pojawia się agresywny pomiot hivelorda
slime-reaction-crimson-plasma = w ekstrakcie powstaje doksarubiksadon
slime-reaction-crimson-sulfur = powstaje losowy specjalny nabój do strzelby

reagent-name-xeno-slime-toxin = toksyna szlamów
reagent-desc-xeno-slime-toxin = Szlamy wstrzykują ją ofiarom. Tamuje krwawienie i usypia czujność.
reagent-name-xeno-regenerative-jelly = galaretka regeneracyjna
reagent-desc-xeno-regenerative-jelly = Powoli goi wszystkie rodzaje ran.
reagent-name-xeno-black-jelly = czarna galaretka szlamów
reagent-desc-xeno-black-jelly = Uodparnia ciało na zmiany ciśnienia.
reagent-name-xeno-slime-jelly = toksyna mutacji w szlamoluda
reagent-desc-xeno-slime-jelly = Dziesięć jednostek na pewien czas zmienia w szlamoluda.
reagent-name-xeno-human-toxin = toksyna mutacji w człowieka
reagent-desc-xeno-human-toxin = Dziesięć jednostek na pewien czas zmienia w człowieka.
reagent-name-xeno-unstable-toxin = niestabilna toksyna mutacji
reagent-desc-xeno-unstable-toxin = Dziesięć jednostek na pewien czas zmienia w przedstawiciela losowego gatunku.
reagent-name-xeno-advanced-toxin = zaawansowana toksyna mutacji
reagent-desc-xeno-advanced-toxin = Dziesięć jednostek na pewien czas zmienia w szlama.

stack-xeno-bluespace-tile = płytka bluespace
stack-xeno-sepia-tile = płytka w kolorze sepii
tiles-xeno-bluespace = podłoga bluespace
tiles-xeno-sepia = podłoga w kolorze sepii
research-technology-xenobiology = Ksenobiologia
guide-entry-xenobiology = Ksenobiologia
guide-entry-xenobiology-extracts = Ekstrakty Szlamów

xeno-slime-grows-older = { CAPITALIZE(THE($slime)) } rozrasta się, zamiast się podzielić.
xeno-slime-elder-changes = { CAPITALIZE(THE($slime)) } zaczyna przybierać ludzki kształt...
xeno-slime-becomes-person = { CAPITALIZE(THE($slime)) } wstaje na nogi!
xeno-slime-person-greeting = Masz teraz ręce, nogi i własny rozum.
ghost-role-information-xeno-slime-person-name = Szlamolud z zagrody
ghost-role-information-xeno-slime-person-description = Prastary szlam dojrzał na tyle, żeby stać się szlamoludem. Zaczynasz w zagrodzie ksenobiologów.
ghost-role-information-xeno-slime-person-rules = Jesteś [color=green][bold]neutralny[/bold][/color]. Nie pamiętasz niczego sprzed przemiany, a stacja jest dla ciebie zupełnie nowa.

slime-special-hint-dark-green = zacznij go karmić na trawie
slime-special-hint-cobalt = trzymaj go do trzech kratek od działającego generatora grawitacji albo grawitacyjnej anomalii
slime-special-hint-dark-grey = daj mu szczątki hivelorda
slime-special-hint-crimson = porządnie go przypal w ciągu dwóch sekund, ale nie zabij
slime-special-popup-dark-green = { CAPITALIZE(THE($slime)) } nasiąka sokiem z trawy.
slime-special-popup-cobalt = { CAPITALIZE(THE($slime)) } wygina się pod wpływem grawitacji.
slime-special-popup-dark-grey = { CAPITALIZE(THE($slime)) } wchłania szczątki.
slime-special-popup-crimson = { CAPITALIZE(THE($slime)) } hartuje się w ogniu.

slime-feeder-examine-cubes = Kostki z małpami: [color=yellow]{ $count }/{ $max }[/color].
slime-feeder-examine-maintain = Pilnuje, żeby szlamy nie były głodne, ale się nie dzieliły.
slime-feeder-examine-breed = Karmi szlamy aż do podziału, dopóki w pobliżu jest ich mniej niż { $limit }.
slime-feeder-verb-maintain = Tylko podtrzymuj
slime-feeder-verb-breed = Rozmnażaj
slime-feeder-mode-maintain = Karmnik będzie tylko podtrzymywał szlamy.
slime-feeder-mode-breed = Karmnik będzie rozmnażał szlamy.
slime-feeder-fed = { CAPITALIZE(THE($slime)) } wciąga porcję karmy.

slime-extract-vendor-title = Automat z Ekstraktami
slime-extract-vendor-empty = Automat jest pusty.
slime-extract-vendor-offer = { $extract } ({ NATURALFIXED($count, 0) } szt.)
slime-extract-vendor-buy = Kup za { NATURALFIXED($price, 0) } kr.
slime-extract-vendor-set-price = Ustaw Cenę
slime-extract-vendor-take = Wyjmij
slime-extract-vendor-no-access = Towar może tu wkładać tylko dział naukowy.
slime-extract-vendor-full = Automat jest pełny.
slime-extract-vendor-stocked = { $count ->
    [one] Wkładasz { $count } ekstrakt.
    [few] Wkładasz { $count } ekstrakty.
    *[other] Wkładasz { $count } ekstraktów.
}
slime-extract-vendor-sold-out = Tego już nie ma.
slime-extract-vendor-price-changed = Cena właśnie się zmieniła.
slime-extract-vendor-examine = Ekstrakty w środku: [color=yellow]{ $count }[/color].
