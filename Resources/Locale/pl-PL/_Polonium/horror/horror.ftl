roles-antag-horror-name = Pradawny horror
roles-antag-horror-objective = Mieszkaj w cudzych głowach i wyhoduj potomstwo.
role-subtype-horror = Pradawny horror
horror-round-end-agent-name = pradawny horror
objective-issuer-horror = [color=#9b59d0]Głód z otchłani[/color]
chat-radio-horror-brood = Potomstwo

ghost-role-information-horror-name = Pradawny horror
ghost-role-information-horror-description = Jesteś małym pasożytem, który mieszka w ludzkich głowach. Dogadaj się z nosicielem albo go zmuś, zbieraj chemikalia i składaj jaja jego ustami. Poza głową zginiesz od kilku ciosów.
ghost-role-information-horror-egg-description = Wykluj się z jaja pradawnego horroru. Znajdź własnego nosiciela i pomóż potomstwu przetrwać. Z resztą porozmawiasz w myślach na kanale :p.
ghost-role-information-horror-rules =
    Jesteś pobocznym antagonistą. Twoim zadaniem jest rozmnażać się i przeżyć, nie zabijać.
    Nie wykorzystuj przejętego ciała do przypadkowych morderstw, samobójstw i rozwalania stacji. Krzywdź ludzi tylko wtedy, gdy zagrażają tobie, nosicielowi albo jajom.
    Nosiciel nie musi ci pomagać i nie staje się antagonistą, dopóki sam rusza swoim ciałem.
horror-briefing = Jesteś pasożytem. Wpełzaj ludziom do głów, zbieraj w nich chemikalia i przejmuj ciało nosiciela, żeby złożyć jajo. Z jednego ciała wyciśniesz tylko jedno. Nosiciel słyszy każde twoje słowo i odpowiada zwykłym głosem. Z potomstwem rozmawiasz na kanale :p. Jeśli nosiciel umrze, zginiesz razem z nim.

## Skok na twarz
horror-face-invalid = Tu nie ma się czego złapać!
horror-face-taken = Na tej twarzy ktoś już siedzi!
horror-face-start = { CAPITALIZE($horror) } oblepia ci twarz! Nic nie widzisz!
horror-face-helmet = { CAPITALIZE($horror) } przysysa się do twojego hełmu!
horror-face-start-others = { CAPITALIZE($horror) } skacze na twarz: { $target }!
horror-face-miss = Machasz na oślep!
horror-face-stuck = { CAPITALIZE($horror) } jest za śliski. Sam go nie zerwiesz!
horror-face-tear = { CAPITALIZE($user) } próbuje zerwać pasożyta z twarzy: { $target }.

## Wchodzenie do głowy
horror-infest-start = Sięgasz mackami do ucha: { $target }...
horror-leap-start = Sprężasz macki do skoku: { $target }...
horror-leap-start-others = { CAPITALIZE($horror) } spręża się do skoku!
horror-leap-blocked = Stąd nie doskoczysz!
horror-infest-invalid = To ciało nie nadaje się na nosiciela.
horror-infest-dead = W martwej głowie nie ma dla ciebie życia.
horror-infest-taken = Ktoś już mieszka w tej głowie!
horror-infest-no-mind = Ten umysł nie reaguje. Poszukaj kogoś przytomnego.
horror-infest-helmet = Szczelne nakrycie głowy zasłania ci drogę!
horror-infest-sugar = Ta krew jest obrzydliwie słodka!
horror-infest-done = Wciskasz się do głowy: { $target }.
horror-infest-done-host = Coś oślizgłego wpełza ci do ucha!
horror-infest-shielded = Ten mózg osłania tarcza umysłu. Tego ciała nie przejmiesz!

## Wychodzenie
horror-leave-start = Odczepiasz się od mózgu i pełzniesz w stronę ucha.
horror-leave-start-host = Coś porusza się w twojej głowie, tuż za uchem...
horror-leave-start-sugar = Macki drętwieją ci od cukru. Pełzniesz do ucha najszybciej, jak umiesz.
horror-leave-start-others = { CAPITALIZE($target) } łapie się za głowę. Coś wychodzi z ucha!
horror-leave-cancel = Zostajesz w nosicielu.
horror-leave-done = { CAPITALIZE($horror) } wypełza z ucha: { $target }!
surgery-popup-step-SurgeryStepRemoveEldritchHorror = { $user } wyciąga pasożyta z głowy: { $target }!
horror-surgery-removed = { CAPITALIZE($horror) } wypada z otwartej czaszki: { $target }!
horror-host-dying = Nosiciel umiera! Ratuj go albo uciekaj, bo zginiesz razem z nim.
horror-host-dead = { CAPITALIZE($horror) } wypada bez życia z ucha: { $target }.

## Poza nosicielem
horror-hide-on = Przypadasz do podłogi.
horror-hide-off = Podnosisz się z podłogi.

## Chemikalia
horror-sugar = Nosiciel ma we krwi pełno cukru. Od tej słodyczy drętwieją ci macki!
horror-not-enough-chemicals = Potrzebujesz { $amount } chemikaliów.
horror-inject-done = Do krwi nosiciela trafia { $reagent }.
horror-inject-failed = Krew nosiciela nie przyjmuje tej substancji.
horror-chemicals-window-title = Chemikalia
horror-chemicals-window-stored = Zebrane chemikalia: { $amount }
horror-chemicals-window-helpful = Dla posłusznych
horror-chemicals-window-harmful = Dla opornych
horror-chemicals-window-cost = { $amount } j. za { $cost } chemikaliów
horror-chemical-saline-desc = Uzupełnia utraconą krew.
horror-chemical-epinephrine-desc = Podtrzymuje przy życiu kogoś w stanie krytycznym.
horror-chemical-mannitol-desc = Leczy uszkodzony mózg.
horror-chemical-charcoal-desc = Powoli leczy zatrucia i usuwa z krwi inne substancje.
horror-chemical-bicaridine-desc = Leczy obrażenia fizyczne.
horror-chemical-dermaline-desc = Szybko leczy oparzenia. Dwie dawki naraz szkodzą.
horror-chemical-nocturine-desc = Po krótkiej chwili usypia.
horror-chemical-mute-toxin-desc = Odbiera głos.
alerts-horror-chemicals-name = Chemikalia
alerts-horror-chemicals-desc = Przybywa ich, gdy siedzisz w żywym nosicielu. Płacisz nimi za substancje i jaja.

## Przejęcie ciała
horror-control-unconscious = Nosiciel jest nieprzytomny. Tym ciałem nic teraz nie zrobisz.
horror-control-shielded = Tarcza umysłu odrzuca twoje macki!
horror-control-no-mind = Ta głowa jest pusta. Nie masz tu czego przejmować.
horror-control-blocked = Ktoś inny trzyma już ten umysł.
horror-control-start = Wbijasz macki w mózg i czujesz cudze ręce jak własne. Nie na długo.
horror-control-start-host = Coś w twojej głowie rusza twoim ciałem!
horror-control-end = Ciało wraca do właściciela.
horror-control-end-host = Znowu masz władzę nad swoim ciałem.
horror-control-hit = Ból wyrzucił cię z przejętego ciała!
horror-control-resisted = Umysł nosiciela wyrwał ci się i odzyskał ciało!
horror-resist = Szarpiesz się we własnej głowie. Jeszcze chwila!
horror-resist-felt = Uwięziony umysł zaczyna się szarpać. Zostało ci mniej czasu.
horror-admin-control = Pradawny horror przejął ciało: { $target }.

## Jaja
horror-egg-start = { CAPITALIZE($target) } krztusi się i zgina wpół!
horror-egg-start-self = Pchasz jajo w górę gardła...
horror-egg-done = { CAPITALIZE($target) } wymiotuje. Na podłodze leży { $egg }!
horror-egg-spent = Z tego ciała nie wyciśniesz już ani jednego jaja. Znajdź inne.
horror-egg-limit = Potomstwa jest już dość. Więcej nie wykarmicie.
horror-egg-ripe = { CAPITALIZE($egg) } zaczyna się ruszać.
horror-weakness = Ręce odmawiają ci posłuszeństwa. Nie masz na to siły!
horror-weakness-miss = Ręce ci drżą i chybiasz!
horror-weakness-examine = [color=yellow]Chwieje się na nogach i drżą przy tym ręce.[/color]
alerts-horror-weakness-name = Bez sił
alerts-horror-weakness-desc = Jajo wyssało z tego ciała siły. Każdy twój cios chybia, a do rzucania i strzelania ręce są za słabe. Nadal możesz wołać o pomoc.

## Głos w głowie
horror-voice = [color=#c58af9][italic]Coś w twojej głowie bełkocze: { $message }[/italic][/color]
horror-voice-own = [color=#c58af9][italic]Mówisz do nosiciela: { $message }[/italic][/color]
horror-voice-ghosts = [color=#c58af9][italic]Pradawny horror w głowie ({ $name }): { $message }[/italic][/color]
